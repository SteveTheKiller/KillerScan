using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;

/// <summary>
/// A right-click on the device table's header row opens the column card, not the device card, and leaves
/// the selection alone. Hide column, Reset width, Reset columns and the Columns list do what they say and
/// the layout survives a restart. The right-click goes in as the raw mouse report WPF's Win32 provider builds,
/// so the card opens down the path a person's mouse takes; tiles are clicked through UI Automation.
/// </summary>
internal static class ColumnCardTests
{
    private static readonly List<string> Failures = [];
    private static ContextMenu? _opened;

    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hwnd, ref POINT point);
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

    // RawMouseActions (PresentationCore, internal).
    private const int Activate = 0x2, AbsoluteMove = 0x10, Button2Press = 0x100, Button2Release = 0x200;

    internal static void Run()
    {
        ThemeManager.Apply(Theme.Dark);
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler((s, _) => _opened = (ContextMenu)s));
        App.SetSetting("GridColumns", "");
        var workspace = new ScanWorkspace("192.0.2.0/24", false);
        var window = new Window
        {
            Content = workspace, Width = 1200, Height = 780, Left = -20000, Top = -20000,
            ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None
        };
        window.Show();
        try
        {
            var device = new NetworkDevice
            {
                IpAddress = "192.0.2.10", MacAddress = "DC:A6:32:8E:4F:B7", Hostname = "raspberrypi",
                Vendor = "Raspberry Pi Trading Ltd", DeviceType = "Workstation", OpenPorts = [22, 80]
            };
            workspace.LoadSnapshot("192.0.2.0/24", [device]);
            Pump(500);
            var grid = (DataGrid)workspace.FindName("ResultsGrid");
            DataGridColumn Col(string name) => (DataGridColumn)workspace.FindName(name);
            grid.SelectedItem = device;
            string? shots = Environment.GetEnvironmentVariable("KS_COLUMN_SHOTS");
            if (shots is { Length: > 0 }) System.IO.Directory.CreateDirectory(shots);

            // A right-click on Hostname's header: the column card for Hostname, and the device stays selected.
            var card = RightClickHeader(window, grid, Col("ColHost"));
            if (card == null) Failures.Add("A real right-click on the Hostname header opened no card.");
            else
            {
                if (card.Name == "DeviceCard") Failures.Add("A right-click on the header opened the device card.");
                string title = HeaderText(card);
                if (title != LocaleManager.Loc("Str_Col_Host")) Failures.Add($"The column card is headed \"{title}\", not the column's name.");
                Expect(card, "HideColumn", true); Expect(card, "ResetWidth", false); Expect(card, "ResetColumns", false); Expect(card, "ColumnList", true);
                if (shots is { Length: > 0 }) Shoot(card, System.IO.Path.Combine(shots, "column-card-dark.png"));
                Click(CardMenuTestHelpers.Tile(card, "HideColumn")!);
                Pump(300);
            }
            if (grid.SelectedItem != device) Failures.Add("A right-click on the header changed the device selection.");
            if (Col("ColHost").Visibility != Visibility.Collapsed) Failures.Add("Hide column left Hostname on show.");
            if (App.GetSetting("GridColumns")?.Contains("ColHost:") != true || !App.GetSetting("GridColumns")!.Split('|').Any(p => p.StartsWith("ColHost:") && p.EndsWith(":h")))
                Failures.Add($"The hidden column is not saved: GridColumns = {App.GetSetting("GridColumns")}.");

            // The Columns list shows Hostname unchecked; a click on it brings the column back.
            card = RightClickHeader(window, grid, Col("ColIp"));
            if (card != null)
            {
                Expect(card, "ResetColumns", true); Expect(card, "ResetWidth", false);
                if (shots is { Length: > 0 }) Shoot(card, System.IO.Path.Combine(shots, "column-card-changed-dark.png"));
                var list = CardMenuTestHelpers.Tile(card, "ColumnList")!;
                Click(list);
                Pump(400);
                var rows = ScanCards.GetFlyoutRows(list)?.OfType<MenuItem>().ToList() ?? [];
                var host = rows.FirstOrDefault(r => (string?)r.Header == LocaleManager.Loc("Str_Col_Host"));
                if (rows.Count != 6) Failures.Add($"The Columns list has {rows.Count} rows, not 6.");
                if (host == null || host.IsChecked) Failures.Add("The Columns list does not show Hostname as hidden.");
                else
                {
                    if (shots is { Length: > 0 }) Shoot(Root(host), System.IO.Path.Combine(shots, "column-list-dark.png"));
                    Click(host);
                    Pump(300);
                }
                if (Col("ColHost").Visibility != Visibility.Visible) Failures.Add("A click on Hostname in the Columns list did not show it again.");
                Close();
            }

            // A dragged width lights Reset width on that column, and Reset width puts the star width back.
            Col("ColVendor").Width = new DataGridLength(300);
            Pump(200);
            card = RightClickHeader(window, grid, Col("ColVendor"));
            if (card != null)
            {
                Expect(card, "ResetWidth", true);
                Click(CardMenuTestHelpers.Tile(card, "ResetWidth")!);
                Pump(300);
                if (!Col("ColVendor").Width.IsStar) Failures.Add($"Reset width left Vendor at {Col("ColVendor").Width}.");
            }

            // A moved and a hidden column both come back with Reset columns.
            Col("ColMac").DisplayIndex = 0;
            Col("ColType").Visibility = Visibility.Collapsed;
            Pump(200);
            card = RightClickHeader(window, grid, Col("ColPorts"));
            if (card != null)
            {
                Click(CardMenuTestHelpers.Tile(card, "ResetColumns")!);
                Pump(300);
                string order = string.Join(",", grid.Columns.OrderBy(c => c.DisplayIndex).Select(c => c.Header));
                string expected = string.Join(",", grid.Columns.Select(c => c.Header));
                if (order != expected) Failures.Add($"Reset columns left the order {order}, not {expected}.");
                // "Logged in" shows only once somebody asked, so Reset columns leaves it alone.
                if (grid.Columns.Any(c => c.SortMemberPath != "ColUser" && c.Visibility != Visibility.Visible)) Failures.Add("Reset columns left a column hidden.");
            }

            // A hidden column stays hidden in the next window.
            Col("ColType").Visibility = Visibility.Collapsed;
            typeof(ScanWorkspace).GetMethod("SaveColumnLayout", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(workspace, null);
            using (var next = new ScanWorkspace("192.0.2.0/24", false))
                if (((DataGridColumn)next.FindName("ColType")).Visibility != Visibility.Collapsed) Failures.Add("A hidden column came back after a restart.");
        }
        finally
        {
            Close();
            window.Close();
            workspace.Dispose();
            App.SetSetting("GridColumns", "");
        }
        if (Failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: the header row opens the column card, and Hide column, Reset width, Reset columns and the Columns list work and are saved.");
    }

    private static void Close()
    {
        if (_opened is { IsOpen: true } open) open.IsOpen = false;
        Pump(200);
    }

    private static ContextMenu? RightClickHeader(Window window, DataGrid grid, DataGridColumn column)
    {
        Close();
        _opened = null;
        var header = Descendants(grid).OfType<DataGridColumnHeader>().FirstOrDefault(h => ReferenceEquals(h.Column, column));
        if (header == null) { Failures.Add($"No header is drawn for {column.Header}."); return null; }
        var source = (HwndSource)PresentationSource.FromVisual(window)!;
        var (x, y) = ClientPoint(source, header);
        Report(source, Activate | AbsoluteMove, x, y);
        Pump(100);
        Report(source, AbsoluteMove | Button2Press, x, y);
        Pump(80);
        Report(source, AbsoluteMove | Button2Release, x, y);
        Pump(400);
        return _opened is { IsOpen: true } ? _opened : null;
    }

    /// <summary>
    /// Clicks a tile or a list row the way UI Automation does. A raw left click cannot press a Button here:
    /// ButtonBase reads the button's state from Windows itself, and on the hidden desktop it is always up.
    /// The pointer still moves onto the target first, so a tile that is not hit-testable fails.
    /// </summary>
    private static void Click(FrameworkElement target)
    {
        var source = (HwndSource)PresentationSource.FromVisual(target)!;
        var (x, y) = ClientPoint(source, target);
        Report(source, Activate | AbsoluteMove, x, y);
        Pump(100);
        if (!target.IsMouseOver)
            Failures.Add($"The pointer never reached {target.GetType().Name} {target.Uid}: WPF has it over {Mouse.DirectlyOver?.GetType().Name ?? "nothing"}.");
        var peer = UIElementAutomationPeer.CreatePeerForElement(target);
        if (peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke) invoke.Invoke();
        else Failures.Add($"{target.GetType().Name} {target.Uid} cannot be clicked.");
    }

    private static (int, int) ClientPoint(HwndSource source, FrameworkElement target)
    {
        var screen = target.PointToScreen(new Point(target.ActualWidth / 2, target.ActualHeight / 2));
        var point = new POINT { X = (int)Math.Round(screen.X), Y = (int)Math.Round(screen.Y) };
        ScreenToClient(source.Handle, ref point);
        return (point.X, point.Y);
    }

    // A tile that would do nothing is left off the card, never shown dimmed.
    private static void Expect(ContextMenu card, string id, bool shown)
    {
        var tile = CardMenuTestHelpers.Tile(card, id);
        if (shown && tile == null) Failures.Add($"The column card has no {id} tile.");
        else if (!shown && tile != null) Failures.Add($"The column card shows {id}, which has nothing to do.");
        else if (tile is { IsEnabled: false }) Failures.Add($"{id} is dimmed; a tile on the column card is either there and lit or not there.");
    }

    // The header's title is the card's first text longer than one character; the icon is a single glyph.
    private static string HeaderText(ContextMenu card) =>
        Descendants(card).OfType<TextBlock>().Select(t => t.Text).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t) && t.Length > 1) ?? "";

    private static FrameworkElement Root(DependencyObject element)
    {
        DependencyObject node = element;
        while (VisualTreeHelper.GetParent(node) is { } parent) node = parent;
        return (FrameworkElement)node;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var d in Descendants(child)) yield return d;
        }
    }

    /// <summary>Hands WPF the raw mouse report its Win32 mouse provider builds from a real mouse message.</summary>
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

    /// <summary>Saves a popup's content over the theme's window color, so the card's halo reads as it does on screen.</summary>
    private static void Shoot(FrameworkElement part, string path)
    {
        var dpi = VisualTreeHelper.GetDpi(part);
        int w = (int)Math.Ceiling(part.ActualWidth * dpi.DpiScaleX), h = (int)Math.Ceiling(part.ActualHeight * dpi.DpiScaleY);
        var shot = new RenderTargetBitmap(w, h, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        shot.Render(part);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Application.Current.TryFindResource("BackgroundBrush") as Brush ?? Brushes.Black, null, new Rect(0, 0, part.ActualWidth, part.ActualHeight));
            dc.DrawImage(shot, new Rect(0, 0, part.ActualWidth, part.ActualHeight));
        }
        var flat = new RenderTargetBitmap(w, h, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        flat.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(flat));
        using var file = System.IO.File.Create(path);
        encoder.Save(file);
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
