using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
#if !NET48 && !WINDOWS
using KillerFamily.Compat;
#endif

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
        internal const string FootShadeTag = "retro-foot-shade", FootTag = "retro-foot";

        /// <summary>
        /// How the strip's units land on the screen. The page draws its edge in lines a whole number of device pixels
        /// thick for the display's scale, and the app size never touches them. The strip is scaled by both, so off 100%
        /// one of its units is not one of those lines, and a tab that ended at its own rounded height left the page's
        /// edge showing as a light line under the selected tab. The strip above the page is laid out and drawn in the
        /// page's lines instead, on whole pixels.
        /// </summary>
        internal readonly struct StripScale(double display, double app)
        {
            internal static StripScale One => new(1, 1);

            internal double Display => display;
            /// <summary>Device pixels in one of the strip's units.</summary>
            internal double Unit => display * app;
            /// <summary>One of the page's edge lines, in device pixels.</summary>
            internal double Pixels => Math.Max(1, Math.Round(display));
            /// <summary>The same line in the strip's units.</summary>
            internal double Line => Pixels / Unit;
            /// <summary>How far the strip reaches over the page, in the units outside it: the page's two edge lines.</summary>
            internal double Tuck => Step * Pixels / display;

            /// <summary>Where the page starts under the top of a strip this tall, in device pixels: the strip's row is its
            /// height less the tuck, which layout rounds to whole pixels.</summary>
            internal double PageTop(double height) => Math.Round(Math.Round(height * Unit - Step * Pixels, 3));

            internal bool Same(StripScale other) => Math.Abs(Unit - other.Unit) < 0.0001 && Math.Abs(display - other.Display) < 0.0001;
        }

        /// <summary>The strip's inset and the page's join lines, for one placement.</summary>
        internal static void ApplyBand(Grid band, UniformGrid strip, bool retro, bool bottom, StripScale scale)
        {
            Panel.SetZIndex(strip, 2);
            double inset = Overhang * (bottom ? 1 : scale.Line);
            strip.Margin = retro ? new Thickness(inset, 0, inset, 0) : new Thickness(0);
            // Top strip: the page's top edge, which the selected tab covers. Bottom strip: the #808080 shade takes the
            // page's border row and the black foot the row after it, against the tabs.
            var edge = Edge(band);
            edge.Visibility = retro && !bottom ? Visibility.Visible : Visibility.Collapsed;
            edge.Scale = scale;
            var footShade = Line(band, FootShadeTag, "BevelDarkBrush");
            var foot = Line(band, FootTag, "BevelOuterDarkBrush");
            footShade.Visibility = retro && bottom ? Visibility.Visible : Visibility.Collapsed;
            footShade.VerticalAlignment = VerticalAlignment.Top;
            footShade.Margin = new Thickness(0);
            foot.Visibility = footShade.Visibility;
            foot.VerticalAlignment = VerticalAlignment.Top;
            foot.Margin = new Thickness(0, 1, 0, 0);
        }

        private static PageEdge Edge(Grid band)
        {
            foreach (var child in band.Children)
                if (child is PageEdge found) return found;
            var edge = new PageEdge { IsHitTestVisible = false };
            Panel.SetZIndex(edge, 1);
            band.Children.Add(edge);
            return edge;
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
        internal static void StyleTab(ViewTab tab, bool retro, bool active, bool bottom, StripScale scale, string activeFace = "BackgroundBrush")
        {
            tab.RetroTopEdges = retro && !bottom;
            tab.RetroBottomEdges = retro && bottom;
            tab.RetroScale = scale;
            // The list's white face carries on into the open tab below it, where a white left edge can't be seen, so its
            // left side is the page's own gray rule.
            tab.PageEdgeLeft = retro && bottom && active;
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
            double line = bottom ? 1 : scale.Line;
            tab.Margin = !active ? new Thickness(0, Step * line, 0, Step * line) : new Thickness(-Overhang * line, 0, -Overhang * line, 0);
        }

        private static Brush Find(FrameworkElement on, string key, Brush fallback) => (on.TryFindResource(key) as Brush) ?? fallback;

        /// <summary>
        /// A Win98 tab above the page: white left and top edge, #808080 then black down the
        /// right, the two top corners cut on the diagonal, and no foot, because the tab opens into
        /// the page (the selected one) or stops above the page line (the others). The kit's
        /// TabSurfaceBorder draws the bottom strip's edges; this is its top-strip counterpart.
        /// <paramref name="first"/> and <paramref name="last"/> say the tab stands on the page's own left or right edge.
        /// </summary>
        internal static void DrawTopEdges(DrawingContext dc, FrameworkElement tab, Brush? face, StripScale scale, bool active, bool first = false, bool last = false)
        {
            double unit = scale.Unit, line = scale.Pixels;
            // The tab's own corner, in device pixels from the strip band's corner, which layout puts on a whole pixel.
            Vector at = VisualTreeHelper.GetOffset(tab);
            double inset = Math.Round(Overhang * scale.Line * scale.Display) / scale.Display;
            double x = (inset + at.X) * unit, y = at.Y * unit;
            double left = Math.Round(x), right = Math.Round(x + tab.RenderSize.Width * unit), top = active ? 0 : Step * line;
            // The page starts under the strip's whole row, whose height the page's own edge goes by too (PageEdge). A closed
            // tab's height and steps are each rounded by themselves at a larger app size, and added up they came out a line
            // off: its face covered the page's white line, or left a gap above it.
            double page = scale.PageTop(RowHeight(tab));
            if (right - left < 6 * line || page - top < 2 * line) return;
            using var exact = new Unsnapped(dc);
            // The selected tab covers the page's two edge lines, and the top of what the page holds where the app size
            // makes that thicker than the lines: a table header's own white top.
            // Layout rounds the page's line and the header's to the display first and the app size enlarges both after, so
            // they can end between two pixels, as the strip can start there: one more row covers that.
            double app = unit / scale.Display;
            double uneven = Math.Abs(app - 1) > 0.001 ? Math.Ceiling(2 * line * app - 0.01) + 1 : 0;
            double foot = active ? page + Math.Max(Math.Max(2 * line, Math.Ceiling(line + unit - 0.01)), uneven) : page;
            void Px(Brush? b, double l, double t, double r, double e)
            {
                if (b != null && r > l && e > t) dc.DrawRectangle(b, null, new Rect((l - x) / unit, (t - y) / unit, (r - l) / unit, (e - t) / unit));
            }
            Brush light = Find(tab, "BevelLightBrush", Brushes.White), shadow = Find(tab, "BevelDarkBrush", Brushes.Gray), dark = Find(tab, "BevelOuterDarkBrush", Brushes.Black);
            Brush inner = Find(tab, "BevelInnerLightBrush", InnerLight);

            // Win98's top corners are cut, as KillerNotes draws them (Steve 2026-11-29): the top row loses two pixels
            // at each end and the row under it one, so the strip shows through the three pixels outside the diagonal.
            Px(face, left + 2 * line, top, right - 2 * line, top + line);
            Px(face, left + line, top + line, right - line, top + 2 * line);
            Px(face, left, top + 2 * line, right, foot);

            // Two pixels a side, as the page: white then #dfdfdf on the top and left, #808080 then black down the right.
            // The top corners are cut: the top row stops two short of each side and one diagonal pixel, white on the
            // left and black on the right, joins it to the side a row down.
            Px(light, left + 2 * line, top, right - 2 * line, top + line);              // top, outer
            Px(light, left + line, top + line, left + 2 * line, top + 2 * line);        // left corner
            Px(inner, left + 2 * line, top + line, right - 2 * line, top + 2 * line);   // top, inner
            Px(dark, right - 2 * line, top + line, right - line, top + 2 * line);       // right corner
            // The sides run down over the page's edge lines, and on into the page only where they are its own edges.
            double join = active ? page + 2 * line : page;
            Px(light, left, top + 2 * line, left + line, first ? foot : join);             // left, outer
            Px(inner, left + line, top + 2 * line, left + 2 * line, first ? foot : join);  // left, inner
            if (!active || last)
            {
                Px(shadow, right - 2 * line, top + 2 * line, right - line, foot);       // right, inner
                Px(dark, right - line, top + 2 * line, right, foot);                    // right, outer
                return;
            }
            // The selected tab runs over the page's white top line and the #dfdfdf row under it (PageEdge). Its right
            // edge meets them on a stairstep, outer to outer and inner to inner: the black stops a row above the white,
            // which runs on under the black's column; the #808080 stops on the white row, and the #dfdfdf runs on under
            // the #808080's column.
            Px(dark, right - line, top + 2 * line, right, page);                        // right, outer
            Px(shadow, right - 2 * line, top + 2 * line, right - line, page + line);    // right, inner
            Px(light, right - line, page, right, page + line);                          // page top, outer
            Px(inner, right - 2 * line, page + line, right, page + 2 * line);           // page top, inner
        }

        /// <summary>The height of the row the strip gives this tab. WPF draws a tab before the strip has its own size.</summary>
        private static double RowHeight(FrameworkElement tab) =>
#if NET48 || WINDOWS
            LayoutInformation.GetLayoutSlot(tab).Height;
#else
            VisualTreeHelper.GetParent(tab) is FrameworkElement strip ? strip.RenderSize.Height : tab.RenderSize.Height;
#endif

        private static readonly Brush InnerLight = new SolidColorBrush(Color.FromRgb(0xDF, 0xDF, 0xDF));

        /// <summary>
        /// Drawing that WPF leaves where it was put. SnapsToDevicePixels moves whatever is near an element's own edge by
        /// as much as that edge is off a whole pixel, and at 110% app size a tab's foot is, so edges already on whole
        /// pixels came out blurred. An empty guideline set turns that off. Avalonia doesn't snap.
        /// </summary>
        private readonly struct Unsnapped : IDisposable
        {
#if NET48 || WINDOWS
            private static readonly GuidelineSet None = (GuidelineSet)new GuidelineSet().GetAsFrozen();
            private readonly DrawingContext _on;
            internal Unsnapped(DrawingContext on) { _on = on; on.PushGuidelineSet(None); }
            public void Dispose() => _on.Pop();
#else
            internal Unsnapped(DrawingContext on) => _ = on;
            public void Dispose() { }
#endif
        }

        /// <summary>The page's top edge across a strip above it, white over #dfdfdf, one short of each end where the page's
        /// own sides run up to the top row. The selected tab lies over it.</summary>
#if NET48 || WINDOWS
        private sealed class PageEdge : FrameworkElement
#else
        private sealed class PageEdge : DrawnElement
#endif
        {
            private StripScale _scale = StripScale.One;

            internal StripScale Scale { set { _scale = value; InvalidateVisual(); } }

            protected override void OnRender(DrawingContext dc)
            {
                double unit = _scale.Unit, line = _scale.Pixels;
                double page = _scale.PageTop(ActualHeight), width = Math.Round(ActualWidth * unit);
                if (page < 0 || width < 4 * line) return;
                using var exact = new Unsnapped(dc);
                void Px(Brush b, double l, double t, double r) => dc.DrawRectangle(b, null, new Rect(l / unit, t / unit, (r - l) / unit, line / unit));
                Px(Find(this, "BevelLightBrush", Brushes.White), 0, page, width - line);
                Px(Find(this, "BevelInnerLightBrush", InnerLight), line, page + line, width - 2 * line);
            }
        }
    }
}
