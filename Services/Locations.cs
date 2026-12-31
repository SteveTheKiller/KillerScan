using System.IO;

namespace KillerScan.Services
{
    /// <summary>
    /// A customer site or named network workspace. The ID never changes, so renaming moves no
    /// data; everything the Location owns lives in locations\&lt;id&gt;\.
    /// </summary>
    internal sealed class LocationInfo
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Customer { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;

        /// <summary>The Location's icon, a key from <see cref="LocationIcons"/>; empty is the pin.</summary>
        public string Icon { get; set; } = string.Empty;

        /// <summary>The targets, settings and adapter of the last scan run here, restored when it is picked.</summary>
        public string LastTargets { get; set; } = string.Empty;
        public ScanOptions? LastOptions { get; set; }
        public string LastAdapter { get; set; } = string.Empty;

        /// <summary>
        /// Gateway MAC addresses seen by completed scans here, normalized. They only ever suggest
        /// this Location; addresses like 192.168.1.x are reused too widely to suggest anything.
        /// </summary>
        public List<string> GatewayMacs { get; set; } = [];

        internal static string NormalizeMac(string? mac) => (mac ?? string.Empty).Trim().Replace("-", ":").ToUpperInvariant();

        /// <summary>True for "My network", the Place every profile has from its first start.</summary>
        internal bool IsFirst => Id == LocationCatalog.UnassignedId;

        /// <summary>The name people read: <see cref="Name"/>, or the first Place's own in the language in use until it is renamed.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string DisplayName => IsFirst && PlaceNames.IsDefault(Name) ? PlaceNames.First : Name;

        /// <summary>The icon to draw: the chosen one, and a house for the first Place until it has one.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string DisplayIcon => IsFirst && Icon.Length == 0 ? "home" : Icon;

        /// <summary>What a screen reader announces for the Location's row.</summary>
        public override string ToString() => Customer.Length == 0 ? DisplayName : DisplayName + ", " + Customer;
    }

    /// <summary>
    /// The five stores one Location owns. A Temporary scan gets a set that lives only in memory,
    /// so it reads no saved names or approvals and writes nothing until it is assigned.
    /// </summary>
    internal sealed class LocationData
    {
        internal static readonly string[] StoreFiles = ["devices.json", "overrides.json", "logins.json", "profiles.json", "history.json"];

        private readonly Func<DevicePreferenceStore> _devices;
        private readonly Func<DeviceOverrideStore> _overrides;
        private readonly Func<DeviceLoginStore> _logins;
        private readonly Func<SavedScanStore> _savedScans;
        private readonly Func<HistoryStore> _history;

        public LocationInfo? Info { get; }
        public bool IsTemporary => Info == null && !IsShared;

        /// <summary>The app-wide stores from before Locations. See <see cref="Shared"/>.</summary>
        public bool IsShared { get; }
        public DevicePreferenceStore Devices => _devices();
        public DeviceOverrideStore Overrides => _overrides();
        public DeviceLoginStore Logins => _logins();
        public SavedScanStore SavedScans => _savedScans();
        public HistoryStore History => _history();

        /// <summary>The speed tests, in a file of their own that is not one of <see cref="StoreFiles"/>: earlier versions refuse
        /// an exported Location with a file they don't know among them.</summary>
        public SpeedTestStore SpeedTests { get; }

        /// <summary>Whether a speed test is kept here: not while nothing is being saved, nor on the stores from before Locations.</summary>
        public bool KeepsSpeedTests => Info != null && !IsShared;

        /// <summary>
        /// Applies a history setting to the scans and the speed tests. When it deletes any, it asks once, with how many of each.
        /// </summary>
        internal bool ApplyRetention(HistoryRetention policy, Func<int, int, bool> confirmRemoval)
        {
            int tests = SpeedTests.Expiring(policy);
            int scans = History.Entries.Count - policy.Retained(History.Entries, DateTimeOffset.Now).Count;
            if (scans == 0 && tests > 0 && !confirmRemoval(0, tests)) return false;
            if (!History.ApplyRetention(policy, removed => confirmRemoval(removed, tests))) return false;
            // The setting is saved by now. Tests that can't be deleted yet go with the next one that is saved.
            SpeedTests.Prune(policy);
            return true;
        }

