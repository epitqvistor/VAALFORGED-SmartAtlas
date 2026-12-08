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
        var rows = PreviewRows.Build(null, null, 0);
        Assert.Equal("—", Row(rows, "Source"));
        Assert.Equal("Atlas 1", Row(rows, "Destination"));
        Assert.Equal("—", Row(rows, "Imported nodes"));
        Assert.Equal("—", Row(rows, "Points"));
        Assert.Equal("—", Row(rows, "Respec cost"));
        Assert.Equal("—", Row(rows, "Problems"));
    }

    [Fact]
    public void Rows_FullPreview()
    {
        var link = new AtlasLink(AtlasLinkSource.PoeNinja, "covens", 6, [1, 2], 1);
        var rows = PreviewRows.Build(link, P(), 1);
        Assert.Equal("poe.ninja · league \"covens\" · code v6", Row(rows, "Source"));
        Assert.Equal("Atlas 2", Row(rows, "Destination"));
        Assert.Equal("112", Row(rows, "Imported nodes"));
        Assert.Equal("120 required / 115 available", Row(rows, "Points"));
        Assert.Equal("64", Row(rows, "To allocate"));
        Assert.Equal("40", Row(rows, "To remove"));
        Assert.Equal("40 respec point(s) (or 80,000 gold)", Row(rows, "Respec cost"));
        Assert.Equal("2 node(s) do not exist in this version of the Atlas. (+1 more)", Row(rows, "Problems"));
        Assert.Equal("unknown 65535, 9 · unreachable 123", Row(rows, "Node ids"));
        Assert.Equal("The link's mastery section is not used by the 3.29 Atlas.", Row(rows, "Note"));
    }

    [Fact]
    public void Rows_LinkWithoutLeague_ShowsDash()
    {
        var link = new AtlasLink(AtlasLinkSource.BareCode, null, 6, [1], 0);
        var rows = PreviewRows.Build(link, null, 2);
        Assert.Equal("tree code · league — · code v6", Row(rows, "Source"));
        Assert.DoesNotContain(rows, r => r.Label == "Note");
    }

    [Theory]
    [InlineData(true, false, 40, "free (server setting)")]
    [InlineData(false, true, 40, "covered by your free reset")]
    [InlineData(false, false, 0, "none")]
    public void Rows_CostVariants(bool free, bool freeReset, int respec, string expected) =>
        Assert.Equal(expected, Row(PreviewRows.Build(null, P(free, freeReset, respec), 1), "Respec cost"));

    [Fact]
    public void Rows_NoProblems_SaysNone()
    {
        var ok = P() with { Errors = [], Unknown = [], Unreachable = [], CanApply = true };
        var rows = PreviewRows.Build(null, ok, 1);
        Assert.Equal("none", Row(rows, "Problems"));
        Assert.Equal("—", Row(rows, "Node ids"));
    }

    [Fact]
    public void Rows_LongValues_FitOneLine()
    {
        ushort[] many = [.. Enumerable.Range(1, 30).Select(i => (ushort)(1000 + i))];
        var p = new PreviewResult(0, false, false, [new string('x', 120)], 10, 0, 0, 0, 0, many, many, 0, 0, true, true,
            false, false, true, "t");
        var rows = PreviewRows.Build(null, p, 0);
        Assert.True(Row(rows, "Problems").Length <= PreviewRows.MaxValueLength, Row(rows, "Problems"));
        Assert.True(Row(rows, "Node ids").Length <= PreviewRows.MaxValueLength, Row(rows, "Node ids"));
        Assert.StartsWith("unknown 1001, 1002, 1003, 1004 (+26 more)", Row(rows, "Node ids"));
    }
}
