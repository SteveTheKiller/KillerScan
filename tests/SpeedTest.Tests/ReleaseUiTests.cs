using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The release checks of the whole window, run on the real app (RealAppHost, --demo on a fresh profile) and worked
/// only through its own doors (AppDoors): the theme menu and its accent pills, the language menu, the view tabs, the
/// app size keys, Alt+Shift+G, the Menu key for the device and service cards, F2, Enter, Space on a topology card,
/// the scan chevron and the tiles on every card. Every picture is RealAppHost.Capture of the main window, a popup it
/// opened or a dialog it owns, saved to KS_SURFACE_SHOTS or a fresh %TEMP%\KillerScan-release-ui-* folder.
///
/// Device and service actions are caught before they launch anything (AppDoors.CatchDeviceActions), and no copy
/// tile or copy key is pressed: the text a copy tile would put on the clipboard is read from the workspace's own
/// ServiceCopyText instead, so a run never touches the clipboard. The topology exports are read from the
/// workspace's own writers (BuildTopologySvg, WriteTopologyRaster): their tiles open a save dialog.
/// </summary>
internal static class ReleaseUiTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static MainWindow _window = null!;
    private static ScanWorkspace _workspace = null!;
    private static string _output = "";

    internal static void Run(MainWindow window)
    {
        Start(window, "release-ui");
        Section("themes", Themes);
        Section("film grain", FilmGrainOff);
        Section("killer icons", KillerIconSwitch);
        Section("locales", Locales);
        Section("language menu", LanguageMenu);
        Section("scan options", () => ScanOptionsUiChecks.Run(_window, _workspace));
        Section("services", Services);
        Section("devices", Devices);
        Section("topology", Topology);
        Console.WriteLine("PASS: every theme and accent, Film Grain off, the icon switch, 30 locales, the language menu, scan options, service and device cards, and topology on the real app.");
        Console.WriteLine("Release UI shots: " + _output);
    }

    internal static void RunScanOptions(MainWindow window)
    {
        Start(window, "scan-options");
        var chevron = (Button)_workspace.FindName("ScanMenuButton");
        Section("checks", () => ScanOptionsUiChecks.Run(_window, _workspace));
        Section("themes", () =>
        {
            foreach (Theme theme in Enum.GetValues(typeof(Theme)))
            {
                AppDoors.Theme(_window, theme);
                CaptureSettings(theme.ToString(), chevron);
            }
            AppDoors.Theme(_window, Theme.Black);
        });
        Section("locales", () =>
        {
            foreach (Locale locale in ShippedLocales())
            {
                AppDoors.Language(_window, locale);
                Require(AutomationProperties.GetName(chevron) == Loc("Str_Btn_ScanMenu"),
                    locale + ": the scan chevron's accessible label follows the language.");
                var menu = ScanOptionsUiChecks.OpenRealSettings(chevron);
                foreach (var chip in ScanOptionsUiChecks.Chips(menu))
                {
                    // Untagged is the unknown-port choice, which sits outside ScanOptions.Features.
                    string want = Loc("Str_Options_" + (chip.Tag as string ?? "ProbeUnknownPorts"));
                    Require(want.Length > 0 && !want.StartsWith("Str_") && AutomationProperties.GetName(chip) == want && chip.Content is string { Length: > 0 },
                        locale + ": every scan setting has a translated label.");
                }
                AppDoors.Close(menu);
                if (locale is Locale.SlSI or Locale.De) CaptureSettings(locale.ToString(), chevron);
            }
        });
        Section("narrow and large", () =>
        {
            AppDoors.Language(_window, Locale.SlSI);
            _window.Width = 800;
            RealAppHost.Pump(600);
            CaptureSettings("SlSI-narrow", chevron);
            _window.Width = 1200;
            RealAppHost.Pump(600);
            AppDoors.AppSize(_window, 1.5);
            CaptureSettings("SlSI-scale150", chevron);
            AppDoors.AppSize(_window, 1.0);
            AppDoors.Language(_window, Locale.EnUS);
        });
        Console.WriteLine("PASS: scan settings button, card and chips, profile JSON, defaults, dependencies, every theme and 22 locales on the real app.");
        Console.WriteLine("Scan settings shots: " + _output);
    }

    private static void Start(MainWindow window, string name)
    {
        _window = window;
        _workspace = (ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", Any)!.GetValue(window)!;
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        _output = shots is { Length: > 0 } ? shots : Path.Combine(Path.GetTempPath(), "KillerScan-" + name + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_output);
        window.Width = 1200;
        window.Height = 780;
        RealAppHost.Pump(600);
        AppDoors.Theme(window, Theme.Black);
        AppDoors.Accent(window, Accent.Orange);
        AppDoors.Language(window, Locale.EnUS);
        AppDoors.Tab(window, "scan");
        Require(((DataGrid)_workspace.FindName("ResultsGrid")).Items.Count >= 2, "--demo opens on its sample network.");
    }

    private static void Section(string name, Action run)
    {
        var clock = Stopwatch.StartNew();
        run();
        Console.WriteLine($"  {name}: {clock.Elapsed.TotalSeconds:0.0}s");
    }

    // Every theme at the accent the theme menu lands on, then each accent on the themes that offer them. Scan is the
    // window's primary button, so its fill is the primary style's gradient everywhere but 98SE,
    // which is flat, and Trash Polka, where it is an outline.
    private static void Themes()
    {
        int states = 0, expected = 0;
        var scan = (Button)_workspace.FindName("ScanBtn");
        void Check(Theme theme, string state)
        {
            states++;
            if (theme == Theme.SE98) CheckClassicCaption();
            else if (theme == Theme.TrashPolka)
                Require(scan.Background is SolidColorBrush { Color.A: 0 } && scan.FindResource("PrimaryButtonEdgeBrush") is SolidColorBrush edge
                    && edge.Color == ((SolidColorBrush)_window.FindResource("PrimaryBrush")).Color, state + ": Scan is an outline in the accent over the ink.");
            else Require(scan.Background is LinearGradientBrush,state + ": Scan's primary fill uses a gradient.");
        }
        foreach (Theme theme in Enum.GetValues(typeof(Theme)))
        {
            AppDoors.Theme(_window, theme);
            Require(ThemeManager.Current == theme, "The theme menu switched to " + theme + ".");
            expected++;
            Check(theme, theme + "/" + ThemeManager.AccentChoiceFor(theme));
            Save(RealAppHost.Capture(_window), theme.ToString());
            if (!ThemeManager.SupportsAccents(theme)) continue;
            foreach (Accent accent in Enum.GetValues(typeof(Accent)))
            {
                AppDoors.Accent(_window, accent);
                Require(ThemeManager.Current == theme && ThemeManager.AccentChoiceFor(theme) == accent,
                    theme + ": the " + accent + " pill applied its accent.");
                expected++;
                Check(theme, theme + "/" + accent);
            }
        }
        Require(states == expected && expected > Enum.GetValues(typeof(Theme)).Length, "All " + expected + " theme/accent states were checked (" + states + ").");
        AppDoors.Theme(_window, Theme.Black);
        AppDoors.Accent(_window, Accent.Orange);
        Console.WriteLine($"  {states} theme/accent states.");
    }

    // 98SE: a caption that holds the whole scan bar, with drawn caption buttons that fill it (KillerUI TitleTabs.ClassicButton).
    private static void CheckClassicCaption()
    {
        var maximize = (Button)_window.FindName("MaximizeBtn");
        var captionRoot = (Grid)_window.FindName("RootGrid");
        var captionBox = maximize.TransformToAncestor(captionRoot).TransformBounds(new Rect(maximize.RenderSize));
        var tools = (FrameworkElement)_window.FindName("TitleToolbarHost");
        var toolsBox = tools.TransformToAncestor(captionRoot).TransformBounds(new Rect(tools.RenderSize));
        double caption = captionRoot.RowDefinitions[0].ActualHeight;
        Require(toolsBox.Top >= 1 && toolsBox.Bottom <= caption - 1,
            "The scan toolbar stands inside the 98SE caption with room over and under it: " + toolsBox.Top + " to " + toolsBox.Bottom + " of " + caption + ".");
        Require(Math.Abs(caption - 27) < 0.1 && Math.Abs(captionBox.Width - 25) < 0.1 &&
            Math.Abs(captionBox.Top - 2) < 0.1 && Math.Abs(caption - captionBox.Bottom - 2) < 0.1,
            "98SE has a 27px caption whose 25px wide buttons fill it but for two pixels over and under: caption "
                + caption + ", button " + captionBox.Top + " to " + captionBox.Bottom + ", width " + captionBox.Width + ".");
        foreach (string name in new[] { "MinimizeGlyph", "MaximizeGlyph", "CloseGlyph" })
        {
            DependencyObject at = (DependencyObject)_window.FindName(name);
            while (at is not System.Windows.Controls.ContentPresenter) at = System.Windows.Media.VisualTreeHelper.GetParent(at);
            // The content lies in the button's CutIcon, and that is what is hidden.
            var glyph = System.Windows.Media.VisualTreeHelper.GetParent(at) as KillerFamily.Controls.CutIcon ?? (UIElement)at;
            while (at is not System.Windows.Controls.Button) at = System.Windows.Media.VisualTreeHelper.GetParent(at);
            Require((glyph.Opacity == 0 || !glyph.IsVisible) &&AppDoors.Descendants(at).OfType<KillerScan.Controls.RetroCaptionFace>().Any(face => face.IsVisible),
                "98SE draws Windows 98's mark in place of the modern " + name + ".");
        }
    }

    // Alt+Shift+G turns Film Grain off; then no tiled grain layer may draw on any scan view. It goes back on after.
    private static void FilmGrainOff()
    {
        bool start = FilmGrain.Enabled;
        void Press(bool want)
        {
            AppDoors.Key(_window, Key.G, ModifierKeys.Alt | ModifierKeys.Shift);
            Require(FilmGrain.Enabled == want, "Alt+Shift+G turned Film Grain " + (want ? "on." : "off."));
        }
        if (start) Press(false);
        foreach (string view in new[] { "scan", "services", "topology" })
        {
            AppDoors.Tab(_window, view);
            var drawn = AppDoors.Descendants(_window).OfType<Border>()
                .Where(border => border.Background is ImageBrush { TileMode: TileMode.Tile } && Drawn(border))
                .Select(border => string.IsNullOrEmpty(border.Name) ? border.TemplatedParent?.GetType().Name ?? "Border" : border.Name)
                .ToList();
            Require(drawn.Count == 0, view + ": with Film Grain off no grain layer is drawn (" + string.Join(", ", drawn) + ").");
        }
        Press(true);
        if (!start) Press(false);
        AppDoors.Tab(_window, "scan");
    }

    // The theme menu's switch between the Killer icons and Windows' own in the file picker. It also finds a picture that is
    // missing from KillerScan's program file, which would show as Windows' icon without an error.
    private static void KillerIconSwitch()
    {
        var check = _window.FindName("KillerIconsCheck") as CheckBox;
        Require(check != null, "The theme menu has a switch for the Killer icons.");
        bool start = KillerIcons.Enabled;
        foreach (bool on in new[] { !start, start })
        {
            check!.IsChecked = on;
            check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Require(KillerIcons.Enabled == on, "The switch turned the Killer icons " + (on ? "on." : "off."));
            foreach (var (path, isFolder) in new[] { (@"C:\Scans", true), (@"C:\", true), ("Office.pdf", false), ("Office.csv", false), ("Office.html", false) })
            {
                var killer = KillerIcons.For(path, isFolder, 16);
                Require(on ? killer != null && ReferenceEquals(ShellIcons.Small(path, isFolder), killer) : killer == null && ShellIcons.Small(path, isFolder) != null,
                    path + " has " + (on ? "its Killer icon." : "Windows' icon."));
            }
        }
    }

    private static bool Drawn(UIElement element)
    {
        if (!element.IsVisible) return false;
        for (DependencyObject? node = element; node != null; node = VisualTreeHelper.GetParent(node))
            if (node is UIElement e && e.Opacity <= 0) return false;
        return true;
    }

    private static readonly string[] TopologyKeys = ["Settings", "Pattern", "Orientation", "NodeScale", "Font", "FontSize", "Hierarchy",
        "Radial", "Ring", "Grid", "Vertical", "VerticalUp", "Horizontal", "HorizontalLeft", "Default", "Links", "LinkStyle", "Straight", "Curved", "Reset",
        "ByRole", "ByType", "ByIp", "ByVendor"];

    // The kit's enum can name a language before KillerScan has its strings file; the menu lists only shipped ones.
    private static IEnumerable<Locale> ShippedLocales() =>
        Enum.GetValues(typeof(Locale)).Cast<Locale>().Where(l => ShippedLanguages.Ships(LocaleManager.FileFor(l)));

    private static void Locales()
    {
        var chevron = (Button)_workspace.FindName("ScanMenuButton");
        foreach (Locale locale in ShippedLocales())
        {
            AppDoors.Language(_window, locale);
            Require(LocaleManager.Current == locale, "The language menu switched to " + locale + ".");
            Require(Loc("Str_Btn_Scan") is { Length: > 0 } scan && !scan.StartsWith("Str_"), locale + ": the Scan label resolves.");
            Require(AutomationProperties.GetName(chevron) == Loc("Str_Btn_ScanMenu"), locale + ": the scan chevron's accessible label follows the language.");
            foreach (string key in TopologyKeys)
                Require(Application.Current.TryFindResource("Str_Topology_" + key) is string { Length: > 0 }, locale + ": topology label " + key + " resolves.");
            if (locale is Locale.UkUA or Locale.NbNO or Locale.PtBR or Locale.SlSI or Locale.HiIN or Locale.IdID or Locale.NlNL or Locale.ThTH)
                foreach (double scale in new[] { 1.0, 1.5 })
                {
                    AppDoors.AppSize(_window, scale);
                    Save(RealAppHost.Capture(_window), locale + "-" + scale.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                }
        }
        AppDoors.AppSize(_window, 1.0);
        AppDoors.Language(_window, Locale.EnUS);
    }

    private static void LanguageMenu()
    {
        var menu = AppDoors.LanguageMenu(_window);
        var radios = AppDoors.Descendants(menu).OfType<RadioButton>().ToList();
        // Where they really stand: a column is the languages with the same left edge.
        var columns = radios.GroupBy(radio => Math.Round(radio.TranslatePoint(new Point(0, 0), menu).X)).ToList();
        Require(columns.Count == 3 && columns.All(column => column.Count() == 10),
            "The language menu has three balanced columns of 10: " + string.Join(", ", columns.Select(c => c.Count())) + ".");
        foreach (string locale in new[] { "UkUA", "NbNO", "PtBR", "SlSI", "SvSE", "KoKR", "Ar", "HeIL", "FaIR", "UrPK", "HiIN", "IdID", "NlNL", "ThTH" })
            Require(radios.Any(radio => Equals(radio.Tag, locale)), locale + ": the language is selectable in the menu.");
        Require(radios.Count(radio => radio.IsChecked == true) == 1 && Equals(radios.Single(r => r.IsChecked == true).Tag, LocaleManager.Current.ToString()),
            "The language menu marks exactly the current language.");
        Save(RealAppHost.Capture(menu), "LanguageMenu");
        AppDoors.Close(menu);
    }

    // The service card on the services view: its default tiles, what each one does for the service under it, and the
    // selection a right-press keeps or replaces. Demo scans are random, so Scan re-rolls until a web service, SSH and
    // DNS all show; Remote Desktop is checked when the roll has one.
    private static void Services()
    {
        AppDoors.Tab(_window, "services");
        var grid = (DataGrid)_workspace.FindName("ServicesGrid");
        var scan = (Button)_workspace.FindName("ScanBtn");
        object? web = null, ssh = null, dns = null;
        for (int roll = 0; roll < 15 && (web == null || ssh == null || dns == null); roll++)
        {
            if (roll > 0) { AppDoors.Click(scan); RealAppHost.Pump(400); }
            var rows = grid.Items.Cast<object>().ToList();
            web = rows.FirstOrDefault(row => Value(row, "WebAddress") != null);
            ssh = rows.FirstOrDefault(row => Port(row) == 22);
            dns = rows.FirstOrDefault(row => Port(row) == 53);
        }
        Require(web != null && ssh != null && dns != null, "A demo scan shows a web service, SSH and DNS.");
        object? rdp = grid.Items.Cast<object>().FirstOrDefault(row => Port(row) == 3389);
        if (rdp == null) Console.WriteLine("  (this roll has no Remote Desktop service; its tile check is skipped)");
        var raised = new List<ScanDeviceActionEventArgs>();
        using (AppDoors.CatchDeviceActions(_workspace, raised))
        {
            AppDoors.RightPress(grid, dns!);
            Require(grid.SelectedItems.Count == 1 && ReferenceEquals(grid.SelectedItem, dns),
                "Right-pressing the DNS service selects it: " + grid.SelectedItems.Count + " selected, cells in logical tree "
                + AppDoors.Descendants((DataGridRow)grid.ItemContainerGenerator.ContainerFromItem(dns)).OfType<DataGridCell>().Count()
                + ", container of row " + (ItemsControl.ContainerFromElement(grid, (DataGridRow)grid.ItemContainerGenerator.ContainerFromItem(dns)) != null)
                + ", selection mode " + grid.SelectionMode + "/" + grid.SelectionUnit + ".");
            var card = OpenCard();
            var shown = VisibleTiles(card);
            Require(shown.Keys.OrderBy(id => id).SequenceEqual(new[] { "Browser", "CopyEndpoint", "CopyIp", "Rdp", "SelectAll", "Ssh" }.OrderBy(id => id)),
                "The service card opens on two full rows (SSH as, Copy service name, Copy port, Copy hostname and Export start in the drawer): "
                    + string.Join(", ", shown.Keys) + ".");
            Require(new[] { "Browser", "Ssh", "Rdp" }.All(id => !shown[id].IsEnabled), "DNS services dim the web, SSH and RDP tiles.");
            // The hostname and port copies come out of the drawer the way a person brings them out, for the checks below.
            string L(string key) => _window.TryFindResource(key) as string ?? key;
            AppDoors.TileFromDrawer(card, "CopyPort", L("Str_Services_CopyPort"), L("Str_Card_EditDone"), L("Str_Card_Customize"));
            AppDoors.TileFromDrawer(card, "CopyHost", L("Str_Ctx_CopyHost"), L("Str_Card_EditDone"), L("Str_Card_Customize"));
            AppDoors.Close(card);
            Require(grid.SelectedItems.Count == 1 && ReferenceEquals(grid.SelectedItem, dns), "Right-clicking the DNS service selects only it: " + grid.SelectedItems.Count + " selected, "
                + string.Join(", ", grid.SelectedItems.Cast<object>().Select(r => Ip(r) + ":" + Port(r))) + ", wanted " + Ip(dns!) + ":53, "
                + (grid.Items.Contains(dns!) ? "still listed" : "no longer listed") + ".");
            Require(CopyText("CopyEndpoint") == ScanWorkspace.ServiceEndpoint(Ip(dns!), 53) && CopyText("CopyService") == (string)Value(dns!, "Service")!
                    && CopyText("CopyPort") == "53",
                "Copy actions use the selected service endpoint: '" + CopyText("CopyEndpoint") + "', '" + CopyText("CopyService") + "', '"
                    + CopyText("CopyPort") + "'.");

            AppDoors.AddToSelection(grid, grid.Items.IndexOf(web!));
            AppDoors.RightPress(grid, web!);
            Require(grid.SelectedItems.Count == 2 && ReferenceEquals(grid.CurrentItem, web), "Right-click keeps a selected group and targets the clicked service.");
            Require(CopyText("CopyEndpoint").Split(new[] { Environment.NewLine }, StringSplitOptions.None).Length == 2, "Copy endpoint includes all selected services.");
            AppDoors.RightPress(grid, ssh!);
            Require(grid.SelectedItems.Count == 1 && ReferenceEquals(grid.CurrentItem, ssh), "Right-clicking a different service replaces the selection.");

            if (grid.Items.Cast<object>().FirstOrDefault(row => string.IsNullOrWhiteSpace(Value(row, "Hostname") as string)) is { } unnamed)
            {
                AppDoors.RightPress(grid, unnamed);
                card = OpenCard();
                Require(!VisibleTiles(card)["CopyHost"].IsEnabled && CopyText("CopyHost") == "", "Copy hostname never substitutes a MAC address.");
                AppDoors.Close(card);
            }

            var connections = new List<(object Row, string Action)> { (web!, "Browser"), (ssh!, "Ssh") };
            if (rdp != null) connections.Add((rdp, "Rdp"));
            foreach (var (row, action) in connections)
            {
                AppDoors.RightPress(grid, row);
                card = OpenCard();
                var tile = VisibleTiles(card)[action];
                Require(tile.IsEnabled, action + " is live on a port " + Port(row) + " service.");
                raised.Clear();
                AppDoors.Click(tile);
                Require(raised.Count == 1 && raised[0].Device.IpAddress == Ip(row) && raised[0].Action == action && raised[0].ServicePort == Port(row),
                    action + " carries the selected service's host and port.");
                if (card.IsOpen) AppDoors.Close(card);
            }

            AppDoors.RightPress(grid, dns!);
            raised.Clear();
            AppDoors.Key(_window, Key.Enter);
            Require(raised.Count == 0, "Enter on a DNS service opens nothing, not an unrelated service or a stale device.");
            AppDoors.RightPress(grid, web!);
            AppDoors.Key(_window, Key.Enter);
            Require(raised.Count == 1 && raised[0].Action == "Browser" && raised[0].ServicePort == Port(web!), "Enter opens the selected web service on its port.");

            var https = ScanWorkspace.ServiceBrowserUri("192.0.2.40", 8443)!;
            var ipv6 = ScanWorkspace.ServiceBrowserUri("2001:db8::40", 8080)!;
            Require(https.Scheme == "https" && https.Port == 8443 && ipv6.Scheme == "http" && ipv6.Port == 8080,
                "Web service URLs preserve HTTP/HTTPS, alternate ports and IPv6 addresses.");
            Require(ScanWorkspace.ServiceEndpoint("2001:db8::40", 3389) == "[2001:db8::40]:3389", "IPv6 service endpoints are unambiguous.");

            AppDoors.ClearSelection(grid);
            card = OpenCard();
            Require(VisibleTiles(card).Where(pair => pair.Key.StartsWith("Copy", StringComparison.Ordinal)).All(pair => !pair.Value.IsEnabled),
                "An empty selection cannot copy a stale service.");
            AppDoors.Close(card);

            AppDoors.RightPress(grid, web!);
            card = OpenCard();
            Save(RealAppHost.Capture(card), "ServiceMenu");
            AppDoors.Close(card);
        }
    }

    // The device card from the Menu key: nothing live with no device, the device's name and live tiles with one, the
    // Copy flyout's rows and shortcuts, a name and a type set by hand bringing their clear tiles, Ping raising Ping, and
    // a selection counted in the title.
    private static void Devices()
    {
        AppDoors.Tab(_window, "scan");
        var grid = (DataGrid)_workspace.FindName("ResultsGrid");
        var devices = grid.Items.OfType<NetworkDevice>().ToList();
        int namedAt = devices.FindIndex(d => !string.IsNullOrWhiteSpace(d.Hostname) && !string.IsNullOrWhiteSpace(d.MacAddress));
        Require(namedAt >= 0, "The demo scan has a device with a name and a MAC address.");
        var named = devices[namedAt];
        string[] keyed = ["Browser", "Ping", "Diagnose", "Watch", "Rdp", "Ssh", "SshAs", "Rename", "Trust", "WhyType"];
        string[] live = [.. keyed, "Copy"];
        var raised = new List<ScanDeviceActionEventArgs>();
        using (AppDoors.CatchDeviceActions(_workspace, raised))
        {
            AppDoors.Focus(grid);
            AppDoors.ClearSelection(grid);
            var card = OpenCard();
            var tiles = VisibleTiles(card);
            // The card opens on two full rows; the other device actions start in its drawer and come out the way a
            // person brings them out, so the rest of this check finds them on the card.
            string[] shown = ["Browser", "Ping", "Diagnose", "Rdp", "Ssh", "Copy"];
            Require(tiles.Count == shown.Length && shown.All(tiles.ContainsKey),
                "The device card opens on Browser, Ping, Diagnose, RDP, SSH and Copy: " + string.Join(", ", tiles.Keys) + ".");
            string L(string key) => _window.TryFindResource(key) as string ?? key;
            foreach (var (id, caption) in new[]
            {
                ("Watch", L("Str_View_KeepAlive")), ("SshAs", L("Str_Ctx_SshAs")), ("Rename", L("Str_Rename_Title")),
                ("Trust", L("Str_Trust_Device")), ("WhyType", L("Str_Rec_Menu")), ("SetType", L("Str_Ctx_SetType")),
            })
                AppDoors.TileFromDrawer(card, id, caption, L("Str_Card_EditDone"), L("Str_Card_Customize"));
            tiles = VisibleTiles(card);
            Require(keyed.All(id => tiles.TryGetValue(id, out var b) && !string.IsNullOrEmpty(AutomationProperties.GetAcceleratorKey(b))),
                "The device card has a tile with its shortcut for every device action: " + string.Join(", ", tiles.Keys) + ".");
            Require(!tiles.Keys.Any(id => id is "CopyIp" or "CopyMac" or "CopyHost") && tiles.ContainsKey("Copy"),
                "Copying lives on one Copy tile, not three: " + string.Join(", ", tiles.Keys) + ".");
            Require(live.All(id => !tiles[id].IsEnabled), "With no device selected, no device tile is live.");
            Require(!tiles.ContainsKey("ClearName") && !tiles.ContainsKey("ClearOverride"), "With no device selected, the clear tiles are not on the card.");
            AppDoors.Close(card);

            AppDoors.SelectRow(grid, namedAt);
            card = AppDoors.MenuKey(_window, grid);
            tiles = VisibleTiles(card);
            Require(HeaderText(card) == named.Hostname && live.All(id => tiles[id].IsEnabled),
                "The card is titled with the device's name and its tiles are live: '" + HeaderText(card) + "' for row " + namedAt + ", " + named.Hostname + " at " + named.IpAddress
                + ", selected " + (grid.SelectedItem as NetworkDevice)?.IpAddress + ", dead: "
                + string.Join(", ", live.Where(id => !tiles[id].IsEnabled)));
            Require(!tiles.ContainsKey("ClearName") && !tiles.ContainsKey("ClearOverride"), "A device with no hand-set name or type has no clear tiles.");
            Require(CopyGestures(tiles["Copy"]).SequenceEqual(new[] { "Ctrl+C", "Ctrl+Shift+C", "Ctrl+Alt+C" }),
                "The Copy tile offers the IP address, MAC address and hostname with their shortcuts.");
            var trust = AppDoors.CardTiles(card).First(t => t.Tile.Id == "Trust").Tile;
            // 98SE colors the font's dot, and every other theme has a dot of each color.
            bool approved = trust.Checked == true;
            Require(trust.Icon == (approved ? "dot-green" : "dot-yellow"), "The Approved tile's dot is yellow until approval and green after: " + trust.Icon + ".");
            string? light = (trust.GlyphColor as System.Windows.Media.SolidColorBrush)?.Color.ToString();
            Require(light == (Application.Current.TryFindResource("CutPaper") is true ? null : approved ? "#FF3FA95F" : "#FFFFD600"), "98SE's dot has that color too: " + light + ".");
            AppDoors.Close(card);
            foreach (var (scale, suffix) in new[] { (1.0, ""), (1.25, "-125"), (1.1, "-110") })
            {
                AppDoors.AppSize(_window, scale);
                card = AppDoors.MenuKey(_window, grid);
                Save(RealAppHost.Capture(card), "DeviceCard" + suffix);
                AppDoors.Click(VisibleTiles(card)["Copy"]);
                var copy = AppDoors.OpenMenus().LastOrDefault(menu => !ReferenceEquals(menu, card))
                    ?? throw new InvalidOperationException("The Copy tile opened no card.");
                Save(RealAppHost.Capture(copy), "DeviceCardCopy" + suffix);
                foreach (var open in AppDoors.OpenMenus().Reverse().ToList()) AppDoors.Close(open);
            }
            AppDoors.AppSize(_window, 1.0);

            int bareAt = devices.FindIndex(d => string.IsNullOrWhiteSpace(d.Hostname) && !string.IsNullOrWhiteSpace(d.MacAddress));
            if (bareAt >= 0)
            {
                AppDoors.SelectRow(grid, bareAt);
                card = AppDoors.MenuKey(_window, grid);
                Require(CopyGestures(VisibleTiles(card)["Copy"]).SequenceEqual(new[] { "Ctrl+C", "Ctrl+Shift+C" }),
                    "A device with no hostname offers its IP and MAC addresses to copy, and its hostname tile is dimmed.");
                AppDoors.Close(card);
            }

            // A name typed into F2's dialog, and a type picked from the Set Device Type flyout, each bring a clear tile.
            AppDoors.SelectRow(grid, namedAt);
            AppDoors.Focus(grid);
            AppDoors.Dialog<InputDialog>(() => AppDoors.Key(_window, Key.F2), dialog =>
            {
                var box = (TextBox)dialog.FindName("ValueBox");
                ((IValueProvider)UIElementAutomationPeer.CreatePeerForElement(box).GetPattern(PatternInterface.Value)).SetValue("release-ui-name");
                AppDoors.Click((Button)dialog.FindName("OkButton"));
            });
            card = AppDoors.MenuKey(_window, grid);
            AppDoors.Click(VisibleTiles(card)["SetType"]);
            var types = AppDoors.OpenMenus().LastOrDefault(menu => !ReferenceEquals(menu, card))
                ?? throw new InvalidOperationException("Set Device Type opened no card.");
            var typeTiles = AppDoors.CardTiles(types).ToList();
            Require(typeTiles.Count == 21 && typeTiles.Max(t => Grid.GetRow(t.Button)) == 6,
                "Set Device Type is 21 tiles, seven rows of three: " + typeTiles.Count + ".");
            Save(RealAppHost.Capture(types), "DeviceCardTypes");
            AppDoors.Click(typeTiles.First(t => t.Tile.Id == "TypePrinter").Button);
            foreach (var open in AppDoors.OpenMenus().Reverse().ToList()) AppDoors.Close(open);
            card = AppDoors.MenuKey(_window, grid);
            tiles = VisibleTiles(card);
            Require(tiles.TryGetValue("ClearName", out var clearName) && clearName.IsEnabled && tiles.TryGetValue("ClearOverride", out var clearType) && clearType.IsEnabled,
                "A hand-set name and type each bring their clear tile, live: " + string.Join(", ", tiles.Keys) + ".");
            AppDoors.Click(tiles["ClearName"]);
            if (card.IsOpen) AppDoors.Close(card);
            card = AppDoors.MenuKey(_window, grid);
            AppDoors.Click(VisibleTiles(card)["ClearOverride"]);
            if (card.IsOpen) AppDoors.Close(card);
            card = AppDoors.MenuKey(_window, grid);
            tiles = VisibleTiles(card);
            Require(!tiles.ContainsKey("ClearName") && !tiles.ContainsKey("ClearOverride"), "Clearing the name and type takes their tiles off the card.");

            raised.Clear();
            AppDoors.Click(tiles["Ping"]);
            Require(raised.Count == 1 && ReferenceEquals(raised[0].Device, named) && raised[0].Action == "Ping", "The Ping tile runs Ping on the selected device.");
            if (card.IsOpen) AppDoors.Close(card);

            AppDoors.AddToSelection(grid, namedAt == 0 ? 1 : 0);
            card = AppDoors.MenuKey(_window, grid);
            Require(HeaderText(card) == string.Format(Loc("Str_Card_Devices"), 2), "A multiple selection is counted in the card's title: '" + HeaderText(card) + "'.");
            AppDoors.Close(card);
        }
        Console.WriteLine("  device card header, shortcuts, enabled state, clear tiles and actions.");
    }

    private static void Topology()
    {
        AppDoors.Tab(_window, "topology");
        Save(RealAppHost.Capture(_window), "Topology");
        var canvas = (Canvas)_workspace.FindName("TopologyCanvas");
        Require(canvas.Width > 0 && canvas.Height > 0 && canvas.Children.Count > 0, "Topology has arranged device content.");
        string svg = (string)typeof(ScanWorkspace).GetMethod("BuildTopologySvg", Any)!.Invoke(_workspace, null)!;
        Require(svg.Contains("<svg") && svg.Contains("</svg>"), "Topology export contains the full SVG drawing.");
        File.WriteAllText(Path.Combine(_output, "topology.html"), svg);
        var format = typeof(ScanWorkspace).GetNestedType("SnapshotFormat", BindingFlags.NonPublic)!;
        foreach (string kind in new[] { "PngTransparent", "Jpeg" })
        {
            string path = Path.Combine(_output, "Topology-export." + (kind == "Jpeg" ? "jpg" : "png"));
            typeof(ScanWorkspace).GetMethod("WriteTopologyRaster", Any)!.Invoke(_workspace, new object[] { path, Enum.Parse(format, kind) });
            using var stream = File.OpenRead(path);
            var image = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            // The export draws the whole laid-out map. A map that fits the pane has its canvas trimmed a pixel short
            // of the pane, so the picture can be a little larger than the canvas, never smaller, and holds every card.
            double right = canvas.Children.OfType<TopologyNode>().Max(n => Canvas.GetLeft(n) + n.Width);
            double bottom = canvas.Children.OfType<TopologyNode>().Max(n => Canvas.GetTop(n) + n.Height);
            Require(image.PixelWidth >= Math.Floor(canvas.Width) && image.PixelHeight >= Math.Floor(canvas.Height)
                    && image.PixelWidth >= right && image.PixelHeight >= bottom,
                kind + ": the export covers the entire topology canvas: " + image.PixelWidth + "x" + image.PixelHeight
                + " for a " + canvas.Width + "x" + canvas.Height + " canvas with cards to " + right + "," + bottom + ".");
        }
        var node = canvas.Children.OfType<TopologyNode>().First(n => n.Tag is NetworkDevice);
        AppDoors.Focus(node);
        Require(AppDoors.Key(_window, Key.Space) && node.Selected, "Space selects the focused topology card.");
        // On cut paper the fill shows the choice, and the strip keeps the type's color.
        Require(Application.Current.TryFindResource("CutPaper") is true
                ? ReferenceEquals(node.Fill, Application.Current.FindResource("SelectionBg"))
                : ReferenceEquals(node.StripBrush, Application.Current.FindResource("PrimaryBrush")),
            "A selected topology card has the selection's fill, or the accent for its bottom strip in 98SE.");
        Save(RealAppHost.Capture(_window), "TopologySelected");
        AppDoors.Tab(_window, "scan");
    }

    // Shows the services or devices card for the selection, as the Menu key does where focus already is.
    private static ContextMenu OpenCard()
    {
        Require(AppDoors.Key(_window, Key.Apps), "The Menu key opened the card.");
        return AppDoors.OpenMenus().LastOrDefault() ?? throw new InvalidOperationException("The Menu key opened no card.");
    }

    private static Dictionary<string, Button> VisibleTiles(ContextMenu card) =>
        AppDoors.CardTiles(card).Where(t => t.Button.IsVisible && t.Tile.Id is { Length: > 0 })
            .GroupBy(t => t.Tile.Id!).ToDictionary(g => g.Key, g => g.First().Button);

    // The Copy flyout's live tiles, by shortcut; the service addresses are its list above them.
    private static string[] CopyGestures(Button copy) =>
        CardMenuTestHelpers.FlyoutTiles(copy).Where(tile => tile.Enabled).Select(tile => tile.Keys ?? "").ToArray();

    /// <summary>The title on a tile card's header (ScanCards.Header: the first TextBlock in the header slot after its icon).</summary>
    private static string HeaderText(ContextMenu menu)
    {
        if (menu.Items.Count == 0 || menu.Items[0] is not MenuItem head || head.Header is not DependencyObject root) return "";
        var pending = new Stack<object>(); pending.Push(root);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is TextBlock text && text.FontFamily?.Source != "Segoe MDL2 Assets") return text.Text;
            if (current is DependencyObject d and not TextBlock)
                foreach (var child in LogicalTreeHelper.GetChildren(d).Cast<object>().Reverse()) pending.Push(child);
        }
        return "";
    }

    // Read only: the text a copy tile would put on the clipboard, so the run never touches it.
    private static string CopyText(string action) =>
        (string)typeof(ScanWorkspace).GetMethod("ServiceCopyText", Any)!.Invoke(_workspace, new object[] { action })!;

    private static object? Value(object row, string property) => row.GetType().GetProperty(property, Any)!.GetValue(row);
    private static int Port(object row) => (int)Value(row, "Port")!;
    private static string Ip(object row) => (string)Value(row, "IpAddress")!;

    private static void CaptureSettings(string name, Button chevron)
    {
        Save(RealAppHost.Capture(_window), name);
        var bounds = chevron.TransformToAncestor(_window).TransformBounds(new Rect(chevron.RenderSize));
        Require(bounds.Width > 0 && bounds.Left >= 0 && bounds.Right <= _window.ActualWidth,
            name + ": the complete scan settings button remains inside the window.");
        var card = ScanOptionsUiChecks.OpenScanCard(chevron);
        Save(RealAppHost.Capture(card), name + "-scan-card");
        AppDoors.Close(card);
        var menu = ScanOptionsUiChecks.OpenRealSettings(chevron);
        Save(RealAppHost.Capture(menu), name + "-menu");
        AppDoors.Close(menu);
    }

    private static string Loc(string key) => Application.Current.TryFindResource(key) as string ?? key;

    private static void Save(BitmapSource image, string name) => RealAppHost.Save(image, _output, name);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
