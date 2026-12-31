using System.ComponentModel;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Models;
using KillerScan.Services;

namespace KillerScan.Controls
{
    public sealed class ScanDeviceActionEventArgs(NetworkDevice device, string action, bool beside, int? servicePort = null) : EventArgs
    {
        public NetworkDevice Device { get; } = device;
        public string Action { get; } = action;
        public bool Beside { get; } = beside;
        public int? ServicePort { get; } = servicePort;
    }

    public partial class ScanWorkspace : UserControl, IDisposable
    {
        private readonly ScanSession _active;
        private ICollectionView? _filteredView;
        private bool _disposed;
        private bool _runDeepAfterScan;
        /// <summary>The target the deep-after flag was loaded with; a scan of any other target does not inherit it.</summary>
        private string _deepAfterTarget = string.Empty;
        private readonly TextBlock StatusText = new();
        private readonly TextBlock PaneTitle = new();
        private readonly ProgressBar ScanProgress = new() { Visibility = Visibility.Collapsed };
        private readonly Button TopologyButton = new();
        private readonly Button ServicesButton = new();
        public event EventHandler<ScanDeviceActionEventArgs>? DeviceAction;
        public event EventHandler? StateChanged;

        /// <summary>Raised once a finished scan has been written to the history store.</summary>
        public event EventHandler? HistoryRecorded;
        internal ScanSession Session => _active;
        internal ScanOptions Options => _active.Options;
        public NetworkDevice? SelectedDevice => GetSelectedDevice();
        // An empty box or line has no text at all on Linux.
        public string Targets { get => SubnetInput.Text ?? string.Empty; set => SubnetInput.Text = value; }
        public bool IsScanning => _active.IsScanning || _rescanCts != null;

        /// <summary>Set when a scan runs to completion, cleared when one starts or is stopped.</summary>
        private bool _scanCompleted;

        /// <summary>
        /// What the status light shows. Deep scanning outranks scanning, because a deep pass runs
        /// after a normal one and is the thing actually happening.
        /// </summary>
        public ScanIndicator Indicator =>
            _rescanCts != null ? ScanIndicator.Deep
            : _active.IsScanning ? ScanIndicator.Scanning
            : _scanCompleted ? ScanIndicator.Complete
            : ScanIndicator.Idle;
        public string View => _showTopology ? "topology" : _showServices ? "services" : "devices";
        public string Status => StatusText.Text ?? string.Empty;
        /// <summary>The devices from the last scan, for the shell's status tooltip.</summary>
        internal IReadOnlyList<NetworkDevice> ScannedDevices => _active.Devices;
        public double Progress => ScanProgress.Value;
        public bool IsProgressVisible => ScanProgress.Visibility == Visibility.Visible;
        // XAML can only make a control that has a constructor without arguments.
        public ScanWorkspace() : this("") { }

        public ScanWorkspace(string initialTarget, bool demo = false)
            : this(initialTarget, demo, new NetworkScanner()) { }

