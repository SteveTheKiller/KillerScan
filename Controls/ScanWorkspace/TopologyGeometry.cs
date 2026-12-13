using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

// The folder holds ScanWorkspace partials, and a KillerScan.Controls.ScanWorkspace namespace would
// collide with the ScanWorkspace class, so this file keeps the namespace of the code that uses it.
#pragma warning disable IDE0130
namespace KillerScan.Controls
#pragma warning restore IDE0130
{
    internal static class TopologyGeometry
    {
        internal const double MinimumZoom = 0.25;
        internal const double MaximumZoom = 3;

        internal static double WheelZoom(double zoom, int delta) =>
            Math.Max(MinimumZoom, Math.Min(MaximumZoom, zoom * Math.Pow(1.1, delta / 120.0)));

        internal static double AnchoredOffset(double offset, double pointer, double oldZoom, double newZoom) =>
            (offset + pointer) * newZoom / oldZoom - pointer;

        // Pack outward along elliptical rays, testing rectangular bounds rather than their
        // diagonals. A ray can stop as soon as its own box clears the reserved center and peers.
        internal static Point[] Radial(IReadOnlyList<Size> sizes, IReadOnlyList<Rect> reserved,
            double viewportWidth, double viewportHeight, double gap, bool horizontal)
        {
            double aspect = Math.Max(0.5, Math.Min(2.5, viewportWidth / Math.Max(1, viewportHeight)));
            Point[] best = [];
            double bestScore = double.MaxValue;
            foreach (double candidate in new[] { aspect * 0.65, aspect * 0.85, aspect })
            {
                var points = PackRadial(sizes, reserved, candidate, gap, horizontal);
                var bounds = Rect.Empty;
                foreach (var box in reserved) bounds = Rect.Union(bounds, box);
                for (int i = 0; i < points.Length; i++)
                    bounds = Rect.Union(bounds, new Rect(points[i].X - sizes[i].Width / 2, points[i].Y - sizes[i].Height / 2,
                        sizes[i].Width, sizes[i].Height));
                double score = Math.Max((bounds.Width + 4 * gap) / Math.Max(1, viewportWidth),
                    (bounds.Height + 4 * gap) / Math.Max(1, viewportHeight));
                if (score < bestScore)
                {
                    best = points;
                    bestScore = score;
                }
            }
            return best;
        }

        // Evenly round ovals about the network card, one inside the next, so a big network stays
        // the size of the window instead of one ring thousands of pixels wide (Steve 2026-11-29).
        // Measured in units of a card plus its gap across (u) and two cards plus gaps down (v), so
        // the ovals read round rather than squashed by the wide cards. Two cards clear each other
        // when |du| >= 1 or |dv| >= 0.5, that is when max(|du|, 2|dv|) >= 1. Walking round a ring
        // of radius r at angle a, that distance grows by r * max(|sin a|, 2|cos a|) per radian, so
        // the cards go round at equal steps of it: close together at the sides, where they stack,
        // and farther apart at the top and bottom, where they sit side by side. A full ring is
        // 4 * sqrt(5) * r of it, and each card gets Step (1.15) for a margin. Rings sit Spacing
        // (1.2) apart, which clears max(|du|, 2|dv|) >= 1 at every angle. The first ring sits 2.6
        // units out, clear of the gateway, local and DNS cards. Rings fill in proportion to what
        // each holds, so the inner and outer ones look equally full. The gateway, local and DNS
        // cards sit on the two axes through the network card, so each ring turns until its devices
        // are as far off those axes as they can be; a device on an axis would run its link through one.
        internal static Point[] Ring(int count, Size card, double gap, bool horizontal)
        {
            if (count <= 0) return [];
            const double Inner = 2.6, Spacing = 1.2, Step = 1.15;
            static int Holds(double radius) => Math.Max(1, (int)Math.Floor(4 * Math.Sqrt(5) * radius / Step));
            // The distance walked round a ring of radius 1 up to each angle, in Samples steps.
            const int Samples = 4096;
            var walked = new double[Samples + 1];
            for (int i = 1; i <= Samples; i++)
            {
                double a = 2 * Math.PI * (i - 0.5) / Samples;
                walked[i] = walked[i - 1] + Math.Max(Math.Abs(Math.Sin(a)), 2 * Math.Abs(Math.Cos(a))) * 2 * Math.PI / Samples;
            }
            double around = walked[Samples];
            double AngleAt(double distance)
            {
                distance = ((distance % around) + around) % around;
                int low = 0, high = Samples;
                while (high - low > 1) { int mid = (low + high) / 2; if (walked[mid] <= distance) low = mid; else high = mid; }
                double part = (distance - walked[low]) / Math.Max(1e-12, walked[high] - walked[low]);
                return 2 * Math.PI * (low + part) / Samples;
            }
            var radii = new List<double> { Inner };
            while (radii.Sum(Holds) < count) radii.Add(radii[radii.Count - 1] + Spacing);
            int capacity = radii.Sum(Holds);
            var counts = radii.Select(radius => (int)Math.Floor(count * (double)Holds(radius) / capacity)).ToArray();
            // The few left over by rounding down go to the outer rings first, never past what a ring holds.
            for (int ring = radii.Count - 1, left = count - counts.Sum(); left > 0; ring = ring == 0 ? radii.Count - 1 : ring - 1)
                if (counts[ring] < Holds(radii[ring])) { counts[ring]++; left--; }
            double unitX = card.Width + gap, unitY = card.Height + gap, quarter = Math.PI / 2;
            var points = new List<Point>(count);
            for (int ring = 0; ring < radii.Count; ring++)
            {
                int n = counts[ring];
                if (n <= 0) continue;
                double stride = around / n, start = horizontal ? 0 : around / 4, turn = 0, clearance = -1;
                for (int trial = 0; trial < 64; trial++)
                {
                    double offset = stride * trial / 64, worst = double.MaxValue;
                    for (int index = 0; index < n; index++)
                    {
                        double off = AngleAt(start + offset + stride * index) % quarter;
                        worst = Math.Min(worst, Math.Min(off, quarter - off));
                    }
                    if (worst > clearance + 1e-9) { clearance = worst; turn = offset; }
                }
                for (int index = 0; index < n; index++)
                {
                    double angle = AngleAt(start + turn + stride * index);
                    points.Add(new Point(Math.Round(radii[ring] * unitX * Math.Cos(angle), 2),
                        Math.Round(radii[ring] * unitY * 2 * Math.Sin(angle), 2)));
                }
            }
            return [.. points];
        }

        private static Point[] PackRadial(IReadOnlyList<Size> sizes, IReadOnlyList<Rect> reserved,
            double aspect, double gap, bool horizontal)
        {
            var placed = reserved.ToList();
            var points = new Point[sizes.Count];
            // Alternate rays leave gaps for the second pass to fill nearer the center,
            // instead of pushing every neighbor farther out on the same expanding ring.
            foreach (int index in Enumerable.Range(0, sizes.Count).Where(i => i % 2 == 0)
                .Concat(Enumerable.Range(0, sizes.Count).Where(i => i % 2 != 0)))
            {
                double angle = 2 * Math.PI * index / sizes.Count + (horizontal ? 0 : Math.PI / 2);
                var direction = new Vector(Math.Cos(angle) * Math.Sqrt(aspect), Math.Sin(angle) / Math.Sqrt(aspect));
                double distance = 0;
                while (true)
                {
                    var point = new Point(direction.X * distance, direction.Y * distance);
                    var box = new Rect(point.X - sizes[index].Width / 2, point.Y - sizes[index].Height / 2,
                        sizes[index].Width, sizes[index].Height);
                    var clearance = new Rect(box.X - gap, box.Y - gap, box.Width + 2 * gap, box.Height + 2 * gap);
                    if (placed.All(other => !clearance.IntersectsWith(other)))
                    {
                        points[index] = point;
                        placed.Add(box);
                        break;
                    }
                    distance += Math.Max(2, gap / 2);
                }
            }
            return points;
        }
    }
}
