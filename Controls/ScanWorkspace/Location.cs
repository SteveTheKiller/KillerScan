using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using KillerScan.Services;

namespace KillerScan.Controls
{
    public partial class ScanWorkspace
    {
        private LocationData _location = LocationData.Shared();
        private readonly TrustMarkConverter _trustMark = new();

        /// <summary>The Location this tab's names, approvals, history and saved scans belong to.</summary>
        internal LocationData Location => _location;

        /// <summary>Raised when this tab moves to another Location, so the shell can refresh its lists.</summary>
        public event EventHandler? LocationChanged;

        /// <summary>Raised by Manage Locations, which the shell answers with its Locations section.</summary>
        public event EventHandler? ManageLocationsRequested;

        // Runs before InitializeComponent so the grid's TrustMark resource resolves to this tab's
        // converter rather than the app-wide one.
        private void InitializeLocation()
        {
            _location = LocationService.Initial();
            _inCatalog = _location.Info is { } initial && LocationService.Find(initial.Id) != null;
            _trustMark.State = MarkFor;
            Resources["TrustMark"] = _trustMark;
        }

        private TrustMark MarkFor(NetworkDevice device)
        {
            if (_location.Devices.IsTrusted(device)) return TrustMark.Approved;
            if (_active.NewIdentities.Contains(DeviceIdentity.For(device))) return TrustMark.New;
            return _location.Devices.HasBaseline && !_location.Devices.IsKnown(device) ? TrustMark.New : TrustMark.Known;
        }

        /// <summary>Devices in this snapshot that are new since the Location's baseline and not approved.</summary>
        internal IReadOnlyList<NetworkDevice> NewDevices =>
            _active.Devices.Where(device => MarkFor(device) == TrustMark.New).ToList();

        private void ApplyLocationHooks()
        {
            _active.Scanner.ManualTypes = mac => _location.Overrides.Get(mac);
            _active.Scanner.Completed = device => _location.Devices.Apply(device);
            UpdateLocationLabel();
            // Present from the start so Shift+F10 and the menu key open it too.
            LocationButton.ContextMenu = BuildLocationMenu();
        }

        /// <summary>
        /// Moves this tab to another Location. Refused while scanning, because the run captured its
        /// Location when it started. Picking a Location sends no traffic: it restores that
        /// Location's last targets and settings. The results on screen are cleared, because
        /// renaming or approving a row would otherwise write into the new Location. A completed
        /// run is in its own Location's history; a Temporary scan's results are nowhere else,
        /// so leaving them asks first. Picking the Location the tab is already in changes nothing.
        /// </summary>
        internal bool SetLocation(LocationData data) => SetLocation(data, keepResults: false);

        /// <summary>Asks whether to discard a Temporary scan's results. Tests answer it without a dialog.</summary>
        internal Func<string, bool>? ConfirmDiscard { get; set; }

        private bool IsCurrentLocation(LocationData data) =>
            ReferenceEquals(data, _location)
            || (data.Info != null && _location.Info != null && data.Info.Id == _location.Info.Id)
            || (data.IsTemporary && _location.IsTemporary)
            || (data.IsShared && _location.IsShared && data.Info == null && _location.Info == null);

        private bool SetLocation(LocationData data, bool keepResults)
        {
            if (_disposed) return false;
            if (IsScanning)
            {
                StatusText.Text = Loc("Str_Loc_Busy");
                return false;
            }
            if (IsCurrentLocation(data)) return true;
            bool clear = !keepResults && _active.Devices.Count > 0;
            // A Temporary scan's runs are nowhere else, so it asks even when the table is empty,
            // as it is after a later run that found nothing or was stopped.
            bool unsaved = !keepResults && _location.IsTemporary
                && (clear || _location.History.Entries.Any(entry => entry.Devices.Count > 0));
            if (unsaved)
            {
                string message = Loc("Str_Loc_DiscardTemporary");
                bool discard;
                if (ConfirmDiscard != null) discard = ConfirmDiscard(message);
                else
                {
                    var confirm = CreateDiscardConfirmation();
                    confirm.Owner = Window.GetWindow(this);
                    confirm.ShowDialog();
                    discard = confirm.Confirmed;
                }
                if (!discard) return false;
            }
            if (clear) ClearResults();
            EnterLocation(data);
            return true;
        }

        /// <summary>Asks before Temporary results go. They are saved nowhere, so Enter answers Cancel.</summary>
        internal ConfirmDialog CreateDiscardConfirmation()
        {
            var confirm = new ConfirmDialog(Loc("Str_Loc_DiscardTitle"), Loc("Str_Loc_DiscardTemporary"), Loc("Str_Loc_DiscardConfirm"), Loc("Str_Btn_Cancel"));
            confirm.DefaultToCancel();
            return confirm;
        }

        private bool _inCatalog;

