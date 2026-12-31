using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// With the tabs at the bottom, the open tab and its page are one surface: the tab is as bright as the rows above it while the
/// list scrolls, and nothing crosses the place where they meet. In 98SE the tab has a frame on its left, right and foot.
/// Runs the real app and reads its pixels. Set KS_SURFACE_SHOTS to keep the pictures.
/// </summary>
internal static class BottomTabTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        AppDoors.Key(window, Key.Down, ModifierKeys.Alt | ModifierKeys.Shift);
        foreach (double size in new[] { 1.0, 1.25 })
        {
            AppDoors.AppSize(window, size);
            foreach (var theme in new[] { Theme.Light, Theme.Dark, Theme.SE98 })
            {
                AppDoors.Theme(window, theme);
                window.Width = Math.Round(1280 * size);
                window.Height = Math.Round(600 * size);
                foreach (string view in new[] { "scan", "services" })
                {
                    AppDoors.Tab(window, view);
                    RealAppHost.Pump(1200);
                    Check(window, theme, view, $"{theme} {size:P0} {view}", size, wrong);
                }
            }
        }
        AppDoors.Key(window, Key.Up, ModifierKeys.Alt | ModifierKeys.Shift);
        AppDoors.Theme(window, Theme.Dark);
        foreach (double size in new[] { 1.0, 1.25 })
        {
            AppDoors.AppSize(window, size);
            window.Width = 1000 * size;   // too narrow for the title bar, so the tabs stand on their page
            AppDoors.Tab(window, "services");
            RealAppHost.Pump(1200);
            CheckOnTop(window, size, wrong);
        }
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(" | ", wrong));
        Console.WriteLine("PASS: the open tab at the bottom is its page's own surface.");
    }

    private static void Check(MainWindow window, Theme theme, string view, string where, double size, List<string> wrong)
    {
        BitmapSource shot = RealAppHost.Capture(window);
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is { Length: > 0 } folder)
            RealAppHost.Save(shot, folder, "bottom-" + where.Replace(" ", "-").Replace("%", ""));
        var strip = (Panel)typeof(MainWindow).GetField("_viewTabStrip", Any)!.GetValue(window)!;
        var tab = strip.Children.OfType<FrameworkElement>().Single(t => (string)t.Tag == view);
        Rect at = tab.TransformToAncestor(window).TransformBounds(new Rect(tab.RenderSize));
        // The marker stroke fills the open tab, so the tab's own surface is read from a picture without it.
        var stroke = AppDoors.Descendants(tab).OfType<KillerFamily.Theming.MarkerBack>().Single();
        stroke.Opacity = 0;
        BitmapSource bare = RealAppHost.Capture(window);
        stroke.Opacity = 1;
        var grid =AppDoors.Descendants(window).OfType<DataGrid>().Where(g => g.IsVisible).OrderByDescending(g => g.ActualHeight).First();
        var scroller = AppDoors.Descendants(grid).OfType<ScrollViewer>().First();
        if (scroller.ScrollableHeight < 1) wrong.Add(where + ": the list has to scroll for this check.");

        // Two rows in the middle of the list, clear of its shadows, at the end of the name column. One is striped.
        var rows = AppDoors.Descendants(grid).OfType<DataGridRow>().Where(r => r.IsVisible).Skip(4).Take(2)
            .Select(r => r.TransformToAncestor(window).TransformBounds(new Rect(r.RenderSize))).ToList();
        double x = window.ActualWidth * 0.68;
        double[] page = rows.Select(r => Mean(shot, new Rect(x, r.Top + 4 * size, 120 * size, r.Height - 8 * size), surface: true)).ToArray();

        // The tab between its icon and its name, from the join to just inside its foot.
        var clear = new Rect(at.Left + 38 * size, at.Top + 2, 16 * size, at.Height - 7 * size);
        double face = Mean(bare, new Rect(clear.Left, clear.Top + 4 * size, clear.Width, clear.Height - 4 * size));   // below the accent line
        double apart = page.Min(p => Math.Abs(p - face));
        Console.WriteLine($"{where}: tab {face:0.0}, rows {string.Join(" and ", page.Select(p => p.ToString("0.0")))}.");
        // Film grain alone moves it by two or so.
        if (apart > 3.5) wrong.Add($"{where}: the open tab's face is {face:0.0} and its page is {page[0]:0.0} or {page[1]:0.0}");

        double[] glow = AccentRows(shot, at.Left + at.Width * 0.3, 12, at);
        if (theme == Theme.Dark) CheckAccent(window, shot, tab, glow.Take(3), where, wrong);

        // Every line of the tab is as bright as the rest of it. A seam or a fade down the face isn't.
        for (int y = (int)Math.Ceiling(clear.Top); y < (int)clear.Bottom; y++)
        {
            double line = Mean(bare,new Rect(at.Left + 34 * size, y, at.Width * 0.5 - 70 * size, 1));
            if (Math.Abs(line - face) > 9) { wrong.Add($"{where}: a line {y - at.Top:0} px under the join is {line:0.0} on a face of {face:0.0}"); break; }
        }

        if (theme != Theme.SE98) return;
        double middle = at.Top + at.Height / 2;
        double Darkest(double from, double to) => Enumerable.Range((int)from, Math.Max(1, (int)(to - from))).Min(c => Mean(shot, new Rect(c, middle - 4, 1, 8)));
        if (Darkest(at.Left, at.Left + 3) > 160) wrong.Add($"{where}: the open tab has no frame on its left");
        if (Darkest(at.Right - 3, at.Right + 1) > 160) wrong.Add($"{where}: the open tab has no frame on its right");
        double foot = Enumerable.Range((int)at.Bottom - 4, 6).Min(y => Mean(shot, new Rect(at.Left + 20, y, 40, 1)));
        if (foot > 160) wrong.Add($"{where}: the open tab has no frame at its foot");
    }

    /// <summary>A stroke in the accent fills the open tab, and no line crosses the place where the tab meets its page.</summary>
    private static void CheckAccent(MainWindow window, BitmapSource shot, FrameworkElement tab, IEnumerable<double> join, string where, List<string> wrong)
    {
        var mark = AppDoors.Descendants(tab).OfType<KillerFamily.Theming.MarkerBack>().Single();
        // Between the icon and the name and near the tab's right end, where there is nothing but the stroke.
        Rect at = tab.TransformToAncestor(window).TransformBounds(new Rect(tab.RenderSize));
        double stroke = new[] { at.Left + at.Width * 0.22, at.Right - at.Width * 0.15 }.Min(x =>
        {
            double[] ink = AccentRows(shot, x, 4, at);
            return ink.Skip(ink.Length / 3).Take(ink.Length / 3).Average();
        });
        double line = join.Max();
        Console.WriteLine($"{where}: the stroke is {stroke:0} orange, the join {line:0}.");
        if (!mark.IsVisible || stroke < 40) wrong.Add($"{where}: the open tab isn't filled by its stroke ({stroke:0})");
        if (line > 12) wrong.Add($"{where}: a line in the accent crosses the join ({line:0})");
    }

    /// <summary>The same with the tabs on top.</summary>
    private static void CheckOnTop(MainWindow window, double size, List<string> wrong)
    {
        var shot = RealAppHost.Capture(window);
        var strip = (Panel)typeof(MainWindow).GetField("_viewTabStrip", Any)!.GetValue(window)!;
        var tab = strip.Children.OfType<FrameworkElement>().Single(t => (string)t.Tag == "services");
        Rect at = tab.TransformToAncestor(window).TransformBounds(new Rect(tab.RenderSize));
        double[] glow = AccentRows(shot, at.Left + at.Width * 0.3, 12, at);
        CheckAccent(window, shot, tab, glow.Skip(glow.Length - 3), $"Dark {size:P0}, tabs on top", wrong);
    }

    /// <summary>How orange each row of a part of the picture is. The tests run with the orange accent.</summary>
    private static double[] AccentRows(BitmapSource shot, double left, double wide, Rect rows)
    {
        double scale = shot.PixelWidth / shot.Width;
        int x = (int)Math.Round(left * scale), y = (int)Math.Round(rows.Top * scale), w = (int)(wide * scale), h = (int)Math.Round(rows.Height * scale);
        var pixels = new byte[w * h * 4];
        new FormatConvertedBitmap(shot, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(x, y, w, h), pixels, w * 4, 0);
        return Enumerable.Range(0, h).Select(row => Enumerable.Range(0, w).Average(i => (double)pixels[(row * w + i) * 4 + 2] - pixels[(row * w + i) * 4])).ToArray();
    }

    /// <summary>The average brightness of a part of the picture, 0 to 255. A row's text is left out.</summary>
    private static double Mean(BitmapSource shot, Rect part, bool surface = false)
    {
        double scale = shot.PixelWidth / shot.Width;
        int x = (int)Math.Round(part.X * scale), y = (int)Math.Round(part.Y * scale), w = Math.Max(1, (int)Math.Round(part.Width * scale)), h = Math.Max(1, (int)Math.Round(part.Height * scale));
        var pixels = new byte[w * h * 4];
        new FormatConvertedBitmap(shot, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(x, y, w, h), pixels, w * 4, 0);
        var levels = Enumerable.Range(0, w * h).Select(i => (pixels[i * 4] + pixels[i * 4 + 1] + pixels[i * 4 + 2]) / 3.0).ToList();
        if (!surface) return levels.Average();
        // Text is far from the surface it stands on, and film grain is near it.
        double usual = levels.OrderBy(l => l).ElementAt(levels.Count / 2);
        return levels.Where(l => Math.Abs(l - usual) < 30).Average();
    }
}
