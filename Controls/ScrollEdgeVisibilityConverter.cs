using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace KillerScan.Controls
{
    // Whether more content lies past an edge. Values are the scroll offset and the scrollable
    // extent on one axis; the parameter picks the edge, "Start" (top or left) or "End" (bottom or
    // right). For an app's own scroll cues: the kit's viewers fade instead (ScrollFade.cs).
    public sealed class ScrollEdgeVisibilityConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 2 || values[0] is not double offset || values[1] is not double extent)
                return Visibility.Collapsed;
            bool start = !string.Equals(parameter as string, "End", StringComparison.Ordinal);
            bool more = start ? offset > 0.5 : extent - offset > 0.5;
            return more ? Visibility.Visible : Visibility.Collapsed;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
