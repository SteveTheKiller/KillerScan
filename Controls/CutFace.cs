#nullable enable
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KillerFamily.Theming;
using KillerScan.Services;
#if NET48 || WINDOWS
using BorderBase = System.Windows.Controls.Border;
#else
using BorderBase = KillerFamily.Compat.DrawnBorder;   // Avalonia seals its own Border's drawing
#endif

namespace KillerScan.Controls
{
    /// <summary>
    /// The face of a button, a row or a field, cut from paper by hand like the open tab (CutTab.cs): four straight edges, none of them quite level.
    /// It takes the place of the rounded Border in a button's template and is used like one:
    /// <code>&lt;kui:CutFace x:Name="Bd" Background="{TemplateBinding Background}" CornerRadius="{DynamicResource ControlCornerRadius}"/&gt;</code>
    /// Every layer of one template that fills the button is a CutFace, so the hover tint has the same shape.
    /// <para>What can be clicked is one clean color or gradient. While its control is disabled the piece has the film grain over its
    /// fill, which it draws itself, so a template has no grain layer of its own.</para>
    /// In 98SE and in a Windows contrast theme (the theme's CutPaper key is false) it is a Border and nothing else.
    /// <para>The drawn piece covers the button's box and reaches a little past it, by 2 at most. The box itself, what it takes
    /// up in a layout and where it can be clicked, stays as it is. Which of the five cuts it has goes by the button's name in the
    /// code, so it is the same in every state, in every language, and when a button beside it goes.</para>
    /// <para>Buttons that belong together, such as the two halves of a split button, stand in one panel and carry the same
    /// <see cref="SplitProperty"/> name. They are cut as one piece with a slanted slit of even width between them. When one of them is
    /// hidden, what is left is a whole piece again.</para>
    /// <para><see cref="Lifted"/> raises the whole button by one pixel, words and icon included. A template sets it on its main face
    /// only: true under the pointer and while the button is on, false while it is pressed and when it is off, in that order. No button
    /// has a shadow.</para>
    /// <para>A piece that is up has a thin light edge at the top and the left and a dark one at the bottom and the right (CutTab.DrawEdges),
    /// and so has one filled with SelectionBg while it is down. Neither has them while it is pressed or can't be clicked.</para>
    /// </summary>
    public class CutFace : BorderBase, KillerFamily.Accessibility.ICutPiece
    {
        Point[]? KillerFamily.Accessibility.ICutPiece.Piece(double inset) => IsCut ? Inside(Corners(), inset) : null;
        bool KillerFamily.Accessibility.ICutPiece.IsTile => Grows;

        public CutFace()
        {
            this.SetResourceReference(PaperProperty, "CutPaper");
            this.SetResourceReference(SelectionProperty, "SelectionBg");
            this.SetResourceReference(ArtworkProperty, "OutlinedButtons");
            this.SetResourceReference(TileProperty, "GrainTileBrush");
            this.SetResourceReference(GrainProperty, "GrainOpacity");
            this.IsEnabledChanged += (_, _) => InvalidateVisual();
            // A part of a split button hears nothing when the part beside it changes its size or goes.
            Loaded += (_, _) => { Whole(); LayoutUpdated -= OnLayoutUpdated; if (SplitName() is not null) LayoutUpdated += OnLayoutUpdated; };
            Unloaded += (_, _) => LayoutUpdated -= OnLayoutUpdated;
        }

        // ---- what a template says ------------------------------------------------------------------------------------

        /// <summary>The button is up.</summary>
        public static readonly DependencyProperty LiftedProperty = DependencyProperty.Register(
            nameof(Lifted), typeof(bool), typeof(CutFace), new PropertyMetadata(false, (d, _) => (d as CutFace)?.LiftedChanged()));
        private protected virtual void LiftedChanged() => Move();
        public bool Lifted { get => GetValue(LiftedProperty) is true; set => SetValue(LiftedProperty, value); }

        /// <summary>The fill of the cut piece where it isn't the Background, which 98SE and a contrast theme go on using.</summary>
        public static readonly DependencyProperty CutFillProperty = DependencyProperty.Register(
            nameof(CutFill), typeof(Brush), typeof(CutFace), new PropertyMetadata(null, Redraw));
        public Brush? CutFill { get => GetValue(CutFillProperty) as Brush; set => SetValue(CutFillProperty, value); }

        private protected virtual Brush? Fill => CutFill ?? Background;

        /// <summary>A tint over the cut piece's fill: a button that is on, under the pointer or pressed.</summary>
        public static readonly DependencyProperty TintProperty = DependencyProperty.Register(
            nameof(Tint), typeof(Brush), typeof(CutFace), new PropertyMetadata(null, Redraw));
        public Brush? Tint { get => GetValue(TintProperty) as Brush; set => SetValue(TintProperty, value); }

        /// <summary>The outline is for 98SE, a contrast theme and Trash Polka, whose buttons have a thin line. A cut piece has none.</summary>
        public static readonly DependencyProperty NoLineProperty = DependencyProperty.Register(
            nameof(NoLine), typeof(bool), typeof(CutFace), new PropertyMetadata(false, Redraw));
        public bool NoLine { get => GetValue(NoLineProperty) is true; set => SetValue(NoLineProperty, value); }

        /// <summary>A row of a list, with another right above and below it: its slants lie inside the row, so it covers no other row
        /// and the top one isn't trimmed by the list.</summary>
        public static readonly DependencyProperty InRowsProperty = DependencyProperty.Register(
            nameof(InRows), typeof(bool), typeof(CutFace), new PropertyMetadata(false, Redraw));
        public bool InRows { get => GetValue(InRowsProperty) is true; set => SetValue(InRowsProperty, value); }

        /// <summary>One of a grid of tiles that stand right against each other: the whole piece lies inside its box, and inside the room its
        /// line takes, so two that are filled stay two pieces.</summary>
        public static readonly DependencyProperty ApartProperty = DependencyProperty.Register(
            nameof(Apart), typeof(bool), typeof(CutFace), new PropertyMetadata(false, Redraw));
        public bool Apart { get => GetValue(ApartProperty) is true; set => SetValue(ApartProperty, value); }

        /// <summary>A card or a tile with a picture on it: its edges slant more the larger it is, or it would look square. Once an edge is
        /// longer than 150 it is a large card (<see cref="Card"/>), some of whose long edges have a turn. Up to the size of a button with
        /// a word it is cut as any other.</summary>
        public static readonly DependencyProperty GrowsProperty = DependencyProperty.Register(
            nameof(Grows), typeof(bool), typeof(CutFace), new PropertyMetadata(false, Redraw));
        public bool Grows { get => GetValue(GrowsProperty) is true; set => SetValue(GrowsProperty, value); }

        /// <summary>A piece whose color is what it offers, as in the theme picker: it has the raised edges at rest too, inside the ring of the
        /// one that is picked.</summary>
        public static readonly DependencyProperty StandsProperty = DependencyProperty.Register(
            nameof(Stands), typeof(bool), typeof(CutFace), new PropertyMetadata(false, Redraw));
        public bool Stands { get => GetValue(StandsProperty) is true; set => SetValue(StandsProperty, value); }

        /// <summary>The lift is one step, with no animation. For a button on a surface that is drawn as a whole each time.</summary>
        public static readonly DependencyProperty AtOnceProperty = DependencyProperty.Register(
            nameof(AtOnce), typeof(bool), typeof(CutFace), new PropertyMetadata(false));
        public bool AtOnce { get => GetValue(AtOnceProperty) is true; set => SetValue(AtOnceProperty, value); }

        /// <summary>For the list of an open dropdown: the field it hangs from. The two share the slanted edge between them, so they
        /// read as one sheet, and the field's line lies on that edge. The list's box begins one unit inside the field's.</summary>
        public static readonly DependencyProperty JoinedProperty = DependencyProperty.Register(
            nameof(Joined), typeof(object), typeof(CutFace), new PropertyMetadata(null, Redraw));
        public object? Joined { get => GetValue(JoinedProperty); set => SetValue(JoinedProperty, value); }

        /// <summary>On a card's tile (CardQuickButton), whose Tag is its caption: it is on, and has the selection's color.</summary>
        public static readonly DependencyProperty TileOnProperty = DependencyProperty.RegisterAttached(
            "TileOn", typeof(bool), typeof(CutFace), new PropertyMetadata(false));
        public static bool GetTileOn(DependencyObject tile) => tile.GetValue(TileOnProperty) is true;
        public static void SetTileOn(DependencyObject tile, bool value) => tile.SetValue(TileOnProperty, value);

