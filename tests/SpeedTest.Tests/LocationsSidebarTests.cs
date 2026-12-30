using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using KillerScan.Services;
using KillerScan.Shell;

// Manage Locations shows every Location in a flat sidebar list, marks the current one with a check,
// and opens one with Enter (a click only selects). Runs inside the history suite's host, which points Locations at a
// scratch folder before the window loads them.
internal static class LocationsSidebarTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Run()
    {
        CheckDemoLocations();
        DemoData.Enabled = false;
        var window = new MainWindow();
        Require(LocationService.Loaded && LocationService.Editable && LocationService.Items.Single().IsFirst,
            "The window loads a scratch catalog with only the first Place, never the real one.");
        LocationService.Create("Acme Dental", out var acme);
        if (acme == null) throw new InvalidOperationException("The fixture Location was not created.");
        LocationService.Create("Branch office", out var branch);
        LocationService.SetNotes(branch!, "\nGateway 10.9.0.1\nVLAN 30");

        Call(window, "NewScan", "");
        var workspace = (KillerScan.Controls.ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", Instance)!.GetValue(window)!;
        workspace.OpenLocation(acme!);
        Call(window, "ShowLocationsSection");
        var list = (ListBox)window.FindName("LocationsList");
        var heading = (TextBlock)window.FindName("SidebarHeading");
        Require(list.Visibility == Visibility.Visible && heading.Text == (string)Application.Current.FindResource("Str_Loc_ManageTitle"),
            "Manage Locations shows the Locations section under its own heading.");
        Require(((Button)window.FindName("NewLocationButton")).Visibility == Visibility.Visible,
            "The section offers New Location.");
        var rows = list.Items.Cast<object>().ToList();
        string Name(object row) => (string)row.GetType().GetProperty("Name")!.GetValue(row)!;
        bool Current(object row) => (bool)row.GetType().GetProperty("IsCurrent")!.GetValue(row)!;
        string Detail(object row) => (string)row.GetType().GetProperty("Detail")!.GetValue(row)!;
        Require(rows.Count == 3 && Name(rows[0]) == "Acme Dental" && Current(rows[0]) && !Current(rows[1]) && Name(rows[2]) == "My network" && !Current(rows[2]),
            "Every Place is listed and the current one is marked.");
        // The first Place stays: its card has no Delete, and the Delete key asks nothing and removes nothing.
        string[] CardOf(object row)
        {
            var menu = KillerScan.Controls.ScanCards.Menu();
            Call(window, "PrepareLocationRowCard", menu, row);
            return CardMenuTestHelpers.TileIds(menu);
        }
        Require(CardOf(rows[2]).SequenceEqual(new[] { "Open", "Edit", "Export" }), "The first Place's card: " + string.Join(",", CardOf(rows[2])));
        workspace.DeleteLocation(LocationService.Find(LocationCatalog.UnassignedId)!);
        Require(LocationService.Items.Count == 3, "The first Place can't be deleted.");
        Require(Detail(rows[1]) == "Gateway 10.9.0.1", "A Location without a customer shows the first line of its notes.");

        Require(rows.All(row => row.GetType().GetProperty("Children") == null),
            "The list is flat: saved scans live in the Location picker, not under each Location.");
        list.SelectedItem = rows[1];
        Require(workspace.Location.Info?.Id == acme.Id, "Selecting a Location does not switch to it.");
        list.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(list) ?? new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters()), 0,
            System.Windows.Input.Key.Enter) { RoutedEvent = UIElement.PreviewKeyDownEvent });
        Require(workspace.Location.Info?.Id == branch!.Id, "Enter switches to the selected Location.");
        Require(Current(list.Items.Cast<object>().Single(row => Name(row) == "Branch office")), "The current mark follows the switch.");

        Require(window.FindName("ProfilesList") == null && window.FindName("SaveProfileButton") == null,
            "Saved scans are Locations now: the separate saved-scans section is gone.");
        Console.WriteLine("PASS: the Locations sidebar lists, marks and opens Locations.");
    }

    // Another list fades in while the panel stays open. Closing the panel in between, before or after the fade ends, must not leave the wrong list or an empty one.
    internal static void RunSwitching(MainWindow window)
    {
        var history = (ListBox)window.FindName("HistoryList");
        var locations = (ListBox)window.FindName("LocationsList");
        var wrong = new System.Collections.Generic.List<string>();
        void Press(string button) => ((Button)window.FindName(button)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Shows(ListBox list, string when)
        {
            RealAppHost.Pump(1000);
            var other = list == history ? locations : history;
            if (!list.IsVisible || list.Opacity != 1 || other.IsVisible)
                wrong.Add($"{when}: {list.Name} is {(list.IsVisible ? "there" : "hidden")} at opacity {list.Opacity:0.##} and {other.Name} is {(other.IsVisible ? "there" : "hidden")}.");
        }

        Require(KillerScan.Controls.Anim.Enabled, "The fades are on.");
        if (!history.IsVisible) Press("HistoryButton");
        Shows(history, "History opened");
        Press("LocationsButton");
        Shows(locations, "Locations opened over it");
        Press("SidebarToggleBtn");
        RealAppHost.Pump(1000);
        Require(!locations.IsVisible, "The arrow closes the panel.");
        Press("HistoryButton");
        Shows(history, "The panel closed and opened with History");

        Press("LocationsButton");
        Press("SidebarToggleBtn");
        Press("HistoryButton");
        Shows(history, "All of that within one fade");
        Press("LocationsButton");
        Press("HistoryButton");
        Shows(history, "Locations and straight back");
        Require(wrong.Count == 0, string.Join(" ", wrong));
        Console.WriteLine("PASS: the sidebar shows the list its heading names.");
    }

    private static void CheckDemoLocations()
    {
        DemoData.Enabled = true;
        var window = new MainWindow();
        try
        {
            var content = (FrameworkElement)window.Content;
            content.Measure(new Size(1200, 800));
            content.Arrange(new Rect(0, 0, 1200, 800));
            content.UpdateLayout();
            ((Button)window.FindName("LocationsButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var list = (ListBox)window.FindName("LocationsList");
            Require(list.Items.Count == 3, "Demo Locations shows three sample sites instead of an empty panel.");
            var workspace = FindWorkspace(content) ?? throw new InvalidOperationException("The demo window contains its scan workspace.");
            var picker = ((Button)workspace.FindName("LocationButton")).ContextMenu;
            var sites = picker.Items.OfType<MenuItem>().Where(item => item.IsCheckable && item.Uid != "ScanUnsaved").ToList();
            Require(sites.Count == 3 && sites.Count(item => item.IsChecked) == 1,
                "The demo picker shows Locations and marks the current site, not just legacy saved scans.");
            Require(CardMenuTestHelpers.Tile(picker, "Manage") is { IsEnabled: true },
                "The demo Location picker includes Manage Locations.");
            sites.Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Require(((TextBlock)workspace.FindName("LocationLabel")).Text == sites.Last().Header.ToString(),
                "Picking a demo Location changes the current site.");
            Require(!System.IO.Directory.Exists(LocationService.Root), "Demo Locations creates no profile directory.");
        }
        finally { window.Close(); }
    }

    private static KillerScan.Controls.ScanWorkspace? FindWorkspace(DependencyObject root)
    {
        if (root is KillerScan.Controls.ScanWorkspace workspace) return workspace;
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
            if (FindWorkspace(System.Windows.Media.VisualTreeHelper.GetChild(root, i)) is { } found) return found;
        return null;
    }

    private static object? Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Instance)!.Invoke(target, args);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
