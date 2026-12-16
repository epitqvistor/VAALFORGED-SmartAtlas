using Xunit;

namespace SmartAtlas.Tests;

/// <summary>Enter in the name box. LECE 1.8.0 reports every key-down, so holding Enter reports it again and again.</summary>
public class SubmitNameTests
{
    static SmartAtlasFlow Flow(params string[] saved)
    {
        var flow = new SmartAtlasFlow();
        flow.OnSavedList(new SavedTreeList(true, "", [.. saved.Select((n, i) => new SavedTree($"{i}", n, 0, [1], i))]));
        return flow;
    }

    [Fact]
    public void NewName_IsSavedOnce_WhileEnterIsHeld()
    {
        SmartAtlasFlow flow = Flow();
        Assert.Equal("Abyss", flow.SubmitName(" Abyss ", 0));
        // The box is cleared after a save: a repeat finds it blank and must not save an unnamed copy.
        for (long t = 500; t < 5000; t += 30) Assert.Null(flow.SubmitName("", t));
    }

    [Fact]
    public void NewName_IsSavedOnce_WhileEnterIsHeld_EvenIfTheBoxKeepsItsText()
    {
        SmartAtlasFlow flow = Flow();
        Assert.Equal("Abyss", flow.SubmitName("Abyss", 0));
        for (long t = 1000; t < 5000; t += 30) Assert.Null(flow.SubmitName("Abyss", t));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("\"\"")]
    public void BlankName_IsNotSaved(string? typed) => Assert.Null(Flow().SubmitName(typed, 0));

    [Theory]
    [InlineData("Abyss")]
    [InlineData("aBYSS ")]
    public void NameInUse_IsNotReplaced_HoweverOftenEnterIsPressed(string typed)
    {
        SmartAtlasFlow flow = Flow("Breach", "Abyss");
        Assert.Null(flow.SubmitName(typed, 0));
        Assert.Contains("\"Abyss\"", flow.SavedStatus);
        Assert.Contains("Save", flow.SavedStatus);
        Assert.False(flow.SavedOk);
        Assert.Null(flow.SubmitName(typed, 10_000));
    }

    [Fact]
    public void BeforeTheListArrives_NothingIsSaved()
    {
        var flow = new SmartAtlasFlow();
        Assert.Null(flow.SubmitName("Abyss", 0));
        Assert.False(flow.SavedOk);
        flow.OnSavedList(new SavedTreeList(true, "", []));
        Assert.Equal("Abyss", flow.SubmitName("Abyss", 5000));
    }

    [Fact]
    public void AnotherName_IsSavedAtOnce()
    {
        SmartAtlasFlow flow = Flow("Abyss");
        Assert.Null(flow.SubmitName("Abyss", 0));
        Assert.Equal("Abyss 2", flow.SubmitName("Abyss 2", 400));
    }

    /// <summary>The server may refuse a save (an empty Atlas): the same name can be tried again after a moment.</summary>
    [Fact]
    public void SameName_CanBeTriedAgain_OnceEnterWasReleased()
    {
        SmartAtlasFlow flow = Flow();
        Assert.Equal("Abyss", flow.SubmitName("Abyss", 0));
        Assert.Equal("Abyss", flow.SubmitName("Abyss", SmartAtlasFlow.EnterRepeatMs + 1));
    }
}
