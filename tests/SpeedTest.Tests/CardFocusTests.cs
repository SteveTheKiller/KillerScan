using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using KillerScan.Shell;

/// <summary>
/// The F1 and About cards give the keyboard back when they close (Controls/OverlayFocus.cs): to the control that had it, or
/// to the window when none did, as right after the start. Their focus ring goes with them.
/// </summary>
internal static class CardFocusTests
{
    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        var scan = AppDoors.Descendants(window).OfType<Button>().First(button => button.Name == "ScanBtn");
        foreach (var (key, name, title) in new[] { (Key.F1, "ShortcutsOverlay", "F1"), (Key.F12, "AboutOverlay", "About") })
        {
            var card = (UIElement)window.FindName(name);
            foreach (var before in new UIElement?[] { null, scan, window, null })
            {
                Keyboard.ClearFocus();
                if (before == window) { FocusManager.SetFocusedElement(window, null); Keyboard.Focus(window); }
                else if (before != null) AppDoors.Focus(before);
                RealAppHost.Pump(200);
                string had = before == null ? "nothing" : before == window ? "the window" : "the Scan button";
                AppDoors.Key(window, key);
                RealAppHost.Pump(600);
                // On a link, which WPF leaves with the keyboard when it is hidden. A hidden button loses it by itself.
                var link = AppDoors.Descendants(card).OfType<TextBlock>().Where(text => text.IsVisible)
                    .SelectMany(text => text.Inlines.OfType<Hyperlink>()).First();
                link.Focus();
                RealAppHost.Pump(200);
                if (!card.IsVisible || !ReferenceEquals(Keyboard.FocusedElement, link)) wrong.Add($"{title}: the open card doesn't have the keyboard.");
                AppDoors.Key(window, Key.Escape);
                RealAppHost.Pump(900);
                var now = Keyboard.FocusedElement;
                bool right = before != null ? ReferenceEquals(now, before) : now == null || ReferenceEquals(now, window);
                if (card.IsVisible || !right) wrong.Add($"{title}, after {had} had the keyboard: {now?.GetType().Name ?? "nothing"} has it now.");
                int rings = before != null ? 0 : AppDoors.Descendants(window).OfType<UIElement>()
                    .Count(part => part.GetType().FullName == "KillerFamily.Accessibility.FocusRing" && part.IsVisible);
                if (rings > 0) wrong.Add($"{title}, after {had} had the keyboard: a focus ring is left over.");
            }
        }
        Pages(window, wrong);
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: the F1 and About cards give the keyboard back when they close, and leave no focus ring. No page has a ring around it.");
    }

    /// <summary>With the keyboard in the device table or on the History page, a cell has the ring and the page has none.</summary>
    private static void Pages(MainWindow window, List<string> wrong)
    {
        string? folder = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is { Length: > 0 } set ? set : null;
        if (SystemParameters.HighContrast) return;
        AppDoors.Key(window, Key.F6);
        Look("devices", "ResultsGrid");
        AppDoors.Key(window, Key.H, ModifierKeys.Control);
        var list = (ListBox)window.FindName("HistoryList");
        list.SelectedItem = list.Items.OfType<KillerScan.Services.ScanHistoryEntry>().First(entry => !entry.IsSpeedTest);
        RealAppHost.Pump(800);
        AppDoors.Click(AppDoors.Descendants(window).OfType<Button>().First(button => button.Name == "HistoryAllViewButton"));
        RealAppHost.Pump(400);
        Look("history", "HistoryAllGrid");

        void Look(string page, string name)
        {
            var grid = AppDoors.Descendants(window).OfType<DataGrid>().First(one => one.Name == name && one.IsVisible);
            AppDoors.Focus(grid);
            // WPF shows a ring only after a real key press, which no test can send to a window that isn't in front. So this
            // turns on WPF's own switch for always showing them, and asks for the ring of what has the keyboard.
            var hidden = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var always = typeof(KeyboardNavigation).GetProperty("AlwaysShowFocusVisual", hidden)!;
            var navigation = typeof(KeyboardNavigation).GetProperty("Current", hidden)!.GetValue(null);
            var show = typeof(KeyboardNavigation).GetMethod("ShowFocusVisual", hidden, null, [typeof(DependencyObject)], null)!;
            object before = always.GetValue(null)!;
            always.SetValue(null, true);
            try
            {
                Count("cell", (DependencyObject)Keyboard.FocusedElement, expected: 1);
                // Tab stops on the table itself when it has no devices.
                Count("table", grid, expected: 0);
            }
            finally { always.SetValue(null, before); }

            void Count(string at, DependencyObject element, int expected)
            {
                show.Invoke(navigation, [element]);
                RealAppHost.Pump(300);
                var rings = AppDoors.Descendants(window).OfType<KillerFamily.Accessibility.FocusRing>().Where(ring => ring.IsVisible).ToList();
                RealAppHost.Save(RealAppHost.Capture(window), folder, $"keyboard-{page}-{at}");
                if (rings.Count != 1 || rings.Count(ring => !ring.ContrastOnly) != expected)
                    wrong.Add($"{page}, keyboard on the {at}: {rings.Count} rings, {rings.Count(ring => ring.ContrastOnly)} of them for high contrast only.");
            }
        }
    }
}
