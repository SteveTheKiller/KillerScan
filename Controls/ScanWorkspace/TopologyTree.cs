using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Shapes;
using KillerScan.Engine;

namespace KillerScan.Controls
{
    /// <summary>
    /// The map as the network is wired, once a full scan has read the switches' port tables (Engine SwitchMap): the
    /// router on top, the switch it is plugged into under it, further switches under that one, and every device under
    /// the switch it is plugged into. A switch's devices sit in a block of rows under it, beside the switches that
    /// hang off it, so a big switch never stretches into one long row. Devices nothing could place hang straight
    /// off the router at the end, where they were before. Hierarchy draws this tree; Radial keeps its
    /// shape and links each device to its switch's spot, and Ring and Grid link everything from the router.
    /// </summary>
    public partial class ScanWorkspace
    {
        /// <summary>The app setting that holds the SNMP community switch discovery reads with (App Settings).</summary>
        internal const string SnmpCommunitySetting = "SnmpCommunity";

        // Every link that starts at a card, so a card dragged with devices under it carries their link ends too.
        private readonly Dictionary<string, List<Line>> _topologyChildLinks = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>True when at least one shown device knows which switch it is plugged into.</summary>
        private static bool HasSwitchData(IReadOnlyCollection<NetworkDevice> visible, string gatewayIp)
        {
            var ips = new HashSet<string>(visible.Select(d => d.IpAddress), StringComparer.OrdinalIgnoreCase) { gatewayIp };
            return visible.Any(d => d.SwitchIp.Length > 0 && ips.Contains(d.SwitchIp));
        }

        private IEnumerable<NetworkDevice> InTopologyOrder(IEnumerable<NetworkDevice> devices) => _topologyOrder switch
        {
            TopologyOrder.Ip => devices.OrderBy(d => d.IpSortKey),
            TopologyOrder.Type => devices.OrderBy(d => d.DeviceType, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.IpSortKey),
            TopologyOrder.Vendor => devices.OrderBy(d => d.Vendor, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.IpSortKey),
            _ => devices.OrderBy(d => TopologyGroup(d.DeviceType)).ThenBy(d => d.DeviceType, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.IpSortKey),
        };

        /// <summary>One slot under a card: a switch with everything under it, or a block of devices in rows.</summary>
        private sealed class TreeItem
        {
            public NetworkDevice? Switch;
            public List<TreeItem> Items = [];
            public List<NetworkDevice> Block = [];
            public int Columns;
            public double Width;
        }

