using System;
using System.Windows;
using System.Windows.Controls;

namespace KillerScan.Controls
{
    /// <summary>
    /// Takes a tooltip down with what it describes. WPF closes one only when the mouse moves, so after a shortcut that
    /// changed the view or opened a dialog, the tooltip of a device nobody saw anymore stayed over the new content.
    /// </summary>
    internal static class TooltipOwner
    {
        internal static void Register() =>
            EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.OpenedEvent, new RoutedEventHandler(Opened));

        private static void Opened(object sender, RoutedEventArgs e)
        {
            if (sender is not ToolTip { PlacementTarget: UIElement owner } tip) return;
            var window = Window.GetWindow(owner);
            void Hidden(object s, DependencyPropertyChangedEventArgs a) { if (!owner.IsVisible) tip.IsOpen = false; }
            void Left(object? s, EventArgs a) => tip.IsOpen = false;
            void Closed(object s, RoutedEventArgs a)
            {
                tip.Closed -= Closed;
                owner.IsVisibleChanged -= Hidden;
                if (window != null) window.Deactivated -= Left;
            }
            owner.IsVisibleChanged += Hidden;
            if (window != null) window.Deactivated += Left;
            tip.Closed += Closed;
        }
    }
}
