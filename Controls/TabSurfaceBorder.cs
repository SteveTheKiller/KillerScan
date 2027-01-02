using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan.Services;
#if NET48 || WINDOWS
using BorderBase = System.Windows.Controls.Border;
#else
using BorderBase = KillerFamily.Compat.DrawnBorder;   // Avalonia seals its own Border's drawing
#endif

namespace KillerScan.Controls
{
    /// <summary>Joins a selected tab's face to its content as the intervening menu collapses.</summary>
    public class TabSurfaceBorder : BorderBase, IOpenTab, IOnPage, ILiftedTab
    {
        public TabSurfaceBorder()
        {
            _pointer = new TabPointer(this, PointAt);
            this.IsEnabledChanged += (_, _) => PointAt();
            this.SetResourceReference(LooseFillProperty, "RowHoverBrush");
            // The pane's line can move without the tab being laid out again (the pane's margin, the app size), so the
            // foot is measured after every layout pass while the tab is shown.
            Loaded += (_, _) => { LayoutUpdated -= OnLayoutUpdated; LayoutUpdated += OnLayoutUpdated; FindCut(); MeasureFoot(); PlaceRetroTop(); };
            Unloaded += (_, _) => LayoutUpdated -= OnLayoutUpdated;
            this.SetResourceReference(PaperProperty, "CutPaper");
            PaneShade.Follow(this);
        }

        // The theme's CutPaper: whether the open tab is cut from paper (CutTab).
        private static readonly DependencyProperty PaperProperty = DependencyProperty.Register(
            "Paper", typeof(object), typeof(TabSurfaceBorder), new PropertyMetadata(null, (d, _) => { if (d is TabSurfaceBorder tab) { tab.FindCut(); tab.PointAt(); } }));

        // How the tab is cut, or null for one that is closed or that the theme doesn't cut.
        private TabCut? _cut;
        private TabLean? _lean;
        private Point _startBend, _endBend;

        /// <summary>The cut goes by the tab's place, and a tab hears nothing when that changes: the one before it closes, or it is
        /// dragged. So this runs after every layout pass, and does something only when the cut is another one.</summary>
        private void FindCut()
        {
            CornerRadius r = CornerRadius;
            bool open = GetValue(PaperProperty) is true && !RetroBottomEdges && !RetroTopEdges && (r.TopLeft > 0 || r.TopRight > 0)
                        && r.BottomLeft <= 0 && r.BottomRight <= 0 && BorderThickness.Top > 0;
            // It is a piece of what it joins. Its name belongs to the button it is the template of, so the button has the pane's colors.
            KillerFamily.Theming.PaneColors.Follow(TemplatedParent ?? this, open && KillerFamily.Theming.PaneColors.IsPane(InkBrushKey));
            TabCut? cut = open ? CutTab.For(this, !FlareLeft, !FlareRight, level: true) : null;
            TabLean? lean = GetValue(PaperProperty) is true && !RetroBottomEdges && !RetroTopEdges && !KillerFamily.Accessibility.HighContrastResources.GetIsActive(this) ? CutTab.LeanIn(this, open && !double.IsNaN(_pageEdge) ? _pageEdge : double.NaN) : null;
            if (lean is { Open: true })
            {
                if (cut is { } upright) (cut, _startBend, _endBend) = CutTab.Leaning(lean, upright, RenderSize.Width);
                else lean = null;   // the row is laid out for another tab than the one that is open now
            }
            if (Nullable.Equals(cut, _cut) && (lean is null ? _lean is null : lean.Same(_lean))) return;
            _cut = cut;
            _lean = lean;
            UpdateFaceBleed();
            InvalidateArrange();
            InvalidateVisual();
            PointAt();
        }

        // ---- a closed tab under the pointer

        private static readonly DependencyProperty LooseFillProperty = DependencyProperty.Register("LooseFill", typeof(Brush), typeof(TabSurfaceBorder), new PropertyMetadata(null));

        private readonly TabPointer _pointer;
        private bool _loose;
        private TranslateTransform? _carry;

        /// <summary>A closed tab has a loose piece behind its icon and name while the pointer is on it. An open one has none, and one that can't be opened doesn't react.</summary>
        private void PointAt()
        {
            CornerRadius r = CornerRadius;
            bool on = _pointer.Over && this.IsEnabled && _cut is null && GetValue(PaperProperty) is true && !RetroBottomEdges && !RetroTopEdges && r.TopLeft <= 0 && r.TopRight <= 0;
            if (_loose != on)
            {
                _loose = on;
                InvalidateVisual();
            }
            bool up = on && !_pointer.Down;
            CutTab.Lift(this, up, Anim.Length(up || _pointer.Down ? Anim.LiftMs : Anim.LowerMs), Anim.SlideEase);
        }

        void ILiftedTab.PlaceLoose()
        {
            InvalidateVisual();
            double up = CutTab.Raised(this);
            if (up > 0) CutTab.Carry(Child, _carry ??= new TranslateTransform());
            if (_carry is not null) _carry.Y = Flipped() ? up : -up;
        }

        // A strip below its page draws its tabs upside down.
        private bool Flipped()
        {
            if (PresentationSource.FromVisual(this) is not { RootVisual: FrameworkElement root }) return false;
            try
            {
                var there = TransformToVisual(root);
                return there.Transform(new Point(0, 1)).Y < there.Transform(new Point(0, 0)).Y;
            }
            catch (InvalidOperationException) { return false; }   // not in the same tree
        }

        /// <summary>The cut face, from the tab's foot up to its slanted top. With <paramref name="within"/> it ends inside the outline,
        /// so that the ink and the grain on it leave the line as it is. Else it goes to the line's middle, and nothing shows between the two.</summary>
        private Geometry CutFace(TabCut cut, double w, double h, double line, bool within = false)
        {
            // Half a pixel more than the line is thick. A slanted line shares its pixels with what is beside it, and the ink would cover its part.
            double half = within ? line + 0.5 / VisualTreeHelper.GetDpi(this).DpiScaleX : line / 2;
            if (_lean is { Open: true } lean)
            {
                // Down to the page, and straight on over the page's line.
                Point[] around = CutTab.Inside(Around(cut, w), half);
                int last = around.Length - 1;
                (around[0], around[last]) = (new Point(around[0].X, lean.Start[0].Y), new Point(around[last].X, lean.Start[0].Y));
                if (h > lean.Start[0].Y) around = around.Concat(new[] { new Point(around[last].X, h), new Point(around[0].X, h) }).ToArray();
                return CutTab.Shape(around);
            }
            return CutTab.Shape(new Point(half, h), new Point(cut.StartAlong + half, cut.StartDown + half),
                new Point(w + cut.EndAlong - half, cut.EndDown + half), new Point(w - half, h));
        }

        // A leaning open tab from the start of its foot around to the other end.
        private Point[] Around(TabCut cut, double w) => _lean is not { } lean ? new Point[0] : new[]
        {
            lean.Start[0], _startBend, new Point(cut.StartAlong, cut.StartDown), new Point(w + cut.EndAlong, cut.EndDown), _endBend, lean.End[0],
        };

