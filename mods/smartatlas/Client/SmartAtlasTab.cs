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
    // All The Commands' Theme (src/Client/Ui/Theme.cs): black, red, warm white. Gold is its heading colour;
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
    const string DisabledOnRed = "rgb(236, 178, 168)";
    const string LinkHint = "Copy a link, then press Paste link.";

    sealed record Btn(IButton? Button, ILabel? Caption, IUiControl? Highlight);
    sealed record PassiveRow(IUiControl Frame, ILabel? Name, ILabel? Points);
    sealed record Pager(Btn Prev, Btn Next, Btn[] Pages);
    sealed record SavedRow(IUiControl? Frame, ILabel? Name, ILabel? Info, Btn Load, Btn Delete);

    IUiWindow? _layout;
    ILabel? _link, _status, _statusDetail, _savedStatus, _savedEmpty, _passiveEmpty;
    TabSizes? _sizes;
    readonly List<PassiveRow> _passives = [];
    Pager? _passivePager, _savedPager;
    int _passivePage, _savedPage;
    PreviewResult? _shown;
    readonly IUiControl?[] _done = new IUiControl?[3];
    IUiControl? _statusOk, _statusError, _detailsRule;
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
        _detailsRule = l.Find<IUiControl>("details_rule");
        _savedStatus = l.Find<ILabel>("saved_status");
        _savedEmpty = l.Find<ILabel>("saved_empty");
        _passiveEmpty = l.Find<ILabel>("passive_empty");
        (_done[0], _done[1], _done[2]) = (l.Find<IUiControl>("link_caption_done"), l.Find<IUiControl>("preview_caption_done"),
            l.Find<IUiControl>("apply_caption_done"));

        _paste = Wire(l, "paste", OnPaste);
        _save = Wire(l, "save", OnSave);
        _reset = Wire(l, "reset", OnReset);
        _saveName = l.Find<ITextBox>("save_name_box");
        if (_saveName is not null)
        {
            try
            {
                _saveName.MaxLength = SavedTreeStore.MaxNameLength;
                _saveName.Submitted += OnEnter;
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
        // As many rows as the layout has: an older All The Commands gets one without the passives' table and the pagers.
        for (int i = 0; l.Find<ILabel>($"row_{i}_label") is { } label; i++)
            _rows.Add((label, l.Find<ILabel>($"row_{i}_value")));
        for (int i = 0; l.Find<IUiControl>($"passive_{i}_row") is { } row; i++)
            _passives.Add(new PassiveRow(row, l.Find<ILabel>($"passive_{i}_name"), l.Find<ILabel>($"passive_{i}_points")));
        for (int i = 0; l.Find<IUiControl>($"saved_{i}_row") is { } frame; i++)
        {
            int row = i;
            _saved.Add(new SavedRow(frame, l.Find<ILabel>($"saved_{i}_name"),
                l.Find<ILabel>($"saved_{i}_info"), Wire(l, $"saved_{i}_load", () => OnLoad(row)),
                Wire(l, $"saved_{i}_delete", () => OnDelete(row))));
        }
        if (_sizes is not null)
        {
            _passivePager = WirePager(l, "passive", page => _passivePage = page, () => _passivePage);
            _savedPager = WirePager(l, "saved", page => _savedPage = page, () => _savedPage);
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
        _link = _status = _statusDetail = _savedStatus = _savedEmpty = _passiveEmpty = null;
        Array.Clear(_done);
        _passives.Clear();
        _passivePager = _savedPager = null;
        _sizes = null;
        _statusOk = _statusError = _detailsRule = null;
        _paste = _clear = _apply = _validPart = _payment = null;
        Array.Clear(_targets);
        _save = _reset = null;
        if (_saveName is not null) _saveName.Submitted -= OnEnter;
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

        var rows = PreviewRows.Build(flow.Link, flow.Preview, flow.SavedName);
        for (int i = 0; i < _rows.Count; i++)
        {
            bool has = i < rows.Count;
            if (_rows[i].Label is { } label) { label.Visible = has; if (has) label.Text = rows[i].Label; }
            if (_rows[i].Value is { } value)
            {
                value.Visible = has;
                if (!has) continue;
                value.Text = rows[i].Value;
                value.ForegroundColor = rows[i].Label is "Unknown" or "Cut off" or "Note"
                    || rows[i].Label == "Problems" && flow.Preview is { Errors.Length: > 0 }
                    || rows[i].Label == "Points" && flow.Preview is { SkippedForPoints: > 0 } ? Warning : Text;
            }
        }

        ShowPassives();

        bool paid = flow.Preview is { FreeMode: false, FreeReset: false, RespecPointsNeeded: > 0 };
        if (flow.Preview is { CanPayRespec: false, CanPayGold: true } && _pay == PaymentKind.RespecPoints)
            _pay = PaymentKind.Gold;
        // Both stay in view, dimmed while there is nothing to pay or to leave out.
        Show(_payment, true);
        Set(_payment, paid && flow.State == FlowState.PreviewReady);
        Caption(_payment, _pay == PaymentKind.Gold && paid
            ? $"Pay with: gold ({N(flow.Preview!.GoldNeeded)})"
            : paid ? $"Pay with: respec points ({N(flow.Preview!.RespecPointsNeeded)})" : "Pay with: respec points");
        Show(_validPart, true);
        Set(_validPart, flow.CanApplyValidPart);
        Set(_apply, flow.CanApply);
        Set(_reset, flow.CanImport);
        Caption(_reset, $"Reset Atlas {target + 1} to empty");
        Caption(_apply, flow.IsReset
            ? _armed ? $"Click again to reset Atlas {target + 1}" : $"Reset Atlas {target + 1}"
            : _armed ? $"Click again to apply to Atlas {target + 1}" : $"Import and apply to Atlas {target + 1}");
        if (_apply?.Caption is { } applyCaption) applyCaption.ForegroundColor = _armed ? Warning : flow.CanApply ? White : DisabledOnRed;

        if (_status is not null)
        {
            _status.Text = flow.Status;
            _status.ForegroundColor = flow.State switch
            {
                FlowState.Success => Success,
                FlowState.Error => Error,
                FlowState.PreviewReady when !flow.CanApply || flow.Preview is { SkippedForPoints: > 0 } => Warning,
                FlowState.PreviewReady => Success,
                _ => Text,
            };
        }
        PlaceStatus();
        if (_done[0] is { } chosen) chosen.Visible = flow.Link is not null;
        if (_done[1] is { } checkedStep) checkedStep.Visible = flow.CanApply || flow.State is FlowState.Applying or FlowState.Success;
        if (_done[2] is { } applied) applied.Visible = flow.State == FlowState.Success;
        // A result sits on a green or red bar.
        if (_statusOk is not null) _statusOk.Visible = flow.State == FlowState.Success;
        if (_statusError is not null) _statusError.Visible = flow.State == FlowState.Error;
        if (_statusDetail is not null)
            _statusDetail.Text = _armed && flow.IsReset ? $"This empties Atlas {target + 1}. Click the button again to confirm."
                : _armed ? $"This replaces the tree in Atlas {target + 1}. Click the button again to confirm."
                : flow.State == FlowState.PreviewReady && flow.Preview is { Errors.Length: > 1 } bad
                    ? SmartAtlasFlow.Shorten("Also: " + string.Join(" · ", bad.Errors.Skip(1)), 72)
                : flow.State == FlowState.PreviewReady && flow.CanApply ? "Check the preview, then press the red button."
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
        _savedPage = ShowPager(_savedPager, _savedPage, trees.Count, _saved.Count, _sizes?.Saved ?? 0f);
        for (int i = 0; i < _saved.Count; i++)
        {
            SavedRow row = _saved[i];
            int at = SavedIndex(i);
            bool has = at < trees.Count;
            if (row.Frame is { } frame) frame.Visible = has;
            if (!has) continue;
            SavedTree t = trees[at];
            if (row.Name is { } name) name.Text = t.Name;
            if (row.Info is { } info) info.Text = $"{N(t.Nodes.Length)} points · Atlas {t.Preset + 1}";
            if (_sizes is { } s)
            {
                bool two = s.WrapsName(t.Name);
                float wide = s.SavedRowWidth - TabSizes.SavedButtons;
                Place(row.Name, 0f, two ? 4f : 20f, wide, two ? 64f : 38f, s.SavedRowWidth, TabSizes.SavedRowHeight);
                Place(row.Info, 0f, two ? 68f : 58f, wide, 28f, s.SavedRowWidth, TabSizes.SavedRowHeight);
            }
            Set(row.Load, flow.CanImport);
            bool armed = _armedDelete == t.Id;
            Caption(row.Delete, armed ? "Sure?" : "Delete");
            if (row.Delete.Caption is { } c) c.ForegroundColor = armed ? Warning : ButtonText;
        }
        if (_save?.Caption is { } save) save.ForegroundColor = White;
    }

    int SavedIndex(int row) => _savedPage * _saved.Count + row;

    /// <summary>The tree that would be applied, counted by mechanic; nothing under an All The Commands before 2.0.</summary>
    void ShowPassives()
    {
        if (_passives.Count == 0) return;
        if (!ReferenceEquals(_shown, flow.Preview)) (_shown, _passivePage) = (flow.Preview, 0);
        PassivePoints[] all = flow.Preview?.Passives ?? [];
        _passivePage = ShowPager(_passivePager, _passivePage, all.Length, _passives.Count, _sizes?.Preview ?? 0f);
        for (int i = 0; i < _passives.Count; i++)
        {
            int at = _passivePage * _passives.Count + i;
            _passives[i].Frame.Visible = at < all.Length;
            if (at >= all.Length) continue;
            if (_passives[i].Name is { } name) name.Text = all[at].Name;
            if (_passives[i].Points is { } points) points.Text = N(all[at].Points);
        }
        if (_passiveEmpty is null) return;
        _passiveEmpty.Visible = all.Length == 0;
        _passiveEmpty.Text = flow.State == FlowState.Importing ? "Reading the tree."
            : flow.Preview is null ? "Paste a link, or Load a saved tree, to see its passives here."
            : flow.IsReset ? $"Atlas {flow.TargetPreset + 1} will be empty."
            : flow.Preview.Passives is null ? "The server half is older than 1.7.0 and does not list the passives."
            : "No passives to allocate.";
    }

    /// <summary>The status box is as tall as its text; the line about what to do next and the details come under it.</summary>
    void PlaceStatus()
    {
        if (_sizes is not { } s) return;
        float tall = s.StatusHeight(flow.Status), inner = s.StatusWidth - 2 * TabSizes.StatusInset;
        Place(_statusOk, TabSizes.Inset, TabSizes.StatusTop, s.StatusWidth, tall, s.Import, TabSizes.ApplyHeight);
        Place(_statusError, TabSizes.Inset, TabSizes.StatusTop, s.StatusWidth, tall, s.Import, TabSizes.ApplyHeight);
        Place(_status, TabSizes.Inset + TabSizes.StatusInset, TabSizes.StatusTop, inner, tall, s.Import, TabSizes.ApplyHeight);
        Place(_statusDetail, TabSizes.Inset + TabSizes.StatusInset, TabSizes.StatusTop + tall + TabSizes.DetailGap, inner,
            TabSizes.DetailHeight, s.Import, TabSizes.ApplyHeight);
        var (top, row) = s.Details(flow.Status);
        Place(_detailsRule, TabSizes.Inset, top, s.StatusWidth, 2f, s.Import, TabSizes.ApplyHeight);
        for (int i = 0; i < _rows.Count; i++)
        {
            Place(_rows[i].Label, TabSizes.Inset, top + 8f + i * row, 116f, row, s.Import, TabSizes.ApplyHeight);
            Place(_rows[i].Value, TabSizes.Inset + 120f, top + 8f + i * row, s.StatusWidth - 120f, row, s.Import, TabSizes.ApplyHeight);
        }
    }

    /// <summary>Shows &lt; 1 2 &gt; centred in its panel, or nothing for one page; returns the page, kept within the pages.</summary>
    static int ShowPager(Pager? pager, int page, int items, int size, float panel)
    {
        int pages = pager is null ? 1 : Math.Clamp((items + size - 1) / Math.Max(1, size), 1, pager.Pages.Length);
        page = Math.Clamp(page, 0, pages - 1);
        if (pager is null) return page;
        bool many = pages > 1;
        void At(Btn b, int index, bool visible)
        {
            Show(b, visible);
            if (visible) Place(b.Button, TabSizes.PagerLeft(index, pages + 2, panel), TabSizes.PagerTop, TabSizes.PagerEach,
                TabSizes.PagerHeight, panel, TabSizes.Height);
        }
        At(pager.Prev, 0, many);
        At(pager.Next, pages + 1, many);
        Set(pager.Prev, page > 0);
        Set(pager.Next, page < pages - 1);
        for (int i = 0; i < pager.Pages.Length; i++)
        {
            At(pager.Pages[i], i + 1, many && i < pages);
            if (pager.Pages[i].Highlight is { } h) h.Visible = i == page;
        }
        return page;
    }

    Pager WirePager(IUiWindow layout, string prefix, Action<int> goTo, Func<int> page)
    {
        void Go(int to)
        {
            Disarm();
            goTo(to);
            Refresh();
        }
        return new Pager(Wire(layout, $"{prefix}_prev", () => Go(page() - 1)), Wire(layout, $"{prefix}_next", () => Go(page() + 1)),
            [.. Enumerable.Range(0, 7).Select(i => Wire(layout, $"{prefix}_page_{i}", () => Go(i)))]);
    }

    /// <summary>A .ui file places from the parent's corner, SetPosition from its centre.</summary>
    static void Place(IUiControl? control, float left, float top, float width, float height, float parentWidth, float parentHeight)
    {
        if (control is null) return;
        control.SetSize(width, height);
        control.SetPosition(left - (parentWidth - width) / 2f, top - (parentHeight - height) / 2f);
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
    void OnSave() => Save(TypedName());

    /// <summary>Enter in the name box saves a new name once; see <see cref="SmartAtlasFlow.SubmitName"/>.</summary>
    void OnEnter(string _)
    {
        try
        {
            if (flow.SubmitName(TypedName(), Environment.TickCount64) is { } name) Save(name);
            else Refresh();
        }
        catch (Exception ex) { context.Logger.Warn($"Smart Atlas: Enter in the name box failed: {ex.Message}"); }
    }

    string? TypedName()
    {
        try { return _saveName is null ? null : AtcTabs.TextBoxes() is { } text ? text.Read(_saveName) : _saveName.Text; }
        catch (Exception ex)
        {
            context.Logger.Warn($"Smart Atlas: the name box could not be read: {ex.Message}");
            return null;
        }
    }

    void Save(string? name)
    {
        Disarm();
        _savedPage = 0; // the newest tree comes first
        sendSaved(new SavedTreeRequest(SavedTreeAction.Save, flow.TargetPreset, null, SavedTreeStore.CleanName(name)));
        try
        {
            if (_saveName is not null && !string.IsNullOrEmpty(name))
            {
                if (AtcTabs.TextBoxes() is { } text) text.Write(_saveName, "");
                else _saveName.Text = "";
            }
        }
        catch (Exception) { /* the box keeps the name; saving worked anyway */ }
        Refresh();
    }

    void OnLoad(int row)
    {
        Disarm();
        int at = SavedIndex(row);
        if (at < flow.Saved.Count && flow.BeginImportSaved(flow.Saved[at], flow.TargetPreset) is { } request)
            sendPreview(request);
        Refresh();
    }

    /// <summary>Two clicks: "Delete" becomes "Sure?", and only the second click deletes.</summary>
    void OnDelete(int row)
    {
        _armed = false;
        int at = SavedIndex(row);
        if (at >= flow.Saved.Count) return;
        string id = flow.Saved[at].Id;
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
        _sizes = TabSizes.For(size?.Width);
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
