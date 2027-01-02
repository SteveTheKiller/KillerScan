#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KillerScan.Controls
{
    /// <summary>
    /// The rows of a language menu in columns of about ten, each read from its top down. Add the rows in their order and put the panel
    /// into the menu as its one item. It takes three columns where the menu may be wide enough for them, narrower ones before fewer, down
    /// to the longest name with its code, and then two, or one. FlyoutPlacement.Attach gives the menu the content pane's width as it opens, so a
    /// window made narrower later changes nothing until the next time. In a menu from right to left the first column is on the right.
    /// Up and down go through a column and on into the next one, left and right to the column beside it.
    /// </summary>
    internal sealed class LanguageColumns : Panel
    {
        private const int Most = 3, Rows = 10;
        /// <summary>Between two columns, with the rows' own reach of 8 into it at the right one.</summary>
        private const double Between = 23;

        private readonly Border _line = new() { Width = 1, Opacity = 0.18, IsHitTestVisible = false };
        private int _columns = 1;
        private double _wide;
        private UIElement? _menu;

        internal LanguageColumns()
        {
            // Each row sits 8 from the card's outer edge: the 1 of the border, then 15 at the left less the row's own -8, 7 at the top and
            // the bottom, and 5 at the right with the row's own 2.
            Margin = new Thickness(15, 7, 5, 7);
            // The rows have the language lists' spacing instead of a flyout row's, which in 98SE is packed. Their sides stay as they are.
            if (Application.Current.TryFindResource("LanguageRowMargin") is Thickness gap) Resources["ThemeRadioMargin"] = gap;
            if (Application.Current.TryFindResource("LanguageRowPadding") is Thickness pad && Application.Current.TryFindResource("ThemeRadioPadding") is Thickness sides)
                Resources["ThemeRadioPadding"] = new Thickness(sides.Left, pad.Top, sides.Right, pad.Bottom);
            _line.OpacityMask = new LinearGradientBrush
            {
                StartPoint = KillerScan.Services.GradientPoint.At(0, 0), EndPoint = KillerScan.Services.GradientPoint.At(0, 1),
                GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, 0.15), new GradientStop(Colors.Black, 0.85), new GradientStop(Colors.Transparent, 1) },
            };
            _line.SetResourceReference(Border.BackgroundProperty, "TextBrush");
            Children.Add(_line);
            this.PreviewKeyDown += Arrow;
            // The keyboard is on the menu itself until the first arrow.
            Loaded += (_, _) =>
            {
                if (_menu is not null) return;
                for (DependencyObject? up = VisualTreeHelper.GetParent(this); up is not null; up = VisualTreeHelper.GetParent(up))
                    if (up is ContextMenu menu) { _menu = menu; menu.PreviewKeyDown += Arrow; break; }
            };
            Unloaded += (_, _) => { if (_menu is not null) _menu.PreviewKeyDown -= Arrow; _menu = null; };
        }

        /// <summary>How many columns there are now.</summary>
        internal int Columns => _columns;

        private List<FrameworkElement> Languages() => [.. Children.OfType<FrameworkElement>().Where(row => !ReferenceEquals(row, _line))];

        private double PaneRoom()
        {
            for (DependencyObject? up = VisualTreeHelper.GetParent(this); up is not null; up = VisualTreeHelper.GetParent(up))
                if (up is ContextMenu menu) return (double)menu.GetValue(KillerFamily.Windowing.DialogScale.PaneRoomProperty);
            return double.PositiveInfinity;
        }

        private int High(int rows) => (rows + _columns - 1) / _columns;

        protected override Size MeasureOverride(Size room)
        {
            var rows = Languages();
            // A rail's menu stays beside the rail. The card has a border of 1 around this panel and its margin.
            double beside = PaneRoom() - Margin.Left - Margin.Right - 2;
            if (beside < room.Width) room = new Size(Math.Max(0, beside), room.Height);
            double least = 0;
            foreach (var row in rows)
            {
                row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                least = Math.Max(least, row.DesiredSize.Width);
            }
            least = Math.Ceiling(least);
            // As wide as is pleasant, and wider where a name needs it. The circle of 98SE's rows takes some of it.
            double wide = Math.Max(least, Application.Current.TryFindResource("LanguageCircleVisibility") is Visibility.Collapsed ? 202 : 226);
            _columns = Math.Min(Most, Math.Max(1, (rows.Count + Rows - 1) / Rows));
            while (_columns > 1 && _columns * least + (_columns - 1) * Between > room.Width) _columns--;
            _wide = double.IsInfinity(room.Width) ? wide : Math.Min(wide, Math.Max(0, Math.Floor((room.Width - (_columns - 1) * Between) / _columns)));

            int high = High(rows.Count);
            double tall = 0;
            for (int from = 0; from < rows.Count; from += high)
            {
                double column = 0;
                foreach (var row in rows.Skip(from).Take(high)) { row.Measure(new Size(_wide, double.PositiveInfinity)); column += row.DesiredSize.Height; }
                // The space under a row is for between rows.
                tall = Math.Max(tall, column - rows[Math.Min(from + high, rows.Count) - 1].Margin.Bottom);
            }
            _line.Measure(new Size(1, double.PositiveInfinity));
            return new Size(_columns * _wide + (_columns - 1) * Between, Math.Max(0, tall));
        }

        protected override Size ArrangeOverride(Size size)
        {
            var rows = Languages();
            int high = Math.Max(1, High(rows.Count));
            double y = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                if (i % high == 0) y = 0;
                rows[i].Arrange(new Rect(i / high * (_wide + Between), y, _wide, rows[i].DesiredSize.Height));
                y += rows[i].DesiredSize.Height;
            }
            // A line between two columns. Three stand apart by themselves.
            _line.Arrange(_columns == 2 ? new Rect(_wide + 6, 8, 1, Math.Max(0, size.Height - 16)) : new Rect(0, 0, 0, 0));
            return size;
        }

        private void Arrow(object sender, KeyEventArgs e)
        {
            if (e.Handled || Keyboard.Modifiers != ModifierKeys.None || e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right)) return;
            var rows = Languages();
            if (rows.Count == 0) return;
            int at = rows.FindIndex(row => row.IsKeyboardFocusWithin), high = High(rows.Count), to;
            if (at < 0) to = Math.Max(0, rows.FindIndex(row => row is RadioButton { IsChecked: true }));
            else if (e.Key is Key.Up or Key.Down) to = (at + (e.Key == Key.Down ? 1 : rows.Count - 1)) % rows.Count;
            else
            {
                int column = at / high + ((e.Key == Key.Right) == (FlowDirection == FlowDirection.LeftToRight) ? 1 : -1);
                // A menu inside another one closes on an arrow to its outside. In one of its own there is nothing there.
                if (column < 0 || column >= _columns) { e.Handled = _menu is not null; return; }
                to = Math.Min(column * high + at % high, rows.Count - 1);
            }
            e.Handled = true;
#if NET48 || WINDOWS
            rows[to].Focus();
#else
            rows[to].Focus(Avalonia.Input.NavigationMethod.Directional);
            // The first time, the menu's own row around the list takes the keyboard for itself as soon as something in it has it.
            if (!rows[to].IsFocused) rows[to].Focus(Avalonia.Input.NavigationMethod.Directional);
#endif
            rows[to].BringIntoView();
        }
    }
}
