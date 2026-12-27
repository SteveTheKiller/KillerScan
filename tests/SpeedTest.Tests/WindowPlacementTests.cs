using System;
using System.Windows;
using System.Windows.Threading;
using KillerScan;
using KillerScan.Shell;

/// <summary>
/// A window closed while minimized opens again the way it was before it was minimized. HistoryUiTests gives this the app's
/// resources and settings of its own, so the saved window place of the person running it is never touched.
/// </summary>
internal static class WindowPlacementTests
{
    private const string Setting = "WindowPlacement";

    internal static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Closes("maximized, then minimized", true, WindowState.Maximized, WindowState.Minimized);
        Closes("maximized", true, WindowState.Maximized);
        Closes("minimized", false, WindowState.Minimized);
        Closes("maximized, back to normal, then minimized", false, WindowState.Maximized, WindowState.Normal, WindowState.Minimized);
        Console.WriteLine("PASS: a window closed while minimized opens again as it was before.");
    }

    private static void Closes(string what, bool maximized, params WindowState[] states)
    {
        App.SetSetting(Setting, "60,40,1000,700,0");
        var window = new MainWindow();
        window.Show();
        Pump(500);
        foreach (var state in states) { window.WindowState = state; Pump(300); }
        window.Close();
        Pump(1200);
        string expected = "60,40,1000,700," + (maximized ? "1" : "0"), saved = App.GetSetting(Setting) ?? "nothing";
        if (saved != expected) throw new InvalidOperationException($"A window {what} saved {saved} when it closed, not {expected}.");

        var next = new MainWindow();
        var opens = next.WindowState;
        next.Show();
        Pump(300);
        next.Close();
        Pump(1200);
        if (opens != (maximized ? WindowState.Maximized : WindowState.Normal))
            throw new InvalidOperationException($"After closing {what}, the next window opens {opens}.");
    }

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
