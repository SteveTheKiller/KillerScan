using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Services;
#if !NET48
using Border = KillerFamily.Compat.DrawnBorder;   // the cards draw themselves, which Avalonia's own Border is sealed against
#endif

namespace KillerScan.Controls
{
    /// <summary>
    /// A topology box. Device boxes take keyboard focus and appear to screen readers as list
    /// items named after their device, with the same selection as the device table.
    /// </summary>
    /// <summary>
    /// A topology card drawn as a smoked rounded rectangle: corners as round as a view tab's
    /// (TabCornerRadius, 8px; Steve 2026-11-29, not fully round ends), a face of TopologyNodeBrush the
    /// pane shows faintly through, with a soft sheen across its top half. The outline is one
    /// PaneBorderBrush line all the way round, the same as a view tab's, and the bottom edge is lit
    /// 2px in the device type's colour, fading out toward both sides, like the tab's foot. There is
    /// no strip along the top (Steve 2026-11-29: remove the top strip only, keep the bottom one).
    /// A selected card lights its bottom strip in the accent instead. A theme with square corners
    /// (TabCornerRadius 0, 98SE) gets a solid square card with the same outline and strip.
    /// BorderBrush holds the outline colour and StripBrush the strip's, which the SVG export reads.
    /// </summary>
    internal sealed class TopologyNode : Border
    {
        internal ScanWorkspace Owner { get; }
        /// <summary>The resource key of the device type's colour, which lights the bottom strip.</summary>
        internal string AccentKey { get; set; } = "PrimaryBrush";
        /// <summary>The bottom strip's plain colour: the type's, or the accent while selected.</summary>
        internal Brush? StripBrush { get; private set; }
        private bool _selected;
        private bool _round = true;

        // Extra room inside each round end, so the longer line clears the curve.
        private const double PillInset = 5;
        // The face's opacity: enough to read as glass over the pane and the links, never enough
        // to muddy the text.
        private const byte SmokeAlpha = 0xD8;

        internal TopologyNode(ScanWorkspace owner)
        {
            Owner = owner;
            SnapsToDevicePixels = true;
            BorderThickness = new Thickness(1);
            Padding = new Thickness(PillInset, 1, PillInset, 1);
            Loaded += (_, _) => { Services.ThemeManager.ThemeChanged += RefreshRing; RefreshRing(); };
            Unloaded += (_, _) => Services.ThemeManager.ThemeChanged -= RefreshRing;
        }

        internal bool Selected
        {
            get => _selected;
            set { if (_selected == value) return; _selected = value; RefreshRing(); }
        }

        /// <summary>
        /// The card's corner radius: a view tab's top corner, never more than half the card's height,
        /// and 0 on a square-cornered theme. Read when the card draws, since a theme can change under a
        /// card without rebuilding it. The padding stays the same either way, so the card's pinned size
        /// and its links never move.
        /// </summary>
        internal double Corner(double height) =>
            Math.Min(height / 2, TryFindResource("TabCornerRadius") is CornerRadius cr ? cr.TopLeft : 8);

        /// <summary>True while the card has round corners; false on a square-cornered theme.</summary>
        internal bool IsPill => Corner(double.MaxValue) > 0;

