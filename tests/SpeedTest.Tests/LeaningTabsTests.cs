using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// An open sidebar that pushes the page in under the title bar's tabs (Shell/TitleBarTabs.cs): the tabs lean after the page on
/// every step, the open one stands on it, and every name stays whole, or the tabs go to their own row. They stay upright
/// while the sidebar is shut, where the page reaches past them, and in 98SE.
/// </summary>
internal static class LeaningTabsTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Run(MainWindow window)
    {
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        var wrong = new List<string>();
        void Check(bool ok, string what) { if (!ok) wrong.Add(what); }
        const ModifierKeys side = ModifierKeys.Alt | ModifierKeys.Shift;
        AppDoors.Key(window, Key.Up, side);
        AppDoors.Theme(window, Theme.Dark);
        window.Width = 1700; window.Height = 700;
        RealAppHost.Pump(900);
        var strip = (Panel)Field(window, "_viewTabStrip")!;
        var band = (FrameworkElement)Field(window, "_viewTabBand")!;
        var pane = (FrameworkElement)window.FindName("DevicesPane");
        var column = (ColumnDefinition)window.FindName("SidebarCol");
        ViewTab[] Tabs() => strip.Children.OfType<ViewTab>().ToArray();
        bool InTitle() => ReferenceEquals(band.Parent, window.FindName("TitleBarGrid"));
        bool Leans() => Tabs().Any(tab => CutTab.GetLean(tab) is not null);
        void Sidebar(bool open)
        {
            if ((bool)Field(window, "_sidebarCollapsed")! == open) window.GetType().GetMethod("ToggleSidebar", Any)!.Invoke(window, null);
            RealAppHost.Pump(900);
        }
        double X(FrameworkElement on, double x) => on.TranslatePoint(new Point(x, 0), window).X;

        // What a row that leans owes: the open tab's foot is on the page, at its edge for the last one, and no name is cut.
        void Row(string when)
        {
            double from = X(pane, 0), to = X(pane, pane.ActualWidth);
            foreach (ViewTab tab in Tabs())
            {
                if (CutTab.GetLean(tab) is not { } lean) { wrong.Add($"{when}: {tab.View} doesn't lean."); return; }
                double Edge(double at) => X(tab, at - lean.Left);
                double first = Edge(lean.Start[0].X), last = Edge(lean.End[0].X);
                Check(Math.Abs(tab.ActualWidth - lean.Width) < 1.01, $"{when}: {tab.View} is {tab.ActualWidth:0.#} wide, its place is {lean.Width:0.#}.");
                bool shown = tab.View == (string)Field(window, "_workspaceView")!;
                Check(lean.Open == shown, $"{when}: {tab.View} is cut as {(lean.Open ? "the open" : "a closed")} tab.");
                if (shown) Check(first > from - 1 && last < to + 1, $"{when}: {tab.View} stands at {first:0.#} to {last:0.#}, its page at {from:0.#} to {to:0.#}.");
                // Only the open tab stands on the page's edge. A closed one at the end has no side to be seen.
                if (shown && tab == Tabs().Last()) Check(Math.Abs(last - to) < 1.01, $"{when}: the row ends at {last:0.#}, the page at {to:0.#}.");
                var box = (FrameworkElement)((FrameworkElement)tab.Title.Parent).Parent;
                Check(box.ActualWidth > tab.Title.ActualWidth - 0.6, $"{when}: the name of {tab.View} is cut, {box.ActualWidth:0.#} of {tab.Title.ActualWidth:0.#}.");
                double icon = X(tab.Caption, 0), end = X(tab.Title, tab.Title.ActualWidth);
                Check(icon > Edge(lean.NameFrom) - 1.01 && end < Edge(lean.NameTo) + 1.01,
                    $"{when}: icon and name of {tab.View} are at {icon:0.#} to {end:0.#}, their room is {Edge(lean.NameFrom):0.#} to {Edge(lean.NameTo):0.#}.");
            }
        }

        // On the left the sidebar ends far before the tabs.
        Sidebar(true);
        Check(InTitle() && !Leans(), "A sidebar on the left, which ends before the tabs, makes them lean.");
        RealAppHost.Save(RealAppHost.Capture(window), shots, "lean-left");
        Sidebar(false);
        AppDoors.Key(window, Key.Right, side);
        RealAppHost.Pump(900);
        Check(InTitle() && !Leans(), "The tabs lean while the sidebar is shut.");
        string Places() => string.Join(" ", Tabs().Select(tab => $"{X(tab, 0):0.#}+{tab.ActualWidth:0.#}/{X(tab.Title, 0):0.#}"));
        string shut = Places();
        RealAppHost.Save(RealAppHost.Capture(window), shots, "lean-shut");

        Sidebar(true);
        Check(InTitle(), "At 1700 the tabs have room over the page and stay in the title bar.");
        foreach (string view in new[] { "scan", "services", "topology", "watch", "terminal" })
        {
            AppDoors.Tab(window, view);
            RealAppHost.Pump(400);
            Row("open, " + view);
            RealAppHost.Save(RealAppHost.Capture(window), shots, "lean-" + view);
        }
        AppDoors.Tab(window, "scan");
        RealAppHost.Pump(300);

        // The slide, step by step: the row is right in the same layout pass and not a picture later.
        double open = column.ActualWidth;
        foreach (double part in new[] { 0.85, 0.7, 0.9, 1 })
        {
            column.Width = new GridLength(open * part);
            window.UpdateLayout();
            if (X(pane, pane.ActualWidth) < X(strip, strip.ActualWidth) - 1) Row($"sidebar at {part:P0}");
        }

        Sidebar(false);
        Check(!Leans() && Places() == shut, $"With the sidebar shut again the tabs are at {Places()}, before it opened at {shut}.");

        AppDoors.Theme(window, Theme.SE98);
        RealAppHost.Pump(600);
        Sidebar(true);
        Check(!Leans(), "98SE's tabs lean.");
        AppDoors.Theme(window, Theme.Light);
        RealAppHost.Pump(600);
        Row("Light, after 98SE");
        RealAppHost.Save(RealAppHost.Capture(window), shots, "lean-light");
        Sidebar(false);
        RealAppHost.Save(RealAppHost.Capture(window), shots, "lean-light-shut");
        Sidebar(true);

        // Narrower: every name whole up there, and then the row below.
        bool left = false;
        for (double wide = 1680; wide >= 1100 && !left; wide -= 40)
        {
            window.Width = wide;
            RealAppHost.Pump(350);
            left = !InTitle();
            if (!left && Leans()) Row($"{wide:0} wide");
            if (left)
            {
                Console.WriteLine($"The tabs leave the title bar at {wide:0} with the sidebar open.");
                Check(!Leans(), "The tabs still lean in their own row.");
                RealAppHost.Pump(600);
                Check(!InTitle(), $"At {wide:0} the tabs go back and forth.");
            }
        }
        Check(left, "The tabs never left the title bar.");
        window.Width = 1700;
        RealAppHost.Pump(600);
        Check(InTitle(), "The tabs don't come back to the title bar of a wide window.");
        Row("1700 wide again");

        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong.Distinct()));
        Console.WriteLine("PASS: the title bar's tabs lean after the page beside an open sidebar.");
    }

    private static object? Field(object on, string name) => on.GetType().GetField(name, Any)!.GetValue(on);
}
