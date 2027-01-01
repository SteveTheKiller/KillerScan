using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Shell;
using KillerScan.Services;

/// <summary>
/// Trash Polka paints its ink on every surface it reaches: each workspace view, the active tab joined to the page,
/// the About and shortcut cards, and the dialogs. The app starts for real (RealAppHost, --demo on a fresh profile)
/// and is worked only through its own doors (AppDoors): the theme menu and its accent pills, the view tabs, the tab
/// row keys, the app size keys and wheel, F1, F12, Ctrl+H and the keys that open each dialog. Every picture is
/// RealAppHost.Capture of the main window or a dialog it opened.
///
/// Each surface is measured twice, with the ink on and with the ThemeMotif resource switched off. The second frame
/// is a STAND-IN for measuring only: no setting turns the motif off, so the resource is overridden for that one
/// frame, restored at once, and no picture is kept of it. The two frames must differ across the surface; a view
/// that covers the pane with a flat fill renders the same both ways. The active tab must carry the page's own ink at
/// the same pixels (compared against the other tab row's capture, where that spot is open page), and the bottom tab
/// must meet the page with no seam: the page rows just above the join and the tab rows just below it average within
/// 10 levels of luma, the KillerShell seam rule. Set KS_SURFACE_SHOTS to a folder to keep every inked capture.
/// </summary>
internal static class TrashPolkaSurfaceTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static string? _shots;
    private static readonly List<string> Failures = [];
    private static MainWindow _window = null!;
    private static double _dpi = 1;

    internal static void Run(MainWindow window)
    {
        _window = window;
        _shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        if (_shots is { Length: > 0 }) Directory.CreateDirectory(_shots); else _shots = null;
        AppDoors.Theme(window, Theme.TrashPolka);
        AppDoors.Accent(window, Accent.Teal);
        Require(Application.Current.TryFindResource("ThemeMotif") is true, "Trash Polka turns the motif on.");
        window.Width = 1200;
        window.Height = 800;
        Pump(800);
        _dpi = VisualTreeHelper.GetDpi(window).DpiScaleX;
        // The tabs above the page sit in their own row here, under the title bar: the title bar's own tabs are the
        // title-tabs suite's. The window card's tile turns them off, as a person does; it only applies to tabs on top.
        TabRow(window, bottom: false);
        TabsInTitle(window, on: false);

        var scan = (FrameworkElement)Field(window, "_scanWorkspace")!;
        var grid = (DataGrid)scan.FindName("ResultsGrid");
        AppDoors.Tab(window, "scan");
        Pump(400);
        Require(grid.Items.Count >= 2, $"The demo scan shows {grid.Items.Count} devices; --demo opens on its sample network.");

        var pane = (FrameworkElement)window.FindName("DevicesPane");
        var tabs = (System.Collections.IDictionary)Field(window, "_viewTabs")!;
        var views = new (string Name, string Tab)[] { ("devices", "scan"), ("services", "services"), ("topology", "topology"), ("watch", "watch"), ("terminal", "terminal") };
        // Both tab rows, at 100% and at a fractional app size: the active tab's ink has to run into the page above it and
        // below it however big the app is.
        foreach (var (bottom, scale) in new[] { (true, 1.0), (false, 1.0), (true, 1.24), (false, 1.24) })
        {
            TabRow(window, bottom);
            // A focused terminal keeps Ctrl+Shift+0 and its neighbors for the shell, so the size is set from the Scan tab.
            AppDoors.Tab(window, "scan");
            AppDoors.AppSize(window, scale);
            Pump(400);
            string place = (bottom ? "bottom" : "top") + (scale == 1.0 ? "" : "-" + (int)Math.Round(scale * 100));
            // The strip tucks 1px under the pane on whole device rows and one stroke more off them, so the pane's border
            // can't show as a line under the active tab (KillerUI TabTuck).
            var band = (FrameworkElement)Field(window, "_viewTabBand")!;
            var stroke = ((Border)pane).BorderThickness;
            double tuck = bottom ? -band.Margin.Top : -band.Margin.Bottom;
            double want = 1 + (scale == 1.0 ? 0 : bottom ? stroke.Bottom : stroke.Top);
            Console.WriteLine($"tuck-{place}: {tuck:0.##} under the pane, want {want:0.##}.");
            if (Math.Abs(tuck - want) > 0.001) Failures.Add($"tuck-{place}: the strip tucks {tuck:0.##} under the pane, want {want:0.##}.");
            // A wide window doesn't stretch the tabs past 200 each; the strip stops and the band runs on past it.
            foreach (FrameworkElement each in tabs.Values)
            {
                Console.WriteLine($"tab-width-{place}: {each.Tag} is {each.ActualWidth:0.##} wide, the band {band.ActualWidth:0.##}.");
                if (each.ActualWidth > 200.5) Failures.Add($"tab-width-{place}: {each.Tag} stretches to {each.ActualWidth:0.##}, past the 200 cap.");
            }
            foreach (var view in views)
            {
                AppDoors.Tab(window, view.Tab);
                Pump(700);
                var tab = (FrameworkElement)tabs[view.Tab]!;
                CheckPane(pane, tab, view.Name + "-" + place);
            }
        }
        AppDoors.Tab(window, "scan");
        AppDoors.AppSize(window, 1.0);
        Pump(400);
        CheckTabsCarryThePage();
        CheckSeams();

        // The tables and the terminal are working screens: their ink sits at screen strength (ScreenOpacity, about half
        // the pane's), well under the topology page's, so every row stays readable. The same stretch of the same pinned
        // piece is compared, so only the strength differs. A terminal whose own ink went missing shows the page's full
        // ink under it and fails here too.
        if (InkMeans.TryGetValue("topology-top", out double page))
            foreach (var screen in new[] { "devices-top", "services-top", "devices-bottom", "services-bottom",
                         "terminal-top", "terminal-bottom", "terminal-top-124", "terminal-bottom-124" })
                if (InkMeans.TryGetValue(screen, out double ink))
                {
                    Console.WriteLine($"{screen}: screen ink {ink:F2} against the topology page's {page:F2}, ratio {ink / page:F2}.");
                    if (ink > page * 0.75) Failures.Add($"{screen}: the screen carries the page's full ink ({ink:F2} against {page:F2}), so its rows are hard to read.");
                }

        CheckWatchCards(window);
        CheckSelectedRow(window, grid);

        // History: Ctrl+H opens the panel on the newest saved run from the demo scan, shown in its own workspace.
        AppDoors.Key(window, Key.H, ModifierKeys.Control);
        Pump(500);
        var list = (ListBox)window.FindName("HistoryList");
        if (list.Items.Count > 0)
        {
            if (list.SelectedItem == null) AppDoors.SelectRow(list, list.Items.OfType<KillerScan.Services.ScanHistoryEntry>().TakeWhile(entry => entry.IsSpeedTest).Count());
            Pump(700);
            CheckPane(pane, null, "history");
        }
        else Failures.Add("history: the demo scan left no saved run to show.");
        AppDoors.Key(window, Key.H, ModifierKeys.Control);
        Pump(400);

        CheckOverlay(window, "AboutOverlay", Key.F12, "about");
        CheckOverlay(window, "ShortcutsOverlay", Key.F1, "shortcuts");

        // The dialogs, each from the door a person uses: F2 on a device renames it, Ctrl+E exports the table,
        // Delete on a Location asks first, the terminal card's Font row and Ctrl+, for App Settings.
        AppDoors.Tab(window, "scan");
        AppDoors.SelectRow(grid, 0);
        AppDoors.Focus(grid);
        AppDoors.Dialog<InputDialog>(() => AppDoors.Key(window, Key.F2), d => CheckDialog(d, "input-dialog"));
        AppDoors.Focus(grid);
        AppDoors.Dialog<FileDialog>(() => AppDoors.Key(window, Key.E, ModifierKeys.Control), d => CheckDialog(d, "file-dialog"));
        AppDoors.Key(window, Key.P, ModifierKeys.Control | ModifierKeys.Shift);
        var locations = (ListBox)window.FindName("LocationsList");
        if (locations.Items.Count == 0) Failures.Add("confirm-dialog: the Locations list is empty, so Delete has nothing to ask about.");
        else
        {
            if (locations.SelectedItem == null) AppDoors.SelectRow(locations, 0);
            AppDoors.Focus(locations);
            AppDoors.Dialog<ConfirmDialog>(() => AppDoors.Key(window, Key.Delete), d => CheckDialog(d, "confirm-dialog"));
        }
        AppDoors.Tab(window, "terminal");
        Pump(500);
        var terminal = AppDoors.Descendants(window).OfType<KillerScan.Terminal.TerminalControl>().First(t => t.IsVisible);
        AppDoors.Focus(terminal);
        AppDoors.Key(window, Key.Apps);
        var card = AppDoors.OpenMenus().LastOrDefault() ?? throw new InvalidOperationException("The Menu key opened no terminal card.");
        // Font starts in the card's Hidden drawer, so it comes out onto the card first.
        string L(string key) => window.TryFindResource(key) as string ?? key;
        var font = AppDoors.TileFromDrawer(card, "Font", L("Str_Term_Font"), L("Str_Card_EditDone"), L("Str_Card_Customize"));
        AppDoors.Dialog<TerminalFontDialog>(() => AppDoors.Click(font), d => CheckDialog(d, "terminal-font-dialog"));
        if (card.IsOpen) AppDoors.Close(card);
        AppDoors.Tab(window, "scan");
        AppDoors.Dialog<AppSettingsDialog>(() => AppDoors.Key(window, Key.OemComma, ModifierKeys.Control), d => CheckDialog(d, "app-settings-dialog"));

        if (Failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: Trash Polka ink on five views with both tab rows at 100% and 124%, screen-strength tables and terminal, Keep Alive cards, selected rows in every accent, History, About, shortcuts and five dialogs.");
    }

    /// <summary>Alt+Shift+Down puts the tabs under the page and Alt+Shift+Up above it, as the shortcut list says.</summary>
    private static void TabRow(MainWindow window, bool bottom)
    {
        AppDoors.Key(window, bottom ? Key.Down : Key.Up, ModifierKeys.Alt | ModifierKeys.Shift);
        Pump(300);
        if (Field(window, "_tabsAtBottom") is bool at && at != bottom)
            throw new InvalidOperationException($"Alt+Shift+{(bottom ? "Down" : "Up")} left the tabs {(at ? "at the bottom" : "on top")}.");
    }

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

    private static void CheckPane(FrameworkElement pane, FrameworkElement? tab, string name)
    {
        // The marker stroke fills the open tab and covers its ink, so the two pictures are of the tab under it.
        var stroke = tab is null ? null : AppDoors.Descendants(tab).OfType<KillerFamily.Theming.MarkerBack>().Single();
        if (stroke != null) stroke.Opacity = 0;
        var (on, off) = RenderBoth(_window, name);
        if (stroke != null) stroke.Opacity = 1;
        Captures[name] = (on, off);
        var bounds = Bounds(pane);
        var inner = Inset(bounds, 16);
        var (mean, changed) = Difference(on, off, inner);
        Console.WriteLine($"{name}: pane mean diff {mean:F2}, {changed:P0} of pixels changed.");
        if (mean < 1.0 || changed < 0.25) Failures.Add($"{name}: the pane renders flat, mean diff {mean:F2}, {changed:P0} changed.");
        // A fixed stretch in the lower middle of the pane, clear of headers and toolbars, for the strength comparison.
        // The demo network is random per launch, so the topology's device cards (dark faces without ink) land in that
        // stretch in different numbers each run; only the open page between them is the page's ink.
        var nodes = AppDoors.Descendants(pane).OfType<KillerScan.Controls.TopologyNode>().Where(n => n.IsVisible)
            .Select(n => { var r = Bounds(n); r.Inflate(2, 2); return r; }).ToList();
        InkMeans[name] = Difference(on, off, new Rect(bounds.X + bounds.Width * 0.3, bounds.Y + bounds.Height * 0.45,
            bounds.Width * 0.4, bounds.Height * 0.3), nodes).Mean;
        if (tab is null) return;
        var tabBounds = Bounds(tab);
        bool top = tabBounds.Bottom < bounds.Top + bounds.Height / 2;
        // Keep Alive cards are dark bars of their own over the page, so the join is only measured where the page runs.
        Cards = !name.StartsWith("watch") ? [] : AppDoors.Descendants(_window).OfType<Border>()
            .Where(b => b.IsVisible && b.Width == 264 && ThemeMotif.GetPart(b) == MotifPart.Popup)
            .Select(Bounds).ToList();
        Frames[name] = new Frame(Pixels(on), Pixels(off), on.PixelWidth, tabBounds, AccentBounds(tab), Cards.ToList(),
            OnHeader: top && (string)tab.Tag is "scan" or "services");
        if (top)
        {
            CheckTopJoin(on, off, tab, tabBounds, name);
            return;
        }
        // The ink is faint in places, so the tab only has to carry some; the seam rule below checks it matches the page.
        var (tabMean, tabChanged) = Difference(on, off, Inset(tabBounds, 6));
        Console.WriteLine($"{name}: tab mean diff {tabMean:F2}, {tabChanged:P0} changed.");
        if (tabMean < 0.1) Failures.Add($"{name}: the active tab renders flat against an inked page.");
        // The join: the tab's top edge (it overlaps the pane by two DIPs) against the page above it. A table row's
        // stripe can end on the join in both renders, so the plain render's step is taken off and only the ink's
        // own step is left: a flat tab under an inked page leaves the whole ink brightness as a step.
        int seam = (int)Math.Round(tabBounds.Top);
        int left = (int)Math.Ceiling(tabBounds.Left) + 8, right = (int)Math.Floor(tabBounds.Right) - 8;
        // KillerPDF's accent line crosses the tab's foot as a solid 2px bar (WorkspaceTabs.cs). It carries no ink by
        // design, so over a heavily inked page it read as a seam; the tab's rows are taken from just past it.
        int below = seam + 2;
        var accent = AppDoors.Descendants(tab).OfType<Border>().FirstOrDefault(b => b.IsVisible && b.Height == 2 && Panel.GetZIndex(b) == 7);
        if (accent != null) below = Math.Max(below, (int)Math.Ceiling(Bounds(accent).Bottom));
        // A Keep Alive card standing on the seam is its own dark bar, not the page, so its columns are left out of both
        // sides, as the continuity check leaves them out.
        var here = Cards;
        bool Under(List<Rect> cards, int x) => cards.Any(c => x >= c.Left - 1 && x <= c.Right + 1 && seam - 3 <= c.Bottom + 1 && below + 1 >= c.Top - 1);
        bool OnCard(int x) => Under(here, x);
        if (Enumerable.Range(left, Math.Max(0, right - left)).All(OnCard))
        {
            Console.WriteLine($"{name}: a Keep Alive card covers the whole seam, no page to step from.");
            return;
        }
        double Step(BitmapSource image, List<Rect> cards)
        {
            bool Skip(int x) => Under(cards, x);
            return (RowLuma(image, seam - 3, left, right, Skip) + RowLuma(image, seam - 2, left, right, Skip)) / 2
                - (RowLuma(image, below, left, right, Skip) + RowLuma(image, below + 1, left, right, Skip)) / 2;
        }
        double inked = Step(on, here), plain = Step(off, here), inkStep = inked - plain;
        var profile = Enumerable.Range(seam - 5, 11).Select(y => $"{y - seam:+0;-0;0}:{RowLuma(on, y, left, right, OnCard) - RowLuma(off, y, left, right, OnCard):F1}");
        Console.WriteLine($"{name}: seam step inked {inked:F2} plain {plain:F2} ink {inkStep:F2}; ink rows {string.Join(" ", profile)}");
        Seams[name] = (inkStep, Step);
    }

    // The bottom tabs' join measurements, judged once every view is captured: the art's own strokes cross the join in
    // places (a hex ring's foot at some app sizes), so the page's ink step at those same rows, read from the same view
    // with the tabs on top where no tab stands there, is taken off. A flat or missing tab ink still leaves its whole step.
    // Keep Alive cards stand in other places in the two views, so a column with a card at the join in either one is left out of both.
    private static readonly Dictionary<string, (double InkStep, Func<BitmapSource, List<Rect>, double> Step)> Seams = [];
    private static readonly Dictionary<string, (BitmapSource On, BitmapSource Off)> Captures = [];

    private static void CheckSeams()
    {
        foreach (var entry in Seams)
        {
            string name = entry.Key;
            var seam = entry.Value;
            double step = seam.InkStep;
            string top = name.Replace("-bottom", "-top");
            if (Captures.TryGetValue(top, out var page))
            {
                List<Rect> cards = [.. Frames[name].Cards, .. Frames[top].Cards];
                double own = seam.Step(page.On, cards) - seam.Step(page.Off, cards);
                // With a card over the whole spot in the other view nothing tells a stroke that ends at the join from a seam.
                if (double.IsNaN(own))
                {
                    Console.WriteLine($"{name}: Keep Alive cards cover the page to compare the join with, the ink steps {step:F1}.");
                    continue;
                }
                var tab = Captures[name];
                step = seam.Step(tab.On, cards) - seam.Step(tab.Off, cards) - own;
                Console.WriteLine($"{name}: the page's own ink step at the join is {own:F2}, the tab's leaves {step:F2}.");
            }
            // A tab that carries the page's ink leaves less than 2. One without any leaves as little as 3.5 where the art is faint.
            if (Math.Abs(step) >= 3) Failures.Add($"{name}: seam between tab and page, the ink steps {step:F1} luma at the join.");
        }
    }

    private static readonly Dictionary<string, double> InkMeans = [];
    private static List<Rect> Cards = [];

    // A tab above a page is a part of it, so it carries the page's ink, also over the headings of a table.
    private static void CheckTopJoin(BitmapSource on, BitmapSource off, FrameworkElement tab, Rect tabBounds, string name)
    {
        var (tabMean, _) = Difference(on, off, Inset(tabBounds, 6));
        Console.WriteLine($"{name}: tab mean diff {tabMean:F2}.");
        if (tabMean < 0.1) Failures.Add($"{name}: the active tab renders flat against an inked page.");
    }

    private sealed class Frame(byte[] on, byte[] off, int width, Rect tab, Rect? accent, List<Rect> cards, bool OnHeader)
    {
        public byte[] On { get; } = on;
        public byte[] Off { get; } = off;
        public int Width { get; } = width;
        public Rect Tab { get; } = tab;
        public Rect? Accent { get; } = accent;
        public List<Rect> Cards { get; } = cards;
        public bool OnHeader { get; } = OnHeader;
    }
    private static readonly Dictionary<string, Frame> Frames = [];

    /// <summary>
    /// The ink has to be ONE image through the join: the tab paints the page's own pinned piece, so the tab's ink is the
    /// ink the page shows at those same pixels. The piece is pinned to the window and every view is captured with the
    /// tabs below and above it at the same size, so the spot a bottom tab covers is open page in the top-tab capture and
    /// the other way round. Only the ink is compared (each capture minus its plain render), so text, stripes and faces
    /// cancel. A tab painting its own copy, a shifted one or a weaker one differs everywhere; a step measured across the
    /// join could not tell that from a strong stroke in the art that happens to cross it.
    /// </summary>
    private static void CheckTabsCarryThePage()
    {
        foreach (var pair in Frames)
        {
            string name = pair.Key;
            string other = name.Contains("-bottom") ? name.Replace("-bottom", "-top") : name.Replace("-top", "-bottom");
            // With the tabs below, a table's headings lie where its tab stands with the tabs on top.
            if (pair.Value.OnHeader || !Frames.TryGetValue(other, out var page)) continue;
            var tab = pair.Value;
            var area = Inset(tab.Tab, 6);
            double Luma(byte[] on, byte[] off, int i) =>
                0.0722 * (on[i] - off[i]) + 0.7152 * (on[i + 1] - off[i + 1]) + 0.2126 * (on[i + 2] - off[i + 2]);
            // The accent line carries no ink by design, and a Keep Alive card is its own dark bar, not the page.
            bool Skip(int x, int y) =>
                tab.Accent is { } line && y >= Math.Floor(line.Top) - 1 && y <= Math.Ceiling(line.Bottom) + 1
                || tab.Cards.Concat(page.Cards).Any(c => c.Contains(x, y));
            double apart = 0, ink = 0; int count = 0;
            for (int y = (int)Math.Ceiling(area.Top); y < (int)Math.Floor(area.Bottom); y++)
                for (int x = (int)Math.Ceiling(area.Left); x < (int)Math.Floor(area.Right); x++)
                {
                    if (Skip(x, y)) continue;
                    int i = (y * tab.Width + x) * 4;
                    double mine = Luma(tab.On, tab.Off, i), theirs = Luma(page.On, page.Off, i);
                    apart += Math.Abs(mine - theirs);
                    ink += Math.Abs(theirs);
                    count++;
                }
            if (count < 500) { Console.WriteLine($"{name}: too little open page under the tab to compare ({count} pixels)."); continue; }
            apart /= count; ink /= count;
            Console.WriteLine($"{name}: the tab's ink is {apart:F2} from the page's at the same pixels, the page's ink {ink:F2}.");
            if (ink >= 1 && apart > ink * 0.35 + 1)
                Failures.Add($"{name}: the tab does not carry the page's ink ({apart:F2} apart against the page's {ink:F2}).");
        }
    }

    /// <summary>The active tab's accent line (WorkspaceTabs.cs: 2px, ZIndex 7), which hangs past the seam over the page's
    /// first rows. It carries no ink by design, so the join's sample rows have to stay clear of it.</summary>
    private static Rect? AccentBounds(FrameworkElement tab) =>
        AppDoors.Descendants(tab).OfType<Border>().FirstOrDefault(b => b.IsVisible && b.Height == 2 && Panel.GetZIndex(b) == 7) is { } line
            ? Bounds(line) : null;

    // The Keep Alive cards are dark bars over the page, like KillerPDF's annotation bars: the menu face carrying the popup
    // piece. Inside a card the typical pixel is well darker than the Topology page's at the same spot, and the face is
    // inked, not a flat fill.
    private static void CheckWatchCards(MainWindow window)
    {
        TabRow(window, bottom: false);
        AppDoors.Tab(window, "watch");
        Pump(900);
        var card = AppDoors.Descendants(window).OfType<Border>().FirstOrDefault(b => b.IsVisible && b.Width == 264 && ThemeMotif.GetPart(b) == MotifPart.Popup);
        if (card is null) { Failures.Add("watch cards: no Keep Alive card on screen."); return; }
        var area = Inset(Bounds(card), 10);
        var (watchOn, _) = RenderBoth(window, "watch-cards");
        double inCard = FaceLuma(watchOn, area);
        bool inked = card.Background is DrawingBrush;
        AppDoors.Tab(window, "topology");
        Pump(900);
        var (pageOn, _) = RenderBoth(window, "watch-cards-page");
        double page = FaceLuma(pageOn, area);
        Console.WriteLine($"watch cards: card face luma {inCard:F1} against the page's {page:F1} at the same spot, inked {inked}.");
        if (inCard > page * 0.65) Failures.Add($"watch cards: the cards are not darker than the page ({inCard:F1} against {page:F1}).");
        if (!inked) Failures.Add("watch cards: the card face is a flat fill without the ink.");
    }

    // The lower quartile, not the median: a card's light text and row stripes lift its median by how many rows the demo
    // data gives it, while the face between them is the part that has to read darker than the page.
    private static double FaceLuma(BitmapSource image, Rect area)
    {
        var p = Pixels(image);
        var values = new List<double>();
        for (int y = Math.Max(0, (int)area.Top); y < Math.Min(image.PixelHeight, (int)area.Bottom); y++)
            for (int x = Math.Max(0, (int)area.Left); x < Math.Min(image.PixelWidth, (int)area.Right); x++)
            {
                int i = (y * image.PixelWidth + x) * 4;
                values.Add(0.0722 * p[i] + 0.7152 * p[i + 1] + 0.2126 * p[i + 2]);
            }
        values.Sort();
        return values.Count == 0 ? double.NaN : values[values.Count / 4];
    }

    // A selected Devices row: every cell's text against the row behind it, read off the capture, at 4.5:1 or better,
    // in every accent picked from the theme menu's strip.
    private static void CheckSelectedRow(MainWindow window, DataGrid grid)
    {
        TabRow(window, bottom: false);
        AppDoors.Tab(window, "scan");
        Pump(500);
        if (grid.Items.Count < 2) { Failures.Add("selected row: the demo scan left fewer than two rows."); return; }
        foreach (Accent accent in Enum.GetValues(typeof(Accent)))
        {
            AppDoors.Accent(window, accent);
            Pump(400);
            AppDoors.SelectRow(grid, 1);
            Pump(200);
            if (grid.ItemContainerGenerator.ContainerFromIndex(1) is not DataGridRow row) { Failures.Add($"selected row {accent}: no row container."); continue; }
            CheckSelectedCells(row, accent.ToString());
        }
        AppDoors.Accent(window, Accent.Teal);
        Pump(300);
    }

    private static void CheckSelectedCells(DataGridRow row, string accent)
    {
        var image = RealAppHost.Capture(_window);
        RealAppHost.Save(image, _shots, "selected-row-" + accent);
        var pixels = Pixels(image);
        int column = 0;
        foreach (var cell in AppDoors.Descendants(row).OfType<DataGridCell>())
        {
            column++;
            var r = Bounds(cell);
            if (r.Width < 12 || r.Height < 8) continue;
            if (!AppDoors.Descendants(cell).OfType<TextBlock>().Any(words => words.Text.Length > 0)) continue;
            var colors = new List<(int R, int G, int B)>();
            for (int y = (int)r.Top + 1; y < (int)r.Bottom - 1; y++)
                for (int x = (int)r.Left + 1; x < (int)r.Right - 1; x++)
                {
                    int i = (y * image.PixelWidth + x) * 4;
                    colors.Add((pixels[i + 2], pixels[i + 1], pixels[i]));
                }
            var bg = colors.GroupBy(c => c).OrderByDescending(g => g.Count()).First().Key;
            int Dist((int R, int G, int B) c) => Math.Abs(c.R - bg.R) + Math.Abs(c.G - bg.G) + Math.Abs(c.B - bg.B);
            var text = colors.Where(c => Dist(c) > 40).OrderByDescending(Dist).ToList();
            if (text.Count < 15) continue;
            // Only the letters' own pixels: the row is a gradient, so its other end is a good way off the background too.
            var core = text.Take(8).ToList();
            var ink = ((int)core.Average(c => c.R), (int)core.Average(c => c.G), (int)core.Average(c => c.B));
            double ratio = Contrast(ink, bg);
            Console.WriteLine($"selected row {accent}: column {column} text #{ink.Item1:X2}{ink.Item2:X2}{ink.Item3:X2} on #{bg.R:X2}{bg.G:X2}{bg.B:X2}, {ratio:F2}:1.");
            if (ratio < 4.5) Failures.Add($"selected row {accent}: column {column} text #{ink.Item1:X2}{ink.Item2:X2}{ink.Item3:X2} on #{bg.R:X2}{bg.G:X2}{bg.B:X2} is {ratio:F2}:1, under 4.5:1.");
        }
    }

    private static double Contrast((int R, int G, int B) a, (int R, int G, int B) b)
    {
        static double Channel(int v) { double c = v / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        static double Luminance((int R, int G, int B) c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    // F12 and F1 open the About card and the shortcut list; the same key puts each away again.
    private static void CheckOverlay(MainWindow window, string overlayName, Key key, string name)
    {
        var overlay = (FrameworkElement)window.FindName(overlayName);
        AppDoors.Key(window, key);
        Pump(900);
        try
        {
            if (overlay.Visibility != Visibility.Visible) { Failures.Add($"{name}: {key} did not open {overlayName}."); return; }
            var card = AppDoors.Descendants(overlay).OfType<Border>().FirstOrDefault(b => ThemeMotif.GetPart(b) == MotifPart.Split);
            if (card is null) { Failures.Add($"{name}: no inked card under {overlayName}."); return; }
            var (on, off) = RenderBoth(window, name);
            var bounds = Bounds(card);
            // About's info panel stays plain, as KillerPDF's does, so its card is measured across the header band.
            if (name == "about")
            {
                // The info panel sits 8px inside the card's border on the left and the right, with an 18px chin
                // under it, as KillerPDF's About.
                var info = (FrameworkElement)window.FindName("AboutInfoGrid");
                var inside = (FrameworkElement)card.Child;
                var panel = info.TransformToAncestor(inside).TransformBounds(new Rect(info.RenderSize));
                double left = panel.Left, right = inside.ActualWidth - panel.Right, foot = inside.ActualHeight - panel.Bottom;
                Console.WriteLine($"about: info panel gaps left {left:F1}, right {right:F1}, foot {foot:F1}.");
                foreach (var (side, gap, want) in new[] { ("left", left, 8.0), ("right", right, 8.0), ("foot", foot, 18.0) })
                    if (Math.Abs(gap - want) > 0.5) Failures.Add($"about: the info panel sits {gap:F1}px from the card's {side} edge, not {want}px.");
                bounds = new Rect(bounds.X, bounds.Y, bounds.Width, Math.Min(bounds.Height, 90 * _dpi));
            }
            var (mean, changed) = Difference(on, off, Inset(bounds, 8));
            Console.WriteLine($"{name}: card mean diff {mean:F2}, {changed:P0} changed.");
            // The ink is laid out for the screen, so its size decides how much of it falls on a card this small. A flat one has none.
            if (mean < 0.5 || changed < 0.05) Failures.Add($"{name}: the card renders flat, mean diff {mean:F2}.");
        }
        finally
        {
            if (overlay.Visibility == Visibility.Visible) AppDoors.Key(window, key);
            Pump(600);
        }
    }

    private static void CheckDialog(Window dialog, string name)
    {
        Pump(400);
        var (on, off) = RenderBoth(dialog, name);
        var (mean, changed) = Difference(on, off, Inset(new Rect(0, 0, on.PixelWidth, on.PixelHeight), 4));
        Console.WriteLine($"{name}: mean diff {mean:F2}, {changed:P0} changed.");
        if (mean < 0.5 || changed < 0.25) Failures.Add($"{name}: the dialog renders flat, mean diff {mean:F2}.");
    }

    // The same surface with the ink and without it. The ink frame is the real capture. The plain frame is the
    // STAND-IN described above: the app-level override switches the motif off, Retune repaints, the frame is
    // measured and the override comes straight back off. No picture is kept of that frame.
    private static (BitmapSource On, BitmapSource Off) RenderBoth(Window shown, string name)
    {
        var on = RealAppHost.Capture(shown);
        Application.Current.Resources["ThemeMotif"] = false;
        try
        {
            ThemeMotif.Retune();
            Invalidate(shown);
            Pump(300);
            var off = RealAppHost.Capture(shown);
            RealAppHost.Save(on, _shots, name + "-ink");
            return (on, off);
        }
        finally
        {
            Application.Current.Resources.Remove("ThemeMotif");
            ThemeMotif.Retune();
            Invalidate(shown);
            Pump(500);
        }
    }

    private static void Invalidate(DependencyObject node)
    {
        if (node is UIElement element) element.InvalidateVisual();
        int count = VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++) Invalidate(VisualTreeHelper.GetChild(node, i));
    }

    /// <summary>An element's box in the main window's capture, in its pixels.</summary>
    private static Rect Bounds(FrameworkElement element)
    {
        var r = element.TransformToAncestor(_window).TransformBounds(new Rect(element.RenderSize));
        return new Rect(r.X * _dpi, r.Y * _dpi, r.Width * _dpi, r.Height * _dpi);
    }

    private static byte[] Pixels(BitmapSource image)
    {
        var bytes = new byte[image.PixelWidth * image.PixelHeight * 4];
        image.CopyPixels(bytes, image.PixelWidth * 4, 0);
        return bytes;
    }

    // Mean absolute channel difference and the share of pixels that moved more than two levels, inside the rect.
    private static (double Mean, double Changed) Difference(BitmapSource a, BitmapSource b, Rect area, IReadOnlyList<Rect>? skip = null)
    {
        var pa = Pixels(a); var pb = Pixels(b);
        int x0 = Math.Max(0, (int)area.Left), y0 = Math.Max(0, (int)area.Top);
        int x1 = Math.Min(a.PixelWidth, (int)area.Right), y1 = Math.Min(a.PixelHeight, (int)area.Bottom);
        long total = 0, moved = 0, count = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                if (skip != null && skip.Any(r => r.Contains(x, y))) continue;
                int i = (y * a.PixelWidth + x) * 4;
                int d = Math.Abs(pa[i] - pb[i]) + Math.Abs(pa[i + 1] - pb[i + 1]) + Math.Abs(pa[i + 2] - pb[i + 2]);
                total += d; count++;
                if (d > 6) moved++;
            }
        return count == 0 ? (0, 0) : (total / (3.0 * count), moved / (double)count);
    }

    private static double RowLuma(BitmapSource image, int y, int left, int right, Func<int, bool>? skip = null)
    {
        if (y < 0 || y >= image.PixelHeight) return double.NaN;
        var row = new byte[image.PixelWidth * 4];
        image.CopyPixels(new Int32Rect(0, y, image.PixelWidth, 1), row, row.Length, 0);
        double sum = 0; int n = 0;
        for (int x = Math.Max(0, left); x < Math.Min(image.PixelWidth, right); x++)
        {
            if (skip?.Invoke(x) == true) continue;
            sum += 0.0722 * row[x * 4] + 0.7152 * row[x * 4 + 1] + 0.2126 * row[x * 4 + 2];
            n++;
        }
        return n == 0 ? double.NaN : sum / n;
    }

    private static Rect Inset(Rect r, double by) =>
        r.Width > by * 2 && r.Height > by * 2 ? new Rect(r.X + by, r.Y + by, r.Width - by * 2, r.Height - by * 2) : r;

    private static void Pump(int ms)
    {
        RealAppHost.Pump(ms);
        ThemeMotif.FinishComposes();
    }

    private static object? Field(object target, string name) =>
        target.GetType().GetField(name, Any)?.GetValue(target);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
