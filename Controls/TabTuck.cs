using System;
using System.Windows;
using System.Windows.Media;

// ============================================================
// HOW FAR A PANE TUCKS UNDER ITS TAB STRIP
//
// A pane tucks one unit under its tab strip so the active tab and the pane read as one surface.
// That only works while one layout unit is one whole device row. When the strip's real device
// scale is anything else, the active tab's foot ends on a part-covered row, and the pane's stroke,
// tucked a single unit, shows through that row as a line under the active tab. There the pane
// tucks one stroke further, so the tab's own fill covers the stroke.
//
// The device scale is the strip's own transform times Windows scaling. KillerPDF first keyed this
// off app size alone, and a 4K monitor at 150% with the app at 100% still showed the line
// (Steve 2026-11-28). Measuring the strip's transform means no app has to pass its scale in.
//
// Rules:
//   - OffWholeRows(strip) measures the strip as it sits in its window. A strip that is not in a
//     window yet reads as whole rows, so the app checks again once it is Loaded.
//   - A flip (bottom tabs drawn upside down) is still whole rows. Only the size counts.
//   - Extra(offWholeRows, stroke) is what the pane adds to its usual tuck: the pane's stroke on
//     the strip's side off whole rows, nothing otherwise.
//
// ---- Wiring it up -------------------------------------------------------------------------
//   1. Copy this file unchanged. The namespace is shared on purpose, like WorkAreaFit.
//   2. Wherever the app sets the pane's tuck, add TabTuck.Extra(TabTuck.OffWholeRows(strip),
//      stroke) to it, with the pane's border thickness on the strip's side as the stroke.
//   3. Run that again when the app size changes, when the strip is Loaded, and on the window's
//      DpiChanged, which fires when the window moves to a monitor with different scaling.
//      After an app size change, run it from a one-shot LayoutUpdated, not straight away: the
//      strip's transform reads the old size until the new one is laid out, and LayoutUpdated
//      still lands before that frame is drawn.
// ============================================================
namespace KillerFamily.Windowing
{
    public static class TabTuck
    {
        /// <summary>True when one layout unit of a strip at this transform scale and Windows scaling is
        /// not one whole device row.</summary>
        public static bool OffWholeRows(double stripScaleY, double dpiScaleY)
            => Math.Abs(Math.Abs(stripScaleY) * dpiScaleY - 1) > 0.001;

        /// <summary>True when the strip, as it sits in its window, is not on whole device rows.</summary>
        public static bool OffWholeRows(Visual strip)
        {
            if (PresentationSource.FromVisual(strip)?.RootVisual is not Visual root) return false;
            double scaleY = 1;
            if (!ReferenceEquals(strip, root) && strip.TransformToAncestor(root) is Transform t)
            {
                // The length of the strip's unit downward vector on screen, so a flip or a turn
                // leaves only the size.
                Matrix m = t.Value;
                scaleY = Math.Sqrt(m.M21 * m.M21 + m.M22 * m.M22);
            }
            return OffWholeRows(scaleY, VisualTreeHelper.GetDpi(strip).DpiScaleY);
        }

        /// <summary>What the pane adds to its usual tuck: its stroke off whole rows, nothing otherwise.</summary>
        public static double Extra(bool offWholeRows, double stroke) => offWholeRows ? stroke : 0;
    }
}
