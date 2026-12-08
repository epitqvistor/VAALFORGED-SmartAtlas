using System.Text.RegularExpressions;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>Where an Atlas tree link came from. <see cref="Saved"/> is one of the player's saved trees and
/// <see cref="Reset"/> an empty tree (neither is decoded).</summary>
public enum AtlasLinkSource { PoeNinja, Official, PoePlanner, BareCode, Saved, Reset }

/// <summary>A decoded Atlas tree link. <see cref="Nodes"/> are PassiveSkillGraphIds, distinct, in link order (the start
/// node included when the link has it). <see cref="ExtraSectionCount"/> is the number of mastery selections.</summary>
public sealed record AtlasLink(AtlasLinkSource Source, string? League, int EncodingVersion, IReadOnlyList<ushort> Nodes,
    int ExtraSectionCount);

/// <summary>
/// Reads Atlas tree links offline. The code is base64url of the official tree format: u32 big-endian version, class,
/// ascendancy, then (v4+) node ids as big-endian u16 (v5+: a count byte before them, then cluster and mastery sections);
/// poeplanner.com codes (and versions above 6) use a 5-byte header, a little-endian u16 count and little-endian ids.
/// Layouts checked against real poe.ninja links (tests/SmartAtlas.Tests/Fixtures/links.json) and the open pob-atlas
/// importer (AtlasSpec.lua, DecodeURL). See docs/IMPORTER.md.
/// </summary>
public static partial class AtlasLinkDecoder
{
    public const string ErrorEmpty = "Paste an Atlas tree link.";
    public const string ErrorNotALink = "This is not an Atlas tree link from poe.ninja, pathofexile.com or poeplanner.com.";
    public const string ErrorDamaged = "The tree code in this link is damaged.";
    public const string ErrorNoNodes = "The link contains no Atlas nodes.";
    public static string ErrorVersion(int version) => $"Unsupported tree code version {version}.";

    [GeneratedRegex("^[A-Za-z0-9_-]+=*$")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"^\d+(\.\d+)+$")]
    private static partial Regex VersionPattern();

    public static bool TryDecode(string? text, out AtlasLink? link, out string? error)
    {
        link = null;
        error = null;
        string trimmed = string.Concat((text ?? "").Where(c => !char.IsWhiteSpace(c)));
        if (trimmed.Length == 0) { error = ErrorEmpty; return false; }

        if (!TryFindCode(trimmed, out AtlasLinkSource source, out string? league, out string? code, out error))
            return false;

        byte[]? bytes = FromBase64Url(code!);
        if (bytes is null || bytes.Length < 7) { error = ErrorDamaged; return false; }

        int version = (bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3];
        List<ushort> raw;
        int masteries = 0;
        int poePlannerCount = bytes[5] | (bytes[6] << 8);
        bool poePlannerFits = 7 + poePlannerCount * 2 <= bytes.Length;
        if ((source == AtlasLinkSource.PoePlanner || version > 6) && poePlannerFits)
        {
            raw = [];
            for (int i = 7; i < 7 + poePlannerCount * 2; i += 2)
                raw.Add((ushort)(bytes[i] | (bytes[i + 1] << 8)));
        }
        else if (version > 6 || version < 1)
        {
            error = ErrorVersion(version);
            return false;
        }
        else if (!TryReadOfficial(bytes, version, out raw, out masteries))
        {
            error = ErrorDamaged;
            return false;
        }

        var nodes = new List<ushort>(raw.Count);
        var seen = new HashSet<ushort>();
        foreach (ushort id in raw)
            if (seen.Add(id)) nodes.Add(id);
        if (nodes.Count == 0) { error = ErrorNoNodes; return false; }

        link = new AtlasLink(source, league, version, nodes, masteries);
        return true;
    }

    static bool TryReadOfficial(byte[] b, int version, out List<ushort> ids, out int masteries)
    {
        ids = [];
        masteries = 0;
        int start = version >= 4 ? 7 : 6;
        int end;
        if (version >= 5)
        {
            end = 7 + b[6] * 2;
            if (end > b.Length) return false;
        }
        else
        {
            end = b.Length - (b.Length - start) % 2;
        }
        for (int i = start; i < end; i += 2)
            ids.Add((ushort)((b[i] << 8) | b[i + 1]));
        if (version < 6 || end >= b.Length) return true;

        int pos = end;
        int clusters = b[pos++];
        pos += clusters * 2;
        if (pos > b.Length) return false;
        if (pos == b.Length) return true;
        masteries = b[pos++];
        return pos + masteries * 4 <= b.Length;
    }

    static bool TryFindCode(string text, out AtlasLinkSource source, out string? league, out string? code, out string? error)
    {
        league = null;
        code = null;
        error = null;
        source = AtlasLinkSource.BareCode;
        string withoutTail = text.Split('#', 2)[0].Split('?', 2)[0];
        if (!withoutTail.Contains('/'))
        {
            if (!CodePattern().IsMatch(withoutTail)) { error = ErrorNotALink; return false; }
            code = withoutTail;
            return true;
        }

        string pathPart = withoutTail;
        int scheme = pathPart.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0) pathPart = pathPart[(scheme + 3)..];
        string[] parts = pathPart.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) { error = ErrorNotALink; return false; }
        string host = parts[0].ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];

        string marker;
        switch (host)
        {
            case "poe.ninja": source = AtlasLinkSource.PoeNinja; marker = "tree"; break;
            case "pathofexile.com":
                source = AtlasLinkSource.Official;
                marker = Array.Exists(parts, p => p.Equals("fullscreen-atlas-skill-tree", StringComparison.OrdinalIgnoreCase))
                    ? "fullscreen-atlas-skill-tree" : "atlas-skill-tree";
                break;
            case "poeplanner.com": source = AtlasLinkSource.PoePlanner; marker = "atlas-tree"; break;
            default: error = ErrorNotALink; return false;
        }

        int at = Array.FindIndex(parts, 1, p => p.Equals(marker, StringComparison.OrdinalIgnoreCase));
        if (source == AtlasLinkSource.PoeNinja)
        {
            int leagueAt = Array.FindIndex(parts, 1, p => p.Equals("atlas-trees", StringComparison.OrdinalIgnoreCase));
            if (leagueAt < 0 || at < 0) { error = ErrorNotALink; return false; }
            if (leagueAt + 1 < at) league = parts[leagueAt + 1];
        }
        if (at < 0) { error = ErrorNotALink; return false; }
        // The official viewer can put the game version first (…/fullscreen-atlas-skill-tree/3.24.0/<code>).
        if (source == AtlasLinkSource.Official && at + 2 < parts.Length && VersionPattern().IsMatch(parts[at + 1])) at++;
        if (at + 1 >= parts.Length || !CodePattern().IsMatch(parts[at + 1])) { error = ErrorDamaged; return false; }
        code = parts[at + 1];
        return true;
    }

    static byte[]? FromBase64Url(string code)
    {
        string s = code.TrimEnd('=').Replace('-', '+').Replace('_', '/');
        if (s.Length % 4 == 1) return null;
        s = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
        try { return Convert.FromBase64String(s); }
        catch (FormatException) { return null; }
    }
}
