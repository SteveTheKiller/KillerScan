using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The Animations box in App Settings, in the real app: on by default, saved, and followed at once by the sidebar, a new
/// theme, dialogs, menus and the Location bar. Windows' own animation setting has no say in it. Set KS_SURFACE_SHOTS to
/// keep pictures of App Settings and of a change of theme halfway.
/// </summary>
internal static class AnimationsTests
{
    private static readonly string? Shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");

    internal static void Run(MainWindow window)
    {
        var page = (FrameworkElement)window.Content;
        var sidebar = (ColumnDefinition)window.FindName("SidebarCol");
        var toggle = (ButtonBase)window.FindName("SidebarToggleBtn");
        var themes = ((Panel)window.FindName("ThemeRadios")).Children.OfType<RadioButton>().ToList();
        var workspace = (ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
        var bar = (Border)workspace.FindName("LocationSuggestion");

        Require(Anim.Enabled, "Animations are on until someone turns them off, also where Windows has its own off.");
        Anim.Speed = 0.2;   // so a frame that comes late on a busy PC can't skip a whole slide
        foreach (bool on in new[] { true, false, true })
        {
            string state = on ? "With animations on, " : "With animations off, ";
            if (Anim.Enabled != on)
            {
                Settings(window, dialog => { Press(dialog.AnimationsBox); });
                Require(Anim.Enabled == on && App.GetSetting("Animations") == (on ? "1" : "0"), $"The box turns animations {(on ? "on" : "off")} at once and saves it.");
            }

            for (int i = 0; i < 2; i++)
            {
                Press(toggle);
                var widths = new List<double>();
                // One width per drawn frame, from the second on: the first is drawn before the new width is laid out.
                EventHandler frame = (_, _) => widths.Add(sidebar.ActualWidth);
                System.Windows.Media.CompositionTarget.Rendering += frame;
                RealAppHost.Pump(1400);
                System.Windows.Media.CompositionTarget.Rendering -= frame;
                widths.RemoveAt(0);
                double end = widths.Last();
                Require(widths.Any(w => Math.Abs(w - end) > 2) == on, state + (on ? "the sidebar slides" : "the sidebar is at its new width at once")
                    + $" (it went {string.Join(", ", widths.Select(w => w.ToString("0")))}).");
            }

            foreach (string theme in new[] { "Light", "Black" })
            {
                themes.Single(r => (string)r.Tag == theme).IsChecked = true;
                bool fading = AdornerLayer.GetAdornerLayer(page)?.GetAdorners(page) is { Length: > 0 };
                Require(ThemeManager.Current.ToString() == theme && fading == on, state + (on ? "one theme fades into the next." : "a new theme shows at once."));
                if (Shots != null && on) RealAppHost.Pump(150);
                if (Shots != null && on) RealAppHost.Save(RealAppHost.Capture(window), Shots, "fading-to-" + theme);
                RealAppHost.Pump(2000);
                Require(AdornerLayer.GetAdornerLayer(page)?.GetAdorners(page) is null, state + "nothing stays on top of the window after a new theme.");
            }

            Require(Settings(window, _ => { }) == on, state + (on ? "App Settings fades out." : "App Settings closes at once."));
            Require(Application.Current.Resources["PopupFade"] is PopupAnimation popup && popup == (on ? PopupAnimation.Fade : PopupAnimation.None),
                state + (on ? "drop-downs fade in." : "drop-downs are there at once."));

            workspace.ShowSuggestionBar(true);
            RealAppHost.Pump(20);
            Require(bar.IsVisible && bar.Opacity < 1 == on, state + (on ? "the Location bar fades in." : "the Location bar is there at once."));
            RealAppHost.Pump(1200);
            Require(bar.Opacity == 1, state + "the Location bar ends up solid.");
            workspace.ShowSuggestionBar(false);
            Require(bar.IsVisible == on, state + (on ? "the Location bar fades out." : "the Location bar goes at once."));
            RealAppHost.Pump(1200);
            Require(!bar.IsVisible, state + "the Location bar is gone.");
            // Offered again while it fades out: it stays.
            workspace.ShowSuggestionBar(true); workspace.ShowSuggestionBar(false); workspace.ShowSuggestionBar(true);
            RealAppHost.Pump(1300);
            Require(bar.IsVisible && bar.Opacity == 1, state + "a bar that comes back during its fade stays.");
            workspace.ShowSuggestionBar(false);
            RealAppHost.Pump(1200);
        }
        Console.WriteLine("PASS: the Animations box and everything that follows it.");
    }

    /// <summary>Opens App Settings from its shortcut and closes it again. True when it was still there right after Close.</summary>
    private static bool Settings(MainWindow window, Action<AppSettingsDialog> act)
    {
        bool stayed = false;
        AppDoors.Dialog<AppSettingsDialog>(() => AppDoors.Key(window, Key.OemComma, ModifierKeys.Control), dialog =>
        {
            Require(dialog.AnimationsBox.IsChecked == Anim.Enabled, "The box shows how it is.");
            if (Shots != null) RealAppHost.Save(RealAppHost.Capture(dialog), Shots, "settings-" + ThemeManager.Current);
            act(dialog);
            dialog.Close();
            stayed = dialog.IsVisible;
        });
        return stayed;
    }

    private static void Press(ButtonBase button) =>
        typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(button, null);

    private static void Require(bool right, string what)
    {
        if (!right) throw new InvalidOperationException(what);
    }
}