        private void DrawCut(DrawingContext dc, TabCut cut)
        {
            double w = RenderSize.Width, h = RenderSize.Height, line = CutTab.Hairline(this), half = line / 2;
            if (Background != null) dc.DrawGeometry(Background, null, CutFace(cut, w, FaceEnd(h, line), line));
            // A fading outline is all but gone at the foot, so there the page's own edge color runs around the whole tab.
            Brush? edge = BorderBrush is SolidColorBrush ? BorderBrush : DividerBrush ?? BorderBrush;
            if (edge == null) return;
            // The outline ends on the page's line, not in the row that the tab tucks under it.
            double foot = double.IsNaN(_footLine) ? FaceEnd(h, line) : Math.Min(h, OnRow(_footLine));
            // Both sides go on a little below it and are cut off level, because the end of a slanted line is slanted too.
            bool raised = PaneEdge.Raises(this, edge);
            if (_lean is { Open: true } lean)
            {
                Point[] around = Around(cut, w);
                // The sides run on a little past the page's line, where they are cut off level.
                int last = around.Length - 1;
                double more = (raised ? 4 : 1) * line;
                around[0] += (around[0] - around[1]) * (more / (around[0].Y - around[1].Y));
                around[last] += (around[last] - around[last - 1]) * (more / (around[last].Y - around[last - 1].Y));
                _turned = Turned();
                dc.PushClip(new RectangleGeometry(new Rect(around.Min(p => p.X) - 1, -line, around.Max(p => p.X) - around.Min(p => p.X) + 2, foot + line)));
                if (raised) CutTab.DrawLeaning(dc, this, around, PaneEdge.On(this, Background, edge), lean.Amount);
                else dc.DrawGeometry(null, new Pen(edge, line) { LineJoin = PenLineJoin.Bevel }, CutTab.Line(CutTab.Inside(around, half)));
                dc.Pop();
                return;
            }
            double inside = raised ? 0 : half, beyond = foot > 1 ? (raised ? 4 : 1) * line / foot : 0;
            Point start = new(inside, foot), end = new(w - inside, foot), startFar = new(cut.StartAlong + inside, cut.StartDown + inside), endFar = new(w + cut.EndAlong - inside, cut.EndDown + inside);
            start += (start - startFar) * beyond;
            end += (end - endFar) * beyond;
            dc.PushClip(new RectangleGeometry(new Rect(-3 * CutTab.Hang, -line, w + 6 * CutTab.Hang, foot + line)));
            _turned = Turned();
            // As its pane, which it is one piece with. The edge along its foot lies below the clip.
            if (raised) CutTab.DrawEdges(dc, this, new[] { startFar, endFar, end, start }, PaneEdge.On(this, Background, edge), _turned.Flipped);
            else dc.DrawGeometry(null, new Pen(edge, line) { LineJoin = PenLineJoin.Miter }, CutTab.Line(start, startFar, endFar, end));
            dc.Pop();
        }

        // The light comes from the top left whichever way the tab is turned, and nothing draws it again when that changes.
        private (bool Flipped, FlowDirection Flow) _turned;
        private (bool Flipped, FlowDirection Flow) Turned() => (Flipped(), FlowDirection);

        private double _pageEdge = double.NaN;

        /// <summary>The page's shadow (PaneShade) says where the page under this tab begins. A strip that names no FootEdge has its outline end there.</summary>
        void IOnPage.StandsOn(double edge)
        {
            edge = Math.Round(edge, 2);
            if (edge == _pageEdge) return;
            _pageEdge = edge;
            if (_cut is null) return;
            InvalidateArrange();
            InvalidateVisual();
        }

        // Where only the page's shadow knows about the page, the tab covers the page's line and no more: the page's own grain begins
        // right under it, and a row that has both, or neither, would show across the foot. With a FootEdge the strip's shadow may lie
        // under the rest, and the tab covers that too.
        private double FaceEnd(double h, double line) => FootEdge is null && !double.IsNaN(_pageEdge) ? Math.Min(h, OnRow(_pageEdge + line)) : h;

        /// <summary>A height in the tab, moved onto the row of pixels where a page rounds its line to (PickerBorder). At an uneven app size
        /// the tab's own lines would else go on past it for a part of a pixel.</summary>
        private double OnRow(double y)
        {
            if (PresentationSource.FromVisual(this) is not { RootVisual: FrameworkElement root, CompositionTarget: { } target }) return y;
            try
            {
                var there = TransformToVisual(root);
                double pixels = target.TransformToDevice.M22, top = there.Transform(new Point(0, 0)).Y * pixels, one = there.Transform(new Point(0, 1)).Y * pixels - top;
                return Math.Abs(one) < 0.01 ? y : (Math.Floor(top + one * y + 0.5) - top) / one;
            }
            catch (InvalidOperationException) { return y; }   // not in the same tree
        }

        /// <summary>The open tab and its page are one piece, and the page's shadow (PaneShade) runs around both.</summary>
        TabFace? IOpenTab.Face
        {
            get
            {
                CornerRadius r = CornerRadius;
                double w = RenderSize.Width, h = RenderSize.Height, most = Math.Min(h / 2, w / 4);
                bool painted = CutTab.Shows(Background);
                if (_cut is { } leaning && _lean is { Open: true } lean && painted && w > 0 && h > 0)
                    return new TabFace(new Point(lean.Start[0].X, h), new Point(lean.End[0].X, h), new Point(lean.Start[0].X, 0), 0, 0, 0, 0,
                        new TabCut(leaning.StartAlong - lean.Start[0].X, leaning.StartDown, w + leaning.EndAlong - lean.End[0].X, leaning.EndDown), _startBend, _endBend);
                if (_cut is { } cut && painted && w > 0 && h > 0) return new TabFace(new Point(0, h), new Point(w, h), new Point(0, 0), 0, 0, 0, 0, cut);
                bool open = Flares(out _, out _) && painted;
                return !open || !(w > 0) || !(h > 0) ? null : new TabFace(new Point(0, h), new Point(w, h), new Point(0, 0), r.TopLeft, r.TopRight,
                    FlareLeft ? Math.Min(r.TopLeft, most) : 0, FlareRight ? Math.Min(r.TopRight, most) : 0);
            }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (RetroTop) { DrawRetroTopEdges(drawingContext); return; }
            if (_cut is { } cut) { DrawCut(drawingContext, cut); return; }
            // A right-only divider draws on the tab's own last column, as KillerPDF's tabs do.
            if (_lean is { } closed)
            {
                // Nothing, in the shape that takes the clicks, and the line between this tab and the next.
                drawingContext.DrawGeometry(Brushes.Transparent, null, CutTab.Shape(closed.Around));
                if (BorderBrush is { } divider && BorderThickness.Right > 0)
                {
                    double line = CutTab.Hairline(this);
                    Point low = closed.End[0], high = closed.End[closed.End.Length - 1];
                    if (closed.End.Length == 2) drawingContext.DrawGeometry(divider, null, CutTab.Shape(new Point(low.X - line, low.Y), new Point(high.X - line, high.Y), high, low));
                }
            }
            else if (RetroBottomEdges || !DrawRoundedTop(drawingContext)) base.OnRender(drawingContext);
            if (RetroBottomEdges) DrawRetroBottomEdges(drawingContext);
            if (_loose) CutTab.DrawLoose(drawingContext, this, CutTab.Loose(this, level: true, PaneShade.OpenBeside(this)), CutTab.Raised(this), Flipped(), GetValue(LooseFillProperty) as Brush);
        }

