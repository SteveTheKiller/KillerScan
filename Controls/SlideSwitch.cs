#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
#if NET48 || WINDOWS
using RadioButton = System.Windows.Controls.RadioButton;
#else
using RadioButton = Avalonia.Controls.RadioButton;
#endif

namespace KillerScan.Controls
{
    /// <summary>
    /// One of two or more choices: one long cut piece that holds the words, and one piece in the selection's color that slides to
    /// the choice that is picked, quick at first. Each word changes color exactly where the piece covers it.
    /// <code>
    /// &lt;kui:SlideSwitch&gt;&lt;StackPanel Orientation="Horizontal"&gt;
    ///     &lt;RadioButton GroupName="Side" Content="Album" IsChecked="True"/&gt;&lt;RadioButton GroupName="Side" Content="Camera"/&gt;
    /// &lt;/StackPanel&gt;&lt;/kui:SlideSwitch&gt;
    /// </code>
    /// The choices are ordinary radio buttons right beside each other in any panel, with no margins. The switch gives them their
    /// style (SlideSegment in Controls.xaml), follows IsChecked, whoever sets it, and keeps no state of its own. A choice is drawn
    /// twice, once in each color, so its content is text, or anything else with a ContentTemplate.
    /// <para>In 98SE and a Windows contrast theme it is the plain track with a button on it that it always was (CardSegment), and
    /// nothing slides. It jumps too while animations are off.</para>
    /// </summary>
    public class SlideSwitch : CutFace
    {
        // What stays free between the piece and the track's own edge, its line included.
        private const double Gap = 3;

        private readonly List<RadioButton> _known = new();
        private readonly HashSet<RadioButton> _heard = new();
        private RadioButton? _picked;
        private bool? _dressed;
        private double _fromStart, _fromEnd;

        // How far the piece has come from where it was to the choice that is picked, from 0 to 1.
        private static readonly DependencyProperty SlideProperty = DependencyProperty.Register(
            "Slide", typeof(double), typeof(SlideSwitch), new PropertyMetadata(1.0, (d, _) => (d as SlideSwitch)?.Place()));

        public SlideSwitch()
        {
            Padding = new Thickness(2);
            HorizontalAlignment = HorizontalAlignment.Left;
            this.IsEnabledChanged += (_, _) => { Fade(); Place(); };
        }

        // Off, the track, its piece and its words fade as one, as a button does. A single choice that is off fades alone.
        private void Fade()
        {
            bool cut = IsCut, whole = cut && !CanBeClicked;
            SetFaded(this, whole);
            foreach (RadioButton choice in _known) SetFaded(choice, cut && !whole && !choice.IsEnabled);
        }

        private static void SetFaded(UIElement on, bool faded)
        {
            double wanted = faded ? 0.5 : 1;
            if (on.Opacity != wanted) on.Opacity = wanted;
        }

        // ---- the choices ---------------------------------------------------------------------------------------------

        private RadioButton[] Choices() => (Child as Panel)?.Children.OfType<RadioButton>().Where(one => one.Visibility == Visibility.Visible).ToArray() ?? Array.Empty<RadioButton>();

        private protected override void PaperChanged()
        {
            base.PaperChanged();
            Dress();
        }

        private void Dress()
        {
            bool cut = IsCut;
            if (_dressed != cut)
            {
                _dressed = cut;
                this.SetResourceReference(BackgroundProperty, cut ? "TextFieldBrush" : "MenuHoverBrush");
                this.SetResourceReference(BorderBrushProperty, "InputBorderBrush");
                this.SetResourceReference(CornerRadiusProperty, "ControlCornerRadius");
                BorderThickness = new Thickness(cut ? 1 : 0);
                _known.Clear();
            }
            foreach (RadioButton choice in Choices())
            {
                if (_known.Contains(choice)) continue;
                _known.Add(choice);
                choice.SetResourceReference(FrameworkElement.StyleProperty, cut ? "SlideSegment" : "CardSegment");
                choice.Checked -= Moved;
                choice.Checked += Moved;
                choice.Unchecked -= Left;
                choice.Unchecked += Left;
                if (_heard.Add(choice)) choice.IsEnabledChanged += (_, _) => Fade();
            }
            Fade();
        }

        // The one that was just picked, whatever the others say: on Linux the one before it is still on at this moment.
        private void Moved(object sender, RoutedEventArgs e) => Follow(sender as RadioButton);

