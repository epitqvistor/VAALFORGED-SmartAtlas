using GameServer.Modding;

namespace Vaalytics.Mods.SmartAtlas;

/// <summary>Bound by name from <c>settings.json</c> (<see cref="IModContext.Settings{T}"/>).</summary>
public sealed class SmartAtlasSettings
{
    public string CostMode { get; set; } = "paid";
    public bool AllowValidPartApply { get; set; } = true;
    public int MaxNodesPerImport { get; set; } = 300;

    public bool Free => string.Equals(CostMode, "free", StringComparison.OrdinalIgnoreCase);

    public SmartAtlasSettings Clamped() => new()
    {
        CostMode = Free ? "free" : "paid",
        AllowValidPartApply = AllowValidPartApply,
        MaxNodesPerImport = Math.Clamp(MaxNodesPerImport, 1, SmartAtlasProtocol.MaxWireNodes),
    };

    public static SmartAtlasSettings Load(IModContext mod, Action<string> log)
    {
        try { return (mod.Settings<SmartAtlasSettings>() ?? new SmartAtlasSettings()).Clamped(); }
        catch (FormatException ex)
        {
            log($"settings.json could not be read ({ex.Message}); using defaults.");
            return new SmartAtlasSettings();
        }
    }
}
