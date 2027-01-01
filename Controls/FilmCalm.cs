using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillerScan.Controls
{
    /// <summary>
    /// Where Exposure's film sinks into the dark. Nothing that is read or clicked stands on a sprocket hole or the splice, so the film
    /// fades out behind the logo, the title, the tabs and the buttons of a title bar, behind a toolbar's icons and behind the texts
    /// and controls of a footer. It shows in the free space between them. Where there is too little of that, there is no film.
    /// <para>It goes by where the controls really are, so an app marks nothing and a narrow window is right too. ThemeMotif asks for
    /// it again when the layout has changed and lays it over the film.</para>
    /// </summary>
    internal sealed class FilmCalm
    {
        /// <summary>How dark it gets, and over how long a way: the least, and the most where there is room for it.</summary>
        internal const double Dark = 0.96, Least = 45, Most = 90;

        // A toolbar is found by its row of buttons, at least this many, no further down than this.
        private const int Row = 3;
        private const double ToolbarsEnd = 130;

        /// <summary>One dark stretch: what it is behind, and how far the fade reaches past it at each side. Nothing at the window's edge.</summary>
        internal readonly record struct Stretch(Rect Behind, double Left, double Right);

        internal IReadOnlyList<Stretch> Stretches { get; }

        private FilmCalm(List<Stretch> stretches) => Stretches = stretches;

        /// <summary>The steps of the fade, from nothing to dark.</summary>
        internal static readonly (double At, double Alpha)[] Steps = Enumerable.Range(0, 9).Select(i => (i / 8.0, Dark * (i / 8.0) * (i / 8.0) * (3 - 2 * (i / 8.0)))).ToArray();

        /// <summary>The dark stretches of a window, or of a footer, which draws its film from its own corner. It gives back
        /// <paramref name="before"/> when nothing is in another place.</summary>
        internal static FilmCalm In(FrameworkElement root, bool footer, FilmCalm? before)
        {
            double wide = root.ActualWidth, high = footer ? root.ActualHeight : FilmInk.UpperEdgeHeight;
            var things = new List<Rect>();
            var buttons = new List<Rect>();
            int budget = 3000;
            Look(root);
            var all = new List<Stretch>();
            Bar(things, 0, high);
            // Each row of a toolbar's buttons. Their icons are small, so they need no more than a little room around them.
            foreach (var row in buttons.GroupBy(b => Math.Round((b.Y + b.Height / 2) / 8)).Where(r => r.Count() >= Row))
                Bar(row, Math.Max(high, row.Min(b => b.Top) - 4), row.Max(b => b.Bottom) + 4);
            if (before is not null && before.Stretches.SequenceEqual(all)) return before;
            return new FilmCalm(all);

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
                    double Soft(double free) => Math.Max(Least, Math.Min(Most, free / 3));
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
                    if (place.Top >= (footer ? high : ToolbarsEnd) || place.Bottom <= 0) continue;
                    bool inBar = place.Top < high - 4 && place.Bottom < high + 24, button = IsButton(on);
                    if (button || IsRead(on))
                    {
                        // A text often has more room than its words need.
                        if (on is TextBlock { TextAlignment: TextAlignment.Left } text && text.DesiredSize.Width is > 0 and var words && words < place.Width)
                            place = one.X <= other.X ? new Rect(place.X, place.Y, words, place.Height) : new Rect(place.Right - words, place.Y, words, place.Height);
                        if (inBar) things.Add(place);
                        else if (button && !footer && place.Width < 120) buttons.Add(place);
                        continue;
                    }
                    Look(on);
                }
            }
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
