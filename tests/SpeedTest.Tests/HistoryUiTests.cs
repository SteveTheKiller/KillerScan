using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml;
using Microsoft.Win32;
using KillerScan.Controls;
using KillerScan.Shell;

internal static partial class HistoryUiTests
{
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private static int _checks;
    private sealed class TestApplication : KillerScan.App { protected override void OnStartup(StartupEventArgs e) { } }
    private static object? Call(object target, string name, params object?[] args) => target.GetType().GetMethod(name, Instance)!.Invoke(target, args);
    private static object? Field(object target, string name) => target.GetType().GetField(name, Instance)!.GetValue(target);
    private static void Require(bool condition, string message) { _checks++; if (!condition) throw new InvalidOperationException(message); }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    /// <summary>Runs one other check inside this suite's app host instead of the history checks.</summary>
    internal static Action? Isolated;

    public static Task Run(bool settingsOnly = false, bool tableOnly = false, bool menusOnly = false, bool lifecycleOnly = false)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { CheckUi(settingsOnly, tableOnly, menusOnly, lifecycleOnly); } catch (Exception ex) { failure = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Require(thread.Join(TimeSpan.FromSeconds(120)), "History checks finish within two minutes.");
        if (failure != null) throw new InvalidOperationException("History UI regression failed.", failure);
        if (Isolated == null)
            Console.WriteLine(lifecycleOnly ? "PASS: controlled workspace lifecycle setup."
                : "PASS: " + _checks + " history, context-menu, shortcut and rendering assertions.");
        return Task.CompletedTask;
    }

