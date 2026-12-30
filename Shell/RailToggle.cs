#nullable enable
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace KillerScan.Shell
{
    /// <summary>
    /// The icon rail as one large button for the sidebar. The chevron stays the only button, for the keyboard and for a
    /// screen reader. The free part of the rail around it takes a click for it, up to 10 px before the first icon: in the
    /// gaps between the icons and beyond them a click does nothing, so nobody opens the sidebar by missing an icon. The
    /// face lights the whole rail, icons included, while the pointer is where a click counts.
    ///
    /// WIRING, once, after InitializeComponent. rail is the panel that holds the chevron and the icons, with a
    /// Transparent background, or the free part hears nothing:
    ///     _railToggle = new RailToggle(RailHost, SidebarToggleBtn, () => RailStack) { JustOut = () => Autohide.JustOut };
    /// icons is whatever comes next to the chevron: the icon stack, or on a strip the panel header beside it.
    /// Where the rail does another job, as in a compact window that is moved by it, Off says so. Only the chevron takes
    /// a click then, and nothing lights up but the chevron.
    /// </summary>
    internal sealed class RailToggle
    {
        internal enum Look { Rest, Hovered, Pressed }

        /// <summary>The space between two icons, which the first one has above it too.</summary>
        private const double Gap = 10;
        /// <summary>The face is as wide as a rail button (Shell/RailSizes.cs) and stops short of the rail's ends.</summary>
        private double Across => _rail.TryFindResource("RailButtonSize") is double size ? size : 28;
        private const double Inset = 4;

        private readonly Panel _rail;
        private readonly Button _chevron;
        private readonly Func<FrameworkElement?> _icons;
        private readonly KillerScan.Controls.CutFace _fill = new() { Name = "RailFace" };
        private readonly Border _light = new(), _dark = new();
        private readonly object _lit = new string("on".ToCharArray());   // an "on" of its own, to know it from the app's
        private object? _tag;
        private bool _down, _byChevron;

        internal RailToggle(Panel rail, Button chevron, Func<FrameworkElement?> icons)
        {
            _rail = rail;
            _chevron = chevron;
            _icons = icons;
            _fill.SetResourceReference(Border.CornerRadiusProperty, "ControlCornerRadius");
            // 98SE's raised edge, 0 in every other theme.
            _light.SetResourceReference(Border.BorderThicknessProperty, "ToolHoverBevelLightThickness");
            _dark.SetResourceReference(Border.BorderThicknessProperty, "ToolHoverBevelDarkThickness");
            foreach (FrameworkElement layer in new FrameworkElement[] { _fill, _light, _dark })
            {
                layer.IsHitTestVisible = false;   // Trash Polka on Linux inks plain surfaces that can be clicked
                Face.Children.Add(layer);
            }
            Show();
            rail.MouseMove += (_, e) => Move(e.GetPosition(_rail));
            rail.MouseLeave += (_, _) => { if (!_down) Move(null); };
            rail.PreviewMouseLeftButtonDown += (_, e) => { if (Swallows(e.GetPosition(_rail))) e.Handled = true; };
            rail.AddHandler(UIElement.MouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
            {
                var at = e.GetPosition(_rail);
                if (e.Handled) { if (OnChevron(at)) Down(at, byChevron: true); return; }
                if (!Down(at)) return;
                e.Handled = true;
                _rail.CaptureMouse();
            }), true);
            rail.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler((_, e) =>
            {
                if (!_down) return;
                bool mine = !_byChevron;
                var at = e.GetPosition(_rail);
                if (mine)
                {
                    e.Handled = true;
                    _releasing = true;
                    _rail.ReleaseMouseCapture();
                    _releasing = false;
                }
                Up(at);
            }), true);
            rail.LostMouseCapture += (_, _) => { if (!_releasing && !_byChevron) Lost(); };
        }
        private bool _releasing;

        /// <summary>The rail does another job for now, and only the chevron is a button.</summary>
        internal Func<bool>? Off { get; set; }

        /// <summary>An autohide rail slid out under a resting pointer a moment ago: RailAutohide.JustOut.</summary>
        internal Func<bool>? JustOut { get; set; }

        internal Look State { get; private set; }

        internal Grid Face { get; } = new() { IsHitTestVisible = false };

        private bool Works => _chevron.IsEnabled && _chevron.Visibility == Visibility.Visible && Off?.Invoke() != true;

        /// <summary>The part of the rail that takes a click for the chevron, in the rail's own frame.</summary>
        internal Rect Area
        {
            get
            {
                double width = _rail.ActualWidth, height = _rail.ActualHeight;
                if (_icons() is not { Visibility: Visibility.Visible } icons || !icons.IsDescendantOf(_rail)) return new Rect(0, 0, width, height);
                var from = icons.TranslatePoint(new Point(), _rail);
                var to = icons.TranslatePoint(new Point(icons.ActualWidth, icons.ActualHeight), _rail);
                var chevron = _chevron.TranslatePoint(new Point(), _rail);
                if (Lying)
                    return chevron.X < from.X ? new Rect(0, 0, Math.Max(0, from.X - Gap), height) : new Rect(Math.Min(width, to.X + Gap), 0, Math.Max(0, width - to.X - Gap), height);
                return chevron.Y < from.Y ? new Rect(0, 0, width, Math.Max(0, from.Y - Gap)) : new Rect(0, Math.Min(height, to.Y + Gap), width, Math.Max(0, height - to.Y - Gap));
            }
        }

        private bool Lying => _rail.ActualWidth > _rail.ActualHeight;

        private bool OnChevron(Point at)
            => new Rect(_chevron.TranslatePoint(new Point(), _rail), new Size(_chevron.ActualWidth, _chevron.ActualHeight)).Contains(at);

        private bool Counts(Point? at) => at is { } p && Works && (Area.Contains(p) || OnChevron(p));

        /// <summary>A click here was meant for the content the rail has just covered.</summary>
        internal bool Swallows(Point at) => JustOut?.Invoke() == true && Counts(at);

        internal void Move(Point? at)
        {
            bool here = Counts(at);
            Set(!here ? Look.Rest : _down ? Look.Pressed : Look.Hovered);
        }

        /// <summary>True when the rail takes this press. The chevron takes its own.</summary>
        internal bool Down(Point at, bool byChevron = false)
        {
            if (!Counts(at)) return false;
            (_down, _byChevron) = (true, byChevron);
            Set(Look.Pressed);
            return !byChevron;
        }

        internal void Up(Point at)
        {
            if (!_down) return;
            bool click = !_byChevron && Counts(at);
            _down = _byChevron = false;
            Move(at);
            if (click) _chevron.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, _chevron));
        }

        /// <summary>Something else took the mouse: the press doesn't count.</summary>
        internal void Lost()
        {
            _down = _byChevron = false;
            Set(Look.Rest);
        }

        private void Set(Look look)
        {
            if (look == State) return;
            bool was = State != Look.Rest, now = look != Look.Rest;
            State = look;
            Show();
            if (was == now) return;
            if (now)
            {
                _tag = _chevron.Tag;
                // The accent color its own hover has. A cut button shows that it is on with a face, so the strip is enough there.
                if (_rail.TryFindResource("CutPaper") is not true) _chevron.Tag = _lit;
                _rail.ToolTip = _chevron.ToolTip;
                _rail.Cursor = Cursors.Hand;
                return;
            }
            if (ReferenceEquals(_chevron.Tag, _lit)) _chevron.Tag = _tag;
            _tag = null;
            _rail.ClearValue(FrameworkElement.ToolTipProperty);
            _rail.ClearValue(FrameworkElement.CursorProperty);
        }

        private void Show()
        {
            Face.Visibility = State == Look.Rest ? Visibility.Collapsed : Visibility.Visible;
            bool classic = _rail.TryFindResource("ToolHoverBevelLightThickness") is Thickness { Top: > 0 }, pressed = State == Look.Pressed;
            _chevron.RenderTransform = classic && pressed ? new TranslateTransform(1, 1) : null;
            if (State == Look.Rest) return;
            if (Face.Parent == null) _rail.Children.Insert(0, Face);
            Grid.SetColumnSpan(Face, 99); Grid.SetRowSpan(Face, 99);
            (Face.Width, Face.Height) = Lying ? (double.NaN, Across) : (Across, double.NaN);
            Face.Margin = Lying ? new Thickness(Inset, 0, Inset, 0) : new Thickness(0, Inset, 0, Inset);
            _light.SetResourceReference(Border.BorderBrushProperty, pressed ? "BevelDarkBrush" : "BevelLightBrush");
            _dark.SetResourceReference(Border.BorderBrushProperty, pressed ? "BevelLightBrush" : "BevelDarkBrush");
            // The face of a small icon button is too much on a strip this long, so it is toned down. A pressed one is darker
            // than one under the pointer in every theme: less of the face where that is lighter than the rail, and black
            // where it is darker, as in Light.
            var face = _rail.TryFindResource("ToolHoverFaceBrush") as Brush;
            var under = _rail.TryFindResource("BackgroundBrush") as Brush;
            bool lighter = Lightness(ColorOf(face)) >= Lightness(ColorOf(under));
            if (classic) { _fill.Background = face; return; }
            // Mixed with the rail's color instead of see-through: it can be clicked, so the rail's film grain doesn't show in it.
            Color over = !lighter && pressed ? Colors.Black : ColorOf(face), on = ColorOf(under);
            double part = pressed ? 0.2 : lighter ? 0.45 : 0.55;
            byte Mix(byte a, byte b) => (byte)Math.Round(b + (a - b) * part);
            _fill.Background = new SolidColorBrush(Color.FromRgb(Mix(over.R, on.R), Mix(over.G, on.G), Mix(over.B, on.B)));
        }

        // A gradient counts as the color in its middle.
        private static Color ColorOf(Brush? brush) => brush switch
        {
            SolidColorBrush solid => solid.Color,
            GradientBrush { GradientStops.Count: > 0 } gradient => Color.FromRgb((byte)gradient.GradientStops.Average(stop => stop.Color.R),
                (byte)gradient.GradientStops.Average(stop => stop.Color.G), (byte)gradient.GradientStops.Average(stop => stop.Color.B)),
            _ => Colors.Black,
        };

        private static double Lightness(Color color) => 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
    }
}
