using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace SmartAtlas.Tests;

/// <summary>What the code places and counts on agrees with the generated layouts.</summary>
public class TabSizesTests
{
    static Dictionary<string, (float X, float Y, float W, float H)> Controls(float width)
    {
        string text = Encoding.Unicode.GetString(File.ReadAllBytes(RepoPaths.Mod(Path.Combine("client-assets", SmartAtlasProtocol.TabUiFor(width)))));
        return Regex.Matches(text, @"id = (\w+);\s+location = ([\d.]+), ([\d.]+);\s+size = ([\d.]+), ([\d.]+);")
            .ToDictionary(m => m.Groups[1].Value, m => (float.Parse(m.Groups[2].Value), float.Parse(m.Groups[3].Value),
                float.Parse(m.Groups[4].Value), float.Parse(m.Groups[5].Value)));
    }

    [Theory]
    [InlineData(2330f)]
    [InlineData(1890f)]
    public void Panels_AreThreeColumns_AsLargeAsTheCodeThinks(float width)
    {
        TabSizes s = TabSizes.For(width)!;
        var c = Controls(width);
        Assert.Equal((s.Import, TabSizes.ApplyHeight), (c["apply_panel"].W, c["apply_panel"].H));
        Assert.Equal((s.Preview, TabSizes.Height), (c["preview_panel"].W, c["preview_panel"].H));
        Assert.Equal((s.Saved, TabSizes.Height), (c["saved_panel"].W, c["saved_panel"].H));
        Assert.Equal(width, c["saved_panel"].X + c["saved_panel"].W);
        Assert.Equal(TabSizes.Height, c["apply_panel"].Y + c["apply_panel"].H);
        Assert.Equal(c["import_panel"].W + 14f, c["preview_panel"].X);
        Assert.Equal((TabSizes.Inset, TabSizes.StatusTop), (c["status_value"].X - TabSizes.StatusInset, c["status_value"].Y));
        Assert.Equal((TabSizes.PagerTop, TabSizes.PagerEach, TabSizes.PagerHeight),
            (c["passive_prev_button"].Y, c["passive_prev_button"].W, c["passive_prev_button"].H));
        Assert.Equal(22, c.Keys.Count(k => Regex.IsMatch(k, @"^passive_\d+_row$")));
        Assert.Equal(8, c.Keys.Count(k => Regex.IsMatch(k, @"^saved_\d+_row$")));
    }

    [Fact]
    public void OlderWindows_HaveNothingToPlace() => Assert.Null(TabSizes.For(1390f) ?? TabSizes.For(null));

    /// <summary>Under the longest status every detail still fits the panel; under a short one they are where the file puts them.</summary>
    [Theory]
    [InlineData(2330f)]
    [InlineData(1890f)]
    public void Details_StartUnderTheStatus_AndFitThePanel(float width)
    {
        TabSizes s = TabSizes.For(width)!;
        var c = Controls(width);
        Assert.Equal(48f, s.StatusHeight("Ready: 118 points, all valid."));
        Assert.Equal((c["details_rule"].Y, c["row_0_label"].H), s.Details("Ready: 118 points, all valid."));
        Assert.Equal(TabSizes.DetailRows, c.Keys.Count(k => Regex.IsMatch(k, @"^row_\d+_label$")));
        const string Long = "Not enough Atlas respec points (118 needed, 40 held) or gold (236,000 needed, 120,000 held).";
        var (top, row) = s.Details(Long);
        Assert.True(top >= TabSizes.StatusTop + s.StatusHeight(Long) + TabSizes.DetailGap + TabSizes.DetailHeight);
        Assert.InRange(row, 30f, TabSizes.DetailRowHeight);
        Assert.True(top + 8f + TabSizes.DetailRows * row <= TabSizes.ApplyHeight);
    }

    [Theory]
    [InlineData(2330f)]
    [InlineData(1890f)]
    public void SavedRows_AreAsLargeAsTheCodeThinks(float width)
    {
        TabSizes s = TabSizes.For(width)!;
        var c = Controls(width);
        Assert.Equal((s.SavedRowWidth, TabSizes.SavedRowHeight), (c["saved_0_row"].W, c["saved_0_row"].H));
        Assert.Equal(s.SavedRowWidth - TabSizes.SavedButtons, c["saved_0_name"].W);
        Assert.False(s.WrapsName("Breach farm"));
        Assert.True(TabSizes.For(1890f)!.WrapsName("A name that is 32 characters wide"));
    }

    /// <summary>Every details value is at most <see cref="PreviewRows.MaxValueLength"/> long and fits its column.</summary>
    [Fact]
    public void DetailValues_FitTheNarrowerTab() =>
        Assert.True(PreviewRows.MaxValueLength * 13f <= Controls(1890f)["row_0_value"].W);

    [Fact]
    public void Pager_IsCentred()
    {
        float first = TabSizes.PagerLeft(0, 4, 886f), last = TabSizes.PagerLeft(3, 4, 886f) + TabSizes.PagerEach;
        Assert.Equal(first, 886f - last, 1);
    }
}
