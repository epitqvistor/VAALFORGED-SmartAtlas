using System.Runtime.CompilerServices;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>
/// Smart Atlas server half: previews and applies an Atlas tree import for one preset, from the client tab (LECE
/// channel "smartatlas") or the fallback chat command <c>/smartatlas</c>.
/// </summary>
public sealed class SmartAtlasMod : IMod, IDisposable
{
    sealed class PlayerState
    {
        public int Busy;
        public PreviewRequest? LastPreview;
        public string? LastToken;
    }

    readonly List<IDisposable> _handles = [];
    readonly ConditionalWeakTable<Player, PlayerState> _players = new();
    SmartAtlasSettings _settings = new();
    SmartAtlasBridge? _bridge;
    Action<string> _log = _ => { };
    bool _disposed;

    public void Load(IModContext mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        string owner = mod.Manifest.Id;
        _log = mod.Log;
        _settings = SmartAtlasSettings.Load(mod, _log);
        AtlasState.ResetCache();
        _bridge = new SmartAtlasBridge(
            (p, r) => Task.FromResult(Preview(p, r)),
            (p, r) => ApplyOnce(p, r),
            SavedTrees);

        _handles.Add(GameEvents.Packet(InstanceRulesets.ActionId).Add(owner, (p, m) => _bridge?.HandleAsync(p, m) ?? Task.FromResult(false)));
        _handles.Add(GameEvents.PlayerLeaving.Add(owner, (p, _) => { _players.Remove(p); return Task.CompletedTask; }));
        _handles.Add(GameEvents.Command(owner, "smartatlas", "/smartatlas preview|apply|help (import an Atlas tree link)", OnCommandAsync));
        _log($"loaded (cost {(_settings.Free ? "free" : "paid")}, valid part {(_settings.AllowValidPartApply ? "allowed" : "off")}, max {_settings.MaxNodesPerImport} nodes).");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        for (int i = _handles.Count - 1; i >= 0; i--)
        {
            try { _handles[i].Dispose(); }
            catch { }
        }
        _handles.Clear();
        _players.Clear();
        _bridge = null;
        AtlasState.ResetCache();
    }

    PreviewResult Preview(Player player, PreviewRequest request)
    {
        PreviewResult result = AtlasState.Preview(player, request, _settings);
        PlayerState state = _players.GetOrCreateValue(player);
        state.LastPreview = request;
        state.LastToken = result.Token;
        return result;
    }

    SavedTreeList SavedTrees(Player player, SavedTreeRequest request)
    {
        try { return SavedTreeService.Handle(player, request); }
        catch (Exception ex)
        {
            _log($"saved trees failed: {ex.GetType().Name}: {ex.Message}");
            return new SavedTreeList(false, "The saved trees could not be read or changed.", []);
        }
    }

    /// <summary>One apply at a time per player: a second click while one runs is refused, never queued.</summary>
    async Task<ApplyResult> ApplyOnce(Player player, ApplyRequest request)
    {
        PlayerState state = _players.GetOrCreateValue(player);
        if (Interlocked.Exchange(ref state.Busy, 1) == 1)
            return new ApplyResult(request.Preset, false, false, "An import is already running.", 0, 0);
        try { return await AtlasState.Apply(player, request, _settings, _log).ConfigureAwait(false); }
        catch (Exception ex)
        {
            _log($"apply failed: {ex.GetType().Name}: {ex.Message}");
            return new ApplyResult(request.Preset, false, false, "The import failed; nothing was confirmed. Reopen the Atlas to check it.", 0, 0);
        }
        finally { Volatile.Write(ref state.Busy, 0); }
    }

    async Task OnCommandAsync(Player player, string[] args)
    {
        IClientChannel chat = Client.For(player);
        if (!SmartAtlasChat.TryParse(args, out ChatCommand? cmd, out string? error))
        {
            await chat.SendChat(error!).ConfigureAwait(false);
            return;
        }
        switch (cmd!.Kind)
        {
            case ChatCommandKind.Help:
                await chat.SendChat(SmartAtlasChat.Usage).ConfigureAwait(false);
                return;
            case ChatCommandKind.Preview:
                if (!AtlasLinkDecoder.TryDecode(cmd.Link, out AtlasLink? link, out string? linkError))
                {
                    await chat.SendChat(linkError!).ConfigureAwait(false);
                    return;
                }
                PreviewResult preview = Preview(player, new PreviewRequest(cmd.Preset, [.. link!.Nodes], link.Source.ToString(), link.League));
                await chat.SendChat(SmartAtlasChat.Describe(preview)).ConfigureAwait(false);
                return;
            case ChatCommandKind.Apply:
                PlayerState state = _players.GetOrCreateValue(player);
                if (state.LastPreview is not { } last || last.Preset != cmd.Preset || state.LastToken is null)
                {
                    await chat.SendChat($"Preview Atlas {cmd.Preset + 1} first: /smartatlas preview {cmd.Preset + 1} <link>").ConfigureAwait(false);
                    return;
                }
                if (cmd.ValidPartOnly != last.ValidPartOnly)
                {
                    // The numbers the player confirms must be the ones shown: preview the valid part first.
                    PreviewResult part = Preview(player, last with { ValidPartOnly = cmd.ValidPartOnly });
                    await chat.SendChat(SmartAtlasChat.Describe(part, cmd.ValidPartOnly)).ConfigureAwait(false);
                    return;
                }
                ApplyResult result = await ApplyOnce(player, new ApplyRequest(cmd.Preset, last.Nodes, cmd.ValidPartOnly, cmd.Payment, state.LastToken)).ConfigureAwait(false);
                if (result.Success)
                {
                    state.LastPreview = null;
                    state.LastToken = null;
                }
                await chat.SendChat(result.Message).ConfigureAwait(false);
                return;
        }
    }
}
