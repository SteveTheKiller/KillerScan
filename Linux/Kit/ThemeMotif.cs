using Avalonia.Media.Imaging;
using KillerScan.Services;

namespace KillerScan.Controls;

public enum MotifPart { None, Window, Chrome, Split, Popup }

/// <summary>Trash Polka's ink and Exposure's film on this platform: the same pieces (TrashPolkaInk, FilmInk), pinned to the window the same way.
/// Each surface's picture is drawn once at screen size; a resize only moves the part of it that shows.</summary>
public sealed class ThemeMotif : AvaloniaObject
{
    public static readonly AttachedProperty<MotifPart> PartProperty = AvaloniaProperty.RegisterAttached<ThemeMotif, Avalonia.Controls.Control, MotifPart>("Part");
    public static readonly AttachedProperty<string> BaseBrushProperty = AvaloniaProperty.RegisterAttached<ThemeMotif, Avalonia.Controls.Control, string>("BaseBrush", "BackgroundBrush");
    public static readonly AttachedProperty<bool> ScreenProperty = AvaloniaProperty.RegisterAttached<ThemeMotif, Avalonia.Controls.Control, bool>("Screen");
    /// <summary>The page a document is written on, and the rendered view of one. Each has an ink strength of its own,
    /// which wins over the part's.</summary>
    public static readonly AttachedProperty<bool> PageProperty = AvaloniaProperty.RegisterAttached<ThemeMotif, Avalonia.Controls.Control, bool>("Page");
    public static readonly AttachedProperty<bool> PreviewProperty = AvaloniaProperty.RegisterAttached<ThemeMotif, Avalonia.Controls.Control, bool>("Preview");
    /// <summary>On a main window's title bar: in Exposure the film behind it has print instead of the sprocket holes, as in the Windows half.</summary>
    public static readonly AttachedProperty<bool> EdgePrintProperty = AvaloniaProperty.RegisterAttached<ThemeMotif, Avalonia.Controls.Control, bool>("EdgePrint");
    public static void SetEdgePrint(Avalonia.Controls.Control e, bool v) => e.SetValue(EdgePrintProperty, v);
    public static bool GetEdgePrint(Avalonia.Controls.Control e) => e.GetValue(EdgePrintProperty);
    public static void SetPage(Avalonia.Controls.Control e, bool v) => e.SetValue(PageProperty, v);
    public static bool GetPage(Avalonia.Controls.Control e) => e.GetValue(PageProperty);
    public static void SetPreview(Avalonia.Controls.Control e, bool v) => e.SetValue(PreviewProperty, v);
    public static bool GetPreview(Avalonia.Controls.Control e) => e.GetValue(PreviewProperty);
    public static void SetPart(Avalonia.Controls.Control e, MotifPart v) => e.SetValue(PartProperty, v);
    public static MotifPart GetPart(Avalonia.Controls.Control e) => e.GetValue(PartProperty);
    public static void SetBaseBrush(Avalonia.Controls.Control e, string v) => e.SetValue(BaseBrushProperty, v);
    public static string GetBaseBrush(Avalonia.Controls.Control e) => e.GetValue(BaseBrushProperty);
    public static void SetScreen(Avalonia.Controls.Control e, bool v) => e.SetValue(ScreenProperty, v);
    public static bool GetScreen(Avalonia.Controls.Control e) => e.GetValue(ScreenProperty);

    private static readonly Dictionary<(int Seed, Color Accent, Color Base, double Opacity, Size Size, double Dpi), RenderTargetBitmap> Pieces = [];
    private static bool _allWindows;
    /// <summary>Gives every window the app opens, and every card and menu, the ink behind its plain surfaces, the way the
    /// Windows half does, so no dialog marks its own. A window whose outermost surface is already marked is left alone.
    /// Call once at startup.</summary>
    internal static void EnableForAllWindows()
    {
        if (_allWindows) return;
        _allWindows = true;
        Avalonia.Controls.Control.LoadedEvent.AddClassHandler<Avalonia.Controls.Control>((e, _) =>
        {
            if (e is Avalonia.Controls.Window window) MarkWindow(window);
            else if (e is Avalonia.Controls.Primitives.PopupRoot or Avalonia.Controls.Primitives.OverlayPopupHost) MarkTree(e);
            // Bars built while the window is up paint the menu brush: marked as they load.
            else if (SurfaceOf(e) is { Part: MotifPart.Popup } s) Mark(e, s);
        });
    }

