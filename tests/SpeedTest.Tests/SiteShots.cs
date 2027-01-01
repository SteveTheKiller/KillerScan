using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Shell;
using KillerScan.Services;

/// <summary>
/// Landing page screenshots: the real main window with the demo scan, rendered off screen at a normal window size,
/// each shot with its own theme, accent, tab placement and view. Set KS_SITE_SHOTS to the output folder. Not a
/// regression check; it only renders.
/// </summary>
internal static class SiteShots
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Run()
    {
        string dir = Environment.GetEnvironmentVariable("KS_SITE_SHOTS") is { Length: > 0 } d ? d
            : throw new InvalidOperationException("Set KS_SITE_SHOTS to the output folder.");
        // The window has to be on a real part of the desktop, because WPF moves an open card back onto one.
        if (string.Equals(RealAppHost.DesktopName(), "Default", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The shots open real windows: run this through tests\\Invoke-HiddenDesktop.ps1, never on the Default desktop.");
        Directory.CreateDirectory(dir);
        // The app's own demo mode (KillerScan.exe --demo): fabricated network, scripted terminal, demo Keep Alive.
        DemoData.Enabled = true;
        App.SetSetting("TabsAtBottom", "1");
        ThemeManager.Apply(Theme.TrashPolka);
        ThemeManager.ApplyAccent(Theme.TrashPolka, Accent.Red);

        var window = new MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0,
            Width = 1240, Height = 800, ShowActivated = false, ShowInTaskbar = false
        };
        window.Show();
        Pump(800);
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        // The demo network is random per run; a fixed seed with 20 devices keeps every window sized to its content.
        int seed = Enumerable.Range(1, 500).First(s => DemoData.Generate(new Random(s)).Devices.Count == 20);
        scan.GetType().GetField("_demoRng", Any)!.SetValue(scan, new Random(seed));
        Invoke(scan, "GenerateDemoScan");
        Pump(600);
        var root = (FrameworkElement)window.Content;
        ContextMenu? menu = null;

        void Shot(string name, Theme theme, Accent accent, bool tabsBottom, Action show, int settle = 900,
            double width = 1100, double height = 720, double scale = 1.0, bool sidebarRight = false, bool sidebarOpen = false)
        {
            window.Width = width; window.Height = height;
            if ((bool)Field(window, "_sidebarCollapsed")! == sidebarOpen) Invoke(window, "ToggleSidebar");
            ThemeManager.Apply(theme);
            ThemeManager.ApplyAccent(theme, accent);
            // The theme picker's own follow-up (Theme.cs ThemeRadio_Checked): without it 98SE keeps the
            // wordmark in its navy caption instead of the plain Win98 title.
            Invoke(window, "ApplyFlatChrome");
            Invoke(window, "SetTabPlacement", tabsBottom);
            Invoke(window, "SelectSidebarSide", sidebarRight, false);
            Invoke(window, "ApplyAppScale", scale, false);
            Pump(600);
            // Also the theme picker's follow-up.
            Invoke(window, "RefreshSidebarWidth");
            Pump(200);
            show();
            Pump(settle);
            Save(Render(root, menu), Path.Combine(dir, name + ".png"));
            if (menu != null) { menu.IsOpen = false; menu = null; Pump(300); }
            Console.WriteLine($"{name}: {theme} {accent}, {width}x{height} at {scale:P0}, tabs {(tabsBottom ? "bottom" : "top")}, sidebar {(sidebarRight ? "right" : "left")}");
        }

        void Devices() => Invoke(window, "ShowScanView", "devices");
        void SelectRow(int index)
        {
            var grid = Descendants(root).OfType<DataGrid>().FirstOrDefault(g => g.IsVisible);
            if (grid is { Items.Count: > 0 }) { grid.SelectedIndex = Math.Min(index, grid.Items.Count - 1); grid.ScrollIntoView(grid.SelectedItem); }
        }

        // A selected row's card, opened where a right-click on that row would put it.
        void RowCard(string table, string prepare, double x, double y)
        {
            var grid = (DataGrid)scan.FindName(table);
            Invoke(scan, prepare);
            menu = grid.ContextMenu;
            menu.PlacementTarget = (UIElement)grid.ItemContainerGenerator.ContainerFromItem(grid.SelectedItem);
            menu.Placement = PlacementMode.RelativePoint;
            menu.HorizontalOffset = x; menu.VerticalOffset = y;
            menu.IsOpen = true;
        }

        // Every shot is a different mix of tab placement, theme, accent, app size, sidebar side and view. Tabs on
        // top with room to spare go in the title bar (TitleBarTabs.cs), on 98SE in the scan bar's row; a narrower
        // window keeps them in their own row. Each window is only as big as what it shows, and a window whose tabs
        // have their own row is a narrow one.
        App.SetSetting("TabsInTitleBar", "1");
        void Topology(string style)
        {
            ((Dictionary<string, string>)Field(scan, "_topologyOptions")!)["LinkStyle"] = style;
            Invoke(window, "ShowScanView", "topology");
            Pump(300);
            Invoke(scan, "RefreshTopology");
        }
        void History()
        {
            var list = (ListBox)window.FindName("HistoryList");
            if (list.Items.Count == 0) Invoke(window, "RefreshHistoryList");
            Pump(200);
            if (list.Items.Count > 0) { list.SelectedItem = list.Items.OfType<KillerScan.Services.ScanHistoryEntry>().First(entry => !entry.IsSpeedTest); Invoke(window, "ShowHistoryEntry"); }
            Pump(300);
            // All Devices fills the table; the Changes view of a demo run is only a row or two.
            if (Descendants(root).OfType<HistoryWorkspace>().FirstOrDefault() is { } history) Invoke(history, "SetView", true);
        }
        void Services() => Invoke(window, "ServicesButton_Click", window, new RoutedEventArgs());
        void KeepAlive()
        {
            Invoke(window, "Watch_Click", window, new RoutedEventArgs());
            Pump(500);
            var watch = Field(window, "_watchWorkspace")!;
            Invoke(watch, "Stop_Click", watch, new RoutedEventArgs());
            Pump(1500);
            // Six cards fill a window wide enough for the tabs to sit in its title bar. Demo addresses whose last
            // number leaves 2 when divided by 3 don't answer (NetworkToolsWindow.DemoReply): one of the six.
            var devices = DemoData.Current!.Devices.Where(d => d.Hostname.Length > 0 && d.OpenPorts.Count <= 3).ToList();
            bool Silent(KillerScan.Engine.NetworkDevice d) => int.Parse(d.IpAddress.Substring(d.IpAddress.LastIndexOf('.') + 1)) % 3 == 2;
            var watched = devices.Where(d => !Silent(d)).Take(5).Concat(devices.Where(Silent).Take(1)).Select(d => d.IpAddress);
            watch.GetType().GetField("_demoRng", Any)!.SetValue(watch, new Random(3));
            Invoke(watch, "RestartWith", string.Join(", ", watched));
        }
        void Terminal()
        {
            Invoke(window, "NewTerminalView");
            Pump(600);
            // A resize between shots drops the scripted session's scrollback, so each terminal shot clears the screen
            // and replays the demo session at its own size.
            if (Field(window, "_terminalControl") is KillerScan.Terminal.TerminalControl terminal && DemoData.Current is { } demo)
                terminal.ShowScript("\u001b[3J\u001b[2J\u001b[H" + DemoData.TerminalTranscript(demo));
        }

        // 2.0: no shot repeats a 1.9.10 combination or another 2.0 one.
        Shot("2.0-01-black-devices", Theme.Black, Accent.Orange, false, () => { Devices(); Pump(300); SelectRow(3); },
            width: 1040, height: 676);
        Shot("2.0-02-light-topology", Theme.Light, Accent.Teal, false, () => Topology("Straight"),
            width: 1040, height: 600, scale: 0.85, sidebarRight: true);
        Shot("2.0-03-blood-terminal", Theme.Bruised, Accent.Red, true, Terminal, 1500,
            width: 960, height: 500, scale: 1.1, sidebarOpen: true);
        Shot("2.0-04-98se-services", Theme.SE98, Accent.Green, false, () =>
        {
            Services(); Pump(300);
            var grid = (DataGrid)scan.FindName("ServicesGrid");
            grid.SelectedIndex = 4;
            grid.CurrentItem = grid.SelectedItem;
            Pump(200);
            RowCard("ServicesGrid", "PrepareServiceCard", 300, 12);
        }, width: 1080, height: 600, scale: 0.9, sidebarRight: true, sidebarOpen: true);
        Shot("2.0-05-trash-polka-keep-alive", Theme.TrashPolka, Accent.Magenta, false, KeepAlive, 14000,
            width: 1700, height: 564, sidebarRight: true);
        Shot("2.0-06-mourning-history", Theme.Mourning, Accent.Purple, true, History,
            width: 1270, height: 716, sidebarOpen: true);
        Shot("2.0-07-greed-shortcuts", Theme.Bruised, Accent.Green, false, () => { Devices(); Pump(300); Invoke(window, "ShowShortcuts"); },
            width: 1040, height: 760);
        ((FrameworkElement)window.FindName("ShortcutsOverlay")).Visibility = Visibility.Collapsed;
        Shot("2.0-08-decay-devices", Theme.Decay, Accent.Blue, false, () =>
        {
            Devices(); Pump(300); SelectRow(7); Pump(200);
            RowCard("ResultsGrid", "PrepareDeviceContextMenu", 330, 12);
        }, width: 940, height: 620, scale: 0.9, sidebarRight: true);
        ((FrameworkElement)window.FindName("ShortcutsOverlay")).Visibility = Visibility.Collapsed;
        // The HTML report of the same demo scan, opening in Trash Polka; a headless browser captures it afterwards.
        if (scan.GetType().GetField("_active", Any)?.GetValue(scan) is { } run
            && run.GetType().GetProperty("Devices")?.GetValue(run) is System.Collections.IEnumerable devices)
        {
            // The demo network is random per run, so the subnet line comes from the scan's own addresses.
            var list = devices.Cast<KillerScan.Engine.NetworkDevice>().ToList();
            string first = list.OrderBy(x => x.IpSortKey).First().IpAddress;
            string subnet = first.Substring(0, first.LastIndexOf('.')) + ".0/24";
            File.WriteAllText(Path.Combine(dir, "10-trash-polka-report.html"), ReportExport.BuildHtml(list, subnet, "trashpolka"));
            Console.WriteLine("10-trash-polka-report: HTML report in Trash Polka");
        }
        window.Close();
        Console.WriteLine("PASS: site shots saved to " + dir);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        int count = VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }

    /// <summary>The window, with the open card's own popup window over it at the place it has on screen.</summary>
    private static BitmapSource Render(FrameworkElement root, ContextMenu? menu = null)
    {
        root.UpdateLayout();
        var image = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth), (int)Math.Ceiling(root.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        image.Render(root);
        if (menu != null)
        {
            var popup = (FrameworkElement)(PresentationSource.FromVisual(menu)?.RootVisual ?? throw new InvalidOperationException("The card isn't open."));
            var card = new RenderTargetBitmap((int)Math.Ceiling(popup.ActualWidth), (int)Math.Ceiling(popup.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            card.Render(popup);
            var at = root.PointFromScreen(popup.PointToScreen(new Point(0, 0)));
            if (at.X < 0 || at.Y < 0 || at.X + card.Width > root.ActualWidth || at.Y + card.Height > root.ActualHeight)
                Console.WriteLine($"  the card runs past the window: {at.X:0},{at.Y:0} {card.Width:0}x{card.Height:0}");
            var over = new DrawingVisual();
            using (var draw = over.RenderOpen()) draw.DrawImage(card, new Rect(Math.Round(at.X), Math.Round(at.Y), card.Width, card.Height));
            image.Render(over);
        }
        image.Freeze();
        return image;
    }

    private static void Save(BitmapSource image, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        ThemeMotif.FinishComposes();
    }

    private static object? Field(object target, string name) =>
        target.GetType().GetField(name, Any)?.GetValue(target);

    private static void Invoke(object target, string name, params object[] args)
    {
        var method = target.GetType().GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == args.Length);
        method.Invoke(target, args);
    }
}
