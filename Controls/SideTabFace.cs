#nullable enable
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
#if NET48 || WINDOWS
using BorderBase = System.Windows.Controls.Border;
#else
using BorderBase = KillerFamily.Compat.DrawnBorder;   // Avalonia seals its own Border's drawing
#endif

namespace KillerScan.Controls
{
    /// <summary>
    /// The family's side tab: a document tab that stands down the left of its page and joins it on the right
    /// (KillerShell 1.8.1's App Settings is the reference). The open tab is the page's own face, grain and ink, cut from
    /// paper on the left (CutTab) and open on the right. In a Windows contrast theme it is rounded instead, with a curve
    /// above and below carrying its outline into the page's left line. Closed tabs are see-through with a divider above that fades out to the left, and
    /// have a loose piece under the pointer that rises by a pixel. 98SE draws a raised Windows 98 tab.
    /// It only draws. Put it first in the template of whatever is clicked, a RadioButton, a ListBoxItem or a Button,
    /// with the icon and title over it, and let the host run over the page's left line: 1px, or 2px on 98SE.
    /// <see cref="Mark"/> tells a column of hosts which one is open. The page squares its top left corner while a tab
    /// level with its top is open, as it does for a first tab along the top.
    /// </summary>
    public sealed class SideTabFace : Grid, IOpenTab, ILiftedTab
    {
        private const FrameworkPropertyMetadataOptions Inherit = FrameworkPropertyMetadataOptions.Inherits;

        /// <summary>The page behind this tab is showing. Set on the host; the face inside reads it.</summary>
        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.RegisterAttached(
            "IsOpen", typeof(bool), typeof(SideTabFace), new FrameworkPropertyMetadata(false, Inherit, OnChanged));
        public static bool GetIsOpen(DependencyObject host) => host.GetValue(IsOpenProperty) is true;
        public static void SetIsOpen(DependencyObject host, bool value) => host.SetValue(IsOpenProperty, value);

        /// <summary>The tab stands level with the page's top, so there is no line above it to curve into.</summary>
        public static readonly DependencyProperty AtTopProperty = DependencyProperty.RegisterAttached(
            "AtTop", typeof(bool), typeof(SideTabFace), new FrameworkPropertyMetadata(false, Inherit, OnChanged));
        public static bool GetAtTop(DependencyObject host) => host.GetValue(AtTopProperty) is true;
        public static void SetAtTop(DependencyObject host, bool value) => host.SetValue(AtTopProperty, value);

        /// <summary>A closed tab shows the divider between it and the closed tab above.</summary>
        public static readonly DependencyProperty HasDividerProperty = DependencyProperty.RegisterAttached(
            "HasDivider", typeof(bool), typeof(SideTabFace), new FrameworkPropertyMetadata(false, Inherit, OnChanged));
        public static bool GetHasDivider(DependencyObject host) => host.GetValue(HasDividerProperty) is true;
        public static void SetHasDivider(DependencyObject host, bool value) => host.SetValue(HasDividerProperty, value);

        /// <summary>The pointer is over the host.</summary>
        public static readonly DependencyProperty IsHotProperty = DependencyProperty.Register(
            nameof(IsHot), typeof(bool), typeof(SideTabFace), new PropertyMetadata(false, OnChanged));
        public bool IsHot { get => GetValue(IsHotProperty) is true; set => SetValue(IsHotProperty, value); }

        // 98SE alone shows its Windows 98 edges, through the same theme value the top tabs read.
        private static readonly DependencyProperty RetroProperty = DependencyProperty.Register(
            "Retro", typeof(Visibility), typeof(SideTabFace), new PropertyMetadata(Visibility.Collapsed, OnChanged));

        // The top tab's corner, worn on the left.
        private static readonly DependencyProperty TopTabCornerProperty = DependencyProperty.Register(
            "TopTabCorner", typeof(CornerRadius), typeof(SideTabFace), new PropertyMetadata(new CornerRadius(8, 8, 0, 0), OnChanged));

        private readonly Border _divider, _line;
        private readonly Grid _face = new(), _topEar, _bottomEar, _retroTab, _retroFoot;
        private readonly List<Border> _rounded = [];
        private readonly Border[] _joints = [PageInk(), Grain()];
        private readonly Border _retroFace, _retroJoint;
        private readonly Rectangle _retroInner, _retroOuter;