        private void Left(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, _picked)) Follow(On());
        }

        private RadioButton? On() => Choices().FirstOrDefault(one => one.IsChecked == true);

        private void Follow(RadioButton? now)
        {
            if (ReferenceEquals(now, _picked)) return;
            var before = Span();
            bool slides = _picked is not null && now is not null && IsLoaded && IsCut && _size.Width > 0;
            _picked = now;
            this.BeginAnimation(SlideProperty, null);
            Duration length = Anim.Length(Anim.SwitchMs);
            if (slides && before is { } was && length.TimeSpan > TimeSpan.Zero)
            {
                (_fromStart, _fromEnd) = was;
                SetValue(SlideProperty, 0.0);   // where it is until the motion's first step
                this.BeginAnimation(SlideProperty, new DoubleAnimation(0, 1, length) { EasingFunction = Anim.SlideEase });
            }
            else SetValue(SlideProperty, 1.0);
            Place();
        }

        // ---- where the piece is --------------------------------------------------------------------------------------

        // A choice's two ends as shares of the track. The first one begins and the last one stops at the track's own ends.
        private (double Start, double End)? Of(RadioButton? choice)
        {
            RadioButton[] all = Choices();
            int place = Array.IndexOf(all, choice);
            double wide = all.Sum(one => one.ActualWidth);
            if (choice is null || place < 0 || wide <= 0) return null;
            double before = all.Take(place).Sum(one => one.ActualWidth);
            return (before / wide, (before + choice.ActualWidth) / wide);
        }

        private (double Start, double End)? Span()
        {
            if (Of(_picked) is not { } to) return null;
            double part = GetValue(SlideProperty) is double slid ? slid : 1;
            return part >= 1 ? to : (_fromStart + (to.Start - _fromStart) * part, _fromEnd + (to.End - _fromEnd) * part);
        }

        /// <summary>The track slants at both ends the same way, stays inside its box, and is a little lower on one side.</summary>
        internal override Point[] Corners()
        {
            double w = _size.Width, h = _size.Height, k = Math.Min(1.3, h / 28);
            return new[] { new Point(3 * k, 2 * k), new Point(w, 0), new Point(w - 3 * k, h), new Point(0, h - k) };
        }

        /// <summary>The four corners of the sliding piece: a stretch of the track, as far from its edges all round. Null while nothing is picked.</summary>
        internal Point[]? Piece()
        {
            if (!IsCut || Span() is not { } span || _size.Width <= 0) return null;
            Point[] room = Inside(Corners(), Gap);
            Point On(Point from, Point to, double part) => new(from.X + (to.X - from.X) * part, from.Y + (to.Y - from.Y) * part);
            return new[] { On(room[0], room[1], span.Start), On(room[0], room[1], span.End), On(room[3], room[2], span.End), On(room[3], room[2], span.Start) };
        }

        protected override Size MeasureOverride(Size available)
        {
            Dress();
            return base.MeasureOverride(available);
        }

        protected override Size ArrangeOverride(Size final)
        {
            Size size = base.ArrangeOverride(final);
            _size = size;
            // Whichever choice was picked before the switch was shown.
            _picked = On();
            Cover();
            return size;
        }
        private Size _size;

        private void Place()
        {
            InvalidateVisual();
            Cover();
        }

        // The words in the selection's color show where the piece is, and the others everywhere else.
        private void Cover()
        {
            if (!IsCut) return;
            Point[]? piece = Piece();
            double left = BorderThickness.Left + Padding.Left, top = BorderThickness.Top + Padding.Top;
            foreach (RadioButton choice in Choices())
            {
                var words = choice.Template?.FindName("Words", choice) as UIElement;
                var over = choice.Template?.FindName("Over", choice) as UIElement;
                if (words is not null && over is not null)
                {
                    over.Visibility = piece is null ? Visibility.Collapsed : Visibility.Visible;
                    words.Clip = piece is null ? null : Beside(piece, left, top);
                    over.Clip = piece is null ? null : CutTab.Shape(piece.Select(at => new Point(at.X - left, at.Y - top)).ToArray());
                }
                left += choice.ActualWidth;
            }
        }

        // Everything to the left and to the right of the piece.
        private static Geometry Beside(Point[] piece, double left, double top)
        {
            const double Far = 10000;
            Point A(double x, double y) => new(x - left, y - top);
            var shape = new StreamGeometry();
            using (var pen = shape.Open())
            {
                void Side(Point upper, Point lower, double far)
                {
                    pen.BeginFigure(A(far, -Far), true, true);
                    foreach (Point at in new[] { A(upper.X, -Far), A(upper.X, upper.Y), A(lower.X, lower.Y), A(lower.X, Far), A(far, Far) }) pen.LineTo(at, true, false);
                }
                Side(piece[0], piece[3], -Far);
                Side(piece[1], piece[2], Far);
            }
            shape.Freeze();
            return shape;
        }

        // ---- drawing -------------------------------------------------------------------------------------------------

        protected override void OnRender(DrawingContext dc)
        {
            if (!IsCut || RenderSize.Width <= 0) { base.OnRender(dc); return; }
            base.OnRender(dc);
            if (Piece() is { } piece && TryFindResource("SelectionBg") is Brush fill)
            {
                Geometry shape = CutTab.Shape(piece);
                dc.DrawGeometry(fill, null, shape);
                Grained(dc, shape, fill);
                // The paper's edge at its foot.
                double line = CutTab.Hairline(this);
                if (TryFindResource("CutEdgeBrush") is Brush rim)
                    dc.DrawGeometry(rim, null, CutTab.Shape(new Point(piece[3].X, piece[3].Y - line), new Point(piece[2].X, piece[2].Y - line), piece[2], piece[3]));
            }
        }
    }
}
