using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using KillerScan.Services;

/// <summary>A theme that stands in for the saved one (Black while a Linux desktop asks for high contrast) shows
/// without being saved, and no setting changed meanwhile puts it in the saved one's place.</summary>
internal static class StandInThemeTests
{
    internal static void Run()
    {
        var read = ThemeManager.GetSetting;
        var write = ThemeManager.SetSetting;
        var settings = new Dictionary<string, string>();
        ThemeManager.GetSetting = name => settings.TryGetValue(name, out var value) ? value : null;
        ThemeManager.SetSetting = (name, value) => settings[name] = value;
        bool grain = FilmGrain.Enabled;
        int changes = 0;
        Action count = () => changes++;
        try
        {
            ThemeManager.Apply(Theme.Light);
            string light = Background();
            ThemeManager.ThemeChanged += count;

            ThemeManager.StandIn(Theme.Black);
            Require(ThemeManager.Current == Theme.Black && Background() != light, "The stand-in theme is the one on screen.");
            Require(changes == 1, "Surfaces that redraw with the theme are told about the stand-in.");
            Saved("while a stand-in shows");

            ThemeManager.StandIn(Theme.Black);
            Require(changes == 1, "The same stand-in again changes nothing.");

            FilmGrain.Set(!grain);
            Require(ThemeManager.Current == Theme.Black, "Film Grain leaves the stand-in on screen.");
            Saved("after Film Grain changed during a stand-in");

            ThemeManager.ApplyAccent(ThemeManager.Saved, Accent.Purple);
            Require(ThemeManager.Current == Theme.Black, "An accent for the saved theme leaves the stand-in on screen.");
            Saved("after its accent changed during a stand-in");

            ThemeManager.StandIn(null);
            Require(ThemeManager.Current == Theme.Light && Background() == light, "The saved theme comes back on screen.");
            Require(ThemeManager.AccentChoiceFor(Theme.Light) == Accent.Purple, "The accent picked meanwhile is kept.");

            ThemeManager.StandIn(Theme.Black);
            ThemeManager.Apply(Theme.Bruised);
            Require(ThemeManager.Current == Theme.Bruised && settings["Theme"] == "Bruised", "A theme picked during a stand-in shows and is saved.");
        }
        finally
        {
            ThemeManager.ThemeChanged -= count;
            FilmGrain.Set(grain);
            ThemeManager.GetSetting = read;
            ThemeManager.SetSetting = write;
        }
        Console.WriteLine("PASS: stand-in theme regression suite.");

        void Saved(string when) =>
            Require(ThemeManager.Saved == Theme.Light && settings["Theme"] == "Light", "Light stays the saved theme " + when + ".");
    }

    private static string Background() => ((Brush)Application.Current.FindResource("BackgroundBrush")).ToString();

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
