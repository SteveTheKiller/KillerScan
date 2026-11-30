using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KillerScan.Shell;

/// <summary>
/// The ways a person works KillerScan, for tests that run the real app (RealAppHost): a view tab's Select,
/// a button's Invoke, the shell's shortcuts, the wordmark's wheel, Alt+Space's window card and the rail's
/// theme and language menus. Each goes through the same automation peer or input route a screen reader,
/// a click or a key press takes, so a test can never reach a state the app cannot. Two stand-ins cover what a
/// hidden desktop has no hardware for: the modifier keys, which the shell reads from
/// ScanWorkspace.KeyboardModifiersOverride when a test sets it, and Esc on a menu, which ends a menu that
/// could not take mouse capture (Close).
/// </summary>
internal static class AppDoors
{
    /// <summary>Clicks a view tab ("scan", "services", "topology", "watch" or "terminal") through its tab peer.</summary>
    internal static void Tab(MainWindow window, string tag)
    {
        var tab = Descendants(window).OfType<ViewTab>().FirstOrDefault(t => (string)t.Tag == tag && t.IsVisible)
            ?? throw new InvalidOperationException($"No {tag} tab is showing.");
        var peer = UIElementAutomationPeer.CreatePeerForElement(tab);
        ((ISelectionItemProvider)peer.GetPattern(PatternInterface.SelectionItem)).Select();
        RealAppHost.Pump(300);
    }

    /// <summary>Clicks a button through its automation peer, as UI Automation and a mouse click both do.</summary>
    internal static void Click(ButtonBase button)
    {
        if (!button.IsVisible || !button.IsEnabled) throw new InvalidOperationException($"{AutomationProperties.GetName(button)} cannot be clicked.");
        var peer = UIElementAutomationPeer.CreatePeerForElement(button);
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        RealAppHost.Pump(300);
    }

