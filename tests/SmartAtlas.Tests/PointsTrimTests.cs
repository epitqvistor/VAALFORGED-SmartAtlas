using System.Text.Json;
using Xunit;
using static SmartAtlas.Tests.TestGraph;

namespace SmartAtlas.Tests;

/// <summary>A tree bigger than the player's points is cut to what the points allow, nearest the start first.</summary>
public class PointsTrimTests
{
    static readonly AtlasGraphView G = Build();
    static readonly JsonSerializerOptions Client = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    [Fact]
    public void Plan_NotEnoughPoints_TakesNodesNearestTheStart()
    {
        ImportPlan p = ImportPlanner.Plan(G, Request([], [D, C, B, A], points: 2));
        Assert.True(p.CanApply, string.Join(" ", p.Errors));
        Assert.Equal(new ushort[] { A, B }, p.Target.Order());
        Assert.Equal(new ushort[] { C, D }, p.SkippedForPoints.Order());
        Assert.Equal(4, p.PointsRequired);
        Assert.Equal(2, p.PointsAvailable);
    }

    [Fact]
    public void Plan_GrantedPoints_OfTakenNodes_StretchTheBudget()
    {
        ImportPlan p = ImportPlanner.Plan(G, Request([], [A, P, B, C], points: 2));
        Assert.Equal(new ushort[] { A, B, P }, p.Target.Order());
        Assert.Equal(new ushort[] { C }, p.SkippedForPoints);
        Assert.Equal(3, p.PointsAvailable);
    }

    [Fact]
    public void Plan_EnoughPoints_SkipsNothing()
    {
        ImportPlan p = ImportPlanner.Plan(G, Request([], [A, B], points: 5));
        Assert.Empty(p.SkippedForPoints);
        Assert.Equal(2, p.Target.Count);
    }

    [Fact]
    public void Plan_NoPointsForEvenOneNode_StillRefused()
    {
        ImportPlan p = ImportPlanner.Plan(G, Request([], [A], points: 1, extraSpent: 1));
        Assert.Contains("The tree needs 2 points; 1 are available.", p.Errors);
        Assert.False(p.CanApply);
    }

    [Fact]
    public void Preview_CarriesTheLeftOutCount_ToTheClient()
    {
        ImportPlan p = ImportPlanner.Plan(G, Request([], [A, B, C, D], points: 2));
        CostQuote q = ImportPlanner.Quote(G, p, [], 0, 0, 2000, false, false);
        PreviewResult r = SmartAtlasJson.ToPreview(p, q, 4, true, "t");
        Assert.Equal(2, r.SkippedForPoints);
        PreviewResult back = JsonSerializer.Deserialize<PreviewResult>(SmartAtlasJson.Write(r), Client)!;
        Assert.Equal(2, back.SkippedForPoints);
    }

    [Fact]
    public void Rows_And_Status_SayWhatIsLeftOut()
    {
        var r = new PreviewResult(0, true, false, [], 4, 2, 0, 2, 4, [], [], 0, 0, true, true, false, false, true, "t", 2);
        var link = new AtlasLink(AtlasLinkSource.BareCode, null, 6, [A, B, C, D], 0);
        Assert.Equal("4 needed / 2 available: 2 node(s) left out", PreviewRows.Build(link, r, 0).First(x => x.Label == "Points").Value);

        var f = new SmartAtlasFlow();
        f.BeginReset(0);
        f.OnPreview(r);
        Assert.Equal("Not enough points: 2 node(s) of the tree will be left out.", f.Status);
        Assert.True(f.CanApply);
    }
}
