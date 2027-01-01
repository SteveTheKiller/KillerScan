using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The real app, switched to Arabic, Hebrew, Persian and Urdu through its own language menu: the window turns
/// right to left, the grip moves to the bottom-left corner, and the scan view, its cards, the rail's flyouts and
/// the topology are pictured for inspection. Set KS_SURFACE_SHOTS to keep the pictures.
/// </summary>
internal static class RightToLeftUiTests
{
    private static string _output = "";

    /// <summary>The sidebar's chevron points where the panel goes on screen, shut and open, and a live language switch
    /// turns it with the window. Starts and ends in Arabic.</summary>
    private static void CheckSidebarChevron(MainWindow window)
    {
        var toggle = (Button)window.FindName("SidebarToggleBtn");
        var rail = (FrameworkElement)window.FindName("RailButtons");
        var workspace = (FrameworkElement)window.FindName("WorkspaceHost");
        void Check(string state)
        {
            bool open = ((FrameworkElement)window.FindName("HistorySidebar")).Visibility == Visibility.Visible;
            bool railOnRight = rail.PointToScreen(new Point()).X > workspace.PointToScreen(new Point(workspace.ActualWidth / 2, 0)).X;
            // Open, it folds toward the window's edge on the rail's side. Shut, it opens away from that edge.
            Require((string)toggle.Content == (open == railOnRight ? "" : ""),
                $"{state}: the sidebar arrow points where the panel goes (open {open}, rail on the right {railOnRight}).");
        }
        for (int i = 0; i < 2; i++)
        {
            Check("Arabic");
            AppDoors.Language(window, Locale.EnUS);
            Check("English");
            AppDoors.Language(window, Locale.Ar);
            toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            RealAppHost.Pump(600);
            Save(RealAppHost.Capture(window), "ar-sidebar-" + (i == 0 ? "toggled" : "back"));
        }
    }

