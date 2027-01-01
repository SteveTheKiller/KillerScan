using Avalonia.Controls.Documents;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace KillerFamily.Theming;

/// <summary>
/// The Linux half of Marker: a heading on a highlighter stroke, with the outlines MarkerStroke works out for every
/// platform. The stroke is the text's own background: the open tab's (TabMarkerBrush, TabMarkerTextBrush) behind a heading,
/// and behind an app's name one of its own (HeadingMarkerBrush, HeadingMarkerTextBrush), in every theme but 98SE.
/// </summary>
public sealed class Marker : Avalonia.AvaloniaObject
{
    public static readonly Avalonia.AttachedProperty<bool> EnabledProperty = Avalonia.AvaloniaProperty.RegisterAttached<Marker, Avalonia.Controls.TextBlock, bool>("Enabled");
    public static bool GetEnabled(Avalonia.AvaloniaObject element) => element.GetValue(EnabledProperty);
    public static void SetEnabled(Avalonia.AvaloniaObject element, bool value) => element.SetValue(EnabledProperty, value);

    public static readonly Avalonia.AttachedProperty<bool> WordProperty = Avalonia.AvaloniaProperty.RegisterAttached<Marker, Avalonia.AvaloniaObject, bool>("Word");
    public static bool GetWord(Avalonia.AvaloniaObject element) => element.GetValue(WordProperty);
    public static void SetWord(Avalonia.AvaloniaObject element, bool value) => element.SetValue(WordProperty, value);

    public static readonly Avalonia.AttachedProperty<string?> KeyProperty = Avalonia.AvaloniaProperty.RegisterAttached<Marker, Avalonia.AvaloniaObject, string?>("Key");
    public static string? GetKey(Avalonia.AvaloniaObject element) => element.GetValue(KeyProperty);
    public static void SetKey(Avalonia.AvaloniaObject element, string? value) => element.SetValue(KeyProperty, value);

    private static readonly Avalonia.AttachedProperty<object?> InkProperty = Avalonia.AvaloniaProperty.RegisterAttached<Marker, Avalonia.Controls.TextBlock, object?>("Ink");

    private sealed class Stroke
    {
        internal Avalonia.Thickness Margin, Padding, OwnMargin, OwnPadding;
        internal bool Room, Queued;
        internal string Drawn = "";
        internal double[]? Look;
        internal IDisposable? Ink;
        internal string From = "";
        // What has the theme's color for letters on a stroke now, that color, and what takes it off again.
        internal Avalonia.AvaloniaObject? On;
        internal Avalonia.Media.IBrush? Letters;
        internal IDisposable? Lettered;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Avalonia.Controls.TextBlock, Stroke> Strokes = [];

