#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using KillerFamily.Accessibility;
#if NET48 || WINDOWS
using BorderBase = System.Windows.Controls.Border;
#else
using BorderBase = KillerFamily.Compat.DrawnBorder;   // Avalonia seals its own Border's drawing
#endif

namespace KillerFamily.Controls
{
    /// <summary>An icon element that knows which of the Killer icons it stands for.</summary>
    internal interface INamedIcon
    {
        string? IconName { get; }
    }

    /// <summary>
    /// One of the Killer icons (KillerIconShapes.cs): a dark shape with a light outline, white in Light and silver in the dark themes.
    /// <para>It goes around what showed the icon until now, and takes Microsoft's code from there:
    /// <code>&lt;kc:CutIcon Size="20"&gt;&lt;a11y:Glyph Text="&amp;#xE713;" FontFamily="Segoe MDL2 Assets" FontSize="14"/&gt;&lt;/kc:CutIcon&gt;</code>
    /// While it draws, what is inside takes no room and isn't seen. In 98SE, and for a code or a name without a drawing, it draws
    /// nothing and is only what is inside, at its own size. In code, <c>new CutIcon("\uE713")</c> makes both.</para>
    /// <para>A code says what Microsoft's picture means. Where an app uses it for something else, <see cref="Icon"/> names the
    /// right one, and 98SE goes on showing the code. On a button or a menu row whose template has a CutIcon,
    /// <see cref="NamedProperty"/> does that.</para>
    /// <para>Check marks, small arrows, the window buttons and the X are marks and not icons, so by code they stay as they are.
    /// <see cref="Arrows"/> takes the chevrons along, for the rail. A name is always drawn.</para>
    /// <para>In a Windows contrast theme it has one color, that of the text. In a control that is off it fades, unless something around
    /// it fades already. It is never mirrored with the page, because only an arrow has a direction and that one has two codes.</para>
    /// </summary>
    public class CutIcon : BorderBase
    {
        /// <summary>The smallest size at which the lines are whole pixels.</summary>
        internal const double Smallest = 20;

        public CutIcon()
        {
            this.SetResourceReference(PaperProperty, "CutPaper");
            this.SetResourceReference(OneColorProperty, "OneColorIcons");
            this.SetResourceReference(ThemeTextProperty, "TextBrush");
            this.IsEnabledChanged += (_, _) => InvalidateVisual();
            Loaded += (_, _) => { if (_drawn.Unit > 0 && !_listens) { _listens = true; LayoutUpdated += OnLayoutUpdated; } OnLayoutUpdated(null, EventArgs.Empty); };
            Unloaded += (_, _) => { _listens = false; LayoutUpdated -= OnLayoutUpdated; };
        }

        /// <param name="code">Microsoft's code, which 98SE shows.</param>
        /// <param name="name">The Killer icon, where the code means something else.</param>
        /// <param name="classicSize">How large 98SE shows the code.</param>
        public CutIcon(string code, string? name = null, double size = Smallest, double classicSize = 16) : this()
        {
            Icon = name;
            Size = size;
            Child = new Glyph { Text = code, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = classicSize,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        // ---- what it shows -------------------------------------------------------------------------------------------

        /// <summary>What holds the code: a string, a text, or an icon element. Unset, it is the text inside.</summary>
        public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
            nameof(Source), typeof(object), typeof(CutIcon), new PropertyMetadata(null, (d, _) => (d as CutIcon)?.SourceChanged()));
        public object? Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

        /// <summary>The icon's own name.</summary>
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
            nameof(Icon), typeof(string), typeof(CutIcon), new PropertyMetadata(null, Again));
        public string? Icon { get => GetValue(IconProperty) as string; set => SetValue(IconProperty, value); }

        /// <summary>How wide and high it is, outline included. Unset, it is the font size around it, and one under 20 keeps the font's
        /// icon: there the lines would fall between the pixels.</summary>
        public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
            nameof(Size), typeof(double), typeof(CutIcon), new PropertyMetadata(double.NaN, Again));
        public double Size { get => GetValue(SizeProperty) is double size ? size : double.NaN; set => SetValue(SizeProperty, value); }

