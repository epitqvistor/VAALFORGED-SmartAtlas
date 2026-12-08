using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.SmartAtlas.Client;

/// <summary>
/// The "Smart Atlas" tab inside All The Commands. Controls are created by code (a code-created TextBox is the base
/// TextBox class, whose Text LECE reads and writes without raw access). The state lives in <see cref="SmartAtlasFlow"/>;
/// this class only draws it and forwards clicks. Colours are All The Commands' Theme values.
/// </summary>
internal sealed class SmartAtlasTab(IClientContext context, SmartAtlasFlow flow, Action<PreviewRequest> sendPreview,
    Action<ApplyRequest> sendApply)
{
    // AllTheCommands Theme (src/Client/Ui/Theme.cs).
    const string Gold = "rgb(210, 176, 116)";
    const string Text = "rgb(214, 206, 190)";
    const string TextMuted = "rgb(150, 140, 122)";
    const string TextFaint = "rgb(112, 104, 92)";
    const string Success = "rgb(150, 196, 120)";
    const string Warning = "rgb(222, 170, 84)";
    const string Error = "rgb(214, 96, 78)";

    const float Left = 16f, ValueX = 200f, RowGap = 26f;

    IUiControl? _page;
    ITextBox? _url;
    ILabel? _hint, _status;
    IButton? _import, _clear, _apply, _validPart, _payment;
    readonly IButton?[] _presets = new IButton?[3];
    readonly List<(ILabel Label, ILabel Value)> _rows = [];
    PaymentKind _pay = PaymentKind.RespecPoints;
    bool _armed;
    string _lastStatus = "";

    public void Build(IUiControl page)
    {
        _page = page;
        IUiService ui = context.Game.Ui;
        Label(ui, "SMART ATLAS", Left, 12f, 400f, Gold);
        Label(ui, "Import and automatically configure your Atlas Tree.", Left, 40f, 900f, TextMuted);

        _url = (ITextBox)ui.CreateControl(page, UiControlKind.TextBox, "sa_url");
        _url.SetPosition(Left, 76f);
        _url.SetSize(880f, 30f);
        _url.MaxLength = 4096;
        _url.Submitted += _ => OnImport();
        _hint = Label(ui, "Paste your PoE Ninja Atlas URL here...", Left, 110f, 880f, TextFaint);

        _clear = Button(ui, "Clear", 912f, 76f, 100f, OnClear);
        _import = Button(ui, "Import", 1024f, 76f, 120f, OnImport);

        Label(ui, "Target:", Left, 146f, 80f, TextMuted);
        for (int i = 0; i < _presets.Length; i++)
        {
            int preset = i;
            _presets[i] = Button(ui, $"Atlas {i + 1}", 100f + i * 124f, 140f, 112f, () => OnPreset(preset));
        }

        Label(ui, "Preview", Left, 192f, 200f, Gold);
        float y = 222f;
        foreach ((string label, _) in PreviewRows.Build(null, null, 0).Append(("Note", "")))
        {
            _rows.Add((Label(ui, label, Left, y, ValueX - Left - 8f, TextMuted), Label(ui, PreviewRows.Missing, ValueX, y, 1180f, Text)));
            y += RowGap;
        }

        _payment = Button(ui, "", Left, y + 12f, 300f, OnPayment);
        _apply = Button(ui, "IMPORT AND APPLY ATLAS", Left, y + 56f, 320f, OnApply);
        _validPart = Button(ui, "Preview valid part only", 352f, y + 56f, 260f, OnValidPart);
        _status = Label(ui, "", Left, y + 100f, 1300f, TextMuted);
        Refresh();
    }

    public void Shown() => Refresh();

    public void Frame(float deltaSeconds)
    {
        FlowState before = flow.State;
        flow.Tick(deltaSeconds);
        if (_hint is not null && _url is not null)
            _hint.Visible = string.IsNullOrEmpty(_url.Text);
        if (flow.State != before) Refresh();
    }

    public void Closed()
    {
        _page = null;
        _url = null;
        _hint = _status = null;
        _import = _clear = _apply = _validPart = _payment = null;
        Array.Clear(_presets);
        _rows.Clear();
        _armed = false;
    }

    /// <summary>Redraws everything from the flow; safe to call while the window is closed.</summary>
    public void Refresh()
    {
        if (flow.Status != _lastStatus)
        {
            _lastStatus = flow.Status;
            AtcTabs.Status($"Smart Atlas: {flow.Status}");
        }
        if (_page is null) return;

        if (!flow.CanApply) _armed = false;
        if (_import is not null) _import.Enabled = flow.CanImport;
        if (_clear is not null) _clear.Enabled = flow.CanImport;
        for (int i = 0; i < _presets.Length; i++)
            if (_presets[i] is { } b)
            {
                b.Text = i == flow.TargetPreset ? $"> Atlas {i + 1} <" : $"Atlas {i + 1}";
                b.Enabled = flow.CanImport;
            }

        var rows = PreviewRows.Build(flow.Link, flow.Preview, flow.TargetPreset);
        for (int i = 0; i < _rows.Count; i++)
        {
            bool has = i < rows.Count;
            _rows[i].Label.Visible = _rows[i].Value.Visible = has;
            if (!has) continue;
            _rows[i].Label.Text = rows[i].Label;
            _rows[i].Value.Text = rows[i].Value;
        }

        bool paid = flow.Preview is { FreeMode: false, FreeReset: false, RespecPointsNeeded: > 0 };
        if (flow.Preview is { CanPayRespec: false, CanPayGold: true } && _pay == PaymentKind.RespecPoints)
            _pay = PaymentKind.Gold;
        if (_payment is not null)
        {
            _payment.Visible = paid && flow.State == FlowState.PreviewReady;
            _payment.Text = _pay == PaymentKind.Gold ? "Pay with: gold" : "Pay with: respec points";
        }
        if (_apply is not null)
        {
            _apply.Enabled = flow.CanApply;
            _apply.Text = _armed ? $"CONFIRM: APPLY TO ATLAS {flow.TargetPreset + 1}" : "IMPORT AND APPLY ATLAS";
        }
        if (_validPart is not null) _validPart.Visible = flow.CanApplyValidPart;
        if (_status is not null)
        {
            _status.Text = $"Status: {flow.Status}";
            _status.ForegroundColor = flow.State switch
            {
                FlowState.Success => Success,
                FlowState.Error => Error,
                FlowState.PreviewReady when !flow.CanApply => Warning,
                _ => TextMuted,
            };
        }
    }

    void OnImport()
    {
        _armed = false;
        if (flow.BeginImport(_url?.Text, flow.TargetPreset) is { } request) sendPreview(request);
        Refresh();
    }

    void OnClear()
    {
        if (!flow.CanImport) return;
        if (_url is not null) _url.Text = "";
        _armed = false;
        flow.Clear();
        Refresh();
    }

    void OnPreset(int preset)
    {
        _armed = false;
        flow.SelectPreset(preset);
        Refresh();
    }

    void OnPayment()
    {
        _armed = false;
        _pay = _pay == PaymentKind.Gold ? PaymentKind.RespecPoints : PaymentKind.Gold;
        Refresh();
    }

    void OnValidPart()
    {
        _armed = false;
        if (flow.BeginValidPartPreview() is { } request) sendPreview(request);
        Refresh();
    }

    /// <summary>Two clicks: the first arms the button and names the preset, the second sends the request.</summary>
    void OnApply()
    {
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

    ILabel Label(IUiService ui, string text, float x, float y, float width, string colour)
    {
        ILabel label = ui.CreateLabel(_page!, text);
        label.SetPosition(x, y);
        label.SetSize(width, 24f);
        label.ForegroundColor = colour;
        return label;
    }

    IButton Button(IUiService ui, string text, float x, float y, float width, Action onClick)
    {
        IButton button = ui.CreateButton(_page!, text);
        button.SetPosition(x, y);
        button.SetSize(width, 30f);
        button.Clicked += () =>
        {
            try { onClick(); }
            catch (Exception ex) { context.Logger.Warn($"Smart Atlas: {text} failed: {ex.Message}"); }
        };
        return button;
    }
}
