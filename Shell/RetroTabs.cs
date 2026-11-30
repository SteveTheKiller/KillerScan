using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace KillerScan.Shell
{
    /// <summary>
    /// The 98SE look of the view tabs: Windows 98's own tab control, which KillerShell's
    /// FilePane draws with a template and this strip draws by hand. One light source, top-left:
    /// every tab has a white left edge and a #808080 then black right edge. The selected tab
    /// wears the page's face, is two pixels wider than its cell on each side so it overlaps its
    /// neighbours, and runs into the page; the others wear the darker TabInactiveBrush, sit two
    /// pixels shorter at both ends and stay behind it. Where the strip joins the page the page
    /// draws its own line across the strip, broken by the selected tab: a white top line with the
    /// tabs above (raised page), a black foot over a #808080 shade with the tabs below. The
    /// strip starts two pixels in, as Win98's does, so the selected end tab reaches the page edge.
    /// Separate from MainWindow so a test can lay a strip out and render it without a window.
    /// </summary>
    internal static class RetroTabs
    {
        internal const double Overhang = 2;
        internal const double Step = 2;
        internal const string PageLineTag = "retro-page-line", FootShadeTag = "retro-foot-shade", FootTag = "retro-foot";

        /// <summary>The strip's inset and the page's join lines, for one placement.</summary>
        internal static void ApplyBand(Grid band, UniformGrid strip, bool retro, bool bottom)
        {
            Panel.SetZIndex(strip, 2);
            strip.Margin = retro ? new Thickness(Overhang, 0, Overhang, 0) : new Thickness(0);
            var pageLine = Line(band, PageLineTag, "BevelLightBrush");
            var footShade = Line(band, FootShadeTag, "BevelDarkBrush");
            var foot = Line(band, FootTag, "BevelOuterDarkBrush");
            // Top strip: the page's white top line sits on the page's border row, the second row
            // of the strip's two-row overlap. Bottom strip: the #808080 shade takes that row and
            // the black foot the row after it, against the tabs.
            pageLine.Visibility = retro && !bottom ? Visibility.Visible : Visibility.Collapsed;
            pageLine.VerticalAlignment = VerticalAlignment.Bottom;
            // One short of the right end, where the page's black right edge runs up to the top row.
            pageLine.Margin = new Thickness(0, 0, 1, 1);
            footShade.Visibility = retro && bottom ? Visibility.Visible : Visibility.Collapsed;
            footShade.VerticalAlignment = VerticalAlignment.Top;
            footShade.Margin = new Thickness(0);
            foot.Visibility = footShade.Visibility;
            foot.VerticalAlignment = VerticalAlignment.Top;
            foot.Margin = new Thickness(0, 1, 0, 0);
        }

        private static Border Line(Grid band, string tag, string brushKey)
        {
            foreach (var child in band.Children)
                if (child is Border found && Equals(found.Tag, tag)) return found;
            var line = new Border { Tag = tag, Height = 1, IsHitTestVisible = false, SnapsToDevicePixels = true, UseLayoutRounding = true };
            line.SetResourceReference(Border.BackgroundProperty, brushKey);
            Panel.SetZIndex(line, 1);
            band.Children.Add(line);
            return line;
        }

        /// <summary>One tab's 98SE chrome. Called for every tab on every placement or theme
        /// change; with retro false it only clears what this set.</summary>
        internal static void StyleTab(ViewTab tab, bool retro, bool active, bool bottom, string activeFace = "BackgroundBrush")
        {
            tab.RetroTopEdges = retro && !bottom;
            tab.RetroBottomEdges = retro && bottom;
            Panel.SetZIndex(tab, retro && active ? 1 : 0);
            if (!retro) { tab.Margin = new Thickness(0); return; }
            tab.CornerRadius = new CornerRadius(0);
            tab.BorderThickness = new Thickness(0);
            tab.BorderBrush = null;
            // The selected tab wears the face of the surface it opens into (the list, or the column header above a
            // table), so it reads as part of the content rather than a gray box under it.
            tab.SetResourceReference(Border.BackgroundProperty, active ? activeFace : "TabInactiveBrush");
            tab.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
            // The margin is layout, which the bottom strip's flip does not touch, and it is the
            // same both ways up: the selected tab overhangs its cell and runs the full row; the
            // others stop Step short at the page (where the page line shows through) and at the
            // outer edge (where they sit a step lower than the selected one).
            // Both stop on the page line, so no tab runs down into the content; the selected one
            // stands Step taller at the outer edge instead.
            // The selected tab is part of the page, as in Win98 (and KillerShell's 98SE tab): it covers the page's two
            // join rows, so the page's line breaks under it instead of running across it as if the tab hung below.
            tab.Margin = !active ? new Thickness(0, Step, 0, Step) : new Thickness(-Overhang, 0, -Overhang, 0);
        }

        /// <summary>
        /// A Win98 tab above the page: white left and top edge, #808080 then black down the
        /// right, the two top corners cut on the diagonal, and no foot, because the tab opens into
        /// the page (the selected one) or stops above the page line (the others). The kit's
        /// TabSurfaceBorder draws the bottom strip's edges; this is its top-strip counterpart.
        /// </summary>
        internal static Geometry? TopEdgesClip(FrameworkElement tab)
        {
            // Win98's top corners are cut, as KillerNotes draws them (Steve 2026-11-29): the top row loses two pixels
            // at each end and the row under it one, so the strip shows through the three pixels outside the diagonal.
            double w = Math.Round(tab.RenderSize.Width), h = Math.Round(tab.RenderSize.Height);
            if (w < 6 || h < 4) return null;
            var figure = new PathFigure { StartPoint = new Point(2, 0), IsClosed = true, IsFilled = true };
            foreach (var p in new[] { new Point(w - 2, 0), new Point(w - 2, 1), new Point(w - 1, 1), new Point(w - 1, 2), new Point(w, 2),
                new Point(w, h), new Point(0, h), new Point(0, 2), new Point(1, 2), new Point(1, 1), new Point(2, 1) })
                figure.Segments.Add(new LineSegment(p, false));
            var clip = new PathGeometry([figure]);
            clip.Freeze();
            return clip;
        }

        internal static void DrawTopEdges(DrawingContext dc, FrameworkElement tab, bool active, bool last = false)
        {
            int w = (int)Math.Round(tab.RenderSize.Width), h = (int)Math.Round(tab.RenderSize.Height);
            if (w < 6 || h < 4) return;
            Brush light = (tab.TryFindResource("BevelLightBrush") as Brush) ?? Brushes.White;
            Brush inner = (tab.TryFindResource("BevelInnerLightBrush") as Brush) ?? new SolidColorBrush(Color.FromRgb(0xDF, 0xDF, 0xDF));
            Brush shadow = (tab.TryFindResource("BevelDarkBrush") as Brush) ?? Brushes.Gray;
            Brush dark = (tab.TryFindResource("BevelOuterDarkBrush") as Brush) ?? Brushes.Black;
            void Px(Brush b, int x, int y, int cw = 1, int ch = 1) => dc.DrawRectangle(b, null, new Rect(x, y, cw, ch));

            // Two pixels a side, as the page: white then #dfdfdf on the top and left, #808080 then black down the right.
            // The top corners are cut: the top row stops two short of each side and one diagonal pixel, white on the
            // left and black on the right, joins it to the side a row down (TopEdgesClip cuts the face to match).
            Px(light, 2, 0, w - 4, 1);            // top, outer
            Px(light, 1, 1);                      // left corner
            Px(inner, 2, 1, w - 4, 1);            // top, inner
            Px(dark, w - 2, 1);                   // right corner
            Px(light, 0, 2, 1, h - 2);            // left, outer
            Px(inner, 1, 2, 1, h - 2);            // left, inner
            if (!active || last)
            {
                Px(shadow, w - 2, 2, 1, h - 2);   // right, inner
                Px(dark, w - 1, 2, 1, h - 2);     // right, outer
                return;
            }
            // The selected tab runs the band's full height: its last two rows are the page's white top line
            // (ApplyBand) and the page's #dfdfdf row under it. Its right edge meets them on a stairstep, outer to
            // outer and inner to inner: the black stops a row above the white, which runs on under the black's
            // column; the #808080 stops on the white row, and the #dfdfdf runs on under the #808080's column.
            Px(dark, w - 1, 2, 1, h - 4);         // right, outer
            Px(shadow, w - 2, 2, 1, h - 3);       // right, inner
            Px(light, w - 1, h - 2);              // page top, outer
            Px(inner, w - 2, h - 1, 2, 1);        // page top, inner
        }
    }
}
