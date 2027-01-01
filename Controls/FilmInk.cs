using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>
    /// Exposure's artwork: a damaged strip of film. Scratches along the film, dust, hairs, peeling emulsion, a taped splice, a strip
    /// of negatives and a small hole where the film melted. Its edges are behind the title bar and the footer: sprocket holes,
    /// some of them torn, and the edge print. TrashPolkaInk hands these seeds on to here, so the pictures are built, kept, pinned
    /// and released the way Trash Polka's are, and the types are the few that the phones draw with too (Screens/Kit/InkCanvas.cs).
    /// Words lie right on it, so no mark is brighter than <see cref="Cap"/>, where the theme's quiet words still have 4.5 to 1. What
    /// glows is told by its color and not by its brightness.
    /// <para>The light on the film belongs to the window and not to the picture: it gets darker toward the corners and the film's edges
    /// fade out at their ends. Those are gradients that each system lays over the picture for the window's size (ThemeMotif,
    /// Screens/Kit/Ink.cs). Over them lies what happened to the camera: light that leaked in at both edges, from the lower left
    /// corner and across from the top, a cracked lens and the fungus on it (<see cref="Damage"/>). Those are small pictures, made once
    /// and laid where the window's size puts them, so another size draws nothing again. All of it takes the accent's color but the
    /// leaks, which are warm in every one.</para>
    /// </summary>
    internal static class FilmInk
    {
        /// <summary>The window and its panes, the cards and menus, and the lower edge.</summary>
        internal const int WindowSeed = 170, CardSeed = 171, EdgeSeed = 172;
        internal static readonly int[] Seeds = [WindowSeed, CardSeed, EdgeSeed];

        /// <summary>The window shows its film in full, and a pane less of it, the same on every list and page. The damage is as strong everywhere.</summary>
        internal const double WindowOpacity = 1, PageOpacity = 0.42, ScreenOpacity = PageOpacity, CardOpacity = 0.6;

        /// <summary>How high the picture of the lower edge is. A footer shows as much of it as it is high itself.</summary>
        internal const double EdgeHeight = 32;

        /// <summary>The luminance that no mark goes over.</summary>
        internal const double Cap = 0.066;

        /// <summary>How bright the picture is, and its upper edge, which is the clearest part of it.</summary>
        private const double Light = 0.74, EdgeLight = 1.28;

        // ---- The light ---------------------------------------------------------------------------------------------------

        /// <summary>How high the film's upper edge is, which the corners' darkness and the burn leave alone. It is the title bar's height.</summary>
        internal const double UpperEdgeHeight = 34;

        /// <summary>The middle of the light and how far it reaches, as parts of the window's width and height.</summary>
        internal const double CenterX = 0.52, CenterY = 0.46, ReachX = 0.62 * Ends, ReachY = 0.66 * Ends;
        private const double Begins = 0.35, Ends = 1.2, Falloff = 0.85;

        /// <summary>How much black lies on the picture from the middle of the light outwards: how far along, and how strong.</summary>
        internal static readonly (double At, double Alpha)[] Vignette = Steps(t => Falloff * Smooth((t * Ends - Begins) / (Ends - Begins)));

        /// <summary>The black on the upper edge from its left end to its right, which leaves it at its clearest in the middle.</summary>
        internal static readonly (double At, double Alpha)[] UpperFade = Steps(t => 0.30 / EdgeLight * Smooth((Math.Abs(t - 0.5) - 0.3) / 0.2));

        /// <summary>The upper edge of a main window's film, which has print on it and no holes (FilmCalm): its color, and the black on it
        /// toward both ends and toward the top.</summary>
        internal static Color Rim(Color fill) => Tint(Tone(Color.FromRgb(0x18, 0x14, 0x10), 1, 1, EdgeLight), Tints(fill));
        internal static readonly (double At, double Alpha)[] RimEnds = Steps(t => 0.55 * Smooth((Math.Abs(t - 0.5) - 0.12) / 0.38)), RimTop = Steps(t => 0.5 * (1 - Smooth(t / 0.7)));

        /// <summary>The same on the lower edge. It lies at the foot of the window, where the light has fallen off already.</summary>
        internal static readonly (double At, double Alpha)[] LowerFade = Steps(t => 1 - 0.6 * (1 - 0.75 * Smooth((Math.Abs(t - 0.5) - 0.22) / 0.28)));

        /// <summary>The film's print as rows of dots, and how long it is, for the sidebar's strip (FilmCalm).</summary>
        internal static IEnumerable<(int Along, int Down, int Far)> Dots(string words) => Film.Dots(words);
        internal static int LengthOf(string words) => words.Length * 7 - 2;

        // ---- The accent's color -------------------------------------------------------------------------------------------

        private static readonly List<(Color Of, uint[] Table)> Tables = [];

        /// <summary>What the film's colors become in an accent, which is given as its dark fill: the accent's hue and a bit brighter, and
        /// still under <see cref="Cap"/>. The place in the table is a color's saturation times 256 plus its brightness, each to 255.</summary>
        internal static uint[] Tints(Color fill)
        {
            lock (Tables)
            {
                foreach (var (of, made) in Tables) if (of == fill) return made;
                double most = Math.Max(fill.R, Math.Max(fill.G, fill.B)), least = Math.Min(fill.R, Math.Min(fill.G, fill.B)), spread = Math.Max(1, most - least), full = most == 0 ? 0 : spread / most;
                // The accent's own color at its strongest, which a paler one is mixed from with its brightness.
                double[] pure = [(fill.R - least) / spread, (fill.G - least) / spread, (fill.B - least) / spread];
                var table = new uint[65536];
                for (int saturation = 0; saturation < 256; saturation++)
                    for (int bright = 0; bright < 256; bright++)
                    {
                        double s = Math.Min(0.86, saturation / 255.0 * 0.55 + 0.34) * full / 0.9, v = Math.Min(255, bright * 1.22);
                        byte Part(int i) => (byte)Math.Round(v * (1 - s * (1 - pure[i])));
                        Color color = Tone(Color.FromRgb(Part(0), Part(1), Part(2)), Cap, 1, 1);
                        table[saturation * 256 + bright] = (uint)(color.R << 16 | color.G << 8 | color.B);
                    }
                if (Tables.Count > 7) Tables.RemoveAt(0);
                Tables.Add((fill, table));
                return table;
            }
        }

        private static int Place(int r, int g, int b)
        {
            int most = Math.Max(r, Math.Max(g, b));
            return most == 0 ? 0 : (most - Math.Min(r, Math.Min(g, b))) * 255 / most * 256 + most;
        }

        /// <summary>One premultiplied pixel, 0xAARRGGBB, in the accent's color.</summary>
        internal static uint Tint(uint pixel, uint[] table)
        {
            int alpha = (int)(pixel >> 24);
            if (alpha == 0) return pixel;
            int r = (int)(pixel >> 16 & 255), g = (int)(pixel >> 8 & 255), b = (int)(pixel & 255);
            if (alpha < 255) (r, g, b) = (Math.Min(255, r * 255 / alpha), Math.Min(255, g * 255 / alpha), Math.Min(255, b * 255 / alpha));
            uint color = table[Place(r, g, b)];
            (r, g, b) = ((int)(color >> 16 & 255), (int)(color >> 8 & 255), (int)(color & 255));
            return (uint)(alpha << 24 | r * alpha / 255 << 16 | g * alpha / 255 << 8 | b * alpha / 255);
        }

        private static Color Tint(Color color, uint[] table)
        {
            uint to = table[Place(color.R, color.G, color.B)];
            return Color.FromArgb(color.A, (byte)(to >> 16), (byte)(to >> 8), (byte)to);
        }

        // ---- The leaks, the cracked lens and its fungus ------------------------------------------------------------------

        /// <summary>A small picture: premultiplied pixels, 0xAARRGGBB, row by row.</summary>
        internal sealed class Picture(int wide, int high)
        {
            internal int Wide { get; } = wide;
            internal int High { get; } = high;
            internal uint[] Pixels { get; } = new uint[wide * high];
        }

        /// <summary>A picture and where it lies in the window, in the window's units.</summary>
        internal readonly record struct Placed(Picture Picture, double X, double Y, double Wide, double High, double Strength);

        /// <summary>How much of the damage there is on a dialog, a menu and a card, which lie on top.</summary>
        internal const double OnTop = 0.22;

        /// <summary>How far in from the right edge the light goes at most, where no words can stand.</summary>
        internal const double LeakWide = 36;

        /// <summary>What lies over the film in a window of this size. The leaks and the crack belong to its edges and go along with them,
        /// and the fungus keeps its size. A small window has less. Its strength is for a whole window, and <see cref="OnTop"/> for what
        /// lies on one.</summary>
        internal static List<Placed> Damage(double wide, double high, double upper = UpperEdgeHeight)
        {
            var all = new List<Placed>();
            double small = Math.Max(0.35, Math.Min(1, Math.Min(wide / 1100, high / 700))), lean = high * Lean;
            all.Add(new(Beam.Value, wide * 0.6 - lean - BeamLeft * small, 0, lean + (BeamLeft + BeamRight) * small, high, 1));
            all.Add(new(Burn.Value, 0, upper, Math.Min(260, wide * 0.3), Math.Max(1, high - upper), 1));
            all.Add(new(Corner.Value, 0, high * 0.97 - CornerHigh * small, CornerWide * small, 2 * CornerHigh * small, 1));
            if (wide > 900 && high > 560) all.Add(new(LargePatch.Value, 300, high - 282, 290, 270, 1));
            if (wide > 760 && high > 360) all.Add(new(UpperPatch.Value, wide - 394, 40, 160, 160, 1));
            if (wide > 620 && high > 470) all.Add(new(SidePatch.Value, 48, high * 0.6 - 80, 160, 160, 1));
            double crack = Math.Max(0.35, Math.Min(1.25, Math.Min(wide / 1549, high / 932)));
            all.Add(new(Lens.Value, wide - LensWide * crack, high * 0.54 - LensUp * crack, LensWide * crack, LensHigh * crack, 1));
            all.Add(new(RightEdge.Value, wide - EdgeWide * small, 0, EdgeWide * small, high, 1));
            return all;
        }

        /// <summary>The same in the footer, which is drawn from its own corner: the thin end of the light at the right, which runs on to the
        /// foot of the window, and a little of the glow at the left.</summary>
        internal static List<Placed> DamageBelow(double wide, double high) =>
        [
            new(Corner.Value, 0, -CornerHigh, CornerWide, 2 * CornerHigh, 0.55),
            new(RightEdge.Value, wide - EdgeWide, -high * 60, EdgeWide, high * 61, 1),
        ];

        private const double EdgeWide = 130, Lean = 0.4452, BeamLeft = 330, BeamRight = 190, CornerWide = 480, CornerHigh = 380, LensWide = 790, LensHigh = 980, LensUp = 560;

        private static double Between(double at, double[] places, double[] values)
        {
            if (at <= places[0]) return values[0];
            for (int i = 1; i < places.Length; i++)
                if (at <= places[i]) return values[i - 1] + (values[i] - values[i - 1]) * (at - places[i - 1]) / (places[i] - places[i - 1]);
            return values[values.Length - 1];
        }

        private static uint Pixel(double alpha, double r, double g, double b) =>
            (uint)Math.Round(Math.Max(0, Math.Min(255, alpha))) << 24 | (uint)Math.Round(Math.Min(alpha, r)) << 16 | (uint)Math.Round(Math.Min(alpha, g)) << 8 | (uint)Math.Round(Math.Min(alpha, b));

        // The light at the edge itself: white, and then through yellow and orange into the dark. Nothing is read there.
        private static readonly Lazy<Picture> RightEdge = new(() =>
        {
            double[] at = [0, 0.12, 0.34, 0.56, 0.76, 0.9, 1], red = [0, 70, 196, 255, 255, 255, 255], green = [0, 10, 54, 140, 222, 250, 255], blue = [0, 2, 6, 30, 130, 228, 255];
            var to = new Picture(260, 640);
            for (int y = 0; y < to.High; y++)
            {
                // Gentle waves, widest at a third of the height.
                double t = y / (to.High - 1.0), wave = 0;
                for (int i = -6; i <= 6; i++) wave += Between(t + i * 0.012, [0.05, 0.3, 0.46, 0.62, 0.8], [0.45, 0.72, 0.24, 0.33, 0.2]) / 13;
                double thin = 7 + 20 * wave * Math.Max(0.02, Math.Min(1, t * 3 - 0.25));
                // One long taper down to the foot of the window. It gets thinner and never ends.
                if (t > 0.4) thin = 3.1 + (thin - 3.1) * Smooth((0.96 - t) / 0.52);
                for (int x = 0; x < to.Wide; x++)
                {
                    double e = Math.Exp(-(to.Wide - 1 - x) * EdgeWide / to.Wide / thin), r = Between(e, at, red), g = Between(e, at, green), b = Between(e, at, blue);
                    to.Pixels[y * to.Wide + x] = Pixel(Math.Max(r, Math.Max(g, b)), r, g, b);
                }
            }
            return to;
        });

        // Words lie on the other leaks, so they are mixed from a color at the cap.
        private static Picture Leak(int wide, int high, Func<double, double, double> heat)
        {
            double[] at = [0, 0.25, 0.6, 1, 1.25], red = [0, 92, 206, 255, 255], green = [0, 18, 62, 150, 226], blue = [0, 4, 8, 38, 150];
            var to = new Picture(wide, high);
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                {
                    double h = heat((x + 0.5) / wide, (y + 0.5) / high) * 0.8, r = Between(h, at, red) * 0.6, g = Between(h, at, green) * 0.6, b = Between(h, at, blue) * 0.6;
                    if (r < 0.5) continue;
                    Color full = Tone(Color.FromRgb(255, (byte)(g / r * 255), (byte)(b / r * 255)), Cap, 1, 1);
                    double alpha = Math.Min(1, r / full.R);
                    to.Pixels[y * wide + x] = Pixel(alpha * 255, alpha * full.R, alpha * full.G, alpha * full.B);
                }
            return to;
        }

        private static readonly Lazy<Picture> Beam = new(() => Leak(300, 300, (x, y) =>
        {
            double u = (x * (900 * Lean + BeamLeft + BeamRight) - 900 * Lean - BeamLeft + y * 900 * Lean) * Math.Cos(24 * Math.PI / 180);
            return 0.30 * Math.Exp(-Math.Pow(u / 70, 2)) * Math.Pow(Math.Max(0, 1 - y / 0.95), 0.7) + 0.20 * Math.Exp(-Math.Pow((u + 150) / 28, 2)) * Math.Max(0, 1 - y / 0.7);
        }));

        private static readonly Lazy<Picture> Corner = new(() => Leak(160, 240, (x, y) =>
            0.58 * Math.Exp(-(Math.Pow(x * CornerWide / 190, 2) + Math.Pow((y - 0.5) * 2 * CornerHigh / 150, 2)))));

        // The burn at the left edge, weaker and higher up.
        private static readonly Lazy<Picture> Burn = new(() => Leak(90, 240, (x, y) =>
            0.2 * Math.Exp(-(Math.Pow(x * 2.4, 2) + Math.Pow((y - 0.58) / 0.2, 2)))));

        private static readonly Lazy<Picture> LargePatch = new(() => Fungus(290, 270, 11, (152, 150, 120, 22), (260, 55, 46, 15), (38, 40, 34, 13)));
        private static readonly Lazy<Picture> UpperPatch = new(() => Fungus(160, 160, 12, (80, 80, 64, 17)));
        private static readonly Lazy<Picture> SidePatch = new(() => Fungus(160, 160, 13, (80, 80, 62, 17)));

        // Threads that branch out from the middle of a round patch, with a soft haze around them.
        private static Picture Fungus(int wide, int high, int seed, params (double X, double Y, double Far, int Threads)[] patches)
        {
            const int Fine = 2;
            var random = new Random(seed);
            double R(double from, double to) => from + (to - from) * random.NextDouble();
            double Around(double spread) => (random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * 2 * spread;
            var to = new Picture(wide * Fine, high * Fine);
            var drawn = new double[to.Pixels.Length];
            void Branch(double x, double y, double way, double length, double strong, int depth)
            {
                const double Step = 3;
                for (int i = 0; i < length / Step; i++)
                {
                    way += Around(0.1);
                    double nx = x + Math.Cos(way) * Step, ny = y + Math.Sin(way) * Step;
                    Stroke(drawn, to.Wide, to.High, x * Fine, y * Fine, nx * Fine, ny * Fine, 1.1, strong, strong);
                    (x, y) = (nx, ny);
                    if (depth < 4 && R(0, 1) < 0.2) Branch(x, y, way + (R(0, 1) < 0.5 ? -1 : 1) * R(0.35, 0.7), (length - i * Step) * 0.55, strong * 0.78, depth + 1);
                }
            }
            foreach (var (x, y, far, threads) in patches)
                for (int i = 0; i < threads; i++) Branch(x, y, i * 2 * Math.PI / threads + Around(0.2), far * R(0.6, 1.1), 0.62, 0);
            Color color = Tone(Color.FromRgb(206, 177, 137), Cap, 1, 1);
            for (int y = 0; y < to.High; y++)
                for (int x = 0; x < to.Wide; x++)
                {
                    double haze = 0;
                    foreach (var (cx, cy, far, _) in patches) haze += Math.Exp(-(Math.Pow(x / (double)Fine - cx, 2) + Math.Pow(y / (double)Fine - cy, 2)) / Math.Pow(far * 0.62, 2));
                    double alpha = Math.Min(0.9, drawn[y * to.Wide + x] + haze * 0.13);
                    if (alpha > 0.004) to.Pixels[y * to.Wide + x] = Pixel(alpha * 255, alpha * color.R, alpha * color.G, alpha * color.B);
                }
            return to;
        }

        // Long breaks from one point at the edge, each with a dark line beside it.
        private static readonly Lazy<Picture> Lens = new(() =>
        {
            const double Fine = 1.5;
            var random = new Random(21);
            double R(double from, double to) => from + (to - from) * random.NextDouble();
            var to = new Picture((int)(LensWide * Fine), (int)(LensHigh * Fine));
            double[] light = new double[to.Pixels.Length], dark = new double[to.Pixels.Length];
            List<Point> Break(Point from, double way, double length, double step)
            {
                var points = new List<Point> { from };
                while (length > 0)
                {
                    double far = R(0.5, 1.4) * step;
                    way += R(-0.09, 0.09);
                    points.Add(from = new Point(from.X + Math.Cos(way) * far, from.Y + Math.Sin(way) * far));
                    length -= far;
                }
                return points;
            }
            void Draw(List<Point> points, double thick)
            {
                for (int i = 1; i < points.Count; i++)
                {
                    double strong = 1 - (i - 1.0) / points.Count, less = 1 - (double)i / points.Count;
                    Point a = points[i - 1], b = points[i];
                    Stroke(light, to.Wide, to.High, a.X * Fine, a.Y * Fine, b.X * Fine, b.Y * Fine, Math.Max(1.3, thick * strong * Fine), 0.55 + 0.45 * strong, 0.55 + 0.45 * less);
                    Stroke(dark, to.Wide, to.High, (a.X + 1.6) * Fine, (a.Y + 1.6) * Fine, (b.X + 1.6) * Fine, (b.Y + 1.6) * Fine, Math.Max(1.2, thick * strong * 1.7 * Fine), 0.45 * strong, 0.45 * less);
                }
            }
            var hit = new Point(LensWide, LensUp);
            foreach (var (way, length, thick) in new[] { (0.93, 760.0, 2.0), (1.10, 430.0, 1.5), (0.80, 520.0, 1.7), (1.27, 300.0, 1.3), (0.64, 360.0, 1.4), (1.02, 210.0, 1.1) })
            {
                var ray = Break(hit, way * Math.PI, length, 46);
                Draw(ray, thick);
                foreach (double part in new[] { 0.3, 0.55 })
                    if (R(0, 1) < 0.75) Draw(Break(ray[(int)(ray.Count * part)], way * Math.PI + (R(0, 1) < 0.5 ? -1 : 1) * R(0.25, 0.5), length * R(0.2, 0.38), 34), 1.1);
            }
            Color color = Tone(Color.FromRgb(236, 226, 206), Cap, 1, 1);
            for (int i = 0; i < to.Pixels.Length; i++)
            {
                double alpha = light[i] + dark[i] * (1 - light[i]);
                if (alpha > 0.004) to.Pixels[i] = Pixel(alpha * 255, light[i] * color.R, light[i] * color.G, light[i] * color.B);
            }
            return to;
        });

        // A line with soft sides, as strong as its strongest where it crosses others.
        private static void Stroke(double[] on, int wide, int high, double ax, double ay, double bx, double by, double thick, double from, double to)
        {
            double half = thick / 2, dx = bx - ax, dy = by - ay, length = Math.Max(0.0001, dx * dx + dy * dy);
            for (int y = Math.Max(0, (int)(Math.Min(ay, by) - half - 1)); y <= Math.Min(high - 1, (int)(Math.Max(ay, by) + half + 1)); y++)
                for (int x = Math.Max(0, (int)(Math.Min(ax, bx) - half - 1)); x <= Math.Min(wide - 1, (int)(Math.Max(ax, bx) + half + 1)); x++)
                {
                    double t = Math.Max(0, Math.Min(1, ((x + 0.5 - ax) * dx + (y + 0.5 - ay) * dy) / length)), px = x + 0.5 - ax - t * dx, py = y + 0.5 - ay - t * dy;
                    double covers = Math.Max(0, Math.Min(1, half + 0.5 - Math.Sqrt(px * px + py * py))) * (from + (to - from) * t);
                    if (covers > on[y * wide + x]) on[y * wide + x] = covers;
                }
        }

        private static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        private static (double At, double Alpha)[] Steps(Func<double, double> alpha)
        {
            var steps = new (double, double)[25];
            for (int i = 0; i < steps.Length; i++) steps[i] = (i / 24.0, alpha(i / 24.0));
            return steps;
        }

        internal static bool Has(int seed) => seed is >= WindowSeed and <= EdgeSeed;

        /// <summary>The lower edge needs only a strip, as wide as the others.</summary>
        internal static Size SizeOf(int seed, Size size) =>
            seed == EdgeSeed ? new Size(size.Width, Math.Ceiling(EdgeHeight / TrashPolkaInk.Scale)) : size;

        /// <summary>The picture, in an accent's color when its dark fill is given.</summary>
        internal static DrawingGroup Draw(Size size, int seed, Color? accent = null)
        {
            uint[]? tints = accent is { } fill ? Tints(fill) : null;
            var group = new DrawingGroup();
            using (var dc = group.Open())
            {
                var area = new Rect(0, 0, size.Width, size.Height);
                dc.DrawRectangle(Brushes.Transparent, null, area);
                dc.PushClip(new RectangleGeometry(area));
                new Film(dc, seed, size.Width * TrashPolkaInk.Scale, size.Height * TrashPolkaInk.Scale, tints).Piece();
                dc.Pop();
            }
            group.Freeze();
            return group;
        }

        /// <summary>The color with its own hue, no lighter than this luminance, and then as much brighter or darker as the picture is.
        /// A brighter one stays under <see cref="Cap"/>.</summary>
        private static Color Tone(Color color, double light, double alpha, double bright)
        {
            static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            static double Back(double v) => v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            double[] parts = [Linear(color.R / 255.0), Linear(color.G / 255.0), Linear(color.B / 255.0)];
            double Luminance() => 0.2126 * parts[0] + 0.7152 * parts[1] + 0.0722 * parts[2];
            void Under(double most) { double own = Luminance(); if (own > most) for (int i = 0; i < 3; i++) parts[i] *= most / own; }
            Under(light);
            for (int i = 0; i < 3; i++) parts[i] = Linear(Math.Min(1, Back(parts[i]) * bright));
            Under(Cap);
            return Color.FromArgb((byte)Math.Round(255 * Math.Max(0, Math.Min(1, alpha))), (byte)(255 * Back(parts[0])), (byte)(255 * Back(parts[1])), (byte)(255 * Back(parts[2])));
        }

        private sealed class Film(DrawingContext dc, int seed, double wide, double high, uint[]? tints)
        {
            // Everything here is in the window's units. The pictures are shown larger by this much.
            private const double U = 1 / TrashPolkaInk.Scale;
            private readonly Random _r = new(seed);

            private static readonly Color Bone = Color.FromRgb(0xFF, 0xF4, 0xDC), Straw = Color.FromRgb(0xFF, 0xD0, 0x70), Mint = Color.FromRgb(0x9B, 0xE8, 0xC8),
                Amber = Color.FromRgb(0xFF, 0x96, 0x1E), Ember = Color.FromRgb(0xFF, 0x5A, 0x14), Flame = Color.FromRgb(0xFF, 0x8A, 0x24), Rust = Color.FromRgb(0xC8, 0x43, 0x0F),
                Edge = Color.FromRgb(0x0B, 0x09, 0x07), Hole = Color.FromRgb(0x04, 0x03, 0x02);

            internal void Piece()
            {
                if (seed == EdgeSeed) { LowerEdge(); return; }
                if (seed == CardSeed) { Peeling(26000); Scratches(38000, 0.7); Dust(9000); return; }
                Peeling(8000);
                for (int row = 0; row * 1000 < high; row++)
                    for (int column = 0; column * 1500 < wide; column++)
                    {
                        double x = column * 1500, y = row * 1000 + column % 2 * 130;
                        Negatives(x + 430, y + 250);
                        Splice(x + 700);
                        Melt(new Point(x + 118, y + 585), 34, 0.72);
                    }
                Scratches(15000, 1);
                Dust(5200);
                Hairs(42000);
                UpperEdge();
            }

            // ---- The damage ----------------------------------------------------------------------------------------------

            private void Peeling(double each)
            {
                for (int n = (int)(wide * high / each); n > 0; n--)
                {
                    double x = R(-80, wide), y = R(0, high), w = R(50, 300), h = R(3, 15), lean = R(-3, 3);
                    int steps = (int)(w / 9) + 3;
                    var points = new List<Point>();
                    double Thick(double t) => h / 2 * Math.Pow(Math.Sin(Math.PI * t), 0.6) * R(0.45, 1.1);
                    for (int i = 0; i <= steps; i++) { double t = (double)i / steps; points.Add(At(x + w * t, y + lean * t - Thick(t))); }
                    for (int i = steps; i >= 0; i--) { double t = (double)i / steps; points.Add(At(x + w * t, y + lean * t + Thick(t))); }
                    dc.DrawGeometry(Fill(Color.FromRgb(0x9E, 0x4D, 0x21), 0.02, R(0.25, 0.6)), null, Shape(points));
                }
            }

            private void Scratches(double each, double strength)
            {
                double[] lengths = [90, 220, 500, 850, 1400];
                double[] widths = [0.6, 0.8, 1, 1.7];
                double[][] gaps = [[], [], [60, 4, 120, 9], [14, 3, 40, 7]];
                for (int n = (int)(wide * high / each); n > 0; n--)
                {
                    double length = lengths[_r.Next(lengths.Length)], x = R(-length / 2, wide), y = R(0, high), bow = R(-3, 3), end = y + R(-2, 2);
                    Color color = R(0, 1) is var c && c < 0.5 ? Bone : c < 0.88 ? Straw : Mint;
                    var pen = Line(color, Cap, R(0.45, 1) * strength, widths[_r.Next(widths.Length)]);
                    double Y(double at) { double t = (at - x) / length; return y + (end - y) * t + bow * 4 * t * (1 - t) / 2; }
                    double[] gap = gaps[_r.Next(gaps.Length)];
                    double from = x;
                    for (int i = 0; from < x + length; i++)
                    {
                        // A line drawn without gaps is still laid in pieces, so that it can bend.
                        double step = gap.Length == 0 ? 120 : gap[i % gap.Length], to = Math.Min(from + step, x + length);
                        if (gap.Length == 0 || i % 2 == 0) dc.DrawLine(pen, At(from, Y(from)), At(to, Y(to)));
                        from = to;
                    }
                }
            }

            private void Dust(double each)
            {
                for (int n = (int)(wide * high / each); n > 0; n--)
                {
                    double size = 0.7 + 1.5 * Math.Pow(R(0, 1), 2);
                    Brush speck = R(0, 1) < 0.66 ? Fill(Bone, Cap, R(0.6, 1)) : Fill(Hole, 1, 0.8);
                    dc.DrawEllipse(speck, null, At(R(0, wide), R(0, high)), size * U, size * R(0.7, 1) * U);
                }
            }

            private void Hairs(double each)
            {
                for (int n = (int)(wide * high / each); n > 0; n--)
                {
                    double x = R(0, wide), y = R(0, high), way = R(0, Math.PI * 2), turn = R(-0.16, 0.16);
                    var pen = Line(Bone, Cap, R(0.7, 1), 1.1);
                    Point last = At(x, y);
                    for (int i = _r.Next(12, 30); i > 0; i--)
                    {
                        turn = Math.Max(-0.3, Math.Min(0.3, turn + R(-0.08, 0.08)));
                        way += turn;
                        Point next = At(x += 3.4 * Math.Cos(way), y += 3.4 * Math.Sin(way));
                        dc.DrawLine(pen, last, next);
                        last = next;
                    }
                }
            }

            private void Negatives(double x, double y)
            {
                const double Frame = 151, Step = 160, Long = Step * 6, Tall = 170;
                dc.PushTransform(new RotateTransform(13, x * U, y * U));
                dc.DrawRectangle(Fill(Color.FromRgb(0x5A, 0x2A, 0x10), 0.012, 0.95), null, Box(x, y, Long, Tall));
                Brush gap = Fill(Hole, 1, 0.9);
                for (double at = 6; at < Long - 15; at += 25)
                {
                    dc.DrawGeometry(gap, null, Rounded(x + at, y + 7, 15, 11, 3));
                    dc.DrawGeometry(gap, null, Rounded(x + at, y + Tall - 18, 15, 11, 3));
                }
                for (int n = 0; n < 6; n++)
                {
                    double left = x + 5 + n * Step, top = y + 26, bottom = top + 118;
                    dc.DrawRectangle(Fill(Color.FromRgb(0xC8, 0x65, 0x1F), 0.034, 0.95), null, Box(left, top, Frame, 118));
                    // A negative: what was dark is light.
                    Brush pale = Fill(Color.FromRgb(0xFF, 0xD9, 0xA0), Cap, 0.95), dark = Fill(Color.FromRgb(0x2A, 0x12, 0x06), 0.006, 0.95);
                    switch (n % 3)
                    {
                        case 0:   // hills under a black sun
                            dc.DrawGeometry(pale, null, Shape([At(left, bottom), At(left, top + 84), At(left + 42, top + 44), At(left + 74, top + 78), At(left + 104, top + 56), At(left + Frame, top + 92), At(left + Frame, bottom)]));
                            dc.DrawEllipse(dark, null, At(left + 112, top + 26), 13 * U, 13 * U);
                            break;
                        case 1:   // somebody in front of the camera
                            dc.DrawEllipse(pale, null, At(left + 74, top + 44), 19 * U, 22 * U);
                            dc.DrawGeometry(pale, null, Shape([At(left + 30, bottom), At(left + 36, top + 88), At(left + 58, top + 72), At(left + 90, top + 72), At(left + 112, top + 88), At(left + 118, bottom)]));
                            dc.DrawEllipse(dark, null, At(left + 67, top + 42), 2.6 * U, 2.6 * U);
                            dc.DrawEllipse(dark, null, At(left + 81, top + 42), 2.6 * U, 2.6 * U);
                            break;
                        default:   // a house with its lights on
                            dc.DrawGeometry(pale, null, Shape([At(left + 26, bottom), At(left + 26, top + 56), At(left + 72, top + 22), At(left + 118, top + 56), At(left + 118, bottom)]));
                            dc.DrawRectangle(dark, null, Box(left + 42, top + 66, 20, 22));
                            dc.DrawRectangle(dark, null, Box(left + 82, top + 66, 20, 52));
                            break;
                    }
                }
                dc.Pop();
            }

            private void Splice(double x)
            {
                const double Wide = 62;
                dc.PushTransform(new RotateTransform(2, x * U, high / 2 * U));
                dc.DrawRectangle(Fill(Color.FromRgb(0xE9, 0xD9, 0xA0), 0.052, 0.5), null, Box(x, -60, Wide, high + 120));
                var side = Line(Color.FromRgb(0xFF, 0xF1, 0xC0), Cap, 0.95, 1.2);
                dc.DrawLine(side, At(x, -60), At(x, high + 60));
                dc.DrawLine(side, At(x + Wide, -60), At(x + Wide, high + 60));
                dc.DrawLine(Line(Hole, 1, 0.85, 2.4), At(x + Wide / 2, -60), At(x + Wide / 2, high + 60));
                dc.Pop();
            }

            private void Melt(Point c, double size, double strength)
            {
                _light = Light * strength;
                // The heat around it, then the hole from its burnt edge inwards.
                for (int i = 12; i > 0; i--)
                    dc.DrawEllipse(Fill(i > 7 ? Rust : Ember, 0.05, 0.1), null, At(c.X, c.Y), size * (1.05 + 0.075 * i) * U, size * (0.88 + 0.062 * i) * U);
                double[] phase = [R(0, 6), R(0, 6), R(0, 6), R(0, 6)];
                double Ragged(double a, double rough) => 1 + rough * (0.5 * Math.Sin(3 * a + phase[0]) + 0.4 * Math.Sin(5 * a + phase[1]) + 0.3 * Math.Sin(9 * a + phase[2]) + 0.22 * Math.Sin(17 * a + phase[3]));
                (Color Color, double Light, double Part)[] rings =
                [
                    (Color.FromRgb(0x1A, 0x08, 0x03), 0.0025, 1.16), (Color.FromRgb(0x5C, 0x1C, 0x07), 0.013, 1.02), (Rust, 0.034, 0.92),
                    (Ember, 0.05, 0.8), (Flame, 0.058, 0.68), (Amber, Cap, 0.54),
                ];
                foreach (var (color, light, part) in rings)
                {
                    const int Steps = 110;
                    var points = new List<Point>();
                    for (int i = 0; i < Steps; i++)
                    {
                        double a = i * Math.PI * 2 / Steps, far = size * part * Ragged(a, 0.17) + R(-0.022, 0.022) * size;
                        points.Add(At(c.X + far * Math.Cos(a), c.Y + far * 0.84 * Math.Sin(a)));
                    }
                    dc.DrawGeometry(Fill(color, light, 1), null, Shape(points));
                }
                for (int n = (int)(14 + size / 7); n > 0; n--)
                {
                    double a = R(0, Math.PI * 2), far = size * R(1.25, 1.62), bubble = R(3, 8.5) * Math.Min(1, 0.5 + size / 200);
                    dc.DrawEllipse(null, Line(Color.FromRgb(0xFF, 0xB3, 0x5A), Cap, R(0.5, 1), 1.1), At(c.X + far * Math.Cos(a), c.Y + far * 0.9 * Math.Sin(a)), bubble * U, bubble * U);
                }
                _light = Light;
            }

            // ---- The film's edges ----------------------------------------------------------------------------------------

            // Behind the title bar.
            private void UpperEdge()
            {
                _light = EdgeLight;
                dc.DrawRectangle(Fill(Color.FromRgb(0x18, 0x14, 0x10), 1, 1), null, Box(0, 0, wide, UpperEdgeHeight));
                Sprockets(UpperEdgeHeight, 8.5, 24, 17, 41, up: true);
                _light = Light;
            }

            // Behind the footer, which is 24 high: the holes, and under them the print.
            private void LowerEdge()
            {
                dc.DrawRectangle(Fill(Edge, 1, 1), null, Box(0, 0, wide, high));
                Sprockets(24, 2.5, 17, 11, 29, up: false);
                int frame = 23;
                for (double x = 0; x < wide; x += 1452, frame += 2)
                {
                    Print(x + 16, ">" + frame);
                    Print(x + 210, "KILLER 400");
                    Print(x + 400, ">" + frame + "A");
                    Bars(x + 560);
                    Print(x + 790, "SAFETY FILM");
                    Print(x + 1050, ">" + (frame + 1));
                    Bars(x + 1160);
                    Print(x + 1346, ">" + (frame + 1) + "A");
                }
            }

            private void Sprockets(double band, double top, double w, double h, double step, bool up)
            {
                Brush hole = Fill(Hole, 1, 1);
                Pen rim = Line(Color.FromRgb(0xF0, 0xC2, 0x7A), 0.045, 0.75, 1), crack = Line(Color.FromRgb(0xF0, 0xC2, 0x7A), Cap, 0.9, 1);
                int torn = _r.Next(5, 9);
                for (double x = 8; x < wide; x += step)
                {
                    if (--torn == 0)
                    {
                        // Ripped open to the edge of the film.
                        torn = _r.Next(9, 14);
                        double edge = up ? 0 : band, inner = up ? top + h * 0.72 : top + h * 0.28;
                        var rip = new[] { At(x - 3, edge), At(x + w * 0.22, inner), At(x + w * 0.5, inner + (up ? 2 : -2)), At(x + w * 0.8, inner), At(x + w + 4, edge) };
                        dc.DrawGeometry(Fill(Color.FromRgb(0x6A, 0x58, 0x4A), 0.024, 1), null, Shape(rip));
                        for (int i = 1; i < rip.Length; i++) dc.DrawLine(crack, rip[i - 1], rip[i]);
                        continue;
                    }
                    dc.DrawGeometry(hole, rim, Rounded(x, top, w, h, Math.Min(5, h / 3)));
                    if (R(0, 1) < 0.12)
                    {
                        Point corner = At(x + w - 1, up ? top : top + h), middle = At(x + w + 4, up ? top - 3 : top + h + 1.5), end = At(x + w + R(8, 12), up ? top - 1 : top + h + 2.5);
                        dc.DrawLine(crack, corner, middle);
                        dc.DrawLine(crack, middle, end);
                    }
                }
            }

            // Letters of 5 by 7 dots, one unit each.
            private static readonly Dictionary<char, string> Letters = new()
            {
                ['0'] = "0E11131519110E", ['2'] = "0E11010204081F", ['3'] = "1F02040201110E", ['4'] = "02060A121F0202", ['5'] = "1F101E0101110E",
                ['6'] = "0608101E11110E", ['7'] = "1F010204080808", ['8'] = "0E11110E11110E", ['9'] = "0E11110F01020C", ['1'] = "040C040404040E",
                ['A'] = "0E11111F111111", ['E'] = "1F10101E10101F", ['F'] = "1F10101E101010", ['I'] = "0E04040404040E", ['K'] = "11121418141211",
                ['L'] = "1010101010101F", ['M'] = "111B1515111111", ['R'] = "1E11111E141211", ['S'] = "0F10100E01011E", ['T'] = "1F040404040404",
                ['Y'] = "11110A04040404", ['>'] = "00101C1F1C1000",
            };

            private const double PrintTop = 15.5;

            private void Print(double x, string words)
            {
                Brush ink = Fill(Amber, Cap, 1);
                foreach (var (along, down, far) in Dots(words)) dc.DrawRectangle(ink, null, Box(x + along, PrintTop + down, far, 1));
            }

            /// <summary>The dots of the film's print, 7 rows high. Dots side by side are one piece, so no seam shows between them.</summary>
            internal static IEnumerable<(int Along, int Down, int Far)> Dots(string words)
            {
                int x = 0;
                foreach (char letter in words)
                {
                    if (Letters.TryGetValue(letter, out string? dots))
                    {
                        for (int row = 0; row < 7; row++)
                        {
                            int line = Convert.ToInt32(dots.Substring(row * 2, 2), 16);
                            for (int from = 0; from < 5; from++)
                            {
                                int to = from;
                                while (to < 5 && (line >> (4 - to) & 1) == 1) to++;
                                if (to > from) yield return (x + from, row, to - from);
                                from = Math.Max(from, to);
                            }
                        }
                    }
                    x += letter == '>' ? 11 : 7;
                }
            }

            // No product's number: the widths are made up.
            private void Bars(double x)
            {
                Brush ink = Fill(Amber, Cap, 1);
                foreach (int bar in new[] { 2, 2, 6, 2, 2, 6, 4, 2, 4, 2, 4, 2, 4, 2, 4, 4, 4 })
                {
                    dc.DrawRectangle(ink, null, Box(x, PrintTop, bar, 7));
                    x += bar + (bar == 6 ? 4 : 3);
                }
            }

            // ---- The tools -----------------------------------------------------------------------------------------------

            private double R(double from, double to) => from + (to - from) * _r.NextDouble();
            private static Point At(double x, double y) => new(x * U, y * U);
            private static Rect Box(double x, double y, double w, double h) => new(x * U, y * U, w * U, h * U);

            private double _light = Light;

            private Brush Fill(Color color, double light, double alpha)
            {
                Color own = Tone(color, light, alpha, _light);
                var brush = new SolidColorBrush(tints is null ? own : Tint(own, tints));
                brush.Freeze();
                return brush;
            }

            private Pen Line(Color color, double light, double alpha, double thick) =>
                new(Fill(color, light, alpha), thick * U) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

            private static Geometry Shape(IReadOnlyList<Point> points)
            {
                var shape = new StreamGeometry();
                using (var to = shape.Open())
                    for (int i = 0; i < points.Count; i++)
                        if (i == 0) to.BeginFigure(points[i], true, true); else to.LineTo(points[i], true, true);
                shape.Freeze();
                return shape;
            }

            private static Geometry Rounded(double x, double y, double w, double h, double round)
            {
                var points = new List<Point>();
                (double X, double Y, double From)[] corners = [(x + w - round, y + round, -90), (x + w - round, y + h - round, 0), (x + round, y + h - round, 90), (x + round, y + round, 180)];
                foreach (var (cx, cy, from) in corners)
                    for (int i = 0; i <= 5; i++)
                    {
                        double a = (from + i * 18) * Math.PI / 180;
                        points.Add(At(cx + round * Math.Cos(a), cy + round * Math.Sin(a)));
                    }
                return Shape(points);
            }
        }
    }
}
