using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using KillerScan.Controls;
using KillerScan.Services;

internal static class ScanOptionsUiChecks
{
    internal static void Run(ScanWorkspace workspace)
    {
        var button = workspace.FindName("ScanMenuButton") as Button;
        Require(button != null, "Scan has its split chevron.");
        var scan = (Button)workspace.FindName("ScanBtn");
        var row = (Panel)scan.Parent;
        Require(row.Children.IndexOf(button!) == row.Children.IndexOf(scan) + 1,
            "The chevron is attached right after Scan.");
        Require(scan.FontWeight == FontWeights.Bold, "Scan's label is bold.");
        Require(!string.IsNullOrWhiteSpace(AutomationProperties.GetName(button!)) && button!.ToolTip != null,
            "The chevron has an accessible name and a tooltip.");
        // The arrow is a TextBlock in its own box, so it can sit centered (ScanWorkspace.xaml).
        Require(button!.Content is TextBlock { Text: "" } && Math.Abs(button.Height - scan.Height) < 0.01,
            "The chevron shows its down arrow at Scan's height.");
        Require(workspace.FindName("ScanOptionsButton") == null && workspace.FindName("DeepScanAllButton") == null,
            "The separate gear and Deep Scan buttons are gone; their home is the chevron's card.");
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var scanCard = button.ContextMenu;
        Require(scanCard != null && scanCard.IsOpen
                && CardMenuTestHelpers.TileIds(scanCard).SequenceEqual(new[] { "DeepScan", "ScanSettings" }),
            "The chevron opens a tile card with Deep scan and Scan settings.");
        Require(ReferenceEquals(scanCard!.PlacementTarget, scan) && scanCard.VerticalOffset == -16,
            "The chevron's card hangs from the split button like a dropdown.");
        Require(scanCard.Items.Count == 1 && Math.Abs(scanCard.MaxWidth - (ScanCards.Width / ScanCards.Columns * 2 + 44)) < 0.01,
            "The chevron's card has no heading and is two tiles wide.");
        var scanEdge = scan.Template.FindName("border", scan) as Border;
        var chevronEdge = button.Template.FindName("border", button) as Border;
        Require(scanEdge != null && chevronEdge != null
                && scanEdge.CornerRadius.TopRight == 0 && scanEdge.CornerRadius.BottomRight == 0
                && chevronEdge.CornerRadius.TopLeft == 0 && chevronEdge.CornerRadius.BottomLeft == 0,
            "Scan and its chevron are square where they meet.");
        scanCard.IsOpen = false;
        var menu = Open(button);
        Require(menu.IsOpen && ReferenceEquals(menu.PlacementTarget, scan) && menu.HorizontalOffset == -22 && menu.VerticalOffset == -16,
            "Scan settings drops from the split button, 2px under it with Scan's left edge.");
        var probes = Chips(menu).Where(chip => chip.Tag is string).ToList();
        Require(probes.Count == 13, "All thirteen probe choices are available.");
        Require(probes.All(chip => chip.IsChecked == true), "All probe choices start enabled.");
        Require(probes.All(chip => chip.ToolTip != null && ToolTipService.GetShowOnDisabled(chip)),
            "Every probe chip explains itself, even while it is unavailable.");
        var unknownPorts = Chips(menu).Where(chip => chip.Tag is null).ToList();
        Require(unknownPorts.Count == 1 && unknownPorts[0].IsChecked != true,
            "Fingerprinting unknown ports is one separate choice that starts off.");
        menu.IsOpen = false;

        var profile = JsonSerializer.Deserialize<ScanProfile>(
            "{\"Name\":\"Settings fixture\",\"Target\":\"127.0.0.1\",\"Options\":{\"Http\":false}}")!;
        Require(DemoData.Enabled, "Profile fixture is isolated from saved user profiles.");
        Require(ScanProfiles.Save(profile), "A profile can be saved with its probe choices.");
        var saved = JsonSerializer.Deserialize<ScanProfile>(JsonSerializer.Serialize(
            ScanProfiles.Items.Single(item => item.Name == profile.Name)))!;
        workspace.RunProfile(saved);
        menu = Open(button);
        Require(Chips(menu).Single(chip => Equals(chip.Tag, "http")).IsChecked != true,
            "Running a saved profile restores its disabled HTTP check.");
        var choices = Chips(menu).Where(chip => chip.Tag is string).ToDictionary(chip => (string)chip.Tag);
        var unknown = Chips(menu).Single(chip => chip.Tag is null);
        Toggle(unknown, true);
        Require(unknown.IsChecked == true && unknown.IsEnabled && menu.IsOpen,
            "Fingerprinting unknown ports can be turned on, and the card stays open.");
        Toggle(choices["ports"], false);
        Require(!choices["http"].IsEnabled && !choices["tls"].IsEnabled && !choices["ssh"].IsEnabled
            && choices["snmp"].IsEnabled && choices["netbios"].IsEnabled && !unknown.IsEnabled,
            "Disabling ports makes only port-dependent checks unavailable.");
        string reset = (string)Application.Current.FindResource("Str_Card_Reset");
        var resetButton = Descendants(menu).OfType<Button>().Single(b => Equals(b.Tag, reset));
        resetButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        menu.IsOpen = false;
        menu = Open(button);
        Require(Chips(menu).Where(chip => chip.Tag is string).All(chip => chip.IsChecked == true && chip.IsEnabled)
                && Chips(menu).Single(chip => chip.Tag is null) is { IsEnabled: true } off && off.IsChecked != true,
            "Reset turns every check back on and turns unknown-port fingerprinting off.");
        menu.IsOpen = false;
        workspace.LoadProfile(JsonSerializer.Deserialize<ScanProfile>("{\"Target\":\"127.0.0.1\",\"Options\":null}")!);
        menu = Open(button);
        Require(Chips(menu).Where(chip => chip.Tag is string).All(chip => chip.IsChecked == true),
            "A legacy or null-options profile retains enabled defaults.");
        menu.IsOpen = false;
    }

    private static ContextMenu Open(Button button) => OpenSettings(button);

    /// <summary>
    /// Opens the scan settings card the way a person does: the chevron beside Scan, then its Scan
    /// settings tile. Returns the settings card, which the chevron owns and Scan places.
    /// </summary>
    internal static ContextMenu OpenSettings(Button chevron)
    {
        chevron.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var card = chevron.ContextMenu;
        Require(card != null, "The chevron has a card.");
        var tile = CardMenuTestHelpers.Tile(card!, "ScanSettings");
        Require(tile != null && tile.IsEnabled, "The chevron's card offers Scan settings.");
        CardMenuTestHelpers.Click(tile!);
        // No pump here: an off-screen popup closes itself once its window is created.
        var menu = chevron.ContextMenu;
        Require(menu != null && !ReferenceEquals(menu, card), "Scan settings has a card.");
        // The offscreen host has no presentation source to raise the popup's opened event.
        menu!.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent));
        return menu;
    }

    // A real click flips IsChecked before the Click event, so do the same.
    private static void Toggle(ToggleButton chip, bool on)
    {
        chip.IsChecked = on;
        chip.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    private static List<ToggleButton> Chips(ContextMenu menu) =>
        Descendants(menu).OfType<ToggleButton>().Where(t => t is not RadioButton).ToList();

    private static List<DependencyObject> Descendants(DependencyObject root)
    {
        var found = new List<DependencyObject>();
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            {
                found.Add(child);
                pending.Push(child);
            }
        }
        return found;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