        private void EnterLocation(LocationData data)
        {
            _inCatalog = data.Info is { } entered && LocationService.Find(entered.Id) != null;
            _location = data;
            _loadedScan = null;
            _runDeepAfterScan = false;
            _active.NewIdentities.Clear();
            if (data.Info is { } info && LocationService.Find(info.Id) is { } current && current.LastTargets.Length > 0)
            {
                Targets = current.LastTargets;
                _active.Options = current.LastOptions ?? new ScanOptions();
                AdapterChoice = current.LastAdapter ?? string.Empty;
            }
            LocationService.Remember(data);
            ApplyLocationHooks();
            RefreshLocationSuggestion();
            _filteredView?.Refresh();
            if (_showTopology) RefreshTopology();
            // The tab has left the Temporary scan, so saying it is unsaved no longer applies.
            if (StatusText.Text == Loc("Str_Loc_TemporaryNotice")) RefreshLocalizedText();
            LocationChanged?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Where a window goes when its Location is deleted: Unassigned on an upgraded
        /// install, otherwise a Temporary scan, as a fresh install starts.</summary>
        private static LocationData UnsavedLocation() =>
            LocationService.Find(LocationCatalog.UnassignedId) is { } unassigned ? LocationService.Get(unassigned) : LocationData.Temporary();

        /// <summary>
        /// Moves the tab out when its Location was deleted, by another window or another
        /// KillerScan, since the tab opened it. Without this, every later rename, approval or
        /// recorded scan would quietly recreate the deleted Location's folder, where nothing lists
        /// it. The results stay on screen, so they can still be saved to a Location. Returns true
        /// when the tab moved.
        /// </summary>
        internal bool LeaveDeletedLocation()
        {
            // Only a Location from this process's catalog can be judged against that catalog on disk.
            if (_disposed || !_inCatalog || _location.Info is not { } info || LocationService.StillExists(info.Id)) return false;
            EnterLocation(UnsavedLocation());
            LocationService.Forget(info.Id);
            StatusText.Text = string.Format(Loc("Str_Loc_DeletedElsewhere"), info.Name);
            return true;
        }

        private void OnWindowActivated(object? sender, EventArgs e)
        {
            if (!IsScanning) LeaveDeletedLocation();
        }

        // Another tab in this process deleting the Location raises Changed; a scan in flight
        // checks again when it records.
        private void OnLocationsChanged(object? sender, EventArgs e)
        {
            if (_deletingHere) return;   // DeleteLocation moves this tab itself
            if (_location.Info is { } info && LocationService.Find(info.Id) == null && !IsScanning) LeaveDeletedLocation();
        }

        private bool _deletingHere;

        private Window? _activationSource;

        private void TrackDeletedLocations()
        {
            LocationService.Changed += OnLocationsChanged;
            Loaded += (_, _) =>
            {
                if (_activationSource != null) _activationSource.Activated -= OnWindowActivated;
                _activationSource = Window.GetWindow(this);
                if (_activationSource != null) _activationSource.Activated += OnWindowActivated;
            };
        }

        private void UntrackDeletedLocations()
        {
            LocationService.Changed -= OnLocationsChanged;
            if (_activationSource != null) _activationSource.Activated -= OnWindowActivated;
            _activationSource = null;
        }

        // Back to an empty tab, as if nothing had been scanned yet.
        private void ClearResults()
        {
            _active.Devices.Clear();
            _active.NewIdentities.Clear();
            _active.ScannedSubnet = string.Empty;
            _active.ScannedTargets = string.Empty;
            _active.Completion = ScanCompletion.Partial;
            _active.Refresh = null;
            _active.Adapter = string.Empty;
            _active.Network = ScanNetwork.Unknown;
            _topologyPositions.Clear();
            _scanCompleted = false;
            RefreshDeviceCount();
            UpdateDeepScanButton();
            UpdateExportButtonAvailability();
        }

        /// <summary>The Location's current display name, after any rename.</summary>
        internal string LocationName =>
            _location.Info is { } info ? LocationService.Find(info.Id)?.Name ?? info.Name
            : _location.IsShared ? Loc("Str_Loc_Unassigned") : Loc("Str_Loc_Temporary");

        private void UpdateLocationLabel()
        {
            if (LocationLabel == null) return;
            LocationLabel.Text = LocationName;
            // The Location's own icon (LocationIcons); the pin when it has none.
            LocationGlyph.Text = LocationIcons.Glyph(_location.Info is { } shown ? LocationService.Find(shown.Id)?.Icon ?? shown.Icon : null);
            System.Windows.Automation.AutomationProperties.SetName(LocationButton,
                Loc("Str_Loc_Title") + ": " + LocationName);
            // The notes are a glance away on the button, so the gateway or the person to call
            // is visible without opening anything.
            string notes = _location.Info is { } info ? (LocationService.Find(info.Id)?.Notes ?? info.Notes).Trim() : string.Empty;
            LocationButton.ToolTip = notes.Length == 0 ? Loc("Str_Loc_Title") + ": " + LocationName
                : Loc("Str_Loc_Title") + ": " + LocationName + "\n\n" + notes;
        }

        // The picker: a click (or a right-click) opens the dropdown. The sidebar's Locations list
        // is for managing them, through Manage Locations at the foot of the dropdown.
        private void LocationButton_Click(object sender, RoutedEventArgs e) => OpenLocationMenu();

        private void OpenLocationMenu()
        {
            if (!LocationButton.IsEnabled) return;
            var menu = BuildLocationMenu();
            LocationButton.ContextMenu = menu;
            menu.IsOpen = true;
        }

        /// <summary>The sidebar's footer links.</summary>
        internal void ImportLocationFromSidebar() { if (!IsScanning) ImportLocation(); }

        private void LocationButton_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            e.Handled = true;
            OpenLocationMenu();
        }

        private MenuItem MenuText(string key, Action click, bool enabled = true, int glyph = 0, string gesture = "")
        {
            var item = new MenuItem { IsEnabled = enabled, InputGestureText = gesture };
            if (glyph != 0) item.Icon = MenuGlyph.Create(glyph);
            item.SetResourceReference(HeaderedItemsControl.HeaderProperty, key);
            item.Click += (_, _) => click();
            return item;
        }