        /// <summary>Set on a button: the name it shares with the others it is one split button with. They are children of the same panel.</summary>
#if NET48 || WINDOWS
        public static readonly DependencyProperty SplitProperty = DependencyProperty.RegisterAttached(
            "Split", typeof(string), typeof(CutFace), new PropertyMetadata(null));
#else
        // A style sets it, and there that takes a property that says its type.
        public static readonly Avalonia.AttachedProperty<string?> SplitProperty =
            Avalonia.AvaloniaProperty.RegisterAttached<CutFace, Avalonia.StyledElement, string?>("Split");
#endif
        public static string? GetSplit(DependencyObject button) => button.GetValue(SplitProperty) as string;
        public static void SetSplit(DependencyObject button, string? value) => button.SetValue(SplitProperty, value);

        /// <summary>A window's close button: its top and its outer side lie on the window's edges with a right angle in the corner. The
        /// other two sides slant. It has no lift, or a gap would open at the edge.</summary>
        public static readonly DependencyProperty InCornerProperty = DependencyProperty.Register(
            nameof(InCorner), typeof(bool), typeof(CutFace), new PropertyMetadata(false, Redraw));
        public bool InCorner { get => GetValue(InCornerProperty) is true; set => SetValue(InCornerProperty, value); }

        /// <summary>The color of the thin X in the middle of a small close button. Drawn only where pieces are cut.</summary>
        public static readonly DependencyProperty CrossProperty = DependencyProperty.Register(
            nameof(Cross), typeof(Brush), typeof(CutFace), new PropertyMetadata(null, Redraw));
        public Brush? Cross { get => GetValue(CrossProperty) as Brush; set => SetValue(CrossProperty, value); }

        // ---- what the theme says -------------------------------------------------------------------------------------

        private static readonly DependencyProperty PaperProperty = DependencyProperty.Register(
            "Paper", typeof(object), typeof(CutFace), new PropertyMetadata(null, (d, e) => { Redraw(d, e); (d as CutFace)?.PaperChanged(); }));
        private static readonly DependencyProperty SelectionProperty = DependencyProperty.Register(
            "Selection", typeof(object), typeof(CutFace), new PropertyMetadata(null, Redraw));
        private static readonly DependencyProperty ArtworkProperty = DependencyProperty.Register(
            "Artwork", typeof(object), typeof(CutFace), new PropertyMetadata(null, Redraw));
        // The film grain and its strength, which is 0 while it is turned off.
        private static readonly DependencyProperty TileProperty = DependencyProperty.Register(
            "Tile", typeof(object), typeof(CutFace), new PropertyMetadata(null, Redraw));
        private static readonly DependencyProperty GrainProperty = DependencyProperty.Register(
            "Grain", typeof(object), typeof(CutFace), new PropertyMetadata(null, Redraw));

#if NET48 || WINDOWS
        private protected virtual bool CanBeClicked => IsEnabled;
#else
        private protected virtual bool CanBeClicked => IsEffectivelyEnabled;
#endif
        // It is up at rest too, also where nothing can be clicked.
        private protected virtual bool AlwaysStands => false;

        // The theme cuts its pieces now, or it no longer does.
        private protected virtual void PaperChanged() { Move(); Whole(); }

        // A piece reaches a little past its box. Avalonia cuts a control off at its own, unless it or its style says otherwise, and WPF doesn't.
#if NET48 || WINDOWS
        private void Whole() { }
#else
        private IDisposable? _whole;
        private void Whole()
        {
            if (TemplatedParent is not Avalonia.Controls.Control owner) return;
            // The row of a checkbox or a radio begins left of its box in every theme.
            if (!IsCut && Margin.Left >= 0) { _whole?.Dispose(); _whole = null; }
            else if (_whole is null && !owner.IsSet(Avalonia.Visual.ClipToBoundsProperty))
                _whole = owner.SetValue(Avalonia.Visual.ClipToBoundsProperty, false, Avalonia.Data.BindingPriority.Style);
        }
#endif

        private static void Redraw(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as CutFace)?.InvalidateVisual();

        /// <summary>Whether this face is drawn as a cut piece now.</summary>
        internal bool IsCut => GetValue(PaperProperty) is true;

        // ---- the shape -----------------------------------------------------------------------------------------------

        // How far each corner stands inside the largest piece: x and y of the top left, top right, bottom right, bottom left.
        private static readonly double[][] Cuts =
        {
            new double[] { 0, 2, 4, 0, 0, 3, 3, 0 }, new double[] { 3, 0, 0, 3, 3, 0, 0, 2 }, new double[] { 0, 0, 2, 3, 0, 0, 4, 2 },
            new double[] { 4, 3, 0, 0, 2, 2, 0, 0 }, new double[] { 0, 3, 2, 0, 4, 0, 2, 3 },
        };

        // Half of that on a button with a word, and less the smaller the button: (its width, its share).
        private static readonly (double Wide, double Share)[] Shares = { (20, 0.175), (26, 0.25), (34, 0.3), (52, 0.375), (90, 0.5) };

        internal static double Share(double wide, double high, bool grows = false)
        {
            wide = Math.Min(wide, high * 3);   // a low one counts as a small one
            if (grows && wide > 90) return 0.5 + Math.Min(1, (wide - 90) / 100) * 0.9;
            if (wide <= Shares[0].Wide) return Shares[0].Share;
            for (int i = 1; i < Shares.Length; i++)
                if (wide <= Shares[i].Wide)
                    return Shares[i - 1].Share + (Shares[i].Share - Shares[i - 1].Share) * (wide - Shares[i - 1].Wide) / (Shares[i].Wide - Shares[i - 1].Wide);
            return Shares[Shares.Length - 1].Share;
        }

        /// <summary>The four corners of a cut piece over a box of this size, clockwise from the top left. Each edge touches the box
        /// at one end and is past it at the other.</summary>
        internal static Point[] Corners(int cut, double w, double h, bool grows = false)
        {
            double[] c = Cut(cut);
            double k = Share(w, h, grows), top = Math.Max(c[1], c[3]), bottom = Math.Max(c[5], c[7]), right = Math.Max(c[2], c[4]), left = Math.Max(c[0], c[6]);
            return new[]
            {
                new Point((c[0] - left) * k, (c[1] - top) * k), new Point(w + (right - c[2]) * k, (c[3] - top) * k),
                new Point(w + (right - c[4]) * k, h + (bottom - c[5]) * k), new Point((c[6] - left) * k, h + (bottom - c[7]) * k),
            };
        }

        private static double[] Cut(int cut) => Cuts[(cut % Cuts.Length + Cuts.Length) % Cuts.Length];

        /// <summary>The close button in a window's corner: flush at the top and on the outer side, a few units of slant on the others.</summary>
        internal static Point[] InTheCorner(double w, double h) => new[] { new Point(-3, 0), new Point(w, 0), new Point(w, h - 1.5), new Point(2, h + 2) };

        // ---- large cards ---------------------------------------------------------------------------------------------

        internal static bool IsLarge(double w, double h) => CutShape.IsLarge(w, h);

        /// <summary>The outline of a large card, clockwise from the top left (CutShape.Card in MarkerStroke.cs, which the phones use too).</summary>
        internal static Point[] Card(int cut, double w, double h) => CutShape.Card(cut, w, h).Select(p => new Point(p.X, p.Y)).ToArray();

        // ---- split buttons -------------------------------------------------------------------------------------------

        // The slit is as wide as the gap between the buttons, and at least this. It leans by a part of the button's height.
        private const double Slit = 2, Lean = 0.11;

        /// <summary>One part of a split button. The boxes of all of them, from the first to the last, are cut as one piece by
        /// <paramref name="cut"/>, and the slits part it. All slits lean the same way.</summary>
        internal static Point[] Part(int cut, Rect[] boxes, int which)
        {
            double top = boxes.Min(b => b.Top), foot = boxes.Max(b => b.Bottom), start = boxes[0].Left, high = foot - top;
            Point[] whole = Corners(cut, boxes[boxes.Length - 1].Right - start, high).Select(p => new Point(p.X + start, p.Y + top)).ToArray();
            double[] c = Cut(cut);
            double lean = high * Lean * (c[4] >= c[2] ? 1 : -1);
            Point On(int joint, int side, bool upper)
            {
                double gap = boxes[joint + 1].Left - boxes[joint].Right, middle = boxes[joint].Right + gap / 2 + side * Math.Max(Slit, gap) / 2;
                Point a = whole[upper ? 0 : 3], b = whole[upper ? 1 : 2];
                // Where the slit's side meets the piece's own slanted edge.
                double slope = (b.Y - a.Y) / (b.X - a.X), by = lean / high, x = (middle + lean / 2 - by * (a.Y - slope * a.X - top)) / (1 + by * slope);
                return new Point(x, a.Y + slope * (x - a.X));
            }
            bool first = which == 0, last = which == boxes.Length - 1;
            return new[]
            {
                first ? whole[0] : On(which - 1, 1, true), last ? whole[1] : On(which, -1, true),
                last ? whole[2] : On(which, -1, false), first ? whole[3] : On(which - 1, 1, false),
            };
        }