    private static void MarkWindow(Avalonia.Controls.Window window)
    {
        var root = window.Content as Avalonia.Controls.Control;
        while (root is Avalonia.Controls.UserControl { Content: Avalonia.Controls.Control inside }) root = inside;
        if (root != null && GetPart(root) == MotifPart.None) MarkTree(root);
    }

    // Which part a surface painting a palette brush becomes: the same list as the Windows half's SurfaceParts.
    private static readonly (string Key, MotifPart Part)[] SurfaceParts =
    [
        ("BackgroundBrush", MotifPart.Chrome), ("TitleBarBrush", MotifPart.Chrome),
        ("BgCanvas", MotifPart.Window), ("ContentPaneBrush", MotifPart.Window),
        ("MenuBackgroundBrush", MotifPart.Popup), ("AnnotationBarBrush", MotifPart.Popup), ("ComboPopupBrush", MotifPart.Popup),
    ];

    private static (string Key, MotifPart Part)? SurfaceOf(Avalonia.Controls.Control e)
    {
        if (e is not (Border or KillerFamily.Compat.DrawnBorder or Avalonia.Controls.Panel or Avalonia.Controls.Primitives.TemplatedControl)
            || !e.IsHitTestVisible || GetPart(e) != MotifPart.None
            || e.GetValue(Border.BackgroundProperty) is not SolidColorBrush { Color.A: 255 } brush) return null;
        foreach (var s in SurfaceParts)
            if (ReferenceEquals(e.TryFindResource(s.Key), brush)) return s;
        return null;
    }

    private static void Mark(Avalonia.Controls.Control e, (string Key, MotifPart Part) s) { SetBaseBrush(e, s.Key); SetPart(e, s.Part); }

    /// <summary>Every plain surface in a tree. Stacked ones all paint the same pinned picture, and the top one hides the rest.</summary>
    private static void MarkTree(Avalonia.Controls.Control root)
    {
        foreach (var e in Avalonia.VisualTree.VisualExtensions.GetSelfAndVisualDescendants(root).OfType<Avalonia.Controls.Control>().Take(6000).ToList())
            if (SurfaceOf(e) is { } s) Mark(e, s);
    }

    internal static void FinishComposes() { }
    private static event Action? Retuned;
    internal static void Retune() => Retuned?.Invoke();

    /// <summary>What a border was last painted with. Each border gets one, however often its part changes.</summary>
    private sealed class State { public Rect Last; public Size Window; public bool Film, Painted, HadBackground, Waiting; public IBrush? Ink; public FilmCalm? Calm; public Avalonia.Controls.Control? CalmFrom; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Avalonia.Controls.Control, State> States = [];

    // ---- Where Exposure's film is dark, as in the Windows half ----

    private sealed class CalmPlace { public FilmCalm? Calm; public Size Size; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Avalonia.Controls.Control, CalmPlace> Calms = [];
    private static readonly HashSet<Avalonia.Controls.Control> Shown = [];
    private static Avalonia.Threading.DispatcherTimer? _looking;

    // A new size moves the controls at the right, so that looks at once.
    private static FilmCalm? CalmOf(Avalonia.Controls.Control root, bool footer, bool look = false)
    {
        var place = Calms.GetOrCreateValue(root);
        if (place.Calm is null || look || place.Size != root.Bounds.Size)
            (place.Calm, place.Size) = (FilmCalm.In(root, footer, place.Calm), root.Bounds.Size);
        return place.Calm;
    }

    // A button that came, or a text that got longer. Layouts come in bursts, so they are looked at once the burst is over.
    private static void LookAgain()
    {
        if (_looking is { IsEnabled: true }) return;
        if (_looking is null)
        {
            _looking = new Avalonia.Threading.DispatcherTimer(Avalonia.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(120) };
            _looking.Tick += (_, _) =>
            {
                _looking!.Stop();
                var seen = new HashSet<Avalonia.Controls.Control>();
                foreach (var e in Shown.ToArray())
                {
                    if (!States.TryGetValue(e, out var state) || state.Calm is null || state.CalmFrom is not { } root) continue;
                    if (seen.Add(root)) CalmOf(root, ReferenceEquals(root, e), look: true);
                    if (!ReferenceEquals(CalmOf(root, ReferenceEquals(root, e)), state.Calm)) Repaint(e, state);
                }
            };
        }
        _looking.Start();
    }