    static Marker()
    {
        EnabledProperty.Changed.AddClassHandler<Avalonia.Controls.TextBlock>((text, args) => Switch(text, args.NewValue is true));
        InkProperty.Changed.AddClassHandler<Avalonia.Controls.TextBlock>((text, _) => Queue(text));
        Avalonia.Controls.TextBlock.TextProperty.Changed.AddClassHandler<Avalonia.Controls.TextBlock>((text, _) => Queue(text));
        Avalonia.Visual.BoundsProperty.Changed.AddClassHandler<Avalonia.Controls.TextBlock>((text, _) => Queue(text));
        // Another reading direction puts the room for the stroke on the other side, and the text's own box says nothing of it.
        Avalonia.Visual.FlowDirectionProperty.Changed.AddClassHandler<Avalonia.Controls.TextBlock>((text, _) => Queue(text));
        Avalonia.Controls.Control.LoadedEvent.AddClassHandler<Avalonia.Controls.TextBlock>((text, _) => Queue(text));
        System.Windows.SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(System.Windows.SystemParameters.HighContrast)) return;
            foreach (var (text, _) in Strokes) Queue(text);
            ContrastChanged?.Invoke();
        };
    }

    /// <summary>The desktop's contrast setting came or went. It has no strokes.</summary>
    internal static event Action? ContrastChanged;

    /// <summary>True while the theme writes its accents in ink.</summary>
    internal static bool ThemeHasInk() =>
        !System.Windows.SystemParameters.HighContrast && Application.Current?.TryFindResource("MarkerBrush") is Avalonia.Media.ISolidColorBrush;

    /// <summary>True for text whose letters stay flat: all of it on an ink theme, and a heading that has a stroke.</summary>
    internal static bool Flat(Avalonia.AvaloniaObject element) => ThemeHasInk()
        || GetEnabled(element) && !System.Windows.SystemParameters.HighContrast && Application.Current?.TryFindResource(Ink(element as Avalonia.Controls.TextBlock)) is Avalonia.Media.ISolidColorBrush;

    /// <summary>A name, with a stroke of its own.</summary>
    private static bool Named(Avalonia.Controls.TextBlock? text) => text != null && (GetKey(text) != null || Runs(text.Inlines).Any(GetWord));

    /// <summary>True while the theme rings its headings with a grease pencil instead of a stroke behind them (Exposure).</summary>
    internal static bool ThemeHasPencil(Avalonia.Controls.Control at) => at.TryFindResource("PencilBrush", out object? pencil) && pencil is Avalonia.Media.ISolidColorBrush;

    private static string Ink(Avalonia.Controls.TextBlock? text) => Named(text) ? "HeadingMarkerBrush" : "TabMarkerBrush";

    /// <summary>Puts an app's name on its stroke: "Killer" or "The", then the word in the accent.</summary>
    internal static void FindWordmark(Avalonia.Controls.TextBlock text)
    {
        if (GetEnabled(text)) return;
        var runs = Runs(text.Inlines).Take(2).ToList();
        if (runs.Count < 2 || runs[0].Text?.Trim() is not ("Killer" or "The") || string.IsNullOrWhiteSpace(runs[1].Text)) return;
        SetWord(runs[1], true);
        SetEnabled(text, true);
    }

    /// <summary>The thick line of ink under a link.</summary>
    internal static Avalonia.Media.TextDecorationCollection Line(Avalonia.Media.IBrush ink) =>
    [
        new Avalonia.Media.TextDecoration
        {
            Location = Avalonia.Media.TextDecorationLocation.Underline, Stroke = ink,
            StrokeThickness = 2, StrokeThicknessUnit = Avalonia.Media.TextDecorationUnit.Pixel,
            StrokeOffset = 1, StrokeOffsetUnit = Avalonia.Media.TextDecorationUnit.Pixel,
        },
    ];

    private static void Switch(Avalonia.Controls.TextBlock text, bool on)
    {
        if (Strokes.TryGetValue(text, out var old))
        {
            Clear(text, old);
            old.Ink?.Dispose();
            Strokes.Remove(text);
        }
        if (!on) return;
        var stroke = new Stroke();
        Strokes.Add(text, stroke);
        TakeInk(text, stroke);
        Queue(text);
    }

    // Its words can be marked as a name after the stroke was asked for.
    private static void TakeInk(Avalonia.Controls.TextBlock text, Stroke stroke)
    {
        string from = Ink(text);
        if (stroke.From == from) return;
        stroke.From = from;
        stroke.Ink?.Dispose();
        stroke.Ink = text.Bind(InkProperty, text.GetResourceObservable(from));
    }

    private static void Queue(Avalonia.Controls.TextBlock text)
    {
        if (!Strokes.TryGetValue(text, out var stroke) || stroke.Queued) return;
        stroke.Queued = true;
        Dispatcher.UIThread.Post(() => { stroke.Queued = false; if (GetEnabled(text)) Update(text, stroke); }, DispatcherPriority.Loaded);
    }

    private static void Clear(Avalonia.Controls.TextBlock text, Stroke stroke)
    {
        if (stroke.Room)
        {
            // Whatever the page set in the meantime stays.
            if (text.Margin == stroke.Margin) text.SetCurrentValue(Avalonia.Layout.Layoutable.MarginProperty, stroke.OwnMargin);
            if (text.Padding == stroke.Padding) text.SetCurrentValue(Avalonia.Controls.TextBlock.PaddingProperty, stroke.OwnPadding);
            text.ClearValue(Avalonia.Controls.TextBlock.BackgroundProperty);
        }
        stroke.Room = false;
        stroke.Drawn = "";
        stroke.Look = null;
        Unletter(stroke);
    }

    private static void Unletter(Stroke stroke)
    {
        stroke.Lettered?.Dispose();
        (stroke.On, stroke.Letters, stroke.Lettered) = (null, null, null);
    }

    /// <summary>The letters on a stroke in the theme's own color for them, if it has one. It lies over the words' own color,
    /// which a style or the theme can go on changing under it.</summary>
    private static void Letter(Avalonia.Controls.TextBlock text, Stroke stroke, Avalonia.Controls.Documents.Run? word)
    {
        var letters = text.TryFindResource(Named(text) ? "HeadingMarkerTextBrush" : "TabMarkerTextBrush", out object? found) ? found as Avalonia.Media.IBrush : null;
        Avalonia.AvaloniaObject on = word is null ? text : word;
        if (ReferenceEquals(letters, stroke.Letters) && (letters == null || ReferenceEquals(on, stroke.On))) return;
        Unletter(stroke);
        if (letters == null) return;
        (stroke.On, stroke.Letters) = (on, letters);
        stroke.Lettered = on.SetValue(Avalonia.Controls.Documents.TextElement.ForegroundProperty, letters, Avalonia.Data.BindingPriority.Animation);
    }

    private static void Update(Avalonia.Controls.TextBlock text, Stroke stroke)
    {
        TakeInk(text, stroke);
        if (System.Windows.SystemParameters.HighContrast || text.GetValue(InkProperty) is not Avalonia.Media.ISolidColorBrush ink) { Clear(text, stroke); return; }
        if (!text.IsLoaded || text.Bounds.Width <= 0) return;

        // A wordmark's stroke lies behind its marked word and the end of the word before it.
        var runs = Runs(text.Inlines).ToList();
        var word = runs.FirstOrDefault(GetWord);
        // A link is a text of its own here, so a wordmark that is one carries the stroke itself.
        if (word == null && (text.Inlines ?? []).OfType<InlineUIContainer>().Select(c => c.Child).OfType<Avalonia.Controls.TextBlock>()
            .FirstOrDefault(t => Runs(t.Inlines).Any(GetWord)) is { } link) { SetEnabled(link, true); return; }
        Letter(text, stroke, word);
        double size = word?.FontSize ?? text.FontSize, fray = MarkerStroke.Fray(size);
        bool heading = !Named(text);
        bool ring = heading && ThemeHasPencil(text);
        var reach = ring ? MarkerStroke.RingReach(size) : heading ? MarkerStroke.HeadingReach(size) : MarkerStroke.Reach(size * (word == null ? 1.25 : 0.95), fray);
        double before = word == null ? reach.Left : 0, after = word == null ? reach.Right : Math.Ceiling(MarkerStroke.WordPast(size)), edge = reach.Edge;
        // Text isn't mirrored in a right-to-left window, only the space around it is.
        // A wordmark reads from the left everywhere.
        bool rtl = text.FlowDirection == Avalonia.Media.FlowDirection.RightToLeft, back = rtl && word == null;
        var own = stroke.Room && text.Margin == stroke.Margin ? stroke.OwnMargin : text.Margin;
        var inner = stroke.Room && text.Padding == stroke.Padding ? stroke.OwnPadding : text.Padding;
        var margin = new Avalonia.Thickness(own.Left - (rtl && !back ? after : before), own.Top - edge, own.Right - (rtl && !back ? before : after), own.Bottom - edge);
        var padding = new Avalonia.Thickness(inner.Left + (back ? after : before), inner.Top + edge, inner.Right + (back ? before : after), inner.Bottom + edge);
        if (!stroke.Room || text.Margin != margin || text.Padding != padding)
        {
            // Room for the stroke inside the text's own box, taken back from the space around it, so no word moves.
            (stroke.Room, stroke.OwnMargin, stroke.OwnPadding, stroke.Margin, stroke.Padding) = (true, own, inner, margin, padding);
            text.SetCurrentValue(Avalonia.Layout.Layoutable.MarginProperty, margin);
            text.SetCurrentValue(Avalonia.Controls.TextBlock.PaddingProperty, padding);
            text.UpdateLayout();
        }

        var lines = Lines(text, runs, word, size);
        string words = GetKey(text) ?? (word == null ? Words(text, runs) : Wordmark(runs));
        bool named = GetKey(text) != null || word != null;
        string drawn = words + "|" + ink.Color + "|" + text.Bounds.Size + "|" + string.Join("|", lines);
        if (lines.Count == 0 || drawn == stroke.Drawn) return;
        stroke.Drawn = drawn;
        // One ring goes around all lines of a heading.
        if (ring) lines = [lines.Aggregate((a, b) => a.Union(b))];
        var pieces = new Avalonia.Media.StreamGeometry();
        using (var pen = pieces.Open())
        {
            pen.SetFillRule(Avalonia.Media.FillRule.NonZero);
            for (int i = 0; i < lines.Count; i++)
            {
                string key = i == 0 ? words : words + " " + i;
                if (!named)
                {
                    key = MarkerStroke.Pick(key, i > 0 && stroke.Look is { } first ? [first] : Above(text));
                    if (i == 0) stroke.Look = MarkerStroke.Look(key);
                }
                var line = lines[i];
                double w = line.Width + before + after, x = line.X - (back ? after : before), y = line.Y - edge;
                Avalonia.Point At(double px, double py) => new(x + (back ? w - px : px), y + py);
                foreach (double[] p in ring ? MarkerStroke.Ring(w, line.Height + 2 * edge, key) : heading ? MarkerStroke.Behind(w, line.Height + 2 * edge, key) : word == null ? MarkerStroke.Shapes(w, line.Height + 2 * edge, key, fray)
                    : MarkerStroke.Wordmark(line.Width, line.Height + 2 * edge, size, key))
                {
                    pen.BeginFigure(At(p[0], p[1]), true);
                    for (int k = 2; k < p.Length; k += 2) pen.LineTo(At(p[k], p[k + 1]));
                    pen.EndFigure(true);
                }
            }
        }
        var all = new Avalonia.Rect(text.Bounds.Size);
        var drawing = new Avalonia.Media.DrawingGroup
        {
            // The clear face keeps the drawing the size of the text, so nothing is stretched or moved.
            Children =
            {
                new Avalonia.Media.GeometryDrawing { Brush = Avalonia.Media.Brushes.Transparent, Geometry = new Avalonia.Media.RectangleGeometry(all) },
                new Avalonia.Media.GeometryDrawing { Brush = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(ink.Color), Geometry = pieces },
            },
        };
        var place = new Avalonia.RelativeRect(all, Avalonia.RelativeUnit.Absolute);
        text.Background = new Avalonia.Media.DrawingBrush(drawing) { Stretch = Avalonia.Media.Stretch.None, SourceRect = place, DestinationRect = place };
    }

    /// <summary>The looks of the headings above this one in the same window, nearest last.</summary>
    private static List<double[]> Above(Avalonia.Controls.TextBlock text)
    {
        if (TopLevel.GetTopLevel(text) is not Avalonia.Visual root) return [];
        double own = Top(text, root);
        var found = new List<(double Y, double[] Look)>();
        foreach (var (other, stroke) in Strokes)
            if (!ReferenceEquals(other, text) && stroke.Look is { } look && other.IsEffectivelyVisible && ReferenceEquals(TopLevel.GetTopLevel(other), root))
            {
                double y = Top(other, root);
                if (y < own) found.Add((y, look));
            }
        return found.OrderBy(f => f.Y).Select(f => f.Look).TakeLast(7).ToList();
    }

    private static double Top(Avalonia.Visual text, Avalonia.Visual root) => text.TranslatePoint(default, root)?.Y ?? 0;

    private static IEnumerable<Avalonia.Controls.Documents.Run> Runs(IEnumerable<Avalonia.Controls.Documents.Inline>? inlines)
    {
        foreach (var inline in inlines ?? [])
        {
            if (inline is Avalonia.Controls.Documents.Run run) yield return run;
            else if (inline is Span span) foreach (var inner in Runs(span.Inlines)) yield return inner;
        }
    }

    private static string Words(Avalonia.Controls.TextBlock text, List<Avalonia.Controls.Documents.Run> runs) =>
        runs.Count == 0 ? text.Text ?? "" : string.Concat(runs.Select(r => r.Text));

    /// <summary>The app's name up to the end of its marked word, so one app has one stroke everywhere.</summary>
    private static string Wordmark(List<Avalonia.Controls.Documents.Run> runs) =>
        string.Concat(runs.Take(runs.FindIndex(GetWord) + 1).Select(r => r.Text));

    /// <summary>Where the words stand, one box a line, as high as a line of the interface font at that size.</summary>
    private static List<Avalonia.Rect> Lines(Avalonia.Controls.TextBlock text, List<Avalonia.Controls.Documents.Run> runs, Avalonia.Controls.Documents.Run? word, double size)
    {
        string all = Words(text, runs);
        int start = 0, length = all.Length;
        if (word != null)
        {
            start = runs.TakeWhile(r => !ReferenceEquals(r, word)).Sum(r => r.Text?.Length ?? 0);
            length = word.Text?.Length ?? 0;
        }
        else
        {
            start = all.Length - all.TrimStart().Length;
            length = all.Trim().Length;
        }
        var lines = new List<Avalonia.Rect>();
        if (length == 0) return lines;
        foreach (var part in text.TextLayout.HitTestTextRange(start, length))
        {
            if (part.Width <= 0) continue;
            double high = Math.Min(part.Height, size * (word == null ? 1.3 : 0.85));
            var box = new Avalonia.Rect(part.X + text.Padding.Left, part.Y + text.Padding.Top + (part.Height - high) / 2, part.Width, high);
            if (lines.Count > 0 && Math.Abs(lines[^1].Y - box.Y) < high / 2) lines[^1] = lines[^1].Union(box);
            else lines.Add(box);
        }
        double right = text.Bounds.Width - text.Padding.Right;
        return lines.Select(l => l.WithWidth(Math.Max(1, Math.Min(l.Right, right) - l.X))).ToList();
    }
}