        private string? SplitName() => TemplatedParent is DependencyObject owner && GetSplit(owner) is { Length: > 0 } name ? name : null;

        // The boxes of the split button it is a part of, in its own units, which of them is its own, and the first one's cut. Null for
        // a button that stands alone.
        private (Rect[] Boxes, int Which, int Cut)? Parts()
        {
            if (SplitName() is not { } name || TemplatedParent is not UIElement owner || VisualTreeHelper.GetParent(owner) is not Panel panel) return null;
            var found = new System.Collections.Generic.List<(Rect Box, UIElement Button, CutFace Face)>();
            foreach (UIElement one in panel.Children)
                if (GetSplit(one) == name && one.Visibility == Visibility.Visible && FaceOf(one) is { } face && face.RenderSize.Width > 0)
                {
                    try
                    {
                        // Where it is while it is down: a lifted half leaves the others as they are.
                        Point at = face.TransformToVisual(panel).Transform(new Point(0, 0));
                        found.Add((new Rect(at.X, at.Y + face.Raised, face.RenderSize.Width, face.RenderSize.Height), one, face));
                    }
                    catch (InvalidOperationException) { return null; }   // not in the same tree yet
                }
            if (found.Count < 2) return null;
            found = found.OrderBy(part => part.Box.X).ToList();
            int which = found.FindIndex(part => ReferenceEquals(part.Button, owner));
            if (which < 0) return null;
            Rect own = found[which].Box;
            return (found.Select(part => new Rect(part.Box.X - own.X, part.Box.Y - own.Y, part.Box.Width, part.Box.Height)).ToArray(), which, CutOf(found[0].Face));
        }

        private static CutFace? FaceOf(DependencyObject under)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(under, i);
                if ((child as CutFace ?? FaceOf(child)) is { } face) return face;
            }
            return null;
        }

        private Point[]? _part;   // the corners it was last drawn with as a part of a split button
        private (bool Left, bool Right) _open;   // the sides that lie at one of its slits

        private void OnLayoutUpdated(object? sender, EventArgs e)
        {
            if (!IsCut || RenderSize.Width <= 0) return;
            Point[]? now = Parts() is { } parts ? Part(parts.Cut, parts.Boxes, parts.Which) : null;
            if (now is null ? _part is null : _part is not null && now.Zip(_part, (a, b) => (a - b).Length < 0.01).All(same => same)) return;
            InvalidateVisual();
        }

        /// <summary>Its corners now, in its own units, and with them the turns of a large card.</summary>
        internal virtual Point[] Corners()
        {
            _open = default;
            if (Grows && SplitName() is null && IsLarge(RenderSize.Width, RenderSize.Height)) return Card(CutOf(this), RenderSize.Width, RenderSize.Height);
            if (InCorner) return InTheCorner(RenderSize.Width, RenderSize.Height);
            _part = null;
            if (Parts() is { } parts)
            {
                _open = (parts.Which > 0, parts.Which < parts.Boxes.Length - 1);
                return _part = Part(parts.Cut, parts.Boxes, parts.Which);
            }
            Point[] own = Corners(CutOf(this), RenderSize.Width, RenderSize.Height, Grows);
            if (InRows)
            {
                double down = -Math.Min(own[0].Y, own[1].Y), up = Math.Max(own[2].Y, own[3].Y) - RenderSize.Height;
                for (int i = 0; i < 4; i++) own[i] = new Point(own[i].X, own[i].Y + (i < 2 ? down : -up));
            }
            if (Apart)
            {
                Thickness room = BorderThickness;
                double left = room.Left - Math.Min(own[0].X, own[3].X), right = RenderSize.Width - room.Right - Math.Max(own[1].X, own[2].X),
                    top = room.Top - Math.Min(own[0].Y, own[1].Y), bottom = RenderSize.Height - room.Bottom - Math.Max(own[2].Y, own[3].Y);
                for (int i = 0; i < 4; i++) own[i] = new Point(own[i].X + (i is 0 or 3 ? left : right), own[i].Y + (i < 2 ? top : bottom));
            }
            if (Joined is not CutFace { IsCut: true } field || field.RenderSize.Width <= 0) return own;
            // The list begins one unit inside the field, and there the two lines are one.
            Point[] its = field.Corners();
            double line = CutTab.Hairline(this);
            bool wider = RenderSize.Width > field.RenderSize.Width + 1;   // a list with long names goes on past the field
            if (Above)
            {
                double foot = RenderSize.Height - 1 + line;
                own[3] = new Point(its[0].X, foot + its[0].Y);
                own[2] = new Point(wider ? own[2].X : its[1].X, foot + its[1].Y);
            }
            else
            {
                double head = 1 - line - field.RenderSize.Height;
                own[0] = new Point(its[3].X, head + its[3].Y);
                own[1] = new Point(wider ? own[1].X : its[2].X, head + its[2].Y);
            }
            return own;
        }

        // The list of a dropdown at the bottom of its window opens upward.
        private bool Above => TemplatedParent is DependencyObject owner && KillerFamily.Layout.ComboDrop.GetOpensUp(owner);

        /// <summary>The cut that goes with the name of the control it is part of, or of the nearest thing around it with a name. A row
        /// of a list goes by its place in the list.</summary>
        internal static int CutOf(FrameworkElement part)
        {
            DependencyObject? at = part.TemplatedParent as DependencyObject ?? part;
            for (int up = 0; at is not null && up < 12; up++, at = VisualTreeHelper.GetParent(at) ?? (at as FrameworkElement)?.TemplatedParent as DependencyObject)
            {
                if (at is not FrameworkElement one) continue;
                if (CutTab.GetPlace(one) is >= 0 and int given) return given;
                if (ItemsControl.ItemsControlFromItemContainer(one) is { } list && list.ItemContainerGenerator.IndexFromContainer(one) is >= 0 and int place) return place;
                if (one.Name is { Length: > 0 } name && !name.StartsWith("PART_", StringComparison.Ordinal))
                    return name.Aggregate(up == 0 ? 0 : InPanel(part), (sum, letter) => (sum * 31 + letter) & 0xFFFFFF);
            }
            return InPanel(part);
        }

        // Two buttons without a name in one row still don't look alike.
        private static int InPanel(FrameworkElement part)
        {
            var own = part.TemplatedParent as UIElement ?? part;
            return VisualTreeHelper.GetParent(own) is Panel panel ? Math.Max(0, panel.Children.IndexOf(own)) : 0;
        }

        internal static Point[] Inside(Point[] corners, double by) => CutTab.Inside(corners, by);

        // ---- drawing -------------------------------------------------------------------------------------------------

        private static bool Shows(Brush? brush) => CutTab.Shows(brush);

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (!IsCut || w <= 0 || h <= 0) { base.OnRender(dc); return; }
            double up = Raised;
            // What can be clicked is the box, where it is while the button is down.
            if (Background is not null) dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, up, w, h));
            Point[] corners = Corners();
            Geometry piece = CutTab.Shape(corners);
            Brush? fill = Fill;
            if (Shows(fill)) dc.DrawGeometry(fill, null, piece);
            if (Shows(Tint)) dc.DrawGeometry(Tint, null, piece);
            if (Shows(fill)) Grained(dc, piece, fill);
            if (Shows(Cross))
            {
                double arm = Math.Min(4, Math.Min(w, h) / 4), x = w / 2, y = h / 2;
                var pen = new Pen(Cross!, 1.3);
                dc.DrawLine(pen, new Point(x - arm, y - arm), new Point(x + arm, y + arm));
                dc.DrawLine(pen, new Point(x + arm, y - arm), new Point(x - arm, y + arm));
            }
            Brush? seen = Seen;
            double standing = Standing;
            // Trash Polka's thin line, on this layer or on one over it, makes way for the raised edges.
            if (BorderThickness.Top > 0 && Shows(BorderBrush) && (Artwork && !Stands ? standing <= 0 && !Layers().Any(layer => layer.Standing > 0) : !NoLine))
            {
                double line = CutTab.Hairline(this) * BorderThickness.Top;
                Point[] middle = Inside(corners, line / 2);
                // The list of a dropdown floats, so it has the edges of a menu.
                if (Joined is not null && PaneEdge.Raises(this, BorderBrush)) CutTab.DrawEdges(dc, this, corners, PaneEdge.On(this, Background, BorderBrush));
                else dc.DrawGeometry(null, new Pen(BorderBrush!, line) { LineJoin = PenLineJoin.Miter }, CutTab.Shape(middle));
                if (Joined is CutFace { IsCut: true } field && Shows(field.BorderBrush))
                    dc.DrawLine(new Pen(field.BorderBrush!, line), middle[Above ? 3 : 0], middle[Above ? 2 : 1]);
                // A line in a color of its own stays whole, and the raised edges lie inside it.
                if (!ReferenceEquals(BorderBrush, fill)) corners = Inside(corners, line);
            }
            CutTab.DrawEdges(dc, this, corners, seen, standing, openLeft: _open.Left, openRight: _open.Right);
        }

        private bool Artwork => GetValue(ArtworkProperty) is true;

        // What the piece is filled with. Trash Polka's main button is filled by its tint alone.
        private Brush? Seen => Fill is { } fill && Shows(fill) ? fill : Tint;

        // How strong its raised edges are, from 0 to 1. They come with the lift, and what has the selection's color stands out at rest too.
        private double Standing
        {
            get
            {
                Brush? fill = Seen;
                if (!Shows(fill) || !(CanBeClicked || AlwaysStands) || TemplatedParent is ButtonBase { IsPressed: true }) return 0;
                return Stands || ReferenceEquals(fill, GetValue(SelectionProperty)) ? 1 : GetValue(UpProperty) is double part ? part : 0;
            }
        }

        // The other cut layers of the template it is in.
        private System.Collections.Generic.IEnumerable<CutFace> Layers()
        {
            return TemplatedParent is DependencyObject owner ? In(owner) : Array.Empty<CutFace>();
            System.Collections.Generic.IEnumerable<CutFace> In(DependencyObject under)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
                {
                    DependencyObject child = VisualTreeHelper.GetChild(under, i);
                    if (child is FrameworkElement part && !ReferenceEquals(part.TemplatedParent, TemplatedParent)) continue;   // what the button holds
                    if (child is CutFace layer && !ReferenceEquals(layer, this)) yield return layer;
                    foreach (CutFace deeper in In(child)) yield return deeper;
                }
            }
        }

        // What only lies under the parts that are clicked is paper like a card.
        private protected virtual bool AlwaysGrained => false;

        // The film grain over a piece that can't be clicked. A layer that is the grain, as on a dropdown's list, doesn't get it twice.
        private protected void Grained(DrawingContext dc, Geometry piece, Brush? fill)
        {
            if (CanBeClicked && !AlwaysGrained || GetValue(TileProperty) is not Brush tile || ReferenceEquals(tile, fill) || GetValue(GrainProperty) is not (double strength and > 0)) return;
            dc.PushOpacity(strength);
            dc.DrawGeometry(tile, null, piece);
            dc.Pop();
        }

        /// <summary>Past the box there is only paper, so a click there is for whatever lies beside the button.</summary>
        protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
        {
            if (!IsCut) return base.HitTestCore(hitTestParameters);
            if (Background is null || !new Rect(0, Raised, RenderSize.Width, RenderSize.Height).Contains(hitTestParameters.HitPoint)) return null;
#if NET48 || WINDOWS
            return new PointHitTestResult(this, hitTestParameters.HitPoint);
#else
            return new HitTestResult(this);
#endif
        }

