using System.Text.Json;
using Xunit;

namespace SmartAtlas.Tests;

public class SavedTreesTests
{
    static readonly DateTimeOffset At = new(2026, 12, 8, 14, 5, 0, TimeSpan.Zero);
    static readonly JsonSerializerOptions Client = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    static IReadOnlyList<SavedTree> Add(IReadOnlyList<SavedTree> trees, int preset, ushort[] nodes, DateTimeOffset at)
    {
        Assert.True(SavedTreeStore.TryAdd(trees, preset, nodes, at, null, out var next, out _, out _, out string? error), error);
        return next;
    }

    [Fact]
    public void Store_ParseMissingOrDamaged_IsEmpty()
    {
        Assert.Empty(SavedTreeStore.Parse(null));
        Assert.Empty(SavedTreeStore.Parse(""));
        Assert.Empty(SavedTreeStore.Parse("{not json"));
        Assert.Empty(SavedTreeStore.Parse("{\"trees\":5}"));
    }

    [Fact]
    public void Store_Add_NamesByPresetAndTime_NewestFirst_RoundTrips()
    {
        var trees = Add([], 1, [10, 20, 30], At);
        trees = Add(trees, 2, [40], At.AddMinutes(1));
        Assert.Equal(2, trees.Count);
        Assert.Equal("Atlas 3 · 2026-12-08 14:06", trees[0].Name);
        Assert.Equal("Atlas 2 · 2026-12-08 14:05", trees[1].Name);
        Assert.Equal(1, trees[1].Preset);
        Assert.Equal(new ushort[] { 10, 20, 30 }, trees[1].Nodes);
        Assert.NotEqual(trees[0].Id, trees[1].Id);

        var back = SavedTreeStore.Parse(SavedTreeStore.Serialize(trees));
        Assert.Equal(2, back.Count);
        Assert.Equal(trees[0].Id, back[0].Id);
        Assert.Equal(trees[1].Name, back[1].Name);
        Assert.Equal(trees[1].Nodes, back[1].Nodes);
        Assert.Equal(trees[1].SavedAt, back[1].SavedAt);
    }

    [Fact]
    public void Store_Add_SameMomentTwice_GetsDistinctIds()
    {
        Assert.True(SavedTreeStore.TryAdd([], 0, [1], At, "One", out var trees, out _, out _, out _));
        Assert.True(SavedTreeStore.TryAdd(trees, 0, [1], At, "Two", out trees, out _, out _, out _));
        Assert.Equal(2, trees.Count);
        Assert.NotEqual(trees[0].Id, trees[1].Id);
    }

    [Fact]
    public void Store_Add_EmptyPreset_Refused()
    {
        Assert.False(SavedTreeStore.TryAdd([], 1, [], At, null, out var next, out var saved, out _, out string? error));
        Assert.Equal("Atlas 2 has no allocated nodes to save.", error);
        Assert.Null(saved);
        Assert.Empty(next);
    }

    [Fact]
    public void Store_Add_WhenFull_Refused()
    {
        IReadOnlyList<SavedTree> trees = [];
        for (int i = 0; i < SavedTreeStore.MaxTrees; i++) trees = Add(trees, 0, [1], At.AddMinutes(i));
        Assert.False(SavedTreeStore.TryAdd(trees, 0, [1], At, "A new name", out var next, out _, out _, out string? error));
        Assert.Equal("You already have 10 saved trees; delete one first.", error);
        Assert.Equal(10, next.Count);
    }

    [Fact]
    public void Store_Delete_RemovesOnlyThatTree()
    {
        var trees = Add(Add([], 0, [1], At), 1, [2], At.AddMinutes(1));
        Assert.True(SavedTreeStore.TryDelete(trees, trees[1].Id, out var next, out SavedTree? removed));
        Assert.Single(next);
        Assert.Equal(trees[0].Id, next[0].Id);
        Assert.Equal(trees[1].Name, removed!.Name);
        Assert.False(SavedTreeStore.TryDelete(next, "missing", out _, out _));
    }

    [Fact]
    public void Store_Parse_DropsBadEntriesAndCapsTheList()
    {
        const string json = "{\"trees\":[{\"id\":\"a\",\"name\":\"A\",\"preset\":0,\"nodes\":[1,2],\"savedAt\":5},"
            + "{\"id\":\"b\",\"name\":\"B\",\"preset\":7,\"nodes\":[1],\"savedAt\":5},"
            + "{\"id\":\"c\",\"name\":\"C\",\"preset\":1,\"nodes\":[70000],\"savedAt\":5}]}";
        var trees = SavedTreeStore.Parse(json);
        Assert.Single(trees);
        Assert.Equal("a", trees[0].Id);
    }

    [Fact]
    public void Json_SavedTreeRequest_ReadsWhatTheClientSends()
    {
        string json = JsonSerializer.Serialize(new SavedTreeRequest(SavedTreeAction.Delete, 2, "abc"), Client);
        Assert.True(SmartAtlasJson.TryReadSavedTreeRequest(json, out SavedTreeRequest? r));
        Assert.Equal(SavedTreeAction.Delete, r!.Action);
        Assert.Equal(2, r.Preset);
        Assert.Equal("abc", r.Id);

        Assert.True(SmartAtlasJson.TryReadSavedTreeRequest("{\"action\":0}", out r));
        Assert.Equal(SavedTreeAction.List, r!.Action);
        Assert.False(SmartAtlasJson.TryReadSavedTreeRequest("{\"action\":9}", out _));
        Assert.False(SmartAtlasJson.TryReadSavedTreeRequest("[]", out _));
    }

