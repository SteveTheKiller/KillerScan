using System;
using System.IO;
using System.Linq;
using System.Windows;
using KillerScan.Services;

namespace KillerScan.Controls
{
    // The Location this tab is in, which people read as a Place: moving to one, saving into one, and making, editing,
    // deleting, exporting and importing one. The picker is PlaceCard.cs and the network bar NetworkBar.cs.
    public partial class ScanWorkspace
    {
        private LocationData _location = LocationData.Shared();
        private readonly TrustMarkConverter _trustMark = new();

        /// <summary>The Location this tab's names, approvals, history and saved scans belong to.</summary>
        internal LocationData Location => _location;

        /// <summary>Raised when this tab moves to another Location, so the shell can refresh its lists.</summary>
        public event EventHandler? LocationChanged;

        /// <summary>Raised by Manage Places, which the shell answers with its Places section.</summary>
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
        /// run is in its own Location's history; a scan made without saving is nowhere else,
        /// so leaving it asks first. Picking the Location the tab is already in changes nothing.
        /// </summary>
        internal bool SetLocation(LocationData data) => SetLocation(data, keepResults: false);

        /// <summary>Asks whether to discard results that were not saved. Tests answer it without a dialog.</summary>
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
            // Runs made without saving are nowhere else, so it asks even when the table is empty,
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
            // Another Place is another customer, whose PCs get no login typed for this one. A scan that moves into a Place of
            // its own is still on the same network.
            if (!keepResults) ForgetLogin();
            EnterLocation(data);
            return true;
        }

        /// <summary>Asks before unsaved results go. They are saved nowhere, so Enter answers Cancel.</summary>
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
            // What the line said about where the last scan is, saved or not, belongs to the Place that was left.
            if (_firstSaved || StatusText.Text == Loc("Str_Loc_TemporaryNotice")) RefreshLocalizedText();
            _firstSaved = false;
            LocationChanged?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Where a window goes when its Location is deleted: the first Place, "My network".</summary>
        internal static LocationData FirstPlace() =>
            LocationService.Find(LocationCatalog.UnassignedId) is { } first ? LocationService.Get(first) : LocationData.Temporary();

        // What the status said when the tab left a deleted Location, for a scan that has more to say after it.
        private string _leftNotice = string.Empty;