        private LocationData(LocationInfo? info, string directory, bool memoryOnly)
        {
            Info = info;
            var devices = new DevicePreferenceStore(Path.Combine(directory, "devices.json"), memoryOnly);
            var overrides = new DeviceOverrideStore(Path.Combine(directory, "overrides.json"), memoryOnly);
            var logins = new DeviceLoginStore(Path.Combine(directory, "logins.json"), memoryOnly);
            var savedScans = new SavedScanStore(Path.Combine(directory, "profiles.json"), memoryOnly);
            var history = new HistoryStore(Path.Combine(directory, "history.json"), memoryOnly);
            _devices = () => devices; _overrides = () => overrides; _logins = () => logins;
            _savedScans = () => savedScans; _history = () => history;
            SpeedTests = new SpeedTestStore(Path.Combine(directory, SpeedTestStore.FileName), memoryOnly);
        }

        private LocationData(LocationInfo? info)
        {
            Info = info;
            IsShared = true;
            _devices = () => DevicePreferences.Store; _overrides = () => DeviceOverrides.Store;
            _logins = () => DeviceLogins.Store; _savedScans = () => ScanProfiles.Store; _history = () => ScanHistory.Store;
            SpeedTests = new SpeedTestStore(Path.Combine(Path.GetTempPath(), "KillerScan-temporary", SpeedTestStore.FileName), memoryOnly: true);
        }

        /// <summary>
        /// The app-wide stores, read through each time so a reload is always seen. Used when the
        /// Location catalog is unavailable (the original files stay in use) and by hosts that
        /// never load Locations, such as isolated tests.
        /// </summary>
        internal static LocationData Shared(LocationInfo? info = null) => new(info);

        internal static LocationData Demo(LocationInfo info) =>
            new(info, Path.Combine(Path.GetTempPath(), "KillerScan-demo", info.Id), memoryOnly: true);

        internal static LocationData Open(LocationInfo info, string directory)
        {
            var data = new LocationData(info, directory, memoryOnly: false);
            data.Load();
            return data;
        }

        internal static LocationData Temporary()
        {
            // The path is never written: every store is memory-only.
            var data = new LocationData(null, Path.Combine(Path.GetTempPath(), "KillerScan-temporary"), memoryOnly: true);
            data.Load();
            return data;
        }

        /// <summary>The first store that could not be read when this Location was opened, if any.</summary>
        internal string? ReadError => Devices.SaveError ?? Overrides.SaveError ?? Logins.SaveError ?? SavedScans.SaveError ?? History.LoadError ?? SpeedTests.Error;

        /// <summary>Whether anything but saved scans is in here. What can't be read counts, because nothing proves it is empty.</summary>
        internal bool HoldsWork => ReadError != null || History.Entries.Count > 0 || SpeedTests.Tests.Count > 0
            || Devices.Names.Count > 0 || Devices.HasTrustedDevices || Overrides.All.Count > 0 || Logins.Any;

        private void Load()
        {
            Devices.Load();
            Overrides.Load();
            Logins.Load();
            SavedScans.Load();
            History.Load();
            SpeedTests.Load(History.Retention);
        }
    }

    /// <summary>
    /// The list of Locations (locations.json), which people read as Places. Every profile has the first one,
    /// "My network". Its ID is "unassigned", its name before 2.1.0, so earlier versions still find it. The first
    /// load on an install from before Locations moves the app-wide stores into it.
    /// </summary>
    internal sealed class LocationCatalog
    {
        internal const string UnassignedId = "unassigned";
        private readonly string _root;
        private readonly string _path;
        private JsonPreferenceFile<CatalogFile> _store;

        internal LocationCatalog(string root)
        {
            _root = Path.GetFullPath(root);
            _path = Path.Combine(_root, "locations.json");
            _store = CreateStore();
        }

