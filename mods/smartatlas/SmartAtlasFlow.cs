namespace Vaalytics.Mods.SmartAtlas;

public enum FlowState { Idle, Importing, PreviewReady, Applying, Success, Error }

/// <summary>
/// The Smart Atlas tab's state, without any UI: what the player may do next and the status line. A request is
/// handed out only from a state that allows it, so a second click while one is in flight does nothing.
/// </summary>
public sealed class SmartAtlasFlow
{
    public const string StatusIdle = "Waiting for an Atlas URL.";
    public const string StatusImporting = "Reading and validating the imported tree.";
    public const string StatusNoAnswerPreview = "The server did not answer. Is the Smart Atlas server half enabled?";
    public const string StatusNoAnswerApply = "The server did not answer. Reopen the Atlas to check whether it changed.";
    public const float AnswerTimeoutSeconds = 15f;
    public const int MaxLinkDisplay = 96;
    /// <summary>Longer than the longest delay Windows has before a held key repeats (1 s).</summary>
    public const long EnterRepeatMs = 1200;

    float _waited;
    bool _savedKnown;
    string? _enterName;
    long _enterAt;

    public FlowState State { get; private set; } = FlowState.Idle;
    public int TargetPreset { get; private set; }
    public AtlasLink? Link { get; private set; }
    public PreviewResult? Preview { get; private set; }
    public bool ValidPartOnly { get; private set; }
    public string Status { get; private set; } = StatusIdle;

    /// <summary>What the link line shows: the pasted link (shortened) or the saved tree's name.</summary>
    public string LinkDisplay { get; private set; } = "";

    /// <summary>The saved tree being previewed, or null for a pasted link.</summary>
    public string? SavedName { get; private set; }

    /// <summary>The previewed tree is a reset of the target Atlas to an empty tree.</summary>
    public bool IsReset => Link?.Source == AtlasLinkSource.Reset;

    /// <summary>The player's saved trees as the server last sent them, newest first.</summary>
    public IReadOnlyList<SavedTree> Saved { get; private set; } = [];
    public string SavedStatus { get; private set; } = "";
    public bool SavedOk { get; private set; } = true;

    bool Busy => State is FlowState.Importing or FlowState.Applying;

    /// <summary>Once per frame: a request the server never answers ends in an error instead of a stuck tab.</summary>
    public void Tick(float deltaSeconds)
    {
        if (!Busy) return;
        _waited += deltaSeconds;
        if (_waited < AnswerTimeoutSeconds) return;
        Fail(State == FlowState.Applying ? StatusNoAnswerApply : StatusNoAnswerPreview);
    }

    public bool CanImport => !Busy;

    public bool CanApply => State == FlowState.PreviewReady && Link is not null
        && Preview is { CanApply: true, IsNoOp: false };

    /// <summary>The full tree cannot be applied because of unknown or unreachable nodes, and the server allows
    /// applying the rest: offer a preview of the valid part (applied only after the player confirms it).</summary>
    public bool CanApplyValidPart => State == FlowState.PreviewReady && !ValidPartOnly && Link is not null
        && Preview is { CanApply: false, ValidPartAllowed: true } p && (p.Unknown.Length > 0 || p.Unreachable.Length > 0);

    public PreviewRequest? BeginImport(string? text, int preset)
    {
        if (!CanImport) return null;
        TargetPreset = preset;
        Preview = null;
        ValidPartOnly = false;
        SavedName = null;
        LinkDisplay = Shorten(text?.Trim() ?? "", MaxLinkDisplay);
        if (!AtlasLinkDecoder.TryDecode(text, out AtlasLink? link, out string? error))
        {
            Link = null;
            Fail(error ?? AtlasLinkDecoder.ErrorNotALink);
            return null;
        }
        Link = link;
        _waited = 0;
        State = FlowState.Importing;
        Status = StatusImporting;
        return Request(false);
    }

    /// <summary>Previews one of the player's saved trees into <paramref name="preset"/>, like a pasted link.</summary>
    public PreviewRequest? BeginImportSaved(SavedTree tree, int preset)
    {
        if (!CanImport || preset < 0 || preset >= ImportPlanner.PresetCount) return null;
        TargetPreset = preset;
        ValidPartOnly = false;
        SavedName = tree.Name;
        LinkDisplay = $"Saved tree \"{tree.Name}\"";
        Link = new AtlasLink(AtlasLinkSource.Saved, null, 0, tree.Nodes, 0);
        return Restart();
    }

    /// <summary>Previews emptying <paramref name="preset"/>: every node is refunded at the usual price.</summary>
    public PreviewRequest? BeginReset(int preset)
    {
        if (!CanImport || preset < 0 || preset >= ImportPlanner.PresetCount) return null;
        TargetPreset = preset;
        ValidPartOnly = false;
        SavedName = null;
        Link = new AtlasLink(AtlasLinkSource.Reset, null, 0, [], 0);
        LinkDisplay = ResetDisplay(preset);
        return Restart();
    }

