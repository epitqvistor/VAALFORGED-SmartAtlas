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
    public const string StatusReady = "The tree is valid and ready to apply.";
    public const string StatusNoAnswerPreview = "The server did not answer. Is the Smart Atlas server half enabled?";
    public const string StatusNoAnswerApply = "The server did not answer. Reopen the Atlas to check whether it changed.";
    public const float AnswerTimeoutSeconds = 15f;

    float _waited;

    public FlowState State { get; private set; } = FlowState.Idle;
    public int TargetPreset { get; private set; }
    public AtlasLink? Link { get; private set; }
    public PreviewResult? Preview { get; private set; }
    public bool ValidPartOnly { get; private set; }
    public string Status { get; private set; } = StatusIdle;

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
            : result.CanApply ? StatusReady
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

    /// <summary>The preview belongs to one preset: choosing another one drops it.</summary>
    public void SelectPreset(int preset)
    {
        if (Busy || preset < 0 || preset >= ImportPlanner.PresetCount) return;
        if (preset == TargetPreset && State == FlowState.Idle) return;
        TargetPreset = preset;
        Reset();
    }

    public void Clear()
    {
        if (Busy) return;
        Link = null;
        Reset();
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
