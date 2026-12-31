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
/// tucked into the pane's top edge, on 98SE too, where they are its own gray tabs. A narrow window, tabs at the
/// bottom or the tile turned off puts them back in their own row. Runs the real app (RealAppHost: App's own startup
/// on a fresh profile) and works it only through its own doors (AppDoors): tabs, keys, the window card and the
/// rail's menus. Every picture is RealAppHost.Capture of the whole window or a menu it opened.
/// </summary>
internal static class TitleBarTabsTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly List<string> Failures = [];

    internal static void Run(MainWindow window)
    {
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        if (shots is { Length: > 0 }) Directory.CreateDirectory(shots); else shots = null;
        // A fresh profile opens with the tabs at the bottom and no Tabs in title bar setting, which means on.
        // A person moves the tabs up with Alt+Shift+Up, picks Dark and widens the window.
        var focused = System.Windows.Input.Keyboard.FocusedElement;
        object? before = Field(window, "_tabsAtBottom");
        bool took = AppDoors.Key(window, System.Windows.Input.Key.Up, System.Windows.Input.ModifierKeys.Alt | System.Windows.Input.ModifierKeys.Shift);
        if (Field(window, "_tabsAtBottom") is true)
            throw new InvalidOperationException($"Alt+Shift+Up on a fresh start left the tabs at the bottom (at bottom before {before}, handled {took}, " +
                $"setting {App.GetSetting("TabsAtBottom") ?? "none"}, focus on {(focused as FrameworkElement)?.Name} " +
                $"{focused?.GetType().Name ?? "nothing"}, now {(System.Windows.Input.Keyboard.FocusedElement as FrameworkElement)?.Name}, " +
                $"What's new {((FrameworkElement)window.FindName("WhatsNewOverlay")).Visibility}, view {Field(window, "_workspaceView")}, " +
                $"overlays {string.Join(",", AppDoors.Descendants(window).OfType<FrameworkElement>().Where(e => e.Name.EndsWith("Overlay") && e.IsVisible).Select(e => e.Name))}).");
        AppDoors.Theme(window, Theme.Dark);
        window.Width = 1700;
        window.Height = 800;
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
            double toolsWidth = tools.IsVisible ? Bounds(tools, window).Width : 0;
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
                if (w > widestTab + 0.5 || w < TitleTabMin - 0.5)
                    Failures.Add($"{when}: {tab.Tag} is {w:0.#} wide, outside {TitleTabMin} to {widestTab}.");
                // The title bar's tabs keep their icon and stand tall in the bar.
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
        foreach (var view in new[] { "topology", "scan" })
        {
            AppDoors.Tab(window, view);
            InTitle("1700 wide, " + view);
        }
        TopShade(window, shots, "1700 wide");
        HoverName(window, shots, "1700 wide");
        HeaderTabUnshaded(window, shots, "1700 wide");
        ScanBarCentered(window, shots, "1700 wide");
        BarFits(window, "1700 wide", 1);
        AppDoors.Tab(window, "terminal");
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
        AppDoors.Tab(window, "scan");

        // Clicking the tab that is already active leaves you there, Services as much as any other.
        var scanView = window.GetType().GetField("_scanWorkspace", Any)!.GetValue(window)!;
        string View() => (string)scanView.GetType().GetProperty("View", Any)!.GetValue(scanView)!;
        AppDoors.Tab(window, "services");
        AppDoors.Tab(window, "services");
        if (View() != "services") Failures.Add($"clicking the active Services tab moved to {View()}.");
        AppDoors.Tab(window, "scan");

        // Only a run that starts brings Devices forward from the terminal: Stop and a Scan press that does
        // nothing during a rescan leave the view alone, and Deep Scan from the arrow card counts as a start.
        // STAND-IN: --demo never runs a real scan, so the running scan, the rescan and the parked device are
        // planted on the scan session, and Deep Scan runs the tile's own handler (the tile is dimmed in demo).
        // The presses themselves go through Scan's button and the window's keys.
        var scanType = scanView.GetType();
        var session = scanType.GetField("_active", Any)!.GetValue(scanView)!;
        var rescan = scanType.GetField("_rescanCts", Any)!;
        var scanButton = (System.Windows.Controls.Button)scanType.GetMethod("FindName")!.Invoke(scanView, ["ScanBtn"])!;
        string Shown() => (string)window.GetType().GetField("_workspaceView", Any)!.GetValue(window)!;
        void PressScan() => AppDoors.Click(scanButton);
        AppDoors.Tab(window, "terminal");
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
        AppDoors.Tab(window, "scan");

        // The scan bar rides on the terminal view too, so its keys work there while focus is off the shell.
        void Press(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers = System.Windows.Input.ModifierKeys.None) =>
            AppDoors.Key(window, key, modifiers);
        var targets = (TextBox)scanType.GetMethod("FindName")!.Invoke(scanView, ["SubnetInput"])!;
        AppDoors.Tab(window, "terminal");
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
        AppDoors.Tab(window, "scan");

        CheckTile(window, enabled: true, on: true, "tabs on top");

        // A wider view bar measured at a larger app size or in a longer language must not keep the tabs out of the
        // title bar once the app is back at a size where they fit.
        AppDoors.AppSize(window, 2.0);
        Console.WriteLine($"200% app size at 1700 wide: the tabs are {(ReferenceEquals(band.Parent, title) ? "in the title bar" : "in their own row")}.");
        AppDoors.AppSize(window, 1.0);
        InTitle("back to 100% after a wider bar");
        // A language change restates the device grid's column headers, which sit outside the visual tree, so the
        // shell's single locale handler has to carry the whole workspace refresh. German, then English again.
        var devicesGrid = window.GetType().GetField("_scanWorkspace", Any)!.GetValue(window)!;
        var ipColumn = (System.Windows.Controls.DataGridColumn)devicesGrid.GetType().GetField("ColIp", Any)!.GetValue(devicesGrid)!;
        object english = ipColumn.Header;
        AppDoors.Language(window, Locale.De);
        if (Equals(ipColumn.Header, english)) Failures.Add($"picking Deutsch left the device grid's IP header as {english}.");
        // German's Keep Alive is long, and no name is cut, so its tabs are wider and need a wider bar than English ones.
        if (ReferenceEquals(band.Parent, title)) Failures.Add("in German at 1700 wide the tabs are in a title bar too short for their names.");
        // They fit on a full HD screen.
        window.Width = 1920;
        Pump(500);
        widestTab = 210;
        InTitle("in German at 1920 wide");
        widestTab = TitleTabMax;
        window.Width = 1700;
        AppDoors.Language(window, Locale.EnUS);
        Pump(500);
        if (!Equals(ipColumn.Header, english)) Failures.Add($"picking English again left the IP header as {ipColumn.Header}, want {english}.");
        InTitle("after a language change following a wider bar");
        // The scan bar widening on its own (a longer label or Location name) re-runs the fit without a window resize.
        // STAND-IN: the bar's MinWidth stands for a long Location name.
        var scanBar = (FrameworkElement)window.FindName("TitleToolbarHost");
        scanBar.MinWidth = 1300;
        Pump(500);
        if (ReferenceEquals(band.Parent, title)) Failures.Add("a scan bar grown to 1300px left the tabs in the title bar over it.");
        scanBar.MinWidth = 0;
        AppDoors.AppSize(window, 1.0);
        InTitle("scan bar back to its own width");

        // At a larger app size the band scales as a whole, and the titles still hold still on whole device rows.
        window.Width = 2400;
        foreach (double scale in new[] { 1.25, 1.1 })
        {
            AppDoors.AppSize(window, scale);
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
            AppDoors.AppSize(window, scale);
            BarFits(window, $"{scale * 100:0}% app size", scale);
        }
        // The labels stay centered between those, in the 5% steps the keyboard takes.
        foreach (double scale in new[] { 1.05, 1.15, 1.2 })
        {
            AppDoors.AppSize(window, scale);
            ScanBarCentered(window, shots, $"{scale * 100:0}% app size");
        }
        AppDoors.AppSize(window, 1.0);
        window.Width = 1700;
        InTitle("back to 100% app size");

        window.Width = 1000;
        InRow("1000 wide", 2);
        // The tab row keeps its 29px.
        LabelSteady(window, strip, "1000 wide", 29);
        HoverName(window, shots, "1000 wide");
        HeaderTabUnshaded(window, shots, "1000 wide");
        Save(window, shots, "title-tabs-dark-1000");
        window.Width = 1700;
        InTitle("back to 1700 wide");

        var altShift = System.Windows.Input.ModifierKeys.Alt | System.Windows.Input.ModifierKeys.Shift;
        AppDoors.Key(window, System.Windows.Input.Key.Down, altShift);
        InRow("tabs at the bottom", 4);
        CheckTile(window, enabled: false, on: true, "tabs at the bottom");
        AppDoors.Key(window, System.Windows.Input.Key.Up, altShift);
        InTitle("tabs back on top");

        TabsInTitle(window, false);
        InRow("tile off", 2);
        CheckTile(window, enabled: true, on: false, "tile off");
        TabsInTitle(window, true);
        InTitle("tile on again");

        AppDoors.Theme(window, Theme.Light);
        InTitle("Light");
        Save(window, shots, "title-tabs-light-1700");
        ScanBarCentered(window, shots, "Light");
        AppDoors.Theme(window, Theme.TrashPolka);
        InTitle("Trash Polka");
        LabelSteady(window, strip, "Trash Polka", 27);
        Save(window, shots, "title-tabs-trashpolka-1700");
        ScanBarCentered(window, shots, "Trash Polka");
        AppDoors.Theme(window, Theme.SE98);
        // 98SE's caption holds what the other themes' title bars do: the scan bar always, and its gray tabs at the right
        // of it when both fit.
        void InCaption(string when, bool onPage = true)
        {
            Pump(500);
            if (!ReferenceEquals(band.Parent, title))
            {
                Failures.Add($"{when}: the tabs are not in the caption (in {(band.Parent as FrameworkElement)?.Name} row {Grid.GetRow(band)}).");
                return;
            }
            var viewBar = (FrameworkElement)window.FindName("TitleToolbarHost");
            Rect s = Bounds(strip, window), p = Bounds(pane, window), bar = Bounds(viewBar, window), t = Bounds(tools, window), cap = Bounds(title, window), b = Bounds(buttons, window);
            var tabs = strip.Children.OfType<FrameworkElement>().ToList();
            double first = tabs.Min(tab => Bounds(tab, window).Left), last = tabs.Max(tab => Bounds(tab, window).Right), grab = first - bar.Right;
            Console.WriteLine($"{when}: tabs {first:0.#}-{last:0.#}, {grab:0.#} free after the scan bar, filter at {t.Left:0.#}, feet {s.Bottom - p.Top:0.##} into the page.");
            if (grab < 119.5) Failures.Add($"{when}: only {grab:0.#} of empty caption is left to drag by, want 120.");
            double end = tools.IsVisible ? t.Left : b.Left;
            if (last > end - TitleTabGap + 0.5) Failures.Add($"{when}: the tabs end at {last:0.#}, over what starts at {end:0.#}.");
            // Each tab's slot; the selected one draws past its slot by the overhang.
            double slot = strip.ActualWidth / strip.Children.Count;
            if (slot > widestTab + 0.5 || slot < TitleTabMin - 0.5) Failures.Add($"{when}: each tab is {slot:0.#} wide, outside {TitleTabMin} to {widestTab}.");
            // The open tab stands 2px under the caption's top and covers the page's two edge lines; the closed ones stand 2px
            // lower and end where the page begins, to the pixel the app size rounds them to. Every title stands at one
            // height, whole.
            string open = (string)Field(window, "_workspaceView")!;
            if (onPage) PageLineWhole(window, when);
            double off = band.LayoutTransform is ScaleTransform { ScaleX: not 1 } ? 1.6 : 0.1;
            foreach (var tab in tabs)
            {
                bool active = (string)tab.Tag == open;
                Rect at = Bounds(tab, window);
                double top = at.Top - cap.Top, foot = at.Bottom - cap.Bottom, title98 = Bounds(Label(tab), window).Top - Bounds(Label(tabs[0]), window).Top;
                if (Math.Abs(top - (active ? 2 : 4)) > off) Failures.Add($"{when}: {tab.Tag} starts {top:0.##} under the caption's top, want {(active ? 2 : 4)}.");
                if (Math.Abs(foot - (active ? 2 : 0)) > off) Failures.Add($"{when}: {tab.Tag} ends {foot:0.##} into the page, want {(active ? 2 : 0)}.");
                if (Math.Abs(title98) > off) Failures.Add($"{when}: {tab.Tag}'s title stands {title98:0.##} lower than {tabs[0].Tag}'s.");
                if (System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(Content(tab)) != null) Failures.Add($"{when}: {tab.Tag} cuts its title off.");
                if (!Glyph(tab).IsVisible) Failures.Add($"{when}: {tab.Tag} has no icon in the caption.");
            }
        }
        InCaption("98SE");
        {
            // A theme measures the scan bar and filter afresh; Trash Polka's widths must not hold 98SE's fit.
            var viewBar = (FrameworkElement)window.FindName("TitleToolbarHost");
            double barWidest = (double)Field(window, "_titleBarWidest")!, toolsWidest = (double)Field(window, "_titleToolsWidest")!;
            double bar = viewBar.ActualWidth, filter = tools.IsVisible ? tools.ActualWidth + tools.Margin.Right : 0;
            if (Math.Abs(barWidest - bar) > 0.5 || Math.Abs(toolsWidest - filter) > 0.5)
                Failures.Add($"98SE: the fit remembers a scan bar {barWidest:0.#} and filter {toolsWidest:0.#} wide, 98SE's are {bar:0.#} and {filter:0.#}.");
        }
        ScanBarCentered(window, shots, "98SE");
        BarFits98(window, "98SE", 1);
        CheckTile(window, enabled: true, on: true, "98SE");
        Save(window, shots, "title-tabs-98se-1700");
        MenuRows98(window, shots);
        // History has no tab of its own, so there every tab is closed and stands as tall as beside an open one.
        window.GetType().GetMethod("ShowHistoryEntry", Any)!.Invoke(window, null);   // what picking a saved scan in the sidebar runs
        // Its own bar with the saved scan's numbers comes between the tabs and the page.
        InCaption("98SE, history", onPage: false);
        Save(window, shots, "title-tabs-98se-history");
        if (strip.Children.OfType<FrameworkElement>().Any(tab => (string)tab.Tag == (string)Field(window, "_workspaceView")!)) Failures.Add("98SE: History has an open tab.");
        foreach (var view in new[] { "topology", "scan" })
        {
            AppDoors.Tab(window, view);
            InCaption("98SE, " + view);
            if (view == "topology") Save(window, shots, "title-tabs-98se-topology");
        }
        window.Width = 2400;
        // At 200% a window no wider than the screen may have no room for the tabs up there, but the bar grows all the same.
        AppDoors.AppSize(window, 2);
        BarFits98(window, "98SE at 200%", 2);
        Save(window, shots, "title-tabs-98se-200");
        foreach (double scale in new[] { 1.5, 1.25, 1.1 })
        {
            AppDoors.AppSize(window, scale);
            InCaption($"98SE at {scale * 100:0}%");
            ScanBarCentered(window, shots, $"98SE at {scale * 100:0}%");
            BarFits98(window, $"98SE at {scale * 100:0}%", scale);
            Save(window, shots, $"title-tabs-98se-{scale * 100:0}");
        }
        // Another theme picked at a larger size gives the window buttons their own size back, and 98SE picked there grows them.
        AppDoors.AppSize(window, 1.25);
        AppDoors.Theme(window, Theme.Light);
        InTitle("Light picked at 125%");
        BarFits(window, "Light picked at 125%", 1.25);
        AppDoors.Theme(window, Theme.SE98);
        InCaption("98SE picked at 125%");
        BarFits98(window, "98SE picked at 125%", 1.25);
        window.Width = 1700;
        foreach (double scale in new[] { 1.05, 1.15, 1.2 })
        {
            AppDoors.AppSize(window, scale);
            Pump(300);
            ScanBarCentered(window, shots, $"98SE at {scale * 100:0}%");
        }
        AppDoors.AppSize(window, 1.0);
        window.Width = 1000;
        // Too narrow for both, the tabs take their own row and the scan bar stays up, as in the other themes.
        InRow("98SE 1000 wide", 2);
        BarFits98(window, "98SE 1000 wide", 1);
        PageLineWhole(window, "98SE 1000 wide");
        Save(window, shots, "title-tabs-98se-1000");
        foreach (double scale in new[] { 1.5, 1.25, 1.1 })
        {
            AppDoors.AppSize(window, scale);
            BarFits98(window, $"98SE 1000 wide at {scale * 100:0}%", scale);
            PageLineWhole(window, $"98SE 1000 wide at {scale * 100:0}%");
            Save(window, shots, $"title-tabs-98se-1000-{scale * 100:0}");
        }
        AppDoors.AppSize(window, 1.0);
        AppDoors.Tab(window, "terminal");
        Pump(500);
        Save(window, shots, "title-tabs-98se-1000-terminal");
        {
            // The 98SE terminal is a black DOS box, the same black its selected tab wears.
            var terminal = window.GetType().GetField("_terminalControl", Any)!.GetValue(window)!;
            var palette = terminal.GetType().GetField("_palette", Any)!.GetValue(terminal)!;
            var screen = (Color)palette.GetType().GetProperty("Background")!.GetValue(palette)!;
            var wanted = ((SolidColorBrush)window.FindResource("TerminalBackgroundBrush")).Color;
            var app = (Application.Current?.TryFindResource("TerminalBackgroundBrush") as SolidColorBrush)?.Color;
            if (screen != Colors.Black || wanted != Colors.Black)
                throw new Exception($"98SE terminal screen {screen}, window TerminalBackgroundBrush {wanted}, application's {app}: the screen must be the theme's black");
        }
        AppDoors.Tab(window, "scan");
        window.Width = 1700;
        InCaption("98SE back to 1700 wide");
        // Longer names, and scripts whose letters stand taller than Latin ones. The longest names need a wider caption.
        window.Width = 2000;
        widestTab = 240;
        foreach (var language in new[] { Locale.RuRU, Locale.JaJP, Locale.HiIN, Locale.ThTH })
        {
            AppDoors.Language(window, language);
            InCaption("98SE in " + language);
        }
        widestTab = TitleTabMax;
        window.Width = 1700;
        AppDoors.Language(window, Locale.EnUS);
        InCaption("98SE in English again");
        AppDoors.Key(window, System.Windows.Input.Key.Down, altShift);
        InRow("98SE tabs at the bottom", 4);
        BarFits98(window, "98SE tabs at the bottom", 1);
        Save(window, shots, "title-tabs-98se-bottom");
        AppDoors.Key(window, System.Windows.Input.Key.Up, altShift);
        InCaption("98SE tabs back on top");
        // Maximized, the window's own 1px edge goes and the title bar moves up by it.
        foreach (var theme in new[] { Theme.SE98, Theme.Dark })
        {
            AppDoors.Theme(window, theme);
            window.WindowState = WindowState.Maximized;
            Pump(500);
            DragEndsWithTheBar(window, theme + " maximized", Bounds(title, window));
            window.WindowState = WindowState.Normal;
            Pump(500);
            DragEndsWithTheBar(window, theme + " back from maximized", Bounds(title, window));
        }
        AppDoors.Theme(window, Theme.SE98);
        window.Width = 1700;
        TabsInTitle(window, false);
        InRow("98SE tile off", 2);
        TabsInTitle(window, true);
        InCaption("98SE tile on again");
        AppDoors.Theme(window, Theme.Dark);
        InTitle("back to Dark");
        {
            // A theme measures the view bar and filter afresh; 98SE's widths must not hold the fit after it.
            Pump(300);
            var viewBar = (FrameworkElement)window.FindName("TitleToolbarHost");
            double barWidest = (double)Field(window, "_titleBarWidest")!, toolsWidest = (double)Field(window, "_titleToolsWidest")!;
            double bar = viewBar.ActualWidth, filter = tools.IsVisible ? tools.ActualWidth + tools.Margin.Right : 0;
            if (Math.Abs(barWidest - bar) > 0.5 || Math.Abs(toolsWidest - filter) > 0.5)
                Failures.Add($"back to Dark: the fit remembers a view bar {barWidest:0.#} and filter {toolsWidest:0.#} wide, Dark's are {bar:0.#} and {filter:0.#}.");
        }

        if (Failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: tabs in the title bar at 1700px on Dark, Light, Trash Polka and 98SE, steady across views, back in their own row at 1000px, at the bottom and with the tile off.");
    }

    /// <summary>The window card as Alt+Space opens it: the Tabs in title bar tile's state as it shows, and its spot.</summary>
    private static void CheckTile(MainWindow window, bool enabled, bool on, string when)
    {
        var card = AppDoors.WindowCard(window);
        try
        {
            var tiles = AppDoors.CardTiles(card);
            int at = tiles.FindIndex(t => t.Tile.Id == "TabsInTitle");
            if (at < 0) { Failures.Add($"{when}: the window card has no Tabs in title bar tile."); return; }
            var button = tiles[at].Button;
            bool shown = AppDoors.TileShowsOn(button);
            if (button.IsEnabled != enabled) Failures.Add($"{when}: the tile is {(button.IsEnabled ? "enabled" : "dimmed")}, want {(enabled ? "enabled" : "dimmed")}.");
            if (shown != on) Failures.Add($"{when}: the tile shows {(shown ? "on" : "off")}, want {(on ? "on" : "off")}.");
            if (tiles.Count != 6) Failures.Add($"{when}: the window card shows {tiles.Count} tiles, want two rows of three.");
            // Minimize, Maximize, Move, Size, then this tile in the Move and Size row's free spot.
            if (at != 4) Failures.Add($"{when}: the tile is spot {at} on the card, not the Move and Size row's free spot.");
            Console.WriteLine($"{when}: tile '{AutomationName(button)}' {(button.IsEnabled ? "enabled" : "dimmed")}, {(shown ? "on" : "off")}, " +
                $"card of {tiles.Count}: {string.Join(", ", tiles.Select(t => t.Tile.Id ?? t.Tile.Caption))}.");
        }
        finally { if (card.IsOpen) AppDoors.Close(card); }
    }

    private static string AutomationName(FrameworkElement element) => System.Windows.Automation.AutomationProperties.GetName(element);

    /// <summary>Turns Tabs in title bar on or off from its tile on the window card, as a person does.</summary>
    private static void TabsInTitle(MainWindow window, bool on)
    {
        var card = AppDoors.WindowCard(window);
        var tile = AppDoors.CardTiles(card).FirstOrDefault(t => t.Tile.Id == "TabsInTitle").Button
            ?? throw new InvalidOperationException("The window card has no Tabs in title bar tile.");
        if (AppDoors.TileShowsOn(tile) != on) AppDoors.Click(tile);
        else AppDoors.Close(card);
        Pump(300);
    }

    /// <summary>
    /// The topology scrolled down with the tabs on top: the page's top scroll shade along the pane's top edge, read off
    /// the render a few rows into the pane. It clears out of the active tab's column with a soft ease each side instead
    /// of stopping at a hard edge there (WorkspaceTabs.UpdateTabScrollShadow).
    /// </summary>
    private static void TopShade(MainWindow window, string? shots, string when)
    {
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        AppDoors.Tab(window, "topology");
        Pump(500);
        var viewer = (ScrollViewer)scan.FindName("TopologyScrollViewer");
        // Ctrl+wheel over the map, eight notches in (about 214%), and the wheel alone to scroll down.
        AppDoors.Wheel(viewer, 8, System.Windows.Input.ModifierKeys.Control);
        Pump(500);
        int down = 0;
        while (viewer.VerticalOffset < viewer.ScrollableHeight / 2 && down++ < 40) AppDoors.Wheel(viewer, -1);
        Pump(300);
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
        // and ink under the pane's top edge cancel out. STAND-IN for measuring only: the cue's opacity is zeroed for
        // the second frame and restored; no picture is taken of that frame.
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
        // the tab sits between the shaded pane and the clear column: a ramp, never a hard edge.
        // In percent of the light the shade takes away, so a dark card under the pane's edge reads the same shade as the
        // lighter pane beside it: in absolute terms a near-black card can barely get darker.
        // Rows just under the active tab's bottom edge: at app sizes over 100% the tab's face reaches 2 to 3px into the
        // pane, and its own shade does not follow the cue's opacity, so rows inside the face would read as unshaded.
        int top = (int)Math.Ceiling(Math.Max(p.Top, t.Bottom)) + 1;
        double Dark(double from, double to)
        {
            double lost = 0, light = 0;
            for (int y = top; y <= top + 3; y++)
                for (int x = (int)Math.Round(from); x < (int)Math.Round(to); x++) { lost += Luma(plain, x, y) - Luma(shaded, x, y); light += Luma(plain, x, y); }
            return light < 1 ? 0 : 100 * lost / light;
        }
        if (viewer.VerticalOffset < 1) Failures.Add($"{when}: the topology did not scroll for the top shade check (test setup).");
        double inside = Dark(t.Left + 20, t.Right - 20);
        foreach (var (side, outer, ramp) in new[] { ("left", Dark(t.Left - 40, t.Left - 14), Dark(t.Left - 9, t.Left - 3)),
                     ("right", Dark(t.Right + 14, t.Right + 40), Dark(t.Right + 3, t.Right + 9)) })
        {
            Console.WriteLine($"{when}: top shade takes {outer:0.#}% of the light {side} of the tab, {ramp:0.#}% in the ease, {inside:0.#}% under the tab.");
            if (outer < 8) Failures.Add($"{when}: no top shade {side} of the active tab ({outer:0.#}).");
            // One shadow across the pane's top: under the tab it is the same as beside it, with no hole and no side fade.
            if (Math.Abs(inside - outer) > 3 || Math.Abs(ramp - outer) > 3)
                Failures.Add($"{when}: the top shade is not one even shadow {side} of the active tab ({outer:0.#}% beside, {ramp:0.#}% at its side, {inside:0.#}% under it).");
        }
        Save(window, shots, "title-tabs-topology-scrolled-" + when.Replace(' ', '-').Replace("%", ""));
        AppDoors.Wheel(viewer, -8, System.Windows.Input.ModifierKeys.Control);
        Pump(300);
    }

    /// <summary>
    /// The scan bar's Scan label, its arrow and the Location button's icon and name, and Keep Alive's Start and Stop, each
    /// sit centered in their face: as much space over the ink as under it, and where the spare rows are odd the extra one
    /// goes under, never over, so the ink is never low. The old check let a 1px miss either way through, and 98SE's
    /// labels sat 7 over and 6 under at 100% with it passing.
    /// </summary>
    private static void ScanBarCentered(MainWindow window, string? shots, string when)
    {
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        Centered(window, when, new[] { "ScanBtn", "ScanMenuButton", "LocationButton" }.Select(n => (FrameworkElement)scan.FindName(n)));
        Save(window, shots, "title-tabs-scan-bar-" + when.Replace(' ', '-').Replace("%", ""));
        // Keep Alive's bar takes the scan bar's place while it is in front.
        AppDoors.Tab(window, "watch");
        Pump(100);
        var watch = (FrameworkElement)Field(window, "_watchWorkspace")!;
        // Their first letter only: Stop's descender would count as ink and read as a label sitting high.
        Centered(window, when, new[] { "StartButton", "StopButton" }.Select(n => (FrameworkElement)watch.FindName(n)), firstLetter: true);
        Save(window, shots, "title-tabs-watch-bar-" + when.Replace(' ', '-').Replace("%", ""));
        AppDoors.Tab(window, "scan");
        Pump(300);
    }

    /// <summary>
    /// A large app in a narrow window has Keep Alive's Start and Stop past the window's edge. There is nothing to center on
    /// there, and a picture of the window for it at every layout pass would slow the whole app down.
    /// </summary>
    internal static void LabelsOutside(MainWindow window)
    {
        window.WindowState = WindowState.Normal;
        window.Width = 800; window.Height = 800;
        AppDoors.Theme(window, Theme.Dark);
        AppDoors.Tab(window, "watch");
        var root = (FrameworkElement)window.Content;
        var watch = (FrameworkElement)Field(window, "_watchWorkspace")!;
        var buttons = new[] { "StartButton", "StopButton" }.Select(name => (FrameworkElement)watch.FindName(name)).ToArray();
        double Left(FrameworkElement button) => button.TransformToVisual(root).Transform(new Point()).X;
        AppDoors.AppSize(window, 2.5);
        Pump(1200);
        if (buttons.Any(button => Left(button) < root.ActualWidth)) throw new InvalidOperationException($"Start and Stop are in the window at 250%: {Left(buttons[0]):0} and {Left(buttons[1]):0} of {root.ActualWidth:0} (test setup).");
        Steady("outside the window");
        // Only a sliver of Start, without a letter in it.
        window.Width += Left(buttons[0]) + 18 - root.ActualWidth;
        Pump(1200);
        Steady("with a sliver of Start in it");
        window.Width = 2600;
        Pump(1200);
        Centered(window, "back in the window at 250%", buttons, firstLetter: true);
        if (Failures.Count > 0) throw new InvalidOperationException(string.Join("\n", Failures));
        Console.WriteLine("PASS: buttons past the window's edge cost nothing and are centered once they are back.");

        void Steady(string when)
        {
            int before = MainWindow.LabelPictures;
            for (int i = 0; i < 5; i++) { watch.InvalidateMeasure(); window.UpdateLayout(); }
            int taken = MainWindow.LabelPictures - before;
            Console.WriteLine($"{when}: {taken} pictures in 5 layout passes, Start at {Left(buttons[0]):0} of {root.ActualWidth:0}.");
            if (taken > 0) Failures.Add($"{when}: {taken} pictures of the window in 5 layout passes, want none.");
        }
    }

    private static void Centered(MainWindow window, string when, IEnumerable<FrameworkElement> buttons, bool firstLetter = false)
    {
        var root = (FrameworkElement)window.Content;
        Pump(300);
        double scale = PresentationSource.FromVisual(root)?.CompositionTarget.TransformToDevice.M22 ?? 1;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * scale), (int)Math.Ceiling(root.ActualHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(root);
        int width = bitmap.PixelWidth;
        var pixels = new byte[width * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        foreach (var button in buttons)
        {
            string name = button.Name;
            var face = button.TransformToVisual(root).TransformBounds(new Rect(button.RenderSize));
            int left = (int)Math.Round(face.Left * scale), right = (int)Math.Round(face.Right * scale);
            int top = (int)Math.Round(face.Top * scale), bottom = (int)Math.Round(face.Bottom * scale);
            // The face's own color, a little inside its left edge at mid height, against which the ink stands out.
            int at = ((top + bottom) / 2 * width + left + (int)Math.Round(4 * scale)) * 4;
            int Ink(int x, int y) { int i = (y * width + x) * 4; return Math.Abs(pixels[i] - pixels[at]) + Math.Abs(pixels[i + 1] - pixels[at + 1]) + Math.Abs(pixels[i + 2] - pixels[at + 2]); }
            int edge = (int)Math.Ceiling(2 * scale), first = -1, last = -1;
            int from = left + (int)Math.Round(6 * scale), to = right - (int)Math.Round(6 * scale);
            // A Killer icon is taller than the words and centered by its own box, so the words are measured from behind it.
            if (AppDoors.Descendants(button).OfType<KillerFamily.Controls.CutIcon>().FirstOrDefault(one => one.IsVisible && one.Drawn != null) is { } cut)
            {
                var box = cut.TransformToVisual(root).TransformBounds(new Rect(cut.RenderSize));
                from = (int)Math.Ceiling(box.Right * scale);
                double off = ((box.Top + box.Bottom) / 2 - (face.Top + face.Bottom) / 2) * scale;
                Console.WriteLine($"{when}: {name}'s icon is {off:0.##}px off the middle.");
                if (Math.Abs(off) > 0.75) Failures.Add($"{when}: {name}'s icon is {off:0.##}px off the middle.");
            }
            // Ink stands out from the face by 150, or by half the button's own strongest contrast where that is lower: a
            // fixed 150 missed the top row of Light's white arrow on orange (146 of 248) and a disabled Stop's faded text.
            int strongest = 0;
            for (int y = top + edge; y < bottom - edge; y++)
                for (int x = from; x < to; x++) strongest = Math.Max(strongest, Ink(x, y));
            int cutoff = Math.Min(150, strongest / 2);
            if (firstLetter)
            {
                // The leftmost inked column, and the first letter's width from there (an 8px capital at 100%).
                int start = -1;
                for (int x = from; x < to && start < 0; x++)
                    for (int y = top + edge; y < bottom - edge; y++)
                        if (Ink(x, y) > cutoff) { start = x; break; }
                if (start >= 0) { from = start; to = Math.Min(to, start + (int)Math.Round(6 * scale)); }
            }
            for (int y = top + edge; y < bottom - edge; y++)
                for (int x = from; x < to; x++)
                    if (Ink(x, y) > cutoff) { if (first < 0) first = y; last = y; break; }
            if (first < 0) { Failures.Add($"{when}: {name} shows no ink to measure (test setup)."); continue; }            int over = first - top, under = bottom - 1 - last;
            Console.WriteLine($"{when}: {name} ink rows {first - top}-{last - top} of {bottom - top}, {over}px over and {under}px under " +
                $"(face {face.Left:0.##},{face.Top:0.##} to {face.Right:0.##},{face.Bottom:0.##}).");
            if (under - over is not (0 or 1)) Failures.Add($"{when}: {name}'s content sits {over}px under the top and {under}px over the bottom, want equal or 1 more under.");
        }
    }

    /// <summary>
    /// The title bar grows with the app size as one piece, the icon and the window buttons too: the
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
        DragEndsWithTheBar(window, when, bar);
        Rect close = Bounds(((Panel)window.FindName("CaptionButtons")).Children.OfType<Button>().Last(), window);
        Rect icon = Bounds((FrameworkElement)window.FindName("TitleIcon"), window);
        if (Math.Abs(icon.Height - 27 * scale) > 0.6) Failures.Add($"{when}: the icon is {icon.Height:0.##} tall, want {27 * scale:0.##}.");
        if (Math.Abs(close.Width - 44 * scale) > 0.6) Failures.Add($"{when}: the close button is {close.Width:0.##} wide, want {44 * scale:0.##}.");
        double over = button.Top - bar.Top, under = bar.Bottom - button.Bottom, clear = 3 * scale;
        Console.WriteLine($"{when}: title bar {bar.Height:0.##} tall, close button {close.Height:0.##}, " +
            $"Scan {button.Height:0.##} tall with {over:0.##} over and {under:0.##} under.");
        if (Math.Abs(bar.Height - want) > 0.01) Failures.Add($"{when}: the title bar is {bar.Height:0.##} tall, want {want}.");
        if (Math.Abs(close.Height - want) > 0.01) Failures.Add($"{when}: the window buttons are {close.Height:0.##} tall, want {want}.");
        if (Math.Abs(over - clear) > 1 || Math.Abs(under - clear) > 1)
            Failures.Add($"{when}: Scan has {over:0.##} over and {under:0.##} under it in the title bar, want {clear:0.##} each.");
        // The address box is the tallest thing in the bar, and touching the bar's edge it ran over the pane's border
        // below, so it always keeps at least a pixel each side.
        var box = (FrameworkElement)scan.FindName("SubnetInput");
        Rect input = Bounds(box, window);
        double boxOver = input.Top - bar.Top, boxUnder = bar.Bottom - input.Bottom;
        var host = (FrameworkElement)window.FindName("TitleToolbarHost");
        Console.WriteLine($"{when}: address box {input.Height:0.##} tall with {boxOver:0.##} over and {boxUnder:0.##} under, view bar {host.ActualHeight:0.##} tall.");
        if (boxOver < 1 || boxUnder < 1)
            Failures.Add($"{when}: the address box has {boxOver:0.##} over and {boxUnder:0.##} under it in the title bar, want at least 1 each.");
    }

    /// <summary>
    /// 98SE, tabs above the page: under every closed tab the page's edge is drawn whole, white and then #dfdfdf, and the
    /// tab's face ends on it. At a larger app size the tab's face used to cover the white line, or stop short of it.
    /// </summary>
    private static void PageLineWhole(MainWindow window, string when)
    {
        Pump(300);
        var shot = RealAppHost.Capture(window);
        string open = (string)Field(window, "_workspaceView")!;
        int page = (int)Math.Round(Bounds((FrameworkElement)window.FindName("DevicesPane"), window).Top);
        foreach (var tab in ((Panel)Field(window, "_viewTabStrip")!).Children.OfType<FrameworkElement>().Where(t => (string)t.Tag != open))
        {
            var rows = new byte[3 * 4];
            shot.CopyPixels(new Int32Rect((int)Bounds(tab, window).Left + 9, page - 1, 1, 3), rows, 4, 0);
            string seen = string.Join(" ", Enumerable.Range(0, 3).Select(i => $"#{rows[i * 4 + 2]:x2}{rows[i * 4 + 1]:x2}{rows[i * 4]:x2}"));
            if (seen != "#9f9f9f #ffffff #dfdfdf") Failures.Add($"{when}: where {tab.Tag} meets the page the rows are {seen}, want its face, white and #dfdfdf.");
        }
    }

    /// <summary>
    /// The strip that drags the window ends where the title bar does.Windows counts it from the foot of the edge that
    /// resizes the window, so 8px too many of it lay over the page, and a click on the top of a column header there took
    /// hold of the window instead of sorting.
    /// </summary>
    private static void DragEndsWithTheBar(MainWindow window, string when, Rect bar)
    {
        var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(window);
        double drag = chrome.ResizeBorderThickness.Top + chrome.CaptionHeight;
        if (Math.Abs(drag - bar.Bottom) > 0.01) Failures.Add($"{when}: the window drags down to {drag:0.##}, and its title bar ends at {bar.Bottom:0.##}.");
        // What Windows finds in the second row under the title bar, asked as the pointer asks: the page, not the title bar.
        Point under = window.PointToScreen(new Point(window.ActualWidth / 2, bar.Bottom + 1.5));
        int spot = SendMessage(new System.Windows.Interop.WindowInteropHelper(window).Handle, 0x0084, IntPtr.Zero, (IntPtr)(((int)under.Y << 16) | ((int)under.X & 0xFFFF))).ToInt32();
        if (spot != 1) Failures.Add($"{when}: Windows takes the row under the title bar for hit area {spot}, want 1, the window's inside.");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wide, IntPtr point);

    /// <summary>
    /// 98SE: the caption stands inside the 4px frame and holds the scan bar, wherever the tabs are: the bar's 23px buttons
    /// with 2px over and under them, the address box clear of both edges, and window buttons that fill it with the same 2px
    /// left, in whole pixels. The page keeps its 7 gray columns to the frame's bevel. The caption grows with the app as one piece: its
    /// height, the icon, the scan bar's buttons and the window buttons, all by the same factor.
    /// </summary>
    private static void BarFits98(MainWindow window, string when, double scale)
    {
        Pump(300);
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        Rect cap = Bounds((FrameworkElement)window.FindName("TitleBarGrid"), window), page = Bounds((FrameworkElement)window.FindName("DevicesPane"), window);
        Rect input = Bounds((FrameworkElement)scan.FindName("SubnetInput"), window), button = Bounds((FrameworkElement)scan.FindName("ScanBtn"), window);
        Rect close = Bounds(((Panel)window.FindName("CaptionButtons")).Children.OfType<Button>().Last(), window);
        double want = 27 * scale, over = button.Top - cap.Top, under = cap.Bottom - button.Bottom;
        // Scan fills the kit's caption, 27 at 100%, up to the edge around the window buttons.
        double edge = Math.Floor(2 * scale + 0.5), tall = Math.Floor(want + 0.5) - 2 * edge;
        if (Math.Abs(button.Height - tall) > 0.01) Failures.Add($"{when}: Scan is {button.Height:0.##} tall in the caption, want {tall}.");
        Rect icon = Bounds((FrameworkElement)window.FindName("TitleIcon"), window);
        if (Math.Abs(icon.Height - 16 * scale) > 0.6) Failures.Add($"{when}: the icon is {icon.Height:0.##} tall, want {16 * scale:0.##}.");
        // The window buttons are 2px wider than tall, as in the theme's own caption.
        if (Math.Abs(close.Width - (cap.Height - edge)) > 0.01) Failures.Add($"{when}: the close button is {close.Width:0.##} wide, want {cap.Height - edge:0.##}.");
        if (Math.Abs(button.Top - Math.Round(button.Top)) > 0.01) Failures.Add($"{when}: Scan starts at {button.Top:0.##}, between two rows.");
        Console.WriteLine($"{when}: caption {cap.Left:0.##},{cap.Top:0.##} to {cap.Right:0.##},{cap.Bottom:0.##} of {window.ActualWidth}, Scan {button.Height:0.##} tall with {over:0.##} over and " +
            $"{under:0.##} under, address box {input.Height:0.##} with {input.Top - cap.Top:0.##} and {cap.Bottom - input.Bottom:0.##}, close button {close.Height:0.##} at {close.Top - cap.Top:0.##}, page to {page.Right:0.##}.");
        if (Math.Abs(cap.Left - 4) > 0.01 || Math.Abs(cap.Top - 4) > 0.01 || Math.Abs(window.ActualWidth - cap.Right - 4) > 0.01)
            Failures.Add($"{when}: the caption runs from {cap.Left:0.##},{cap.Top:0.##} to {cap.Right:0.##} of {window.ActualWidth}, want 4px of frame on each side.");
        if (Math.Abs(cap.Height - want) > 1.5 || Math.Abs(cap.Height - Math.Round(cap.Height)) > 0.01) Failures.Add($"{when}: the caption is {cap.Height:0.##} tall, want {want:0.##} in whole pixels.");
        if (Math.Abs(over - 2 * scale) > 1 || Math.Abs(under - 2 * scale) > 1) Failures.Add($"{when}: Scan has {over:0.##} over and {under:0.##} under it in the caption, want {2 * scale:0.##} each.");
        if (input.Top - cap.Top < 1 || cap.Bottom - input.Bottom < 1)
            Failures.Add($"{when}: the address box has {input.Top - cap.Top:0.##} over and {cap.Bottom - input.Bottom:0.##} under it in the caption, want at least 1 each.");
        if (Math.Abs(close.Top - cap.Top - edge) > 0.01 || Math.Abs(cap.Bottom - close.Bottom - edge) > 0.01)
            Failures.Add($"{when}: the window buttons are {close.Height:0.##} tall, {close.Top - cap.Top:0.##} under the caption's top and {cap.Bottom - close.Bottom:0.##} over its foot, want {edge} each.");
        // The device filter stands in the row of the window buttons and is one of them: same height, same line.
        var filter = (FrameworkElement)scan.FindName("FilterToggleButton");
        if (filter.IsVisible && Bounds(filter, window) is var f && (Math.Abs(f.Top - close.Top) > 0.01 || Math.Abs(f.Bottom - close.Bottom) > 0.01))
            Failures.Add($"{when}: the device filter runs from {f.Top:0.##} to {f.Bottom:0.##}, the close button from {close.Top:0.##} to {close.Bottom:0.##}.");
        if (Math.Abs(window.ActualWidth - 2 - page.Right - 7) > 0.01) Failures.Add($"{when}: the page ends {window.ActualWidth - 2 - page.Right:0.##} short of the frame's bevel, want 7.");
        DragEndsWithTheBar(window, when, cap);
    }

    // Shell/TitleBarTabs.cs: the narrowest and widest a tab goes in the title bar, and the gap before the device filter.
    private const double TitleTabMin = 120, TitleTabMax = 150, TitleTabGap = 8;
    // The widest a tab may be right now: a language with a long name gets wider tabs.
    private static double widestTab = TitleTabMax;

    private static Grid Content(FrameworkElement tab) => ((Grid)((Border)tab).Child).Children.OfType<Grid>().Single();
    private static FrameworkElement Glyph(FrameworkElement tab) => (FrameworkElement)Content(tab).Children[0];
    private static FrameworkElement Label(FrameworkElement tab) => (FrameworkElement)Content(tab).Children[1];

    /// <summary>
    /// Selecting a tab must not move its icon or title: each tab is made active and inactive in turn, and both sit at
    /// the same spot in the tab either way. The active tab's 1px outline used to push them down and right.
    /// </summary>
    private static void LabelSteady(MainWindow window, Panel strip, string when, double want)
    {
        var seen = new Dictionary<string, (Point label, Point glyph, double height)>();
        var tabs = strip.Children.OfType<FrameworkElement>().ToList();
        // Keep Alive starts pinging the gateway when it opens, so it is checked inactive only.
        foreach (var pick in tabs.Where(t => (string)t.Tag != "watch"))
        {
            AppDoors.Tab(window, (string)pick.Tag);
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
        AppDoors.Tab(window, "scan");
        Pump(500);
    }

    /// <summary>
    /// The device table scrolled down with the tabs on top: the active Devices tab joins the pane over the headings,
    /// which the list's top scroll cue never reaches, so the tab keeps that color instead of taking the cue's shade
    /// (it read as a near-black tab). Its face, beside the name's stroke, and the first rows under the join, over the
    /// pieces, average within 4 levels of luma.
    /// </summary>
    // The pointer on a tab that isn't open brightens its name, and leaving the tab dims it again. The open tab's name has
    // the color that reads on its stroke, with the pointer on it or not. The pointer arrives as the tab's own MouseEnter,
    // which is all the tab listens to; the hidden desktop has no real mouse to move.
    private static void HoverName(MainWindow window, string? shots, string when)
    {
        AppDoors.Tab(window, "scan");
        Pump(300);
        var tabs = (System.Collections.IDictionary)Field(window, "_viewTabs")!;
        var tab = (ViewTab)tabs["topology"]!;
        var open = (ViewTab)tabs["scan"]!;
        void Name(ViewTab on, string key, string state)
        {
            if (!Equals(on.Title.Foreground, window.FindResource(key))) Failures.Add($"{when}: {state}, the name is {on.Title.Foreground}, not {key} ({window.FindResource(key)}).");
        }
        void Pointer(Border on, System.Windows.RoutedEvent e) =>
            on.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = e });

        Name(tab, "MutedTextBrush", "Topology at rest");
        Pointer(tab, System.Windows.Input.Mouse.MouseEnterEvent);
        Pump(200);
        Name(tab, "TextBrush", "the pointer on Topology");
        Save(window, shots, "title-tabs-hover-" + when.Replace(' ', '-'));

        Pointer(tab, System.Windows.Input.Mouse.MouseLeaveEvent);
        Pump(200);
        Name(tab, "MutedTextBrush", "the pointer gone from Topology");
        Name(open, "TabMarkerTextBrush", "Devices open");
        if (!open.Mark.IsVisible || tab.Mark.IsVisible) Failures.Add($"{when}: the stroke isn't in the open tab alone.");
        // A Killer icon has the same colors everywhere, and the glyph in it still takes the stroke's for 98SE and the contrast themes.
        if (AppDoors.Descendants(open).OfType<KillerFamily.Accessibility.Glyph>().FirstOrDefault() is not { } icon || !Equals(icon.Foreground, window.FindResource("TabMarkerTextBrush"))) Failures.Add($"{when}: the open tab's icon hasn't the color that reads on the stroke.");
        Pointer(open, System.Windows.Input.Mouse.MouseEnterEvent);
        Pump(200);
        Name(open, "TabMarkerTextBrush", "the pointer on the open tab");
        Pointer(open, System.Windows.Input.Mouse.MouseLeaveEvent);
        Pump(200);
    }

    private static void HeaderTabUnshaded(MainWindow window, string? shots, string when)
    {
        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        AppDoors.Tab(window, "scan");
        // A short window, so the demo's twenty devices overflow the table.
        double height = window.Height;
        window.Height = 450;
        Pump(500);
        try { HeaderTabUnshadedAt(window, scan, shots, when); }
        finally { window.Height = height; Pump(400); }
    }

    private static void HeaderTabUnshadedAt(MainWindow window, FrameworkElement scan, string? shots, string when)
    {
        var grid = (DataGrid)scan.FindName("ResultsGrid");
        var viewer = AppDoors.Descendants(grid).OfType<ScrollViewer>().First();
        int down = 0;
        while (viewer.VerticalOffset < 1 && down++ < 10) AppDoors.Wheel(viewer, -1);
        Pump(400);
        if (viewer.VerticalOffset < 1)
        {
            Failures.Add($"{when}: the device table did not scroll for the header tab check (test setup, {grid.Items.Count} rows, {viewer.ScrollableHeight:0} to scroll).");
            return;
        }
        var root = (FrameworkElement)window.Content;
        var tab = (FrameworkElement)((System.Collections.IDictionary)Field(window, "_viewTabs")!)["scan"]!;
        var pane = (FrameworkElement)window.FindName("DevicesPane");
        Rect t = Bounds(tab, root), p = Bounds(pane, root);
        var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        // The marker stroke fills the open tab, so the picture is of the tab under it.
        ((ViewTab)tab).Mark.Opacity = 0;
        root.UpdateLayout();
        bitmap.Render(root);
        ((ViewTab)tab).Mark.Opacity = 1;
        int width = bitmap.PixelWidth;
        var pixels = new byte[width * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        // Right of the name, and clear of the tab's cut edge.
        double beside = Bounds(((ViewTab)tab).Title, root).Right + 3;
        double Mean(int top, int bottom)
        {
            double sum = 0; int n = 0;
            for (int y = top; y < bottom; y++)
                for (int x = (int)Math.Ceiling(beside); x < (int)Math.Floor(t.Right - 10); x++)
                {
                    int i = (y * width + x) * 4;
                    sum += 0.0722 * pixels[i] + 0.7152 * pixels[i + 1] + 0.2126 * pixels[i + 2]; n++;
                }
            return sum / Math.Max(1, n);
        }
        double face = Mean((int)Math.Ceiling(t.Top) + 6, (int)Math.Ceiling(t.Top) + 12);
        int join = (int)Math.Ceiling(Math.Max(p.Top, t.Bottom));
        // The headings' pieces start 3 down.
        double over = Mean(join, join + 2);
        Console.WriteLine($"{when}: Devices scrolled {viewer.VerticalOffset:0}, its tab's face {face:0.#} on a pane of {over:0.#}.");
        if (Math.Abs(face - over) > 4)
            Failures.Add($"{when}: with the device table scrolled the Devices tab is {face:0.#} on a pane of {over:0.#}; it takes the list's scroll shade.");
        Save(window, shots, "title-tabs-devices-scrolled-" + when.Replace(' ', '-').Replace("%", ""));
        while (viewer.VerticalOffset > 0.5 && down-- > -20) AppDoors.Wheel(viewer, 1);
        Pump(300);
    }

    private static Rect Bounds(FrameworkElement element, Visual root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    private static void Save(MainWindow window, string? folder, string name) =>
        RealAppHost.Save(RealAppHost.Capture(window), folder, name);

    // 98SE's theme and language menus take KillerShell's rows: 4 px above and below each label and a
    // 4 px gap to the next row (Themes/App/98SE.xaml), not the family's packed 1 px rows. Each menu is
    // opened from its own rail button and pictured as its own popup.
    private static void MenuRows98(MainWindow window, string? shots)
    {
        foreach (var name in new[] { "theme", "language" })
        {
            var menu = name == "theme" ? AppDoors.ThemeMenu(window) : AppDoors.LanguageMenu(window);
            Pump(400);
            var rows = name == "theme"
                ? ((Panel)window.FindName("ThemeRadios")).Children.OfType<RadioButton>().ToArray()
                : AppDoors.Descendants(menu).OfType<StackPanel>().First(p => p.Children.OfType<RadioButton>().Any()).Children.OfType<RadioButton>().ToArray();
            for (int i = 0; i + 1 < rows.Length; i++)
            {
                var row = Bounds(rows[i], menu);
                double gap = Bounds(rows[i + 1], menu).Top - row.Bottom;
                if (Math.Abs(gap - 4) > 0.5) Failures.Add($"98SE {name} menu: row {i} has a {gap:0.#} px gap to the next, not 4.");
            }
            var pad = (Thickness)rows[0].FindResource("ThemeRadioPadding");
            if (name == "theme" && (pad.Top != 4 || pad.Bottom != 4)) Failures.Add($"98SE theme menu: rows pad {pad.Top}/{pad.Bottom}, not 4/4.");
            Console.WriteLine($"98SE {name} menu: {rows.Length} rows, opacity {menu.Opacity:0.##}.");
            RealAppHost.Save(RealAppHost.Capture(menu), shots, $"title-tabs-98se-{name}-menu");
            AppDoors.Close(menu);
        }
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
