using Avalonia.Controls.Chrome;
using Avalonia.Controls.Templates;
using Avalonia.Styling;

namespace KillerFamily.Compat;

/// <summary>The shadow around the window. Windows draws one for every window and a Wayland desktop for none, so there the window brings its own.
/// Avalonia keeps the room for it out of the window's size and tells the desktop where the window itself begins. On X11 it tells the desktop
/// nothing, and the room would count as a part of the window, so there it stays as it is. A main window calls it right after it has set
/// WindowDecorations to None.</summary>
internal static class WindowShadow
{
    private const double Blur = 24, Down = 6;

    internal static void Give(Avalonia.Controls.Window window)
    {
        if (window.PlatformImpl?.GetType().Assembly.GetName().Name != "Avalonia.Wayland") return;
        window.TransparencyLevelHint = [Avalonia.Controls.WindowTransparencyLevel.Transparent];
        window.WindowDecorationsTheme = new ControlTheme(typeof(WindowDrawnDecorations))
        {
            Setters =
            {
                new Avalonia.Styling.Setter(WindowDrawnDecorations.DefaultTitleBarHeightProperty, 0.0),
                new Avalonia.Styling.Setter(WindowDrawnDecorations.DefaultFrameThicknessProperty, default(Avalonia.Thickness)),
                new Avalonia.Styling.Setter(WindowDrawnDecorations.DefaultShadowThicknessProperty, Room),
                new Avalonia.Styling.Setter(WindowDrawnDecorations.TemplateProperty, new Template()),
            },
        };
        // Without the room, the window's edge was the end of everything in it. Grain that is wider than its footer would reach into the shadow.
        window.ClipToBounds = true;
        // Not Full: with it, the desktop may put a title bar of its own on top. A window that fills the screen has no shadow.
        window.WindowDecorations = Avalonia.Controls.WindowDecorations.BorderOnly;
    }

    private static Avalonia.Thickness Room => new(Blur, Blur - Down, Blur, Blur + Down);

    private sealed class Template : IWindowDrawnDecorationsTemplate
    {
        public TemplateResult<WindowDrawnDecorationsContent> Build() => new(new WindowDrawnDecorationsContent
        {
            Underlay = new Avalonia.Controls.Border
            {
                Margin = Room, IsHitTestVisible = false,
                BoxShadow = new(new Avalonia.Media.BoxShadow { Blur = Blur, OffsetY = Down, Color = Avalonia.Media.Color.FromArgb(0x80, 0, 0, 0) }),
            },
        }, new Avalonia.Controls.NameScope());

        object? ITemplate.Build() => Build();
    }
}
