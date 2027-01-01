using System;
using System.Collections.Generic;
using KillerScan.Services;

/// <summary>Blood, Greed and Cyanotic are the red, the green and the blue of Bruised since 2.1.0. Whoever has one saved keeps
/// that color, and the saved name stays as it is until they pick something else. The same file runs on Linux.</summary>
internal static class BruisedSettingsTests
{
    internal static void Run()
    {
        var read = ThemeManager.GetSetting;
        var write = ThemeManager.SetSetting;
        try
        {
            var bruised = (Theme)Enum.Parse(typeof(Theme), "Bruised");
            foreach (var (old, color) in new[] { ("Blood", Accent.Red), ("Greed", Accent.Green), ("Cyanotic", Accent.Blue) })
            {
                var saved = Start(("Theme", old), ("DarkAccent", "Teal"));
                Shows(bruised, color, $"a saved {old}");
                Require(saved.Count == 2 && saved["Theme"] == old, $"Opening the app writes nothing over a saved {old}.");

                Start(("Theme", old), ("BruisedAccent", "Yellow"));
                Shows(bruised, color, $"a saved {old} beside another saved color");

                saved = Start(("Theme", old));
                ThemeManager.ApplyAccent(bruised, Accent.Purple);
                Again(saved);
                Shows(bruised, Accent.Purple, $"another color picked over a saved {old}, after a restart");

                saved = Start(("Theme", old), ("DarkAccent", "Teal"));
                ThemeManager.Apply(Theme.Dark);
                Again(saved);
                Shows(Theme.Dark, Accent.Teal, $"Dark picked over a saved {old}, after a restart");
                ThemeManager.Apply(bruised);
                Shows(bruised, color, $"Bruised picked again by someone who had {old}");
                Again(saved);
                Shows(bruised, color, $"Bruised picked again by someone who had {old}, after a restart");

                ThemeManager.ApplyAccent(bruised, Accent.Magenta);
                Require(saved["DarkAccent"] == "Teal", "A color of Bruised leaves Dark's alone.");
            }
            Start(("Theme", "Bruised"));
            Shows(bruised, Accent.Red, "Bruised without a saved color");

            // Sepulchre has colors since 2.1.0, and was teal before.
            var old98 = Start(("Theme", "Sepulchre"), ("DarkAccent", "Magenta"));
            Shows(Theme.Sepulchre, Accent.Teal, "a saved Sepulchre");
            Require(old98.Count == 2, "Opening the app writes nothing over a saved Sepulchre.");
            Require(ThemeManager.SupportsAccents(Theme.Sepulchre), "Sepulchre offers its colors.");
            ThemeManager.ApplyAccent(Theme.Sepulchre, Accent.Yellow);
            Again(old98);
            Shows(Theme.Sepulchre, Accent.Yellow, "a color picked for Sepulchre, after a restart");
            Require(old98["DarkAccent"] == "Magenta" && !old98.ContainsKey("BruisedAccent"), "A color of Sepulchre leaves the other themes' alone.");

            // So has Mourning, which opens in lavender.
            var mourned = Start(("Theme", "Mourning"), ("SepulchreAccent", "Yellow"));
            Shows(Theme.Mourning, Accent.Purple, "a saved Mourning");
            Require(mourned.Count == 2, "Opening the app writes nothing over a saved Mourning.");
            ThemeManager.ApplyAccent(Theme.Mourning, Accent.Green);
            Again(mourned);
            Shows(Theme.Mourning, Accent.Green, "a color picked for Mourning, after a restart");
            Require(mourned["SepulchreAccent"] == "Yellow", "A color of Mourning leaves Sepulchre's alone.");
        }
        finally
        {
            ThemeManager.GetSetting = read;
            ThemeManager.SetSetting = write;
        }
        Console.WriteLine("PASS: a saved Blood, Greed or Cyanotic opens as Bruised in its own color, and Sepulchre stays teal and Mourning purple until a color is picked.");

        static Dictionary<string, string> Start(params (string Name, string Value)[] settings)
        {
            var saved = new Dictionary<string, string>();
            foreach (var (name, value) in settings) saved[name] = value;
            Again(saved);
            return saved;
        }

        // The app keeps its choices in memory, so a start with other ones comes first.
        static void Again(Dictionary<string, string> saved)
        {
            Use(new Dictionary<string, string> { ["Theme"] = "Bruised", ["BruisedAccent"] = "Red", ["DarkAccent"] = "Orange" });
            Use(saved);

            static void Use(Dictionary<string, string> settings)
            {
                ThemeManager.GetSetting = name => settings.TryGetValue(name, out var value) ? value : null;
                ThemeManager.SetSetting = (name, value) => settings[name] = value;
                ThemeManager.Initialize();
            }
        }

        static void Shows(Theme theme, Accent accent, string when) =>
            Require(ThemeManager.Current == theme && ThemeManager.AccentChoiceFor(theme) == accent,
                $"{when} shows {theme} in {accent}, not {ThemeManager.Current} in {ThemeManager.AccentChoiceFor(ThemeManager.Current)}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
