using System.IO;

namespace KillerScan.Services
{
    /// <summary>
    /// The app's Locations: the catalog, one shared data set per open Location (so two tabs on
    /// the same site see each other's changes), and the Location a new tab starts in.
    /// </summary>
    internal static class LocationService
    {
        /// <summary>Where Locations live. Isolated tests point it at a scratch folder before loading.</summary>
        internal static string Root { get; set; } = AppDataFolder.Path;
        private static LocationCatalog? _catalog;
        private static LocationData? _fallback;
        private static readonly List<LocationInfo> DemoLocations = [];
        private static readonly Dictionary<string, LocationData> Open = new(StringComparer.Ordinal);

        /// <summary>False until <see cref="Load"/> runs. Hosts that never load keep the app-wide stores.</summary>
        public static bool Loaded { get; private set; }

        /// <summary>Why the catalog is unavailable. The original app-wide files stay in use meanwhile.</summary>
        public static string? LoadError => _catalog?.LoadError;
        public static string? SaveError => _catalog?.SaveError;

        /// <summary>Every Location, or just the original data as the first Place when the catalog is unavailable.</summary>
        public static IReadOnlyList<LocationInfo> Items =>
            DemoData.Enabled ? DemoLocations : _fallback?.Info is { } fallback ? [fallback] : _catalog?.Items ?? [];

        public static event EventHandler? Changed;

        private static string _firstName = string.Empty;

        /// <summary>Reads the catalog. <paramref name="firstName"/> is what a profile without a first Place gets it stored as.</summary>
        public static void Load(string firstName)
        {
            _firstName = firstName;
            Open.Clear();
            DemoLocations.Clear();
            _fallback = null;
            Loaded = true;
            if (DemoData.Enabled)
            {
                // Demo mode never creates or migrates real Locations.
                _catalog = null;
                foreach (var profile in DemoData.Profiles())
                {
                    var info = new LocationInfo
                    {
                        Id = "demo-" + DemoLocations.Count, Name = profile.Name,
                        LastTargets = profile.Target, Icon = "office"
                    };
                    DemoLocations.Add(info);
                    var data = LocationData.Demo(info);
                    data.SavedScans.Save(profile);
                    Open[info.Id] = data;
                }
                return;
            }
            _catalog = new LocationCatalog(Root);
            _catalog.Load(firstName);
            // Another window replacing the catalog can make one read fail; a moment later it reads.
            for (int retry = 0; retry < 3 && _catalog.LoadError != null && _catalog.Published; retry++)
            {
                System.Threading.Thread.Sleep(150);
                _catalog.Load(firstName);
            }
            if (_catalog.LoadError == null) { ForgetLearnedGateways(); return; }
            if (_catalog.Published)
            {
                // After migration the app-wide files are a stale backup, so writing there would
                // split a site's data in two. Until the catalog reads again, scans are Temporary:
                // nothing is read or saved, and LoadError says why.
                _fallback = LocationData.Temporary();
                return;
            }
            // Migration has not happened yet: the app-wide files are still the live data.
            _fallback = LocationData.Shared(new LocationInfo { Id = LocationCatalog.UnassignedId, Name = firstName });
            DevicePreferences.Load(); DeviceOverrides.Load(); DeviceLogins.Load(); ScanProfiles.Load(); ScanHistory.Load();
        }

        /// <summary>
        /// 1.9.0 to 2.0.2 did not list the first Place, so they moved its saved scans into a Location named
        /// "Saved scans" at every start. It is listed now and shows its own saved scans, so nothing moves out of it
        /// anymore. A "Saved scans" Location from then stays until its last scan has been moved or deleted.
        /// </summary>
        private const string ImportedScansSetting = "ImportedScansLocation";

        /// <summary>The Location an earlier version moved the old scan profiles into.</summary>
        internal static bool IsImportedScans(LocationInfo info) => App.GetSetting(ImportedScansSetting) == info.Id;

