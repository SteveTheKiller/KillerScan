using System.Runtime.CompilerServices;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using KeyModifiers = Avalonia.Input.KeyModifiers;

namespace KillerFamily.Controls;

/// <summary>
/// The family's mouse-wheel step on Linux, the one Controls/WheelScroll.cs gives every view on Windows: 40 pixels a notch for
/// each line of the desktop's wheel setting, 120 with nothing set. Avalonia moves 50. It still decides which view the wheel
/// belongs to, inner before outer, and this only makes that view's step longer. A touchpad sends parts of a notch and follows
/// the finger, so it keeps Avalonia's distance. A text box and a view that counts its own steps, such as a note, keep theirs.
/// <see cref="Register"/> runs once at the app's start.
/// </summary>
public static class WheelNotch
{
    private const double AvaloniaStep = 50;   // ScrollContentPresenter's own, for one notch
    private static readonly ConditionalWeakTable<ScrollContentPresenter, StrongBox<Vector>> Before = new();
    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        // WPF's view takes the mouse anywhere on it, Avalonia's only where something is drawn. Between two lines of text the wheel
        // would go to whatever lies behind the view.
        ScrollContentPresenter.BackgroundProperty.OverrideDefaultValue<ScrollContentPresenter>(Brushes.Transparent);
        // On the way down each view's place is noted, and on the way up, once Avalonia is done, the one that moved goes on.
        InputElement.PointerWheelChangedEvent.AddClassHandler<ScrollContentPresenter>((view, _) => Before.GetOrCreateValue(view).Value = view.Offset, RoutingStrategies.Tunnel, true);
        InputElement.PointerWheelChangedEvent.AddClassHandler<ScrollContentPresenter>(GoOn, RoutingStrategies.Bubble, true);
#if !NO_TABLES
        KillerFamily.Compat.SharedDataGrid.WheelStep = Step;   // a table scrolls its rows itself, in no ScrollContentPresenter
#endif
    }

    private static void GoOn(ScrollContentPresenter view, Avalonia.Input.PointerWheelEventArgs e)
    {
        double notches = e.Delta.Y;
        if (notches == 0 || notches != Math.Round(notches) || (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Alt)) != 0
            || !Before.TryGetValue(view, out var before) || view.Child is ILogicalScrollable { IsLogicalScrollEnabled: true }
            || view.TemplatedParent is not ScrollViewer scroller || scroller.FindAncestorOfType<Avalonia.Controls.TextBox>() != null) return;
        Vector from = before.Value;
        double height = view.Extent.Height - view.Viewport.Height, width = view.Extent.Width - view.Viewport.Width;
        if (height > 0)
        {
            // Only Avalonia's own step is made longer. A view that is at its end, or that a handler of the app's moved, stays there.
            double own = Math.Clamp(from.Y - notches * AvaloniaStep, 0, height);
            if (Math.Abs(own - from.Y) < 0.01 || Math.Abs(own - view.Offset.Y) > 0.01) return;
            view.SetCurrentValue(ScrollContentPresenter.OffsetProperty, view.Offset.WithY(Math.Clamp(from.Y - Step(notches, view.Viewport.Height), 0, height)));
        }
        else if (!e.Handled && width > 0 && scroller.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled)
        {
            // A view that only scrolls sideways takes the wheel sideways, as on Windows.
            double to = Math.Clamp(from.X - Step(notches, view.Viewport.Width), 0, width);
            if (Math.Abs(to - from.X) < 0.01) return;
            view.SetCurrentValue(ScrollContentPresenter.OffsetProperty, view.Offset.WithX(to));
            e.Handled = true;
        }
    }

    private static double Step(double notches, double viewport) => WheelScroll.Step((int)(notches * 120), Accessibility.DesktopInput.Current.WheelLines, viewport);
}
