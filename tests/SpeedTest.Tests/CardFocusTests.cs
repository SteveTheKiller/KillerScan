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
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: the F1 and About cards give the keyboard back when they close, and leave no focus ring.");
    }
}
