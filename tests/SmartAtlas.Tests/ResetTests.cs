using Xunit;
using static SmartAtlas.Tests.TestGraph;

namespace SmartAtlas.Tests;

/// <summary>Resetting the target Atlas to an empty tree: an import of no nodes, previewed, priced and confirmed like any.</summary>
public class ResetTests
{
    static readonly AtlasGraphView G = Build();

    [Fact]
    public void Plan_EmptyImport_IsAReset_RemovingEverything()
    {
        ImportPlan p = ImportPlanner.Plan(G, Request([A, B], []));
        Assert.True(p.CanApply, string.Join(" ", p.Errors));
        Assert.Empty(p.Target);
        Assert.Empty(p.ToAllocate);
        Assert.Equal(new ushort[] { A, B }, p.ToRemove);
    }

    [Fact]
    public void Plan_Reset_OfALockedAtlas_StillRefused()
    {
        Assert.Contains("Atlas 2 is locked.", ImportPlanner.Plan(G, Request([], [], preset: 1, unlocked: false)).Errors);
    }

    [Fact]
    public void Plan_Reset_OfAnEmptyAtlas_IsANoOp()
    {
        ImportPlan p = ImportPlanner.Plan(G, Request([], []));
        Assert.True(p.CanApply);
        Assert.True(p.IsNoOp);
    }

    [Fact]
    public void Flow_BeginReset_PreviewsAnEmptyTree()
    {
        var f = new SmartAtlasFlow();
        PreviewRequest? r = f.BeginReset(2);
        Assert.NotNull(r);
        Assert.Equal(2, r!.Preset);
        Assert.Empty(r.Nodes);
        Assert.Equal("Reset", r.Source);
        Assert.True(f.IsReset);
        Assert.Equal("Reset Atlas 3 to an empty tree", f.LinkDisplay);
        Assert.Equal(FlowState.Importing, f.State);
    }

    [Fact]
    public void Flow_Reset_FollowsTheTargetAndEndsOnPaste()
    {
        var f = new SmartAtlasFlow();
        f.BeginReset(0);
        f.OnPreview(new PreviewResult(0, true, false, [], 0, 0, 5, 10, 0, [], [], 5, 10000, true, true, false, false, true, "t"));
        PreviewRequest? again = f.SelectPreset(1);
        Assert.Empty(again!.Nodes);
        Assert.Equal("Reset Atlas 2 to an empty tree", f.LinkDisplay);
        f.OnPreview(new PreviewResult(1, true, false, [], 0, 0, 5, 10, 0, [], [], 5, 10000, true, true, false, false, true, "t"));
        f.BeginImport("not a link", 1);
        Assert.False(f.IsReset);
    }

    [Fact]
    public void Rows_Reset_NamedAsSource()
    {
        var link = new AtlasLink(AtlasLinkSource.Reset, null, 0, [], 0);
        Assert.Equal("reset to an empty tree", PreviewRows.Build(link, null, 0)[0].Value);
    }
}
