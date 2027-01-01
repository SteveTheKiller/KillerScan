using System.Text.Json;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using KillerScan.Controls;
using KillerScan.Services;

namespace KillerScan;

public partial class App : Application
{
    internal static string[] Args = [];
    internal static void Mark(string what)
    {
        if (!Args.Contains("--times")) return;
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        Console.WriteLine($"{(DateTime.Now - self.StartTime).TotalMilliseconds,6:0} ms {GC.GetTotalMemory(false) / 1048576,4} MB managed  {what}");
    }
    internal static string? Option(string name) { int i = Array.IndexOf(Args, "--" + name); return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null; }
    internal static bool IsPortable() => false;
    /// <summary>The window talks to a Wayland desktop itself, not through X11.</summary>
    internal static bool OnWayland => OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 } && !Args.Contains("--x11");
    // DoNotVerify for the reason in AppDataFolder.cs: a new account has no .config yet.
    private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "KillerScan", "settings.json");
    private static readonly Lazy<Dictionary<string, string>> Settings = new(() =>
    { try { return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(SettingsPath)) ?? []; } catch { return []; } });
    internal static string? GetSetting(string name) => Settings.Value.GetValueOrDefault(name);
    internal static void SetSetting(string name, string value)
    {
        lock (Settings)
        {
            Settings.Value[name] = value;
            // Written beside the file and moved over it, so a crash mid-write leaves the old settings intact.
            string temp = SettingsPath + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
                File.WriteAllText(temp, JsonSerializer.Serialize(Settings.Value));
                File.Move(temp, SettingsPath, overwrite: true);
            }
            catch { try { File.Delete(temp); } catch { } }
        }
    }

    /// <summary>One ink piece on its own, to compare against the same piece drawn by WPF.</summary>
    private static void DrawInk(string path)
    {
        var size = new Size(1200, 700);
        using var bmp = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1200, 700));
        using (var dc = bmp.CreateDrawingContext())
        {
            dc.FillRectangle(new SolidColorBrush(Color.FromRgb(0x40, 0x40, 0x40)), new Rect(size));
            using (KillerFamily.Compat.DrawingContext.PushLayer(dc, TrashPolkaInk.PaneOpacity)) TrashPolkaInk.DrawFrozen(Color.FromRgb(0xC8, 0x20, 0x38), size, TrashPolkaInk.WindowSeed).Draw(dc);
        }
        bmp.Save(path, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
    }
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        Mark("toolkit up");
        AppTheme.Configure();
        KillerScan.Controls.AnimationSwitch.Start();
        ThemeManager.Initialize();
        RequestedThemeVariant = Option("theme") is "98SE" or "Light" ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
        if (Option("theme") is { } name)
        {
            // An unknown name is ignored with a note, so a typo starts the app as usual.
            // TryParse also takes any number, so a number has to name a real accent too.
            if (ThemeManager.Named(name) is var (theme, color))
            {
                ThemeManager.Apply(theme);
                if (color is { } its) ThemeManager.ApplyAccent(theme, its);   // Blood, Greed and Cyanotic name a color of Bruised
                if (Option("accent") is { } accent)
                {
                    if (Enum.TryParse<Accent>(accent, out var picked) && Enum.IsDefined(picked)) ThemeManager.ApplyAccent(theme, picked);
                    else Console.Error.WriteLine($"Unknown accent: {accent}");
                }
            }
            else Console.Error.WriteLine($"Unknown theme: {name}");
        }
        Mark("theme");
        KillerFamily.Compat.TreeExtensions.TrackInput();
        SelectedText.Track();
        if (OnWayland) { KillerFamily.Accessibility.ScreenReader.StartOnWayland(); WaylandKeyRepeat.Start(); WaylandPointer.Start(); }
        KillerScan.Controls.AltDrag.Register();         // Alt+drag moves and Alt+right-drag sizes any window, as on Windows
        KillerFamily.Controls.WheelNotch.Register();    // the wheel moves every view as far as on Windows
        KillerScan.Controls.TextInputMenu.Register();   // the right-click card of every text box
        // An AppImage copy updates itself from this release asset; Linux/Package/build-packages.sh gives it that name.
        LinuxUpdate.AppImageAsset = "KillerScan-x86_64.AppImage";
        LinuxUpdate.RememberImage();
        // A tooltip sits inside a margin that holds its shadow, so it moves back by that margin.
        ToolTip.HorizontalOffsetProperty.OverrideDefaultValue<Control>(-8);
        CursorTheme.PlaceTips();
        IconTheme.Watch();
        ContentControl.ContentProperty.Changed.AddClassHandler<ToolTip>((tip, _) =>
        {
            KillerFamily.Layout.TooltipTextConverter.SetWrapContent(tip, true);
            // 98SE's scan bar buttons go without it above 100% app size, and a tooltip would take that over from its button.
            tip.UseLayoutRounding = true;
        });
        KillerFamily.Accessibility.AccessibleControls.Initialize();
        KillerFamily.Theming.AccentShadow.Initialize();
        KillerFamily.Layout.ShortcutHints.Initialize(GetSetting, SetSetting);
        Resources.MergedDictionaries.Add(System.Windows.ResourceDictionary.Load("Controls/Controls.xaml"));
        Resources.MergedDictionaries.Add(System.Windows.ResourceDictionary.Load("AppStyles.xaml"));
        Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary { Source = new Uri("pack://application:,,,/Strings/en-US.xaml") });
        if (Option("lang") is { } lang)
        {
            var match = Enum.GetValues<Locale>().Where(l => (LocaleManager.FileFor(l) ?? "en-US") == lang).ToList();
            if (match.Count > 0) SetSetting("Locale", match[0].ToString());
            else Console.Error.WriteLine($"Unknown language: {lang}");
        }
        LocaleManager.Initialize();
        LayoutDirection.Install();
        Mark("styles and strings");
        FilmGrain.Initialize();
        KillerScan.Shell.RailSizes.Init();
        GrainTexture.Publish();
        // Linux desktops give no contrast palette, so while the desktop asks for high contrast the app shows Black with
        // no grain and saves neither, and goes back to the saved theme the moment it stops asking.
        KillerFamily.Accessibility.DesktopContrast.Changed += () =>
        {
            System.Windows.SystemParameters.Changed(nameof(System.Windows.SystemParameters.HighContrast));
            ThemeManager.StandIn(KillerFamily.Accessibility.DesktopContrast.High ? Theme.Black : null);
        };
        KillerFamily.Accessibility.DesktopContrast.Watch();
        Mark("grain");
        OuiLookup.Load();
        Mark("vendor list");
        if (Args.Contains("--json-check")) { KillerFamily.Compat.SavedTypesCheck.Run(); Environment.Exit(0); }
        if (Option("ink") is { } ink) { DrawInk(ink); Environment.Exit(0); }
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = Features.Cli.CliRunner.UiScanIndex(Args) is var at and >= 0 ? new Shell.MainWindow(string.Join(",", Args.Skip(at + 1)), true) : new Shell.MainWindow();
        base.OnFrameworkInitializationCompleted();
        if (OperatingSystem.IsLinux()) _ = Task.Run(KeepMenuEntry);
    }

    /// <summary>Gives a copy run from a folder or an AppImage the menu entry its dock list and icon come from (MenuEntry.cs).</summary>
    private static void KeepMenuEntry()
    {
        // Run through the shared runtime, as in development, the program is dotnet and no copy of KillerScan.
        if (Environment.ProcessPath is not { } program || Path.GetFileName(program) != "KillerScan") return;
        string home = Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } own ? own
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        // A terminal can name other folders and leave out the system's, where a package's own entry is.
        string shared = Environment.GetEnvironmentVariable("XDG_DATA_DIRS") + ":/usr/local/share:/usr/share";
        using var packaged = new StreamReader(typeof(App).Assembly.GetManifestResourceStream("KillerScan.desktop")!);
        using var icon = new MemoryStream();
        using (var picture = typeof(App).Assembly.GetManifestResourceStream("killerscan.png")!) picture.CopyTo(icon);
        // An AppImage runs from a folder that is gone when it ends, so the command is the AppImage file.
        MenuEntry.Keep(home, shared.Split(':', StringSplitOptions.RemoveEmptyEntries), packaged.ReadToEnd(),
            MenuEntry.Quoted(LinuxUpdate.AppImage() ?? program), icon.ToArray());
    }
}

