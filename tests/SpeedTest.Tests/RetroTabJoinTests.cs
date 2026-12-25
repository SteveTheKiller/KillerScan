using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// 98SE with the tabs above the page, in the real window at several display scales and app sizes: the active tab and its
/// page are one surface, with no line between them, and the first tab's left edge runs straight down into the page's.
/// </summary>
internal static class RetroTabJoinTests
{
    internal static void Run(MainWindow window)
    {
        AppDoors.Theme(window, Theme.SE98);
        window.SetTabPlacement(false);
        var failures = new List<string>();
        foreach (bool scanRow in new[] { false, true })
        {
            window.SetTabsInTitleBar(scanRow);
            RealAppHost.Pump(500);
            foreach (double display in new[] { 1.0, 1.25, 1.5, 1.75, 2.0 }) At(display, 1);
            foreach (double size in new[] { 1.05, 1.1, 1.25, 1.5 }) At(1, size);
            At(1.25, 1.1);
            At(1.5, 1.25);
        }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
        Console.WriteLine("PASS: 98SE's active tab runs into its page with no line at every display scale and app size.");

        void At(double display, double size)
        {
            VisualTreeHelper.SetRootDpi(window, new DpiScale(display, display));
            AppDoors.AppSize(window, size);
            Relayout(window);
            RealAppHost.Pump(500);
            // The tabs share the title bar with the scan bar while they fit it, and there no tab stands on the page's edge.
            bool ownRow = !(bool)Field(window, "_tabsInTitle");
            string where = $"At {display * 100:0}% display and {size * 100:0}% app size, {(ownRow ? "in their own row" : "in the title bar")},";

            var tab = ((System.Windows.Controls.Panel)Field(window, "_viewTabStrip")).Children.OfType<ViewTab>().First();
            var page = (FrameworkElement)window.FindName("DevicesPane");
            if (tab.View != "scan") throw new InvalidOperationException("The first tab is not Devices.");
            var shot = RealAppHost.Capture(window);
            double left = tab.TranslatePoint(new Point(0, 0), window).X * display, right = tab.TranslatePoint(new Point(tab.ActualWidth, 0), window).X * display;
            int top = (int)Math.Round(page.TranslatePoint(new Point(0, 0), window).Y * display);
            // Beside the tab's right edge, clear of its title: from the tab's face, over the page's edge, into the page.
            Color[] down = Column(shot, (int)right - (int)Math.Round(16 * display * size), top - 8, (int)Math.Round(16 * display));
            if (down.Distinct().Count() != 1) failures.Add($"{where} the active tab and its page are not one surface: {Say(down)}.");
            if (!ownRow) return;
            // Every row from under the tab's cut corner into the page: the strip, then white, then #dfdfdf, then the face.
            int from = (int)Math.Round(tab.TranslatePoint(new Point(0, 0), window).Y * display) + (int)Math.Ceiling(3 * display);
            for (int x = (int)Math.Round(left) - 1; x < Math.Round(left) + 2 * Math.Ceiling(display) + 1; x++)
            {
                Color[] edge = Column(shot, x, from, top + (int)Math.Round(12 * display) - from);
                if (edge.Distinct().Count() != 1) failures.Add($"{where} the left edge jogs or blurs {x - (int)Math.Round(left)} in: {Say(edge)}.");
            }
        }
    }

    private static void Relayout(DependencyObject at)
    {
        if (at is UIElement element) { element.InvalidateMeasure(); element.InvalidateArrange(); element.InvalidateVisual(); }
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) Relayout(VisualTreeHelper.GetChild(at, i));
    }

    private static Color[] Column(BitmapSource shot, int x, int y, int rows)
    {
        var pixels = new byte[rows * 4];
        shot.CopyPixels(new Int32Rect(x, y, 1, rows), pixels, 4, 0);
        return Enumerable.Range(0, rows).Select(i => Color.FromRgb(pixels[i * 4 + 2], pixels[i * 4 + 1], pixels[i * 4])).ToArray();
    }

    /// <summary>The colors in order with how many rows each has, as #c0c0c0 x7.</summary>
    private static string Say(Color[] colors)
    {
        var runs = new List<string>();
        for (int i = 0; i < colors.Length;)
        {
            int j = i;
            while (j < colors.Length && colors[j] == colors[i]) j++;
            runs.Add($"#{colors[i].R:x2}{colors[i].G:x2}{colors[i].B:x2} x{j - i}");
            i = j;
        }
        return string.Join(", ", runs);
    }

    private static object Field(object on, string name) =>
        on.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(on)!;
}
