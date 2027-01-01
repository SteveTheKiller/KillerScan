#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace KillerFamily.Theming;

/// <summary>The marker stroke's outline in layout units: the same numbers for WPF, Avalonia, the phones and the sites' script.
/// Every heading gets its own stroke, picked from its own words. Nothing here is drawn or asks for a type of either, so any
/// project can compile this file alone.</summary>
internal static class MarkerStroke
{
    /// <summary>0 is the lighter fraying, up to 13 px; 1 is the heavy one, from 20 px.</summary>
    internal static double Fray(double fontSize) => Within((fontSize - 13) / 7, 0, 1);

    // .NET Framework has no Math.Clamp.
    private static double Within(double value, double least, double most) => Math.Max(least, Math.Min(most, value));

    /// <summary>How far the stroke may reach past the words: left, above and below, right.</summary>
    internal static (double Left, double Edge, double Right) Reach(double lineHeight, double fray)
    {
        double h = lineHeight + 4;
        return (Math.Round(4 + h * (.3 + .13 * fray)), Math.Round(1 + h * .07), Math.Round((5 + h * (.5 + .3 * fray)) * 1.15));
    }

    /// <summary>The same for a heading, whose stroke is the open tab's: the room a tab gives it at 13 px, and more with the size.</summary>
    internal static (double Left, double Edge, double Right) HeadingReach(double fontSize) => (7 * fontSize / 13, 3, 8 * fontSize / 13);

    /// <summary>A ring of pencil around a heading stands further off than a stroke behind it, so that it can be round.</summary>
    internal static (double Left, double Edge, double Right) RingReach(double fontSize) => (7.5 * fontSize / 13, Math.Round(.3 * fontSize), 8 * fontSize / 13);

    private static uint Hash(string s) { uint h = 2166136261; foreach (char c in s) h = unchecked((h ^ c) * 16777619); return h; }

    private static Func<double> Random(uint start)
    {
        uint q = start;
        return () => { unchecked { q += 0x6D2B79F5; uint t = (q ^ q >> 15) * (1 | q); t = t + (t ^ t >> 7) * (61 | t) ^ t; return (t ^ t >> 14) / 4294967296.0; } };
    }

    /// <summary>What the eye sees: 0, 1 length of the left and right end; 2, 3 how much of the strands;
    /// 4, 5 the shape of each end; 6 tilt; 7, 8 streaks above and below.</summary>
    internal static double[] Look(string key)
    {
        var r = Random(Hash(key));
        double rough = r(), left = rough < .35 ? 1 + .2 * r() : .6 + .4 * r(), right = rough < .35 ? .55 + .15 * r() : .8 + .35 * r();
        return [left, right, .7 + .3 * r(), .7 + .3 * r(), Math.Floor(r() * 6), Math.Floor(r() * 6), (r() < .5 ? -1 : 1) * (.25 + .75 * r()), Math.Floor(r() * 4), Math.Floor(r() * 4)];
    }

    internal static bool Alike(double[] a, double[] b)
    {
        double d = Math.Abs(a[0] - b[0]) * 1.6 + Math.Abs(a[1] - b[1]) * 1.6 + Math.Abs(a[2] - b[2]) + Math.Abs(a[3] - b[3]) + Math.Abs(a[6] - b[6]) * .5;
        d += (a[4] != b[4] ? .35 : 0) + (a[5] != b[5] ? .5 : 0) + (a[7] != b[7] ? .15 : 0) + (a[8] != b[8] ? .15 : 0);
        return d < 1;
    }

    /// <summary>A look too close to one of the headings beside it is passed over for the next.</summary>
    internal static string Pick(string key, IReadOnlyList<double[]> near)
    {
        string k = key;
        for (int n = 1; n < 40 && (near.Any(o => Alike(Look(k), o)) || near.Skip(near.Count - 3).Any(o => o[5] == Look(k)[5])); n++) k = key + "#" + n;
        return k;
    }

    /// <summary>Closed shapes as x, y, x, y. Width and height include the reach.</summary>
    internal static List<double[]> Shapes(double w, double h, string key, double fray) => Shapes(w, h, key, fray, 0);

    private const double TitleSize = 22.52, Inset = 8;

    /// <summary>How far a wordmark's stroke reaches back under the word before it, and past its own end.</summary>
    internal static double WordBack(double size) => size * .38;
    internal static double WordPast(double size) => size * .4;