        public SideTabFace()
        {
            IsHitTestVisible = false;

            _divider = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 1, 0), OpacityMask = Fade((0, 0), (0.75, 1)) };
            _divider.SetResourceReference(Border.BackgroundProperty, "PaneBorderBrush");
            Children.Add(_divider);

            // The open tab's face: the page's ink and grain, then its outline over them.
            _rounded.Add(PageInk());
            _rounded.Add(Grain());
            var outline = new Border { BorderThickness = new Thickness(1, 1, 0, 1) };
            outline.SetResourceReference(Border.BorderBrushProperty, "PaneBorderBrush");
            _rounded.Add(outline);
            foreach (var layer in _rounded) _face.Children.Add(layer);
            // At sizes such as 125% the tab can end a pixel short of the page's left line, so the face reaches one unit
            // into the page, inside the outline and beside the curves.
            foreach (var joint in _joints)
            {
                (joint.Width, joint.HorizontalAlignment) = (2, HorizontalAlignment.Right);
                _face.Children.Add(joint);
            }
            Children.Add(_face);

            // The curves above and below, from the tab's outline into the page's left line. Each box is the corner
            // beside the tab, with the page's face inside the curve.
            _topEar = Ear("M9,0 L9,9 L0,9 A9,9 0 0 0 9,0 Z", "M0,8.5 A8.5,8.5 0 0 0 8.5,0", VerticalAlignment.Top, new Thickness(0, -8, 0, 0));
            _bottomEar = Ear("M9,9 L9,0 L0,0 A9,9 0 0 1 9,9 Z", "M0,0.5 A8.5,8.5 0 0 1 8.5,9", VerticalAlignment.Bottom, new Thickness(0, 0, 0, -8));
            Children.Add(_topEar);
            Children.Add(_bottomEar);

            // The Windows 98 tab, the top tab's edge turned on its side line by line: light on the top and left, dark
            // along the bottom, open to the page on the right. The open one is the page's face, a little bigger, over
            // the page's two left rows, and its foot puts back what belongs below it.
            _retroTab = new Grid();
            _retroFace = new Border { Margin = new Thickness(1, 1, 0, 1) };
            _retroTab.Children.Add(_retroFace);
            Row(VerticalAlignment.Top, new Thickness(2, 0, 0, 0), "BevelLightBrush");
            Row(VerticalAlignment.Top, new Thickness(2, 1, 0, 0), "BevelInnerLightBrush");
            Dot(VerticalAlignment.Top, new Thickness(1, 1, 0, 0), "BevelLightBrush");
            Column(new Thickness(0, 2, 0, 2), "BevelLightBrush");
            Column(new Thickness(1, 2, 0, 2), "BevelInnerLightBrush");
            Dot(VerticalAlignment.Bottom, new Thickness(1, 0, 0, 1), "BevelOuterDarkBrush");
            _retroInner = Row(VerticalAlignment.Bottom, default, "BevelDarkBrush");
            _retroOuter = Row(VerticalAlignment.Bottom, default, "BevelOuterDarkBrush");
            _retroFoot = new Grid { Width = 2, Height = 2, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            _retroFoot.Children.Add(Line("BevelLightBrush", 1, 1, HorizontalAlignment.Left, VerticalAlignment.Bottom, default));
            _retroFoot.Children.Add(Line("BevelInnerLightBrush", 1, double.NaN, HorizontalAlignment.Right, VerticalAlignment.Stretch, default));
            // The same reach into the page as above, for the sizes where the tab ends a pixel short.
            _retroJoint = new Border { Width = 2, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 2, -1, 2) };
            _retroJoint.SetResourceReference(Border.BackgroundProperty, "ContentPaneBrush");
            _retroTab.Children.Add(_retroJoint);
            _retroTab.Children.Add(_retroFoot);
            Children.Add(_retroTab);

