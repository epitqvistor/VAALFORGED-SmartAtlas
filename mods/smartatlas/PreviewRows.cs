using System.Globalization;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>The preview table of the tab (spec §6.3). A value nobody gave is shown as "—", never guessed.</summary>
public static class PreviewRows
{
    public const string Missing = "—";
    const int MaxIdsShown = 4;

    /// <summary>The longest value that fits one line of the tab's value column.</summary>
    public const int MaxValueLength = 62;

    public static IReadOnlyList<(string Label, string Value)> Build(AtlasLink? link, PreviewResult? p, int preset,
        string? savedName = null)
    {
        var rows = new List<(string, string)>
        {
            ("Source", link is null ? Missing
                : link.Source == AtlasLinkSource.Saved ? $"saved tree \"{savedName}\""
                : link.Source == AtlasLinkSource.Reset ? "reset to an empty tree"
                : $"{SourceName(link.Source)} · league {(link.League is { Length: > 0 } l ? $"\"{l}\"" : Missing)} · code v{link.EncodingVersion}"),
            ("Destination", $"Atlas {preset + 1}"),
            ("Imported nodes", p is null ? Missing : N(p.Imported)),
            ("Points", p is null ? Missing
                : p.SkippedForPoints > 0 ? $"{N(p.PointsRequired)} needed / {N(p.PointsAvailable)} available: {N(p.SkippedForPoints)} node(s) left out"
                : $"{N(p.PointsRequired)} required / {N(p.PointsAvailable)} available"),
            ("To allocate", p is null ? Missing : N(p.ToAllocate)),
            ("To remove", p is null ? Missing : N(p.ToRemove)),
            ("Respec cost", p is null ? Missing
                : p.FreeMode ? "free (server setting)"
                : p.FreeReset ? "covered by your free reset"
                : p.RespecPointsNeeded == 0 ? "none"
                : $"{N(p.RespecPointsNeeded)} respec point(s) (or {N(p.GoldNeeded)} gold)"),
            ("Problems", p is null ? Missing : p.Errors.Length == 0 ? "none" : Problems(p.Errors)),
            ("Node ids", p is null || p.Unknown.Length + p.Unreachable.Length == 0 ? Missing
                : SmartAtlasFlow.Shorten(Ids(p), MaxValueLength)),
        };
        if (link is { ExtraSectionCount: > 0 })
            rows.Add(("Note", "The link's mastery section is not used by the 3.29 Atlas."));
        return rows;
    }

    /// <summary>The first problem on one line; the status line under the preview shows it in full.</summary>
    static string Problems(string[] errors)
    {
        string more = errors.Length > 1 ? $" (+{errors.Length - 1} more)" : "";
        return SmartAtlasFlow.Shorten(errors[0], MaxValueLength - more.Length) + more;
    }

    static string Ids(PreviewResult p)
    {
        var parts = new List<string>();
        if (p.Unknown.Length > 0) parts.Add("unknown " + List(p.Unknown));
        if (p.Unreachable.Length > 0) parts.Add("unreachable " + List(p.Unreachable));
        return string.Join(" · ", parts);
    }

    static string List(ushort[] ids) =>
        string.Join(", ", ids.Take(MaxIdsShown)) + (ids.Length > MaxIdsShown ? $" (+{ids.Length - MaxIdsShown} more)" : "");

    static string N(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

    public static string SourceName(AtlasLinkSource source) => source switch
    {
        AtlasLinkSource.PoeNinja => "poe.ninja",
        AtlasLinkSource.Official => "pathofexile.com",
        AtlasLinkSource.PoePlanner => "poeplanner.com",
        AtlasLinkSource.Saved => "saved tree",
        AtlasLinkSource.Reset => "reset",
        _ => "tree code",
    };
}
