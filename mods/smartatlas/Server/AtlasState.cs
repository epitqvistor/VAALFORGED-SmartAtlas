using GameServer.Core.Protocol.Instance;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>
/// The only place that reads or changes the player's Atlas. Mirrors LocalExile's own Atlas handlers
/// (Modules/Core/World/Atlas/AtlasModule.cs: ChangeAtlasPassive, RefundAllAtlasPassives, ResetAtlasPassivesFree):
/// the same graph, budget, respec points, gold rate and free reset, saved in one <see cref="Saves.Atomically(Action)"/>.
/// </summary>
internal static class AtlasState
{
    const uint DefaultGoldPerNode = 2000;
    static uint? _goldPerNode;

    public static AtlasGraphView Graph(Player player)
    {
        bool hardMode = Program.LeagueFor(player).HardMode;
        AtlasPassives catalog = Game.AtlasPassiveNodes;
        return new AtlasGraphView(catalog.Links, AtlasPassives.StartGraphId, id =>
            catalog.Find(id) is { } node
                ? new AtlasNodeInfo(node.IsJustIcon, hardMode ? node.SkillPointsHardMode : node.SkillPoints)
                : null);
    }

    /// <summary>AtlasTrees' Unlocked flags for trees II and III (AtlasModule.TreeFlags), which the Atlas module keeps in
    /// <c>LeagueQuestFlags</c> from the bonus maps and existing allocations. Tree I is always open.</summary>
    static readonly int[] UnlockedFlags = [0, 329, 331];

    public static bool Unlocked(Player player, int preset) =>
        preset == 0 || preset > 0 && preset < ImportPlanner.PresetCount
            && (player.Character.LeagueQuestFlags.Contains(UnlockedFlags[preset])
                || preset < player.Character.AtlasPassives.Length && player.Character.AtlasPassives[preset].Count > 0);

    /// <summary>GameConstants "AtlasPassiveRespecCost", as AtlasModule.LoadAtlasFeatureData reads it; 2000 without it.</summary>
    public static uint GoldPerNode()
    {
        if (_goldPerNode is uint cached) return cached;
        uint cost = DefaultGoldPerNode;
        try
        {
            if (GameServer.Core.ClientTables.Has("GameConstants"))
                foreach (var row in GameServer.Core.ClientTables.Table("GameConstants"))
                    if (row.Text("Id") == "AtlasPassiveRespecCost" && row.IntOrNull("Value") is > 0 and int found)
                    {
                        cost = (uint)found;
                        break;
                    }
        }
        catch (Exception) { cost = DefaultGoldPerNode; }
        _goldPerNode = cost;
        return cost;
    }

    public static void ResetCache() => _goldPerNode = null;

    static IReadOnlyList<ushort> Current(Player player, int preset) =>
        preset >= 0 && preset < player.Character.AtlasPassives.Length ? player.Character.AtlasPassives[preset] : [];

    static PlanRequest Request(Player player, int preset, IReadOnlyList<ushort> nodes, bool validPartOnly, SmartAtlasSettings s)
    {
        bool inRange = preset >= 0 && preset < ImportPlanner.PresetCount;
        return new PlanRequest(preset, Current(player, preset), nodes, Unlocked(player, preset),
            player.Character.AtlasPassivePoints,
            inRange ? GameEvents.ResolveAtlasExtraPointsSpent(player, preset) : 0,
            validPartOnly, s.MaxNodesPerImport);
    }

    static CostQuote Quote(Player player, AtlasGraphView g, ImportPlan plan, int preset, SmartAtlasSettings s) =>
        ImportPlanner.Quote(g, plan, Current(player, preset), Game.AtlasRespecPoints(player),
            Game.PersonalStashOf(player).Gold, GoldPerNode(), Game.HasAtlasFreeReset(player), s.Free);

    public static PreviewResult Preview(Player player, PreviewRequest r, SmartAtlasSettings s)
    {
        bool validPart = r.ValidPartOnly && s.AllowValidPartApply;
        AtlasGraphView g = Graph(player);
        ImportPlan plan = ImportPlanner.Plan(g, Request(player, r.Preset, r.Nodes, validPart, s));
        CostQuote quote = Quote(player, g, plan, r.Preset, s);
        PreviewResult result = SmartAtlasJson.ToPreview(plan, quote, r.Nodes.Length, s.AllowValidPartApply,
            ImportPlanner.Token(Current(player, r.Preset)));
        if (r.ValidPartOnly && !s.AllowValidPartApply)
            result = result with { CanApply = false, Errors = [.. result.Errors, ErrorValidPartOff] };
        return result;
    }

    public const string ErrorChanged = "Your Atlas tree changed since the preview; preview again.";
    public const string ErrorValidPartOff = "Applying only the valid part is turned off on this server.";