    static ThemeMotif()
    {
        PaneEdge.InkedOn = e => GetPart(e) == MotifPart.None ? null : GetBaseBrush(e);
        // A surface on a pane's brush has the pane's colors. Without a part it is no surface, and its brush says nothing.
        static void KnowPane(Avalonia.Controls.Control e) =>
            KillerFamily.Theming.PaneColors.Follow(e, GetPart(e) != MotifPart.None && KillerFamily.Theming.PaneColors.IsPane(GetBaseBrush(e)));
        BaseBrushProperty.Changed.AddClassHandler<Avalonia.Controls.Control>((e, _) => KnowPane(e));
        PartProperty.Changed.AddClassHandler<Avalonia.Controls.Control>((e, _) =>
        {
            KnowPane(e);
            if (!States.TryGetValue(e, out var state)) Watch(e, state = States.GetOrCreateValue(e));
            Repaint(e, state);
        });
        // A tab changes its base and strength along with its part.
        BaseBrushProperty.Changed.AddClassHandler<Avalonia.Controls.Control>((e, _) => { if (States.TryGetValue(e, out var state)) Repaint(e, state); });
        foreach (var strength in new[] { ScreenProperty, PageProperty, PreviewProperty })
            strength.Changed.AddClassHandler<Avalonia.Controls.Control>((e, _) => { if (States.TryGetValue(e, out var state)) Repaint(e, state); });
    }

    private static void Watch(Avalonia.Controls.Control e, State state)
    {
        void Again() => Repaint(e, state);
        void Leave() { ThemeManager.ThemeChanged -= Again; Retuned -= Again; KillerFamily.Accessibility.DesktopContrast.Changed -= Again; }
        void Follow() { Leave(); ThemeManager.ThemeChanged += Again; Retuned += Again; KillerFamily.Accessibility.DesktopContrast.Changed += Again; }
        e.Loaded += (_, _) => { Follow(); Shown.Add(e); Again(); };
        e.Unloaded += (_, _) => { Leave(); Shown.Remove(e); };
        e.LayoutUpdated += (_, _) => { Paint(e, state); if (state.Calm is not null) LookAgain(); };
        // The app can put its plain brush back over the ink while the border stays where it is, as a document pane does
        // when its tab strip comes or goes. The ink goes on again before the next frame.
        e.PropertyChanged += (_, change) =>
        {
            if (change.Property != Border.BackgroundProperty || !state.Painted || state.Waiting || ReferenceEquals(change.NewValue, state.Ink)) return;
            state.Waiting = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => { state.Waiting = false; Again(); }, Avalonia.Threading.DispatcherPriority.Render);
        };
        if (e.IsLoaded) { Follow(); Shown.Add(e); }
    }

    private static void Repaint(Avalonia.Controls.Control e, State state) { state.Last = default; Paint(e, state); }

    /// <summary>Gives back the background the ink covered. A border the ink never touched keeps its own.</summary>
    private static void Restore(Avalonia.Controls.Control e, State state)
    {
        if (!state.Painted) return;
        state.Painted = false;
        if (state.HadBackground) e.SetResourceReference(Border.BackgroundProperty, GetBaseBrush(e));
        else e.ClearValue(Border.BackgroundProperty);
    }

