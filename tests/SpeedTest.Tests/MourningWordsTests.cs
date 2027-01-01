using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// In Mourning's eight colors the device type in a row under the mouse, and the red and the green of a Keep Alive card, can be
/// read on what the window draws behind them. The card's graph goes down in the red its words have.
/// </summary>
internal static class MourningWordsTests
{
    internal static void Run(MainWindow window)
    {
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        var wrong = new List<string>();
        var grid = AppDoors.Descendants(window).OfType<DataGrid>().First(g => g.Name == "ResultsGrid");
        // The mouse itself isn't on a hidden desktop, so the row is told that it is over it.
        var over = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;

        AppDoors.Theme(window, Theme.Mourning);
        foreach (Accent accent in Enum.GetValues(typeof(Accent)))
        {
            AppDoors.Accent(window, accent);
            AppDoors.Tab(window, "scan");
            AppDoors.ClearSelection(grid);
            var rows = AppDoors.Descendants(grid).OfType<DataGridRow>().Where(row => row.IsVisible).Take(12).ToList();
            foreach (var row in rows) row.SetValue(over, true);
            RealAppHost.Pump(200);
            var picture = RealAppHost.Capture(window);
            RealAppHost.Save(picture, shots, $"mourning-{accent}-rows");
            foreach (var row in rows)
            {
                string type = ((NetworkDevice)row.Item).DeviceType;
                var words = AppDoors.Descendants(row).OfType<TextBlock>().First(block => type.Length > 0 && block.Text == type);
                Check(picture, words, words.Foreground, $"{accent}, {type} under the mouse");
            }
            foreach (var row in rows) row.SetValue(over, false);

            AppDoors.Tab(window, "watch");
            RealAppHost.Pump(300);
            // Stopped, so no reply comes in between.
            var stop = AppDoors.Descendants(window).OfType<Button>().First(button => button.Name == "StopButton");
            if (stop.IsEnabled) AppDoors.Click(stop);
            var face = AppDoors.Descendants(window).OfType<Border>().First(border => border.IsVisible && border.Width == 264 && border.DataContext is WatchCard);
            var card = (WatchCard)face.DataContext;
            foreach (bool up in new[] { true, false })
            {
                string state = up ? "up" : "down";
                card.Update(new ConnectionSample("192.0.2.1"), up ? "Reply" : "No reply", up);
                card.LogEvent(DateTimeOffset.Now, card.State, up);
                RealAppHost.Pump(200);
                picture = RealAppHost.Capture(window);
                RealAppHost.Save(picture, shots, $"mourning-{accent}-watch-{state}");
                Check(picture, face, card.StateBrush, $"{accent}, a card that is {state}");
                Check(picture, AppDoors.Descendants(face).OfType<ScrollViewer>().First(), card.StateBrush, $"{accent}, the log of a card that is {state}");
                if (!up && Color(card.SparkBrush) != Color(card.StateBrush)) wrong.Add($"{accent}: the graph is {card.SparkBrush} and the words are {card.StateBrush}.");
                if (card.Events.Any(line => line.Up == up && Color(line.StateBrush) != Color(card.StateBrush))) wrong.Add($"{accent}: a line in the log kept another color's {state}.");
            }
        }
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong.Distinct()));
        Console.WriteLine("PASS: types under the mouse and Keep Alive's red and green can be read in every color of Mourning.");

        // The color the window draws most often there is what the words lie on.
        void Check(BitmapSource image, FrameworkElement place, Brush words, string where)
        {
            var root = (Visual)PresentationSource.FromVisual(place).RootVisual;
            var at = place.TransformToAncestor(root).TransformBounds(new Rect(place.RenderSize));
            at.Intersect(new Rect(0, 0, image.PixelWidth, image.PixelHeight));
            if (at.IsEmpty || at.Width < 4 || at.Height < 4) return;
            var area = new Int32Rect((int)at.X + 1, (int)at.Y + 1, (int)at.Width - 2, (int)at.Height - 2);
            var pixels = new byte[area.Width * area.Height * 4];
            image.CopyPixels(area, pixels, area.Width * 4, 0);
            var fill = Enumerable.Range(0, pixels.Length / 4).Select(i => System.Windows.Media.Color.FromRgb(pixels[i * 4 + 2], pixels[i * 4 + 1], pixels[i * 4]))
                .GroupBy(color => color).OrderByDescending(group => group.Count()).First().Key;
            double ratio = ColorContrast.Contrast(Color(words), fill);
            Console.WriteLine($"{where}: {ratio:F2}:1, {words} on {fill}.");
            if (ratio < 4.5) wrong.Add($"{where}: {ratio:F2}:1, {words} on {fill}.");
        }
        static Color Color(Brush brush) => ((SolidColorBrush)brush).Color;
    }
}
