using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KillerFamily.Shell;
using KillerFamily.Windowing;
using KillerScan.Services;
using MainWindow = KillerScan.Shell.MainWindow;

// Where KillerScan's own window opens on Linux under X11, from the place it saved: one saved on a screen that is gone
// comes back onto one that's connected, and one that can still be dragged stays. Also where its rail's menus open, in both
// reading directions, and the window's parts that once differed from Windows (WindowParts.cs). No window shows on a desktop.
// Run Linux/translate.py first. The test runs on Linux only, with a home folder of its own:
//   dotnet run --project tests/LinuxWindowPlace/LinuxWindowPlace.csproj --artifacts-path <scratch>
// With -- --parts it checks the parts alone, and with -- --tabs only that the tabs settle at every width (TabsSettle.cs).
internal static class Program
{
    private static int _failed;

    [STAThread]
    private static int Main(string[] args)
    {
        // On Windows the settings would be the real ones of whoever runs this.
        if (!OperatingSystem.IsLinux()) { Console.WriteLine("This test runs on Linux only."); return 2; }
        // The system's font library sees the environment this program was started with, never a change made since. So it starts itself
        // again with its own home folder and the fonts in it.
        if (Environment.GetEnvironmentVariable("KS_WINDOW_PLACE") is { } ready)
        {
            WindowParts.ManyFontsFolder = Path.Combine(ready, "fonts");
            return Run(args.Contains("--parts"), args.Contains("--tabs"));
        }
        string home = Directory.CreateTempSubdirectory("ks-window-place").FullName;
        Environment.SetEnvironmentVariable("KS_WINDOW_PLACE", home);
        foreach (string name in new[] { "HOME", "XDG_CONFIG_HOME", "XDG_DATA_HOME", "XDG_CACHE_HOME" }) Environment.SetEnvironmentVariable(name, home);
        // No desktop to ask either. Told that there is no tray, the app would bring its own window up after five seconds,
        // which this test never shows, and that one takes the keyboard from the window under test.
        Environment.SetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS", "unix:path=" + Path.Combine(home, "no-bus"));
        try
        {
            WindowParts.InstallManyFonts(Path.Combine(home, "fonts"));
            using var again = System.Diagnostics.Process.Start(Environment.ProcessPath!, args);
            again.WaitForExit();
            return again.ExitCode;
        }
        finally { Directory.Delete(home, true); }
    }

