using System.Text.Json;
using Xunit;
using static SmartAtlas.Tests.TestGraph;

namespace SmartAtlas.Tests;

public class SmartAtlasJsonTests
{
    // What LECE's client serializer produces: camelCase, case-insensitive reads (LocalExile.Client.Sdk ProtocolTypes).
    static readonly JsonSerializerOptions Client = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    [Fact]
    public void Json_RoundTrip_ApplyRequest()
    {
        string json = JsonSerializer.Serialize(new ApplyRequest(2, [1, 2, 65535], true, PaymentKind.Gold, "00ff"), Client);
        Assert.True(SmartAtlasJson.TryReadApplyRequest(json, out ApplyRequest? r));
        Assert.Equal(2, r!.Preset);
        Assert.Equal(new ushort[] { 1, 2, 65535 }, r.Nodes);
        Assert.True(r.ValidPartOnly);
        Assert.Equal(PaymentKind.Gold, r.Payment);
        Assert.Equal("00ff", r.Token);
    }

    [Theory]
    [InlineData("\"respecPoints\"", PaymentKind.RespecPoints)]
    [InlineData("\"gold\"", PaymentKind.Gold)]
    [InlineData("\"GOLD\"", PaymentKind.Gold)]
    [InlineData("0", PaymentKind.RespecPoints)]
    [InlineData("1", PaymentKind.Gold)]
    public void Json_PaymentAsStringOrNumber(string payment, PaymentKind expected)
    {
        string json = $$"""{"preset":0,"nodes":[1],"validPartOnly":false,"payment":{{payment}},"token":"t"}""";
        Assert.True(SmartAtlasJson.TryReadApplyRequest(json, out ApplyRequest? r));
        Assert.Equal(expected, r!.Payment);
    }

    [Fact]
    public void Json_CaseInsensitiveRead()
    {
        Assert.True(SmartAtlasJson.TryReadPreviewRequest("""{"Preset":1,"NODES":[5],"source":"PoeNinja","league":null}""", out PreviewRequest? r));
        Assert.Equal(1, r!.Preset);
        Assert.Equal(new ushort[] { 5 }, r.Nodes);
        Assert.Null(r.League);
    }

    [Fact]
    public void Json_PreviewRequest_ValidPartOnlyIsOptional()
    {
        Assert.True(SmartAtlasJson.TryReadPreviewRequest("""{"preset":0,"nodes":[5],"source":"PoeNinja"}""", out PreviewRequest? plain));
        Assert.False(plain!.ValidPartOnly);
        Assert.True(SmartAtlasJson.TryReadPreviewRequest("""{"preset":0,"nodes":[5],"source":"PoeNinja","validPartOnly":true}""", out PreviewRequest? part));
        Assert.True(part!.ValidPartOnly);
        Assert.False(SmartAtlasJson.TryReadPreviewRequest("""{"preset":0,"nodes":[5],"source":"PoeNinja","validPartOnly":"yes"}""", out _));
    }

    [Theory]
    [InlineData("""{"nodes":[1],"validPartOnly":false,"payment":0,"token":"t"}""")]
    [InlineData("""{"preset":0,"validPartOnly":false,"payment":0,"token":"t"}""")]
    [InlineData("""{"preset":0,"nodes":[1],"validPartOnly":false,"payment":0}""")]
    [InlineData("""{"preset":0,"nodes":[70000],"validPartOnly":false,"payment":0,"token":"t"}""")]
    [InlineData("""{"preset":0,"nodes":[1],"validPartOnly":false,"payment":"cash","token":"t"}""")]
    [InlineData("not json")]
    public void Json_RejectsMissingOrBadFields(string json)
    {
        Assert.False(SmartAtlasJson.TryReadApplyRequest(json, out ApplyRequest? r));
        Assert.Null(r);
    }

    [Fact]
    public void Json_RejectsNodeCountAbove1000()
    {
        string nodes = string.Join(',', Enumerable.Range(1, 1001));
        Assert.False(SmartAtlasJson.TryReadPreviewRequest($$"""{"preset":0,"nodes":[{{nodes}}],"source":"BareCode"}""", out _));
    }

    [Fact]
    public void Json_PreviewResult_IsCamelCase_AndReadsBackOnTheClient()
    {
        AtlasGraphView g = Build();
        ImportPlan plan = ImportPlanner.Plan(g, Request([A, B], [S, A, X], validPart: false));
        CostQuote quote = ImportPlanner.Quote(g, plan, [A, B], 1, 5000, 2000, false, false);
        PreviewResult preview = SmartAtlasJson.ToPreview(plan, quote, importedCount: 3, validPartAllowed: true, token: "abc");
        string json = SmartAtlasJson.Write(preview);

        Assert.Contains("\"pointsRequired\":", json);
        PreviewResult back = JsonSerializer.Deserialize<PreviewResult>(json, Client)!;
        Assert.Equal(0, back.Preset);
        Assert.False(back.CanApply);
        Assert.Equal(plan.Errors, back.Errors);
        Assert.Equal(3, back.Imported);
        Assert.Equal(0, back.ToAllocate);
        Assert.Equal(1, back.ToRemove);
        Assert.Equal(new ushort[] { X }, back.Unknown);
        Assert.Equal(1, back.RespecPointsNeeded);
        Assert.Equal(2000, back.GoldNeeded);
        Assert.True(back.CanPayRespec);
        Assert.True(back.ValidPartAllowed);
        Assert.Equal("abc", back.Token);
    }

    [Fact]
    public void Json_ApplyResult_ReadsBackOnTheClient()
    {
        string json = SmartAtlasJson.Write(new ApplyResult(1, true, true, "Atlas 2 successfully configured.", 4, 2));
        ApplyResult back = JsonSerializer.Deserialize<ApplyResult>(json, Client)!;
        Assert.Equal(new ApplyResult(1, true, true, "Atlas 2 successfully configured.", 4, 2), back);
    }
}
