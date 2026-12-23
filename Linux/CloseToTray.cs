// Shell/CloseToTray.cs for Linux, under the same names, so the shared shell calls it the same way. The icon is a
// StatusNotifierItem (the kit's KeptTrayIcon) and the desktop draws its menu. Not every desktop shows those, so the
// window only hides while one does, and comes back when the tray goes away under it.
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Tmds.DBus.Protocol;

namespace KillerFamily.Shell;

internal sealed partial class CloseToTray
{
    private const string Watcher = "org.kde.StatusNotifierWatcher";

    private readonly Window _window;
    private readonly string _appName;
    private readonly Func<string, string> _loc;
    private readonly Func<bool> _isEnabled;
    private readonly Func<bool>? _canExit;
    private readonly KeptTrayIcon _icon;
    private WindowState _before;     // the window's state when it was last not minimized
    private WindowState _hiddenAs;   // the one it had when it was put away, because Wayland can change it when the window shows again
    private bool _exitRequested, _hasIcon;

    /// <summary>Whether this desktop shows icons from apps. Plain GNOME does with its AppIndicator extension only.</summary>
    internal static bool Available { get; private set; }

    internal static CloseToTray Attach(Window window, string appName, Func<string, string> loc, Func<bool> isEnabled,
        Func<bool>? canExit = null, Func<Avalonia.Controls.Control>? brand = null) => new(window, appName, loc, isEnabled, canExit);

    /// <summary>The desktop draws the tray's menu, so it has no room for the app's name and logo.</summary>
    internal static Avalonia.Controls.Control Brand(Avalonia.Controls.Control icon,string lead, string accent) => icon;

