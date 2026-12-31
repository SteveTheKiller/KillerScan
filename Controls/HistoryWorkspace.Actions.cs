using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using KillerScan.Services;

namespace KillerScan.Controls
{
    public partial class HistoryWorkspace
    {
        internal event Action? CurrentScanRequested;
        internal event Action? SidebarRequested;
        internal event Action? ScanRequested;
        private DataGrid VisibleGrid => _showAll ? HistoryAllGrid : HistoryChangesGrid;

        private void ConfigureActions()
        {
            foreach (var grid in new[] { HistoryChangesGrid, HistoryAllGrid })
            {
                var card = ScanCards.Menu();
                grid.ContextMenu = card;
                grid.ContextMenuOpening += (_, e) => { PrepareHistoryCard(card, grid); };
                grid.PreviewMouseRightButtonDown += (_, e) => SelectContextRow(grid, e.OriginalSource as DependencyObject);
            }
            // A speed test's figures are no devices, so its table opens the pane's card.
            var figures = ScanCards.Menu();
            HistorySpeedGrid.ContextMenu = figures;
            HistorySpeedGrid.ContextMenuOpening += (_, _) => PrepareHistoryCard(figures, null);
            var pane = ScanCards.Menu();
            ContextMenu = pane;
            ContextMenuOpening += (_, e) => { if (ReferenceEquals(e.Source, this) || e.Source is not DataGrid) PrepareHistoryCard(pane, null); };
        }

        private static void SelectContextRow(DataGrid grid, DependencyObject? source)
        {
            var row = source == null ? null : ItemsControl.ContainerFromElement(grid, source) as DataGridRow;
            if (row == null) { grid.UnselectAll(); return; }
            grid.SelectedItem = row.Item;
            grid.CurrentItem = row.Item;
            grid.Focus();
        }

        /// <summary>
        /// On a table, the saved-device card: the device's name and address over its copy tiles, then the
        /// view and export tiles. Nothing live is on it (no ping, rescan or connect): the row is a record of
        /// a past scan. The pane background has no device to copy from, so its card leaves the copy tiles off.
        /// Built as it opens, from the selection.
        /// </summary>
        internal void PrepareHistoryCard(ContextMenu menu, DataGrid? grid)
        {
            var card = ScanCards.Prepare(menu);
            var device = grid == null ? null : SelectedHistoryDevice;
            string title = device == null ? Loc("Str_History_Title")
                : string.IsNullOrWhiteSpace(device.Hostname) ? device.IpAddress : device.Hostname;
            string meta = device == null ? "" : string.Join("  ·  ", new[] { device.IpAddress, device.MacAddress, device.Vendor }
                .Where(part => !string.IsNullOrWhiteSpace(part) && part != title));
            // The icon is what was right-clicked: the saved device's type, as on the live device card, or the History view itself.
            card.Items.Add(ScanCards.Header(card, title, meta,
                icon: device == null ? KillerFamily.Controls.CardBuilder.HeaderGlyph("", "PrimaryBrush") : ScanWorkspace.DeviceHeaderIcon(device.DeviceType)));
            // Each tile's Id is the action it runs, the same name HandleShortcut dispatches.
            KillerFamily.Controls.CardTile Tile(string action, string glyph, string key, string keys, string _, bool enabled) =>
                new(glyph, Loc(key), keys, () => ExecuteAction(action), false, enabled) { Id = action, Icon = action == "export-html" ? "code" : null };
            var groups = new List<List<KillerFamily.Controls.CardTile>>();
            if (grid != null)
                groups.Add(
                [
                    Tile("ip", "\uE8C8", "Str_Ctx_CopyIp", "Ctrl+C", "ip", CopyValue("ip").Length > 0),
                    Tile("mac", "\uE8C8", "Str_Ctx_CopyMac", "Ctrl+Shift+C", "mac", CopyValue("mac").Length > 0),
                    Tile("host", "\uE8C8", "Str_Ctx_CopyHost", "Ctrl+Alt+C", "host", CopyValue("host").Length > 0),
                    Tile("details", "\uE8C8", "Str_History_CopyDetails", "Ctrl+Shift+Y", "details", CopyValue("details").Length > 0),
                ]);
            groups.Add(
            [
                Tile("export", "\uE9F9", "Str_Export_Csv", "Ctrl+E", "export", _entry != null && VisibleGrid.Items.Count > 0),
                Tile("export-html", "\uE943", "Str_Export_Html", "Ctrl+Shift+E", "export-html", _entry != null && VisibleGrid.Items.Count > 0),
                Tile("changes", "\uE8AB", "Str_History_ViewChanges", "Ctrl+Shift+H", "changes", _entry is { Speed: null } && _showAll),
                Tile("all", "\uEBC6", "Str_History_ViewAll", "Ctrl+Shift+H", "all", _entry is { Speed: null } && !_showAll),
            ]);
            groups.Add(
            [
                Tile("sidebar", "\uE81C", "Str_History_Title", "Ctrl+H", "sidebar", true),
                Tile("current", "\uEBC6", "Str_View_Devices", "F6", "current", true),
            ]);
            // A row's card is customizable: Copy details, HTML export, History and Devices start in the drawer, so it
            // opens on two full rows. The pane background's smaller card, without the copy tiles, keeps its own
            // layout so the two never mix.
            card.Items.Add(grid != null
                ? ScanCards.Editable(card, "HistoryRow", ["ip"], ["details", "export-html", "sidebar", "current"], groups.ToArray())
                : ScanCards.Editable(card, "HistoryPane", [], [], groups.ToArray()));
        }

