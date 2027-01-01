using System.Buffers.Binary;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace KillerScan.Controls;

/// <summary>The window's icon, from the .ico frame drawn for its exact pixel size, or the master scaled down to it.</summary>
public sealed class AppIcon : Avalonia.Controls.Control
{
    internal static readonly object Main = new();
    private static readonly Dictionary<(Uri, int), Bitmap> Frames = [];
    private static readonly Dictionary<(Uri, int), (Bitmap Picture, PixelPoint Start)> Drawings = [];
    public object? Source { get; set; }

    // In 98SE's title bars the drawing is as high as the icon, without the clear room its file has around it.
    private static readonly Avalonia.StyledProperty<object?> PlainCaptionsProperty = Avalonia.AvaloniaProperty.Register<AppIcon, object?>("PlainCaptions");
    private static readonly Avalonia.StyledProperty<object?> InCaptionProperty = Avalonia.AvaloniaProperty.Register<AppIcon, object?>("InCaption");
    private bool FillsCaption => GetValue(PlainCaptionsProperty) is true && GetValue(InCaptionProperty) is true;
    static AppIcon() => AffectsRender<AppIcon>(PlainCaptionsProperty, InCaptionProperty);

    public AppIcon()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
        this.SetResourceReference(PlainCaptionsProperty, "PlainCaptions");
        this.SetResourceReference(InCaptionProperty, AppMark.InCaptionKey);
    }

    /// <summary>As in Avalonia's Image, a picture is never mirrored.</summary>
    protected override bool BypassFlowDirectionPolicies => true;

    private static List<(int Size, MemoryStream Picture)> Pictures(Uri icon)
    {
        using var file = Application.GetResourceStream(icon)!.Stream;
        var all = new MemoryStream(); file.CopyTo(all);
        var ico = all.ToArray();
        var pictures = new List<(int, MemoryStream)>();
        for (int i = 0, n = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4)); i < n; i++)
        {
            var entry = ico.AsSpan(6 + i * 16, 16);
            pictures.Add((entry[0] == 0 ? 256 : entry[0], new MemoryStream(ico, BinaryPrimitives.ReadInt32LittleEndian(entry[12..]), BinaryPrimitives.ReadInt32LittleEndian(entry[8..]))));
        }
        return pictures;
    }

    private static Bitmap Frame(Uri icon, int pixels)
    {
        if (Frames.TryGetValue((icon, pixels), out var made)) return made;
        var pictures = Pictures(icon);
        foreach (var (size, picture) in pictures)
            if (size == pixels) return Frames[(icon, pixels)] = new Bitmap(picture);
        // Another icon has no master, so its last and largest frame is scaled down.
        if (icon != DialogChrome.IconUri && pictures.Count > 0) return Frames[(icon, pixels)] = Bitmap.DecodeToWidth(pictures[^1].Picture, pixels, BitmapInterpolationMode.HighQuality);
        using var master = AssetLoader.Open(new Uri("avares://KillerScan/Resources/app-icon-master.png"));
        return Frames[(icon, pixels)] = Bitmap.DecodeToWidth(master, pixels, BitmapInterpolationMode.HighQuality);
    }

    private static (Bitmap Picture, PixelPoint Start) Drawing(Uri icon, int high) => Drawings.TryGetValue((icon, high), out var made) ? made
        : Drawings[(icon, high)] = Fit([.. Pictures(icon).Select(one => new Bitmap(one.Picture))], high);

    /// <summary>What fills this many rows with the drawing, and where in the picture the drawing starts. A picture made for that height, or
    /// one that is at most a row in 25 short of it, is used pixel for pixel. Without one the largest is scaled down.</summary>
    internal static (Bitmap Picture, PixelPoint Start) Fit(IReadOnlyList<Bitmap> pictures, int high)
    {
        var drawn = pictures.Select(one => (Picture: one, Inside: Inside(one))).OrderByDescending(one => one.Inside.Alone.PixelSize.Height).ToList();
        foreach (var (picture, inside) in drawn)
            if (high - inside.Alone.PixelSize.Height is >= 0 and var short_ && short_ <= Math.Max(1, high / 25)) return (picture, inside.Start);
        var large = drawn[0].Inside.Alone;
        return (large.CreateScaledBitmap(new PixelSize(Math.Max(1, (int)Math.Round(large.PixelSize.Width * (double)high / large.PixelSize.Height)), high), BitmapInterpolationMode.HighQuality), default);
    }

    // The picture's drawing without its shadow, cut out of the clear room around it, and where that was. It is cut before it is
    // scaled, so that none of the clear room is mixed into its edges.
    private static (Bitmap Alone, PixelPoint Start) Inside(Bitmap picture)
    {
        int wide = picture.PixelSize.Width, high = picture.PixelSize.Height, left = wide, top = high, right = -1, foot = -1;
        var bytes = new byte[wide * high * 4];
        var pinned = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            picture.CopyPixels(new PixelRect(picture.PixelSize), pinned.AddrOfPinnedObject(), bytes.Length, wide * 4);
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                    if (bytes[(y * wide + x) * 4 + 3] > 128) (left, top, right, foot) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), y);
            return right < 0 || picture.Format is not { } format ? (picture, default)
                : (new Bitmap(format, picture.AlphaFormat ?? AlphaFormat.Premul, pinned.AddrOfPinnedObject() + (top * wide + left) * 4,
                    new PixelSize(right - left + 1, foot - top + 1), new Vector(96, 96), wide * 4), new PixelPoint(left, top));
        }
        finally { pinned.Free(); }
    }

    public override void Render(Avalonia.Media.DrawingContext context)
    {
        if (Bounds.Width <= 0 || Source == null) return;
        // Pixels for one unit: the display's scale and the size a title bar has grown to. The picture lies on whole pixels.
        var top = TopLevel.GetTopLevel(this);
        double display = top?.RenderScaling ?? 1;
        Matrix at = top != null && Avalonia.VisualExtensions.TransformToVisual(this, top) is { } found ? found : Matrix.Identity;
        double unit = Math.Abs(at.M11) * display, x = at.M31 * display, y = at.M32 * display;
        // The app's own icon is set at startup, before any window.
        var icon = Source as Uri ?? DialogChrome.IconUri!;
        var (frame, start) = FillsCaption ? Drawing(icon, Math.Max(1, (int)Math.Round(Bounds.Height * unit)))
            : (Frame(icon, Math.Max(1, (int)Math.Round(Bounds.Width * unit))), default);
        context.DrawImage(frame, new Rect(0, 0, frame.PixelSize.Width, frame.PixelSize.Height),
            new Rect((Math.Round(x) - x) / unit * (at.M11 < 0 ? -1 : 1) - start.X / unit, (Math.Round(y) - y - start.Y) / unit, frame.PixelSize.Width / unit, frame.PixelSize.Height / unit));
    }
}
