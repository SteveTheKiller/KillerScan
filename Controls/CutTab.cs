#nullable enable
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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

    /// <summary>
    /// An open tab's face in the tab's own units: its foot from one end to the other, and the far corner over the first end.
    /// The corners are the far ones, and the curves are those at the foot, 0 for a side that runs straight into the page.
    /// A tab cut from paper has neither, and Cut says how it is cut.
    /// </summary>
    internal sealed record TabFace(Point Start, Point End, Point Far, double StartCorner, double EndCorner, double StartCurve, double EndCurve, TabCut? Cut = null);

    /// <summary>
    /// The open tab looks cut from paper by hand: four straight edges, none of them quite level or upright. TabSurfaceBorder
    /// draws it across the top and SideTabFace down the side, PaneShade runs the shadow around it, and MarkerBack keeps its
    /// stroke inside. Which of the five cuts a tab has goes by its place in the row, so it keeps it from one start to the next.
    /// <para>The theme's CutPaper key says whether tabs are cut. 98SE and a Windows contrast theme have it false.</para>
    /// </summary>
    public static class CutTab
    {
        /// <summary>How far the tab at the page's end hangs past it.</summary>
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

        /// <summary>The cut for a place. A tab on the page's end hangs over it there.</summary>
        internal static TabCut For(int place, bool onStart, bool onEnd)
        {
            TabCut cut = Cuts[Math.Max(0, place) % Cuts.Length];
            return new TabCut(onStart ? -Hang : cut.StartAlong, cut.StartDown, onEnd ? Hang : cut.EndAlong, cut.EndDown);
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
        /// end, and the foot's end. Null for a tab that is not cut.</summary>
        internal static Point[]? Corners(TabFace? face)
        {
            if (face?.Cut is not { } cut) return null;
            Vector along = face.End - face.Start, up = face.Far - face.Start;
            double tall = up.Length;
            along /= along.Length;
            up /= tall;
            return new[]
            {
                face.Start, face.Start + along * cut.StartAlong + up * (tall - cut.StartDown),
                face.End + along * cut.EndAlong + up * (tall - cut.EndDown), face.End,
            };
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

        /// <summary>A filled shape with straight edges.</summary>
        internal static Geometry Shape(params Point[] corners) => Lines(true, corners);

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
}