    public static async Task RunIsolated()
    {
        using var process = Process.Start(new ProcessStartInfo(typeof(HistoryUiTests).Assembly.Location, "--history-ui")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
        Require(await Task.Run(() => process.WaitForExit(120000)), "Isolated history suite finishes within two minutes.");
        Console.Write(await output); Require(process.ExitCode == 0, "Isolated history suite: " + await error);
    }

    private static void CheckUi(bool settingsOnly, bool tableOnly, bool menusOnly, bool lifecycleOnly)
    {
        // Settings writes are redirected for this isolated test process, never to the user's app key.
        using var settings = new TestSettingsKey("HistoryTests");
        settings.TakeOver();
        Capture(settingsOnly, tableOnly, menusOnly, lifecycleOnly);
    }

    private static void Capture(bool settingsOnly, bool tableOnly, bool menusOnly, bool lifecycleOnly)
    {
        var assembly = typeof(KillerScan.App).Assembly;
        typeof(Application).GetField("_resourceAssembly", Static)!.SetValue(null, assembly);
        var app = new TestApplication();
        KillerScan.Services.AppTheme.Configure();
        var directory = TestRepository.Find();
        Require(directory != null, "Application resource source exists.");
        var xml = new XmlDocument(); xml.Load(Path.Combine(directory!.FullName, "App.xaml"));
        var dictionary = xml.DocumentElement!.FirstChild!.FirstChild!.OuterXml.Replace("clr-namespace:KillerScan.Controls", "clr-namespace:KillerScan.Controls;assembly=KillerScan")
            .Replace("clr-namespace:KillerFamily.Layout\"", "clr-namespace:KillerFamily.Layout;assembly=KillerScan\"")
            .Replace("clr-namespace:KillerFamily.Controls\"", "clr-namespace:KillerFamily.Controls;assembly=KillerScan\"");
        var context = new ParserContext { BaseUri = new Uri("pack://application:,,,/KillerScan;component/") };
        context.XmlnsDictionary.Add("", "http://schemas.microsoft.com/winfx/2006/xaml/presentation");
        context.XmlnsDictionary.Add("x", "http://schemas.microsoft.com/winfx/2006/xaml");
        context.XmlnsDictionary.Add("controls", "clr-namespace:KillerScan.Controls;assembly=KillerScan");
        context.XmlnsDictionary.Add("snap", "clr-namespace:KillerFamily.Windowing;assembly=KillerScan");
        context.XmlnsDictionary.Add("kl", "clr-namespace:KillerFamily.Layout;assembly=KillerScan");
        app.Resources = (ResourceDictionary)XamlReader.Parse(PreserveMenuGlyphReferences(dictionary), context);
        assembly.GetType("KillerScan.Services.DemoData", true)!.GetField("Enabled", Static)!.SetValue(null, true);
        var themeManager = assembly.GetType("KillerScan.Services.ThemeManager", true)!;
        var themeType = assembly.GetType("KillerScan.Services.Theme", true)!;
        var accentType = assembly.GetType("KillerScan.Services.Accent", true)!;
        var localeManager = assembly.GetType("KillerScan.Services.LocaleManager", true)!;
        var localeType = assembly.GetType("KillerScan.Services.Locale", true)!;
        void Theme(string name)
        {
            var value = Enum.Parse(themeType, name); themeManager.GetField("_current", Static)!.SetValue(null, value);
            themeManager.GetMethod("LoadDict", Static)!.Invoke(null, new[] { value, Enum.Parse(accentType, name == "SE98" ? "Blue" : "Orange") });
        }
        void Locale(string name)
        {
            var value = Enum.Parse(localeType, name); localeManager.GetField("_current", Static)!.SetValue(null, value);
            localeManager.GetMethod("ApplyInternal", Static)!.Invoke(null, new[] { value });
            ((Action?)localeManager.GetField("LocaleChanged", Static)!.GetValue(null))?.Invoke();
        }
        Theme("Black"); Locale("EnUS");
        // The main window loads Locations at startup; keep that away from the real app data.
        KillerScan.Services.LocationService.Root = Path.Combine(Path.GetTempPath(), "KillerScan-ui-locations-" + Guid.NewGuid().ToString("N"));
        if (Isolated != null) { Isolated(); return; }
        if (lifecycleOnly) { ScanLifecycleTests.Run(); return; }
        if (settingsOnly)
        {
            typeof(MainWindow).GetMethod("PublishGrainTile", Static)!.Invoke(null, null);
            string dialogOutput = Path.Combine(Path.GetTempPath(), "KillerScan-history-dialog-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dialogOutput);
            CheckSettingsDialog(assembly, Theme, Locale, dialogOutput);
            HistoryRetentionTests.Run();
            Console.WriteLine("RENDERED: " + dialogOutput);
            return;
        }
        var window = new MainWindow();
        if (menusOnly) { CheckMenuIcons(window, assembly, directory.FullName, Theme); return; }
        var location = (KillerScan.Services.LocationData)window.GetType().GetProperty("ShellLocation", Instance)!.GetValue(window)!;
        // These checks are about scans. SpeedHistoryUiTests has the speed tests.
        void SeedHistory(IList values)
        {
            location.History.SeedDemo(values.Cast<KillerScan.Services.ScanHistoryEntry>());
            location.SpeedTests.SeedDemo([]);
        }
        var entryType = assembly.GetType("KillerScan.Services.ScanHistoryEntry", true)!;
        var deviceType = assembly.GetType("KillerScan.Services.HistoricalDevice", true)!;
        object Device(string identity, string ip, string name)
        {
            var device = Activator.CreateInstance(deviceType)!;
            foreach (var pair in new[] { ("Identity", identity), ("IpAddress", ip), ("Hostname", name), ("MacAddress", "00:11:22:33:44:55"), ("Vendor", "Fixture"), ("DeviceType", "Server") })
                deviceType.GetProperty(pair.Item1)!.SetValue(device, pair.Item2);
            deviceType.GetProperty("OpenPorts")!.SetValue(device, new List<int> { 22, 8443 });
            return device;
        }
        object Entry(DateTimeOffset time, params object[] devices)
        {
            var entry = Activator.CreateInstance(entryType)!;
            entryType.GetProperty("ScannedAt")!.SetValue(entry, time);
            entryType.GetProperty("Target")!.SetValue(entry, "192.0.2.0/24");
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(deviceType))!;
            foreach (var device in devices) list.Add(device);
            entryType.GetProperty("Devices")!.SetValue(entry, list); return entry;
        }
        var time = new DateTimeOffset(2026, 10, 8, 12, 0, 0, TimeSpan.Zero);
        var missing = Device("missing", "192.0.2.40", "missing, \"quoted\"\nline");
        var before = Entry(time, missing, Device("common", "192.0.2.41", "server-old"));
        var after = Entry(time.AddHours(1), Device("common", "192.0.2.41", "server-new"), Device("added", "192.0.2.42", "new-device"));
        var entries = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(entryType))!;
        entries.Add(before); entries.Add(after); SeedHistory(entries);
        Call(window, "RefreshHistoryList"); Call(window, "ShowHistoryEntry");
        var history = (HistoryWorkspace)Field(window, "_historyWorkspace")!;
        Call(history, "SetView", false);
        var grid = (DataGrid)history.FindName("HistoryChangesGrid");
        var all = (DataGrid)history.FindName("HistoryAllGrid");
        var title = (FrameworkElement)history.FindName("HistoryIdentity");
        var sidebarTitle = (TextBlock)window.FindName("SidebarHeading");

        // History keeps the scan bar, so a scan can start from it; the entry's dates sit in the row under it.
        var scanButton = (Button)Field(window, "_scanWorkspace")!.GetType()
            .GetMethod("FindName")!.Invoke(Field(window, "_scanWorkspace"), ["ScanBtn"])!;
        var bars = (System.Collections.Generic.Dictionary<string, FrameworkElement>)Field(window, "_viewToolbars")!;
        // The window is not shown yet here, so the visibility chain is checked rather than IsVisible.
        Require((string)Field(window, "_workspaceView")! == "history" && bars["scan"].Visibility == Visibility.Visible
            && ((FrameworkElement)Field(window, "_toolbarSurface")!).Visibility == Visibility.Visible
            && scanButton.Visibility == Visibility.Visible,
            "The Scan button stays visible while a History entry is shown.");
        Require(Window.GetWindow(title) == window && ReferenceEquals(title.Parent is FrameworkElement p ? p.Parent : null, history.FindName("HistoryDetails")),
            "The History dates sit in the row under the scan bar, before the device count.");

        // A status the footer trims can still be read in full, and a screen reader hears it.
        var footer = (TextBlock)window.FindName("StatusText");
        Require(System.Windows.Automation.AutomationProperties.GetLiveSetting(footer) == System.Windows.Automation.AutomationLiveSetting.Polite,
            "The footer status is a live region.");
        string shownStatus = footer.Text;
        double shownWidth = footer.MaxWidth;
        var viewField = window.GetType().GetField("_workspaceView", BindingFlags.Instance | BindingFlags.NonPublic)!;
        object shownView = viewField.GetValue(window)!;
        viewField.SetValue(window, "scan");
        footer.MaxWidth = 60;
        footer.Text = "A status far too long for the footer, with what to do next at the end.";
        Require(((string)Call(window, "BuildStatusTooltip")!).StartsWith(footer.Text, StringComparison.Ordinal), "The tooltip carries the whole of a trimmed status.");
        footer.MaxWidth = 2000;
        Require(!((string)Call(window, "BuildStatusTooltip")!).StartsWith(footer.Text, StringComparison.Ordinal), "A status that fits is not repeated in the tooltip.");
        footer.MaxWidth = shownWidth;
        footer.Text = shownStatus;

        // The final status is written while the progress bar is still up, and is heard when it goes.
        var scanPane = (FrameworkElement)Field(window, "_scanWorkspace")!;
        var selectedField = window.GetType().GetField("_selectedWorkspace", BindingFlags.Instance | BindingFlags.NonPublic)!;
        object? shownPane = selectedField.GetValue(window);
        selectedField.SetValue(window, scanPane);
        var bar = (FrameworkElement)Field(scanPane, "ScanProgress")!;
        var paneStatus = (TextBlock)Field(scanPane, "StatusText")!;
        var heard = window.GetType().GetField("_announcedStatus", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var shownBar = bar.Visibility;
        string shownPaneStatus = paneStatus.Text;
        bar.Visibility = Visibility.Visible;
        paneStatus.Text = "Final status of a run";
        Call(window, "UpdateWorkspaceStatus");
        Require((string?)heard.GetValue(window) != "Final status of a run" && footer.Text == "Final status of a run", "Nothing is announced while a run shows progress.");
        bar.Visibility = Visibility.Collapsed;
        Call(window, "UpdateWorkspaceStatus");
        Require((string?)heard.GetValue(window) == "Final status of a run", "The status is announced once the progress bar goes.");
        bar.Visibility = Visibility.Visible;
        Call(window, "UpdateWorkspaceStatus");
        Require(heard.GetValue(window) == null, "A run that ends with the same status as the last one is announced again.");
        bar.Visibility = shownBar;
        paneStatus.Text = shownPaneStatus;
        selectedField.SetValue(window, shownPane);
        viewField.SetValue(window, shownView);

        Require(((Panel)title).Children.OfType<TextBlock>().All(part => part.FontSize == sidebarTitle.FontSize && Equals(part.FontFamily, sidebarTitle.FontFamily)),
            "The history table header is the same size and face as the Scan History heading.");
        string Identity() => string.Concat(((Panel)title).Children.OfType<TextBlock>().Select(part => part.Text));
        var header = (TextBlock)history.FindName("HistorySummary");
        var metadata = (TextBlock)history.FindName("HistoryEntryContext");
        var comparison = (TextBlock)history.FindName("HistoryComparisonContext");
        var root = (FrameworkElement)window.Content;
        BitmapSource RenderWindow(int width, int height)
        {
            Render(root, width, height);
            Call(window, "FitToolbarViews");
            return Render(root, width, height);
        }
        root.Opacity = 1; ((UIElement)window.FindName("RootGrid")).Opacity = 1;
        string output = Path.Combine(Path.GetTempPath(), "KillerScan-history-ui-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(output);
        Require(grid.Items.Count == 3, "Added, missing and changed devices are shown.");
        Require(Identity().Contains("192.0.2.0/24") && Identity().Contains(time.ToString("g")) && Identity().Contains(time.AddHours(1).ToString("g")), "The outer toolbar retains the target and both compared timestamps.");
        Require(metadata.Text.Contains("192.0.2.0/24") && metadata.Text.Contains(time.AddHours(1).ToString("g")), "The target and saved timestamp are identified.");
        Require(comparison.Text.Contains(time.ToString("g")), "The comparison names its previous scan timestamp.");
        Call(window, "OpenSidebar"); Call(window, "ToggleSidebar"); Call(window, "ApplySidebarState", false);
        Render(root, 1200, 780);
        Require((bool)Field(window, "_sidebarCollapsed")! && history.Visibility == Visibility.Visible && header.ActualHeight > 0, "Closing the sidebar preserves the compact history title and snapshot.");
        Require(title.ToolTip is StackPanel tooltip && tooltip.Children.Contains(metadata) && tooltip.Children.Contains(comparison), "Scan metadata belongs to the outer toolbar tooltip.");

        // A saved run's port list grows with the window like the device list's, instead of clipping a printer's "9100".
        Call(history, "SetView", true);
        var ports = all.Columns.Single(column => Equals(column.Header, Application.Current.FindResource("Str_Col_Ports")));
        // The DataGrid shares out star widths in a posted pass, so let it run before reading a column.
        void Settle(int width)
        {
            Render(root, width, 780);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
            Render(root, width, 780);
        }
        Settle(1200);
        double narrowPorts = ports.ActualWidth;
        Settle(1800);
        Require(ports.ActualWidth > narrowPorts + 40, $"The History Open Ports column grows with the window ({narrowPorts:F0} to {ports.ActualWidth:F0}).");
        Call(history, "SetView", false);
        Render(root, 1200, 780);
        CheckStandardTables(window, history, root, output, Theme);
        if (tableOnly) { Console.WriteLine("RENDERED: " + output); return; }
        Require((string)Field(window, "_workspaceView")! == "history", "The selected snapshot remains active.");
        Require(((FrameworkElement)window.FindName("DeviceCountFooter")).Visibility == Visibility.Collapsed, "History does not show the hidden live scan's device count.");
        Require(Call(window, "GetSelectedDevice") == null, "History cannot act on a hidden live selection.");
        Require(((ScanWorkspace)Field(window, "_scanWorkspace")!).ExportContext == "history", "The rail export targets history.");
        object removed = grid.Items.Cast<object>().Single(row => ReferenceEquals(row.GetType().GetProperty("Device")!.GetValue(row), missing));
        grid.SelectedItem = removed; grid.CurrentItem = removed;
        Require((string)Call(history, "CopyValue", "ip")! == "192.0.2.40", "Missing-device copy uses the saved address.");
        Require(((string)Call(history, "CopyValue", "details")!).Contains("22, 8443"), "Copy details includes saved ports.");
        Require(((string)Call(history, "BuildCsv")!).Contains("\"missing, \"\"quoted\"\"\nline\""), "CSV quotes embedded commas, quotes and newlines.");
        var menu = grid.ContextMenu;
        // The card is built as it opens (right-click or the Menu key), from the selection.
        void Open() => history.PrepareHistoryCard(menu, grid);
        Open();
        // Copy details starts in the card's drawer.
        var copies = CardMenuTestHelpers.Actions(menu).Where(pair => new[] { "ip", "mac", "host" }.Contains(pair.Key)).ToList();
        Require(copies.Count == 3 &&copies.All(pair => pair.Value.IsEnabled), "Saved row copy actions are available.");
        Require(menu.Items.OfType<MenuItem>().Where(item => !CardMenuTestHelpers.IsCardSlot(item)).All(item => !string.IsNullOrWhiteSpace(item.InputGestureText))
            // Action tiles only: the card's own Customize, Done and Reset buttons have no shortcut.
            && CardMenuTestHelpers.Actions(menu).Values.OfType<System.Windows.Controls.Primitives.ButtonBase>()
                .All(button => !string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetAcceleratorKey(button))),
            "Every history menu action shows its shortcut.");
        Require(CardMenuTestHelpers.Actions(menu).Keys.All(action => !new[] { "Ping", "Ssh", "Rdp", "Rescan", "Trust" }.Contains(action)), "Historical menus contain no live commands.");
        Save(RenderWindow(1200, 780), Path.Combine(output, "History-Black-sidebar-closed.png"));
        SaveMenu(menu, app, Path.Combine(output, "History-menu.png"));
        history.PrepareHistoryCard(history.ContextMenu, null);
        Require(!CardMenuTestHelpers.Actions(history.ContextMenu).Keys.Any(action => new[] { "ip", "mac", "host", "details" }.Contains(action)), "Pane background cannot copy a previously selected row.");
        typeof(HistoryWorkspace).GetMethod("SelectContextRow", Static)!.Invoke(null, new object?[] { grid, null });
        Open();
        Require(grid.SelectedItem == null && !CardMenuTestHelpers.Actions(menu)["ip"].IsEnabled, "Grid background clears the selected historical target.");
        var rowContainer = (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(0);
        typeof(HistoryWorkspace).GetMethod("SelectContextRow", Static)!.Invoke(null, new object[] { grid, rowContainer });
        Require(ReferenceEquals(grid.SelectedItem, rowContainer.Item), "Right-click selects its own row.");
        foreach (var shortcut in new[] { (Key.F3, ModifierKeys.None), (Key.Enter, ModifierKeys.None), (Key.R, ModifierKeys.Control), (Key.S, ModifierKeys.Control), (Key.H, ModifierKeys.Control | ModifierKeys.Alt), (Key.G, ModifierKeys.Control | ModifierKeys.Shift) })
            Require(history.HandleShortcut(shortcut.Item1, shortcut.Item2), "Historical network or wrong-format shortcuts cannot fall through: " + shortcut.Item1);
        Require(!history.HandleShortcut(Key.C, ModifierKeys.Control, true), "Text inputs retain normal copy behavior.");
        double comparisonTableY = grid.TranslatePoint(new Point(), root).Y;
        Require(history.HandleShortcut(Key.H, ModifierKeys.Control | ModifierKeys.Shift) && all.Visibility == Visibility.Visible && all.Items.Count == 2, "History's view shortcut shows the saved snapshot.");
        RenderWindow(1200, 780);
        Require(Identity() == metadata.Text && Identity().Contains("192.0.2.0/24"),
            "All devices identifies the selected scan target and saved date.");
        Require(Math.Abs(all.TranslatePoint(new Point(), root).Y - comparisonTableY) <= 0.5,
            "Switching to all devices preserves the whole-window table position.");
        Save(RenderWindow(1200, 780), Path.Combine(output, "History-All-Black.png"));
        Require(!((string)Call(history, "BuildCsv")!).Contains("192.0.2.40"), "All-devices export excludes devices only present in the older snapshot.");
        history.HandleShortcut(Key.H, ModifierKeys.Control | ModifierKeys.Shift);
        foreach (string theme in Enum.GetNames(themeType))
        {
            Theme(theme); Call(window, "ApplyFlatChrome");
            Save(Render(root, 1200, 780), Path.Combine(output, "History-" + theme + ".png"));
            Require(header.ActualHeight > 0 && grid.ActualHeight > 0, theme + ": compact history title and rows render.");
            // The stroke itself is drawn once a window is on screen, which this one never is.
            Require(new[] { "HistoryCurrentTimestamp", "HistoryPreviousTimestamp" }.Select(name => (TextBlock)history.FindName(name)).All(date =>
                Equals(date.Foreground, app.FindResource("PrimaryBrush")) && KillerFamily.Theming.Marker.GetEnabled(date)), theme + ": both dates use the current accent and have a marker stroke.");
            Require(Equals(((RadioButton)history.FindName("HistoryChangesViewButton")).Foreground, app.FindResource("PrimaryBrush")) &&
                ((RadioButton)history.FindName("HistoryChangesViewButton")).Opacity == 1, theme + ": selected view is fully visible in the accent.");
        }
        Theme("Black");
        foreach (string accent in Enum.GetNames(accentType))
        {
            themeManager.GetMethod("LoadDict", Static)!.Invoke(null, new[] { Enum.Parse(themeType, "Black"), Enum.Parse(accentType, accent) });
            Render(root, 1200, 780);
            Require(Equals(((TextBlock)history.FindName("HistoryCurrentTimestamp")).Foreground, app.FindResource("PrimaryBrush")) &&
                Equals(((RadioButton)history.FindName("HistoryChangesViewButton")).Foreground, app.FindResource("PrimaryBrush")),
                accent + ": timestamps and selected view follow an accent change.");
        }
        Theme("Black");
        foreach (string locale in Enum.GetNames(localeType))
        {
            Locale(locale); history.RefreshLocale(); Open();
            Render(root, 1200, 780);
            SaveMenu(menu, app, Path.Combine(output, "History-menu-" + locale + ".png"));
            Require(Identity().Contains("192.0.2.0/24") && Identity().Contains(time.ToString("g")) && Identity().Contains(time.AddHours(1).ToString("g")) && !comparison.Text.StartsWith("Str_"), locale + ": target and both dates remain identified.");
            Require(Equals(grid.Columns[0].Header, app.FindResource("Str_History_Change")) && Equals(all.Columns[0].Header, app.FindResource("Str_Col_Ip")), locale + ": both grid headings change language.");
            Require(menu.Items.OfType<MenuItem>().Where(item => !CardMenuTestHelpers.IsCardSlot(item)).All(item => item.Header is string text && text.Length > 0 && !text.StartsWith("Str_"))
                && CardMenuTestHelpers.Actions(menu).Values.OfType<System.Windows.Controls.Primitives.ButtonBase>()
                    .All(button => button.Content is string text && text.Length > 0 && !text.StartsWith("Str_")),
                locale + ": menu labels and card chips resolve.");
            foreach (var view in new[] { ("changes", "Str_History_ViewChanges", "HistoryChangesViewButton", "Changes"),
                ("all", "Str_History_ViewAll", "HistoryAllViewButton", "All Devices") })
            {
                string label = (string)app.FindResource(view.Item2);
                var button = (RadioButton)history.FindName(view.Item3);
                var choice = (Button)CardMenuTestHelpers.Actions(menu)[view.Item1];
                Require(Equals(button.Content, label) && Equals(choice.Tag, label), locale + ": view buttons and card tiles share the localized label: " + button.Content + " / " + choice.Tag + " / " + label);
                Require(!label.Any(char.IsUpper) || label.Any(char.IsLower), locale + ": cased view labels use normal capitalization.");
                Require(Equals(button.ToolTip, "Ctrl+Shift+H") && System.Windows.Automation.AutomationProperties.GetAcceleratorKey(choice) == "Ctrl+Shift+H",
                    locale + ": normal-case labels preserve the view shortcut.");
                if (locale == "EnUS") Require(label == view.Item4, "English view labels use the established casing.");
            }
            foreach (double scale in new[] { 1.0, 1.5, 2.5 })
            {
                Call(window, "ApplyAppScale", scale, false); Render(root, 1200, 780);
                Require(header.ActualHeight > 0, locale + ": compact title survives app scaling.");
                if (locale == "UkUA" && scale == 1.5) Save(Render(root, 1200, 780), Path.Combine(output, "History-Ukrainian-150.png"));
            }
        }
        Locale("EnUS"); Call(window, "ApplyAppScale", 1.0, false);
        Call(history, "ShowEntry", before); Require(((TextBlock)history.FindName("HistorySummary")).Text == (string)app.FindResource("Str_History_FirstScan") && comparison.Text.Length == 0, "First snapshots have no invented comparison.");
        Call(history, "ShowEntry", new object?[] { null }); Open();
        Require(metadata.Text.Length == 0 && grid.Items.Count == 0 && !CardMenuTestHelpers.Actions(menu)["export"].IsEnabled, "Empty history clears stale context and export availability.");
        CheckCatalog(window, app);
        ((FrameworkElement)window.FindName("ShortcutsOverlay")).Visibility = Visibility.Visible;
        object first = Activator.CreateInstance(typeof(MainWindow).GetNestedType("KbLayer", BindingFlags.NonPublic)!)!;
        Call(window, "ApplyShortcutView", false, false, false, first);
        Save(Render(root, 1200, 780), Path.Combine(output, "Shortcut-list.png"));
        Call(window, "ApplyShortcutView", true, false, false, first);
        Save(Render(root, 1200, 780), Path.Combine(output, "Shortcut-map.png"));
        ((FrameworkElement)window.FindName("ShortcutsOverlay")).Visibility = Visibility.Collapsed;
        CheckServices(assembly);
        CheckSettingsDialog(assembly, Theme, Locale, output);
        HistoryRetentionTests.Run();
        CheckHistorySettingsMenu(window, app, output);
        Call(history, "ShowEntry", after);
        Call(window, "OpenSidebar"); Call(window, "ApplySidebarState", false);
        var dense = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(entryType))!;
        for (int i = 0; i < 30; i++) dense.Add(Entry(time.AddHours(i)));
        SeedHistory(dense);
        Call(window, "RefreshHistoryList"); Call(window, "ShowHistoryEntry");
        Save(RenderWindow(1200, 780), Path.Combine(output, "History-compact-sidebar.png"));
        var heading = (TextBlock)window.FindName("SidebarHeading");
        var sidebar = (FrameworkElement)window.FindName("HistorySidebar");
        var sidebarParent = (FrameworkElement)sidebar.Parent;
        Require(heading.Text == "History" && heading.TextAlignment == TextAlignment.Center,
            "The English sidebar heading is capitalized and centered.");
        var headingGroup = (Panel)window.FindName("HistorySidebarHeader");
        Require(Math.Abs(headingGroup.TranslatePoint(new Point(), sidebarParent).X + headingGroup.ActualWidth / 2 - sidebarParent.ActualWidth / 2) < 1,
            "The glyph and heading are centered together across the sidebar.");
        Require(headingGroup.Children[0] is KillerFamily.Controls.CutIcon { Child: TextBlock glyph } && glyph.Text == (string)((Button)window.FindName("HistoryButton")).Content,
            "The centered heading has the existing history glyph immediately to its left.");
        foreach (string locale in Enum.GetNames(localeType))
        {
            Locale(locale); Render(root, 1200, 780);
            double headingLeft = heading.TranslatePoint(new Point(), sidebarParent).X;
            Require(headingLeft >= 0 && headingLeft + heading.ActualWidth <= sidebarParent.ActualWidth + 0.5,
                locale + ": the sidebar heading wraps inside the sidebar instead of running past its edges.");
        }
        Locale("EnUS"); Render(root, 1200, 780);
        var historyList = (ListBox)window.FindName("HistoryList");
        var firstRow = (ListBoxItem)historyList.ItemContainerGenerator.ContainerFromIndex(0);
        Require(firstRow.ActualHeight <= 38 && firstRow.ActualHeight >= 32,
            "Date-first rows have small padding and readable spacing.");
        var texts = new List<TextBlock>();
        void Collect(DependencyObject parent)
        {
            // The Place's name is collapsed unless History lists every Place, and the icon in front is no text.
            if (parent is TextBlock text and not KillerFamily.Accessibility.Glyph && text.Visibility == Visibility.Visible) texts.Add(text);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++) Collect(VisualTreeHelper.GetChild(parent, i));
        }
        var secondRow = (ListBoxItem)historyList.ItemContainerGenerator.ContainerFromIndex(1);
        Collect(secondRow);
        Require(texts.Count == 2 && texts[0].Text.Contains(":") && texts[0].FontSize == 13 &&
            Equals(texts[0].Foreground, app.FindResource("PrimaryBrush")) && texts[1].Text == "192.0.2.0/24" && texts[1].FontSize == 11 &&
            Equals(texts[1].Foreground, app.FindResource("MutedTextBrush")),
            "The larger accented date is first and the smaller muted target is below it.");
        Console.WriteLine("SIDEBAR: rowHeight=" + firstRow.ActualHeight + " visibleRows=" + Math.Floor(historyList.ActualHeight / firstRow.ActualHeight));

        // At the default width the widest date shows in full at its normal size in every theme. At
        // the narrowest width the grip allows, it draws up to 15% smaller first and is trimmed only
        // past that. Measured in the app's own Killer Sans UI: this process is not KillerScan.exe,
        // so the theme's "pack://application:,,,/" font would otherwise fall back to Segoe UI.
        var widest = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(entryType))!;
        widest.Add(Entry(new DateTimeOffset(2026, 12, 28, 22, 58, 0, TimeSpan.Zero)));
        SeedHistory(widest);
        Call(window, "RefreshHistoryList");
        var widthSaved = window.GetType().GetField("_sidebarWidthSaved", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var baseWidth = window.GetType().GetField("_sidebarBaseWidth", BindingFlags.Instance | BindingFlags.NonPublic)!;
        double narrowest = (double)window.GetType().GetField("SidebarMinPx", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        double defaultWidth = (double)baseWidth.GetValue(window)!;
        // An animated open freezes the panel at its open width until the tween completes, which never
        // happens offscreen. Release it so the panel follows its column as it does on screen.
        sidebar.ClearValue(FrameworkElement.WidthProperty);
        sidebar.HorizontalAlignment = HorizontalAlignment.Stretch;
        foreach (var (label, saved, scale) in new[] { ("default", false, 1.0), ("narrowest", true, 1.0), ("narrowest", true, 2.5) })
        {
            widthSaved.SetValue(window, saved);
            baseWidth.SetValue(window, saved ? narrowest : defaultWidth);
            Call(window, "ApplyAppScale", scale, false);
            foreach (string name in Enum.GetNames(themeType))
            {
                Theme(name);
                var uiFont = (FontFamily)app.Resources.MergedDictionaries[0]["UiFont"];
                if (uiFont.Source.StartsWith("./Fonts/", StringComparison.Ordinal))
                    app.Resources["UiFont"] = new FontFamily(new Uri("pack://application:,,,/KillerScan;component/"), uiFont.Source);
                else app.Resources.Remove("UiFont");
                Call(window, "ApplyFlatChrome"); Call(window, "ApplySidebarState", false); Render(root, 1200, 780);
                var row = (ListBoxItem)historyList.ItemContainerGenerator.ContainerFromIndex(0);
                var date = DateIn(row);
                var face = new Typeface(date.FontFamily, date.FontStyle, date.FontWeight, date.FontStretch);
                double needed = new FormattedText(date.Text, System.Globalization.CultureInfo.CurrentCulture, date.FlowDirection,
                    face, date.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(date).PixelsPerDip).WidthIncludingTrailingWhitespace;
                string where = name + ", " + label + " sidebar at " + (scale * 100) + "% zoom (" + needed.ToString("0.#") + " needed at " +
                    date.FontSize.ToString("0.##") + ", " + date.ActualWidth.ToString("0.#") + " available)";
                if (!saved)
                    Require(date.FontSize == 13 && needed <= date.ActualWidth + 0.5, "The widest date shows in full at its normal size: " + where);
                else
                    Require(date.FontSize >= 13 * 0.85 - 0.01 && (needed <= date.ActualWidth + 0.5 || Math.Abs(date.FontSize - 13 * 0.85) < 0.01),
                        "A narrow sidebar shrinks the date before trimming it: " + where);
            }
        }
        app.Resources.Remove("UiFont");
        TextBlock DateIn(ListBoxItem item) => VisualChildren<TextBlock>(item).First(text => text is not KillerFamily.Accessibility.Glyph);
        // A width the user chose is kept even when the row font is wide: the date shrinks instead of
        // the panel growing. Courier New stands in for a wide row font.
        Call(window, "ApplyAppScale", 1.0, false);
        Theme("Black"); Call(window, "ApplyFlatChrome");
        widthSaved.SetValue(window, true);
        baseWidth.SetValue(window, narrowest);
        historyList.FontFamily = new FontFamily("Courier New");
        Call(window, "ApplySidebarState", false); Render(root, 1200, 780);
        {
            var row = (ListBoxItem)historyList.ItemContainerGenerator.ContainerFromIndex(0);
            var date = DateIn(row);
            Require(date.FontFamily.Source == "Courier New" && Math.Abs(sidebar.ActualWidth - narrowest) < 30 && date.FontSize < 13 && date.FontSize >= 13 * 0.85 - 0.01,
                "A wide row font keeps the chosen sidebar width and draws the date smaller (" + sidebar.ActualWidth.ToString("0.#") +
                " wide, date at " + date.FontSize.ToString("0.##") + ").");
        }
        historyList.ClearValue(Control.FontFamilyProperty);
        widthSaved.SetValue(window, false);
        baseWidth.SetValue(window, defaultWidth);
        Call(window, "ApplySidebarState", false);
        SeedHistory(entries);
        Call(window, "RefreshHistoryList"); Call(window, "ShowHistoryEntry");
        Console.WriteLine("RENDERED: " + output);
    }


    private static IEnumerable<T> VisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) yield return match;
            foreach (var descendant in VisualChildren<T>(child)) yield return descendant;
        }
    }

    private static void CheckStandardTables(MainWindow window, HistoryWorkspace history, FrameworkElement root, string output, Action<string> theme)
    {
        var scan = (ScanWorkspace)Field(window, "_scanWorkspace")!;
        var standard = (DataGrid)scan.FindName("ResultsGrid");
        var surface = (Grid)window.FindName("TerminalLayout");
        var frame = (Border)window.FindName("DevicesPane");
        var summary = (TextBlock)history.FindName("HistorySummary");
        var toggle = (RadioButton)history.FindName("HistoryAllViewButton");
        var identity = (FrameworkElement)history.FindName("HistoryIdentity");
        var supplemental = (FrameworkElement)Field(window, "_workspaceSummary")!;
        Rect Bounds(FrameworkElement element) => new Rect(element.TranslatePoint(new Point(), root), element.RenderSize);
        BitmapSource Draw(int width)
        {
            Render(root, width, 780); Call(window, "FitToolbarViews");
            return Render(root, width, 780);
        }
        void Compare(string name, int width, bool open)
        {
            if (open && (bool)Field(window, "_sidebarCollapsed")!) Call(window, "OpenSidebar");
            else if (!open && !(bool)Field(window, "_sidebarCollapsed")!) Call(window, "ToggleSidebar");
            Call(window, "ApplySidebarState", false);
            Call(window, "ShowScanView", "devices");
            Save(Draw(width), Path.Combine(output, "Devices-" + name + "-" + width + "-" + open + ".png"));
            var standardBounds = Bounds(standard);
            var standardInset = standard.TranslatePoint(new Point(), surface);
            var standardHeader = VisualChildren<System.Windows.Controls.Primitives.DataGridColumnHeader>(standard)
                .First(header => header.Column != null && Equals(header.Column.Header, Application.Current.FindResource("Str_Col_Ip")));
            var headerTemplate = standardHeader.Template;
            var headerBackground = standardHeader.Background;
            var headerForeground = standardHeader.Foreground;
            var clipAtCorner = surface.Clip.FillContains(new Point(0, 0));
            var radius = frame.CornerRadius;
            Require(supplemental.Visibility == Visibility.Collapsed, name + ": normal Devices has no supplemental row.");
            foreach (bool all in new[] { false, true })
            {
                Call(window, "ShowHistoryEntry"); Call(history, "SetView", all);
                var grid = (DataGrid)history.FindName(all ? "HistoryAllGrid" : "HistoryChangesGrid");
                Save(Draw(width), Path.Combine(output, "History-" + (all ? "All-" : "Changes-") + name + "-" + width + "-" + open + ".png"));
                string context = name + "/" + width + "/" + open + "/" + all;
                var inset = grid.TranslatePoint(new Point(), surface);
                Require(Math.Abs(inset.X - standardInset.X) < 0.5 && Math.Abs(inset.Y - standardInset.Y) < 0.5 &&
                    Math.Abs(Bounds(grid).Left - standardBounds.Left) < 0.5 && Math.Abs(grid.ActualWidth - standardBounds.Width) < 0.5,
                    context + ": table starts at the same frame edge and fills the standard Devices width (inset " + inset +
                    " vs " + standardInset + ", left " + Bounds(grid).Left + " vs " + standardBounds.Left + ", width " +
                    grid.ActualWidth + " vs " + standardBounds.Width + "; frame " + Bounds(frame) + ", surface " + Bounds(surface) +
                    ", summary " + Bounds(summary) + ", identity " + Bounds(identity) + ", toggle " + Bounds(toggle) + ", history " + Bounds(history) + ").");
                Require(ReferenceEquals(grid.Template, standard.Template) && ReferenceEquals(grid.RowStyle, standard.RowStyle) &&
                    ReferenceEquals(grid.CellStyle, standard.CellStyle) && grid.ColumnHeaderHeight == standard.ColumnHeaderHeight &&
                    grid.RowHeight == standard.RowHeight && grid.BorderThickness == standard.BorderThickness &&
                    Equals(grid.Background, standard.Background) && Equals(grid.HorizontalGridLinesBrush, standard.HorizontalGridLinesBrush),
                    context + ": shared table template, rows, cells, header height, fill and borders match Devices.");
                var heading = VisualChildren<System.Windows.Controls.Primitives.DataGridColumnHeader>(grid).First(header => header.Column != null);
                Require(ReferenceEquals(heading.Template, headerTemplate) && Equals(heading.Background, headerBackground) &&
                    Equals(heading.Foreground, headerForeground) && heading.Padding == standardHeader.Padding,
                    context + ": actual rendered column headers use the standard Devices style.");
                // The tab-side corners follow the active tab (ApplyPaneCorners squares the end tab's
                // corner), so only the corners away from the tabs must match Devices.
                var now = frame.CornerRadius;
                bool sameRadius = (bool)Field(window, "_tabsAtBottom")!
                        ? now.TopLeft == radius.TopLeft && now.TopRight == radius.TopRight
                        : now.BottomLeft == radius.BottomLeft && now.BottomRight == radius.BottomRight,
                    sameClip = surface.Clip.FillContains(new Point(0, 0)) == clipAtCorner,
                    framed = ReferenceEquals(surface, frame.Child), hosted = ReferenceEquals(history.Parent, Field(window, "_workspaceBody"));
                Require(sameRadius && sameClip && framed && hosted,
                    context + ": history uses the same rounded table frame and clipping as Devices (radius " + sameRadius +
                    ", clip " + sameClip + ", frame child " + framed + ", host " + hosted + ": " + history.Parent?.GetType().Name + ").");
                Require(supplemental.Visibility == Visibility.Visible && Bounds(summary).Bottom <= Bounds(frame).Top &&
                    Bounds(toggle).Bottom <= Bounds(frame).Top && Bounds(identity).Bottom <= Bounds(frame).Top &&
                    (Bounds(identity).Right <= Bounds(summary).Left + 1 || Bounds(identity).Bottom <= Bounds(summary).Top + 1) &&
                    Bounds(summary).Right <= Bounds(toggle).Left && !frame.IsAncestorOf(summary) && !frame.IsAncestorOf(toggle),
                    context + ": identity, counts and view switch are above the table without an enclosing panel.");
            }
            Call(window, "ShowScanView", "devices"); Draw(width);
            Require(Math.Abs(Bounds(standard).Y - standardBounds.Y) < 0.5 && supplemental.Visibility == Visibility.Collapsed,
                name + ": returning to Devices restores its original whole-window geometry.");
        }
        theme("Black"); Call(window, "ApplyFlatChrome");
        foreach (bool open in new[] { false, true })
            foreach (int width in new[] { 1200, 800, 640 }) Compare("Black", width, open);
        foreach (string name in Enum.GetNames(typeof(KillerScan.App).Assembly.GetType("KillerScan.Services.Theme", true)!))
        {
            if (name == "Black") continue;
            theme(name); Call(window, "ApplyFlatChrome"); Compare(name, 1200, false);
        }
        theme("Black"); Call(window, "ApplyFlatChrome");
        foreach (double scale in new[] { 1.5, 2.5 })
        {
            Call(window, "ApplyAppScale", scale, false); Compare("Black-scale-" + scale, 1200, false);
        }
        Call(window, "ApplyAppScale", 1.0, false);
        Call(window, "ShowHistoryEntry"); Call(history, "SetView", false); Draw(1200);
    }

    private static int _settingsApplyCalls;
    private static bool RejectSettings(object policy) { _settingsApplyCalls++; return false; }

    private static void CheckSettingsDialog(Assembly assembly, Action<string> theme, Action<string> locale, string output)
    {
        var policyType = assembly.GetType("KillerScan.Services.HistoryRetention", true)!;
        var modeType = assembly.GetType("KillerScan.Services.HistoryRetentionMode", true)!;
        var dialogType = assembly.GetType("KillerScan.Controls.HistorySettingsDialog", true)!;
        var policy = Activator.CreateInstance(policyType, Enum.Parse(modeType, "Count"), 100, 30)!;
        var callback = Delegate.CreateDelegate(typeof(Func<,>).MakeGenericType(policyType, typeof(bool)),
            typeof(HistoryUiTests).GetMethod(nameof(RejectSettings), Static)!);
        Window NewDialog() => (Window)Activator.CreateInstance(dialogType, Instance, null, new object[] { policy, callback }, null)!;
        BitmapSource Draw(Window dialog)
        {
            ((UIElement)dialog.FindName("RootBorder")).Opacity = 1;
            var surface = (FrameworkElement)dialog.Content;
            surface.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            int width = (int)Math.Ceiling(Math.Max(dialog.MinWidth, surface.DesiredSize.Width));
            surface.Measure(new Size(width, double.PositiveInfinity));
            return Render(surface, width, (int)Math.Ceiling(surface.DesiredSize.Height));
        }
        void CheckLayout(Window dialog, string context)
        {
            var surface = (FrameworkElement)dialog.Content;
            var caption = (TextBlock)dialog.FindName("SettingsCaption");
            var rows = (Grid)dialog.FindName("RetentionRows");
            var days = (TextBox)dialog.FindName("DaysBox");
            var countField = (TextBox)dialog.FindName("CountBox");
            var timeOption = (RadioButton)dialog.FindName("TimeMode");
            var countOption = (RadioButton)dialog.FindName("CountMode");
            Rect Bounds(FrameworkElement item) => new Rect(item.TranslatePoint(new Point(), surface), item.RenderSize);
            Require(caption.FontFamily.Equals((FontFamily)dialog.FindResource("BrandSansFont")) && caption.FontSize == 18,
                context + ": the caption uses the family heading font beside the wordmark.");
            Require(Math.Abs(Bounds(days).X - Bounds(countField).X) < 0.5 &&
                Math.Abs(Bounds(days).Top + days.ActualHeight / 2 - Bounds(timeOption).Top - timeOption.ActualHeight / 2) <= 0.5 &&
                Math.Abs(Bounds(countField).Top + countField.ActualHeight / 2 - Bounds(countOption).Top - countOption.ActualHeight / 2) <= 0.5,
                context + ": options, values and units share aligned rows.");
            Require(Bounds(days).Right <= Bounds(rows).Right && Bounds(countField).Right <= Bounds(rows).Right &&
                Bounds(rows).Bottom <= Bounds((Button)dialog.FindName("OkButton")).Top,
                context + ": content stays within the compact card without overlapping buttons.");
            foreach (var selection in new[] { timeOption, countOption, (RadioButton)dialog.FindName("AllMode") })
            {
                // The label is the template's ContentPresenter; it must carry no bitmap effect.
                Require(ReferenceEquals(selection.Style, dialog.FindResource("ThemeRadio")) &&
                    Descendants(selection).OfType<ContentPresenter>().FirstOrDefault() is ContentPresenter label && label.Effect == null,
                    context + ": selection uses the existing family template without a label bitmap effect.");
            }
            Require(dialog.UseLayoutRounding && dialog.SnapsToDevicePixels &&
                TextOptions.GetTextFormattingMode(dialog) == TextFormattingMode.Display &&
                TextOptions.GetTextRenderingMode(dialog) == TextRenderingMode.ClearType &&
                ((UIElement)dialog.FindName("DialogCard")).Effect == null,
                context + ": sharp family text configuration is local to the dialog and the shadow is a sibling.");
            if (Equals(dialog.FindResource("DialogWordmarkVisibility"), Visibility.Visible))
                Require(Bounds(caption).Bottom <= Bounds(rows).Top && Bounds(caption).Right <= Bounds((Button)dialog.FindName("CaptionCloseButton")).Left,
                    context + ": the localized inline caption clears the close control and body.");
        }
        // These dialog fixtures open no history files and write no settings.
        var input = NewDialog();
        var count = (RadioButton)input.FindName("CountMode");
        var time = (RadioButton)input.FindName("TimeMode");
        var all = (RadioButton)input.FindName("AllMode");
        var countBox = (TextBox)input.FindName("CountBox");
        var daysBox = (TextBox)input.FindName("DaysBox");
        Require(count.IsChecked == true && countBox.Text == "100", "New-history dialog defaults to 100 scans.");
        foreach (string value in new[] { "", "0", "-1", "word", "2147483648" })
        {
            countBox.Text = value;
            Require(Call(input, "ReadPolicy") == null, "Invalid count is rejected: " + value);
        }
        foreach (string value in new[] { "1", "100", "2147483647" })
        {
            countBox.Text = value;
            Require(Call(input, "ReadPolicy") != null, "Positive count boundary is accepted: " + value);
        }
        time.IsChecked = true;
        Require(count.IsChecked == false && all.IsChecked == false && !countBox.IsEnabled && daysBox.IsEnabled,
            "Time retention is mutually exclusive and enables only its duration.");
        foreach (string value in new[] { "", "0", "-1", "36501", "1.5" })
        {
            daysBox.Text = value;
            Require(Call(input, "ReadPolicy") == null, "Invalid duration is rejected: " + value);
        }
        foreach (string value in new[] { "1", "30", "36500" })
        {
            daysBox.Text = value;
            Require(Call(input, "ReadPolicy") != null, "Duration boundary is accepted: " + value);
        }
        all.IsChecked = true;
        Require(time.IsChecked == false && count.IsChecked == false && !daysBox.IsEnabled && !countBox.IsEnabled &&
            Call(input, "ReadPolicy") != null, "Save all ignores inactive editor values.");
        int calls = _settingsApplyCalls;
        var save = (Button)input.FindName("OkButton");
        var cancel = (Button)input.FindName("CancelButton");
        Require(save.IsDefault && cancel.IsCancel, "Enter saves and Escape cancels through the dialog's keyboard buttons.");
        save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(_settingsApplyCalls == calls + 1, "The actual Save button passes the selected policy to its application callback.");
        calls = _settingsApplyCalls;
        Call(input, "Cancel_Click", input, new RoutedEventArgs());
        Require(_settingsApplyCalls == calls, "Cancel invokes no settings or history mutation.");
        // A refused value is announced and the field that needs fixing gets focus, so pressing
        // Enter on OK is not met with silence by a screen reader.
        count.IsChecked = true;
        countBox.Text = "0";
        save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var validation = (TextBlock)input.FindName("ValidationText");
        Require(_settingsApplyCalls == calls && validation.Visibility == Visibility.Visible
                && System.Windows.Automation.AutomationProperties.GetLiveSetting(validation) == System.Windows.Automation.AutomationLiveSetting.Assertive
                && ReferenceEquals(FocusManager.GetFocusedElement(input), countBox),
            "An invalid retention value is announced and focuses its field.");
        var entryType = assembly.GetType("KillerScan.Services.ScanHistoryEntry", true)!;
        var fixture = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(entryType))!;
        var now = new DateTimeOffset(2026, 10, 8, 12, 0, 0, TimeSpan.Zero);
        foreach (var stamp in new[] { now.AddDays(1), now.AddDays(-30).AddTicks(-1), now.AddDays(-30), now.AddDays(-1) })
        {
            var entry = Activator.CreateInstance(entryType)!;
            entryType.GetProperty("ScannedAt")!.SetValue(entry, stamp);
            fixture.Add(entry);
        }
        object Policy(string mode, int countValue = 100, int daysValue = 30) =>
            Activator.CreateInstance(policyType, Enum.Parse(modeType, mode), countValue, daysValue)!;
        IList Plan(object selected) => (IList)Call(selected, "Retained", fixture, now)!;
        var latest = Plan(Policy("Count", 2));
        Require(latest.Count == 2 && ReferenceEquals(latest[0], fixture[0]) && ReferenceEquals(latest[1], fixture[3]),
            "Count retention plans the latest timestamps while preserving archive order.");
        var timed = Plan(Policy("Time"));
        Require(timed.Count == 3 && ReferenceEquals(timed[1], fixture[2]),
            "Time retention includes its exact boundary and future timestamps.");
        Require(Plan(Policy("SaveAll")).Count == 4 && fixture.Count == 4,
            "Save all preserves every scan and retention plans never mutate the source fixture.");
        Require(Plan(Policy("Count", int.MaxValue)).Count == 4, "A count larger than history preserves the entire archive.");
        foreach (string name in Enum.GetNames(assembly.GetType("KillerScan.Services.Theme", true)!))
        {
            theme(name);
            var dialog = NewDialog();
            Save(Draw(dialog), Path.Combine(output, "History-settings-" + name + ".png"));
            CheckLayout(dialog, name);
            Require(((TextBox)dialog.FindName("CountBox")).ActualHeight > 0, name + ": themed history settings render.");
            dialog.Close();
        }
        theme("Black");
        foreach (string name in Enum.GetNames(assembly.GetType("KillerScan.Services.Locale", true)!))
        {
            locale(name);
            var dialog = NewDialog();
            Draw(dialog);
            CheckLayout(dialog, name);
            Require(((RadioButton)dialog.FindName("AllMode")).Content is string label && !label.StartsWith("Str_"),
                name + ": retention labels resolve.");
            Require(((Button)dialog.FindName("OkButton")).Content is string text && !text.StartsWith("Str_"),
                name + ": save label resolves.");
            if (name == "UkUA") Save(Draw(dialog), Path.Combine(output, "History-settings-Ukrainian.png"));
            dialog.Close();
        }
        locale("EnUS");
        foreach (double scale in new[] { 1.0, 1.25, 1.5, 2.0 })
        {
            var dialog = NewDialog();
            var image = Draw(dialog);
            Require(image.PixelHeight <= 250 && image.PixelWidth <= 440,
                "English settings uses a compact whole-window footprint.");
            var surface = (FrameworkElement)dialog.Content;
            var scaled = new RenderTargetBitmap((int)Math.Ceiling(image.PixelWidth * scale),
                (int)Math.Ceiling(image.PixelHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            scaled.Render(surface);
            Save(scaled, Path.Combine(output, "History-settings-Black-" + (int)(scale * 100) + ".png"));
            CheckLayout(dialog, "Scale " + scale);
            dialog.Close();
        }
    }

    private static void CheckCatalog(MainWindow window, Application app)
    {
        var rows = (Array)typeof(MainWindow).GetField("ShortcutRows", Static)!.GetValue(null)!;
        foreach (object row in rows)
        {
            var type = row.GetType(); string gesture = (string)type.GetField("Item1")!.GetValue(row)!;
            string key = (string)type.GetField("Item2")!.GetValue(row)!;
            var args = new object[] { gesture, Activator.CreateInstance(typeof(MainWindow).GetNestedType("KbLayer", BindingFlags.NonPublic)!)!, "" };
            // Alt+drag and Alt+right-drag are mouse gestures with no keycap; the map must skip them.
            bool mouse = gesture.EndsWith("drag", StringComparison.Ordinal);
            Require((bool)typeof(MainWindow).GetMethod("TryParseGesture", Static)!.Invoke(null, args)! != mouse,
                mouse ? "Keyboard map leaves the mouse gesture off the keys: " + gesture : "Keyboard map recognizes " + gesture);
            Require(app.FindResource(key) is string text && text.Length > 0, "Shortcut description resolves: " + key);
        }
        Call(window, "BuildShortcutRows");
        Call(window, "BuildKeyboardMap", Activator.CreateInstance(typeof(MainWindow).GetNestedType("KbLayer", BindingFlags.NonPublic)!)!);
        // A floor against an accidentally truncated catalog. The Profiles and toolbar-style rows left
        // with those features on 2026-10-26, so it sits below the count from before then.
        Require(rows.Length >= 60, "The list and map include the added contextual shortcuts: " + rows.Length + ".");
        // One layer button is on, the layer the map shows, and a second click on it leaves it on.
        var layers = ((System.Collections.IDictionary)typeof(MainWindow).GetField("_kbLayerBtns", Instance)!.GetValue(window)!).Values
            .OfType<System.Windows.Controls.Primitives.ToggleButton>().ToArray();
        Require(layers.Length == 6 && layers[0].IsChecked == true && layers.Count(b => b.IsChecked == true) == 1,
            "The keyboard map opens with its first layer button on.");
        for (int click = 1; click <= 2; click++)
        {
            layers[2].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Require(layers[2].IsChecked == true && layers.Count(b => b.IsChecked == true) == 1,
                "Click " + click + " on a layer button shows that layer and leaves only its button on.");
        }
    }

    private static void CheckHistorySettingsMenu(MainWindow window, Application app, string output)
    {
        var icon = (Button)window.FindName("HistoryButton");
        var menu = icon.ContextMenu;
        Call(window, "HistorySettingsMenu_Opening", icon, null);
        // FlyoutPlacement.Attach (KillerUI) targets the unscaled root and places the menu from the
        // button through its callback, so the anchor is the button whatever opened the menu.
        Require(menu.Placement == System.Windows.Controls.Primitives.PlacementMode.Custom && menu.PlacementTarget != null
                && menu.CustomPopupPlacementCallback != null && menu.HorizontalOffset == 0 && menu.VerticalOffset == 0,
            "Mouse and native keyboard menu opening use the history button anchor, never the pointer.");
        // Rail flyouts are placed by the kit's FlyoutPlacement: against the window's unscaled root
        // (so app size cannot shift them), beside the rail, at their button's height but never
        // below the pane's corner.
        var root = (FrameworkElement)window.FindName("RootGrid");
        var themeButton = (Button)window.FindName("ThemeButton");
        Call(window, "ThemeButton_Click", themeButton, new RoutedEventArgs());
        var themeMenu = (ContextMenu)typeof(MainWindow).GetField("_themeContextMenu", Instance)!.GetValue(window)!;
        Require(ReferenceEquals(themeMenu.PlacementTarget, root) && themeMenu.Placement == System.Windows.Controls.Primitives.PlacementMode.Custom
            && themeMenu.CustomPopupPlacementCallback != null, "The theme flyout uses the family placement against the unscaled root.");
        CheckThemeMenuInset(window, themeMenu, Path.Combine(output, "Theme-menu.png"));
        themeMenu.IsOpen = false;
        var langButton = (Button)window.FindName("LangButton");
        Call(window, "LangButton_Click", langButton, new RoutedEventArgs());
        Require(ReferenceEquals(langButton.ContextMenu.PlacementTarget, root) && langButton.ContextMenu.CustomPopupPlacementCallback != null,
            "The language flyout uses the family placement against the unscaled root.");
        langButton.ContextMenu.IsOpen = false;
        Require(CardMenuTestHelpers.TileIds(menu).SequenceEqual(new[] { "ThisLocation", "AllLocations", "Settings" }),
            "The history card offers This Location, All Locations and Settings as tiles.");
        var all = CardMenuTestHelpers.Tile(menu, "AllLocations")!;
        Require(System.Windows.Automation.AutomationProperties.GetName(all) == ((string)app.FindResource("Str_History_AllLocations")).TrimEnd('.', '…').TrimEnd(),
            "The history icon also offers the all-Locations switch, as a tile.");
        var item = CardMenuTestHelpers.Tile(menu, "Settings")!;
        Require(System.Windows.Automation.AutomationProperties.GetName(item) == ((string)app.FindResource("Str_History_Settings")).TrimEnd('.', '…').TrimEnd()
                && System.Windows.Automation.AutomationProperties.GetAcceleratorKey(item) == "Ctrl+Alt+R",
            "The history icon offers localized settings with its visible shortcut.");
        string settingsKeys = System.Windows.Automation.AutomationProperties.GetAcceleratorKey(item);
        var rows = (Array)typeof(MainWindow).GetField("ShortcutRows", Static)!.GetValue(null)!;
        Require(rows.Cast<object>().Count(row => ((string)row.GetType().GetField("Item1")!.GetValue(row)!).Replace(" ", "") == settingsKeys) == 1,
            "The new gesture is unique in the app catalogue.");
        var match = typeof(MainWindow).GetMethod("IsHistorySettingsShortcut", Static)!;
        Require((bool)match.Invoke(null, new object[] { Key.R, ModifierKeys.Control | ModifierKeys.Alt })!,
            "The bound chord is recognized by the live shortcut handler.");
        foreach (var modifiers in new[] { ModifierKeys.None, ModifierKeys.Control, ModifierKeys.Control | ModifierKeys.Shift, ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift })
            Require(!(bool)match.Invoke(null, new object[] { Key.R, modifiers })!, "Other R chords retain their existing scope.");
        SaveMenu(menu, app, Path.Combine(output, "History-settings-menu.png"));
        string Asked(int scans, int tests) => ((TextBlock)((Window)Call(window, "CreateHistoryRemovalConfirmation", scans, tests, null)!).FindName("DetailText")).Text;
        Require(Asked(0, 3) == string.Format((string)app.FindResource("Str_History_RemoveTestsConfirm"), 3) &&
            Asked(7, 3) == string.Format((string)app.FindResource("Str_History_RemoveBothConfirm"), 7, 3), "The removal dialog counts speed tests apart from scans.");
        var confirmation = (Window)Call(window, "CreateHistoryRemovalConfirmation", 7, 0, null)!;
        Require(((TextBlock)confirmation.FindName("DetailText")).Text == string.Format((string)app.FindResource("Str_History_RemoveConfirm"), 7),
            "The actual removal dialog names its deletion count and permanent effect.");
        // 98SE keeps the gray button and has red words on it. Every other theme fills the button.
        string redPart = confirmation.TryFindResource("UseDialogCaption") is true ? "OutlineTextBrush" : "PrimaryButtonFaceBrush";
        var delete = ((Button)confirmation.FindName("OkButton")).TryFindResource(redPart) switch
        {
            SolidColorBrush plain => plain.Color,
            GradientBrush shaded => shaded.GradientStops[0].Color,
            _ => Colors.Transparent,
        };
        Require(delete.R > 2 * delete.G && delete.R > 2 * delete.B, $"The removal dialog's Delete is red, not {delete}.");
        Require(((Button)confirmation.FindName("CancelButton")).IsDefault && !((Button)confirmation.FindName("OkButton")).IsDefault,
            "Enter answers Cancel, because pruned scans can't be brought back.");
        ((UIElement)confirmation.FindName("RootBorder")).Opacity = 1;
        var surface = (FrameworkElement)confirmation.Content;
        surface.Measure(new Size(400, double.PositiveInfinity));
        Save(Render(surface, 400, (int)Math.Ceiling(surface.DesiredSize.Height)), Path.Combine(output, "History-removal-confirmation.png"));
        ((Button)confirmation.FindName("CancelButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(!(bool)Property(confirmation, "Confirmed")!, "The actual confirmation Cancel declines deletion.");
        var accepted = (Window)Call(window, "CreateHistoryRemovalConfirmation", 7, 0, null)!;
        ((Button)accepted.FindName("OkButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require((bool)Property(accepted, "Confirmed")!, "The actual Delete scans button explicitly confirms.");
    }

    // Family rule: the hover rows, the accent pills, the first row and the last switch sit 8px from
    // the theme card's outer edge on every side. Measured from the live open menu's layout.
    private static void CheckThemeMenuInset(MainWindow window, ContextMenu menu, string path)
    {
        // A hidden test window's popup may not lay out, so the menu is measured as its own root.
        menu.ApplyTemplate();
        menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        menu.Arrange(new Rect(menu.DesiredSize)); menu.UpdateLayout();
        var card = (FrameworkElement)menu.Template.FindName("MenuRoot", menu);
        Rect Bounds(FrameworkElement e) => e.TransformToAncestor(card).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        FrameworkElement Hover(Control c) => (FrameworkElement)c.Template.FindName("bd", c);
        var radios = ((Panel)window.FindName("ThemeRadios")).Children.OfType<RadioButton>().ToArray();
        var first = Bounds(Hover(radios[0]));
        var grain = Bounds(Hover((CheckBox)window.FindName("FilmGrainCheck")));
        var last = Bounds(Hover((CheckBox)window.FindName("KillerIconsCheck")));
        var pill = Bounds((FrameworkElement)window.FindName("AccentStripDot0"));
        var lastPill = Bounds((FrameworkElement)window.FindName("AccentStripDot7"));
        double w = card.ActualWidth, h = card.ActualHeight;
        string report = $"row L{first.Left} T{first.Top}, pill T{pill.Top} R{w - pill.Right}, grain L{grain.Left} R{w - grain.Right} B{grain.Bottom}, icons L{last.Left} T{last.Top} R{w - last.Right} B{h - last.Bottom}, card {w}x{h}";
        Require(Math.Abs(first.Left - 8) < 0.5 && Math.Abs(first.Top - 8) < 0.5 && Math.Abs(grain.Left - 8) < 0.5
                && Math.Abs(w - grain.Right - 8) < 0.5 && last.Top >= grain.Bottom - 0.5 && Math.Abs(last.Left - 8) < 0.5
                && Math.Abs(h - last.Bottom - 8) < 0.5 && Math.Abs(w - last.Right - 8) < 0.5,
            "The theme rows sit 8px from the card's left, top, right and bottom edges: " + report + ".");
        Require(pill.Width > 0 && Math.Abs(pill.Top - 8) < 0.5 && Math.Abs(w - pill.Right - 8) < 0.5 && Math.Abs(w - lastPill.Right - 8) < 0.5,
            "The accent pills sit 8px from the card's top and right edges: " + report + ".");
        card.Opacity = 1;   // the template fades in from 0
        var picture = Render(menu, (int)Math.Ceiling(menu.ActualWidth), (int)Math.Ceiling(menu.ActualHeight));
        Save(picture, path);
        // A color to pick is a raised piece like any other: light along its top edge at rest. The picked one has its ring there.
        string picked = KillerScan.Services.ThemeManager.AccentChoiceFor(KillerScan.Services.ThemeManager.Current).ToString();
        for (int i = 0; i < 8; i++)
        {
            var color = (FrameworkElement)window.FindName("AccentStripDot" + i);
            if ((string)color.Tag == picked) continue;
            var at = color.TransformToAncestor(menu).TransformBounds(new Rect(color.RenderSize));
            var column = new byte[8 * 4];
            picture.CopyPixels(new Int32Rect((int)(at.Left + at.Width / 2), (int)at.Top, 1, 8), column, 4, 0);
            double Light(int row) => 0.114 * column[row * 4] + 0.587 * column[row * 4 + 1] + 0.299 * column[row * 4 + 2];
            double edge = Enumerable.Range(0, 4).Max(Light);
            Require(edge > Light(7) + 15, $"The color {color.Tag} in the theme menu has a raised edge: {edge:0} at its top, {Light(7):0} inside.");
        }
    }

    private static object? Property(object value, string name) => value.GetType().GetProperty(name, Instance)!.GetValue(value);

    private static void CheckServices(Assembly assembly)
    {
        var workspace = new ScanWorkspace("192.0.2.0/24", true);
        var host = new KillerScan.Engine.NetworkDevice { IpAddress = "192.0.2.40", Hostname = "service-fixture", DeviceType = "Server", OpenPorts = new List<int> { 22, 53, 3389, 8443 } };
        workspace.LoadSnapshot("192.0.2.0/24", new[] { host });
        Call(workspace, "RefreshServices");
        var grid = (DataGrid)workspace.FindName("ServicesGrid");
        var rows = grid.Items.Cast<object>().ToArray();
        Require(rows.Length > 0 && rows.Any(row => (int)row.GetType().GetProperty("Port")!.GetValue(row)! == 22), "Service tests include an SSH target.");
        foreach (var row in rows.Where(row => (int)row.GetType().GetProperty("Port")!.GetValue(row)! is 22 or 53 or 3389 or 8443))
        {
            grid.SelectedItem = row; grid.CurrentItem = row;
            string endpoint = (string)Call(workspace, "ServiceCopyText", "CopyEndpoint")!;
            Require(endpoint.EndsWith(":" + row.GetType().GetProperty("Port")!.GetValue(row)), "Service copy uses the selected endpoint.");
            KillerScan.Controls.ScanDeviceActionEventArgs? raised = null;
            workspace.DeviceAction += (_, e) => raised = e;
            int port = (int)row.GetType().GetProperty("Port")!.GetValue(row)!;
            Require(workspace.HandleServiceShortcut(Key.S, ModifierKeys.Control), "Services consumes the SSH chord.");
            Require(port == 22 ? raised?.ServicePort == 22 : raised == null, "SSH is available only for an SSH service.");
            raised = null;
            Require(workspace.HandleServiceShortcut(Key.Enter, ModifierKeys.None), "Services consumes the browser chord.");
            Require(port == 8443 ? raised?.ServicePort == 8443 : raised == null, "Browser shortcuts preserve the web service port and ignore unrelated services.");
            raised = null;
            Require(workspace.HandleServiceShortcut(Key.D, ModifierKeys.Control), "Services consumes the RDP chord.");
            Require(port == 3389 ? raised?.ServicePort == 3389 : raised == null, "RDP shortcuts require the selected RDP service.");
        }
        var menu = grid.ContextMenu;
        workspace.PrepareServiceCard();
        // Copy port starts in the card's drawer; Copy endpoint and Copy IP are on the card as it opens.
        var copies = CardMenuTestHelpers.Actions(menu).Where(pair => new[] { "CopyEndpoint", "CopyIp" }.Contains(pair.Key)).ToList();
        Require(copies.Count == 2 && copies.All(pair => !string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetAcceleratorKey(pair.Value))),
            "Service copy actions have menu hints.");
    }

    private static BitmapSource Render(FrameworkElement element, int width, int height)
    {
        element.Measure(new Size(width, height)); element.Arrange(new Rect(0, 0, width, height)); element.UpdateLayout();
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); image.Render(element); return image;
    }
    private static void Save(BitmapSource image, string path)
    { var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image)); using var stream = File.Create(path); encoder.Save(stream); }
    private static void SaveMenu(ContextMenu menu, Application app, string path)
    {
        var surface = new StackPanel { Background = (Brush)app.FindResource("MenuBackgroundBrush") };
        var items = menu.Items.Cast<UIElement>().ToArray(); menu.Items.Clear();
        foreach (var item in items) surface.Children.Add(item);
        Save(Render(surface, 440, 370), path); surface.Children.Clear();
        foreach (var item in items) menu.Items.Add(item);
    }
}
