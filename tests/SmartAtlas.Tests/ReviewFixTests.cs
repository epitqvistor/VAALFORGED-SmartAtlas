using Xunit;
using static SmartAtlas.Tests.TestGraph;

namespace SmartAtlas.Tests;

/// <summary>Fixes from the final review: each test failed before its fix.</summary>
public class ReviewFixTests
{
    static readonly AtlasGraphView G = Build();
    static ImportPlan Plan(PlanRequest r) => ImportPlanner.Plan(G, r);

    // 1. The cost the player confirmed is part of the token.
    [Fact]
    public void Token_ChangesWhenCostChanges()
    {
        var paid = new CostQuote(2, 2, 4000, false, false, true, true);
        var reset = new CostQuote(2, 0, 0, true, false, true, true);
        var free = new CostQuote(2, 0, 0, false, true, true, true);
        ushort[] preset = [A, B];
        Assert.NotEqual(ImportPlanner.Token(preset, paid), ImportPlanner.Token(preset, reset));
        Assert.NotEqual(ImportPlanner.Token(preset, reset), ImportPlanner.Token(preset, free));
        Assert.Equal(ImportPlanner.Token(preset, paid), ImportPlanner.Token([B, A], paid with { CanPayGold = false }));
    }

    // 2. An import nobody can pay for is not "ready".
    [Fact]
    public void Preview_Unaffordable_IsAnError()
    {
        ImportPlan p = Plan(Request([A, B], [A]));
        CostQuote q = ImportPlanner.Quote(G, p, [A, B], 0, 100, 2000, false, false);
        PreviewResult r = SmartAtlasJson.ToPreview(p, q, 1, true, "t");
        Assert.False(r.CanApply);
        Assert.Contains("Not enough Atlas respec points (1 needed, 0 held) or gold (2,000 needed, 100 held).", r.Errors);
    }

    [Fact]
    public void Preview_AffordableEitherWay_StaysReady()
    {
        ImportPlan p = Plan(Request([A, B], [A]));
        Assert.True(SmartAtlasJson.ToPreview(p, ImportPlanner.Quote(G, p, [A, B], 0, 2000, 2000, false, false), 1, true, "t").CanApply);
        Assert.True(SmartAtlasJson.ToPreview(p, ImportPlanner.Quote(G, p, [A, B], 1, 0, 2000, false, false), 1, true, "t").CanApply);
    }

    // 3. Official links with a version segment, and the non-fullscreen path.
    [Theory]
    [InlineData("https://www.pathofexile.com/fullscreen-atlas-skill-tree/3.24.0/")]
    [InlineData("https://www.pathofexile.com/atlas-skill-tree/")]
    [InlineData("https://www.pathofexile.com/atlas-skill-tree/3.29.0/")]
    public void Decode_OfficialVariants(string prefix)
    {
        byte[] code = [0, 0, 0, 6, 0, 0, 2, 0, 1, 0, 2, 0, 0];
        string b64 = Convert.ToBase64String(code).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Assert.True(AtlasLinkDecoder.TryDecode(prefix + b64, out AtlasLink? link, out string? error), error);
        Assert.Equal(AtlasLinkSource.Official, link!.Source);
        Assert.Equal(new ushort[] { 1, 2 }, link.Nodes);
    }

    // 4. The decisions of Apply, as pure code.
    [Fact]
    public void NextPresets_Atlas2_NeverTouches1And3()
    {
        IReadOnlyList<ushort>[] before = [[5, 4], [1, 2], [9]];
        var next = ImportPlanner.NextPresets(before, 1, [3, 1, 3]);
        Assert.Equal(new ushort[] { 5, 4 }, next[0]);
        Assert.Equal(new ushort[] { 1, 3 }, next[1]);
        Assert.Equal(new ushort[] { 9 }, next[2]);
    }

    [Fact]
    public void Decide_FreeModeOrFreeReset_PaysNothing()
    {
        ImportPlan p = Plan(Request([A, B], [A]));
        var free = ImportPlanner.Decide(p, new CostQuote(1, 0, 0, false, true, true, true), PaymentKind.Gold, false, 0, 0, 2000);
        Assert.Equal((false, false, false, (string?)null), (free.PayRespec, free.PayGold, free.SpendFreeReset, free.Error));
        var reset = ImportPlanner.Decide(p, new CostQuote(1, 0, 0, true, false, true, true), PaymentKind.Gold, true, 0, 0, 2000);
        Assert.Equal((false, false, true, (string?)null), (reset.PayRespec, reset.PayGold, reset.SpendFreeReset, reset.Error));
    }

    [Fact]
    public void Decide_AllocationSpendsFreeReset_LikeTheGame()
    {
        ImportPlan p = Plan(Request([A], [A, B]));
        var d = ImportPlanner.Decide(p, new CostQuote(0, 0, 0, true, false, true, true), PaymentKind.RespecPoints, true, 0, 0, 2000);
        Assert.True(d.SpendFreeReset);
        Assert.Null(d.Error);
        var none = ImportPlanner.Decide(p, new CostQuote(0, 0, 0, false, false, true, true), PaymentKind.RespecPoints, false, 0, 0, 2000);
        Assert.False(none.SpendFreeReset);
    }

    [Fact]
    public void Decide_PaysWithTheChosenKind_OrRefuses()
    {
        ImportPlan p = Plan(Request([A, B], [A]));
        var quote = new CostQuote(1, 1, 2000, false, false, true, true);
        var respec = ImportPlanner.Decide(p, quote, PaymentKind.RespecPoints, false, 1, 0, 2000);
        Assert.Equal((true, false), (respec.PayRespec, respec.PayGold));
        var gold = ImportPlanner.Decide(p, quote, PaymentKind.Gold, false, 0, 2000, 2000);
        Assert.Equal((false, true), (gold.PayRespec, gold.PayGold));
        Assert.Equal("You need 1 Atlas respec point(s); you have 0.", ImportPlanner.Decide(p, quote, PaymentKind.RespecPoints, false, 0, 9999, 2000).Error);
        Assert.Equal("You need 2000 gold; you have 1999.", ImportPlanner.Decide(p, quote, PaymentKind.Gold, false, 9, 1999, 2000).Error);
    }

    // 5. "Imported nodes" counts distinct ids without the start node.
    [Fact]
    public void ImportedCount_SkipsStartAndDuplicates() =>
        Assert.Equal(2, ImportPlanner.ImportedCount(G, [S, A, B, A]));
}