    internal static void Check(string what, bool ok, string found)
    {
        if (!ok) _failed++;
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what + (ok ? "" : $" ({found})"));
    }

    /// <summary>On a system without Liberation Mono, text in Consolas or Courier New gets a fixed-width font that is there.</summary>
    private static void CodeFontIsInstalled()
    {
        var fonts = typeof(KillerScan.App).Assembly.GetTypes().Single(t => t.Name == "Program")
            .GetMethod("Fonts", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        var faces = ((FontManagerOptions)fonts.Invoke(null, [new[] { "Noto Sans", "DejaVu Sans Mono" }])!).FontFamilyMappings!;
        foreach (string name in new[] { "Consolas", "Courier New" })
            Check($"{name} is drawn in the installed fixed-width font", faces[name].Name == "DejaVu Sans Mono", faces[name].Name);
    }

    private static int Run(bool partsOnly, bool tabsOnly)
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

        if (tabsOnly) { TabsSettle.Run(maximize: true); TabsSettle.Run(maximize: false); return Result(); }
        OldThemesAreBruised();
        CodeFontIsInstalled();
        AddressesShowWhole();
        WindowParts.Run();
        if (partsOnly) return Result();
        TabsSettle.Run(maximize: true);
        TabsSettle.Run(maximize: false);

        Opens("saved on its screen", "200,100,1000,700,0", 200, 100);
        Opens("saved half off the side", "1400,100,1000,700,0", 1400, 100);
        Opens("saved on a screen to the right that is gone", "4000,100,1000,700,0", 920, 100);
        Opens("saved on a screen above that is gone", "300,-1000,1000,700,0", 300, 0);

        foreach (bool maximized in new[] { true, false }) ClosesMinimized(maximized);
        foreach (bool wayland in new[] { false, true })
            foreach (bool maximized in new[] { true, false })
                foreach (bool closed in new[] { false, true })
                    ComesBack(wayland, maximized, closed);
        foreach (bool maximized in new[] { true, false }) AsksOverIt(maximized);
        OpensBesideTheRail(Locale.EnUS, "from the left edge");
        OpensBesideTheRail(Locale.FaIR, "from the right edge, in Persian");
        return Result();
    }

    private static void OldThemesAreBruised()
    {
        string found = "";
        try { BruisedSettingsTests.Run(); } catch (Exception ex) { found = ex.Message; }
        Check("a saved Blood, Greed or Cyanotic opens as Bruised in its own color", found.Length == 0, found);
    }

    private static int Result()
    {
        Console.WriteLine(_failed == 0 ? "PASS" : $"{_failed} FAILED");
        return _failed;
    }

    // The rail's theme and language menus and its history card open in the content pane, eight pixels from the rail. The rail is
    // on the right in a language that reads right to left.
    private static void OpensBesideTheRail(Locale language, string where)
    {
        KillerScan.App.SetSetting("WindowPlacement", "200,100,1000,700,0");
        var window = new MainWindow();
        window.Show();
        LocaleManager.Apply(language);
        Wait(1500);
        foreach (var (name, what) in new[] { ("ThemeButton", "the theme menu"), ("LangButton", "the language menu"), ("HistoryButton", "the history card") })
        {
            var button = window.FindControl<Button>(name)!;
            if (name != "HistoryButton") button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else
            {
                // The card opens on a right-click.
                var middle = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseDown(middle, MouseButton.Right);
                window.MouseUp(middle, MouseButton.Right);
            }
            Wait(600);
            var menu = name != "ThemeButton" ? button.ContextMenu! : (ContextMenu)typeof(MainWindow).GetField("_themeContextMenu",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;
            Beside($"{what} opens 8 pixels {where}", window, menu, language == Locale.FaIR, $"{name}-{language}");
            menu.Close();
            Wait(200);
        }
        LocaleManager.Apply(Locale.EnUS);
        window.Close();
        Wait(200);
    }

    // Avalonia's table takes the room it lacks from its columns, down to their smallest width. An address without its last digit is
    // another device's address.
    private static void AddressesShowWhole()
    {
        using var workspace = new KillerScan.Controls.ScanWorkspace("192.168.150.0/24", false);
        var window = new Window { Content = workspace, Width = 560, Height = 500 };
        window.Show();
        workspace.LoadSnapshot("192.168.150.0/24", [new() { IpAddress = "192.168.150.123", MacAddress = "DC:A6:32:8E:4F:B8", Vendor = "Raspberry Pi Trading Ltd", DeviceType = "Workstation" }]);
        Wait(800);
        var grid = workspace.FindControl<DataGrid>("ResultsGrid")!;
        var column = grid.Columns[0];
        var address = grid.GetVisualDescendants().OfType<TextBlock>().Single(part => part.Text == "192.168.150.123");
        double wanted = Math.Ceiling(address.TextLayout.WidthIncludingTrailingWhitespace);
        Check("a narrow window shows the whole IP address", address.Bounds.Width >= wanted && column.ActualWidth >= wanted + 16, $"{address.Bounds.Width} of {wanted}, in a column of {column.ActualWidth}");
        window.Close();
        Wait(200);
    }

    internal static void Beside(string what, MainWindow window, Control menu, bool rightToLeft, string shot)
    {
        Rect pane = OnScreen(window.FindControl<Control>("DevicesPane")!);
        // The menu's own frame, without the room its shadow takes.
        Rect card = menu.GetVisualDescendants().OfType<Control>().FirstOrDefault(part => part.Name == "MenuRoot") is { } root ? OnScreen(root) : default;
        double gap = rightToLeft ? pane.Right - card.Right : card.Left - pane.Left;
        bool ok = card.Width > 0 && Math.Abs(gap - 8) <= 1 && card.Left >= pane.Left && card.Right <= pane.Right;
        if (!ok) _failed++;
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what + (ok ? "" : $" (the menu is {card.Left} to {card.Right}, the pane {pane.Left} to {pane.Right})"));

        // Set KS_SURFACE_SHOTS to a scratch folder to keep a picture of the window with the menu over it.
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
        var top = TopLevel.GetTopLevel(menu)!;
        using var picture = new RenderTargetBitmap(new PixelSize((int)window.Width, (int)window.Height));
        using (var draw = picture.CreateDrawingContext())
        {
            draw.DrawImage(window.CaptureRenderedFrame()!, new Rect(window.ClientSize));
            if (top != window) draw.DrawImage(top.CaptureRenderedFrame()!, OnScreen(top).Translate(new Vector(-window.Position.X, -window.Position.Y)));
        }
        picture.Save(Path.Combine(folder, shot + ".png"), PngBitmapEncoderOptions.Default);
    }

    // A control's own left side is its right one on screen when it reads right to left.
    internal static Rect OnScreen(Visual shown) =>
        new Rect(shown.PointToScreen(default).ToPoint(1), shown.PointToScreen(new Point(shown.Bounds.Width, shown.Bounds.Height)).ToPoint(1)).Normalize();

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

    // A window closed while it's minimized opens again as it was before it was minimized.
    private static void ClosesMinimized(bool maximized)
    {
        string wanted = "200,100,1000,700," + (maximized ? "1" : "0");
        KillerScan.App.SetSetting("WindowPlacement", "200,100,1000,700,0");
        var window = new MainWindow();
        window.Show();
        Wait(500);
        if (maximized) { window.WindowState = WindowState.Maximized; Wait(300); }
        window.WindowState = WindowState.Minimized;
        Wait(300);
        window.Close();
        Wait(1000);
        string saved = KillerScan.App.GetSetting("WindowPlacement") ?? "nothing";
        Check($"{(maximized ? "maximized" : "normal")}, minimized and closed, it opens again as it was", saved == wanted, $"it saved {saved}, not {wanted}");
    }

    private static void Opens(string what, string saved, int x, int y)
    {
        KillerScan.App.SetSetting("WindowPlacement", saved);
        var window = new MainWindow();
        window.Show();
        Wait(1500);
        bool Placed() => window.Position == new PixelPoint(x, y) && window.Width == 1000 && window.Height == 700;
        WindowParts.Until(Placed);
        bool ok = Placed();
        if (!ok) _failed++;
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what + (ok ? "" : $" (at {window.Position}, {window.Width} x {window.Height}, not {x}, {y})"));
        window.Close();
        Wait(200);
    }

    internal static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromMilliseconds(milliseconds));
        Dispatcher.UIThread.PushFrame(frame);
    }
}
