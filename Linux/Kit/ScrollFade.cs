using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;

namespace KillerScan.Controls
{
    using Control = Avalonia.Controls.Control;   // elsewhere here it stands for WPF's, which has a template

    /// <summary>The edges of something that scrolls at which it fades out.</summary>
    [Flags]
    public enum FadeEdges { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8, All = 15 }

    /// <summary>
    /// Controls/ScrollFade.cs for Linux: what scrolls fades out into its pane at an edge that has more behind it, and only there. Set
    /// <see cref="EdgesProperty"/> on a ScrollViewer, or on a list or a tree for the one inside it. A table has it on its own (SharedDataGrid).
    /// </summary>
    public static class ScrollFade
    {
        /// <summary>How far in from an edge the content is less than whole.</summary>
        public const double Reach = 16;

        public static readonly AttachedProperty<FadeEdges> EdgesProperty = AvaloniaProperty.RegisterAttached<ScrollViewer, Control, FadeEdges>("Edges");
        public static FadeEdges GetEdges(Control on) => on.GetValue(EdgesProperty);
        public static void SetEdges(Control on, FadeEdges value) => on.SetValue(EdgesProperty, value);

        private sealed class Owner : AvaloniaObject;
        private static readonly AttachedProperty<double> StrengthProperty = AvaloniaProperty.RegisterAttached<Owner, Control, double>("Strength");
        private static readonly AttachedProperty<Fading?> FadingProperty = AvaloniaProperty.RegisterAttached<Owner, Control, Fading?>("Fading");

        static ScrollFade()
        {
            StrengthProperty.Changed.AddClassHandler<Control>((on, _) => on.GetValue(FadingProperty)?.Update());
            EdgesProperty.Changed.AddClassHandler<Control>((on, _) =>
            {
                if (on is ScrollViewer viewer)
                {
                    if (viewer.GetValue(FadingProperty) is { } known) { known.Update(); return; }
                    viewer.SetValue(FadingProperty, new Fading(viewer));
                    Themed(viewer);
                }
                else if (on is TemplatedControl list)
                {
                    list.TemplateApplied -= Pass;
                    list.TemplateApplied += Pass;
                    if (list.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault(v => v.TemplatedParent == list) is { } inner) SetEdges(inner, GetEdges(list));
                }
            });
        }

        private static void Pass(object? on, TemplateAppliedEventArgs e)
        {
            // A template can call its viewer anything, and it is in the tree once the list has its template.
            if (on is Control list && (e.NameScope.Find<ScrollViewer>("PART_ScrollViewer") ?? list.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault(v => v.TemplatedParent == list)) is { } inner) SetEdges(inner, GetEdges(list));
        }

        private static void Themed(Control on) => on.Bind(StrengthProperty, on.GetResourceObservable("ScrollFadeOpacity", value => value is double strength ? strength : 0.0));

        /// <summary>The mask for a length that starts at from, with what is behind each end, or none.</summary>
        private static ImmutableLinearGradientBrush? Mask(double strength, double before, double after, double from, double length, bool upright)
        {
            double Gone(double more) => more <= 0.5 ? 0 : strength * Math.Min(1, more / Reach);
            if (length <= 1 || strength <= 0 || Gone(before) <= 0 && Gone(after) <= 0) return null;
            static Color Left(double gone) => Color.FromArgb((byte)Math.Round(255 * (1 - gone)), 0, 0, 0);
            double edge = Math.Min(0.45, Reach / length), to = from + length;
            return new([new(0, Left(Gone(before))), new(edge, Colors.Black), new(1 - edge, Colors.Black), new(1, Left(Gone(after)))],
                startPoint: upright ? new(0, from, RelativeUnit.Absolute) : new(from, 0, RelativeUnit.Absolute),
                endPoint: upright ? new(0, to, RelativeUnit.Absolute) : new(to, 0, RelativeUnit.Absolute));
        }

        private sealed class Fading
        {
            private readonly ScrollViewer _viewer;
            private ScrollContentPresenter? _presenter;
            private Control? _content;
            private (double, double, double) _down, _across;
            private bool _pointer;

            internal Fading(ScrollViewer viewer)
            {
                _viewer = viewer;
                viewer.PropertyChanged += (_, e) =>
                {
                    if (e.Property == ScrollViewer.OffsetProperty || e.Property == ScrollViewer.ExtentProperty || e.Property == ScrollViewer.ViewportProperty || e.Property == Visual.BoundsProperty || e.Property == ContentControl.ContentProperty) Update();
                };
                viewer.TemplateApplied += (_, e) => { _presenter = e.NameScope.Find<ScrollContentPresenter>("PART_ContentPresenter"); (_down, _across) = (default, default); Update(); };
                _presenter = viewer.GetVisualDescendants().OfType<ScrollContentPresenter>().FirstOrDefault(p => p.TemplatedParent == viewer);
                viewer.AddHandler(InputElement.PointerPressedEvent, (_, _) => _pointer = true, RoutingStrategies.Tunnel, true);
                viewer.AddHandler(InputElement.KeyDownEvent, (_, _) => _pointer = false, RoutingStrategies.Tunnel, true);
                Update();
            }

