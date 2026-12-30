#nullable enable
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
    /// <para>A button that has another one right against it, as the two halves of a split button have, says so with its corners:
    /// round ones on the outer side only. There the piece leans inward, and the cut between the halves is what parts them.</para>
    /// <para><see cref="Lifted"/> raises the whole button by one pixel, words and icon included, and shows the paper's edge below
    /// it. A template sets it on its main face only: true under the pointer and while the button is on, false while it is pressed
    /// and when it is off, in that order. No button has a shadow.</para>
    /// </summary>
    public class CutFace : BorderBase, KillerFamily.Accessibility.ICutPiece
    {
        Point[]? KillerFamily.Accessibility.ICutPiece.Piece(double inset) => IsCut ? Inside(Corners(), inset) : null;

        public CutFace()
        {
            this.SetResourceReference(PaperProperty, "CutPaper");
            this.SetResourceReference(RimProperty, "CutEdgeBrush");
            this.SetResourceReference(ArtworkProperty, "ThemeMotif");
            this.SetResourceReference(TileProperty, "GrainTileBrush");
            this.SetResourceReference(GrainProperty, "GrainOpacity");
            this.IsEnabledChanged += (_, _) => InvalidateVisual();
        }

        // ---- what a template says ------------------------------------------------------------------------------------

        /// <summary>The button is up.</summary>
        public static readonly DependencyProperty LiftedProperty = DependencyProperty.Register(
            nameof(Lifted), typeof(bool), typeof(CutFace), new PropertyMetadata(false, (d, _) => (d as CutFace)?.Move()));
        public bool Lifted { get => GetValue(LiftedProperty) is true; set => SetValue(LiftedProperty, value); }

        /// <summary>The fill of the cut piece where it isn't the Background, which 98SE and a contrast theme go on using.</summary>
        public static readonly DependencyProperty CutFillProperty = DependencyProperty.Register(
            nameof(CutFill), typeof(Brush), typeof(CutFace), new PropertyMetadata(null, Redraw));
        public Brush? CutFill { get => GetValue(CutFillProperty) as Brush; set => SetValue(CutFillProperty, value); }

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

        /// <summary>A large piece, such as a tile with a picture on it: its edges slant more the larger it is, or it would look square.
        /// Up to the size of a button with a word it is cut as any other.</summary>
        public static readonly DependencyProperty GrowsProperty = DependencyProperty.Register(
            nameof(Grows), typeof(bool), typeof(CutFace), new PropertyMetadata(false, Redraw));
        public bool Grows { get => GetValue(GrowsProperty) is true; set => SetValue(GrowsProperty, value); }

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

        // ---- what the theme says -------------------------------------------------------------------------------------

        private static readonly DependencyProperty PaperProperty = DependencyProperty.Register(
            "Paper", typeof(object), typeof(CutFace), new PropertyMetadata(null, (d, e) => { Redraw(d, e); (d as CutFace)?.PaperChanged(); }));
        private static readonly DependencyProperty RimProperty = DependencyProperty.Register(
            "Rim", typeof(Brush), typeof(CutFace), new PropertyMetadata(null, Redraw));
        private static readonly DependencyProperty ArtworkProperty = DependencyProperty.Register(
            "Artwork", typeof(object), typeof(CutFace), new PropertyMetadata(null, Redraw));
        // The film grain and its strength, which is 0 while it is turned off.
        private static readonly DependencyProperty TileProperty = DependencyProperty.Register(
            "Tile", typeof(object), typeof(CutFace), new PropertyMetadata(null, Redraw));
        private static readonly DependencyProperty GrainProperty = DependencyProperty.Register(
            "Grain", typeof(object), typeof(CutFace), new PropertyMetadata(null, Redraw));

#if NET48 || WINDOWS
        private protected bool CanBeClicked => IsEnabled;
#else
        private protected bool CanBeClicked => IsEffectivelyEnabled;
#endif

        // The theme cuts its pieces now, or it no longer does.
        private protected virtual void PaperChanged() => Move();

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
        /// at one end and is past it at the other. On a side named in <paramref name="inward"/> it leans into the box instead.</summary>
        internal static Point[] Corners(int cut, double w, double h, bool inwardLeft, bool inwardRight, bool grows = false)
        {
            double[] c = Cuts[(cut % Cuts.Length + Cuts.Length) % Cuts.Length];
            double k = Share(w, h, grows), top = Math.Max(c[1], c[3]), bottom = Math.Max(c[5], c[7]),
                right = inwardRight ? 0 : Math.Max(c[2], c[4]), left = inwardLeft ? 0 : Math.Max(c[0], c[6]);
            // At a joint the first piece has the slant. The one after it stands back evenly, or the two slants could cancel out.
            double tl = inwardLeft ? 2 : c[0], bl = inwardLeft ? 2 : c[6];
            return new[]
            {
                new Point((tl - left) * k, (c[1] - top) * k), new Point(w + (right - c[2]) * k, (c[3] - top) * k),
                new Point(w + (right - c[4]) * k, h + (bottom - c[5]) * k), new Point((bl - left) * k, h + (bottom - c[7]) * k),
            };
        }

        /// <summary>Its corners now, in its own units.</summary>
        internal virtual Point[] Corners()
        {
            CornerRadius r = CornerRadius;
            bool atLeft = r.TopLeft > 0 || r.BottomLeft > 0, atRight = r.TopRight > 0 || r.BottomRight > 0;
            Point[] own = Corners(CutOf(this), RenderSize.Width, RenderSize.Height, atRight && !atLeft, atLeft && !atRight, Grows);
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

        /// <summary>The same four edges moved inward by this much, for a line of one thickness all round.</summary>
        internal static Point[] Inside(Point[] corners, double by)
        {
            var moved = new Point[4];
            for (int i = 0; i < 4; i++)
            {
                Vector before = corners[i] - corners[(i + 3) % 4], after = corners[(i + 1) % 4] - corners[i];
                before /= before.Length;   // not Normalize, which changes nothing on Linux: it returns another one there
                after /= after.Length;
                Vector one = new(-before.Y, before.X), other = new(-after.Y, after.X);
                moved[i] = corners[i] + (one + other) / (1 + one.X * other.X + one.Y * other.Y) * by;
            }
            return moved;
        }

        // ---- drawing -------------------------------------------------------------------------------------------------

        private static bool Shows(Brush? brush) => brush is not null && brush is not SolidColorBrush { Color.A: 0 };

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (!IsCut || w <= 0 || h <= 0) { base.OnRender(dc); return; }
            double up = Raised;
            // What can be clicked is the box, where it is while the button is down.
            if (Background is not null) dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, up, w, h));
            Point[] corners = Corners();
            Geometry piece = CutTab.Shape(corners);
            Brush? fill = CutFill ?? Background;
            if (up > 0) Edge(dc, corners, up, fill);
            if (Shows(fill)) dc.DrawGeometry(fill, null, piece);
            if (Shows(Tint)) dc.DrawGeometry(Tint, null, piece);
            if (Shows(fill)) Grained(dc, piece, fill);
            if (BorderThickness.Top <= 0 || !Shows(BorderBrush) || NoLine && GetValue(ArtworkProperty) is not true) return;
            double line = CutTab.Hairline(this) * BorderThickness.Top;
            Point[] middle = Inside(corners, line / 2);
            dc.DrawGeometry(null, new Pen(BorderBrush!, line) { LineJoin = PenLineJoin.Miter }, CutTab.Shape(middle));
            if (Joined is CutFace { IsCut: true } field && Shows(field.BorderBrush))
                dc.DrawLine(new Pen(field.BorderBrush!, line), middle[Above ? 3 : 0], middle[Above ? 2 : 1]);
        }

        // The film grain over a piece that can't be clicked. A layer that is the grain, as on a dropdown's list, doesn't get it twice.
        private protected void Grained(DrawingContext dc, Geometry piece, Brush? fill)
        {
            if (CanBeClicked || GetValue(TileProperty) is not Brush tile || ReferenceEquals(tile, fill) || GetValue(GrainProperty) is not (double strength and > 0)) return;
            dc.PushOpacity(strength);
            dc.DrawGeometry(tile, null, piece);
            dc.Pop();
        }

        // The paper's own edge, seen below a piece that is up: the strip between where its foot is and where it was.
        private void Edge(DrawingContext dc, Point[] corners, double up, Brush? fill)
        {
            const double under = 0.5;   // a little of it lies under the piece, so nothing shows between the two
            Geometry strip = CutTab.Shape(new Point(corners[3].X, corners[3].Y - under), new Point(corners[2].X, corners[2].Y - under),
                new Point(corners[2].X, corners[2].Y + up), new Point(corners[3].X, corners[3].Y + up));
            Brush? foot = fill is GradientBrush gradient && gradient.GradientStops.Count > 0
                ? new SolidColorBrush(gradient.GradientStops.OrderBy(stop => stop.Offset).Last().Color) : fill;
            if (foot is SolidColorBrush && Shows(foot)) dc.DrawGeometry(foot, null, strip);
            if (Shows(Tint)) dc.DrawGeometry(Tint, null, strip);
            if (GetValue(RimProperty) is Brush rim) dc.DrawGeometry(rim, null, strip);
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
            double to = Lifted && IsCut ? 1 : 0;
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
            UIElement whole = this;
            if (TemplatedParent is Control control && VisualTreeHelper.GetChildrenCount(control) > 0 && VisualTreeHelper.GetChild(control, 0) is UIElement root) whole = root;
            double up = Raised;
            if (_shift is null)
            {
                if (up == 0) return;
                whole.RenderTransform = _shift = new TranslateTransform();
            }
            _shift.Y = -up;
        }
    }
}
