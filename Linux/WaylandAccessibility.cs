using System.Reflection;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Threading;

namespace KillerScan.Services;

/// <summary>Puts the app's windows on the desktop's accessibility bus under Wayland. Avalonia 12 has the whole
/// AT-SPI bridge in Avalonia.FreeDesktop.AtSpi, but only its X11 backend starts it, so under Wayland a screen
/// reader finds no KillerScan at all. This starts the same bridge and hands it each window, as X11 does.</summary>
internal static class WaylandAccessibility
{
    private static object? _server;
    private static MethodInfo? _add, _remove;
    private static readonly List<WindowBase> Open = [];

    /// <summary>Call once on the UI thread, before the first window opens.</summary>
    internal static void Start()
    {
        // Windows, dialogs and the popups menus open in are all WindowBase, and start out not visible.
        Visual.IsVisibleProperty.Changed.AddClassHandler<WindowBase>((window, change) =>
        {
            if (change.GetNewValue<bool>())
            {
                if (!Open.Contains(window)) Open.Add(window);
                Tell(_add, window);
            }
            else if (Open.Remove(window)) Tell(_remove, window);
        });
        Dispatcher.UIThread.Post(() => _ = ConnectAsync(), DispatcherPriority.ContextIdle);
    }

    private static async Task ConnectAsync()
    {
        try
        {
            // Every name is written out in place, so the native build keeps these members.
            var type = Type.GetType("Avalonia.FreeDesktop.AtSpi.AtSpiServer, Avalonia.FreeDesktop.AtSpi");
            var start = type?.GetMethod("StartAsync", Type.EmptyTypes);
            var add = type?.GetMethod("AddWindow", [typeof(AutomationPeer)]);
            var remove = type?.GetMethod("RemoveWindow", [typeof(AutomationPeer)]);
            if (type == null || start == null || add == null || remove == null)
            {
                System.Diagnostics.Trace.WriteLine("KillerScan: no screen reader support, Avalonia's AtSpiServer has changed.");
                return;
            }
            object server = Activator.CreateInstance(type)!;
            await (Task)start.Invoke(server, null)!;
            (_server, _add, _remove) = (server, add, remove);
            foreach (var window in Open.ToArray()) Tell(_add, window);
        }
        // A desktop without an accessibility bus: the app runs as before.
        catch (Exception e) { System.Diagnostics.Trace.WriteLine($"KillerScan: no accessibility bus: {(e.InnerException ?? e).Message}"); }
    }

    private static void Tell(MethodInfo? call, WindowBase window)
    {
        if (_server == null || call == null) return;
        try { call.Invoke(_server, [ControlAutomationPeer.CreatePeerForElement(window)]); }
        catch (Exception e) { System.Diagnostics.Trace.WriteLine($"KillerScan: a window is missing from the accessibility bus: {(e.InnerException ?? e).Message}"); }
    }
}
