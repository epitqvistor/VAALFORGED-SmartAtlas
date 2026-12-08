namespace Vaalytics.Mods.SmartAtlas;

/// <summary>
/// The player's saved Atlas trees, kept in the account stash of the player's league (AccountStash module data, key
/// <see cref="SavedTreeStore.Key"/>), so every character of the account in that league sees the same list. Saving
/// copies a preset as it is saved now; loading a tree is an ordinary preview and apply on the client.
/// </summary>
internal static class SavedTreeService
{
    public static SavedTreeList Handle(Player player, SavedTreeRequest request)
    {
        AccountStash stash = Game.PersonalStashOf(player);
        return request.Action switch
        {
            SavedTreeAction.Save => Save(player, stash, request.Preset, request.Name),
            SavedTreeAction.Delete => Delete(stash, request.Id),
            _ => List(stash, true, ""),
        };
    }

    static SavedTreeList Save(Player player, AccountStash stash, int preset, string? name)
    {
        if (preset is < 0 or >= ImportPlanner.PresetCount) return List(stash, false, SmartAtlasChat.ErrorPreset);
        ushort[] nodes = [.. AtlasState.Current(player, preset)];
        SavedTree? saved = null;
        bool replaced = false;
        string? error = null;
        stash.ChangeModuleData(SavedTreeStore.Key, text =>
        {
            if (!SavedTreeStore.TryAdd(SavedTreeStore.Parse(text), preset, nodes, DateTimeOffset.Now, name,
                    out IReadOnlyList<SavedTree> next, out saved, out replaced, out error))
                return null;
            return SavedTreeStore.Serialize(next);
        });
        return saved is null
            ? List(stash, false, error ?? "The tree was not saved.")
            : List(stash, true, replaced ? $"Updated \"{saved.Name}\" from Atlas {preset + 1}."
                : $"Saved Atlas {preset + 1} as \"{saved.Name}\".");
    }

    static SavedTreeList Delete(AccountStash stash, string? id)
    {
        SavedTree? removed = null;
        stash.ChangeModuleData(SavedTreeStore.Key, text =>
            SavedTreeStore.TryDelete(SavedTreeStore.Parse(text), id, out IReadOnlyList<SavedTree> next, out removed)
                ? SavedTreeStore.Serialize(next) : null);
        return removed is null
            ? List(stash, false, "That saved tree no longer exists.")
            : List(stash, true, $"Deleted \"{removed.Name}\".");
    }

    static SavedTreeList List(AccountStash stash, bool success, string message) =>
        new(success, message, [.. SavedTreeStore.Parse(stash.ModuleData(SavedTreeStore.Key))]);
}
