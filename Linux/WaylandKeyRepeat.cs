using System.Reflection;
using Avalonia.Controls;

namespace KillerScan.Services;

/// <summary>Ends a held key when a window opens over the one it was pressed in. Under Wayland the app repeats held keys
/// itself, and Avalonia 12 drops all input to a window that a dialog has disabled, the key's release and the loss of
/// the keyboard included. So a shortcut that opens a dialog went on repeating behind it: closing the dialog opened it
/// again, without end.</summary>
internal static class WaylandKeyRepeat
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>Call once on the UI thread, before the first window opens.</summary>
    internal static void Start()
    {
        // Every name is written out in place, so the native build keeps these members.
        var sink = Type.GetType("Avalonia.Wayland.WindowBaseImpl, Avalonia.Wayland")?.GetProperty("CurrentSink", Hidden);
        var stop = Type.GetType("Avalonia.Wayland.WindowBaseImpl+Sink, Avalonia.Wayland")?.GetMethod("StopKeyRepeat", Hidden);
        if (sink == null || stop == null)
        {
            System.Diagnostics.Trace.WriteLine("KillerScan: held keys are not ended by dialogs, Avalonia's Wayland window has changed.");
            return;
        }
        Avalonia.Controls.Window.WindowOpenedEvent.AddClassHandler<Avalonia.Controls.Window>((window, _) =>
        {
            if (window.Owner is not Avalonia.Controls.Window { PlatformImpl: { } owner } || !sink.DeclaringType!.IsInstanceOfType(owner)) return;
            if (sink.GetValue(owner) is { } keys) stop.Invoke(keys, null);
            // The release may never arrive, and the next press must not read as a repeat.
            System.Windows.Input.Keyboard.Down.Clear();
        });
    }
}