    /// <summary>The stroke of a wordmark, from the left edge of its marked word: the same at every size. The solid ink begins
    /// at that edge. Only a few thin strands run back under the last letter of the word before it, so that letter stays easy
    /// to read. The right end stays clear of what follows.</summary>
    internal static List<double[]> Wordmark(double wide, double high, double size, string key)
    {
        double k = size / TitleSize, back = WordBack(TitleSize);
        var shapes = Shapes(wide / k + back + WordPast(TitleSize), high / k, key, .2, back);
        foreach (double[] p in shapes)
            for (int i = 0; i < p.Length; i += 2) { p[i] = (p[i] - back) * k; p[i + 1] *= k; }
        return shapes;
    }

    /// <summary>The stroke behind a tab's name. A tab has little room beside its words, so both ends stay within 7 px on the
    /// left and 8 on the right, and the body reaches the whole name.</summary>
    internal static List<double[]> Behind(double w, double h, string key) => Shapes(w, h, key, 0, 0, true);

    /// <summary>A ring of grease pencil drawn around the words instead of a stroke behind them, for the same space as Behind. It is
    /// rounder around a short word and flatter around a long one, so its corners never cross the letters. The hand starts at the
    /// left, goes once around and ends a little past its start, beside the first line. The pencil is equally thick at every length.</summary>
    internal static List<double[]> Ring(double w, double h, string key, bool tab = false)
    {
        var r = Random(Hash("ring " + key));
        double U(double a, double b) => a + (b - a) * r();
        double thick = Within(h * .085, 1.7, 3.6), rx = w / 2 - thick / 2 - .4, ry = h / 2 - thick / 2 - .4;
        double square = Within(2.1 + .17 * w / h, 2.2, 5), from = Math.PI + U(.05, .4), around = Math.PI * 2 + U(.35, .8);
        double lean = U(-.035, .035) * Math.Min(1, 4 * h / w), one = U(0, 6), two = U(0, 6), miss = U(.08, .15);
        // Around a whole tab, whose words begin near its end and have little room above them: straighter, and with fuller corners.
        double loose = 1;
        if (tab && w > 3 * h) (loose, square) = (.3, Math.Max(square, 7.5));
        (lean, miss) = (lean * loose, miss * loose);
        int n = Math.Max(48, (int)((w + h) / 5));
        var line = new (double X, double Y, double Half)[n + 1];
        for (int i = 0; i <= n; i++)
        {
            double t = (double)i / n, a = from + around * t, c = Math.Cos(a), s = Math.Sin(a);
            // It starts further in and drifts out to the edge, so the two ends lie side by side.
            double reach = 1 - miss * Math.Pow(1 - t, 3) - .035 * loose * (1 + Math.Sin(a * 2 + one));
            double x = w / 2 + rx * (1 - (1 - reach) * Math.Min(1, 2.4 * h / w)) * Math.Sign(c) * Math.Pow(Math.Abs(c), 2 / square);
            double y = h / 2 + ry * reach * Math.Sign(s) * Math.Pow(Math.Abs(s), 2 / square) + lean * (x - w / 2);
            double press = Math.Min(1, Math.Min(t * 14 + .35, (1 - t) * 9 + .2));
            line[i] = (x, Within(y, thick / 2, h - thick / 2), thick / 2 * press * (.9 + .1 * Math.Sin(t * 23 + two)));
        }
        // Short pieces that overlap and all turn the same way, so filled together they are one line.
        var shapes = new List<double[]>();
        for (int i = 0; i < n; i++)
        {
            var (ax, ay, ah) = line[i];
            var (bx, by, bh) = line[i + 1];
            double dx = bx - ax, dy = by - ay, far = Math.Sqrt(dx * dx + dy * dy);
            if (far < .01) continue;
            dx /= far; dy /= far;
            double over = Math.Min(.5, ah / 2);
            (ax, ay, bx, by) = (ax - dx * over, ay - dy * over, bx + dx * over, by + dy * over);
            shapes.Add([ax - dy * ah, ay + dx * ah, ax + dy * ah, ay - dx * ah, bx + dy * bh, by - dx * bh, bx - dy * bh, by + dx * bh]);
        }
        return shapes;
    }