        internal void RefreshRing()
        {
            BorderBrush = TryFindResource("PaneBorderBrush") as Brush;
            StripBrush = TryFindResource(_selected ? "PrimaryBrush" : AccentKey) as Brush;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (w <= 2 || h <= 2) return;
            double r = Corner(h);
            _round = r > 0;
            var outer = new Rect(0, 0, w, h);
            var line = new Rect(0.5, 0.5, w - 1, h - 1);

            if (Background is SolidColorBrush face)
            {
                var c = face.Color;
                var smoke = new SolidColorBrush(_round ? Color.FromArgb((byte)(c.A * SmokeAlpha / 255), c.R, c.G, c.B) : c);
                smoke.Freeze();
                dc.DrawRoundedRectangle(smoke, null, outer, r, r);
                if (_round)
                {
                    var sheen = new LinearGradientBrush { StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(0, 1) };
                    sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF), 0));
                    sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.55));
                    sheen.Freeze();
                    dc.DrawRoundedRectangle(sheen, null, outer, r, r);
                }
            }
            else if (Background != null)
                dc.DrawRoundedRectangle(Background, null, outer, r, r);

            // One 1px outline all the way round, the pane border the view tabs wear.
            if (BorderBrush is Brush rim)
            {
                double lr = Math.Max(0, r - 0.5);
                dc.DrawRoundedRectangle(null, new Pen(rim, 1), line, lr, lr);
            }
            // The bottom strip: 2px over the outline's bottom row and the one above it, on whole pixels,
            // fading out toward both sides and clipped to the card's corners. Nothing along the top.
            if (EndsBrush(StripBrush) is Brush strip)
            {
                dc.PushClip(new RectangleGeometry(outer, r, r));
                dc.DrawLine(new Pen(strip, 2), new Point(0, h - 1), new Point(w, h - 1));
                dc.Pop();
            }
        }

        /// <summary>The strip colour, full across the middle and fading out toward both sides.</summary>
        internal static Brush? EndsBrush(Brush? brush)
        {
            if (brush is not SolidColorBrush solid) return brush;
            var c = solid.Color;
            var clear = Color.FromArgb(0, c.R, c.G, c.B);
            var ends = new LinearGradientBrush { StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(1, 0) };
            ends.GradientStops.Add(new GradientStop(clear, 0));
            ends.GradientStops.Add(new GradientStop(c, 0.3));
            ends.GradientStops.Add(new GradientStop(c, 0.7));
            ends.GradientStops.Add(new GradientStop(clear, 1));
            ends.Freeze();
            return ends;
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new TopologyNodePeer(this);
    }

    internal sealed class TopologyNodePeer(TopologyNode node) : FrameworkElementAutomationPeer(node), ISelectionItemProvider
    {
        private NetworkDevice? Device => node.Tag as NetworkDevice;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;
        protected override string GetClassNameCore() => "TopologyNode";
        protected override bool IsKeyboardFocusableCore() => Device != null;
        protected override string GetNameCore() => AutomationProperties.GetName(node);
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.SelectionItem && Device != null ? this : base.GetPattern(patternInterface);

        public bool IsSelected => Device != null && node.Owner.IsTopologySelected(Device);
        public IRawElementProviderSimple? SelectionContainer => null;
        public void Select() { if (Device != null) node.Owner.SelectTopologyDevice(Device, only: true); }
        public void AddToSelection() { if (Device != null && !IsSelected) node.Owner.SelectTopologyDevice(Device, only: false); }
        public void RemoveFromSelection() { if (Device != null && IsSelected) node.Owner.SelectTopologyDevice(Device, only: false); }
    }

    public partial class ScanWorkspace
    {
        /// <summary>Lets tests press modifier keys without a physical keyboard.</summary>
        internal static ModifierKeys? KeyboardModifiersOverride { get; set; }
        private static ModifierKeys CurrentModifiers => KeyboardModifiersOverride ?? Keyboard.Modifiers;

        /// <summary>The device whose node had keyboard focus, so a rebuild can give it back.</summary>
        private string? _topologyFocusIp;

        internal bool IsTopologySelected(NetworkDevice device) => ResultsGrid.SelectedItems.Contains(device);

        /// <summary>Selects one device alone, or toggles it in the selection, as Space and Ctrl+Space do.</summary>
        internal void SelectTopologyDevice(NetworkDevice device, bool only)
        {
            if (only)
            {
                ResultsGrid.SelectedItems.Clear();
                ResultsGrid.SelectedItems.Add(device);
            }
            else if (ResultsGrid.SelectedItems.Contains(device)) ResultsGrid.SelectedItems.Remove(device);
            else ResultsGrid.SelectedItems.Add(device);
            ResultsGrid.CurrentItem = device;
            UpdateTopologySelectionVisuals();
        }

        private void MakeTopologyNodeKeyboardReady(Border border, string title, string detail)
        {
            AutomationProperties.SetName(border, string.IsNullOrWhiteSpace(detail) ? title : title + ", " + detail);
            if (border.Tag is not NetworkDevice device) return;
            border.Focusable = true;
            border.KeyDown += TopologyNode_KeyDown;
            border.GotKeyboardFocus += (_, _) =>
            {
                _topologyFocusIp = device.IpAddress;
                UpdateTopologyTabStop();
            };
        }

        /// <summary>
        /// The diagram is one Tab stop, like a list: only the device last focused (or the first
        /// one) takes Tab, the arrow keys move between devices, and the next Tab leaves the
        /// diagram instead of visiting every device on the way out.
        /// </summary>
        private void UpdateTopologyTabStop()
        {
            var nodes = TopologyCanvas.Children.OfType<Border>().Where(b => b.Tag is NetworkDevice).ToList();
            var current = nodes.FirstOrDefault(b => b.Tag is NetworkDevice device && device.IpAddress == _topologyFocusIp) ?? nodes.FirstOrDefault();
            foreach (var node in nodes) KeyboardNavigation.SetIsTabStop(node, node == current);
        }

        private void TopologyNode_KeyDown(object? sender, KeyEventArgs e)
        {
            if (sender is not Border { Tag: NetworkDevice device } border) return;
            var modifiers = CurrentModifiers;
            Vector direction = e.Key switch
            {
                Key.Left => new Vector(-1, 0), Key.Right => new Vector(1, 0),
                Key.Up => new Vector(0, -1), Key.Down => new Vector(0, 1),
                _ => default
            };
            if (e.Key == Key.Space && (modifiers == ModifierKeys.None || modifiers == ModifierKeys.Control))
            {
                SelectTopologyDevice(device, only: modifiers == ModifierKeys.None);
                e.Handled = true;
            }
            else if (direction != default && modifiers == ModifierKeys.Shift)
            {
                // The keyboard version of dragging: moves this node and remembers where it is.
                _topologyDragStarts.Clear();
                _topologyDragStarts[border] = new Point(Canvas.GetLeft(border), Canvas.GetTop(border));
                MoveTopologyNodes(direction * 10 * TopologyScale);
                _topologyDragStarts.Clear();
                e.Handled = true;
            }
            else if (direction != default && modifiers is ModifierKeys.None or ModifierKeys.Control)
            {
                // As in a list: an arrow moves and selects, so Enter, F2 and the other device
                // actions apply to the device that has focus. Ctrl+arrow moves without changing
                // the selection, for building one with Ctrl+Space.
                if (NearestTopologyNode(border, direction) is { Tag: NetworkDevice nextDevice } next)
                {
                    next.Focus();
                    if (modifiers == ModifierKeys.None) SelectTopologyDevice(nextDevice, only: true);
                }
                e.Handled = true;
            }
        }

        /// <summary>
        /// The device node closest in a direction: it must lie mostly that way, and sideways
        /// distance counts double so focus moves along a row or column before jumping across.
        /// </summary>
        private Border? NearestTopologyNode(Border from, Vector direction)
        {
            Point Center(Border b) => new(Canvas.GetLeft(b) + b.Width / 2, Canvas.GetTop(b) + b.Height / 2);
            var origin = Center(from);
            return TopologyCanvas.Children.OfType<Border>()
                .Where(b => b != from && b.Tag is NetworkDevice)
                .Select(b => (Node: b, Offset: Center(b) - origin))
                .Select(c => (c.Node, Along: c.Offset.X * direction.X + c.Offset.Y * direction.Y,
                    Across: Math.Abs(c.Offset.X * direction.Y - c.Offset.Y * direction.X)))
                .Where(c => c.Along > 0 && c.Along >= c.Across)
                .OrderBy(c => c.Along + 2 * c.Across)
                .Select(c => c.Node)
                .FirstOrDefault();
        }

        /// <summary>After a rebuild, gives keyboard focus back to the node that had it.</summary>
        private void RestoreTopologyFocus(bool hadFocus)
        {
            UpdateTopologyTabStop();
            if (!hadFocus || _topologyFocusIp == null) return;
            TopologyCanvas.Children.OfType<Border>()
                .FirstOrDefault(b => b.Tag is NetworkDevice d && d.IpAddress == _topologyFocusIp)?.Focus();
        }
    }
}
