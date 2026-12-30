using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using KillerScan.Models;
#if !NET48
using Border = KillerFamily.Compat.DrawnBorder;   // the cards draw themselves, which Avalonia's own Border is sealed against
#endif

namespace KillerScan.Controls
{
    public partial class ScanWorkspace
    {
        private enum TopologyOrder { Role, Type, Ip, Vendor }
        private TopologyOrder _topologyOrder = TopologyOrder.Role;
        private bool _topologyOrderLoaded;
        private bool _showTopology;
        private readonly Dictionary<string, Point> _topologyPositions = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Line> _topologyLinks = new(StringComparer.OrdinalIgnoreCase);
        // On Grid, the link that starts at a card and runs to the next card in its column.
        private readonly Dictionary<string, Line> _topologyTrails = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Border, Point> _topologyDragStarts = [];
        private Point _topologyDragMouseStart;

        private void TopologyButton_Click(object sender, RoutedEventArgs e)
        {
            _showTopology = !_showTopology;
            if (_showTopology && _showServices)
            {
                _showServices = false;
                ServicesGrid.Visibility = Visibility.Collapsed;
                ServicesButton.Tag = null;

            }
            ResultsGrid.Visibility = _showTopology ? Visibility.Collapsed : Visibility.Visible;
            TopologyPane.Visibility = _showTopology ? Visibility.Visible : Visibility.Collapsed;
            // A table is read row by row, so it carries its ink at screen strength; the topology map keeps the pane's.
            ThemeMotif.SetScreen(DevicesPane, !_showTopology);
            TopologyButton.Tag = _showTopology ? "on" : null;
            UpdateViewChrome();

            PaneTitle.Text = _showTopology ? Loc("Str_Topology_Title") : Loc("Str_DiscoveredDevices");
            if (_showTopology)
            {
                LoadTopologyOrder();
                // The map opens fitted to the pane, measured first: a pane that was collapsed has no
                // size yet, and the layout built against it sat small in the top-left corner.
                _topologyViewSet = false;
                TopologyPane.UpdateLayout();
                RefreshTopology();
            }
        }

        /// <summary>
        /// Derives the toolbar chrome that belongs to one view from the current state, rather
        /// than leaving it as a side effect of whichever toggle happened to run. The arrange
        /// button used to be shown and hidden inside TopologyButton_Click alone, so any path
        /// that reached topology without an odd number of trips through that handler left the
        /// button hidden while the graph was on screen.
        /// </summary>
        private void UpdateViewChrome()
        {
            TopologyOrderButton.Visibility = _showTopology ? Visibility.Visible : Visibility.Collapsed;
            UpdateExportButtonAvailability();
        }

        private void LoadTopologyOrder()
        {
            if (_topologyOrderLoaded) return;
            _topologyOrderLoaded = true;
            LoadTopologySettings();
            if (Enum.TryParse(App.GetSetting("TopologyOrder"), out TopologyOrder saved))
                _topologyOrder = saved;
            UpdateTopologyOrderUi();
        }

        private void TopologyOrderButton_Click(object sender, RoutedEventArgs e)
        {
            if (TopologyOrderButton.ContextMenu is not ContextMenu menu) return;
            PrepareTopologyCard();
            UpdateTopologyOrderUi();
            menu.PlacementTarget = TopologyOrderButton;
            ScanCards.ForgetPoint(menu);
            menu.Placement =
                System.Windows.Controls.Primitives.PlacementMode.Top;
            menu.IsOpen = true;
        }

        private void SetTopologyOrder(TopologyOrder order)
        {
            _topologyOrder = order;
            _topologyPositions.Clear();
            if (!Services.DemoData.Enabled) App.SetSetting("TopologyOrder", order.ToString());
            UpdateTopologyOrderUi();
            RefreshTopology();
        }

        private void UpdateTopologyOrderUi()
        {
            UpdateTopologySettingsUi();
        }

