using System.Runtime.CompilerServices;
using Avalonia.Controls;

namespace KillerScan.Services;

/// <summary>Keeps a closed list's text up to date. WPF shows the chosen entry's new text when the language changes;
/// Avalonia copies the text when the entry is chosen, and went on showing the old language.</summary>
internal static class SelectedText
{
    /// <summary>Call once, before the first window opens.</summary>
    internal static void Track() => ContentControl.ContentProperty.Changed.AddClassHandler<ComboBoxItem>((item, _) =>
    {
        // The entry belongs to its list from the start, also while the list was never opened.
        if (item.Parent is ComboBox list && list.SelectedItem == item) Update(list, item);
    });

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "UpdateSelectionBoxItem")]
    private static extern void Update(ComboBox list, object? item);
}
