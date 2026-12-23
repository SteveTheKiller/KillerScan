using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using KillerFamily.Shell;
using KillerFamily.Windowing;
using KillerScan.Services;
using MainWindow = KillerScan.Shell.MainWindow;

// Where KillerScan's own window opens on Linux under X11, from the place it saved: one saved on a screen that is gone
// comes back onto one that's connected, and one that can still be dragged stays. No window shows on a desktop.
// Run Linux/translate.py first. The test runs on Linux only, with a home folder of its own:
//   dotnet run --project tests/LinuxWindowPlace/LinuxWindowPlace.csproj --artifacts-path <scratch>
internal static class Program
{
    private static int _failed;

    [STAThread]
    private static int Main()
    {
        // On Windows the settings would be the real ones of whoever runs this.
        if (!OperatingSystem.IsLinux()) { Console.WriteLine("This test runs on Linux only."); return 2; }
        string home = Directory.CreateTempSubdirectory("ks-window-place").FullName;
        foreach (string name in new[] { "HOME", "XDG_CONFIG_HOME", "XDG_DATA_HOME", "XDG_CACHE_HOME" }) Environment.SetEnvironmentVariable(name, home);
        try { return Run(); }
        finally { Directory.Delete(home, true); }
    }

    private static int Run()
    {
        // What Linux/Program.cs does before it opens the window. Demo mode reads no saved scans and looks for no update.
        if (!UriParser.IsKnownScheme("pack")) UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
        EngineHost.Configure();
        DemoData.Enabled = true;
        // One 1920 by 1080 screen with a 40 pixel panel along the bottom.
        WorkAreaFit.Monitors = _ => [new(new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), 1)];
        AppBuilder.Configure<KillerScan.App>().UseSkia().UseHarfBuzz()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .With(new FontManagerOptions { DefaultFamilyName = "avares://KillerScan/Fonts/#Killer Sans UI" })
            .SetupWithLifetime(new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown });

        Opens("saved on its screen", "200,100,1000,700,0", 200, 100);
        Opens("saved half off the side", "1400,100,1000,700,0", 1400, 100);
        Opens("saved on a screen to the right that is gone", "4000,100,1000,700,0", 920, 100);
        Opens("saved on a screen above that is gone", "300,-1000,1000,700,0", 300, 0);

        foreach (bool wayland in new[] { false, true })
            foreach (bool maximized in new[] { true, false })
                foreach (bool closed in new[] { false, true })
                    ComesBack(wayland, maximized, closed);
        foreach (bool maximized in new[] { true, false }) AsksOverIt(maximized);

        Console.WriteLine(_failed == 0 ? "PASS" : $"{_failed} FAILED");
        return _failed;
    }

    // The tray icon's Exit, for a minimized window on X11 with something running: the question has to be on screen, over the
    // window it belongs to, and a No leaves the window as it was before it was minimized.
    private static void AsksOverIt(bool maximized)
    {
        string what = $"Exit asks over a {(maximized ? "maximized" : "normal")} window that was minimized";
        KillerScan.App.SetSetting("WindowPlacement", "200,100,1000,700," + (maximized ? "1" : "0"));
        var window = new MainWindow();
        string during = "never asked";
        var tray = CloseToTray.Attach(window, "KillerScan", key => key == "Str_Tray_Open" ? "Open {0}" : "Exit", () => true, canExit: () =>
        {
            var question = new KillerScan.Controls.ConfirmDialog("Exit?", "A scan is running.", "Exit", "Cancel") { Owner = window };
            DispatcherTimer.RunOnce(() => { during = $"{window.WindowState}, question {question.IsVisible}"; question.Close(); }, TimeSpan.FromSeconds(1));
            question.ShowDialog();
            return question.Confirmed;
        });
        window.Show();
        Wait(500);
        var before = window.WindowState;
        window.WindowState = WindowState.Minimized;
        Wait(100);
        tray.Exit();
        Wait(200);
        bool ok = during == $"{before}, question True" && window.IsVisible && window.WindowState == before && before == (maximized ? WindowState.Maximized : WindowState.Normal);
        if (!ok) _failed++;
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what + (ok ? "" : $" (was {before}, while asking {during}, then {window.WindowState}, visible {window.IsVisible})"));
        KillerScan.App.SetSetting(CloseToTray.SettingName, "0");
        window.Close();
        Wait(200);
    }

    // The tray icon's Open, for a window that is minimized, or was closed to the tray while it was. A desktop on X11 restores a
    // minimized window by itself when it is activated, with the size it had. There is no desktop here, so the app has to do it
    // after all, and the state it is given first is what a desktop would have acted on.
    private static void ComesBack(bool wayland, bool maximized, bool closed)
    {
        string what = $"{(maximized ? "maximized" : "normal")} and minimized{(closed ? ", then closed to the tray" : "")}, on {(wayland ? "Wayland" : "X11")}";
        KillerScan.App.SetSetting("WindowPlacement", "200,100,1000,700," + (maximized ? "1" : "0"));
        var window = new MainWindow();
        var tray = CloseToTray.Attach(window, "KillerScan", key => key == "Str_Tray_Open" ? "Open {0}" : "Exit", () => true);
        window.Show();
        Wait(500);
        var before = window.WindowState;
        window.WindowState = WindowState.Minimized;
        // Something else has the keyboard, as it does while a window is minimized.
        var other = new Window { Width = 100, Height = 50 };
        other.Show();
        Wait(100);
        if (closed)
        {
            typeof(CloseToTray).GetProperty(nameof(CloseToTray.Available), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.SetValue(null, true);
            if (!tray.KeepRunning(new System.ComponentModel.CancelEventArgs()) || window.IsVisible) { _failed++; Console.WriteLine("FAIL " + what + " (it didn't go to the tray)"); }
        }
        var states = new List<WindowState>();
        window.PropertyChanged += (_, e) => { if (e.Property == Window.WindowStateProperty) states.Add(window.WindowState); };
        Environment.SetEnvironmentVariable("WAYLAND_DISPLAY", wayland ? "wayland-test" : null);
        tray.ShowWindow();
        var first = window.WindowState;
        Wait(1000);
        Environment.SetEnvironmentVariable("WAYLAND_DISPLAY", null);
        bool ok = before == (maximized ? WindowState.Maximized : WindowState.Normal) && window.IsVisible && states.SequenceEqual([before]);
        if (!ok) _failed++;
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what + (ok ? "" : $" (was {before}, then {string.Join(", ", states)}, visible {window.IsVisible})"));
        if (!wayland && !closed)
        {
            bool left = first == WindowState.Minimized;
            if (!left) _failed++;
            Console.WriteLine((left ? "ok   " : "FAIL ") + "and the desktop can restore it first" + (left ? "" : $" (the app had already made it {first})"));
        }
        other.Close();
        // The window's own tray doesn't know that this one hid it, so the close is a real one.
        KillerScan.App.SetSetting(CloseToTray.SettingName, "0");
        window.Close();
        Wait(200);
    }

    private static void Opens(string what, string saved, int x, int y)
    {
        KillerScan.App.SetSetting("WindowPlacement", saved);
        var window = new MainWindow();
        window.Show();
        Wait(1500);
        bool ok = window.Position == new PixelPoint(x, y) && window.Width == 1000 && window.Height == 700;
        if (!ok) _failed++;
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what + (ok ? "" : $" (at {window.Position}, {window.Width} x {window.Height}, not {x}, {y})"));
        window.Close();
        Wait(200);
    }

    private static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromMilliseconds(milliseconds));
        Dispatcher.UIThread.PushFrame(frame);
    }
}