        public IReadOnlyList<LocationInfo> Items => LoadError == null ? _store.Value.Locations : [];

        /// <summary>Why the catalog could not be read or migrated. While set, nothing is changed.</summary>
        public string? LoadError { get; private set; }
        public string? SaveError => _deleteError ?? _store.Error;
        private string? _deleteError;

        private JsonPreferenceFile<CatalogFile> CreateStore() => new(_path, () => new(), value =>
        {
            if (value.Version != 1) throw new InvalidDataException("Unsupported Locations catalog version.");
            value.Locations ??= [];
            value.Locations.RemoveAll(item => item == null || string.IsNullOrWhiteSpace(item.Id));
            foreach (var item in value.Locations) item.GatewayMacs ??= [];
            return value;
        });

        public void Load(string firstName)
        {
            Read(firstName);
            // 1.9.0 to 2.0.2 published a catalog without one on a clean profile. A failed add is no load error:
            // everything else works without it, and the next start tries again.
            if (LoadError == null && !HasFirst(_store.Value)) _store.Commit(value => AddFirst(value, firstName));
        }

        private static bool HasFirst(CatalogFile value) => value.Locations.Any(item => item.IsFirst);

        private static void AddFirst(CatalogFile value, string name)
        {
            if (!HasFirst(value)) value.Locations.Add(new LocationInfo { Id = UnassignedId, Name = name });
        }

        private void Read(string unassignedName)
        {
            LoadError = null;
            _store = CreateStore();
            if (WaitForCatalog() || RestoreInterruptedReplace())
            {
                _store.Load();
                LoadError = _store.Error;
                return;
            }
            if (BeingReplaced)
            {
                LoadError = CatalogBusy;
                return;
            }
            try { MigrateOnce(unassignedName); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The app keeps using the original files; the next start tries again.
                LoadError = ex.Message;
            }
        }

        // Two windows starting together would otherwise both migrate, and the second could
        // delete the folder the first had just published. One migration lease per catalog path
        // serializes them, and whoever waits finds the catalog already there and just loads it.
        private void MigrateOnce(string unassignedName)
        {
            using var lease = ProfileLock.Acquire("Migrate", _path, TimeSpan.FromSeconds(30),
                "Another KillerScan window is still moving your data into Locations. Restart KillerScan to try again.");
            if (WaitForCatalog() || RestoreInterruptedReplace())
            {
                _store.Load();
                LoadError = _store.Error;
                return;
            }
            if (BeingReplaced)
            {
                LoadError = CatalogBusy;
                return;
            }
            Migrate(unassignedName);
        }

        /// <summary>
        /// A save that died between File.Replace's two renames leaves only the backup. Writers hold
        /// the catalog's save lease for the whole replace, so when that lease is free and the
        /// catalog is still missing, nobody is mid-write: the newest backup is the last published
        /// catalog and goes back into place. False when a writer holds the lease or there is no backup.
        /// </summary>
        private bool RestoreInterruptedReplace()
        {
            if (!BeingReplaced) return false;
            try
            {
                using var lease = ProfileLock.Acquire("Preferences", _path, TimeSpan.FromMilliseconds(500), CatalogBusy);
                if (File.Exists(_path)) return true;
                string? newest = CatalogReplaceBackups(_root).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                if (newest == null) return false;
                File.Move(newest, _path);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }

        private const string CatalogBusy = "Another KillerScan window is saving the Locations list. Try again in a moment.";

        // Saving the catalog goes through File.Replace, which renames locations.json to a
        // ".tmp.original" backup before moving the new file in. Between the two renames the
        // catalog is absent and only that backup proves it was ever published. A first start
        // never has one, because the first catalog is moved into place without a backup.
        private bool BeingReplaced => CatalogReplaceBackups(_root).Any();

        private static IEnumerable<string> CatalogReplaceBackups(string root)
        {
            try { return Directory.Exists(root) ? Directory.EnumerateFiles(root, "locations.json.*.tmp.original").ToList() : []; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
        }

        /// <summary>
        /// True when locations.json is on disk, waiting up to two seconds for another window that
        /// is replacing it to finish. False at once when nothing is being replaced.
        /// </summary>
        private bool WaitForCatalog()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                if (File.Exists(_path)) return true;
                if (!BeingReplaced || clock.ElapsedMilliseconds > 2000) return false;
                System.Threading.Thread.Sleep(50);
            }
        }