        /// <summary>
        /// Deletes the migrated "Saved scans" Location once its last saved scan has been moved out
        /// or deleted: it is a holding pen, not a place. Through the normal delete, so its folder
        /// is kept in the Locations "deleted" folder. One that was scanned in holds more than that. It
        /// stays, as a Place like any other.
        /// </summary>
        internal static bool RetireImportedScansIfEmpty()
        {
            if (!Editable || Items.FirstOrDefault(IsImportedScans) is not { } held) return false;
            var data = Get(held);
            if (data.SavedScans.Items.Count > 0) return false;
            if (data.HoldsWork) { App.SetSetting(ImportedScansSetting, string.Empty); return false; }
            if (!Delete(held, out _)) return false;
            App.SetSetting(ImportedScansSetting, string.Empty);
            return true;
        }

        /// <summary>
        /// Once: clears every gateway Locations learned from runs that merely finished there. From
        /// 2026-10-26 a Location learns a gateway only from a saved scan, so the old ones (Home
        /// "knowing" a router nobody saved there) were never the user's choice.
        /// </summary>
        private static void ForgetLearnedGateways()
        {
            if (!Editable || App.GetSetting("GatewaysFromSavesOnly") == "1") return;
            bool cleared = true;
            foreach (var item in Items.Where(item => item.GatewayMacs.Count > 0).ToList())
                cleared &= _catalog!.ClearGatewayMacs(item.Id);
            // A clear that failed (busy catalog, write error) is tried again on the next start.
            if (cleared) App.SetSetting("GatewaysFromSavesOnly", "1");
        }

        /// <summary>The data for a Location, shared by every tab that has it open.</summary>
        public static LocationData Get(LocationInfo info)
        {
            if (DemoData.Enabled && Open.TryGetValue(info.Id, out var demo)) return demo;
            if (_fallback != null) return _fallback;
            if (!Loaded || _catalog == null) return LocationData.Shared(info);
            if (!Open.TryGetValue(info.Id, out var data))
                Open[info.Id] = data = _catalog.Open(info);
            return data;
        }

        /// <summary>
        /// Rereads the History of every open Location another program added to, such as a scan or a speed test from the command
        /// line. True when there was one.
        /// </summary>
        public static bool RereadHistory()
        {
            bool any = false;
            foreach (var data in Open.Values.ToList())
            {
                if (data.History.ChangedOnDisk) { data.History.Reload(); any = true; }
                if (data.SpeedTests.ChangedOnDisk) { data.SpeedTests.Reload(); any = true; }
            }
            return any;
        }

        /// <summary>True when a Location holds speed tests, so the picker doesn't call it empty.</summary>
        public static bool HasSpeedTests(LocationInfo info) =>
            _catalog == null || _fallback != null || Open.ContainsKey(info.Id) ? Get(info).SpeedTests.Tests.Count > 0
                : File.Exists(Path.Combine(_catalog.DirectoryFor(info), SpeedTestStore.FileName));

        private static readonly Dictionary<string, (DateTime Written, long Length, int Count)> Counts = new(StringComparer.Ordinal);

        /// <summary>
        /// How many scans a Location's History holds, for the picker. An open one knows. For the others the history
        /// file is only read, never opened as a Location, and read again only after it changed.
        /// </summary>
        public static int ScanCount(LocationInfo info)
        {
            if (_catalog == null || _fallback != null || Open.ContainsKey(info.Id)) return Get(info).History.Entries.Count;
            var file = new FileInfo(Path.Combine(_catalog.DirectoryFor(info), "history.json"));
            if (!file.Exists) return 0;
            if (Counts.TryGetValue(file.FullName, out var known) && known.Written == file.LastWriteTimeUtc && known.Length == file.Length) return known.Count;
            var history = new HistoryStore(file.FullName);
            history.LoadReadOnly();
            Counts[file.FullName] = (file.LastWriteTimeUtc, file.Length, history.Entries.Count);
            return history.Entries.Count;
        }