#if NET48 || WINDOWS
        // WPF trims a drawing to the room its parent gave it, and the corners reach past that.
        protected override Geometry? GetLayoutClip(Size layoutSlotSize) => IsCut ? null : base.GetLayoutClip(layoutSlotSize);

        // A button that is made with its face up already has no size then, and what goes up depends on that.
        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            if (_shift is not null) Place();
        }

        // Its line and its lift are whole pixels of the scaling it is on.
        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            Place();
        }
#endif

        // ---- the lift ------------------------------------------------------------------------------------------------

        // How much of the lift the button has, from 0 to 1.
        private static readonly DependencyProperty UpProperty = DependencyProperty.Register(
            "Up", typeof(double), typeof(CutFace), new PropertyMetadata(0.0, (d, _) => (d as CutFace)?.Place()));

        private TranslateTransform? _shift;

        /// <summary>How far it is up now, in units. All the way is one whole pixel, or as many as fit in one unit.</summary>
        internal double Raised
        {
            get
            {
                if (GetValue(UpProperty) is not double part || part <= 0) return 0;
                double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
                return part * (scale > 0 ? Math.Max(1, Math.Floor(scale)) / scale : 1);
            }
        }

        private void Move()
        {
            double to = Lifted && IsCut && (CanBeClicked || !AlwaysStands) ? 1 : 0;
            if (_to == to) return;
            _to = to;
            // A press goes down as fast as the button came up. It is slower when the pointer leaves.
            bool pressed = TemplatedParent is ButtonBase { IsPressed: true };
            Duration length = Anim.Length(to > 0 || pressed ? Anim.LiftMs : Anim.LowerMs);
            if (!AtOnce && IsLoaded && length.TimeSpan > TimeSpan.Zero)
            {
                this.BeginAnimation(UpProperty, new DoubleAnimation(to, length) { EasingFunction = Anim.SlideEase });
                return;
            }
            this.BeginAnimation(UpProperty, null);
            SetValue(UpProperty, to);
        }
        private double _to;

        // Everything in the button goes up with its face.
        private void Place()
        {
            InvalidateVisual();
            if (Artwork) foreach (CutFace layer in Layers()) layer.InvalidateVisual();
            UIElement whole = this;
            if (TemplatedParent is Control control && VisualTreeHelper.GetChildrenCount(control) > 0 && VisualTreeHelper.GetChild(control, 0) is UIElement root)
            {
                // A face smaller than its button leaves the panel that takes the clicks where it is, and only what holds the face goes up.
                if (root is Panel { Background: not null } && RenderSize.Height < root.RenderSize.Height - 1)
                    for (DependencyObject? above = VisualTreeHelper.GetParent(this); above is UIElement part && !ReferenceEquals(above, root); above = VisualTreeHelper.GetParent(above)) whole = part;
                else whole = root;
            }
            double up = Raised;
            if (_shift is null || !ReferenceEquals(whole, _moved))
            {
                if (_shift is null && up == 0) return;
                if (_moved is not null) _moved.RenderTransform = null;
                (_moved = whole).RenderTransform = _shift = new TranslateTransform();
            }
            _shift.Y = -up;
        }
        private UIElement? _moved;
    }

    /// <summary>
    /// The paper behind the heading of one column of a table: gray like the gray buttons, or white on Light's gray paper, with the raised edges
    /// and a small shadow. It fills the heading in its template, or its cell of a table that is built by hand, and lies inside that with a gap all round
    /// (<see cref="RoomProperty"/>). The gap is wider above than below, so words in the middle of the heading stand one above the middle of the
    /// piece, and the first row begins right under it.
    /// <para>One that sorts is clean and rises under the pointer, by <see cref="CutFace.Lifted"/>. One that can't be clicked has the film grain and
    /// stays: a column that doesn't sort, or a piece with IsEnabled false. The last column's piece goes on to the end of the rows.</para>
    /// In 98SE and in a Windows contrast theme it is a Border with the Background and the line its style gives it.
    /// </summary>
    public class HeadFace : CutFace
    {
        public HeadFace()
        {
            Stands = true;
            this.SetResourceReference(RestProperty, "TableHeadBrush");
            this.SetResourceReference(OverProperty, "TableHeadHoverBrush");
            this.SetResourceReference(WhiteRestProperty, "PickerHeadBrush");
            this.SetResourceReference(WhiteOverProperty, "PickerHeadHoverBrush");
            LayoutUpdated += Reach;
#if !NO_TABLES
            Unloaded += (_, _) => { _table = null; _bar = null; };
#endif
        }

        private static DependencyProperty Named(string name) => DependencyProperty.Register(name, typeof(object), typeof(HeadFace), new PropertyMetadata(null, (d, _) => (d as HeadFace)?.InvalidateVisual()));
        private static readonly DependencyProperty RestProperty = Named("Rest"), OverProperty = Named("Over"), WhiteRestProperty = Named("WhiteRest"), WhiteOverProperty = Named("WhiteOver");

        // The colors of the theme, on the surface it lies on, at rest and under the pointer. A CutFill of its own goes first.
        private protected override Brush? Fill
        {
            get
            {
                if (CutFill is { } own) return own;
                bool white = TemplatedParent is DependencyObject head && GetOnWhite(head), over = Lifted && CanBeClicked;
                return GetValue(white ? over ? WhiteOverProperty : WhiteRestProperty : over ? OverProperty : RestProperty) as Brush;
            }
        }

        private protected override void LiftedChanged() { base.LiftedChanged(); InvalidateVisual(); }

        /// <summary>On a heading over the file window's list, which is white paper in Light. A white piece can't be told on that, so it is gray there.</summary>
#if NET48 || WINDOWS
        public static readonly DependencyProperty OnWhiteProperty = DependencyProperty.RegisterAttached("OnWhite", typeof(bool), typeof(HeadFace), new PropertyMetadata(false));
#else
        public static readonly Avalonia.AttachedProperty<bool> OnWhiteProperty = Avalonia.AvaloniaProperty.RegisterAttached<HeadFace, Avalonia.StyledElement, bool>("OnWhite");
#endif
        public static bool GetOnWhite(DependencyObject head) => head.GetValue(OnWhiteProperty) is true;
        public static void SetOnWhite(DependencyObject head, bool value) => head.SetValue(OnWhiteProperty, value);

        /// <summary>The gap between the piece and its box. Set it on the heading's button where the columns stand closer or further apart than usual.</summary>
#if NET48 || WINDOWS
        public static readonly DependencyProperty RoomProperty = DependencyProperty.RegisterAttached(
            "Room", typeof(Thickness), typeof(HeadFace), new PropertyMetadata(new Thickness(2, 3, 2, 1)));
#else
        // A style sets it, and there that takes a property that says its type.
        public static readonly Avalonia.AttachedProperty<Thickness> RoomProperty =
            Avalonia.AvaloniaProperty.RegisterAttached<HeadFace, Avalonia.StyledElement, Thickness>("Room", new Thickness(2, 3, 2, 1));
#endif
        public static Thickness GetRoom(DependencyObject head) => (Thickness)head.GetValue(RoomProperty)!;
        public static void SetRoom(DependencyObject head, Thickness value) => head.SetValue(RoomProperty, value);

        /// <summary>On the panel that holds the headings of a list an app builds itself. The last heading that shows goes on to the panel's end, as a
        /// table's does to the end of its rows.</summary>
#if NET48 || WINDOWS
        public static readonly DependencyProperty IsRowProperty = DependencyProperty.RegisterAttached("IsRow", typeof(bool), typeof(HeadFace), new PropertyMetadata(false));
#else
        public static readonly Avalonia.AttachedProperty<bool> IsRowProperty = Avalonia.AvaloniaProperty.RegisterAttached<HeadFace, Avalonia.StyledElement, bool>("IsRow");
#endif
        public static bool GetIsRow(DependencyObject panel) => panel.GetValue(IsRowProperty) is true;
        public static void SetIsRow(DependencyObject panel, bool value) => panel.SetValue(IsRowProperty, value);

        // How far this one goes on to the end of its row, when it is in one and the last there.
        private double PastInRow()
        {
            for (DependencyObject at = this; VisualTreeHelper.GetParent(at) is { } up; at = up)
            {
                if (!GetIsRow(up) || up is not FrameworkElement row) continue;
                double end = this.TranslatePoint(new Point(RenderSize.Width, 0), row).X;
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(up); i++)
                    if (VisualTreeHelper.GetChild(up, i) is { } other && other != at && Heading(other) is { } head && head.TranslatePoint(new Point(head.RenderSize.Width, 0), row).X > end + 0.5) return 0;
                return Math.Max(0, Math.Round(row.RenderSize.Width - end, 2));
            }
            return 0;
        }

        // A hidden one keeps the size it had. A heading's own words and arrow have no piece in them.
        private static HeadFace? Heading(DependencyObject under)
        {
            if (under is UIElement part && IsHidden(part)) return null;
            if (under is HeadFace face) return face.RenderSize.Width > 0 ? face : null;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
                if (Heading(VisualTreeHelper.GetChild(under, i)) is { } found) return found;
            return null;
        }
