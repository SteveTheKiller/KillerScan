using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The five view tabs show their whole names in every language while the window has room for them, in the title bar and
/// in their own row, at 100% and 125% app size. Runs the real app.
/// </summary>
internal static class TabNameTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static void Run(MainWindow window)
    {
        var cut = new List<string>();
        int seen = 0, inTitle = 0;
        var strip = (Panel)typeof(MainWindow).GetField("_viewTabStrip", Any)!.GetValue(window)!;
        AppDoors.Key(window, Key.Up, ModifierKeys.Alt | ModifierKeys.Shift);
        foreach (double size in new[] { 1.0, 1.25 })
        {
            AppDoors.AppSize(window, size);
            foreach (var theme in new[] { Theme.Dark, Theme.SE98 })
            {
                AppDoors.Theme(window, theme);
                foreach (double width in new[] { 1200.0, 1480, 2000 })
                {
                    window.Width = Math.Round(width * size);
                    foreach (Locale locale in Enum.GetValues(typeof(Locale)))
                    {
                        LocaleManager.Apply(locale);
                        RealAppHost.Pump(150);
                        bool title = (bool)typeof(MainWindow).GetField("_tabsInTitle", Any)!.GetValue(window)!;
                        if (title) inTitle++;
                        foreach (FrameworkElement tab in strip.Children)
                        {
                            var name = AppDoors.Descendants(tab).OfType<TextBlock>().Single(t => t.Parent is StackPanel { Parent: Border { ClipToBounds: true } });
                            var clip = (Border)((StackPanel)name.Parent).Parent;
                            var icon = AppDoors.Descendants(tab).OfType<TextBlock>().First(t => t.FontFamily.Source.Contains("MDL2"));
                            seen++;
                            string where = $"{locale} {theme} {size:P0} {width:0} {(title ? "title bar" : "own row")}: {tab.Tag}, a tab {tab.ActualWidth:0} wide";
                            if (name.ActualWidth <= 0) cut.Add(where + " has no name.");
                            if (name.ActualWidth - clip.ActualWidth > 0.5) cut.Add($"{where}, shows {clip.ActualWidth:0} of {name.ActualWidth:0}.");
                            Rect n = On(clip, tab), i = On(icon, tab);
                            if (n.Left < i.Right - 0.5 && n.Right > i.Left + 0.5) cut.Add($"{where}, has its name on its icon.");
                        }
                    }
                }
            }
        }
        LocaleManager.Apply(Locale.EnUS);
        Console.WriteLine($"{seen} names read, the tabs were in the title bar {inTitle} times.");
        if (seen == 0 || inTitle == 0) throw new InvalidOperationException("The tabs were never read in the title bar.");
        if (cut.Count > 0) throw new InvalidOperationException($"{cut.Count} tab names are cut: " + string.Join(" | ", cut.Where((_, k) => k % Math.Max(1, cut.Count / 12) == 0)));
        Console.WriteLine("PASS: every tab shows its whole name.");
    }

    private static Rect On(FrameworkElement part, Visual tab) =>
        part.TransformToAncestor(tab).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));
}