        /// <summary>Takes up its size without an icon too, so the rows of a menu are all as high.</summary>
        public static readonly DependencyProperty KeepsRoomProperty = DependencyProperty.Register(
            nameof(KeepsRoom), typeof(bool), typeof(CutIcon), new PropertyMetadata(false, Again));
        public bool KeepsRoom { get => GetValue(KeepsRoomProperty) is true; set => SetValue(KeepsRoomProperty, value); }

        /// <summary>The chevrons are icons here.</summary>
        public static readonly DependencyProperty ArrowsProperty = DependencyProperty.Register(
            nameof(Arrows), typeof(bool), typeof(CutIcon), new PropertyMetadata(false, Again));
        public bool Arrows { get => GetValue(ArrowsProperty) is true; set => SetValue(ArrowsProperty, value); }

        /// <summary>The shape's color, where that says something: the color that was picked, or a kind of device.</summary>
        public static readonly DependencyProperty BodyProperty = DependencyProperty.Register(
            nameof(Body), typeof(Brush), typeof(CutIcon), new PropertyMetadata(null, (d, _) => (d as CutIcon)?.InvalidateVisual()));
        public Brush? Body { get => GetValue(BodyProperty) as Brush; set => SetValue(BodyProperty, value); }

        // Set on a button, a tile or a menu row, for the CutIcon in its template.
#if NET48 || WINDOWS
        /// <summary>The name of its icon, beside the code in its content.</summary>
        public static readonly DependencyProperty NamedProperty = DependencyProperty.RegisterAttached(
            "Named", typeof(string), typeof(CutIcon), new PropertyMetadata(null));
        /// <summary>Its icon's <see cref="Body"/>.</summary>
        public static readonly DependencyProperty ToneProperty = DependencyProperty.RegisterAttached(
            "Tone", typeof(Brush), typeof(CutIcon), new PropertyMetadata(null));
        /// <summary>Its icon keeps its full strength while the control is locked, as long as it has a tone. For a state that has to be seen just
        /// then, such as the check that is running. A control that fades as a whole still fades with it.</summary>
        public static readonly DependencyProperty ToneStaysProperty = DependencyProperty.RegisterAttached(
            "ToneStays", typeof(bool), typeof(CutIcon), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits, (d, _) => (d as CutIcon)?.InvalidateVisual()));
        /// <summary>Its icon's <see cref="Size"/>.</summary>
        public static readonly DependencyProperty EdgeProperty = DependencyProperty.RegisterAttached(
            "Edge", typeof(double), typeof(CutIcon), new PropertyMetadata(Smallest));
        /// <summary>A chevron is an icon on it, as on the rail.</summary>
        public static readonly DependencyProperty ChevronProperty = DependencyProperty.RegisterAttached(
            "Chevron", typeof(bool), typeof(CutIcon), new PropertyMetadata(false));
#else
        // A style sets them, and there that takes properties that say their type.
        public static readonly Avalonia.AttachedProperty<string?> NamedProperty =
            Avalonia.AvaloniaProperty.RegisterAttached<CutIcon, Avalonia.StyledElement, string?>("Named");
        public static readonly Avalonia.AttachedProperty<Brush?> ToneProperty =
            Avalonia.AvaloniaProperty.RegisterAttached<CutIcon, Avalonia.StyledElement, Brush?>("Tone");
        public static readonly Avalonia.AttachedProperty<bool> ToneStaysProperty =
            Avalonia.AvaloniaProperty.RegisterAttached<CutIcon, Avalonia.StyledElement, bool>("ToneStays", inherits: true);
        static CutIcon() => AffectsRender<CutIcon>(ToneStaysProperty);
        public static readonly Avalonia.AttachedProperty<double> EdgeProperty =
            Avalonia.AvaloniaProperty.RegisterAttached<CutIcon, Avalonia.StyledElement, double>("Edge", Smallest);
        public static readonly Avalonia.AttachedProperty<bool> ChevronProperty =
            Avalonia.AvaloniaProperty.RegisterAttached<CutIcon, Avalonia.StyledElement, bool>("Chevron");
