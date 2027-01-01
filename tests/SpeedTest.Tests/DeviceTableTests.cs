using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan.Controls;
using KillerScan.Engine;

// A MAC address is always shown whole in the device table: the column is never narrower than
// a full address in the cell's own font. The device card opened from the table stays rounded.
internal static class DeviceTableTests
{
    internal static void Run()
    {
        using var workspace = new ScanWorkspace("192.0.2.0/24", false);
        // The main window's pane squares its tab side by overriding PanelCornerRadius for its
        // subtree (WorkspaceTabs.ApplyPaneCorners), so the table sits under the same override here.
        var pane = new Border { Child = workspace };
        pane.Resources["PanelCornerRadius"] = new CornerRadius(0, 3, 6, 6);
        var window = new Window
        {
            Content = pane, Width = 1200, Height = 780, Left = -20000, Top = -20000,
            ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None
        };
        window.Show();
        try
        {
            var device = new NetworkDevice
            {
                IpAddress = "192.0.2.10", MacAddress = "DC:A6:32:8E:4F:B7", Hostname = "raspberrypi",
                Vendor = "Raspberry Pi Trading Ltd", DeviceType = "Workstation", OpenPorts = [22, 80, 443, 5900]
            };
            workspace.LoadSnapshot("192.0.2.0/24", [device]);
            Pump();
            var grid = (DataGrid)workspace.FindName("ResultsGrid");
            var column = (DataGridTextColumn)workspace.FindName("ColMac");
            grid.ScrollIntoView(device);
            Pump();
            var text = column.GetCellContent(device) as TextBlock
                ?? throw new InvalidOperationException("The MAC cell is rendered.");
            var full = new FormattedText(text.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, Brushes.Black,
                VisualTreeHelper.GetDpi(text).PixelsPerDip);
            Require(text.ActualWidth + 0.5 >= full.WidthIncludingTrailingWhitespace,
                $"The MAC cell shows the whole address: {text.ActualWidth:0.0} of {full.WidthIncludingTrailingWhitespace:0.0} px.");

            // A saved narrower width from an older version is widened back to fit.
            column.Width = new DataGridLength(60);
            Pump();
            Require(column.ActualWidth + 0.5 >= column.MinWidth && column.MinWidth > 110,
                "The MAC column cannot be dragged or restored narrower than a full address.");
            Console.WriteLine("PASS: device table MAC addresses are never cut off.");

            // Nor is an IP address, in a window too narrow for every column. One without its last digit is another device's.
            var longest = new NetworkDevice { IpAddress = "192.168.150.123", MacAddress = "DC:A6:32:8E:4F:B8", Vendor = "Raspberry Pi Trading Ltd", DeviceType = "Workstation" };
            workspace.LoadSnapshot("192.168.150.0/24", [longest]);
            window.Width = 560;
            Pump();
            var ip = (DataGridColumn)workspace.FindName("ColIp");
            var address = Descendants(ip.GetCellContent(longest)).OfType<TextBlock>().Single(part => part.Text == longest.IpAddress);
            address.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double wanted = address.DesiredSize.Width;
            address.InvalidateMeasure();
            Pump();
            Require(address.ActualWidth + 0.5 >= wanted, $"The IP cell shows the whole address: {address.ActualWidth:0.0} of {wanted:0.0} px.");
            window.Width = 1200;
            workspace.LoadSnapshot("192.0.2.0/24", [device]);
            Pump();
            Console.WriteLine("PASS: device table IP addresses are never cut off.");

            DeviceCardCorners(workspace, grid, device);
            SelectedTypeText(workspace, grid);
            LightTypeText(workspace, grid);
        }
        finally { window.Close(); }
    }

    // In every theme and accent, the Type cell's text on a selected row reads at 4.5:1 against that row or is the
    // color of the row's other cells, so it never fades out beside them.
    private static void SelectedTypeText(ScanWorkspace workspace, DataGrid grid)
    {
        var router = new NetworkDevice { IpAddress = "192.0.2.1", DeviceType = "Router", OpenPorts = [80] };
        workspace.LoadSnapshot("192.0.2.0/24", [router]);
        Pump();
        grid.SelectedItem = router;
        var palette = Application.Current.Resources.MergedDictionaries[0];
        var unreadable = new List<string>();
        int checkedPairs = 0;
        try
        {
            foreach (KillerScan.Services.Theme theme in Enum.GetValues(typeof(KillerScan.Services.Theme)))
                foreach (KillerScan.Services.Accent accent in Enum.GetValues(typeof(KillerScan.Services.Accent)))
                {
                    KillerScan.Services.ThemeManager.LoadDict(theme, accent);
                    grid.UpdateLayout();
                    var row = (DataGridRow)grid.ItemContainerGenerator.ContainerFromItem(router);
                    Require(row.IsSelected, "The fixture row stays selected through a theme change.");
                    var text = Descendants(row).OfType<TextBlock>().Single(t => t.Text == "Router");
                    var ink = ((SolidColorBrush)text.Foreground).Color;
                    var surface = ((SolidColorBrush)text.FindResource("SurfaceBrush")).Color;
                    double ratio = Fills(row.Background).Min(fill => KillerScan.Services.ColorContrast.Contrast(ink, Over(fill, surface)));
                    var address = ((SolidColorBrush)Descendants(row).OfType<TextBlock>().Single(t => t.Text == "192.0.2.1").Foreground).Color;
                    checkedPairs++;
                    if (ratio < 4.5 && ink != address) unreadable.Add($"{theme} {accent} {ink} {ratio:0.00}:1");
                }
        }
        finally { Application.Current.Resources.MergedDictionaries[0] = palette; }
        Require(checkedPairs == 112 && unreadable.Count == 0,
            $"A selected row's Type text is readable: {unreadable.Count} of {checkedPairs} theme and accent pairs are not: {string.Join(", ", unreadable)}.");
        Console.WriteLine("PASS: a selected row's Type text reads in every theme and accent.");
    }

