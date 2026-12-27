using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The footer's links do what they say when a person clicks them: PORTABLE opens the install dialog
/// and the version opens About. Runs the real main window off screen and feeds it the raw mouse
/// reports a real click produces, so a handler the markup compiler dropped (kfc:FooterLink.Click in
/// XAML compiles to nothing) fails here. Enter on a focused link
/// clicks it too, and every footer link is a tab stop.
/// </summary>
internal static class FooterLinkTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Failures = [];

    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hwnd, ref POINT point);
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

    internal static void Run()
    {
        ThemeManager.Apply(Theme.Dark);
        var window = new MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000,
            Width = 1300, Height = 800, ShowActivated = false, ShowInTaskbar = false
        };
        window.Show();
        Pump(700);
        var hwnd = new WindowInteropHelper(window).Handle;
        var portable = (TextBlock)window.FindName("PortableBadge")!;
        var version = (TextBlock)window.FindName("VersionLabel")!;
        var about = (FrameworkElement)window.FindName("AboutOverlay")!;
        portable.Visibility = Visibility.Visible;
        Pump(300);

        // KS_FOOTER_SHOTS=<folder> saves the version cell at rest and with each link under the pointer.
        string? shots = Environment.GetEnvironmentVariable("KS_FOOTER_SHOTS");
        if (shots is { Length: > 0 })
        {
            System.IO.Directory.CreateDirectory(shots);
            var cell = (FrameworkElement)window.FindName("VersionCell")!;
            var source = (HwndSource)PresentationSource.FromVisual(window)!;
            foreach (var theme in new[] { Theme.Dark, Theme.Light })
            {
                ThemeManager.Apply(theme);
                typeof(MainWindow).GetMethod("ApplyFlatChrome", Any)!.Invoke(window, null);
                Pump(500);
                string tag = theme.ToString().ToLowerInvariant();
                Save(window, cell, System.IO.Path.Combine(shots, $"footer-{tag}-rest.png"));
                foreach (var (link, name) in new[] { (version, "version"), (portable, "portable") }.Concat(FindCopyright(window).Select(c => (c, "copyright"))))
                {
                    var screen = link.PointToScreen(new Point(link.ActualWidth / 2, link.ActualHeight / 2));
                    var point = new POINT { X = (int)Math.Round(screen.X), Y = (int)Math.Round(screen.Y) };
                    ScreenToClient(hwnd, ref point);
                    Report(source, Activate | AbsoluteMove, point.X, point.Y);
                    Pump(200);
                    Save(window, cell, System.IO.Path.Combine(shots, $"footer-{tag}-hover-{name}.png"));
                }
                Report(source, AbsoluteMove, 5, 5);
                Pump(200);
            }
            ThemeManager.Apply(Theme.Dark);
            typeof(MainWindow).GetMethod("ApplyFlatChrome", Any)!.Invoke(window, null);
            Pump(500);
        }

        int installDialogs = 0;
        var seen = new HashSet<ConfirmDialog>();
        var closer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
        closer.Tick += (_, _) =>
        {
            // A prompt that was told to close stays for as long as it fades out, so each one counts once.
            foreach (var dialog in Application.Current.Windows.OfType<ConfirmDialog>().Where(seen.Add).ToList()) { installDialogs++; dialog.Close(); }
        };
        closer.Start();

        Click(hwnd, window, portable);
        Pump(600);
        if (installDialogs != 1) Failures.Add($"A real click on PORTABLE opened {installDialogs} install dialogs, not 1.");

        Click(hwnd, window, version);
        Pump(600);
        if (about.Visibility != Visibility.Visible) Failures.Add("A real click on the version did not open About.");
        about.Visibility = Visibility.Collapsed;
        Pump(200);

        // Enter on the focused link, through the keyboard device, clicks it as a button does.
        int before = installDialogs;
        Press(portable, Key.Enter);
        Pump(600);
        if (installDialogs != before + 1) Failures.Add("Enter on a focused PORTABLE did not open the install dialog.");
        closer.Stop();

        var links = new[] { version, portable }.Concat(FindCopyright(window)).ToList();
        if (links.Count != 3) Failures.Add($"Found {links.Count} footer links, not 3.");
        foreach (var link in links)
            if (!link.Focusable) Failures.Add($"Footer link \"{link.Text}\" is not a keyboard tab stop.");

        window.Close();
        if (Failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: real clicks on PORTABLE and the version open the install dialog and About, Enter clicks a focused link, and all three footer links are tab stops.");
    }

    private static IEnumerable<TextBlock> FindCopyright(DependencyObject root)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is TextBlock text && KillerFamily.Controls.FooterLink.GetNavigateUri(text) is { Length: > 0 }) yield return text;
            foreach (var found in FindCopyright(child)) yield return found;
        }
    }

    // RawMouseActions (PresentationCore, internal): the flags HwndMouseInputProvider reports for a click.
    private const int Activate = 0x2, AbsoluteMove = 0x10, Button1Press = 0x40, Button1Release = 0x80;

    /// <summary>
    /// Hands WPF the raw mouse report its Win32 mouse provider builds from WM_MOUSEMOVE, WM_LBUTTONDOWN
    /// and WM_LBUTTONUP. A posted message is not enough: the provider checks the real cursor, which
    /// cannot be moved on the hidden desktop the window tests run on. From the report on, the path is
    /// the one a real click takes: hit testing, mouse over, the preview and bubbling button events.
    /// </summary>
    private static void Report(HwndSource source, int actions, int x, int y)
    {
        var core = typeof(UIElement).Assembly;
        var reportType = core.GetType("System.Windows.Input.RawMouseInputReport", true)!;
        var actionsType = core.GetType("System.Windows.Input.RawMouseActions", true)!;
        var report = Activator.CreateInstance(reportType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
            [InputMode.Foreground, Environment.TickCount, source, Enum.ToObject(actionsType, actions), x, y, 0, IntPtr.Zero], null)!;
        var args = (InputEventArgs)Activator.CreateInstance(core.GetType("System.Windows.Input.InputReportEventArgs", true)!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
            [null, report], null)!;
        args.RoutedEvent = (RoutedEvent)typeof(InputManager).GetField("PreviewInputReportEvent", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        InputManager.Current.ProcessInput(args);
    }

    /// <summary>Moves onto the middle of <paramref name="target"/>, presses and releases there.</summary>
    private static void Click(IntPtr hwnd, Window window, FrameworkElement target)
    {
        var screen = target.PointToScreen(new Point(target.ActualWidth / 2, target.ActualHeight / 2));
        var point = new POINT { X = (int)Math.Round(screen.X), Y = (int)Math.Round(screen.Y) };
        ScreenToClient(hwnd, ref point);
        var source = (HwndSource)PresentationSource.FromVisual(window)!;
        Report(source, Activate | AbsoluteMove, point.X, point.Y);
        Pump(150);
        if (!target.IsMouseOver)
        {
            var hit = window.InputHitTest(target.TranslatePoint(new Point(target.ActualWidth / 2, target.ActualHeight / 2), window));
            Failures.Add($"The pointer never reached \"{(target as TextBlock)?.Text}\" at {point.X},{point.Y}: WPF has it over "
                + $"{Mouse.DirectlyOver?.GetType().Name ?? "nothing"} ({(Mouse.DirectlyOver as FrameworkElement)?.Name}), and a hit test there finds "
                + $"{hit?.GetType().Name ?? "nothing"} ({(hit as FrameworkElement)?.Name}); window at {window.Left},{window.Top} {window.ActualWidth}x{window.ActualHeight}.");
        }
        // Under the pointer the link takes the theme's main text color, plainly lighter than the footer gray.
        else if (target is TextBlock text && window.TryFindResource(KillerFamily.Controls.FooterLink.HoverBrushKey) is System.Windows.Media.SolidColorBrush main
            && (text.Foreground as System.Windows.Media.SolidColorBrush)?.Color != main.Color)
            Failures.Add($"\"{text.Text}\" under the pointer is {text.Foreground}, not the theme's main text {main.Color}.");
        Report(source, AbsoluteMove | Button1Press, point.X, point.Y);
        Pump(100);
        Report(source, AbsoluteMove | Button1Release, point.X, point.Y);
    }

    private static void Save(Window window, FrameworkElement part, string path)
    {
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
        var full = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)Math.Ceiling(window.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(window.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
        full.Render(window);
        var box = part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
        var crop = new Int32Rect((int)(box.X * dpi.DpiScaleX), (int)(box.Y * dpi.DpiScaleY),
            (int)(box.Width * dpi.DpiScaleX), (int)(box.Height * dpi.DpiScaleY));
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(new System.Windows.Media.Imaging.CroppedBitmap(full, crop)));
        using var file = System.IO.File.Create(path);
        encoder.Save(file);
    }

    private static void Press(FrameworkElement target, Key key)
    {
        var source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
