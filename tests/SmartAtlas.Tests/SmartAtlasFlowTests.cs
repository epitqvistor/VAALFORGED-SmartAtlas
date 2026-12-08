using Xunit;

namespace SmartAtlas.Tests;

public class SmartAtlasFlowTests
{
    // A real poe.ninja link (Fixtures/links.json, allflame), 139 ids in the header.
    const string Link = "https://poe.ninja/poe1/atlas-trees/allflame/tree/AAAABgAAiwAbALoIPwqqCwoLcQzgDr4O0xJIFbEXFBfLG04cQh2lH1QfZijQKYcqwCvXLos3_DhvOY46Rjr0QYxDqUfPSl9Oi1GCU2FVlFe9WTxazlvzXipef2AhY7VlfWa1aEBp1WwPb39xC3F1caB1J3Y6dsJ3UXd5d5t5w3oIewp9E30-f6SA8IKgg5SGWYhtixiP1JHEkiySnZQZlLCXJJ1enYedsaBdodGi3qeCqC-qrqusruevwbDEsfuyJrRZtIa1fbX9uYC6X7squ-u8qL7Xv2DDTcX-xjPG0Mecx7PHvcw1zpHPDs8e0STUh9VE2r3ip-K74zfjcOWP5k_qjerK637s5e0D9Az1TPfk-Q76svra-8H9yf7eAAA#i=0";

    static PreviewResult Ready(int preset, string token = "tok") =>
        new(preset, true, false, [], 138, 100, 20, 140, 138, [], [], 20, 40000, true, true, false, false, true, token);

    static PreviewResult Broken(int preset, bool allowed = true) =>
        new(preset, false, false, ["2 node(s) do not exist in this version of the Atlas."], 138, 98, 20, 140, 136,
            [65535, 9], [], 20, 40000, true, true, false, false, allowed, "tok");

    [Fact]
    public void Flow_StartsIdle()
    {
        var f = new SmartAtlasFlow();
        Assert.Equal(FlowState.Idle, f.State);
        Assert.Equal("Waiting for an Atlas URL.", f.Status);
        Assert.Equal(0, f.TargetPreset);
        Assert.True(f.CanImport);
        Assert.False(f.CanApply);
    }

    [Fact]
    public void Flow_Import_ThenPreview_ThenApply_Success()
    {
        var f = new SmartAtlasFlow();
        PreviewRequest? req = f.BeginImport(Link, 0);
        Assert.NotNull(req);
        Assert.Equal(FlowState.Importing, f.State);
        Assert.Equal("Reading and validating the imported tree.", f.Status);
        Assert.Equal("PoeNinja", req!.Source);
        Assert.Equal("allflame", req.League);
        Assert.False(req.ValidPartOnly);

        f.OnPreview(Ready(0));
        Assert.Equal(FlowState.PreviewReady, f.State);
        Assert.Equal("The tree is valid and ready to apply.", f.Status);
        Assert.True(f.CanApply);

        ApplyRequest? apply = f.BeginApply(PaymentKind.Gold);
        Assert.NotNull(apply);
        Assert.Equal(FlowState.Applying, f.State);
        Assert.Equal("Configuring Atlas 1.", f.Status);
        Assert.Equal("tok", apply!.Token);
        Assert.Equal(PaymentKind.Gold, apply.Payment);
        Assert.Equal(req.Nodes, apply.Nodes);

        f.OnApply(new ApplyResult(0, true, true, "Atlas 1 imported.", 100, 20));
        Assert.Equal(FlowState.Success, f.State);
        Assert.Equal("Atlas 1 successfully configured.", f.Status);
    }

    [Fact]
    public void Flow_DoubleImport_Ignored()
    {
        var f = new SmartAtlasFlow();
        Assert.NotNull(f.BeginImport(Link, 0));
        Assert.False(f.CanImport);
        Assert.Null(f.BeginImport(Link, 0));
        Assert.Equal(FlowState.Importing, f.State);
    }

