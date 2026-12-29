using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The F1 card's list has its scroll bar at the card's own edge, and never past it: in 98SE its lower arrow once hung out
/// under the card. Runs the real app in every theme.
/// </summary>
internal static class ShortcutListTests
{
    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        window.WindowState = WindowState.Normal;
        window.Width = 1100;
        window.Height = 640;   // low enough for a scroll bar
        foreach (Theme theme in Enum.GetValues(typeof(Theme)))
        {
            AppDoors.Theme(window, theme);
            AppDoors.Key(window, Key.F1);
            AppDoors.Click((Button)window.FindName("ShortcutListViewButton"));
            RealAppHost.Pump(500);
            var list = (ScrollViewer)window.FindName("ShortcutListHost");
            if (list.ComputedVerticalScrollBarVisibility != Visibility.Visible) wrong.Add($"{theme}: the list has no scroll bar.");
            DependencyObject up = list;
            while (up is not Border { BorderThickness: { Left: > 0 } }) up = VisualTreeHelper.GetParent(up);
            var card = (Border)up;
            var at = list.TransformToAncestor(card).TransformBounds(new Rect(list.RenderSize));
            double under = card.ActualHeight - card.BorderThickness.Bottom - at.Bottom, beside = card.ActualWidth - card.BorderThickness.Right - at.Right;
            if (under < -0.05 || under > 2.05) wrong.Add($"{theme}: the list ends {under:0.##} px above the card's lower edge.");
            if (beside < -0.05 || beside > 2.05) wrong.Add($"{theme}: the list ends {beside:0.##} px before the card's right edge.");
            AppDoors.Key(window, Key.Escape);
            RealAppHost.Pump(300);
        }
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: the shortcut list's scroll bar stands at the card's edge and inside it, in every theme.");
    }
}
