#nullable enable
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>The edges of something that scrolls at which it fades out.</summary>
    [Flags]
    public enum FadeEdges { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8, All = 15 }

    /// <summary>
    /// What scrolls fades out into its pane at an edge that has more behind it, and only there. The pane's paper, its grain and its artwork
    /// stay whole, and so does the scroll bar. It comes in with the first pixels, so it never pops.
    /// <para>Set <see cref="EdgesProperty"/> on a ScrollViewer, or on a list, a tree or a table for the one inside it. ShadowScrollViewer,
    /// OverlayScrollViewer and ShadowDataGridTemplate have it. A viewer beside a fixed gutter leaves that edge out, and None turns it off.</para>
    /// <para>What the keyboard goes to never stands under it: the viewer scrolls on by as much as it takes.</para>
    /// The theme's ScrollFadeOpacity is 0 in 98SE and in a Windows contrast theme, which have none. Linux has its own in Linux/Kit/ScrollFade.cs.
    /// </summary>
    public static class ScrollFade
    {
        /// <summary>How far in from an edge the content is less than whole.</summary>
        public const double Reach = 16;

        public static readonly DependencyProperty EdgesProperty = DependencyProperty.RegisterAttached(
            "Edges", typeof(FadeEdges), typeof(ScrollFade), new PropertyMetadata(FadeEdges.None, OnEdges));
        public static FadeEdges GetEdges(DependencyObject on) => (FadeEdges)on.GetValue(EdgesProperty);
        public static void SetEdges(DependencyObject on, FadeEdges value) => on.SetValue(EdgesProperty, value);

        private static readonly DependencyProperty StrengthProperty = DependencyProperty.RegisterAttached(
            "Strength", typeof(double), typeof(ScrollFade), new PropertyMetadata(0.0, (d, _) => (d.GetValue(FadingProperty) as Fading)?.Update()));

        // What is kept for a viewer, or true for a list that passes its edges on.
        private static readonly DependencyProperty FadingProperty = DependencyProperty.RegisterAttached("Fading", typeof(object), typeof(ScrollFade));

        private static void OnEdges(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ScrollViewer viewer)
            {
                if (viewer.GetValue(FadingProperty) is Fading known) known.Update();
                else
                {
                    viewer.SetValue(FadingProperty, new Fading(viewer));
                    viewer.SetResourceReference(StrengthProperty, "ScrollFadeOpacity");
                }
            }
            else if (d is Control list)
            {
                if (list.GetValue(FadingProperty) is null)
                {
                    list.SetValue(FadingProperty, true);
                    list.Loaded += (_, _) => Pass(list);
                    list.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => Pass(list)));   // a new template has a new viewer
                }
                Pass(list);
            }
        }

        private static void Pass(Control list)
        {
            if (Inner(list, list) is { } viewer && GetEdges(viewer) != GetEdges(list)) SetEdges(viewer, GetEdges(list));
        }

        private static ScrollViewer? Inner(DependencyObject at, Control list)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(at, i);
                if (child is ScrollViewer own && ReferenceEquals(own.TemplatedParent, list)) return own;
                if (Inner(child, list) is { } deeper) return deeper;
            }
            return null;
        }

        private sealed class Fading
        {
            private readonly ScrollViewer _viewer;
            private ScrollContentPresenter? _presenter;
            private (double, double, double, double) _down, _across;   // what the masks on it were made for
            private UIElement? _sharp;
            private bool _waits;

            internal Fading(ScrollViewer viewer)
            {
                _viewer = viewer;
                viewer.Loaded += (_, _) => { Table(); Update(); };
                viewer.SizeChanged += (_, _) => Update();
                viewer.ScrollChanged += (_, e) => { if (ReferenceEquals(e.OriginalSource, viewer)) Update(); };
                viewer.AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) => { if (ByKey) Later(() => e.NewFocus is FrameworkElement to ? Of(to) : Rect.Empty); }), true);
                viewer.AddHandler(TextBoxBase.SelectionChangedEvent, new RoutedEventHandler((_, e) => { if (ByKey && e.OriginalSource is TextBoxBase { IsKeyboardFocused: true } text) Later(() => Caret(text)); }), true);
            }

            private bool On => _viewer.GetValue(StrengthProperty) is > 0.0 && GetEdges(_viewer) != FadeEdges.None;

            // ---- the fade ----

            internal void Update()
            {
                var presenter = _viewer.Template?.FindName("PART_ScrollContentPresenter", _viewer) as ScrollContentPresenter;
                if (!ReferenceEquals(presenter, _presenter)) (_presenter, _down, _across) = (presenter, default, default);
                if (presenter is null) return;
                double strength = _viewer.GetValue(StrengthProperty) is double asked ? Math.Max(0, Math.Min(1, asked)) : 0;
                FadeEdges edges = strength > 0 ? GetEdges(_viewer) : FadeEdges.None;
                double wide = presenter.ActualWidth, high = presenter.ActualHeight;
                // A list can count in rows. What is in view says how high one is.
                double row = _viewer.CanContentScroll && _viewer.ViewportHeight > 0 ? high / _viewer.ViewportHeight : 1, column = _viewer.CanContentScroll && _viewer.ViewportWidth > 0 ? wide / _viewer.ViewportWidth : 1;
                double Gone(FadeEdges edge, double more) => (edges & edge) == 0 || more <= 0.5 ? 0 : strength * Math.Min(1, more / Reach);
                var down = (Gone(FadeEdges.Top, _viewer.VerticalOffset * row), Gone(FadeEdges.Bottom, (_viewer.ScrollableHeight - _viewer.VerticalOffset) * row), high, 0.0);
                var across = (Gone(FadeEdges.Left, _viewer.HorizontalOffset * column), Gone(FadeEdges.Right, (_viewer.ScrollableWidth - _viewer.HorizontalOffset) * column), wide, presenter.Margin.Left);
                // One mask fades one way, so the second one lies on the border the presenter is in. Without one, a viewer fades the way it scrolls,
                // up and down first: what else is around the presenter has the scroll bars in it.
                if (VisualTreeHelper.GetParent(presenter) is Border around)
                {
                    Mask(presenter, down, ref _down, upright: true);
                    Mask(around, across, ref _across, upright: false);
                }
                else
                {
                    bool upright = _viewer.ScrollableHeight > 0 || _viewer.ScrollableWidth <= 0;
                    if ((upright ? _across : _down) != default) { presenter.ClearValue(UIElement.OpacityMaskProperty); (_down, _across) = (default, default); }
                    if (upright) Mask(presenter, down, ref _down, upright: true);
                    else { across.Item4 = 0; Mask(presenter, across, ref _across, upright: false); }
                }
                Sharp(presenter);
            }

            private static void Mask(UIElement on, (double Start, double End, double Length, double From) now, ref (double, double, double, double) was, bool upright)
            {
                if (now.Length <= 1 || now.Start <= 0 && now.End <= 0) now = default;
                if (now == was) return;
                was = now;
                if (now == default) { on.ClearValue(UIElement.OpacityMaskProperty); return; }
                static Color Left(double gone) => Color.FromArgb((byte)Math.Round(255 * (1 - gone)), 0, 0, 0);
                double edge = Math.Min(0.45, Reach / now.Length), to = now.From + now.Length;
                // In units of its own: a share would count the rows that are out of sight too.
                var mask = new LinearGradientBrush
                {
                    MappingMode = BrushMappingMode.Absolute,
                    StartPoint = upright ? GradientPoint.Px(0, now.From) : GradientPoint.Px(now.From, 0),
                    EndPoint = upright ? GradientPoint.Px(0, to) : GradientPoint.Px(to, 0),
                };
                mask.GradientStops.Add(new GradientStop(Left(now.Start), 0));
                mask.GradientStops.Add(new GradientStop(Colors.Black, edge));
                mask.GradientStops.Add(new GradientStop(Colors.Black, 1 - edge));
                mask.GradientStops.Add(new GradientStop(Left(now.End), 1));
                mask.Freeze();
                on.OpacityMask = mask;
            }

            // Under a mask WPF draws text in gray, so it would change its look with the first pixel that is scrolled. The content asks for
            // ClearType again, where it had it: in a window that isn't see-through, and with no effect around it.
            private void Sharp(ScrollContentPresenter presenter)
            {
                bool masked = _down != default || _across != default;
                var content = masked && VisualTreeHelper.GetChildrenCount(presenter) > 0 ? VisualTreeHelper.GetChild(presenter, 0) as UIElement : null;
                if (ReferenceEquals(content, _sharp)) return;
                _sharp?.ClearValue(RenderOptions.ClearTypeHintProperty);
                _sharp = content;
                if (content is not null && HadClearType(presenter)) RenderOptions.SetClearTypeHint(content, ClearTypeHint.Enabled);
            }

            private static bool HadClearType(ScrollContentPresenter presenter)
            {
                if (PresentationSource.FromVisual(presenter) is not HwndSource { UsesPerPixelOpacity: false }) return false;
                var own = VisualTreeHelper.GetParent(presenter);
                for (DependencyObject? at = own; at is not null; at = VisualTreeHelper.GetParent(at))
                    if (at is UIElement one && (one.Effect is not null || one.CacheMode is not null || one.Opacity < 1 || !ReferenceEquals(at, own) && one.OpacityMask is not null)) return false;
                return true;
            }

            // ---- what the keyboard goes to ----

            // A click must not move what is under the pointer.
            private static bool ByKey => InputManager.Current.MostRecentInputDevice is KeyboardDevice;

            // Once the viewer has brought it into view itself.
            private void Later(Func<Rect> where)
            {
                if (_waits || !On) return;
                _waits = true;
                _viewer.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { _waits = false; Clear(where()); }));
            }

            private Rect Of(FrameworkElement part) => _presenter is { } presenter && part.IsVisible && presenter.IsAncestorOf(part)
                ? part.TransformToAncestor(presenter).TransformBounds(new Rect(part.RenderSize)) : Rect.Empty;

            private Rect Caret(TextBoxBase text)
            {
                Rect at = text switch
                {
                    TextBox plain => plain.GetRectFromCharacterIndex(plain.CaretIndex),
                    RichTextBox rich => rich.CaretPosition.GetCharacterRect(System.Windows.Documents.LogicalDirection.Forward),
                    _ => Rect.Empty,
                };
                if (at.IsEmpty || _presenter is not { } presenter) return Rect.Empty;
                // The viewer can be around the text box or be the one inside it.
                return presenter.IsAncestorOf(text) ? text.TransformToAncestor(presenter).TransformBounds(at)
                    : text.IsAncestorOf(presenter) ? text.TransformToDescendant(presenter)?.TransformBounds(at) ?? Rect.Empty : Rect.Empty;
            }

            private void Clear(Rect at)
            {
                if (at.IsEmpty || !On || _presenter is not { } presenter) return;
                FadeEdges edges = GetEdges(_viewer);
                double By(double from, double to, double length, FadeEdges first, FadeEdges last, double before, double after) =>
                    to - from > length - 2 * Reach ? 0
                    : (edges & first) != 0 && from < Reach && before > 0 ? from - Reach
                    : (edges & last) != 0 && to > length - Reach && after > 0 ? to - length + Reach : 0;
                double down = By(at.Top, at.Bottom, presenter.ActualHeight, FadeEdges.Top, FadeEdges.Bottom, _viewer.VerticalOffset, _viewer.ScrollableHeight - _viewer.VerticalOffset);
                double across = By(at.Left, at.Right, presenter.ActualWidth, FadeEdges.Left, FadeEdges.Right, _viewer.HorizontalOffset, _viewer.ScrollableWidth - _viewer.HorizontalOffset);
                if (Math.Abs(down) > 0.01) _viewer.ScrollToVerticalOffset(_viewer.VerticalOffset + (_viewer.CanContentScroll && Rows ? Math.Sign(down) : down));
                if (Math.Abs(across) > 0.01) _viewer.ScrollToHorizontalOffset(_viewer.HorizontalOffset + across);
            }

            // The viewer counts in rows and not in pixels.
            private bool Rows => _presenter is { } presenter && Math.Abs(_viewer.ViewportHeight - presenter.ActualHeight) > 1;

            // Sorting puts the selected row somewhere else.
            private bool _table;
            private void Table()
            {
                if (_table || _viewer.TemplatedParent is not DataGrid grid) return;
                _table = true;
                grid.Sorting += (_, _) => Later(() => grid.SelectedItem is { } item && grid.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement row
                    && Of(row) is { IsEmpty: false } at && at.Bottom > 0 && at.Top < _presenter!.ActualHeight ? at : Rect.Empty);
            }
        }
    }
}