    static string ResetDisplay(int preset) => $"Reset Atlas {preset + 1} to an empty tree";

    public void OnSavedList(SavedTreeList list)
    {
        Saved = list.Trees ?? [];
        SavedStatus = list.Message ?? "";
        SavedOk = list.Success;
        _savedKnown = true;
    }

    /// <summary>
    /// Enter in the name box: the name to save the target Atlas under, or null to save nothing. Unlike the Save button it
    /// never replaces a tree and never saves without a name. LECE raises Submitted for every key-down, so a held Enter
    /// comes again and again: first with the same name, then, once the save has cleared the box, with none.
    /// <paramref name="now"/> is a millisecond clock.
    /// </summary>
    public string? SubmitName(string? typed, long now)
    {
        string name = SavedTreeStore.CleanName(typed);
        if (name.Length == 0) return null;
        bool repeat = name == _enterName && now - _enterAt < EnterRepeatMs;
        (_enterName, _enterAt) = (name, now);
        if (repeat) return null;
        if (!_savedKnown)
        {
            (SavedOk, SavedStatus) = (false, "Your saved trees are still loading. Try again in a moment.");
            return null;
        }
        if (Saved.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) is { } used)
        {
            (SavedOk, SavedStatus) = (false, $"\"{used.Name}\" is already saved. Click Save to replace it.");
            return null;
        }
        return name;
    }

    public PreviewRequest? BeginValidPartPreview()
    {
        if (!CanApplyValidPart) return null;
        ValidPartOnly = true;
        Preview = null;
        _waited = 0;
        State = FlowState.Importing;
        Status = StatusImporting;
        return Request(true);
    }

    public void OnPreview(PreviewResult result)
    {
        if (State != FlowState.Importing || result.Preset != TargetPreset) return;
        Preview = result;
        State = FlowState.PreviewReady;
        Status = result.IsNoOp && result.CanApply ? $"Atlas {TargetPreset + 1} already matches this tree."
            : result.CanApply && result.SkippedForPoints > 0
                ? $"Not enough points: {result.SkippedForPoints} node(s) of the tree will be left out."
            : result.CanApply ? IsReset ? $"Ready: empties Atlas {TargetPreset + 1}." : $"Ready: {result.PointsRequired} points, all valid."
            : result.Errors.FirstOrDefault() ?? "This tree cannot be applied.";
    }

    public ApplyRequest? BeginApply(PaymentKind payment)
    {
        if (!CanApply) return null;
        _waited = 0;
        State = FlowState.Applying;
        Status = $"Configuring Atlas {TargetPreset + 1}.";
        return new ApplyRequest(TargetPreset, [.. Link!.Nodes], ValidPartOnly, payment, Preview!.Token);
    }

    public void OnApply(ApplyResult result)
    {
        if (State != FlowState.Applying) return;
        if (result.Success && result.Verified)
        {
            State = FlowState.Success;
            Status = $"Atlas {TargetPreset + 1} successfully configured.";
        }
        else Fail(string.IsNullOrWhiteSpace(result.Message) ? "The import failed." : result.Message);
    }

    /// <summary>The preview belongs to one preset: choosing another one previews the same tree there again (or
    /// only selects it when there is no tree yet). Returns the request to send, if any.</summary>
    public PreviewRequest? SelectPreset(int preset)
    {
        if (Busy || preset < 0 || preset >= ImportPlanner.PresetCount) return null;
        if (preset == TargetPreset && State != FlowState.Error && (Link is null || Preview is not null)) return null;
        TargetPreset = preset;
        ValidPartOnly = false;
        if (IsReset) LinkDisplay = ResetDisplay(preset);
        if (Link is null)
        {
            Reset();
            return null;
        }
        return Restart();
    }

    public void Clear()
    {
        if (Busy) return;
        Link = null;
        SavedName = null;
        LinkDisplay = "";
        Reset();
    }

    public static string Shorten(string text, int max) =>
        text.Length <= max ? text : string.Concat(text.AsSpan(0, max - 3), "...");

    PreviewRequest Restart()
    {
        Preview = null;
        _waited = 0;
        State = FlowState.Importing;
        Status = StatusImporting;
        return Request(false);
    }

    void Reset()
    {
        Preview = null;
        ValidPartOnly = false;
        State = FlowState.Idle;
        Status = StatusIdle;
    }

    void Fail(string message)
    {
        State = FlowState.Error;
        Status = message;
    }

    PreviewRequest Request(bool validPart) =>
        new(TargetPreset, [.. Link!.Nodes], Link.Source.ToString(), Link.League, validPart);
}