            // The fading line runs the tab's width, as the top tab's does, just inside its bottom outline.
            _line = new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 8, 1), OpacityMask = Fade((0, 0), (0.3, 1), (0.7, 1), (1, 0)) };
            Children.Add(_line);

            // The tab cut from paper (CutTab), turned on its side: the outer edge slants, and the upper and lower one lean. The
            // paper is larger than the tab all around, and the shape is its clip.
            foreach (var layer in new[] { PageInk(), Grain() })
            {
                layer.Margin = new Thickness(-1, -CutTab.Hang - 2, -2, -CutTab.Hang - 2);
                _cutPaper.Children.Add(layer);
            }
            _cutTab.Children.Add(_cutPaper);
            _cutTab.Children.Add(_cutEdges = new EdgeFace(this));
            Children.Add(_cutTab);
            // Behind the icon and name of a closed tab while the pointer is on it.
            _loose = new LooseFace(this) { Visibility = Visibility.Collapsed };
            Children.Add(_loose);
            _pointer = new TabPointer(this, Refresh);
            this.IsEnabledChanged += (_, _) => Refresh();
            SizeChanged += (_, _) => ShapeCut();
            // The cut goes by the tab's place in the column, and a tab hears nothing when that changes.
            Loaded += (_, _) => { LayoutUpdated -= OnLayoutUpdated; LayoutUpdated += OnLayoutUpdated; Refresh(); };
            Unloaded += (_, _) => LayoutUpdated -= OnLayoutUpdated;

            SetResourceReference(PaperProperty, "CutPaper");
            SetResourceReference(RetroProperty, "RetroTabJoinVisibility");
            SetResourceReference(TopTabCornerProperty, "TabCornerRadius");
            PaneShade.Follow(this);
            Refresh();
        }

        /// <summary>
        /// Marks a column of tabs, top to bottom. The tab under the open one drops its divider, which the open tab's
        /// outline replaces. <paramref name="atTop"/> is true when the first tab is
        /// level with the page's top.
        /// </summary>
        public static void Mark(IReadOnlyList<UIElement> tabs, UIElement? open, bool atTop)
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                bool isOpen = open != null && ReferenceEquals(tabs[i], open);
                SetIsOpen(tabs[i], isOpen);
                KillerFamily.Theming.PaneColors.Follow(tabs[i], isOpen);
                SetAtTop(tabs[i], atTop && i == 0);
                SetHasDivider(tabs[i], i > 0 && !ReferenceEquals(tabs[i - 1], open));
            }
        }

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as SideTabFace)?.Refresh();

        // The theme's CutPaper: whether the open tab is cut from paper.
        private static readonly DependencyProperty PaperProperty = DependencyProperty.Register(
            "Paper", typeof(object), typeof(SideTabFace), new PropertyMetadata(null, OnChanged));

        private readonly Grid _cutTab = new(), _cutPaper = new();
        private readonly EdgeFace? _cutEdges;
        private TabCut? _cut;
        private (double, double, double, TabCut?) _shaped;

        private bool Paper => GetValue(PaperProperty) is true && GetValue(RetroProperty) is not Visibility.Visible;

        private TabCut? CutNow() => GetIsOpen(this) && Paper ? CutTab.For(this, GetAtTop(this), false, level: false) : null;

        private readonly LooseFace? _loose;
        private readonly TabPointer? _pointer;
        private TranslateTransform? _carry;

        // The icon and the name lie over this face in the tab's template, and they go up with the piece.
        void ILiftedTab.PlaceLoose()
        {
            _loose?.InvalidateVisual();
            double up = CutTab.Raised(this);
            if (up > 0 && VisualTreeHelper.GetParent(this) is Panel panel)
                foreach (UIElement part in panel.Children) if (!ReferenceEquals(part, this)) CutTab.Carry(part, _carry ??= new TranslateTransform());
            if (_carry is not null) _carry.Y = -up;
        }

        private sealed class LooseFace : BorderBase
        {
            private static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(LooseFace), new PropertyMetadata(null, Redraw));
            private static void Redraw(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as LooseFace)?.InvalidateVisual();
            private readonly SideTabFace _tab;

            public LooseFace(SideTabFace tab)
            {
                _tab = tab;
                this.SetResourceReference(FillProperty, "RowHoverBrush");
            }

            protected override void OnRender(DrawingContext drawingContext) =>
                CutTab.DrawLoose(drawingContext, this, CutTab.Loose(_tab, level: false, PaneShade.OpenBeside(_tab)), CutTab.Raised(_tab), false, GetValue(FillProperty) as Brush);
        }

        // The raised edges of the open tab, which is one piece with its page: light on the top and the left, dark along the bottom and on
        // the right, and none where the page is.
        private sealed class EdgeFace : BorderBase
        {
            private static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(EdgeFace), new PropertyMetadata(null, Redraw));
            private static void Redraw(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as EdgeFace)?.InvalidateVisual();
            private readonly SideTabFace _tab;
            private FlowDirection _flow;

            public EdgeFace(SideTabFace tab)
            {
                _tab = tab;
                this.SetResourceReference(FillProperty, "ContentPaneBrush");
            }

            // Nothing draws it again when the window turns around.
            internal void Turn() { if (FlowDirection != _flow) InvalidateVisual(); }

            protected override void OnRender(DrawingContext drawingContext)
            {
                _flow = FlowDirection;
                double w = _tab.ActualWidth, h = _tab.ActualHeight;
                if (_tab._cut is not { } cut || !(w > 0) || !(h > 0)) return;
                CutTab.DrawEdges(drawingContext, this, new[] { new Point(cut.StartDown, cut.StartAlong), new Point(w, 0), new Point(w, h), new Point(cut.EndDown, h + cut.EndAlong) },
                    PaneEdge.On(this, GetValue(FillProperty) as Brush, TryFindResource("PaneBorderBrush") as Brush), openRight: true);
            }
        }

        private void OnLayoutUpdated(object? sender, System.EventArgs e)
        {
            if (!System.Nullable.Equals(CutNow(), _cut)) Refresh();
            if (_cut is not null) _cutEdges?.Turn();
        }

        private void ShapeCut()
        {
            double w = this.ActualWidth, h = this.ActualHeight, line = CutTab.Hairline(this), half = line / 2;
            if (_cut is not { } cut || !(w > 0) || !(h > 0) || _shaped.Equals((w, h, line, _cut))) return;
            _shaped = (w, h, line, _cut);
            Point upper = new(cut.StartDown + half, cut.StartAlong + half), lower = new(cut.EndDown + half, h + cut.EndAlong - half);
            // At sizes such as 125% the tab can end a pixel short of the page's left line, so its face reaches one unit into the page.
            _cutPaper.Clip = CutTab.Shape(new Point(w + 1, line), new Point(w, line), upper, lower, new Point(w, h - line), new Point(w + 1, h - line));
            _cutEdges?.InvalidateVisual();
        }

        /// <summary>The open tab and its page are one piece, and the page's shadow (PaneShade) runs around both.</summary>
        TabFace? IOpenTab.Face
        {
            get
            {
                double w = this.ActualWidth, h = this.ActualHeight, corner = GetValue(TopTabCornerProperty) is CornerRadius radius ? radius.TopLeft : 0;
                bool open = GetIsOpen(this) && GetValue(RetroProperty) is not Visibility.Visible && w > 0 && h > 0;
                return !open ? null
                    : _cut is { } cut ? new TabFace(new Point(w, 0), new Point(w, h), new Point(0, 0), 0, 0, 0, 0, cut)
                    : new TabFace(new Point(w, 0), new Point(w, h), new Point(0, 0), corner, corner, GetAtTop(this) ? 0 : 8, 8);
            }
        }

        private void Refresh()
        {
            if (_line is null) return;   // a value arrived while the parts were still being built
            _cut = CutNow();
            bool open = GetIsOpen(this), atTop = GetAtTop(this), retro = GetValue(RetroProperty) is Visibility.Visible, round = open && !retro && _cut is null;
            double corner =GetValue(TopTabCornerProperty) is CornerRadius radius ? radius.TopLeft : 0;
            foreach (var layer in _rounded) layer.CornerRadius = new CornerRadius(corner, 0, 0, corner);
            // Five units up and down is where a curve has left the page's line.
            foreach (var joint in _joints) joint.Margin = new Thickness(0, atTop ? 1 : -5, -1, -5);

            Show(_divider, !open && !retro && GetHasDivider(this));
            Show(_face, round);
            Show(_cutTab, _cut is not null);
            ShapeCut();
            // The Windows 98 tab spreads over its neighbors. The others stay in order, so the shadow of the open one
            // lies under the icon and title of the tab below it.
            Stand();
            Show(_topEar, round && !atTop);
            Show(_bottomEar, round);
            // No line for the focus: a click gives the tab the focus too, and the keyboard has the focus ring.
            Show(_line, !retro && (open || IsHot));
            _line.SetResourceReference(Border.BackgroundProperty, open ? "TabFootLineBrush" : "TabHoverLineBrush");
            if (_loose is not null)
            {
                bool loose = IsHot && !open && Paper && this.IsEnabled, down = _pointer is { Down: true };
                Show(_loose, loose);
                CutTab.Lift(this, loose && !down, Anim.Length(loose || down ? Anim.LiftMs : Anim.LowerMs), Anim.SlideEase);
            }

            Show(_retroTab, retro);
            Show(_retroFoot, open);
            Show(_retroJoint, open);
            _retroFace.SetResourceReference(Border.BackgroundProperty, open ? "ContentPaneBrush" : "TabInactiveBrush");
            // Open, it stands 2px wider and spreads over its neighbors; the first tab stays level with the page's top.
            _retroTab.Margin = !open ? new Thickness(3, 0, 2, 0) : new Thickness(1, atTop ? 0 : -2, 0, -1);
            _retroInner.Margin = new Thickness(2, 0, open ? 1 : 0, 1);
            _retroOuter.Margin = new Thickness(2, 0, open ? 2 : 0, 0);
        }

        // A new theme goes through a list's rows in the order they are drawn in. Changing that order meanwhile makes it skip
        // the row after the open one, which then keeps the old theme's colors. So the order changes once that is over.
        private void Stand()
        {
            if (TemplatedParent is not UIElement host || Panel.GetZIndex(host) == Over()) return;
            Dispatcher.BeginInvoke(new System.Action(() => Panel.SetZIndex(host, Over())), System.Windows.Threading.DispatcherPriority.Loaded);
            int Over() => GetIsOpen(this) && GetValue(RetroProperty) is Visibility.Visible ? 1 : 0;
        }

        private static void Show(UIElement part, bool shown) => part.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;

        private static Border PageInk()
        {
            var ink = new Border();
            ink.SetResourceReference(Border.BackgroundProperty, "ContentPaneBrush");
            ThemeMotif.SetBaseBrush(ink, "ContentPaneBrush");
            ThemeMotif.SetPart(ink, MotifPart.Window);
            return ink;
        }

        private static Border Grain()
        {
            var grain = new Border();
            grain.SetResourceReference(Border.BackgroundProperty, "GrainTileBrush");
            grain.SetResourceReference(OpacityProperty, "GrainOpacity");
            return grain;
        }

        private static Grid Ear(string corner, string curve, VerticalAlignment side, Thickness margin)
        {
            var ear = new Grid { Width = 9, Height = 9, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = side, Margin = margin, Clip = Geometry.Parse(corner) };
            ear.Children.Add(PageInk());
            ear.Children.Add(Grain());
            var stroke = new System.Windows.Shapes.Path { Data = Geometry.Parse(curve), StrokeThickness = 1 };
            stroke.SetResourceReference(Shape.StrokeProperty, "PaneBorderBrush");
            ear.Children.Add(stroke);
            return ear;
        }

        private Rectangle Row(VerticalAlignment side, Thickness margin, string brush) =>
            Add(Line(brush, double.NaN, 1, HorizontalAlignment.Stretch, side, margin));

        private Rectangle Column(Thickness margin, string brush) =>
            Add(Line(brush, 1, double.NaN, HorizontalAlignment.Left, VerticalAlignment.Stretch, margin));

        private Rectangle Dot(VerticalAlignment side, Thickness margin, string brush) =>
            Add(Line(brush, 1, 1, HorizontalAlignment.Left, side, margin));

        private Rectangle Add(Rectangle line)
        {
            _retroTab.Children.Add(line);
            return line;
        }

        private static Rectangle Line(string brush, double width, double height, HorizontalAlignment across, VerticalAlignment down, Thickness margin)
        {
            var line = new Rectangle { Width = width, Height = height, HorizontalAlignment = across, VerticalAlignment = down, Margin = margin };
            line.SetResourceReference(Shape.FillProperty, brush);
            return line;
        }

        private static LinearGradientBrush Fade(params (double Offset, double Opacity)[] stops)
        {
            var fade = new LinearGradientBrush { StartPoint = Services.GradientPoint.At(0, 0), EndPoint = Services.GradientPoint.At(1, 0) };
            foreach (var (offset, opacity) in stops)
                fade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(opacity * 255), 0, 0, 0), offset));
            fade.Freeze();
            return fade;
        }
    }
}
