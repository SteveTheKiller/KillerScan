using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Services;
#if !NET48
using Border = KillerFamily.Compat.DrawnBorder;   // the cards draw themselves, which Avalonia's own Border is sealed against
#endif

namespace KillerScan.Controls
{
    public partial class ScanWorkspace
    {
        private static readonly Dictionary<string, string[]> TopologyChoices = new()
        {
            ["Pattern"] = ["Hierarchy", "Radial", "Ring", "Grid"],
            // The stored names of the first two predate the reversed directions, so saved settings still load.
            ["Orientation"] = ["Vertical", "VerticalUp", "Horizontal", "HorizontalLeft"],
            ["NodeScale"] = ["75", "100", "125", "150", "200"],
            ["Font"] = ["Default", "Segoe UI", "Arial", "Consolas", "Tahoma"],
            ["FontSize"] = ["10", "11", "12", "14", "16", "18"],
            ["Links"] = ["On", "Off"],
            // Straight: dotted, card to card, under any card in the way. Curved: solid, bending around them.
            ["LinkStyle"] = ["Straight", "Curved"]
        };
        private readonly Dictionary<string, string> _topologyOptions = new()
        {
            ["Pattern"] = "Hierarchy", ["Orientation"] = "Vertical", ["NodeScale"] = "100",
            ["Font"] = "Default", ["FontSize"] = "11", ["Links"] = "On", ["LinkStyle"] = "Straight"
        };

        private double TopologyScale => double.Parse(_topologyOptions["NodeScale"], CultureInfo.InvariantCulture) / 100;
        private double TopologyFontSize => double.Parse(_topologyOptions["FontSize"], CultureInfo.InvariantCulture);
        // The card text: the topology font size at the Box size, so 200% draws twice as large.
        private double TopologyCardFontSize => TopologyFontSize * TopologyScale;
        private double DefaultTopologyNodeWidth => 126 * TopologyScale;
        private double TopologyNodeWidth => Math.Max(DefaultTopologyNodeWidth, _topologyCardSize.Width);
        // Just the two lines, the outline and the card's air at the Box size: no fixed floor, so a
        // card only grows when the topology font or the Box size does.
        private double DefaultTopologyNodeHeight => Math.Ceiling(TopologyCardFontSize * 2.66 + 5 * TopologyScale + 2);
        private double TopologyNodeHeight => Math.Max(DefaultTopologyNodeHeight, _topologyCardSize.Height);

        /// <summary>The largest card the last build measured. Cards size to their text, so a long
        /// name is wider than the default slot; the layout spaces by this so none overlap or leave
        /// the canvas (RefreshTopology).</summary>
        private Size _topologyCardSize;
        private bool TopologyHorizontal => _topologyOptions["Orientation"].StartsWith("Horizontal", StringComparison.Ordinal);
        // Bottom to top and right to left: the same layout, mirrored along its depth.
        private bool TopologyReversed => _topologyOptions["Orientation"] is "VerticalUp" or "HorizontalLeft";

        private void LoadTopologySettings()
        {
            foreach (string name in TopologyChoices.Keys)
            {
                string? value = App.GetSetting("Topology" + name);
                if (value != null && TopologyChoices[name].Contains(value)) _topologyOptions[name] = value;
            }
            TopologyOrderButton.ContextMenuOpening += (_, _) => PrepareTopologyCard();
            PrepareTopologyCard();
        }