static class Program
{
    /// <summary>The app's own fonts, and the Windows faces the themes name as their closest faces here. One that is installed keeps its
    /// name: the system also picks it for scripts the app's own faces lack, and a stand-in without those letters would leave the text blank.</summary>
    private static FontManagerOptions Fonts(IEnumerable<string> installed)
    {
        var own = installed.ToHashSet(StringComparer.OrdinalIgnoreCase);
        string code = KillerFamily.Controls.CodeFont.Pick(own);
        var faces = new Dictionary<string, FontFamily>
        {
            ["Segoe UI"] = new("avares://KillerScan/Fonts/#Killer Sans UI"),
            ["Microsoft Sans Serif"] = new("Liberation Sans"), ["Consolas"] = new(code), ["Courier New"] = new(code),
        };
        foreach (string name in faces.Keys.Where(own.Contains).ToList()) faces.Remove(name);
        faces["Segoe MDL2 Assets"] = faces["Marlett"] = new("avares://KillerScan/Fonts/#Killer Icons");
        return new() { DefaultFamilyName = "avares://KillerScan/Fonts/#Killer Sans UI", FontFamilyMappings = faces };
    }

    [System.Runtime.InteropServices.DllImport("libc.so.6", EntryPoint = "dlopen")]
    private static extern nint OpenLibrary(string path, int flags);