    private static void Paint(Avalonia.Controls.Control e, State state)
    {
        if (GetPart(e) == MotifPart.None) { Restore(e, state); return; }
        if (!e.IsLoaded || TopLevel.GetTopLevel(e) is not { } top || e.Bounds.Width <= 0) return;
        if (Avalonia.VisualExtensions.TransformToVisual(e, top) is not { } map) return;
        var place = new Rect(e.Bounds.Size).TransformToAABB(map);
        // Exposure's light follows the window's size, so there a surface that stays where it is changes with it.
        if (place == state.Last && (!state.Film || top.Bounds.Size == state.Window)) return;
        bool film = e.TryFindResource("FilmMotif") is true;
        (state.Last, state.Window, state.Film, state.Calm) = (place, top.Bounds.Size, film, null);
        string key = GetBaseBrush(e);
        // Exposure's buttons are solid, and the lower edge of its film starts at the footer's own corner.
        bool edge = film && key == "FooterBackgroundBrush";
        if (e.TryFindResource("ThemeMotif") is not true || film && e.Name == "ink" && e.TemplatedParent is Avalonia.Controls.Button
            || System.Windows.SystemParameters.HighContrast || e.TryFindResource(key) is not SolidColorBrush face || e.TryFindResource(film ? "PrimaryFillBaseBrush" : "PrimaryBrush") is not SolidColorBrush accent)
        {
            Restore(e, state);
            return;
        }
        var part = edge ? MotifPart.Popup : GetPart(e);
        if (part == MotifPart.Popup) place = new Rect(place.Size);   // menus and cards draw from their own corner
        double opacity = GetPreview(e) ? TrashPolkaInk.PreviewOpacity : GetPage(e) ? TrashPolkaInk.PageOpacity : part == MotifPart.Chrome ? TrashPolkaInk.BackgroundOpacity : part == MotifPart.Popup || key == "OverlayWindowBrush" ? TrashPolkaInk.PopupOpacity : GetScreen(e) ? TrashPolkaInk.ScreenOpacity : TrashPolkaInk.PaneOpacity;
        if (film) opacity = edge ? 1 : FilmOpacity(e, part, key);
        var bounds = top.Screens?.Primary?.Bounds.Size ?? new PixelSize(1920, 1080);
        double dpi = top.RenderScaling;
        var screen = new Size(Math.Max(bounds.Width / dpi, top.Bounds.Width), Math.Max(bounds.Height / dpi, top.Bounds.Height));
        if (edge) screen = screen.WithHeight(FilmInk.EdgeHeight);
        int seed = film ? edge ? FilmInk.EdgeSeed : part == MotifPart.Popup ? FilmInk.CardSeed : FilmInk.WindowSeed
            : part is MotifPart.Chrome or MotifPart.Popup ? TrashPolkaInk.BackgroundSeed : TrashPolkaInk.WindowSeed;
        var id = (seed, accent.Color, face.Color, opacity, screen, dpi);
        if (!Pieces.TryGetValue(id, out var picture)) Pieces[id] = picture = Draw(id.Item1, accent.Color, face.Color, opacity, screen, dpi);
        if (!state.Painted) { state.HadBackground = e.IsSet(Border.BackgroundProperty); state.Painted = true; }
        // A dialog, a menu and a card lie on top of a window, and have only a little of the damage.
        double damage = part == MotifPart.Popup && !edge || key == "OverlayWindowBrush" || top is Avalonia.Controls.Window { Owner: not null } ? FilmInk.OnTop : 1;
        if (film && (edge || part != MotifPart.Popup)) state.Calm = CalmOf(state.CalmFrom = edge ? e : top, edge);
        // Set through the property, because a Border and the compat layer's DrawnBorder share it but not a base class with it.
        TileBrush ink = film ? new DrawingBrush(Lit(picture, screen, seed, part == MotifPart.Popup ? place.Size : top.Bounds.Size, face.Color, accent.Color, state.Calm, damage)) : new ImageBrush(picture);
        // The place is measured in the window, the border in its own units. The two differ when the app is scaled.
        // Tiled, because an untiled picture is cut to the size of the shape it fills: a tab's face starts a pixel inside
        // the tab, so its last row and columns stayed empty and the pane's line showed through under the open tab.
        (ink.Stretch, ink.TileMode) = (Stretch.Fill, TileMode.FlipXY);
        (ink.SourceRect, ink.DestinationRect) = (new RelativeRect(place, RelativeUnit.Absolute), new RelativeRect(new Rect(e.Bounds.Size), RelativeUnit.Absolute));
        // A right-to-left window draws everything in it mirrored; the ink is turned back so it stays the same picture.
        (ink.Transform, ink.TransformOrigin) = (map.M11 < 0 ? new ScaleTransform(-1, 1) : null, RelativePoint.Center);
        state.Ink = ink;
        e.SetValue(Border.BackgroundProperty, state.Ink);
    }