    /// <summary>The stroke that fills the open tab, for the room inside the tab's edges. The tab says how large it is, and the name
    /// only which one. A wider tab gets a longer body between the same two ends, so it doesn't change its shape with every pixel
    /// while a window is made wider, and a higher one gets more strands and not thicker ones.</summary>
    internal static List<double[]> InTab(double w, double h, string key)
    {
        const double step = 90, end = 12;
        double drawn = Math.Max(1, Math.Ceiling(w / step)) * step, less = drawn - w;
        var shapes = Shapes(drawn, h, key, 0, 0, true, 16);
        foreach (double[] p in shapes)
            for (int i = 0; i < p.Length; i += 2)
                p[i] = p[i] > drawn - end ? p[i] - less : p[i] > end ? end + (p[i] - end) * (w - 2 * end) / (drawn - 2 * end) : p[i];
        return shapes;
    }

    private static List<double[]> Shapes(double w, double h, string key, double fray, double back, bool close = false, double strands = 9)
    {
        double[] v = Look(key);
        var r = Random(Hash("ends " + key));
        double U(double a, double b) => a + (b - a) * r();
        var shapes = new List<double[]>();
        bool stray = h >= 18;
        double top = stray ? Math.Max(1.6, h * (.095 + .035 * fray)) : .6;
        bool word = back > 0;
        double left = word ? back : 3 + h * (.3 + .15 * fray), right = word ? WordPast(TitleSize) - 1.5 : (4 + h * (.55 + .32 * fray)) * 1.15, tilt = v[6] * Math.Min(h * .1, w * .02);
        if (close) { left = 7; right = 8; }
        void Add(params double[] p)
        {
            for (int i = 0; i < p.Length; i += 2) p[i + 1] = Within(p[i + 1] + tilt * (.5 - p[i] / w), 0, h);
            shapes.Add(p);
        }

        // The body, solid behind the words.
        double x0 = left, x1 = w - right;
        int n = Math.Max(3, (int)((x1 - x0) / 18));
        var body = new List<double>();
        for (int i = 0; i <= n; i++) { body.Add(x0 + (x1 - x0) * i / n); body.Add(top + (i == 0 || i == n ? 0 : U(-.6, .4))); }
        for (int i = n; i >= 0; i--) { body.Add(x0 + (x1 - x0) * i / n); body.Add(h - top + (i == 0 || i == n ? 0 : U(-.4, .6))); }
        Add(body.ToArray());

        double Round(double x) => Math.Floor(x + .5);
        double most = Math.Min(strands + Round(2 * fray),Math.Max(5, Round((h - 2 * top) / 2.1)));
        for (int a = 0; a < 2; a++)
        {
            int m = (int)Math.Max(4, Round(most * v[2 + a])), shape = (int)v[4 + a];
            double step = (h - 2 * top) / m, root = a == 1 ? x1 : x0, sign = a == 1 ? 1 : -1;
            double longest = a == 1 ? (4 + h * (.55 + .32 * fray)) * v[1] : Math.Min(left, left * v[0]);
            if (word) longest = a == 1 ? right : left;
            else if (close) longest = (a == 1 ? right : left) / (shape == 5 ? 1.2 : 1.05);
            // A heading sits at least 8 px in from its card's edge, and the longest strand stays within that.
            else if (a == 0) longest = Math.Min(longest, Inset / (shape == 5 ? 1.2 : 1.05));
            int odd = r() < .5 ? 0 : 1, lone = (int)(r() * m);
            for (int i = 0; i < m; i++)
            {
                double t = (double)i / (m - 1), c = Math.Abs(2 * t - 1);
                double e = shape switch { 0 => U(.2, 1), 1 => 1.05 - .65 * t, 2 => .4 + .65 * t, 3 => 1.05 - .6 * c, 4 => .45 + .6 * c, _ => i == lone ? 1.2 : U(.25, .6) };
                if (shape is > 0 and < 5) e *= i % 2 == odd ? U(.4, .6) : U(.85, 1.05);
                if (i == 0 || i == m - 1) e = Math.Min(e, .85);
                if (word) e = shape == 5 && i != lone ? U(.35, .8) : Within(e, .3, 1);
                // The left end is drawn the other way round, so both ends turn like the body and overlaps never cut a hole.
                double y = top + step * (i + .5), tip = root + sign * longest * e, half = step * .53 * sign, end = step * (.3 - .05 * fray) * sign, neck = root + sign * longest * Math.Min(.12, e * .5);
                if (word && a == 0)
                {
                    // Every other strand is only a tooth of the ink's edge. The rest are thin from the start, with clear gaps.
                    if (shape == 5 ? i != lone && i % 2 == odd : i % 2 == odd) { Add(root + 1, y + step * .5, root - 1.2, y, root + 1, y - step * .5); continue; }
                    Add(root + 1, y + step * .5, root - 1.4, y + .55, tip, y + .3, tip, y - .3, root - 1.4, y - .55, root + 1, y - step * .5);
                    continue;
                }
                Add(root - sign, y - half, neck, y - half, tip - sign, y - end, tip, y, tip - sign, y + end, neck, y + half, root - sign, y + half);
            }
        }

        // Thin streaks beside the upper and lower edge.
        if (stray)
            for (int below = 0; below < 2; below++)
                for (int k = 0; k < (int)v[7 + below]; k++)
                {
                    double a = U(x0, x0 + (x1 - x0) * .7), b = Math.Min(x1, a + (x1 - x0) * U(.15, .5)), t = .9;
                    double y = k % 2 == 0 ? top - .5 : .1;
                    if (below == 1) y = h - y - t;
                    Add(a, y + t / 2, a + 3, y, b - 3, y, b, y + t / 2, b - 3, y + t, a + 3, y + t);
                }
        return shapes;
    }
}