        // Copy into a staging folder, verify every byte, move it into place, then publish the
        // catalog last. Any step can fail or be interrupted: until the catalog exists, the next
        // start repeats the whole copy from the untouched originals.
        private void Migrate(string unassignedName)
        {
            var existing = LocationData.StoreFiles.Where(name => File.Exists(Path.Combine(_root, name))).ToList();
            if (existing.Count > 0)
            {
                string locations = Path.Combine(_root, "locations");
                string staging = Path.Combine(locations, ".migrating");
                string target = Path.Combine(locations, UnassignedId);
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                Directory.CreateDirectory(staging);
                foreach (string name in existing)
                {
                    string source = Path.Combine(_root, name), copy = Path.Combine(staging, name);
                    File.Copy(source, copy);
                    if (!File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(copy)))
                        throw new IOException("The copy of " + name + " did not match the original.");
                }
                // A folder already here is left by a migration interrupted after the move but
                // before the catalog. It is set aside, never deleted, in case anything wrote to it.
                if (Directory.Exists(target))
                {
                    string deleted = Path.Combine(locations, ".deleted");
                    Directory.CreateDirectory(deleted);
                    Directory.Move(target, Path.Combine(deleted, UnassignedId + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture)));
                }
                Directory.Move(staging, target);
            }
            if (!_store.Commit(value => AddFirst(value, unassignedName))) throw new IOException(_store.Error ?? "The Locations catalog could not be saved.");
        }

        /// <summary>True once migration has published the catalog, even if it cannot be read now or another window is replacing it.</summary>
        internal bool Published => File.Exists(_path) || BeingReplaced;

        /// <summary>
        /// The Locations on disk, read without changing anything. <see cref="Load"/> moves the
        /// original data into Locations on a first run, so a listing cannot go through it; with
        /// no catalog yet there is simply nothing to list.
        /// </summary>
        internal static IReadOnlyList<LocationInfo> ReadExisting(string root, out string? error)
        {
            var catalog = new LocationCatalog(root);
            error = null;
            if (!catalog.Published) return [];
            if (!catalog.WaitForCatalog())
            {
                error = CatalogBusy;
                return [];
            }
            // Another window replacing the catalog can make one read fail; a moment later it reads.
            for (int attempt = 0; ; attempt++)
            {
                catalog._store.Load();
                error = catalog._store.Error;
                if (error == null || attempt == 2) break;
                System.Threading.Thread.Sleep(150);
            }
            return error == null ? catalog._store.Value.Locations : [];
        }

        internal string LocationsDirectory => Path.Combine(_root, "locations");
        internal string DirectoryFor(LocationInfo info) => Path.Combine(LocationsDirectory, info.Id);

        public LocationData Open(LocationInfo info) => LocationData.Open(info, DirectoryFor(info));

        public bool Create(string name, out LocationInfo? created) => Create(name, string.Empty, string.Empty, out created);

        /// <summary>Adds a Location with its customer label and notes in one save, so it is never listed half-made.</summary>
        public bool Create(string name, string customer, string notes, out LocationInfo? created)
        {
            created = null;
            var info = NewEntry(name, customer, notes);
            if (!Publish(info)) return false;
            created = _store.Value.Locations.FirstOrDefault(item => item.Id == info.Id) ?? info;
            return true;
        }

        /// <summary>A new Location's entry, not listed yet, so an import can fill its folder first.</summary>
        internal static LocationInfo NewEntry(string name, string customer, string notes, string icon = "") =>
            new() { Id = Guid.NewGuid().ToString("N"), Name = name.Trim(), Customer = customer.Trim(), Notes = notes, Icon = icon };

        /// <summary>Lists a whole entry in one save.</summary>
        internal bool Publish(LocationInfo info)
        {
            _deleteError = null;
            return LoadError == null && _store.Commit(value => value.Locations.Add(info));
        }

        /// <summary>
        /// Moves a Location's folder to locations\.deleted, so a mistaken delete can be recovered
        /// by hand, and takes it off the list. The folder goes first: if it cannot move, such as
        /// a file held open by another program, nothing has changed and <see cref="SaveError"/>
        /// says why, rather than leaving files no list points to. <paramref name="kept"/> is where
        /// the files are now when they are no longer in place.
        /// </summary>
        public bool Delete(string id, out string? kept)
        {
            kept = null;
            _deleteError = null;
            // The first Place stays: the next start would only make it again, empty.
            if (LoadError != null || Items.FirstOrDefault(item => item.Id == id) is not { IsFirst: false } info) return false;
            string folder = DirectoryFor(info);
            string? aside = null;
            if (Directory.Exists(folder))
            {
                try
                {
                    string deleted = Path.Combine(LocationsDirectory, ".deleted");
                    Directory.CreateDirectory(deleted);
                    string target = Path.Combine(deleted, id + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture));
                    Directory.Move(folder, target);
                    aside = target;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _deleteError = ex.Message;
                    return false;
                }
            }
            if (_store.Commit(value => value.Locations.RemoveAll(item => item.Id == id))) { kept = aside; return true; }
            // Still listed, so its files go back to where the list says they are.
            if (aside != null)
                try { Directory.Move(aside, folder); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _deleteError = ex.Message;
                    kept = aside;
                }
            return false;
        }

        public bool Rename(string id, string name) => Update(id, item => item.Name = name.Trim());
        public bool SetCustomer(string id, string customer) => Update(id, item => item.Customer = customer.Trim());
        public bool SetNotes(string id, string notes) => Update(id, item => item.Notes = notes);

        public bool SetIcon(string id, string icon) => Update(id, item => item.Icon = icon);
        public bool ClearGatewayMacs(string id) => Update(id, item => item.GatewayMacs.Clear());

        public bool AddGatewayMac(string id, string mac)
        {
            string normalized = LocationInfo.NormalizeMac(mac);
            if (normalized.Length == 0) return true;
            if (Items.FirstOrDefault(item => item.Id == id)?.GatewayMacs.Contains(normalized) == true) return true;
            return Update(id, item =>
            {
                if (!item.GatewayMacs.Contains(normalized)) item.GatewayMacs.Add(normalized);
            });
        }

        internal bool RemoveGatewayMac(string id, string normalized) =>
            Items.FirstOrDefault(item => item.Id == id)?.GatewayMacs.Contains(normalized) != true || Update(id, item => item.GatewayMacs.Remove(normalized));

        /// <summary>The Locations whose completed scans have seen this gateway MAC.</summary>
        internal static IReadOnlyList<LocationInfo> Matching(IEnumerable<LocationInfo> items, string gatewayMac)
        {
            string normalized = LocationInfo.NormalizeMac(gatewayMac);
            return normalized.Length == 0 ? [] : items.Where(item => item.GatewayMacs.Contains(normalized)).ToList();
        }

        public bool SetLastUsed(string id, string targets, ScanOptions options, string adapter) =>
            Update(id, item => { item.LastTargets = targets; item.LastOptions = options; item.LastAdapter = adapter; });

        private bool Update(string id, Action<LocationInfo> change)
        {
            // False when the Location is gone from the catalog on disk (another window deleted it),
            // so a rename or note is never reported as saved when it was not.
            _deleteError = null;
            bool found = false;
            bool saved = LoadError == null && _store.Commit(value =>
            {
                found = false;
                if (value.Locations.FirstOrDefault(item => item.Id == id) is { } item) { change(item); found = true; }
            });
            return saved && found;
        }

        internal sealed class CatalogFile
        {
            public int Version { get; set; } = 1;
            public List<LocationInfo> Locations { get; set; } = [];
        }
    }
}