        /// <summary>
        /// Where a new tab starts: the last Location used, then the first Place, "My network". Only a
        /// catalog that cannot be read leaves neither, and the tab saves nothing and says so. Hosts
        /// that never loaded Locations get the app-wide stores, as before Locations existed.
        /// </summary>
        public static LocationData Initial()
        {
            if (!Loaded) return LocationData.Shared();
            if (DemoData.Enabled) return DemoLocations.Count > 0 ? Get(DemoLocations[0]) : LocationData.Shared();
            string? last = App.GetSetting("LastLocation");
            var info = Items.FirstOrDefault(item => item.Id == last)
                ?? Items.FirstOrDefault(item => item.Id == LocationCatalog.UnassignedId);
            return info == null ? LocationData.Temporary() : Get(info);
        }

        /// <summary>Remembers the Location picked most recently, for the next new tab.</summary>
        public static void Remember(LocationData data)
        {
            if (!Loaded || DemoData.Enabled) return;
            App.SetSetting("LastLocation", data.Info?.Id ?? string.Empty);
        }

        public static bool Create(string name, out LocationInfo? created)
        {
            created = null;
            if (_catalog == null || _fallback != null) return false;
            bool ok = _catalog.Create(name, out created);
            if (ok) Changed?.Invoke(null, EventArgs.Empty);
            return ok;
        }

        public static bool Delete(LocationInfo info, out string? kept)
        {
            kept = null;
            if (!Editable || !_catalog!.Delete(info.Id, out kept)) return false;
            Open.Remove(info.Id);
            Changed?.Invoke(null, EventArgs.Empty);
            return true;
        }

        /// <summary>
        /// Drops a Location that something outside this process deleted: the catalog is read again,
        /// so lists stop showing it, and its open data is released so nothing writes into it.
        /// </summary>
        public static void Forget(string id)
        {
            if (_catalog == null || _fallback != null) return;
            _catalog.Load(_firstName);
            Open.Remove(id);
            Changed?.Invoke(null, EventArgs.Empty);
        }

        public static bool Rename(LocationInfo info, string name) => Notify(_catalog != null && _fallback == null && _catalog.Rename(info.Id, name));
        public static bool SetNotes(LocationInfo info, string notes) => Notify(_catalog != null && _fallback == null && _catalog.SetNotes(info.Id, notes));
        public static bool SetIcon(LocationInfo info, string icon) => Notify(_catalog != null && _fallback == null && _catalog.SetIcon(info.Id, icon));

        /// <summary>Whether Locations can be created, renamed, exported and imported right now.</summary>
        public static bool Editable => Loaded && !DemoData.Enabled && _catalog != null && _fallback == null && _catalog.LoadError == null;

        /// <summary>What <see cref="Export"/> reads, taken on the UI thread so the file work can run
        /// off it: the catalog entry as it is now, the name people read and the Location's folder. Null when
        /// Locations are unavailable.</summary>
        public static (LocationInfo Info, string Name, string Directory)? ExportSource(LocationInfo info) =>
            Editable && (Find(info.Id) ?? info) is { } now ? (now, now.DisplayName, _catalog!.DirectoryFor(info)) : null;

        public static byte[]? Export(LocationInfo info, bool includeUsernames) =>
            ExportSource(info) is { } source ? LocationTransfer.Export(source.Info, source.Directory, includeUsernames, source.Name) : null;

        /// <summary>The file half of an import (read, check, stage), safe off the UI thread: it never
        /// touches the catalog. <see cref="CommitImport"/> finishes it on the UI thread.</summary>
        public static LocationTransfer.Prepared? PrepareImport(byte[] bytes, out string? error)
        {
            if (!Editable) { error = LoadError ?? "Places are unavailable."; return null; }
            return LocationTransfer.Prepare(_catalog!, bytes, out error);
        }