#endif
        public static string? GetNamed(DependencyObject on) => on.GetValue(NamedProperty) as string;
        public static void SetNamed(DependencyObject on, string? value) => on.SetValue(NamedProperty, value);
        public static Brush? GetTone(DependencyObject on) => on.GetValue(ToneProperty) as Brush;
        public static void SetTone(DependencyObject on, Brush? value) => on.SetValue(ToneProperty, value);
        public static bool GetToneStays(DependencyObject on) => on.GetValue(ToneStaysProperty) is true;
        public static void SetToneStays(DependencyObject on, bool value) => on.SetValue(ToneStaysProperty, value);
        public static double GetEdge(DependencyObject on) => on.GetValue(EdgeProperty) is double edge ? edge : Smallest;
        public static void SetEdge(DependencyObject on, double value) => on.SetValue(EdgeProperty, value);
        public static bool GetChevron(DependencyObject on) => on.GetValue(ChevronProperty) is true;
        public static void SetChevron(DependencyObject on, bool value) => on.SetValue(ChevronProperty, value);

        // The theme cuts its pieces from paper, and a contrast theme has icons of one color.
        private static readonly DependencyProperty PaperProperty = DependencyProperty.Register(
            "Paper", typeof(object), typeof(CutIcon), new PropertyMetadata(null, Again));
        private static readonly DependencyProperty OneColorProperty = DependencyProperty.Register(
            "OneColor", typeof(object), typeof(CutIcon), new PropertyMetadata(null, Again));
        // Whether the theme is dark shows in the color of its words.
        private static readonly DependencyProperty ThemeTextProperty = DependencyProperty.Register(
            "ThemeText", typeof(object), typeof(CutIcon), new PropertyMetadata(null, (d, e) => { if (IsLight(e.OldValue) != IsLight(e.NewValue)) (d as CutIcon)?.InvalidateVisual(); }));
        private static bool IsLight(object? words) => words is SolidColorBrush { Color: var ink } && ink.R + ink.G + ink.B < 384;
        // The code and the color of the text inside, or of the icon element it stands for.
        private static readonly DependencyProperty CodeProperty = DependencyProperty.Register(
            "Code", typeof(object), typeof(CutIcon), new PropertyMetadata(null, Again));
        private static readonly DependencyProperty InkProperty = DependencyProperty.Register(
            "Ink", typeof(object), typeof(CutIcon), new PropertyMetadata(null, (d, _) => { if (d is CutIcon icon && icon.OneColor) icon.InvalidateVisual(); }));

        private bool OneColor => GetValue(OneColorProperty) is true;

        private static void Again(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not CutIcon icon) return;
            icon.InvalidateMeasure();
            icon.InvalidateVisual();
        }

        // The code of the text that was there must not outlive it.
        private void SourceChanged() { _words = null; _looked = false; _inked = false; ClearValue(CodeProperty); ClearValue(InkProperty); Again(this, default); }

        /// <summary>The name of the drawing it shows now, or null when what is inside shows.</summary>
        internal string? Drawn
        {
            get
            {
                if (GetValue(PaperProperty) is not true && !OneColor) return null;
                if (!(Edge >= Smallest)) return null;
                // Hidden by the app, which shows something of its own there.
                if (Words() is { Visibility: not Visibility.Visible } && Source is null && Icon is null) return null;
                return Find(Icon ?? (Source as INamedIcon)?.IconName, GetValue(CodeProperty) as string ?? Source as string, Arrows);
            }
        }

        private double Edge => double.IsNaN(Size) ? TextElement.GetFontSize(this) : Size;

        // A text inside, which can lie in a panel. Looked for once, and again when there is another child or source.
        private TextBlock? _words;
        private object? _child;
        private bool _looked;

        private TextBlock? Words()
        {
            if (_words is not null && ReferenceEquals(_child, Child)) return _words;
            _child = Child;
            _words = Source as TextBlock ?? (Source is null or string ? Inside(Child) : null);
            if (_words is null) return null;
            this.SetBinding(CodeProperty, new Binding(nameof(TextBlock.Text)) { Source = _words });
            _inked = false;
            return _words;
        }

        private static TextBlock? Inside(object? child) => child switch
        {
            TextBlock text => text,
            Panel panel => panel.Children.OfType<UIElement>().Select(Inside).FirstOrDefault(text => text is not null),
            _ => null,
        };

        // ---- its place -----------------------------------------------------------------------------------------------

        protected override Size MeasureOverride(Size constraint)
        {
            Words();
            _looked = true;
            bool drawn = Drawn is not null;
            Hide(drawn);
            if (drawn)
            {
                if (OneColor) InkNow();   // here, because Avalonia allows no new binding while it draws
                // What isn't seen isn't laid out either, which takes longer than the icon.
                // Nor does it ask for more than there is: in a button of a fixed height it lies over the padding.
                return new Size(Math.Min(Edge, constraint.Width), Math.Min(Edge, constraint.Height));
            }
            Size inside = base.MeasureOverride(constraint);
            return KeepsRoom && (OneColor || GetValue(PaperProperty) is true) ? new Size(Math.Max(inside.Width, Edge), Math.Max(inside.Height, Edge)) : inside;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (!_hides) return base.ArrangeOverride(finalSize);
#if NET48 || WINDOWS
            // WPF clips a child only while it arranges it. One that was on the screen, as in 98SE, would stay there.
            if (_wasSeen) Child?.Arrange(new Rect(finalSize));
            _wasSeen = false;
#endif
            return finalSize;
        }

