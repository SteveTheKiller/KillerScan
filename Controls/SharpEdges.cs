#if NET48 || WINDOWS   // the fault is WPF's own
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillerScan.Controls
{
    /// <summary>
    /// Keeps the lines of an open window whole pixels when Windows' scaling changes or the window moves to a screen with another one.
    /// </summary>
    /// <remarks>
    /// WPF's Border keeps the pen that it drew its line with, rounded to pixels at the scaling of that moment, and drops it only when
    /// its BorderThickness or BorderBrush changes. After a new scaling the line was part of a pixel too thick, so it had a dim one
    /// beside it until the window was opened again. Here every border in the window is told that its thickness changed, by WPF's own
    /// callback for that. No value is set, so what a theme or a template gave it stays.
    /// </remarks>
    public static class SharpEdges
    {
        private static bool _installed;

        /// <summary>Call once at startup, before the first window.</summary>
        public static void Install()
        {
            if (_installed) return;
            _installed = true;
            // A picture sends the same event up to its window while it is being added. Its panel must not be walked through then: it
            // would sort its children without the new one and fail the next time it is asked for them.
            EventManager.RegisterClassHandler(typeof(Window), Window.DpiChangedEvent, new DpiChangedEventHandler((window, change) =>
            {
                if (ReferenceEquals(change.OriginalSource, window)) Redraw((Window)window);
            }));
        }

        private static void Redraw(DependencyObject part)
        {
            if (part is Border border)
            {
                var edge = Border.BorderThicknessProperty;
                edge.GetMetadata(border).PropertyChangedCallback?.Invoke(border, new DependencyPropertyChangedEventArgs(edge, border.BorderThickness, border.BorderThickness));
                border.InvalidateVisual();
            }
            for (int i = 0, count = VisualTreeHelper.GetChildrenCount(part); i < count; i++) Redraw(VisualTreeHelper.GetChild(part, i));
        }
    }
}
#endif
