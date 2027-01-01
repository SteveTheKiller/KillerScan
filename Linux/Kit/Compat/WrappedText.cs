using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

namespace KillerFamily.Compat;

/// <summary>Avalonia keeps the space a line wrapped at. In a text that reads from right to left that space stands at the line's
/// left end, so a line that fills its label goes up to a space's width past the right edge, and the label cuts its first letter off.
/// Such a label has room at its sides. At its top and foot it is cut as before, so one that is too low doesn't spill over what is under it.</summary>
internal static class WrappedText
{
    private static readonly ConditionalWeakTable<TextBlock, Room> Open = new();

    [ModuleInitializer]
    internal static void Watch()
    {
        TextBlock.FlowDirectionProperty.Changed.AddClassHandler<TextBlock>((text, _) => Follow(text));
        TextBlock.TextWrappingProperty.Changed.AddClassHandler<TextBlock>((text, _) => Follow(text));
    }

    private static void Follow(TextBlock text)
    {
        bool open = text.FlowDirection == FlowDirection.RightToLeft && text.TextWrapping != TextWrapping.NoWrap;
        if (open == Open.TryGetValue(text, out var room)) return;
        if (open) Open.Add(text, new Room(text));
        else { room!.Close(); Open.Remove(text); }
    }

    private sealed class Room
    {
        private readonly TextBlock _text;
        // A style's values, so that a label told otherwise keeps what it was told.
        private readonly IDisposable? _open;
        private IDisposable? _sides;

        internal Room(TextBlock text)
        {
            _text = text;
            _open = text.SetValue(Visual.ClipToBoundsProperty, false, BindingPriority.Style);
            text.PropertyChanged += Resized;
            Cut();
        }

        private void Resized(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Visual.BoundsProperty || e.Property == TextBlock.FontSizeProperty) Cut();
        }

        private void Cut()
        {
            _sides?.Dispose();
            double side = _text.FontSize;
            _sides = _text.SetValue(Visual.ClipProperty, new RectangleGeometry(new Rect(-side, 0, _text.Bounds.Width + 2 * side, _text.Bounds.Height)), BindingPriority.Style);
        }

        internal void Close()
        {
            _text.PropertyChanged -= Resized;
            _sides?.Dispose();
            _open?.Dispose();
        }
    }
}
