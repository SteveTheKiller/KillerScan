using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using KillerScan.Shell;

/// <summary>
/// The F1 keyboard map without a mouse (Shell/KeyboardMap.cs): Tab stops on each lit key, the line under the board says what
/// that key does, a screen reader gets the same words, and the layer picked with a button stays while Tab walks its keys.
/// </summary>
internal static class KeyboardMapTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        void Check(bool right, string what) { if (!right) wrong.Add(what); }

        AppDoors.Key(window, Key.F1);
        AppDoors.Click((Button)window.FindName("ShortcutMapViewButton"));
        RealAppHost.Pump(600);
        var board = (Panel)window.FindName("ShortcutMapRows");
        var layers = AppDoors.Descendants(board).OfType<ToggleButton>().ToList();
        // The last text under the rows of keys is the line.
        string Line() => board.Children.OfType<TextBlock>().LastOrDefault()?.Text.Trim() ?? "(there is no line)";
        FrameworkElement? Next(FocusNavigationDirection way = FocusNavigationDirection.Next)
        {
            (Keyboard.FocusedElement as UIElement)?.MoveFocus(new TraversalRequest(way));
            RealAppHost.Pump(60);
            return Keyboard.FocusedElement as FrameworkElement;
        }
        // Walks from the last layer button over the whole board, and checks each stop.
        int Walk(string layer)
        {
            layers.Last().Focus();
            var seen = new HashSet<FrameworkElement>();
            while (Next() is { } key && AppDoors.Descendants(board).Contains(key) && key is not ToggleButton && seen.Add(key))
            {
                string name = AutomationProperties.GetName(key);
                Check(name.Length > 0 && Line() == name.Trim(), $"{layer}: the key says \"{name}\" and the line \"{Line()}\".");
                Check(key.FocusVisualStyle == KillerFamily.Accessibility.AccessibleControls.FocusStyleFor(key), $"{layer}: \"{name}\" hasn't the family's focus ring.");
                Check(UIElementAutomationPeer.CreatePeerForElement(key) != null, $"{layer}: \"{name}\" never reaches a screen reader.");
            }
            layers.Last().Focus();
            RealAppHost.Pump(60);
            Check(Line() == "", $"{layer}: the line still says \"{Line()}\" after the focus left the keys.");
            return seen.Count;
        }
        int Lit() => ((IDictionary)((IDictionary)typeof(MainWindow).GetProperty("KbMap", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!)
            [typeof(MainWindow).GetField("_kbLayer", Any)!.GetValue(window)!]!).Count;

        int plain = Walk("Base");
        Check(plain == Lit() && plain > 0, $"Base: Tab stops on {plain} keys of {Lit()} lit ones.");
        layers[1].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        int ctrl = Walk("Ctrl");
        Check(ctrl == Lit() && ctrl > 0, $"Ctrl: Tab stops on {ctrl} keys of {Lit()} lit ones.");

        // The keys a person presses to walk: the picked layer stays, forward and backward.
        layers.Last().Focus();
        Next();
        string first = Line();
        AppDoors.Key(window, Key.Tab);
        Check(layers[1].IsChecked == true, "Tab took the board off the picked layer.");
        AppDoors.Key(window, Key.LeftShift, ModifierKeys.Shift);
        Check(layers[3].IsChecked == true, "Holding Shift doesn't show its layer.");
        Check(Keyboard.FocusedElement is FrameworkElement held && AppDoors.Descendants(board).Contains(held), "Holding Shift took the focus off the board.");
        AppDoors.Key(window, Key.Tab, ModifierKeys.Shift);
        Check(layers[1].IsChecked == true, "Shift+Tab walks the Shift layer instead of the picked one.");
        AppDoors.KeyUp(window, Key.LeftShift, ModifierKeys.None);
        Check(layers[1].IsChecked == true && Line() == first, $"Letting Shift go shows \"{Line()}\", want \"{first}\" on the picked layer.");

        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine($"PASS: Tab stops on all {plain} lit keys of the keyboard map and on all {ctrl} with Ctrl, and the line and a screen reader name each one.");
    }
}
