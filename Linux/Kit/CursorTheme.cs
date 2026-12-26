// The desktop's own pointers, as Windows hands out its pen: a cursor theme's Xcursor files (libXcursor's format), found
// the way libXcursor finds them, and read with nothing but the files the desktop keeps.
namespace KillerScan.Services;

internal static class CursorTheme
{
    private const uint Magic = 0x72756358, ImageType = 0xfffd0002;
    private static readonly Dictionary<(string Name, int Size, string Theme, string Folders), KillerFamily.Compat.Cursor?> Made = [];

    /// <summary>The desktop's pointer by its Xcursor name (pencil, crosshair), at the screen's own pixel size, or null
    /// where its theme has none.</summary>
    internal static KillerFamily.Compat.Cursor? Named(string name, double scale)
    {
        int size = (int)Math.Round(Size() * Math.Clamp(scale, 1, 4));
        var (theme, folders) = (Theme(), Folders());
        var key = (name, size, theme, string.Join(":", folders));
        lock (Made) if (Made.TryGetValue(key, out var known)) return known;
        KillerFamily.Compat.Cursor? made = null;
        try
        {
            if (Find(name, theme, folders) is { } path && Read(File.ReadAllBytes(path), size) is { } image)
            {
                var picture = new Avalonia.Media.Imaging.WriteableBitmap(new Avalonia.PixelSize(image.Width, image.Height), new Avalonia.Vector(96, 96),
                    Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
                using (var to = picture.Lock())
                    for (int y = 0; y < image.Height; y++)
                        System.Runtime.InteropServices.Marshal.Copy(image.Bgra, y * image.Width * 4, to.Address + y * to.RowBytes, image.Width * 4);
                made = new KillerFamily.Compat.Cursor(picture, new Avalonia.PixelPoint(image.HotX, image.HotY));
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        lock (Made) Made[key] = made;
        return made;
    }

    /// <summary>How far below the pointer a tooltip starts, in screen units: 4 below what the desktop's arrow draws, as
    /// Windows places it (CursorTooltipPlacement.cs). Avalonia's own 20 where the theme can't be read.</summary>
    internal static double TipOffset(double scale)
    {
        scale = Math.Clamp(scale, 1, 4);
        try
        {
            foreach (string name in new[] { "default", "left_ptr" })
                if (Find(name, Theme(), Folders()) is { } path && Read(File.ReadAllBytes(path), (int)Math.Round(Size() * scale)) is { } image)
                    return Below(image, scale);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return 20;
    }

    private static bool _placing;
    private static readonly Avalonia.AttachedProperty<Avalonia.Point> PointerProperty =
        Avalonia.AvaloniaProperty.RegisterAttached<Avalonia.Controls.TopLevel, Avalonia.Point>("Pointer", typeof(CursorTheme));

    /// <summary>Every tooltip that opens at the pointer opens below the desktop's arrow (TipOffset), or 4 above the pointer
    /// where there is no room below, unless its control says where. It also asks GNOME's portal for the pointer theme and
    /// size, once. Calling it again does nothing.</summary>
    internal static void PlaceTips()
    {
        if (_placing) return;
        _placing = true;
        AskPortal();
        Avalonia.Input.InputElement.PointerMovedEvent.AddClassHandler<Avalonia.Controls.TopLevel>((window, e) =>
        {
            if (Avalonia.Controls.TopLevel.GetTopLevel(e.Source as Avalonia.Visual) == window) window.SetValue(PointerProperty, e.GetPosition(window));
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        // A window that opens under a resting mouse never hears that it moved, only what it's over once that is drawn.
        Avalonia.Input.InputElement.PointerEnteredEvent.AddClassHandler<Avalonia.Input.InputElement>((over, e) =>
        {
            if (Avalonia.Controls.TopLevel.GetTopLevel(over) is { } window) window.SetValue(PointerProperty, e.GetPosition(window));
        }, Avalonia.Interactivity.RoutingStrategies.Direct, true);

        // Avalonia's own pointer placement keeps the distance for below when it goes above, so the tooltip covered the pointer
        // and took the press meant for its control. Around a rectangle that holds the pointer it is clear of it both ways.
        // Wayland wants that rectangle inside the window: what would reach past the bottom is an offset instead.
        Avalonia.Point pointer = default;
        double top = 0, bottom = 0, past = 0;
        Avalonia.Controls.Primitives.PopupPositioning.CustomPopupPlacementCallback place = tip =>
        {
            double from = Math.Max(0, top - past);
            tip.AnchorRectangle = new Avalonia.Rect(pointer.X, from, 1, Math.Max(1, bottom - past - from));
            tip.Anchor = Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.BottomLeft;
            tip.Gravity = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.BottomRight;
            tip.Offset = new Avalonia.Point(tip.Offset.X, past);
        };
        Avalonia.Controls.ToolTip.ToolTipOpeningEvent.AddClassHandler<Avalonia.Controls.Control>((control, _) =>
        {
            if (Avalonia.Controls.TopLevel.GetTopLevel(control) is not { } window) return;
            bool ours = Avalonia.Controls.ToolTip.GetCustomPopupPlacementCallback(control) == place;
            if (!ours && (control.IsSet(Avalonia.Controls.ToolTip.VerticalOffsetProperty)
                || Avalonia.Controls.ToolTip.GetPlacement(control) != Avalonia.Controls.PlacementMode.Pointer)) return;
            pointer = window.GetValue(PointerProperty);
            (top, bottom) = (pointer.Y - 4, pointer.Y + TipOffset(window.RenderScaling));
            past = Math.Max(0, bottom - (window.ClientSize.Height - 1));
            if (ours) return;
            control.SetCurrentValue(Avalonia.Controls.ToolTip.CustomPopupPlacementCallbackProperty, place);
            control.SetCurrentValue(Avalonia.Controls.ToolTip.PlacementProperty, Avalonia.Controls.PlacementMode.Custom);
        });
    }

    /// <summary>The rows a cursor image draws below its hot spot, in screen units, and 4 more.</summary>
    internal static double Below((int Width, int Height, int HotX, int HotY, byte[] Bgra) image, double scale)
    {
        int bottom = image.HotY - 1;
        for (int y = image.Height - 1; y >= 0 && bottom < image.HotY; y--)
            for (int x = 0; x < image.Width; x++)
                if (image.Bgra[(y * image.Width + x) * 4 + 3] > 0) { bottom = y; break; }
        return Math.Max(0, bottom - image.HotY + 1) / scale + 4;
    }

    /// <summary>The desktop's cursor size: XCURSOR_SIZE, then the size GNOME's portal gives (any desktop but KDE), KDE's
    /// kcminputrc, GTK's settings.ini, or 24.</summary>
    internal static int Size(string? xcursorSize, string? kcminputrc, string? gtk, string? desktop = null, int? portal = null)
    {
        static int? Number(string? text) => int.TryParse(text?.Trim(), out int n) && Fits(n) ? n : null;
        static bool Fits(int n) => n is >= 8 and <= 256;
        int? fromPortal = !Kde(desktop) && portal is int p && Fits(p) ? p : null;
        return Number(xcursorSize) ?? fromPortal ?? Number(Key(kcminputrc, "cursorSize")) ?? Number(Key(gtk, "gtk-cursor-theme-size")) ?? 24;
    }

    /// <summary>
    /// The desktop's pointer theme: XCURSOR_THEME, then KDE's kcminputrc on KDE; on any other desktop the theme GNOME's
    /// portal gives, which GNOME keeps only in dconf. Then kcminputrc, GTK's settings.ini, or the system's "default".
    /// </summary>
    internal static string Chosen(string? xcursorTheme, string? desktop, string? portal, string? kcminputrc, string? gtk)
    {
        if (xcursorTheme is { Length: > 0 }) return xcursorTheme;
        if (!Kde(desktop) && portal is { Length: > 0 }) return portal;
        return Value(Key(kcminputrc, "cursorTheme")) ?? Value(Key(gtk, "gtk-cursor-theme-name")) ?? "default";

        static string? Value(string? text) => text?.Trim() is { Length: > 0 } value ? value : null;
    }

    private static bool Kde(string? desktop) => desktop?.Split(':').Any(d => d.Equals("KDE", StringComparison.OrdinalIgnoreCase)) == true;

    private static string? Key(string? ini, string key) => ini?.Split('\n').Select(l => l.Trim()).Where(l => l.IndexOf('=') > 0)
        .Where(l => l[..l.IndexOf('=')].Trim() == key).Select(l => l[(l.IndexOf('=') + 1)..]).FirstOrDefault();

    private static int Size()
    {
        string config = Config();
        return Size(Environment.GetEnvironmentVariable("XCURSOR_SIZE"), Text(Path.Combine(config, "kcminputrc")), Text(Path.Combine(config, "gtk-3.0", "settings.ini")),
            Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"), _portalSize is > 0 and int size ? size : null);
    }

    // What GNOME's portal said of the pointer, once at startup (PlaceTips): null and 0 until it answers, and where there is none.
    private static volatile string? _portalTheme;
    private static volatile int _portalSize;

    private static void AskPortal() => _ = Task.Run(async () =>
    {
        try
        {
            if (Tmds.DBus.Protocol.DBusAddress.Session is not { } address) return;
            using var bus = new Tmds.DBus.Protocol.DBusConnection(address);
            await bus.ConnectAsync();
            var size = await Ask(bus, "cursor-size");
            if (size.Type == Tmds.DBus.Protocol.VariantValueType.Int32) _portalSize = size.GetInt32();
            var theme = await Ask(bus, "cursor-theme");
            if (theme.Type == Tmds.DBus.Protocol.VariantValueType.String) _portalTheme = theme.GetString();
        }
        catch (Exception e) { System.Diagnostics.Trace.WriteLine(e.Message); }   // no portal: the files decide

        // Portals older than version 2 have only Read, which wraps the answer once more.
        static async Task<Tmds.DBus.Protocol.VariantValue> Ask(Tmds.DBus.Protocol.DBusConnection bus, string key)
        {
            Tmds.DBus.Protocol.VariantValue value;
            try { value = await bus.CallMethodAsync(Read(bus, "ReadOne", key), static (m, _) => m.GetBodyReader().ReadVariantValue()); }
            catch (Tmds.DBus.Protocol.DBusErrorReplyException) { value = await bus.CallMethodAsync(Read(bus, "Read", key), static (m, _) => m.GetBodyReader().ReadVariantValue()); }
            while (value.Type == Tmds.DBus.Protocol.VariantValueType.Variant) value = value.GetVariantValue();
            return value;
        }

        static Tmds.DBus.Protocol.MessageBuffer Read(Tmds.DBus.Protocol.DBusConnection bus, string method, string key)
        {
            using var writer = bus.GetMessageWriter();
            writer.WriteMethodCallHeader("org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Settings", method, "ss");
            writer.WriteString("org.gnome.desktop.interface");
            writer.WriteString(key);
            return writer.CreateMessage();
        }
    });

    private static string Config() => Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } c ? c
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");

    private static string? Text(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>The image in an Xcursor file whose size is nearest the one asked for, as premultiplied blue, green, red
    /// and alpha bytes (the file's little-endian ARGB words), or null when the file is no cursor.</summary>
    internal static (int Width, int Height, int HotX, int HotY, byte[] Bgra)? Read(byte[] file, int size)
    {
        uint Word(int at) => at >= 0 && at + 4 <= file.Length ? BitConverter.ToUInt32(file, at) : throw new InvalidDataException();
        try
        {
            if (Word(0) != Magic) return null;
            int header = (int)Word(4), entries = (int)Word(12);
            int best = -1, distance = int.MaxValue;
            for (int i = 0; i < entries && i < 1024; i++)
            {
                int entry = header + i * 12;
                if (Word(entry) != ImageType) continue;
                int off = Math.Abs((int)Word(entry + 4) - size);
                if (off < distance) (best, distance) = ((int)Word(entry + 8), off);
            }
            if (best < 0 || Word(best + 4) != ImageType) return null;
            int width = (int)Word(best + 16), height = (int)Word(best + 20);
            if (width is <= 0 or > 256 || height is <= 0 or > 256) return null;
            int pixels = best + (int)Word(best);
            if (pixels + width * height * 4 > file.Length) return null;
            return (width, height, (int)Word(best + 24), (int)Word(best + 28), file[pixels..(pixels + width * height * 4)]);
        }
        catch (InvalidDataException) { return null; }
    }

    /// <summary>A cursor's file in a theme or what it inherits, by libXcursor's rule: folders in order, each theme's
    /// cursors folder, then its index.theme's Inherits.</summary>
    internal static string? Find(string name, string theme, IReadOnlyList<string> folders)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? Look(string at, int depth)
        {
            if (depth > 16 || !seen.Add(at)) return null;
            foreach (string folder in folders)
                if (Path.Combine(folder, at, "cursors", name) is var file && File.Exists(file)) return file;
            foreach (string folder in folders)
                if (Path.Combine(folder, at, "index.theme") is var index && File.Exists(index))
                    foreach (string line in File.ReadLines(index))
                        if (line.StartsWith("Inherits", StringComparison.Ordinal) && line.IndexOf('=') is > 0 and var eq)
                            foreach (string parent in line[(eq + 1)..].Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                                if (Look(parent, depth + 1) is { } found) return found;
            return null;
        }
        return Look(theme, 0);
    }

    // The pointer theme as Chosen picks it from this desktop's settings.
    private static string Theme()
    {
        string config = Config();
        return Chosen(Environment.GetEnvironmentVariable("XCURSOR_THEME"), Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"), _portalTheme,
            Text(Path.Combine(config, "kcminputrc")), Text(Path.Combine(config, "gtk-3.0", "settings.ini")));
    }

    // libXcursor's path: XCURSOR_PATH, or the user's icons, ~/.icons, the data folders' icons and /usr/share/pixmaps.
    private static IReadOnlyList<string> Folders()
    {
        if (Environment.GetEnvironmentVariable("XCURSOR_PATH") is { Length: > 0 } path)
            return path.Split(':', StringSplitOptions.RemoveEmptyEntries);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return [.. IconTheme.DataFolders().Take(1).Select(d => Path.Combine(d, "icons")), Path.Combine(home, ".icons"),
            .. IconTheme.DataFolders().Skip(1).Select(d => Path.Combine(d, "icons")), "/usr/share/pixmaps"];
    }
}
