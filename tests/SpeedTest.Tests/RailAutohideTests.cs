using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// Autohide rail in the real window: a folded sidebar's icons leave the window, the results take their room once, and the
/// icons come back over them when the mouse rests at that edge. Set KS_SURFACE_SHOTS to keep a picture per theme.
/// </summary>
internal static class RailAutohideTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static MainWindow _window = null!;
    private static Point? _mouse;

    internal static void Run(MainWindow window)
    {
        _window = window;
        _mouse = null;
        var rail = (RailAutohide)typeof(MainWindow).GetProperty("Autohide", Any)!.GetValue(window)!;
        // The pointer of a hidden desktop is nobody's, so the test says where it is.
        rail.Pointer = () => _mouse is { } at ? (at, false) : ((Point, bool)?)null;
        AppDoors.Theme(window, Theme.Dark);
        Require(!Away && Shown, "The rail stays until somebody turns Autohide rail on.");
        Rect usual = Pane;

        Tile("RailAutohide");
        Require(App.GetSetting("SidebarRailAutohide") == "1", "The choice is saved.");
        Require(Shown, "The rail left before the mouse did.");
        RealAppHost.Pump(1500);
        Rect folded = Pane;
        Require(!Shown && Column.ActualWidth == 0, "The folded rail left the window.");
        Require(Near(folded.Right, usual.Right) && Near(folded.Left, usual.Left - 32 + 4), $"The results took the rail's room, less the gap at the edge: {usual} became {folded}.");

        Rest(right: false);
        Require(rail.IsOut && Shown, "Resting at the edge brings the rail.");
        Require(Pane == folded, "The results don't move while the rail is out.");
        Leave();
        Require(!Shown && Pane == folded, "The rail goes when the mouse leaves, and the results stay.");

        // Its own card and the export card keep it out, with the mouse on them instead of on the rail.
        Rest(right: false);
        var toggle = (Button)window.FindName("SidebarToggleBtn");
        var card = ((FrameworkElement)window.FindName("SidebarToggleStrip")).ContextMenu!;
        card.PlacementTarget = toggle;
        card.IsOpen = true;
        _mouse = new Point(500, 300);
        RealAppHost.Pump(1500);
        Require(Shown, "The rail waits for its own card.");
        AppDoors.Close(card);
        RealAppHost.Pump(1500);
        Require(!Shown, "The rail goes once its card is closed.");

        // Opening gives the sidebar its usual place, and folding it again takes the rail away again.
        Click(toggle); RealAppHost.Pump(600);
        Require(!Away && Shown && Near(Pane.Right, usual.Right) && Column.ActualWidth > 100, "The sidebar opens beside the results.");
        Click(toggle); RealAppHost.Pump(2000);
        Require(Away && !Shown && Pane == folded, "Folding the sidebar takes the rail away.");

        // The free part of the rail is the chevron's too.
        var free = (RailToggle)typeof(MainWindow).GetField("_railToggle", Any)!.GetValue(window)!;
        void Press(double y) { free.Move(new Point(16, y)); free.Down(new Point(16, y)); free.Up(new Point(16, y)); free.Move(null); }
        Press(120); RealAppHost.Pump(600);
        Require(!Away && Column.ActualWidth > 100, "A click on the free part of the rail opens the sidebar.");
        Press(((FrameworkElement)window.FindName("RailButtons")).TranslatePoint(new Point(), (UIElement)window.FindName("RailGrid")).Y - 4); RealAppHost.Pump(600);
        Require(!Away && Column.ActualWidth > 100, "A click right above the first icon does nothing.");
        Press(120); RealAppHost.Pump(2000);
        Require(Away && !Shown && Pane == folded, "A click on the free part folds it again.");

        // Set another way halfway through the slide, the finished slide must not put the rail's room back.
        Click(toggle); RealAppHost.Pump(600);
        Click(toggle); RealAppHost.Pump(40);
        Tile("SideRight"); RealAppHost.Pump(2000);
        Require(Away && !Shown && Column.ActualWidth == 0, "A new side halfway through the slide leaves no gap.");
        Require(Near(Pane.Left, folded.Left) && Near(Pane.Right, folded.Right), $"Both sides are window edges now: {folded} became {Pane}.");
        Rest(right: true);
        Require(Shown, "The rail comes out on the right.");
        var strip = (FrameworkElement)window.FindName("SidebarToggleStrip");
        Require(strip.TranslatePoint(new Point(), Host).X > Host.ActualWidth - 38, "The rail is at the right edge.");
        Tile("SideLeft"); RealAppHost.Pump(2000);
        Require(Pane == folded && !Shown, "Back on the left the results are where they were.");

        AppDoors.Theme(window, Theme.SE98); RealAppHost.Pump(2000);
        Require(Away && Column.ActualWidth == 0 && Near(Pane.Left - Host.TranslatePoint(new Point(), window).X, 5), $"98SE keeps its own gap at the edge: {Pane}.");
        AppDoors.Theme(window, Theme.Dark); RealAppHost.Pump(2000);
        Require(Pane == folded, "Dark gets its gap back.");
        AppDoors.AppSize(window, 1.25); RealAppHost.Pump(500);
        Rest(right: false);
        Require(Shown && Near(strip.ActualWidth, 40), $"The rail comes out at another app size too, and grows with it: {strip.ActualWidth}.");
        AppDoors.AppSize(window, 1); Leave();

        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        if (shots is { Length: > 0 })
        {
            Directory.CreateDirectory(shots);
            foreach (double size in new[] { 1.25, 1.5 })
            {
                AppDoors.AppSize(window, size); RealAppHost.Pump(500);
                Rest(right: false);
                RealAppHost.Save(RealAppHost.Capture(window), shots, $"rail-Dark-{size * 100:0}-out");
            }
            AppDoors.AppSize(window, 1); Leave();
            foreach (Theme theme in new[] { Theme.Dark, Theme.Light, Theme.SE98, Theme.TrashPolka })
            {
                AppDoors.Theme(window, theme); Leave();
                RealAppHost.Save(RealAppHost.Capture(window), shots, $"rail-{theme}-away");
                Rest(right: false);
                RealAppHost.Save(RealAppHost.Capture(window), shots, $"rail-{theme}-out");
            }
            card.PlacementTarget = toggle;
            card.IsOpen = true; RealAppHost.Pump(500);
            RealAppHost.Save(RealAppHost.Capture(card), shots, "rail-card");
            AppDoors.Close(card);
            AppDoors.Theme(window, Theme.Dark); Leave();
        }

        Tile("RailAutohide"); RealAppHost.Pump(500);
        Require(App.GetSetting("SidebarRailAutohide") == "0" && !Away && Shown && Pane == usual, "Turned off, everything is where it was.");

        // The next window starts with the rail away.
        App.SetSetting("SidebarRailAutohide", "1");
        var next = new MainWindow { Width = 1000, Height = 700, Left = 0, Top = 0 };
        next.Show(); RealAppHost.Pump(800);
        Require(((ColumnDefinition)next.FindName("SidebarCol")).ActualWidth == 0
            && ((FrameworkElement)next.FindName("SidebarToggleStrip")).Opacity == 0, "A new window starts with the rail away.");
        next.Close();
        App.SetSetting("SidebarRailAutohide", "0");
        Console.WriteLine("PASS: Autohide rail on both sides, in 98SE and at another app size, with its card, the sidebar and a new window (1 selected).");    }

    private static Grid Host => (Grid)_window.FindName("ScaleHost");
    private static ColumnDefinition Column => (ColumnDefinition)_window.FindName("SidebarCol");
    private static bool Away => (bool)typeof(MainWindow).GetProperty("RailAway", Any)!.GetValue(_window)!;
    private static bool Shown => ((FrameworkElement)_window.FindName("SidebarToggleStrip")).Opacity > 0;

    private static Rect Pane
    {
        get
        {
            var pane = (FrameworkElement)_window.FindName("DevicesPane");
            return pane.TransformToAncestor(_window).TransformBounds(new Rect(pane.RenderSize));
        }
    }

    private static void Rest(bool right)
    {
        _mouse = new Point(right ? Host.ActualWidth - 2 : 2, 300);
        ((RailAutohide)typeof(MainWindow).GetProperty("Autohide", Any)!.GetValue(_window)!).Look();
        RealAppHost.Pump(1200);
    }

    private static void Leave() { _mouse = new Point(500, 300); RealAppHost.Pump(1500); }

    /// <summary>Clicks a tile of the sidebar's card, filled as it is when it opens.</summary>
    private static void Tile(string id)
    {
        var card = ((FrameworkElement)_window.FindName("SidebarToggleStrip")).ContextMenu!;
        card.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent));
        Click(CardMenuTestHelpers.CardButtons(card).OfType<Button>().Single(button => button.Uid == id));
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    private static bool Near(double a, double b) => Math.Abs(a - b) < 0.6;
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
