using System;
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
        Console.WriteLine("PASS: the Place card opens at its button wherever the window is.");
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
