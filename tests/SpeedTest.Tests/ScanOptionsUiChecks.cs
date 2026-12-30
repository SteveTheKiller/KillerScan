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
using KillerScan.Shell;

internal static class ScanOptionsUiChecks
{
    /// <summary>
    /// The scan chevron, its card and the scan settings card in the real app (RealAppHost), worked through the chevron,
    /// the card's tiles and Space on the chips. Saved scans load through the workspace's LoadSavedScan, a STAND-IN for
    /// the picker row that calls it: a demo Location keeps no saved scans, so the picker has no row to click.
    /// </summary>
    internal static void Run(MainWindow window, ScanWorkspace workspace)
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
        Require(button!.Content is TextBlock { Text: "" } && Math.Abs(button.ActualHeight - scan.ActualHeight) < 0.01,
            "The chevron shows its down arrow at Scan's height: '" + (button.Content as TextBlock)?.Text + "', "
                + button.ActualHeight + " against " + scan.ActualHeight + ".");
        Require(workspace.FindName("ScanOptionsButton") == null && workspace.FindName("DeepScanAllButton") == null,
            "The separate gear and Deep Scan buttons are gone; their home is the chevron's card.");
        var scanCard = OpenScanCard(button);
        Require(AppDoors.CardTiles(scanCard).Where(t => t.Button.IsVisible).Select(t => t.Tile.Id).SequenceEqual(new[] { "DeepScan", "LoggedInUsers", "ScanSettings" }),
            "The chevron opens a tile card with Deep scan, Logged-in users and Scan settings.");
        HangsUnder(scanCard, scan, "The chevron's card");
        Require(scanCard.Items.Count == 1 && Math.Abs(scanCard.MaxWidth - (ScanCards.Width / ScanCards.Columns * 3 + 44)) < 0.01,
            "The chevron's card has no heading and is three tiles wide.");
        var scanEdge = scan.Template.FindName("border", scan) as Border;
        var chevronEdge = button.Template.FindName("border", button) as Border;
        Require(scanEdge != null && chevronEdge != null
                && scanEdge.CornerRadius.TopRight == 0 && scanEdge.CornerRadius.BottomRight == 0
                && chevronEdge.CornerRadius.TopLeft == 0 && chevronEdge.CornerRadius.BottomLeft == 0,
            "Scan and its chevron are square where they meet.");
        AppDoors.Close(scanCard);
        var menu = OpenRealSettings(button);
        Require(menu.IsOpen, "Scan settings stays open.");
        HangsUnder(menu, scan, "Scan settings");
        var probes = Chips(menu).Where(chip => chip.Tag is string).ToList();
        Require(probes.Count == 13, "All thirteen probe choices are available.");
        Require(probes.All(chip => chip.IsChecked == true), "All probe choices start enabled.");
        Require(probes.All(chip => chip.ToolTip != null && ToolTipService.GetShowOnDisabled(chip)),
            "Every probe chip explains itself, even while it is unavailable.");
        var unknownPorts = Chips(menu).Where(chip => chip.Tag is null).ToList();
        Require(unknownPorts.Count == 1 && unknownPorts[0].IsChecked != true,
            "Fingerprinting unknown ports is one separate choice that starts off.");
        AppDoors.Close(menu);

