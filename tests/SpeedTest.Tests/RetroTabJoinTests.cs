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
            if (scanRow) window.Width = 1900;   // room for them beside the scan bar
            RealAppHost.Pump(500);
            foreach (double display in new[] { 1.0, 1.25, 1.5, 1.75, 2.0 }) At(display, 1);
            foreach (double size in new[] { 1.05, 1.1, 1.25, 1.5 }) At(1, size);
            At(1.25, 1.1);
            At(1.5, 1.25);
        }
        // With the tabs under the page the edge is the same, so only its right side is looked at.
        window.SetTabPlacement(true);
        foreach (double display in new[] { 1.0, 1.25, 1.5, 2.0 })
        {
            Show(display, 1);
            string where = $"At {display * 100:0}% display, tabs at the bottom,";
            Edge(Picture(display, "bottom"), display, where, foot: false);
        }
        window.SetTabPlacement(false);
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
        Console.WriteLine("PASS: 98SE's active tab runs into its page with no line at every display scale and app size, and the page's edge has the kit's lines.");

        void Show(double display, double size)
        {
            VisualTreeHelper.SetRootDpi(window, new DpiScale(display, display));
            AppDoors.AppSize(window, size);
            Relayout(window);
            RealAppHost.Pump(500);
        }

        // Set KS_SURFACE_SHOTS to keep the pictures.
        BitmapSource Picture(double display, string name)
        {
            var shot = RealAppHost.Capture(window);
            if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is { Length: > 0 } folder)
            {
                System.IO.Directory.CreateDirectory(folder);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(shot));
                using var file = System.IO.File.Create(System.IO.Path.Combine(folder, $"{name}-{display * 100:0}.png"));
                png.Save(file);
            }
            return shot;
        }

        // The raised page's dark side, from the page outward: dark gray, then black, as many pixels of each as the kit has.
        void Edge(BitmapSource shot, double display, string where, bool foot)
        {
            var page = (FrameworkElement)window.FindName("DevicesPane");
            Point end = page.TranslatePoint(new Point(page.ActualWidth, page.ActualHeight), window);
            int right = (int)Math.Round(end.X * display), bottom = (int)Math.Round(end.Y * display), deep = (int)Math.Round(120 * display);
            var (gray, black) = display switch { 1.5 or 1.75 => (2, 1), 2.0 => (2, 2), _ => (1, 1) };
            if (display == 1.75) return;   // both lines may round either way there
            string want = string.Join(", ", $"#808080 x{gray}", $"#000000 x{black}");
            string side = Say(Row(shot, right - gray - black, bottom - deep, gray + black));
            if (side != want) failures.Add($"{where} the page's right edge is {side}, want {want}.");
            if (!foot) return;
            string under = Say(Column(shot, right - deep, bottom - gray - black, gray + black));
            if (under != want) failures.Add($"{where} the page's bottom edge is {under}, want {want}.");
        }

        void At(double display, double size)
        {
            Show(display, size);
            // The tabs share the title bar with the scan bar while they fit it, and there no tab stands on the page's edge.
            bool ownRow = !(bool)Field(window, "_tabsInTitle");
            string where = $"At {display * 100:0}% display and {size * 100:0}% app size, {(ownRow ? "in their own row" : "in the title bar")},";

            var tab = ((System.Windows.Controls.Panel)Field(window, "_viewTabStrip")).Children.OfType<ViewTab>().First();
            var page = (FrameworkElement)window.FindName("DevicesPane");
            if (tab.View != "scan") throw new InvalidOperationException("The first tab is not Devices.");
            var shot = Picture(display, $"{(ownRow ? "row" : "title")}-{size * 100:0}");
            if (size == 1) Edge(shot, display, where, foot: true);
            double left = tab.TranslatePoint(new Point(0, 0), window).X * display, right = tab.TranslatePoint(new Point(tab.ActualWidth, 0), window).X * display;
            int top = (int)Math.Round(page.TranslatePoint(new Point(0, 0), window).Y * display);
            // Beside the tab's right edge, clear of its title: from the tab's face, over the page's edge, into the page.
            Color[] down = Column(shot, (int)right - (int)Math.Round(16 * display * size), top - 8, (int)Math.Round(16 * display));
            if (down.Distinct().Count() != 1) failures.Add($"{where} the active tab and its page are not one surface: {Say(down)}.");
            // Across the tab under its title: each edge is whole pixels of its own color, with nothing blended beside it.
            int line = (int)Math.Max(1, Math.Round(display)), l = (int)Math.Round(left), r = (int)Math.Round(right);
            Color[] across = Row(shot, l, top - 1 - line, r - l);
            string face = Say(new[] { across[across.Length / 2] }).Split(' ')[0];
            string sides = $"#ffffff x{line}, #dfdfdf x{line}, {face} x{r - l - 4 * line}, #808080 x{line}, #000000 x{line}";
            if (Say(across) != sides) failures.Add($"{where} across the open tab the colors are {Say(across)}, want {sides}.");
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

    private static Color[] Row(BitmapSource shot, int x, int y, int columns)
    {
        var pixels = new byte[columns * 4];
        shot.CopyPixels(new Int32Rect(x, y, columns, 1), pixels, columns * 4, 0);
        return Enumerable.Range(0, columns).Select(i => Color.FromRgb(pixels[i * 4 + 2], pixels[i * 4 + 1], pixels[i * 4])).ToArray();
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
