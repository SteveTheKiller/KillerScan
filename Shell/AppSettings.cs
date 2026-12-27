using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using KillerScan.Controls;
using KillerScan.Features.About;

namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        // The About card's settings boxes moved to App Settings. The family About and What's new code
        // (About.cs, WhatsNew.cs) still writes to these two boxes by their old names, so they stay
        // here as plain controls that are never shown. The window's boxes bind to them, which keeps
        // the family code unchanged and both places in step.
        private readonly CheckBox AboutStartupUpdateCheck = new();
        private readonly CheckBox AboutWhatsNewCheck = new();

        private bool _appSettingsOpen;

        private void SettingsButton_Click(object sender, RoutedEventArgs e) => ShowAppSettings();

        /// <summary>Opens App Settings (Ctrl+, or the rail's gear). One overlay or window at a time,
        /// so the F1 overlay and the About card step aside first. A second press while it is open
        /// does nothing here; the window closes itself on Ctrl+,.</summary>
        internal void ShowAppSettings()
        {
            if (_appSettingsOpen) return;
            _appSettingsOpen = true;
            try
            {
                if (ShortcutsOverlay.Visibility == Visibility.Visible) HideShortcuts();
                if (AboutOverlay.Visibility == Visibility.Visible) FadeOverlayOut(AboutOverlay);

                AboutStartupUpdateCheck.IsChecked = AboutController.StartupCheckEnabled;
                SyncWhatsNewChecks();

                var dialog = new AppSettingsDialog { Owner = this };
                Mirror(dialog.StartupUpdateCheckBox, AboutStartupUpdateCheck);
                Mirror(dialog.WhatsNewBox, AboutWhatsNewCheck);
                dialog.StartupUpdateCheckBox.Click += AboutStartupUpdateCheck_Click;
                dialog.WhatsNewBox.Click += AboutWhatsNewCheck_Click;
                dialog.DbUpdateButton.Click += AboutDbUpdate_Click;
                // Read on every close (MainWindow's CloseToTray), so the click takes effect at once.
                dialog.CloseToTrayBox.IsChecked = App.GetSetting(KillerFamily.Shell.CloseToTray.SettingName) == "1";
                dialog.CloseToTrayBox.Click += (_, _) => App.SetSetting(KillerFamily.Shell.CloseToTray.SettingName,
                    dialog.CloseToTrayBox.IsChecked == true ? "1" : "0");
#if !NET48
                // Not every Linux desktop has a tray, and without one the window always closes.
                if (!KillerFamily.Shell.CloseToTray.Available) dialog.CloseToTrayBox.Visibility = Visibility.Collapsed;
#endif
                dialog.AnimationsBox.IsChecked = AnimationSwitch.On;
                dialog.AnimationsBox.Click += (_, _) => AnimationSwitch.On = dialog.AnimationsBox.IsChecked == true;
                // Read when the next scan starts (ScanWorkspace Scanning.cs); blank means "public".
                dialog.SnmpCommunityBox.Text = App.GetSetting(ScanWorkspace.SnmpCommunitySetting) is { Length: > 0 } community ? community : "public";
                dialog.SnmpCommunityBox.TextChanged += (_, _) =>
                    App.SetSetting(ScanWorkspace.SnmpCommunitySetting, dialog.SnmpCommunityBox.Text.Trim());
                _openSettings = dialog;
                _about.ShowVendorDb();
                ShowVendorDbRows();
                dialog.ShowDialog();
            }
            finally
            {
                _openSettings = null;
                _appSettingsOpen = false;
            }
        }

        /// <summary>Binds a window box to the hidden box the family code reads, both ways, so a click
        /// updates the hidden box before its click handler saves the value.</summary>
        private static void Mirror(CheckBox shown, CheckBox source)
            => shown.SetBinding(ToggleButton.IsCheckedProperty,
                new Binding(nameof(CheckBox.IsChecked)) { Source = source, Mode = BindingMode.TwoWay });
    }
}
