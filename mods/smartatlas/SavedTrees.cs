using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>A copy of one Atlas preset the player saved. <see cref="Preset"/> is the preset it came from (0..2);
/// <see cref="SavedAt"/> is Unix milliseconds (UTC).</summary>
public sealed record SavedTree(string Id, string Name, int Preset, ushort[] Nodes, long SavedAt);

/// <summary>
/// The saved trees of one account in one league, kept as one JSON text in the account stash's module data under
/// <see cref="Key"/>. Pure: the server reads and writes the text, this class only turns it into a list and back.
/// Uses Utf8JsonWriter and JsonDocument only (see <see cref="SmartAtlasJson"/>).
/// </summary>
public static class SavedTreeStore
{
    public const string Key = "smartatlas.saved";
    public const int MaxTrees = 10;
    public const int MaxNameLength = 32;
    public const string ErrorFull = "You already have 10 saved trees; delete one first.";

    public static string DefaultName(int preset, DateTimeOffset at) =>
        $"Atlas {preset + 1} · {at.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}";

    /// <summary>The saved list; missing or damaged text is an empty list, and bad entries are dropped.</summary>
    public static IReadOnlyList<SavedTree> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("trees", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                return [];
            var trees = new List<SavedTree>();
            foreach (JsonElement e in arr.EnumerateArray())
                if (TryRead(e, out SavedTree? tree) && trees.All(t => t.Id != tree!.Id)) trees.Add(tree!);
            return [.. trees.Take(MaxTrees)];
        }
        catch (JsonException) { return []; }
    }

    public static string Serialize(IReadOnlyList<SavedTree> trees)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteStartArray("trees");
            foreach (SavedTree t in trees) Write(w, t);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>A name as typed: no control characters or quotes, single spaces, at most <see cref="MaxNameLength"/>.</summary>
    public static string CleanName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var kept = raw.Where(c => !char.IsControl(c) && c != '"').ToArray();
        string name = string.Join(' ', new string(kept).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return name.Length <= MaxNameLength ? name : name[..MaxNameLength].TrimEnd();
    }

    /// <summary>Saves <paramref name="nodes"/> of preset <paramref name="preset"/> as the newest tree, under
    /// <paramref name="name"/> (blank: Atlas and time). A tree with the same name (case ignored) is replaced, so
    /// saving "Abyss" again updates it and never counts against <see cref="MaxTrees"/>.</summary>
    public static bool TryAdd(IReadOnlyList<SavedTree> trees, int preset, IReadOnlyList<ushort> nodes, DateTimeOffset at,
        string? name, out IReadOnlyList<SavedTree> next, out SavedTree? saved, out bool replaced, out string? error)
    {
        next = trees;
        saved = null;
        replaced = false;
        if (preset is < 0 or >= ImportPlanner.PresetCount) { error = SmartAtlasChat.ErrorPreset; return false; }
        if (nodes.Count == 0) { error = $"Atlas {preset + 1} has no allocated nodes to save."; return false; }

        string clean = CleanName(name);
        if (clean.Length == 0) clean = DefaultName(preset, at);
        SavedTree? old = trees.FirstOrDefault(t => string.Equals(t.Name, clean, StringComparison.OrdinalIgnoreCase));
        IReadOnlyList<SavedTree> rest = old is null ? trees : [.. trees.Where(t => t.Id != old.Id)];
        if (old is null && trees.Count >= MaxTrees) { error = ErrorFull; return false; }

        long ms = at.ToUnixTimeMilliseconds();
        string id = ms.ToString(CultureInfo.InvariantCulture);
        for (int n = 2; rest.Any(t => t.Id == id); n++) id = $"{ms}-{n}";
        saved = new SavedTree(id, clean, preset, [.. nodes.Distinct()], ms);
        next = [saved, .. rest];
        replaced = old is not null;
        error = null;
        return true;
    }

    public static bool TryDelete(IReadOnlyList<SavedTree> trees, string? id, out IReadOnlyList<SavedTree> next,
        out SavedTree? removed)
    {
        removed = trees.FirstOrDefault(t => t.Id == id);
        next = removed is null ? trees : [.. trees.Where(t => t.Id != id)];
        return removed is not null;
    }

    internal static void Write(Utf8JsonWriter w, SavedTree t)
    {
        w.WriteStartObject();
        w.WriteString("id", t.Id);
        w.WriteString("name", t.Name);
        w.WriteNumber("preset", t.Preset);
        w.WriteStartArray("nodes");
        foreach (ushort id in t.Nodes) w.WriteNumberValue(id);
        w.WriteEndArray();
        w.WriteNumber("savedAt", t.SavedAt);
        w.WriteEndObject();
    }

    static bool TryRead(JsonElement e, out SavedTree? tree)
    {
        tree = null;
        if (e.ValueKind != JsonValueKind.Object
            || !e.TryGetProperty("id", out JsonElement id) || id.ValueKind != JsonValueKind.String || id.GetString() is not { Length: > 0 } ids
            || !e.TryGetProperty("name", out JsonElement name) || name.ValueKind != JsonValueKind.String
            || !e.TryGetProperty("preset", out JsonElement preset) || !preset.TryGetInt32(out int p)
            || p is < 0 or >= ImportPlanner.PresetCount
            || !e.TryGetProperty("nodes", out JsonElement nodes) || nodes.ValueKind != JsonValueKind.Array
            || nodes.GetArrayLength() is 0 or > SmartAtlasProtocol.MaxWireNodes
            || !e.TryGetProperty("savedAt", out JsonElement at) || !at.TryGetInt64(out long ms))
            return false;
        var list = new List<ushort>(nodes.GetArrayLength());
        foreach (JsonElement n in nodes.EnumerateArray())
        {
            if (n.ValueKind != JsonValueKind.Number || !n.TryGetUInt16(out ushort v)) return false;
            list.Add(v);
        }
        tree = new SavedTree(ids, name.GetString() ?? "", p, [.. list], ms);
        return true;
    }
}
