#nullable enable
#if !PHONE   // the phones take only the artwork's classes from here (Screens/Kit/AppName.cs)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
#if NET48 || WINDOWS
using System.Windows.Automation.Peers;
#endif
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerFamily.Controls;
#if NET48 || WINDOWS
using PieceBase = System.Windows.FrameworkElement;
#else
using PieceBase = KillerFamily.Compat.DrawnElement;
using System.Windows.Automation.Peers;
#endif
#endif

namespace KillerFamily.Controls
{
    /// <summary>What a part of the artwork is filled with. Paper is the border's fade over the part's own height.</summary>
    internal enum KillerWordmarkInk { Black, Gray, Red, Stroke, Paper, Name }

    /// <summary>A part of the icon, or of the words with the stroke behind them. StartY and EndY are where a Paper part's fade begins and ends.</summary>
    internal sealed class KillerWordmarkPart
    {
        internal KillerWordmarkPart(KillerWordmarkInk ink, bool icon, string path, double startY = 0, double endY = 0) =>
            (Ink, Icon, Path, StartY, EndY) = (ink, icon, path, startY, endY);
        internal KillerWordmarkInk Ink { get; }
        internal bool Icon { get; }
        internal string Path { get; }
        internal double StartY { get; }
        internal double EndY { get; }
    }

    /// <summary>A border and where it lies: the box it fills, and the start and the end of its fade.</summary>
    internal sealed class KillerWordmarkBorder
    {
        internal KillerWordmarkBorder(double x, double y, double width, double height, double startX, double startY, double endX, double endY, string path, byte first = 0xF0, byte last = 0xA0) =>
            (X, Y, Width, Height, StartX, StartY, EndX, EndY, Path, First, Last) = (x, y, width, height, startX, startY, endX, endY, path, first, last);
        internal double X { get; }
        internal double Y { get; }
        internal double Width { get; }
        internal double Height { get; }
        internal double StartX { get; }
        internal double StartY { get; }
        internal double EndX { get; }
        internal double EndY { get; }
        internal string Path { get; }
        /// <summary>The gray the border has at the top, and the one it fades to at the foot.</summary>
        internal byte First { get; }
        internal byte Last { get; }
    }

    /// <summary>An app's icon and name in one piece, as Branding draws it (Resources/WordmarkArt.cs in each app). The unit is a title bar
    /// pixel, and all paths share one set of coordinates. The parts come from back to front.</summary>
    internal sealed class KillerWordmark
    {
        internal KillerWordmark(double baseline, double middle, KillerWordmarkPart[] parts, KillerWordmarkBorder whole, KillerWordmarkBorder icon, KillerWordmarkBorder words, KillerWordmarkPart[]? pale = null) =>
            (Baseline, Middle, Parts, Whole, Icon, Words, Pale) = (baseline, middle, parts, whole, icon, words, pale);
        /// <summary>The words where the theme has the app's name in a light color, in place of the black ones: the name's edge in the stroke's
        /// color, "Killer" and the name. They lie on the stroke in <see cref="Parts"/>. Null when there are none.</summary>
        internal KillerWordmarkPart[]? Pale { get; }
        internal double Baseline { get; }
        internal double Middle { get; }
        internal KillerWordmarkPart[] Parts { get; }
        internal KillerWordmarkBorder Whole { get; }
        internal KillerWordmarkBorder Icon { get; }
        internal KillerWordmarkBorder Words { get; }
    }
}

#if !PHONE
namespace KillerScan.Controls
{
    /// <summary>What an AppMark shows: the icon and the name in one piece, or one of the two.</summary>
    public enum AppMarkPart { Whole, Icon, Words }

