using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerScan;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The What's new card's header is the title bar, as in KillerPDF: one row of the title bar's height
/// with the title bar's icon and wordmark at the same size and in the same place, the box and Got it
/// small on the right, and the notes pane dropped so the gap under the icon matches the gap over it.
/// 98SE names the card in its caption band, so the logo drops out there. Runs the real main window
/// off screen and opens the card with this version's notes.
/// </summary>
internal static class WhatsNewCardTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Failures = [];

    internal static void Run()
    {
        // The notes scrolled at 8 to 20 frames a second because App forced software rendering for
        // every user; it now does so only when a remote-control tool is found (RenderModeService).
        string app = File.ReadAllText(Path.Combine(TestRepository.Find().FullName, "App.xaml.cs"));
        if (!app.Contains("Services.RenderModeService.Apply();") || app.Contains("RenderMode.SoftwareOnly"))
            Failures.Add("App.xaml.cs forces software rendering instead of calling RenderModeService.Apply().");
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        if (shots is { Length: > 0 }) Directory.CreateDirectory(shots); else shots = null;
        ThemeManager.Apply(Theme.Dark);
        var window = new MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000,
            Width = 1100, Height = 800, ShowActivated = false, ShowInTaskbar = false
        };
        window.Show();
        Pump(700);
        string version = ReleaseNotes.Normalize(AppInfo.Version);
        var notes = ReleaseNotes.LoadEmbedded(typeof(MainWindow).Assembly, version)
            ?? throw new InvalidOperationException("No embedded notes for " + version + ".");
        typeof(MainWindow).GetMethod("ShowWhatsNew", Any)!.Invoke(window, [notes]);
        Pump(900);

        foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.TrashPolka, Theme.SE98 })
        {
            // The theme picker's own steps (Theme.cs ThemeRadio_Checked): apply, then the 98SE chrome.
            ThemeManager.Apply(theme);
            typeof(MainWindow).GetMethod("ApplyFlatChrome", Any)!.Invoke(window, null);
            Pump(700);
            Check(window, theme);
            Save(window, shots, "whatsnew-" + theme.ToString().ToLowerInvariant());
        }
        ThemeManager.Apply(Theme.Dark);
        // A demo run never shows the card, and this suite is one until here. Nothing scans while it's off.
        bool demo = DemoData.Enabled;
        DemoData.Enabled = false;
        try { ATestBuildNeverUsesUpTheReleasedCard(window, version); }
        finally { DemoData.Enabled = demo; }
        window.Close();
        if (Failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: the What's new header is the title bar on Dark, Light and Trash Polka, and 98SE drops its logo under the caption band.");
        Console.WriteLine("PASS: a test build shows its card once and leaves the released app's card to be shown, once, whichever runs first.");
    }

    // This run is a test build itself: its debug file is beside it. Each start below is the app's own check at startup,
    // which looks once per process, so the flag it keeps for that is put back first.
    private static void ATestBuildNeverUsesUpTheReleasedCard(MainWindow window, string version)
    {
        var overlay = (UIElement)window.FindName("WhatsNewOverlay");
        const string older = "1.0.0", released = "WhatsNewSeen", unreleased = "WhatsNewSeenUnreleased";
        bool Shows(string method, params object[] arguments)
        {
            typeof(MainWindow).GetMethod("CloseWhatsNew", Any)!.Invoke(window, null);
            Pump(500);
            overlay.Visibility = Visibility.Collapsed;
            typeof(MainWindow).GetField("_whatsNewChecked", Any)!.SetValue(window, false);
            typeof(MainWindow).GetMethod(method, Any)!.Invoke(window, arguments);
            return overlay.Visibility == Visibility.Visible;
        }
        bool TestBuildShows() => Shows("ShowWhatsNewAfterUpdate");
        bool ReleasedShows() => Shows("ShowWhatsNewOnce", false);
        void Want(bool condition, string what) { if (!condition) Failures.Add(what); }

        App.SetSetting(released, older);
        App.RemoveSetting(unreleased);
        Want(TestBuildShows(), "A test build shows its version's card.");
        Want(App.GetSetting(released) == older, $"A test build left \"{App.GetSetting(released)}\" as the version the released app has shown, want \"{older}\".");
        if (typeof(MainWindow).GetMethod("ShowWhatsNewOnce", Any) == null) { Failures.Add("The card doesn't tell a test build from a released one."); return; }
        Want(!TestBuildShows(), "A test build shows its card only once.");
        Want(ReleasedShows(), "The released app shows its card after a test build of the same version ran.");
        Want(App.GetSetting(released) == version, "The released app records its version.");
        Want(!ReleasedShows(), "The released app shows its card only once.");

        App.RemoveSetting(unreleased);
        Want(!TestBuildShows(), "A test build stays quiet when the released app already showed the version.");

        // The first start on a PC with no earlier version: nothing is new to a released app, and a test build decides nothing for it.
        App.RemoveSetting(released);
        Want(TestBuildShows() || App.GetSetting(unreleased) == version, "A test build's first start counts as seen for test builds.");
        Want(App.GetSetting(released) == null, "A test build's first start leaves the released app's mark empty.");

        App.SetSetting(released, older);
        App.RemoveSetting(unreleased);
        App.SetSetting("ShowWhatsNew", "0");
        Want(!TestBuildShows() && App.GetSetting(unreleased) == version && App.GetSetting(released) == older, "Turned off, a test build records only its own mark.");
        Want(!ReleasedShows() && App.GetSetting(released) == version, "Turned off, the released app still counts the version as seen.");
        App.RemoveSetting("ShowWhatsNew");
    }

    private static void Check(MainWindow window, Theme theme)
    {
        var header = (FrameworkElement)window.FindName("WhatsNewHeader");
        var logo = (FrameworkElement)window.FindName("WhatsNewLogo");
        var actions = (FrameworkElement)window.FindName("WhatsNewActions");
        var notes = (FrameworkElement)window.FindName("WhatsNewNotes");
        var gotIt = (FrameworkElement)window.FindName("WhatsNewGotIt");
        var check = (FrameworkElement)window.FindName("WhatsNewShowCheck");
        double bar = window.TryFindResource("TitleBarHeight") is double b ? b : 29;
        string when = theme.ToString();
        if (Math.Abs(header.ActualHeight - bar) > 0.5) Failures.Add($"{when}: the header is {header.ActualHeight:0.#} tall, want the title bar's {bar:0.#}.");
        if (gotIt.ActualHeight > 24.5) Failures.Add($"{when}: Got it is {gotIt.ActualHeight:0.#} tall, want KillerPDF's small button.");
        Rect h = Bounds(header, window), n = Bounds(notes, window), a = Bounds(actions, window), g = Bounds(gotIt, window);
        if (a.Right > h.Right + 0.5) Failures.Add($"{when}: the buttons run past the header.");
        Console.WriteLine($"{when}: header {h.Height:0.#}, Got it {g.Width:0.#}x{g.Height:0.#}, box {check.ActualHeight:0.#}, notes start {n.Top - h.Bottom:0.#} under the header, logo {(logo.IsVisible ? "shown" : "hidden")}.");
        if (theme == Theme.SE98)
        {
            if (!((FrameworkElement)window.FindName("WhatsNewCaption")).IsVisible) Failures.Add("98SE: the card has no caption band.");
            if (logo.IsVisible) Failures.Add("98SE: the header repeats the icon and wordmark under the caption band.");
            if (Math.Abs(n.Top - h.Bottom) > 0.5) Failures.Add($"98SE: the notes sit {n.Top - h.Bottom:0.#} under the header, want 0.");
            return;
        }
        if (!logo.IsVisible) { Failures.Add($"{when}: the header has no logo."); return; }
        // The card's icon and wordmark sit where the title bar's do, measured from each row's top-left.
        var title = (FrameworkElement)window.FindName("TitleBarGrid");
        var titleIcon = (FrameworkElement)window.FindName("TitleIcon");
        var titleWord = (FrameworkElement)window.FindName("LogoBar");
        var row = ((Panel)logo).Children.OfType<Panel>().Single(KillerScan.Controls.AppMark.GetPlain);
        var cardIcon = (FrameworkElement)row.Children[0];
        var cardWord = (FrameworkElement)row.Children[1];
        Rect t = Bounds(title, window);
        if (((KillerScan.Controls.AppMark)logo).HasPiece)
        {
            // The icon and the name in one piece: the card's is the title bar's.
            Rect mine = Bounds(logo, window), theirs = Bounds((FrameworkElement)window.FindName("TitleMark"), window);
            if (Math.Abs(mine.Left - h.Left - theirs.Left + t.Left) > 0.5 || Math.Abs(mine.Width - theirs.Width) > 0.5)
                Failures.Add($"{when}: the card's icon and name are {mine.Width:0.#} wide at {mine.Left - h.Left:0.#}, the title bar's {theirs.Width:0.#} at {theirs.Left - t.Left:0.#}.");
            return;
        }
        Vector Offset(FrameworkElement e, Rect row) => Bounds(e, window).TopLeft - row.TopLeft;
        Rect cardRow = h;
        foreach (var (mine, theirs, name) in new[] { (cardIcon, titleIcon, "icon"), (cardWord, titleWord, "wordmark") })
        {
            Vector d = Offset(mine, cardRow) - Offset(theirs, t);
            Size ms = Bounds(mine, window).Size, ts = Bounds(theirs, window).Size;
            if (Math.Abs(d.X) > 0.5 || Math.Abs(d.Y) > 0.5) Failures.Add($"{when}: the card's {name} sits {d.X:0.#},{d.Y:0.#} off the title bar's.");
            if (Math.Abs(ms.Width - ts.Width) > 0.5 || Math.Abs(ms.Height - ts.Height) > 0.5)
                Failures.Add($"{when}: the card's {name} is {ms.Width:0.#}x{ms.Height:0.#}, the title bar's {ts.Width:0.#}x{ts.Height:0.#}.");
        }
        // The gap under the icon down to the notes matches the gap over it.
        Rect icon = Bounds(cardIcon, window);
        double over = icon.Top - h.Top, under = n.Top - icon.Bottom;
        if (Math.Abs(over - under) > 1) Failures.Add($"{when}: {over:0.#} over the icon and {under:0.#} under it to the notes.");
    }

    private static Rect Bounds(FrameworkElement element, Visual root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    private static void Save(MainWindow window, string? folder, string name)
    {
        if (folder == null) return;
        var card = (FrameworkElement)((FrameworkElement)window.FindName("WhatsNewHeader")).Parent;
        var root = (FrameworkElement)window.Content;
        Rect r = Bounds(card, root);
        var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var crop = new CroppedBitmap(bitmap, new Int32Rect((int)Math.Max(0, r.Left - 12), (int)Math.Max(0, r.Top - 12),
            (int)Math.Min(r.Width + 24, root.ActualWidth - Math.Max(0, r.Left - 12)), (int)Math.Min(180, root.ActualHeight)));
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(crop));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
