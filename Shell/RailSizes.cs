#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using KillerScan.Services;

namespace KillerScan.Shell
{
    internal enum RailSize { Small, Medium, Large }

    /// <summary>
    /// The icon rail's three sizes, chosen from the rail's right-click menu and saved with the app's settings. Medium is
    /// the family's rail, and the only one a theme or Controls.xaml knows. Small is the rail before it grew.
    /// <para>In an app: call Init() once the theme is loaded, before the window is built, and put Tiles(Loc) on the rail's
    /// card. The style RailButton follows by itself. A text glyph such as the "?" takes its FontSize from
    /// RailTextGlyphSize, and the rail's column takes RailColumnWidth, or RailSizes.Width in code, again on Changed. What
    /// the app saves or measures with the rail in it has to count with that width too.</para>
    /// <para>Alt+Shift+Plus, Minus and 0 choose it from the keyboard: call HandleKey beside the app size keys, for the window
    /// and for the rail's card. An app with the kit's shortcut list gets the row and the call from FamilyKeys.RailSize, and one
    /// with a table of its own lists Keys under Str_KS_RailSize.</para>
    /// </summary>
    internal static class RailSizes
    {
        private const string SettingKey = "RailSize";
        /// <summary>The three keys as a shortcut list shows them.</summary>
        internal const string Keys = Chord + "Plus / Minus / 0";
        private const string Chord = "Alt+Shift+";
        /// <summary>What the rail is wider than its buttons. 98SE's is not, which its RailColumnWidth says.</summary>
        private const double Around = 4;

        private static bool _follows;

        internal static RailSize Current { get; private set; } = RailSize.Medium;

        /// <summary>Another size was chosen, and the resources have it already.</summary>
        internal static event Action? Changed;

        /// <summary>Small is 20 with the font's icons, which 98SE has, and 24 with the Killer icons, whose smallest size is 20.</summary>
        internal static double Button => Current switch { RailSize.Small => OwnIcons ? 24 : 20, RailSize.Large => 36, _ => 28 };
        private static bool OwnIcons => Application.Current is { } app && (app.TryFindResource("CutPaper") is true || app.TryFindResource("OneColorIcons") is true);
        /// <summary>The rail's width where the app doesn't take it from RailColumnWidth, in the app's own units.</summary>
        internal static double Width => Button + Around;
        private static double Glyph => Current switch { RailSize.Small => 16, RailSize.Large => 28, _ => 20 };
        private static double TextGlyph => Glyph + 2;
        private static double Icon => Current switch { RailSize.Small => 20, RailSize.Large => 32, _ => 24 };
        private static double _button = 28;

        /// <summary>Takes the saved size.</summary>
        internal static void Init()
        {
            Current = ThemeManager.GetSetting(SettingKey) switch { "Small" => RailSize.Small, "Large" => RailSize.Large, _ => RailSize.Medium };
            if (!_follows) ThemeManager.ThemeChanged += () =>   // the next theme can have another RailColumnWidth, and another Small
            {
                double before = _button;
                Apply();
                if (_button != before) Changed?.Invoke();
            };
            _follows = true;
            Apply();
        }

        internal static void Choose(RailSize size)
        {
            if (size == Current) return;
            Current = size;
            ThemeManager.SetSetting(SettingKey, size.ToString());
            Apply();
            Changed?.Invoke();
        }

        /// <summary>Answers Alt+Shift+Plus, Minus and 0: one size larger, one smaller, and Medium. True when the key was one of them,
        /// also at the last size, so that it never does anything else. A held key is one step.</summary>
        internal static bool HandleKey(KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if ((SizeFor(key, Keyboard.Modifiers) ?? (IsPadZero(key) ? RailSize.Medium : null)) is not { } size) return false;
            if (!e.IsRepeat) Choose(size);
            return e.Handled = true;
        }

        /// <summary>The size a key asks for, or null when it isn't one of the three.</summary>
        internal static RailSize? SizeFor(Key key, ModifierKeys modifiers) => modifiers != (ModifierKeys.Alt | ModifierKeys.Shift) ? null : key switch
        {
            Key.OemPlus or Key.Add => Current == RailSize.Small ? RailSize.Medium : RailSize.Large,
            Key.OemMinus or Key.Subtract => Current == RailSize.Large ? RailSize.Medium : RailSize.Small,
            Key.D0 or Key.NumPad0 or Key.Insert => RailSize.Medium,   // Shift turns the number pad's 0 into Insert
            _ => null,
        };

        // With Num Lock on, Windows also lets go of Shift for that key, so what arrives is Alt+Insert. The Insert key itself
        // has the bit for an extended key, and the number pad's doesn't.
        private static bool IsPadZero(Key key)
        {
#if NET48 || WINDOWS
            return key == Key.Insert && Keyboard.Modifiers == ModifierKeys.Alt && Keyboard.IsKeyToggled(Key.NumLock)
                && (System.Windows.Interop.ComponentDispatcher.CurrentKeyboardMessage.lParam.ToInt64() >> 24 & 1) == 0;
#else
            return false;
#endif
        }

        /// <summary>The three as tiles for the rail's card, the current one marked. loc is the app's own lookup.</summary>
        internal static IEnumerable<KillerFamily.Controls.CardTile> Tiles(Func<string, string> loc) =>
            new[] { (RailSize.Small, "\uE80A", "Minus"), (RailSize.Medium, "\uE8A9", "0"), (RailSize.Large, "\uF0E2", "Plus") }.Select(one =>
                new KillerFamily.Controls.CardTile(one.Item2, loc("Str_Rail_" + one.Item1), Chord + one.Item3, () => Choose(one.Item1)) { Checked = one.Item1 == Current });

        // The app's own resources win over the theme's and those of Controls.xaml, which have Medium's. Without an entry
        // here those show, so Medium is exactly the rail of an app that never asks.
        private static void Apply()
        {
            if (Application.Current is not { } app) return;
            foreach (string key in new[] { "RailButtonSize", "RailIconSize", "RailGlyphSize", "RailTextGlyphSize", "RailColumnWidth" }) app.Resources.Remove(key);
            _button = Button;
            if (Current == RailSize.Medium) return;
            double medium = app.TryFindResource("RailColumnWidth") is GridLength theme ? theme.Value : 28 + Around;
            app.Resources["RailButtonSize"] = Button;
            app.Resources["RailIconSize"] = Icon;
            app.Resources["RailGlyphSize"] = Glyph;
            app.Resources["RailTextGlyphSize"] = TextGlyph;
            app.Resources["RailColumnWidth"] = new GridLength(medium - 28 + Button);
        }
    }
}
