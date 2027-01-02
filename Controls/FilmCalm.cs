using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>
    /// Where Exposure's film sinks into the dark. Nothing that is read or clicked stands on a sprocket hole or the splice, so the film
    /// fades out behind the logo, the title, the tabs and the buttons of a title bar, behind a toolbar's icons and behind the texts
    /// and controls of a footer. It shows in the free space between them. Where there is too little of that, there is no film.
    /// <para>It goes by where the controls really are, so an app marks nothing and a narrow window is right too. ThemeMotif asks for
    /// it again when the layout has changed and lays it over the film.</para>
    /// <para>A footer has the print of a film's rim there instead of holes, and so has a main window's title bar that asks for it.</para>
    /// <para>A sidebar has a row of film holes along the page, and that shows only where nothing is read or clicked too.</para>
    /// </summary>
    internal sealed class FilmCalm
    {
        /// <summary>How dark it gets, and over how long a way: the least, and the most where there is room for it.</summary>
        internal const double Dark = 0.96, Least = 45, Most = 90;

        // A toolbar is found by its row of buttons, at least this many, no further down than this.
        private const int Row = 3;
        private const double ToolbarsEnd = 130;

        // Where a text begins that says nothing of it. Avalonia has a word of its own for that.
#if NET48 || WINDOWS
        private const TextAlignment AtStart = TextAlignment.Left;
#else
        private const TextAlignment AtStart = TextAlignment.Start;
#endif

        /// <summary>One dark stretch: what it is behind, and how far the fade reaches past it at each side. Nothing at the window's edge.</summary>
        internal readonly record struct Stretch(Rect Behind, double Left, double Right);

        /// <summary>A free stretch of the row of holes that the sidebar has along the page. Way is -1 where the sidebar is at the page's left.
        /// The row fades at an end that something stands at.</summary>
        private readonly record struct Run(double Edge, int Way, double Begin, double Top, double Bottom, bool FadesTop, bool FadesBottom);

        /// <summary>The film's print beside the row, which stands sideways.</summary>
        private readonly record struct Words(string Text, double X, double Y);

        /// <summary>A piece of the print in a title bar or a footer: the film's name, a frame's number or a barcode. It is as strong as the
        /// film is where the piece is weakest, so a fade never cuts one.</summary>
        private readonly record struct Mark(string? Text, int Frame, bool Arrow, double X, double Strength);

        internal IReadOnlyList<Stretch> Stretches { get; }
        private readonly List<Run> _runs;
        private readonly List<Words> _print;
        private readonly List<Mark> _marks;

        /// <summary>The title bar asks for the print (ThemeMotif.EdgePrint), so there are no holes in it, also where no piece has room.</summary>
        internal bool HasPrint { get; }

        /// <summary>How high the film's upper edge is: that of the title bar with the print, which grows with the app's size.</summary>
        internal double Upper { get; }

        // How large the print is, and the middle of its line from the top of the bar.
        private readonly double _size, _line;

        private FilmCalm(List<Stretch> stretches, List<Run> runs, List<Words> print, List<Mark> marks, double? printed, double size, double line) =>
            (Stretches, _runs, _print, _marks, HasPrint, Upper, _size, _line) = (stretches, runs, print, marks, printed is not null, printed ?? FilmInk.UpperEdgeHeight, size, line);

        /// <summary>The steps of the fade, from nothing to dark.</summary>
        internal static readonly (double At, double Alpha)[] Steps = Enumerable.Range(0, 9).Select(i => (i / 8.0, Dark * (i / 8.0) * (i / 8.0) * (3 - 2 * (i / 8.0)))).ToArray();

        /// <summary>The dark stretches of a window, or of a footer, which draws its film from its own corner. It gives back
        /// <paramref name="before"/> when nothing is in another place.</summary>
        internal static FilmCalm In(FrameworkElement root, bool footer, FilmCalm? before)
        {
            double? printed = footer ? null : BarWithPrint(root);
            double wide = root.ActualWidth, high = footer ? root.ActualHeight : printed ?? FilmInk.UpperEdgeHeight;
            // A footer is lower than a title bar, and smaller letters couldn't be read there.
            double size = Math.Max(footer ? 1 : 0, high / FilmInk.UpperEdgeHeight);
            var things = new List<Rect>();
            var buttons = new List<Rect>();
            // What is read or clicked where the sidebar's row of holes and its print would be, and the rows of a list there. The holes show
            // in those beside their words, and the print doesn't.
            var beside = new List<Rect>();
            var rows = new List<Rect>();
            int budget = 2000;
            var page = footer || Window.GetWindow(root)?.Owner is not null ? null : PageOf(root, ref budget);
            Rect? strip = page is { } known ? new Rect(known.Way < 0 ? known.Edge - Strip - PrintRoom : known.Edge, 0, Strip + PrintRoom, root.ActualHeight) : null;
            budget = 5000;
            Look(root);
            var all = new List<Stretch>();
            Bar(things, 0, high);
            var marks = new List<Mark>();
            if (footer || printed is not null) Marks();
            // Each row of a toolbar's buttons. Their icons are small, so they need no more than a little room around them.
            foreach (var row in buttons.GroupBy(b => Math.Round((b.Y + b.Height / 2) / 8)).Where(r => r.Count() >= Row))
                Bar(row, Math.Max(high, row.Min(b => b.Top) - 4), row.Max(b => b.Bottom) + 4);
            var runs = new List<Run>();
            var print = new List<Words>();
            if (page is { } side) Holes(side.Edge, side.Way, side.Top);
            if (before is not null && before.Stretches.SequenceEqual(all) && before._runs.SequenceEqual(runs) && before._print.SequenceEqual(print)
                && before.HasPrint == printed is not null && before.Upper == (printed ?? before.Upper) && before._line == high / 2 && before._marks.SequenceEqual(marks)) return before;
            return new FilmCalm(all, runs, print, marks, printed, size, high / 2);

            void Marks()
            {
                var dark = all.ToList();
                double Clear(double x) => dark.Select(s =>
                {
                    double away = x < s.Behind.Left ? (s.Behind.Left - x) / Math.Max(1, s.Left) : x > s.Behind.Right ? (x - s.Behind.Right) / Math.Max(1, s.Right) : 0;
                    return away >= 1 ? 1 : away * away * (3 - 2 * away);
                }).DefaultIfEmpty(1).Min();
                int group = 0;
                for (int i = 0; i <= dark.Count; i++)
                {
                    // From one dark stretch to the next. The pieces begin where the film is nearly clear again.
                    double from = i == 0 ? 16 : dark[i - 1].Behind.Right + 0.75 * dark[i - 1].Right, to = i == dark.Count ? wide - FilmInk.LeakWide - 10 : dark[i].Behind.Left - 0.75 * dark[i].Left;
                    if (i < dark.Count && dark[i].Behind.Left <= 0 || i > 0 && dark[i - 1].Behind.Right >= wide) continue;
                    // Where not even one group has room, the number with its arrow stands alone in the middle. In a footer that is the film's
                    // name, with the number if that has room too, and nothing stands there without the name.
                    if (to - from < (BarsAt + BarsWide) * size)
                    {
                        if (footer)
                        {
                            double name = WideOf(Film, FilmSize) * size, both = (NumberAt + WideOf(Number(group), NumberSize)) * size, free = to - from;
                            if (free < name) continue;
                            double x = (from + to - (free < both ? name : both)) / 2;
                            Put(Film, false, x, name);
                            if (free >= both) Put(Number(group), true, x + ArrowAt * size, both - ArrowAt * size);
                            group++;
                            continue;
                        }
                        double number = (NumberAt - ArrowAt + WideOf(Number(group), NumberSize)) * size;
                        if (to - from >= number) Put(Number(group), true, (from + to - number) / 2, number);
                        group++;
                        continue;
                    }
                    for (double x = from; x < to; x += Group * size, group++)
                    {
                        Put(Film, false, x, WideOf(Film, FilmSize) * size);
                        Put(Number(group), true, x + ArrowAt * size, (NumberAt - ArrowAt + WideOf(Number(group), NumberSize)) * size);
                        Put(null, false, x + BarsAt * size, BarsWide * size);
                    }

                    void Put(string? text, bool arrow, double x, double length)
                    {
                        if (x + length <= to) marks.Add(new Mark(text, group, arrow, x, Math.Min(Clear(x), Clear(x + length))));
                    }
                }
            }

            void Holes(double edge, int way, double pageTop)
            {
                // From under the bars above the page to the foot of the window, where the footer covers it.
                double top = Math.Max(high, all.Select(s => s.Behind.Bottom).Where(y => y <= pageTop + 2).DefaultIfEmpty(0).Max()), bottom = root.ActualHeight;
                var row = new Rect(way < 0 ? edge - 30 : edge + 6, top, 24, Math.Max(0, bottom - top));
                double from = top;
                bool fades = false;
                foreach (Rect thing in beside.Where(b => Meet(b, row)).OrderBy(b => b.Top).Append(new Rect(0, bottom + 8, 0, 0)))
                {
                    bool last = thing.Top > bottom;
                    double to = Math.Min(bottom, thing.Top - 8);
                    if (to - from >= 3 * Step) runs.Add(new Run(edge, way, top, from, to, fades, !last));
                    if (thing.Bottom + 8 > from) (from, fades) = (thing.Bottom + 8, true);
                }
                foreach (var (words, down) in new[] { ("KILLER 400", 264.0), ("23A", 400.0), ("SAFETY FILM", 472.0) })
                {
                    double x = way < 0 ? edge - Strip - 14 : edge + Strip + 9, y = top + down;
                    var place = new Rect(x - 2, y - 6, 9, FilmInk.LengthOf(words) * PrintSize + 12);
                    if (runs.Any(r => place.Top > r.Top && place.Bottom < r.Bottom) && !beside.Concat(rows).Any(b => Meet(b, place))) print.Add(new Words(words, x, y));
                }
            }

            void Bar(IEnumerable<Rect> on, double top, double bottom)
            {
                var spans = new List<(double From, double To)>();
                foreach (Rect thing in on.OrderBy(t => t.Left))
                {
                    double from = Math.Max(0, Math.Floor(thing.Left) - 6), to = Math.Min(wide, Math.Ceiling(thing.Right) + 6);
                    // Too little room between two things for the film to come up and go down again.
                    if (spans.Count > 0 && from - spans[spans.Count - 1].To < 3 * Least) spans[spans.Count - 1] = (spans[spans.Count - 1].From, Math.Max(spans[spans.Count - 1].To, to));
                    else spans.Add((from, to));
                }
                for (int i = 0; i < spans.Count; i++)
                {
                    var (from, to) = spans[i];
                    if (from < 2 * Least) from = 0;
                    if (wide - to < 2 * Least) to = wide;
                    // In a footer the fades are short where a whole group of the print wouldn't fit between the long ones.
                    double Soft(double free) => Math.Max(Least, Math.Min(Most, free / 3)) is var far && footer && free - 1.5 * far < (BarsAt + BarsWide) * size ? Least : far;
                    double left = from == 0 ? 0 : Soft(from - (i > 0 ? spans[i - 1].To : 0)), right = to == wide ? 0 : Soft((i < spans.Count - 1 ? spans[i + 1].From : wide) - to);
                    all.Add(new Stretch(new Rect(from, top, Math.Max(0, to - from), Math.Max(0, bottom - top)), left, right));
                }
            }

            void Look(DependencyObject at)
            {
                int count = VisualTreeHelper.GetChildrenCount(at);
                for (int i = 0; i < count && budget-- > 0; i++)
                {
                    DependencyObject child = VisualTreeHelper.GetChild(at, i);
                    if (child is not FrameworkElement on) { Look(child); continue; }
                    if (!on.IsVisible || on.Opacity == 0 || on.ActualWidth <= 0 || on.ActualHeight <= 0) continue;
                    Point one = on.TranslatePoint(new Point(0, 0), root), other = on.TranslatePoint(new Point(on.ActualWidth, on.ActualHeight), root);
                    var place = new Rect(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Abs(other.X - one.X), Math.Abs(other.Y - one.Y));
                    bool up = place.Top < (footer ? high : ToolbarsEnd);
                    if (!up && !(strip is { } near && Meet(place, near)) || place.Bottom <= 0) continue;
                    bool inBar = place.Top < high - 4 && place.Bottom < high + 24, button = IsButton(on);
                    if (button || IsRead(on) || on.GetType().Name == "ScrollBar")
                    {
                        // A text often has more room than its words need.
                        if (on is TextBlock { TextAlignment: AtStart or TextAlignment.Left } text && text.DesiredSize.Width is > 0 and var words && words < place.Width)
                            place = one.X <= other.X ? new Rect(place.X, place.Y, words, place.Height) : new Rect(place.Right - words, place.Y, words, place.Height);
                        if (strip is { } at2 && Meet(place, at2)) beside.Add(place);
                        if (!up) continue;
                        if (inBar) things.Add(place);
                        else if (button && !footer && place.Width < 120) buttons.Add(place);
                        continue;
                    }
                    // A tab is taken as a whole, also between a short name and the X at its other end.
                    if (inBar && on is IOpenTab) things.Add(place);
                    if (strip is { } at3 && Meet(place, at3))
                    {
                        if (IsRow(on)) rows.Add(place);
                        // The open side tab is one piece, so no hole shows in it or is cut off at its edge.
                        if (on is SideTabFace && SideTabFace.GetIsOpen(on)) beside.Add(place);
                    }
                    Look(on);
                }
            }
        }

        /// <summary>The foot of the title bar that has the print, or null where no title bar asks for it. It is near the root, so this looks
        /// at the outer elements first.</summary>
        private static double? BarWithPrint(FrameworkElement root)
        {
            var next = new Queue<DependencyObject>();
            next.Enqueue(root);
            for (int budget = 1500; next.Count > 0 && budget > 0; budget--)
            {
                DependencyObject at = next.Dequeue();
                if (at is FrameworkElement on)
                {
                    if (!on.IsVisible) continue;
                    if (ThemeMotif.GetEdgePrint(on) && on.ActualHeight > 0)
                        return Math.Max(FilmInk.UpperEdgeHeight, Math.Min(ToolbarsEnd, Math.Round(on.TranslatePoint(new Point(0, on.ActualHeight), root).Y)));
                }
                int count = VisualTreeHelper.GetChildrenCount(at);
                for (int i = 0; i < count; i++) next.Enqueue(VisualTreeHelper.GetChild(at, i));
            }
            return null;
        }

        // ---- The print in the title bar and the footer ----------------------------------------------------------------------

        // The film's name, the arrow with the frame's number and the barcode: where each begins in its group, and how far apart groups are.
        private const string Film = "KILLER 400";
        private const double Group = 184, ArrowAt = 78.4, NumberAt = 89.6, BarsAt = 120, BarsWide = 44, FilmSize = 10.4, NumberSize = 12;

        // 21, 22A, 23, 24A and on.
        private static string Number(int group) => (21 + group % 16).ToString(System.Globalization.CultureInfo.InvariantCulture) + (group % 2 == 1 ? "A" : "");

        private static readonly Dictionary<(string, double), double> Widths = new();

        private static FormattedText LettersOf(string text, double size) => new(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(ThemeManager.KillerSansFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Brushes.Black, 1.0);

        private static double WideOf(string text, double size) =>
            Widths.TryGetValue((text, size), out double known) ? known : Widths[(text, size)] = LettersOf(text, size).BuildGeometry(new Point(0, 0)).Bounds.Width;

        /// <summary>The print, in the window's units and in an accent, which is given as its dark fill. Null where nothing has room.</summary>
        internal DrawingGroup? Print(Color fill)
        {
            if (_marks.Count == 0) return null;
            double size = _size, middle = _line / size;
            var group = new DrawingGroup();
            using (var dc = group.Open())
                foreach (var (text, frame, arrow, place, strength) in _marks)
                {
                    double x = place / size;
                    Brush Ink(int alpha) => Solid(Hued((byte)(alpha * strength), 226, 108, 34, fill));
                    if (text is null)
                    {
                        // The same bars for a frame every time.
                        uint next = (uint)(frame + 5) * 2654435761;
                        double Of(params double[] widths) { next = next * 1664525 + 1013904223; return widths[(next >> 16) % widths.Length]; }
                        Brush ink = Ink(135);
                        for (double at = x; at < x + BarsWide - 1;)
                        {
                            double bar = Math.Min(Of(1.2, 2.4, 3.6), x + BarsWide - at);
                            dc.DrawRectangle(ink, null, new Rect(at, middle - 5.6, bar, 11.2));
                            at += bar + Of(1.2, 2.4);
                        }
                        continue;
                    }
                    double words = x;
                    if (arrow)
                    {
                        dc.DrawGeometry(Ink(150), null, Triangle(x, middle));
                        words += NumberAt - ArrowAt;
                    }
                    var letters = LettersOf(text, arrow ? NumberSize : FilmSize);
                    Rect box = letters.BuildGeometry(new Point(0, 0)).Bounds;
                    dc.DrawGeometry(Ink(arrow ? 170 : 150), null, letters.BuildGeometry(new Point(words - box.X, middle - box.Y - box.Height / 2)));
                }
            group.Transform = new ScaleTransform(size, size);
            group.Freeze();
            return group;
        }

        private static Geometry Triangle(double x, double middle)
        {
            var shape = new StreamGeometry();
            using (var pen = shape.Open())
            {
                pen.BeginFigure(new Point(x, middle - 4.8), true, true);
                pen.LineTo(new Point(x + 7.2, middle), false, false);
                pen.LineTo(new Point(x, middle + 4.8), false, false);
            }
            shape.Freeze();
            return shape;
        }

        // ---- The row of film holes in the sidebar ---------------------------------------------------------------------------

        /// <summary>How wide the strip with the holes is, how far apart they are, and the least width of a sidebar that has them. One that
        /// is only a row of icons has none.</summary>
        private const double Strip = 36, Step = 41, Sidebar = 120;
        private const double PrintRoom = 16, PrintSize = 0.7;

        private static bool Meet(Rect a, Rect b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

        /// <summary>The side of the page that the sidebar is at: where the page begins there, which way the sidebar is from it, and how far
        /// down it begins. A page is found by its shadow (PaneShade, by its name, because not every app has one). Of two panes side by side
        /// it is the one next to the sidebar.</summary>
        private static (double Edge, int Way, double Top)? PageOf(FrameworkElement root, ref int budget)
        {
            (double Edge, double Top) left = (double.MaxValue, 0), right = (double.MinValue, 0);
            var next = new Queue<DependencyObject>();
            next.Enqueue(root);
            while (next.Count > 0 && budget-- > 0)
            {
                DependencyObject at = next.Dequeue();
                if (at is FrameworkElement { IsVisible: true } on && on.GetType().Name == "PaneShade")
                {
                    Point one = on.TranslatePoint(new Point(0, 0), root), other = on.TranslatePoint(new Point(on.ActualWidth, on.ActualHeight), root);
                    if (Math.Abs(other.Y - one.Y) < root.ActualHeight / 2) continue;
                    double top = Math.Min(one.Y, other.Y);
                    if (Math.Min(one.X, other.X) < left.Edge) left = (Math.Min(one.X, other.X), top);
                    if (Math.Max(one.X, other.X) > right.Edge) right = (Math.Max(one.X, other.X), top);
                    continue;
                }
                if (at is FrameworkElement { IsVisible: false }) continue;
                int count = VisualTreeHelper.GetChildrenCount(at);
                for (int i = 0; i < count; i++) next.Enqueue(VisualTreeHelper.GetChild(at, i));
            }
            if (left.Edge == double.MaxValue) return null;
            double free = root.ActualWidth - right.Edge;
            if (Math.Max(left.Edge, free) < Sidebar) return null;
            return left.Edge >= free ? (Math.Round(left.Edge), -1, left.Top) : (Math.Round(right.Edge), 1, right.Top);
        }

        /// <summary>The row of holes and the print beside it, in the window's units and in an accent, which is given as its dark fill. Null
        /// where there is no room for any.</summary>
        internal DrawingGroup? Holes(Color fill)
        {
            if (_runs.Count == 0) return null;
            const double soft = 30;
            var group = new DrawingGroup();
            using (var dc = group.Open())
            {
                foreach (var run in _runs)
                {
                    double near = Math.Min(run.Edge, run.Edge + run.Way * Strip), middle = run.Edge + run.Way * 18.4;
                    Brush Even(Color color)
                    {
                        double high = run.Bottom - run.Top, part = Math.Min(0.5, soft / high);
                        Color none = Color.FromArgb(0, color.R, color.G, color.B);
                        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = GradientPoint.Px(near, run.Top), EndPoint = GradientPoint.Px(near, run.Bottom) };
                        brush.GradientStops.Add(new GradientStop(run.FadesTop ? none : color, 0));
                        brush.GradientStops.Add(new GradientStop(color, part));
                        brush.GradientStops.Add(new GradientStop(color, 1 - part));
                        brush.GradientStops.Add(new GradientStop(run.FadesBottom ? none : color, 1));
                        brush.Freeze();
                        return brush;
                    }
                    dc.DrawRectangle(Even(Hued(34, 120, 66, 38, fill)), null, new Rect(near, run.Top, Strip, run.Bottom - run.Top));
                    dc.DrawRectangle(Even(Hued(60, 190, 110, 62, fill)), null, new Rect(run.Way < 0 ? near : near + Strip - 1, run.Top, 1, run.Bottom - run.Top));
                    for (double y = run.Begin + 8; y + 24 < run.Bottom; y += Step)
                    {
                        double strength = Math.Min(run.FadesTop ? (y - run.Top) / soft : 1, run.FadesBottom ? (run.Bottom - y - 24) / soft : 1);
                        if (y < run.Top || strength < 0.6) continue;
                        strength = Math.Min(1, strength);
                        dc.DrawGeometry(Solid(Hued((byte)(105 * strength), 150, 84, 48, fill)), null, new RectangleGeometry(new Rect(middle - 9.8, y - 0.8, 19.6, 25.6), 4.8, 4.8));
                        dc.DrawGeometry(Solid(Color.FromArgb((byte)(245 * strength), 7, 4, 3)), null, new RectangleGeometry(new Rect(middle - 9, y, 18, 24), 4, 4));
                    }
                }
                Brush ink = Solid(Hued(150, 214, 104, 34, fill));
                foreach (var (words, x, y) in _print)
                {
                    double all = FilmInk.LengthOf(words);
                    foreach (var (along, down, far) in FilmInk.Dots(words))
                        dc.DrawRectangle(ink, null, new Rect(x + down * PrintSize, y + (all - along - far) * PrintSize, PrintSize, far * PrintSize));
                }
            }
            group.Freeze();
            return group;
        }

        private static Brush Solid(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        // A color of the film in the accent's hue, as bright and as strong as it is in rust.
        private static Color Hued(byte alpha, int r, int g, int b, Color fill)
        {
            double bright = Math.Max(r, Math.Max(g, b)), strong = (bright - Math.Min(r, Math.Min(g, b))) / bright;
            double most = Math.Max(fill.R, Math.Max(fill.G, fill.B)), least = Math.Min(fill.R, Math.Min(fill.G, fill.B)), spread = Math.Max(1, most - least);
            byte Part(byte of) => (byte)Math.Round(bright * (1 - strong * (1 - (of - least) / spread)));
            return Color.FromArgb(alpha, Part(fill.R), Part(fill.G), Part(fill.B));
        }

        // A row of a list, which is clicked as a whole. By the name, because the apps have kinds of their own.
        private static bool IsRow(FrameworkElement on)
        {
            for (Type? kind = on.GetType(); kind is not null && kind != typeof(object); kind = kind.BaseType)
                if (kind.Name is "ListBoxItem" or "TreeViewItem" or "DataGridRow") return true;
            return false;
        }

        private static bool IsButton(FrameworkElement on) =>
#if NET48 || WINDOWS
            on is System.Windows.Controls.Primitives.ButtonBase;
#else
            on is Avalonia.Controls.Button;
#endif

        // Words, a picture, something to type in or to choose from, and the piece in an AppMark, by its name because not every app has one.
        private static bool IsRead(FrameworkElement on) =>
            on is TextBlock { Text.Length: > 0 } or TextBox or ComboBox or Image || VisualTreeHelper.GetParent(on)?.GetType().Name == "AppMark";
    }
}
