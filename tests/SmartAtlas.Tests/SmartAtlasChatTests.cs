using Xunit;

namespace SmartAtlas.Tests;

public class SmartAtlasChatTests
{
    static ChatCommand Parse(params string[] args)
    {
        Assert.True(SmartAtlasChat.TryParse(args, out ChatCommand? cmd, out string? error), error);
        return cmd!;
    }

    static string Fails(params string[] args)
    {
        Assert.False(SmartAtlasChat.TryParse(args, out ChatCommand? cmd, out string? error));
        Assert.Null(cmd);
        return error!;
    }

    [Fact]
    public void Chat_NoArgs_IsHelp() => Assert.Equal(ChatCommandKind.Help, Parse().Kind);

    [Fact]
    public void Chat_Preview_ParsesPresetAndLink()
    {
        ChatCommand c = Parse("preview", "2", "https://poe.ninja/poe1/atlas-trees/x/tree/AAAA");
        Assert.Equal(ChatCommandKind.Preview, c.Kind);
        Assert.Equal(1, c.Preset);
        Assert.Equal("https://poe.ninja/poe1/atlas-trees/x/tree/AAAA", c.Link);
    }

    [Fact]
    public void Chat_Apply_Defaults()
    {
        ChatCommand c = Parse("apply", "3");
        Assert.Equal(ChatCommandKind.Apply, c.Kind);
        Assert.Equal(2, c.Preset);
        Assert.False(c.ValidPartOnly);
        Assert.Equal(PaymentKind.RespecPoints, c.Payment);
    }

    [Fact]
    public void Chat_Apply_ValidPartAndGold_AnyOrderAnyCase()
    {
        ChatCommand c = Parse("APPLY", "1", "Gold", "valid");
        Assert.Equal(0, c.Preset);
        Assert.True(c.ValidPartOnly);
        Assert.Equal(PaymentKind.Gold, c.Payment);
    }

    [Theory]
    [InlineData("preview", "4", "x")]
    [InlineData("preview", "0", "x")]
    [InlineData("apply", "two")]
    public void Chat_BadPreset_Error(params string[] args) => Assert.Equal("Choose Atlas 1, 2 or 3.", Fails(args));

    [Fact]
    public void Chat_PreviewWithoutLink_Error() => Assert.Equal("Paste an Atlas tree link.", Fails("preview", "1"));

    [Fact]
    public void Chat_UnknownWord_Error()
    {
        Assert.Equal("Unknown option 'cash'. " + SmartAtlasChat.Usage, Fails("apply", "1", "cash"));
        Assert.Equal(SmartAtlasChat.Usage, Fails("frobnicate"));
    }

    [Fact]
    public void Describe_ListsNumbersAndErrors()
    {
        var preview = new PreviewResult(1, false, false, ["2 node(s) do not exist in this version of the Atlas."], 120, 40, 12,
            115, 118, [65535, 9], [], 12, 24000, true, false, false, false, true, "t");
        string text = SmartAtlasChat.Describe(preview);
        Assert.Contains("Atlas 2", text);
        Assert.Contains("120 imported node(s): 40 to allocate, 12 to remove", text);
        Assert.Contains("118 of 115 points", text);
        Assert.Contains("12 respec point(s) or 24000 gold", text);
        Assert.Contains("2 node(s) do not exist in this version of the Atlas.", text);
        Assert.Contains("/smartatlas apply 2 valid", text);
    }

    [Fact]
    public void Describe_ReadyTree_SuggestsApply()
    {
        var preview = new PreviewResult(0, true, false, [], 10, 10, 0, 20, 10, [], [], 0, 0, true, true, false, false, true, "t");
        Assert.Contains("Ready: /smartatlas apply 1", SmartAtlasChat.Describe(preview));
    }

    [Fact]
    public void Describe_ValidPartPreview_SuggestsApplyValid()
    {
        var preview = new PreviewResult(2, true, false, [], 10, 8, 0, 20, 8, [65535], [], 0, 0, true, true, false, false, true, "t");
        Assert.Contains("Ready: /smartatlas apply 3 valid", SmartAtlasChat.Describe(preview, validPart: true));
    }
}
