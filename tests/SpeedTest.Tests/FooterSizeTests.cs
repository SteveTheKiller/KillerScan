using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The footer grows and shrinks with the app size as the title bar does: its height, every text in it, the scan light and the
/// grip, which stays in its corner. The status and the network's detail are fitted to the room there is at that size.
/// Set KS_SURFACE_SHOTS to keep a picture of the footer at each size.
/// </summary>
internal static class FooterSizeTests
{
    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        T Named<T>(string name) where T : FrameworkElement => (T)window.FindName(name);
        Rect On(FrameworkElement part) => part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
        void Near(double want, double found, double slack, string what)
        {
            if (Math.Abs(want - found) > slack) wrong.Add($"{what}: {found:0.##} instead of {want:0.##}.");
        }

        window.Width = 1500;
        RealAppHost.Pump(300);
        // The demo network is another one in every run, and the pictures are compared.
        Named<TextBlock>("StatusText").Text = "Ready";
        Named<TextBlock>("NetworkFooter").Text = "192.168.1.20";
        Named<TextBlock>("NetworkFooterAdapter").Text = "  Ethernet";
        Named<TextBlock>("NetworkFooterSpeed").Text = "  1 Gbps";
        RealAppHost.Pump(200);

        var root = Named<Grid>("RootGrid");
        string[] parts = ["StatusText", "VersionLabel", "FooterCopyright", "NetworkFooter", "NetworkFooterIcon", "ScanLight", "ResizeGripDots"];
        foreach (var theme in new[] { Theme.SE98, Theme.Dark, Theme.Light, Theme.TrashPolka })
        {
            AppDoors.Theme(window, theme);
            AppDoors.AppSize(window, 1);
            Named<TextBlock>("StatusText").Text = "Ready";   // the app size stands there after a change
            RealAppHost.Pump(80);
            Save(window, $"{theme}-100");
            var first = parts.ToDictionary(p => p, p => On(Named<FrameworkElement>(p)));
            Rect all = On(root);
            Near(24, root.RowDefinitions[3].ActualHeight, 0.01, $"{theme} at 100%, the footer's height");
            foreach (double size in new[] { 0.8, 1.25, 1.5, 2, 1 })
            {
                AppDoors.AppSize(window, size);
                Save(window, $"{theme}-{size * 100:0}{(size == 1 ? "-again" : "")}");
                string at = $"{theme} at {size * 100:0}%, ";
                Near(24 * size, root.RowDefinitions[3].ActualHeight, 0.5, at + "the footer's height");
                foreach (string part in parts)
                    Near(first[part].Height * size, On(Named<FrameworkElement>(part)).Height, 1.1, at + part + "'s height");
                Rect grip = On(Named<FrameworkElement>("ResizeGripDots")), was = first["ResizeGripDots"], copyright = On(Named<FrameworkElement>("FooterCopyright"));
                Near((all.Right - was.Right) * size, all.Right - grip.Right, 0.6, at + "the grip's room to the right");
                Near((all.Bottom - was.Bottom) * size, all.Bottom - grip.Bottom, 0.6, at + "the grip's room below");
                Near((was.Left - first["FooterCopyright"].Right) * size, grip.Left - copyright.Right, 1.1, at + "the room between the copyright and the grip");

                // A long status takes the room up to the version cell and no more, and the cell keeps to its half of the footer.
                var status = Named<TextBlock>("StatusText");
                status.Text = string.Concat(Enumerable.Repeat("A status far too long for the footer. ", 12));
                RealAppHost.Pump(80);
                double gap = On(Named<FrameworkElement>("VersionCell")).Left - On(status).Right;
                if (gap < 4 * size || gap > 60 * size) wrong.Add($"{at}a long status ends {gap:0.#} before the version cell.");
                if (Named<TextBlock>("NetworkFooterAdapter").IsVisible && On(Named<FrameworkElement>("NetworkFooterGroup")).Left < all.Left + all.Width / 2 - 1)
                    wrong.Add(at + "the network's detail runs into the left half of the footer.");
                status.Text = "Ready";
                RealAppHost.Pump(80);
            }
            foreach (string part in parts)
                if (On(Named<FrameworkElement>(part)) != first[part]) wrong.Add($"{theme}: back at 100%, {part} isn't where it was.");
        }
        AppDoors.AppSize(window, 1);
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: the footer, its texts, the scan light and the grip grow and shrink with the app size in four themes, and are the same again at 100%.");
    }

    private static void Save(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
        RealAppHost.Pump(300);
        Directory.CreateDirectory(folder);
        var dpi = VisualTreeHelper.GetDpi(window);
        var all = new RenderTargetBitmap((int)(window.ActualWidth * dpi.DpiScaleX), (int)(window.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        all.Render(window);
        int tall = Math.Min(all.PixelHeight, 80);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new CroppedBitmap(all, new Int32Rect(0, all.PixelHeight - tall, all.PixelWidth, tall))));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
