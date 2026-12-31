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
using KillerScan.Controls;
using KillerScan.Services;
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
        // Keys cut from paper, and 98SE's plain ones.
        foreach (Theme theme in new[] { Theme.Dark, Theme.SE98 })
        {
            AppDoors.Theme(window, theme);
            Walks(window, theme);
            AppDoors.Key(window, Key.Escape);
            RealAppHost.Pump(400);
        }
        AppDoors.Theme(window, Theme.Dark);
        Words(window);
        NextTheme(window);
    }

    /// <summary>In every language, a key with a shortcut says what it does in words that can be read, or has its stroke alone.</summary>
    private static void Words(MainWindow window)
    {
        var wrong = new List<string>();
        var alone = new SortedDictionary<string, List<string>>();
        int read = 0;
        // Shared with KillerShell and KillerUI, whose words for them come later.
        string[] later = { "Ctrl + E", "Ctrl + Shift + E", "Ctrl + Shift + X", "Ctrl + Shift + G", "Ctrl + Shift + J", "Ctrl + Alt + H", "Shift + F10", "Menu",
            "Alt + Shift + +", "Alt + Shift + -", "Alt + Shift + 0", "Ctrl + Shift + +", "Ctrl + Shift + -", "Ctrl + Shift + 0", "F1", "F12" };
        AppDoors.Key(window, Key.F1);
        AppDoors.ShortcutView(window, map: true);
        foreach (Locale locale in Enum.GetValues(typeof(Locale)))
        {
            LocaleManager.Apply(locale);
            // Every view is built as it's shown.
            AppDoors.ShortcutView(window, map: false);
            AppDoors.ShortcutView(window, map: true);
            foreach (var layer in AppDoors.Descendants((Panel)window.FindName("ShortcutMapRows")).OfType<ToggleButton>().ToList())
            {
                layer.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                window.UpdateLayout();
                foreach (var paper in AppDoors.Descendants((Panel)window.FindName("ShortcutMapRows")).OfType<PaperKey>().ToList())
                {
                    string name = AutomationProperties.GetName((UIElement)paper.Parent), words = "";
                    if (name.Length == 0) continue;
                    // The line under the board has room for all of it.
                    var line = ((Panel)window.FindName("ShortcutMapRows")).Children.OfType<TextBlock>().Last();
                    var whole = new TextBlock { Text = name, FontFamily = line.FontFamily, FontSize = line.FontSize };
                    System.Windows.Media.TextOptions.SetTextFormattingMode(whole, System.Windows.Media.TextFormattingMode.Display);
                    whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    if (whole.DesiredSize.Width > line.Width) wrong.Add($"{locale}: the line has {line.Width:0} px and needs {whole.DesiredSize.Width:0} for \"{name}\".");
                    words = AppDoors.Descendants(paper).OfType<TextBlock>().Last().Text;
                    string keys = name.Substring(0, name.IndexOf("  ", StringComparison.Ordinal));
                    if (words.Trim().Length > 0)
                    {
                        read++;
                        // As it's drawn: every word whole, and the stroke under what is printed on the key.
                        var texts = AppDoors.Descendants(paper).OfType<TextBlock>().ToList();
                        TextBlock cap = texts[0], said = texts[texts.Count - 1];
                        foreach (string word in words.Split(' ', '-').Where(w => w.All(c => c < 0x0E00)))
                        {
                            var one = new System.Windows.Media.FormattedText(word, System.Globalization.CultureInfo.CurrentUICulture, said.FlowDirection,
                                new System.Windows.Media.Typeface(said.FontFamily, said.FontStyle, said.FontWeight, said.FontStretch), said.FontSize, System.Windows.Media.Brushes.Black, null,
                                System.Windows.Media.TextOptions.GetTextFormattingMode(said), 1);
                            if (one.Width > said.ActualWidth + 0.5) wrong.Add($"{locale} {keys}: \"{word}\" is {one.Width:0.0} px wide and has {said.ActualWidth:0.0}.");
                        }
                        double top = said.TranslatePoint(new Point(), paper).Y, foot = cap.TranslatePoint(new Point(0, cap.ActualHeight), paper).Y;
                        if (top < foot - 4) wrong.Add($"{locale} {keys}: \"{words}\" starts at {top:0.0} px, and \"{cap.Text}\" ends at {foot:0.0}.");
                        if (paper.WordSize < 9) wrong.Add($"{locale} {keys}: \"{words}\" is {paper.WordSize} px.");
                    }
                    else if (alone.TryGetValue(keys, out var more)) more.Add(locale.ToString());
                    else alone[keys] = new List<string> { locale.ToString() };
                }
            }
        }
        LocaleManager.Apply(Locale.EnUS);
        AppDoors.Key(window, Key.Escape);
        RealAppHost.Pump(400);
        foreach (var one in alone)
        {
            Console.WriteLine($"stroke alone: {one.Key} in {one.Value.Count}: {string.Join(" ", one.Value)}");
            if (!later.Contains(one.Key)) wrong.Add($"{one.Key} has no words in {string.Join(", ", one.Value)}.");
        }
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine($"PASS: {read} keys have words of 9 px or more, over all layers and languages.");
    }

    /// <summary>A theme that comes while the map is open brings its own keys, and the picked layer stays.</summary>
    private static void NextTheme(MainWindow window)
    {
        AppDoors.Key(window, Key.F1);
        AppDoors.ShortcutView(window, map: true);
        var board = (Panel)window.FindName("ShortcutMapRows");
        ToggleButton Second() => AppDoors.Descendants(board).OfType<ToggleButton>().ElementAt(1);
        Second().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        foreach (Theme theme in new[] { Theme.Light, Theme.SE98, Theme.Dark })
        {
            ThemeManager.Apply(theme);
            RealAppHost.Pump(300);
            bool cut = AppDoors.Descendants(board).OfType<PaperKey>().Any();
            var buttons = (Button)window.FindName("ShortcutMapViewButton");
            if (cut != (theme != Theme.SE98)) throw new InvalidOperationException($"{theme}: the keys are {(cut ? "cut from paper" : "plain")}.");
            if (buttons.IsVisible == cut) throw new InvalidOperationException($"{theme}: the two view buttons are {(cut ? "still there" : "gone")}.");
            if (Second().IsChecked != true) throw new InvalidOperationException($"{theme}: the picked layer is gone.");
        }
        AppDoors.Key(window, Key.Escape);
        Console.WriteLine("PASS: the open map takes the next theme's keys and stays on its layer.");
    }

    private static void Walks(MainWindow window, Theme theme)
    {
        var wrong = new List<string>();
        void Check(bool right, string what) { if (!right) wrong.Add($"{theme}: {what}"); }

        AppDoors.Key(window, Key.F1);
        AppDoors.ShortcutView(window, map: true);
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
        Console.WriteLine($"PASS: {theme}: Tab stops on all {plain} lit keys of the keyboard map and on all {ctrl} with Ctrl, and the line and a screen reader name each one.");
    }
}