        /// <summary>
        /// The topology card: the four orders as checked tiles on Ctrl+1 to Ctrl+4, the layout choices as
        /// flyout tiles, Links and Reset, then the three picture formats. Built as it opens, so the checks
        /// follow the shortcuts and the captions follow the current language. Customizable: Pattern,
        /// Orientation, Box size, Line style, Links and Reset show; the orders (on their own shortcuts), the
        /// fonts, zoom (Ctrl+Wheel) and the picture formats (also on the Export button) start in the drawer.
        /// </summary>
        internal void PrepareTopologyCard()
        {
            if (TopologyOrderButton.ContextMenu is not ContextMenu menu) return;
            var card = ScanCards.Prepare(menu);
            // The Topology tab's own icon, and no subtitle: the card holds more than the orders.
            card.Items.Add(ScanCards.Header(card, Loc("Str_Topology_Settings"),
                icon: KillerFamily.Controls.CardBuilder.HeaderGlyph("\uF0B9", "PrimaryBrush")));
            var order = new[]
            {
                (TopologyOrder.Role, "Str_Topology_ByRole", "Ctrl+1", ""), (TopologyOrder.Type, "Str_Topology_ByType", "Ctrl+2", ""),
                (TopologyOrder.Ip, "Str_Topology_ByIp", "Ctrl+3", ""), (TopologyOrder.Vendor, "Str_Topology_ByVendor", "Ctrl+4", ""),
            }.Select(o => new KillerFamily.Controls.CardTile(o.Item4, Loc(o.Item2), o.Item3,
                () => { if (_topologyOrder != o.Item1) SetTopologyOrder(o.Item1); })
                { Id = "Order" + o.Item1, Checked = _topologyOrder == o.Item1 }).ToList();

            var layout = new List<KillerFamily.Controls.CardTile>();
            foreach (string name in TopologyChoices.Keys.Where(name => name != "Links"))
            {
                // Pattern and Orientation open a small tile card, one tile per choice with its own picture.
                if (name is "Pattern" or "Orientation" or "LinkStyle")
                {
                    var tiles = TopologyChoices[name].Select(value => new KillerFamily.Controls.CardTile(
                        value switch { "Straight" => "", "Curved" => "", _ => TopologyChoiceGlyph(value) }, Loc("Str_Topology_" + value), null, () => SetTopologyOption(name, value))
                        { Id = name + value, Icon = value switch { "Straight" => "line", "Curved" => "arc-line", "Lanes" => "columns", _ => null },
                          Checked = _topologyOptions[name] == value }).ToList();
                    layout.Add(new KillerFamily.Controls.CardTile(name == "Pattern" ? "" : "", Loc("Str_Topology_" + name), null, null)
                        { Id = name, Icon = name == "Pattern" ? "graph" : null, FlyoutTiles = [tiles] });
                    if (name == "LinkStyle") layout[^1] = layout[^1] with { Glyph = "\uEDA8" };
                    continue;
                }
                int glyph = name switch { "NodeScale" => 0xE799, "FontSize" => 0xE8E9, _ => 0xE8D2 };
                var rows = new List<object>();
                foreach (string value in TopologyChoices[name])
                {
                    var item = new MenuItem { Tag = name + "=" + value, IsCheckable = true, Icon = MenuGlyph.Create(glyph),
                        IsChecked = _topologyOptions.TryGetValue(name, out string? current) && current == value };
                    if (name == "NodeScale") KillerFamily.Controls.CutIcon.SetNamed(item, "resize");
                    if (value == "Default")
                        item.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Str_Topology_" + value);
                    else item.Header = name == "NodeScale" ? value + "%" : value;
                    item.Click += TopologySetting_Click;
                    rows.Add(item);
                }
                layout.Add(ScanCards.Flyout(char.ConvertFromUtf32(glyph), Loc("Str_Topology_" + name), null, rows)
                    with { Id = name, Icon = name == "NodeScale" ? "resize" : null, Mirror = true });
            }
            layout.Add(ScanCards.Flyout("", _topologyZoom.ToString("P0"), "Ctrl+Wheel", TopologyZoomRows()) with { Id = "Zoom", Mirror = true });
            layout.Add(new KillerFamily.Controls.CardTile("", Loc("Str_Topology_Links"), null,
                () => TopologySetting_Click(new MenuItem { Tag = "Links" }, new RoutedEventArgs()))
                { Id = "Links", Checked = _topologyOptions["Links"] == "On" });
            layout.Add(new KillerFamily.Controls.CardTile("\uE777", Loc("Str_Topology_Reset"), null,
                () => TopologyReset_Click(this, new RoutedEventArgs())) { Id = "Reset" });

            // The three picture formats, the same three the export button offers in this view. Each says what it
            // does ("Export to JPG"), never just the format's name.
            var export = new List<KillerFamily.Controls.CardTile>
            {
                new("", Loc("Str_Export_SnapPngAlpha"), "Ctrl+Shift+G", () => ExportSnapshotPngAlpha_Click(this, new RoutedEventArgs())) { Id = "Png" },
                new("", Loc("Str_Export_SnapJpeg"), "Ctrl+Shift+J", () => ExportSnapshotJpeg_Click(this, new RoutedEventArgs())) { Id = "Jpeg" },
                new("", Loc("Str_Export_SnapSvg"), "Ctrl+Alt+H", () => ExportSnapshotSvg_Click(this, new RoutedEventArgs())) { Id = "Svg", Icon = "code" },
            };
            card.Items.Add(ScanCards.Editable(card, "Topology", [],
                ["OrderRole", "OrderType", "OrderIp", "OrderVendor", "Font", "FontSize", "Zoom", "Png", "Jpeg", "Svg"], order, layout, export));
        }