    /// <summary>
    /// The app's icon and name in one piece on a shared border, for title bars, captions and the About card. An app gives it the artwork
    /// at startup, beside DialogChrome.IconUri: <c>AppMark.Art = WordmarkArt.Own;</c>
    /// <para>What it contains, such as a file's name, stands 8 after the border with its first text on the line "Killer" stands on.</para>
    /// <para>The stroke has the accent's color (HeadingMarkerBrush), and the name on it is black unless the theme says WordmarkNameBrush. The border is
    /// white in a light theme and silver in a dark one, unless that one says WordmarkPaperBrush. In a window from right to left the piece is on the other side and not
    /// mirrored. A Windows contrast theme has no piece, and neither has an app without artwork. 98SE has it everywhere but in the blue
    /// title bar of a window or a dialog, which is what TitleBarSize.Grow has been called for or what says <see cref="Caption"/>. What they
    /// show instead is a child marked <c>AppMark.Plain="True"</c>, which has the whole place to itself and is hidden while there is a piece.</para>
    /// <para>The mark fills its bar's height and puts the middle of the icon and the stroke on the middle of the bar. A drip and the shadow
    /// reach past it, so nothing around it clips.</para>
    /// </summary>
    public sealed class AppMark : Panel
    {
        // The looks of the piece. Everything that is likely to be tuned is here.
        /// <summary>How far down the border and the icon's white stay even before they fade: to the middle.</summary>
        private const double EvenTo = 0.5;
        private static readonly Color Black = Color.FromRgb(0x08, 0x08, 0x08), Gray = Color.FromRgb(0x30, 0x30, 0x30), Red = Color.FromRgb(0xD7, 0x1C, 0x1C);
        /// <summary>The shadow in black: right, down, how soft as a standard deviation, and how strong on a dark and on a light theme.</summary>
        private const double ShadowX = 0.9, ShadowY = 1.1, ShadowSoft = 1.0, ShadowOnDark = 0.75, ShadowOnLight = 0.42;
        /// <summary>Between the border and the title.</summary>
        private const double Gap = 8;

        /// <summary>The app's own artwork, or null for a name in letters.</summary>
        internal static KillerWordmark? Art { get; set; }

        /// <summary>Another app's artwork for this one mark. Null is the app's own, <see cref="Art"/>.</summary>
        private static readonly DependencyProperty MarkProperty = DependencyProperty.Register("Mark", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));
        internal KillerWordmark? Mark { get => GetValue(MarkProperty) as KillerWordmark ?? Art; set => SetValue(MarkProperty, value); }

        /// <summary>What a screen reader calls this one mark. Null is the app's own name.</summary>
        public string? Called { get; set; }

        public static readonly DependencyProperty ShowsProperty = DependencyProperty.Register(
            nameof(Shows), typeof(AppMarkPart), typeof(AppMark), new PropertyMetadata(AppMarkPart.Whole, Again));
        public AppMarkPart Shows { get => GetValue(ShowsProperty) is AppMarkPart part ? part : AppMarkPart.Whole; set => SetValue(ShowsProperty, value); }

