using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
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

        Console.WriteLine(_failed == 0 ? "PASS" : $"{_failed} FAILED");
        return _failed;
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