    private CloseToTray(Window window, string appName, Func<string, string> loc, Func<bool> isEnabled, Func<bool>? canExit)
    {
        (_window, _appName, _loc, _isEnabled, _canExit) = (window, appName, loc, isEnabled, canExit);
        if (window.WindowState != WindowState.Minimized) _before = window.WindowState;
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty && window.WindowState != WindowState.Minimized) _before = window.WindowState;
        };
        _icon = new(appName, new Uri("avares://KillerScan/Resources/ks-icon.png"), ShowWindow, Exit,
            openGlyph: "\uE8A7", exitGlyph: "\uE7E8");   // the ones on the Windows card's tiles
        // The icon stays while the window is open, so its menu follows a language change there too.
        void Relabel() { if (_hasIcon) ShowIcon(); }
        KillerScan.Services.LocaleManager.LocaleChanged += Relabel;
        window.Closed += (_, _) => { KillerScan.Services.LocaleManager.LocaleChanged -= Relabel; _icon.Remove(); };
        // What the user does after Exit ends it, so the next close hides again. Not while the window fades out:
        // the fade's own close would then hide it instead.
        window.AddHandler(InputElement.PointerPressedEvent, (_, _) => EndExit(), RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(InputElement.KeyDownEvent, (_, _) => EndExit(), RoutingStrategies.Tunnel, handledEventsToo: true);
        _ = Task.Run(Watch);
    }

    private bool ShowIcon() => _hasIcon = _icon.Show(string.Format(_loc("Str_Tray_Open"), _appName), _loc("Str_Tray_Exit"));

    private void EndExit() { if (_window.Opacity >= 1) _exitRequested = false; }

    /// <summary>Asks whether a tray is there, and hears of it coming and going.</summary>
    private async Task Watch()
    {
        try
        {
            if (DBusAddress.Session is not { } address) return;
            var bus = new DBusConnection(address);   // for as long as the app runs
            await bus.ConnectAsync();
            await bus.AddMatchAsync(
                new MatchRule { Type = MessageType.Signal, Sender = "org.freedesktop.DBus", Interface = "org.freedesktop.DBus", Member = "NameOwnerChanged", Arg0 = Watcher },
                static (Message message, object? _) =>
                {
                    var reader = message.GetBodyReader();
                    reader.ReadString(); reader.ReadString();
                    return reader.ReadString().Length > 0;
                },
                (Notification<bool> change) => { if (change.HasValue) Dispatcher.UIThread.Post(() => Changed(change.Value)); },
                emitOnCapturedContext: false);
            bool there = await bus.CallMethodAsync(Ask(bus), static (Message message, object? _) => message.GetBodyReader().ReadBool());
            Dispatcher.UIThread.Post(() => Changed(there));
        }
        catch (Exception e) when (e is DBusExceptionBase or IOException or System.Net.Sockets.SocketException or InvalidOperationException) { System.Diagnostics.Trace.WriteLine(e.Message); }

        static MessageBuffer Ask(DBusConnection bus)
        {
            using var writer = bus.GetMessageWriter();
            writer.WriteMethodCallHeader("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s");
            writer.WriteString(Watcher);
            return writer.CreateMessage();
        }
    }

    private void Changed(bool available)
    {
        Available = available;
        // A desktop shell that restarts is back in a moment, and the toolkit puts the icon back with it.
        if (!available) DispatcherTimer.RunOnce(() => { if (!Available && !_window.IsVisible) ShowWindow(); }, TimeSpan.FromSeconds(5));
    }

    /// <summary>Call first when the window closes, where Windows calls HideInstead. With the option on and a tray to go to,
    /// cancels the close, hides the window and returns true. Without a tray the window closes, because it could never be
    /// reached again.</summary>
    internal bool KeepRunning(CancelEventArgs e)
    {
        if (_exitRequested || e.Cancel || !Available || !_isEnabled()) return false;
        if (e is WindowClosingEventArgs { CloseReason: WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown }) return false;
        // A desktop can close the window behind a dialog, which would put the dialog away unanswered.
        if (AskingDialog() is { } dialog) { e.Cancel = true; dialog.Activate(); return true; }
        if (!ShowIcon()) return false;
        e.Cancel = true;
        _hiddenAs = _before;
        _window.CloseWhatHangsOnIt();
        _window.Hide();
        return true;
    }

    private Avalonia.Controls.Window? AskingDialog() => _window.OwnedWindows.LastOrDefault(w => w.IsVisible);

    /// <summary>Brings the window back from the tray, the taskbar or behind other windows.</summary>
    internal void ShowWindow()
    {
        // The icon stays once it is there, because Ubuntu's tray keeps showing one that was taken back. So it can be
        // asked for a window that is open. Wayland has no request for bringing one forward or back from minimized, and
        // never says that it was minimized; a window shown afresh does come up.
        if (_window.IsVisible && KillerScan.App.OnWayland && !_window.IsActive && AskingDialog() == null)
        {
            _hiddenAs = _before;
            _window.Hide();
        }
        if (!_window.IsVisible)
        {
            _window.Show();
            // Wayland shows a window that was maximized at its normal size, and one can be put away while it is minimized.
            if (_window.WindowState != _hiddenAs) _window.WindowState = _hiddenAs;
        }
        // An X11 desktop restores a minimized window by itself when it is activated, with the size it had. Told "normal" first,
        // it drops the maximizing. One that doesn't restore it leaves that to the app.
        if (_window.WindowState == WindowState.Minimized && KillerScan.App.OnWayland) _window.WindowState = _before;
        (AskingDialog() ?? _window).Activate();
        if (_window.WindowState == WindowState.Minimized)
            DispatcherTimer.RunOnce(() => { if (_window.IsVisible && _window.WindowState == WindowState.Minimized) _window.WindowState = _before; }, TimeSpan.FromSeconds(0.5));
    }

    /// <summary>Quits without hiding to the tray. The window comes back and closes the normal way.</summary>
    internal void Exit()
    {
        ShowWindow();
        if (AskingDialog() != null) return;   // it waits for its answer first
        if (_canExit?.Invoke() == false) return;
        _exitRequested = true;
        _window.Close();
    }
}