    public static async Task<ApplyResult> Apply(Player player, ApplyRequest r, SmartAtlasSettings s, Action<string> log)
    {
        int preset = r.Preset;
        int shown = preset + 1;
        ApplyResult Fail(string message) => new(preset, false, false, message, 0, 0);

        if (preset < 0 || preset >= ImportPlanner.PresetCount || preset >= player.Character.AtlasPassives.Length)
            return Fail(SmartAtlasChat.ErrorPreset);
        if (r.ValidPartOnly && !s.AllowValidPartApply) return Fail(ErrorValidPartOff);

        List<ushort> live = player.Character.AtlasPassives[preset];
        if (!string.Equals(ImportPlanner.Token(live), r.Token, StringComparison.Ordinal)) return Fail(ErrorChanged);

        AtlasGraphView g = Graph(player);
        ImportPlan plan = ImportPlanner.Plan(g, Request(player, preset, r.Nodes, r.ValidPartOnly, s));
        if (!plan.CanApply) return Fail(string.Join(" ", plan.Errors));
        if (plan.IsNoOp) return new ApplyResult(preset, true, true, $"Atlas {shown} already matches this tree.", 0, 0);

        CostQuote quote = Quote(player, g, plan, preset, s);
        bool paying = !quote.Free && !quote.CoveredByFreeReset && quote.PaidRemovals > 0;
        bool payGold = paying && r.Payment == PaymentKind.Gold;
        bool payRespec = paying && r.Payment == PaymentKind.RespecPoints;
        if (payRespec && !quote.CanPayRespec)
            return Fail($"You need {quote.RespecPointsNeeded} Atlas respec point(s); you have {Game.AtlasRespecPoints(player)}.");
        if (payGold && !quote.CanPayGold)
            return Fail($"You need {quote.GoldNeeded} gold; you have {Game.PersonalStashOf(player).Gold}.");

        // The game itself spends the one-off free reset on any allocation (ChangeAtlasPassive) and on a reset.
        bool spendFreeReset = Game.HasAtlasFreeReset(player)
            && (plan.ToAllocate.Count > 0 || (quote.CoveredByFreeReset && quote.PaidRemovals > 0));

        List<ushort> target = [.. plan.Target.Distinct().Order()];
        List<ushort>[] before = [.. player.Character.AtlasPassives.Select(p => p.ToList())];
        IReadOnlyList<ushort>[] next = [.. before.Select((p, i) => i == preset ? target : (IReadOnlyList<ushort>)p)];
        uint goldLeft = 0;

        string? error;
        try
        {
            error = Saves.Atomically<string?>(() =>
            {
                if (payRespec)
                {
                    ushort now = Game.AtlasRespecPoints(player);
                    if (now < quote.RespecPointsNeeded)
                        return $"You need {quote.RespecPointsNeeded} Atlas respec point(s); you have {now}.";
                    Game.SetAtlasRespecPoints(player, (ushort)(now - quote.RespecPointsNeeded));
                }
                if (payGold)
                {
                    if (Game.PersonalStashOf(player).TrySpendGold(quote.GoldNeeded) is not uint left)
                        return $"You need {quote.GoldNeeded} gold; you have {Game.PersonalStashOf(player).Gold}.";
                    goldLeft = left;
                }
                Game.SaveAccountAtlasPassives(player, next, player.Character.AtlasPassivePoints);
                if (spendFreeReset) Game.SetAtlasFreeReset(player, false);
                return null;
            });
        }
        catch (Exception ex)
        {
            log($"apply to Atlas {shown} failed: {ex.GetType().Name}: {ex.Message}");
            return Fail("The Atlas could not be saved; nothing was changed.");
        }
        if (error is not null) return Fail(error);

        live.Clear();
        live.AddRange(target);

        bool verified = Verify(player, preset, target, before);
        string cost = quote.Free ? "free"
            : quote.PaidRemovals == 0 ? "no cost"
            : quote.CoveredByFreeReset ? "paid with the free reset"
            : payGold ? $"{quote.GoldNeeded} gold paid" : $"{quote.RespecPointsNeeded} respec point(s) spent";
        log($"Atlas {shown}: {plan.ToAllocate.Count} allocated, {plan.ToRemove.Count} removed, {cost}, verified={verified}.");

        try
        {
            if (payGold && quote.GoldNeeded > 0)
                await Program.Send(player, InstanceEntities.Gold(goldLeft), $"0x02aa gold: {goldLeft} (smartatlas import, {quote.GoldNeeded} paid)");
            await Game.SendAtlasSlots(player, "smartatlas import");
            GameEvents.RunAtlasPresetChanged(player, preset);
        }
        catch (Exception ex) { log($"refreshing the client after the import failed: {ex.Message}"); }

        string message = verified
            ? $"Atlas {shown} imported: {plan.ToAllocate.Count} allocated, {plan.ToRemove.Count} removed ({cost})."
            : $"Atlas {shown} was saved, but the saved tree could not be confirmed. Reopen the Atlas to check it.";
        return new ApplyResult(preset, true, verified, message, plan.ToAllocate.Count, plan.ToRemove.Count);
    }

    /// <summary>Reads the saved presets back: the target preset holds exactly <paramref name="target"/>, the others are unchanged.</summary>
    static bool Verify(Player player, int preset, List<ushort> target, List<ushort>[] before)
    {
        try
        {
            if (Game.LoadAccountAtlasPassives(Game.PersonalStashOf(player)) is not { } saved || saved.Presets.Count <= preset)
                return false;
            for (int i = 0; i < saved.Presets.Count && i < before.Length; i++)
            {
                IEnumerable<ushort> expected = i == preset ? target : before[i];
                if (!saved.Presets[i].ToHashSet().SetEquals(expected)) return false;
            }
            return player.Character.AtlasPassives[preset].ToHashSet().SetEquals(target);
        }
        catch (Exception) { return false; }
    }
}