        /// <summary>
        /// The active tab: its outline rounds the top corners at CornerRadius and the face inside
        /// rounds them 1px less, so the face nests in the outline. A plain Border works the inner
        /// curve out from each side's thickness, which under the 3px top stripe flattened the
        /// face's corners almost square. False for any other tab, which Border draws as before.
        /// </summary>
        private bool DrawRoundedTop(DrawingContext dc)
        {
            CornerRadius r = CornerRadius;
            Thickness b = BorderThickness;
            if ((r.TopLeft <= 0 && r.TopRight <= 0) || r.BottomLeft > 0 || r.BottomRight > 0 || b.Top <= 0) return false;
            var outer = new Rect(RenderSize);
            if (outer.Width <= b.Left + b.Right || outer.Height <= b.Top + b.Bottom) return false;
            var inner = new Rect(b.Left, b.Top, outer.Width - b.Left - b.Right, outer.Height - b.Top - b.Bottom);
            Geometry outerShape = TopRounded(outer, r.TopLeft, r.TopRight);
            Geometry face = TopRounded(inner, Math.Max(0, r.TopLeft - 1), Math.Max(0, r.TopRight - 1));
            // On a single pane the outline's sides fade out toward the tab's foot, and the pane's
            // own edge only starts below the tab, which left a gap between the two. The pane's
            // edge runs on up the sides beneath the outline, so the accent fades into it.
            // A flaring side stops on the row its curve lands on: past it the side line showed as a stray dot beyond the
            // curve, in the extra row the pane tucks under off 100%.
            // A flaring side ends on the row its curve starts on, and the curve carries the line on from there. Drawn
            // to the tab's last row and painted over below the curve, the side still showed off 100%, a straight line
            // running on down beside the curve (KillerPDF 1.9.8).
            // The width stays as it is: display scaling makes it a fraction, and rounded, the right foot stood beside its side.
            double fw = outer.Width, fh = Math.Round(outer.Height);
            bool curves = BorderBrush != null && b.Left > 0 && b.Right > 0;
            double leftStop = curves && FlareLeft && CurveStart(r.TopLeft, fw, fh) is double ls ? ls : outer.Height;
            double rightStop = curves && FlareRight && CurveStart(r.TopRight, fw, fh) is double rs ? rs : outer.Height;
            if (DividerBrush is Brush edge && BorderBrush is not SolidColorBrush)
            {
                if (b.Left > 0 && leftStop > r.TopLeft) dc.DrawRectangle(edge, null, new Rect(0, r.TopLeft, b.Left, leftStop - r.TopLeft));
                if (b.Right > 0 && rightStop > r.TopRight)
                    dc.DrawRectangle(edge, null, new Rect(outer.Width - b.Right, r.TopRight, b.Right, rightStop - r.TopRight));
            }
            if (BorderBrush != null)
            {
                Geometry outline = new CombinedGeometry(GeometryCombineMode.Exclude, outerShape, face);
                if (leftStop < outer.Height)
                    outline = new CombinedGeometry(GeometryCombineMode.Exclude, outline,
                        new RectangleGeometry(new Rect(-1, leftStop, b.Left + 1, outer.Height - leftStop + 1)));
                if (rightStop < outer.Height)
                    outline = new CombinedGeometry(GeometryCombineMode.Exclude, outline,
                        new RectangleGeometry(new Rect(outer.Width - b.Right, rightStop, b.Right + 1, outer.Height - rightStop + 1)));
                dc.DrawGeometry(BorderBrush, null, outline);
            }
            if (Background != null) dc.DrawGeometry(Background, null, face);
            DrawFlare(dc, outer, b);
            return true;
        }