        /// <summary>Adds a prepared import to the catalog. UI thread only, like every catalog change.</summary>
        public static bool CommitImport(LocationTransfer.Prepared prepared, out LocationInfo? imported, out string? error)
        {
            imported = null;
            if (!Editable) { prepared.Dispose(); error = LoadError ?? "Places are unavailable."; return false; }
            bool ok = LocationTransfer.Commit(_catalog!, prepared, out imported, out error);
            if (ok) Changed?.Invoke(null, EventArgs.Empty);
            return ok;
        }

        public static void NotifyChanged() => Changed?.Invoke(null, EventArgs.Empty);

        /// <summary>Records a gateway MAC seen by a completed scan in this Location.</summary>
        public static void AddGatewayMac(LocationInfo info, string mac)
        {
            if (Editable) _catalog!.AddGatewayMac(info.Id, mac);
        }

        /// <summary>
        /// The first Place learns the router of the first network scanned in it, so KillerScan can tell a new network
        /// from this one. Later networks never add to it by themselves, and a router another Place knows stays that one's.
        /// </summary>
        public static void LearnFirstGateway(LocationInfo info, string mac)
        {
            if (Editable && info.IsFirst && Find(info.Id) is { GatewayMacs.Count: 0 } && LocationCatalog.Matching(Items, mac).Count == 0)
                _catalog!.AddGatewayMac(info.Id, mac);
        }

        /// <summary>
        /// The router goes along when the scan the first Place learned it from moves into another Place, because two Places
        /// that know one router can't be told apart by it. It stays while the first Place has something else from that network.
        /// </summary>
        public static void UnlearnFirstGateway(LocationData first, string mac)
        {
            string normalized = LocationInfo.NormalizeMac(mac);
            if (Editable && normalized.Length > 0 && first is { IsShared: false, Info: { IsFirst: true } info } && first.SavedScans.Items.Count == 0
                && !first.History.Entries.Any(entry => LocationInfo.NormalizeMac(entry.GatewayMac) == normalized))
                _catalog!.RemoveGatewayMac(info.Id, normalized);
        }

        private const string StayedSetting = "StayedNetworks";

        /// <summary>The routers a person chose to stay put on when a new Place was offered. Tests replace the list.</summary>
        internal static HashSet<string> StayedNetworks { get; set; } =
            new((App.GetSetting(StayedSetting) ?? string.Empty).Split([','], StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

        /// <summary>Never offers a new Place for this router again.</summary>
        public static void StayOn(string mac)
        {
            if (mac.Length > 0 && StayedNetworks.Add(mac)) App.SetSetting(StayedSetting, string.Join(",", StayedNetworks));
        }

        /// <summary>Remembers a Location's last targets and settings. Quiet: nothing on screen depends on it.</summary>
        public static void SetLastUsed(LocationInfo info, string targets, ScanOptions options, string adapter = "")
        {
            if (_catalog != null && _fallback == null) _catalog.SetLastUsed(info.Id, targets, options, adapter);
        }

        private static bool Notify(bool changed)
        {
            if (changed) Changed?.Invoke(null, EventArgs.Empty);
            return changed;
        }

        /// <summary>
        /// Whether a Location is still in the catalog on disk, read afresh, so a change made by
        /// another window since this process loaded is seen. A catalog that cannot be read
        /// counts as still there, because nothing proves it was deleted.
        /// </summary>
        public static bool StillExists(string id)
        {
            if (!Loaded || DemoData.Enabled || _catalog == null || !_catalog.Published) return true;
            // Absent for a moment while another window replaces it, or until the next save puts
            // back a crashed save's backup: either way nothing was deleted, and this runs on every
            // window activation, so it does not wait.
            if (!File.Exists(Path.Combine(Root, "locations.json"))) return true;
            // A read, never Load: Load migrates when it finds no catalog, and this runs on every
            // window activation, while another window may be in the middle of replacing it.
            var items = LocationCatalog.ReadExisting(Root, out string? error);
            return error != null || items.Any(item => item.Id == id);
        }

        /// <summary>The current catalog entry for an ID, after renames and reloads.</summary>
        public static LocationInfo? Find(string id) => Items.FirstOrDefault(item => item.Id == id);
    }
}