#if NET48 || WINDOWS
        private static bool IsHidden(UIElement part) => part.Visibility != Visibility.Visible;
#else
        private static bool IsHidden(UIElement part) => !part.IsVisible;
#endif

        private protected override bool AlwaysStands => true;

#if NO_TABLES
        private protected override bool CanBeClicked => base.CanBeClicked;
        private static bool IsFiller => false;
#else
        private protected override bool CanBeClicked => base.CanBeClicked && (TemplatedParent is not DataGridColumnHeader head || Sorts(head));

        // What a table shows past its last column, and over its scroll bar.
        private bool IsFiller => TemplatedParent is DataGridColumnHeader { Column: null };

#if NET48 || WINDOWS
        private static bool Sorts(DataGridColumnHeader head) => head.CanUserSort;
#else
        private static bool Sorts(DataGridColumnHeader head) => head.Column is { CanUserSort: true };
#endif
#endif

        internal override Point[] Corners()
        {
            Thickness room = GetRoom(TemplatedParent as DependencyObject ?? this);
            double w = Math.Max(1, RenderSize.Width - room.Left - room.Right), h = Math.Max(1, RenderSize.Height - room.Top - room.Bottom);
            Point[] own = Corners(RowStrip.Pick(CutOf(this), 5, 4), w, h);
            double left = Math.Min(own[0].X, own[3].X), right = Math.Max(own[1].X, own[2].X) - w, top = Math.Min(own[0].Y, own[1].Y), foot = Math.Max(own[2].Y, own[3].Y) - h;
            for (int i = 0; i < 4; i++) own[i] = new Point(own[i].X + room.Left - (i is 0 or 3 ? left : right - _past), own[i].Y + room.Top - (i < 2 ? top : foot));
            return own;
        }

        // How far the last column's piece goes on past its column, to where the rows end. The table's own space past its columns has no heading.
        private double _past;
        private void Reach(object? sender, EventArgs e)
        {
            double past = RenderSize.Width <= 0 ? 0 :
#if !NO_TABLES
                TemplatedParent is DataGridColumnHeader head ? PastInTable(head) :
#endif
                PastInRow();
            if (Math.Abs(past - _past) < 0.1) return;
            _past = past;
            InvalidateVisual();
        }
#if !NO_TABLES
        private DataGrid? _table;
        private ScrollBar? _bar;
        private double PastInTable(DataGridColumnHeader head)
        {
            if (head.Column is not { } column) return 0;
            for (DependencyObject? up = head; _table is null && up is not null; up = VisualTreeHelper.GetParent(up)) _table = up as DataGrid;
            if (_table is not { } table || !IsLast(table, column)) return 0;
            _bar ??= Bar(table);
            double end = table.RenderSize.Width - table.BorderThickness.Right - table.Padding.Right;
            if (_bar is { IsVisible: true } bar && bar.RenderSize.Width > 0) end = Math.Min(end, bar.TranslatePoint(new Point(0, 0), table).X);
            return Math.Max(0, Math.Round(end - this.TranslatePoint(new Point(RenderSize.Width, 0), table).X, 2));
        }

        private static bool IsLast(DataGrid table, DataGridColumn column)
        {
            foreach (DataGridColumn other in table.Columns)
#if NET48 || WINDOWS
                if (other.Visibility == Visibility.Visible && other.DisplayIndex > column.DisplayIndex) return false;
#else
                if (other.IsVisible && other.DisplayIndex > column.DisplayIndex) return false;
#endif
            return true;
        }

        private static ScrollBar? Bar(DependencyObject under)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
                if (VisualTreeHelper.GetChild(under, i) is DependencyObject child && (child is ScrollBar { Orientation: Orientation.Vertical } bar ? bar : child is DataGridRow ? null : Bar(child)) is { } found) return found;
            return null;
        }