#if NET48 || WINDOWS
        protected override Geometry? GetLayoutClip(Size layoutSlotSize) => _hides ? null : base.GetLayoutClip(layoutSlotSize);
#endif

        private bool _hides;
#if NET48 || WINDOWS
        private bool _wasSeen;
#endif

        // By its clip and not by its visibility, which belongs to whoever put it there.
        private void Hide(bool hide)
        {
            if (hide == _hides || Child is not UIElement child) return;
            _hides = hide;
#if NET48 || WINDOWS
            _wasSeen = hide && child.RenderSize != default;
#endif
            if (hide) child.Clip = Nothing; else child.ClearValue(UIElement.ClipProperty);
        }

        private static readonly Geometry Nothing = NewNothing();
        private static Geometry NewNothing() { var none = new RectangleGeometry(new Rect(-2, -2, 0, 0)); none.Freeze(); return none; }

        // ---- the drawing ---------------------------------------------------------------------------------------------

#if NET48 || WINDOWS
        private bool IsOff => !IsEnabled;
#else
        private bool IsOff => !IsEffectivelyEnabled;
#endif

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            // Avalonia draws a control that isn't shown too, without measuring it, and allows no new binding while it draws.
            if (!_looked || !ReferenceEquals(_child, Child) || OneColor && !_inked) return;
            if (Drawn is not { } name) return;
            _drawn = At();
            if (!_listens) { _listens = true; LayoutUpdated += OnLayoutUpdated; }
            // A whole number of pixels wide, and every straight edge in it is on one (KillerIconFit.cs).
            double unit = _drawn.Unit, edge = Math.Max(1, Math.Round(Edge * unit)) / unit;
            double left = (RenderSize.Width - edge) / 2, top = (RenderSize.Height - edge) / 2;
#if NET48 || WINDOWS
            // Its corner stands on a whole pixel wherever it comes to lie, and so does all that is a whole number of pixels from there.
            dc.PushGuidelineSet(new GuidelineSet(new[] { left }, new[] { top }));
#else
            // Avalonia has no guidelines.
            left = (Math.Round(_drawn.X + left * unit) - _drawn.X) / unit;
            top = (Math.Round(_drawn.Y + top * unit) - _drawn.Y) / unit;
#endif
            bool fades = !OneColor && IsOff && !(Body is not null && GetToneStays(this)) && !FadedAlready();
            if (fades) Fade(TryFindResource("OffOpacity") is double off && off < 1 ? off : 0.4);
            // An app can hold a glyph back, such as the sign for sync that is turned off.
            double held = Words()?.Opacity ?? 1;
            if (held < 1) Fade(held);
            void Fade(double share)
            {
#if NET48 || WINDOWS
                dc.PushOpacity(share);
#else
                dc.PushOpacity(share, new Rect(left - 2, top - 2, edge + 4, edge + 4));   // a stroke can go a little past the icon
#endif
            }
            // The page can be mirrored, and the picture isn't. What an app turned around in code stays turned.
            bool page = FlowDirection == FlowDirection.RightToLeft, mirrored = Words()?.RenderTransform is ScaleTransform { ScaleX: < 0 };
            if (page) dc.PushTransform(new MatrixTransform(new Matrix(-1, 0, 0, 1, RenderSize.Width, 0)));
            Draw(dc, name, new Rect(left, top, edge, edge), Body, OneColor ? InkNow() : null, mirrored, unit, !IsLight(GetValue(ThemeTextProperty)));
            if (page) dc.Pop();
            if (held < 1) dc.Pop();
            if (fades) dc.Pop();