        /// <summary>1 is a title bar's size, where the icon is about 30 high.</summary>
        public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
            nameof(Scale), typeof(double), typeof(AppMark), new PropertyMetadata(1.0, Again));
        public double Scale { get => GetValue(ScaleProperty) is double scale ? scale : 1; set => SetValue(ScaleProperty, value); }

        private static readonly DependencyProperty PaperProperty = DependencyProperty.Register("Paper", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));
        private static readonly DependencyProperty StrokeProperty = DependencyProperty.Register("Stroke", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));
        private static readonly DependencyProperty NameInkProperty = DependencyProperty.Register("NameInk", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));
        private static readonly DependencyProperty WhiteProperty = DependencyProperty.Register("White", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));
        private static readonly DependencyProperty InkProperty = DependencyProperty.Register("Ink", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));

        /// <summary>Marks what stands here while there is no piece.</summary>
        public static readonly DependencyProperty PlainProperty = DependencyProperty.RegisterAttached("Plain", typeof(bool), typeof(AppMark), new PropertyMetadata(false));
        public static bool GetPlain(DependencyObject on) => on.GetValue(PlainProperty) is true;
        public static void SetPlain(DependencyObject on, bool value) => on.SetValue(PlainProperty, value);

        // 98SE: its captions are plain, this one is in a caption, and the stroke's color everywhere else.
        private static readonly DependencyProperty PlainCaptionsProperty = DependencyProperty.Register("PlainCaptions", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));
        private static readonly DependencyProperty InCaptionProperty = DependencyProperty.Register("InCaption", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));
        private static readonly DependencyProperty CaptionLightProperty = DependencyProperty.Register("CaptionLight", typeof(object), typeof(AppMark), new PropertyMetadata(null, Again));

        /// <summary>What a title bar sets in its resources, for the marks and the icons in it.</summary>
        internal const string InCaptionKey = "InCaption";

        /// <summary>It is in a dialog's title bar. A window's says so through TitleBarSize.Grow.</summary>
        public bool Caption { get => Resources[InCaptionKey] is true; set => Resources[InCaptionKey] = value; }

        private readonly Piece _piece;

        public AppMark()
        {
            _piece = new Piece(this);
            Children.Add(_piece);
            this.SetResourceReference(PlainCaptionsProperty, "PlainCaptions");
            this.SetResourceReference(InCaptionProperty, InCaptionKey);
            this.SetResourceReference(CaptionLightProperty, "CaptionLightBrush");
            this.SetResourceReference(PaperProperty, "CutPaper");
            this.SetResourceReference(StrokeProperty, "HeadingMarkerBrush");
            this.SetResourceReference(NameInkProperty, "WordmarkNameBrush");
            this.SetResourceReference(WhiteProperty, "WordmarkPaperBrush");
            this.SetResourceReference(InkProperty, "TextBrush");
        }

        private static void Again(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not AppMark mark || mark._piece is null) return;
            mark.InvalidateMeasure();
            mark._piece.InvalidateVisual();
        }

        /// <summary>Whether the icon and the name are one piece here, which the theme and the app's artwork decide.</summary>
        public bool HasPiece => Mark is not null && (GetValue(PaperProperty) is true || Classic && GetValue(InCaptionProperty) is not true);

        private bool Classic => GetValue(PlainCaptionsProperty) is true;

        /// <summary>The scale at which the icon alone fills a square of this size, with its shadow.</summary>
        internal static double IconScale(double side) => Art is { } art ? side / (Math.Max(art.Icon.Width, art.Icon.Height) + 2 * Reach) : 1;

        private static KillerWordmarkBorder Border(KillerWordmark art, AppMarkPart part) => part switch { AppMarkPart.Icon => art.Icon, AppMarkPart.Words => art.Words, _ => art.Whole };

        // The border's box without what hangs out of it at the foot, so that the middle of the icon and the stroke is the middle of this.
        private Size Body(KillerWordmark art)
        {
            var border = Border(art, Shows);
            return new Size(border.Width * Scale, 2 * (art.Middle - border.Y) * Scale);
        }

        protected override Size MeasureOverride(Size room)
        {
            bool piece = HasPiece;
            _piece.Visibility = piece ? Visibility.Visible : Visibility.Collapsed;
            double wide = 0, high = 0;
            foreach (var child in Own())
            {
                bool plain = GetPlain(child);
                child.Visibility = plain == piece ? Visibility.Collapsed : Visibility.Visible;
                if (piece || !plain) continue;
                child.Measure(room);
                (wide, high) = (Math.Max(wide, child.DesiredSize.Width), Math.Max(high, child.DesiredSize.Height));
            }
            if (!piece || Mark is not { } art) return new Size(wide, high);
            Size body = Body(art);
            _piece.Measure(body);
            (wide, high) = (body.Width, body.Height);
            foreach (var child in Own().Where(c => !GetPlain(c)))
            {
                child.Measure(new Size(Math.Max(0, room.Width - wide - Gap), double.PositiveInfinity));
                if (child.DesiredSize.Width > 0) wide += Gap + child.DesiredSize.Width;
            }
            // Asking for more than there is would have WPF clip everything that hangs out.
            return new Size(Math.Min(wide, room.Width), Math.Min(high, room.Height));
        }

        /// <summary>The room a main window has over the name, and the height it centers the name in where the theme doesn't say (TitleBarSize.cs).</summary>
        internal const double Above = 1, MainBar = 29;

        // In the middle of the bar, and never above it, where the window ends when it fills the screen. A dialog's bar is taller than
        // the part of the main window's bar the name is centered in, so there it goes where the main window has it.
        private double Top(double bar, double body)
        {
            double free = Math.Max(0, bar - body);
            if (!Caption) return free / 2;
            double display = VisualTreeHelper.GetDpi(this).DpiScaleY, main = this.TryFindResource("TitleBarHeight") is double tall ? tall : MainBar;
            return Math.Min(free, Math.Max(1, Math.Round(Above * display)) / display + Math.Max(0, main - body) / 2);
        }

        /// <summary>How far down the piece's letters reach in a dialog's title bar this tall. A drip may hang lower. 0 where there is no piece.</summary>
        internal double LettersEndIn(double bar) => HasPiece && Mark is { } art ? Top(bar, Body(art).Height) + (art.Baseline - Border(art, Shows).Y) * Scale : 0;

        private IEnumerable<FrameworkElement> Own() => Children.OfType<FrameworkElement>().Where(c => !ReferenceEquals(c, _piece));

        protected override Size ArrangeOverride(Size size)
        {
            if (!HasPiece || Mark is not { } art)
            {
                foreach (var child in Own().Where(GetPlain)) child.Arrange(new Rect(0, 0, size.Width, size.Height));
                return size;
            }
            Size body = Body(art);
            double top = Top(size.Height, body.Height);
            _piece.Arrange(new Rect(0, top, body.Width, body.Height));
            double x = body.Width, line = top + (art.Baseline - Border(art, Shows).Y) * Scale;
            foreach (var child in Own().Where(c => !GetPlain(c)))
            {
                x += child.DesiredSize.Width > 0 ? Gap : 0;
                var place = new Rect(x, 0, Math.Max(0, Math.Min(child.DesiredSize.Width, size.Width - x)), child.DesiredSize.Height);
                child.Arrange(place);
                // Its first text is found once it has its place.
                double stands = Title(child) is { } text ? text.TranslatePoint(new Point(0, Foot(text)), child).Y : child.DesiredSize.Height;
                child.Arrange(new Rect(x, line - stands, place.Width, place.Height));   // the window rounds it to its own pixels
                x += place.Width;
            }
            return size;
        }

        private static TextBlock? Title(DependencyObject at)
        {
            if (at is TextBlock { Text.Length: > 0, Visibility: Visibility.Visible } text) return text;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
                if (Title(VisualTreeHelper.GetChild(at, i)) is { } found) return found;
            return null;
        }

