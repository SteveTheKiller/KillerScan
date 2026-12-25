using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KillerScan.Shell;

/// <summary>
/// The rail's theme and language buttons close their open menu. The press that closes a menu also reaches the button
/// with the same time stamp, and the button leaves it alone, or its click would open the menu again. KillerUI's
/// ThemePicker check covers the clicks themselves; this one covers that both buttons are wired.
/// </summary>
internal static class MenuSecondClickTests
{
    internal static void Run(MainWindow window)
    {
        Check(window, "ThemeButton", AppDoors.ThemeMenu(window));
        Check(window, "LangButton", AppDoors.LanguageMenu(window));
        Console.WriteLine("PASS: the press that closes the theme or language menu doesn't open it again.");
    }

    private static void Check(MainWindow window, string name, ContextMenu menu)
    {
        var button = (Button)window.FindName(name);
        Press(menu, Mouse.PreviewMouseDownOutsideCapturedElementEvent, 1000);
        AppDoors.Close(menu);
        if (!Press(button, UIElement.PreviewMouseLeftButtonDownEvent, 1000))
            throw new InvalidOperationException($"{name}: the press that closed the menu clicks the button too, which opens it again.");
        if (Press(button, UIElement.PreviewMouseLeftButtonDownEvent, 1200))
            throw new InvalidOperationException($"{name}: the next press doesn't reach the button.");
    }

    private static bool Press(UIElement on, RoutedEvent routed, int time)
    {
        var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, time, MouseButton.Left) { RoutedEvent = routed };
        on.RaiseEvent(args);
        return args.Handled;
    }
}