        internal ScanWorkspace(string initialTarget, bool demo, NetworkScanner scanner)
        {
            DemoMode = demo;
            InitializeLocation();
            InitializeComponent();
            StatusDescriptor.AddValueChanged(StatusText, NotifyFooterChanged);
            ProgressDescriptor.AddValueChanged(ScanProgress, NotifyFooterChanged);
            ProgressVisibilityDescriptor.AddValueChanged(ScanProgress, NotifyFooterChanged);
            PopulateNetworkInfo();
            if (!string.IsNullOrWhiteSpace(initialTarget)) SubnetInput.Text = initialTarget;
            _active = new ScanSession(Targets, scanner)
            { Status = string.Format(Loc("Str_Status_Ready"), OuiLookup.Count.ToString("N0")) };
            WireSession(_active);
            ApplyLocationHooks();
            InitializeLocationSuggestions();
#if NET48
            ScanMenuButton.ContextMenuOpening += (_, e) => { e.Handled = true; OpenScanMenu(); };
#else
            InitializeLinux();
#endif
            InitTopologyPan();
            // Scan and its arrow are one split button.
            CutFace.SetSplit(ScanBtn, "scan");
            CutFace.SetSplit(ScanMenuButton, "scan");
            ActivateSession();
            StartVendorNoticeTimer();
            AddUserColumn();
            CaptureColumnDefaults();
            RestoreColumnLayout();
            FitMacColumn();
            // Themes and the interface font change the grid's font; the MAC column follows.
            // A named handler, so Dispose can remove it: the descriptor table would otherwise keep
            // every closed workspace alive.
            _fitMac = (_, _) => FitMacColumn();
            GridFontFamily.AddValueChanged(ResultsGrid, _fitMac);
            GridFontSize.AddValueChanged(ResultsGrid, _fitMac);
            Loaded += (_, _) => FitMacColumn();
            ResultsGrid.LayoutUpdated += KeepAddressesWhole;
            AddWorkspaceDeviceMenus();
            ServicesGrid.SelectionChanged += (_, _) =>
            {
                if (ServicesGrid.SelectedItem is ServiceRow row)
                    ResultsGrid.SelectedItem = _active.Devices.FirstOrDefault(device => device.IpAddress == row.IpAddress);
            };
            ScanToolbar.SizeChanged += (_, _) => FitToolbarInputs();
            ShownDescriptor.AddValueChanged(FilterBox, FitToolbarOnShown);
            // The filter's sunken 98SE edge is around the whole box, icon and all, and not around the field in it as well.
            foreach (string edge in new[] { "InputBevelLightThickness", "InputBevelDarkThickness", "InputBevel2LightThickness", "InputBevel2DarkThickness" })
                FilterInput.Resources[edge] = new Thickness(0);
            FilterInput.TextChanged += (_, _) => ShowFilterHint();
            FilterInput.IsKeyboardFocusWithinChanged += (_, _) => ShowFilterHint();
            ShowFilterHint();
            // A language switch changes these buttons' widths without resizing the bar.
            ScanBtn.SizeChanged += (_, _) => FitToolbarInputs();
            LocationButton.SizeChanged += (_, _) => FitToolbarInputs();
            ShownDescriptor.AddValueChanged(TopologyOrderButton, FitToolbarOnShown);
            SubnetInput.TextChanged += (_, _) => { _active.SubnetText = Targets; StateChanged?.Invoke(this, EventArgs.Empty); };
            SubnetInput.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Scan(); e.Handled = true; } };
            ResultsGrid.PreviewKeyDown += TabOutOfGrid;
            ServicesGrid.PreviewKeyDown += TabOutOfGrid;
#if NET48
            ResultsGrid.GotKeyboardFocus += EnterGridCell;
            ServicesGrid.GotKeyboardFocus += EnterGridCell;
#endif
            Loaded += (_, _) => GrainTexture.Track(GrainBrush);
            if (demo) GenerateDemoScan();
        }
        // Who is logged in on each Windows PC (LoggedIn.cs). On Linux these don't exist, so the calls do nothing.
        partial void AddUserColumn();
        partial void NameUserColumn();
        partial void ForgetLogin();
        /// <summary>Stops asking and wipes the administrator's login, as the window closes or goes to the tray.</summary>
        internal void CloseLogin() => ForgetLogin();

        private string Loc(string key) => TryFindResource(key) as string ?? key;
        private static readonly DependencyPropertyDescriptor StatusDescriptor =
            DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
        private static readonly DependencyPropertyDescriptor ProgressDescriptor =
            DependencyPropertyDescriptor.FromProperty(ProgressBar.ValueProperty, typeof(ProgressBar));
        private static readonly DependencyPropertyDescriptor ProgressVisibilityDescriptor =
            DependencyPropertyDescriptor.FromProperty(VisibilityProperty, typeof(ProgressBar));
        private static readonly DependencyPropertyDescriptor ShownDescriptor =
            DependencyPropertyDescriptor.FromProperty(VisibilityProperty, typeof(FrameworkElement));
        // A descriptor holds its handler, and so this workspace, until Dispose removes it.
        private void FitToolbarOnShown(object? sender, EventArgs e) => FitToolbarInputs();
        private void NotifyFooterChanged(object? sender, EventArgs e)
        {
            if (!_disposed) StateChanged?.Invoke(this, EventArgs.Empty);
        }
        public void Scan() { if (!_disposed) ScanBtn_Click(this, new RoutedEventArgs()); }

        // Raised when Scan or Deep Scan starts a new run, never for Stop or a press the running work ignores.
        internal event Action? ScanStarting;
        // Raised when a scan can't start, just before the status says why.
        internal event Action? ScanRefused;
        public void Stop() { _active.Cts?.Cancel(); _rescanCts?.Cancel(); }
        public void DeepScan() { if (!_disposed) DeepScanAll_Click(this, new RoutedEventArgs()); }
        /// <summary>
        /// The app's name in the title bar, which the shell owns: how wide it is and how much of that the scan bar has already,
        /// in the scan bar's pixels, and the call that takes the name away (true) or puts it back (false). It goes only when
        /// the scan bar would lie under the filter otherwise.
        /// </summary>
        internal Func<(double Width, double Given)>? TitleNameRoom;
        internal Action<bool>? GiveTitleNameRoom;
        private const double NarrowestTarget = 40, NarrowestFilter = 60;

        internal void FitToolbarInputs()
        {
            if (ScanToolbar.ActualWidth <= 0 || SubnetInput.Parent is not Panel row) return;
            double fixedWidth = row.Children.OfType<FrameworkElement>()
                .Where(c => c != SubnetInput && c != FilterBox && c.Visibility == Visibility.Visible)
                .Sum(c => c.DesiredSize.Width);
            double room = ScanToolbar.ActualWidth, unit = 1;
            if (FilterBox.Parent is Panel tools && tools != row)
            {
                // The shell keeps the filter at the title bar's far end, where the scan bar is only as wide as what is in it.
                // Measured by its own width, the target box got narrower each time it was fitted and never wide again. So the
                // room goes up to the filter's far edge, which stays put while the boxes change. The app size scales the scan
                // bar and not the filter: unit is one of the filter's pixels in the scan bar's.
                if (!tools.IsVisible) SubnetInput.Visibility = Visibility.Visible;   // a view without the filter
                if (!ScanToolbar.IsVisible || !tools.IsVisible || tools.ActualWidth <= 0) return;
                room = tools.TranslatePoint(new Point(tools.ActualWidth, 0), ScanToolbar).X;
                unit = (room - tools.TranslatePoint(new Point(0, 0), ScanToolbar).X) / tools.ActualWidth;
                fixedWidth += (FilterToggleButton.DesiredSize.Width + FilterBox.Margin.Left + FilterBox.Margin.Right) * unit;
            }
            double available = room - fixedWidth - SubnetInput.Margin.Left - SubnetInput.Margin.Right;
            bool filtering = FilterBox.Visibility == Visibility.Visible;
            double needed = NarrowestTarget + (filtering ? NarrowestFilter * unit + 6 : 0);
            // An enlarged app in a small window: the app's name makes room first, and its icon stays.
            if (TitleNameRoom is { } titleName && GiveTitleNameRoom is { } give)
            {
                var (width, given) = titleName();
                available -= given;
                bool away = available < needed;
                if (away) available += width;
                give(away);
            }
            // When that is not enough, the open filter has the target box's place until it closes.
            SubnetInput.Visibility = filtering && available < needed ? Visibility.Collapsed : Visibility.Visible;
            available = Math.Max(0, available);
            double filterWidth = filtering ? Math.Min(150, Math.Max(NarrowestFilter, (available - 100) / 2 / unit)) : 0;
            SubnetInput.Width = Math.Max(NarrowestTarget, Math.Min(220, available - filterWidth * unit - (filtering ? 6 : 0)));
            if (filtering) FilterBox.Width = filterWidth;
        }

        public void FocusTargets()
        {
            if (SubnetInput.Visibility != Visibility.Visible) CloseFilter();
            SubnetInput.Focus();
            SubnetInput.SelectAll();
        }
        internal FrameworkElement DetachToolbar()
        {
            if (ScanToolbar.Parent is Panel home) home.Children.Remove(ScanToolbar);
            return ScanToolbar;
        }
        public void FocusFilter()
        {
            if (FilterBox.Visibility != Visibility.Visible) Anim.FadeIn(FilterBox);
            FilterBox.Visibility = Visibility.Visible;
            FilterInput.Focus();
            FilterInput.SelectAll();
        }
        private void FilterToggle_Click(object sender, RoutedEventArgs e)
        {
            if (FilterBox.Visibility == Visibility.Visible)
                CloseFilter();
            else FocusFilter();
        }
        private void CloseFilter()
        {
            ClearFilter();
            FilterBox.Visibility = Visibility.Collapsed;
            FilterToggleButton.Focus();
        }
        public void ClearFilter() => FilterInput.Clear();
        public void SetView(string view)
        {
            bool topology = string.Equals(view, "topology", StringComparison.OrdinalIgnoreCase);
            bool services = string.Equals(view, "services", StringComparison.OrdinalIgnoreCase);
            if (_showTopology != topology) TopologyButton_Click(this, new RoutedEventArgs());
            if (_showServices != services) ServicesButton_Click(this, new RoutedEventArgs());
            // Last word on the view's own chrome, so it is right however we arrived here.
            UpdateViewChrome();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        public void Export() => ExportButton_Click(ExportButton, new RoutedEventArgs());
        public void RefreshLocale()
        {
            RefreshColumnHeaders();
            _filteredView?.Refresh();
            RefreshDeviceCount();
            UpdateDeepScanButton();
            ScanBtn.Content = Loc(_active.IsScanning ? "Str_Btn_Stop" : "Str_Btn_Scan");
            PaneTitle.Text = Loc(_showTopology ? "Str_Topology_Title" : _showServices ? "Str_Services_Title" : "Str_DiscoveredDevices");
            if (_showTopology) RefreshTopology();
            if (_showServices) RefreshServices();
            UpdateLocationLabel();
            if (LocationSuggestion.Visibility == Visibility.Visible) RefreshLocationSuggestion();
        }
        // Grid columns sit outside the visual tree, so their DynamicResource headers keep the
        // language they were created in. They are restated on every language change.
        private void RefreshColumnHeaders()
        {
            ColIp.Header = Loc("Str_Col_Ip");
            ColHost.Header = Loc("Str_Col_Host");
            ColMac.Header = Loc("Str_Col_Mac");
            ColVendor.Header = Loc("Str_Col_Vendor");
            ColType.Header = Loc("Str_Col_Type");
            ColPorts.Header = Loc("Str_Col_Ports");
            NameUserColumn();
            string[] services = ["Str_Services_Service", "Str_Col_Ports", "Str_Col_DeviceName", "Str_Col_Ip", "Str_Col_Type"];
            for (int i = 0; i < services.Length && i < ServicesGrid.Columns.Count; i++) ServicesGrid.Columns[i].Header = Loc(services[i]);
        }

        public void ApplyScale(double scale) => LayoutTransform = new ScaleTransform(scale, scale);
        private static readonly DependencyPropertyDescriptor GridFontFamily = DependencyPropertyDescriptor.FromProperty(Control.FontFamilyProperty, typeof(DataGrid));
        private static readonly DependencyPropertyDescriptor GridFontSize = DependencyPropertyDescriptor.FromProperty(Control.FontSizeProperty, typeof(DataGrid));
        private EventHandler? _fitMac;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _viewRefreshTimer?.Stop();
            _vendorNoticeTimer?.Stop();
            StatusDescriptor.RemoveValueChanged(StatusText, NotifyFooterChanged);
            if (_fitMac != null)
            {
                GridFontFamily.RemoveValueChanged(ResultsGrid, _fitMac);
                GridFontSize.RemoveValueChanged(ResultsGrid, _fitMac);
            }
            ProgressDescriptor.RemoveValueChanged(ScanProgress, NotifyFooterChanged);
            ProgressVisibilityDescriptor.RemoveValueChanged(ScanProgress, NotifyFooterChanged);
            ShownDescriptor.RemoveValueChanged(FilterBox, FitToolbarOnShown);
            ShownDescriptor.RemoveValueChanged(TopologyOrderButton, FitToolbarOnShown);
            DisposeLocationSuggestions();
            ForgetLogin();
            Stop();
            SaveColumnLayout();
        }
        internal void RunProfile(ScanProfile profile)
        {
            if (_disposed || IsScanning) return;
            LoadProfile(profile);
            _runDeepAfterScan = profile.DeepScanAfter;
            _deepAfterTarget = profile.Target;
            Scan();
        }
        internal void LoadProfile(ScanProfile profile)
        {
            if (_disposed || IsScanning) return;
            Targets = profile.Target;
            _active.Options = profile.Options ?? new ScanOptions();
        }
        internal void LoadSnapshot(string target, IEnumerable<NetworkDevice> devices, DateTimeOffset? scannedAt = null)
        {
            if (_disposed || IsScanning) return;
            Targets = target;
            _active.ScannedSubnet = target;
            _active.ScannedTargets = target;
            _active.ScannedAt = scannedAt ?? DateTimeOffset.Now;
            _active.Completion = ScanCompletion.Complete;
            _active.Refresh = null;
            _active.Adapter = string.Empty;
            _active.Network = ScanNetwork.Unknown;
            _active.Devices.Clear();
            foreach (var device in devices) _active.Devices.Add(device);
            RefreshDeviceCount();
            UpdateDeepScanButton();
            UpdateExportButtonAvailability();
        }
