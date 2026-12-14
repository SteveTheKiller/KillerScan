using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace KillerScan.Controls
{
    /// <summary>
    /// The map's two link styles. Straight is the dotted line from card to card, which runs under any card in
    /// its way. Curved is a solid line that bends around the cards between its two ends. The straight Line
    /// stays on the canvas either way and holds the link's ends (card drags move it); in Curved it is hidden
    /// and a Path drawn from its ends shows instead.
    /// </summary>
    public partial class ScanWorkspace
    {
        private readonly Dictionary<Line, Path> _topologyCurves = new();

        private bool TopologyCurved => _topologyOptions["LinkStyle"] == "Curved";

        /// <summary>Redraws every link in the chosen style. Runs after each build and each card drag.</summary>
        private void RouteTopologyLinks()
        {
            if (TopologyCanvas == null) return;
            double shown = _topologyOptions["Links"] == "On" ? 0.65 : 0;
            var lines = TopologyCanvas.Children.OfType<Line>().ToList();
            foreach (var stale in _topologyCurves.Where(pair => !lines.Contains(pair.Key)).Select(pair => pair.Key).ToList())
            {
                TopologyCanvas.Children.Remove(_topologyCurves[stale]);
                _topologyCurves.Remove(stale);
            }
            if (!TopologyCurved)
            {
                foreach (var line in lines) line.Opacity = shown;
                foreach (var curve in _topologyCurves.Values) TopologyCanvas.Children.Remove(curve);
                _topologyCurves.Clear();
                return;
            }
            var cards = TopologyCanvas.Children.OfType<TopologyNode>()
                .Select(card => new Rect(Canvas.GetLeft(card), Canvas.GetTop(card), card.Width, card.Height))
                .Where(rect => !double.IsNaN(rect.X) && !double.IsNaN(rect.Y)).ToList();
            foreach (var line in lines)
            {
                line.Opacity = 0;
                if (!_topologyCurves.TryGetValue(line, out var curve))
                {
                    curve = new Path { StrokeThickness = 1, IsHitTestVisible = false };
                    curve.SetResourceReference(Shape.StrokeProperty, "MutedTextBrush");
                    // Just above its line, so the cards still sit on top of it.
                    TopologyCanvas.Children.Insert(TopologyCanvas.Children.IndexOf(line) + 1, curve);
                    _topologyCurves[line] = curve;
                }
                curve.Opacity = shown;
                var from = new Point(line.X1, line.Y1);
                var to = new Point(line.X2, line.Y2);
                var bend = TopologyCurves.CurveAround(from, to, cards, 6 * TopologyScale);
                curve.Tag = bend;
                var figure = new PathFigure { StartPoint = from, IsFilled = false };
                figure.Segments.Add(new BezierSegment(bend.First, bend.Second, to, true));
                var geometry = new PathGeometry();
                geometry.Figures.Add(figure);
                geometry.Freeze();
                curve.Data = geometry;
            }
        }
    }

    internal static class TopologyCurves
    {
        /// <summary>
        /// The two control points of a curve from one card to another that keeps clear of the cards between
        /// them. A straight run that already clears them stays straight. Otherwise the curve bows to one side,
        /// a little further each try and alternating sides, until it clears every card or runs out of tries,
        /// when it takes the try that crossed the fewest.
        /// </summary>
        internal static (Point First, Point Second) CurveAround(Point from, Point to, IReadOnlyList<Rect> cards, double margin)
        {
            Vector run = to - from;
            double length = run.Length;
            (Point, Point) Straight() => (from + run / 3, from + run * 2 / 3);
            if (length < 1) return Straight();
            // The cards the link joins are its ends, not obstacles.
            var obstacles = cards.Where(card => !card.Contains(from) && !card.Contains(to))
                .Select(card => new Rect(card.X - margin, card.Y - margin, card.Width + 2 * margin, card.Height + 2 * margin)).ToList();
            if (obstacles.Count == 0) return Straight();
            Vector side = new Vector(-run.Y, run.X) / length;
            (Point, Point) best = Straight();
            int fewest = Crossings(best);
            if (fewest == 0) return best;
            double step = Math.Max(24, length / 10);
            for (int i = 1; i <= 16; i++)
            {
                double bow = step * ((i + 1) / 2) * (i % 2 == 1 ? 1 : -1);
                var bent = (from + run / 3 + side * bow, from + run * 2 / 3 + side * bow);
                int crossed = Crossings(bent);
                if (crossed < fewest) { best = bent; fewest = crossed; }
                if (crossed == 0) break;
            }
            return best;

            int Crossings((Point A, Point B) control)
            {
                var hit = new HashSet<int>();
                const int Samples = 40;
                for (int s = 1; s < Samples; s++)
                {
                    double t = (double)s / Samples, u = 1 - t;
                    var p = new Point(
                        u * u * u * from.X + 3 * u * u * t * control.A.X + 3 * u * t * t * control.B.X + t * t * t * to.X,
                        u * u * u * from.Y + 3 * u * u * t * control.A.Y + 3 * u * t * t * control.B.Y + t * t * t * to.Y);
                    for (int k = 0; k < obstacles.Count; k++)
                        if (obstacles[k].Contains(p)) hit.Add(k);
                }
                return hit.Count;
            }
        }
    }
}