#if NET48 || WINDOWS
            dc.Pop();
#endif
        }

        // Where it was drawn last, and whether it looks out for another place. Nothing tells an icon that the app around it got
        // another size, or that it stands between two pixels now.
        private (double X, double Y, double Unit) _drawn;
        private bool _listens;

        private void OnLayoutUpdated(object? sender, EventArgs e)
        {
            if (!(_drawn.Unit > 0) || !(RenderSize.Width > 0) || At() is var now && now.Equals(_drawn)) return;
            // Asked for once for each place. In 98SE it draws nothing, and asking until it was drawn would never end.
            _drawn = now;
            InvalidateVisual();
        }

        /// <summary>How many of the screen's pixels one of its units is, with the screen's scaling and the app's own size. On Linux also
        /// how far past a whole pixel it stands.</summary>
        private (double X, double Y, double Unit) At()
        {
            Visual root = this;
            double slidX = 0, slidY = 0;
            while (true)
            {
#if !(NET48 || WINDOWS)
                // One that slides to its place is drawn for where it comes to rest.
                if (root is FrameworkElement { RenderTransform: TranslateTransform slide }) { slidX += slide.X; slidY += slide.Y; }
#endif
                if (VisualTreeHelper.GetParent(root) is not Visual up) break;
                root = up;
            }
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            GeneralTransform toRoot = TransformToVisual(root);
            Point corner = toRoot.Transform(new Point(0, 0)), across = toRoot.Transform(new Point(1, 0));
            double wide = across.X - corner.X, high = across.Y - corner.Y;
            double unit = Math.Round(Math.Sqrt(wide * wide + high * high) * dpi, 4);
            if (!(unit > 0)) unit = dpi;
#if NET48 || WINDOWS
            return (slidX, slidY, unit);
#else
            // A mirrored page counts from its right side.
            double x = (wide < 0 ? corner.X * dpi - RenderSize.Width * unit : corner.X * dpi) - slidX * unit, y = corner.Y * dpi - slidY * unit;
            return (Math.Round(x - Math.Floor(x), 2), Math.Round(y - Math.Floor(y), 2), unit);
#endif
        }

        private bool _inked;

        // Only a contrast theme asks, so only there it follows the color of what it stands for.
        private Brush InkNow()
        {
            if (!_inked)
            {
                _inked = true;
#if NET48 || WINDOWS
                if (Words() is { } words) this.SetBinding(InkProperty, new Binding(nameof(TextBlock.Foreground)) { Source = words });
                else this.SetBinding(InkProperty, new Binding { Path = new PropertyPath(TextElement.ForegroundProperty), RelativeSource = RelativeSource.Self });
#else
                if (Words() is { } words) this[!InkProperty] = words[!TextBlock.ForegroundProperty];
                else this[!InkProperty] = this[!TextElement.ForegroundProperty];
#endif
            }
            return GetValue(InkProperty) as Brush ?? TextElement.GetForeground(this) ?? Brushes.Black;
        }

        // A button that is off mostly fades as a whole.
        private bool FadedAlready()
        {
            for (DependencyObject? at = this; at is UIElement element; at = VisualTreeHelper.GetParent(at))
            {
                if (element.Opacity < 1) return true;
                if (element.IsEnabled && !ReferenceEquals(element, this)) return false;
            }
            return false;
        }

        /// <summary>Draws an icon into any drawing, such as a picture an app paints itself. False when there is none of that name.</summary>
        /// <param name="name">The icon's name, or Microsoft's code.</param>
        /// <param name="body">The shape's color, or null for the usual one.</param>
        /// <param name="one">In a contrast theme the one color it has.</param>
        /// <param name="unit">How many pixels one unit of the drawing is. It is sharp when its place begins on a whole pixel.</param>
        /// <param name="silver">The outline of the dark themes. Unset, it goes by the theme.</param>
        internal static bool Draw(DrawingContext dc, string name, Rect at, Brush? body = null, Brush? one = null, bool mirrored = false, double unit = 1, bool? silver = null)
        {
            bool dark = silver ?? !IsLight(Application.Current?.TryFindResource("TextBrush"));
            int pixels = Math.Max(1, (int)Math.Round(at.Width * unit));
            if (Look(Find(name, name, arrows: true), mirrored, pixels) is not { } look) return false;
            double pixel = at.Width / pixels;
            dc.PushTransform(new MatrixTransform(new Matrix(pixel, 0, 0, pixel, at.X, at.Y)));
            if (one is not null) dc.DrawGeometry(one, null, look.Flat);
            else
            {
                Pen Edges = dark ? look.Silver : look.Edges;
                Brush Pale = dark ? Silver : White;
                dc.DrawGeometry(null, Edges, look.Body);
                dc.DrawGeometry(body ?? Dark, null, look.Body);
                if (look.Light is not null) dc.DrawGeometry(Pale, null, look.Light);
                if (look.Over is not null)
                {
                    dc.DrawGeometry(null, Edges, look.Over);
                    dc.DrawGeometry(body ?? Dark, null, look.Over);
                }
                if (look.OverLight is not null) dc.DrawGeometry(Pale, null, look.OverLight);
                if (look.Mark is not null) dc.DrawGeometry(look.MarkColor, null, look.Mark);
            }
            dc.Pop();
            return true;
        }

        // ---- the set -------------------------------------------------------------------------------------------------

        // Marks and not icons, by code: the check marks, the X, the window's buttons.
        private static readonly HashSet<string> Marks = new() { "\uE73E", "\uE711", "\uE8BB", "\uE894", "\uE921", "\uE922", "\uE923", "\uEDDB" };
        private static readonly HashSet<string> Chevrons = new() { "\uE70D", "\uE70E", "\uE76B", "\uE76C" };

        /// <summary>The icon of that name, or else the one the code stands for. A name can also be the kit's own (IconDrawing).</summary>
        internal static string? Find(string? name, string? code, bool arrows = false)
        {
            if (!string.IsNullOrEmpty(name))
            {
                if (KillerIconShapes.ByName.ContainsKey(name!)) return name;
                if (name!.Length > 1 && KillerIconShapes.Names.TryGetValue(name, out string? own)) return own;
            }
            // A button's words can be the name of a drawing. A code is one character.
            if (code is not { Length: 1 } || Marks.Contains(code!) || !arrows && Chevrons.Contains(code!)) return null;
            return KillerIconShapes.Names.TryGetValue(code!, out string? known) ? known : null;
        }

        private sealed class Shapes
        {
            internal Geometry Body = null!, Flat = null!;
            internal Geometry? Light, Over, OverLight, Mark;
            internal Brush? MarkColor;
            internal Pen Edges = null!, Silver = null!;
        }

        // Each icon is fitted and read once for each size in pixels, and then the same for every place that shows it.
        private static readonly Dictionary<(string, bool, int), Shapes> Ready = new();
        private static readonly Dictionary<int, (Pen White, Pen Silver)> Pens = new();
        private static readonly Brush Dark = Solid(KillerIconShapes.BodyColor), White = Solid(KillerIconShapes.LightColor), Silver = Solid(KillerIconFit.SilverColor);

        private static Shapes? Look(string? name, bool mirrored, int pixels)
        {
            if (name is null) return null;
            if (Ready.TryGetValue((name, mirrored, pixels), out var ready)) return ready;
            var fitted = KillerIconFit.For(name, pixels);
            var shape = fitted.Shape;
            Geometry? Read(string path)
            {
                if (path.Length == 0) return null;
                Geometry read = Geometry.Parse("F1 " + path);
                if (mirrored)
                {
#if NET48 || WINDOWS
                    if (read.IsFrozen) read = read.Clone();
#endif
                    read.Transform = new MatrixTransform(new Matrix(-1, 0, 0, 1, pixels, 0));
                }
                read.Freeze();
                return read;
            }
            var look = new Shapes { Body = Read(shape.Body)!, Light = Read(shape.Light), Over = Read(shape.Over), OverLight = Read(shape.OverLight), Mark = Read(shape.Mark) };
            if (look.Mark is not null) look.MarkColor = Solid(shape.MarkColor);
            if (!Pens.TryGetValue(pixels, out var pens)) Pens[pixels] = pens = (Outline(fitted, KillerIconShapes.OutlineFrom, KillerIconShapes.OutlineTo), Outline(fitted, KillerIconFit.SilverFrom, KillerIconFit.SilverTo));
            (look.Edges, look.Silver) = pens;
            look.Flat = Flat(look, name, Math.Max(1, Math.Round(pixels / KillerIconShapes.Box)));
            return Ready[(name, mirrored, pixels)] = look;
        }

        // One color: the light parts are holes, and a gap of one unit is around a shape that lies over another.
        // So is a sign's mark. The dot of a recording keeps its ring, and a dot that is all there is stays whole.
        private static Geometry Flat(Shapes look, string name, double gap)
        {
            Geometry Widened(Geometry shape) => CutIcon.Widened(shape, gap);
            Geometry flat = look.Body;
            if (look.Light is not null) flat = Combined(GeometryCombineMode.Exclude, flat, look.Light);
            if (look.Over is not null)
            {
                flat = Combined(GeometryCombineMode.Exclude, flat, Combined(GeometryCombineMode.Union, look.Over, Widened(look.Over)));
                flat = Combined(GeometryCombineMode.Union, flat, look.OverLight is null ? look.Over : Combined(GeometryCombineMode.Exclude, look.Over, look.OverLight));
            }
            if (look.Mark is not null && !name.StartsWith("dot-", StringComparison.Ordinal))
            {
                bool ring = name == "record";
                flat = Combined(GeometryCombineMode.Exclude, flat, ring ? Combined(GeometryCombineMode.Union, look.Mark, Widened(look.Mark)) : look.Mark);
                if (ring) flat = Combined(GeometryCombineMode.Union, flat, look.Mark);
            }
            flat.Freeze();
            return flat;
        }