/// <summary>The outline of a large card cut from paper, and the light and dark edges of a raised piece, in numbers alone like the stroke:
/// Controls/CutFace.cs and CutTab.cs draw them on the desktop and Screens/Kit/Cut.cs on the phones.</summary>
internal static class CutShape
{
    // An edge longer than Long can have a turn. A list row is lower than Low and has none. The outline stays between Near and
    // Deep inside the card's box, so two cards that stand side by side keep a gap of three.
    private const double Long = 150, Low = 48, Near = 1.5, Deep = 7.5;

    internal static bool IsLarge(double w, double h) => Math.Min(w, h) >= Low && Math.Max(w, h) > Long;

    /// <summary>The outline of a large card, clockwise from the top left. Its edges lean each in a way of its own, and about half of the
    /// long ones have one turn of 3 to 6 in or out: at least one of them, and never all four. The same <paramref name="cut"/> gives the
    /// same card at every size.</summary>
    internal static (double X, double Y)[] Card(int cut, double w, double h)
    {
        uint state = unchecked((uint)cut * 2654435761u + 0x9E3779B9u);
        double Next() { unchecked { state += 0x6D2B79F5; uint t = (state ^ state >> 15) * (1 | state); t = t + (t ^ t >> 7) * (61 | t) ^ t; return (t ^ t >> 14) / 4294967296.0; } }

        // Top, right, bottom, left, each from its first corner to its last, going round.
        double[] length = { w, h, w, h };
        int[] able = Enumerable.Range(0, 4).Where(i => length[i] > Long).OrderBy(_ => Next()).ToArray();
        int turns = able.Length == 4 ? 1 + (int)(Next() * 3) : 1;
        double[] from = new double[4], to = new double[4], turn = new double[4], at = new double[4];
        for (int i = 0; i < 4; i++)
        {
            double room = Deep - Near, a = Next(), b = Next();
            at[i] = 0.3 + 0.4 * Next();
            if (Array.IndexOf(able, i, 0, turns) >= 0)
            {
                double deep = 3 + 3 * Next();
                bool inward = Next() < 0.5;
                double start = inward ? Near : Near + deep;
                (from[i], to[i], turn[i]) = (start + a * (room - deep), start + b * (room - deep), inward ? deep : -deep);
            }
            else
            {
                // One end at the box and the other some way inside it.
                double lean = Near + 1.5 + 3.5 * b;
                (from[i], to[i]) = a < 0.5 ? (Near, lean) : (lean, Near);
            }
        }
        // How far inside its side of the box a point of an edge is, and that point in the card.
        (double X, double Y) On(int edge, double part, double inside) => edge switch
        {
            0 => (part * w, inside), 1 => (w - inside, part * h), 2 => (w - part * w, h - inside), _ => (inside, h - part * h),
        };
        var points = new List<(double X, double Y)>();
        for (int i = 0; i < 4; i++)
        {
            int before = (i + 3) % 4;
            (double X, double Y) own = On(i, 0, from[i]), other = On(before, 1, to[before]);
            points.Add(i % 2 == 0 ? (other.X, own.Y) : (own.X, other.Y));
            if (turn[i] != 0) points.Add(On(i, at[i], from[i] + (to[i] - from[i]) * at[i] + turn[i]));
        }
        return points.ToArray();
    }

