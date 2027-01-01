using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml;
using KillerFamily.Theming;

/// <summary>
/// Light writes its accents in highlighter ink: accent text is dark without an outline, and a heading stands on
/// a marker stroke, in every theme but 98SE. A heading laid out under 98SE has to pick the stroke up when the user
/// switches to another theme, not only one created after the switch, and lose it on the way back.
/// </summary>
internal static class AccentOutlineThemeTests
{
    private sealed class TestApplication : KillerScan.App { protected override void OnStartup(StartupEventArgs e) { } }

    public static void Run()
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { Check(); } catch (Exception ex) { failure = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw failure;
        Console.WriteLine("PASS: Light's marker strokes follow theme switches (1 selected).");
    }

    private static void Check()
    {
        var directory = TestRepository.Find() ?? throw new InvalidOperationException("Repository app resources found.");
        var assembly = typeof(KillerScan.App).Assembly;
        typeof(Application).GetField("_resourceAssembly", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, assembly);
        var app = new TestApplication();
        KillerScan.Services.AppTheme.Configure();
        var xml = new XmlDocument();
        xml.Load(Path.Combine(directory.FullName, "App.xaml"));
        string dictionary = xml.DocumentElement!.FirstChild!.FirstChild!.OuterXml
            .Replace("clr-namespace:KillerScan.Controls", "clr-namespace:KillerScan.Controls;assembly=KillerScan")
            .Replace("clr-namespace:KillerFamily.Layout\"", "clr-namespace:KillerFamily.Layout;assembly=KillerScan\"")
            .Replace("clr-namespace:KillerFamily.Controls\"", "clr-namespace:KillerFamily.Controls;assembly=KillerScan\"");
        var context = new ParserContext { BaseUri = new Uri("pack://application:,,,/KillerScan;component/") };
        context.XmlnsDictionary.Add("", "http://schemas.microsoft.com/winfx/2006/xaml/presentation");
        context.XmlnsDictionary.Add("x", "http://schemas.microsoft.com/winfx/2006/xaml");
        context.XmlnsDictionary.Add("controls", "clr-namespace:KillerScan.Controls;assembly=KillerScan");
        context.XmlnsDictionary.Add("snap", "clr-namespace:KillerFamily.Windowing;assembly=KillerScan");
        context.XmlnsDictionary.Add("kl", "clr-namespace:KillerFamily.Layout;assembly=KillerScan");
        app.Resources = (ResourceDictionary)XamlReader.Parse(dictionary, context);
        AccentShadow.Initialize();

        if (SystemParameters.HighContrast) { Console.WriteLine("SKIP: Windows High Contrast draws no marker strokes."); return; }
        // A real window, off every monitor: a theme switch only reaches text in a window's tree.
        _host = new StackPanel();
        var window = new Window { Content = _host, Left = -10000, Top = -10000, Width = 300, Height = 200,
            ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None };
        window.Show();
        try { CheckAccents(); }
        finally { window.Close(); }
    }

    private static StackPanel _host = null!;

    private static void CheckAccents()
    {
        foreach (var accent in new[] { KillerScan.Services.Accent.Yellow, KillerScan.Services.Accent.Orange })
        {
            KillerScan.Services.ThemeManager.LoadDict(KillerScan.Services.Theme.SE98, accent);
            var early = Lay(new TextBlock { Text = "Keep the latest" });
            var earlyHeading = Lay(Heading("Scan History"));
            Require(early.Effect == null && earlyHeading.Background == null, $"98SE/{accent}: accent text has no outline and no stroke.");

            KillerScan.Services.ThemeManager.LoadDict(KillerScan.Services.Theme.Dark, accent);
            Pump();
            Require(early.Effect == null && earlyHeading.Background != null, $"Dark/{accent}: a heading picks up its stroke after the switch, and other accent text has no outline.");

            KillerScan.Services.ThemeManager.LoadDict(KillerScan.Services.Theme.Light, accent);
            Pump();
            Require(early.Effect == null, $"Light/{accent}: accent text has no outline.");
            Require(early.Foreground is System.Windows.Media.SolidColorBrush { Color: { R: 0x24, G: 0x23, B: 0x1C } }, $"Light/{accent}: accent text is dark.");
            Require(earlyHeading.Background != null, $"Light/{accent}: a heading laid out under 98SE has its stroke.");
            var lateHeading = Lay(Heading("Locations"));
            Require(lateHeading.Background != null, $"Light/{accent}: a heading laid out under Light has its stroke.");
            Save($"accent-stroke-light-{accent}");

            KillerScan.Services.ThemeManager.LoadDict(KillerScan.Services.Theme.SE98, accent);
            Pump();
            Require(earlyHeading.Background == null && lateHeading.Background == null, $"98SE/{accent}: switching back drops the stroke.");
        }
    }

    private static TextBlock Heading(string words)
    {
        var text = new TextBlock { Text = words, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Left };
        Marker.SetEnabled(text, true);
        return text;
    }

    // With KS_SURFACE_SHOTS set, the text is saved at 4x on the Light page for a look.
    private static void Save(string name)
    {
        string? folder = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        if (folder is not { Length: > 0 }) return;
        Directory.CreateDirectory(folder);
        _host.SetResourceReference(Panel.BackgroundProperty, "BackgroundBrush");
        _host.UpdateLayout();
        var size = new Size(_host.ActualWidth, _host.ActualHeight);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(size.Width * 4), (int)(size.Height * 4), 384, 384, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(_host);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }

    private static TextBlock Lay(TextBlock text)
    {
        text.SetResourceReference(TextBlock.ForegroundProperty, "RadioAccent");
        _host.Children.Add(text);
        _host.UpdateLayout();
        Pump();
        return text;
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
