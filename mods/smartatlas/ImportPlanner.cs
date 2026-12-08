namespace Vaalytics.Mods.SmartAtlas;

/// <summary>What the planner needs of one Atlas node: whether it is an icon only, and the points it grants (already
/// resolved for the league's mode by the caller).</summary>
public readonly record struct AtlasNodeInfo(bool IsJustIcon, int GrantedPoints);

/// <summary>The Atlas graph as LocalExile holds it: undirected links by node, the start node, and node lookup.</summary>
public sealed record AtlasGraphView(IReadOnlyDictionary<ushort, HashSet<ushort>> Links, ushort Start,
    Func<ushort, AtlasNodeInfo?> Find);

/// <summary>How the player pays for refunded nodes.</summary>
public enum PaymentKind { RespecPoints, Gold }

/// <summary>An import into one preset (0..2). <see cref="Current"/> is that preset's allocation now.</summary>
public sealed record PlanRequest(int Preset, IReadOnlyList<ushort> Current, IReadOnlyList<ushort> Imported,
    bool PresetUnlocked, int Points, int ExtraSpent, bool ValidPartOnly, int MaxNodes);

/// <summary>The planned allocation of one preset and everything that stands in its way.</summary>
public sealed record ImportPlan(int Preset, IReadOnlyList<ushort> Target, IReadOnlyList<ushort> ToAllocate,
    IReadOnlyList<ushort> ToRemove, IReadOnlyList<ushort> Unknown, IReadOnlyList<ushort> Unreachable,
    int PointsAvailable, int PointsRequired, IReadOnlyList<string> Errors, IReadOnlyList<ushort> SkippedForPoints)
{
    public bool CanApply => Errors.Count == 0;
    public bool IsNoOp => ToAllocate.Count == 0 && ToRemove.Count == 0;
}

/// <summary>How Apply pays for an import; <see cref="Error"/> is set when the player cannot.</summary>
public sealed record PaymentDecision(bool PayRespec, bool PayGold, bool SpendFreeReset, string? Error);

/// <summary>What the refunds of an import cost.</summary>
public sealed record CostQuote(int PaidRemovals, int RespecPointsNeeded, long GoldNeeded, bool CoveredByFreeReset,
    bool Free, bool CanPayRespec, bool CanPayGold, int RespecHeld = 0, long GoldHeld = 0)
{
    /// <summary>Removals must be paid and neither respec points nor gold can pay them.</summary>
    public bool Unaffordable => !Free && !CoveredByFreeReset && PaidRemovals > 0 && !CanPayRespec && !CanPayGold;
}

/// <summary>
/// Plans an Atlas import with LocalExile's own rules (Modules/Core/World/Atlas/AtlasModule.cs, ChangeAtlasPassive and
/// RefundAllAtlasPassives): a node must be on the graph, not an icon, and reached from the start through allocated
/// nodes; the preset holds at most the character's points plus what its nodes grant, less points spent elsewhere; a
/// refunded node costs one respec point or the gold rate unless it is stale (off the graph, an icon, or already cut off).
/// </summary>
public static class ImportPlanner
{
    public const int PresetCount = 3;

