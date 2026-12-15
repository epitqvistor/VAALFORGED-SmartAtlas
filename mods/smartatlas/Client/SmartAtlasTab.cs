using System.Globalization;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.SmartAtlas.Client;

/// <summary>
/// The "Smart Atlas" tab inside All The Commands. The layout is <see cref="SmartAtlasProtocol.TabUiPath"/> (a Label made
/// in code has no font and draws nothing); this class finds its controls, sets their text and forwards clicks. The
/// link comes from the clipboard (Paste link), never from a TextBox. The state lives in <see cref="SmartAtlasFlow"/>.
/// </summary>
internal sealed class SmartAtlasTab(IClientContext context, SmartAtlasFlow flow, Action<PreviewRequest> sendPreview,
    Action<ApplyRequest> sendApply, Action<SavedTreeRequest> sendSaved)
{
    // All The Commands 2.1's Theme (src/Client/Ui/Theme.cs): black, red, warm white. Gold is its heading colour;
    // accent red is never a text colour. Picked and primary captions are white on red.
    const string Gold = "rgb(255, 122, 92)";
    const string White = "rgb(255, 255, 255)";
    const string Text = "rgb(255, 246, 238)";
    const string TextMuted = "rgb(224, 207, 198)";
    const string TextFaint = "rgb(196, 174, 164)";
    const string Success = "rgb(182, 245, 168)";
    const string Warning = "rgb(255, 211, 107)";
    const string Error = "rgb(255, 179, 163)";
    const string ButtonText = Text;
    const string Disabled = "rgb(150, 128, 120)";
    const string LinkHint = "Copy a link, then press Paste link.";
    const int RowCount = 10;

    sealed record Btn(IButton? Button, ILabel? Caption, IUiControl? Highlight);
    sealed record SavedRow(IUiControl? Frame, ILabel? Name, ILabel? Info, Btn Load, Btn Delete);

    IUiWindow? _layout;
    ILabel? _link, _status, _statusDetail, _savedStatus, _savedEmpty;
    IUiControl? _statusOk, _statusError;
    Btn? _paste, _clear, _apply, _validPart, _payment;
    readonly Btn?[] _targets = new Btn?[ImportPlanner.PresetCount];
    Btn? _save, _reset;
    ITextBox? _saveName;
    readonly List<(ILabel? Label, ILabel? Value)> _rows = [];
    readonly List<SavedRow> _saved = [];
    PaymentKind _pay = PaymentKind.RespecPoints;
    bool _armed;
    string? _armedDelete;
    string _lastStatus = "";

    public void Build(IUiControl page)
    {
        _layout = LoadLayout(page);
        if (_layout is not { } l) return;

        _link = l.Find<ILabel>("link_value");
        _status = l.Find<ILabel>("status_value");
        _statusDetail = l.Find<ILabel>("status_detail");
        _statusOk = l.Find<IUiControl>("status_bar_ok");
        _statusError = l.Find<IUiControl>("status_bar_error");
        _savedStatus = l.Find<ILabel>("saved_status");
        _savedEmpty = l.Find<ILabel>("saved_empty");

        _paste = Wire(l, "paste", OnPaste);
        _save = Wire(l, "save", OnSave);
        _reset = Wire(l, "reset", OnReset);
        _saveName = l.Find<ITextBox>("save_name_box");
        if (_saveName is not null)
        {
            try
            {
                _saveName.MaxLength = SavedTreeStore.MaxNameLength;
                _saveName.Submitted += _ => OnSave();
            }
            catch (Exception ex) { context.Logger.Warn($"Smart Atlas: the name box could not be set up: {ex.Message}"); }
        }
        _clear = Wire(l, "clear", OnClear);
        _apply = Wire(l, "apply", OnApply);
        _validPart = Wire(l, "valid_part", OnValidPart);
        _payment = Wire(l, "payment", OnPayment);
        for (int i = 0; i < ImportPlanner.PresetCount; i++)
        {
            int preset = i;
            _targets[i] = Wire(l, $"target_{i + 1}", () => OnTarget(preset));
        }
        for (int i = 0; i < RowCount; i++)
            _rows.Add((l.Find<ILabel>($"row_{i}_label"), l.Find<ILabel>($"row_{i}_value")));
        for (int i = 0; i < RowCount; i++)
        {
            int row = i;
            _saved.Add(new SavedRow(l.Find<IUiControl>($"saved_{i}_row"), l.Find<ILabel>($"saved_{i}_name"),
                l.Find<ILabel>($"saved_{i}_info"), Wire(l, $"saved_{i}_load", () => OnLoad(row)),
                Wire(l, $"saved_{i}_delete", () => OnDelete(row))));
        }
        Refresh();
    }

    public void Shown()
    {
        sendSaved(new SavedTreeRequest(SavedTreeAction.List));
        Refresh();
    }

    public void Frame(float deltaSeconds)
    {
        FlowState before = flow.State;
        flow.Tick(deltaSeconds);
        if (flow.State != before) Refresh();
    }

    public void Closed()
    {
        _layout = null;
        _link = _status = _statusDetail = _savedStatus = _savedEmpty = null;
        _statusOk = _statusError = null;
        _paste = _clear = _apply = _validPart = _payment = null;
        Array.Clear(_targets);
        _save = _reset = null;
        _saveName = null;
        _rows.Clear();
        _saved.Clear();
        _armed = false;
        _armedDelete = null;
    }

    /// <summary>Redraws everything from the flow; safe to call while the window is closed.</summary>
    public void Refresh()
    {
        if (flow.Status != _lastStatus)
        {
            _lastStatus = flow.Status;
            AtcTabs.Status($"Smart Atlas: {flow.Status}");
        }
        if (_layout is null) return;

        if (!flow.CanApply) _armed = false;
        int target = flow.TargetPreset;

        if (_link is not null)
        {
            bool has = flow.LinkDisplay.Length > 0;
            _link.Text = has ? flow.LinkDisplay : LinkHint;
            _link.ForegroundColor = has ? Text : TextFaint;
        }
        Set(_paste, flow.CanImport);
        Set(_clear, flow.CanImport && (flow.Link is not null || flow.State != FlowState.Idle));
        for (int i = 0; i < _targets.Length; i++)
        {
            Set(_targets[i], flow.CanImport);
            if (_targets[i]?.Highlight is { } h) h.Visible = i == target;
            if (_targets[i]?.Caption is { } c) c.ForegroundColor = i == target ? White : ButtonText;
        }

        var rows = PreviewRows.Build(flow.Link, flow.Preview, target, flow.SavedName);
        for (int i = 0; i < _rows.Count; i++)
        {
            bool has = i < rows.Count;
            if (_rows[i].Label is { } label) { label.Visible = has; if (has) label.Text = rows[i].Label; }
            if (_rows[i].Value is { } value)
            {
                value.Visible = has;
                if (!has) continue;
                value.Text = rows[i].Value;
                value.ForegroundColor = rows[i].Label is "Problems" or "Note" && rows[i].Value != PreviewRows.Missing ? Warning : Text;
            }
        }

        bool paid = flow.Preview is { FreeMode: false, FreeReset: false, RespecPointsNeeded: > 0 };
        if (flow.Preview is { CanPayRespec: false, CanPayGold: true } && _pay == PaymentKind.RespecPoints)
            _pay = PaymentKind.Gold;
        Show(_payment, paid && flow.State == FlowState.PreviewReady);
        Caption(_payment, _pay == PaymentKind.Gold
            ? $"Pay with: gold ({N(flow.Preview?.GoldNeeded ?? 0)})"
            : $"Pay with: respec points ({N(flow.Preview?.RespecPointsNeeded ?? 0)})");
        Show(_validPart, flow.CanApplyValidPart);
        Set(_apply, flow.CanApply);
        Set(_reset, flow.CanImport);
        Caption(_reset, $"Reset Atlas {target + 1} to empty");
        Caption(_apply, flow.IsReset
            ? _armed ? $"Click again to reset Atlas {target + 1}" : $"Reset Atlas {target + 1}"
            : _armed ? $"Click again to apply to Atlas {target + 1}" : $"Import and apply to Atlas {target + 1}");
        if (_apply?.Caption is { } applyCaption) applyCaption.ForegroundColor = _armed ? Warning : flow.CanApply ? White : Disabled;

        if (_status is not null)
        {
            _status.Text = flow.Status;
            _status.ForegroundColor = flow.State switch
            {
                FlowState.Success => Success,
                FlowState.Error => Error,
                FlowState.PreviewReady when !flow.CanApply || flow.Preview is { SkippedForPoints: > 0 } => Warning,
                _ => Text,
            };
        }
        // A result sits on a green or red bar.
        if (_statusOk is not null) _statusOk.Visible = flow.State == FlowState.Success;
        if (_statusError is not null) _statusError.Visible = flow.State == FlowState.Error;
        if (_statusDetail is not null)
            _statusDetail.Text = _armed && flow.IsReset ? $"This empties Atlas {target + 1}. Click the button again to confirm."
                : _armed ? $"This replaces the tree in Atlas {target + 1}. Click the button again to confirm."
                : flow.State == FlowState.PreviewReady && flow.Preview is { Errors.Length: > 1 } bad
                    ? SmartAtlasFlow.Shorten("Also: " + string.Join(" · ", bad.Errors.Skip(1)), 84)
                : flow.State == FlowState.PreviewReady && flow.CanApply ? "Check the preview, then press the button below it."
                : flow.State == FlowState.Idle && flow.Link is null ? "Paste a link, or Load one of your saved trees."
                : "";

        RefreshSaved();
    }

    void RefreshSaved()
    {
        IReadOnlyList<SavedTree> trees = flow.Saved;
        if (_savedStatus is not null)
        {
            _savedStatus.Text = flow.SavedStatus;
            _savedStatus.ForegroundColor = flow.SavedOk ? Success : Error;
        }
        if (_savedEmpty is not null) _savedEmpty.Visible = trees.Count == 0;
        for (int i = 0; i < _saved.Count; i++)
        {
            SavedRow row = _saved[i];
            bool has = i < trees.Count;
            if (row.Frame is { } frame) frame.Visible = has;
            if (!has) continue;
            SavedTree t = trees[i];
            if (row.Name is { } name) name.Text = t.Name;
            if (row.Info is { } info) info.Text = $"from Atlas {t.Preset + 1} · {N(t.Nodes.Length)} nodes";
            Set(row.Load, flow.CanImport);
            bool armed = _armedDelete == t.Id;
            Caption(row.Delete, armed ? "Sure?" : "Delete");
            if (row.Delete.Caption is { } c) c.ForegroundColor = armed ? Warning : ButtonText;
        }
        Set(_save, true);

    }

    void OnPaste()
    {
        Disarm();
        string? text = context.Game.Clipboard.GetText();
        if (flow.BeginImport(text, flow.TargetPreset) is { } request) sendPreview(request);
        Refresh();
    }

    void OnClear()
    {
        if (!flow.CanImport) return;
        Disarm();
        flow.Clear();
        Refresh();
    }

    void OnTarget(int preset)
    {
        Disarm();
        if (flow.SelectPreset(preset) is { } request) sendPreview(request);
        Refresh();
    }

    void OnReset()
    {
        Disarm();
        if (flow.BeginReset(flow.TargetPreset) is { } request) sendPreview(request);
        Refresh();
    }

    void OnPayment()
    {
        Disarm();
        _pay = _pay == PaymentKind.Gold ? PaymentKind.RespecPoints : PaymentKind.Gold;
        Refresh();
    }

    void OnValidPart()
    {
        Disarm();
        if (flow.BeginValidPartPreview() is { } request) sendPreview(request);
        Refresh();
    }

    /// <summary>Two clicks: the first arms the button and names the preset, the second sends the request.</summary>
    void OnApply()
    {
        _armedDelete = null;
        if (!flow.CanApply) return;
        if (!_armed)
        {
            _armed = true;
            Refresh();
            return;
        }
        _armed = false;
        if (flow.BeginApply(_pay) is { } request) sendApply(request);
        Refresh();
    }

    /// <summary>Saves the target Atlas under the typed name (blank: Atlas and time); the same name replaces that tree.</summary>
    void OnSave()
    {
        Disarm();
        string? name = null;
        try { name = _saveName?.Text; }
        catch (Exception ex) { context.Logger.Warn($"Smart Atlas: the name box could not be read: {ex.Message}"); }
        sendSaved(new SavedTreeRequest(SavedTreeAction.Save, flow.TargetPreset, null, SavedTreeStore.CleanName(name)));
        try { if (_saveName is not null && !string.IsNullOrEmpty(name)) _saveName.Text = ""; }
        catch (Exception) { /* the box keeps the name; saving worked anyway */ }
        Refresh();
    }

    void OnLoad(int row)
    {
        Disarm();
        if (row < flow.Saved.Count && flow.BeginImportSaved(flow.Saved[row], flow.TargetPreset) is { } request)
            sendPreview(request);
        Refresh();
    }

    /// <summary>Two clicks: "Delete" becomes "Sure?", and only the second click deletes.</summary>
    void OnDelete(int row)
    {
        _armed = false;
        if (row >= flow.Saved.Count) return;
        string id = flow.Saved[row].Id;
        if (_armedDelete != id)
        {
            _armedDelete = id;
            Refresh();
            return;
        }
        _armedDelete = null;
        sendSaved(new SavedTreeRequest(SavedTreeAction.Delete, 0, id));
        Refresh();
    }

    void Disarm()
    {
        _armed = false;
        _armedDelete = null;
    }

    IUiWindow? LoadLayout(IUiControl page)
    {
        IUiService ui = context.Game.Ui;
        (float Width, float Height)? size = AtcTabs.PageSize();
        string path = SmartAtlasProtocol.TabUiFor(size?.Width);
        IUiWindow direct = ui.CreateWindowInto(page, path, "sa_tab");
        if (direct.NativeHandle != nint.Zero) return direct;
        context.Logger.Warn($"Loading {path} into the tab page failed; retrying inside a plain frame.");
        IUiControl host = ui.CreateFrame(page, "sa_tab_host");
        host.SetPosition(0f, 0f);
        host.SetSize(size?.Width + 12f ?? 1424f, size?.Height + 12f ?? 820f);
        IUiWindow hosted = ui.CreateWindowInto(host, path, "sa_tab_hosted");
        if (hosted.NativeHandle != nint.Zero) return hosted;
        host.Visible = false;
        context.Logger.Error($"The game could not load {path}; see nativemods-shim.log. /smartatlas still works in chat.");
        AtcTabs.Status("Smart Atlas: the tab layout did not load; use /smartatlas in chat.");
        return null;
    }

    Btn Wire(IUiWindow layout, string name, Action onClick)
    {
        IButton? button = layout.Find<IButton>($"{name}_button");
        if (button is not null)
            button.Clicked += () =>
            {
                try { onClick(); }
                catch (Exception ex) { context.Logger.Warn($"Smart Atlas: {name} failed: {ex.Message}"); }
            };
        else context.Logger.Warn($"Smart Atlas: {name}_button is missing from {SmartAtlasProtocol.TabUiPath}.");
        return new Btn(button, layout.Find<ILabel>($"{name}_label"), layout.Find<IUiControl>($"{name}_highlight"));
    }

    static void Set(Btn? b, bool enabled)
    {
        if (b?.Button is { } button) button.Enabled = enabled;
        if (b?.Caption is { } caption) caption.ForegroundColor = enabled ? ButtonText : Disabled;
    }

    static void Show(Btn? b, bool visible)
    {
        if (b?.Button is { } button) button.Visible = visible;
    }

    static void Caption(Btn? b, string text)
    {
        if (b?.Caption is { } caption && caption.Text != text) caption.Text = text;
    }

    static string N(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
