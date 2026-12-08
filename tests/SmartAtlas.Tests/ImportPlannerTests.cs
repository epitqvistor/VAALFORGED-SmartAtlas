using Xunit;
using static SmartAtlas.Tests.TestGraph;

namespace SmartAtlas.Tests;

public class ImportPlannerTests
{
    static readonly AtlasGraphView G = Build();

    static ImportPlan Plan(PlanRequest r) => ImportPlanner.Plan(G, r);

    [Fact]
    public void Plan_ValidTree_ComputesDiff()
    {
        ImportPlan p = Plan(Request([A, P], [S, A, B, C]));
        Assert.True(p.CanApply);
        Assert.Equal(new ushort[] { A, B, C }, p.Target.Order());
        Assert.Equal(new ushort[] { B, C }, p.ToAllocate.Order());
        Assert.Equal(new ushort[] { P }, p.ToRemove);
        Assert.Equal(3, p.PointsRequired);
        Assert.Equal(10, p.PointsAvailable);
        Assert.False(p.IsNoOp);
    }

    [Fact]
    public void Plan_SameTree_IsNoOp()
    {
        ImportPlan p = Plan(Request([A, B], [S, B, A]));
        Assert.True(p.CanApply);
        Assert.True(p.IsNoOp);
        CostQuote q = ImportPlanner.Quote(G, p, [A, B], 0, 0, 2000, false, false);
        Assert.Equal(0, q.PaidRemovals);
        Assert.Equal(0, q.RespecPointsNeeded);
        Assert.Equal(0, q.GoldNeeded);
    }

    [Fact]
    public void Plan_IgnoresStartNode()
    {
        ImportPlan p = Plan(Request([], [S, A]));
        Assert.Equal(new ushort[] { A }, p.Target);
        Assert.Equal(1, p.PointsRequired);
    }

    [Fact]
    public void Plan_UnknownNodes_RefusedUnlessValidPart()
    {
        ImportPlan full = Plan(Request([], [A, X]));
        Assert.False(full.CanApply);
        Assert.Equal(new ushort[] { X }, full.Unknown);
        Assert.Contains("1 node(s) do not exist in this version of the Atlas.", full.Errors);

        ImportPlan part = Plan(Request([], [A, X], validPart: true));
        Assert.True(part.CanApply);
        Assert.Equal(new ushort[] { A }, part.Target);
        Assert.Equal(new ushort[] { X }, part.Unknown);
    }

    [Fact]
    public void Plan_IconOnlyNode_IsUnknown()
    {
        ImportPlan p = Plan(Request([], [A, J]));
        Assert.Equal(new ushort[] { J }, p.Unknown);
        Assert.False(p.CanApply);
    }

    [Fact]
    public void Plan_UnreachableNodes_RefusedUnlessValidPart()
    {
        ImportPlan full = Plan(Request([], [A, C, E]));
        Assert.False(full.CanApply);
        Assert.Equal(new ushort[] { C, E }, full.Unreachable.Order());
        Assert.Contains("2 node(s) are not connected to the start.", full.Errors);

        ImportPlan part = Plan(Request([], [A, C, E], validPart: true));
        Assert.True(part.CanApply);
        Assert.Equal(new ushort[] { A }, part.Target);
    }

    [Fact]
    public void Plan_ValidPart_DropsNodesOnlyReachableThroughDropped()
    {
        // B is replaced by an unknown id in the link: C and D hang off it and must go too.
        ImportPlan p = Plan(Request([], [A, X, C, D], validPart: true));
        Assert.Equal(new ushort[] { A }, p.Target);
        Assert.Equal(new ushort[] { X }, p.Unknown);
        Assert.Equal(new ushort[] { C, D }, p.Unreachable.Order());
        Assert.True(p.CanApply);
    }

    [Fact]
    public void Plan_BudgetUsesTargetPlusExtraSpent()
    {
        ImportPlan p = Plan(Request([], [A, B, C], points: 4, extraSpent: 2));
        Assert.Equal(5, p.PointsRequired);
        Assert.Equal(4, p.PointsAvailable);
        Assert.Empty(p.Errors);
        Assert.Equal(new ushort[] { A, B }, p.Target);
        Assert.Equal(new ushort[] { C }, p.SkippedForPoints);
    }

