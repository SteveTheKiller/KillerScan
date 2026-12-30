using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The Place card hangs under its title-bar button wherever the window is: at the very top of the screen, as when it is
/// maximized or snapped, lower down, at a larger app size and right to left. Near the foot of the screen it opens above.
/// </summary>
internal static class TitleCardTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Run(MainWindow window)
    {
        var scan = (ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", Any)!.GetValue(window)!;
        var button = (Button)scan.FindName("LocationButton");
        window.Width = 1000; window.Height = 560; window.Left = 700;
        foreach (var theme in new[] { Theme.Dark, Theme.SE98 })
        {
            ThemeManager.Apply(theme); RealAppHost.Pump(400);
            foreach (bool rightToLeft in new[] { false, true })
            foreach (double size in new[] { 1.0, 1.25, 2.0 })
            {
                window.FlowDirection = rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                typeof(MainWindow).GetMethod("ApplyAppScale", Any)!.Invoke(window, new object[] { size, false });
                string at = theme + (rightToLeft ? ", right to left" : "") + ", size " + size;
                window.WindowState = WindowState.Maximized; RealAppHost.Pump(400);
                Hangs(scan, button, rightToLeft, at + ", maximized");
                window.WindowState = WindowState.Normal;
                foreach (double top in new[] { 0.0, 8, 200 })
                {
                    window.Top = top; RealAppHost.Pump(200);
                    Hangs(scan, button, rightToLeft, at + ", " + top + " from the top");
                }
                window.Top = SystemParameters.PrimaryScreenHeight - 120; RealAppHost.Pump(200);
                var (card, from) = Open(scan, button);
                Require(card.Bottom <= from.Top && card.Bottom >= from.Top - 4 && card.Top >= 0, $"{at}, low on the screen: the card opens above its button, not over it: card {card}, button {from}.");
            }
        }
        window.FlowDirection = FlowDirection.LeftToRight; window.Top = 0;
        foreach (double size in new[] { 1.0, 1.25 })
        {
            typeof(MainWindow).GetMethod("ApplyAppScale", Any)!.Invoke(window, new object[] { size, false }); RealAppHost.Pump(400);
            DetailsEndTogether(scan, button, size);
        }
        Console.WriteLine("PASS: the Place card opens at its button wherever the window is, and what its rows say at the right ends in one line.");
    }

    /// <summary>The scan counts and the saved scans' addresses share a column, and each ends at the card's right edge.</summary>
    private static void DetailsEndTogether(ScanWorkspace scan, Button button, double size)
    {
        typeof(ScanWorkspace).GetMethod("OpenLocationMenu", Any)!.Invoke(scan, null); RealAppHost.Pump(400);
        var menu = button.ContextMenu!;
        var details = menu.Items.OfType<DetailMenuItem>().Select(row => (FrameworkElement)row.Template.FindName("Gesture", row))
            .Where(text => text.IsVisible).Select(text => (Text: ((TextBlock)text).Text, Box: On(text))).ToList();
        string seen = string.Join(", ", details.Select(d => $"\"{d.Text}\" {d.Box.Left:0.#} to {d.Box.Right:0.#}"));
        Require(details.Count >= 3 && details.Max(d => d.Box.Width) > details.Min(d => d.Box.Width) + 10, $"The card has short and long details to compare: {seen}.");
        Require(details.Max(d => d.Box.Right) - details.Min(d => d.Box.Right) < 1.5, $"At {size * 100:0}% the details end in one line: {seen}.");
        menu.IsOpen = false; RealAppHost.Pump(200);
    }

    private static void Hangs(ScanWorkspace scan, Button button, bool rightToLeft, string where)
    {
        var (card, from) = Open(scan, button);
        Require(card.Top >= from.Bottom && card.Top <= from.Bottom + 4, $"{where}: the card hangs under its button: card {card}, button {from}.");
        double apart = rightToLeft ? card.Right - from.Right : card.Left - from.Left;
        Require(Math.Abs(apart) <= 1.5, $"{where}: the card lines up with its button: card {card}, button {from}.");
    }

    private static (Rect Card, Rect Button) Open(ScanWorkspace scan, Button button)
    {
        typeof(ScanWorkspace).GetMethod("OpenLocationMenu", Any)!.Invoke(scan, null); RealAppHost.Pump(400);
        var menu = button.ContextMenu!;
        Require(menu.IsOpen, "The Place card opens.");
        var both = (On((FrameworkElement)menu.Template.FindName("MenuRoot", menu)), On(button));
        menu.IsOpen = false; RealAppHost.Pump(200);
        return both;
    }

    private static Rect On(FrameworkElement part) => new(part.PointToScreen(new Point()), part.PointToScreen(new Point(part.ActualWidth, part.ActualHeight)));

    private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
