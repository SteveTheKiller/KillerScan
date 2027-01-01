using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerFamily.Controls;
using KillerScan.Models;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>
    /// The device card: the KillerUI tile card (Controls/ScanCards.cs) on the device grid and topology. A header
    /// names what was right-clicked, or counts a selection; every action is a tile with its shortcut, and the
    /// lists (Access, Copy, Set Device Type, the separate window) are flyout tiles. The card is built as it opens,
    /// from the selection, so it is never stale. Every tile runs the handler its old menu row used.
    /// </summary>
    public partial class ScanWorkspace
    {
        // Set by AddWorkspaceDeviceMenus: a workspace tab offers to open a device in a separate window.
        private bool _externalDeviceActions;

        /// <summary>The device types Set Device Type offers: storage key, caption key and glyph.</summary>
        private static readonly (string Type, string Key, string Glyph)[] DeviceTypes =
        [
            ("Router", "Str_Dev_Router", ""), ("Switch/AP", "Str_Dev_SwitchAP", ""),
            ("Network", "Str_Dev_Network", ""), ("Windows", "Str_Dev_Windows", "\uE977"),
            ("Windows Server", "Str_Dev_WindowsServer", ""), ("Linux/SSH", "Str_Dev_LinuxSSH", ""),
            ("Server", "Str_Dev_Server", ""), ("Printer", "Str_Dev_Printer", ""),
            ("Smart TV", "Str_Dev_SmartTV", "\uEC15"), ("Apple TV", "Str_Dev_AppleTV", ""),
            ("Media Streamer", "Str_Dev_MediaStreamer", ""), ("Apple Device", "Str_Dev_AppleDevice", "\uE770"),
            ("Mobile", "Str_Dev_Mobile", ""), ("IoT", "Str_Dev_IoT", ""),
            ("NAS", "Str_Dev_NAS", ""), ("Camera", "Str_Dev_Camera", ""),
            ("Hypervisor", "Str_Dev_Hypervisor", ""), ("Home Assistant", "Str_Dev_HomeAssistant", ""),
            ("DNS Server", "Str_Dev_DNSServer", "\uE736"), ("Web Device", "Str_Dev_WebDevice", ""),
            ("Other", "Str_Dev_Other", ""),
        ];

        /// <summary>The Killer icon of a type whose glyph stands for something else there, or has none.</summary>
        private static string? TypeIcon(string type) => type switch { "Server" => "server", "Smart TV" => "tv", "Media Streamer" => "cast", _ => null };

        private void ResultsGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            // The header row has its own card, about the columns, not the devices under them.
            if (HeaderAt(e.OriginalSource as DependencyObject) is { } header)
            {
                e.Handled = true;
                OpenColumnCard(header.Column);
                return;
            }
            PrepareDeviceContextMenu();
        }

        /// <summary>Rebuilds the device card from the current selection.</summary>
        internal void PrepareDeviceContextMenu()
        {
            if (DeviceCard == null) return;
            var card = ScanCards.Prepare(DeviceCard);
            int count = ResultsGrid.SelectedItems.Count;
            var device = GetSelectedDevice();
            bool one = device != null;
            string title = DeviceCardTitle(device, count, out string meta, out string vendor);
            card.Items.Add(ScanCards.Header(card, title, meta, icon: device == null ? null : DeviceHeaderIcon(device), detail: vendor));
            // Clear tiles only light when there is something to clear: a name set here, or a type picked by hand.
            bool named = device != null && _location.Devices.GetName(device) != null;
            bool overridden = device != null && !string.IsNullOrEmpty(device.MacAddress) && _location.Overrides.Get(device.MacAddress) != null;
            bool trusted = device != null && _location.Devices.IsTrusted(device);

            CardTile Tile(string id, string glyph, string caption, string? keys, Action run, bool enabled, string? shown = null) =>
                new(glyph, caption, keys, run, false, enabled) { Id = id, Shown = shown };
            void Run(RoutedEventHandler handler) => handler(this, new RoutedEventArgs());

            var connect = new List<CardTile>
            {
                Tile("Browser", "\uE774", Loc("Str_Ctx_OpenBrowser"), "Enter", () => Run(OpenBrowser_Click), one, Loc("Str_Card_Browser")),
                Tile("Ping", "", Loc("Str_Ctx_Ping"), "Ctrl+P", () => Run(PingDevice_Click), one),
                Tile("Diagnose", "", Loc("Str_Sc_Diagnostics"), "F3", () => Run(Diagnose_Click), one, Loc("Str_Card_Diagnose")),
                Tile("Watch", "\uE95E", Loc("Str_View_KeepAlive"), "F11", () => Run(Watch_Click), one),
                Tile("Rdp", "", Loc("Str_Ctx_Rdp"), "Ctrl+D", () => Run(RdpDevice_Click), one),
                Tile("Ssh", "", Loc("Str_Ctx_Ssh"), "Ctrl+S", () => Run(SshDevice_Click), one),
            };
            var reach = new List<CardTile>
            {
                Tile("SshAs", "", Loc("Str_Ctx_SshAs"), "Ctrl+Shift+S", () => Run(SshAsDevice_Click), one),
                ScanCards.LazyFlyout("", Loc("Str_Access_Menu"), Loc("Str_Access_None"),
                    host => { host.Items.Clear(); foreach (var row in AccessRows()) host.Items.Add(row); }, one, "Access"),
                // One Copy tile holds everything the device has to copy, so nothing nests a third level deep: the
                // service addresses as a list, over one row of tiles for the address, MAC and hostname.
                ScanCards.Flyout("", Loc("Str_Ctx_Copy"), null, CopyRows(), one) with { Id = "Copy", FlyoutTiles = [CopyTiles()] },
            };
            if (_externalDeviceActions)
                reach.Add(ScanCards.Flyout("", Loc("Str_Workspace_OpenExternal"), null, [], one)
                    with { Id = "External", Mirror = true, Enabled = one, Flyout = null, FlyoutTiles = [ExternalTiles()] });
            var name = new List<CardTile>
            {
                Tile("Rescan", "", Loc(count > 1 ? "Str_Ctx_RescanMany" : "Str_Ctx_RescanOne"), "Ctrl+R",
                    () => Run(RescanSelected_Click), count > 0 && _rescanCts == null && _active.Cts == null),
                Tile("Rename", "\uE8AC", Loc("Str_Rename_Title"), "F2", () => Run(RenameDevice_Click), one, Loc("Str_Card_Rename")),
                Tile("ClearName", "", Loc("Str_Rename_Clear"), "Ctrl+Alt+N", () => Run(ClearDeviceName_Click), named) with { Glyph = "\uE75C" },
            };
            var type = new List<CardTile>
            {
                Tile("Trust", "", Loc("Str_Trust_Device"), "Ctrl+Shift+B", () => Run(TrustDevice_Click), one)
                    // A status light: a filled dot, yellow until the device is approved and green once it is.
                    with { Glyph = "", Icon = trusted ? "dot-green" : "dot-yellow", Checked = trusted,
                        GlyphColor = MenuGlyph.Outlined ? null : trusted ? ApprovedLight : UnapprovedLight },
                ScanCards.Flyout("", Loc("Str_Ctx_SetType"), null, [], one)
                    with { Id = "SetType", Mirror = true, Enabled = one, Flyout = null, FlyoutTiles = [TypeTiles(device)] },
                Tile("ClearOverride", "", Loc("Str_Ctx_ClearOverride"), "Ctrl+Alt+T", () => Run(ClearOverride_Click), overridden) with { Glyph = "\uE75C", Mirror = true },
            };
            var why = new List<CardTile> { Tile("WhyType", "", Loc("Str_Rec_Menu"), "Ctrl+I", () => Run(WhyType_Click), one) };
            // A clear tile with nothing to clear is left off the card, not shown faded.
            if (!named) name.RemoveAll(tile => tile.Id == "ClearName");
            if (!overridden) type.RemoveAll(tile => tile.Id == "ClearOverride");
            // Customizable: Browser, Ping, Diagnose, RDP, SSH and Copy show, two full rows; the other actions start in
            // the drawer and keep their shortcuts. The two clear tiles stay off the drawer: they only appear when
            // there is a name or type to clear, and that is when they belong on the card.
            card.Items.Add(ScanCards.Editable(card, "Device", ["Browser", "Ping"],
                ["Watch", "SshAs", "Access", "External", "Rescan", "Rename", "Trust", "SetType", "WhyType"],
                connect, reach, name, type, why));
        }

        /// <summary>The card's title: the device's shown name over its address and MAC, with the vendor on a
        /// line of its own because vendor names run long, or "N devices" when several are selected (Rescan
        /// and Keep Alive take them all).</summary>
        private string DeviceCardTitle(NetworkDevice? device, int count, out string meta, out string vendor)
        {
            meta = vendor = "";
            if (count > 1) return string.Format(Loc("Str_Card_Devices"), count);
            if (device == null) return Loc("Str_View_Devices");
            string title = string.IsNullOrWhiteSpace(device.Hostname) ? device.IpAddress : device.Hostname;
            meta = string.Join("  ·  ", new[] { device.IpAddress, device.MacAddress }
                .Where(part => !string.IsNullOrWhiteSpace(part) && part != title));
            vendor = string.IsNullOrWhiteSpace(device.Vendor) || device.Vendor == title ? "" : device.Vendor;
            return title;
        }

        /// <summary>The header icon: the detected type's Set Device Type glyph in the type's colour, as on the
        /// topology map, or Other's for a type that list does not name.</summary>
        private static FrameworkElement DeviceHeaderIcon(NetworkDevice device) => DeviceHeaderIcon(device.DeviceType);

        internal static FrameworkElement DeviceHeaderIcon(string type)
        {
            var known = DeviceTypes.FirstOrDefault(t => string.Equals(t.Type, type, StringComparison.OrdinalIgnoreCase));
            if (known.Glyph == null) known = DeviceTypes.First(t => t.Type == "Other");
            string brush = DeviceBrush(type);
            if (brush == "MutedTextBrush") brush = "DimTextBrush";
            var icon = CardBuilder.HeaderGlyph(known.Glyph, brush, TypeIcon(known.Type));
            icon.SetResourceReference(KillerFamily.Controls.CutIcon.BodyProperty, brush);
            return icon;
        }

        // The Approved tile's light: the device row gutter's green, and a true yellow for not approved yet.
        private static readonly Brush ApprovedLight = FrozenBrush(0x3F, 0xA9, 0x5F);
        private static readonly Brush UnapprovedLight = FrozenBrush(0xFF, 0xD6, 0x00);

        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        /// <summary>Set Device Type's tiles: every type, three across, the device's current type checked.</summary>
        private List<CardTile> TypeTiles(NetworkDevice? device) => DeviceTypes.Select(t =>
            new CardTile(t.Glyph, Loc(t.Key), null, () => SetType_Click(new MenuItem { Tag = t.Type }, new RoutedEventArgs()))
            {
                Id = "Type" + t.Type, Icon = TypeIcon(t.Type),
                Checked = device != null && string.Equals(device.DeviceType, t.Type, StringComparison.OrdinalIgnoreCase),
            }).ToList();

        /// <summary>The Copy flyout's row of tiles: the IP address, MAC address and hostname. A value the device
        /// doesn't have keeps its tile, dimmed, so the row never shifts.</summary>
        private List<CardTile> CopyTiles()
        {
            var d = GetSelectedDevice();
            void Run(RoutedEventHandler handler) => handler(this, new RoutedEventArgs());
            return
            [
                new("", Loc("Str_Ctx_CopyIp"), "Ctrl+C", () => Run(CopyIp_Click), false, d != null) { Id = "CopyIp" },
                new("", Loc("Str_Ctx_CopyMac"), "Ctrl+Shift+C", () => Run(CopyMac_Click), false,
                    !string.IsNullOrWhiteSpace(d?.MacAddress)) { Id = "CopyMac" },
                new("", Loc("Str_Ctx_CopyHost"), "Ctrl+Alt+C", () => Run(CopyHostname_Click), false,
                    !string.IsNullOrWhiteSpace(d?.Hostname)) { Id = "CopyHost" },
            ];
        }

        /// <summary>The separate window's tiles, with the icons their commands have on the device card.</summary>
        private List<CardTile> ExternalTiles() => new[]
        {
            ("PingExternal", "Str_Ctx_Ping", "\uE704"), ("SshExternal", "Str_Ctx_Ssh", "\uE756"), ("SshAsExternal", "Str_Ctx_SshAs", "\uE77B"),
        }.Select(action => new CardTile(action.Item3, Loc(action.Item2), null, () => RaiseDeviceAction(action.Item1)) { Id = action.Item1 }).ToList();

        /// <summary>
        /// The Copy flyout's list, above its tiles: each service address the scan found, ready to copy.
        /// </summary>
        private List<object> CopyRows()
        {
            var rows = new List<object>();
            var d = GetSelectedDevice();
            if (d == null) return rows;
            foreach (var endpoint in DeviceAccess.ForDevice(d))
            {
                string? address = DeviceAccess.Address(d.IpAddress, endpoint);
                if (address == null) continue;
                var row = new MenuItem { Header = address, Icon = MenuGlyph.Create(AccessGlyph(endpoint)) };
                row.Click += (_, _) => CopyDeviceText(address);
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>
        /// The Access rows for the selected device, from what the scan recorded. Building them sends nothing;
        /// clicking an endpoint opens it with the existing browser, SSH or Remote Desktop action, or copies the
        /// address when no app handles the protocol. Copying an address lives on the Copy tile.
        /// </summary>
        internal List<MenuItem> AccessRows()
        {
            var rows = new List<MenuItem>();
            var d = GetSelectedDevice();
            var endpoints = d == null ? [] : DeviceAccess.ForDevice(d);
            if (d == null || endpoints.Count == 0)
            {
                rows.Add(new MenuItem { Header = Loc("Str_Access_None"), IsEnabled = false, Icon = MenuGlyph.Create(0xE946) });
                return rows;
            }
            foreach (var endpoint in endpoints)
            {
                string? action = AccessAction(endpoint);
                var item = new MenuItem { Header = AccessWording.Item(endpoint), ToolTip = AccessWording.Tooltip(endpoint, action != null), Icon = MenuGlyph.Create(AccessGlyph(endpoint)) };
                item.Click += (_, _) => OpenAccess(d, endpoint);
                rows.Add(item);
            }
            return rows;
        }
    }
}