        private static string TopologyChoiceGlyph(string value) => value switch
        {
            "Hierarchy" => "", "Radial" => "", "Ring" => "", "Grid" => "", "Lanes" => "",
            "Vertical" => "", "VerticalUp" => "", "Horizontal" => "", "HorizontalLeft" => "",
            _ => ""
        };

        private void TopologySetting_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem { Tag: string tag }) return;
            if (tag == "Links")
            {
                _topologyOptions["Links"] = _topologyOptions["Links"] == "On" ? "Off" : "On";
                SaveTopologySettings(false);
                return;
            }
            string[] parts = tag.Split('=');
            if (parts.Length == 2) SetTopologyOption(parts[0], parts[1]);
        }

        internal void SetTopologyOption(string name, string value)
        {
            if (!TopologyChoices.TryGetValue(name, out var choices) || !choices.Contains(value)) return;
            _topologyOptions[name] = value;
            SaveTopologySettings(name != "Font");
        }

        private void TopologyReset_Click(object sender, RoutedEventArgs e)
        {
            _topologyOrder = TopologyOrder.Role;
            foreach (string name in TopologyChoices.Keys) _topologyOptions[name] = TopologyChoices[name][0];
            _topologyOptions["NodeScale"] = "100";
            _topologyOptions["FontSize"] = "11";
            SaveTopologySettings(true);
            _topologyViewSet = false;
            FitTopologyToView();
        }

        private void SaveTopologySettings(bool resetPositions)
        {
            if (!DemoData.Enabled)
            {
                foreach (var option in _topologyOptions) App.SetSetting("Topology" + option.Key, option.Value);
                App.SetSetting("TopologyOrder", _topologyOrder.ToString());
            }
            if (resetPositions) _topologyPositions.Clear();
            UpdateTopologyOrderUi();
            RefreshTopology();
        }

        // The card is built as it opens; one open while a shortcut changes a setting is rebuilt in place.
        private void UpdateTopologySettingsUi()
        {
            if (TopologyOrderButton.ContextMenu is { IsOpen: true }) PrepareTopologyCard();
        }

        private void TopologyBackground_RightClick(object sender, MouseButtonEventArgs e)
        {
            DependencyObject? source = e.OriginalSource as DependencyObject;
            // On the pane, not only the canvas: a fitted or panned map leaves pane showing past the canvas's edge.
            while (source != null && source != TopologyScrollViewer)
            {
                if (source is Border { Tag: NetworkDevice } or ScrollBar) return;
                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
            ResultsGrid.UnselectAll();
            UpdateTopologySelectionVisuals();
            TopologyCanvas.Focus();
            UpdateTopologyOrderUi();
            PrepareTopologyCard();
            if (TopologyOrderButton.ContextMenu is not ContextMenu menu) return;
            menu.PlacementTarget = TopologyScrollViewer;
            menu.PlacementRectangle = new Rect(e.GetPosition(TopologyScrollViewer), new Size());
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.RelativePoint;
            menu.IsOpen = true;
            e.Handled = true;
        }
    }
}
