using Xunit;

namespace SmartAtlas.Tests;

public class PreviewRowsTests
{
    static string Row(IReadOnlyList<(string Label, string Value)> rows, string label) => rows.Single(r => r.Label == label).Value;

    static PreviewResult P(bool free = false, bool freeReset = false, int respec = 40) =>
        new(1, false, false, ["2 node(s) do not exist in this version of the Atlas.", "The tree needs 120 points; 115 are available."],
            112, 64, 40, 115, 120, [65535, 9], [123], respec, respec * 2000L, true, true, freeReset, free, true, "t");

    [Fact]
    public void Rows_NothingYet_AllDashes()
    {
        var rows = PreviewRows.Build(null, null);
        Assert.Equal("—", Row(rows, "Source"));
        Assert.Equal("—", Row(rows, "Imported"));
        Assert.Equal("—", Row(rows, "Points"));
        Assert.Equal("—", Row(rows, "Cost"));
        Assert.Equal("—", Row(rows, "Problems"));
    }

    [Fact]
    public void Rows_FullPreview()
    {
        var link = new AtlasLink(AtlasLinkSource.PoeNinja, "covens", 6, [1, 2], 1);
        var rows = PreviewRows.Build(link, P());
        Assert.Equal("poe.ninja · covens", Row(rows, "Source"));
        Assert.Equal("112 nodes", Row(rows, "Imported"));
        Assert.Equal("120 needed, 115 available", Row(rows, "Points"));
        Assert.Equal("64 added, 40 removed", Row(rows, "Changes"));
        Assert.Equal("40 respec or 80,000 gold", Row(rows, "Cost"));
        Assert.Equal("2 - see the status", Row(rows, "Problems"));
        Assert.Equal("65535, 9", Row(rows, "Unknown"));
        Assert.Equal("123", Row(rows, "Cut off"));
        Assert.Equal("masteries are not imported", Row(rows, "Note"));
        Assert.Equal(9, rows.Count);
    }

    [Fact]
    public void Rows_LinkWithoutLeague()
    {
        var link = new AtlasLink(AtlasLinkSource.BareCode, null, 6, [1], 0);
        var rows = PreviewRows.Build(link, null);
        Assert.Equal("tree code", Row(rows, "Source"));
        Assert.DoesNotContain(rows, r => r.Label == "Note");
    }

    [Theory]
    [InlineData(true, false, 40, "free (server setting)")]
    [InlineData(false, true, 40, "covered by your free reset")]
    [InlineData(false, false, 0, "none")]
    public void Rows_CostVariants(bool free, bool freeReset, int respec, string expected) =>
        Assert.Equal(expected, Row(PreviewRows.Build(null, P(free, freeReset, respec)), "Cost"));

    [Fact]
    public void Rows_NoProblems_SaysNone()
    {
        var ok = P() with { Errors = [], Unknown = [], Unreachable = [], CanApply = true };
        var rows = PreviewRows.Build(null, ok);
        Assert.Equal("none", Row(rows, "Problems"));
        Assert.DoesNotContain(rows, r => r.Label is "Unknown" or "Cut off");
    }

    [Fact]
    public void Rows_LongValues_FitOneLine()
    {
        ushort[] many = [.. Enumerable.Range(1, 30).Select(i => (ushort)(1000 + i))];
        var p = new PreviewResult(0, false, false, [new string('x', 120)], 10, 0, 0, 0, 0, many, many, 0, 0, true, true,
            false, false, true, "t");
        var rows = PreviewRows.Build(null, p);
        Assert.All(rows, r => Assert.True(r.Value.Length <= PreviewRows.MaxValueLength, r.Value));
        Assert.Equal("1001, 1002, 1003 (+27)", Row(rows, "Unknown"));
    }
}