    // killertools.net's five calm shapes for its colors and flags, in percent of the box.
    private static readonly double[][] Small =
    {
        new[] { 0, 0, 100, 5.6, 96.4, 100, 3.6, 96.3 }, new[] { 3.6, 7.4, 96.4, 0, 100, 96.3, 0, 100 }, new[] { 7.1, 0, 100, 3.7, 94.6, 100, 0, 94.4 },
        new[] { 0, 3.7, 94.6, 0, 100, 100, 5.4, 95.4 }, new[] { 3.6, 3.7, 100, 0, 95.4, 94.4, 0, 100 },
    };

    /// <summary>The outline of a color or a flag to pick, clockwise from the top left. It stays inside its box, and the shapes go around by place.</summary>
    internal static (double X, double Y)[] Pick(int place, double w, double h)
    {
        double[] part = Small[(place % Small.Length + Small.Length) % Small.Length];
        return Enumerable.Range(0, 4).Select(i => (part[i * 2] * w / 100, part[i * 2 + 1] * h / 100)).ToArray();
    }

    /// <summary>How much white and how much black the edges have over a picture, which has light and dark parts: the stronger of each.</summary>
    internal static readonly (double Light, double Dark) OverPicture = (0.70, 0.55);

    /// <summary>How much white and how much black the edges of a raised piece have on a fill of this lightness (0 to 100). A pale one takes
    /// more light and less shade, so they look alike on both.</summary>
    internal static (double Light, double Dark) Strength(double lightness) => lightness > 60 ? (0.70, 0.40) : (0.38, 0.55);

    /// <summary>The same for a pane and its open tab. Their edges are long, so on a dark one the light is softer than a button's.</summary>
    internal static (double Light, double Dark) PaneStrength(double lightness) => lightness > 60 ? Strength(lightness) : (0.25, Strength(lightness).Dark);

    /// <summary>The two sides of a raised piece the light falls on, and the two that lie in the shade, as bands of one thickness inside its
    /// outline, whose points go clockwise. The light comes from the top left as it is seen: a piece drawn from right to left is
    /// <paramref name="mirrored"/>, and one drawn upside down is <paramref name="flipped"/>. An open side, such as the slit of a split
    /// button, has no band.</summary>
    internal static ((double X, double Y)[] Light, (double X, double Y)[] Dark) Edges((double X, double Y)[] corners, double deep,
        bool mirrored = false, bool flipped = false, bool openLeft = false, bool openRight = false)
    {
        int all = corners.Length;
        (double X, double Y) Along(int i)
        {
            (double X, double Y) a = corners[i % all], b = corners[(i + 1) % all];
            double x = b.X - a.X, y = b.Y - a.Y, far = Math.Sqrt(x * x + y * y);
            return (x / far, y / far);
        }
        // 1 is light, -1 is dark and 0 is open.
        int[] sides = Enumerable.Range(0, all).Select(i =>
        {
            var way = Along(i);
            bool level = Math.Abs(way.X) > Math.Abs(way.Y);
            if (!level && (way.Y < 0 ? openLeft : openRight)) return 0;
            return (level ? way.X > 0 != flipped : way.Y < 0 != mirrored) ? 1 : -1;
        }).ToArray();
        // Where the two edges that meet at a corner cross once each has moved inward by its own band.
        (double X, double Y) Within(int i)
        {
            var (before, after, at) = (Along(i + all - 1), Along(i), corners[i % all]);
            (double X, double Y) one = (-before.Y, before.X), other = (-after.Y, after.X);
            double a = sides[(i + all - 1) % all] == 0 ? 0 : deep, b = sides[i % all] == 0 ? 0 : deep, turn = one.X * other.Y - one.Y * other.X;
            return Math.Abs(turn) < 0.001 ? (at.X + other.X * b, at.Y + other.Y * b)
                : (at.X + (a * other.Y - b * one.Y) / turn, at.Y + (one.X * b - other.X * a) / turn);
        }
        (double X, double Y)[] Band(int side)
        {
            int first = Array.FindIndex(Enumerable.Range(0, all).ToArray(), i => sides[i] == side && sides[(i + all - 1) % all] != side), count = sides.Count(one => one == side);
            if (first < 0) return Array.Empty<(double X, double Y)>();
            int[] along = Enumerable.Range(first, count + 1).ToArray();
            return along.Select(i => corners[i % all]).Concat(Enumerable.Reverse(along).Select(Within)).ToArray();
        }
        return (Band(1), Band(-1));
    }
}