        /// <summary>
        /// The active tab's foot curves out into the pane's top edge on both sides (KillerPDF #528),
        /// so the outline runs from the tab into the pane's border without a hard corner. The curve is
        /// the top corner turned over, with the same radius (KillerPDF 1.9.8): the
        /// old four-row pixel staircase read as a straight diagonal.
        /// </summary>
        /// <remarks>
        /// The curve lands on the pane's border line (FootEdge), wherever the pane tucks under the strip.
        /// Without FootEdge it lands on the tab's last row. A tab standing on the pane's left or right edge sets FlareLeft
        /// or FlareRight false: there is no top edge to curve into, the curve falls outside the strip
        /// and is clipped, and the face fill would cut into the side line.
        /// </remarks>
        private void DrawFlare(DrawingContext dc, Rect outer, Thickness b)
        {
            double w = outer.Width, h = Math.Round(outer.Height);
            if (BorderBrush is not Brush border || b.Left <= 0 || b.Right <= 0) return;
            // A fading outline (an unfocused pane) is all but gone at the foot, where the pane's own edge runs up the
            // side beneath it, so the curve carries that edge on. A solid ring carries itself.
            Brush edge = BorderBrush is SolidColorBrush ? border : DividerBrush ?? border;
            // The face inside the curve lies outside the tab. A theme's painted face (Trash Polka's ink, ThemeMotif) is
            // clipped to the tab's own rectangle and paints nothing there, so the pane's top line under the next tab
            // showed through and ran on to the tab's side (KillerPDF). Out there the face takes a
            // solid color: the tab's own when it has one or is mid-blend, otherwise the content face it is laid over.
            // An inked face takes the ink's own ground (the color the tab's ink is laid on), not the plain pane color: the
            // pane color is the surface with no ink at all, and on Trash Polka it showed as a flat gray wedge inside each
            // curve, lighter than the inked bar and tab around it (bottom tabs at 125%).
            Brush? outside = Background is SolidColorBrush || (_blend is { } blend && ReferenceEquals(Background, blend.Brush))
                ? Background
                : InkGround() ?? ContentBackground as SolidColorBrush ?? TryFindResource("ContentPaneBrush") as SolidColorBrush ?? Background;
            if (FlareLeft && FootShape(CornerRadius.TopLeft, 0, -1, w, h) is { } left) Foot(left, _shadeLeft);
            if (FlareRight && FootShape(CornerRadius.TopRight, w - 1, 1, w, h) is { } right) Foot(right, _shadeRight);

            void Foot(FootParts f, Color shade)
            {
                // The face runs under the stroke, so the stroke's edge never shows the strip through a seam. Inside the
                // tab (the side column) it is the tab's own face; outside it is the pane color, under the ink and grain
                // that reach out over it from the child (FaceBleed).
                // The side column takes the face down to the tab's last row, over the outline's side, which is solid at
                // the foot and otherwise showed as a dot past the curve where the pane tucks further under.
                // The pane color goes down first as one shape over the side column and beside it. Filled apart, the two met
                // mid-pixel off 100% and the strip showed through the seam: a dark line down the side below the curve's
                // start (KillerPDF 1.9.8). The tab's own face is then laid over the side column.
                Geometry faceArea = new CombinedGeometry(GeometryCombineMode.Exclude, f.Quarter, f.Hole);
                Geometry column = new CombinedGeometry(GeometryCombineMode.Exclude, f.Column, f.Hole);
                if (outside != null)
                    dc.DrawGeometry(outside, null, new GeometryGroup { FillRule = FillRule.Nonzero, Children =
                        { column, new CombinedGeometry(GeometryCombineMode.Intersect, faceArea, f.Beyond), f.Past } });
                if (Background != null) dc.DrawGeometry(Background, null, column);
                dc.DrawGeometry(edge, null, f.Stroke);
                // The strip's shadow (FootShade) lies over the pane's line but under the tab, so the line it lands on
                // reads darker than the curve drawn here: a bright step where they met. The curve
                // takes that shadow on toward its foot, none where it leaves the side and the line's own at the landing.
                if (shade.A > 0)
                {
                    Rect span = f.Quarter.Bounds;
                    var fade = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute,
                        StartPoint = GradientPoint.Px(0, span.Top), EndPoint = GradientPoint.Px(0, Math.Max(span.Top, span.Bottom - Landing(h).Row)) };
                    fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, shade.R, shade.G, shade.B), 0));
                    fade.GradientStops.Add(new GradientStop(shade, 1));
                    fade.Freeze();
                    dc.DrawGeometry(fade, null, f.Stroke);
                }
            }
        }

        /// <summary>The row where a foot's curve leaves the side, or null when the foot draws no curve.</summary>
        private double? CurveStart(double radius, double w, double h)
        {
            double r = Math.Min(radius, Math.Min(h / 2, w / 4));
            return r < 2 ? null : Landing(h).Foot - r;
        }

        /// <summary>One foot's curve: the stroke, the corner box it sits in, and the face beside the tab inside it.</summary>
        private sealed record FootParts(Geometry Quarter, Geometry Hole, Geometry Stroke, Geometry Column, Geometry Beyond, Geometry Past, Geometry Outside);

        /// <summary>
        /// The curve on one side. side: the side column's left x. dir: -1 curves left, 1 curves right. The curve lands
        /// on the pane's edge line where FootEdge says it runs, or on the tab's last row without one.
        /// </summary>
        private FootParts? FootShape(double radius, double side, int dir, double w, double h)
        {
            // The stroke's outer edge takes the top corner's radius and its inner edge one less, the top's own pair,
            // with the face on the far side of the stroke from the arc's center. Where it lands, the stroke is as thick
            // as the pane's line, so the two are one line.
            double r = Math.Min(radius, Math.Min(h / 2, w / 4));
            if (r < 2) return null;
            (double foot, double row) = Landing(h);
            double near = r - 1;
            // The center sits out from the side and up from the landing line, so the stroke is the side column where it
            // leaves and the pane's line where it lands.
            var center = new Point(dir > 0 ? side + 1 + near : side - near, foot - r);
            var box = new Rect(Math.Min(side, center.X), center.Y, Math.Abs(center.X - side) + (dir > 0 ? 0 : 1), foot - center.Y);
            var quarter = new RectangleGeometry(box);
            var hole = new EllipseGeometry(center, near, Math.Max(0, r - row));
            Geometry stroke = new CombinedGeometry(GeometryCombineMode.Intersect, quarter,
                new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(center, r, r), hole));
            // The side column runs on to the tab's last row; beside the tab stops on the landing row.
            var column = new RectangleGeometry(new Rect(side, center.Y, 1, h - center.Y));
            var beyond = new RectangleGeometry(dir > 0
                ? new Rect(side + 1, center.Y, center.X - side - 1, foot - center.Y)
                : new Rect(center.X, center.Y, side - center.X, foot - center.Y));
            // Past the landing, where the pane tucks under the strip, the tab's face runs on to its last row over the
            // pane's line and the strip's shadow. Beside the tab it runs on the same way out to where the curve lands:
            // stopping at the tab's side left the shadow there as a dark stub sticking out of the line over the curve
            // (bottom tabs at 125%).
            var past = new RectangleGeometry(dir > 0
                ? new Rect(side + 1, foot, Math.Max(0, center.X - side - 1), Math.Max(0, h - foot))
                : new Rect(center.X, foot, Math.Max(0, side - center.X), Math.Max(0, h - foot)));
            // Past the stroke: the side column and the stretch beside the tab, which the child's ink and grain cover.
            Geometry outsideStroke = new CombinedGeometry(GeometryCombineMode.Exclude,
                new GeometryGroup { FillRule = FillRule.Nonzero, Children = { beyond, column, past } }, new EllipseGeometry(center, r, r));
            return new FootParts(quarter, hole, stroke, column, beyond, past, outsideStroke);
        }

        public static readonly DependencyProperty FootEdgeProperty = DependencyProperty.Register(
            nameof(FootEdge), typeof(FrameworkElement),typeof(TabSurfaceBorder),
            // It can be set after the last layout pass, and then nothing else would tell a 98SE tab that it stands on a page.
            new FrameworkPropertyMetadata(null, (d, _) => { ((TabSurfaceBorder)d).MeasureFoot(); ((TabSurfaceBorder)d).PlaceRetroTop(); }));
        /// <summary>
        /// The pane whose edge line the foot's curves land on (FilePane.TabFootEdge). Where that line runs is measured, not
        /// worked out: off 100% the pane tucks a stroke further under the strip (DualPane.SetPaneMargin) and the app size is
        /// a zoom with layout rounding off, so the line sits a fraction of a device row from any whole unit. A curve
        /// placed in whole units landed half a row off it, a blocky ear one pixel above the line at each foot
        /// (bottom tabs at 125%).
        /// </summary>
        public FrameworkElement? FootEdge
        {
            get => (FrameworkElement?)GetValue(FootEdgeProperty);
            set => SetValue(FootEdgeProperty, value);
        }

        public static readonly DependencyProperty FootShadeProperty = DependencyProperty.Register(
            nameof(FootShade), typeof(Border), typeof(TabSurfaceBorder),
            new FrameworkPropertyMetadata(null, (d, _) => ((TabSurfaceBorder)d).MeasureFoot()));
        /// <summary>
        /// The strip's shadow (FilePane.TabFootShade), painted over the pane's line and under the tabs. Each foot's curve
        /// takes on what it lays over the line where the curve lands. Its Background and OpacityMask are read as solid or
        /// linear gradient brushes; anything else casts no shade on the curve.
        /// </summary>
        public Border? FootShade
        {
            get => (Border?)GetValue(FootShadeProperty);
            set => SetValue(FootShadeProperty, value);
        }

        // The pane's line in the tab's own units: the far edge (where the curve lands) and its thickness. NaN when unmeasured.
        private double _footLine = double.NaN, _footRow = 1;
        // What FootShade lays over the line where each foot lands. Transparent for none.
        private Color _shadeLeft, _shadeRight;

        /// <summary>Where the curve lands: the measured line, or the tab's last row.</summary>
        private (double Foot, double Row) Landing(double h)
            => double.IsNaN(_footLine) ? (h, 1) : (_footLine, _footRow);

        private void OnLayoutUpdated(object? sender, EventArgs e)
        {
            FindCut();
            MeasureFoot();
            PlaceRetroTop();
            if (_cut is not null && Turned() != _turned) InvalidateVisual();
        }

        /// <summary>Finds the pane's line in the tab's units, and re-lays the tab when it moved.</summary>
        private void MeasureFoot()
        {
            double line = double.NaN, row = 1;
            if (FootEdge is { } pane && Flares(out CornerRadius r, out _) && ActualHeight > 0 && pane.ActualHeight > 0
                && PresentationSource.FromVisual(this) is { RootVisual: { } root, CompositionTarget: { } target }
                && PresentationSource.FromVisual(pane) != null)
            {
                try
                {
                    double h = Math.Round(ActualHeight), ph = pane.ActualHeight;
                    // The tab stands on the side of the pane its foot is nearer; the line is that side's border.
                    bool top = TransformToVisual(pane).Transform(new Point(0, h)).Y < ph / 2;
                    // A plain border or a PickerBorder, which are unrelated types on Linux.
                    Thickness b = pane is BorderBase drawn ? drawn.BorderThickness : pane is Border plain ? plain.BorderThickness : default;
                    double t = top ? b.Top : b.Bottom;
                    GeneralTransform toRoot = pane.TransformToAncestor(root);
                    GeneralTransform toTab = root.TransformToDescendant(this) ?? throw new InvalidOperationException();
                    // The pane draws its line from its outer edge to its stroke's inner edge, each rounded to the nearest
                    // device row (PickerBorder.PaneLineRows): at 125% the edge at 61.25 draws on row 61 and the edge at
                    // 653.75 on row 653, and at 175% app size a stroke from 159.5 to 161.25 fills row 160 alone, not two
                    // rows. The curve lands on that same band, in the tab's own units.
                    double dpi = target.TransformToDevice.M22;
                    if (!(dpi > 0)) throw new InvalidOperationException();
                    double outer = toRoot.Transform(new Point(0, top ? 0 : ph)).Y * dpi;
                    double inward = toRoot.Transform(new Point(0, top ? t : ph - t)).Y * dpi - outer;
                    var (edge, past) = PickerBorder.PaneLineRows(outer, inward);
                    if (past == edge) past = edge + Math.Sign(inward);
                    double Local(double device) => toTab.Transform(new Point(0, device / dpi)).Y;
                    double a = Local(edge), z = Local(past);
                    double far = Math.Max(a, z), near = Math.Min(a, z);
                    // Only a line at the foot counts: a pane edge anywhere else (mid-move, a tab in another strip) leaves
                    // the curve on the tab's last row.
                    double radius = Math.Max(r.TopLeft, r.TopRight);
                    if (t > 0 && far - near > 0 && far > h - radius / 2 && far <= h + 4)
                    {
                        line = far;
                        row = far - near;
                    }
                }
                catch (InvalidOperationException)
                {
                    // Not in the same tree yet, or the tab is squashed flat mid-animation.
                }
            }
            Color shadeLeft = default, shadeRight = default;
            if (!double.IsNaN(line) && FootShade is { } shadow && Flares(out CornerRadius fr, out _))
            {
                double mid = line - row / 2, w = Math.Round(ActualWidth);
                shadeLeft = ShadeAt(shadow, new Point(-fr.TopLeft / 2, mid));
                shadeRight = ShadeAt(shadow, new Point(w + fr.TopRight / 2, mid));
            }
            bool same = double.IsNaN(line) ? double.IsNaN(_footLine)
                : !double.IsNaN(_footLine) && Math.Abs(line - _footLine) < 0.001 && Math.Abs(row - _footRow) < 0.001;
            if (same && shadeLeft == _shadeLeft && shadeRight == _shadeRight) return;
            bool moved = !same;
            _footLine = line;
            _footRow = row;
            _shadeLeft = shadeLeft;
            _shadeRight = shadeRight;
            if (moved && _cut is null) InvalidateArrange();   // a cut tab's face doesn't go by the line
            InvalidateVisual();
        }

        /// <summary>What the shadow lays over the point (in the tab's units): its color, alpha included.</summary>
        private Color ShadeAt(Border shadow, Point local)
        {
            try
            {
                if (!shadow.IsVisible || !(shadow.ActualWidth > 0) || !(shadow.ActualHeight > 0)) return default;
                Point p = TransformToVisual(shadow).Transform(local);
                if (p.X < 0 || p.Y < 0 || p.X > shadow.ActualWidth || p.Y > shadow.ActualHeight) return default;
                var rel = new Point(p.X / shadow.ActualWidth, p.Y / shadow.ActualHeight);
                if (BrushAt(shadow.Background, rel) is not Color fill) return default;
                double mask = shadow.OpacityMask == null ? 1 : BrushAt(shadow.OpacityMask, rel) is Color m ? m.A / 255.0 : 0;
                double alpha = fill.A / 255.0 * mask * shadow.Opacity;
                return alpha <= 0 ? default : Color.FromArgb((byte)Math.Round(Math.Min(1, alpha) * 255), fill.R, fill.G, fill.B);
            }
            catch (InvalidOperationException)
            {
                return default; // Not in the same tree.
            }
        }

        /// <summary>A solid or bounding-box linear gradient brush's color at a point relative to the box, or null.</summary>
        private static Color? BrushAt(Brush? brush, Point rel)
        {
            Color c;
            if (brush is SolidColorBrush solid) c = solid.Color;
            else if (brush is LinearGradientBrush linear && linear.GradientStops.Count > 0
                     && GradientPoint.Ends(linear, out Point start, out Point end))
            {
                Vector run = end - start, along = rel - start;
                double t = run.LengthSquared > 0 ? Math.Max(0, Math.Min(1, (along * run) / run.LengthSquared)) : 0;
                GradientStop? below = null, above = null;
                foreach (GradientStop stop in linear.GradientStops)
                {
                    if (stop.Offset <= t && (below == null || stop.Offset >= below.Offset)) below = stop;
                    if (stop.Offset >= t && (above == null || stop.Offset < above.Offset)) above = stop;
                }
                if (below == null) c = above!.Color;
                else if (above == null || above.Offset <= below.Offset) c = below.Color;
                else
                {
                    double k = (t - below.Offset) / (above.Offset - below.Offset);
                    byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * k);
                    c = Color.FromArgb(Mix(below.Color.A, above.Color.A), Mix(below.Color.R, above.Color.R),
                        Mix(below.Color.G, above.Color.G), Mix(below.Color.B, above.Color.B));
                }
            }
            else return null;
            return Color.FromArgb((byte)Math.Round(c.A * Math.Max(0, Math.Min(1, brush.Opacity))), c.R, c.G, c.B);
        }