    /// <summary>Ties the text shaper that ships with the app to its own code. FreeType 2.14 loads the system's HarfBuzz for the whole process
    /// while fontconfig reads a font that isn't in its cache yet. A shaper still looking for its functions after that finds the system's, and the app crashes.</summary>
    private static void BindTextShaper()
    {
        const int now = 2;
        try { OpenLibrary(Path.Combine(AppContext.BaseDirectory, "libHarfBuzzSharp.so"), now); }
        catch (EntryPointNotFoundException) { }   // a C library from before 2.34, older than any FreeType that does this
    }

    [STAThread]
    public static void Main(string[] args)
    {
        App.Args = args;
        // WPF lets a button draw outside its own box; Avalonia cuts it off there (theme radios sit 8 px to the left).
        Visual.ClipToBoundsProperty.OverrideDefaultValue<Avalonia.Controls.Button>(false);
        App.Mark("main");
        // WPF registers pack: addresses; the shared files name their theme files and fonts with them.
        if (!UriParser.IsKnownScheme("pack")) UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
        EngineHost.Configure();
        DemoData.Enabled = args.Any(a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase) || a.Equals("/demo", StringComparison.OrdinalIgnoreCase));
        // Card header lines fade and scroll like a tab title, as App.xaml.cs sets them on Windows.
        KillerFamily.Controls.CardBuilder.LineScroll = clip => { KillerScan.Controls.TabTitleScroll.SetHoverSource(clip, clip); KillerScan.Controls.TabTitleScroll.PlayWhenShown(clip); };
        // A command line run never opens a window, so it needs no display. A report's ink still has to be drawn, which the window's start readies otherwise.
        ReportWallpaper.StartDrawing = Avalonia.Skia.SkiaPlatform.Initialize;
        if (Features.Cli.CliRunner.UiScanIndex(args) < 0 && Features.Cli.CliRunner.TryRunCli(args, out int exitCode)) { Environment.ExitCode = exitCode; return; }
        ReportWallpaper.StartDrawing = null;
        if (OperatingSystem.IsLinux()) BindTextShaper();   // before anything looks for a font
        var app = AppBuilder.Configure<App>().UsePlatformDetect().With(Fonts(SkiaSharp.SKFontManager.Default.GetFontFamilies()))
            .LogToTrace(Avalonia.Logging.LogEventLevel.Warning);
        System.Diagnostics.Trace.Listeners.Add(new System.Diagnostics.TextWriterTraceListener(Console.Error));
        if (OperatingSystem.IsLinux())
            // Avalonia calls ForceDrawnDecorations experimental, so this shows a warning. Nothing else has the app draw its own title bar.
            app = App.OnWayland
                ? app.With(new WaylandPlatformOptions { GlProfiles = [], ForceDrawnDecorations = true }).UseWayland()
                : app.With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software] });
        app.StartWithClassicDesktopLifetime(args);
    }
}
