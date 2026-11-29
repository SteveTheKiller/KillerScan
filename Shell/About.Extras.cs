using System.Windows;
using KillerScan.Features.About;

namespace KillerScan.Shell
{
    /// <summary>
    /// APP-OWNED: KillerScan's additions beside the shared About core (Shell/About.cs): the vendor
    /// database rows App Settings shows, and the frame dimmer behind both overlays.
    /// Kept out of the kit drift check (KillerHarness family/kit-owned.json).
    /// </summary>
    public partial class MainWindow : IAboutVendorDb
    {
        // The vendor-database rows live in App Settings, which can close while a refresh is still
        // running. The last values are kept here and shown in whichever App Settings is open, so a
        // reopened window picks the refresh up where it is.
        private string _dbInfo = "", _dbStatus = "";
        private bool _dbUpdateEnabled = true;
        private Controls.AppSettingsDialog? _openSettings;

        string IAboutVendorDb.DbInfo        { set { _dbInfo = value; ShowVendorDbRows(); } }
        string IAboutVendorDb.DbStatus      { set { _dbStatus = value; ShowVendorDbRows(); } }
        bool IAboutVendorDb.DbUpdateEnabled { set { _dbUpdateEnabled = value; ShowVendorDbRows(); } }

        private void ShowVendorDbRows()
        {
            if (_openSettings is not { } dialog) return;
            dialog.DbInfoBlock.Text = _dbInfo;
            dialog.DbStatusBlock.Text = _dbStatus;
            dialog.DbUpdateButton.IsEnabled = _dbUpdateEnabled;
        }

        private void AboutDbUpdate_Click(object sender, RoutedEventArgs e) => _about.UpdateVendorDb();

        // The dim backdrop behind the About, shortcuts and What's new overlays stays up while any shows.
        partial void OnOverlayShowing(UIElement overlay) => FrameDimmer.Visibility = Visibility.Visible;

        partial void OnOverlayHidden(UIElement overlay)
        {
            if (ShortcutsOverlay.Visibility != Visibility.Visible && AboutOverlay.Visibility != Visibility.Visible
                && WhatsNewOverlay.Visibility != Visibility.Visible)
                FrameDimmer.Visibility = Visibility.Collapsed;
        }

        // Demo and screenshot runs never show the What's new card, and record nothing.
        partial void SkipWhatsNew(ref bool skip) => skip |= DemoMode;

        // One overlay at a time: the shortcuts overlay steps aside for the What's new card.
        partial void ShowingWhatsNew()
        {
            if (ShortcutsOverlay.Visibility == Visibility.Visible) FadeOverlayOut(ShortcutsOverlay);
            if (!_whatsNewClipFollowsTheme)
            {
                // The clip is a local value cut to one theme's corner, so a theme change cuts it again.
                _whatsNewClipFollowsTheme = true;
                Services.ThemeManager.ThemeChanged += () => Dispatcher.BeginInvoke(new System.Action(() => { SpaceWhatsNewNotes(); ClipWhatsNewNotes(); }),
                    System.Windows.Threading.DispatcherPriority.Background);
            }
            SpaceWhatsNewNotes();
            ClipWhatsNewNotes();
        }

        private bool _whatsNewClipFollowsTheme;

        /// <summary>KillerPDF's header: it copies the title bar, whose 27px icon sits 4px down and hangs
        /// past the 29px bar into the toolbar. The card has no toolbar, so the notes pane drops to leave
        /// the same gap under the icon as over it. 98SE names the card in its caption band, so the row
        /// under it drops the icon and wordmark and the pane needs no drop.</summary>
        private void SpaceWhatsNewNotes()
        {
            bool flat = Services.ThemeManager.Current == Services.Theme.SE98;
            WhatsNewLogo.Visibility = flat ? Visibility.Collapsed : Visibility.Visible;
            double top = 0;
            if (!flat)
            {
                double bar = TryFindResource("TitleBarHeight") is double b ? b : 29;
                const double icon = 27; // TitleIcon's size outside 98SE (Theme.cs ApplyFlatChrome)
                double shift = TryFindResource("TitleLogoTransform") is System.Windows.Media.TranslateTransform t ? t.Y : 0;
                double above = (bar - icon) / 2 + shift;
                top = System.Math.Max(0, System.Math.Round(above + icon + above - bar));
            }
            WhatsNewNotes.Margin = new Thickness(4, top, 4, 4);
            // The choice and Got it center on the whole band down to the notes, not on the bar alone.
            WhatsNewActions.Margin = new Thickness(0, 0, 0, -top);
        }

        private void WhatsNewNotesClip_SizeChanged(object sender, SizeChangedEventArgs e) => ClipWhatsNewNotes();

        /// <summary>A Border's CornerRadius never clips its children, and the notes' ScrollViewer
        /// clips square, so lines scrolling under the top and bottom edges painted over the rounded
        /// corners. The clip follows the pane's inner edge: the theme's corner less the 1px border.</summary>
        private void ClipWhatsNewNotes()
        {
            double width = WhatsNewNotesClip.ActualWidth, height = WhatsNewNotesClip.ActualHeight;
            if (width <= 0 || height <= 0) return;
            double corner = TryFindResource("ControlCornerRadius") is CornerRadius r ? r.TopLeft : 0;
            double radius = System.Math.Max(0, corner - 1);
            WhatsNewNotesClip.Clip = new System.Windows.Media.RectangleGeometry(new Rect(0, 0, width, height), radius, radius);
        }
    }
}