        // A drag-resize or the sidebar slide fires this per frame. The rebuild goes through the
        // same coalescing timer as streamed results, so it runs at most once per interval and
        // always once more after the last change.
        private void TopologyPane_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_showTopology) ScheduleViewRefresh();
        }

        /// <summary>How many times the diagram has been rebuilt, for the streaming budget check.</summary>
        internal int TopologyRefreshes { get; private set; }

        private void RefreshTopology()
        {
            if (TopologyCanvas == null || TopologyPane == null || !_showTopology) return;
            TopologyRefreshes++;
            // Rebuilding replaces every node, so a focused node's device gets focus back after.
            bool hadFocus = TopologyCanvas.IsKeyboardFocusWithin;
            // Lay out with the slot the last build measured. Cards size to their text, so the slot
            // is the largest device card (never the network card in the middle, whose whole target
            // text has a place of its own). Only when that changed is the diagram built again, so a
            // streaming scan with the same names builds once per refresh.
            BuildTopology();
            var cards = TopologyCanvas.Children.OfType<TopologyNode>().Where(card => card.Tag is NetworkDevice).ToList();
            var largest = new Size(cards.Count == 0 ? 0 : cards.Max(card => card.Width),
                cards.Count == 0 ? 0 : cards.Max(card => card.Height));
            var slot = largest.Width > DefaultTopologyNodeWidth + 0.5 || largest.Height > DefaultTopologyNodeHeight + 0.5
                ? largest : default;
            if (Math.Abs(slot.Width - _topologyCardSize.Width) > 0.5 || Math.Abs(slot.Height - _topologyCardSize.Height) > 0.5)
            {
                _topologyCardSize = slot;
                BuildTopology();
            }
            CutTopologyCards();
            RouteTopologyLinks();
            FitTopologyCanvas();
            if (!_topologyViewSet) FitTopologyToView();
            RestoreTopologyFocus(hadFocus);
        }

        private void BuildTopology()
        {

            double scale = TopologyScale;
            double viewportWidth = Math.Max(1, TopologyPane.ActualWidth - SystemParameters.VerticalScrollBarWidth);
            double viewportHeight = Math.Max(1, TopologyPane.ActualHeight - SystemParameters.HorizontalScrollBarHeight);
            double nodeCross = TopologyHorizontal ? TopologyNodeHeight : TopologyNodeWidth;
            double nodeDepth = TopologyHorizontal ? TopologyNodeWidth : TopologyNodeHeight;
            double cross = Math.Max(TopologyHorizontal ? viewportHeight : viewportWidth,
                Math.Max(640 * scale, 3 * nodeCross + 154 * scale));
            List<NetworkDevice> visible =
                [.. (_filteredView?.Cast<object>().OfType<NetworkDevice>() ?? ActiveDevices)];
            string localIp = LocalIpLabel?.Text ?? string.Empty;
            string gatewayIp = GatewayLabel?.Text ?? string.Empty;
            string dnsIp = DnsLabel?.Text ?? string.Empty;

            // With switch data, Hierarchy is the wired tree (TopologyTree.cs).
            if (_topologyOptions["Pattern"] == "Hierarchy"
                && BuildSwitchTree(visible, localIp, gatewayIp, dnsIp, viewportWidth, viewportHeight)) return;

            var regular = visible.Where(d => !SameIp(d.IpAddress, localIp)
                                          && !SameIp(d.IpAddress, gatewayIp)
                                          && !SameIp(d.IpAddress, dnsIp)).ToList();
            int columns = Math.Max(1, (int)((cross - 36 * scale) / (nodeCross + 22 * scale)));
            var deviceRows = BuildDeviceRows(regular, columns, _topologyOrder);
            double gatewayDepth = nodeDepth / 2 + 22 * scale;
            double centerDepth = gatewayDepth + nodeDepth + 56 * scale;
            double rowStart = centerDepth + nodeDepth + 40 * scale;
            string pattern = _topologyOptions["Pattern"];
            // Radial and Ring sit around the network card; Hierarchy and Grid hang below it in rows
            // or columns. Bottom to top and right to left mirror either kind along its depth.
            bool radial = pattern is "Radial" or "Ring";
            bool horizontal = TopologyHorizontal;
            double mirror = TopologyReversed ? -1 : 1;
            double step = nodeDepth + 16 * scale, pitch = nodeCross + 22 * scale;
            var ordered = deviceRows.SelectMany(row => row.Devices).ToList();

            // The layered patterns: each device's place across the diagram and down its depth.
            var layered = new List<(NetworkDevice Device, double Across, double Depth)>();
            double contentEnd = rowStart;
            if (!radial && pattern == "Grid")
            {
                // One block as near square as the cards allow, in the chosen order with no group breaks.
                // A short last row keeps to the columns above it, so each column links as one chain.
                int gridColumns = Math.Max(1, Math.Min(columns, (int)Math.Ceiling(Math.Sqrt(ordered.Count * step / pitch))));
                double left = (cross - (Math.Min(gridColumns, ordered.Count) * pitch - 22 * scale)) / 2 + nodeCross / 2;
                for (int index = 0; index < ordered.Count; index++)
                {
                    int row = index / gridColumns, column = index % gridColumns;
                    layered.Add((ordered[index], left + column * pitch, rowStart + row * step));
                }
                contentEnd = rowStart + Math.Ceiling(ordered.Count / (double)gridColumns) * step;
            }
            else if (!radial)
            {
                double rowY = rowStart;
                for (int rowIndex = 0; rowIndex < deviceRows.Count; rowIndex++)
                {
                    var (rowDevices, startsGroup) = deviceRows[rowIndex];
                    if (rowIndex > 0 && startsGroup) rowY += 10 * scale;
                    double left = (cross - (rowDevices.Count * pitch - 22 * scale)) / 2 + nodeCross / 2;
                    for (int column = 0; column < rowDevices.Count; column++)
                        layered.Add((rowDevices[column], left + column * pitch, rowY));
                    rowY += step;
                }
                contentEnd = rowY;
            }

            double depth = Math.Max(horizontal ? viewportWidth : viewportHeight, contentEnd);
            double width = horizontal ? depth : cross;
            double height = horizontal ? cross : depth;
            Point Orient(double across, double along)
            {
                double d = mirror < 0 ? depth - along : along;
                return horizontal ? new Point(d, across) : new Point(across, d);
            }

            // The centered patterns work in offsets from the network card. Each offset is laid out
            // top to bottom (or left to right) and then mirrored, so the reversed directions keep the
            // same spacing.
            Point Relative(double across, double along) => horizontal ? new Point(along, across) : new Point(across, along);
            Point Mirror(Point p) => horizontal ? new Point(p.X * mirror, p.Y) : new Point(p.X, p.Y * mirror);
            Point[] radialPoints = [];
            var center = Orient(cross / 2, centerDepth);
            if (radial)
            {
                Rect Box(Point p) => new(p.X - TopologyNodeWidth / 2, p.Y - TopologyNodeHeight / 2,
                    TopologyNodeWidth, TopologyNodeHeight);
                var roles = new List<Point>
                {
                    new(), Relative(0, -(nodeDepth + 56 * scale)), Relative(-(nodeCross + 64 * scale), 0)
                };
                if (!string.IsNullOrWhiteSpace(dnsIp) && dnsIp != "--" && !SameIp(dnsIp, gatewayIp))
                    roles.Add(Relative(nodeCross + 64 * scale, 0));
                radialPoints = pattern == "Ring"
                    ? TopologyGeometry.Ring(ordered.Count, new Size(TopologyNodeWidth, TopologyNodeHeight), 16 * scale, horizontal)
                    : TopologyGeometry.Radial([.. ordered.Select(_ => new Size(TopologyNodeWidth, TopologyNodeHeight))],
                        [.. roles.Select(Box)], viewportWidth, viewportHeight, 12 * scale, horizontal);
                radialPoints = [.. radialPoints.Select(Mirror)];
                var bounds = Box(roles[0]);
                foreach (var box in roles.Skip(1).Select(Mirror).Concat(radialPoints).Select(Box)) bounds = Rect.Union(bounds, box);
                width = Math.Max(viewportWidth, bounds.Width + 44 * scale);
                height = Math.Max(viewportHeight, bounds.Height + 44 * scale);
                center = new Point((width - bounds.Width) / 2 - bounds.Left, (height - bounds.Height) / 2 - bounds.Top);
            }
            // The laid-out size; RefreshTopology trims the canvas to what is on it (FitTopologyCanvas).
            _topologyLayoutSize = new Size(width, height);
            TopologyCanvas.Width = width;
            TopologyCanvas.Height = height;
            TopologyCanvas.Children.Clear();
            _topologyLinks.Clear();
            _topologyTrails.Clear();
            _topologyChildLinks.Clear();

            Point RolePoint(double across, double relativeDepth) => radial
                ? (Point)(center + (Vector)Mirror(Relative(across, relativeDepth)))
                : Orient(cross / 2 + across, centerDepth + relativeDepth);
            Point Positioned(NetworkDevice? device, Point point) =>
                device != null && _topologyPositions.TryGetValue(device.IpAddress, out var saved)
                    ? new Point(Math.Max(TopologyNodeWidth / 2, Math.Min(width - TopologyNodeWidth / 2, saved.X)),
                        Math.Max(TopologyNodeHeight / 2, Math.Min(height - TopologyNodeHeight / 2, saved.Y)))
                    : point;

            // The network card sits on top and the gateway in the middle slot under it, so every device, Local and
            // DNS hang off the router. The gateway card is the hub every link
            // starts from, so dragging it carries all of their near ends (_topologyChildLinks).
            var gatewayDevice = visible.FirstOrDefault(d => SameIp(d.IpAddress, gatewayIp));
            var localDevice = visible.FirstOrDefault(d => SameIp(d.IpAddress, localIp));
            var network = RolePoint(0, -(nodeDepth + 56 * scale));
            // A gateway moved by hand keeps its place; the links start wherever it is.
            var hub = Positioned(gatewayDevice, center);
            var local = Positioned(localDevice, RolePoint(-(nodeCross + 64 * scale), 0));
            var hubLinks = _topologyChildLinks[gatewayIp] = [];
            Line FromHub(Point to)
            {
                var line = DrawInferredLink(hub, to);
                hubLinks.Add(line);
                return line;
            }
            FromHub(network);
            var localLink = FromHub(local);
            AddNetworkNode(network.X, network.Y);
            AddRoleNode(hub.X, hub.Y, Loc("Str_Lbl_Gateway"), gatewayIp, "TypeRouter", gatewayDevice, new Line());
            AddRoleNode(local.X, local.Y, Loc("Str_Lbl_Local"), localIp, "PrimaryBrush", localDevice, localLink);

            if (!string.IsNullOrWhiteSpace(dnsIp) && dnsIp != "--" && !SameIp(dnsIp, gatewayIp))
            {
                var dns = RolePoint(nodeCross + 64 * scale, 0);
                var dnsDevice = visible.FirstOrDefault(d => SameIp(d.IpAddress, dnsIp));
                dns = Positioned(dnsDevice, dns);
                var dnsLink = FromHub(dns);
                AddRoleNode(dns.X, dns.Y, Loc("Str_Lbl_Dns"), dnsIp, "TypeDns", dnsDevice, dnsLink);
            }

            if (regular.Count == 0)
            {
                var empty = new TextBlock
                {
                    Text = Loc("Str_Topology_Empty"),
                    FontSize = TopologyFontSize,
                    TextAlignment = TextAlignment.Center,
                    Width = 300
                };
                empty.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                Canvas.SetLeft(empty, center.X - 150);
                Canvas.SetTop(empty, center.Y + TopologyNodeHeight / 2 + 10 * scale);
                TopologyCanvas.Children.Add(empty);
                return;
            }

            if (radial)
            {
                // A device whose switch is known links to that switch instead of the gateway in the middle.
                var spots = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase) { [gatewayIp] = hub };
                var points = new Point[ordered.Count];
                for (int index = 0; index < ordered.Count; index++)
                    spots[ordered[index].IpAddress] = points[index] =
                        Positioned(ordered[index], new Point(center.X + radialPoints[index].X, center.Y + radialPoints[index].Y));
                for (int index = 0; index < ordered.Count; index++)
                {
                    var device = ordered[index];
                    string parent = device.SwitchIp.Length > 0 && spots.ContainsKey(device.SwitchIp) ? device.SwitchIp : gatewayIp;
                    var link = DrawInferredLink(spots[parent], points[index]);
                    if (!_topologyChildLinks.TryGetValue(parent, out var list)) _topologyChildLinks[parent] = list = [];
                    list.Add(link);
                    AddDeviceNode(points[index].X, points[index].Y, device, link);
                }
                return;
            }

            // Grid columns read as chains, hung off a bus like an org chart: a trunk from the
            // network card to a rail in the gap before the first row, a straight drop from the rail to
            // the head of each column, and every card after that linked to the one before it. A
            // diagonal to a far column would cut through the heads beside it.
            bool chain = pattern == "Grid";
            double rail = (centerDepth + rowStart) / 2;
            if (chain && layered.Count > 0)
            {
                double first = Math.Min(cross / 2, layered.Min(entry => entry.Across));
                double last = Math.Max(cross / 2, layered.Max(entry => entry.Across));
                FromHub(Orient(cross / 2, rail));
                DrawInferredLink(Orient(first, rail), Orient(last, rail));
            }
            var laneEnds = new Dictionary<double, (NetworkDevice Device, Point Point)>();
            foreach (var (device, across, along) in layered)
            {
                var point = Positioned(device, Orient(across, along));
                var link = chain && laneEnds.TryGetValue(across, out var previous)
                    ? _topologyTrails[previous.Device.IpAddress] = DrawInferredLink(previous.Point, point)
                    : chain ? DrawInferredLink(Orient(across, rail), point) : FromHub(point);
                if (chain) laneEnds[across] = (device, point);
                AddDeviceNode(point.X, point.Y, device, link);
            }
        }

        private static List<(List<NetworkDevice> Devices, bool StartsGroup)> BuildDeviceRows(
            IEnumerable<NetworkDevice> devices, int columns, TopologyOrder order)
        {
            var rows = new List<(List<NetworkDevice>, bool)>();
            if (order == TopologyOrder.Ip)
            {
                List<NetworkDevice> items = [.. devices.OrderBy(d => d.IpSortKey)];
                for (int offset = 0; offset < items.Count; offset += columns)
                    rows.Add(([.. items.Skip(offset).Take(columns)], false));
                return rows;
            }

            var grouped = order switch
            {
                TopologyOrder.Type => devices
                    .OrderBy(d => d.DeviceType, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(d => d.IpSortKey)
                    .GroupBy(d => d.DeviceType),
                TopologyOrder.Vendor => devices
                    .OrderBy(d => d.Vendor, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(d => d.IpSortKey)
                    .GroupBy(d => string.IsNullOrWhiteSpace(d.Vendor) ? "~" : d.Vendor),
                _ => devices
                    .OrderBy(d => TopologyGroup(d.DeviceType))
                    .ThenBy(d => d.DeviceType, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(d => d.IpSortKey)
                    .GroupBy(d => TopologyGroup(d.DeviceType).ToString())
            };

            foreach (var group in grouped)
            {
                List<NetworkDevice> items = [.. group];
                for (int offset = 0; offset < items.Count; offset += columns)
                    rows.Add(([.. items.Skip(offset).Take(columns)], offset == 0));
            }
            return rows;
        }

        private static int TopologyGroup(string type) => type switch
        {
            "Router" or "Router/DNS" or "Switch/AP" or "Network" or "DNS Server" => 0,
            "Server" or "Windows Server" or "Linux/SSH" or "NAS" or "Hypervisor" or
                "Home Assistant" => 1,
            "Windows" or "Apple Device" or "Mobile" => 2,
            "Printer" or "Camera" or "IoT" or "Smart TV" or "Apple TV" or
                "Media Streamer" or "Web Device" => 3,
            _ => 4
        };

        private static bool SameIp(string left, string right) =>
            !string.IsNullOrWhiteSpace(left) && left != "--" &&
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        private Line DrawInferredLink(Point from, Point to)
        {
            var line = new Line
            {
                X1 = from.X,
                Y1 = from.Y,
                X2 = to.X,
                Y2 = to.Y,
                StrokeThickness = 1,
                StrokeDashArray = [2, 4],
                Opacity = _topologyOptions["Links"] == "On" ? 0.65 : 0,
                IsHitTestVisible = false
            };
            line.SetResourceReference(Shape.StrokeProperty, "MutedTextBrush");
            TopologyCanvas.Children.Add(line);
            return line;
        }

        private void AddNetworkNode(double x, double y)
        {
            string subnet = string.IsNullOrWhiteSpace(ActiveSubnet) ? Targets : ActiveSubnet;
            AddNode(x, y, Loc("Str_Topology_Network"), subnet, "PrimaryBrush", null);
        }

        private void AddRoleNode(double x, double y, string role, string value, string brushKey,
                                 NetworkDevice? device, Line link)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "--") value = Loc("Str_Dev_Unknown");
            AddNode(x, y, role, value, brushKey, device);
            if (device != null)
                _topologyLinks[device.IpAddress] = link;
        }

        private void AddDeviceNode(double x, double y, NetworkDevice device, Line link)
        {
            string title = string.IsNullOrWhiteSpace(device.Hostname)
                ? Controls.DeviceTypeConverter.Display(device.DeviceType)
                : device.Hostname;
            var node = AddNode(x, y, title, device.IpAddress, DeviceBrush(device.DeviceType), device);
            _topologyLinks[device.IpAddress] = link;
            node.ToolTip = string.Join(Environment.NewLine,
                new[] { title, device.IpAddress, Controls.DeviceTypeConverter.Display(device.DeviceType), device.Vendor }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
        }

        private Border AddNode(double x, double y, string title, string detail, string brushKey, NetworkDevice? device)
        {
            // Box size scales the card itself: its text and its side room grow together, so 200% is
            // a card twice as wide and twice as tall, and the layout spaces by that real size.
            double side = 6 * TopologyScale;
            var titleBlock = new TextBlock
            {
                Text = title,
                FontSize = TopologyCardFontSize,
                FontFamily = _topologyOptions["Font"] == "Default" ? FontFamily : new FontFamily(_topologyOptions["Font"]),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(side, TopologyScale, side, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "TopologyNodeTextBrush");

            var detailBlock = new TextBlock
            {
                Text = detail,
                FontFamily = new FontFamily(_topologyOptions["Font"] == "Default" ? "Consolas" : _topologyOptions["Font"]),
                FontSize = TopologyCardFontSize,
                Margin = new Thickness(side, 0, side, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            detailBlock.SetResourceReference(TextBlock.ForegroundProperty, "TopologyNodeTextBrush");
            detailBlock.Opacity = TopologyNode.DetailOpacity;

            var stack = new StackPanel();
            stack.Children.Add(titleBlock);
            stack.Children.Add(detailBlock);

            var border = new TopologyNode(this)
            {
                Child = stack,
                Tag = device,
                AccentKey = brushKey,
                Padding = new Thickness(5 * TopologyScale, TopologyScale, 5 * TopologyScale, TopologyScale)
            };
            // Topology nodes have their own two keys rather than borrowing the menu surface. A
            // node has to separate from the pane behind it, which a menu never has to do, and on
            // the near-black themes those two needs pull in opposite directions. Themes that do
            // not set them fall back to the menu brushes, so nothing else moves.
            border.SetResourceReference(Border.BackgroundProperty, "TopologyNodeBrush");
            if (device != null)
            {
                border.Cursor = DragCursors.Open;   // a node is picked up and carried
                border.MouseLeftButtonDown += TopologyNode_Click;
                border.MouseMove += TopologyNode_MouseMove;
                border.MouseLeftButtonUp += TopologyNode_MouseLeftButtonUp;
                border.LostMouseCapture += (_, _) => DragCursors.EndDrag();
                border.PreviewMouseRightButtonDown += TopologyNode_RightClick;
                border.MouseEnter += TopologyNode_MouseEnter;
                border.MouseLeave += TopologyNode_MouseLeave;
            }
            else border.ShowGrain();

            Panel.SetZIndex(border, 2);
            TopologyCanvas.Children.Add(border);
            // Each card is exactly as wide as its longer line, name or IP, with the same 6px on
            // both sides, and as tall as its two lines: nothing trims and nothing pads. Measured
            // AFTER it joins the canvas, because the app's text styles only reach it there and a
            // card measured before that came out narrower than it draws. The size is then pinned
            // so placement, dragging, keyboard focus and the SVG export read the real box.
            border.RefreshRing();
            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            border.Width = Math.Ceiling(border.DesiredSize.Width);
            border.Height = Math.Ceiling(border.DesiredSize.Height);
            Canvas.SetLeft(border, x - border.Width / 2);
            Canvas.SetTop(border, y - border.Height / 2);
            UpdateTopologyNodeSelection(border);
            MakeTopologyNodeKeyboardReady(border, title, detail);
            return border;
        }

        private void TopologyNode_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border { Tag: NetworkDevice device } border) return;
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            bool selected = ResultsGrid.SelectedItems.Contains(device);
            if (ctrl)
            {
                if (selected) ResultsGrid.SelectedItems.Remove(device);
                else ResultsGrid.SelectedItems.Add(device);
            }
            else if (!selected)
            {
                ResultsGrid.SelectedItems.Clear();
                ResultsGrid.SelectedItems.Add(device);
            }

            UpdateTopologySelectionVisuals();
            _topologyDragStarts.Clear();
            if (ResultsGrid.SelectedItems.Contains(device))
            {
                foreach (var node in TopologyCanvas.Children.OfType<Border>()
                             .Where(n => n.Tag is NetworkDevice d && ResultsGrid.SelectedItems.Contains(d)))
                    _topologyDragStarts[node] = new Point(Canvas.GetLeft(node), Canvas.GetTop(node));
                _topologyDragMouseStart = e.GetPosition(TopologyCanvas);
                border.CaptureMouse();
                DragCursors.BeginDrag();
            }
            e.Handled = true;
        }

        private void TopologyNode_MouseMove(object sender, MouseEventArgs e)
        {
            if (sender is not Border border || !border.IsMouseCaptured ||
                e.LeftButton != MouseButtonState.Pressed || _topologyDragStarts.Count == 0) return;

            Point now = e.GetPosition(TopologyCanvas);
            Vector delta = now - _topologyDragMouseStart;
            MoveTopologyNodes(delta);
            e.Handled = true;
        }

        private void MoveTopologyNodes(Vector delta)
        {
            // A card moved by hand may leave the fitted view, so the map scrolls to it from here on.
            _topologyViewSet = true;
            foreach (var item in _topologyDragStarts)
            {
                double left = Math.Max(0, Math.Min(_topologyLayoutSize.Width - item.Key.Width,
                    item.Value.X + delta.X));
                double top = Math.Max(0, Math.Min(_topologyLayoutSize.Height - item.Key.Height,
                    item.Value.Y + delta.Y));
                Canvas.SetLeft(item.Key, left);
                Canvas.SetTop(item.Key, top);

                if (item.Key.Tag is not NetworkDevice device) continue;
                var center = new Point(left + item.Key.Width / 2, top + item.Key.Height / 2);
                _topologyPositions[device.IpAddress] = center;
                if (_topologyLinks.TryGetValue(device.IpAddress, out var link))
                {
                    link.X2 = center.X;
                    link.Y2 = center.Y;
                }
                if (_topologyTrails.TryGetValue(device.IpAddress, out var trail))
                {
                    trail.X1 = center.X;
                    trail.Y1 = center.Y;
                }
                MoveTopologyChildLinks(device.IpAddress, center);
            }
            if (TopologyCurved) RouteTopologyLinks();
            FitTopologyCanvas();
        }

        /// <summary>The size the last build laid the diagram out in: the window's size, or more when the
        /// devices need it. Cards drag anywhere inside it.</summary>
        private Size _topologyLayoutSize;

        /// <summary>
        /// Sizes the canvas to what is on it, so the map only scrolls when there is something past the
        /// edge. It still fills the window at the current zoom, so the background
        /// right-click works everywhere, and never grows past the laid-out size, so zooming out adds
        /// no empty margin to the exported picture.
        /// </summary>
        private void FitTopologyCanvas()
        {
            if (TopologyCanvas == null || TopologyPane == null) return;
            double right = 0, bottom = 0;
            foreach (var child in TopologyCanvas.Children.OfType<FrameworkElement>().Where(child => child is not Line))
            {
                double left = Canvas.GetLeft(child), top = Canvas.GetTop(child);
                if (double.IsNaN(left) || double.IsNaN(top)) continue;
                right = Math.Max(right, left + (double.IsNaN(child.Width) ? child.ActualWidth : child.Width));
                bottom = Math.Max(bottom, top + (double.IsNaN(child.Height) ? child.ActualHeight : child.Height));
            }
            double margin = 22 * TopologyScale;
            // The scrollbars float over the map (ShadowScrollViewer), so the whole pane is the window onto it. Taking a
            // bar's width off counted a card in that last strip as past the edge, and the margin made it scroll.
            double viewportWidth = Math.Max(1, TopologyPane.ActualWidth) / _topologyZoom;
            double viewportHeight = Math.Max(1, TopologyPane.ActualHeight) / _topologyZoom;
            // An opened map whose cards all fit the pane is centred by the pan shift, so it has nothing to scroll to.
            if (!_topologyViewSet && _topologyFits)
            {
                // A pixel short of the pane, so layout rounding never leaves a one-pixel scroll range.
                double slack = 1 / _topologyZoom;
                TopologyCanvas.Width = Math.Min(_topologyLayoutSize.Width, viewportWidth - slack);
                TopologyCanvas.Height = Math.Min(_topologyLayoutSize.Height, viewportHeight - slack);
                return;
            }
            // The margin past the last card only counts once a card is past the edge; cards that fit with too
            // little room for it left a strip of empty space to scroll into.
            TopologyCanvas.Width = Math.Min(_topologyLayoutSize.Width, right > viewportWidth ? right + margin : viewportWidth);
            TopologyCanvas.Height = Math.Min(_topologyLayoutSize.Height, bottom > viewportHeight ? bottom + margin : viewportHeight);
        }

        private void TopologyNode_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.IsMouseCaptured) border.ReleaseMouseCapture();
            _topologyDragStarts.Clear();
            DragCursors.EndDrag();
            e.Handled = true;
        }

        private void TopologyNode_RightClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border { Tag: NetworkDevice device }) return;
            if (!ResultsGrid.SelectedItems.Contains(device))
            {
                ResultsGrid.SelectedItems.Clear();
                ResultsGrid.SelectedItems.Add(device);
                UpdateTopologySelectionVisuals();
            }
            ResultsGrid.ScrollIntoView(device);
            ResultsGrid.CurrentItem = device;
            TopologyCanvas.Focus();
            PrepareDeviceContextMenu();
            if (ResultsGrid.ContextMenu != null)
            {
                ResultsGrid.ContextMenu.PlacementTarget = (Border)sender;
                ResultsGrid.ContextMenu.Placement =
                    System.Windows.Controls.Primitives.PlacementMode.MousePoint;
                ResultsGrid.ContextMenu.IsOpen = true;
            }
            e.Handled = true;
        }

        private void UpdateTopologySelectionVisuals()
        {
            foreach (var border in TopologyCanvas.Children.OfType<Border>())
                UpdateTopologyNodeSelection(border);
        }

        private void UpdateTopologyNodeSelection(Border border)
        {
            bool selected = border.Tag is NetworkDevice device && ResultsGrid.SelectedItems.Contains(device);
            if (border is TopologyNode node) node.Selected = selected;
        }

        private static void TopologyNode_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is TopologyNode node) node.Pointed = true;
        }

        private static void TopologyNode_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is TopologyNode node) node.Pointed = false;
        }

        private readonly Dictionary<string, int> _topologyShapes = new(StringComparer.Ordinal);

        /// <summary>
        /// Gives every card one of the kit's five cuts. It goes by the card's address, and by its neighbors' where two in a row
        /// would look alike. A card keeps the one it got, also after another scan, a move or a zoom.
        /// </summary>
        private void CutTopologyCards()
        {
            const int Shapes = 5;
            string Key(TopologyNode card) => (card.Tag as NetworkDevice)?.IpAddress ?? card.AccentKey;
            int Known(TopologyNode? card) => card != null && _topologyShapes.TryGetValue(Key(card), out int shape) ? shape : -1;
            var cards = TopologyCanvas.Children.OfType<TopologyNode>().ToList();
            for (int i = 0; i < cards.Count; i++)
            {
                if (Known(cards[i]) < 0)
                {
                    int shape = Key(cards[i]).Aggregate(0, (sum, letter) => (sum * 31 + letter) & 0xFFFFFF) % Shapes;
                    int before = Known(cards.ElementAtOrDefault(i - 1)), after = Known(cards.ElementAtOrDefault(i + 1));
                    while (shape == before || shape == after) shape = (shape + 1) % Shapes;
                    _topologyShapes[Key(cards[i])] = shape;
                }
                cards[i].Shape = Known(cards[i]);
            }
        }

        private static string DeviceBrush(string type) => type switch
        {
            "Router" or "Router/DNS" => "TypeRouter",
            "Windows" or "Windows Server" => "TypeWindows",
            "Printer" => "TypePrinter",
            "Switch/AP" or "Apple Device" or "Apple TV" => "TypeSwitch",
            "Hypervisor" => "TypeHypervisor",
            "NAS" => "TypeNas",
            "IoT" => "TypeIot",
            "Server" => "TypeServer",
            "Linux/SSH" => "TypeLinux",
            "DNS Server" => "TypeDns",
            "Home Assistant" => "TypeHa",
            "Mobile" => "TypeMobile",
            "Camera" => "TypeCamera",
            "Smart TV" => "TypeSmarttv",
            "Media Streamer" => "TypeMedia",
            _ => "MutedTextBrush"
        };
    }
}
