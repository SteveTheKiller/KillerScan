using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// 98SE's title bar has the kit's height at every app size, 27 at 100%, and the scan bar's buttons are fitted into it: as tall
/// as the window's own buttons, on whole pixels, with as many over them as under them. Set KS_SURFACE_SHOTS to keep pictures.
/// </summary>
internal static class ClassicBarTests
{
    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        window.Width = 1500;
        AppDoors.Theme(window, Theme.SE98);
        var root = (Grid)window.FindName("RootGrid");
        double display = VisualTreeHelper.GetDpi(window).DpiScaleY;
        // The kit's bar, in pixels at a display scale of 100%. Killendar and KillerBench have the same.
        foreach (var (size, tall) in new[] { (0.7, 19), (0.8, 22), (0.9, 25), (1.0, 27), (1.1, 30), (1.25, 34), (1.5, 41), (1.75, 48), (2.0, 54) })
        {
            AppDoors.AppSize(window, size);
            RealAppHost.Pump(200);
            double bar = root.RowDefinitions[0].ActualHeight * display;
            string at = $"98SE at {size * 100:0}%, ";
            if (display == 1 && Math.Abs(bar - tall) > 0.01) wrong.Add($"{at}the title bar is {bar:0.##} px, the kit's is {tall}.");
            double top = root.TranslatePoint(new Point(0, 0), window).Y * display;
            Rect On(FrameworkElement part)
            {
                Rect box = part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
                return new Rect(box.X * display, box.Y * display - top, box.Width * display, box.Height * display);
            }
            var scan = (Control)typeof(MainWindow).GetField("_scanWorkspace", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;
            DependencyObject up = (DependencyObject)window.FindName("CloseGlyph");
            while (up is not Button) up = VisualTreeHelper.GetParent(up);
            Rect close = On((Button)up);
            foreach (string name in new[] { "ScanBtn", "ScanMenuButton", "LocationButton", "FilterToggleButton" })
            {
                Rect button = On((FrameworkElement)scan.FindName(name));
                if (Math.Abs(button.Height - close.Height) > 0.05) wrong.Add($"{at}{name} is {button.Height:0.##} px tall, the window's buttons {close.Height:0.##}.");
                double over = button.Top, under = bar - button.Bottom;
                if (Math.Abs(over - under) > 0.05 || Math.Abs(over - Math.Round(over)) > 0.05) wrong.Add($"{at}{name} has {over:0.##} px over it and {under:0.##} under it.");
            }
            Save(window, $"bar-{size * 100:0}");
        }
        AppDoors.AppSize(window, 1);
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: 98SE's title bar has the kit's height at nine app sizes, and the scan bar's buttons fill it as the window's own do.");
    }

    private static void Save(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        var dpi = VisualTreeHelper.GetDpi(window);
        var all = new RenderTargetBitmap((int)(window.ActualWidth * dpi.DpiScaleX), (int)(window.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        all.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new CroppedBitmap(all, new Int32Rect(0, 0, all.PixelWidth, Math.Min(all.PixelHeight, 90)))));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