#if NET48 || WINDOWS
        private static double Foot(TextBlock text) => text.BaselineOffset;
#else
        private static double Foot(TextBlock text) => text.TextLayout.Baseline;
#endif

#if NET48 || WINDOWS
        protected override AutomationPeer OnCreateAutomationPeer() => new NamePeer(this);
#else
        protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new NamePeer(this);
#endif

        /// <summary>A screen reader reads the piece as the app's name.</summary>
#if NET48 || WINDOWS
        private sealed class NamePeer : FrameworkElementAutomationPeer
        {
            internal NamePeer(AppMark mark) : base(mark) { }
            private bool Speaks => ((AppMark)Owner).HasPiece;
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
            protected override string GetClassNameCore() => nameof(AppMark);
            protected override string GetNameCore() => Speaks ? ((AppMark)Owner).Called ?? KillerScan.Services.AppInfo.DisplayName : "";
            protected override bool IsControlElementCore() => Speaks;
            protected override bool IsContentElementCore() => Speaks;
        }
#else
        private sealed class NamePeer(AppMark mark) : Avalonia.Automation.Peers.ControlAutomationPeer(mark)
        {
            protected override Avalonia.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() => Avalonia.Automation.Peers.AutomationControlType.Text;
            protected override string? GetNameCore() => mark.HasPiece ? mark.Called ?? KillerScan.Services.AppInfo.DisplayName : "";
            protected override bool IsControlElementCore() => mark.HasPiece;
            protected override bool IsContentElementCore() => mark.HasPiece;
        }
