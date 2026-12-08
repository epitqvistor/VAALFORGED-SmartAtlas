using System.Text.Json;
using Xunit;

namespace SmartAtlas.Tests;

public class AtlasLinkTests
{
    const ushort Start = 29045;

    public static IEnumerable<object[]> RealLinks()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "links.json")));
        foreach (JsonElement link in doc.RootElement.GetProperty("links").EnumerateArray())
            yield return [link.GetProperty("url").GetString()!, link.GetProperty("league").GetString()!,
                link.GetProperty("headerNodeCount").GetInt32(), link.GetProperty("masteries").GetInt32()];
    }

    static string Code(params byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    static readonly byte[] V6Two = [0, 0, 0, 6, 0, 0, 2, 0x12, 0x34, 0x01, 0x02, 0, 0];

    static AtlasLink Decode(string text)
    {
        Assert.True(AtlasLinkDecoder.TryDecode(text, out AtlasLink? link, out string? error), error);
        Assert.Null(error);
        return link!;
    }

    static string Fails(string? text)
    {
        Assert.False(AtlasLinkDecoder.TryDecode(text, out AtlasLink? link, out string? error));
        Assert.Null(link);
        return error!;
    }

    [Theory]
    [MemberData(nameof(RealLinks))]
    public void Decode_RealFixtures_MatchNodeCountShownOnPage(string url, string league, int headerNodeCount, int masteries)
    {
        AtlasLink link = Decode(url);
        Assert.Equal(AtlasLinkSource.PoeNinja, link.Source);
        Assert.Equal(league, link.League);
        Assert.Equal(6, link.EncodingVersion);
        Assert.Equal(headerNodeCount, link.Nodes.Count);
        Assert.Contains(Start, link.Nodes);
        Assert.Equal(masteries, link.ExtraSectionCount);
    }

    [Fact]
    public void Decode_OfficialV6_Synthetic()
    {
        AtlasLink link = Decode("https://www.pathofexile.com/fullscreen-atlas-skill-tree/" + Code(V6Two));
        Assert.Equal(AtlasLinkSource.Official, link.Source);
        Assert.Null(link.League);
        Assert.Equal(6, link.EncodingVersion);
        Assert.Equal(new ushort[] { 4660, 258 }, link.Nodes);
        Assert.Equal(0, link.ExtraSectionCount);
    }

    [Fact]
    public void Decode_BareCode()
    {
        AtlasLink link = Decode(Code(V6Two));
        Assert.Equal(AtlasLinkSource.BareCode, link.Source);
        Assert.Equal(new ushort[] { 4660, 258 }, link.Nodes);
    }

    [Fact]
    public void Decode_PoePlannerLittleEndian()
    {
        byte[] bytes = [0, 0, 0, 7, 0, 2, 0, 0x34, 0x12, 0x02, 0x01];
        AtlasLink link = Decode("https://poeplanner.com/atlas-tree/" + Code(bytes));
        Assert.Equal(AtlasLinkSource.PoePlanner, link.Source);
        Assert.Equal(new ushort[] { 4660, 258 }, link.Nodes);
    }

    [Theory]
    [InlineData("  https://poe.ninja/poe1/atlas-trees/x/tree/{0}  ")]
    [InlineData("https://poe.ninja/poe1/atlas-trees/x/tree/{0}/")]
    [InlineData("https://poe.ninja/poe1/atlas-trees/x/tree/{0}/full")]
    [InlineData("https://poe.ninja/poe1/atlas-trees/x/tree/{0}?x=1")]
    [InlineData("https://poe.ninja/poe1/atlas-trees/x/tree/{0}#search")]
    public void Decode_IgnoresDecorations(string format)
    {
        AtlasLink link = Decode(string.Format(System.Globalization.CultureInfo.InvariantCulture, format, Code(V6Two)));
        Assert.Equal(new ushort[] { 4660, 258 }, link.Nodes);
        Assert.Equal("x", link.League);
    }

    [Fact]
    public void Decode_NinjaLeagueParsed()
    {
        Assert.Equal("covenshc", Decode("https://poe.ninja/poe1/atlas-trees/covenshc/tree/" + Code(V6Two)).League);
    }

    [Fact]
    public void Decode_DeduplicatesAndDropsNothingElse()
    {
        byte[] bytes = [0, 0, 0, 6, 0, 0, 3, 0x12, 0x34, 0x01, 0x02, 0x12, 0x34, 0, 0];
        Assert.Equal(new ushort[] { 4660, 258 }, Decode(Code(bytes)).Nodes);
    }

    [Fact]
    public void Decode_MasterySectionCounted()
    {
        byte[] bytes = [0, 0, 0, 6, 0, 0, 2, 0x12, 0x34, 0x01, 0x02, 0, 1, 0xAA, 0xBB, 0xCC, 0xDD];
        AtlasLink link = Decode(Code(bytes));
        Assert.Equal(1, link.ExtraSectionCount);
        Assert.Equal(new ushort[] { 4660, 258 }, link.Nodes);
    }

    [Fact]
    public void Decode_Errors()
    {
        Assert.Equal("Paste an Atlas tree link.", Fails(null));
        Assert.Equal("Paste an Atlas tree link.", Fails("   "));
        Assert.Equal("This is not an Atlas tree link from poe.ninja, pathofexile.com or poeplanner.com.", Fails("https://example.com/x"));
        Assert.Equal("The tree code in this link is damaged.", Fails("https://poe.ninja/poe1/atlas-trees/x/tree/@@@@"));
        Assert.Equal("The tree code in this link is damaged.", Fails(Code(0, 0, 0, 6, 0, 0, 5, 0x12, 0x34)));
        Assert.Equal("Unsupported tree code version 99.", Fails(Code(0, 0, 0, 99, 0, 0, 1, 0x12, 0x34)));
    }

    [Fact]
    public void Decode_EmptyTree_IsError()
    {
        Assert.Equal("The link contains no Atlas nodes.", Fails(Code(0, 0, 0, 6, 0, 0, 0, 0, 0)));
    }
}
