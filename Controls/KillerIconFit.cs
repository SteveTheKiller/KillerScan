#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace KillerFamily.Controls
{
    /// <summary>
    /// Fits a Killer icon (KillerIconShapes.cs) to the pixels it is shown on, so its edges are sharp at every size and scaling.
    /// <para>The drawings stand on a grid of 16, and at 20 pixels one step of it is 1.25. An edge that came to lie between two pixels
    /// was two gray ones. Here every straight edge moves to the nearest whole pixel, and everything between two edges moves along
    /// with them, so curves and slants stay smooth. Parts that are equally thick in the drawing get equally many pixels, the two
    /// halves of a symmetric icon too, and no gap closes. The outline is a whole number of pixels wide, at least one.</para>
    /// <para>It knows nothing of Windows, Linux or Android: paths go in and paths come out, and the three that draw them keep what they
    /// make of them. An icon is fitted once for each size in pixels.</para>
    /// </summary>
    internal static class KillerIconFit
    {
        /// <summary>In a dark theme, where white would glare: the outline from its top to its foot, and the light pieces inside a shape.</summary>
        internal const string SilverFrom = "#c0c0c0", SilverTo = "#808080", SilverColor = "#b8b8b8";

        /// <summary>An icon in pixels: its paths, how far its outline reaches, and the height its outline fades over.</summary>
        internal sealed record Fitted(KillerIconShape Shape, double Pixels, double Outline)
        {
            internal double GradientFrom => KillerIconShapes.GradientFrom * Pixels / KillerIconShapes.Box;
            internal double GradientTo => KillerIconShapes.GradientTo * Pixels / KillerIconShapes.Box;
        }

        /// <summary>From this size on nobody sees the difference, and a slant of the drawing is one.</summary>
        private const int Largest = 96;

        private static readonly Dictionary<(string, int), Fitted> Ready = new();
        /// <summary>How many icons were fitted so far. A test asks that.</summary>
        internal static int Count => Ready.Count;

        /// <summary>The icon of that name for a box of this many pixels.</summary>
        internal static Fitted For(string name, int pixels)
        {
            if (Ready.TryGetValue((name, pixels), out var ready)) return ready;
            return Ready[(name, pixels)] = Fit(KillerIconShapes.ByName[name], pixels);
        }

        private static Fitted Fit(KillerIconShape shape, int pixels)
        {
            double unit = pixels / KillerIconShapes.Box;
            // The footer's icons stand side by side: their outline is one pixel at 20, and those that fill the field all get the same size.
            double reach = shape.Footer ? KillerIconShapes.Box / 20 : KillerIconShapes.Outline;
            double outline = pixels > Largest ? reach * unit : Math.Max(1, Math.Round(reach * unit));
            List<List<double[]>> body = Read(shape.Body), light = Read(shape.Light), over = Read(shape.Over), overLight = Read(shape.OverLight), mark = Read(shape.Mark);
            // What lies over the rest is a picture of its own, and a mark belongs to what it lies on.
            var below = body.Concat(light).Concat(over.Count == 0 ? mark : new()).ToList();
            var above = over.Concat(overLight).Concat(over.Count == 0 ? new() : mark).ToList();
            foreach (var part in new[] { below, above })
            {
                if (part.Count == 0) continue;
                if (pixels > Largest) { foreach (double[] point in part.SelectMany(p => p)) (point[0], point[1]) = (point[0] * unit, point[1] * unit); }
                else
                    // With every detail on whole pixels some pictures would get larger or smaller. Those fit only their longer sides.
                    foreach (double shortest in Details)
                    {
                        var group = new Group(part, unit, pixels, outline, shortest, shape.Footer);
                        if (!group.Fits() && shortest < Details[Details.Length - 1]) continue;
                        group.Move();
                        break;
                    }
            }
            return new Fitted(new KillerIconShape(Write(body), Write(light), Write(over), Write(overLight), Write(mark), shape.MarkColor), pixels, outline);
        }

        // ---- the edges of one picture and where they go ------------------------------------------------------------

        private const double Slack = 0.17;      // an edge cut by hand is up to this much out of straight
        private const double Alike = 0.1;       // two thicknesses this close are the same one
        private static readonly double[] Details = { 0.7, 1.5, 3.5 };   // a side shorter than this is part of a curve, or a detail

        /// <summary>A straight edge, or a few that stand on the same line: from Low to High in the drawing.</summary>
        private sealed class Edge { internal double Low, High; internal int At; internal double Middle => (Low + High) / 2; }

        /// <summary>The same distance between two edges, wherever it is in the picture.</summary>
        private sealed class Step { internal double Wanted, Sum; internal bool Part; internal int Times, Pixels, Open; internal int Least => Open > 0 ? Open : Part || Wanted >= 0.5 ? 1 : 0; }

        private sealed class Group
        {
            private readonly List<List<double[]>> _parts;
            private readonly double _unit, _outline, _shortest;
            private readonly int _pixels;
            private readonly bool _footer;
            private readonly List<Edge>[] _edges = { new(), new() };
            private readonly List<Step>[] _between = { new(), new() };
            private readonly List<Step> _steps = new();
            private readonly HashSet<Step> _gaps = new();
            // The first and the last edge of every part, in each direction, and how long it is there.
            private readonly List<(int Axis, int From, int To, double Long)> _spans = new();
            private readonly List<(int A, int B)> _equal = new();
            // The outermost edges in each direction, and how far apart they are.
            private readonly List<(Edge From, Edge To, double Wide)> _whole = new();

            internal Group(List<List<double[]>> parts, double unit, int pixels, double outline, double shortest, bool footer)
            {
                (_parts, _unit, _pixels, _outline, _shortest, _footer) = (parts, unit, pixels, outline, shortest, footer);
                foreach (int axis in new[] { 0, 1 })
                {
                    Find(axis);
                    Measure(axis);
                    var edges = _edges[axis];
                    _whole.Add((edges[0], edges[edges.Count - 1], edges[edges.Count - 1].Middle - edges[0].Middle));
                }
                for (int a = 0; a < _spans.Count; a++)
                    for (int b = a + 1; b < _spans.Count; b++)
                        if (Math.Abs(_spans[a].Long - _spans[b].Long) <= Alike) _equal.Add((a, b));
            }

            private void Find(int axis)
            {
                var found = new List<double>();
                foreach (var part in _parts)
                {
                    var own = new List<double>();
                    for (int i = 0; i < part.Count; i++)
                    {
                        double[] from = part[i], to = part[(i + 1) % part.Count];
                        double off = Math.Abs(to[axis] - from[axis]), along = Math.Abs(to[1 - axis] - from[1 - axis]);
                        if (along >= _shortest && off <= Slack && off <= 0.11 * along) { own.Add(from[axis]); own.Add(to[axis]); }
                    }
                    // A curve ends on a whole pixel too, but not the curves of a letter: there would be no room for them all. The tip of
                    // something slanted doesn't, or it would pull a circle around it out of shape.
                    double low = part.Min(p => p[axis]), high = part.Max(p => p[axis]);
                    if (high - low >= 3 * _shortest)
                        for (int i = 0; i < part.Count; i++)
                        {
                            double end = part[i][axis], before = part[(i + part.Count - 1) % part.Count][axis], after = part[(i + 1) % part.Count][axis];
                            if ((end == low || end == high) && Math.Abs(before - end) <= Slack && Math.Abs(after - end) <= Slack && !own.Any(v => Math.Abs(v - end) <= Slack)) own.Add(end);
                        }
                    found.AddRange(own);
                }
                // The picture itself always begins and ends on one.
                foreach (double end in new[] { _parts.Min(part => part.Min(p => p[axis])), _parts.Max(part => part.Max(p => p[axis])) })
                    if (!found.Any(v => Math.Abs(v - end) <= Slack)) found.Add(end);
                found.Sort();
                foreach (double value in found)
                {
                    if (_edges[axis].LastOrDefault() is { } last && value - last.Low <= Slack) last.High = value;
                    else _edges[axis].Add(new Edge { Low = value, High = value });
                }
            }

            private void Measure(int axis)
            {
                var edges = _edges[axis];
                int Of(double value)
                {
                    int best = 0;
                    for (int i = 1; i < edges.Count; i++) if (Math.Abs(edges[i].Middle - value) < Math.Abs(edges[best].Middle - value)) best = i;
                    return best;
                }
                var thick = new HashSet<int>();
                foreach (var part in _parts)
                {
                    double low = part.Min(p => p[axis]), high = part.Max(p => p[axis]);
                    int from = Of(low), to = Of(high);
                    if (Math.Abs(edges[from].Middle - low) > Slack || Math.Abs(edges[to].Middle - high) > Slack) continue;
                    _spans.Add((axis, from, to, edges[to].Middle - edges[from].Middle));
                    if (to == from + 1) thick.Add(from);
                }
                for (int i = 0; i + 1 < edges.Count; i++)
                {
                    double wide = edges[i + 1].Middle - edges[i].Middle;
                    bool part = thick.Contains(i);
                    var step = _steps.FirstOrDefault(s => s.Part == part && Math.Abs(s.Sum / s.Times - wide) <= Alike);
                    if (step is null) _steps.Add(step = new Step { Part = part });
                    step.Sum += wide;
                    step.Times++;
                    _between[axis].Add(step);
                    double middle = (edges[i].Middle + edges[i + 1].Middle) / 2;
                    if (_footer && wide > 2.5 && !_parts.Any(p => p.Min(q => q[axis]) < middle && p.Max(q => q[axis]) > middle)) _gaps.Add(step);
                }
            }

            /// <summary>Finds the best place for every edge, and says whether the picture and its parts keep their sizes there.</summary>
            internal bool Fits()
            {
                foreach (var step in _steps) step.Wanted = step.Sum / step.Times * _unit;
                // Between two parts of a footer icon the ground shows, whatever their outlines take of it.
                if (_footer) foreach (var step in _steps) step.Open = !step.Part && _gaps.Contains(step) ? 2 * (int)_outline + 1 : 0;
                foreach (var step in _steps) step.Pixels = Math.Max(step.Least, (int)Math.Round(step.Wanted));
                // A pixel or two more or less in one distance, or in two at once: the best of all those, until none is better.
                double now = Cost();
                while (true)
                {
                    double best = now - 1e-6;
                    (Step One, int More, Step Two, int Other)? found = null;
                    for (int a = 0; a < _steps.Count; a++)
                        for (int b = a; b < _steps.Count; b++)
                            foreach (var (more, other) in a == b ? Alone : Both)
                            {
                                Step one = _steps[a], two = _steps[b];
                                if (one.Pixels + more < one.Least || two.Pixels + other < two.Least) continue;
                                one.Pixels += more;
                                two.Pixels += other;
                                double then = Cost();
                                if (then < best) (best, found) = (then, (one, more, two, other));
                                one.Pixels -= more;
                                two.Pixels -= other;
                            }
                    if (found is not { } change) break;
                    change.One.Pixels += change.More;
                    change.Two.Pixels += change.Other;
                    now = Cost();
                }
                Cost();
                return _whole.All(whole => Math.Abs(whole.To.At - whole.From.At - whole.Wide * _unit) <= 1.45)
                    && _spans.All(span => Math.Abs(_edges[span.Axis][span.To].At - _edges[span.Axis][span.From].At - span.Long * _unit) <= 1.3);
            }

            internal void Move()
            {
                foreach (int axis in new[] { 0, 1 })
                    foreach (double[] point in _parts.SelectMany(p => p)) point[axis] = Place(_edges[axis], point[axis]);
            }

            private static readonly (int, int)[] Alone = { (1, 0), (-1, 0) };
            private static readonly (int, int)[] Both = { (1, -1), (-1, 1), (1, 1), (-1, -1), (2, -1), (-2, 1), (1, -2), (-1, 2) };

            // How far the picture is from the drawing with these distances. Puts the edges there.
            private double Cost()
            {
                double cost = 0;
                foreach (var step in _steps)
                {
                    double off = step.Pixels - step.Wanted;
                    cost += step.Times * off * off * (step.Part ? 3 : 1);
                }
                foreach (int axis in new[] { 0, 1 })
                {
                    var edges = _edges[axis];
                    int at = 0;
                    for (int i = 0; i < edges.Count; i++)
                    {
                        if (i > 0) at += _between[axis][i - 1].Pixels;
                        edges[i].At = at;
                    }
                    double shift = ((edges[0].Middle + edges[edges.Count - 1].Middle) * _unit - at) / 2;   // in the middle of where it was
                    // Exactly between two places it goes to the upper left one, in both directions alike.
                    int first = (int)Math.Ceiling(shift - 0.5 - 1e-6);
                    first = Math.Max(Math.Min(first, _pixels - (int)_outline - at), (int)_outline);
                    foreach (var edge in edges)
                    {
                        edge.At += first;
                        double off = edge.At - first + shift - edge.Middle * _unit;
                        cost += 0.35 * off * off;
                    }
                    if (at > _pixels - 2 * _outline) cost += 50 * (at - _pixels + 2 * _outline);
                }
                // What is the same on both sides stays so, or a hand of the clock would push its circle out of shape.
                if (_footer)
                    foreach (var edges in _edges)
                        for (int i = 0; i < edges.Count; i++)
                            for (int j = i; j < edges.Count; j++)
                                if (Math.Abs(edges[i].Middle + edges[j].Middle - KillerIconShapes.Box) <= Slack) cost += 30 * Math.Abs(edges[i].At + edges[j].At - _pixels);
                int Long(int span) => _edges[_spans[span].Axis][_spans[span].To].At - _edges[_spans[span].Axis][_spans[span].From].At;
                foreach (var (a, b) in _equal) { int off = Long(a) - Long(b); cost += 3 * off * off; }
                // Every part stays about as large as it is, such as a letter, whose strokes are less than a pixel apart.
                for (int i = 0; i < _spans.Count; i++) { double off = Long(i) - _spans[i].Long * _unit; cost += off * off; }
                // The picture stays as large as it is, whatever its details need.
                foreach (var (from, to, wide) in _whole)
                {
                    double off = to.At - from.At - wide * _unit;
                    cost += 8 * off * off;
                    if (_footer && wide > 11.1) cost += 400 * Math.Abs(to.At - from.At - Full(wide));
                }
                return cost;
            }

            /// <summary>How long a side is that fills the field, in whole pixels: the nearest length that leaves as much room before it as after it.</summary>
            private int Full(double wide)
            {
                int least = (int)Math.Floor(wide * _unit);
                if ((_pixels - least) % 2 != 0) least--;
                return wide * _unit - least > 1 + 1e-6 ? least + 2 : least;
            }

            private double Place(List<Edge> edges, double value)
            {
                if (value < edges[0].Low) return edges[0].At + (value - edges[0].Low) * _unit;
                for (int i = 0; i < edges.Count; i++)
                {
                    Edge edge = edges[i];
                    if (value <= edge.High) return edge.At;
                    if (i + 1 == edges.Count) return edge.At + (value - edge.High) * _unit;
                    Edge next = edges[i + 1];
                    if (value < next.Low) return edge.At + (value - edge.High) / (next.Low - edge.High) * (next.At - edge.At);
                }
                return value * _unit;
            }
        }

        // ---- paths ---------------------------------------------------------------------------------------------------

        // Every path is made of closed figures with straight sides: M x,y L x,y ... Z.
        private static List<List<double[]>> Read(string path)
        {
            var parts = new List<List<double[]>>();
            foreach (string figure in path.Split(new[] { 'Z' }, StringSplitOptions.RemoveEmptyEntries))
                parts.Add(figure.Substring(1).Split('L').Select(point =>
                {
                    string[] at = point.Split(',');
                    return new[] { double.Parse(at[0], CultureInfo.InvariantCulture), double.Parse(at[1], CultureInfo.InvariantCulture) };
                }).ToList());
            return parts;
        }

        private static string Write(List<List<double[]>> parts)
        {
            var path = new StringBuilder();
            foreach (var part in parts)
            {
                for (int i = 0; i < part.Count; i++)
                    path.Append(i == 0 ? 'M' : 'L').Append(part[i][0].ToString("0.###", CultureInfo.InvariantCulture)).Append(',').Append(part[i][1].ToString("0.###", CultureInfo.InvariantCulture));
                path.Append('Z');
            }
            return path.ToString();
        }
    }
}