#endif

        // ---- the piece ----

        private static readonly Dictionary<string, Geometry> _shapes = new();
        private static readonly Dictionary<(KillerWordmark, AppMarkPart, double), BitmapSource> _shadows = new();

        private static Geometry Shape(string path)
        {
            if (_shapes.TryGetValue(path, out var made)) return made;
            Geometry shape = Geometry.Parse(path);
#if NET48 || WINDOWS
            shape.Freeze();
#endif
            return _shapes[path] = shape;
        }

        /// <summary>Pixels for one unit in the shadow's picture, and how far it reaches past the border. It is soft, so it is never sharper
        /// than that on any screen.</summary>
        private const int Fine = 3, Reach = 4;

        // How wide or high the shadow's picture is for a border of this size, in units.
        private static int Room(double side) => (int)Math.Ceiling(side + 2 * Reach);

        /// <summary>The border's shadow, drawn once for each artwork and strength and then kept.</summary>
        internal static BitmapSource ShadowFor(KillerWordmark art, AppMarkPart part, double strength)
        {
            if (_shadows.TryGetValue((art, part, strength), out var made)) return made;
            var border = Border(art, part);
            int wide = Room(border.Width) * Fine, high = Room(border.Height) * Fine;
            var visual = new DrawingVisual();
            using (var opened = visual.RenderOpen())
            {
                DrawingContext dc = opened;   // an app's own Linux layer can give less than that here
                dc.PushTransform(new MatrixTransform(new Matrix(Fine, 0, 0, Fine, (Reach - border.X) * Fine, (Reach - border.Y) * Fine)));
                dc.DrawGeometry(Brushes.Black, null, Shape(border.Path));
                dc.Pop();
            }
            var drawn = new RenderTargetBitmap(wide, high, 96, 96, PixelFormats.Pbgra32);
            drawn.Render(visual);
            var pixels = new byte[wide * high * 4];
            drawn.CopyPixels(pixels, wide * 4, 0);
            var dark = new double[wide * high];
            for (int i = 0; i < dark.Length; i++) dark[i] = pixels[4 * i + 3];
            dark = Soften(Soften(dark, wide, high, 1), wide, high, wide);
            Array.Clear(pixels, 0, pixels.Length);
            for (int i = 0; i < dark.Length; i++) pixels[4 * i + 3] = (byte)Math.Round(dark[i] * strength);
            var picture = new WriteableBitmap(wide, high, 96, 96, PixelFormats.Pbgra32, null);
            picture.WritePixels(new Int32Rect(0, 0, wide, high), pixels, wide * 4, 0);
#if NET48 || WINDOWS
            picture.Freeze();
#endif
            return _shadows[(art, part, strength)] = picture;
        }

        // One pass of a bell curve, along the rows with a step of 1 and down the columns with a step of one row.
        private static double[] Soften(double[] from, int wide, int high, int step)
        {
            int reach = (int)Math.Ceiling(3 * ShadowSoft * Fine);
            double[] bell = Enumerable.Range(-reach, 2 * reach + 1).Select(i => Math.Exp(-i * i / (2 * ShadowSoft * Fine * ShadowSoft * Fine))).ToArray();
            double all = bell.Sum();
            var to = new double[from.Length];
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                {
                    int at = step == 1 ? x : y, last = step == 1 ? wide : high;
                    double sum = 0;
                    for (int i = Math.Max(-reach, -at); i <= reach && at + i < last; i++) sum += bell[i + reach] * from[y * wide + x + i * step];
                    to[y * wide + x] = sum / all;
                }
            return to;
        }

        private static Brush Fade(double top, double foot, byte first, byte last)
        {
            var fade = new LinearGradientBrush
            {
#if NET48 || WINDOWS
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, top), EndPoint = new Point(0, foot),
#else
                StartPoint = new Avalonia.RelativePoint(0, top, Avalonia.RelativeUnit.Absolute), EndPoint = new Avalonia.RelativePoint(0, foot, Avalonia.RelativeUnit.Absolute),
#endif
            };
            fade.GradientStops.Add(new GradientStop(Color.FromRgb(first, first, first), EvenTo));
            fade.GradientStops.Add(new GradientStop(Color.FromRgb(last, last, last), 1));
            return fade;
        }

        private sealed class Piece : PieceBase
        {
            private readonly AppMark _mark;
            internal Piece(AppMark mark) => _mark = mark;

#if !NET48 && !WINDOWS
            /// <summary>As with a picture, its drawing is never mirrored.</summary>
            protected override bool BypassFlowDirectionPolicies => true;
#endif

            protected override void OnRender(DrawingContext dc)
            {
                if (!_mark.HasPiece || _mark.Mark is not { } art) return;
                var border = Border(art, _mark.Shows);
                double scale = _mark.Scale, back = 1, shift = 0;
#if NET48 || WINDOWS
                // WPF mirrors what an element draws in a window from right to left. This turns it back.
                if (FlowDirection == FlowDirection.RightToLeft) (back, shift) = (-1, RenderSize.Width);
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));   // all of it can be clicked and has the tooltip
#endif
                dc.PushTransform(new MatrixTransform(new Matrix(back * scale, 0, 0, scale, shift - back * border.X * scale, -border.Y * scale)));
                bool light = _mark.GetValue(InkProperty) is SolidColorBrush { Color: var ink } && ink.R + ink.G + ink.B < 384;
                dc.DrawImage(ShadowFor(art, _mark.Shows, light ? ShadowOnLight : ShadowOnDark),
new Rect(border.X - Reach + ShadowX, border.Y - Reach + ShadowY, Room(border.Width), Room(border.Height)));
                // White would glare in a dark theme, so there the border and the icon's own white are silver, or what the theme names
                // (WordmarkPaperBrush). A border with grays of its own keeps them.
                int top = light || _mark.Classic || border.First != 0xF0 ? 0xF0 : _mark.GetValue(WhiteProperty) is SolidColorBrush { Color: var own } ? own.G : 0xC0;
                byte Tone(byte gray) => (byte)(gray * top / 0xF0);
                dc.DrawGeometry(Fade(border.StartY, border.EndY, Tone(border.First), Tone(border.Last)), null, Shape(border.Path));
                var name = _mark.GetValue(NameInkProperty) as SolidColorBrush;
                // The light letters bring only an edge of their own, so the brush stroke behind them is everybody's.
                foreach (var part in name is not null && art.Pale is { } pale ? art.Parts.Where(p => p.Icon || p.Ink != KillerWordmarkInk.Black).Concat(pale) : art.Parts)
                {
                    if (_mark.Shows == AppMarkPart.Icon && !part.Icon || _mark.Shows == AppMarkPart.Words && part.Icon) continue;
                    Brush fill = part.Ink switch
                    {
                        KillerWordmarkInk.Stroke => _mark.GetValue(_mark.Classic ? CaptionLightProperty : StrokeProperty) as Brush ?? Brushes.Transparent,
                        KillerWordmarkInk.Paper => Fade(part.StartY, part.EndY, Tone(0xF0), Tone(0xA0)),
                        KillerWordmarkInk.Gray => new SolidColorBrush(Gray),
                        KillerWordmarkInk.Red => new SolidColorBrush(Red),
                        KillerWordmarkInk.Name when name is not null => name,
                        _ => new SolidColorBrush(Black),
                    };
                    dc.DrawGeometry(fill, null, Shape(part.Path));
                }
                dc.Pop();
            }
        }
    }
}
#endif
