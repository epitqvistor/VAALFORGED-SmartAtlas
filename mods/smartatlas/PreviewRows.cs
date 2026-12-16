using System.Globalization;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>The details under the status. A value nobody gave is shown as "—", never guessed.</summary>
public static class PreviewRows
{
    public const string Missing = "—";
    const int MaxIdsShown = 3;

    /// <summary>The longest value that fits one line of the tab's value column.</summary>
    public const int MaxValueLength = 29;

    /// <summary>At most nine rows. The target Atlas is on the buttons; what each problem is, the status says.</summary>
    public static IReadOnlyList<(string Label, string Value)> Build(AtlasLink? link, PreviewResult? p, string? savedName = null)
    {
        var rows = new List<(string, string)>
        {
            ("Source", link is null ? Missing
                : link.Source == AtlasLinkSource.Saved ? Fit($"saved: {savedName}")
                : link.Source == AtlasLinkSource.Reset ? "reset to an empty tree"
                : Fit(link.League is { Length: > 0 } l ? $"{SourceName(link.Source)} · {l}" : SourceName(link.Source))),
            ("Imported", p is null ? Missing : $"{N(p.Imported)} nodes"),
            ("Points", p is null ? Missing : $"{N(p.PointsRequired)} needed, {N(p.PointsAvailable)} available"),
            ("Changes", p is null ? Missing : $"{N(p.ToAllocate)} added, {N(p.ToRemove)} removed"),
            ("Cost", p is null ? Missing
                : p.FreeMode ? "free (server setting)"
                : p.FreeReset ? "covered by your free reset"
                : p.RespecPointsNeeded == 0 ? "none"
                : $"{N(p.RespecPointsNeeded)} respec or {N(p.GoldNeeded)} gold"),
            ("Problems", p is null ? Missing : p.Errors.Length == 0 ? "none" : $"{N(p.Errors.Length)} - see the status"),
        };
        if (p is { Unknown.Length: > 0 }) rows.Add(("Unknown", List(p.Unknown)));
        if (p is { Unreachable.Length: > 0 }) rows.Add(("Cut off", List(p.Unreachable)));
        if (link is { ExtraSectionCount: > 0 }) rows.Add(("Note", "masteries are not imported"));
        return rows;
    }

    static string Fit(string text) => SmartAtlasFlow.Shorten(text, MaxValueLength);

    static string List(ushort[] ids) => Fit(
        string.Join(", ", ids.Take(MaxIdsShown)) + (ids.Length > MaxIdsShown ? $" (+{ids.Length - MaxIdsShown})" : ""));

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
