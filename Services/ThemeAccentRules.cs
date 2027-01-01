using System;

namespace KillerScan.Services
{
    /// <summary>
    /// The accent rules for each theme family, by its file name ("Dark", "98SE", "TrashPolka"): whether it takes
    /// accents, which accent its base palette bakes in, and the setting its chosen accent is saved under. The older
    /// neutral families bake Green; Trash Polka, Bruised and Delirium bake Red, Exposure Orange (rust), Sepulchre Teal and Mourning Purple (lavender), so their overlays
    /// cover the other seven, Green included.
    /// </summary>
    internal static class ThemeAccentRules
    {
        /// <summary>The families that open in the accent they bake in, whatever an app's own default is. A new theme with colors
        /// goes in here and, if it doesn't bake Green, into <see cref="BakedAccent"/>.</summary>
        internal static readonly string[] OpenInBaked = ["TrashPolka", "Exposure", "Bruised", "Mourning", "Delirium", "Sepulchre"];

        private static readonly HashSet<string> AccentFamilies = new(OpenInBaked, StringComparer.Ordinal) { "Dark", "Light", "Black", "98SE" };

        internal static bool TakesAccents(string family) => AccentFamilies.Contains(family);

        internal static string BakedAccent(string family) => family switch { "TrashPolka" or "Bruised" or "Delirium" => "Red", "Exposure" => "Orange", "Sepulchre" => "Teal", "Mourning" => "Purple", _ => "Green" };

        internal static string SettingKey(string family) => family + "Accent";

        /// <summary>The color that a theme's old name stands for, or null for any other name. Blood, Greed and Cyanotic are colors of
        /// Bruised now, and Malaise and Ectoplasm are Delirium's teal and purple (<see cref="NameOf"/>). They were themes of their own and are still saved on
        /// people's computers. Such a name is read this way each time and stays saved until something new is picked, so an older
        /// version still knows it. Its color goes before any that is saved for the theme.</summary>
        internal static string? OldColor(string? savedTheme) => savedTheme switch { "Blood" => "Red", "Greed" => "Green", "Cyanotic" => "Blue", "Malaise" => "Teal", "Ectoplasm" => "Purple", _ => null };

        /// <summary>The name of a saved theme as it is today.</summary>
        internal static string? NameOf(string? savedTheme) => savedTheme is "Malaise" or "Ectoplasm" ? "Delirium" : OldColor(savedTheme) == null ? savedTheme : "Bruised";
    }
}