    [Fact]
    public void Plan_BudgetCountsGrantedPointsOfTarget()
    {
        // Current tree holds P (+1 point); the target drops it, so only the base points count.
        ImportPlan withoutP = Plan(Request([A, P], [A, B, C], points: 2));
        Assert.Equal(2, withoutP.PointsAvailable);
        Assert.Equal(new ushort[] { C }, withoutP.SkippedForPoints);

        ImportPlan withP = Plan(Request([], [A, P, B], points: 2));
        Assert.Equal(3, withP.PointsAvailable);
        Assert.True(withP.CanApply);
    }

    [Fact]
    public void Plan_LockedPreset_Refused()
    {
        ImportPlan p = Plan(Request([], [A], preset: 2, unlocked: false));
        Assert.Contains("Atlas 3 is locked.", p.Errors);
    }

    [Theory]
    [InlineData(-1, "Atlas 0 does not exist.")]
    [InlineData(3, "Atlas 4 does not exist.")]
    public void Plan_PresetOutOfRange_Refused(int preset, string error)
    {
        Assert.Contains(error, Plan(Request([], [A], preset: preset)).Errors);
    }

    [Fact]
    public void Plan_LeavesAtlasIIEmpty_Refused()
    {
        ImportPlan p = Plan(Request([A], [X], preset: 1, validPart: true));
        Assert.Empty(p.Target);
        Assert.Contains("Atlas 2 would be left empty.", p.Errors);
    }

    [Fact]
    public void Plan_ValidPartLeavesNothing_RefusedOnAtlasI()
    {
        Assert.Contains("Atlas 1 would be left empty.", Plan(Request([A], [X], validPart: true)).Errors);
    }

    [Fact]
    public void Plan_TooManyNodes_Refused()
    {
        Assert.Contains("The link has more than 3 nodes.", Plan(Request([], [A, B, C, D], maxNodes: 3)).Errors);
    }

    [Fact]
    public void Plan_Preset2_CarriesOnlyItsOwnPreset()
    {
        ImportPlan p = Plan(Request([A], [A, B], preset: 1));
        Assert.Equal(1, p.Preset);
        Assert.Equal(new ushort[] { B }, p.ToAllocate);
    }

    [Fact]
    public void Quote_PaidRemovalsExcludeStale()
    {
        // Current: A, B and a cut-off D (not reached: C missing) and X (off the graph). Target: A.
        ImportPlan p = Plan(Request([A, B, D, X], [A]));
        CostQuote q = ImportPlanner.Quote(G, p, [A, B, D, X], 5, 10_000, 2000, false, false);
        Assert.Equal(1, q.PaidRemovals);
        Assert.Equal(1, q.RespecPointsNeeded);
        Assert.Equal(2000, q.GoldNeeded);
    }

    [Fact]
    public void Quote_FreeResetCoversAll()
    {
        ImportPlan p = Plan(Request([A, B], [A]));
        CostQuote q = ImportPlanner.Quote(G, p, [A, B], 0, 0, 2000, true, false);
        Assert.True(q.CoveredByFreeReset);
        Assert.Equal(0, q.RespecPointsNeeded);
        Assert.Equal(0, q.GoldNeeded);
        Assert.True(q.CanPayRespec);
        Assert.True(q.CanPayGold);
    }

    [Fact]
    public void Quote_FreeMode_IsFree()
    {
        ImportPlan p = Plan(Request([A, B], [A]));
        CostQuote q = ImportPlanner.Quote(G, p, [A, B], 0, 0, 2000, false, true);
        Assert.True(q.Free);
        Assert.False(q.CoveredByFreeReset);
        Assert.Equal(0, q.GoldNeeded);
        Assert.True(q.CanPayRespec);
    }

    [Fact]
    public void Quote_CanPayFlags()
    {
        ImportPlan p = Plan(Request([A, B, C, D], [A]));
        CostQuote q = ImportPlanner.Quote(G, p, [A, B, C, D], 2, 8000, 2000, false, false);
        Assert.Equal(3, q.RespecPointsNeeded);
        Assert.False(q.CanPayRespec);
        Assert.Equal(6000, q.GoldNeeded);
        Assert.True(q.CanPayGold);
    }

    [Fact]
    public void Token_ChangesWhenPresetChanges()
    {
        Assert.NotEqual(ImportPlanner.Token([A, B]), ImportPlanner.Token([A, B, C]));
        Assert.Matches("^[0-9a-f]{16}$", ImportPlanner.Token([A]));
    }

    [Fact]
    public void Token_IgnoresOrder()
    {
        Assert.Equal(ImportPlanner.Token([A, B, C]), ImportPlanner.Token([C, A, B]));
    }
}
