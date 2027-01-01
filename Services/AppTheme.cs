using System;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace KillerScan.Services
{
    /// <summary>
    /// KillerScan's side of the family theme engine. ThemeManager.cs is the KillerUI template and
    /// is never edited here; everything particular to KillerScan comes in through its hooks:
    /// the saved settings, the Black/Orange first run, the values in Themes/App, and the tokens
    /// KillerScan's own views derive (topology nodes, Keep Alive cards, the scan panes).
    /// </summary>
    internal static class AppTheme
    {
        /// <summary>Call once before ThemeManager.Initialize or InitializeInstaller.</summary>
        internal static void Configure()
        {
            ThemeManager.GetSetting = App.GetSetting;
            ThemeManager.SetSetting = App.SetSetting;
            ThemeManager.SetDefaults(Theme.Black, dark: Accent.Orange, light: Accent.Orange, black: Accent.Orange, se98: Accent.Blue);
            ThemeManager.AppTokens = AppTokens;
            ThemeManager.AppDerivedTokens = AppDerivedTokens;
            // Trash Polka's background ink on every dialog, picker and flyout, not just the main window.
            Controls.ThemeMotif.EnableForAllWindows();
            // Dialog captions (Controls/DialogChrome.cs): the file picker's title icon comes from here.
            Controls.DialogChrome.AppName = "KillerScan";
            Controls.DialogChrome.WordmarkSplit = 6;
            Controls.DialogChrome.IconUri = new Uri("pack://application:,,,/KillerScan;component/Resources/ks-icon.ico");
            // The icon and the name in one piece (Controls/AppMark.cs).
            Controls.AppMark.Art = KillerFamily.Controls.WordmarkArt.Own;
        }

        private static string FileName(Theme theme) => theme == Theme.SE98 ? "98SE" : theme.ToString();

        // Before the family contract: KillerScan's per-theme values, then its accent values, then
        // its defaults for whatever a theme left unsaid.
        private static void AppTokens(ResourceDictionary d, Theme theme, Accent accent)
        {
            Merge(d, $"Themes/App/{FileName(theme)}.xaml", overwrite: true);
            if (ThemeManager.SupportsAccents(theme))
                Merge(d, $"Themes/App/Accents/{FileName(theme)}/{accent}.xaml", overwrite: true);
            Merge(d, "Themes/App/Defaults.xaml", overwrite: false);
            // FileNameTransform is ThemeManager's, as in KillerPDF. The -1 KillerScan set here was a
            // per-app shift to make up for its 32px bar.
        }

        // After the family contract: tokens built from family ones.
        private static void AppDerivedTokens(ResourceDictionary d, Theme theme, Accent accent)
        {
            ThemeManager.Mirror(d, "ScanContentPaneBrush", "ListPaneBrush");

            // Inactive view tabs sit straight on the window background, with no shade under the strip, and the active tab
            // is outlined by the pane border instead (KillerPDF's tab).
            ThemeManager.SetIfAbsent(d, "TabStripFadeOpacity", 0.0);
            // The title bar's icon stands in the middle of the bar. 98SE's bar sets its own (Controls/TitleBarSize.cs).
            ThemeManager.SetIfAbsent(d, "MainTitleIconMargin", new Thickness(0, 0, 7, 0));

            // Trash Polka and Exposure put artwork on every surface painting the menu brush (Controls/ThemeMotif.cs). Topology
            // nodes and the Keep Alive log are data, not menus: their own copy of the color keeps them plain and readable.
            if (d["ThemeMotif"] is true && d["MenuBackgroundBrush"] is SolidColorBrush menu)
            {
                ThemeManager.SetIfAbsent(d, "TopologyNodeBrush", Frozen(menu.Color));
                ThemeManager.SetIfAbsent(d, "WatchLogBrush", Frozen(menu.Color));
            }

            // Topology nodes take the menu surface unless a theme separates them from the pane.
            ThemeManager.Mirror(d, "TopologyNodeBrush", "MenuBackgroundBrush");
            ThemeManager.Mirror(d, "TopologyNodeBorderBrush", "MenuBorderBrush");
            ThemeManager.Mirror(d, "TopologyNodeHoverBrush", "MenuHoverBrush");
            ThemeManager.Mirror(d, "TopologyNodeTextBrush", "MenuTextBrush");
            ThemeManager.Mirror(d, "TopologyNodeHoverTextBrush", "TopologyNodeTextBrush");

            // Keep Alive: the event log on the flyout surface, and up / down / waiting in the
            // terminal palette's red and green, which are already tuned per theme.
            ThemeManager.Mirror(d, "WatchLogBrush", "MenuBackgroundBrush");
            var ansi = Terminal.TerminalPalette.AnsiFor(theme, accent);
            ThemeManager.SetIfAbsent(d, "WatchUpBrush", Frozen(ansi[2]));
            ThemeManager.SetIfAbsent(d, "WatchDownBrush", Frozen(ansi[1]));
            ThemeManager.SetIfAbsent(d, "WatchIdleBrush", Frozen(ansi[8]));

            bool flat = d["UseDialogCaption"] is true;
            // Cut rows lie right on each other. 98SE has its line between two rows, and so has a contrast theme (App.xaml.cs).
            d["TableLineBrush"] = flat ? d["PaneBorderBrush"] : Brushes.Transparent;
            if (flat)
            {
                // A card's close X on 98SE: a caption button sized from the 20px band (DialogCloseWidth/Height, 18x16) and
                // centered in it, a 2px gap inside the band's 2,2,2 inset, so 4,4 from the card corner.
                d["AboutCloseWidth"] = d["DialogCloseWidth"];
                d["AboutCloseHeight"] = d["DialogCloseHeight"];
                d["AboutCloseMargin"] = new Thickness(0, 4, 4, 0);
            }
            // A dialog's close sits inside its caption band and is centered there: on 98SE only the band's 2px right inset,
            // elsewhere a 6,6 corner slot (the 26px X centered in a 32px band with a 6px top).
            d["DialogCloseMargin"] = flat ? new Thickness(0, 0, 2, 0) : new Thickness(0, 6, 6, 0);
        }

        private static void Merge(ResourceDictionary d, string path, bool overwrite)
        {
            ResourceDictionary source;
            try { source = new ResourceDictionary { Source = new Uri($"pack://application:,,,/{path}") }; }
            catch (IOException) { return; }   // no file for this theme or accent
            foreach (object key in source.Keys)
                if (overwrite || !d.Contains(key)) d[key] = source[key];
        }

        private static SolidColorBrush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