#if NET48 || WINDOWS
        private static Geometry Combined(GeometryCombineMode mode, Geometry a, Geometry b) => Geometry.Combine(a, b, mode, null, 0.01, ToleranceType.Absolute);
        private static Geometry Widened(Geometry shape, double by) => shape.GetWidenedPathGeometry(new Pen(Brushes.Black, 2 * by) { LineJoin = PenLineJoin.Round }, 0.01, ToleranceType.Absolute);
#else
        private static Geometry Combined(GeometryCombineMode mode, Geometry a, Geometry b) => new Avalonia.Media.CombinedGeometry(mode, a, b);
        private static Geometry Widened(Geometry shape, double by) => shape.GetWidenedGeometry(new Avalonia.Media.Pen(Avalonia.Media.Brushes.Black, 2 * by) { LineJoin = PenLineJoin.Round });
#endif

        private static Brush Solid(string color)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            return brush;
        }

        private static Pen Outline(KillerIconFit.Fitted icon, string top, string foot)
        {
            Color from = (Color)ColorConverter.ConvertFromString(top), to = (Color)ColorConverter.ConvertFromString(foot);
#if NET48 || WINDOWS
            var brush = new LinearGradientBrush(from, to, new Point(0, icon.GradientFrom), new Point(0, icon.GradientTo)) { MappingMode = BrushMappingMode.Absolute };   // straight down
#else
            Avalonia.RelativePoint At(double down) => new(0, down, Avalonia.RelativeUnit.Absolute);
            var brush = new Avalonia.Media.LinearGradientBrush { StartPoint = At(icon.GradientFrom), EndPoint = At(icon.GradientTo),
                GradientStops = { new Avalonia.Media.GradientStop(from, 0), new Avalonia.Media.GradientStop(to, 1) } };
#endif
            brush.Freeze();
            var pen = new Pen(brush, 2 * icon.Outline) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            return pen;
        }
    }
}