    // The last few, because every surface of a window shares its light.
    private static readonly List<((RenderTargetBitmap Picture, Size Window, FilmCalm? Calm, double Damage) For, Drawing Lit)> Lights = [];

    // The damage, each picture once.
    private static readonly Dictionary<FilmInk.Picture, Avalonia.Media.Imaging.Bitmap> Damages = [];

    private static Avalonia.Media.Imaging.Bitmap Of(FilmInk.Picture picture)
    {
        if (Damages.TryGetValue(picture, out var made)) return made;
        var pixels = System.Runtime.InteropServices.GCHandle.Alloc(picture.Pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try { return Damages[picture] = new(Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul, pixels.AddrOfPinnedObject(), new PixelSize(picture.Wide, picture.High), new Avalonia.Vector(96, 96), picture.Wide * 4); }
        finally { pixels.Free(); }
    }

    /// <summary>Exposure's picture with the light on it for a window of this size: the darkness toward the corners, the fading ends of the
    /// film, the dark behind what is read and clicked, over all of it the leaks, the crack and the fungus, and the sidebar's row of film
    /// holes, as in the Windows half. The picture itself is never drawn again for another size.</summary>
    private static Drawing Lit(RenderTargetBitmap picture, Size screen, int seed, Size window, Color ground, Color accent, FilmCalm? calm, double damage)
    {
        foreach (var (made, lit) in Lights) if (made == (picture, window, calm, damage)) return lit;
        static Color Dark(double alpha) => Color.FromArgb((byte)Math.Round(alpha * 255), 0, 0, 0);
        static GradientStops Stops(IEnumerable<(double At, Color Color)> steps) { var all = new GradientStops(); foreach (var (at, color) in steps) all.Add(new GradientStop(color, at)); return all; }
        static LinearGradientBrush Along((double At, double Alpha)[] steps) => new() { GradientStops = Stops(steps.Select(s => (s.At, Dark(s.Alpha)))), StartPoint = new(0, 0, RelativeUnit.Relative), EndPoint = new(1, 0, RelativeUnit.Relative) };
        static RadialGradientBrush Around(Point middle, double wide, double high, GradientStops stops) => new()
        {
            GradientStops = stops, Center = new(middle, RelativeUnit.Absolute), GradientOrigin = new(middle, RelativeUnit.Absolute),
            RadiusX = new(wide, RelativeUnit.Absolute), RadiusY = new(high, RelativeUnit.Absolute),
        };
        var all = new DrawingGroup();
        void Over(IBrush brush, Rect area) { if (area.Width > 0 && area.Height > 0) all.Children.Add(new GeometryDrawing { Brush = brush, Geometry = new RectangleGeometry(area) }); }
        // As a brush, because an ImageDrawing shows only the first part of it, enlarged, where the screen's scale isn't 100%.
        Over(new ImageBrush(picture) { Stretch = Stretch.Fill }, new Rect(screen));
        var (wide, high) = (window.Width, window.Height);
        if (seed == FilmInk.EdgeSeed) Over(Along(FilmInk.LowerFade), new Rect(window));
        else
        {
            double top = seed == FilmInk.WindowSeed ? Math.Min(calm?.Upper ?? FilmInk.UpperEdgeHeight, high) : 0;
            var upper = new Rect(0, 0, wide, top);
            if (seed == FilmInk.WindowSeed && calm is { HasPrint: true })
            {
                Over(new SolidColorBrush(FilmInk.Rim(accent)), upper);
                if (calm.Print(accent) is { } print) all.Children.Add(print);
                Over(Along(FilmInk.RimEnds), upper);
                Over(new LinearGradientBrush { GradientStops = Stops(FilmInk.RimTop.Select(s => (s.At, Dark(s.Alpha)))), StartPoint = new(0, 0, RelativeUnit.Relative), EndPoint = new(0, 1, RelativeUnit.Relative) }, upper);
            }
            else if (seed == FilmInk.WindowSeed) Over(Along(FilmInk.UpperFade), upper);
            Over(Around(new Point(wide * FilmInk.CenterX, high * FilmInk.CenterY), wide * FilmInk.ReachX, high * FilmInk.ReachY, Stops(FilmInk.Vignette.Select(s => (s.At, Dark(s.Alpha))))), new Rect(0, top, wide, high - top));
        }
        Color Sunk(double alpha) => Color.FromArgb((byte)Math.Round(alpha * 255), ground.R, ground.G, ground.B);
        foreach (var (behind, left, right) in calm?.Stretches ?? [])
        {
            LinearGradientBrush Sink(double from, double to) => new() { GradientStops = Stops(FilmCalm.Steps.Select(s => (s.At, Sunk(s.Alpha)))), StartPoint = new(from, 0, RelativeUnit.Relative), EndPoint = new(to, 0, RelativeUnit.Relative) };
            Over(new SolidColorBrush(Sunk(FilmCalm.Dark)), behind);
            Over(Sink(0, 1), new Rect(behind.X - left, behind.Y, left, behind.Height));
            Over(Sink(1, 0), new Rect(behind.Right, behind.Y, right, behind.Height));
        }
        // The footer's print is as strong as its piece says, and lies on all that.
        if (seed == FilmInk.EdgeSeed && calm?.Print(accent) is { } below) all.Children.Add(below);
        foreach (var part in seed == FilmInk.EdgeSeed ? FilmInk.DamageBelow(wide, high) : FilmInk.Damage(wide, high, calm?.Upper ?? FilmInk.UpperEdgeHeight))
        {
            // Only what is in the window, so nothing of it comes back mirrored at the edge.
            var whole = new Rect(part.X, part.Y, part.Wide, part.High);
            var seen = whole.Intersect(new Rect(window));
            if (seen.Width <= 0 || seen.Height <= 0) continue;
            var brush = new ImageBrush(Of(part.Picture))
            {
                Stretch = Stretch.Fill, Opacity = damage * part.Strength,
                // In parts of the picture, because its own units are wrong where the screen's scale isn't 100%.
                SourceRect = new((seen.X - whole.X) / part.Wide, (seen.Y - whole.Y) / part.High, seen.Width / part.Wide, seen.Height / part.High, RelativeUnit.Relative),
            };
            // Moved as a drawing, because a picture in a brush that starts anywhere but in the corner is in the wrong place where the screen's scale isn't 100%.
            all.Children.Add(new DrawingGroup { Transform = new TranslateTransform(seen.X, seen.Y), Children = { new GeometryDrawing { Brush = brush, Geometry = new RectangleGeometry(new Rect(seen.Size)) } } });
        }
        if (calm?.Holes(accent) is { } row) all.Children.Add(row);
        if (Lights.Count > 11) Lights.RemoveAt(0);
        Lights.Add(((picture, window, calm, damage), all));
        return all;
    }

    /// <summary>The same strengths as the Windows half's: the window and its panes show one picture, as strong on every list and page.</summary>
    private static double FilmOpacity(Avalonia.Controls.Control e, MotifPart part, string key) =>
        part == MotifPart.Popup || key == "OverlayWindowBrush" ? FilmInk.CardOpacity
        : GetPreview(e) || GetPage(e) || part != MotifPart.Chrome ? FilmInk.PageOpacity : FilmInk.WindowOpacity;

    private static RenderTargetBitmap Draw(int seed, Color accent, Color face, double opacity, Size screen, double dpi)
    {
        var size = new Size(Math.Ceiling(screen.Width / TrashPolkaInk.Scale), Math.Ceiling(screen.Height / TrashPolkaInk.Scale));
        var piece = TrashPolkaInk.DrawFrozen(accent, size, seed);
        var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(screen.Width * dpi), (int)Math.Ceiling(screen.Height * dpi)), new Avalonia.Vector(96 * dpi, 96 * dpi));
        using var dc = bitmap.CreateDrawingContext();
        dc.FillRectangle(new SolidColorBrush(face), new Rect(screen));
        using (KillerFamily.Compat.DrawingContext.PushLayer(dc, opacity)) using (dc.PushTransform(Matrix.CreateScale(TrashPolkaInk.Scale, TrashPolkaInk.Scale))) piece.Draw(dc);
        return bitmap;
    }
}
