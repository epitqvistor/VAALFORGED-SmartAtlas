using System.Text.Json;
using Xunit;

namespace SmartAtlas.Tests;

/// <summary>The preview's table: the tree's nodes counted by mechanic. Ids and names are rows of the 3.29 PassiveSkills.</summary>
public class PassiveGroupsTests
{
    [Theory]
    [InlineData("atlas_breach_1_3", "Broken Border", "Breach")]
    [InlineData("atlas_alva_2_1", "Incursion Chance", "Incursion")]
    [InlineData("atlas_jun_1_1", "Betrayal Chance", "Betrayal")]
    [InlineData("atlas_settlers_keystone_1", "Refiner's Bargain", "Settlers")]
    [InlineData("atlas_tangle_1_2", "Eater of Worlds Item Chance", "Eater of Worlds")]
    [InlineData("atlas_path_1", "Map Drop Chance", "Map Drop Chance")]
    [InlineData("atlas_map_tier_1_1", "Higher Map Tier Chance", "Higher Map Tier Chance")]
    [InlineData("atlas_path_40", "Scarab Drop Chance", "Scarabs")]
    [InlineData("atlas_keystone_corruption_1", "Twist of Fate", "Twist of Fate")]
    [InlineData("atlas_disable_league_1_", "Black Thumb", "Black Thumb")]
    [InlineData("atlas_wormhole_1_1", "Mortal Gateway", "Mortal Gateway")]
    [InlineData("atlas_something_new_1", "A New Thing", "A New Thing")]
    [InlineData("atlas_something_new_1", "", "Other")]
    public void Of_NamesTheMechanic(string id, string name, string expected) =>
        Assert.Equal(expected, PassiveGroups.Of(id, name));

    [Fact]
    public void Count_MostPointsFirst_ThenByName()
    {
        PassivePoints[] groups = PassiveGroups.Count([("atlas_ritual_1_1", "Ritual Chance"), ("atlas_breach_1_1", "Breach Chance"),
            ("atlas_breach_1_2", "Breach Chance"), ("atlas_abyss_1_1", "Abyss Chance")]);
        Assert.Equal([new("Breach", 2), new("Abyss", 1), new("Ritual", 1)], groups);
    }

    [Fact]
    public void Wire_CarriesTheGroups_AndAnOlderServersPreviewHasNone()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
        var p = new PreviewResult(0, true, false, [], 3, 3, 0, 10, 3, [], [], 0, 0, true, true, false, false, true, "t",
            Passives: [new("Breach", 2), new("Abyss", 1)]);
        Assert.Equal(p.Passives, JsonSerializer.Deserialize<PreviewResult>(SmartAtlasJson.Write(p), options)!.Passives);
        Assert.Null(JsonSerializer.Deserialize<PreviewResult>("""{"preset":0,"canApply":true}""", options)!.Passives);
    }
}