        private HistoricalDevice? SelectedHistoryDevice => VisibleGrid.SelectedItem switch
        {
            HistoryChangeRow row => row.Device,
            HistoryDeviceRow row => row.Device,
            _ => null
        };

        private string CopyValue(string action)
        {
            var device = SelectedHistoryDevice;
            if (device == null) return string.Empty;
            return action switch
            {
                "ip" => ReportExport.ClipboardText(device.IpAddress),
                "mac" => ReportExport.ClipboardText(device.MacAddress),
                "host" => ReportExport.ClipboardText(device.Hostname),
                "details" => ReportExport.ClipboardDetails(device.IpAddress, device.Hostname, device.MacAddress,
                    device.Vendor, DeviceTypeConverter.Display(device.DeviceType), string.Join(", ", device.OpenPorts)),
                _ => string.Empty
            };
        }

        private async void ExecuteAction(string action)
        {
            if (action == "changes" || action == "all") { SetView(action == "all"); VisibleGrid.Focus(); return; }
            if (action == "current") { CurrentScanRequested?.Invoke(); return; }
            if (action == "sidebar") { SidebarRequested?.Invoke(); return; }
            if (action == "export") { ExportCsv(); return; }
            if (action == "export-html") { ExportHtml(); return; }
            if (action == "scan") { ScanRequested?.Invoke(); return; }
            string value = CopyValue(action);
            if (value.Length == 0) return;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { Clipboard.SetText(value); return; }
                catch (COMException)
                {
                    if (attempt == 4) { HistorySummary.Text = Loc("Str_Clipboard_Failed"); return; }
                    await Task.Delay(50);
                }
            }
        }