    [Fact]
    public void Json_SavedTreeList_ClientCanReadIt()
    {
        var trees = Add([], 1, [10, 20], At);
        string json = SmartAtlasJson.Write(new SavedTreeList(true, "Saved.", [.. trees]));
        SavedTreeList back = JsonSerializer.Deserialize<SavedTreeList>(json, Client)!;
        Assert.True(back.Success);
        Assert.Equal("Saved.", back.Message);
        Assert.Single(back.Trees);
        Assert.Equal(trees[0].Id, back.Trees[0].Id);
        Assert.Equal(new ushort[] { 10, 20 }, back.Trees[0].Nodes);
    }

    [Fact]
    public void Flow_ImportSaved_PreviewsItIntoTheTargetPreset()
    {
        var tree = Add([], 0, [10, 20], At)[0];
        var f = new SmartAtlasFlow();
        PreviewRequest? r = f.BeginImportSaved(tree, 2);
        Assert.NotNull(r);
        Assert.Equal(2, r!.Preset);
        Assert.Equal(new ushort[] { 10, 20 }, r.Nodes);
        Assert.Equal("Saved", r.Source);
        Assert.Equal(AtlasLinkSource.Saved, f.Link!.Source);
        Assert.Equal("Saved tree \"Atlas 1 · 2026-12-08 14:05\"", f.LinkDisplay);
        Assert.Equal(FlowState.Importing, f.State);
    }

    [Fact]
    public void Flow_Paste_ShowsAShortenedLink()
    {
        var f = new SmartAtlasFlow();
        f.BeginImport("https://poe.ninja/poe1/atlas-trees/x/tree/" + new string('A', 200), 0);
        Assert.True(f.LinkDisplay.Length <= SmartAtlasFlow.MaxLinkDisplay);
        Assert.StartsWith("https://poe.ninja/poe1/atlas-trees/x/tree/", f.LinkDisplay);
        Assert.EndsWith("...", f.LinkDisplay);
        f.Clear();
        Assert.Equal("", f.LinkDisplay);
    }

    [Fact]
    public void Flow_SavedList_KeepsTreesAndMessage()
    {
        var trees = Add([], 0, [1], At);
        var f = new SmartAtlasFlow();
        f.OnSavedList(new SavedTreeList(false, "You already have 10 saved trees; delete one first.", [.. trees]));
        Assert.Single(f.Saved);
        Assert.Equal("You already have 10 saved trees; delete one first.", f.SavedStatus);
        Assert.False(f.SavedOk);
    }

    [Fact]
    public void Rows_SavedTree_NamedAsSource()
    {
        var tree = Add([], 0, [10, 20], At)[0];
        var link = new AtlasLink(AtlasLinkSource.Saved, null, 0, tree.Nodes, 0);
        var rows = PreviewRows.Build(link, null, 0, tree.Name);
        Assert.Equal("saved tree \"Atlas 1 · 2026-12-08 14:05\"", rows[0].Value);
    }

    [Fact]
    public void Store_Add_WithAName_UsesIt()
    {
        Assert.True(SavedTreeStore.TryAdd([], 2, [5, 6], At, "  Abyss  ", out var next, out var saved, out bool replaced, out _));
        Assert.Equal("Abyss", saved!.Name);
        Assert.False(replaced);
        Assert.Equal("Abyss", next[0].Name);
        Assert.Equal(2, next[0].Preset);
    }

    [Fact]
    public void Store_Add_SameName_ReplacesThatTree_EvenWhenFull()
    {
        IReadOnlyList<SavedTree> trees = [];
        Assert.True(SavedTreeStore.TryAdd(trees, 0, [1], At, "Abyss", out trees, out _, out _, out _));
        for (int i = 1; i < SavedTreeStore.MaxTrees; i++) trees = Add(trees, 0, [1], At.AddMinutes(i));
        Assert.True(SavedTreeStore.TryAdd(trees, 1, [7, 8, 9], At.AddHours(1), "abyss", out var next, out var saved, out bool replaced, out string? error), error);
        Assert.True(replaced);
        Assert.Equal(SavedTreeStore.MaxTrees, next.Count);
        Assert.Single(next, t => t.Name.Equals("abyss", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("abyss", next[0].Name);
        Assert.Equal(new ushort[] { 7, 8, 9 }, next[0].Nodes);
        Assert.Equal(saved!.Id, next[0].Id);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    [InlineData("Ab\"yss map", "Abyss map")]
    [InlineData("a   b", "a b")]
    public void Store_CleanName(string? raw, string expected) => Assert.Equal(expected, SavedTreeStore.CleanName(raw));

    [Fact]
    public void Store_CleanName_CapsLength()
    {
        Assert.Equal(SavedTreeStore.MaxNameLength, SavedTreeStore.CleanName(new string('n', 100)).Length);
    }

    [Fact]
    public void Store_Add_BlankName_GetsTheDefault()
    {
        Assert.True(SavedTreeStore.TryAdd([], 0, [1], At, " ", out var next, out _, out _, out _));
        Assert.Equal("Atlas 1 · 2026-12-08 14:05", next[0].Name);
    }

    [Fact]
    public void Json_SavedTreeRequest_CarriesTheName()
    {
        string json = JsonSerializer.Serialize(new SavedTreeRequest(SavedTreeAction.Save, 1, null, "Abyss"), Client);
        Assert.True(SmartAtlasJson.TryReadSavedTreeRequest(json, out SavedTreeRequest? r));
        Assert.Equal("Abyss", r!.Name);
    }
}