        var profile = JsonSerializer.Deserialize<ScanProfile>(
            "{\"Name\":\"Settings fixture\",\"Target\":\"127.0.0.1\",\"Options\":{\"Http\":false}}")!;
        Require(DemoData.Enabled, "Profile fixture is isolated from saved user profiles.");
        Require(ScanProfiles.Save(profile), "A profile can be saved with its probe choices.");
        var saved = JsonSerializer.Deserialize<ScanProfile>(JsonSerializer.Serialize(
            ScanProfiles.Items.Single(item => item.Name == profile.Name)))!;
        // STAND-IN for the saved-scan picker row (see the summary), then Scan as a person presses it.
        workspace.LoadSavedScan(saved);
        AppDoors.Click(scan);
        menu = OpenRealSettings(button);
        Require(Chips(menu).Single(chip => Equals(chip.Tag, "http")).IsChecked != true,
            "Scanning with a saved profile keeps its disabled HTTP check.");
        var choices = Chips(menu).Where(chip => chip.Tag is string).ToDictionary(chip => (string)chip.Tag);
        var unknown = Chips(menu).Single(chip => chip.Tag is null);
        AppDoors.Toggle(unknown);
        Require(unknown.IsChecked == true && unknown.IsEnabled && menu.IsOpen,
            "Fingerprinting unknown ports can be turned on, and the card stays open.");
        AppDoors.Toggle(choices["ports"]);
        Require(choices["ports"].IsChecked != true && !choices["http"].IsEnabled && !choices["tls"].IsEnabled && !choices["ssh"].IsEnabled
            && choices["snmp"].IsEnabled && choices["netbios"].IsEnabled && !unknown.IsEnabled,
            "Disabling ports makes only port-dependent checks unavailable.");
        var reset = AppDoors.CardTiles(menu).FirstOrDefault(t => t.Tile.Id == "Defaults").Button
            ?? throw new InvalidOperationException("Scan settings has no Reset tile.");
        AppDoors.Click(reset);
        if (menu.IsOpen) AppDoors.Close(menu);
        menu = OpenRealSettings(button);
        Require(Chips(menu).Where(chip => chip.Tag is string).All(chip => chip.IsChecked == true && chip.IsEnabled)
                && Chips(menu).Single(chip => chip.Tag is null) is { IsEnabled: true } off && off.IsChecked != true,
            "Reset turns every check back on and turns unknown-port fingerprinting off.");
        AppDoors.Close(menu);
        workspace.LoadSavedScan(JsonSerializer.Deserialize<ScanProfile>("{\"Target\":\"127.0.0.1\",\"Options\":null}")!);
        menu = OpenRealSettings(button);
        Require(Chips(menu).Where(chip => chip.Tag is string).All(chip => chip.IsChecked == true),
            "A legacy or null-options profile retains enabled defaults.");
        AppDoors.Close(menu);
        Console.WriteLine("PASS: scan chevron, its card, scan settings chips, saved profile, reset and null-options defaults.");
    }

    /// <summary>The card's own edge, without its shadow, is 2px under the button and starts at its left edge, as drawn.</summary>
    private static void HangsUnder(ContextMenu menu, Button button, string what)
    {
        var card = (FrameworkElement)menu.Template.FindName("MenuRoot", menu);
        double pixel = System.Windows.Media.VisualTreeHelper.GetDpi(button).DpiScaleY;
        Point at = card.PointToScreen(new Point()), under = button.PointToScreen(new Point(0, button.ActualHeight));
        double across = (at.X - under.X) / pixel, down = (at.Y - under.Y) / pixel;
        Require(ReferenceEquals(menu.PlacementTarget, button) && Math.Abs(across) <= 1.5 && Math.Abs(down - 2) <= 1.5,
            what + " hangs 2px under the split button from its left edge: " + across.ToString("0.##") + " across, " + down.ToString("0.##") + " under it.");
    }

    /// <summary>Clicks the chevron beside Scan in the real app. Returns the card it opened.</summary>
    internal static ContextMenu OpenScanCard(Button chevron)
    {
        AppDoors.Click(chevron);
        var card = AppDoors.OpenMenus().LastOrDefault();
        Require(card != null && ReferenceEquals(card, chevron.ContextMenu), "The chevron opened its card.");
        return card!;
    }

    /// <summary>The chevron, then its Scan settings tile, in the real app. Returns the open settings card.</summary>
    internal static ContextMenu OpenRealSettings(Button chevron)
    {
        var card = OpenScanCard(chevron);
        var tile = AppDoors.CardTiles(card).FirstOrDefault(t => t.Tile.Id == "ScanSettings").Button;
        Require(tile != null && tile.IsEnabled, "The chevron's card offers Scan settings.");
        AppDoors.Click(tile!);
        var menu = AppDoors.OpenMenus().LastOrDefault();
        Require(menu != null && !ReferenceEquals(menu, card) && ReferenceEquals(menu, chevron.ContextMenu), "Scan settings opened its card.");
        return menu!;
    }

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

    internal static List<ToggleButton> Chips(ContextMenu menu) =>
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