        private ContextMenu BuildLocationMenu()
        {
            // The Location card: where this tab is over the Locations to switch to, its saved
            // scans, and the Location verbs as tiles.
            var menu = ScanCards.Menu();
            ScanCards.DropFrom(menu, LocationButton);
            var savedHere = SavedScansHere();
            // Read through the catalog, as LocationName does: the tab's Info is the copy taken when it was chosen.
            var current = _location.Info is { } held ? LocationService.Find(held.Id) ?? held : null;
            menu.Items.Add(ScanCards.Header(menu, current?.ToString() ?? Loc("Str_Loc_Title"),
                savedHere.Count > 0 ? string.Format(Loc("Str_Loc_SavedCount"), savedHere.Count) : null,
                icon: KillerFamily.Controls.CardBuilder.HeaderGlyph(LocationIcons.Glyph(current?.Icon), "PrimaryBrush")));
            // Unassigned is not a place, so it is never listed or switched to; scans run there
            // still keep their results in Scan history.
            foreach (var info in LocationService.Items.Where(item => item.Id != LocationCatalog.UnassignedId)
                         .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var captured = info;
                var item = new MenuItem
                {
                    Header = info.ToString(),
                    IsCheckable = true,
                    IsChecked = _location.Info?.Id == info.Id
                };
                item.Click += (_, _) => SetLocation(LocationService.Get(captured));
                menu.Items.Add(item);
            }

            // This Location's saved scans, under the Locations: a click loads one into the scan
            // bar, ready to scan. A nicknamed scan shows its target on the right.
            var scans = SavedScansHere();
            if (scans.Count > 0)
            {
                menu.Items.Add(new Separator());
                foreach (var profile in scans)
                {
                    var captured = profile;
                    var item = new DetailMenuItem
                    {
                        Header = ScanLabel(profile),
                        InputGestureText = HasNickname(profile) ? profile.Target : string.Empty,
                        Icon = MenuGlyph.Create(0xE81C),
                        IsEnabled = !IsScanning,
                    };
                    item.Click += (_, _) => LoadSavedScan(captured);
                    menu.Items.Add(item);
                }
            }

            // The verbs, as tiles: a tile with a list opens it beside itself.
            var scanTiles = new List<KillerFamily.Controls.CardTile>();
            if (!DemoMode && LocationService.Editable)
            {
                var save = BuildSaveScanItem();
                scanTiles.Add(save.Items.Count > 0
                    ? ScanCards.Flyout("", Loc("Str_Loc_SaveScan"), null, ScanCards.RowsOf(save), !IsScanning) with { Id = "SaveScan", Mirror = true }
                    : new KillerFamily.Controls.CardTile("", Loc("Str_Loc_SaveScan"), null,
                        () => save.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)), false, !IsScanning) { Id = "SaveScan" });
                if (scans.Count > 0 && !_location.IsShared)
                {
                    scanTiles.Add(ScanCards.Flyout("", Loc("Str_History_Rename"), null,
                        ScanCards.RowsOf(ScanSubmenu("Str_History_Rename", 0xE8AC, scans, RenameSavedScan)), !IsScanning) with { Id = "RenameScan", Mirror = true });
                    scanTiles.Add(ScanCards.Flyout("", Loc("Str_Loc_DeleteScan"), null,
                        ScanCards.RowsOf(ScanSubmenu("Str_Loc_DeleteScan", 0xE74D, scans, DeleteSavedScan)), !IsScanning) with { Id = "DeleteScan", Mirror = true });
                }
            }

            if (_location.IsTemporary && (_location.History.Entries.Count > 0 || _active.Devices.Count > 0)
                && LocationService.Items.Count > 0 && !DemoMode)
            {
                var places = new List<object>();
                foreach (var info in LocationService.Items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    var captured = info;
                    var item = new MenuItem { Header = info.ToString() };
                    item.Click += (_, _) => SaveResultsTo(LocationService.Get(captured));
                    places.Add(item);
                }
                scanTiles.Add(ScanCards.Flyout("", Loc("Str_Loc_SaveResults"), null, places, !IsScanning) with { Id = "SaveResults", Mirror = true });
            }

