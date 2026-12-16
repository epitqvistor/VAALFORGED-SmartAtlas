namespace Vaalytics.Mods.SmartAtlas;

/// <summary>The sizes of SmartAtlasTabWide.ui and SmartAtlasTabCompact.ui that the code places controls by (tools/gen_ui.py
/// has the same; a test compares them).</summary>
/// <param name="Import">Width of the left column; <paramref name="Preview"/> and <paramref name="Saved"/> are the other two.</param>
public sealed record TabSizes(float Import, float Preview, float Saved)
{
    public const float Height = 1224f, ApplyHeight = 838f, Inset = 24f, PagerTop = 1156f, PagerEach = 56f, PagerHeight = 44f, PagerGap = 6f;
    public const float StatusTop = 312f, StatusInset = 14f, DetailGap = 6f, DetailHeight = 56f;

    /// <summary>Null for the layout of an older All The Commands, which has nothing to place.</summary>
    public static TabSizes? For(float? width) =>
        width >= 2330f ? new(690f, 886f, 726f) : width >= 1890f ? new(560f, 716f, 586f) : null;

    public float StatusWidth => Import - 2 * Inset;

    /// <summary>The status bar's height: as many lines as the text wraps to. The game does not say how wide a text is; a
    /// Fonts.Normal character takes at most 15 units, and a fifth of a line may stay empty before a long word.</summary>
    public float StatusHeight(string text)
    {
        float width = LineWidth(text), room = StatusWidth - 2 * StatusInset;
        int lines = width <= room ? 1 : (int)MathF.Ceiling(width / (room * 0.85f));
        return 16f + 32f * Math.Clamp(lines, 1, 4);
    }

    static float LineWidth(string text) => text.Sum(c => "fijlrtI1.,:;'|!/()- ".Contains(c) ? 11f : 15f);

    public const int DetailRows = 9;
    public const float DetailRowHeight = 40f;

    /// <summary>Where the line over the details goes and how tall each row under it is: under the status and its second
    /// line, with the rows closer together under a long status.</summary>
    public (float Top, float Row) Details(string status)
    {
        float top = MathF.Max(448f, StatusTop + StatusHeight(status) + DetailGap + DetailHeight + 6f);
        return (top, MathF.Min(DetailRowHeight, MathF.Floor((ApplyHeight - 16f - top) / DetailRows)));
    }

    public const float SavedRowHeight = 108f, SavedButtons = 266f;
    public float SavedRowWidth => Saved - 2 * Inset;

    /// <summary>Whether a saved tree's name takes two lines.</summary>
    public bool WrapsName(string name) => LineWidth(name) > SavedRowWidth - SavedButtons;

    /// <summary>The left edge of pager button <paramref name="index"/> of <paramref name="count"/> centred in a panel.</summary>
    public static float PagerLeft(int index, int count, float panel) =>
        (panel - count * PagerEach - (count - 1) * PagerGap) / 2f + index * (PagerEach + PagerGap);
}