#if NET48
        internal static void EnterGridCell(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is not DataGrid grid || !ReferenceEquals(e.NewFocus, grid) || grid.Items.Count == 0) return;
            if (Mouse.LeftButton == MouseButtonState.Pressed || Mouse.RightButton == MouseButtonState.Pressed ||
                Mouse.MiddleButton == MouseButtonState.Pressed) return;
            grid.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                if (!grid.IsKeyboardFocused || grid.Items.Count == 0) return;
                var item = grid.CurrentCell.IsValid && grid.Items.Contains(grid.CurrentCell.Item)
                    ? grid.CurrentCell.Item : grid.SelectedItem ?? grid.Items[0];
                var column = grid.CurrentCell.IsValid && grid.CurrentCell.Column.Visibility == Visibility.Visible
                    ? grid.CurrentCell.Column
                    : grid.Columns.Where(c => c.Visibility == Visibility.Visible).OrderBy(c => c.DisplayIndex).FirstOrDefault();
                if (column == null) return;
                grid.CurrentCell = new DataGridCellInfo(item, column);
                if (grid.SelectedItems.Count == 0) grid.SelectedItem = item;
                grid.ScrollIntoView(item, column);
                grid.UpdateLayout();
                DependencyObject? content = column.GetCellContent(item);
                while (content != null && content is not DataGridCell) content = VisualTreeHelper.GetParent(content);
                if (content is DataGridCell cell) cell.Focus();
            }));
        }

        /// <summary>
        /// Tab leaves a results grid in one step, as it leaves a list box, and the arrow keys
        /// still move between cells. The grid's own Tab handling visits every cell in the row first.
        /// </summary>
        internal static void TabOutOfGrid(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Tab || sender is not DataGrid grid) return;
            var modifiers = Keyboard.Modifiers;
            if ((modifiers & ~ModifierKeys.Shift) != ModifierKeys.None) return;
            var request = new TraversalRequest(modifiers == ModifierKeys.Shift
                ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next);
            for (int step = 0; step < 256 && grid.IsKeyboardFocusWithin; step++)
                if (Keyboard.FocusedElement is not UIElement focused || !focused.MoveFocus(request)) break;
            e.Handled = !grid.IsKeyboardFocusWithin;
        }
#endif

        private void RaiseDeviceAction(string action, bool beside = false)
        {
            if (_showServices && action is "Browser" or "Rdp" or "Ssh" or "SshAs")
            {
                RaiseServiceAction(action);
                return;
            }
            var device = SelectedDevice;
            if (device != null) DeviceAction?.Invoke(this, new ScanDeviceActionEventArgs(device, action,
                beside));
        }
    }
}