        /// <summary>
        /// Moves the tab out when its Location was deleted, by another window or another
        /// KillerScan, since the tab opened it. Without this, every later rename, approval or
        /// recorded scan would quietly recreate the deleted Location's folder, where nothing lists
        /// it. The results stay on screen, so they can still go into a new Location. Returns true
        /// when the tab moved.
        /// </summary>
        internal bool LeaveDeletedLocation()
        {
            // Only a Location from this process's catalog can be judged against that catalog on disk.
            if (_disposed || !_inCatalog || _location.Info is not { } info || LocationService.StillExists(info.Id)) return false;
            EnterLocation(FirstPlace());
            LocationService.Forget(info.Id);
            StatusText.Text = _leftNotice = string.Format(Loc("Str_Loc_DeletedElsewhere"), info.DisplayName, LocationName);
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
            _location.Info is { } info ? (LocationService.Find(info.Id) ?? info).DisplayName
            : _location.IsShared ? PlaceNames.First : Loc("Str_Loc_Temporary");

        /// <summary>The sidebar's footer links.</summary>
        internal void ImportLocationFromSidebar() { if (!IsScanning) ImportLocation(); }

        private void ExportLocation() { if (_location.Info is { } info) ExportLocation(info); }

        internal async void ExportLocation(LocationInfo info)
        {
            string locationName = (LocationService.Find(info.Id) ?? info).DisplayName;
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
                var source = LocationService.ExportSource(info) ?? throw new IOException(LocationService.LoadError ?? "Places are unavailable.");
                string path = dialog.FileName;
                // A Location can hold years of history; reading, serializing and writing it happen
                // off the UI thread so the window keeps responding, as Import does.
                await System.Threading.Tasks.Task.Run(() =>
                {
                    var bytes = LocationTransfer.Export(source.Info, source.Directory, usernames, source.Name);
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
        /// erased. If this workspace is in it, the workspace moves to the first Place, which itself
        /// can't be deleted.
        /// </summary>
        internal void DeleteLocation(LocationInfo info)
        {
            if (info.IsFirst) return;
            bool here = _location.Info?.Id == info.Id;
            if (here && IsScanning) { StatusText.Text = Loc("Str_Loc_Busy"); return; }
            string name = (LocationService.Find(info.Id) ?? info).DisplayName;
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
            if (here) SetLocation(FirstPlace());
            else LocationChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Switches to a Location chosen in the sidebar.</summary>
        internal bool OpenLocation(LocationInfo info) => SetLocation(LocationService.Get(info));

        /// <summary>New Place from the card, the sidebar or Ctrl+Alt+S: not while scanning (it could
        /// not be entered), in demo mode or read-only. A scan on screen that no Place was chosen for
        /// goes into the new Location with it, as Save's own New does: a new Location made right after
        /// a scan is where that scan was meant to live, and switching there empty threw the results
        /// away.</summary>
        internal void NewLocation()
        {
            if (IsScanning) { StatusText.Text = Loc("Str_Loc_Busy"); return; }
            if (DemoMode || !LocationService.Editable) return;
            if (NoPlaceChosen && _active.Devices.Count > 0) CreateLocationAndSave();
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
            StatusText.Text = string.Format(Loc("Str_Loc_Imported"), imported.DisplayName);
            // Same name as an existing Location is allowed, so offer a rename straight away.
            if (LocationService.Items.Count(item => string.Equals(item.DisplayName, imported.DisplayName, StringComparison.CurrentCultureIgnoreCase)) > 1)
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
            return clean.Length == 0 ? "Place" : clean;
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
        /// never a result: every run is already in History.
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
            StatusText.Text = string.Format(Loc("Str_Loc_SaveGone"), info.DisplayName);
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

        /// <summary>
        /// True while the person has chosen no Place for the scan on screen: nothing is being saved, or it is in the
        /// first Place, where every scan goes until another one is picked. A new Location takes such a scan along.
        /// </summary>
        internal bool NoPlaceChosen => _location.IsTemporary || (_location.Info?.IsFirst ?? _location.IsShared);

        /// <summary>
        /// Moves the scan on screen into another Location: its run goes into that Location's
        /// history (and out of this one's), with the device names given to it, and approves
        /// nothing. A scan made without saving hands over all its runs, names and device types. The
        /// tab moves only when all of that has reached disk; otherwise it stays here with its
        /// results, and saving again picks up where this left off, because every step is safe to
        /// repeat. A run already in a Place the person chose stays there unless
        /// <paramref name="fromSaved"/> says it belongs to the new one.
        /// </summary>
        internal bool SaveResultsTo(LocationData target, string? name = null, bool fromSaved = false)
        {
            if (_disposed || IsScanning || !(NoPlaceChosen || fromSaved) || target.IsTemporary || ReferenceEquals(target, _location)) return false;
            if (DeletedElsewhere(target)) return false;
            var source = _location;
            // From a Place, only the run on screen: a Place is shared by every window, so its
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
            // A Place's names are shared too, so from there only those of the devices on screen go.
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (source.IsTemporary) foreach (var pair in source.Devices.Names) names[pair.Key] = pair.Value;
            else foreach (var device in _active.Devices)
                    if (source.Devices.GetName(device) is { } deviceName) names[DeviceIdentity.For(device)] = deviceName;
            string targetName = target.Info is { } info ? (LocationService.Find(info.Id) ?? info).DisplayName : string.Empty;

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
            {
                foreach (var run in heldHere) LocationService.UnlearnFirstGateway(source, run.GatewayMac);
                // The results now belong to the target, so they stay on screen there.
                SetLocation(target, keepResults: true);
            }
            else StatusText.Text = string.Format(Loc("Str_Loc_SaveIncomplete"), targetName);
            HistoryRecorded?.Invoke(this, EventArgs.Empty);
            return saved;
        }

        /// <summary>New Location, then the scan on screen saved into it (Save's menu).</summary>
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

        /// <summary>Renames any Location, from this menu or the sidebar. The ID and data stay put.</summary>
        internal void RenameLocation(LocationInfo info)
        {
            var stored = LocationService.Find(info.Id) ?? info;
            string current = stored.DisplayName;
            // Edit Place: name, icon and notes in one dialog.
            var dialog = new InputDialog(Loc("Str_Loc_Edit").TrimEnd('.'), string.Empty, Loc("Str_Rename_Label"), current,
                Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
            dialog.UseIcons(LocationIcons.All, stored.DisplayIcon);
            dialog.UseNotes(Loc("Str_Loc_NotesLabel"), stored.Notes);
            // The router this Location is recognized by, so it is plain what the match is.
            dialog.UseInfo(Loc("Str_Loc_RouterLabel"), stored.GatewayMacs.Count > 0
                ? string.Join(Environment.NewLine, stored.GatewayMacs) : Loc("Str_Loc_RouterNone"));
            dialog.ShowDialog();
            if (!dialog.Confirmed || string.IsNullOrWhiteSpace(dialog.Value)) return;
            string name = dialog.Value.Trim();
            // An untouched name is not written, so the first Place's own keeps following the language.
            if (name != current && !LocationService.Rename(info, name))
                PersistenceFeedback.Check(false, () => LocationService.Rename(info, name), () => LocationService.SaveError);
            if (dialog.SelectedIcon != stored.DisplayIcon) LocationService.SetIcon(info, dialog.SelectedIcon);
            if (dialog.Notes != stored.Notes && !LocationService.SetNotes(info, dialog.Notes))
                PersistenceFeedback.Check(false, () => LocationService.SetNotes(info, dialog.Notes), () => LocationService.SaveError);
            UpdateLocationLabel();
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
