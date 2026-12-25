using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using KillerScan.Controls;
using KillerScan.Features.About;
using KillerScan.Models;
using KillerScan.Services;

namespace KillerScan.Shell
{
    public partial class MainWindow : Window
    {
        private static bool DemoMode => DemoData.Enabled;
        private readonly TextBlock _portableBadge = null!;
        private readonly ImageBrush _grainBrush = null!;
        private readonly string? _startupScanTarget;
        private readonly bool _startScanOnLoad;
        private bool _closeFaded;
        private readonly KillerFamily.Shell.CloseToTray? _tray;

        // XAML can only make a window that has a constructor without arguments.
        public MainWindow() : this(null) { }

        public MainWindow(string? startupScanTarget, bool startScanOnLoad = false)
        {
            _startupScanTarget = startupScanTarget;
            _startScanOnLoad = startScanOnLoad;
            InitializeComponent();
            new KillerFamily.Accessibility.OverlayFocus(this).Track(ShortcutsOverlay, AboutOverlay, WhatsNewOverlay);
            InitRailOrder();
            InitHistoryDelete();
#if NET48
            var titleFrames = System.Windows.Media.Imaging.BitmapDecoder.Create(
                new System.Uri("pack://application:,,,/Resources/ks-icon.ico"),
                System.Windows.Media.Imaging.BitmapCreateOptions.None,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames;
            TitleIcon.Source = titleFrames[0];
#else
            InitializeLinux();
#endif
            // Close to system tray (App Settings, off by default): a close hides the window and
            // leaves an icon in the notification area, so scans and Keep Alive keep running.
            // The setting is read on every close, so the box takes effect at once.
#if NET48
            if (Application.Current != null) WatchSessionEnd();     // RunningWork.cs
#endif
            if (Application.Current != null)
                _tray = KillerFamily.Shell.CloseToTray.Attach(this, "KillerScan", Loc,
                    () => App.GetSetting(KillerFamily.Shell.CloseToTray.SettingName) == "1", canExit: TrayMayExit,
                    brand: () => KillerFamily.Shell.CloseToTray.Brand(new AppIcon { Source = TitleIcon.Source }, "Killer", "Scan"));
            // Family standard: rail flyouts hug the results pane's lower-left corner. That is
            // inside the window, above the footer, and just to the right of the icon rail.
            FlyoutPlacement.UsePane(DevicesPane, RootGrid);
            FlyoutPlacement.CloseOnSecondClick(LangMenu, LangButton);   // before the button's own handler, so here and not in XAML
            LangButton.ContextMenuOpening += RailLanguage_Opening;
            _portableBadge = (TextBlock)FindName("PortableBadge")!;
            // In code, not XAML: the markup compiler drops kfc:FooterLink.Click without an error.
            // The kit's About.cs takes mouse button arguments; FooterLink's Click also comes from Enter and Space.
#if NET48
            KillerFamily.Controls.FooterLink.AddClickHandler(VersionLabel, (sender, e) =>
                VersionLabel_Click(sender, new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,
                    System.Environment.TickCount, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }));
#endif
            KillerFamily.Controls.FooterLink.AddClickHandler(_portableBadge, Install_Click);
            _grainBrush    = (ImageBrush)FindName("GrainBrush")!;

            OuiLookup.Load();
            // Demo mode keeps everything in the app-wide stores, in memory. Otherwise each
            // Location owns its own, and the first start moves existing data into Unassigned.
            if (DemoData.Enabled)
            {
                DeviceOverrides.Load();
                DeviceLogins.Load();
                DevicePreferences.Load();
                ScanHistory.Load();
                ScanProfiles.Load();
            }
            LocationService.Load(Loc("Str_Loc_Unassigned"));

            _about = new AboutController(this);

            VersionLabel.Text = $"v{AppInfo.Version}";

            InitializeWorkspace();
            InitSidebar();
            InitSidebarFades();

            RestoreWindowPlacement();                               // window size/position from previous run
            InitAppScale();                                         // AppScale.cs (restore app-wide size)
#if NET48
            InitSizeResetKey();                                     // Shortcuts.cs
#endif

            ApplyGrainTexture();                                    // WindowChrome.cs
            SourceInitialized += MainWindow_SourceInitialized;      // WindowChrome.cs
            // The tab tuck follows the monitor's scaling, known once the window is on screen and again
            // when it moves to another monitor (WorkspaceTabs.ApplyTabTuck, KillerUI TabTuck).
            Loaded += (_, _) => ApplyTabTuck();
            DpiChanged += (_, _) =>
            {
                // 98SE's page edge keeps the pens it made for the last monitor until its thickness changes.
                if (ThemeManager.Current == Services.Theme.SE98) { RaisePageBevel(false); RaisePageBevel(true); }
                ApplyTabTuck();
            };

            Loaded += (_, _) =>
            {
                if (App.IsPortable() && !DemoMode)
                    _portableBadge.Visibility = Visibility.Visible;
                UpdateThemeSwatchSelection();                       // Theme.cs
                UpdateAccentStrip(animate: false);                  // Theme.cs
                ApplyFlatChrome();                                  // Theme.cs (98SE drops the shadow)
                FadeInContent();                                    // WindowChrome.cs
                if (LocationService.LoadError != null)
                    Dispatcher.BeginInvoke(new Action(OfferLocationRecovery),  // History.cs
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                if (ShellLocation.History.LoadError != null)
                    Dispatcher.BeginInvoke(new Action(OfferHistoryRecovery),   // History.cs
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                if (_startScanOnLoad && !DemoMode)
                    Dispatcher.BeginInvoke(new Action(() => ActiveScan?.Scan()),
                        System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                // Once after an update, the new version's changelog (Shell/WhatsNew.cs). Queued at
                // the recovery offers' priority, after them, so it never lands ahead of one.
                Dispatcher.BeginInvoke(new Action(ShowWhatsNewAfterUpdate),
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                // After the first paint, so an update offer never lands before the window (About.cs).
                Dispatcher.BeginInvoke(new Action(_about.CheckOnStartup),
                    System.Windows.Threading.DispatcherPriority.Background);
            };
        }

        private NetworkDevice? GetSelectedDevice() => ActiveScan?.SelectedDevice;

        // Services moved from the icon rail to the workspace toolbar, so the selected view is
        // lit by UpdateWorkspaceNavigation along with Scan, Topology, Keep Alive, and Terminal.
        private void UpdateWorkspaceRail()
        {
            UpdateWorkspaceNavigation();
        }

        private void ServicesButton_Click(object sender, RoutedEventArgs e)
        {
            var scan = _scanWorkspace;
            if (scan == null) return;
            ShowScanView(ActiveScan != null && scan.View == "services" ? "devices" : "services");
        }

        private void TopologyButton_Click(object sender, RoutedEventArgs e)
        {
            var scan = _scanWorkspace;
            if (scan == null) return;
            ShowScanView(ActiveScan != null && scan.View == "topology" ? "devices" : "topology");
        }

#if NET48
        // Portable-mode install button
        private void Install_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new ConfirmDialog(Loc("Str_Install_HeadUser"),
                Loc("Str_Install_BulletShortcut") + "\n" + Loc("Str_Install_BulletArp"),
                Loc("Str_Btn_Install"), Loc("Str_Btn_Cancel"),
                check2Label: Loc("Str_Install_AllUsers"), check2Note: Loc("Str_Install_AllUsersNote")) { Owner = this };
            // Already installed machine-wide (by an admin, winget, choco or an RMM)? Then the only
            // sane move is to update that copy in place, so the all-users box is ticked and locked.
            if (App.MachineInstallExists())
                dlg.LockCheck2(Loc("Str_Install_AlreadyAllUsers"));
            dlg.Check2.Checked += (_, _) => dlg.HeadingText.Text = Loc("Str_Install_HeadAll");
            dlg.Check2.Unchecked += (_, _) => dlg.HeadingText.Text = Loc("Str_Install_HeadUser");
            if (dlg.Check2Checked) dlg.HeadingText.Text = Loc("Str_Install_HeadAll");
            dlg.ShowDialog();
            if (!dlg.Confirmed) return;
            // Installing closes this copy and opens the installed one.
            if (!AllowsShutdown(forUpdate: false)) return;          // RunningWork.cs

            // An all-users install can still be refused at the UAC prompt; only hide the badge
            // once the install actually happened, otherwise the app keeps running as portable.
            try
            {
                if (!App.InstallAndRelaunch(wantDesktop: true, allUsers: dlg.Check2Checked))
                {
                    SayStatus(Loc("Str_St_InstallCanceled"));
                    return;
                }
                _portableBadge.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                ConfirmDialog.ShowNotice(string.Format(Loc("Str_Install_Failed"), ex.Message), this);
            }
        }

#endif

        // ============================================================
        // Window placement persistence ("WindowPlacement" = left,top,w,h,max).
        // A maximized (or minimized) close saves RestoreBounds, so the
        // pre-maximize size comes back. Restore sanity-checks that the saved
        // rect still lands on the current virtual desktop (monitors change).
        // ============================================================

        private void SaveWindowPlacement()
        {
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                bool max = WindowState == WindowState.Maximized;
                Rect r = WindowState == WindowState.Normal
                    ? new Rect(Left, Top, Width, Height)
                    : RestoreBounds;
                if (r.IsEmpty || r.Width < 1 || r.Height < 1 ||
                    double.IsNaN(r.X) || double.IsNaN(r.Y)) return;
                App.SetSetting("WindowPlacement", string.Join(",",
                    r.X.ToString("0.##", inv), r.Y.ToString("0.##", inv),
                    r.Width.ToString("0.##", inv), r.Height.ToString("0.##", inv),
                    max ? "1" : "0"));
            }
            catch { /* best-effort */ }
        }

        private void RestoreWindowPlacement()
        {
            string? s = App.GetSetting("WindowPlacement");
            if (string.IsNullOrWhiteSpace(s)) return;
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                string[] f = s!.Split(',');
                if (f.Length != 5) return;
                if (!double.TryParse(f[0], System.Globalization.NumberStyles.Float, inv, out double left) ||
                    !double.TryParse(f[1], System.Globalization.NumberStyles.Float, inv, out double top)  ||
                    !double.TryParse(f[2], System.Globalization.NumberStyles.Float, inv, out double w)    ||
                    !double.TryParse(f[3], System.Globalization.NumberStyles.Float, inv, out double h))
                    return;
                w = Math.Max(MinWidth, w);
                h = Math.Max(MinHeight, h);

                // Keep at least a grabbable sliver of the title bar on-screen.
                double vl = SystemParameters.VirtualScreenLeft;
                double vt = SystemParameters.VirtualScreenTop;
                double vr = vl + SystemParameters.VirtualScreenWidth;
                double vb = vt + SystemParameters.VirtualScreenHeight;
                if (left + w < vl + 40 || left > vr - 40 || top < vt - 8 || top > vb - 40) return;

                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left; Top = top; Width = w; Height = h;
                if (f[4] == "1") WindowState = WindowState.Maximized;
            }
            catch { /* best-effort */ }
        }

        protected override void OnClosed(EventArgs e)
        {
            SaveWindowPlacement();
            DisposeWorkspace();
            base.OnClosed(e);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (QuestionHoldsClose(e)) return;   // Shell/RunningWork.cs
            // Ahead of the fade, so a hide to the tray brings the window back exactly as it was.
#if NET48
            if (_tray?.HideInstead(e) == true) return;
#else
            if (_tray?.KeepRunning(e) == true) return;
#endif
            if (AsksBeforeClosing(e)) return;
            // The fade cancels this close for its own later one, and a Linux session takes a canceled close as a refusal to sign out.
            if (!AppIsEnding(e) && Anim.FadeOutAndClose(this, ref _closeFaded))
            {
                e.Cancel = true;
                return;
            }
            base.OnClosing(e);
        }
    }
}
