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
/// An open menu takes the mouse, so the app hands the wheel on to the device table when the pointer is over it.
/// The table then moves exactly as far as it does with no menu open: for one notch, and for several that arrive
/// before the table is laid out again.
/// </summary>
internal static class MenuWheelTests
{
    internal static void Run(MainWindow window)
    {
        window.Width = 1000; window.Height = 420;
        RealAppHost.Pump(400);
        var scan = AppDoors.Descendants(window).OfType<ScanWorkspace>().First(s => s.IsVisible);
        // The demo network's size is random per run; the largest of these always scrolls far enough.
        int seed = Enumerable.Range(1, 200).OrderByDescending(s => DemoData.Generate(new Random(s)).Devices.Count).First();
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        scan.GetType().GetField("_demoRng", any)!.SetValue(scan, new Random(seed));
        scan.GetType().GetMethod("GenerateDemoScan", any)!.Invoke(scan, null);
        RealAppHost.Pump(500);
        var grid = (DataGrid)scan.FindName("ResultsGrid");
        var view = AppDoors.Descendants(grid).OfType<ScrollViewer>().First();
        if (view.ScrollableHeight < 260) throw new InvalidOperationException($"The table is too short to scroll: {view.ScrollableHeight}.");

        // Hidden desktops have no pointer to move, so the window moves until the table is under where WPF sees it.
        var pointer = Mouse.GetPosition(grid);
        window.Left += pointer.X - grid.ActualWidth / 2; window.Top += pointer.Y - grid.ActualHeight / 2;
        RealAppHost.Pump(300);
        pointer = Mouse.GetPosition(grid);
        if (pointer.X < 0 || pointer.Y < 0 || pointer.X > grid.ActualWidth || pointer.Y > grid.ActualHeight)
            throw new InvalidOperationException($"The pointer isn't over the table: {pointer}.");

        double Moved(UIElement over, int notches)
        {
            view.ScrollToTop(); window.UpdateLayout(); RealAppHost.Pump(50);
            AppDoors.Wheel(over, -notches);
            window.UpdateLayout(); RealAppHost.Pump(50);
            return view.VerticalOffset;
        }

        double one = Moved(view, 1), two = Moved(view, 2);
        Console.WriteLine($"No menu open: one notch moves the table {one:0.#}, two move it {two:0.#}.");
        // The family's step is 40 pixels for each line of Windows' wheel setting.
        if (Math.Abs(one - 40 * SystemParameters.WheelScrollLines) > 1 || Math.Abs(two - 2 * one) > 1)
            throw new InvalidOperationException($"With no menu open, one notch moves the table {one:0.#} and two fast ones {two:0.#}, at {SystemParameters.WheelScrollLines} lines a notch.");

        var wrong = new List<string>();
        void Check(string name, Func<ContextMenu> open)
        {
            var menu = open();
            foreach (var (notches, expected) in new[] { (1, one), (2, two) })
            {
                double moved = Moved(menu, notches);
                if (Math.Abs(moved - expected) > 1) wrong.Add($"{name}, {notches} notch(es): {moved:0.#} instead of {expected:0.#}");
            }
            if (!menu.IsOpen) wrong.Add($"{name}: scrolling the table closed the menu");
            AppDoors.Close(menu);
        }

        Check("theme menu", () => AppDoors.ThemeMenu(window));
        Check("language menu", () => AppDoors.LanguageMenu(window));
        Check("export menu", () =>
        {
            AppDoors.Click((Button)scan.FindName("ExportButton"));
            RealAppHost.Pump(300);
            return AppDoors.OpenMenus().Last();
        });

        if (wrong.Count > 0) throw new InvalidOperationException("The wheel over the device table with a menu open:\n  " + string.Join("\n  ", wrong));
        Console.WriteLine("PASS: with a menu open the wheel moves the device table as far as without one.");
    }
}
