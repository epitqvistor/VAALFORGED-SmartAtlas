using LocalExile.Client.Sdk;

namespace Vaalytics.Mods.SmartAtlas.Client;

/// <summary>
/// LECE client half of Smart Atlas: the "Smart Atlas" tab inside All The Commands, talking to the server half on the
/// "smartatlas" channel. LECE loads it only when All The Commands is loaded (nativeClient.depends).
/// </summary>
public sealed class SmartAtlasClientMod : IClientMod
{
    IClientContext? _context;
    SmartAtlasFlow? _flow;
    SmartAtlasTab? _tab;
    readonly List<IDisposable> _subscriptions = [];

    public void Load(IClientContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _flow = new SmartAtlasFlow();
        _tab = new SmartAtlasTab(context, _flow,
            request => context.Net.Send(request, SmartAtlasProtocol.PreviewRequestType),
            request => context.Net.Send(request, SmartAtlasProtocol.ApplyRequestType),
            request => context.Net.Send(request, SmartAtlasProtocol.SavedTreeRequestType));

        _subscriptions.Add(context.Net.On<PreviewResult>(r => OnGameThread(() => { _flow?.OnPreview(r); _tab?.Refresh(); }),
            SmartAtlasProtocol.PreviewResultType));
        _subscriptions.Add(context.Net.On<ApplyResult>(r => OnGameThread(() => { _flow?.OnApply(r); _tab?.Refresh(); }),
            SmartAtlasProtocol.ApplyResultType));
        _subscriptions.Add(context.Net.On<SavedTreeList>(r => OnGameThread(() => { _flow?.OnSavedList(r); _tab?.Refresh(); }),
            SmartAtlasProtocol.SavedTreeListType));

        SmartAtlasTab tab = _tab;
        bool registered = AtcTabs.Register(SmartAtlasProtocol.ModId, ("Smart Atlas", tab.Build, tab.Shown, tab.Frame, tab.Closed));
        context.Logger.Info(registered
            ? "Loaded smartatlas client module (tab registered in All The Commands)."
            : "Loaded smartatlas client module, but the All The Commands tab registry has an unexpected shape; use /smartatlas in chat.");
    }

    public void Unload()
    {
        // Remove the tab first, so All The Commands never calls into this unloading context.
        AtcTabs.Unregister(SmartAtlasProtocol.ModId);
        foreach (IDisposable subscription in _subscriptions)
        {
            try { subscription.Dispose(); }
            catch { }
        }
        _subscriptions.Clear();
        _tab?.Closed();
        _tab = null;
        _flow = null;
        _context = null;
    }

    void OnGameThread(Action action)
    {
        if (_context is not { } context) return;
        if (context.Scheduler.IsOnGameThread) action();
        else context.Scheduler.RunOnGameThread(action);
    }
}
