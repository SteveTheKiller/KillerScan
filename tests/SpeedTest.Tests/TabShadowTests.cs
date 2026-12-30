using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// One shadow runs around the pane and the open view's tab, with the tabs in the title bar and below the page: as dark
/// on the tab's left as on its right, even down the pane's side, and nothing on the tab itself. 98SE has none.
/// It is the same with the side panel open and closed. A tab never starts left of the pane: before that, the tabs leave the title bar.
/// </summary>
internal static class TabShadowTests
{
    private static readonly List<string> Failures = [];

    internal static void Run(MainWindow window)
    {
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        if (shots is { Length: > 0 }) Directory.CreateDirectory(shots); else shots = null;
        window.Width = 1700;
        window.Height = 800;
        // A fresh profile opens with the tabs below the page. Alt+Shift+Up moves them into the title bar.
        foreach (string place in new[] { "below", "above" })
        {
            if (place == "above") AppDoors.Key(window, Key.Up, ModifierKeys.Alt | ModifierKeys.Shift);
            foreach (var theme in new[] { Theme.Light, Theme.Dark, Theme.SE98 })
            {
                AppDoors.Theme(window, theme);
                Look(window, theme, "services", $"tab-shadow-{place}-{theme}", $"{theme}, tabs {place}", shots);
            }
            AppDoors.Theme(window, Theme.Light);
            string first = (string)Strip(window).Children.OfType<FrameworkElement>().First().Tag;
            foreach (string panel in new[] { "one way", "the other way" })
            {
                AppDoors.Click((System.Windows.Controls.Primitives.ButtonBase)window.FindName("SidebarToggleBtn"));
                RealAppHost.Pump(900);
                string open = ((ColumnDefinition)window.FindName("SidebarCol")).ActualWidth > 120 ? "open" : "closed";
                foreach (string tab in new[] { first, "services" })
                    Look(window, Theme.Light, tab, $"tab-shadow-{place}-panel-{open}-{tab}", $"Light, tabs {place}, side panel {open}, {tab}", shots);
            }
        }
        if (Failures.Count > 0) throw new Exception(string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: one even shadow runs around the page and its open tab, in the title bar and below the page.");
    }

    private static Panel Strip(MainWindow window) =>
        (Panel)typeof(MainWindow).GetField("_viewTabStrip", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;

    private static void Look(MainWindow window, Theme theme, string tab, string picture, string when, string? shots)
    {
        AppDoors.Tab(window, tab);
        RealAppHost.Pump(900);
        RealAppHost.Save(RealAppHost.Capture(window), shots, picture);
        Check(window, theme, tab, when);
    }

    private static void Check(MainWindow window, Theme theme, string opened, string when)
    {
        var (with, wide) = Greens(window);
        window.Resources["PaneShadowOpacity"] = 0.0;
        var (without, _) = Greens(window);
        window.Resources.Remove("PaneShadowOpacity");
        RealAppHost.Pump(200);
        int Dark(double x, double y) => without[(int)y * wide + (int)x] - with[(int)y * wide + (int)x];

        Rect tab = Bounds(Strip(window).Children.OfType<FrameworkElement>().First(each => (each.Tag as string) == opened), window);
        Rect page = Bounds((FrameworkElement)window.FindName("DevicesPane"), window);
        double middle = tab.Top + tab.Height / 2;
        // The tab is cut by hand, so each side leans a few pixels in or out. The shadow is darkest right at the paper.
        int Beside(double edge) => Enumerable.Range(-8, 15).Max(step => Dark(edge + step, middle));
        int left = Beside(tab.Left), right = Beside(tab.Right), on = Dark(tab.Left + 14, middle);
        // Beside the page, clear of its corners: on the window's side, where nothing else stands.
        int[] side = [.. Enumerable.Range(0, (int)(page.Height - 48) / 4).Select(step => Dark(page.Right + 1, page.Top + 24 + step * 4))];
        Console.WriteLine($"{when}: {left} left of the tab, {right} right of it, {side.Min()} to {side.Max()} down the page's side. The tab starts {tab.Left - page.Left:0} from the page's left side.");
        if (theme == Theme.SE98)
        {
            if (without.Zip(with, (a, b) => Math.Abs(a - b)).Max() != 0) Failures.Add($"{when}: there is a soft shadow, and Windows 98 had none.");
            return;
        }
        int least = theme == Theme.Light ? 8 : 2;
        if (left < least || right < least) Failures.Add($"{when}: the open tab has {left} levels of shadow on its left and {right} on its right.");
        if (Math.Abs(left - right) > 6) Failures.Add($"{when}: the shadow is lopsided, {left} left of the open tab and {right} right of it.");
        if (on != 0) Failures.Add($"{when}: {on} levels of shadow lie on the open tab.");
        if (side.Min() < least || side.Max() - side.Min() > 6) Failures.Add($"{when}: the shadow goes from {side.Min()} to {side.Max()} down the page's side.");
    }

    private static (int[] Greens, int Wide) Greens(MainWindow window)
    {
        RealAppHost.Pump(200);
        var picture = RealAppHost.Capture(window);
        var pixels = new int[picture.PixelWidth * picture.PixelHeight];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return ([.. pixels.Select(pixel => pixel >> 8 & 0xFF)], picture.PixelWidth);
    }

    private static Rect Bounds(FrameworkElement part, Window window) =>
        part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
}