#endif

        /// <summary>The words of a heading, on its text. They begin with a capital wherever the language has those.</summary>
        public static readonly DependencyProperty WordsProperty = DependencyProperty.RegisterAttached("Words", typeof(string), typeof(HeadFace),
            new PropertyMetadata(null, (d, e) => { if (d is TextBlock text) text.Text = e.NewValue is string { Length: > 0 } words ? char.ToUpperInvariant(words[0]) + words.Substring(1) : ""; }));
        public static string? GetWords(DependencyObject text) => text.GetValue(WordsProperty) as string;
        public static void SetWords(DependencyObject text, string? value) => text.SetValue(WordsProperty, value);

        // How dark the shadow is under a dark piece and under a light one, and how far it lies below.
        private const double Dark = 0.32, Light = 0.16, Below = 1;

        protected override void OnRender(DrawingContext dc)
        {
            if (IsCut && IsFiller) return;
            if (IsCut && RenderSize.Width > 0 && RenderSize.Height > 0)
            {
                // Three copies on each other, the largest one unit wider, are as soft as a blur of one. It stays where it is when the piece goes up.
                double strength = ColorContrast.Lightness(ColorContrast.Middle(Fill)) > 80 ? Light : Dark;
                var shade = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * (1 - Math.Pow(1 - strength, 1 / 3.0))), 0, 0, 0));
                Point[] corners = Corners().Select(p => new Point(p.X, p.Y + Below + Raised)).ToArray();
                foreach (double wider in new[] { 1, 0.5, 0 }) dc.DrawGeometry(shade, null, CutTab.Shape(Inside(corners, -wider)));
            }
            base.OnRender(dc);
        }
    }

    /// <summary>
    /// The color behind one row of a table or of a list with columns: a strip from the outer edge of the first heading to that of the last, with
    /// slanted ends. Its top and bottom are straight, so rows that are selected together have no gap, and it has no raised edge and no shadow.
    /// Which ends it has goes by the row's place in the list, so they stay while it scrolls, under the pointer and selected.
    /// <para>A table's row can be wider than its columns, and the last heading and the strips go on to its end. So its template has one of these with <see cref="Whole"/> on the outside, which can be
    /// clicked and is the row's color in the themes without cut paper, and a second one round the cells.</para>
    /// In 98SE and in a Windows contrast theme it is a Border.
    /// </summary>
    public class RowStrip : BorderBase
    {
        public RowStrip()
        {
            this.SetResourceReference(PaperProperty, "CutPaper");
            DataContextChanged += (_, _) => InvalidateVisual();   // a row that is used again for another place
            LayoutUpdated += Reach;
        }

        // How far the strip round a row's cells goes on past them, to where the row ends. Its own size says nothing of that, and the row can
        // still move it after it was drawn.
        private double _past;
        private void Reach(object? sender, EventArgs e)
        {
            if (Whole is not false || GetValue(PaperProperty) is not true) return;
            double past = 0;
            for (DependencyObject? up = VisualTreeHelper.GetParent(this); up is not null; up = VisualTreeHelper.GetParent(up))
                if (up is RowStrip { Whole: true } row)
                {
                    past = Math.Max(0, Math.Round(row.RenderSize.Width - this.TranslatePoint(new Point(RenderSize.Width, 0), row).X, 2));
                    break;
                }
            if (Math.Abs(past - _past) < 0.1) return;
            _past = past;
            InvalidateVisual();
        }

        private static readonly DependencyProperty PaperProperty = DependencyProperty.Register(
            "Paper", typeof(object), typeof(RowStrip), new PropertyMetadata(null, (d, _) => (d as RowStrip)?.InvalidateVisual()));

        /// <summary>True for the outer one of a table's row, false for the one round its cells, and nothing where there is only one.</summary>
        public bool? Whole { get; set; }

        /// <summary>The row's place in a list an app builds itself, where nothing else says it. The rows of a table and of a list box know theirs.</summary>
        public int? Row { get => _row; set { _row = value; InvalidateVisual(); } }
        private int? _row;

        /// <summary>How far in from the box the strip begins and ends, as the pieces of the headings do.</summary>
        public Thickness Inset { get; set; } = new(2, 0, 2, 0);

        // How far each end stands in, at the top and at the foot. The two are picked apart from each other, so a list has 77 different rows.
        private static readonly (double Top, double Foot)[] Lefts = [(0, 5), (5, 1), (1, 6), (4, 0), (2, 5), (6, 2), (0, 3)];
        private static readonly (double Top, double Foot)[] Rights = [(4, 0), (0, 4), (6, 1), (1, 5), (3, 0), (2, 6), (5, 0), (0, 6), (6, 3), (1, 4), (5, 2)];

        /// <summary>One of so many shapes for a place in a row of things, with no rhythm to be seen, and never the one of the place before. The same
        /// place always has the same one. What goes by <paramref name="kind"/> is picked apart from what goes by another.</summary>
        internal static int Pick(int place, int count, int kind)
        {
            uint seed = (uint)(kind * 7919 + 17);
            int at = 0;
            for (int i = 0; i <= place % 509; i++)
            {
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                at = (at + 1 + (int)(seed % (uint)(count - 1))) % count;
            }
            return at;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (GetValue(PaperProperty) is not true) { if (Whole is not false) base.OnRender(dc); return; }
            if (w <= 0 || h <= 0) return;
            if (Whole is not false) dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            if (Whole is true || !CutTab.Shows(Background)) return;
            // Selected rows that touch are one piece, and this row draws its slice of it. Any other row is a piece of its own.
            var (at, first, count) = Place();
            // Every other row has the tint, so each half of the list is picked on its own and no stripe has the ends of the one before it.
            int half = first % 2;
            var (start, end) = (Lefts[Pick(first / 2, Lefts.Length, half)], Rights[Pick(first / 2, Rights.Length, 2 + half)]);
            double left = Inset.Left, right = Math.Max(left + 1, w + _past - Inset.Right), most = Math.Min(1, (right - left) / 40);
            double from = (at - first) / (double)count, to = (at - first + 1) / (double)count;
            double In((double Top, double Foot) side, double down) => (side.Top + (side.Foot - side.Top) * down) * most;
            Geometry strip = CutTab.Shape(new Point(left + In(start, from), 0), new Point(right - In(end, from), 0), new Point(right - In(end, to), h), new Point(left + In(start, to), h));
            Brush? fill = Slice(Background, at - first, count);
#if NET48 || WINDOWS
            // On whole pixels, or two rows on each other would show a seam. Linux puts its rows on whole pixels itself.
            dc.PushGuidelineSet(new GuidelineSet([], [0, h]));
            dc.DrawGeometry(fill, null, strip);
            dc.Pop();
#else
            dc.DrawGeometry(fill, null, strip);
#endif
        }

        // The gradient of a whole piece, as it is on one of its rows.
        private static Brush? Slice(Brush? fill, int row, int count)
        {
            if (count < 2 || fill is not LinearGradientBrush over) return fill;
#if NET48 || WINDOWS
            if (over.MappingMode != BrushMappingMode.RelativeToBoundingBox) return fill;
            Point start = over.StartPoint, end = over.EndPoint;
#else
            if (over.StartPoint.Unit != Avalonia.RelativeUnit.Relative || over.EndPoint.Unit != Avalonia.RelativeUnit.Relative) return fill;
            Point start = over.StartPoint.Point, end = over.EndPoint.Point;
#endif
            var part = new LinearGradientBrush { StartPoint = GradientPoint.At(start.X, start.Y * count - row), EndPoint = GradientPoint.At(end.X, end.Y * count - row), Opacity = over.Opacity };
            foreach (GradientStop stop in over.GradientStops) part.GradientStops.Add(new GradientStop(stop.Color, stop.Offset));
            return part;
        }

        // The row's place, and the place of the first of the selected rows it is one piece with and how many they are.
        private (int At, int First, int Count) Place()
        {
            if (_row is { } told) return (Math.Max(0, told), Math.Max(0, told), 1);
            for (DependencyObject? at = TemplatedParent as DependencyObject ?? this; at is not null; at = VisualTreeHelper.GetParent(at))
            {
#if !NO_TABLES
                if (at is DataGridRow row)
                {
#if NET48 || WINDOWS
                    int place = Math.Max(0, row.GetIndex());
#else
                    int place = Math.Max(0, row.Index);
#endif
                    DependencyObject? up = VisualTreeHelper.GetParent(row);
                    while (up is not null and not DataGrid) up = VisualTreeHelper.GetParent(up);
                    return up is DataGrid table ? Joined(table, table.Items, table.SelectedItems, place, row.IsSelected) : (place, place, 1);
                }
#endif
                if (at is FrameworkElement one && ItemsControl.ItemsControlFromItemContainer(one) is { } list)
                {
                    int place = Math.Max(0, list.ItemContainerGenerator.IndexFromContainer(one));
                    return list is ListBox box && one is ListBoxItem item ? Joined(box, box.Items, box.SelectedItems, place, item.IsSelected) : (place, place, 1);
                }
            }
            return (0, 0, 1);
        }

        private SelectedRuns? _runs;
        private (int At, int First, int Count) Joined(Control list, System.Collections.IEnumerable items, System.Collections.IList? selected, int at, bool on)
        {
            if (_runs is null)
            {
                _runs = SelectedRuns.Of(list);
                _runs.Changed += InvalidateVisual;
                Unloaded += Leave;
            }
            var (first, count) = on ? _runs.Around(items, selected, at) : (at, 1);
            return (at, first, count);
        }
        private void Leave(object? sender, RoutedEventArgs e)
        {
            Unloaded -= Leave;
            if (_runs is not null) _runs.Changed -= InvalidateVisual;
            _runs = null;
            Loaded += Back;
        }
        private void Back(object? sender, RoutedEventArgs e) { Loaded -= Back; InvalidateVisual(); }

        /// <summary>Which rows of one list are selected next to each other, the ones out of view too. It is counted once after the selection or
        /// the rows change, when a row asks, and every row on show is drawn again.</summary>
        private sealed class SelectedRuns
        {
            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, SelectedRuns> Lists = new();
            private readonly System.Collections.Generic.List<(int First, int Count)> _runs = [];
            private object? _items;
            private bool _counted;
            internal event Action? Changed;

            internal static SelectedRuns Of(Control list)
            {
                if (Lists.TryGetValue(list, out var known)) return known;
                var made = new SelectedRuns();
                if (list is ListBox box) box.SelectionChanged += (_, _) => made.Recount();
#if !NO_TABLES
                if (list is DataGrid table) table.SelectionChanged += (_, _) => made.Recount();
#endif
                Lists.Add(list, made);
                return made;
            }

            private void Recount() { _counted = false; Changed?.Invoke(); }
            private void Moved(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => Recount();

            internal (int First, int Count) Around(System.Collections.IEnumerable items, System.Collections.IList? selected, int at)
            {
                if (selected is not { Count: > 1 }) return (at, 1);
                if (!ReferenceEquals(items, _items))
                {
                    if (_items is System.Collections.Specialized.INotifyCollectionChanged was) was.CollectionChanged -= Moved;
                    if (items is System.Collections.Specialized.INotifyCollectionChanged now) now.CollectionChanged += Moved;
                    (_items, _counted) = (items, false);
                }
                if (!_counted) Count(items, selected);
                int low = 0, high = _runs.Count - 1;
                while (low <= high)
                {
                    int middle = (low + high) / 2;
                    var run = _runs[middle];
                    if (at < run.First) high = middle - 1;
                    else if (at >= run.First + run.Count) low = middle + 1;
                    else return run;
                }
                return (at, 1);
            }

            private void Count(System.Collections.IEnumerable items, System.Collections.IList selected)
            {
                _runs.Clear();
                _counted = true;
                var on = new System.Collections.Generic.HashSet<object>(new Itself());
                foreach (object? one in selected) if (one is not null) on.Add(one);
                var heads = new System.Collections.Generic.HashSet<int>();   // the rows with a group's heading over them
#if NET48 || WINDOWS
                int next = 0;
                void Under(System.Collections.IEnumerable groups)
                {
                    foreach (object one in groups)
                        if (one is System.Windows.Data.CollectionViewGroup group)
                        {
                            heads.Add(next);
                            if (group.IsBottomLevel) next += group.ItemCount; else Under(group.Items);
                        }
                }
                if (items is ItemCollection { Groups: { } all }) Under(all);
#endif
                int at = 0, first = -1;
                foreach (object? one in items)
                {
                    bool picked = one is not null && on.Contains(one);
                    if (first >= 0 && (!picked || heads.Contains(at))) { _runs.Add((first, at - first)); first = -1; }
                    if (picked && first < 0) first = at;
                    at++;
                }
                if (first >= 0) _runs.Add((first, at - first));
            }

            // Two rows can say the same and still be two rows. Only text and numbers have nothing else to be told by.
            private sealed class Itself : System.Collections.Generic.IEqualityComparer<object>
            {
                bool System.Collections.Generic.IEqualityComparer<object>.Equals(object? a, object? b) => ReferenceEquals(a, b) || (a is string or ValueType && a.Equals(b));
                int System.Collections.Generic.IEqualityComparer<object>.GetHashCode(object of) => of is string or ValueType ? of.GetHashCode() : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(of);
            }
        }

        /// <summary>Keeps the headings over a list on its columns, whether its scroll bar is there or not. <paramref name="less"/> is what a row
        /// keeps free at its end. In 98SE and a contrast theme the headings keep their own place, less what the scroll bar takes.</summary>
        internal static void KeepOver(FrameworkElement heads, ListBox list, double less)
        {
            Thickness own = heads.Margin;
            void Fit()
            {
                Thickness wanted = own;
                if (heads.TryFindResource("CutPaper") is not true) wanted = new Thickness(own.Left, own.Top, own.Right + BarWidth(list), own.Bottom);
                else if (Presenter(list) is { ActualWidth: > 0 } rows)
                    wanted = new Thickness(own.Left, own.Top, Math.Round(list.ActualWidth - rows.TranslatePoint(new Point(rows.ActualWidth, 0), list).X + less, 2), own.Bottom);
                if (heads.Margin != wanted) heads.Margin = wanted;
            }
            list.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => Fit()));
            list.SizeChanged += (_, _) => Fit();
            list.Loaded += (_, _) => Fit();
        }

        private static double BarWidth(DependencyObject at)
        {
            double wide = 0;
            for (int i = 0; wide == 0 && i < VisualTreeHelper.GetChildrenCount(at); i++)
                if (VisualTreeHelper.GetChild(at, i) is DependencyObject child && child is not ListBoxItem)
                    wide = child is ScrollBar bar ? Shows(bar) && bar.Orientation == Orientation.Vertical ? bar.ActualWidth : 0 : BarWidth(child);
            return wide;
        }