            var placeTiles = new List<KillerFamily.Controls.CardTile>();
            if (LocationService.Editable || DemoMode)
            {
                bool editable = LocationService.Editable && !DemoMode;
                bool own = editable && _location.Info != null && !_location.IsShared;
                // Shortcuts like every other family menu; only the actions that have a shortcut
                // show one (Shell/Shortcuts.cs).
                placeTiles.Add(new("", Loc("Str_Loc_New"), "Ctrl+Alt+S", CreateLocation, false, editable && !IsScanning) { Id = "New", Shown = Loc("Str_Card_New") });
                placeTiles.Add(new("", Loc("Str_Loc_Edit"), "F2", RenameLocation, false, own) { Id = "Edit", Shown = Loc("Str_Card_Edit") });
                placeTiles.Add(new("", Loc("Str_Loc_Export"), null, ExportLocation, false, own) { Id = "Export", Shown = Loc("Str_Card_Export") });
                placeTiles.Add(new("", Loc("Str_Loc_Import"), null, ImportLocation, false, editable && !IsScanning) { Id = "Import", Shown = Loc("Str_Card_Import") });
                placeTiles.Add(new("", Loc("Str_Loc_Manage"), "Ctrl+Shift+P", () => ManageLocationsRequested?.Invoke(this, EventArgs.Empty)) { Id = "Manage" });
            }
            if (scanTiles.Count > 0 || placeTiles.Count > 0)
                // Customizable: renaming and deleting a saved scan, Export and Import start in the drawer.
                menu.Items.Add(ScanCards.Editable(menu, "Location", [], ["RenameScan", "DeleteScan", "Export", "Import"], scanTiles, placeTiles));
            return menu;
        }

        private List<ScanProfile> SavedScansHere() => _location.IsTemporary ? []
            : _location.SavedScans.Items.OrderBy(ScanLabel, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>A name other than the target itself (a blank save stores the target as the name).</summary>
        private static bool HasNickname(ScanProfile profile) => profile.Name.Trim().Length > 0
            && !string.Equals(profile.Name.Trim(), profile.Target.Trim(), StringComparison.OrdinalIgnoreCase);

        private static string ScanLabel(ScanProfile profile) => HasNickname(profile) ? profile.Name.Trim() : profile.Target;

        /// <summary>Puts a saved scan's target, settings and adapter into the scan bar. Scanning is
        /// a separate press, so loading and running stay distinct.</summary>
        internal void LoadSavedScan(ScanProfile profile)
        {
            if (IsScanning) return;
            LoadProfile(profile);
            _runDeepAfterScan = profile.DeepScanAfter;
            _deepAfterTarget = profile.Target;
            AdapterChoice = profile.Adapter ?? string.Empty;
            _loadedScan = profile;
        }

        // The saved scan last loaded from the picker, so saving it out of the migrated holding
        // Location moves it rather than copying it.
        private ScanProfile? _loadedScan;

        private void MoveOutOfHolding(LocationInfo target, string? name)
        {
            if (!SaveScanInto(LocationService.Get(target), name)) return;
            if (_loadedScan is { } moved && _location.SavedScans.Items.Contains(moved)
                && string.Equals(moved.Target.Trim(), Targets.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                _loadedScan = null;
                DeleteSavedScan(moved);
            }
        }

        private MenuItem ScanSubmenu(string key, int glyph, List<ScanProfile> scans, Action<ScanProfile> act)
        {
            var parent = new MenuItem { Icon = MenuGlyph.Create(glyph), IsEnabled = !IsScanning };
            parent.SetResourceReference(HeaderedItemsControl.HeaderProperty, key);
            foreach (var profile in scans)
            {
                var captured = profile;
                var item = new MenuItem { Header = ScanLabel(profile) };
                item.Click += (_, _) => act(captured);
                parent.Items.Add(item);
            }
            return parent;
        }

        /// <summary>
        /// Save scan: inside a Location it asks for an optional name and saves the scan bar there.
        /// On an unsaved scan it opens a list of Locations (and New Location) to save into, which
        /// also moves the unsaved results there.
        /// </summary>
        private MenuItem BuildSaveScanItem()
        {
            var save = new MenuItem { Icon = MenuGlyph.Create(0xE74E), IsEnabled = !IsScanning };
            save.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Str_Loc_SaveScan");
            if (!IsUnsaved && !InImportedScans)
            {
                save.Click += (_, _) =>
                {
                    var dialog = new InputDialog(Loc("Str_Loc_SaveScan"), Targets.Trim(), Loc("Str_Rename_Label"),
                        string.Empty, Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
                    dialog.ShowDialog();
                    if (dialog.Confirmed) SaveCurrentScan(dialog.Value);
                };
                return save;
            }
            foreach (var info in LocationService.Items.Where(item => item.Id != LocationCatalog.UnassignedId
                             && !LocationService.IsImportedScans(item))
                         .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var captured = info;
                var item = new MenuItem { Header = info.ToString() };
                item.Click += (_, _) =>
                {
                    // Optional name; blank keeps the target as its label.
                    var dialog = new InputDialog(Loc("Str_Loc_SaveScan"), captured.ToString(), Loc("Str_Rename_Label"),
                        string.Empty, Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
                    dialog.ShowDialog();
                    if (!dialog.Confirmed) return;
                    if (InImportedScans) MoveOutOfHolding(captured, dialog.Value);
                    else SaveResultsTo(LocationService.Get(captured), dialog.Value);
                };
                save.Items.Add(item);
            }
            if (save.Items.Count > 0) save.Items.Add(new Separator());
            save.Items.Add(MenuText("Str_Loc_New", CreateLocationAndSave, true, 0xE710));
            return save;
        }

        /// <summary>Renames a saved scan of this Location. A blank name goes back to the target,
        /// which is what an un-nicknamed scan shows.</summary>
        private void RenameSavedScan(ScanProfile profile)
        {
            // The store is taken before the dialog, so the rename lands in the Location the menu
            // showed even if this tab moves while the dialog is open.
            var store = _location.SavedScans;
            var dialog = new InputDialog(Loc("Str_History_Rename"), profile.Target, Loc("Str_Rename_Label"),
                HasNickname(profile) ? profile.Name : string.Empty, Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
            dialog.ShowDialog();
            if (!dialog.Confirmed) return;
            string name = dialog.Value.Trim();
            if (name.Length == 0) name = profile.Target;
            if (name == profile.Name) return;
            // Only a failed write asks. A taken name has its own message, and a scan another window
            // deleted simply leaves the list.
            bool taken = false;
            PersistenceFeedback.Attempt(() => store.Rename(profile, name, out taken) || taken || store.SaveError == null, () => store.SaveError);
            if (taken) StatusText.Text = string.Format(Loc("Str_Loc_ScanNameTaken"), name);
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }

        private void DeleteSavedScan(ScanProfile profile)
        {
            var store = _location.SavedScans;
            PersistenceFeedback.Check(store.Delete(profile), store.Retry, () => store.SaveError);
            if (InImportedScans) SavedScansEmptied?.Invoke(this, EventArgs.Empty);
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The migrated holding Location lost a scan; the shell retires it once empty.</summary>
        public event EventHandler? SavedScansEmptied;

        // ── Suggesting a Location ──────────────────────────────────────────────────────────
        // A completed scan records the gateway's MAC in its Location. When the machine is on a
        // network whose gateway MAC a Location has seen, a banner offers it. Nothing switches by
        // itself, and a dismissed gateway is not offered again until the app restarts.

        private static readonly HashSet<string> DismissedGateways = new(StringComparer.OrdinalIgnoreCase);
        private LocationInfo? _suggested;
        private string _suggestedGateway = string.Empty;

        private void InitializeLocationSuggestions()
        {
            Loaded += (_, _) => CheckLocationSuggestion();
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
            TrackDeletedLocations();
        }

        private void DisposeLocationSuggestions()
        {
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
            UntrackDeletedLocations();
        }

        private void OnNetworkAddressChanged(object? sender, EventArgs e) =>
            Dispatcher.BeginInvoke(new Action(CheckLocationSuggestion));

        private async void RecordGateway(LocationData location, string targets)
        {
            if (location.Info is not { } info || location.IsShared) return;
            // The migrated "Saved scans" holding Location mixes every old site, so it never claims one.
            if (LocationService.IsImportedScans(info)) return;
            // The results are read here, on the UI thread; the adapter lookup and the neighbour
            // cache (an arp.exe run) happen off it, as the suggestion check does. Results count
            // only when they are this scan's: the table can hold a run of something else.
            bool sameScan = string.Equals(_active.ScannedTargets.Trim(), targets.Trim(), StringComparison.OrdinalIgnoreCase);
            var known = sameScan ? ScanNetwork.Macs(_active.Devices) : [];
            string choice = _adapterChoice, ranOn = _active.Adapter;
            ScanNetwork network;
            try
            {
                network = await System.Threading.Tasks.Task.Run(() =>
                {
                    string adapter = choice.Length > 0 ? choice : ScanNetwork.RouteAdapter(targets);
                    bool sameAdapter = string.Equals(ranOn, adapter, StringComparison.OrdinalIgnoreCase);
                    return ScanNetwork.Identify(targets, adapter, sameAdapter ? known : [], FindAdapter, AdapterGateway, AdapterIdentity);
                });
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { return; }
            if (network.GatewayMac.Length > 0) LocationService.AddGatewayMac(info, network.GatewayMac);
        }

        private int _suggestionCheck;
        private string _lastGatewayMac = string.Empty;

        /// <summary>
        /// Looks up the gateway's MAC in the ARP cache Windows already has, off the UI thread.
        /// It never asks the network: a suggestion sends no traffic by itself. When several
        /// checks overlap, as on a burst of network changes, only the latest one is shown.
        /// </summary>
        private async void CheckLocationSuggestion()
        {
            if (_disposed || DemoMode || !LocationService.Editable) return;
            int check = ++_suggestionCheck;
            string mac;
            try
            {
                mac = await System.Threading.Tasks.Task.Run(() =>
                {
                    var net = LocalNetwork.Detect();
                    string gateway = net?.Gateway ?? string.Empty;
                    string found = gateway.Length > 0 && NetworkPlatform.Current.ReadNeighborCache().TryGetValue(gateway, out var known) ? known : string.Empty;
                    return found;
                });
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { mac = string.Empty; }
            if (_disposed || check != _suggestionCheck) return;
            if (TryAssignRecognizedLocation(mac)) return;
            ShowLocationSuggestion(mac);
        }

        /// <summary>
        /// A window still on Unassigned, with nothing on screen, takes the one Location that
        /// recognizes this network by its gateway's MAC, which a Location records only when a scan
        /// is saved into it. Two or more matches still go to the banner, and a Location the user
        /// picked is never overridden.
        /// </summary>
        private bool TryAssignRecognizedLocation(string gatewayMac)
        {
            // Unassigned is a catalog entry with its own id, not a missing one, so that is the test.
            // Results on screen block it, as the summary says: a canceled or failed run is in no
            // history, so switching would clear it without a word.
            bool unassigned = _location.Info == null ? _location.IsShared : _location.Info.Id == LocationCatalog.UnassignedId;
            if (!unassigned || IsScanning || _active.Devices.Count > 0) return false;
            var places = LocationService.Items.Where(item => item.Id != LocationCatalog.UnassignedId).ToList();
            // By the gateway's MAC only, which is that one router's. A subnet is not: nearly
            // every home network is 192.168.1.0/24.
            var matches = LocationCatalog.Matching(places, gatewayMac);
            return matches.Count == 1 && SetLocation(LocationService.Get(matches[0]));
        }

        internal void ShowLocationSuggestion(string gatewayMac)
        {
            _lastGatewayMac = gatewayMac;
            // Unassigned is the default bucket, not a place: it is never offered (it collected
            // this gateway from scans run before a Location existed).
            var matches = LocationCatalog.Matching(LocationService.Items, gatewayMac)
                .Where(item => item.Id != _location.Info?.Id && item.Id != LocationCatalog.UnassignedId).ToList();
            bool show = matches.Count > 0 && !DismissedGateways.Contains(LocationInfo.NormalizeMac(gatewayMac))
                && !LocationCatalog.Matching(LocationService.Items, gatewayMac).Any(item => item.Id == _location.Info?.Id);
            _suggestedGateway = LocationInfo.NormalizeMac(gatewayMac);
            _suggested = show && matches.Count == 1 ? matches[0] : null;
            ShowSuggestionBar(show);
            if (!show) return;
            LocationSuggestionText.Text = matches.Count == 1
                ? string.Format(Loc("Str_Loc_Suggest"), matches[0].Name)
                : string.Format(Loc("Str_Loc_SuggestMany"), string.Join(", ", matches.Select(item => item.Name)));
            // With more than one match, the picker is the way to choose; nothing is preselected.
            LocationSuggestionSwitch.Visibility = _suggested != null ? Visibility.Visible : Visibility.Collapsed;
            // The text is a live region, so a screen reader announces the suggestion when it appears.
            System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(LocationSuggestionText)?
                .RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
        }

        private int _suggestionFade;

        // The bar floats over the table, so it fades in and out and nothing under it moves.
        internal void ShowSuggestionBar(bool show)
        {
            int fade = ++_suggestionFade;
            bool shown = LocationSuggestion.Visibility == Visibility.Visible;
            if (show)
            {
                LocationSuggestion.IsHitTestVisible = true;
                if (shown && LocationSuggestion.Opacity == 1) return;
                LocationSuggestion.Visibility = Visibility.Visible;
                Anim.FadeIn(LocationSuggestion);
                return;
            }
            // In a tab that isn't on screen there is nothing to see, so the bar goes at once there too.
            if (!shown || !Anim.Enabled || !LocationSuggestion.IsVisible) { LocationSuggestion.Visibility = Visibility.Collapsed; return; }
            LocationSuggestion.IsHitTestVisible = false;
            Anim.FadeOut(LocationSuggestion, () => { if (fade == _suggestionFade) LocationSuggestion.Visibility = Visibility.Collapsed; });
        }

        // After a Location change or a language change the banner may no longer apply, or
        // reads in the old language, so it is worked out again from the last gateway seen.
        private void RefreshLocationSuggestion()
        {
            if (_lastGatewayMac.Length > 0) ShowLocationSuggestion(_lastGatewayMac);
            else ShowSuggestionBar(false);
        }

        private void LocationSuggestionSwitch_Click(object sender, RoutedEventArgs e)
        {
            if (_suggested == null) return;
            if (SetLocation(LocationService.Get(_suggested))) ShowSuggestionBar(false);
        }

        private void LocationSuggestionDismiss_Click(object sender, RoutedEventArgs e)
        {
            if (_suggestedGateway.Length > 0) DismissedGateways.Add(_suggestedGateway);
            ShowSuggestionBar(false);
        }

        private void ExportLocation() { if (_location.Info is { } info) ExportLocation(info); }

        internal async void ExportLocation(LocationInfo info)
        {
            string locationName = LocationService.Find(info.Id)?.Name ?? info.Name;
            var choice = new ConfirmDialog(Loc("Str_Loc_Export"), Loc("Str_Loc_ExportDetail"), Loc("Str_Loc_ExportButton"),
                Loc("Str_Btn_Cancel"), Loc("Str_Loc_ExportUsernames"), false) { Owner = Window.GetWindow(this) };
            choice.ShowDialog();
            if (!choice.Confirmed) return;
            bool usernames = choice.Check1Checked;
            var dialog = new FileDialog(FileDialogMode.Save)
            {
                Filter = Loc("Str_Loc_FileFilter") + "|*" + LocationTransfer.Extension,
                FileName = SafeFileName(locationName) + LocationTransfer.Extension,
                DefaultExt = LocationTransfer.Extension,
                AddExtension = true
            };
            if (ShowExportDialog(dialog) != true) return;
            try
            {
                var source = LocationService.ExportSource(info) ?? throw new IOException(LocationService.LoadError ?? "Locations are unavailable.");
                string path = dialog.FileName;
                // A Location can hold years of history; reading, serializing and writing it happen
                // off the UI thread so the window keeps responding, as Import does.
                await System.Threading.Tasks.Task.Run(() =>
                {
                    var bytes = LocationTransfer.Export(source.Info, source.Directory, usernames);
                    ExportFile.Write(path, stream => stream.Write(bytes, 0, bytes.Length));
                });
                if (_disposed) return;
                StatusText.Text = string.Format(Loc("Str_St_Exported"), System.IO.Path.GetFileName(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                MessageBox.Show(Window.GetWindow(this), string.Format(Loc("Str_Err_Export"), ex.Message), AppInfo.DisplayName,
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Deletes a Location after asking. Its files move to locations\.deleted rather than being
        /// erased. If this workspace is in it, the workspace moves to Unassigned.
        /// </summary>
        internal void DeleteLocation(LocationInfo info)
        {
            bool here = _location.Info?.Id == info.Id;
            if (here && IsScanning) { StatusText.Text = Loc("Str_Loc_Busy"); return; }
            string name = LocationService.Find(info.Id)?.Name ?? info.Name;
            var confirm = new ConfirmDialog(Loc("Str_Loc_DeleteTitle"), string.Format(Loc("Str_Loc_DeleteDetail"), name),
                Loc("Str_Loc_DeleteButton"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
            confirm.Destructive();
            confirm.ShowDialog();
            if (!confirm.Confirmed) return;
            bool deleted;
            _deletingHere = true;
            try
            {
                deleted = PersistenceFeedback.Attempt(() => LocationService.Delete(info, out _),
                    () => LocationService.SaveError ?? LocationService.LoadError);
            }
            finally { _deletingHere = false; }
            if (!deleted) return;
            if (here) SetLocation(UnsavedLocation());
            else LocationChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Switches to a Location chosen in the Locations sidebar.</summary>
        internal bool OpenLocation(LocationInfo info) => SetLocation(LocationService.Get(info));

        /// <summary>New Location from the sidebar or Ctrl+Alt+S, with the same gates as the menu
        /// item: not while scanning (it could not be entered), in demo mode or read-only. An
        /// unsaved scan on screen goes into the new Location with it, as Save's own New Location
        /// does: a new Location made right after a scan is where that scan was meant to live,
        /// and switching there empty threw the results away.</summary>
        internal void NewLocation()
        {
            if (IsScanning) { StatusText.Text = Loc("Str_Loc_Busy"); return; }
            if (DemoMode || !LocationService.Editable) return;
            if (IsUnsaved && _active.Devices.Count > 0) CreateLocationAndSave();
            else CreateLocation();
        }

        /// <summary>The largest .ksloc file Import reads. Tests lower it.</summary>
        internal static long MaxImportBytes { get; set; } = 256L * 1024 * 1024;
        private bool _importing;

        private async void ImportLocation()
        {
            var dialog = new FileDialog(FileDialogMode.Open) { Filter = Loc("Str_Loc_FileFilter") + "|*" + LocationTransfer.Extension };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
            await ImportLocationFrom(dialog.FileName);
        }

        /// <summary>Imports a .ksloc file and moves the tab to it. Tests call it with their own file.</summary>
        internal async System.Threading.Tasks.Task ImportLocationFrom(string path)
        {
            if (_importing) return;
            LocationInfo? imported = null;
            string? error;
            _importing = true;
            try
            {
                // Read, checked and staged off the UI thread, so a large file does not freeze the
                // window. A file past the cap is refused before it is read into memory at all. Only
                // the catalog change comes back to the UI thread, where every reader of it runs.
                long limit = MaxImportBytes;
                string tooLarge = string.Format(Loc("Str_Loc_ImportTooLarge"), Math.Max(1, limit / (1024 * 1024)));
                LocationTransfer.Prepared? prepared;
                (prepared, error) = await System.Threading.Tasks.Task.Run(() =>
                {
                    if (new FileInfo(path).Length > limit) return ((LocationTransfer.Prepared?)null, (string?)tooLarge);
                    var staged = LocationService.PrepareImport(File.ReadAllBytes(path), out string? why);
                    return (staged, why);
                });
                if (prepared != null)
                {
                    if (_disposed) { prepared.Dispose(); return; }
                    LocationService.CommitImport(prepared, out imported, out error);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { imported = null; error = ex.Message; }
            finally { _importing = false; }
            if (_disposed) return;
            if (imported == null)
            {
                ShowImportError(error ?? string.Empty);
                return;
            }
            // The tab may refuse to move (a scan started meanwhile, or unsaved results kept), so
            // the rename below names the imported Location, never whichever one the tab is in.
            SetLocation(LocationService.Get(imported));
            StatusText.Text = string.Format(Loc("Str_Loc_Imported"), imported.Name);
            // Same name as an existing Location is allowed, so offer a rename straight away.
            if (LocationService.Items.Count(item => string.Equals(item.Name, imported.Name, StringComparison.CurrentCultureIgnoreCase)) > 1)
                RenameLocation(imported);
        }

        /// <summary>Shows why an import failed. Tests capture the message without a dialog.</summary>
        internal Action<string>? ImportFailed { get; set; }

        private void ShowImportError(string message)
        {
            if (ImportFailed != null) { ImportFailed(message); return; }
            MessageBox.Show(Window.GetWindow(this), string.Format(Loc("Str_Loc_ImportFailed"), message), AppInfo.DisplayName,
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private static string SafeFileName(string name)
        {
            var invalid = System.IO.Path.GetInvalidFileNameChars();
            string clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
            return clean.Length == 0 ? "Location" : clean;
        }

        /// <summary>
        /// The adapter this tab scans from, by its Windows name, or empty to let Windows choose.
        /// A saved scan restores its own choice; Scan settings changes it.
        /// </summary>
        internal string AdapterChoice
        {
            get => _adapterChoice;
            set
            {
                _adapterChoice = value ?? string.Empty;
                // Rescans use the same scanner, so they follow the choice too.
                _active.Scanner.Binding = _adapterChoice.Length == 0 ? null : FindAdapter(_adapterChoice);
            }
        }
        private string _adapterChoice = string.Empty;

        /// <summary>Finds a connected adapter by name. Tests supply their own adapters.</summary>
        internal Func<string, ScanBinding?> FindAdapter { get; set; } = ScanBinding.Find;

        /// <summary>A connected adapter's default gateway. Tests supply their own.</summary>
        internal Func<ScanBinding, string> AdapterGateway { get; set; } = binding => binding.Gateway();

        /// <summary>A connected adapter's stable ID. Tests supply their own.</summary>
        internal Func<ScanBinding, string> AdapterIdentity { get; set; } = binding => binding.AdapterId();

        /// <summary>The adapters Scan settings offers. Tests supply their own.</summary>
        internal Func<IReadOnlyList<ScanBinding>> AvailableAdapters { get; set; } = ScanBinding.Available;

        /// <summary>Asks whether to scan on another adapter. Tests answer it without a dialog.</summary>
        internal Func<string, bool>? ConfirmAdapter { get; set; }

        /// <summary>
        /// Resolves the tab's adapter choice for one run. The choice is looked up again every
        /// time, because adapters come and go. A chosen adapter that is not connected asks before
        /// falling back to the route Windows picks; a target that is neither on the chosen
        /// adapter's network nor routed through it by Windows is refused.
        /// <paramref name="adapter"/> is the adapter the run will actually use, for history.
        /// </summary>
        private bool AdapterAllowsScan(string targets, IReadOnlyList<System.Net.IPAddress> addresses, out string adapter)
        {
            adapter = ScanNetwork.RouteAdapter(targets);
            if (_adapterChoice.Length == 0) { _active.Scanner.Binding = null; return true; }
            var binding = FindAdapter(_adapterChoice);
            if (binding == null)
            {
                string message = string.Format(Loc("Str_Loc_AdapterMissing"), _adapterChoice);
                bool fallBack;
                if (ConfirmAdapter != null) fallBack = ConfirmAdapter(message);
                else
                {
                    var confirm = new ConfirmDialog(Loc("Str_Loc_AdapterTitle"), message, Loc("Str_Btn_Scan"), Loc("Str_Btn_Cancel"))
                        { Owner = Window.GetWindow(this) };
                    confirm.ShowDialog();
                    fallBack = confirm.Confirmed;
                }
                _active.Scanner.Binding = null;
                return fallBack;
            }
            var outside = addresses.FirstOrDefault(address => !binding.Reaches(address));
            if (outside != null)
            {
                RefuseScan(string.Format(Loc("Str_St_AdapterOffLink"), outside, binding.InterfaceName, binding.Network));
                return false;
            }
            _active.Scanner.Binding = binding;
            adapter = binding.InterfaceName;
            return true;
        }

        /// <summary>
        /// Saves the scan bar's target, settings and adapter as one of this Location's networks,
        /// under a name (the target when none is given). What is saved is the place to scan,
        /// never a result: every run is already in Scan history.
        /// </summary>
        internal bool SaveCurrentScan(string? name) => SaveScanTo(_location, name);

        /// <summary>Saves the scan bar's scan into another Location (from the holding Location).</summary>
        internal bool SaveScanInto(LocationData location, string? name) => !DeletedElsewhere(location) && SaveScanTo(location, name);

        /// <summary>
        /// True when another KillerScan deleted a Location this process still lists, so a save
        /// into it stops here instead of recreating its folder where nothing lists it. The list
        /// is read again and the status says what happened.
        /// </summary>
        private bool DeletedElsewhere(LocationData target)
        {
            if (target.Info is not { } info || LocationService.StillExists(info.Id)) return false;
            LocationService.Forget(info.Id);
            StatusText.Text = string.Format(Loc("Str_Loc_SaveGone"), info.Name);
            return true;
        }

        /// <summary>True while the tab is in the migrated "Saved scans" holding Location.</summary>
        internal bool InImportedScans => _location.Info is { } info && LocationService.IsImportedScans(info);

        private bool SaveScanTo(LocationData location, string? name)
        {
            if (_disposed || location.IsTemporary) return false;
            // The migrated holding Location only empties out; nothing new goes in.
            if (location.Info is { } held && LocationService.IsImportedScans(held)) return false;
            if (IsScanning) { StatusText.Text = Loc("Str_Loc_Busy"); return false; }
            string target = Targets.Trim();
            if (target.Length == 0) { FocusTargets(); return false; }
            string label = string.IsNullOrWhiteSpace(name) ? target : name!.Trim();
            var store = location.SavedScans;
            bool saved = PersistenceFeedback.Check(store.SaveEdited(label, target, _active.Options, _adapterChoice),
                store.Retry, () => store.SaveError);
            if (saved) RecordGateway(location, target);   // this Location now knows this network
            LocationChanged?.Invoke(this, EventArgs.Empty);
            return saved;
        }

        /// <summary>True while the scan on screen is unsaved: Unassigned (or a Temporary scan).</summary>
        internal bool IsUnsaved => _location.IsTemporary
            || (_location.Info is { } info ? info.Id == LocationCatalog.UnassignedId : _location.IsShared);

        /// <summary>
        /// Saves the unsaved scan on screen into an existing Location: its run moves into that
        /// Location's history (and out of Unassigned's), with the device names given to it, and
        /// approves nothing. A Temporary scan hands over all its runs, names and device types. The
        /// tab moves only when all of that has reached disk; otherwise it stays here with its
        /// results, and saving again picks up where this left off, because every step is safe to
        /// repeat.
        /// </summary>
        internal bool SaveResultsTo(LocationData target, string? name = null)
        {
            if (_disposed || IsScanning || !IsUnsaved || target.IsTemporary || ReferenceEquals(target, _location)) return false;
            if (DeletedElsewhere(target)) return false;
            var source = _location;
            // From Unassigned, only the run on screen: Unassigned is shared by every window, so its
            // newest run may be another window's, and an empty table has no run to move at all.
            var runs = source.IsTemporary ? source.History.Entries.ToList()
                : _active.Devices.Count == 0 ? []
                : source.History.Entries.Where(entry => entry.ScannedAt == _active.ScannedAt).Take(1).ToList();
            var heldHere = runs.ToList();
            // Results on screen with no run, such as a stopped scan's, go in as a run of their own.
            // Saving again adds no second copy, because the time and target match. A finished run
            // that has since been deleted comes back as partial: the table alone cannot say what
            // it checked, so it must not become a comparison baseline.
            if (_active.Devices.Count > 0 && !runs.Any(run => run.ScannedAt == _active.ScannedAt))
                runs.Add(HistoryStore.Run(_active.ScannedAt, _active.ScannedSubnet, _active.ScannedTargets, _active.Devices,
                    _active.Completion == ScanCompletion.Complete ? ScanCompletion.Partial : _active.Completion,
                    _active.Options, false, _active.Adapter, _active.Network));
            // Unassigned is shared too, so from there only the names of the devices on screen go.
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (source.IsTemporary) foreach (var pair in source.Devices.Names) names[pair.Key] = pair.Value;
            else foreach (var device in _active.Devices)
                    if (source.Devices.GetName(device) is { } deviceName) names[DeviceIdentity.For(device)] = deviceName;
            string targetName = target.Info is { } info ? LocationService.Find(info.Id)?.Name ?? info.Name : string.Empty;

            // The destination takes the runs before anything else is written, so a refusal leaves
            // no trace, and before the source lets go, so a run is never in neither file.
            var adopted = AdoptResult.Failed;
            bool saved = PersistenceFeedback.Attempt(() => (adopted = target.History.Adopt(runs)) != AdoptResult.Failed,
                () => target.History.SaveError);
            if (saved && adopted == AdoptResult.NotRetained)
            {
                StatusText.Text = string.Format(Loc("Str_Loc_SaveRetention"), targetName);
                return false;
            }
            // The scan (target and settings) is saved as one of the target's networks, under the
            // name given. An empty scan bar has nothing to save, and the migrated holding Location
            // takes nothing new; neither stops the results moving.
            bool wantsScan = Targets.Trim().Length > 0 && !(target.Info is { } held && LocationService.IsImportedScans(held));
            saved = saved && (!wantsScan || SaveScanTo(target, name))
                && PersistenceFeedback.Attempt(() => target.Devices.SetNames(names), () => target.Devices.SaveError)
                && (!source.IsTemporary || PersistenceFeedback.Attempt(() => target.Overrides.SetAll(source.Overrides.All), () => target.Overrides.SaveError))
                && (source.IsTemporary || heldHere.Count == 0
                    || PersistenceFeedback.Attempt(() => heldHere.All(source.History.Remove), () => source.History.SaveError));
            if (saved)
                // The results now belong to the target, so they stay on screen there.
                SetLocation(target, keepResults: true);
            else StatusText.Text = string.Format(Loc("Str_Loc_SaveIncomplete"), targetName);
            HistoryRecorded?.Invoke(this, EventArgs.Empty);
            return saved;
        }

        private string? AskName(string titleKey, string current, string? detail = null)
        {
            var dialog = new InputDialog(Loc(titleKey), detail ?? LocationName, Loc("Str_Rename_Label"), current,
                Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
            dialog.ShowDialog();
            return dialog.Confirmed && !string.IsNullOrWhiteSpace(dialog.Value) ? dialog.Value.Trim() : null;
        }

        /// <summary>New Location, then the unsaved scan on screen saved into it (Save's menu).</summary>
        internal void CreateLocationAndSave()
        {
            if (CreateLocation(switchTo: false) is not { } created) return;
            // From the migrated holding Location this moves the loaded scan, like the other save
            // targets, so the holding Location still empties and retires.
            if (InImportedScans) MoveOutOfHolding(created, null);
            else SaveResultsTo(LocationService.Get(created));
        }

        private void CreateLocation() => CreateLocation(switchTo: true);

        /// <summary>Answers the New Location dialog (name, icon, notes), or null for Cancel. Tests set it.</summary>
        internal Func<(string Name, string Icon, string Notes)?>? AskNewLocation { get; set; }

        /// <summary>Asks for a new Location's name, icon and notes and creates it; returns it.
        /// switchTo moves the tab there (clearing the table), which Save's own path must not do.</summary>
        private LocationInfo? CreateLocation(bool switchTo)
        {
            string name, icon, notes;
            if (AskNewLocation != null)
            {
                if (AskNewLocation() is not { } answer) return null;
                (name, icon, notes) = answer;
            }
            else
            {
                // No subtitle: the current Location is not what a new one is named after.
                var dialog = new InputDialog(Loc("Str_Loc_NewTitle"), string.Empty, Loc("Str_Rename_Label"), string.Empty,
                    Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
                dialog.UseIcons(LocationIcons.All, LocationIcons.Default);
                dialog.UseNotes(Loc("Str_Loc_NotesLabel"), string.Empty);
                dialog.ShowDialog();
                if (!dialog.Confirmed) return null;
                (name, icon, notes) = (dialog.Value, dialog.SelectedIcon, dialog.Notes);
            }
            if (string.IsNullOrWhiteSpace(name)) return null;
            if (LocationService.Create(name.Trim(), out var created) && created != null)
            {
                LocationService.SetIcon(created, icon);
                if (notes.Trim().Length > 0) LocationService.SetNotes(created, notes);
                if (switchTo) SetLocation(LocationService.Get(created));
                return created;
            }
            PersistenceFeedback.Check(false, () => false, () => LocationService.SaveError ?? LocationService.LoadError);
            return null;
        }

        private void RenameLocation() { if (_location.Info is { } info) RenameLocation(info); }

        /// <summary>Renames any Location, from this menu or the Locations sidebar. The ID and data stay put.</summary>
        internal void RenameLocation(LocationInfo info)
        {
            var stored = LocationService.Find(info.Id) ?? info;
            string current = stored.Name;
            // Edit Location: name, icon and notes in one dialog (Rename and Location notes were two).
            var dialog = new InputDialog(Loc("Str_Loc_Edit").TrimEnd('.'), string.Empty, Loc("Str_Rename_Label"), current,
                Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
            dialog.UseIcons(LocationIcons.All, stored.Icon);
            dialog.UseNotes(Loc("Str_Loc_NotesLabel"), stored.Notes);
            // The router this Location is recognized by, so it is plain what the match is.
            dialog.UseInfo(Loc("Str_Loc_RouterLabel"), stored.GatewayMacs.Count > 0
                ? string.Join(Environment.NewLine, stored.GatewayMacs) : Loc("Str_Loc_RouterNone"));
            dialog.ShowDialog();
            if (!dialog.Confirmed || string.IsNullOrWhiteSpace(dialog.Value)) return;
            string name = dialog.Value.Trim();
            if (!LocationService.Rename(info, name))
                PersistenceFeedback.Check(false, () => LocationService.Rename(info, name), () => LocationService.SaveError);
            if (dialog.SelectedIcon != stored.Icon) LocationService.SetIcon(info, dialog.SelectedIcon);
            if (dialog.Notes != stored.Notes && !LocationService.SetNotes(info, dialog.Notes))
                PersistenceFeedback.Check(false, () => LocationService.SetNotes(info, dialog.Notes), () => LocationService.SaveError);
            UpdateLocationLabel();
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
