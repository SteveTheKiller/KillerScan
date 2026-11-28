using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Controls;

/// <summary>
/// The active view tab's foot curves (Controls/TabSurfaceBorder.cs), rendered without a window at 125%. Off 100% the
/// tab's straight side ran on down beside the curve, and the side column and the face beside it met mid-pixel with
/// the strip showing through the seam (KillerPDF 1.9.8, Steve 2026-11-27).
/// </summary>
internal static class TabFootCurveTests
{
    internal static void Run()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                SideStopsWhereTheCurveStarts();
                NoSeamBesideTheSideOffAWholePixel();
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw failure;
        Console.WriteLine("PASS: the active tab's side ends where its foot curve starts and the face beside it has no seam at 125%.");
    }

    private static void SideStopsWhereTheCurveStarts()
    {
        var bitmap = Render(new Thickness(0));
        // Radius 8 on a 30-row tab: the curve leaves each side at row 22 and is clear of the side column from row 26,
        // device row 32.5 at 125%. Below that the side's columns (device 0-1 on the left, 248-249 on the right) are
        // the face, with none of the outline left.
        for (int y = 33; y <= 36; y++)
            foreach (int x in new[] { 1, 248, 249 })
            {
                Color c = At(bitmap, x, y);
                if (c.B - c.R >= 24) throw new Exception($"The side runs on below the curve's start at device ({x}, {y}): {c}.");
            }
        if (At(bitmap, 249, 20).B <= 200) throw new Exception($"The side above the curve is {At(bitmap, 249, 20)}.");
    }

    private static void NoSeamBesideTheSideOffAWholePixel()
    {
        // Nudged half a device pixel at 125%, the right side column ends on device 250.5, so that pixel is half side
        // column and half beside it. Rows 34-36 are below where the curve leaves the side and clear of the curve.
        var bitmap = Render(new Thickness(0.4, 0, 0, 0));
        for (int y = 34; y <= 36; y++)
        {
            Color c = At(bitmap, 250, y);
            if (c.R < 235 || c.G < 235 || c.B < 235) throw new Exception($"The face beside the side at device (250, {y}) is {c}, not white.");
        }
    }

    // A 200-wide white tab with 8px tops and a blue outline on a black strip, at 125%.
    private static RenderTargetBitmap Render(Thickness margin)
    {
        var tab = new TabSurfaceBorder
        {
            CornerRadius = new CornerRadius(8, 8, 0, 0),
            BorderThickness = new Thickness(1, 1, 1, 0),
            Padding = new Thickness(12, 3, 5, 3),
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0, 0, 255)),
            Width = 200,
            Margin = margin,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new Grid(),
        };
        var host = new Grid { Width = 220, Height = 30, Background = Brushes.Black, LayoutTransform = new ScaleTransform(1.25, 1.25) };
        host.Children.Add(tab);
        host.Measure(new Size(275, 37.5));
        host.Arrange(new Rect(0, 0, 275, 37.5));
        var bitmap = new RenderTargetBitmap(275, 38, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(host);
        return bitmap;
    }

    private static Color At(BitmapSource bitmap, int x, int y)
    {
        var pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
    }
}
