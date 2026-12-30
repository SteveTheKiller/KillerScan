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
    /// A topology card, cut from paper like every other piece (CutFace.cs): a solid face of TopologyNodeBrush with a
    /// soft sheen across its top half, one PaneBorderBrush line all the way round, and the bottom edge lit
    /// 2px in the device type's colour. A picked card has the selection's fill and words and keeps its type's
    /// colour, and the card with the keyboard has a frame. A card that is no device can't be picked, so it has the
    /// film grain, as every piece has that can't be clicked.
    /// In 98SE and in a Windows contrast theme it is a square card: the strip fades out toward both sides, and
    /// takes the accent while the card is picked.
    /// BorderBrush holds the outline colour and StripBrush the strip's, which the SVG export reads.
    /// </summary>
    internal sealed class TopologyNode : Border
    {
        internal ScanWorkspace Owner { get; }
        /// <summary>The resource key of the device type's colour, which lights the bottom strip.</summary>
        internal string AccentKey { get; set; } = "PrimaryBrush";
        /// <summary>The bottom strip's plain colour: the type's, or on a square card the accent while selected.</summary>
        internal Brush? StripBrush { get; private set; }
        private bool _selected, _pointed, _cut;
        private int _shape;
        private string? _words;

        // Room at each end of the longer line.
        private const double PillInset = 5;

        private static readonly DependencyProperty TileProperty = DependencyProperty.Register(
            "Tile", typeof(object), typeof(TopologyNode), new PropertyMetadata(null, (d, _) => (d as TopologyNode)?.InvalidateVisual()));
        private static readonly DependencyProperty GrainProperty = DependencyProperty.Register(
            "Grain", typeof(object), typeof(TopologyNode), new PropertyMetadata(null, (d, _) => (d as TopologyNode)?.InvalidateVisual()));

        internal TopologyNode(ScanWorkspace owner)
        {
            Owner = owner;
            SnapsToDevicePixels = true;
            BorderThickness = new Thickness(1);
            Padding = new Thickness(PillInset, 1, PillInset, 1);
            Loaded += (_, _) => { Services.ThemeManager.ThemeChanged += RefreshRing; RefreshRing(); };
            Unloaded += (_, _) => Services.ThemeManager.ThemeChanged -= RefreshRing;
            this.GotKeyboardFocus += (_, _) => InvalidateVisual();
            this.LostKeyboardFocus += (_, _) => InvalidateVisual();
        }

        internal bool Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                if (!_cut) { RefreshRing(); return; }
                ColorWords();   // a cut card keeps its line and its strip, and hundreds can be picked at once
                InvalidateVisual();
            }
        }

        /// <summary>The pointer is on the card.</summary>
        internal bool Pointed
        {
            get => _pointed;
            set
            {
                if (_pointed == value) return;
                _pointed = value;
                this.SetResourceReference(BackgroundProperty, value ? "TopologyNodeHoverBrush" : "TopologyNodeBrush");
                ColorWords();
                InvalidateVisual();
            }
        }

        /// <summary>Which of the kit's cuts the card has (ScanWorkspace.CutTopologyCards).</summary>
        internal int Shape
        {
            get => _shape;
            set { if (_shape == value) return; _shape = value; InvalidateVisual(); }
        }

        /// <summary>For a card that can't be clicked.</summary>
        internal void ShowGrain()
        {
            this.SetResourceReference(TileProperty, "GrainTileBrush");
            this.SetResourceReference(GrainProperty, "GrainOpacity");
        }

        /// <summary>The card's four corners, clockwise from the top left, or null while it is a square card. The piece covers the
        /// whole box and reaches a little past it, so the box and its links stay as they are.</summary>
        internal Point[]? Piece(double width, double height) =>
            _cut ? CutFace.Corners(_shape, width, height, false, false, grows: true) : null;

        /// <summary>The strip along the foot of a cut card, 2 units high between its two slanted sides.</summary>
        internal static Point[] Foot(Point[] piece)
        {
            Point Up(Point foot, Point head) => foot + (head - foot) * (2 / Math.Max(2, foot.Y - head.Y));
            return [Up(piece[3], piece[0]), Up(piece[2], piece[1]), piece[2], piece[3]];
        }

        /// <summary>The fill of a cut card now: the selection's while it is picked.</summary>
        internal Brush? Fill => _cut && _selected ? TryFindResource("SelectionBg") as Brush : Background;

        internal void RefreshRing()
        {
            _cut = TryFindResource("CutPaper") is true;
            BorderBrush = TryFindResource("PaneBorderBrush") as Brush;
            StripBrush = TryFindResource(_selected && !_cut ? "PrimaryBrush" : AccentKey) as Brush;
#if NET48
            if (_cut) FocusVisualStyle = null;   // it draws its own frame
            else ClearValue(FocusVisualStyleProperty);
#else
            KillerFamily.Compat.Wpf.SetNoRing(this, _cut);
#endif
            ColorWords();
            InvalidateVisual();
        }

        // The hover fill is navy on 98SE and a colour on some other themes, so the words move with it. A theme that hovers with a
        // subtle tint has one brush for both.
        private void ColorWords()
        {
            string key = _cut && _selected ? "SelectionFg" : _pointed ? "TopologyNodeHoverTextBrush" : "TopologyNodeTextBrush";
            if (key == _words || Child is not StackPanel stack) return;
            _words = key;
            foreach (var block in stack.Children.OfType<TextBlock>()) block.SetResourceReference(TextBlock.ForegroundProperty, key);
            // The address is a little fainter than the name, but not on the selection's color, where it would be hard to read.
            if (_cut && stack.Children.Count > 1) stack.Children[1].Opacity = _selected ? 1 : DetailOpacity;
        }

        /// <summary>How strong the second line is.</summary>
        internal const double DetailOpacity = 0.78;

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (w <= 2 || h <= 2) return;
            if (Piece(w, h) is { } corners) DrawCut(dc, corners);
            else DrawSquare(dc, w, h);
        }

        private void DrawCut(DrawingContext dc, Point[] corners)
        {
            Geometry piece = CutTab.Shape(corners);
            if (Fill is Brush fill) dc.DrawGeometry(fill, null, piece);
            if (_selected && _pointed && TryFindResource("OnHoverTintBrush") is Brush tint) dc.DrawGeometry(tint, null, piece);
            if (!_selected) dc.DrawGeometry(Sheen, null, piece);
            if (GetValue(TileProperty) is Brush tile && GetValue(GrainProperty) is double strength and > 0)
            {
                dc.PushOpacity(strength);
                dc.DrawGeometry(tile, null, piece);
                dc.Pop();
            }
            if (BorderBrush is Brush rim) Frame(dc, corners, rim, 1);
            // Two units thick on screen on a map that is zoomed out, too.
            if (this.IsKeyboardFocused && TryFindResource(_selected ? "SelectionFg" : "PrimaryBrush") is Brush frame)
                Frame(dc, corners, frame, 2 / Math.Min(1, Owner.TopologyZoom));
            if (StripBrush is Brush strip) dc.DrawGeometry(strip, null, CutTab.Shape(Foot(corners)));
        }

        private static void Frame(DrawingContext dc, Point[] corners, Brush brush, double thick) =>
            dc.DrawGeometry(null, new Pen(brush, thick) { LineJoin = PenLineJoin.Miter }, CutTab.Shape(CutFace.Inside(corners, thick / 2)));

        internal static readonly Brush Sheen = MakeSheen();
        private static Brush MakeSheen()
        {
            var sheen = new LinearGradientBrush { StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(0, 1) };
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF), 0));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.55));
            sheen.Freeze();
            return sheen;
        }

        private void DrawSquare(DrawingContext dc, double w, double h)
        {
            if (Background != null) dc.DrawRectangle(Background, null, new Rect(0, 0, w, h));
            // One 1px outline all the way round, the pane border the view tabs wear.
            if (BorderBrush is Brush rim) dc.DrawRectangle(null, new Pen(rim, 1), new Rect(0.5, 0.5, w - 1, h - 1));
            // The bottom strip: 2px over the outline's bottom row and the one above it, on whole pixels. Nothing along the top.
            if (EndsBrush(StripBrush) is Brush strip) dc.DrawLine(new Pen(strip, 2), new Point(0, h - 1), new Point(w, h - 1));
        }

        /// <summary>98SE's strip: the colour full across the middle and fading out toward both sides.</summary>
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