#if NET48 || WINDOWS
        private static bool Shows(ScrollBar bar) => bar.Visibility == Visibility.Visible;
#else
        private static bool Shows(ScrollBar bar) => bar.IsVisible;
#endif

        // The rows' own box. What is round it holds the list's padding too, on Linux.
        private static FrameworkElement? Presenter(DependencyObject at)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
                if (VisualTreeHelper.GetChild(at, i) is FrameworkElement child && (child.GetType().Name == "ItemsPresenter" ? child : Presenter(child)) is { } found) return found;
            return null;
        }
    }

    /// <summary>
    /// The gutter of one item of a folder tree: a small cut triangle, which points at a closed branch and down from an open one, and the lines
    /// between it and the others. A line runs from an open triangle to the last thing in its branch and ends there, with a gap round every
    /// triangle. Something without a branch has a short line to it instead. The template says what it is, and it fills the gutter from the
    /// top of the row to the end of the branch. In 98SE and in a Windows contrast theme it draws nothing, and the template's own arrow shows.
    /// </summary>
    public class TreeMark : BorderBase
    {
        /// <summary>How large the triangles are. At 1 they are 10 long and nearly 6 deep.</summary>
        private const double Size = 1.4;
        private const double Back = 10 * Size, Tip = 5.7 * Size, Line = 1.6, Gap = 1.4;

        public TreeMark()
        {
            IsHitTestVisible = false;
            this.SetResourceReference(PaperProperty, "CutPaper");
            this.SetResourceReference(QuietProperty, "TreeFoldedBrush");
            this.SetResourceReference(AccentProperty, "TreeOpenBrush");
            this.SetResourceReference(LinesProperty, "TreeCutLineBrush");
            DataContextChanged += (_, _) => InvalidateVisual();   // an item that is used again for another place
        }

        public static readonly DependencyProperty IsOpenProperty = Said(nameof(IsOpen), true), HasBranchProperty = Said(nameof(HasBranch), true),
            IsLastProperty = Said(nameof(IsLast), false), IsHotProperty = Said(nameof(IsHot), false);
        public bool IsOpen { get => GetValue(IsOpenProperty) is true; set => SetValue(IsOpenProperty, value); }
        public bool HasBranch { get => GetValue(HasBranchProperty) is true; set => SetValue(HasBranchProperty, value); }
        public bool IsLast { get => GetValue(IsLastProperty) is true; set => SetValue(IsLastProperty, value); }
        public bool IsHot { get => GetValue(IsHotProperty) is true; set => SetValue(IsHotProperty, value); }

        private static readonly DependencyProperty PaperProperty = Themed("Paper"), QuietProperty = Themed("Quiet"), AccentProperty = Themed("Accent"), LinesProperty = Themed("Lines");
        private static DependencyProperty Said(string name, bool first) => DependencyProperty.Register(name, typeof(bool), typeof(TreeMark), new PropertyMetadata(first, Redraw));
        private static DependencyProperty Themed(string name) => DependencyProperty.Register(name, typeof(object), typeof(TreeMark), new PropertyMetadata(null, Redraw));
        private static void Redraw(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as TreeMark)?.InvalidateVisual();

        // How far each corner of a triangle is moved: along its back and across it, for both ends of the back and the tip.
        private static readonly double[][] Turns =
        [
            [0, 0.9, 0.8, 0, -0.9, 0], [0.7, 0, 0, 0.8, 0.8, -0.6], [0, 0.2, 1, 0.9, 0.2, 0], [0.9, 0.9, 0, 0, -0.5, -0.9],
            [0.2, 0, 0.5, 0.6, 1, -0.2], [0.5, 0.6, 0.6, 0, -1, -0.5], [0, 0, 0.9, 0.4, 0.5, -1],
        ];

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (GetValue(PaperProperty) is not true || w <= 0 || h <= 0 || TemplatedParent is not TreeViewItem item) return;
            var around = ItemsControl.ItemsControlFromItemContainer(item);
            int place = around is null ? 0 : Math.Max(0, around.ItemContainerGenerator.IndexFromContainer(item)), depth = 0;
            for (DependencyObject? up = around; up is TreeViewItem one; up = ItemsControl.ItemsControlFromItemContainer(one)) depth++;
            double row = VisualTreeHelper.GetParent(this) is Grid { RowDefinitions.Count: > 0 } grid && grid.RowDefinitions[0].ActualHeight is > 0 and var first ? Math.Min(first, h) : h;
            double middle = row / 2, x = w / 2, clear = HasBranch ? (IsOpen ? Tip : Back) / 2 + Gap : 0;
            int turn = RowStrip.Pick(place, Turns.Length, 7 + depth);

            if (GetValue(LinesProperty) is Brush lines)
            {
                // The first thing in the tree has nothing above it.
                if (place > 0 || depth > 0) Down(0, middle - clear, turn);
                if (!IsLast) Down(middle + clear, h, turn + 3);
                else if (HasBranch && IsOpen) Down(middle + clear, End(), turn + 3);
                if (!HasBranch) dc.DrawGeometry(lines, null, CutTab.Shape(new Point(x + Line / 2, middle - 0.9), new Point(w, middle - 0.6), new Point(w, middle + 0.7), new Point(x + Line / 2, middle + 0.8)));

                void Down(double from, double to, int which)
                {
                    if (to - from < 0.5) return;
                    double[] by = Turns[which % Turns.Length];
                    double left = x - Line / 2;
                    dc.DrawGeometry(lines, null, CutTab.Shape(new Point(left + by[1] * 0.3, from), new Point(left + Line - by[3] * 0.3, from), new Point(left + Line + by[0] * 0.2, to), new Point(left - by[2] * 0.2, to)));
                }
                // The middle of the last row in the branch.
                double End() => item.Items.Count > 0 && item.ItemContainerGenerator.ContainerFromIndex(item.Items.Count - 1) is FrameworkElement { ActualHeight: > 0 } last ? h - last.ActualHeight + middle : h;
            }

            if (!HasBranch || GetValue(IsOpen || IsHot ? AccentProperty : QuietProperty) is not Brush fill) return;
            double[] t = Turns[turn];
            Point At(double along, double across) => IsOpen ? new Point(x - along, middle + across) : new Point(x + across, middle + along);
            Point[] corners = [At(-Back / 2 + t[0], -Tip / 2 + t[1]), At(t[4], Tip / 2 + t[5] * 0.4), At(Back / 2 - t[2], -Tip / 2 + t[3])];
            var shade = new SolidColorBrush(Color.FromArgb(0x1f, 0, 0, 0));
            foreach (double wider in new[] { 1, 0.5, 0 }) dc.DrawGeometry(shade, null, CutTab.Shape([.. CutTab.Inside(corners, -wider).Select(p => new Point(p.X, p.Y + 1))]));
            dc.DrawGeometry(fill, null, CutTab.Shape(corners));
        }
    }

    /// <summary>
    /// A color to pick, or a flag: a small piece of paper inside its box, in the next of five shapes (CutShape.Pick). Its edges are a raised piece's,
    /// light at the top and left and dark at the bottom and right, while its line is the one it has at rest (<see cref="Idle"/>). Any other line,
    /// such as the ring of the picked one or of the keyboard focus, is drawn whole along the same shape. So is the line of one without a color.
    /// In 98SE and in a Windows contrast theme (CutPaper) it is round and has its line.
    /// </summary>
    public class PickFace : BorderBase
    {
        public PickFace() => this.SetResourceReference(PaperProperty, "CutPaper");

        /// <summary>The line it has at rest, which the raised edges take the place of.</summary>
        public static readonly DependencyProperty IdleProperty = DependencyProperty.Register(
            nameof(Idle), typeof(Brush), typeof(PickFace), new PropertyMetadata(null, Redraw));
        public Brush? Idle { get => GetValue(IdleProperty) as Brush; set => SetValue(IdleProperty, value); }

        /// <summary>The gap between the ring of the picked one and its color, two units wide. Nothing while it isn't picked.</summary>
        public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
            nameof(Gap), typeof(Brush), typeof(PickFace), new PropertyMetadata(null, Redraw));
        public Brush? Gap { get => GetValue(GapProperty) as Brush; set => SetValue(GapProperty, value); }

        /// <summary>Cuts a square picture to the shape with this place, and is its rim, to lie over it. Where it has no edges it is a line of this
        /// color and strength.</summary>
        internal static FrameworkElement Over(Image picture, int place, string line, double strength)
        {
            // Neither turns around on a page from right to left.
            picture.FlowDirection = FlowDirection.LeftToRight;
            var rim = new PickFace { _picture = picture, _strength = strength, BorderThickness = new Thickness(1), IsHitTestVisible = false, FlowDirection = FlowDirection.LeftToRight };
            CutTab.SetPlace(rim, place);
            rim.SetResourceReference(Border.BorderBrushProperty, line);
            rim.SetResourceReference(IdleProperty, line);
            rim.Fit();
            return rim;
        }
        private Image? _picture;
        private double _strength = 1;
        private void Fit()
        {
            if (_picture is null) return;
            bool cut = GetValue(PaperProperty) is true;
            Opacity = cut ? 1 : _strength;
            Size own = cut && _laid.Width > 0 ? _laid : new Size(_picture.Width, _picture.Height);
            _picture.Clip = cut ? CutTab.Shape(Shape(own.Width, own.Height)) : Circle(new Point(own.Width / 2, own.Height / 2), own.Width / 2, own.Height / 2);
        }

        // On whole pixels it can be a little larger than it was asked to be.
        private Size _laid;
        protected override Size ArrangeOverride(Size finalSize)
        {
            if (_picture is not null && _laid != finalSize) { _laid = finalSize; Fit(); }
            return base.ArrangeOverride(finalSize);
        }

        private static readonly DependencyProperty PaperProperty = DependencyProperty.Register(
            "Paper", typeof(object), typeof(PickFace), new PropertyMetadata(null, (d, e) => { Redraw(d, e); (d as PickFace)?.Fit(); }));

        private static void Redraw(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as PickFace)?.InvalidateVisual();

        private Point[] Shape(double w, double h) => CutShape.Pick(CutFace.CutOf(this), w, h).Select(p => new Point(p.X, p.Y)).ToArray();

        private static bool Shows(Brush? brush) => CutTab.Shows(brush);

        // By the color, because a style can hold the same one as a brush of another kind.
        private bool Rests => BorderBrush is not null && Idle is not null && (ReferenceEquals(BorderBrush, Idle) || ColorContrast.Middle(BorderBrush) == ColorContrast.Middle(Idle));

        // As the Ellipse it replaced draws itself.
        private static Geometry Circle(Point middle, double across, double down) => new EllipseGeometry(middle, across, down);

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height, line = BorderThickness.Top;
            if (w <= line || h <= line) return;
            const double gap = 2;
            if (GetValue(PaperProperty) is not true)
            {
                var middle = new Point(w / 2, h / 2);
                dc.DrawGeometry(Background, BorderBrush is null || line <= 0 ? null : new Pen(BorderBrush, line), Circle(middle, (w - line) / 2, (h - line) / 2));
                double from = gap;
#if !(NET48 || WINDOWS)
                // Avalonia lays a margin on whole pixels, and the gap was an ellipse with one.
                double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                if (scale > 0) from = Math.Round(gap * scale) / scale;
#endif
                if (Shows(Gap)) dc.DrawGeometry(null, new Pen(Gap!, gap), Circle(middle, w / 2 - from - gap / 2, h / 2 - from - gap / 2));
                return;
            }
            Point[] corners = Shape(w, h);
            bool raised = Shows(BorderBrush) && Rests && (_picture is not null || Shows(Background)), lined = !raised && line > 0 && Shows(BorderBrush);
            void Along(Brush brush, double thick, double inset) =>
                dc.DrawGeometry(null, new Pen(brush, thick) { LineJoin = PenLineJoin.Miter }, CutTab.Shape(CutTab.Inside(corners, inset + thick / 2)));
            // Under a line the color ends in the middle of it, so none shows outside.
            if (Background is not null) dc.DrawGeometry(Background, null, CutTab.Shape(lined ? CutTab.Inside(corners, line / 2) : corners));
            if (lined) Along(BorderBrush!, line, 0);
            if (Shows(Gap)) Along(Gap!, gap, gap);
            if (!raised) return;
            var (light, dark) = _picture is not null ? CutShape.OverPicture : CutShape.Strength(ColorContrast.Lightness(ColorContrast.Middle(Background)));
            var bands = CutShape.Edges(corners.Select(p => (p.X, p.Y)).ToArray(), line * CutTab.Hairline(this), FlowDirection == FlowDirection.RightToLeft);
            foreach (var (band, color, part) in new[] { (bands.Light, Colors.White, light), (bands.Dark, Colors.Black, dark) })
                if (band.Length > 0) dc.DrawGeometry(new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * part), color.R, color.G, color.B)), null, CutTab.Shape(band.Select(p => new Point(p.X, p.Y)).ToArray()));
        }
    }
}
