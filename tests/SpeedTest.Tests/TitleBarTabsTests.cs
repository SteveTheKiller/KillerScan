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
using KillerScan.Shell;
using KillerScan.Services;

/// <summary>
/// The window card's "Tabs in title bar" (Shell/TitleBarTabs.cs): on a wide window with the tabs on top they sit in
/// the title bar, narrow, right of a stretch of empty bar to drag by and left of the window buttons, with their feet
/// tucked into the pane's top edge, and on 98SE in the scan bar's row under the caption. A narrow window, tabs at the
/// bottom or the tile turned off puts them back in their own row. Runs the real main window off screen.
/// </summary>
internal static class TitleBarTabsTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly List<string> Failures = [];

    internal static void Run()
    {
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        if (shots is { Length: > 0 }) Directory.CreateDirectory(shots); else shots = null;
        App.SetSetting("TabsAtBottom", "0");
        // No setting at all: the tabs go to the title bar by default (Steve 2026-11-29).
        App.RemoveSetting("TabsInTitleBar");
        ThemeManager.Apply(Theme.Dark);
        var window = new MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000,
            Width = 1700, Height = 800, ShowActivated = false, ShowInTaskbar = false
        };
        window.Show();
        Pump(900);
        var band = (FrameworkElement)Field(window, "_viewTabBand")!;
        var strip = (Panel)Field(window, "_viewTabStrip")!;
        var title = (Panel)window.FindName("TitleBarGrid");
        var host = (Panel)window.FindName("WorkspaceHost");
        var pane = (FrameworkElement)window.FindName("DevicesPane");
        var left = (FrameworkElement)window.FindName("TitleLeftStack");
        var buttons = (FrameworkElement)window.FindName("CaptionButtons");
        var tools = (FrameworkElement)window.FindName("TitleTools");

        void InTitle(string when)
        {
            Pump(500);
            if (!ReferenceEquals(band.Parent, title))
            {
                var host2 = (FrameworkElement)window.FindName("TitleToolbarHost");
                Rect lb = Bounds(left, window), bb = Bounds(buttons, window);
                Failures.Add($"{when}: the tabs are not in the title bar (bar {title.ActualWidth:0}, title {lb.Left:0}-{lb.Right:0} visible {left.IsVisible}, " +
                    $"view bar {host2.ActualWidth:0} in {(host2.Parent as FrameworkElement)?.Name} visible {host2.IsVisible}, widest {Field(window, "_titleBarWidest"):0}, " +
                    $"buttons {bb.Left:0}-{bb.Right:0} visible {buttons.IsVisible}, tools {tools.ActualWidth:0} in {(tools.Parent as FrameworkElement)?.Name} visible {tools.IsVisible}, " +
                    $"tools widest {Field(window, "_titleToolsWidest"):0}, setting {Field(window, "_tabsInTitleSetting")}, bottom {Field(window, "_tabsAtBottom")}, theme {ThemeManager.Current}).");
                return;
            }
            Rect s = Bounds(strip, window), p = Bounds(pane, window), l = Bounds(left, window), b = Bounds(buttons, window);
            double toolsWidth = tools.IsVisible ? tools.ActualWidth + tools.Margin.Right : 0;
            var viewBar = (FrameworkElement)window.FindName("TitleToolbarHost");
            double titleEnd = viewBar.IsVisible && viewBar.ActualWidth > 0 ? Bounds(viewBar, window).Right
                : left is Panel stack ? stack.Children.OfType<FrameworkElement>().Where(c => c.IsVisible && c.ActualWidth > 0).Max(c => Bounds(c, window).Right) : l.Right;
            double grab = s.Left - titleEnd;
            Console.WriteLine($"{when}: strip {s.Left:0.#}-{s.Right:0.#}, {grab:0.#} free after the title, window buttons at {b.Left + toolsWidth:0.#}.");
            foreach (FrameworkElement tab in strip.Children)
            {
                // The width in the band's own units, which carry the app size. The height in the window's pixels: the bar
                // grows with the app size to whole pixels, and the tab stays 2px shorter than it.
                double w = tab.ActualWidth, h = Bounds(tab, window).Height, want = Bounds(title, window).Height - 2;
                if (w > TitleTabMax + 0.5 || w < TitleTabMin - 0.5)
                    Failures.Add($"{when}: {tab.Tag} is {w:0.#} wide, outside {TitleTabMin} to {TitleTabMax}.");
                // The title bar's tabs keep their icon and stand tall in the bar, as Steve asked (2026-11-29).
                if (!Glyph(tab).IsVisible) Failures.Add($"{when}: {tab.Tag} has no icon in the title bar.");
                // Layout rounds in the band's own units, so a fractional app size can land half a pixel off.
                if (Math.Abs(h - want) > 0.6) Failures.Add($"{when}: {tab.Tag} is {h:0.#} tall in the title bar, want {want:0.#}.");
            }
            if (grab < 119.5) Failures.Add($"{when}: only {grab:0.#} of empty title bar is left to drag by, want 120.");
            if (s.Right > b.Left + 0.5) Failures.Add($"{when}: the strip runs under the window buttons ({s.Right:0.#} past {b.Left:0.#}).");
            double tuck = s.Bottom - p.Top;
            if (tuck < 0.5 || tuck > 3) Failures.Add($"{when}: the tabs' feet sit {tuck:0.##} into the pane's top edge, want the 1px tuck.");
            if (s.Top < Bounds(title, window).Top + 2) Failures.Add($"{when}: the tabs reach the top of the title bar.");
            foreach (FrameworkElement tab in strip.Children)
            {
                double tabTop = Bounds(tab, window).Top;
                if (tabTop < Bounds(title, window).Top + 2) Failures.Add($"{when}: {tab.Tag} reaches the top of the title bar.");
            }
        }

        void InRow(string when, int row)
        {
            Pump(500);
            if (!ReferenceEquals(band.Parent, host)) Failures.Add($"{when}: the tabs stayed in the title bar.");
            else if (Grid.GetRow(band) != row) Failures.Add($"{when}: the tabs sit in row {Grid.GetRow(band)}, want {row}.");
            else Console.WriteLine($"{when}: the tabs sit in their own row.");
        }

        InTitle("1700 wide");
        LabelSteady(window, strip, "1700 wide", 27);
        double settled = Bounds(strip, window).Left;
        Save(window, shots, "title-tabs-dark-1700");
        foreach (var view in new[] { "topology", "devices" })
        {
            Invoke(window, "ShowScanView", view);
            InTitle("1700 wide, " + view);
        }
        TopShade(window, shots, "1700 wide");
        ScanBarCentered(window, shots, "1700 wide");
        BarFits(window, "1700 wide", 1);
        Invoke(window, "NewTerminalView");
        InTitle("1700 wide, terminal");
        // The terminal has no bar of its own, so the scan bar stays, and a scan started there brings Devices forward.
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var surface = (FrameworkElement)window.GetType().GetField("_toolbarSurface", flags)!.GetValue(window)!;
        var bars = (System.Collections.Generic.Dictionary<string, FrameworkElement>)window.GetType().GetField("_viewToolbars", flags)!.GetValue(window)!;
        if (surface.Visibility != Visibility.Visible || bars["scan"].Visibility != Visibility.Visible)
            Failures.Add("the scan bar disappears in the terminal view.");
        double moved = Bounds(strip, window).Left - settled;
        if (Math.Abs(moved) > 0.5) Failures.Add($"switching views moved the tabs {moved:0.#} along the title bar.");
        Save(window, shots, "title-tabs-dark-terminal");
        Invoke(window, "ShowScanView", "devices");

        // Clicking the tab that is already active leaves you there, Services as much as any other.
        var viewTabs = (System.Collections.IDictionary)window.GetType().GetField("_viewTabs", Any)!.GetValue(window)!;
        var servicesTab = viewTabs["services"]!;
        var activate = (Action)servicesTab.GetType().GetField("_activate", Any)!.GetValue(servicesTab)!;
        var scanView = window.GetType().GetField("_scanWorkspace", Any)!.GetValue(window)!;
        string View() => (string)scanView.GetType().GetProperty("View", Any)!.GetValue(scanView)!;
        activate();
        activate();
        if (View() != "services") Failures.Add($"clicking the active Services tab moved to {View()}.");
        Invoke(window, "ShowScanView", "devices");

        // Only a run that starts brings Devices forward from the terminal: Stop and a Scan press that does
        // nothing during a rescan leave the view alone, and Deep Scan from the arrow card counts as a start.
        var scanType = scanView.GetType();
        var session = scanType.GetField("_active", Any)!.GetValue(scanView)!;
        var rescan = scanType.GetField("_rescanCts", Any)!;
        var scanButton = (System.Windows.Controls.Button)scanType.GetMethod("FindName")!.Invoke(scanView, ["ScanBtn"])!;
        string Shown() => (string)window.GetType().GetField("_workspaceView", Any)!.GetValue(window)!;
        void PressScan() => scanButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Invoke(window, "NewTerminalView");
        rescan.SetValue(scanView, new System.Threading.CancellationTokenSource());
        PressScan();
        rescan.SetValue(scanView, null);
        if (Shown() != "terminal") Failures.Add($"a Scan press that did nothing during a rescan moved the terminal to {Shown()}.");
        session.GetType().GetProperty("Cts")!.SetValue(session, new System.Threading.CancellationTokenSource());
        PressScan();
        session.GetType().GetProperty("Cts")!.SetValue(session, null);
        if (Shown() != "terminal") Failures.Add($"Stop moved the terminal to {Shown()}.");
        var devices = (System.Collections.IList)session.GetType().GetProperty("Devices")!.GetValue(session)!;
        var parked = new KillerScan.Engine.NetworkDevice { IpAddress = "192.0.2.50" };
        devices.Add(parked);
        // The card's Deep Scan tile runs this handler. Its run resumes on the window's thread, as in the app.
        var context = System.Threading.SynchronizationContext.Current;
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(window.Dispatcher));
        Invoke(scanView, "DeepScanAll_Click", scanView, new RoutedEventArgs());
        System.Threading.SynchronizationContext.SetSynchronizationContext(context);
        (rescan.GetValue(scanView) as System.Threading.CancellationTokenSource)?.Cancel();
        if (Shown() != "scan") Failures.Add($"Deep Scan from the arrow card left the view on {Shown()} instead of Devices.");
        for (int wait = 0; wait < 50 && rescan.GetValue(scanView) != null; wait++) Pump(100);
        devices.Remove(parked);
        Invoke(window, "ShowScanView", "devices");

        // The scan bar rides on the terminal view too, so its keys work there while focus is off the shell.
        var modifierOverride = scanType.GetProperty("KeyboardModifiersOverride", Any)!;
        var windowKeys = window.GetType().GetMethod("Window_PreviewKeyDown", Any)!;
        void Press(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers = System.Windows.Input.ModifierKeys.None)
        {
            var args = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent };
            modifierOverride.SetValue(null, modifiers);
            try { windowKeys.Invoke(window, [window, args]); }
            finally { modifierOverride.SetValue(null, null); }
        }
        var targets = (TextBox)scanType.GetMethod("FindName")!.Invoke(scanView, ["SubnetInput"])!;
        Invoke(window, "NewTerminalView");
        System.Windows.Input.Keyboard.ClearFocus();
        targets.Text = "192.0.2.0/24"; targets.Select(0, 0);
        Press(System.Windows.Input.Key.F, System.Windows.Input.ModifierKeys.Control);
        if (targets.SelectionLength != targets.Text.Length)
            Failures.Add("Ctrl+F in the terminal view did not go to the scan bar's address box.");
        var running = new System.Threading.CancellationTokenSource();
        session.GetType().GetProperty("Cts")!.SetValue(session, running);
        Press(System.Windows.Input.Key.Escape);
        session.GetType().GetProperty("Cts")!.SetValue(session, null);
        if (!running.IsCancellationRequested) Failures.Add("Esc in the terminal view did not stop the running scan.");
        if (Shown() != "terminal") Failures.Add($"Esc moved the terminal view to {Shown()}.");
        System.Windows.Input.Keyboard.ClearFocus();
        targets.Text = "";
        Press(System.Windows.Input.Key.F5);
        if (Shown() != "scan") Failures.Add($"F5 in the terminal view did not start a scan; the view stayed on {Shown()}.");
        Invoke(window, "ShowScanView", "devices");

        CheckTile(window, enabled: true, on: true, "tabs on top");

        // A wider view bar measured at a larger app size or in a longer language must not keep the tabs out of the
        // title bar once the app is back at a size where they fit.
        window.GetType().GetField("_titleBarWidest", Any)!.SetValue(window, 1500.0);
        Invoke(window, "UpdateTitleTabs", false);
        Pump(300);
        if (ReferenceEquals(band.Parent, title)) Failures.Add("the planted 1500px view bar did not push the tabs out (test setup).");
        Invoke(window, "ApplyAppScale", 1.0, false);
        InTitle("back to 100% after a wider bar");
        window.GetType().GetField("_titleBarWidest", Any)!.SetValue(window, 1500.0);
        Invoke(window, "UpdateTitleTabs", false);
        LocaleManager.Apply(LocaleManager.Current);
        InTitle("after a language change following a wider bar");
        // A language change from any source restates the device grid's column headers, which sit outside
        // the visual tree, so the shell's single locale handler has to carry the whole workspace refresh.
        var devicesGrid = window.GetType().GetField("_scanWorkspace", Any)!.GetValue(window)!;
        var ipColumn = (System.Windows.Controls.DataGridColumn)devicesGrid.GetType().GetField("ColIp", Any)!.GetValue(devicesGrid)!;
        ipColumn.Header = "stale";
        LocaleManager.Apply(LocaleManager.Current);
        if (Equals(ipColumn.Header, "stale")) Failures.Add("a language change left the device grid's column headers in the old language.");
        // The scan bar widening on its own (a longer label or Location name) re-runs the fit without a window resize.
        var scanBar = (FrameworkElement)window.FindName("TitleToolbarHost");
        scanBar.MinWidth = 1300;
        Pump(500);
        if (ReferenceEquals(band.Parent, title)) Failures.Add("a scan bar grown to 1300px left the tabs in the title bar over it.");
        scanBar.MinWidth = 0;
        Invoke(window, "ApplyAppScale", 1.0, false);
        InTitle("scan bar back to its own width");

        // At a larger app size the band scales as a whole, and the titles still hold still on whole device rows.
        window.Width = 2400;
        foreach (double scale in new[] { 1.25, 1.1 })
        {
            Invoke(window, "ApplyAppScale", scale, false);
            string at = $"{scale * 100:0}% app size";
            InTitle(at);
            LabelSteady(window, strip, at, Math.Round(29 * scale) - 2);
            TopShade(window, shots, at);
            ScanBarCentered(window, shots, at);
            BarFits(window, at, scale);
            Save(window, shots, $"title-tabs-dark-{scale * 100:0}");
        }
        // The rest of the app size's range, from its smallest to its largest, in the steps a wheel can land on.
        foreach (double scale in new[] { 0.7, 0.86, 1.24, 1.5, 2.0, 2.5 })
        {
            Invoke(window, "ApplyAppScale", scale, false);
            BarFits(window, $"{scale * 100:0}% app size", scale);
        }
        Invoke(window, "ApplyAppScale", 1.0, false);
        window.Width = 1700;
        InTitle("back to 100% app size");

        window.Width = 1000;
        InRow("1000 wide", 2);
        // The tab row keeps its 29px.
        LabelSteady(window, strip, "1000 wide", 29);
        Save(window, shots, "title-tabs-dark-1000");
        window.Width = 1700;
        InTitle("back to 1700 wide");

        Invoke(window, "SetTabPlacement", true);
        InRow("tabs at the bottom", 4);
        CheckTile(window, enabled: false, on: true, "tabs at the bottom");
        Invoke(window, "SetTabPlacement", false);
        InTitle("tabs back on top");

        Invoke(window, "SetTabsInTitleBar", false);
        InRow("tile off", 2);
        CheckTile(window, enabled: true, on: false, "tile off");
        Invoke(window, "SetTabsInTitleBar", true);
        InTitle("tile on again");

        ThemeManager.Apply(Theme.Light);
        InTitle("Light");
        Save(window, shots, "title-tabs-light-1700");
        ScanBarCentered(window, shots, "Light");
        ThemeManager.Apply(Theme.TrashPolka);
        InTitle("Trash Polka");
        LabelSteady(window, strip, "Trash Polka", 27);
        Save(window, shots, "title-tabs-trashpolka-1700");
        ScanBarCentered(window, shots, "Trash Polka");
        // The theme menu sizes the caption after the palette (Theme.cs ThemeRadio_Checked), so the switches to and from
        // 98SE do the same here.
        ThemeManager.Apply(Theme.SE98);
        Invoke(window, "ApplyFlatChrome");
        // 98SE's navy caption has no tabs in it, so they ride in the scan bar's row under it (Steve 2026-11-29).
        var scaleHost = (FrameworkElement)window.FindName("ScaleHost");
        void InScanRow(string when)
        {
            Pump(500);
            if (!ReferenceEquals(band.Parent, scaleHost) || Grid.GetRow(band) != 0)
            {
                Failures.Add($"{when}: the tabs are not in the scan bar's row (in {(band.Parent as FrameworkElement)?.Name} row {Grid.GetRow(band)}).");
                return;
            }
            var viewBar = (FrameworkElement)window.FindName("TitleToolbarHost");
            var toolbar = (FrameworkElement)Field(window, "_workspaceToolbar")!;
            Rect s = Bounds(strip, window), p = Bounds(pane, window), bar = Bounds(toolbar, window), t = Bounds(tools, window), cap = Bounds(title, window);
            Console.WriteLine($"{when}: strip {s.Left:0.#}-{s.Right:0.#}, scan bar ends {bar.Right:0.#}, filter at {t.Left:0.#}, feet {s.Bottom - p.Top:0.##} into the page.");
            if (!ReferenceEquals(viewBar.Parent, scaleHost)) Failures.Add($"{when}: the scan bar is not in its own row under the caption.");
            // The selected Win98 tab stands RetroTabs.Overhang wider each side of its slot, scaled with the band.
            double overhang = KillerScan.Shell.RetroTabs.Overhang * (band.LayoutTransform is ScaleTransform st ? st.ScaleX : 1);
            if (s.Left - overhang < bar.Right + TitleTabGap - 0.5) Failures.Add($"{when}: the strip starts at {s.Left:0.#}, over the scan bar ending at {bar.Right:0.#}.");
            if (tools.IsVisible && s.Right + overhang > t.Left - TitleTabGap + 0.5) Failures.Add($"{when}: the strip ends at {s.Right:0.#}, over the filter at {t.Left:0.#}.");
            // The selected tab is the tallest and stands 2px clear of the caption, as a title-bar tab does of the bar's top.
            double clear = strip.Children.OfType<FrameworkElement>().Min(tab => Bounds(tab, window).Top) - cap.Bottom;
            if (clear < 1.5) Failures.Add($"{when}: the tallest tab stands {clear:0.##} under the caption, want 2.");
            double feet = s.Bottom - p.Top;
            if (Math.Abs(feet - 2) > 0.6) Failures.Add($"{when}: the tabs' feet sit {feet:0.##} into the page, want 98SE's 2px tuck.");
            // Each tab's slot; the selected one draws past its slot by the overhang.
            double slot = strip.ActualWidth / strip.Children.Count;
            if (slot > TitleTabMax + 0.5 || slot < TitleTabMin - 0.5) Failures.Add($"{when}: each tab is {slot:0.#} wide, outside {TitleTabMin} to {TitleTabMax}.");
        }
        InScanRow("98SE");
        ScanBarCentered(window, shots, "98SE");
        BarFits98(window, "98SE");
        CheckTile(window, enabled: true, on: true, "98SE");
        Save(window, shots, "title-tabs-98se-1700");
        foreach (var view in new[] { "topology", "devices" })
        {
            Invoke(window, "ShowScanView", view);
            InScanRow("98SE, " + view);
        }
        foreach (double scale in new[] { 1.25, 1.1 })
        {
            Invoke(window, "ApplyAppScale", scale, false);
            Pump(500);
            double classic = Bounds(title, window).Height;
            if (Math.Abs(classic - 18) > 0.01) Failures.Add($"98SE at {scale * 100:0}%: the caption is {classic:0.##} tall, want its fixed 18.");
            else Console.WriteLine($"98SE at {scale * 100:0}%: the caption stays 18 tall.");
            InScanRow($"98SE at {scale * 100:0}%");
            ScanBarCentered(window, shots, $"98SE at {scale * 100:0}%");
            BarFits98(window, $"98SE at {scale * 100:0}%");
            Save(window, shots, $"title-tabs-98se-{scale * 100:0}");
        }
        Invoke(window, "ApplyAppScale", 1.0, false);
        window.Width = 1000;
        InRow("98SE 1000 wide", 2);
        Save(window, shots, "title-tabs-98se-1000");
        foreach (double scale in new[] { 1.25, 1.1 })
        {
            Invoke(window, "ApplyAppScale", scale, false);
            Pump(500);
            Save(window, shots, $"title-tabs-98se-1000-{scale * 100:0}");
        }
        Invoke(window, "ApplyAppScale", 1.0, false);
        window.Width = 1700;
        InScanRow("98SE back to 1700 wide");
        Invoke(window, "SetTabsInTitleBar", false);
        InRow("98SE tile off", 2);
        Invoke(window, "SetTabsInTitleBar", true);
        InScanRow("98SE tile on again");
        ThemeManager.Apply(Theme.Dark);
        Invoke(window, "ApplyFlatChrome");
        InTitle("back to Dark");

        window.Close();
        App.SetSetting("TabsInTitleBar", "0");
        if (Failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: tabs in the title bar at 1700px on Dark and Light, steady across views, back in their own row at 1000px, at the bottom and with the tile off, and in 98SE's scan bar row.");
    }

    private static void CheckTile(MainWindow window, bool enabled, bool on, string when)
    {
        Func<string, string, string> text = (_, fallback) => fallback;
        var tiles = (List<List<KillerFamily.Controls.CardTile>>)typeof(MainWindow).GetMethod("SystemMenuTiles", Any)!
            .Invoke(null, new object[] { false, text, new Action<int>(_ => { }) })!;
        typeof(MainWindow).GetMethod("AddSystemMenuTiles", Any)!.Invoke(window, new object[] { tiles });
        var tile = tiles.SelectMany(g => g).FirstOrDefault(t => t.Id == "TabsInTitle");
        var packed = (System.Collections.ICollection)typeof(MainWindow).GetMethod("PackSystemMenuTiles", Any)!.Invoke(null, new object[] { tiles })!;
        if (tile == null) { Failures.Add($"{when}: the window card has no Tabs in title bar tile."); return; }
        if (tile.Enabled != enabled) Failures.Add($"{when}: the tile is {(tile.Enabled ? "enabled" : "dimmed")}, want {(enabled ? "enabled" : "dimmed")}.");
        if (tile.Checked != on) Failures.Add($"{when}: the tile shows {(tile.Checked == true ? "on" : "off")}, want {(on ? "on" : "off")}.");
        if (packed.Count != 6) Failures.Add($"{when}: the window card packs {packed.Count} tiles, want two rows of three.");
        if (tiles[1].IndexOf(tile) != 2) Failures.Add($"{when}: the tile is not in the Move and Size row's free spot.");
        Console.WriteLine($"{when}: tile '{tile.Caption}' {(tile.Enabled ? "enabled" : "dimmed")}, {(tile.Checked == true ? "on" : "off")}, card of {packed.Count}.");
    }

    /// <summary>
    /// The topology scrolled down with the tabs on top: the page's top scroll shade along the pane's top edge, read off
    /// the render a few rows into the pane. It clears out of the active tab's column with a soft ease each side instead
    /// of stopping at a hard edge there (WorkspaceTabs.UpdateTabScrollShadow).
    /// </summary>
    private static void TopShade(MainWindow window, string? shots, string when)
    {
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        if (scan.GetType().GetField("_active", Any)?.GetValue(scan) is { } active
            && active.GetType().GetProperty("Devices")?.GetValue(active) is System.Collections.ICollection { Count: 0 })
            Invoke(scan, "GenerateDemoScan");
        Invoke(window, "ShowScanView", "topology");
        Pump(800);
        var viewer = (ScrollViewer)scan.FindName("TopologyScrollViewer");
        Invoke(scan, "SetTopologyZoom", 2.0, new Point());
        Pump(500);
        viewer.ScrollToVerticalOffset(viewer.ScrollableHeight / 2);
        Pump(500);
        var root = (FrameworkElement)window.Content;
        var pane = (FrameworkElement)window.FindName("DevicesPane");
        var tab = (FrameworkElement)((System.Collections.IDictionary)Field(window, "_viewTabs")!)["topology"]!;
        Rect p = Bounds(pane, root), t = Bounds(tab, root);
        byte[] Render()
        {
            var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
            return pixels;
        }
        // The shade's own darkness: the render with the list's top cue against the same frame without it, so the cards
        // and ink under the pane's top edge cancel out.
        var cue = (Border?)typeof(MainWindow).GetMethod("TopCue", Any)!.Invoke(null, [viewer]);
        if (cue == null) { Failures.Add($"{when}: the topology viewer has no top scroll cue."); return; }
        var shaded = Render();
        cue.Opacity = 0;
        Pump(200);
        var plain = Render();
        cue.ClearValue(UIElement.OpacityProperty);
        Pump(200);
        int width = (int)root.ActualWidth;
        double Luma(byte[] pixels, int x, int y) { int i = (y * width + x) * 4; return 0.0722 * pixels[i] + 0.7152 * pixels[i + 1] + 0.2126 * pixels[i + 2]; }
        Console.WriteLine($"{when}: scrolled {viewer.VerticalOffset:0} of {viewer.ScrollableHeight:0}, pane top {p.Top:0.##}, tab {t.Left:0.##}-{t.Right:0.##}.");
        // The shade eases out of the active tab's column over ColumnEase (12px) each side, so the strip just outside
        // the tab sits between the shaded pane and the clear column: a ramp, never a hard edge (Steve 2026-11-29).
        double Dark(double from, double to)
        {
            double sum = 0; int count = 0;
            for (int y = (int)Math.Round(p.Top) + 1; y <= (int)Math.Round(p.Top) + 4; y++)
                for (int x = (int)Math.Round(from); x < (int)Math.Round(to); x++) { sum += Luma(plain, x, y) - Luma(shaded, x, y); count++; }
            return sum / count;
        }
        if (viewer.VerticalOffset < 1) Failures.Add($"{when}: the topology did not scroll for the top shade check (test setup).");
        double inside = Dark(t.Left + 20, t.Right - 20);
        foreach (var (side, outer, ramp) in new[] { ("left", Dark(t.Left - 40, t.Left - 14), Dark(t.Left - 9, t.Left - 3)),
                     ("right", Dark(t.Right + 14, t.Right + 40), Dark(t.Right + 3, t.Right + 9)) })
        {
            Console.WriteLine($"{when}: top shade darkness {side} of the tab: {outer:0.#} outside, {ramp:0.#} in the ease, {inside:0.#} under the tab.");
            if (outer < 8) Failures.Add($"{when}: no top shade {side} of the active tab ({outer:0.#}).");
            if (inside > 1) Failures.Add($"{when}: the top shade runs on under the active tab ({inside:0.#} under it).");
            if (ramp < inside + 2 || ramp > outer - 2)
                Failures.Add($"{when}: the top shade stops with a hard edge {side} of the active tab ({outer:0.#}, {ramp:0.#}, {inside:0.#}).");
        }
        Save(window, shots, "title-tabs-topology-scrolled-" + when.Replace(' ', '-').Replace("%", ""));
        Invoke(scan, "SetTopologyZoom", 1.0, new Point());
        Pump(300);
    }

    /// <summary>
    /// The scan bar's Scan label, its arrow and the Location button's icon and name each sit centered in their 23px
    /// face: as much space over the ink as under it, give or take the odd pixel. The arrow sat 1px high and the
    /// Location 1px low (Steve 2026-11-29).
    /// </summary>
    private static void ScanBarCentered(MainWindow window, string? shots, string when)
    {
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        var root = (FrameworkElement)window.Content;
        Pump(300);
        double scale = PresentationSource.FromVisual(root)?.CompositionTarget.TransformToDevice.M22 ?? 1;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * scale), (int)Math.Ceiling(root.ActualHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(root);
        int width = bitmap.PixelWidth;
        var pixels = new byte[width * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        foreach (string name in new[] { "ScanBtn", "ScanMenuButton", "LocationButton" })
        {
            var button = (FrameworkElement)scan.FindName(name);
            var face = button.TransformToVisual(root).TransformBounds(new Rect(button.RenderSize));
            int left = (int)Math.Round(face.Left * scale), right = (int)Math.Round(face.Right * scale);
            int top = (int)Math.Round(face.Top * scale), bottom = (int)Math.Round(face.Bottom * scale);
            // The face's own color, a little inside its left edge at mid height, against which the ink stands out.
            int at = ((top + bottom) / 2 * width + left + (int)Math.Round(4 * scale)) * 4;
            int Ink(int x, int y) { int i = (y * width + x) * 4; return Math.Abs(pixels[i] - pixels[at]) + Math.Abs(pixels[i + 1] - pixels[at + 1]) + Math.Abs(pixels[i + 2] - pixels[at + 2]); }
            int edge = (int)Math.Ceiling(2 * scale), first = -1, last = -1;
            for (int y = top + edge; y < bottom - edge; y++)
                for (int x = left + (int)Math.Round(6 * scale); x < right - (int)Math.Round(6 * scale); x++)
                    if (Ink(x, y) > 150) { if (first < 0) first = y; last = y; break; }
            if (first < 0) { Failures.Add($"{when}: {name} shows no ink to measure (test setup)."); continue; }            int over = first - top, under = bottom - 1 - last;
            Console.WriteLine($"{when}: {name} ink rows {first - top}-{last - top} of {bottom - top}, {over}px over and {under}px under.");
            if (Math.Abs(over - under) > 1) Failures.Add($"{when}: {name}'s content sits {over}px under the top and {under}px over the bottom, not centered.");
        }
        Save(window, shots, "title-tabs-scan-bar-" + when.Replace(' ', '-').Replace("%", ""));
    }

    /// <summary>
    /// The title bar grows with the app size, because the scan bar and the tabs inside it do (Steve 2026-11-29): the
    /// bar is 29px times the app size to whole pixels, the address box keeps at least a pixel over and under it at every
    /// size from 70% to 250%, the draggable caption and the window buttons match it, and the
    /// scan bar keeps its 3px of clearance, grown with the app size, over and under it. At 125% Scan used to fill all
    /// but a quarter pixel of a 29px bar and the address box touched both edges.
    /// </summary>
    private static void BarFits(MainWindow window, string when, double scale)
    {
        Pump(300);
        var title = (FrameworkElement)window.FindName("TitleBarGrid");
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        var scanButton = (FrameworkElement)scan.FindName("ScanBtn");
        Rect bar = Bounds(title, window), button = Bounds(scanButton, window);
        // 29 times the size, or the view bar's height times the size plus a pixel each side where that is taller (70%).
        var viewBar = (FrameworkElement)Field(window, "_workspaceToolbar")!;
        double want = Math.Max(Math.Round(29 * scale), Math.Ceiling(viewBar.ActualHeight * scale - 0.01) + 2);
        double caption = System.Windows.Shell.WindowChrome.GetWindowChrome(window).CaptionHeight;
        var close = ((Panel)window.FindName("CaptionButtons")).Children.OfType<Button>().Last();
        double over = button.Top - bar.Top, under = bar.Bottom - button.Bottom, clear = 3 * scale;
        Console.WriteLine($"{when}: title bar {bar.Height:0.##} tall, caption {caption:0.##}, close button {close.ActualHeight:0.##}, " +
            $"Scan {button.Height:0.##} tall with {over:0.##} over and {under:0.##} under.");
        if (Math.Abs(bar.Height - want) > 0.01) Failures.Add($"{when}: the title bar is {bar.Height:0.##} tall, want {want}.");
        if (Math.Abs(caption - want) > 0.01) Failures.Add($"{when}: the draggable caption is {caption:0.##} tall, want {want}.");
        if (Math.Abs(close.ActualHeight - want) > 0.01) Failures.Add($"{when}: the window buttons are {close.ActualHeight:0.##} tall, want {want}.");
        if (Math.Abs(over - clear) > 1 || Math.Abs(under - clear) > 1)
            Failures.Add($"{when}: Scan has {over:0.##} over and {under:0.##} under it in the title bar, want {clear:0.##} each.");
        // The address box is the tallest thing in the bar, and touching the bar's edge it ran over the pane's border
        // below (Steve 2026-11-29), so it always keeps at least a pixel each side.
        var box = (FrameworkElement)scan.FindName("SubnetInput");
        Rect input = Bounds(box, window);
        double boxOver = input.Top - bar.Top, boxUnder = bar.Bottom - input.Bottom;
        var host = (FrameworkElement)window.FindName("TitleToolbarHost");
        Console.WriteLine($"{when}: address box {input.Height:0.##} tall with {boxOver:0.##} over and {boxUnder:0.##} under, view bar {host.ActualHeight:0.##} tall.");
        if (boxOver < 1 || boxUnder < 1)
            Failures.Add($"{when}: the address box has {boxOver:0.##} over and {boxUnder:0.##} under it in the title bar, want at least 1 each.");
    }

    /// <summary>
    /// 98SE: the tabs make the scan bar's row as tall as they are, and the scan bar stays clear of both the caption above
    /// it and the page's top edge below, by at least a pixel each.
    /// </summary>
    private static void BarFits98(MainWindow window, string when)
    {
        Pump(300);
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        Rect input = Bounds((FrameworkElement)scan.FindName("SubnetInput"), window), cap = Bounds((FrameworkElement)window.FindName("TitleBarGrid"), window);
        Rect page = Bounds((FrameworkElement)window.FindName("DevicesPane"), window);
        double over = input.Top - cap.Bottom, under = page.Top - input.Bottom;
        Console.WriteLine($"{when}: address box {input.Height:0.##} tall with {over:0.##} under the caption and {under:0.##} over the page.");
        if (over < 1 || under < 1) Failures.Add($"{when}: the address box has {over:0.##} under the caption and {under:0.##} over the page, want at least 1 each.");
    }

    // Shell/TitleBarTabs.cs: the narrowest and widest a tab goes in the title bar, and the gap before the device filter.
    private const double TitleTabMin = 120, TitleTabMax = 150, TitleTabGap = 8;

    private static Grid Content(FrameworkElement tab) => (Grid)((Grid)((Border)tab).Child).Children[2];
    private static FrameworkElement Glyph(FrameworkElement tab) => (FrameworkElement)Content(tab).Children[0];
    private static FrameworkElement Label(FrameworkElement tab) => (FrameworkElement)Content(tab).Children[1];

    /// <summary>
    /// Selecting a tab must not move its icon or title: each tab is made active and inactive in turn, and both sit at
    /// the same spot in the tab either way. The active tab's 1px outline used to push them down and right (Steve 2026-11-29).
    /// </summary>
    private static void LabelSteady(MainWindow window, Panel strip, string when, double want)
    {
        var seen = new Dictionary<string, (Point label, Point glyph, double height)>();
        var tabs = strip.Children.OfType<FrameworkElement>().ToList();
        // Keep Alive starts pinging the gateway when it opens, so it is checked inactive only.
        foreach (var pick in tabs.Where(t => (string)t.Tag != "watch"))
        {
            if ((string)pick.Tag == "terminal") Invoke(window, "NewTerminalView");
            else Invoke(window, "ShowScanView", (string)pick.Tag == "scan" ? "devices" : (string)pick.Tag);
            Pump(300);
            foreach (var tab in tabs)
            {
                var label = Label(tab).TransformToAncestor(tab).Transform(new Point());
                var glyph = Glyph(tab).TransformToAncestor(tab).Transform(new Point());
                string key = (string)tab.Tag + (ReferenceEquals(tab, pick) ? "+active" : "");
                if (!seen.TryGetValue(key, out var was)) { seen[key] = (label, glyph, Bounds(tab, window).Height); continue; }
                if ((label - was.label).Length > 0.01 || (glyph - was.glyph).Length > 0.01)
                    Failures.Add($"{when}: {key}'s icon or title moved between two inactive turns.");
            }
        }
        foreach (var tab in tabs)
        {
            string tag = (string)tab.Tag;
            if (!seen.TryGetValue(tag, out var off) || !seen.TryGetValue(tag + "+active", out var on)) continue;
            Console.WriteLine($"{when}: {tag} title at {off.label.X:0.##},{off.label.Y:0.##} inactive, {on.label.X:0.##},{on.label.Y:0.##} active, " +
                $"{tab.ActualWidth:0.#} wide, {off.height:0.##}/{on.height:0.##} tall, natural {tab.DesiredSize.Width:0.#}.");
            if (want > 0 && (Math.Abs(off.height - want) > 0.6 || Math.Abs(on.height - want) > 0.6))
                Failures.Add($"{when}: {tag} is {off.height:0.##} tall inactive and {on.height:0.##} active, want {want}.");
            if ((on.label - off.label).Length > 0.01 || (on.glyph - off.glyph).Length > 0.01)
                Failures.Add($"{when}: selecting {tag} moves its title by {on.label.X - off.label.X:0.##},{on.label.Y - off.label.Y:0.##} " +
                    $"and its icon by {on.glyph.X - off.glyph.X:0.##},{on.glyph.Y - off.glyph.Y:0.##}.");
        }
        Invoke(window, "ShowScanView", "devices");
        Pump(500);
    }

    private static Rect Bounds(FrameworkElement element, Visual root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    private static void Save(MainWindow window, string? folder, string name)
    {
        if (folder == null) return;
        var root = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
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

    private static object? Field(object target, string name) => target.GetType().GetField(name, Any)?.GetValue(target);

    private static void Invoke(object target, string name, params object[] args)
    {
        var method = target.GetType().GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == args.Length);
        method.Invoke(target, args);
    }
}