        /// <summary>
        /// Lays out and draws the wired tree. Returns false, drawing nothing, when no shown device has a switch, so
        /// the caller draws the usual map.
        /// </summary>
        private bool BuildSwitchTree(List<NetworkDevice> visible, string localIp, string gatewayIp, string dnsIp,
            double viewportWidth, double viewportHeight)
        {
            if (!HasSwitchData(visible, gatewayIp)) return false;
            double scale = TopologyScale;
            bool horizontal = TopologyHorizontal;
            double nodeCross = horizontal ? TopologyNodeHeight : TopologyNodeWidth;
            double nodeDepth = horizontal ? TopologyNodeWidth : TopologyNodeHeight;
            double pitch = nodeCross + 22 * scale, step = nodeDepth + 16 * scale, level = nodeDepth + 56 * scale;
            double gap = 34 * scale;

            var gatewayDevice = visible.FirstOrDefault(d => SameIp(d.IpAddress, gatewayIp));
            var shown = visible.Where(d => !SameIp(d.IpAddress, gatewayIp)).ToList();
            var byIp = shown.ToDictionary(d => d.IpAddress, StringComparer.OrdinalIgnoreCase);
            var children = new Dictionary<string, List<NetworkDevice>>(StringComparer.OrdinalIgnoreCase);
            var unplaced = new List<NetworkDevice>();
            foreach (var device in shown)
            {
                string parent = device.SwitchIp;
                bool known = parent.Length > 0 && !SameIp(parent, device.IpAddress)
                    && (byIp.ContainsKey(parent) || SameIp(parent, gatewayIp));
                if (!known) { unplaced.Add(device); continue; }
                if (SameIp(parent, gatewayIp)) parent = gatewayIp;
                if (!children.TryGetValue(parent, out var list)) children[parent] = list = [];
                list.Add(device);
            }

            // A switch is a card that has cards under it. Its devices form a block; its switches each get their own slot.
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<TreeItem> Under(string parent)
            {
                var items = new List<TreeItem>();
                if (!children.TryGetValue(parent, out var list)) return items;
                var leaves = new List<NetworkDevice>();
                foreach (var device in InTopologyOrder(list))
                {
                    if (!used.Add(device.IpAddress)) continue;
                    if (children.ContainsKey(device.IpAddress)) items.Add(new TreeItem { Switch = device });
                    else leaves.Add(device);
                }
                foreach (var item in items) item.Items = Under(item.Switch!.IpAddress);
                if (leaves.Count > 0) items.Insert(0, BlockOf(leaves));
                return items;
            }
            var blocks = new List<TreeItem>();
            TreeItem BlockOf(List<NetworkDevice> leaves)
            {
                int columns = Math.Max(1, Math.Min(leaves.Count, Math.Max(3, (int)Math.Ceiling(Math.Sqrt(leaves.Count * 1.5)))));
                var block = new TreeItem { Block = leaves, Columns = columns };
                blocks.Add(block);
                return block;
            }
            double Measure(TreeItem item)
            {
                if (item.Switch == null) return item.Width = item.Columns * pitch - 22 * scale;
                double below = item.Items.Sum(Measure) + Math.Max(0, item.Items.Count - 1) * gap;
                return item.Width = Math.Max(nodeCross, below);
            }

            var top = Under(gatewayIp);
            // Anything a broken chain left out (a switch above it filtered away) joins the router's own block.
            unplaced.AddRange(shown.Where(d => !used.Contains(d.IpAddress) && !unplaced.Contains(d)));
            if (unplaced.Count > 0) top.Add(BlockOf([.. InTopologyOrder(unplaced)]));
            double Width() => top.Sum(Measure) + Math.Max(0, top.Count - 1) * gap;

            // How deep the tree runs, for the canvas.
            double Depth(TreeItem item) => item.Switch == null
                ? Math.Ceiling(item.Block.Count / (double)item.Columns) * step
                : level + (item.Items.Count == 0 ? 0 : item.Items.Max(Depth));
            // The network card on top, the router a level under it, the switches under that.
            double networkDepth = nodeDepth / 2 + 22 * scale;
            double rootDepth = networkDepth + level;
            double ContentEnd() => rootDepth + level + (top.Count == 0 ? 0 : top.Max(Depth)) + 22 * scale;

            // A tree wider than the pane trades width for rows: the widest block gives up a column, as long as the
            // tree still fits the pane's depth. One that fits neither way keeps its shape and scrolls.
            double viewCross = horizontal ? viewportHeight : viewportWidth, viewDepth = horizontal ? viewportWidth : viewportHeight;
            double width = Width();
            while (width + 2 * 22 * scale > viewCross)
            {
                var widest = blocks.Where(b => b.Columns > 1).OrderByDescending(b => b.Columns).FirstOrDefault();
                if (widest == null) break;
                widest.Columns--;
                // The bottom edge of the deepest card (a block's last row ends a gap short of its Depth), plus the
                // same margin the map keeps on top, has to stay inside the pane.
                double bottom = rootDepth + level + top.Max(Depth) - 16 * scale - nodeDepth / 2;
                if (bottom + 22 * scale > viewDepth) { widest.Columns++; break; }
                width = Width();
            }
            width = Width();
            double contentEnd = ContentEnd();

            // Local and DNS that are not device rows sit beside the router, as in the other patterns, so the
            // router's row needs room for them.
            double side = nodeCross + 64 * scale;
            bool localBeside = localIp.Length > 0 && localIp != "--" && !shown.Any(d => SameIp(d.IpAddress, localIp)) && !SameIp(localIp, gatewayIp);
            bool dnsBeside = !string.IsNullOrWhiteSpace(dnsIp) && dnsIp != "--" && !SameIp(dnsIp, gatewayIp) && !shown.Any(d => SameIp(d.IpAddress, dnsIp));
            double rootRow = nodeCross + 2 * (localBeside || dnsBeside ? side : 0);
            double cross = Math.Max(viewCross, Math.Max(width, rootRow) + 2 * 22 * scale);
            double depth = Math.Max(horizontal ? viewportWidth : viewportHeight, contentEnd);
            double mirror = TopologyReversed ? -1 : 1;
            Point Orient(double across, double along)
            {
                double d = mirror < 0 ? depth - along : along;
                return horizontal ? new Point(d, across) : new Point(across, d);
            }
            double canvasWidth = horizontal ? depth : cross, canvasHeight = horizontal ? cross : depth;
            _topologyLayoutSize = new Size(canvasWidth, canvasHeight);
            TopologyCanvas.Width = canvasWidth;
            TopologyCanvas.Height = canvasHeight;
            TopologyCanvas.Children.Clear();
            _topologyLinks.Clear();
            _topologyTrails.Clear();
            _topologyChildLinks.Clear();

            Point Positioned(NetworkDevice? device, Point point) =>
                device != null && _topologyPositions.TryGetValue(device.IpAddress, out var saved)
                    ? new Point(Math.Max(TopologyNodeWidth / 2, Math.Min(canvasWidth - TopologyNodeWidth / 2, saved.X)),
                        Math.Max(TopologyNodeHeight / 2, Math.Min(canvasHeight - TopologyNodeHeight / 2, saved.Y)))
                    : point;

            var names = shown.ToDictionary(d => d.IpAddress, TopologyTitle, StringComparer.OrdinalIgnoreCase);
            names[gatewayIp] = gatewayDevice != null && !string.IsNullOrWhiteSpace(gatewayDevice.Hostname) ? gatewayDevice.Hostname : gatewayIp;

            Line Link(string parentKey, Point from, Point to)
            {
                var line = DrawInferredLink(from, to);
                if (!_topologyChildLinks.TryGetValue(parentKey, out var list)) _topologyChildLinks[parentKey] = list = [];
                list.Add(line);
                return line;
            }

            void Card(NetworkDevice device, Point point, Line link)
            {
                // Only what this call adds is searched for the card, not the whole canvas once per device.
                int before = TopologyCanvas.Children.Count;
                if (SameIp(device.IpAddress, localIp))
                    AddRoleNode(point.X, point.Y, Loc("Str_Lbl_Local"), localIp, "PrimaryBrush", device, link);
                else if (SameIp(device.IpAddress, dnsIp))
                    AddRoleNode(point.X, point.Y, Loc("Str_Lbl_Dns"), dnsIp, "TypeDns", device, link);
                else AddDeviceNode(point.X, point.Y, device, link);
                // The port goes on the card's tooltip, under what the card already says.
                if (device.SwitchPort.Length > 0 && names.TryGetValue(device.SwitchIp, out string? above)
                    && Enumerable.Range(before, TopologyCanvas.Children.Count - before).Reverse()
                        .Select(i => TopologyCanvas.Children[i]).OfType<TopologyNode>().FirstOrDefault() is { } card
                    && ReferenceEquals(card.Tag, device))
                    card.ToolTip = (card.ToolTip is string tip ? tip + Environment.NewLine : "")
                        + string.Format(Loc("Str_Topology_PluggedInto"), above, device.SwitchPort);
            }

            void Place(List<TreeItem> items, string parentKey, Point parentPoint, double left, double along)
            {
                foreach (var item in items)
                {
                    if (item.Switch is { } sw)
                    {
                        var point = Positioned(sw, Orient(left + item.Width / 2, along));
                        Card(sw, point, Link(parentKey, parentPoint, point));
                        double childLeft = left + (item.Width - (item.Items.Sum(i => i.Width) + Math.Max(0, item.Items.Count - 1) * gap)) / 2;
                        Place(item.Items, sw.IpAddress, point, childLeft, along + level);
                    }
                    else
                    {
                        for (int index = 0; index < item.Block.Count; index++)
                        {
                            var device = item.Block[index];
                            int row = index / item.Columns, column = index % item.Columns;
                            var point = Positioned(device, Orient(left + nodeCross / 2 + column * pitch, along + row * step));
                            Card(device, point, Link(parentKey, parentPoint, point));
                        }
                    }
                    left += item.Width + gap;
                }
            }

            double rootAcross = cross / 2;
            var root = Positioned(gatewayDevice, Orient(rootAcross, rootDepth));
            // The link up to the network card starts at the router, so it is one of the router's child links; the
            // router's role card gets a line that is never drawn.
            var network = Orient(rootAcross, networkDepth);
            Link(gatewayIp, root, network);
            AddNetworkNode(network.X, network.Y);
            AddRoleNode(root.X, root.Y, Loc("Str_Lbl_Gateway"), gatewayIp, "TypeRouter", gatewayDevice, new Line());
            if (localBeside)
            {
                var local = Orient(rootAcross - side, rootDepth);
                AddRoleNode(local.X, local.Y, Loc("Str_Lbl_Local"), localIp, "PrimaryBrush", null, Link(gatewayIp, root, local));
            }
            if (dnsBeside)
            {
                var dns = Orient(rootAcross + side, rootDepth);
                AddRoleNode(dns.X, dns.Y, Loc("Str_Lbl_Dns"), dnsIp, "TypeDns", null, Link(gatewayIp, root, dns));
            }
            Place(top, gatewayIp, root, rootAcross - width / 2, rootDepth + level);
            return true;
        }

        private static string TopologyTitle(NetworkDevice device) =>
            string.IsNullOrWhiteSpace(device.Hostname) ? DeviceTypeConverter.Display(device.DeviceType) : device.Hostname;

        /// <summary>Moves the start of every link that leaves a dragged card along with it.</summary>
        private void MoveTopologyChildLinks(string ip, Point center)
        {
            if (!_topologyChildLinks.TryGetValue(ip, out var lines)) return;
            foreach (var line in lines) { line.X1 = center.X; line.Y1 = center.Y; }
        }
    }
}