    public static ImportPlan Plan(AtlasGraphView g, PlanRequest r)
    {
        var errors = new List<string>();
        int shown = r.Preset + 1;
        if (r.Preset < 0 || r.Preset >= PresetCount) errors.Add($"Atlas {shown} does not exist.");
        else if (!r.PresetUnlocked) errors.Add($"Atlas {shown} is locked.");

        List<ushort> imported = r.Imported.Where(id => id != g.Start).Distinct().ToList();
        if (imported.Count > r.MaxNodes) errors.Add($"The link has more than {r.MaxNodes} nodes.");

        List<ushort> unknown = imported.Where(id => !IsOnGraph(g, id)).ToList();
        List<ushort> known = imported.Where(id => IsOnGraph(g, id)).ToList();
        HashSet<ushort> reached = Reached(g, known);
        List<ushort> unreachable = known.Where(id => !reached.Contains(id)).ToList();
        List<ushort> target = r.ValidPartOnly ? known.Where(reached.Contains).ToList() : known;

        if (!r.ValidPartOnly)
        {
            if (unknown.Count > 0) errors.Add($"{unknown.Count} node(s) do not exist in this version of the Atlas.");
            if (unreachable.Count > 0) errors.Add($"{unreachable.Count} node(s) are not connected to the start.");
        }

        int required = target.Count + r.ExtraSpent;
        int fullAvailable = r.Points + target.Sum(id => Granted(g, id));
        List<ushort> skipped = [];
        if (required > fullAvailable)
        {
            // Not enough points: keep what the points allow, nearest the start first, still connected.
            HashSet<ushort> kept = Trim(g, target, r.Points - r.ExtraSpent);
            skipped = target.Where(id => !kept.Contains(id)).ToList();
            target = target.Where(kept.Contains).ToList();
        }
        int available = r.Points + target.Sum(id => Granted(g, id));
        if (target.Count == 0 && skipped.Count > 0)
            errors.Add($"The tree needs {required} points; {fullAvailable} are available.");
        // No nodes at all is an explicit reset to an empty tree; an import that only ends up empty is refused.
        else if (target.Count == 0 && r.Imported.Count > 0 && r.Preset >= 0 && r.Preset < PresetCount)
            errors.Add($"Atlas {shown} would be left empty.");

        var current = r.Current.ToHashSet();
        var targetSet = target.ToHashSet();
        return new ImportPlan(r.Preset, target,
            target.Where(id => !current.Contains(id)).ToList(),
            r.Current.Distinct().Where(id => !targetSet.Contains(id)).ToList(),
            unknown, unreachable, available, required, errors, skipped);
    }

    public static CostQuote Quote(AtlasGraphView g, ImportPlan p, IReadOnlyList<ushort> current, int respecPoints,
        long gold, uint goldPerNode, bool freeResetAvailable, bool freeMode)
    {
        HashSet<ushort> reachedNow = Reached(g, current.Where(id => IsOnGraph(g, id)));
        int paid = p.ToRemove.Count(id => IsOnGraph(g, id) && reachedNow.Contains(id));
        bool covered = !freeMode && freeResetAvailable;
        if (freeMode || covered)
            return new CostQuote(paid, 0, 0, covered, freeMode, true, true, respecPoints, gold);
        long goldNeeded = (long)paid * goldPerNode;
        return new CostQuote(paid, paid, goldNeeded, false, false, respecPoints >= paid, gold >= goldNeeded, respecPoints, gold);
    }