/// <summary>A stroke that lies behind something else, for a title whose own box is measured, such as a tab's.</summary>
public sealed class MarkerBack : Avalonia.Controls.Control
{
    public static readonly Avalonia.StyledProperty<string?> WordsProperty = Avalonia.AvaloniaProperty.Register<MarkerBack, string?>(nameof(Words));
    public string? Words { get => GetValue(WordsProperty); set => SetValue(WordsProperty, value); }

    public static readonly Avalonia.StyledProperty<object?> InkProperty = Avalonia.AvaloniaProperty.Register<MarkerBack, object?>(nameof(Ink));
    public object? Ink { get => GetValue(InkProperty); set => SetValue(InkProperty, value); }

    /// <summary>The stroke has the tab's size and not the name's. It lies over the tab's ink and grain and under everything else in
    /// the tab, so it comes right after those two in the tab's panel. Its own box doesn't matter.</summary>
    public static readonly Avalonia.StyledProperty<bool> FillsProperty = Avalonia.AvaloniaProperty.Register<MarkerBack, bool>(nameof(Fills));
    public bool Fills { get => GetValue(FillsProperty); set => SetValue(FillsProperty, value); }

    static MarkerBack() => AffectsRender<MarkerBack>(WordsProperty, InkProperty, FillsProperty);

