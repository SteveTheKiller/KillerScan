using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The device filter in the real window: opening it leaves the target box its full width while the title bar has room, both
/// boxes stay clear of everything beside them in the narrowest window, and the target box is whole again afterwards. The
/// empty box says what it filters until it's typed in or has the keyboard.
/// </summary>
internal static class FilterBoxTests
{
    internal static void Run(MainWindow window)
    {
        var page = (ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
        var target = (TextBox)page.FindName("SubnetInput");
        var filter = (FrameworkElement)page.FindName("FilterBox");
        var toggle = (Button)page.FindName("FilterToggleButton");
        var input = (TextBox)page.FindName("FilterInput");
        var hint = (TextBlock)page.FindName("FilterHint");
        var location = (Button)page.FindName("LocationButton");
        var wrong = new List<string>();
        int seen = 0;
        window.WindowState = WindowState.Normal;
        window.Height = 640;
        foreach (var (theme, size) in new[] { (Theme.Dark, 1.0), (Theme.SE98, 1.0), (Theme.Dark, 1.25) })
        {
            AppDoors.Theme(window, theme);
            AppDoors.AppSize(window, size);
            foreach (double width in new[] { 1100 * size, window.MinWidth * size, 1100 * size })
            {
                window.Width = width;
                RealAppHost.Pump(500);
                double before = target.ActualWidth;
                Check($"{theme} at {width:0}, closed", before == 220, $"the target box is {before:0} wide");

                page.FocusFilter();
                RealAppHost.Pump(500);
                Check($"{theme} at {width:0}, open", width > 1000 ? target.ActualWidth == before && filter.ActualWidth == 150 : target.ActualWidth >= 120 && filter.ActualWidth >= 60,
                    $"the target box is {target.ActualWidth:0} wide instead of {before:0}, the filter {filter.ActualWidth:0}");
                Check($"{theme} at {width:0}, room between", Edge(location, true) <= Edge(toggle, false) && Edge(filter, true) <= window.ActualWidth,
                    $"the Location button ends at {Edge(location, true):0} and the filter button starts at {Edge(toggle, false):0}, the filter ends at {Edge(filter, true):0}");
                Check($"{theme} at {width:0}, hint while typing starts", !hint.IsVisible, "the hint is under the caret");

                target.Focus();
                RealAppHost.Pump(300);
                Check($"{theme} at {width:0}, hint", hint.IsVisible, "the empty box says nothing");
                input.Text = "printer";
                RealAppHost.Pump(200);
                Check($"{theme} at {width:0}, hint with text", !hint.IsVisible, "the hint is under the text");

                typeof(ScanWorkspace).GetMethod("CloseFilter", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null);
                RealAppHost.Pump(500);
                Check($"{theme} at {width:0}, closed again", target.ActualWidth == before, $"the target box is {target.ActualWidth:0} wide instead of {before:0}");
            }
        }
        AppDoors.AppSize(window, 1.0);
        if (wrong.Count > 0) throw new InvalidOperationException($"{wrong.Count} of {seen} filter box checks failed:\n  " + string.Join("\n  ", wrong));
        Console.WriteLine($"PASS: the filter box and the target box ({seen} checks).");

        void Check(string what, bool ok, string found) { seen++; if (!ok) wrong.Add($"{what}: {found}"); }
        double Edge(FrameworkElement part, bool right) => part.TranslatePoint(new Point(right ? part.ActualWidth : 0, 0), window).X;
    }
}
