using System.Collections.Concurrent;
using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.SmartAtlas.Client;

/// <summary>
/// This mod's side of All The Commands' tab contract <c>AllTheCommands.ExternalTabs.v1</c> (see the AllTheCommands
/// README, "Tabs from other mods"). Only BCL and SDK types cross: client mods live in separate load contexts.
/// </summary>
internal static class AtcTabs
{
    public const string Key = "AllTheCommands.ExternalTabs.v1";

    static ConcurrentDictionary<string, object> Registry()
    {
        lock (AppDomain.CurrentDomain)
        {
            if (AppDomain.CurrentDomain.GetData(Key) is ConcurrentDictionary<string, object> existing)
                return existing;
            var created = new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
            AppDomain.CurrentDomain.SetData(Key, created);
            return created;
        }
    }

    static ConcurrentDictionary<string, object>? Tabs(bool create)
    {
        ConcurrentDictionary<string, object> registry = Registry();
        if (registry.TryGetValue("tabs", out object? raw))
            return raw as ConcurrentDictionary<string, object>;
        return create
            ? registry.GetOrAdd("tabs", _ => new ConcurrentDictionary<string, object>(StringComparer.Ordinal)) as ConcurrentDictionary<string, object>
            : null;
    }

    public static bool Register(string modId,
        (string Title, Action<IUiControl> Build, Action Shown, Action<float> Frame, Action Closed) tab)
    {
        if (Tabs(create: true) is not { } tabs) return false;
        tabs[modId] = tab;
        return true;
    }

    public static void Unregister(string modId) => Tabs(create: false)?.TryRemove(modId, out _);

    /// <summary>The size of a tab of the open window, in .ui units; null under an All The Commands that does not say.</summary>
    public static (float Width, float Height)? PageSize() =>
        Registry().TryGetValue("page", out object? page) && page is ValueTuple<float, float> size ? size : null;

    /// <summary>All The Commands' own way to read and set a .ui text box's text (LECE's does not reach those boxes on 3.29.3d);
    /// null under an All The Commands before 2.5.</summary>
    public static (Func<ITextBox, string> Read, Action<ITextBox, string> Write)? TextBoxes() =>
        Registry().TryGetValue("text", out object? text) && text is ValueTuple<Func<ITextBox, string>, Action<ITextBox, string>> both ? both : null;

    /// <summary>Shows a line in the All The Commands footer while ATC is loaded; otherwise does nothing.</summary>
    public static void Status(string text)
    {
        if (Registry().TryGetValue("host", out object? host) && host is Action<string> status)
            status(text);
    }
}