    // In Light, each type's word reads at 4.5:1 on a plain and on a striped row. The pane is #E0E0E0, and with its grain #DADADA
    // on average; a stripe is 10% black on that. The report's Light page has the same colors, and its 98SE page has that theme's.
    private static void LightTypeText(ScanWorkspace workspace, DataGrid grid)
    {
        string[] types = ["Router", "Router/DNS", "Windows", "Windows Server", "Printer", "Switch/AP", "Hypervisor", "NAS", "IoT", "Server", "Linux/SSH",
            "DNS Server", "Home Assistant", "Mobile", "Camera", "Apple Device", "Smart TV", "Apple TV", "Media Streamer"];
        var devices = types.Select((type, i) => new NetworkDevice { IpAddress = "192.0.2." + (i + 1), DeviceType = type, OpenPorts = [80] }).ToArray();
        workspace.LoadSnapshot("192.0.2.0/24", devices);
        Pump();
        grid.UnselectAll();
        var palette = Application.Current.Resources.MergedDictionaries[0];
        var paper = Color.FromRgb(0xDA, 0xDA, 0xDA);
        var stripe = Over(Color.FromArgb(26, 0, 0, 0), paper);
        var wrong = new List<string>();
        var report = typeof(KillerScan.App).Assembly.GetType("KillerScan.Services.ReportExport", true)!;
        try
        {
            foreach (var theme in new[] { KillerScan.Services.Theme.Light, KillerScan.Services.Theme.SE98 })
            {
                KillerScan.Services.ThemeManager.LoadDict(theme, KillerScan.Services.Accent.Green);
                var page = (Dictionary<string, string>)report.GetMethod("TypeMapFor", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [theme == KillerScan.Services.Theme.Light ? "light" : "se98"])!;
                foreach (var device in devices)
                {
                    grid.ScrollIntoView(device);
                    Pump();
                    var column = (DataGridColumn)workspace.FindName("ColType");
                    var cell = column.GetCellContent(device);
                    var ink = ((SolidColorBrush)(cell as TextBlock ?? Descendants(cell).OfType<TextBlock>().First()).Foreground).Color;
                    string slug = (string)report.GetMethod("TypeSlug", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [device.DeviceType])!;
                    if (slug.Length > 0 && (Color)ColorConverter.ConvertFromString(page[slug]) != ink) wrong.Add($"{theme} {device.DeviceType} is {ink} in the table and {page[slug]} in the report");
                    double low = Math.Min(KillerScan.Services.ColorContrast.Contrast(ink, paper), KillerScan.Services.ColorContrast.Contrast(ink, stripe));
                    if (theme == KillerScan.Services.Theme.Light && low < 4.5) wrong.Add($"{device.DeviceType} {ink} {low:0.00}:1");
                }
            }
        }
        finally { Application.Current.Resources.MergedDictionaries[0] = palette; }
        Require(wrong.Count == 0, "Light's device types can be read on every row: " + string.Join(", ", wrong) + ".");
        Console.WriteLine("PASS: each device type reads at 4.5:1 on Light's plain and striped rows, in the table and in the report.");
    }

    private static IEnumerable<Color> Fills(Brush brush) =>
        brush is GradientBrush gradient ? gradient.GradientStops.Select(stop => stop.Color) : [((SolidColorBrush)brush).Color];

    private static Color Over(Color top, Color under)
    {
        byte Blend(byte a, byte b) => (byte)Math.Round((a * top.A + b * (255 - top.A)) / 255.0);
        return Color.FromRgb(Blend(top.R, under.R), Blend(top.G, under.G), Blend(top.B, under.B));
    }

    // The card reads resources through the grid it opens from, but it floats free of the pane,
    // so its face keeps the theme's radius on all four corners.
    private static void DeviceCardCorners(ScanWorkspace workspace, DataGrid grid, NetworkDevice device)
    {
        grid.SelectedItem = device; grid.CurrentItem = device;
        workspace.PrepareDeviceContextMenu();
        var menu = grid.ContextMenu;
        menu.PlacementTarget = grid;
        menu.StaysOpen = true;   // the test window is never activated, which would close the card at once
        menu.IsOpen = true;
        Pump();
        try
        {
            Require(menu.IsOpen && VisualTreeHelper.GetChildrenCount(menu) > 0, "The device card opens.");
            var face = Descendants(menu).OfType<Border>().FirstOrDefault(b => b.BorderThickness.Left > 0 && ReferenceEquals(PaneEdge.GetLine(b), menu.BorderBrush))
                ?? throw new InvalidOperationException("The device card's face is in its template.");
            var theme = (CornerRadius)Application.Current.FindResource("PanelCornerRadius");
            Require(face.CornerRadius == new CornerRadius(theme.TopLeft),
                $"The device card is rounded on all four corners: {face.CornerRadius} against the theme's {theme}.");
        }
        finally { menu.IsOpen = false; menu.StaysOpen = false; }
        Console.WriteLine("PASS: the device card keeps its rounded corners inside the squared pane.");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var below in Descendants(child)) yield return below;
        }
    }

    private static void Pump()
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
