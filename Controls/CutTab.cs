#nullable enable
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using KillerFamily.Theming;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>
    /// How an open tab is cut: where its two far corners stand, seen from the foot. Along is outward past the tab's own end
    /// where it is negative at the start and positive at the end. Down is how far the corner stays below the tab's full height.
    /// A value, so that two tabs cut alike are equal and nothing is drawn again for it.
    /// </summary>
    internal readonly struct TabCut : IEquatable<TabCut>
    {
        public TabCut(double startAlong, double startDown, double endAlong, double endDown)
        {
            StartAlong = startAlong;
            StartDown = startDown;
            EndAlong = endAlong;
            EndDown = endDown;
        }

        public double StartAlong { get; }
        public double StartDown { get; }
        public double EndAlong { get; }
        public double EndDown { get; }

        public bool Equals(TabCut other) => StartAlong == other.StartAlong && StartDown == other.StartDown && EndAlong == other.EndAlong && EndDown == other.EndDown;
        public override bool Equals(object? obj) => obj is TabCut other && Equals(other);
        public override int GetHashCode() => (StartAlong, StartDown, EndAlong, EndDown).GetHashCode();
    }

    /// <summary>A tab whose page's shadow (PaneShade) runs around it. Says where its face is, or null while it is closed.</summary>
    internal interface IOpenTab
    {
        TabFace? Face { get; }
    }

    /// <summary>A tab whose outline ends on its page's line, wherever that is. The page's shadow says so, in the tab's own units.</summary>
    internal interface IOnPage
    {
        void StandsOn(double edge);
    }

    /// <summary>A tab with a loose piece on it while it is closed and the pointer is there. Moves the piece to where it is now.</summary>
    internal interface ILiftedTab
    {
        void PlaceLoose();
    }

    /// <summary>
    /// Whether the pointer is on a tab and holds it down. The tab is what its template belongs to, or the face itself where that is no
    /// control. A press on a button in the tab, such as its X, is none on the tab.
    /// </summary>
    internal sealed class TabPointer
    {
        private readonly FrameworkElement _face;
        private readonly Action _changed;
        private readonly System.Collections.Generic.List<FrameworkElement> _heard = new();

        public TabPointer(FrameworkElement face, Action changed)
        {
            (_face, _changed) = (face, changed);
            face.Loaded += (_, _) => { Hear(face); if (face.TemplatedParent is Control host) Hear(host); };
            face.Unloaded += (_, _) => { _on.Clear(); Down = false; _changed(); };
        }

        private readonly System.Collections.Generic.HashSet<FrameworkElement> _on = new();

        public bool Over => _on.Count > 0;
        public bool Down { get; private set; }

        private void Hear(FrameworkElement one)
        {
            if (_heard.Contains(one)) return;
            _heard.Add(one);
            one.MouseEnter += (_, _) => { _on.Add(one); _changed(); };
            one.MouseLeave += (_, _) => { _on.Remove(one); if (!Over) Down = false; _changed(); };
            void Press(object? on) { Down = !OnButton(on as DependencyObject); _changed(); }
            // An app that drags its tabs handles the press, and the tab still goes down.
#if NET48 || WINDOWS
            one.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new System.Windows.Input.MouseButtonEventHandler((_, e) => Press(e.OriginalSource)), true);
#else
            one.AddHandler(Avalonia.Input.InputElement.PointerPressedEvent, (_, e) => { if (e.GetCurrentPoint(one).Properties.IsLeftButtonPressed) Press(e.Source); },
                Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
#endif
            one.PreviewMouseLeftButtonUp += (_, _) => { Down = false; _changed(); };
            one.LostMouseCapture += (_, _) => { Down = false; _changed(); };
        }

        private bool OnButton(DependencyObject? at)
        {
            for (; at is Visual && !_heard.Contains(at as FrameworkElement ?? _face); at = VisualTreeHelper.GetParent(at)) if (at is ButtonBase) return true;
            return false;
        }
    }

    /// <summary>
    /// An open tab's face in the tab's own units: its foot from one end to the other, and the far corner over the first end.
    /// The corners are the far ones, and the curves are those at the foot, 0 for a side that runs straight into the page.
    /// A tab cut from paper has neither, and Cut says how it is cut. StartBend and EndBend are the corners in the middle of a leaning
    /// tab's sides (TitleTabs.Lean).
    /// </summary>
    internal sealed record TabFace(Point Start, Point End, Point Far, double StartCorner, double EndCorner, double StartCurve, double EndCurve, TabCut? Cut = null, Point? StartBend = null, Point? EndBend = null);

    /// <summary>A leaning tab's two edges in the units of the part that draws it, from the foot up (TitleTabs.Lean).</summary>
    internal sealed record TabLean(Point[] Start, Point[] End, bool Open, double Amount)
    {
        /// <summary>All of its outline, from the start of its foot around to the other end.</summary>
        public Point[] Around => Start.Concat(Enumerable.Reverse(End)).ToArray();
        public bool Same(TabLean? other) => other is not null && Open == other.Open && Amount == other.Amount && Around.SequenceEqual(other.Around);
    }

    /// <summary>
    /// The open tab looks cut from paper by hand: four straight edges, none of them quite level or upright. TabSurfaceBorder
    /// draws it across the top and SideTabFace down the side, PaneShade runs the shadow around it, and MarkerBack keeps its
    /// stroke inside. Which of the five cuts a tab has goes by its place in the row, so it keeps it from one start to the next.
    /// <para>A closed tab under the pointer has a loose piece behind its icon and name that rises by a pixel, as a button does, and
    /// goes down while it is pressed.</para>
    /// <para>The theme's CutPaper key says whether tabs are cut. 98SE and a Windows contrast theme have it false.</para>
    /// </summary>
    public static class CutTab
    {
        /// <summary>How far the tab at the page's end hangs past it, where there is that much room.</summary>
        internal const double Hang = 4;
        /// <summary>What stays free between the marker stroke and the tab's edges.</summary>
        internal const double Clear = 2;
        /// <summary>What a stroke that fills the tab leaves free all round.</summary>
        internal const double Free = 3;

        /// <summary>The room for such a stroke, clockwise from the top left as it is seen in <paramref name="corners"/>' own units.</summary>
        internal static Point[] Room(Point[] corners) => Inside(new[]
        {
            corners.OrderBy(p => p.X + p.Y).First(), corners.OrderByDescending(p => p.X - p.Y).First(),
            corners.OrderByDescending(p => p.X + p.Y).First(), corners.OrderBy(p => p.X - p.Y).First(),
        }, Free);

        /// <summary>The same edges moved inward by this much, for a line of one thickness all round.</summary>
        internal static Point[] Inside(Point[] corners, double by)
        {
            int all = corners.Length;
            var moved = new Point[all];
            for (int i = 0; i < all; i++)
            {
                Vector before = corners[i] - corners[(i + all - 1) % all], after = corners[(i + 1) % all] - corners[i];
                before /= before.Length;   // not Normalize, which changes nothing on Linux: it returns another one there
                after /= after.Length;
                Vector one = new(-before.Y, before.X), other = new(-after.Y, after.X);
                moved[i] = corners[i] + (one + other) / (1 + one.X * other.X + one.Y * other.Y) * by;
            }
            return moved;
        }

        /// <summary>A place in a level box of this size, moved to the same place between four corners.</summary>
        internal static Point Into(Point[] room, double wide, double high, double x, double y)
        {
            double along = x / wide, down = y / high;
            Point top = room[0] + (room[1] - room[0]) * along, foot = room[3] + (room[2] - room[3]) * along;
            return top + (foot - top) * down;
        }

        // The first is the only one that reaches the top of the row at its start.
        private static readonly TabCut[] Cuts = { new(-3.5, 0, -2, 3), new(2, 4, 3.5, 1), new(-3, 1.5, -1, 4.2), new(3, 1, 1.5, 3.4), new(-1.5, 4, 3.8, 1) };

        /// <summary>A tab's place in its row, for a strip that is no list and gives its tabs other neighbors in their panel. Counted from 0.</summary>
        public static readonly DependencyProperty PlaceProperty = DependencyProperty.RegisterAttached(
            "Place", typeof(int), typeof(CutTab), new PropertyMetadata(-1));
        public static int GetPlace(DependencyObject element) => element.GetValue(PlaceProperty) is int place ? place : -1;
        public static void SetPlace(DependencyObject element, int value) => element.SetValue(PlaceProperty, value);

        /// <summary>The cut for a place, in a window without end. A tab on the page's end hangs over it there.</summary>
        internal static TabCut For(int place, bool onStart, bool onEnd)
        {
            TabCut cut = Cuts[Math.Max(0, place) % Cuts.Length];
            return new TabCut(onStart ? -Hang : cut.StartAlong, cut.StartDown, onEnd ? Hang : cut.EndAlong, cut.EndDown);
        }

        /// <summary>The cut for a tab, with every corner inside the window and clear of a button beside the strip. Only a corner that
        /// would go past that moves in. <paramref name="level"/> is a tab above or below its page, and the others stand beside it.</summary>
        internal static TabCut For(FrameworkElement tab, bool onStart, bool onEnd, bool level)
        {
            TabCut cut = For(PlaceOf(tab), onStart, onEnd);
            if (Space(tab, level) is not { } free) return cut;
            double length = level ? tab.RenderSize.Width : tab.RenderSize.Height;
            double first = level ? free.Left : free.Top, last = (level ? free.Right : free.Bottom) - length, far = level ? free.Top : free.Left;
            // A tab that is scrolled away or on its way somewhere is as far outside as it is, whatever its corners do.
            const double most = 3 * Hang;
            static double In(double now, double limit) => Math.Abs(limit - now) > most ? now : limit;
            return new TabCut(cut.StartAlong < first ? In(cut.StartAlong, first) : cut.StartAlong, cut.StartDown < far ? In(cut.StartDown, far) : cut.StartDown,
                cut.EndAlong > last ? In(cut.EndAlong, last) : cut.EndAlong, cut.EndDown < far ? In(cut.EndDown, far) : cut.EndDown);
        }

        /// <summary>The space a tab's paper has, in the tab's own units: the window without the line around it and one pixel more, what a
        /// strip that scrolls shows, and up to the next button beside the tabs. Null while the tab is in no window.</summary>
        internal static Rect? Space(FrameworkElement tab, bool level)
        {
            if (!(tab.RenderSize.Width > 0) || !(tab.RenderSize.Height > 0) || PresentationSource.FromVisual(tab) is not { RootVisual: FrameworkElement root }) return null;
            try
            {
                Rect In(FrameworkElement of, double less) => of.TransformToVisual(tab).TransformBounds(new Rect(less, less, Math.Max(0, of.RenderSize.Width - 2 * less), Math.Max(0, of.RenderSize.Height - 2 * less)));
                double edge = 2 * Hairline(tab);
                Rect free = In(root, edge);
                // A maximized window can be larger than its screen, and its content then has a margin.
                if (Window.GetWindow(tab) is { WindowState: WindowState.Maximized, Content: FrameworkElement content }) free = Both(free, In(content, edge));
                var own = new Rect(0, 0, tab.RenderSize.Width, tab.RenderSize.Height);
                DependencyObject inside = tab;
                bool beside = true;
                for (DependencyObject? up = VisualTreeHelper.GetParent(tab); up is FrameworkElement around; inside = up, up = VisualTreeHelper.GetParent(up))
                {
                    Rect box = In(around, 0);
                    beside &= level ? box.Height < own.Height * 2.5 : box.Width < own.Width * 1.5;
                    // What cuts off the tab itself has scrolled it away.
                    if ((around is ScrollContentPresenter || around.ClipToBounds) && (level ? box.Left <= 0.5 && box.Right >= own.Right - 0.5 : box.Top <= 0.5 && box.Bottom >= own.Bottom - 0.5))
                        free = Both(free, level ? new Rect(box.Left, free.Top, box.Width, free.Height) : new Rect(free.Left, box.Top, free.Width, box.Height));
                    if (!beside || around is not Panel panel) continue;
                    foreach (UIElement one in panel.Children)
                    {
                        if (ReferenceEquals(one, inside) || one is not FrameworkElement { IsVisible: true } next || !(next.RenderSize.Width > 0)) continue;
                        Rect at = In(next, 0);
                        if (level ? at.Bottom <= 1 || at.Top >= own.Bottom - 1 : at.Right <= 1 || at.Left >= own.Right - 1) continue;
                        // Next to it, and no other tab.
                        const double near = 0.5, reach = Hang + 1;
                        double before = level ? -at.Right : -at.Bottom, after = level ? at.Left - own.Right : at.Top - own.Bottom;
                        bool first = before >= -near && before < reach, last = after >= -near && after < reach;
                        if (!first && !last || !HasButton(next)) continue;
                        double from = level ? free.Left : free.Top, to = level ? free.Right : free.Bottom;
                        if (first) from = Math.Max(from, 1 - before);
                        if (last) to = Math.Min(to, (level ? own.Right : own.Bottom) + after - 1);
                        if (to > from) free = level ? new Rect(from, free.Top, to - from, free.Height) : new Rect(free.Left, from, free.Width, to - from);
                    }
                }
                static double Even(double value) => Math.Round(value, 2);   // the same value again after every layout pass
                double left = Even(free.Left), top = Even(free.Top);
                return new Rect(left, top, Math.Max(0, Even(free.Right) - left), Math.Max(0, Even(free.Bottom) - top));
            }
            catch (InvalidOperationException) { return null; }   // not in the same tree yet
        }

        private static Rect Both(Rect a, Rect b)
        {
            double left = Math.Max(a.Left, b.Left), top = Math.Max(a.Top, b.Top);
            return new Rect(left, top, Math.Max(0, Math.Min(a.Right, b.Right) - left), Math.Max(0, Math.Min(a.Bottom, b.Bottom) - top));
        }

        // A button that is no tab, by itself or in a row with others.
        private static bool HasButton(DependencyObject part) => !Holds(part, one => one is IOpenTab, 8) && Holds(part, one => one is ButtonBase { IsVisible: true }, 4);

        private static bool Holds(DependencyObject part, Func<DependencyObject, bool> what, int deep)
        {
            if (what(part)) return true;
            for (int i = 0; deep > 0 && i < VisualTreeHelper.GetChildrenCount(part); i++) if (Holds(VisualTreeHelper.GetChild(part, i), what, deep - 1)) return true;
            return false;
        }

        // ---- a closed tab under the pointer --------------------------------------------------------------------------

        // How far each corner stands inside the piece's box: x and y of the top left, top right, bottom right, bottom left.
        private static readonly double[][] Pieces =
        {
            new double[] { 0, 2, 4, 0, 0, 3, 3, 0 }, new double[] { 3, 0, 0, 3, 3, 0, 0, 2 }, new double[] { 0, 0, 2, 3, 0, 0, 4, 2 },
            new double[] { 4, 3, 0, 0, 2, 2, 0, 0 }, new double[] { 0, 3, 2, 0, 4, 0, 2, 3 },
        };

        /// <summary>The four corners of the loose piece behind the icon and the name of a closed tab while the pointer is on it, clockwise
        /// from the top left in the tab's own units. It is cut otherwise than its neighbors, and it touches neither the page nor an
        /// open tab beside it. <paramref name="beside"/> are the outlines of the open tabs around it (PaneShade.OpenBeside).</summary>
        internal static Point[] Loose(FrameworkElement tab, bool level, System.Collections.Generic.IEnumerable<Point[]> beside)
        {
            if (level && LeanIn(tab) is { } leaning) return LooseIn(leaning, tab.RenderSize.Height, PlaceOf(tab));
            double w = tab.RenderSize.Width, h = tab.RenderSize.Height;
            double[] cut = Pieces[PlaceOf(tab) % Pieces.Length];
            // The page is under a level tab and to the right of one beside it, and the piece keeps the most room there.
            Rect box = level ? new Rect(2, 3, Math.Max(0, w - 4), Math.Max(0, h - 7)) : new Rect(3, 2, Math.Max(0, w - 7), Math.Max(0, h - 4));
            double lean = 0.9 * Math.Min(1, box.Width / 40), slope = 0.7 * Math.Min(1, box.Width / 70);
            var piece = new[]
            {
                new Point(box.Left + cut[0] * lean, box.Top + cut[1] * slope), new Point(box.Right - cut[2] * lean, box.Top + cut[3] * slope),
                new Point(box.Right - cut[4] * lean, box.Bottom - cut[5] * slope), new Point(box.Left + cut[6] * lean, box.Bottom - cut[7] * slope),
            };
            const double clear = 1.5;
            foreach (Point[] open in beside)
            {
                // Turned so that both kinds of tab stand in a row from left to right.
                Point Turned(Point p) => level ? p : new Point(p.Y, p.X);
                Point a = Turned(open[0]), b = Turned(open[1]), c = Turned(open[2]), d = Turned(open[3]);
                double across = level ? w : h, deep = level ? h : w, middle = (a.X + d.X) / 2;
                if (Math.Min(Math.Max(a.Y, b.Y), deep) - Math.Max(Math.Min(a.Y, b.Y), 0) < deep / 2) continue;   // in another row
                bool before = middle < across / 2, startSide = a.X > d.X == before;
                (Point foot, Point far) = startSide ? (a, b) : (d, c);
                for (int i = 0; i < 4; i++)
                {
                    Point p = Turned(piece[i]);
                    if (p.X < across / 2 != before) continue;
                    double edge = foot.X + (far.X - foot.X) * (p.Y - foot.Y) / (far.Y - foot.Y);
                    double x = before ? Math.Max(p.X, edge + clear) : Math.Min(p.X, edge - clear);
                    if (Math.Abs(x - p.X) < across / 4) piece[i] = Turned(new Point(x, p.Y));
                }
            }
            if (Space(tab, level) is { } free)
                for (int i = 0; i < 4; i++)
                {
                    double x = Math.Max(free.Left, Math.Min(free.Right, piece[i].X)), y = Math.Max(free.Top, Math.Min(free.Bottom, piece[i].Y));
                    if (Math.Abs(x - piece[i].X) < 3 * Hang && Math.Abs(y - piece[i].Y) < 3 * Hang) piece[i] = new Point(x, y);
                }
            return piece;
        }

        // How much of the lift the piece has, from 0 to 1.
        private static readonly DependencyProperty UpProperty = DependencyProperty.RegisterAttached(
            "Up", typeof(double), typeof(CutTab), new PropertyMetadata(0.0, (d, _) => (d as ILiftedTab)?.PlaceLoose()));

        /// <summary>Has the piece go up or down in the time a button takes (Anim), and at once where nothing moves.</summary>
        internal static void Lift(FrameworkElement tab, bool up, Duration length, System.Windows.Media.Animation.EasingFunctionBase ease)
        {
            double to = up ? 1 : 0;
            if (tab.GetValue(GoalProperty) is double goal && goal == to) return;
            tab.SetValue(GoalProperty, to);
            bool moves = tab.IsLoaded && length.TimeSpan > TimeSpan.Zero;
            tab.BeginAnimation(UpProperty, moves ? new System.Windows.Media.Animation.DoubleAnimation(to, length) { EasingFunction = ease } : null);
            if (!moves) tab.SetValue(UpProperty, to);
        }
        private static readonly DependencyProperty GoalProperty = DependencyProperty.RegisterAttached("Goal", typeof(double), typeof(CutTab), new PropertyMetadata(0.0));

        // The loose piece of a leaning tab is as wide as its edges let it be, and as clear of them as it is of an upright tab's.
        private static Point[] LooseIn(TabLean lean, double high, int place)
        {
            double top = 3, foot = Math.Max(4, high - 4);
            double[] cut = Pieces[place % Pieces.Length];
            (double Top, double Foot) Side(Point[] edge, int way)
            {
                var at = edge.Select(p => ((double X, double Y))(p.X, p.Y / high)).ToArray();
                double a = KillerFamily.Windowing.TitleTabs.Along(at, top / high) + way * 2, b = KillerFamily.Windowing.TitleTabs.Along(at, foot / high) + way * 2, over = 0;
                foreach (Point p in edge)
                    if (p.Y > top && p.Y < foot) over = Math.Max(over, way * (p.X - (a + (b - a) * (p.Y - top) / (foot - top))) + 2);
                return (a + way * over, b + way * over);
            }
            var (start, end) = (Side(lean.Start, 1), Side(lean.End, -1));
            return new[]
            {
                new Point(start.Top + cut[0] * 0.4, top + cut[1] * 0.5), new Point(end.Top - cut[2] * 0.4, top + cut[3] * 0.5),
                new Point(end.Foot - cut[4] * 0.4, foot - cut[5] * 0.5), new Point(start.Foot + cut[6] * 0.4, foot - cut[7] * 0.5),
            };
        }

        /// <summary>The edges of a leaning open tab, from the start of its foot around to the other end. The light comes from the top left, so what
        /// faces down is dark, and the long slant gets there as the tab begins to lean.</summary>
        internal static void DrawLeaning(DrawingContext dc, FrameworkElement on, Point[] around, (Color Light, Color Dark) colors, double amount)
        {
            Point[] inner = Inside(around, Hairline(on));
            bool mirrored = on.FlowDirection == FlowDirection.RightToLeft;
            int sides = around.Length - 1;
            for (int i = 0; i < sides; i++)
            {
                Vector way = around[i + 1] - around[i];
                // Up is a start side and down an end side. A side whose foot is further in than its top hangs over.
                bool top = i == sides / 2, start = i < sides / 2, lit = top || start != mirrored;
                double over = top ? 0 : Math.Max(0, start ? -way.X : way.X > 0 ? 0 : -way.X) / Math.Max(0.1, Math.Abs(way.Y)), dark = lit ? Math.Min(1, over) * Math.Min(1, amount * 1.5) : 1;
                dc.DrawGeometry(new SolidColorBrush(ColorContrast.Mix(colors.Light, colors.Dark, dark)), null, Shape(around[i], around[i + 1], inner[i + 1], inner[i]));
            }
        }

        /// <summary>How far the piece is up now, in units: one whole pixel at the most, or as many as fit in one unit.</summary>
        internal static double Raised(FrameworkElement tab)
        {
            return tab.GetValue(UpProperty) is double part && part > 0 ? part * Highest(tab) : 0;
        }

        private static double Highest(Visual on)
        {
            double scale = VisualTreeHelper.GetDpi(on).DpiScaleY;
            return scale > 0 ? Math.Max(1, Math.Floor(scale)) / scale : 1;
        }

        /// <summary>The loose piece, up by <paramref name="up"/>, with its raised edges. Below its page a tab is drawn
        /// upside down (<paramref name="flipped"/>), and the piece goes up on the screen all the same.</summary>
        internal static void DrawLoose(DrawingContext dc, FrameworkElement on, Point[] corners, double up, bool flipped, Brush? fill)
        {
            if (fill is null || corners.Length == 0) return;
            double away = flipped ? up : -up;
            Point[] piece = corners.Select(p => new Point(p.X, p.Y + away)).ToArray();
            dc.DrawGeometry(fill, null, Shape(piece));
            DrawEdges(dc, on, piece, fill, up / Highest(on), flipped);
        }

        /// <summary>Draws the edges of a raised piece with this fill: light at the top and the left, dark at the bottom and the right
        /// (CutShape.Edges in MarkerStroke.cs).</summary>
        internal static void DrawEdges(DrawingContext dc, FrameworkElement on, Point[] corners, Brush? fill, double strength = 1, bool flipped = false, bool openLeft = false, bool openRight = false)
        {
            if (strength <= 0) return;
            var (light, dark) = CutShape.Strength(ColorContrast.Lightness(ColorContrast.Middle(fill)));
            Color Part(Color color, double part) => Color.FromArgb((byte)Math.Round(255 * part * Math.Min(1, strength)), color.R, color.G, color.B);
            DrawEdges(dc, on, corners, (Part(Colors.White, light), Part(Colors.Black, dark)), flipped, openLeft, openRight);
        }

        /// <summary>The same edges in these two colors.</summary>
        internal static void DrawEdges(DrawingContext dc, FrameworkElement on, Point[] corners, (Color Light, Color Dark) colors, bool flipped = false, bool openLeft = false, bool openRight = false)
        {
            var bands = CutShape.Edges(corners.Select(p => (p.X, p.Y)).ToArray(), Hairline(on), on.FlowDirection == FlowDirection.RightToLeft, flipped, openLeft, openRight);
            void Band((double X, double Y)[] band, Color color)
            {
                if (band.Length > 0) dc.DrawGeometry(new SolidColorBrush(color), null, Shape(band.Select(p => new Point(p.X, p.Y)).ToArray()));
            }
            Band(bands.Light, colors.Light);
            Band(bands.Dark, colors.Dark);
        }

        /// <summary>Has what stands on the piece go with it, unless its app moves it in a way of its own.</summary>
        internal static void Carry(UIElement? part, TranslateTransform with)
        {
            if (part is { RenderTransform: null or MatrixTransform { Value.IsIdentity: true } }) part.RenderTransform = with;
        }

        /// <summary>The place its app gave the tab, else its place in the list it is in, else among the others in its panel.</summary>
        internal static int PlaceOf(FrameworkElement tab)
        {
            for (DependencyObject? up = tab; up is not null; up = VisualTreeHelper.GetParent(up))
            {
                if (GetPlace(up) is >= 0 and int given) return given;
                if (up is not FrameworkElement container || ItemsControl.ItemsControlFromItemContainer(container) is not { } list) continue;
                int at = list.ItemContainerGenerator.IndexFromContainer(container);
                if (at >= 0) return at;
            }
            var own = tab.TemplatedParent as UIElement ?? tab;
            return VisualTreeHelper.GetParent(own) is Panel panel ? Math.Max(0, panel.Children.IndexOf(own)) : 0;
        }

        /// <summary>The tab's four corners in its own units: the foot's start, the far corner over it, the far corner over the foot's
        /// end, and the foot's end. Null for a tab that is not cut, and for one without a width, as when it is scrolled over a side panel.</summary>
        internal static Point[]? Corners(TabFace? face)
        {
            if (face?.Cut is not { } cut) return null;
            Vector along = face.End - face.Start, up = face.Far - face.Start;
            double tall = up.Length;
            if (!(along.Length > 0) || !(tall > 0)) return null;
            along /= along.Length;
            up /= tall;
            return new[]
            {
                face.Start, face.Start + along * cut.StartAlong + up * (tall - cut.StartDown),
                face.End + along * cut.EndAlong + up * (tall - cut.EndDown), face.End,
            };
        }

        /// <summary>A tab's place in a row that leans after its page. Set it on each tab, and null on all of them for an upright row.</summary>
        public static readonly DependencyProperty LeanProperty = DependencyProperty.RegisterAttached(
            "Lean", typeof(object), typeof(CutTab), new PropertyMetadata(null, (d, _) => (d as UIElement)?.InvalidateArrange()));
        public static KillerFamily.Windowing.LeaningTab? GetLean(DependencyObject tab) => tab.GetValue(LeanProperty) as KillerFamily.Windowing.LeaningTab;
        public static void SetLean(DependencyObject tab, KillerFamily.Windowing.LeaningTab? value) => tab.SetValue(LeanProperty, value);

        /// <summary>The lean of the tab that this part is in, and the tab.</summary>
        internal static (KillerFamily.Windowing.LeaningTab Lean, FrameworkElement Tab)? LeanAround(FrameworkElement part)
        {
            DependencyObject? up = part;
            for (int i = 0; i < 12 && up is not null; i++, up = VisualTreeHelper.GetParent(up))
                if (up is FrameworkElement tab && GetLean(tab) is { } lean) return (lean, tab);
            return null;
        }

        /// <summary>The lean in the units of the part that draws the tab. foot is where its page begins, when the tab reaches past that.</summary>
        internal static TabLean? LeanIn(FrameworkElement part, double foot = double.NaN)
        {
            double high = double.IsNaN(foot) ? part.RenderSize.Height : Math.Min(foot, part.RenderSize.Height);
            if (!(high > 0) || LeanAround(part) is not { } found) return null;
            double left = 0;
            // By where it is laid out: a tab that is being dragged takes its shape along.
            for (Visual? up = part; up is not null && !ReferenceEquals(up, found.Tab); up = VisualTreeHelper.GetParent(up) as Visual) left += VisualTreeHelper.GetOffset(up).X;
            Point[] In(System.Collections.Generic.IReadOnlyList<(double X, double Y)> edge) => edge.Select(p => new Point(Math.Round(p.X - found.Lean.Left - left, 3), Math.Round(p.Y * high, 3))).ToArray();
            return new TabLean(In(found.Lean.Start), In(found.Lean.End), found.Lean.Open, found.Lean.Amount);
        }

        /// <summary>The open tab of a leaning row: the lean's edges, and as much of the upright tab's cut as it has not yet leaned.</summary>
        internal static (TabCut Cut, Point StartBend, Point EndBend) Leaning(TabLean lean, TabCut upright, double wide)
        {
            double still = 1 - lean.Amount, high = lean.Start[0].Y;
            Point a = lean.Start[lean.Start.Length - 1], b = lean.End[lean.End.Length - 1], low = lean.Start[lean.Start.Length / 2], bend = lean.End[lean.End.Length / 2];
            var cut = new TabCut(a.X + still * upright.StartAlong, upright.StartDown, b.X - wide + still * upright.EndAlong, upright.EndDown);
            // The top is a little crooked, and a corner close to it goes down with it.
            double Under(double y, double down) => y + down * Math.Max(0, 1 - y / (high * 0.3));
            return (cut, new Point(low.X + still * upright.StartAlong * (1 - low.Y / high), Under(low.Y, upright.StartDown)), new Point(bend.X + still * upright.EndAlong * (1 - bend.Y / high), Under(bend.Y, upright.EndDown)));
        }

        /// <summary>The corners of the open tab that a part of it is in, in the part's own units.</summary>
        internal static Point[]? Around(FrameworkElement part)
        {
            for (DependencyObject? up = part; up is not null; up = VisualTreeHelper.GetParent(up))
            {
                var tab = up as IOpenTab ?? (up is Panel panel ? panel.Children.OfType<IOpenTab>().FirstOrDefault() : null);
                if (tab is null) continue;
                if (Corners(tab.Face) is not { } corners) return null;
                try
                {
                    var here = ((FrameworkElement)tab).TransformToVisual(part);
                    return corners.Select(corner => here.Transform(corner)).ToArray();
                }
                catch (InvalidOperationException) { return null; }   // not in the same tree yet
            }
            return null;
        }

        /// <summary>The largest part of a level box that keeps a distance from every edge of the tab.</summary>
        internal static Rect Fit(Point[] corners, Rect box, double clear)
        {
            double left = box.Left, top = box.Top, right = box.Right, bottom = box.Bottom;
            const double step = 0.1;
            // Each corner of the box that is too close moves in by the way that gains most.
            for (int turn = 0; turn < 400 && right - left > step && bottom - top > step; turn++)
            {
                bool moved = false;
                foreach (var (x, y) in new[] { (left, top), (right, top), (left, bottom), (right, bottom) })
                {
                    double here = Inside(corners, x, y);
                    if (here >= clear) continue;
                    moved = true;
                    double across = Inside(corners, x + step, y) - here, down = Inside(corners, x, y + step) - here;
                    if (Math.Abs(down) >= Math.Abs(across)) { if (down > 0) top += step; else bottom -= step; }
                    else if (across > 0) left += step;
                    else right -= step;
                }
                if (!moved) break;
            }
            return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        /// <summary>How far a point is inside the four edges, negative outside.</summary>
        internal static double Inside(Point[] corners, double x, double y)
        {
            double area = 0, least = double.PositiveInfinity;
            for (int i = 0; i < corners.Length; i++)
            {
                Point a = corners[i], b = corners[(i + 1) % corners.Length];
                area += a.X * b.Y - b.X * a.Y;
            }
            for (int i = 0; i < corners.Length; i++)
            {
                Point a = corners[i];
                Vector edge = corners[(i + 1) % corners.Length] - a;
                least = Math.Min(least, Math.Sign(area) * (edge.X * (y - a.Y) - edge.Y * (x - a.X)) / edge.Length);
            }
            return least;
        }

        /// <summary>The corners a marker stroke fills in the open tab that part is in, in part's own units. In a leaning tab both its ends
        /// follow the tab's edges, each as far from them as in an upright one, and it gets there as the tab leans.</summary>
        internal static Point[] StrokeRoom(FrameworkElement part, Point[] tab)
        {
            Point[] upright = Room(tab);
            if (LeanAround(part) is not { } found || !found.Lean.Open) return upright;
            var (lean, around) = found;
            double foot = Math.Max(tab[0].Y, tab[3].Y), roof = Math.Min(tab[1].Y, tab[2].Y), tall = foot - roof;
            double top = Math.Max(tab[1].Y, tab[2].Y) + Free + 0.5, low = foot - Free;
            if (!(tall > 0)) return upright;
            (double Top, double Low) Side(System.Collections.Generic.IReadOnlyList<(double X, double Y)> edge, int way)
            {
                double a = KillerFamily.Windowing.TitleTabs.Along(edge, (top - roof) / tall), b = KillerFamily.Windowing.TitleTabs.Along(edge, (low - roof) / tall), over = 0;
                // A corner that points inward pushes the whole end in.
                foreach (var (x, y) in edge)
                    if (y * tall + roof > top && y * tall + roof < low) over = Math.Max(over, way * (x - (a + (b - a) * (y * tall + roof - top) / (low - top))));
                double slope = (b - a) / (low - top), clear = way * (over + Free * Math.Sqrt(1 + slope * slope));
                return (a - lean.Left + clear, b - lean.Left + clear);
            }
            try
            {
                var here = around.TransformToVisual(part);
                if (here is null) return upright;
                double At(double x) => here.Transform(new Point(x, 0)).X;
                var (start, end) = (Side(lean.Start, 1), Side(lean.End, -1));
                var leaning = new[] { new Point(At(start.Top), top), new Point(At(end.Top), top), new Point(At(end.Low), low), new Point(At(start.Low), low) };
                // The upright tab is as wide as its place in the row.
                double from = At(0) + Free, to = At(around.RenderSize.Width) - Free;
                upright = new[] { new Point(from, top), new Point(to, top), new Point(to, low), new Point(from, low) };
                return leaning.Zip(upright, (one, other) => new Point(other.X + (one.X - other.X) * lean.Amount, one.Y)).ToArray();
            }
            catch (InvalidOperationException) { return upright; }   // not in the same tree yet
        }

        /// <summary>Whether a point is in a shape with straight edges.</summary>
        internal static bool Holds(Point[] corners, Point at)
        {
            bool inside = false;
            for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
                if (corners[i].Y > at.Y != corners[j].Y > at.Y && at.X < (corners[j].X - corners[i].X) * (at.Y - corners[i].Y) / (corners[j].Y - corners[i].Y) + corners[i].X) inside = !inside;
            return inside;
        }

        /// <summary>A filled shape with straight edges.</summary>
        internal static Geometry Shape(params Point[] corners) => Lines(true, corners);

        /// <summary>Whether this brush paints anything. On Linux Brushes.Transparent is one color too, but no SolidColorBrush.</summary>
#if NET48 || WINDOWS
        internal static bool Shows(Brush? brush) => brush is not null && brush is not SolidColorBrush { Color.A: 0 };
#else
        internal static bool Shows(Brush? brush) => brush is not null && brush is not Avalonia.Media.ISolidColorBrush { Color.A: 0 };
#endif

        /// <summary>A line through these points, open at its ends.</summary>
        internal static Geometry Line(params Point[] points) => Lines(false, points);

        private static Geometry Lines(bool filled, Point[] points)
        {
            var shape = new StreamGeometry();
            using (var pen = shape.Open())
            {
                pen.BeginFigure(points[0], filled, filled);
                foreach (Point point in points.Skip(1)) pen.LineTo(point, true, false);
            }
            shape.Freeze();
            return shape;
        }

        /// <summary>One pixel of this display, or two from 150% on, as thick as a border of 1 draws there.</summary>
        internal static double Hairline(Visual on)
        {
            double scale = VisualTreeHelper.GetDpi(on).DpiScaleX;
            return scale > 0 ? Math.Max(1, Math.Round(scale)) / scale : 1;
        }
    }

    /// <summary>
    /// A pane is a raised piece, as a button is, and its open tab is part of it: light at the top and the left, dark at the bottom and
    /// the right. Set Line on the pane's border in place of BorderBrush, to the key that BorderBrush had, and swap Line where the app
    /// swapped BorderBrush. While it is the theme's PaneBorderBrush the border has the two edges, and any other brush, such as the ring
    /// of the pane with the focus, is drawn as it is. 98SE and a Windows contrast theme (CutPaper) keep the line.
    /// <para>What floats over the window has the same edges: a menu, a flyout or a tooltip, whose Line is MenuBorderBrush, and the About
    /// card, whose Line is OverlayEdgeBrush. FlyoutCard has it already. A separator stays a BorderBrush or a Background.</para>
    /// <para>The border is 1 thick. One without a Background lies over the pane, and what is under it shows through its edges.</para>
    /// </summary>
    public sealed class PaneEdge
    {
        private PaneEdge() { }

#if NET48 || WINDOWS
        public static readonly DependencyProperty LineProperty = DependencyProperty.RegisterAttached(
            "Line", typeof(Brush), typeof(PaneEdge), new PropertyMetadata(null, OnChanged));
#else
        // XAML sets it, and there that takes a property that says its type.
        public static readonly Avalonia.AttachedProperty<Avalonia.Media.IBrush?> LineProperty =
            Avalonia.AvaloniaProperty.RegisterAttached<PaneEdge, Avalonia.StyledElement, Avalonia.Media.IBrush?>("Line");
        static PaneEdge()
        {
            LineProperty.Changed.AddClassHandler<Avalonia.StyledElement>((on, _) => { if (on is FrameworkElement pane) Follow(pane); });
            IsBarProperty.Changed.AddClassHandler<Avalonia.StyledElement>((on, _) => { if (on is FrameworkElement bar && GetLine(bar) is not null) Follow(bar); });
        }
#endif
        /// <summary>Set on a tool bar that has a Line: its light edge is as strong as a button's, not as soft as a pane's.</summary>
#if NET48 || WINDOWS
        public static readonly DependencyProperty IsBarProperty = DependencyProperty.RegisterAttached("IsBar", typeof(bool), typeof(PaneEdge), new PropertyMetadata(false, OnBar));
        private static void OnBar(DependencyObject on, DependencyPropertyChangedEventArgs e) { if (on is FrameworkElement bar && GetLine(bar) is not null) Follow(bar); }
#else
        public static readonly Avalonia.AttachedProperty<bool> IsBarProperty = Avalonia.AvaloniaProperty.RegisterAttached<PaneEdge, Avalonia.StyledElement, bool>("IsBar");
#endif
        public static bool GetIsBar(DependencyObject bar) => bar.GetValue(IsBarProperty) is true;
        public static void SetIsBar(DependencyObject bar, bool value) => bar.SetValue(IsBarProperty, value);

        public static Brush? GetLine(DependencyObject pane) => pane.GetValue(LineProperty) as Brush;
        public static void SetLine(DependencyObject pane, Brush? value) => pane.SetValue(LineProperty, value);

        // What the edges go by, besides the size.
        private static readonly DependencyProperty PaperProperty = DependencyProperty.RegisterAttached("Paper", typeof(object), typeof(PaneEdge), new PropertyMetadata(null, OnChanged));
        private static readonly DependencyProperty FillProperty = DependencyProperty.RegisterAttached("Fill", typeof(object), typeof(PaneEdge), new PropertyMetadata(null, OnChanged));
        private static readonly DependencyProperty SidesProperty = DependencyProperty.RegisterAttached("Sides", typeof(object), typeof(PaneEdge), new PropertyMetadata(null, OnChanged));
        private static readonly DependencyProperty TurnProperty =DependencyProperty.RegisterAttached("Turn", typeof(object), typeof(PaneEdge), new PropertyMetadata(null, OnChanged));
        private static readonly DependencyProperty FollowsProperty = DependencyProperty.RegisterAttached("Follows", typeof(bool), typeof(PaneEdge), new PropertyMetadata(false));
        // A hidden pane has no size, and none is reported when it comes back as large as it was.
        private static readonly DependencyProperty SizeProperty = DependencyProperty.RegisterAttached("Size", typeof(object), typeof(PaneEdge), new PropertyMetadata(null));

        private static void OnChanged(DependencyObject on, DependencyPropertyChangedEventArgs e) { if (on is FrameworkElement pane) Follow(pane); }

        private static void Follow(FrameworkElement pane)
        {
            if (pane.GetValue(FollowsProperty) is not true)
            {
                pane.SetValue(FollowsProperty, true);
                pane.SetResourceReference(PaperProperty, "CutPaper");
                BindingOperations.SetBinding(pane, FillProperty, Own(Border.BackgroundProperty));
                BindingOperations.SetBinding(pane, SidesProperty, Own(Border.BorderThicknessProperty));
                BindingOperations.SetBinding(pane, TurnProperty,Own(FrameworkElement.FlowDirectionProperty));
                pane.SizeChanged += (_, _) => Show(pane);
                pane.Loaded += (_, _) => Show(pane);   // only then it is known where in the window it is
            }
            Show(pane);
        }

        private static Binding Own(DependencyProperty property) => new() { Path = new PropertyPath(property), RelativeSource = RelativeSource.Self };

        private static void Show(FrameworkElement pane)
        {
            Brush? line = GetLine(pane);
            double wide = pane.ActualWidth, high = pane.ActualHeight, thick = CutTab.Hairline(pane);
            if (wide > 0 && high > 0) pane.SetValue(SizeProperty, new Size(wide, high));
            else if (pane.GetValue(SizeProperty) is Size last) (wide, high) = (last.Width, last.Height);
            bool raised = wide > 2 * thick && high > 2 * thick && Raises(pane, line);
            pane.SetValue(Border.BorderBrushProperty, raised ? Edges(wide, high, thick, pane.GetValue(SidesProperty) is Thickness sides ? sides : new Thickness(1), pane.FlowDirection == FlowDirection.RightToLeft, On(pane, pane.GetValue(FillProperty) as Brush, line), LightOver(pane)) : line);
        }

        /// <summary>Where the light at the right edge of Exposure's window covers a pane's line and its shadow, in the pane's units: they begin to
        /// fade at From and are gone at To. Null for a pane that isn't near that edge.</summary>
        internal static (double From, double To)? LightOver(FrameworkElement pane)
        {
            const double begins = 90, whole = 42;
            if (pane.TryFindResource("FilmMotif") is not true || Window.GetWindow(pane) is not { Owner: null } window) return null;
#if NET48 || WINDOWS
            if (window.Content is not FrameworkElement root || !root.IsAncestorOf(pane)) return null;
#else
            FrameworkElement root = window;
#endif
            double edge = root.TranslatePoint(new Point(root.ActualWidth, 0), pane).X, other = root.TranslatePoint(new Point(0, 0), pane).X, way = edge < other ? -1 : 1;
            var (from, to) = (edge - way * begins, edge - way * whole);
            return way > 0 ? from < pane.ActualWidth ? (from, to) : null : from > 0 ? (from, to) : null;
        }

        // One color up to the line between the two inner corners where the light meets the shade, and the other from there on. A side without a
        // line has its inner corners at its rim, so the sides next to it are of one color up to their ends.
        private static Brush Edges(double wide, double high, double thick, Thickness sides, bool mirrored, (Color Light, Color Dark) colors, (double From, double To)? over)
        {
            double left = sides.Left > 0 ? thick : 0, right = wide - (sides.Right > 0 ? thick : 0), top = sides.Top > 0 ? thick : 0, foot = high - (sides.Bottom > 0 ? thick : 0);
            if (over is { } light)
            {
                // Each side by itself, and the two that run toward the light fade into it.
                Color start = mirrored ? colors.Dark : colors.Light, end = mirrored ? colors.Light : colors.Dark;
                bool startGone = light.To < light.From, endGone = !startGone;
                var lines = new DrawingGroup();
                void Side(Color color, Rect area)
                {
                    if (!(area.Width > 0) || !(area.Height > 0)) return;
                    var fade = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = GradientPoint.Px(light.From, 0), EndPoint = GradientPoint.Px(light.To, 0) };
                    fade.GradientStops.Add(new GradientStop(color, 0));
                    fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
                    fade.Freeze();
                    lines.Children.Add(new GeometryDrawing { Brush = fade, Geometry = new RectangleGeometry(area) });
                }
                // Nothing all around, so the picture is as large as the pane.
                lines.Children.Add(new GeometryDrawing { Brush = Brushes.Transparent, Geometry = new RectangleGeometry(new Rect(0, 0, wide, high)) });
                Side(colors.Light, new Rect(0, 0, wide, top));
                Side(colors.Dark, new Rect(0, foot, wide, high - foot));
                if (!startGone || light.To < 0) Side(start, new Rect(0, top, left, foot - top));
                if (!endGone || light.To > wide) Side(end, new Rect(right, top, wide - right, foot - top));
                lines.Freeze();
#if NET48 || WINDOWS
                var all = new Rect(0, 0, wide, high);
                var drawn = new DrawingBrush(lines) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = all, ViewportUnits = BrushMappingMode.Absolute, Viewport = all };
#else
                var drawn = new DrawingBrush(lines) { Stretch = Stretch.Fill };
#endif
                drawn.Freeze();
                return drawn;
            }
            double across = foot - top, down = right - left, far = Math.Sqrt(across * across + down * down) * 20, x = (left + right) / 2, y = (top + foot) / 2;
            (across, down) = (mirrored ? -across / far : across / far, down / far);
            var brush = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = GradientPoint.Px(x - across, y - down), EndPoint = GradientPoint.Px(x + across, y + down),
            };
            brush.GradientStops.Add(new GradientStop(colors.Light, 0));
            brush.GradientStops.Add(new GradientStop(colors.Dark, 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>The key of the color a pane's artwork is drawn on, or null for one without any. ThemeMotif sets it.</summary>
        internal static Func<FrameworkElement, string?>? InkedOn { get; set; }

        // The lines of a pane, of a menu or whatever else floats over the window, and of the About card.
        private static readonly string[] Lines = { "PaneBorderBrush", "MenuBorderBrush", "OverlayEdgeBrush" };

        /// <summary>Whether a pane, a tab, a menu or a card whose outline has this brush is raised instead.</summary>
        internal static bool Raises(FrameworkElement on, Brush? line) => line is not null && on.TryFindResource("CutPaper") is true
            && Lines.Any(key => on.TryFindResource(key) is { } idle && (ReferenceEquals(line, idle) || line is SolidColorBrush a && idle is SolidColorBrush b && a.Color == b.Color));

        /// <summary>The two colors of a pane's edges, or a tool bar's (IsBar), on this fill. Artwork has no color of its own and counts as the face it is drawn on.
        /// In Exposure the light edge of a pane and of its open tab, whose <paramref name="line"/> is the pane's, has a touch of the accent
        /// and is as bright as without it.</summary>
        internal static (Color Light, Color Dark) On(FrameworkElement on, Brush? fill, Brush? line = null)
        {
            var (light, dark, face, strength) = Plain(on, fill);
            if (line is null || GetIsBar(on) || on.TryFindResource("FilmMotif") is not true || !ReferenceEquals(line, on.TryFindResource("PaneBorderBrush"))
                || ColorContrast.Middle(on.TryFindResource("PrimaryBrush")) is not { A: 255 } accent) return (light, dark);
            static double Bright(Color c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
            // Over the pane, white this strong is as bright as a gray of 187 that is a little stronger, and a gray can take a color.
            const double gray = 187, touch = 0.38;
            double of = Bright(accent), part = strength * (255 - Bright(face)) / (gray - Bright(face));
            byte Part(byte from, double by) => (byte)Math.Round(Math.Max(0, Math.Min(255, from + by)));
            return (light.A < 255 ? Color.FromArgb((byte)Math.Round(255 * Math.Min(1, part)), Part(187, touch * (accent.R - of)), Part(187, touch * (accent.G - of)), Part(187, touch * (accent.B - of)))
                : Color.FromRgb(Part(light.R, part * touch * (accent.R - of)), Part(light.G, part * touch * (accent.G - of)), Part(light.B, part * touch * (accent.B - of))), dark);
        }

        private static (Color Light, Color Dark, Color Face, double Strength) Plain(FrameworkElement on, Brush? fill)
        {
            bool bare = !CutTab.Shows(fill);
            Color face = ColorContrast.Middle(fill);
            if (!bare && face.A == 0 && InkedOn?.Invoke(on) is { } key) face = ColorContrast.Middle(on.TryFindResource(key));
            if (bare || face.A == 0) face = ColorContrast.Middle(on.TryFindResource("ContentPaneBrush"));
            var (light, dark) = GetIsBar(on) ? CutShape.Strength(ColorContrast.Lightness(face)) : CutShape.PaneStrength(ColorContrast.Lightness(face));
            return bare ? (Color.FromArgb((byte)Math.Round(255 * light), 255, 255, 255), Color.FromArgb((byte)Math.Round(255 * dark), 0, 0, 0), face, light)
                : (ColorContrast.Mix(face, Colors.White, light), ColorContrast.Mix(face, Colors.Black, dark), face, light);
        }
    }
}
