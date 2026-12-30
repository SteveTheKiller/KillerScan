using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// Topology. The layout math (TopologyGeometry) is checked window-free in the default list. Everything on screen is
/// checked on the real app (RealAppHost, --topology --demo): the Topology tab on the demo network, worked only through
/// its own doors. Those are the settings button and its card's tiles and flyout rows, a right press on the background
/// or a card, a click on a card, Space and Shift+arrows on a focused card, the wheel and Ctrl+wheel over the map, the
/// map's scroll bars (its scroll pattern), the theme menu and the app size keys. Pictures are RealAppHost.Capture of
/// the window or the open card. The picture exports are read from the workspace's own writers (BuildTopologySvg,
/// WriteTopologyRaster), because their tiles open a save dialog.
/// </summary>
internal static class TopologyTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type Geometry = typeof(ScanWorkspace).Assembly.GetType("KillerScan.Controls.TopologyGeometry", true)!;
    private static int _checks;
    private static MainWindow _window = null!;
    private static ScanWorkspace _workspace = null!;
    private static string _output = "";

    /// <summary>The layout math alone: no app, no window.</summary>
    public static Task RunGeometry()
    {
        CheckGeometry();
        Console.WriteLine("PASS: " + _checks + " topology geometry assertions.");
        return Task.CompletedTask;
    }

    private static void CheckGeometry()
    {
        double Wheel(double zoom, int delta) => (double)Geometry.GetMethod("WheelZoom", Static)!.Invoke(null, new object[] { zoom, delta })!;
        Require(Wheel(1, -120) < 1 && Wheel(1, 120) > 1, "Wheel direction controls zoom.");
        Require(Wheel(1, -12000) == 0.25 && Wheel(1, 12000) == 3, "Zoom is bounded at 25% and 300%.");
        Require(Wheel(1, 0) == 1 && Wheel(1, 60) < Wheel(1, 120), "Zero and partial wheel deltas work.");
        foreach (double zoom in new[] { 0.25, 0.75, 1, 2, 3 })
            foreach (double next in new[] { 0.25, 0.5, 1, 2, 3 })
                foreach (double pointer in new[] { 0.0, 35, 400 })
                {
                    double offset = Anchored(200.0, pointer, zoom, next);
                    Require(Math.Abs((200 + pointer) / zoom - (offset + pointer) / next) < 0.00001, "Anchoring preserves the world coordinate.");
                }
        foreach (int count in new[] { 0, 1, 2, 8, 28, 31, 64, 120 })
            foreach (Size viewport in new[] { new Size(320, 240), new Size(900, 500), new Size(1600, 900), new Size(500, 1000) })
                foreach (bool horizontal in new[] { false, true })
                {
                    var sizes = Enumerable.Range(0, count).Select(i => new Size(90 + i % 5 * 42, 40 + i % 3 * 12)).ToArray();
                    var reserved = new[] { new Rect(-63, -20, 126, 40), new Rect(-63, -116, 126, 40) };
                    object[] args = { sizes, reserved, viewport.Width, viewport.Height, 12.0, horizontal };
                    var points = (Point[])Geometry.GetMethod("Radial", Static)!.Invoke(null, args)!;
                    var repeat = (Point[])Geometry.GetMethod("Radial", Static)!.Invoke(null, args)!;
                    Require(points.SequenceEqual(repeat), "Radial layout is deterministic.");
                    var bounds = reserved.ToList();
                    for (int i = 0; i < count; i++)
                    {
                        var box = new Rect(points[i].X - sizes[i].Width / 2, points[i].Y - sizes[i].Height / 2, sizes[i].Width, sizes[i].Height);
                        Require(!double.IsNaN(box.X) && !double.IsInfinity(box.X), "Radial coordinates are finite.");
                        var padded = box;
                        padded.Inflate(11.9, 11.9);
                        Require(bounds.All(other => !padded.IntersectsWith(other)), "Varied box widths and heights keep clearance.");
                        bounds.Add(box);
                    }
                }
        // Ring: every count up to 160, both directions and three card shapes. No card touches another, the
        // network card or the gateway, local and DNS cards beside it, and a big network stays compact: 33
        // devices fit inside 1250 by 860 at 100% (one ring of them was over 2100 wide).
        foreach (Size card in new[] { new Size(126, 36), new Size(180, 30), new Size(100, 60) })
            foreach (bool horizontal in new[] { false, true })
                for (int count = 1; count <= 160; count++)
                {
                    const double Gap = 16;
                    var points = (Point[])Geometry.GetMethod("Ring", Static)!.Invoke(null, new object[] { count, card, Gap, horizontal })!;
                    Require(points.Length == count, "Ring places every device.");
                    Rect Box(Point p) => new(p.X - card.Width / 2, p.Y - card.Height / 2, card.Width, card.Height);
                    // The gateway sits a card's depth above (or left of) the network card, local and DNS a card's
                    // width across from it, as BuildTopology places them.
                    var placed = horizontal
                        ? new List<Rect> { Box(new Point()), Box(new Point(-(card.Width + 56), 0)),
                            Box(new Point(0, -(card.Height + 64))), Box(new Point(0, card.Height + 64)) }
                        : new List<Rect> { Box(new Point()), Box(new Point(0, -(card.Height + 56))),
                            Box(new Point(-(card.Width + 64), 0)), Box(new Point(card.Width + 64, 0)) };
                    foreach (var point in points)
                    {
                        var box = Box(point);
                        var padded = box;
                        padded.Inflate(1, 1);
                        Require(placed.All(other => !padded.IntersectsWith(other)),
                            "Ring cards never touch: " + count + " cards of " + card + (horizontal ? " left to right" : " top to bottom") + " at " + point + ".");
                        placed.Add(box);
                    }
                    if (count == 33 && card == new Size(126, 36))
                    {
                        var all = Rect.Empty;
                        foreach (var box in placed) all.Union(box);
                        Require(all.Width <= 1250 && all.Height <= 860, "33 devices on Ring stay compact: " + all.Size + ".");
                    }
                }
    }

    private static double Anchored(double offset, double pointer, double zoom, double next) =>
        (double)Geometry.GetMethod("AnchoredOffset", Static)!.Invoke(null, new object[] { offset, pointer, zoom, next })!;

    /// <summary>The Topology tab of the real app on its demo network (--topology --demo).</summary>
    internal static void Run(MainWindow window)
    {
        _window = window;
        _workspace = (ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", Instance)!.GetValue(window)!;
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        _output = shots is { Length: > 0 } ? shots : System.IO.Path.Combine(System.IO.Path.GetTempPath(), "KillerScan-topology-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_output);
        window.Width = 1200;
        window.Height = 780;
        RealAppHost.Pump(600);
        AppDoors.Theme(window, Theme.Black);
        AppDoors.Accent(window, Accent.Orange);
        AppDoors.Language(window, Locale.EnUS);
        AppDoors.Tab(window, "topology");
        Choose("Reset");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Section(string name, Action run) { clock.Restart(); run(); Console.WriteLine($"  {name}: {clock.Elapsed.TotalSeconds:0.0}s"); }
        Section("fit and pan", CheckFitAndPan);
        Section("card", CheckCard);
        Section("map", CheckMap);
        Section("zoom and pointer", CheckZoomAndPointer);
        Section("settings", CheckSettings);
        Section("layouts", CheckLayouts);
        Section("themes and sizes", CheckThemesAndSizes);
        Choose("Zoom", rowTag: 2.0);
        Choose("Reset");
        Require(Options["Pattern"] == "Hierarchy", "Reset restores the layout.");
        CheckFitted("after Reset from 200%");
        Console.WriteLine("PASS: " + _checks + " topology assertions on the real app's Topology tab.");
        Console.WriteLine("Topology shots: " + _output);
    }

    private static Canvas Canvas => (Canvas)_workspace.FindName("TopologyCanvas");
    private static ScrollViewer Scroll => (ScrollViewer)_workspace.FindName("TopologyScrollViewer");
    private static Button SettingsButton => (Button)_workspace.FindName("TopologyOrderButton");
    private static DataGrid Results => (DataGrid)_workspace.FindName("ResultsGrid");
    private static Dictionary<string, string> Options => (Dictionary<string, string>)Field("_topologyOptions");
    private static double Zoom => (double)Field("_topologyZoom");
    private static object Field(string name) => typeof(ScanWorkspace).GetField(name, Instance)!.GetValue(_workspace)!;
    private static List<TopologyNode> DeviceNodes => Canvas.Children.OfType<TopologyNode>().Where(n => n.Tag is NetworkDevice).ToList();

    /// <summary>The settings button beside the map, as a click opens it. Returns its card.</summary>
    private static ContextMenu OpenCard()
    {
        AppDoors.Click(SettingsButton);
        var card = SettingsButton.ContextMenu;
        var open = AppDoors.OpenMenus().ToList();
        Require(card.IsOpen && open.Count == 1 && ReferenceEquals(open[0], card),
            "The topology settings button opened its card, and only its card: card open " + card.IsOpen + ", open menus "
                + string.Join(", ", open.Select(m => m.PlacementTarget?.GetType().Name + "/" + m.Items.Count)) + ".");
        return card;
    }

    private static Button Tile(ContextMenu card, string id) =>
        AppDoors.CardTiles(card).FirstOrDefault(t => t.Tile.Id == id && t.Button.IsVisible).Button
            ?? throw new InvalidOperationException("The topology card has no " + id + " tile.");

    /// <summary>The small card a flyout tile opens beside the topology card.</summary>
    private static ContextMenu OpenFlyout(ContextMenu card, string id)
    {
        AppDoors.Click(Tile(card, id));
        return AppDoors.OpenMenus().LastOrDefault(menu => !ReferenceEquals(menu, card))
            ?? throw new InvalidOperationException("The " + id + " tile opened no card.");
    }

    private static void CloseAll()
    {
        foreach (var open in AppDoors.OpenMenus().Reverse().ToList()) AppDoors.Close(open);
        AppDoors.SettleMenus();
    }

    /// <summary>
    /// One choice on the topology card, the way a person makes it: open the card, then either click the tile, or
    /// click it and pick a row (rowTag) or a choice tile (choice) in the card it opens. Every card is shut afterwards.
    /// </summary>
    private static void Choose(string id, object? rowTag = null, string? choice = null)
    {
        var card = OpenCard();
        if (rowTag == null && choice == null) AppDoors.Click(Tile(card, id));
        else
        {
            var flyout = OpenFlyout(card, id);
            if (choice != null)
                AppDoors.Click(AppDoors.CardTiles(flyout).FirstOrDefault(t => t.Tile.Id == choice).Button
                    ?? throw new InvalidOperationException(id + " offers no " + choice + " tile."));
            else
                AppDoors.Click(AppDoors.Descendants(flyout).OfType<MenuItem>().FirstOrDefault(row => Equals(row.Tag, rowTag))
                    ?? throw new InvalidOperationException(id + " offers no " + rowTag + " row."));
        }
        CloseAll();
    }

    /// <summary>Every card's box where the pane shows it, in the pane's coordinates.</summary>
    private static Rect ShownCards()
    {
        Rect all = Rect.Empty;
        foreach (var node in Canvas.Children.OfType<TopologyNode>())
            all.Union(new Rect(node.TranslatePoint(new Point(), Scroll), node.TranslatePoint(new Point(node.Width, node.Height), Scroll)));
        return all;
    }

    // The map opens at 100%, its cards centred in the pane, with nothing to scroll to when they all fit.
    private static void CheckFitted(string when)
    {
        var pane = (FrameworkElement)_workspace.FindName("TopologyPane");
        Rect cards = ShownCards();
        double width = pane.ActualWidth, height = pane.ActualHeight;
        Require(Zoom == 1, "The map opens at 100% " + when + ", not " + Zoom.ToString("P0") + ".");
        Require((bool)Field("_topologyFits"), "The demo network fits the pane at 100% " + when + ": cards " + cards.Size + " in " + width + "x" + height + ".");
        bool inside = cards.Left >= -0.5 && cards.Top >= -0.5 && cards.Right <= width + 0.5 && cards.Bottom <= height + 0.5;
        bool centred = Math.Abs(cards.Left + cards.Width / 2 - width / 2) < 2 && Math.Abs(cards.Top + cards.Height / 2 - height / 2) < 2;
        Require(Scroll.ScrollableWidth < 0.5 && Scroll.ScrollableHeight < 0.5,
            "A map opened " + when + " with every card in view has nothing to scroll to: " + Scroll.ScrollableWidth + "x" + Scroll.ScrollableHeight + ".");
        var shift = (TranslateTransform)_workspace.FindName("TopologyPanShift");
        Require(inside && centred, "The map is centred in the pane " + when + ": cards at " + cards + " in a " + width + "x" + height
            + " pane, shift " + shift.X + "," + shift.Y + ", scroll " + Scroll.HorizontalOffset + "," + Scroll.VerticalOffset
            + ", canvas at " + Canvas.TranslatePoint(new Point(), Scroll) + " size " + Canvas.Width + "x" + Canvas.Height
            + ", host at " + ((UIElement)_workspace.FindName("TopologyZoomHost")).TranslatePoint(new Point(), Scroll) + ".");
    }

    private static void Pointer(UIElement on, RoutedEvent routed, Point at)
    {
        ScanWorkspace.PointerOverride = at;
        try
        {
            MouseEventArgs args = routed == Mouse.MouseMoveEvent
                ? new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = routed }
                : new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed };
            on.RaiseEvent(args);
        }
        finally { ScanWorkspace.PointerOverride = null; }
        RealAppHost.Pump(100);
    }

    // Opening the tab fits the map; a press on the background and a drag carry every card with the pointer, past the
    // scroll range too; a press on a card never pans; and Reset fits it again.
    private static void CheckFitAndPan()
    {
        CheckFitted("on opening the tab");
        Save(RealAppHost.Capture(_window), "Topology-fitted");
        var node = DeviceNodes.First();
        var scroll = Scroll;
        Point before = node.TranslatePoint(new Point(), scroll);
        var start = new Point(6, 6);
        Pointer(Canvas, Mouse.MouseDownEvent, start);
        Pointer(scroll, Mouse.MouseMoveEvent, start + new Vector(60, 25));
        Pointer(scroll, Mouse.MouseMoveEvent, start + new Vector(120, 50));
        Point after = node.TranslatePoint(new Point(), scroll);
        Require(Math.Abs(after.X - before.X - 120) < 1 && Math.Abs(after.Y - before.Y - 50) < 1,
            "A drag on the background carries the cards with the pointer by 120,50: " + before + " to " + after + ".");
        Pointer(scroll, Mouse.MouseUpEvent, start + new Vector(120, 50));
        Pointer(scroll, Mouse.MouseMoveEvent, start + new Vector(300, 200));
        Require((node.TranslatePoint(new Point(), scroll) - after).Length < 0.5, "Letting go ends the pan.");
        Save(RealAppHost.Capture(_window), "Topology-panned");

        Rect cardBox = new(node.TranslatePoint(new Point(), scroll), new Size(node.Width * Zoom, node.Height * Zoom));
        Point onCard = new(cardBox.X + cardBox.Width / 2, cardBox.Y + cardBox.Height / 2);
        Pointer(node, Mouse.MouseDownEvent, onCard);
        Pointer(scroll, Mouse.MouseMoveEvent, onCard + new Vector(80, 40));
        Require(!(bool)Field("_topologyPanning"), "A press on a card never starts a pan.");
        Pointer(node, Mouse.MouseUpEvent, onCard + new Vector(80, 40));
        Choose("Reset");
        CheckFitted("after Reset from a pan");
    }

    // The settings card: what it offers, where it opens, and its picture.
    private static void CheckCard()
    {
        var card = OpenCard();
        Require(ReferenceEquals(card.PlacementTarget, SettingsButton) && card.PlacementRectangle.IsEmpty,
            "The settings button opens its card on itself.");
        // The card opens on two full rows; the rest start in its drawer and come out the way a person brings them out,
        // so the checks after this one find every tile on the card.
        string[] shown = ["Pattern", "Orientation", "NodeScale", "LinkStyle", "Links", "Reset"];
        var ids = AppDoors.CardTiles(card).Where(t => t.Button.IsVisible).Select(t => t.Tile.Id).ToList();
        Require(ids.Count == shown.Length && shown.All(ids.Contains),
            "Topology settings open on Pattern, Orientation, Box size, Line style, Links and Reset: " + string.Join(", ", ids) + ".");
        Save(RealAppHost.Capture(card), "TopologySettings-Default");
        string L(string key) => _window.TryFindResource(key) as string ?? key;
        foreach (var (id, caption) in new[]
        {
            ("OrderRole", L("Str_Topology_ByRole")), ("OrderType", L("Str_Topology_ByType")), ("OrderIp", L("Str_Topology_ByIp")),
            ("OrderVendor", L("Str_Topology_ByVendor")), ("Font", L("Str_Topology_Font")), ("FontSize", L("Str_Topology_FontSize")),
            ("Zoom", Zoom.ToString("P0")), ("Png", L("Str_Export_SnapPngAlpha")), ("Jpeg", L("Str_Export_SnapJpeg")),
            ("Svg", L("Str_Export_SnapSvg")),
        })
            AppDoors.TileFromDrawer(card, id, caption, L("Str_Card_EditDone"), L("Str_Card_Customize"));
        ids = AppDoors.CardTiles(card).Where(t => t.Button.IsVisible).Select(t => t.Tile.Id).ToList();
        Require(new[] { "OrderRole", "OrderType", "OrderIp", "OrderVendor", "Pattern", "Orientation", "NodeScale", "Font", "FontSize",
                "Zoom", "Links", "LinkStyle", "Reset", "Png", "Jpeg", "Svg" }.All(ids.Contains),
            "Topology settings offer grouping, appearance, zoom, reset and export from the drawer: " + string.Join(", ", ids) + ".");
        Require(System.Windows.Automation.AutomationProperties.GetAcceleratorKey(Tile(card, "Zoom")) == "Ctrl+Wheel", "The Zoom tile shows its wheel shortcut.");
        Save(RealAppHost.Capture(card), "TopologySettings");
        CloseAll();
        foreach (string id in new[] { "Pattern", "Orientation", "LinkStyle" })
        {
            var opened = OpenCard();
            var flyout = OpenFlyout(opened, id);
            // A flyout is as many tiles across as it holds, up to three, and four are two rows of two: Line style's two
            // tiles leave no empty cell beside them.
            var flyoutTiles = AppDoors.CardTiles(flyout);
            int want = flyoutTiles.Count == 4 ? 2 : Math.Min(flyoutTiles.Count, 3);
            var first = flyoutTiles.First().Button;
            DependencyObject node = first;
            while (node != null && node is not System.Windows.Controls.Grid { ColumnDefinitions.Count: > 0 }) node = VisualTreeHelper.GetParent(node);
            int across = (node as System.Windows.Controls.Grid)?.ColumnDefinitions.Count ?? 0;
            Require(across == want, $"The {id} flyout lays its tiles {across} across, want {want}.");
            if (want < 3)
                Require(opened.ActualWidth - flyout.ActualWidth >= first.ActualWidth * 0.9,
                    $"The {id} flyout is a tile narrower than the three-across card: {flyout.ActualWidth:0.#} against {opened.ActualWidth:0.#}, a tile is {first.ActualWidth:0.#}.");
            Save(RealAppHost.Capture(flyout), "TopologySettings-" + id);
            CloseAll();
        }
    }

    // The demo network on the map: one card and one link per device, inside the canvas, and an SVG export that draws
    // the links the way the canvas does.
    private static void CheckMap()
    {
        var devices = Results.Items.OfType<NetworkDevice>().ToList();
        var nodes = DeviceNodes;
        Require(devices.Count > 0 && nodes.Count == devices.Count && devices.All(d => nodes.Any(n => ReferenceEquals(n.Tag, d))),
            "Every device has one card: " + nodes.Count + " cards for " + devices.Count + " devices.");
        var links = (Dictionary<string, Line>)Field("_topologyLinks");
        Require(devices.All(d => links.ContainsKey(d.IpAddress)), "Every device keeps its link.");
        CheckBoxes("default");
        var sample = Canvas.Children.OfType<Line>().First();
        string dashes = string.Join(" ", sample.StrokeDashArray.Select(dash => (dash * sample.StrokeThickness).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));
        Require(dashes.Length > 0 && Svg().Contains("stroke-dasharray=\"" + dashes + "\""),
            "The SVG export draws connector dashes the way the canvas does (" + dashes + ").");
        CheckCut();
        Save(RealAppHost.Capture(_window), "Topology");
    }

    private static TopologyNode[] Cards => Canvas.Children.OfType<TopologyNode>().ToArray();

    private static int Count(string text, string part) => System.Text.RegularExpressions.Regex.Matches(text, System.Text.RegularExpressions.Regex.Escape(part)).Count;

    // The cards are cut from paper: neighbors differ, a card keeps its shape, and the exports have it too.
    private static void CheckCut()
    {
        var cards = Cards;
        foreach (var card in cards)
        {
            Point[] piece = card.Piece(card.Width, card.Height) ?? throw new InvalidOperationException("Every card on the map is cut.");
            Require(piece[0].X <= 0 && piece[3].X <= 0 && piece[1].X >= card.Width && piece[2].X >= card.Width &&
                piece[0].Y <= 0 && piece[1].Y <= 0 && piece[2].Y >= card.Height && piece[3].Y >= card.Height,
                "The piece covers its whole box, so the text is clear of its edges and every link ends under it: " + string.Join(" ", piece));
            Require(piece[0].Y != piece[1].Y && piece[2].Y != piece[3].Y, "No card has a level edge.");
        }
        Require(cards.Zip(cards.Skip(1), (one, next) => one.Shape != next.Shape).All(differs => differs), "Two cards in a row are cut differently.");
        Require(cards.Select(card => card.Shape).Distinct().Count() >= 3, "The map has several cuts.");
        Dictionary<string, int> Shapes() => DeviceNodes.Cast<TopologyNode>().ToDictionary(card => ((NetworkDevice)card.Tag).IpAddress, card => card.Shape);
        var before = Shapes();
        Choose("Pattern", choice: "PatternGrid");
        Require(Shapes().All(card => before[card.Key] == card.Value), "A card keeps its cut in another layout.");
        Choose("Reset");
        Require(Shapes().All(card => before[card.Key] == card.Value), "A card keeps its cut after the map is built again.");

        // A picked card has the selection's fill and words, here and in the SVG, and its type's color stays.
        var node = (TopologyNode)DeviceNodes.First();
        object strip = node.StripBrush!;
        Color Words(TopologyNode card) => ((SolidColorBrush)((StackPanel)card.Child).Children.OfType<TextBlock>().First().Foreground).Color;
        Color Named(string key) => ((SolidColorBrush)Application.Current.FindResource(key)).Color;
        Results.SelectedItems.Clear();
        _workspace.SelectTopologyDevice((NetworkDevice)node.Tag, only: true);
        Require(ReferenceEquals(node.Fill, Application.Current.FindResource("SelectionBg")) && Words(node) == Named("SelectionFg") && Equals(node.StripBrush, strip),
            "A picked card has the selection's fill and words and keeps its type's color.");
        string svg = Svg();
        Require(Count(svg, "<polygon ") == cards.Length * 4 - 1 && Count(svg, "<rect ") == 0, "The SVG draws every card as the cut piece on screen, and the picked one without the sheen.");
        // A browser drops the whole list of fonts, and draws Times, when one name in it has the app's folder in front.
        Require(!svg.Contains("/#") && svg.Contains("font-family=\"Killer Sans UI, Segoe UI, ") && Count(svg, "font-weight=\"600\"") == cards.Length,
            "The names of the devices have the app's font and weight in the SVG.");
        var stops = ((LinearGradientBrush)node.Fill!).GradientStops;
        Require(stops.All(stop => svg.Contains($"stop-color=\"#{stop.Color.R:X2}{stop.Color.G:X2}{stop.Color.B:X2}\"")), "The picked card's gradient is in the SVG.");
        Save(RealAppHost.Capture(_window), "Topology-picked");
        node.Pointed = true;
        Require(Words(node) == Named("SelectionFg"), "The pointer leaves a picked card's words as they are.");
        node.Pointed = false;
        Results.SelectedItems.Clear();
        _workspace.GetType().GetMethod("UpdateTopologySelectionVisuals", Instance)!.Invoke(_workspace, null);
        Require(Words(node) == Named("TopologyNodeTextBrush") && ReferenceEquals(node.Fill, node.Background), "A card that is let go looks as before.");
    }

    // 98SE keeps its square cards, on screen and in the SVG.
    private static void CheckSquare(Theme theme)
    {
        Require(Cards.All(card => card.Piece(card.Width, card.Height) == null), theme + ": its cards are square.");
        string svg = Svg();
        Require(Count(svg, "<polygon ") == 0 && Count(svg, "<rect ") == Cards.Length * 2, theme + ": the exported cards are square too.");
        // A horizontal line has a zero-height box, so a box-unit gradient on its stroke paints nothing.
        Require(Count(svg, "<linearGradient ") == Cards.Length && Count(svg, "gradientUnits=\"userSpaceOnUse\"") == Cards.Length,
            theme + ": every card's type strip in the SVG export uses a gradient a flat line can paint.");
    }

    // Zoom by wheel and by the card, panning, and what the pointer does on a zoomed map.
    private static void CheckZoomAndPointer()
    {
        Choose("Pattern", choice: "PatternRadial");
        var scroll = Scroll;
        string baselineSvg = Svg();
        string baselineRaster = Raster("export-100.png", "PngTransparent");
        var nodes = DeviceNodes;
        var original = nodes.Select(Bounds).ToArray();

        double fitted = Zoom;
        AppDoors.Wheel(scroll, -1);
        Require(Zoom == fitted, "An ordinary wheel scrolls the map and leaves the zoom alone.");
        Choose("Zoom", rowTag: 2.0);
        Require(Zoom == 2, "The Zoom card's 200% row zooms the map.");
        var bars = (IScrollProvider)UIElementAutomationPeer.CreatePeerForElement(scroll).GetPattern(PatternInterface.Scroll);
        Require(bars.HorizontallyScrollable && bars.VerticallyScrollable, "A map zoomed to 200% scrolls both ways.");
        bars.SetScrollPercent(30, 30);
        RealAppHost.Pump(300);
        Require(scroll.HorizontalOffset > 0 && scroll.VerticalOffset > 0, "Both scroll bars pan the zoomed map.");

        // Ctrl+wheel zooms around the pointer: the point of the map under it stays under it, unless the map's edge stops it.
        var presenter = (UIElement)scroll.Template.FindName("PART_ScrollContentPresenter", scroll);
        var pointer = Mouse.GetPosition(presenter);
        double zoom = Zoom, h = scroll.HorizontalOffset, v = scroll.VerticalOffset;
        AppDoors.Wheel(scroll, 1, ModifierKeys.Control);
        Require(Zoom > zoom, "Ctrl+wheel up zooms in.");
        double wantH = Math.Max(0, Math.Min(scroll.ScrollableWidth, Anchored(h, pointer.X, zoom, Zoom)));
        double wantV = Math.Max(0, Math.Min(scroll.ScrollableHeight, Anchored(v, pointer.Y, zoom, Zoom)));
        Require(Math.Abs(scroll.HorizontalOffset - wantH) < 1 && Math.Abs(scroll.VerticalOffset - wantV) < 1,
            "Ctrl+wheel keeps the point under the pointer " + pointer + ": offset " + scroll.HorizontalOffset + "," + scroll.VerticalOffset
                + ", expected " + wantH + "," + wantV + ".");
        Require(nodes.SequenceEqual(DeviceNodes) && original.SequenceEqual(nodes.Select(Bounds)), "Zooming keeps the same cards at the same map positions.");
        AppDoors.Wheel(scroll, 100, ModifierKeys.Control);
        Require(Zoom == 3, "Zoom stops at 300%.");
        AppDoors.Wheel(scroll, -100, ModifierKeys.Control);
        Require(Zoom == 0.25 && scroll.HorizontalOffset >= 0 && scroll.VerticalOffset >= 0, "Zoom stops at 25% with the map inside the view.");
        Choose("Zoom", rowTag: 0.75);
        Require(Zoom == 0.75, "The Zoom card's 75% row zooms the map.");
        Require(baselineSvg == Svg(), "Zoom leaves the SVG export as it was.");
        Require(File.ReadAllBytes(baselineRaster).SequenceEqual(File.ReadAllBytes(Raster("export-75.png", "PngTransparent"))),
            "Zoom leaves the picture export as it was.");
        Save(RealAppHost.Capture(_window), "Topology-zoom75");

        // A click selects a card on the zoomed map, and hit testing finds the card where it is drawn.
        var node = DeviceNodes.OrderBy(n => Canvas.GetLeft(n) + Canvas.GetTop(n)).First();
        AppDoors.Press(node, MouseButton.Left);
        Require(ReferenceEquals(Results.SelectedItem, node.Tag) && node.Selected, "A click selects a card on the zoomed map.");
        var middle = node.TranslatePoint(new Point(node.Width / 2, node.Height / 2), _window);
        DependencyObject? hit = VisualTreeHelper.HitTest(_window, middle)?.VisualHit;
        while (hit != null && hit != node) hit = VisualTreeHelper.GetParent(hit);
        Require(hit == node, "Hit testing finds the card where the zoomed map draws it (" + middle + ").");

        // Shift+arrow drags the focused card ten map units at 100% Box size, its link follows, and the canvas edge stops it.
        AppDoors.Focus(node);
        var start = Bounds(node);
        Require(AppDoors.Key(_window, Key.Right, ModifierKeys.Shift), "Shift+Right moves the focused card.");
        Require(Math.Abs(Canvas.GetLeft(node) - Math.Min(start.Left + 10, Canvas.Width - node.Width)) < 0.1 && Canvas.GetTop(node) == start.Top,
            "Shift+Right moves the card ten map units: " + start.Left + " to " + Canvas.GetLeft(node) + ".");
        var link = ((Dictionary<string, Line>)Field("_topologyLinks"))[((NetworkDevice)node.Tag).IpAddress];
        Require(link.X2 == Canvas.GetLeft(node) + node.Width / 2 && link.Y2 == Canvas.GetTop(node) + node.Height / 2, "The moved card's link follows it.");
        for (int i = 0; i < 400 && Canvas.GetLeft(node) < Canvas.Width - node.Width; i++) AppDoors.Key(_window, Key.Right, ModifierKeys.Shift, settle: 0);
        for (int i = 0; i < 400 && Canvas.GetTop(node) > 0; i++) AppDoors.Key(_window, Key.Up, ModifierKeys.Shift, settle: 0);
        RealAppHost.Pump(300);
        Require(Math.Abs(Canvas.GetLeft(node) - (Canvas.Width - node.Width)) < 0.1 && Canvas.GetTop(node) == 0,
            "A dragged card stops at the canvas edge on a zoomed map: " + Bounds(node) + " in " + Canvas.Width + "x" + Canvas.Height + ".");
        Choose("Reset");

        // A right press on a card opens the device card on it; on the background, the settings card at the pointer.
        node = DeviceNodes.First();
        AppDoors.Press(node, MouseButton.Right);
        Require(Results.ContextMenu is { IsOpen: true } menu && ReferenceEquals(menu.PlacementTarget, node), "A right press on a card opens the device card on it.");
        CloseAll();
        var press = AppDoors.Press(Canvas, MouseButton.Right);
        var settings = SettingsButton.ContextMenu;
        Require(press.Handled && settings.IsOpen && ReferenceEquals(settings.PlacementTarget, scroll) && settings.Placement == PlacementMode.RelativePoint
                && settings.PlacementRectangle.TopLeft == press.GetPosition(scroll),
            "A right press on the background opens the settings card at the pointer, in the view's coordinates: handled "
                + press.Handled + ", open " + settings.IsOpen + ", target " + settings.PlacementTarget?.GetType().Name + ", placement "
                + settings.Placement + ", at " + settings.PlacementRectangle.TopLeft + " for " + press.GetPosition(scroll) + ".");
        CloseAll();
        var card = OpenCard();
        Require(ReferenceEquals(card.PlacementTarget, SettingsButton) && card.PlacementRectangle.IsEmpty,
            "The settings button opens its card on itself again, not at the last pointer.");
        CloseAll();
        Choose("Zoom", rowTag: 1.0);
        card = OpenCard();
        var flyout = OpenFlyout(card, "Zoom");
        Require(Zoom == 1 && AppDoors.Descendants(flyout).OfType<MenuItem>().Single(row => Equals(row.Tag, 1.0)).IsChecked,
            "The Zoom card brings the map back to 100% and shows it checked.");
        CloseAll();
    }

    // Every choice on the card, through its tile or row: grouping, pattern, direction, Box size, font, text size, links.
    private static void CheckSettings()
    {
        var orderField = typeof(ScanWorkspace).GetField("_topologyOrder", Instance)!;
        foreach (string order in new[] { "Type", "Ip", "Vendor", "Role" })
        {
            Choose("Order" + order);
            Require(orderField.GetValue(_workspace)!.ToString() == order, "The " + order + " tile groups the map by " + order + ".");
        }
        var expected = new Dictionary<string, string[]>
        {
            ["Pattern"] = new[] { "Hierarchy", "Radial", "Ring", "Grid" },
            ["Orientation"] = new[] { "Vertical", "VerticalUp", "Horizontal", "HorizontalLeft" }
        };
        foreach (var setting in expected)
            foreach (string value in setting.Value)
            {
                var card = OpenCard();
                var tiles = AppDoors.CardTiles(OpenFlyout(card, setting.Key)).Select(t => t.Tile).ToList();
                Require(tiles.Select(tile => tile.Id).SequenceEqual(setting.Value.Select(v => setting.Key + v)) &&
                    tiles.Select(tile => tile.Glyph).Distinct().Count() == tiles.Count &&
                    tiles.All(tile => tile.Caption.Length > 0 && !tile.Caption.StartsWith("Str_")),
                    setting.Key + " opens one captioned tile per choice, each with its own picture.");
                CloseAll();
                Choose(setting.Key, choice: setting.Key + value);
                card = OpenCard();
                var after = AppDoors.CardTiles(OpenFlyout(card, setting.Key)).Select(t => t.Tile).ToList();
                Require(Options[setting.Key] == value && after.Count(tile => tile.Checked == true) == 1 &&
                    after.Single(tile => tile.Checked == true).Id == setting.Key + value,
                    "The " + setting.Key + " choice applies and stays checked: " + value + ".");
                CloseAll();
            }
        foreach (string name in new[] { "NodeScale", "Font", "FontSize" })
        {
            var card = OpenCard();
            var tags = AppDoors.Descendants(OpenFlyout(card, name)).OfType<MenuItem>().Select(row => (string)row.Tag).ToList();
            CloseAll();
            Require(tags.Count >= 5, name + " offers its choices: " + string.Join(", ", tags) + ".");
            foreach (string tag in tags)
            {
                Choose(name, rowTag: tag);
                string[] parts = tag.Split('=');
                card = OpenCard();
                var rows = AppDoors.Descendants(OpenFlyout(card, name)).OfType<MenuItem>().ToList();
                Require(Options[parts[0]] == parts[1] && rows.Single(row => (string)row.Tag == tag).IsChecked && rows.Count(row => row.IsChecked) == 1,
                    "The " + tag + " row applies and is the one checked.");
                CloseAll();
            }
        }
        Choose("Reset");

        // A card moved by hand stays where it was put when the font or the links change.
        var node = DeviceNodes.First();
        string ip = ((NetworkDevice)node.Tag).IpAddress;
        AppDoors.Focus(node);
        AppDoors.Key(_window, Key.Down, ModifierKeys.Shift);
        var positions = (Dictionary<string, Point>)Field("_topologyPositions");
        Require(positions.ContainsKey(ip), "A card moved with Shift+Down remembers its place.");
        Choose("Font", rowTag: "Font=Segoe UI");
        Require(positions.ContainsKey(ip), "Changing the font keeps cards moved by hand where they are.");
        Choose("Links");
        Require(Canvas.Children.OfType<Line>().All(line => line.Opacity == 0), "The Links tile hides the connections.");
        Choose("Links");
        Require(Canvas.Children.OfType<Line>().All(line => line.Opacity > 0), "The Links tile shows the connections again.");
        Require(positions.ContainsKey(ip), "Toggling the connections keeps cards moved by hand where they are.");
        Choose("Reset");

        // Box size scales the cards themselves: a card at 200% is twice the size of the same card at 100%.
        Size CardAt(string scale)
        {
            Choose("NodeScale", rowTag: "NodeScale=" + scale);
            var card = DeviceNodes.First();
            return new Size(card.Width, card.Height);
        }
        Size normal = CardAt("100"), doubled = CardAt("200"), small = CardAt("75");
        Require(doubled.Width >= normal.Width * 1.85 && doubled.Height >= normal.Height * 1.85 && small.Width < normal.Width && small.Height < normal.Height,
            "Box size scales the cards: 75% " + small + ", 100% " + normal + ", 200% " + doubled + ".");
        Choose("NodeScale", rowTag: "NodeScale=100");

        // Each direction puts the network card on its own side of the gateway, which every device hangs from.
        double NetworkOffset(string orientation)
        {
            Choose("Orientation", choice: "Orientation" + orientation);
            var cards = Canvas.Children.OfType<Border>().ToList();
            Point Middle(Border b) => new(Canvas.GetLeft(b) + b.Width / 2, Canvas.GetTop(b) + b.Height / 2);
            string Title(Border b) => ((TextBlock)((StackPanel)b.Child).Children[0]).Text;
            var network = cards.Single(b => b.Tag == null && Title(b) == (string)Application.Current.FindResource("Str_Topology_Network"));
            var gateway = cards.First(b => Title(b) == (string)Application.Current.FindResource("Str_Lbl_Gateway"));
            var delta = Middle(network) - Middle(gateway);
            return orientation.StartsWith("Horizontal") ? delta.X : delta.Y;
        }
        foreach (string pattern in new[] { "Hierarchy", "Radial", "Ring" })
        {
            Choose("Pattern", choice: "Pattern" + pattern);
            Require(NetworkOffset("Vertical") < 0 && NetworkOffset("VerticalUp") > 0 &&
                NetworkOffset("Horizontal") < 0 && NetworkOffset("HorizontalLeft") > 0,
                pattern + ": each direction puts the network card on its own side of the gateway.");
        }
        // The devices hang off the gateway (or their switch), never the network card: in every pattern the network
        // card has exactly one link, the one down to the gateway.
        foreach (string pattern in new[] { "Hierarchy", "Radial", "Ring", "Grid" })
        {
            Choose("Pattern", choice: "Pattern" + pattern);
            Choose("Orientation", choice: "OrientationVertical");
            var network = Canvas.Children.OfType<Border>().Single(b => b.Tag == null
                && ((TextBlock)((StackPanel)b.Child).Children[0]).Text == (string)Application.Current.FindResource("Str_Topology_Network"));
            var middle = new Point(Canvas.GetLeft(network) + network.Width / 2, Canvas.GetTop(network) + network.Height / 2);
            int touching = Canvas.Children.OfType<Line>().Count(line =>
                (new Point(line.X1, line.Y1) - middle).Length < 1 || (new Point(line.X2, line.Y2) - middle).Length < 1);
            Require(touching == 1, pattern + ": the network card has one link, to the gateway, not " + touching + ".");
        }
        Choose("Reset");
    }

    // Every pattern, direction, Box size and text size, picked on the card: no card leaves the canvas or overlaps
    // another, text fits its card, and on Grid no link runs through a card it does not join.
    private static void CheckLayouts()
    {
        int combinations = 0;
        foreach (string pattern in new[] { "Hierarchy", "Radial", "Ring", "Grid" })
        {
            Choose("Pattern", choice: "Pattern" + pattern);
            foreach (string orientation in new[] { "Vertical", "VerticalUp", "Horizontal", "HorizontalLeft" })
            {
                Choose("Orientation", choice: "Orientation" + orientation);
                foreach (string scale in new[] { "75", "100", "125", "150", "200" })
                {
                    // Every size on the first two patterns and directions; the ends and the default on the rest,
                    // which share the same card sizing.
                    bool full = pattern is "Hierarchy" or "Radial" && orientation is "Vertical" or "Horizontal";
                    if (!full && scale is not ("75" or "100" or "200")) continue;
                    if (Options["NodeScale"] != scale) Choose("NodeScale", rowTag: "NodeScale=" + scale);
                    foreach (string size in new[] { "10", "11", "12", "14", "16", "18" })
                    {
                        if (!full && size is not ("10" or "11" or "18")) continue;
                        if (Options["FontSize"] != size) Choose("FontSize", rowTag: "FontSize=" + size);
                        string state = pattern + "/" + orientation + "/" + scale + "/" + size;
                        Require(Options["Pattern"] == pattern && Options["Orientation"] == orientation && Options["NodeScale"] == scale && Options["FontSize"] == size,
                            state + ": the card applied every choice.");
                        var bounds = CheckBoxes(state);
                        foreach (var node in Canvas.Children.OfType<Border>())
                            Require(((StackPanel)node.Child).DesiredSize.Height <= node.Height, state + ": the text fits inside its card.");
                        if (pattern == "Grid")
                            foreach (var line in Canvas.Children.OfType<Line>())
                            {
                                var a = new Point(line.X1, line.Y1);
                                var b = new Point(line.X2, line.Y2);
                                int steps = (int)Math.Ceiling((b - a).Length / 2) + 1;
                                foreach (var box in bounds.Where(r => !r.Contains(a) && !r.Contains(b)))
                                {
                                    var inner = Rect.Inflate(box, -1, -1);
                                    Require(!Enumerable.Range(0, steps + 1).Any(k => inner.Contains(a + (b - a) * (k / (double)steps))),
                                        state + ": no link runs through a card (" + a + " to " + b + " crosses " + box + ").");
                                }
                            }
                        string shot = "Topology-" + pattern + "-" + orientation;
                        if (scale == "100" && size == "11") Save(RealAppHost.Capture(_window), shot);
                        // The whole canvas through the app's own JPEG export, at the default size and both Box size
                        // ends, so every card and link can be checked.
                        if (size == "11" && (scale == "100" || pattern == "Hierarchy" && orientation == "Vertical"))
                            Raster(shot + "-" + scale + "-canvas.jpg", "Jpeg");
                        combinations++;
                    }
                }
            }
        }
        Choose("Reset");
        Console.WriteLine("  " + combinations + " pattern, direction, Box size and text size combinations.");
    }

    // Every theme and accent from the theme menu draws the cards in its own palette, and the map keeps its cards in
    // bounds at three app sizes, two window sizes and both directions.
    private static void CheckThemesAndSizes()
    {
        int states = 0;
        foreach (Theme theme in Enum.GetValues(typeof(Theme)))
        {
            AppDoors.Theme(_window, theme);
            var accents = ThemeManager.SupportsAccents(theme) ? Enum.GetValues(typeof(Accent)).Cast<Accent>().ToArray() : Array.Empty<Accent>();
            void Check(string state)
            {
                Require(Equals(DeviceNodes.First().Background, Application.Current.FindResource("TopologyNodeBrush")), state + ": the cards use the theme's palette.");
                CheckBoxes(state);
                states++;
            }
            Check(theme.ToString());
            Save(RealAppHost.Capture(_window), "Topology-" + theme);
            if (theme == Theme.SE98)   // its white pane is a picture while film grain is on
            {
                Require(FilmGrain.Enabled && Svg().Contains("background: #FFFFFF;"), theme + ": the exported page is white, with film grain on.");
                Require(!Svg().Contains("fill=\"#101010\""), theme + ": the exported cards keep their own color, with film grain on.");
                CheckSquare(theme);
            }
            foreach (Accent accent in accents)
            {
                AppDoors.Accent(_window, accent);
                Check(theme + "/" + accent);
            }
        }
        AppDoors.Theme(_window, Theme.Black);
        AppDoors.Accent(_window, Accent.Orange);
        foreach (double scale in new[] { 0.7, 1.0, 1.5 })
        {
            AppDoors.AppSize(_window, scale);
            foreach (Size size in new[] { new Size(800, 600), new Size(1400, 900) })
                foreach (string orientation in new[] { "Vertical", "Horizontal" })
                {
                    _window.Width = size.Width;
                    _window.Height = size.Height;
                    RealAppHost.Pump(400);
                    Choose("Orientation", choice: "Orientation" + orientation);
                    CheckBoxes(scale + "x at " + size + ", " + orientation);
                }
        }
        AppDoors.AppSize(_window, 1.0);
        _window.Width = 1200;
        _window.Height = 780;
        RealAppHost.Pump(400);
        Console.WriteLine("  " + states + " theme and accent states.");
    }

    private static Rect[] CheckBoxes(string state)
    {
        var map = (Size)Field("_topologyLayoutSize");
        var boxes = Canvas.Children.OfType<Border>().Select(Bounds).ToArray();
        foreach (var box in boxes)
            Require(box.Left >= 0 && box.Top >= 0 && box.Right <= map.Width + 0.1 && box.Bottom <= map.Height + 0.1,
                state + ": every card stays on the map (" + box + " in " + map.Width + "x" + map.Height + ").");
        // A map nobody has zoomed or panned, whose cards fit at 100%, is centred with every card in view.
        var pane = (FrameworkElement)_workspace.FindName("TopologyPane");
        Rect shown = ShownCards();
        if (!(bool)Field("_topologyViewSet") && (bool)Field("_topologyFits"))
            Require(shown.Left >= -0.5 && shown.Top >= -0.5 && shown.Right <= pane.ActualWidth + 0.5 && shown.Bottom <= pane.ActualHeight + 0.5,
                state + ": every card of the opened map is in view (" + shown + " in " + pane.ActualWidth + "x" + pane.ActualHeight + ").");
        for (int i = 0; i < boxes.Length; i++)
            for (int j = i + 1; j < boxes.Length; j++)
                Require(!boxes[i].IntersectsWith(boxes[j]), state + ": automatic cards do not overlap (" + boxes[i] + " and " + boxes[j] + ").");
        return boxes;
    }

    private static Rect Bounds(Border node) => new(Canvas.GetLeft(node), Canvas.GetTop(node), node.Width, node.Height);

    private static string Svg() => (string)typeof(ScanWorkspace).GetMethod("BuildTopologySvg", Instance)!.Invoke(_workspace, null)!;

    private static string Raster(string name, string format)
    {
        string path = System.IO.Path.Combine(_output, name);
        var kind = typeof(ScanWorkspace).GetNestedType("SnapshotFormat", BindingFlags.NonPublic)!;
        typeof(ScanWorkspace).GetMethod("WriteTopologyRaster", Instance)!.Invoke(_workspace, new object[] { path, Enum.Parse(kind, format) });
        return path;
    }

    private static void Save(System.Windows.Media.Imaging.BitmapSource image, string name) => RealAppHost.Save(image, _output, name);

    private static void Require(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(message);
    }
}