    internal static void Run(MainWindow window)
    {
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        _output = shots is { Length: > 0 } ? shots : Path.Combine(Path.GetTempPath(), "KillerScan-rtl-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_output);
        window.Width = 1200;
        window.Height = 780;
        RealAppHost.Pump(600);
        AppDoors.Theme(window, Theme.Black);
        AppDoors.Accent(window, Accent.Orange);
        AppDoors.Tab(window, "scan");

        AppDoors.Language(window, Locale.Ar);
        Require(window.FlowDirection == FlowDirection.RightToLeft, "Arabic turns the main window right to left.");
        var grip = (FrameworkElement)window.FindName("ResizeGripDots");
        Require(grip.TranslatePoint(new Point(), window).X < window.ActualWidth / 2, "The resize grip sits in the bottom-left corner.");
        var grid = (DataGrid)Workspace(window).FindName("ResultsGrid");
        Require(grid.Items.Count >= 2, "--demo opens on its sample network.");
        Save(RealAppHost.Capture(window), "ar-scan");
        CheckSidebarChevron(window);

        var language = AppDoors.LanguageMenu(window);
        Require(language.FlowDirection == FlowDirection.RightToLeft, "The language menu opens right to left.");
        Save(RealAppHost.Capture(language), "ar-language-menu");
        AppDoors.Close(language);

        var theme = AppDoors.ThemeMenu(window);
        Save(RealAppHost.Capture(theme), "ar-theme-menu");
        AppDoors.Close(theme);

        AppDoors.Focus(grid);
        AppDoors.SelectRow(grid, 1);
        Require(AppDoors.Key(window, Key.Apps), "The Menu key opened the device card.");
        var card = AppDoors.OpenMenus().Last();
        Require(card.FlowDirection == FlowDirection.RightToLeft, "The device card opens right to left.");
        Save(RealAppHost.Capture(card), "ar-device-card");
        AppDoors.Close(card);

        var windowCard = AppDoors.WindowCard(window);
        Save(RealAppHost.Capture(windowCard), "ar-window-card");
        AppDoors.Close(windowCard);

        // The longest keys stand on these two cards, and the cards grow for them. Both open on a right click only, which a hidden
        // desktop has no mouse for.
        foreach (var (strip, shot, tiles) in new[]
        {
            ((FrameworkElement)window.FindName("SidebarToggleStrip"), "ar-sidebar-card", 5),
            ((FrameworkElement)typeof(MainWindow).GetField("_viewTabBand", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!, "ar-tabs-card", 2),
        })
        {
            var small = strip.ContextMenu!;
            small.IsOpen = true;
            RealAppHost.Pump(400);
            Save(RealAppHost.Capture(small), shot);
            var keys = AppDoors.Descendants(small).OfType<TextBlock>().Where(t => t.Name == "Shortcut" && t.IsVisible).ToList();
            Require(keys.Count == tiles, $"{shot}: {tiles} tiles show their key, not {keys.Count}.");
            foreach (var key in keys)
            {
                var whole = new TextBlock { Text = key.Text, FontFamily = key.FontFamily, FontSize = key.FontSize };
                System.Windows.Media.TextOptions.SetTextFormattingMode(whole, System.Windows.Media.TextOptions.GetTextFormattingMode(key));
                whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Require(key.ActualWidth + 0.5 >= whole.DesiredSize.Width, $"{shot}: {key.Text} is cut off, {key.ActualWidth:0.#} of {whole.DesiredSize.Width:0.#}.");
                Require(key.FlowDirection == FlowDirection.LeftToRight, $"{shot}: {key.Text} reads left to right.");
            }
            AppDoors.Close(small);
        }

        AppDoors.Tab(window, "topology");
        Require(((FrameworkElement)Workspace(window).FindName("TopologyScrollViewer")).FlowDirection == FlowDirection.LeftToRight,
            "The topology map keeps its left-to-right layout.");
        Save(RealAppHost.Capture(window), "ar-topology");
        AppDoors.Tab(window, "scan");

        // The export picker turns around too, but its path box keeps a folder path left to right.
        AppDoors.Dialog<KillerScan.Controls.FileDialog>(() => AppDoors.Key(window, Key.E, ModifierKeys.Control), d =>
        {
            Require(d.FlowDirection == FlowDirection.RightToLeft, "The file dialog opens right to left.");
            Require(((FrameworkElement)d.FindName("PathBox")).Parent is Grid { FlowDirection: FlowDirection.LeftToRight },
                "The file dialog's path box stays left to right.");
            Save(RealAppHost.Capture(d), "ar-file-dialog");
        });

        foreach (var (locale, name) in new[] { (Locale.HeIL, "he-IL"), (Locale.FaIR, "fa-IR"), (Locale.UrPK, "ur-PK") })
        {
            AppDoors.Language(window, locale);
            Require(window.FlowDirection == FlowDirection.RightToLeft, name + " turns the main window right to left.");
            Save(RealAppHost.Capture(window), name + "-scan");
        }

        // Hindi, Dutch, Thai and Indonesian stay left to right. Devanagari and Thai fall back to a system face, so
        // the shots are checked for vowel and tone marks clipped above the line in the grid, tabs and device card tiles.
        foreach (var (locale, name) in new[] { (Locale.HiIN, "hi-IN"), (Locale.NlNL, "nl-NL"), (Locale.ThTH, "th-TH"), (Locale.IdID, "id-ID") })
        {
            AppDoors.Language(window, locale);
            Require(window.FlowDirection == FlowDirection.LeftToRight, name + " keeps the main window left to right.");
            Save(RealAppHost.Capture(window), name + "-scan");
            AppDoors.Focus(grid);
            AppDoors.SelectRow(grid, 1);
            Require(AppDoors.Key(window, Key.Apps), name + ": the Menu key opened the device card.");
            var ltrCard = AppDoors.OpenMenus().Last();
            Require(ltrCard.FlowDirection == FlowDirection.LeftToRight, name + ": the device card opens left to right.");
            Save(RealAppHost.Capture(ltrCard), name + "-device-card");
            AppDoors.Close(ltrCard);
        }
        var ltrMenu = AppDoors.LanguageMenu(window);
        Save(RealAppHost.Capture(ltrMenu), "id-ID-language-menu");
        AppDoors.Close(ltrMenu);

        // Picking a language of the other direction turns the open language menu with the window and moves it
        // to the rail's new side, still open, instead of leaving it mirrored in the old corner.
        foreach (var (from, to, direction) in new[]
            { (Locale.IdID, Locale.HeIL, FlowDirection.RightToLeft), (Locale.HeIL, Locale.EnUS, FlowDirection.LeftToRight) })
        {
            AppDoors.Language(window, from);
            var open = AppDoors.LanguageMenu(window);
            var row = AppDoors.Descendants(open).OfType<RadioButton>().First(r => (string)r.Tag == to.ToString());
            ((ISelectionItemProvider)UIElementAutomationPeer.CreatePeerForElement(row).GetPattern(PatternInterface.SelectionItem)).Select();
            RealAppHost.Pump(700);
            var after = AppDoors.OpenMenus().LastOrDefault();
            Require(after is not null, to + ": the language menu stays open after the switch.");
            Require(after!.FlowDirection == direction, to + ": the open language menu turns " + direction + ".");
            double menuMid = after.PointToScreen(new Point(after.ActualWidth / 2, 0)).X - window.PointToScreen(new Point()).X;
            bool onLeft = menuMid < window.ActualWidth / 2;
            Require(onLeft == (direction == FlowDirection.LeftToRight), to + ": the open language menu sits beside the rail's new side.");
            Save(RealAppHost.Capture(after), to + "-language-menu-after-switch");
            AppDoors.Close(after);
        }

        AppDoors.Language(window, Locale.EnUS);
        Require(window.FlowDirection == FlowDirection.LeftToRight, "English turns the window back.");
        Require(grip.TranslatePoint(new Point(), window).X > window.ActualWidth / 2, "The grip returns to the bottom-right corner.");

        // 98SE's caption band has no spare room under it, so the picker's path row sits below it.
        AppDoors.Theme(window, Theme.SE98);
        AppDoors.Dialog<KillerScan.Controls.FileDialog>(() => AppDoors.Key(window, Key.E, ModifierKeys.Control),
            d => Save(RealAppHost.Capture(d), "98se-file-dialog"));
        AppDoors.Theme(window, Theme.Black);
        Console.WriteLine("PASS: Arabic, Hebrew, Persian and Urdu on the real app, plus Hindi, Dutch, Thai and Indonesian left to right (1 selected).");
        Console.WriteLine("Right-to-left shots: " + _output);
    }

    private static KillerScan.Controls.ScanWorkspace Workspace(MainWindow window) =>
        (KillerScan.Controls.ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;

    private static void Save(System.Windows.Media.Imaging.BitmapSource image, string name) => RealAppHost.Save(image, _output, name);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
