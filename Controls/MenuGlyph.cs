using System.Windows;
using System.Windows.Controls;
using KillerFamily.Accessibility;

namespace KillerScan.Controls
{
    internal static class MenuGlyph
    {
        internal static TextBlock Create(int codepoint)
        {
            var icon = new Glyph { Text = char.ConvertFromUtf32(codepoint) };
            icon.SetResourceReference(FrameworkElement.StyleProperty, "MenuIcon");
            return icon;
        }

        /// <summary>The theme has the Killer icons (CutIcon.cs). 98SE shows the font's.</summary>
        internal static bool Outlined =>
            Application.Current is { } app && (app.TryFindResource("CutPaper") is true || app.TryFindResource("OneColorIcons") is true);

        /// <summary>How wide an icon is, which the font drew at <paramref name="classic"/>.</summary>
        internal static double Width(double classic) => Outlined ? 20 : classic;
    }
}
