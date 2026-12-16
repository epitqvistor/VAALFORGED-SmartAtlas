namespace Vaalytics.Mods.SmartAtlas;

/// <summary>One line of the preview's table: a mechanic (or a keystone) and the points the tree spends on it.</summary>
public sealed record PassivePoints(string Name, int Points);

/// <summary>Counts a tree's nodes by mechanic. The game has no such table: a node's PassiveSkills id names its mechanic
/// ("atlas_breach_1_3"), sometimes by the league's master ("atlas_jun_1_1" is Betrayal).</summary>
public static class PassiveGroups
{
    static readonly Dictionary<string, string> Mechanics = new(StringComparer.Ordinal)
    {
        ["abyss"] = "Abyss", ["alva"] = "Incursion", ["anarchy"] = "Rogue Exiles", ["bestiary"] = "Bestiary", ["beyond"] = "Beyond",
        ["blight"] = "Blight", ["breach"] = "Breach", ["cleansing"] = "Searing Exarch", ["conqueror"] = "Conquerors",
        ["currency"] = "Currency", ["delirium"] = "Delirium", ["delve"] = "Delve", ["divination"] = "Divination Cards",
        ["domination"] = "Shrines", ["elder"] = "Shaper and Elder", ["essence"] = "Essence", ["expedition"] = "Expedition",
        ["harbinger"] = "Harbinger", ["harvest"] = "Harvest", ["heist"] = "Heist", ["jun"] = "Betrayal", ["kirac"] = "Kirac Missions",
        ["labyrinth"] = "Labyrinth", ["legion"] = "Legion", ["maven"] = "Maven", ["memory"] = "Memory Tears",
        ["mercenary"] = "Mercenaries", ["ritual"] = "Ritual", ["scarab"] = "Scarabs",
        ["settlers"] = "Settlers", ["strongbox"] = "Strongboxes", ["synthesis"] = "Synthesis", ["tangle"] = "Eater of Worlds",
        ["torment"] = "Torment", ["ultimatum"] = "Ultimatum", ["vaal"] = "Vaal Side Areas",
    };

    /// <summary>The line a node counts for. Keystones, gateways, the nodes that turn a mechanic off and those between the
    /// mechanics ("Map Drop Chance") go by their own name, and so does a node of a mechanic this list does not know.</summary>
    public static string Of(string id, string name)
    {
        string[] parts = id.Split('_');
        if (parts.Length > 1 && Mechanics.TryGetValue(parts[1], out string? mechanic)) return mechanic;
        return string.IsNullOrWhiteSpace(name) ? "Other" : name.StartsWith("Scarab ", StringComparison.Ordinal) ? "Scarabs" : name;
    }

    public static PassivePoints[] Count(IEnumerable<(string Id, string Name)> nodes) =>
        [.. nodes.GroupBy(n => Of(n.Id, n.Name), StringComparer.Ordinal).Select(g => new PassivePoints(g.Key, g.Count()))
            .OrderByDescending(g => g.Points).ThenBy(g => g.Name, StringComparer.Ordinal)];
}