    [Fact]
    public void Flow_DoubleApply_Ignored()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.OnPreview(Ready(0));
        Assert.NotNull(f.BeginApply(PaymentKind.RespecPoints));
        Assert.Null(f.BeginApply(PaymentKind.RespecPoints));
        Assert.Null(f.BeginImport(Link, 0));
        f.Clear();
        Assert.Equal(FlowState.Applying, f.State);
    }

    [Fact]
    public void Flow_InvalidLink_ErrorWithDecoderMessage()
    {
        var f = new SmartAtlasFlow();
        Assert.Null(f.BeginImport("https://example.com/whatever", 0));
        Assert.Equal(FlowState.Error, f.State);
        Assert.Equal(AtlasLinkDecoder.ErrorNotALink, f.Status);
        Assert.Null(f.BeginImport("   ", 0));
        Assert.Equal(AtlasLinkDecoder.ErrorEmpty, f.Status);
    }

    [Fact]
    public void Flow_ApplyDisabledWhenPreviewHasErrors()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.OnPreview(Broken(0));
        Assert.Equal(FlowState.PreviewReady, f.State);
        Assert.Equal("2 node(s) do not exist in this version of the Atlas.", f.Status);
        Assert.False(f.CanApply);
        Assert.Null(f.BeginApply(PaymentKind.RespecPoints));
    }

    [Fact]
    public void Flow_ValidPartOnlyWhenAllowedAndNeeded()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.OnPreview(Ready(0));
        Assert.False(f.CanApplyValidPart);

        f.Clear();
        f.BeginImport(Link, 0);
        f.OnPreview(Broken(0, allowed: false));
        Assert.False(f.CanApplyValidPart);
        Assert.Null(f.BeginValidPartPreview());

        f.Clear();
        f.BeginImport(Link, 0);
        f.OnPreview(Broken(0));
        Assert.True(f.CanApplyValidPart);
        PreviewRequest? part = f.BeginValidPartPreview();
        Assert.True(part!.ValidPartOnly);
        Assert.Equal(FlowState.Importing, f.State);

        f.OnPreview(Ready(0, "tok2"));
        Assert.True(f.ValidPartOnly);
        Assert.False(f.CanApplyValidPart);
        ApplyRequest? apply = f.BeginApply(PaymentKind.RespecPoints);
        Assert.True(apply!.ValidPartOnly);
        Assert.Equal("tok2", apply.Token);
    }

    [Fact]
    public void Flow_SelectOtherPreset_PreviewsTheSameTreeAgain()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.OnPreview(Ready(0));
        PreviewRequest? again = f.SelectPreset(2);
        Assert.NotNull(again);
        Assert.Equal(2, again!.Preset);
        Assert.Equal(FlowState.Importing, f.State);
        Assert.Null(f.Preview);
        Assert.Equal(2, f.TargetPreset);
        Assert.False(f.CanApply);
    }

    [Fact]
    public void Flow_SelectPreset_WithoutATree_JustSelects()
    {
        var f = new SmartAtlasFlow();
        Assert.Null(f.SelectPreset(1));
        Assert.Equal(FlowState.Idle, f.State);
        Assert.Equal(1, f.TargetPreset);
    }

    [Fact]
    public void Flow_Atlas2Selected_RequestsCarryPreset1()
    {
        var f = new SmartAtlasFlow();
        f.SelectPreset(1);
        PreviewRequest? req = f.BeginImport(Link, f.TargetPreset);
        Assert.Equal(1, req!.Preset);
        f.OnPreview(Ready(1));
        Assert.Equal(1, f.BeginApply(PaymentKind.RespecPoints)!.Preset);
        Assert.Equal("Configuring Atlas 2.", f.Status);
    }

    [Fact]
    public void Flow_StalePreviewForOtherPreset_Ignored()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 1);
        f.OnPreview(Ready(0));
        Assert.Equal(FlowState.Importing, f.State);
    }

    [Fact]
    public void Flow_ApplyFailure_ShowsServerMessage()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.OnPreview(Ready(0));
        f.BeginApply(PaymentKind.RespecPoints);
        f.OnApply(new ApplyResult(0, false, false, "You need 20 Atlas respec point(s); you have 3.", 0, 0));
        Assert.Equal(FlowState.Error, f.State);
        Assert.Equal("You need 20 Atlas respec point(s); you have 3.", f.Status);
        Assert.True(f.CanImport);
    }

    [Fact]
    public void Flow_SavedButNotVerified_IsError()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.OnPreview(Ready(0));
        f.BeginApply(PaymentKind.RespecPoints);
        f.OnApply(new ApplyResult(0, true, false, "Atlas 1 was saved, but the saved tree could not be confirmed.", 100, 20));
        Assert.Equal(FlowState.Error, f.State);
        Assert.StartsWith("Atlas 1 was saved", f.Status);
    }

    [Fact]
    public void Flow_NoOpPreview_CannotApply()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.OnPreview(Ready(0) with { IsNoOp = true, ToAllocate = 0, ToRemove = 0 });
        Assert.False(f.CanApply);
        Assert.Equal("Atlas 1 already matches this tree.", f.Status);
    }

    [Fact]
    public void Flow_NoAnswer_TimesOut()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.Tick(14f);
        Assert.Equal(FlowState.Importing, f.State);
        f.Tick(2f);
        Assert.Equal(FlowState.Error, f.State);
        Assert.Equal(SmartAtlasFlow.StatusNoAnswerPreview, f.Status);
        f.OnPreview(Ready(0));
        Assert.Equal(FlowState.Error, f.State);

        f.BeginImport(Link, 0);
        f.OnPreview(Ready(0));
        f.BeginApply(PaymentKind.RespecPoints);
        f.Tick(16f);
        Assert.Equal(SmartAtlasFlow.StatusNoAnswerApply, f.Status);
    }

    [Fact]
    public void Flow_Tick_RestartsPerRequest()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport(Link, 0);
        f.Tick(10f);
        f.OnPreview(Ready(0));
        f.BeginApply(PaymentKind.RespecPoints);
        f.Tick(10f);
        Assert.Equal(FlowState.Applying, f.State);
    }
}