            internal void Update()
            {
                if (_presenter is not { } presenter) return;
                if (presenter.Child != _content)
                {
                    _content?.RemoveHandler(Control.RequestBringIntoViewEvent, Clear);
                    _content = presenter.Child;
                    _content?.AddHandler(Control.RequestBringIntoViewEvent, Clear);
                }
                FadeEdges edges = GetEdges(_viewer);
                double strength = edges == FadeEdges.None ? 0 : _viewer.GetValue(StrengthProperty);
                double If(FadeEdges edge, double more) => strength > 0 && (edges & edge) != 0 ? Math.Min(Reach, Math.Max(0, more)) : 0;
                var down = (If(FadeEdges.Top, _viewer.Offset.Y), If(FadeEdges.Bottom, _viewer.Extent.Height - _viewer.Viewport.Height - _viewer.Offset.Y), presenter.Bounds.Height);
                var across = (If(FadeEdges.Left, _viewer.Offset.X), If(FadeEdges.Right, _viewer.Extent.Width - _viewer.Viewport.Width - _viewer.Offset.X), presenter.Bounds.Width);
                // One mask fades one way, so the second one lies on the border the presenter is in. Without one, it fades the way it scrolls.
                var around = presenter.GetVisualParent() as Border;
                bool sideways = around is null && down is (0, 0, _) && across is not (0, 0, _);
                if (down != _down || across != _across)
                {
                    (_down, _across) = (down, across);
                    var over = Mask(strength, across.Item1, across.Item2, around is null ? 0 : presenter.Bounds.X, across.Item3, upright: false);
                    presenter.OpacityMask = sideways ? over : Mask(strength, down.Item1, down.Item2, 0, down.Item3, upright: true);
                    if (around is not null) around.OpacityMask = over;
                }
            }

            // What the keyboard goes to never stands under the fade: the viewer is asked for that much more. A click must not move what is under the pointer.
            private void Clear(object? sender, RequestBringIntoViewEventArgs e)
            {
                FadeEdges edges = GetEdges(_viewer);
                if (_pointer || edges == FadeEdges.None || _viewer.GetValue(StrengthProperty) <= 0) return;
                bool upright = _viewer.Extent.Height > _viewer.Viewport.Height && e.TargetRect.Height + 2 * Reach < _viewer.Viewport.Height;
                bool level = _viewer.Extent.Width > _viewer.Viewport.Width && e.TargetRect.Width + 2 * Reach < _viewer.Viewport.Width;
                e.TargetRect = e.TargetRect.Inflate(new Thickness(
                    level && (edges & FadeEdges.Left) != 0 ? Reach : 0, upright && (edges & FadeEdges.Top) != 0 ? Reach : 0,
                    level && (edges & FadeEdges.Right) != 0 ? Reach : 0, upright && (edges & FadeEdges.Bottom) != 0 ? Reach : 0));
            }
        }

#if !NO_TABLES
        /// <summary>A table has no viewer here, but two scroll bars beside its rows.</summary>
        internal static void Table(DataGrid table, Control rows, ScrollBar? down, ScrollBar? across)
        {
            if (rows.Parent is not Panel panel) return;
            // The second mask needs something round the rows.
            var around = new Border();
            foreach (var place in new[] { Grid.RowProperty, Grid.ColumnProperty, Grid.RowSpanProperty, Grid.ColumnSpanProperty }) around.SetValue(place, rows.GetValue(place));
            int at = panel.Children.IndexOf(rows);
            panel.Children.RemoveAt(at);
            around.Child = rows;
            panel.Children.Insert(at, around);
            (double, double, double, double, double, Size) drawn = default;
            void Fit()
            {
                double strength = table.GetValue(StrengthProperty);
                double Behind(ScrollBar? bar) => bar is { IsVisible: true } ? Math.Clamp(bar.Value, 0, Reach) : 0;
                double Ahead(ScrollBar? bar) => bar is { IsVisible: true } ? Math.Clamp(bar.Maximum - bar.Value, 0, Reach) : 0;
                // A new mask draws all rows again, so there is one only when it is another one.
                var now = (strength, Behind(down), Ahead(down), Behind(across), Ahead(across), rows.Bounds.Size);
                if (now == drawn) return;
                drawn = now;
                rows.OpacityMask = Mask(strength, now.Item2, now.Item3, 0, rows.Bounds.Height, upright: true);
                around.OpacityMask = Mask(strength, now.Item4, now.Item5, 0, rows.Bounds.Width, upright: false);
            }
            foreach (var bar in new[] { down, across })
                if (bar is not null)
                    bar.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty || e.Property == RangeBase.MaximumProperty || e.Property == Visual.IsVisibleProperty) Fit(); };
            rows.SizeChanged += (_, _) => Fit();
            table.PropertyChanged += (_, e) => { if (e.Property == StrengthProperty) Fit(); };
            Themed(table);
            Fit();
        }

        /// <summary>Scrolls a table on so that the row the keyboard went to isn't its first or last one in view.</summary>
        internal static void Clear(DataGrid table, System.Collections.IList items, int from, int to)
        {
            if (table.GetValue(StrengthProperty) <= 0 || to < 0) return;
            int next = Math.Clamp(to + (to >= from ? 1 : -1), 0, items.Count - 1);
            if (next != to && items[next] is { } item) table.ScrollIntoView(item, null);
        }

        /// <summary>The same for the picked row once the table is sorted, if it is in view.</summary>
        internal static void ClearSorted(DataGrid table, Control rows, System.Collections.IList items)
        {
            if (table.GetValue(StrengthProperty) <= 0 || table.SelectedIndex is not (>= 0 and var at)) return;
            if (rows.GetVisualDescendants().OfType<DataGridRow>().FirstOrDefault(r => r.IsVisible && r.Index == at) is not { } row || Avalonia.VisualExtensions.TranslatePoint(row, default, rows) is not { } place) return;
            int next = place.Y < Reach ? at - 1 : place.Y + row.Bounds.Height > rows.Bounds.Height - Reach ? at + 1 : at;
            if (next != at && next >= 0 && next < items.Count && items[next] is { } item) table.ScrollIntoView(item, null);
        }
#endif
    }
}