    public MarkerBack()
    {
        IsHitTestVisible = false;
        // Below a color it is given, such as a group's on the keyboard map.
        Bind(InkProperty, this.GetResourceObservable("TabMarkerBrush"), Avalonia.Data.BindingPriority.Style);
        // The tab around it can get another cut or size without this one being drawn again.
        Loaded += (_, _) => { LayoutUpdated -= OnLayoutUpdated; LayoutUpdated += OnLayoutUpdated; Marker.ContrastChanged -= InvalidateVisual; Marker.ContrastChanged += InvalidateVisual; };
        Unloaded += (_, _) => { LayoutUpdated -= OnLayoutUpdated; Marker.ContrastChanged -= InvalidateVisual; };
    }

    private Avalonia.Point[]? _tab;
    private double _wide, _high;

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (!IsEffectivelyVisible || Wide() == _wide && Bounds.Height == _high && Alike(KillerScan.Controls.CutTab.Around(this), _tab)) return;
        InvalidateVisual();
    }

    private static bool Alike(Avalonia.Point[]? a, Avalonia.Point[]? b) => a is null || b is null ? a is null && b is null
        : a.Length == b.Length && a.Zip(b, (one, other) => Math.Abs(one.X - other.X) + Math.Abs(one.Y - other.Y) < 0.01).All(same => same);

    /// <summary>As wide as the title that comes after it in the same panel, at most as wide as its space, so a short name in
    /// a wide tab gets a short stroke. The four units are room for the right end's strands.</summary>
    private double Wide()
    {
        if (this.GetVisualParent() is not Avalonia.Controls.Panel panel) return Bounds.Width;
        int next = panel.Children.IndexOf(this) + 1;
        return next == 0 || next >= panel.Children.Count ? Bounds.Width
            : Math.Min(Bounds.Width, Math.Max(24, panel.Children[next].DesiredSize.Width - Margin.Left - Margin.Right + 4));
    }

    public override void Render(Avalonia.Media.DrawingContext context)
    {
        (_wide, _high, _tab) = (Wide(), Bounds.Height, KillerScan.Controls.CutTab.Around(this));
        if (System.Windows.SystemParameters.HighContrast || Ink is not Avalonia.Media.ISolidColorBrush ink || Words is not { Length: > 0 } words) return;
        if (Fills)
        {
            if (_tab == null) return;
            Avalonia.Point[] corners = KillerScan.Controls.CutTab.Room(_tab);
            double Far(int a, int b) => Avalonia.Point.Distance(corners[a], corners[b]);
            double wide = (Far(0, 1) + Far(3, 2)) / 2, high = (Far(0, 3) + Far(1, 2)) / 2;
            if (wide < 28 || high < 6) return;
            Draw(context, ink, Marker.ThemeHasPencil(this) ? MarkerStroke.Ring(wide, high, words, tab: true) : MarkerStroke.InTab(wide, high, words), (x, y) => KillerScan.Controls.CutTab.Into(corners, wide, high, x, y));
            return;
        }
        if (Bounds.Width < 24) return;
        // In a cut tab it is as large as the tab has room for.
        var room = new Avalonia.Rect(0, 0, _wide, _high);
        if (_tab != null) room = KillerScan.Controls.CutTab.Fit(_tab, room, KillerScan.Controls.CutTab.Clear);
        if (room.Width < 20 || room.Height < 6) return;
        Draw(context, ink, Marker.ThemeHasPencil(this) ? MarkerStroke.Ring(room.Width, room.Height, words) : MarkerStroke.Behind(room.Width, room.Height, words), (x, y) => new Avalonia.Point(room.X + x, room.Y + y));
    }

    private static void Draw(Avalonia.Media.DrawingContext context, Avalonia.Media.IBrush ink, List<double[]> shapes, Func<double, double, Avalonia.Point> at)
    {
        var pieces = new Avalonia.Media.StreamGeometry();
        using (var pen = pieces.Open())
        {
            pen.SetFillRule(Avalonia.Media.FillRule.NonZero);
            foreach (double[] p in shapes)
            {
                pen.BeginFigure(at(p[0], p[1]), true);
                for (int k = 2; k < p.Length; k += 2) pen.LineTo(at(p[k], p[k + 1]));
                pen.EndFigure(true);
            }
        }
        context.DrawGeometry(ink, null, pieces);
    }
}
