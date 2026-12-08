using System.Buffers;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using GameServer.Core.Protocol.Instance;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>
/// The server end of the LECE HostRuleset (0xA0) channel "smartatlas" (C→S 0x02CA in, S→C 0x02C9 out). Handshake
/// handling follows the official LocalExile-Mods bridges (siphon-orb NativeBridgeProtocol, Apache-2.0): the
/// <c>ClientHandshake</c> is answered unless a GatewayBridgeBus is present, and never consumed, so every mod sees it.
/// </summary>
internal sealed class SmartAtlasBridge(
    Func<Player, PreviewRequest, Task<PreviewResult>> onPreview,
    Func<Player, ApplyRequest, Task<ApplyResult>> onApply,
    Func<Player, SavedTreeRequest, SavedTreeList> onSaved)
{
    const string SystemChannel = "__host";
    const string ClientHandshakeType = "ClientHandshake";
    const string ServerHandshakeType = "ServerHandshake";
    const string GatewayBusDomainKey = "LocalExile.NativeMods.GatewayBus.v1";

    long _sequence;

    public async Task<bool> HandleAsync(Player player, byte[] message)
    {
        byte row;
        byte[] payload;
        try { (row, payload) = InstanceRulesets.ReadAction(message); }
        catch (InvalidDataException) { return false; }
        if (row != NmodEnvelope.HostRulesetId
            || !NmodEnvelope.TryDecode(payload, out string channel, out string type, out string json))
            return false;

        if (channel == SystemChannel && type == ClientHandshakeType)
        {
            if (!HasExternalGatewayBus())
                await SendAsync(player, SystemChannel, ServerHandshakeType, ServerHandshakeJson()).ConfigureAwait(false);
            return false;
        }
        if (!string.Equals(channel, SmartAtlasProtocol.ChannelName, StringComparison.OrdinalIgnoreCase)) return false;

        if (type == SmartAtlasProtocol.PreviewRequestType)
        {
            if (SmartAtlasJson.TryReadPreviewRequest(json, out PreviewRequest? preview))
                await SendAsync(player, SmartAtlasProtocol.PreviewResultType,
                    SmartAtlasJson.Write(await onPreview(player, preview!).ConfigureAwait(false))).ConfigureAwait(false);
            else
                await SendAsync(player, SmartAtlasProtocol.PreviewResultType, SmartAtlasJson.Write(BadPreview())).ConfigureAwait(false);
        }
        else if (type == SmartAtlasProtocol.ApplyRequestType)
        {
            ApplyResult result = SmartAtlasJson.TryReadApplyRequest(json, out ApplyRequest? apply)
                ? await onApply(player, apply!).ConfigureAwait(false)
                : new ApplyResult(-1, false, false, "The request was damaged; nothing was changed.", 0, 0);
            await SendAsync(player, SmartAtlasProtocol.ApplyResultType, SmartAtlasJson.Write(result)).ConfigureAwait(false);
        }
        else if (type == SmartAtlasProtocol.SavedTreeRequestType)
        {
            SavedTreeList list = SmartAtlasJson.TryReadSavedTreeRequest(json, out SavedTreeRequest? saved)
                ? onSaved(player, saved!)
                : new SavedTreeList(false, "The request was damaged; nothing was changed.", []);
            await SendAsync(player, SmartAtlasProtocol.SavedTreeListType, SmartAtlasJson.Write(list)).ConfigureAwait(false);
        }
        return true;
    }

    static PreviewResult BadPreview() => new(-1, false, false, ["The request was damaged; preview again."], 0, 0, 0, 0, 0,
        [], [], 0, 0, false, false, false, false, false, "");

    Task SendAsync(Player player, string type, string json) => SendAsync(player, SmartAtlasProtocol.ChannelName, type, json);

    async Task SendAsync(Player player, string channel, string type, string json)
    {
        if (player.Closed || player.LeavingArea) return;
        byte[] frame = NmodEnvelope.Encode(channel, type, json, Interlocked.Increment(ref _sequence));
        try { await Client.For(player).SendRuleset(NmodEnvelope.HostRulesetId, frame, $"0x02c9 smartatlas {type}").ConfigureAwait(false); }
        catch (Exception) { /* the player left mid-send */ }
    }

    static bool HasExternalGatewayBus() =>
        AppDomain.CurrentDomain.GetData(GatewayBusDomainKey) is ConcurrentDictionary<string, object> state
        && state.TryGetValue("participants", out object? raw)
        && raw is ConcurrentDictionary<string, object[]> { IsEmpty: false };

    static string ServerHandshakeJson()
    {
        var buffer = new ArrayBufferWriter<byte>(256);
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("serverVersion", "LocalExile-3.29.3d");
            w.WriteString("bridgeVersion", "1.2.3");
            w.WriteNumber("protocolVersion", NmodEnvelope.ProtocolVersion);
            w.WriteNumber("hostRulesetId", NmodEnvelope.HostRulesetId);
            w.WriteNumber("preferredTransport", 1);
            w.WriteStartArray("requiredMods");
            w.WriteEndArray();
            w.WriteStartArray("serverCapabilities");
            w.WriteStringValue(SmartAtlasProtocol.ChannelName);
            w.WriteEndArray();
            w.WriteNull("expectedContentRowMapDigest");
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
