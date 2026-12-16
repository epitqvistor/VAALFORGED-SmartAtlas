namespace Vaalytics.Mods.SmartAtlas;

/// <summary>Constants shared by the server and client halves (LECE HostRuleset 0xA0 channel "smartatlas").</summary>
public static class SmartAtlasProtocol
{
    public const string ModId = "smartatlas";
    public const string ChannelName = "smartatlas";
    public const int MaxWireNodes = 1000;
    public const string TabUiPath = "Metadata/UI/Mods/smartatlas/SmartAtlasTab.ui";

    /// <summary>The layout for a tab this wide, in .ui units: the widest that fits. Null (All The Commands before 1.6.0,
    /// which does not say) gets <see cref="TabUiPath"/>, which fits those.</summary>
    public static string TabUiFor(float? width) =>
        width >= 2330f ? TabUiPath.Replace(".ui", "Wide.ui") : width >= 1890f ? TabUiPath.Replace(".ui", "Compact.ui") : TabUiPath;

    public const string PreviewRequestType = nameof(PreviewRequest);
    public const string PreviewResultType = nameof(PreviewResult);
    public const string ApplyRequestType = nameof(ApplyRequest);
    public const string ApplyResultType = nameof(ApplyResult);
    public const string SavedTreeRequestType = nameof(SavedTreeRequest);
    public const string SavedTreeListType = nameof(SavedTreeList);
}

/// <summary>Client → server: check what importing <paramref name="Nodes"/> into preset <paramref name="Preset"/> (0..2) would do.</summary>
/// <paramref name="ValidPartOnly"/> previews applying only the nodes that exist and connect to the start.
public sealed record PreviewRequest(int Preset, ushort[] Nodes, string Source, string? League, bool ValidPartOnly = false);

/// <summary>Server → client: the preview of one preset. <see cref="Token"/> fingerprints the preset as it was.
/// <see cref="Passives"/> counts the tree that would be applied by mechanic; null from a server before 1.7.0.</summary>
public sealed record PreviewResult(int Preset, bool CanApply, bool IsNoOp, string[] Errors, int Imported, int ToAllocate,
    int ToRemove, int PointsAvailable, int PointsRequired, ushort[] Unknown, ushort[] Unreachable, int RespecPointsNeeded,
    long GoldNeeded, bool CanPayRespec, bool CanPayGold, bool FreeReset, bool FreeMode, bool ValidPartAllowed, string Token,
    int SkippedForPoints = 0, PassivePoints[]? Passives = null);

/// <summary>Client → server: apply the import previewed with <paramref name="Token"/>.</summary>
public sealed record ApplyRequest(int Preset, ushort[] Nodes, bool ValidPartOnly, PaymentKind Payment, string Token);

/// <summary>Server → client: the outcome. <see cref="Verified"/> is true only when the saved presets matched afterwards.</summary>
public sealed record ApplyResult(int Preset, bool Success, bool Verified, string Message, int Allocated, int Removed);

public enum SavedTreeAction { List, Save, Delete }

/// <summary>Client → server: list the saved trees, save preset <paramref name="Preset"/> (0..2) under
/// <paramref name="Name"/> (blank: Atlas and time; an existing name is replaced), or delete the one with
/// <paramref name="Id"/>.</summary>
public sealed record SavedTreeRequest(SavedTreeAction Action, int Preset = 0, string? Id = null, string? Name = null);

/// <summary>Server → client: the saved trees after a request, newest first, and what happened.</summary>
public sealed record SavedTreeList(bool Success, string Message, SavedTree[] Trees);
