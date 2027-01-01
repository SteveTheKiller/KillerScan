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
        // An enlarged app in a window that stays small: the open filter never lies over the button beside Scan.
        foreach (var (theme, size, width) in new[] { (Theme.Dark, 1.5, 1025.0), (Theme.Dark, 2.0, 1025.0), (Theme.SE98, 2.0, 1025.0), (Theme.Dark, 2.0, 1400.0) })
        {
            AppDoors.Theme(window, theme);
            AppDoors.AppSize(window, size);
            window.Width = width;
            RealAppHost.Pump(500);
            string at = $"{theme} at {size * 100:0}% in {width:0}";
            double before = target.ActualWidth;
            var name = (FrameworkElement)window.FindName(theme == Theme.SE98 ? "PlainTitle" : "LogoBar");
            Check($"{at}, room between while closed", Edge(location, true) <= Edge(toggle, false),
                $"the button beside Scan ends at {Edge(location, true):0} and the filter button starts at {Edge(toggle, false):0}, the target box is {before:0} wide");
            // Of the icon and the name in one piece, the icon alone stays.
            var mark = (AppMark)window.FindName("TitleMark");
            bool away = mark.HasPiece ? mark.Shows == AppMarkPart.Icon : name.Opacity == 0;
            Check($"{at}, the name", away == (theme == Theme.Dark && size == 2 && width < 1100), $"its opacity is {name.Opacity}, the piece shows {mark.Shows}");
            Save(window, $"filter-{theme}-{size * 100:0}-{width:0}-closed");
            page.FocusFilter();
            RealAppHost.Pump(500);
            Save(window, $"filter-{theme}-{size * 100:0}-{width:0}-open");
            Check($"{at}, room between", Edge(location, true) <= Edge(toggle, false),
                $"the button beside Scan ends at {Edge(location, true):0} and the filter button starts at {Edge(toggle, false):0}, the target box is {target.ActualWidth:0} wide, the filter {filter.ActualWidth:0}");
            Check($"{at}, filter in the window", Edge(filter, true) <= window.ActualWidth && filter.ActualWidth >= 60,
                $"the filter ends at {Edge(filter, true):0} and is {filter.ActualWidth:0} wide");
            typeof(ScanWorkspace).GetMethod("CloseFilter", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null);
            RealAppHost.Pump(500);
            Check($"{at}, closed again", target.IsVisible && Math.Abs(target.ActualWidth - before) < 1,$"the target box is {target.ActualWidth:0} wide instead of {before:0}");
        }
        // The name is away, the filter is open and the target box has given it its place: another theme, a view without the
        // filter and a wide window each find the bar whole.
        AppDoors.Theme(window, Theme.Dark);
        window.Width = 1025;
        RealAppHost.Pump(500);
        page.FocusFilter();
        RealAppHost.Pump(500);
        Check("Dark at 200% in 1025, the filter in the target box's place", !target.IsVisible, "the target box is still there");
        page.FocusTargets();
        RealAppHost.Pump(500);
        Check("asking for the target box", target.IsKeyboardFocusWithin && !filter.IsVisible, "the filter kept its place");
        page.FocusFilter();
        RealAppHost.Pump(500);
        AppDoors.Theme(window, Theme.SE98);
        RealAppHost.Pump(500);
        Check("98SE after Dark, room between", Edge(location, true) <= Edge(toggle, false), $"the button beside Scan ends at {Edge(location, true):0}, the filter button starts at {Edge(toggle, false):0}");
        AppDoors.Theme(window, Theme.Dark);
        RealAppHost.Pump(500);
        Check("Dark again, room between", Edge(location, true) <= Edge(toggle, false), $"the button beside Scan ends at {Edge(location, true):0}, the filter button starts at {Edge(toggle, false):0}");
        AppDoors.Key(window, System.Windows.Input.Key.H, System.Windows.Input.ModifierKeys.Control);
        RealAppHost.Pump(500);
        Check("Scan History, the target box", target.IsVisible && !toggle.IsVisible, $"the target box shows: {target.IsVisible}, the filter button: {toggle.IsVisible}");
        page.FocusFilter();
        window.Width = 1500;
        RealAppHost.Pump(500);
        AppDoors.AppSize(window, 1.0);
        typeof(ScanWorkspace).GetMethod("CloseFilter", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null);
        AppDoors.Key(window, System.Windows.Input.Key.F6, System.Windows.Input.ModifierKeys.None);
        RealAppHost.Pump(500);
        var wordmark = (FrameworkElement)window.FindName("LogoBar");
        Check("wide again, the name", wordmark.Opacity == 1 && wordmark.Margin.Right == 0 && wordmark.IsHitTestVisible
            && ((AppMark)window.FindName("TitleMark")).Shows == AppMarkPart.Whole,$"opacity {wordmark.Opacity}, margin {wordmark.Margin.Right}");
        Check("wide again, the target box", target.IsVisible && target.ActualWidth == 220, $"it is {target.ActualWidth:0} wide");
        if (wrong.Count > 0) throw new InvalidOperationException($"{wrong.Count} of {seen} filter box checks failed:\n  " + string.Join("\n  ", wrong));
        Console.WriteLine($"PASS: the filter box and the target box ({seen} checks).");

        void Check(string what, bool ok, string found) { seen++; if (!ok) wrong.Add($"{what}: {found}"); }
        double Edge(FrameworkElement part, bool right) => part.TranslatePoint(new Point(right ? part.ActualWidth : 0, 0), window).X;
    }

    // Set KS_SURFACE_SHOTS to keep pictures of the title bar.
    private static void Save(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
        System.IO.Directory.CreateDirectory(folder);
        var all = RealAppHost.Capture(window);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(
            new System.Windows.Media.Imaging.CroppedBitmap(all, new Int32Rect(0, 0, all.PixelWidth, Math.Min(all.PixelHeight, 110)))));
        using var file = System.IO.File.Create(System.IO.Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
