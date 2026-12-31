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

    /// <summary>
    /// Clicks a check chip with Space, as a keyboard user does: ButtonBase's own Space down and up, which flip it and
    /// raise its Click. (Its toggle peer flips it without a Click, and the scan settings chips act on Click.)
    /// </summary>
    internal static void Toggle(ToggleButton chip)
    {
        if (!chip.IsVisible || !chip.IsEnabled) throw new InvalidOperationException($"{chip.Content} cannot be toggled.");
        bool? before = chip.IsChecked;
        var source = PresentationSource.FromVisual(chip) ?? PresentationSource.FromVisual(Application.Current.MainWindow)!;
        foreach (var routed in new[] { Keyboard.KeyDownEvent, Keyboard.KeyUpEvent })
            chip.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Space) { RoutedEvent = routed });
        RealAppHost.Pump(300);
        if (chip.IsChecked == before) throw new InvalidOperationException($"Space did not toggle {chip.Content}.");
    }

    /// <summary>Clicks a menu row through its peer, as a click or Enter on it does.</summary>
    internal static void Click(MenuItem row)
    {
        if (!row.IsEnabled) throw new InvalidOperationException($"{row.Header} cannot be clicked.");
        var peer = UIElementAutomationPeer.CreatePeerForElement(row);
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        RealAppHost.Pump(300);
    }

    /// <summary>The Menu key on the focused element: the card a right-click opens there. Returns the open card.</summary>
    internal static ContextMenu MenuKey(MainWindow window, UIElement on)
    {
        Focus(on);
        if (!Key(window, System.Windows.Input.Key.Apps)) throw new InvalidOperationException("The Menu key opened nothing.");
        RealAppHost.Pump(300);
        return OpenMenus().LastOrDefault() ?? throw new InvalidOperationException("The Menu key opened no card.");
    }

    /// <summary>
    /// Presses the right mouse button on a table row's first cell, as a right-click does before its card opens on the
    /// release (the Menu key opens that card). The grid's own press handlers pick the row.
    /// A real press is Mouse.PreviewMouseDown tunneling in and Mouse.MouseDown bubbling out; every element on the way
    /// turns those into its own (direct) right-button events, which is where the grid's handler listens.
    /// </summary>
    internal static void RightPress(DataGrid grid, object item)
    {
        grid.ScrollIntoView(item);
        RealAppHost.Pump(200);
        var row = grid.ItemContainerGenerator.ContainerFromItem(item) as DataGridRow
            ?? throw new InvalidOperationException($"{grid.Name} has no row on screen for that item.");
        Press((UIElement?)Descendants(row).OfType<DataGridCell>().FirstOrDefault() ?? row, MouseButton.Right);
    }

    /// <summary>
    /// A mouse button pressed on an element, through WPF's own route: Mouse.PreviewMouseDown tunneling in and
    /// Mouse.MouseDown bubbling out, which every element on the way turns into its own button events. The left
    /// button is let go again (a click); the right one stays a press, the moment a card opens. Returns the last
    /// press raised, the one a handler marked handled when one did.
    /// </summary>
    internal static MouseButtonEventArgs Press(UIElement on, MouseButton button)
    {
        MouseButtonEventArgs? press = null;
        foreach (var routed in new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent })
        {
            var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, button) { RoutedEvent = routed };
            press = args;
            on.RaiseEvent(args);
            if (args.Handled) break;
        }
        if (button == MouseButton.Left)
            foreach (var routed in new[] { Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent })
            {
                var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, button) { RoutedEvent = routed };
                on.RaiseEvent(args);
                if (args.Handled) break;
            }
        RealAppHost.Pump(300);
        return press!;
    }

    /// <summary>Clears a list's selection through each selected row's peer, as Ctrl+click on a selected row does.</summary>
    internal static void ClearSelection(ItemsControl list)
    {
        var peer = (ItemsControlAutomationPeer)UIElementAutomationPeer.CreatePeerForElement(list);
        foreach (var row in peer.GetChildren()?.OfType<ItemAutomationPeer>().ToList() ?? [])
            if (row.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider { IsSelected: true } item) item.RemoveFromSelection();
        RealAppHost.Pump(300);
    }

    /// <summary>Adds a row to a list's selection through its peer, as Ctrl+click does.</summary>
    internal static void AddToSelection(ItemsControl list, int index)
    {
        var peer = (ItemsControlAutomationPeer)UIElementAutomationPeer.CreatePeerForElement(list);
        var rows = peer.GetChildren()?.OfType<ItemAutomationPeer>().ToList() ?? [];
        if (index >= rows.Count) throw new InvalidOperationException($"{list.Name} shows {rows.Count} rows, no row {index}.");
        ((ISelectionItemProvider)rows[index].GetPattern(PatternInterface.SelectionItem)).AddToSelection();
        RealAppHost.Pump(300);
    }

    /// <summary>
    /// STAND-IN for the launch only. A device or service action the card raises (Browser, RDP, SSH, Ping and the
    /// rest) would start a browser, mstsc or a terminal command against a demo address, and a browser hands the
    /// address to the instance already open on the visible desktop. While the returned scope is open the shell's
    /// handler is set aside and each raised action is recorded instead, so a test checks which device, action
    /// and port the card raised. Dispose puts the shell's handler back.
    /// </summary>
    internal static IDisposable CatchDeviceActions(KillerScan.Controls.ScanWorkspace workspace, List<KillerScan.Controls.ScanDeviceActionEventArgs> raised)
    {
        var field = typeof(KillerScan.Controls.ScanWorkspace).GetField("DeviceAction",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        object? shell = field.GetValue(workspace);
        EventHandler<KillerScan.Controls.ScanDeviceActionEventArgs> record = (_, e) => raised.Add(e);
        field.SetValue(workspace, record);
        return new Restore(() => field.SetValue(workspace, shell));
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }

    /// <summary>Presses a key on the focused element (or the window), through WPF's own input route.</summary>
    /// <returns>Whether a handler took the press.</returns>
    /// <param name="settle">How long the app runs after the press; held keys repeat faster than the default.</param>
    internal static bool Key(MainWindow window, Key key, ModifierKeys modifiers = ModifierKeys.None, int settle = 300)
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
        RealAppHost.Pump(settle);
        return handled;
    }

    /// <summary>Lets a key go on the focused element (or the window) with no press before it, as Windows delivers Ctrl+Shift+0.</summary>
    internal static void KeyUp(MainWindow window, Key key, ModifierKeys modifiers)
    {
        KillerScan.Controls.ScanWorkspace.KeyboardModifiersOverride = modifiers;
        try
        {
            (Keyboard.FocusedElement ?? window).RaiseEvent(
                new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyUpEvent });
        }
        finally { KillerScan.Controls.ScanWorkspace.KeyboardModifiersOverride = null; }
        RealAppHost.Pump(300);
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
        // A flyout tile (Copy, Set type) carries its tile on the cell that wraps its button and chevron (WithFlyoutChevron).
        var found = new List<(Button Button, KillerFamily.Controls.CardTile Tile)>();
        foreach (var element in Descendants(card).OfType<FrameworkElement>())
        {
            if (element.GetValue(property) is not KillerFamily.Controls.CardTile tile) continue;
            var button = element as Button ?? Descendants(element).OfType<Button>().FirstOrDefault();
            if (button != null) found.Add((button, tile));
        }
        return found;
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

    /// <summary>Clicks an accent pill on the theme menu's strip, opened from its button, then closes the menu with Esc.</summary>
    internal static void Accent(MainWindow window, KillerScan.Services.Accent accent)
    {
        var menu = ThemeMenu(window);
        RealAppHost.Pump(300);
        var dot = Descendants((DependencyObject)window.FindName("AccentStrip")).OfType<Border>()
            .FirstOrDefault(b => (string?)b.Tag == accent.ToString())
            ?? throw new InvalidOperationException($"The theme menu's accent strip has no {accent} pill.");
        // The pill takes a left click on its release, as the mouse delivers it.
        foreach (var routed in new[] { UIElement.PreviewMouseLeftButtonUpEvent, UIElement.MouseLeftButtonUpEvent })
        {
            var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed };
            dot.RaiseEvent(args);
            if (args.Handled) break;
        }
        RealAppHost.Pump(400);
        if (menu.IsOpen) Close(menu);
    }

    /// <summary>Selects a list or table row through its item peer, as a click or a screen reader does.</summary>
    internal static void SelectRow(ItemsControl list, int index)
    {
        var peer = (ItemsControlAutomationPeer)UIElementAutomationPeer.CreatePeerForElement(list);
        if (index >= list.Items.Count) throw new InvalidOperationException($"{list.Name} has {list.Items.Count} rows, no row {index}.");
        // By the item, not by its place among the peers: a scrolled table doesn't have to start them at its first row.
        object wanted = list.Items[index];
        var rows = peer.GetChildren()?.OfType<ItemAutomationPeer>().ToList() ?? [];
        var row = rows.FirstOrDefault(shown => ReferenceEquals(shown.Item, wanted))
            ?? throw new InvalidOperationException($"{list.Name} shows {rows.Count} rows, and row {index} is not one of them.");
        ((ISelectionItemProvider)row.GetPattern(PatternInterface.SelectionItem)).Select();
        RealAppHost.Pump(300);
    }

    /// <summary>
    /// Puts a tile that starts in a customizable card's Hidden drawer on the card, as a person does with the mouse:
    /// the pencil opens editing, a click on the tile in the drawer brings it out, and the X ends editing. The click goes
    /// through the card's own pointer path (CardBuilder's EditDriver, press and release at the tile's screen point),
    /// because the card holds the mouse while editing and hit-tests the drawer by position. Returns the tile's button.
    /// </summary>
    internal static Button TileFromDrawer(ContextMenu card, string id, string caption, string doneTip, string editTip)
    {
        var tile = CardTiles(card).FirstOrDefault(t => t.Tile.Id == id).Button;
        if (tile is { IsVisible: true }) return tile;
        var pencil = Descendants(card).OfType<Button>().FirstOrDefault(b => b.IsVisible && Equals(b.ToolTip, editTip))
            ?? throw new InvalidOperationException("The card has no pencil to customize it.");
        Click(pencil);
        if (!KillerFamily.Controls.CardBuilder.IsEditing(card)) throw new InvalidOperationException("The pencil did not open editing.");
        var driver = new[] { (DependencyObject)card }.Concat(Descendants(card))
            .Select(d => d.GetValue(KillerFamily.Controls.CardBuilder.EditDriverProperty) as KillerFamily.Controls.CardBuilder.EditDriver)
            .FirstOrDefault(d => d != null) ?? throw new InvalidOperationException("The card's grid has no pointer path.");
        // The drawer is its own popup beside the card, so its tiles are looked up in every popup the app has open. Windows
        // are left out: a view tab or toolbar button can share a tile's name (Keep Alive).
        static string Bare(string? s) => (s ?? "").TrimEnd('.', '…').Trim();
        IEnumerable<FrameworkElement> Shown() => PresentationSource.CurrentSources.OfType<PresentationSource>()
            .Where(s => s.RootVisual is not null and not Window).SelectMany(s => new[] { s.RootVisual }.Concat(Descendants(s.RootVisual)))
            .OfType<FrameworkElement>().Where(e => e.IsVisible);
        var inDrawer = Shown().OfType<Button>().FirstOrDefault(b => Bare(AutomationProperties.GetName(b)) == Bare(caption)
                && !CardTiles(card).Any(t => ReferenceEquals(t.Button, b)))
            ?? throw new InvalidOperationException($"The {caption} tile is not in the open drawer.");
        // A stocked drawer scrolls, as a person scrolls it to a tile below the fold before picking the tile up.
        inDrawer.BringIntoView();
        RealAppHost.Pump(300);
        var at = inDrawer.PointToScreen(new Point(inDrawer.ActualWidth / 2, inDrawer.ActualHeight / 2));
        if (!driver.Press(at)) throw new InvalidOperationException($"Pressing {caption} in the drawer picked up no tile.");
        driver.Release(at);
        RealAppHost.Pump(400);
        var done = Shown().OfType<Button>().FirstOrDefault(b => Equals(b.ToolTip, doneTip))
            ?? throw new InvalidOperationException("The drawer has no X to end editing.");
        Click(done);
        if (KillerFamily.Controls.CardBuilder.IsEditing(card)) throw new InvalidOperationException("The X did not end editing.");
        return CardTiles(card).FirstOrDefault(t => t.Tile.Id == id && t.Button.IsVisible).Button
            ?? throw new InvalidOperationException($"{caption} did not come out of the drawer onto the card.");
    }

    /// <summary>A key press while focus is inside an open menu or card, which is where its handler listens.</summary>
    internal static void KeyOn(UIElement within, Key key)
    {
        var target = Keyboard.FocusedElement is DependencyObject focused && (ReferenceEquals(focused, within) || within.IsAncestorOf(focused))
            ? (IInputElement)focused : within;
        var source = PresentationSource.FromVisual(within) ?? PresentationSource.FromVisual(Application.Current.MainWindow)!;
        foreach (var routed in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent })
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = routed };
            target.RaiseEvent(args);
            if (args.Handled) break;
        }
        RealAppHost.Pump(250);
    }

    /// <summary>Gives an element keyboard focus through its peer, as Tab or a click does. Fails when focus does not land.</summary>
    internal static void Focus(UIElement element)
    {
        UIElementAutomationPeer.CreatePeerForElement(element).SetFocus();
        RealAppHost.Pump(200);
        if (!element.IsKeyboardFocusWithin) throw new InvalidOperationException($"{(element as FrameworkElement)?.Name ?? element.GetType().Name} did not take focus.");
    }

    /// <summary>
    /// Opens a modal dialog with the app's own door, checks it while it is up and closes it with Esc (or its
    /// Cancel button when Esc is not wired). A modal dialog runs its own loop until it closes, so the check runs
    /// from that loop the moment the dialog shows.
    /// </summary>
    internal static void Dialog<T>(Action open, Action<T> check) where T : Window
    {
        Exception? failure = null;
        bool seen = false, done = false;
        var started = DateTime.UtcNow;
        var timer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) =>
        {
            var dialog = Application.Current.Windows.OfType<T>().FirstOrDefault(w => w.IsVisible && w.IsLoaded);
            if (dialog == null)
            {
                if ((DateTime.UtcNow - started).TotalSeconds > 10) { timer.Stop(); done = true; }
                return;
            }
            timer.Stop();
            seen = true;
            try { RealAppHost.Pump(600); check(dialog); }
            catch (Exception ex) { failure = ex; }
            finally
            {
                try { CloseDialog(dialog); } catch (Exception ex) { failure ??= ex; }
                done = true;
            }
        };
        timer.Start();
        open();
        var until = DateTime.UtcNow.AddSeconds(30);
        while (!done && DateTime.UtcNow < until) RealAppHost.Pump(100);
        timer.Stop();
        if (failure != null) throw new InvalidOperationException($"{typeof(T).Name}: {failure.Message}", failure);
        if (!seen) throw new InvalidOperationException($"The door opened no {typeof(T).Name}.");
    }

    private static void CloseDialog(Window dialog)
    {
        var source = PresentationSource.FromVisual(dialog);
        if (source != null)
        {
            var target = Keyboard.FocusedElement is DependencyObject focused && Window.GetWindow(focused) == dialog ? (IInputElement)focused : dialog;
            bool taken = false;
            foreach (var routed in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent })
            {
                var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Escape) { RoutedEvent = routed };
                target.RaiseEvent(args);
                if (taken = args.Handled) break;
            }
            RealAppHost.Pump(300);
            if (taken) WaitUntilClosed(dialog);
        }
        if (!dialog.IsVisible) return;
        // Esc on a Cancel button is WPF's access-key route, which a raised key does not take; the button itself is the door.
        var cancel = Descendants(dialog).OfType<Button>().FirstOrDefault(b => b.IsCancel && b.IsVisible);
        if (cancel != null) { Click(cancel); WaitUntilClosed(dialog); }
        if (dialog.IsVisible)
        {
            dialog.Close();
            throw new InvalidOperationException("Neither Esc nor a Cancel button closed the dialog.");
        }
    }

    /// <summary>A dialog fades out before it closes, and a busy machine stretches the fade past any fixed wait.</summary>
    private static void WaitUntilClosed(Window dialog)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (dialog.IsVisible && clock.ElapsedMilliseconds < 5000) RealAppHost.Pump(50);
    }

    /// <summary>Shows the F1 card's list or its keyboard, with the switch where the theme has one and with the two buttons elsewhere.</summary>
    internal static void ShortcutView(MainWindow window, bool map)
    {
        var button = (Button)window.FindName(map ? "ShortcutMapViewButton" : "ShortcutListViewButton");
        if (button.IsVisible) { Click(button); return; }
        var choice = Descendants((DependencyObject)button.Parent).OfType<RadioButton>().Where(r => r.IsVisible).ElementAt(map ? 1 : 0);
        ((ISelectionItemProvider)UIElementAutomationPeer.CreatePeerForElement(choice).GetPattern(PatternInterface.SelectionItem)).Select();
        RealAppHost.Pump(300);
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
    /// <summary>
    /// Waits until every closed card's popup window is gone. A popup closes a beat after IsOpen drops, and its Closed
    /// handlers run then; a card opened inside that beat would be shut by them, as a person is never fast enough to see.
    /// </summary>
    internal static void SettleMenus(int timeoutMs = 3000)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < timeoutMs && PresentationSource.CurrentSources.OfType<HwndSource>()
                   .Any(s => !s.IsDisposed && s.RootVisual is FrameworkElement r && r.GetType().Name == "PopupRoot"
                       && Descendants(r).OfType<ContextMenu>().Take(1).Any(m => !m.IsOpen)))
            RealAppHost.Pump(50);
        RealAppHost.Pump(50);
    }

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
