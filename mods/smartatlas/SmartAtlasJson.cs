using System.Buffers;
using System.Text;
using System.Text.Json;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>
/// The server's JSON for the wire records: camelCase, read case-insensitively, the way LECE's client serializer writes
/// and reads them. Uses Utf8JsonWriter and JsonDocument only, so System.Text.Json never caches the mod's types in its
/// collectible load context (the same reason as siphon-orb's NativeBridgeProtocol).
/// </summary>
public static class SmartAtlasJson
{
    /// <summary>The preview of a plan and its price. A price nobody can pay is a problem like any other: the preview
    /// says so and cannot be applied.</summary>
    public static PreviewResult ToPreview(ImportPlan p, CostQuote q, int importedCount, bool validPartAllowed, string token)
    {
        string[] errors = [.. p.Errors];
        if (q.Unaffordable)
            errors = [.. errors, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "Not enough Atlas respec points ({0} needed, {1} held) or gold ({2:N0} needed, {3:N0} held).",
                q.RespecPointsNeeded, q.RespecHeld, q.GoldNeeded, q.GoldHeld)];
        return new(p.Preset, errors.Length == 0, p.IsNoOp, errors, importedCount, p.ToAllocate.Count, p.ToRemove.Count,
            p.PointsAvailable, p.PointsRequired, [.. p.Unknown], [.. p.Unreachable], q.RespecPointsNeeded, q.GoldNeeded,
            q.CanPayRespec, q.CanPayGold, q.CoveredByFreeReset, q.Free, validPartAllowed, token, p.SkippedForPoints.Count);
    }

    public static string Write(PreviewResult r) => Json(w =>
    {
        w.WriteNumber("preset", r.Preset);
        w.WriteBoolean("canApply", r.CanApply);
        w.WriteBoolean("isNoOp", r.IsNoOp);
        w.WriteStartArray("errors");
        foreach (string e in r.Errors) w.WriteStringValue(e);
        w.WriteEndArray();
        w.WriteNumber("imported", r.Imported);
        w.WriteNumber("toAllocate", r.ToAllocate);
        w.WriteNumber("toRemove", r.ToRemove);
        w.WriteNumber("pointsAvailable", r.PointsAvailable);
        w.WriteNumber("pointsRequired", r.PointsRequired);
        Ids(w, "unknown", r.Unknown);
        Ids(w, "unreachable", r.Unreachable);
        w.WriteNumber("respecPointsNeeded", r.RespecPointsNeeded);
        w.WriteNumber("goldNeeded", r.GoldNeeded);
        w.WriteBoolean("canPayRespec", r.CanPayRespec);
        w.WriteBoolean("canPayGold", r.CanPayGold);
        w.WriteBoolean("freeReset", r.FreeReset);
        w.WriteBoolean("freeMode", r.FreeMode);
        w.WriteBoolean("validPartAllowed", r.ValidPartAllowed);
        w.WriteString("token", r.Token);
        w.WriteNumber("skippedForPoints", r.SkippedForPoints);
        w.WriteStartArray("passives");
        foreach (PassivePoints p in r.Passives ?? [])
        {
            w.WriteStartObject();
            w.WriteString("name", p.Name);
            w.WriteNumber("points", p.Points);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    });

    public static string Write(ApplyResult r) => Json(w =>
    {
        w.WriteNumber("preset", r.Preset);
        w.WriteBoolean("success", r.Success);
        w.WriteBoolean("verified", r.Verified);
        w.WriteString("message", r.Message);
        w.WriteNumber("allocated", r.Allocated);
        w.WriteNumber("removed", r.Removed);
    });

    public static string Write(SavedTreeList r) => Json(w =>
    {
        w.WriteBoolean("success", r.Success);
        w.WriteString("message", r.Message);
        w.WriteStartArray("trees");
        foreach (SavedTree t in r.Trees) SavedTreeStore.Write(w, t);
        w.WriteEndArray();
    });

    public static bool TryReadSavedTreeRequest(string json, out SavedTreeRequest? request)
    {
        request = null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (!TryInt(root, "action", out int action) || !Enum.IsDefined(typeof(SavedTreeAction), action)) return false;
            int preset = 0;
            if (TryGet(root, "preset", out _) && !TryInt(root, "preset", out preset)) return false;
            string? id = null;
            if (TryGet(root, "id", out _) && !TryString(root, "id", out id)) return false;
            string? name = null;
            if (TryGet(root, "name", out _) && !TryString(root, "name", out name)) return false;
            request = new SavedTreeRequest((SavedTreeAction)action, preset, id, name);
            return true;
        }
        catch (JsonException) { return false; }
    }

    public static bool TryReadPreviewRequest(string json, out PreviewRequest? request)
    {
        request = null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (!TryInt(root, "preset", out int preset) || !TryIds(root, "nodes", out ushort[]? nodes)
                || !TryString(root, "source", out string? source) || source is null)
                return false;
            TryString(root, "league", out string? league);
            bool validPart = false;
            if (TryGet(root, "validPartOnly", out _) && !TryBool(root, "validPartOnly", out validPart))
                return false;
            request = new PreviewRequest(preset, nodes!, source, league, validPart);
            return true;
        }
        catch (JsonException) { return false; }
    }

    public static bool TryReadApplyRequest(string json, out ApplyRequest? request)
    {
        request = null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (!TryInt(root, "preset", out int preset) || !TryIds(root, "nodes", out ushort[]? nodes)
                || !TryBool(root, "validPartOnly", out bool validPart) || !TryPayment(root, out PaymentKind payment)
                || !TryString(root, "token", out string? token) || string.IsNullOrEmpty(token))
                return false;
            request = new ApplyRequest(preset, nodes!, validPart, payment, token);
            return true;
        }
        catch (JsonException) { return false; }
    }

    static string Json(Action<Utf8JsonWriter> body)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            body(w);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    static void Ids(Utf8JsonWriter w, string name, ushort[] ids)
    {
        w.WriteStartArray(name);
        foreach (ushort id in ids) w.WriteNumberValue(id);
        w.WriteEndArray();
    }

    static bool TryGet(JsonElement obj, string name, out JsonElement value)
    {
        value = default;
        if (obj.ValueKind != JsonValueKind.Object) return false;
        foreach (JsonProperty p in obj.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { value = p.Value; return true; }
        return false;
    }

    static bool TryInt(JsonElement obj, string name, out int value)
    {
        value = 0;
        return TryGet(obj, name, out JsonElement e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out value);
    }

    static bool TryBool(JsonElement obj, string name, out bool value)
    {
        value = false;
        if (!TryGet(obj, name, out JsonElement e) || e.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
        value = e.GetBoolean();
        return true;
    }

    static bool TryString(JsonElement obj, string name, out string? value)
    {
        value = null;
        if (!TryGet(obj, name, out JsonElement e)) return false;
        if (e.ValueKind == JsonValueKind.Null) return true;
        if (e.ValueKind != JsonValueKind.String) return false;
        value = e.GetString();
        return true;
    }

    static bool TryIds(JsonElement obj, string name, out ushort[]? ids)
    {
        ids = null;
        if (!TryGet(obj, name, out JsonElement e) || e.ValueKind != JsonValueKind.Array
            || e.GetArrayLength() > SmartAtlasProtocol.MaxWireNodes)
            return false;
        var list = new List<ushort>(e.GetArrayLength());
        foreach (JsonElement item in e.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetUInt16(out ushort id)) return false;
            list.Add(id);
        }
        ids = [.. list];
        return true;
    }

    static bool TryPayment(JsonElement obj, out PaymentKind payment)
    {
        payment = PaymentKind.RespecPoints;
        if (!TryGet(obj, "payment", out JsonElement e)) return false;
        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int n) && Enum.IsDefined(typeof(PaymentKind), n))
        {
            payment = (PaymentKind)n;
            return true;
        }
        if (e.ValueKind == JsonValueKind.String)
        {
            string? s = e.GetString();
            if (string.Equals(s, "respecPoints", StringComparison.OrdinalIgnoreCase)) { payment = PaymentKind.RespecPoints; return true; }
            if (string.Equals(s, "gold", StringComparison.OrdinalIgnoreCase)) { payment = PaymentKind.Gold; return true; }
        }
        return false;
    }
}