        private string BuildCsv()
        {
            static string Cell(string value) => ReportExport.CsvField(value);
            var lines = new List<string> { string.Join(",", new[] { "Str_History_Change", "Str_Col_Ip", "Str_Col_DeviceName",
                "Str_Col_Mac", "Str_Col_Vendor", "Str_Col_Type", "Str_Col_Ports" }.Select(key => Cell(Loc(key)))) };
            foreach (object row in VisibleGrid.Items)
            {
                var device = row is HistoryChangeRow change ? change.Device : ((HistoryDeviceRow)row).Device;
                lines.Add(string.Join(",", new[] { row is HistoryChangeRow changed ? changed.Change : "",
                    device.IpAddress, device.Hostname, device.MacAddress, device.Vendor,
                    DeviceTypeConverter.Display(device.DeviceType), string.Join(", ", device.OpenPorts) }.Select(Cell)));
            }
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        internal ContextMenu ShowExportMenu(FrameworkElement target)
        {
            var card = CreateExportMenu(target);
            card.IsOpen = true;
            return card;
        }

        private ContextMenu CreateExportMenu(FrameworkElement target)
        {
            var card = ScanCards.Menu();
            card.PlacementTarget = target;
            card.Placement = PlacementMode.Right;
            card.Items.Add(ScanCards.Header(card, Loc("Str_Card_Export"), ""));
            card.Items.Add(ScanCards.Grid(card, new[]
            {
                new KillerFamily.Controls.CardTile("\uE9F9", Loc("Str_Export_Csv"), "Ctrl+E", ExportCsv, false,
                    _entry != null && VisibleGrid.Items.Count > 0) { Id = "Csv" },
                new KillerFamily.Controls.CardTile("\uE943", Loc("Str_Export_Html"), "Ctrl+Shift+E", ExportHtml, false,
                    _entry != null && VisibleGrid.Items.Count > 0) { Id = "Html", Icon = "code" },
            }));
            return card;
        }

        /// <summary>The rows in view as scan devices, for the same HTML report a live scan writes.</summary>
        internal List<NetworkDevice> VisibleDevices()
        {
            var devices = new List<NetworkDevice>();
            foreach (object row in VisibleGrid.Items)
            {
                var saved = row is HistoryChangeRow change ? change.Device : ((HistoryDeviceRow)row).Device;
                devices.Add(new NetworkDevice
                {
                    IpAddress = saved.IpAddress, Hostname = saved.Hostname, MacAddress = saved.MacAddress,
                    Vendor = saved.Vendor, DeviceType = saved.DeviceType, OpenPorts = [.. saved.OpenPorts]
                });
            }
            return devices;
        }

        internal void ExportHtml()
        {
            if (_entry == null || VisibleGrid.Items.Count == 0) return;
            var dialog = new FileDialog(FileDialogMode.Save) { Filter = Loc("Str_Filter_Html") + "|*.html",
                DefaultExt = ".html", AddExtension = true, FileName = "KillerScan_History_" + _entry.ScannedAt.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".html" };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
            try
            {
                string html = ReportExport.BuildSnapshotHtml(VisibleDevices(), _entry.Target,
                    ThemeManager.Current.ToString().ToLowerInvariant(), _entry.ScannedAt, _entry.Completion,
                    location: _entry.LocationName, adapter: _entry.Adapter);
                ExportFile.WriteText(dialog.FileName, html, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            { HistorySummary.Text = string.Format(Loc("Str_Err_Export"), ex.Message); }
        }

        internal void ExportCsv()
        {
            if (_entry == null || VisibleGrid.Items.Count == 0) return;
            var dialog = new FileDialog(FileDialogMode.Save) { Filter = Loc("Str_Filter_Csv") + "|*.csv",
                DefaultExt = ".csv", AddExtension = true, FileName = "KillerScan_History_" + _entry.ScannedAt.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv" };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
            try { ExportFile.WriteText(dialog.FileName, BuildCsv(), new UTF8Encoding(true)); }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            { HistorySummary.Text = string.Format(Loc("Str_Err_Export"), ex.Message); }
        }

        public bool HandleShortcut(Key key, ModifierKeys modifiers, bool textInput = false)
        {
            if (textInput) return false;
            string? action = (key, modifiers) switch
            {
                (Key.C, ModifierKeys.Control) => "ip",
                (Key.C, ModifierKeys.Control | ModifierKeys.Shift) => "mac",
                (Key.C, ModifierKeys.Control | ModifierKeys.Alt) => "host",
                (Key.Y, ModifierKeys.Control | ModifierKeys.Shift) => "details",
                (Key.E, ModifierKeys.Control) => "export",
                (Key.E, ModifierKeys.Control | ModifierKeys.Shift) => "export-html",
                // Scan is on the title bar in History too, so its key works here as well.
                (Key.F5, ModifierKeys.None) => "scan",
                (Key.H, ModifierKeys.Control | ModifierKeys.Shift) => _showAll ? "changes" : "all",
                (Key.F6, ModifierKeys.None) => "current",
                (Key.H, ModifierKeys.Control) => "sidebar",
                _ => null
            };
            if (action != null) { ExecuteAction(action); return true; }
            if (key == Key.Apps && modifiers == ModifierKeys.None || key == Key.F10 && modifiers == ModifierKeys.Shift)
            {
                bool speed = _entry?.Speed != null;
                var grid = speed ? HistorySpeedGrid : VisibleGrid;
                if (grid.ContextMenu is not ContextMenu card) return false;
                PrepareHistoryCard(card, speed ? null : grid);
                var target = (grid.SelectedItem == null ? null : grid.ItemContainerGenerator.ContainerFromItem(grid.SelectedItem)) as UIElement ?? grid;
                card.PlacementTarget = target;
                card.Placement = PlacementMode.Bottom;
                card.IsOpen = true;
                return true;
            }
            // Archived addresses never dispatch live device or export commands to the hidden scan.
            return key is Key.F3 or Key.F5 or Key.Enter ||
                (modifiers & ModifierKeys.Control) != 0 && key is Key.R or Key.P or Key.D or Key.S or Key.E or Key.X or Key.G or Key.J or Key.H;
        }
    }
}