    /// <summary>Presses a key on the focused element (or the window), through WPF's own input route.</summary>
    /// <returns>Whether a handler took the press.</returns>
    internal static bool Key(MainWindow window, Key key, ModifierKeys modifiers = ModifierKeys.None)
    {
        var target = Keyboard.FocusedElement as IInputElement ?? window;
        var source = PresentationSource.FromVisual(window)!;
        bool handled = false;
        KillerScan.Controls.ScanWorkspace.KeyboardModifiersOverride = modifiers;
        try
        {
            // The tunnel and then the bubble, as a key press routes; whichever handler takes it ends the press.
            foreach (var routed in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent })
            {
                var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = routed };
                target.RaiseEvent(args);
                if (handled = args.Handled) break;
            }
        }
        finally { KillerScan.Controls.ScanWorkspace.KeyboardModifiersOverride = null; }
        RealAppHost.Pump(300);
        return handled;
    }

    /// <summary>
    /// Sets the app size the way a person does: Ctrl+Shift+0 back to 100%, then Ctrl+Shift+= or - in their 5% steps,
    /// or the wordmark's wheel in its 2% notches for a size between those.
    /// </summary>
    internal static void AppSize(MainWindow window, double scale)
    {
        Key(window, System.Windows.Input.Key.D0, ModifierKeys.Control | ModifierKeys.Shift);
        double fives = (scale - 1) / 0.05, twos = (scale - 1) / 0.02;
        if (Math.Abs(fives - Math.Round(fives)) < 1e-6)
            for (int i = 0; i < Math.Abs(Math.Round(fives)); i++)
                Key(window, fives > 0 ? System.Windows.Input.Key.OemPlus : System.Windows.Input.Key.OemMinus, ModifierKeys.Control | ModifierKeys.Shift);
        else if (Math.Abs(twos - Math.Round(twos)) < 1e-6)
        {
            var logo = (UIElement)window.FindName("LogoBar");
            for (int i = 0; i < Math.Abs(Math.Round(twos)); i++)
            {
                var wheel = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, twos > 0 ? 120 : -120) { RoutedEvent = UIElement.MouseWheelEvent };
                logo.RaiseEvent(wheel);
            }
        }
        else throw new ArgumentException($"{scale} is not a size the keys or the wheel can reach from 100%.");
        RealAppHost.Pump(300);
        // Read only: the size the presses landed on, so a door that stops working fails here.
        double reached = (double)typeof(MainWindow).GetField("_appScale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;
        if (Math.Abs(reached - scale) > 0.001) throw new InvalidOperationException($"The keys and wheel reached {reached}, not {scale}.");
    }

    /// <summary>Alt+Space, as Windows delivers it: WM_SYSCOMMAND SC_KEYMENU with a space. Returns the open window card.</summary>
    internal static ContextMenu WindowCard(MainWindow window)
    {
        SendMessage(new WindowInteropHelper(window).Handle, 0x0112, new IntPtr(0xF100), new IntPtr(' '));
        RealAppHost.Pump(400);
        return OpenMenus().LastOrDefault() ?? throw new InvalidOperationException("Alt+Space opened no window card.");
    }

    /// <summary>A tile on the open window card, by its caption.</summary>
    internal static Button CardTile(ContextMenu card, string caption) =>
        Descendants(card).OfType<Button>().FirstOrDefault(b => AutomationProperties.GetName(b) == caption)
            ?? throw new InvalidOperationException($"The window card has no {caption} tile.");

    /// <summary>The open card's tiles in the order they show, each with the CardTile it was built from (read only).</summary>
    internal static List<(Button Button, KillerFamily.Controls.CardTile Tile)> CardTiles(ContextMenu card)
    {
        var property = (DependencyProperty)typeof(KillerFamily.Controls.CardBuilder)
            .GetField("TileProperty", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.GetValue(null)!;
        return Descendants(card).OfType<Button>()
            .Select(b => (b, b.GetValue(property) as KillerFamily.Controls.CardTile))
            .Where(p => p.Item2 != null).Select(p => (p.b, p.Item2!)).ToList();
    }

    /// <summary>Turns the mouse wheel over an element, notches up (positive) or down, with the given modifier keys held.</summary>
    internal static void Wheel(UIElement over, int notches, ModifierKeys modifiers = ModifierKeys.None)
    {
        KillerScan.Controls.ScanWorkspace.KeyboardModifiersOverride = modifiers;
        try
        {
            for (int i = 0; i < Math.Abs(notches); i++)
                foreach (var routed in new[] { UIElement.PreviewMouseWheelEvent, UIElement.MouseWheelEvent })
                {
                    var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, notches > 0 ? 120 : -120) { RoutedEvent = routed };
                    over.RaiseEvent(args);
                    if (args.Handled) break;
                }
        }
        finally { KillerScan.Controls.ScanWorkspace.KeyboardModifiersOverride = null; }
        RealAppHost.Pump(300);
    }

    /// <summary>An on/off tile shows it is on with the selected-row fill (CardBuilder.ShowTileState).</summary>
    internal static bool TileShowsOn(Button tile) => tile.ReadLocalValue(Control.BackgroundProperty) != DependencyProperty.UnsetValue;

    /// <summary>Opens the rail's theme menu with its button. Returns the open menu.</summary>
    internal static ContextMenu ThemeMenu(MainWindow window)
    {
        Click((ButtonBase)window.FindName("ThemeButton"));
        RealAppHost.Pump(400);
        return OpenMenus().LastOrDefault() ?? throw new InvalidOperationException("The theme button opened no menu.");
    }

    /// <summary>Picks a theme in the theme menu, opened from its button, then closes the menu with Esc.</summary>
    internal static void Theme(MainWindow window, KillerScan.Services.Theme theme)
    {
        var menu = ThemeMenu(window);
        var radio = ((Panel)window.FindName("ThemeRadios")).Children.OfType<RadioButton>().FirstOrDefault(r => (string)r.Tag == theme.ToString())
            ?? throw new InvalidOperationException($"The theme menu has no {theme} row.");
        var peer = UIElementAutomationPeer.CreatePeerForElement(radio);
        ((ISelectionItemProvider)peer.GetPattern(PatternInterface.SelectionItem)).Select();
        RealAppHost.Pump(400);
        Close(menu);
    }

    /// <summary>Opens the rail's language menu with its button. Returns the open menu.</summary>
    internal static ContextMenu LanguageMenu(MainWindow window)
    {
        Click((ButtonBase)window.FindName("LangButton"));
        RealAppHost.Pump(400);
        return OpenMenus().LastOrDefault() ?? throw new InvalidOperationException("The language button opened no menu.");
    }

    /// <summary>Picks a language in the language menu, opened from its button, then closes the menu with Esc.</summary>
    internal static void Language(MainWindow window, KillerScan.Services.Locale locale)
    {
        var menu = LanguageMenu(window);
        var radio = Descendants(menu).OfType<RadioButton>().FirstOrDefault(r => (string)r.Tag == locale.ToString())
            ?? throw new InvalidOperationException($"The language menu has no {locale} row.");
        var peer = UIElementAutomationPeer.CreatePeerForElement(radio);
        ((ISelectionItemProvider)peer.GetPattern(PatternInterface.SelectionItem)).Select();
        RealAppHost.Pump(500);
        if (menu.IsOpen) Close(menu);
    }

    /// <summary>Esc on an open menu, which closes it as it does for a person.</summary>
    internal static void Close(ContextMenu menu)
    {
        var source = PresentationSource.FromVisual(menu) ?? PresentationSource.FromVisual(Application.Current.MainWindow)!;
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent };
        menu.RaiseEvent(args);
        RealAppHost.Pump(300);
        object? menuMode = typeof(MenuBase).GetProperty("IsMenuMode", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(menu);
        if (menu.IsOpen && menuMode is false && Mouse.Captured == null)
        {
            // A hidden desktop has no mouse, so the open menu never took capture or menu mode, which is what Esc
            // leaves to close it. Ending the menu is then all Esc would have done.
            menu.IsOpen = false;
            RealAppHost.Pump(200);
        }
        if (menu.IsOpen)
        {
            throw new InvalidOperationException($"Esc did not close the menu (menu mode {menuMode}, capture {Mouse.Captured?.GetType().Name ?? "none"}, " +
                $"focus {(Keyboard.FocusedElement as FrameworkElement)?.GetType().Name ?? "none"}, handled {args.Handled}).");
        }
    }

    /// <summary>The app's open menus: each one's own popup window, the way they show on screen.</summary>
    internal static IEnumerable<ContextMenu> OpenMenus() =>
        PresentationSource.CurrentSources.OfType<HwndSource>()
            .Select(s => s.RootVisual).OfType<FrameworkElement>()
            .Where(r => r.GetType().Name == "PopupRoot")
            .SelectMany(r => Descendants(r).OfType<ContextMenu>().Take(1))
            .Where(m => m.IsOpen);

    internal static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var inner in Descendants(child)) yield return inner;
        }
    }

    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
}
