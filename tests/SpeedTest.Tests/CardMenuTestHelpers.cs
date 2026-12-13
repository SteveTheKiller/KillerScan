using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

/// <summary>
/// The card menus (the kit's CardMenu) hold some actions as quick buttons and chips inside
/// CardSlot rows instead of as MenuItems. These helpers let a test find an action by name
/// wherever it lives: a row's Tag, or a button's CommandParameter.
/// </summary>
internal static class CardMenuTestHelpers
{
    /// <summary>True for a CardSlot: a MenuItem that only hosts a card header, strip or chip row.</summary>
    internal static bool IsCardSlot(MenuItem item) =>
        ReferenceEquals(item.Style, Application.Current.TryFindResource("CardSlot"));

    /// <summary>Every quick button and chip inside the menu's card slots.</summary>
    internal static IEnumerable<ButtonBase> CardButtons(ItemsControl menu) => CardButtons(menu.Items.Cast<object>());

    /// <summary>Every quick button and chip inside the card slots among these rows.</summary>
    internal static IEnumerable<ButtonBase> CardButtons(IEnumerable<object> rows)
    {
        foreach (var slot in rows.OfType<MenuItem>().Where(IsCardSlot))
        {
            var pending = new Stack<object>();
            if (slot.Header != null) pending.Push(slot.Header);
            while (pending.Count > 0)
            {
                var current = pending.Pop();
                if (current is ButtonBase button) { yield return button; continue; }
                if (current is DependencyObject d)
                    // Pushed in reverse so the walk yields buttons in document order.
                    foreach (var child in LogicalTreeHelper.GetChildren(d).Cast<object>().Reverse()) pending.Push(child);
            }
        }
    }

    /// <summary>The tile with this Id on a tile card (ScanCards sets each tile button's Uid to its Id), or null.</summary>
    internal static Button? Tile(ItemsControl menu, string id) =>
        CardButtons(menu).OfType<Button>().FirstOrDefault(button => button.Uid == id);

    /// <summary>Builds the device card from the current selection, as right-clicking the grid does, and returns the tile with
    /// this Id. The card is built with an empty drawer, as someone who keeps every tile on it has it. The setting goes to the
    /// suite's own registry key (HistoryUiTests.CheckUi), so call this only from a suite that runs through it.</summary>
    internal static Button DeviceTile(KillerScan.Controls.ScanWorkspace workspace, string id)
    {
        const string layout = "Card.Device.Hidden";
        string? saved = KillerScan.App.GetSetting(layout);
        KillerScan.App.SetSetting(layout, "v1:");
        try { workspace.PrepareDeviceContextMenu(); }
        finally
        {
            if (saved == null) KillerScan.App.RemoveSetting(layout);
            else KillerScan.App.SetSetting(layout, saved);
        }
        return Tile((ContextMenu)workspace.FindName("DeviceCard"), id)
            ?? throw new System.InvalidOperationException("The device card has no " + id + " tile.");
    }

    /// <summary>The Ids of the tiles on a tile card, in order.</summary>
    internal static string[] TileIds(ItemsControl menu) =>
        CardButtons(menu).OfType<Button>().Select(button => button.Uid).Where(id => id.Length > 0).ToArray();

    /// <summary>The menu's actions by name: ordinary rows by Tag, card buttons by CommandParameter, tiles by Id.</summary>
    internal static Dictionary<string, FrameworkElement> Actions(ItemsControl menu)
    {
        var actions = new Dictionary<string, FrameworkElement>();
        foreach (var item in menu.Items.OfType<MenuItem>().Where(item => !IsCardSlot(item) && item.Tag is string))
            actions[(string)item.Tag] = item;
        foreach (var button in CardButtons(menu).Where(button => button.CommandParameter is string))
            actions[(string)button.CommandParameter] = button;
        foreach (var button in CardButtons(menu).Where(button => button.Uid.Length > 0))
            actions[button.Uid] = button;
        return actions;
    }

    /// <summary>
    /// The tiles a FlyoutTiles tile opens, as the kit holds them on the tile's cell. Running one runs exactly what
    /// a click on it in the open tile card does.
    /// </summary>
    internal static IReadOnlyList<KillerFamily.Controls.CardTile> FlyoutTiles(Button tile) =>
        Owner(tile).FlyoutTiles?.SelectMany(group => group).ToList()
            ?? throw new System.InvalidOperationException(tile.Uid + " opens no tile card.");

    /// <summary>The menu rows a Flyout tile opens, as the kit holds them on the tile's cell.</summary>
    internal static IReadOnlyList<MenuItem> FlyoutRows(Button tile) =>
        Owner(tile).Flyout?.OfType<MenuItem>().ToList()
            ?? throw new System.InvalidOperationException(tile.Uid + " opens no flyout.");

    /// <summary>
    /// The small card a flyout tile opens, built exactly as the kit builds it on the tile's click, without opening it,
    /// so a test can render what the user sees beside the tile.
    /// </summary>
    internal static ContextMenu OpenedFlyout(ContextMenu card, Button tile)
    {
        var builder = typeof(KillerFamily.Controls.CardTile).Assembly.GetType("KillerFamily.Controls.CardBuilder", true)!;
        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var owner = Owner(tile);
        object result = owner.FlyoutTiles is { } groups
            ? builder.GetMethod("TileGridFlyout", Private)!.Invoke(null,
                new object?[] { card, tile, System.Windows.Automation.AutomationProperties.GetName(tile), groups, owner.Flyout })!
            : builder.GetMethod("TileFlyout", Private)!.Invoke(null, new object[] { card, tile, owner.Flyout! })!;
        return (ContextMenu)result;
    }

    private static KillerFamily.Controls.CardTile Owner(Button tile)
    {
        var builder = typeof(KillerFamily.Controls.CardTile).Assembly.GetType("KillerFamily.Controls.CardBuilder", true)!;
        var property = (DependencyProperty)builder.GetField("TileProperty",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        DependencyObject? element = tile;
        while (element != null && element.GetValue(property) is not KillerFamily.Controls.CardTile)
            element = System.Windows.Media.VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element);
        return element?.GetValue(property) as KillerFamily.Controls.CardTile
            ?? throw new System.InvalidOperationException(tile.Uid + " carries no card tile.");
    }

    /// <summary>Runs an action the way a click does, for a row or a card button.</summary>
    internal static void Click(FrameworkElement action) =>
        action.RaiseEvent(new RoutedEventArgs(action is MenuItem ? MenuItem.ClickEvent : ButtonBase.ClickEvent, action));
}
