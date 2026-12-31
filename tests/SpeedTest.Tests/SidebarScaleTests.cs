using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The sidebar and its icon rail grow with the app size in the real window, as everything beside them does: their icons,
/// their rows and their width, open and folded, on both sides. The rail stops growing where the window is too low for it,
/// and at 100% nothing differs from before. Set KS_SURFACE_SHOTS to keep pictures.
/// </summary>
internal static class SidebarScaleTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        int seen = 0;
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        FrameworkElement Part(string name) => (FrameworkElement)window.FindName(name);
        var column = (ColumnDefinition)window.FindName("SidebarCol");
        var pane = Part("DevicesPane");
        var icon = Part("SettingsButton");
        var chevron = (Button)Part("SidebarToggleBtn");
        var rail = (StackPanel)Part("RailButtons");
        window.WindowState = WindowState.Normal;
        window.Left = window.Top = 0; window.Width = 1500; window.Height = 1000;

        foreach (var (theme, right) in new[] { (Theme.Dark, false), (Theme.SE98, false), (Theme.Dark, true) })
        {
            AppDoors.Theme(window, theme);
            Call("SelectSidebarSide", right, true);
            double folded = 0, open = 0, row = 0, button = 0;
            foreach (double size in new[] { 1.0, 1.25, 1.5, 2.0, 0.8, 1.0 })
            {
                AppDoors.AppSize(window, size);
                RealAppHost.Pump(400);
                string at = $"{theme}{(right ? " right" : "")} at {size * 100:0}%";
                Size drawn = On(icon);
                if (folded == 0) { folded = column.ActualWidth; Check(at + ", rail icon", Near(drawn.Width, 28), $"it is {drawn.Width:0.#} wide"); }
                Check(at + ", rail icon", Near(drawn.Width, 28 * size) && Near(drawn.Height, 28 * size), $"it is {drawn.Width:0.#} by {drawn.Height:0.#}");
                Check(at + ", folded width", Near(column.ActualWidth, folded * size), $"it is {column.ActualWidth:0.#}, at 100% {folded:0.#}");
                InRail(at + ", folded");
                Shot(at + " folded");

                foreach (string section in new[] { "locations", "history" })
                {
                    Call("ShowSidebarSection", section);
                    RealAppHost.Pump(700);
                    var list = (ListBox)Part(section == "history" ? "HistoryList" : "LocationsList");
                    var first = (FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(0);
                    if (section == "locations")
                    {
                        var add = Part("NewLocationButton");
                        if (row == 0) { row = On(first).Height; button = On(add).Height; open = column.ActualWidth; }
                        Check(at + ", Place row", Near(On(first).Height, row * size, 1.6 * size), $"it is {On(first).Height:0.#} high, at 100% {row:0.#}");
                        Check(at + ", New button", Near(On(add).Height, button * size), $"it is {On(add).Height:0.#} high, at 100% {button:0.#}");
                    }
                    // A list long enough to scroll has its scroll bar's room on top.
                    double bar = AppDoors.Descendants(list).OfType<ScrollBar>().Where(b => b.Orientation == Orientation.Vertical && b.IsVisible).Select(b => On(b).Width).FirstOrDefault();
                    Check($"{at}, {section} width", Near(column.ActualWidth, open * size + bar, 3), $"it is {column.ActualWidth:0.#}, at 100% {open:0.#}, the scroll bar {bar:0.#}");
                    double edge = X(pane) + (right ? pane.ActualWidth : 0), icons = X(icon) + (right ? 0 : On(icon).Width);
                    Check($"{at}, {section} beside the results", right ? icons >= edge - 1 : icons <= edge + 1, $"the icons end at {icons:0.#}, the results start at {edge:0.#}");
                    double listEnd = X(first) + (right ? 0 : On(first).Width);
                    Check($"{at}, {section} beside the rail", right ? listEnd >= X(icon) + On(icon).Width - 1 : listEnd <= X(icon) + 1, $"the row ends at {listEnd:0.#}, the icon starts at {X(icon):0.#}");
                    InRail($"{at}, {section}");
                    Shot($"{at} {section}");
                }
                Call("ToggleSidebar");
                RealAppHost.Pump(700);
            }
        }
        Call("SelectSidebarSide", false, true);
        AppDoors.Theme(window, Theme.Dark);

        // Where the region writes short dates, a speed test's line needs more room than the date.
        var home = System.Globalization.CultureInfo.CurrentCulture;
        foreach (string region in new[] { "de-DE", "en-US" })
            foreach (double size in new[] { 1.0, 1.25 })
            {
                System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo(region);
                AppDoors.AppSize(window, size);
                Call("ShowSidebarSection", "history");
                RealAppHost.Pump(700);
                var speeds = AppDoors.Descendants(Part("HistoryList")).OfType<TextBlock>().Where(t => t.IsVisible && t.Inlines.OfType<System.Windows.Documents.Run>().Any(r => r.Text.EndsWith("Mbps"))).ToList();
                Check($"speeds in {region} at {size * 100:0}%", speeds.Count > 0, "there is no speed test in the list");
                foreach (var line in speeds)
                {
                    double room = line.ActualWidth;
                    line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    double needs = line.DesiredSize.Width;
                    line.InvalidateMeasure();
                    Check($"speeds in {region} at {size * 100:0}%", needs <= room + 0.01, $"a line needs {needs:0.#} of {room:0.#}");
                }
                Shot($"speeds {region} {size * 100:0}");
                Call("ToggleSidebar");
                RealAppHost.Pump(700);
            }
        System.Globalization.CultureInfo.CurrentCulture = home;

        // The edge follows the mouse, and the width is kept for every size.
        AppDoors.AppSize(window, 1.5);
        Call("ShowSidebarSection", "locations");
        RealAppHost.Pump(700);
        var grip = (Thumb)Part("SidebarResizeGrip");
        double before = column.ActualWidth;
        grip.RaiseEvent(new DragDeltaEventArgs(60, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        grip.RaiseEvent(new DragCompletedEventArgs(60, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
        RealAppHost.Pump(300);
        Check("the dragged edge", Near(column.ActualWidth, before + 60), $"it went from {before:0.#} to {column.ActualWidth:0.#}");
        double panel = column.ActualWidth - 48;
        AppDoors.AppSize(window, 1);
        RealAppHost.Pump(400);
        Check("the dragged width at 100%", Near(column.ActualWidth, panel / 1.5 + 32, 2), $"it is {column.ActualWidth:0.#} after {panel:0.#} at 150%");
        AppDoors.AppSize(window, 1.5);
        RealAppHost.Pump(400);
        Check("the dragged width at 150% again", Near(column.ActualWidth, before + 60, 2), $"it is {column.ActualWidth:0.#}");

        // A low window: every icon stays in it and under the chevron, and the rail grows again with the window.
        AppDoors.AppSize(window, 2);
        foreach (double height in new[] { 560.0, 1000.0 })
        {
            window.Height = height;
            RealAppHost.Pump(500);
            double width = On(icon).Width;
            InRail($"200% in a window {height:0} high");
            Check($"the rail in a window {height:0} high", height > 600 ? Near(width, 56) : width is >= 28 and < 56, $"its icons are {width:0.#} wide");
            Shot($"Dark at 200% {height:0} high");
        }
        Call("ToggleSidebar");
        AppDoors.AppSize(window, 1);

        // The icons' own three sizes, from the keyboard and from the sidebar's card. The rail and the results move with them.
        const System.Windows.Input.ModifierKeys altShift = System.Windows.Input.ModifierKeys.Alt | System.Windows.Input.ModifierKeys.Shift;
        foreach (var (theme, right, size) in new[] { (Theme.Dark, false, 1.0), (Theme.Dark, true, 1.25), (Theme.SE98, false, 1.0) })
        {
            AppDoors.Theme(window, theme);
            Call("SelectSidebarSide", right, true);
            AppDoors.AppSize(window, size);
            RealAppHost.Pump(700);
            double medium = column.ActualWidth;
            // The smallest Killer icon is 20, and the piece behind it is a little larger. 98SE's button is as small as its icon.
            int small = window.TryFindResource("CutPaper") is true ? 24 : 20;
            foreach (var (key, wide) in new[] { (System.Windows.Input.Key.OemPlus, 36), (System.Windows.Input.Key.OemPlus, 36), (System.Windows.Input.Key.OemMinus, 28), (System.Windows.Input.Key.OemMinus, small),(System.Windows.Input.Key.D0, 28) })
            {
                AppDoors.Key(window, key, altShift);
                RealAppHost.Pump(500);
                string at = $"{theme}{(right ? " right" : "")} at {size * 100:0}%, icons of {wide}";
                Check(at, Near(On(icon).Width, wide * size) && Near(On(icon).Height, wide * size), $"they are {On(icon).Width:0.#} by {On(icon).Height:0.#}");
                Check(at + ", the rail", Near(column.ActualWidth, medium + (wide - 28) * size, 1.6), $"it is {column.ActualWidth:0.#}, with the medium icons {medium:0.#}");
                double results = right ? X(pane) + On(pane).Width : X(pane), icons = right ? X(icon) : X(icon) + On(icon).Width;
                Check(at + ", the results", right ? results <= icons + 1 : results >= icons - 1, $"they start or end at {results:0.#}, the icons at {icons:0.#}");
                InRail(at);
                Shot($"rail {theme} {(right ? "right " : "")}{wide}");
            }
            AppDoors.Click(PickSize("Large"));
            RealAppHost.Pump(700);
            Check($"{theme}, Large on the card", Near(On(icon).Width, 36 * size) && KillerScan.App.GetSetting("RailSize") == "Large", $"the icons are {On(icon).Width:0.#} wide, saved is {KillerScan.App.GetSetting("RailSize")}");
            AppDoors.Click(PickSize("Medium"));
            RealAppHost.Pump(700);
            Check($"{theme}, Medium on the card", Near(column.ActualWidth, medium), $"the rail is {column.ActualWidth:0.#}, before {medium:0.#}");
        }
        Call("SelectSidebarSide", false, true);

        // The window takes these keys before a terminal that has the keyboard, and the terminal gets nothing of them.
        AppDoors.Tab(window, "terminal");
        RealAppHost.Pump(900);
        var terminal = AppDoors.Descendants(window).OfType<KillerScan.Terminal.TerminalControl>().First(t => t.IsVisible);
        foreach (var (key, wide) in new[] { (System.Windows.Input.Key.OemPlus, 36), (System.Windows.Input.Key.OemMinus, 28), (System.Windows.Input.Key.OemMinus, 20), (System.Windows.Input.Key.D0, 28) })
        {
            AppDoors.Focus(terminal);
            Check($"the terminal has the keyboard before {key}", ReferenceEquals(System.Windows.Input.Keyboard.FocusedElement, terminal), $"{System.Windows.Input.Keyboard.FocusedElement} has it");
            bool taken = AppDoors.Key(window, key, altShift);
            RealAppHost.Pump(400);
            Check($"{key} in the terminal", taken && Near(On(icon).Width, wide), $"taken is {taken}, the icons are {On(icon).Width:0.#} wide");
        }

        if (wrong.Count > 0) throw new InvalidOperationException($"{wrong.Count} of {seen} sidebar size checks fail:\n  " + string.Join("\n  ", wrong));
        Console.WriteLine($"PASS: the sidebar and its rail grow with the app size ({seen} checks).");

        Button PickSize(string name)
        {
            var card = Part("SidebarToggleStrip").ContextMenu!;
            card.PlacementTarget = Part("SidebarToggleStrip");
            card.IsOpen = true;
            RealAppHost.Pump(600);
            RealAppHost.Save(RealAppHost.Capture(card), shots, $"sidebar-card-{ThemeManager.Current}-{name}");
            return AppDoors.CardTiles(card).Single(tile => tile.Tile.Caption == LocaleManager.Loc("Str_Rail_" + name)).Button;
        }
        void Check(string what, bool good, string seenThere) { seen++; if (!good) wrong.Add($"{what}: {seenThere}"); }
        void Shot(string name) => RealAppHost.Save(RealAppHost.Capture(window), shots, "sidebar-" + name.Replace(' ', '-').Replace("%", ""));
        object? Call(string name, params object[] with) => typeof(MainWindow).GetMethod(name, Any)!.Invoke(window, with);
        Rect Box(FrameworkElement e) => e.TransformToAncestor(window).TransformBounds(new Rect(e.RenderSize));
        Size On(FrameworkElement e) => Box(e).Size;
        double X(FrameworkElement e) => Box(e).X;
        void InRail(string when)
        {
            var icons = rail.Children.OfType<FrameworkElement>().Where(e => e.IsVisible).Select(Box).ToList();
            Rect ground = Box(Part("RailGround")), top = Box(chevron);
            Check($"{when}, icons under the chevron", icons.Min(b => b.Top) >= top.Bottom - 0.5 && icons.Max(b => b.Bottom) <= ground.Bottom + 0.5,
                $"the chevron ends at {top.Bottom:0.#}, the icons go from {icons.Min(b => b.Top):0.#} to {icons.Max(b => b.Bottom):0.#}, the rail ends at {ground.Bottom:0.#}");
        }
    }

    private static bool Near(double a, double b, double by = 1.01) => Math.Abs(a - b) <= by;
}