#if NET48 || WINDOWS
        private static readonly DependencyPropertyKey FaceBleedPropertyKey = DependencyProperty.RegisterReadOnly(
            nameof(FaceBleed), typeof(Thickness), typeof(TabSurfaceBorder), new PropertyMetadata(new Thickness(0)));
        public static readonly DependencyProperty FaceBleedProperty = FaceBleedPropertyKey.DependencyProperty;
#else
        // Typed, because the tab's template binds to it.
        public static readonly StyledProperty<Thickness> FaceBleedProperty = AvaloniaProperty.Register<TabSurfaceBorder, Thickness>(nameof(FaceBleed));
#endif
        /// <summary>
        /// How far the face's ink and grain reach out past each side, under the foot's curves (negative, for a Margin).
        /// The face beside the tab inside each curve is face too: a solid fill there showed as a flat patch in the middle
        /// of the textured ink and grain around it. The child is clipped to the face plus those two
        /// stretches, so nothing else of it shows.
        /// </summary>
        public Thickness FaceBleed => (Thickness)GetValue(FaceBleedProperty);

        private bool Flares(out CornerRadius r, out Thickness b)
        {
            r = CornerRadius; b = BorderThickness;
            return !RetroBottomEdges && !RetroTopEdges && (r.TopLeft > 0 || r.TopRight > 0) && r.BottomLeft <= 0 && r.BottomRight <= 0
                   && b.Top > 0 && b.Left > 0 && b.Right > 0;
        }

        private void UpdateFaceBleed()
        {
            // A cut tab leans past its own width instead, by Hang at most.
            var bleed = _lean is { Open: true } lean
                ? new Thickness(Math.Floor(Math.Min(-CutTab.Hang, lean.Start.Min(p => p.X))) - 1, 0, -Math.Ceiling(Math.Max(CutTab.Hang, lean.End.Max(p => p.X) - RenderSize.Width)) - 1, 0)
                : _cut is not null ? new Thickness(-CutTab.Hang - 1, 0, -CutTab.Hang - 1, 0)
                : Flares(out CornerRadius r, out _)
                ? new Thickness(FlareLeft && r.TopLeft >= 2 ? -r.TopLeft : 0, 0, FlareRight && r.TopRight >= 2 ? -r.TopRight : 0, 0)
                : new Thickness(0);
#if NET48 || WINDOWS
            if (FaceBleed != bleed) SetValue(FaceBleedPropertyKey, bleed);
#else
            SetValue(FaceBleedProperty, bleed);
#endif
        }

        /// <summary>The solid ground under the tab's ink while a theme motif paints it, or null.</summary>
        private Brush? InkGround()
            => InkBrushKey is { Length: > 0 } key && TryFindResource("ThemeMotif") is true && !SystemParameters.HighContrast
               && !KillerFamily.Accessibility.HighContrastResources.GetIsActive(this)
                ? TryFindResource(key) as SolidColorBrush
                : null;

        public static readonly DependencyProperty InkBrushKeyProperty = DependencyProperty.Register(
            nameof(InkBrushKey), typeof(string), typeof(TabSurfaceBorder),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>The resource key the tab's ink is laid on (FilePane.ActiveTabInkBrush). The foot's curve fills with it.</summary>
        public string? InkBrushKey
        {
            get => (string?)GetValue(InkBrushKeyProperty);
            set => SetValue(InkBrushKeyProperty, value);
        }

        /// <summary>
        /// The foot's curve reaches past the tab into its neighbors. Only the tab's own rectangle takes the pointer, so a
        /// click on the neighbor's close button or title at the foot reaches the neighbor. A cut tab is drawn lower and narrower than
        /// that, and takes the pointer there too: at the top of the screen it would stop above the tab.
        /// </summary>
        protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
        {
            if (_lean is { } lean)
            {
                Point at = hitTestParameters.HitPoint;
                Point[] around = lean.Open && _cut is { } cut ? Around(cut, RenderSize.Width) : lean.Around;
                bool held = CutTab.Holds(around, at);
                // Two tabs draw the edge between them each in its own height, and there is no gap for a click to fall through.
                if (!held && !lean.Open) held = CutTab.Holds(around, at + new Vector(1, 0)) || CutTab.Holds(around, at - new Vector(1, 0));
#if NET48 || WINDOWS
                return held ? new PointHitTestResult(this, at) : null;
#else
                return held ? new HitTestResult(this) : null;
#endif
            }
            if (!new Rect(RenderSize).Contains(hitTestParameters.HitPoint)) return null;
#if NET48 || WINDOWS
            if (_cut is not null && (Background ?? MenuBackground) is not null) return new PointHitTestResult(this, hitTestParameters.HitPoint);
#endif
            return base.HitTestCore(hitTestParameters);
        }

        public static readonly DependencyProperty FlareLeftProperty = DependencyProperty.Register(
            nameof(FlareLeft), typeof(bool), typeof(TabSurfaceBorder),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>Whether the foot curves out on the left. False for a tab on the pane's left edge.</summary>
        public bool FlareLeft
        {
            get => GetValue(FlareLeftProperty) is not false;   // on unless it is turned off
            set => SetValue(FlareLeftProperty, value);
        }

        public static readonly DependencyProperty FlareRightProperty = DependencyProperty.Register(
            nameof(FlareRight), typeof(bool), typeof(TabSurfaceBorder),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>Whether the foot curves out on the right. False for a tab on the pane's right edge.</summary>
        public bool FlareRight
        {
            get => GetValue(FlareRightProperty) is not false;
            set => SetValue(FlareRightProperty, value);
        }

        /// <summary>
        /// The active tab's grain sits in the child and reaches past the padding to cover the
        /// whole face, so it kept square corners over the rounded face. Clipping the child to the
        /// face (in the child's own coordinates) rounds the grain with it; the icon, title and
        /// close button sit inside the padding and are untouched.
        /// </summary>
        protected override Size ArrangeOverride(Size arrangeSize)
        {
            Size arranged = base.ArrangeOverride(arrangeSize);
            if (Child is UIElement child)
            {
                CornerRadius r = CornerRadius;
                Thickness b = BorderThickness, p = Padding;
                bool rounded = !RetroBottomEdges && !RetroTopEdges && (r.TopLeft > 0 || r.TopRight > 0) &&
                               r.BottomLeft <= 0 && r.BottomRight <= 0 && b.Top > 0;
                double w = arranged.Width - b.Left - b.Right, h = arranged.Height - b.Top - b.Bottom;
                if (!(rounded && w > 0 && h > 0))
                {
                    _clipKey = null;
                    child.Clip = null;
                }
                else
                {
                    // The same inputs give the same shape, so keep it and the render pass it
                    // would otherwise invalidate.
                    // A cut tab's shape goes by where the child really is: at 150% the border's one unit is laid out as one and a third.
                    Vector at = _cut is null ? new Vector(b.Left + p.Left, b.Top + p.Top) : VisualTreeHelper.GetOffset(child);
                    var key = (new Rect(-at.X, -at.Y, w, h), Math.Max(0, r.TopLeft - 1), Math.Max(0, r.TopRight - 1),
                        FlareLeft, FlareRight, _cut is null ? _footLine : FaceEnd(arranged.Height, CutTab.Hairline(this)), _footRow, _cut);
                    if (!_clipKey.Equals(key) || child.Clip == null || !ReferenceEquals(child.Clip, _clipShape))
                    {
                        _clipKey = key;
                        // The face, plus the stretch beside the tab inside each foot's curve when the foot flares, which
                        // the ink and grain reach out over (FaceBleed). In the child's own coordinates.
                        Geometry face = TopRounded(key.Item1, key.Item2, key.Item3);
                        double fw = arranged.Width, fh = Math.Round(arranged.Height);
                        if (_cut is { } cut)
                        {
                            face = CutFace(cut, fw, FaceEnd(arranged.Height, CutTab.Hairline(this)), CutTab.Hairline(this), within: true).Clone();
                            face.Transform = new TranslateTransform(-at.X, -at.Y);
                        }
                        else if (Flares(out _, out _))
                        {
                            var shape = new GeometryGroup { FillRule = FillRule.Nonzero };
                            shape.Children.Add(face);
                            var shift = new TranslateTransform(-b.Left - p.Left, -b.Top - p.Top);
                            foreach (var foot in new[]
                                     {
                                         FlareLeft ? FootShape(r.TopLeft, 0, -1, fw, fh) : null,
                                         FlareRight ? FootShape(r.TopRight, fw - 1, 1, fw, fh) : null,
                                     })
                                if (foot != null)
                                {
                                    Geometry placed = foot.Outside.Clone();
                                    placed.Transform = shift;
                                    shape.Children.Add(placed);
                                }
                            shape.Freeze();
                            face = shape;
                        }
                        _clipShape = face;
                        child.Clip = _clipShape;
                    }
                }
            }
            return arranged;
        }

        private (Rect, double, double, bool, bool, double, double, TabCut?)? _clipKey;
        private Geometry? _clipShape;

        private static Geometry TopRounded(Rect rect, double left, double right)
        {
            left = Math.Min(left, Math.Min(rect.Width / 2, rect.Height));
            right = Math.Min(right, Math.Min(rect.Width / 2, rect.Height));
            var shape = new StreamGeometry();
            using (StreamGeometryContext c = shape.Open())
            {
                c.BeginFigure(new Point(rect.Left, rect.Bottom), isFilled: true, isClosed: true);
                c.LineTo(new Point(rect.Left, rect.Top + left), true, false);
                if (left > 0) c.ArcTo(new Point(rect.Left + left, rect.Top), new Size(left, left), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(rect.Right - right, rect.Top), true, false);
                if (right > 0) c.ArcTo(new Point(rect.Right, rect.Top + right), new Size(right, right), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(rect.Right, rect.Bottom), true, false);
            }
            shape.Freeze();
            return shape;
        }

        /// <summary>
        /// 98SE with the tabs below the page. The template's bevel borders are zeroed for this case
        /// (TabPlacement.cs) and the edges are drawn here pixel by pixel, because Win98 cuts a tab's
        /// foot corners on the diagonal and stacked borders cannot. Light comes from the top-left
        /// as everywhere else in Win98: white left edge, #808080 then black on the right and foot,
        /// with the shadow owning both foot corners. No top edge: the tab hangs from the page.
        /// </summary>
        private void DrawRetroBottomEdges(DrawingContext dc)
        {
            int w = (int)Math.Round(RenderSize.Width), h = (int)Math.Round(RenderSize.Height);
            if (w < 6 || h < 4) return;
            // The template flips this border upside down for a bottom strip; draw in screen
            // orientation by flipping back.
            dc.PushTransform(new MatrixTransform(new Matrix(1, 0, 0, -1, 0, h)));
            Brush light = (TryFindResource("BevelLightBrush") as Brush) ?? Brushes.White;
            Brush shadow = (TryFindResource("BevelDarkBrush") as Brush) ?? Brushes.Gray;
            Brush dark = (TryFindResource("BevelOuterDarkBrush") as Brush) ?? Brushes.Black;
            Brush face = (TryFindResource("BackgroundBrush") as Brush) ?? Brushes.Silver;
            void Px(Brush b, int x, int y, int cw = 1, int ch = 1) => dc.DrawRectangle(b, null, new Rect(x, y, cw, ch));

            // The selected tab is part of the page, so it wears the page's face rather than the
            // listing's: the listing keeps its own sunken edge inside the page above it.
            if (UsesContentBackground && TryFindResource("MenuBackgroundBrush") is Brush page)
                Px(page, 0, 0, w, h);

            // Cut corners show the strip behind the tab.
            Px(face, 0, h - 2, 1, 2); Px(face, 1, h - 1);
            Px(face, w - 1, h - 2, 1, 2); Px(face, w - 2, h - 1);
            if (PageEdgeLeft)
            {
                Brush inner = (TryFindResource("BevelInnerLightBrush") as Brush) ?? Brushes.Gainsboro;
                Px(shadow, 0, 0, 1, h - 2);       // the page's gray rule
                Px(light, 1, 0, 1, h - 2);        // its white line
                Px(inner, 2, 0, 1, h - 2);        // its #dfdfdf line
                Px(shadow, 1, h - 2);             // the rule's diagonal into the foot
            }
            else
            {
                Px(light, 0, 0, 1, h - 2);        // left highlight
                Px(light, 1, h - 2);              // its diagonal into the foot
            }
            Px(shadow, w - 2, 0, 1, h - 2);       // right, inner
            Px(dark, w - 1, 0, 1, h - 2);         // right, outer
            Px(shadow, 2, h - 2, w - 4, 1);       // foot, inner
            Px(dark, 2, h - 1, w - 4, 1);         // foot, outer
            Px(dark, w - 2, h - 2);               // the shadow's diagonal
            dc.Pop();
        }

        // Where a 98SE top tab stands on the screen, in pixels: its corner, one of its units, and the top edge of the page.
        private (double X, double Y, double Unit, double PageTop) _retroAt = (0, 0, 1, double.NaN);

        /// <summary>The strip moves with the window's width and the page with the app size, without the tab being laid out
        /// again, so this runs after every layout pass, as MeasureFoot does.</summary>
        private void PlaceRetroTop()
        {
            if (!RetroTop) return;
            (double X, double Y, double Unit, double PageTop) at;
            try
            {
                if (PresentationSource.FromVisual(this) is not { RootVisual: { } root }) return;
                double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
                GeneralTransform toRoot = TransformToVisual(root);
                Point corner = toRoot.Transform(new Point(0, 0)), across = toRoot.Transform(new Point(1, 0));
                // From right to left the tab is mirrored, and its left edge is the one on the right.
                double way = across.X < corner.X ? -1 : 1, top = double.NaN;
                if (FootEdge is { } page && PresentationSource.FromVisual(page) != null)
                    top = Math.Round(page.TransformToAncestor(root).Transform(new Point(0, 0)).Y * dpi, 3);
                at = (Math.Round(corner.X * dpi * way, 3), Math.Round(corner.Y * dpi, 3), Math.Round((across.X - corner.X) * way * dpi, 5), top);
            }
            catch (InvalidOperationException) { return; }   // not in the same tree yet
            if (at.Equals(_retroAt) || !(at.Unit > 0)) return;
            _retroAt = at;
            InvalidateVisual();
        }

        /// <summary>
        /// 98SE with the tabs above the page, as Windows 98 draws its property sheets: raised, white along the left and the
        /// top, #808080 and black down the right, both top corners cut. The face is the tab's own Background. The open tab
        /// reaches two lines past its place on each side, over its neighbors, and where FootEdge names the page it covers
        /// the page's two raised edge lines and runs into it; a closed one ends where the page begins.
        /// </summary>
        /// <remarks>
        /// Everything is drawn on whole pixels in the page's own lines, whatever the display's scale and the app size.
        /// A template with the theme's TabMargin and TabActiveMargin keeps what they say: how low a closed tab stands, and
        /// that the open one stays inside the strip on the side without a negative margin. A template without margins gives
        /// this border the tab's whole place, and the closed tab stands two lines lower by itself.
        /// </remarks>
        private void DrawRetroTopEdges(DrawingContext dc)
        {
            var (x, y, unit, pageTop) = _retroAt;
            // One of the page's edge lines, in pixels.
            double line = Math.Max(1, Math.Round(unit));
            bool open = UsesContentBackground;
            Thickness m = Margin;
            bool whole = m.Left == 0 && m.Right == 0 && m.Top == 0;
            double leftOver = open && (whole || m.Left < 0) ? 2 * line : 0, rightOver = open && (whole || m.Right < 0) ? 2 * line : 0;
            // The place is where the tab would be without its negative margins. A layout that is rounded to whole pixels rounds the margins too.
            static double Place(double edge, double margin) => Math.Round(edge + (Math.Abs(edge - Math.Round(edge)) < 0.01 ? Math.Round(margin) : margin));
            double left = Place(x, -Math.Min(0, m.Left) * unit) - leftOver;
            double right = Place(x + RenderSize.Width * unit, Math.Min(0, m.Right) * unit) + rightOver;
            double end = Math.Round(y + RenderSize.Height * unit), page = Math.Round(pageTop);
            // A page anywhere else (the tab is mid-move, or it stands in another strip) isn't this tab's.
            bool joins = !double.IsNaN(pageTop) && Math.Abs(page - end) <= 6 * line;
            if (!joins) page = end;
            // Without a page to measure, the open tab reaches just over the page's two edge lines.
            if (open && FootEdge is null) { joins = true; page = end - 2 * line; }
            double top = Math.Round(y) + (whole && !open ? 2 * line : 0), foot = joins && open ? page + 2 * line : page;
            if (right - left < 6 * line || page - top < 3 * line) return;
#if NET48 || WINDOWS
            // Snapping would move an edge that is on a whole pixel already by as much as the tab's own edge is off one.
            dc.PushGuidelineSet(NoGuides);
#endif
            void Px(Brush? b, double l, double t, double r, double e)
            {
                if (b != null && r > l && e > t) dc.DrawRectangle(b, null, new Rect((l - x) / unit, (t - y) / unit, (r - l) / unit, (e - t) / unit));
            }
            Brush? face = Background, light = Find("BevelLightBrush"), inner = Find("BevelInnerLightBrush");
            Brush? shadow = Find("BevelDarkBrush"), dark = Find("BevelOuterDarkBrush");

            // The top row loses two pixels at each end and the row under it one, so the strip shows outside the diagonal.
            Px(face, left + 2 * line, top, right - 2 * line, top + line);
            Px(face, left + line, top + line, right - line, top + 2 * line);
            Px(face, left, top + 2 * line, right, foot);
            // The page's own lines aren't on whole pixels at an uneven app size, and what they leave in the last one would show as a line under the tab.
            if (open && joins && FootEdge is not null) Px(face, left + 2 * line, foot, right - 2 * line, Math.Ceiling(Math.Round(pageTop + 2 * unit, 2)));

            Px(light, left + 2 * line, top, right - 2 * line, top + line);              // top, outer
            Px(light, left + line, top + line, left + 2 * line, top + 2 * line);        // left corner
            Px(inner, left + 2 * line, top + line, right - 2 * line, top + 2 * line);   // top, inner
            Px(dark, right - 2 * line, top + line, right - line, top + 2 * line);       // right corner
            Px(light, left, top + 2 * line, left + line, foot);                         // left, outer
            Px(inner, left + line, top + 2 * line, left + 2 * line, foot);              // left, inner
            if (!open || !joins)
            {
                Px(shadow, right - 2 * line, top + 2 * line, right - line, foot);       // right, inner
                Px(dark, right - line, top + 2 * line, right, foot);                    // right, outer
            }
            else
            {
                // The right edge meets the page's two top lines on a stairstep, outer to outer and inner to inner.
                Px(dark, right - line, top + 2 * line, right, page);                    // right, outer
                Px(shadow, right - 2 * line, top + 2 * line, right - line, page + line);// right, inner
                Px(light, right - line, page, right, page + line);                      // page top, outer
                Px(inner, right - 2 * line, page + line, right, page + 2 * line);       // page top, inner
            }
#if NET48 || WINDOWS
            dc.Pop();
#endif
            Brush? Find(string key) => TryFindResource(key) as Brush;
        }

#if NET48 || WINDOWS
        private static readonly GuidelineSet NoGuides = (GuidelineSet)new GuidelineSet().GetAsFrozen();

        public static readonly DependencyProperty RetroBottomEdgesProperty = DependencyProperty.Register(
            nameof(RetroBottomEdges), typeof(bool), typeof(TabSurfaceBorder),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty RetroTopEdgesProperty = DependencyProperty.Register(
            nameof(RetroTopEdges), typeof(bool), typeof(TabSurfaceBorder),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));
#else
        // Typed, because the tab's template binds to it.
        public static readonly StyledProperty<bool> RetroBottomEdgesProperty = AvaloniaProperty.Register<TabSurfaceBorder, bool>(nameof(RetroBottomEdges));
        public static readonly StyledProperty<bool> RetroTopEdgesProperty = AvaloniaProperty.Register<TabSurfaceBorder, bool>(nameof(RetroTopEdges));
        static TabSurfaceBorder() => AffectsRender<TabSurfaceBorder>(RetroBottomEdgesProperty, RetroTopEdgesProperty);
#endif
        /// <summary>
        /// 98SE's tab above the page, with both top corners cut (the theme's TabRetroTopEdges). The template then has no
        /// bevel borders of its own. RetroBottomEdges wins where a strip sets both.
        /// </summary>
        public bool RetroTopEdges
        {
            get => GetValue(RetroTopEdgesProperty) is true;
            set => SetValue(RetroTopEdgesProperty, value);
        }

        private bool RetroTop => RetroTopEdges && !RetroBottomEdges;

        public bool RetroBottomEdges
        {
            get => GetValue(RetroBottomEdgesProperty) is true;
            set => SetValue(RetroBottomEdgesProperty, value);
        }

        /// <summary>
        /// 98SE bottom strip: the selected tab stands on the page's left edge, so its left side is the
        /// page's own border (#808080 rule, white, #dfdfdf) carried straight down rather than a fresh
        /// white highlight that jogs the edge one column out. From KillerPDF's tab.
        /// </summary>
        public static readonly DependencyProperty PageEdgeLeftProperty = DependencyProperty.Register(
            nameof(PageEdgeLeft), typeof(bool), typeof(TabSurfaceBorder),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public bool PageEdgeLeft
        {
            get => GetValue(PageEdgeLeftProperty) is true;
            set => SetValue(PageEdgeLeftProperty, value);
        }

        public static readonly DependencyProperty DividerBrushProperty = DependencyProperty.Register(
            nameof(DividerBrush), typeof(Brush), typeof(TabSurfaceBorder), new PropertyMetadata(null, RefreshDivider));
        private static readonly DependencyPropertyKey FadedDividerBrushPropertyKey = DependencyProperty.RegisterReadOnly(
            nameof(FadedDividerBrush), typeof(Brush), typeof(TabSurfaceBorder), new PropertyMetadata(null));
        public static readonly DependencyProperty FadedDividerBrushProperty = FadedDividerBrushPropertyKey.DependencyProperty;
        public Brush? FadedDividerBrush => (Brush?)GetValue(FadedDividerBrushProperty);
        public Brush? DividerBrush
        {
            get => (Brush?)GetValue(DividerBrushProperty);
            set => SetValue(DividerBrushProperty, value);
        }

        private static void RefreshDivider(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            var border = (TabSurfaceBorder)sender;
            Brush? brush = border.DividerBrush;
            if (brush is SolidColorBrush solid)
            {
                var color = solid.Color;
                var fade = new LinearGradientBrush { StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(0, 1) };
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 0));
                fade.GradientStops.Add(new GradientStop(color, 0.75));
                fade.Freeze();
                brush = fade;
            }
            border.SetValue(FadedDividerBrushPropertyKey, brush);
        }

        public static readonly DependencyProperty MenuBackgroundProperty = DependencyProperty.Register(
            nameof(MenuBackground), typeof(Brush), typeof(TabSurfaceBorder),
            new PropertyMetadata(Brushes.Transparent, Refresh));
        public static readonly DependencyProperty ContentBackgroundProperty = DependencyProperty.Register(
            nameof(ContentBackground), typeof(Brush), typeof(TabSurfaceBorder),
            new PropertyMetadata(null, Refresh));
        public static readonly DependencyProperty BlendProgressProperty = DependencyProperty.Register(
            nameof(BlendProgress), typeof(double), typeof(TabSurfaceBorder),
            new PropertyMetadata(0.0, Refresh));
        private static readonly DependencyPropertyKey UsesContentBackgroundPropertyKey = DependencyProperty.RegisterReadOnly(
            nameof(UsesContentBackground), typeof(bool), typeof(TabSurfaceBorder), new PropertyMetadata(false));
        public static readonly DependencyProperty UsesContentBackgroundProperty = UsesContentBackgroundPropertyKey.DependencyProperty;
        public bool UsesContentBackground => GetValue(UsesContentBackgroundProperty) is true;

        public Brush MenuBackground
        {
            get => GetValue(MenuBackgroundProperty) as Brush ?? Brushes.Transparent;
            set => SetValue(MenuBackgroundProperty, value);
        }

        public Brush? ContentBackground
        {
            get => (Brush?)GetValue(ContentBackgroundProperty);
            set => SetValue(ContentBackgroundProperty, value);
        }

        public double BlendProgress
        {
            get => GetValue(BlendProgressProperty) is double progress ? progress : 0;
            set => SetValue(BlendProgressProperty, value);
        }

        private static void Refresh(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            var border = (TabSurfaceBorder)sender;
            Brush menu = border.MenuBackground;
            Brush? content = border.ContentBackground;
            double progress = Math.Max(0, Math.Min(1, border.BlendProgress));
            border.SetValue(UsesContentBackgroundPropertyKey,
                content != null && (progress >= 0.5 || ReferenceEquals(menu, content)));
            if (content == null || progress == 0) { border.Background = menu; return; }
            if (progress == 1) { border.Background = content; return; }

            // Composite brushes rather than animating shared theme resources. This also keeps
            // gradient brushes intact, and leaves the tab's border, grain and children alone.
            // One graph per pair of brushes: an animation frame only moves the overlay's opacity.
            if (border._blend is { } kept && ReferenceEquals(kept.Menu, menu) && ReferenceEquals(kept.Content, content))
            {
                kept.Overlay.Opacity = progress;
                if (!ReferenceEquals(border.Background, kept.Brush)) border.Background = kept.Brush;
                return;
            }
            // A field with film grain in its brush (GrainTexture) would show one speck stretched over the tab here, so
            // the fade runs to the field's color and the tab takes the brush itself at the end.
            static Brush Flat(Brush b) => b is ImageBrush && GrainTexture.PlainColor(b) is Color c ? new SolidColorBrush(c) : b;
            var area = new RectangleGeometry(new Rect(0, 0, 1, 1));
            var overlay = new DrawingGroup { Opacity = progress };
            overlay.Children.Add(new GeometryDrawing { Brush = Flat(content), Geometry = area });
            var layers = new DrawingGroup();
            layers.Children.Add(new GeometryDrawing { Brush = Flat(menu), Geometry = area });
            layers.Children.Add(overlay);
            // Freezing this drawing would recursively freeze its borrowed theme brushes.
            var brush = new DrawingBrush(layers);
            border._blend = new Blend(menu, content, overlay, brush);
            border.Background = brush;
        }

        /// <summary>
        /// A tab is never a motif surface of its own: tabInk inside it carries the active tab's ink, and an inactive tab
        /// is see-through. ThemeMotif marks any element that loads painting the plain menu brush as a popup surface
        /// (OnPopupContentLoaded), and an active tab that reloads while its face is that brush (a drag between slots, a
        /// pane rebuilt) got marked. The popup piece then repainted over every Background the tab set, so it stayed a
        /// flat gray face with a stray piece of ink behind the icon, wherever it moved, until it was closed. Undo the mark
        /// and put the tab's own face back.
        /// </summary>
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == CornerRadiusProperty || e.Property == InkBrushKeyProperty || e.Property == BorderThicknessProperty || e.Property == FlareLeftProperty
                || e.Property == FlareRightProperty || e.Property == RetroBottomEdgesProperty || e.Property == RetroTopEdgesProperty)
            {
                UpdateFaceBleed();
                FindCut();
                PointAt();
            }
            if (e.Property == RetroTopEdgesProperty) PlaceRetroTop();
            if (e.Property != ThemeMotif.PartProperty || e.NewValue is not MotifPart part || part == MotifPart.None) return;
            ClearValue(ThemeMotif.PartProperty);
            ClearValue(ThemeMotif.BaseBrushProperty);
            _blend = null;
            Refresh(this, e);
        }

        private sealed class Blend
        {
            public readonly Brush Menu, Content;
            public readonly DrawingGroup Overlay;
            public readonly DrawingBrush Brush;
            public Blend(Brush menu, Brush content, DrawingGroup overlay, DrawingBrush brush)
            { Menu = menu; Content = content; Overlay = overlay; Brush = brush; }
        }

        private Blend? _blend;
    }

    /// <summary>What a tab's shadow needs. The page's <see cref="PaneShade"/> draws it.</summary>
    public static class TabShade
    {
        /// <summary>How far the shadow reaches. A strip that cuts off what is outside it leaves this much free at both ends.</summary>
        public const int Reach = PaneShade.Reach;
    }
}