    /// <summary>A short fingerprint of a preset's allocation (order does not matter): FNV-1a 64 over the sorted ids.</summary>
    public static string Token(IReadOnlyList<ushort> preset)
    {
        ulong hash = 14695981039346656037UL;
        foreach (ushort id in preset.Distinct().Order())
        {
            hash = (hash ^ (byte)id) * 1099511628211UL;
            hash = (hash ^ (byte)(id >> 8)) * 1099511628211UL;
        }
        return hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The preview token: the preset's allocation and the price the player saw. Apply recomputes both and
    /// refuses when either changed, so the player is never charged differently from what they confirmed.</summary>
    public static string Token(IReadOnlyList<ushort> preset, CostQuote q) =>
        Token(preset) + "-" + string.Join(".", q.PaidRemovals, q.RespecPointsNeeded, q.GoldNeeded,
            q.CoveredByFreeReset ? 1 : 0, q.Free ? 1 : 0);

    /// <summary>Distinct imported ids without the start node: what the preview calls "Imported nodes".</summary>
    public static int ImportedCount(AtlasGraphView g, IEnumerable<ushort> nodes) =>
        nodes.Where(id => id != g.Start).Distinct().Count();

    /// <summary>The three presets after the import: <paramref name="preset"/> holds <paramref name="target"/> (distinct,
    /// sorted, as the game keeps them); every other preset is copied unchanged.</summary>
    public static IReadOnlyList<ushort>[] NextPresets(IReadOnlyList<IReadOnlyList<ushort>> before, int preset,
        IReadOnlyList<ushort> target)
    {
        List<ushort> sorted = [.. target.Distinct().Order()];
        return [.. before.Select((p, i) => i == preset ? sorted : (IReadOnlyList<ushort>)p.ToList())];
    }

    /// <summary>What Apply pays, as the game's own handlers do: nothing in free mode or with the free reset covering the
    /// removals, else one respec point or the gold rate per paid removal by the player's choice. Like
    /// ChangeAtlasPassive, any allocation spends an unused free reset.</summary>
    public static PaymentDecision Decide(ImportPlan plan, CostQuote q, PaymentKind payment, bool hasFreeReset,
        int respecHeld, long goldHeld, uint goldPerNode)
    {
        bool paying = !q.Free && !q.CoveredByFreeReset && q.PaidRemovals > 0;
        bool payGold = paying && payment == PaymentKind.Gold;
        bool payRespec = paying && payment == PaymentKind.RespecPoints;
        bool spendReset = hasFreeReset && (plan.ToAllocate.Count > 0 || (q.CoveredByFreeReset && q.PaidRemovals > 0));
        string? error = payRespec && respecHeld < q.RespecPointsNeeded
                ? $"You need {q.RespecPointsNeeded} Atlas respec point(s); you have {respecHeld}."
            : payGold && goldHeld < q.GoldNeeded ? $"You need {q.GoldNeeded} gold; you have {goldHeld}."
            : null;
        return new PaymentDecision(payRespec, payGold, spendReset, error);
    }

    static bool IsOnGraph(AtlasGraphView g, ushort id) =>
        id != g.Start && g.Find(id) is { IsJustIcon: false } && g.Links.ContainsKey(id);

    static int Granted(AtlasGraphView g, ushort id) => g.Find(id)?.GrantedPoints ?? 0;

    /// <summary>The nodes of <paramref name="target"/> that <paramref name="budget"/> points (plus the points the kept
    /// nodes grant) pay for, taken breadth-first from the start; ties keep the link's order. A node is only reached
    /// through kept nodes, so the result stays connected.</summary>
    static HashSet<ushort> Trim(AtlasGraphView g, List<ushort> target, int budget)
    {
        var order = new Dictionary<ushort, int>();
        for (int i = 0; i < target.Count; i++) order.TryAdd(target[i], i);
        var kept = new HashSet<ushort>();
        var seen = new HashSet<ushort>();
        int grants = 0;
        List<ushort> level = Next(g.Start);
        while (level.Count > 0)
        {
            var next = new List<ushort>();
            foreach (ushort id in level)
            {
                if (kept.Count + 1 > budget + grants + Granted(g, id)) continue;
                kept.Add(id);
                grants += Granted(g, id);
                next.AddRange(Next(id));
            }
            level = next;
        }
        return kept;

        List<ushort> Next(ushort from) => g.Links.TryGetValue(from, out var links)
            ? links.Where(n => order.ContainsKey(n) && seen.Add(n)).OrderBy(n => order[n]).ToList()
            : [];
    }

    static HashSet<ushort> Reached(AtlasGraphView g, IEnumerable<ushort> allocated)
    {
        var rest = allocated.ToHashSet();
        var seen = new HashSet<ushort>();
        var open = new Stack<ushort>();
        open.Push(g.Start);
        while (open.Count > 0)
            if (g.Links.TryGetValue(open.Pop(), out var next))
                foreach (ushort n in next)
                    if (rest.Contains(n) && seen.Add(n)) open.Push(n);
        return seen;
    }
}
