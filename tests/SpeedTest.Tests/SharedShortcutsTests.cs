using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Shell;

/// <summary>
/// The keys every Killer Tools app has: Alt+Shift+K the theme menu, Alt+Shift+J the language menu, Shift+F12 the release
/// notes and Ctrl+Q the end of the program, by the way the tray's Exit takes. A terminal with the keyboard keeps Ctrl+Q.
/// </summary>
internal static class SharedShortcutsTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;
    private const ModifierKeys AltShift = ModifierKeys.Alt | ModifierKeys.Shift;

    internal static void Run(MainWindow window)
    {
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        // The link itself would open a browser.
        int notes = 0;
        typeof(MainWindow).GetField("_openReleaseNotes", Any)?.SetValue(window, new Action(() => notes++));

        AppDoors.Tab(window, "scan");
        Menus(window, "with the device list");
        AppDoors.Key(window, Key.F12, ModifierKeys.Shift);
        Require(notes == 1, $"Shift+F12 opens the release notes once, not {notes} times.");
        AppDoors.Key(window, Key.F12);
        AppDoors.Key(window, Key.F12, ModifierKeys.Shift);
        Require(notes == 2, "Shift+F12 opens the release notes from the About card too.");
        AppDoors.Key(window, Key.Escape);
        RealAppHost.Pump(400);
        Hints(window);

        // Something is running, so an exit has to ask.
        AppDoors.Tab(window, "watch");
        AppDoors.Tab(window, "terminal");
        var terminal = (KillerScan.Terminal.TerminalControl)typeof(MainWindow).GetField("_terminalControl", Any)!.GetValue(window)!;
        AppDoors.Focus(terminal);
        Require(ReferenceEquals(Keyboard.FocusedElement, terminal), "The terminal has the keyboard.");
        bool? taken = null;
        KeyEventHandler watch = (_, e) => taken = e.Handled;
        window.AddHandler(Keyboard.PreviewKeyDownEvent, watch, handledEventsToo: true);
        var asked = ExitQuestionTests.Asked(() => AppDoors.Key(window, Key.Q, ModifierKeys.Control), false);
        Require(asked.Count == 0 && taken == false && !closed, $"Ctrl+Q stays the terminal's: {asked.Count} questions, taken {taken}.");
        AppDoors.Key(window, Key.F12, ModifierKeys.Shift);
        Require(notes == 2 && taken == false, "Shift+F12 stays the terminal's, as F12 does.");
        window.RemoveHandler(Keyboard.PreviewKeyDownEvent, watch);
        Menus(window, "with a terminal");

        AppDoors.Tab(window, "scan");
        AppDoors.Focus((DataGrid)((FrameworkElement)typeof(MainWindow).GetField("_scanWorkspace", Any)!.GetValue(window)!).FindName("ResultsGrid"));
        // Twice: a No must not leave the key dead.
        for (int i = 1; i <= 2; i++)
        {
            ExitQuestionTests.One(ExitQuestionTests.Asked(() => AppDoors.Key(window, Key.Q, ModifierKeys.Control), false), $"Ctrl+Q (time {i})", "Keep Alive watch");
            Require(!closed && window.IsVisible && window.Opacity == 1, "After No the window is still open.");
        }
        // An exit, so it doesn't go to the tray.
        App.SetSetting(KillerFamily.Shell.CloseToTray.SettingName, "1");
        ExitQuestionTests.One(ExitQuestionTests.Asked(() => AppDoors.Key(window, Key.Q, ModifierKeys.Control), true), "Ctrl+Q, answered Yes", "Keep Alive watch");
        App.SetSetting(KillerFamily.Shell.CloseToTray.SettingName, "0");
        Require(closed, "After Yes the program ends, also when closing goes to the tray.");
        Console.WriteLine("PASS: Alt+Shift+K, Alt+Shift+J, Shift+F12 and Ctrl+Q do what their buttons do, and a terminal keeps Ctrl+Q.");
    }

    private static void Menus(MainWindow window, string where)
    {
        var languages = (ContextMenu)window.FindName("LangMenu");
        foreach (var (key, what) in new[] { (Key.K, "theme"), (Key.J, "language") })
        {
            Require(!AppDoors.OpenMenus().Any(), $"No menu is open before the {what} key.");
            AppDoors.Key(window, key, AltShift);
            RealAppHost.Pump(400);
            var open = AppDoors.OpenMenus().ToList();
            Require(open.Count == 1 && ReferenceEquals(open[0], languages) == (what == "language")
                && (what == "language" || AppDoors.Descendants(open[0]).Contains((DependencyObject)window.FindName("ThemeRadios"))),
                $"Alt+Shift+{key} opens the {what} menu {where}, found {open.Count} open.");
            AppDoors.Close(open[0]);
            RealAppHost.Pump(300);
        }
    }

    // The buttons name their keys, and a screen reader still says what they are.
    private static void Hints(MainWindow window)
    {
        foreach (var (name, keys, says) in new[] { ("ThemeButton", "(Alt+Shift+K)", "Str_TT_Theme"), ("LangButton", "(Alt+Shift+J)", "Str_TT_Language"),
            ("AboutVersionBlock", "(Shift+F12)", "Str_KS_ReleaseNotes") })
        {
            var part = (FrameworkElement)window.FindName(name);
            string word = KillerScan.Services.LocaleManager.Loc(says);
            string tip = part.ToolTip is TextBlock text ? string.Concat(text.Inlines.OfType<Run>().Select(run => run.Text)) : part.ToolTip?.ToString() ?? "";
            Require(tip == word + " " + keys, $"{name}'s tooltip is \"{tip}\", want \"{word} {keys}\".");
            if (part is ButtonBase) Require(AutomationProperties.GetName(part) == word, $"A screen reader calls {name} \"{AutomationProperties.GetName(part)}\", want \"{word}\".");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
