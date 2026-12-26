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
        CheckRail(window);
        Console.WriteLine("PASS: the press that closes the theme or language menu, or the rail's card, doesn't open it again.");
    }

    // A right click on the theme icon opens the rail's own card. Its release is what opens a card, so the second one is left alone.
    private static void CheckRail(MainWindow window)
    {
        var button = (Button)window.FindName("ThemeButton");
        var card = ((FrameworkElement)window.FindName("SidebarToggleStrip")).ContextMenu;
        // These two travel down through the rail. The events named after a button are raised on each element by itself.
        bool Down(int time) => Press(button, UIElement.PreviewMouseDownEvent, time, MouseButton.Right);
        bool Up(int time) => Press(button, UIElement.PreviewMouseUpEvent, time, MouseButton.Right);
        Down(2000);
        if (Up(2050)) throw new InvalidOperationException("The first right click on the rail opens nothing.");
        card.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent, card));
        Press(card, Mouse.PreviewMouseDownOutsideCapturedElementEvent, 3000, MouseButton.Right);
        Down(3000);
        if (!Up(3050)) throw new InvalidOperationException("The second right click on the rail opens its card again.");
        Down(4000);
        if (Up(4050)) throw new InvalidOperationException("The third right click on the rail opens nothing.");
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

    private static bool Press(UIElement on, RoutedEvent routed, int time, MouseButton which = MouseButton.Left)
    {
        var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, time, which) { RoutedEvent = routed };
        on.RaiseEvent(args);
        return args.Handled;
    }
}
