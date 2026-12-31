using System.IO;
using System.Linq;

namespace KillerScan.Services
{
    /// <summary>A finished speed test as History keeps it. What was not measured is null and reads as "Not measured".</summary>
    internal sealed class SavedSpeedTest
    {
        public DateTimeOffset StartedAt { get; set; }

        /// <summary>A name the user gave this test, or empty.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>The server's address. Results from two servers can't be compared.</summary>
        public string Endpoint { get; set; } = string.Empty;
        public double? DownloadMbps { get; set; }
        public double? UploadMbps { get; set; }
        public double? IdleLatencyMs { get; set; }
        public double? JitterMs { get; set; }
        public double? DownloadLoadedLatencyMs { get; set; }
        public double? UploadLoadedLatencyMs { get; set; }
        public double? ElapsedSeconds { get; set; }
        public int? DownloadStreams { get; set; }
        public int? UploadStreams { get; set; }
        public long? BytesTransferred { get; set; }

        /// <summary>False when a data limit ended a direction before its time was up.</summary>
        public bool Completed { get; set; } = true;

        /// <summary>The program that measured it.</summary>
        public string Source { get; set; } = string.Empty;
        public string Adapter { get; set; } = string.Empty;

        /// <summary>The server's name without the rest of its address, which is what the list shows.</summary>
        internal string Server => Uri.TryCreate(Endpoint, UriKind.Absolute, out var address) && address.Host.Length > 0 ? address.Host : Endpoint;

        /// <summary>The same test, in any copy. Sending one twice adds it once.</summary>
        internal bool IsSameTest(SavedSpeedTest other) =>
            StartedAt == other.StartedAt && string.Equals(Endpoint, other.Endpoint, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The speed tests of one Location (speedtests.json). They have a file of their own because 1.9.0 to 2.0.2 drop what they
    /// don't know from history.json when they save, and leave a file they don't know alone. The history setting applies to them
    /// too, counted apart from the scans, so the latest 100 are 100 scans and 100 speed tests.
    /// </summary>
    internal sealed class SpeedTestStore
    {
        internal const string FileName = "speedtests.json";

        private readonly string _path;
        private readonly bool _memoryOnly;
        private JsonPreferenceFile<SpeedTestFile> _file;
        private (DateTime Written, long Length) _seen;

        internal SpeedTestStore(string path, bool memoryOnly = false)
        {
            _path = path;
            _memoryOnly = memoryOnly;
            _file = Create();
        }

        private bool MemoryOnly => _memoryOnly || DemoData.Enabled;

        private JsonPreferenceFile<SpeedTestFile> Create() => new(_path, () => new SpeedTestFile { Tests = [] }, value =>
        {
            if (value.Version != 1 || value.Tests == null) throw new InvalidDataException("Invalid speed test file.");
            value.Tests.RemoveAll(test => test == null);
            foreach (var test in value.Tests)
            {
                // An imported Place carries this file as written, so every text is made safe here.
                test.Name ??= string.Empty;
                test.Endpoint ??= string.Empty;
                test.Source ??= string.Empty;
                test.Adapter ??= string.Empty;
            }
            return value;
        });

        public IReadOnlyList<SavedSpeedTest> Tests => _file.Value.Tests!;

        /// <summary>Why the file could not be read or saved, or null.</summary>
        public string? Error => MemoryOnly ? null : _file.Error;

        /// <summary>Why nothing could be read, or null. A failed save leaves the tests that were read, and is told where it happens.</summary>
        internal string? LoadError => Tests.Count == 0 ? Error : null;

        internal string FilePath => _path;

        /// <summary>Reads the file and, where scans older than a number of days are deleted, deletes the tests that old.</summary>
        public void Load(HistoryRetention policy)
        {
            _file = Create();
            if (MemoryOnly) return;
            Read();
            if (Error == null && policy.Mode == HistoryRetentionMode.Time && Expiring(policy) > 0) Prune(policy);
        }

        /// <summary>Reads the file without the deletion <see cref="Load"/> can make.</summary>
        internal void LoadReadOnly(HistoryRetention policy)
        {
            _file = Create();
            if (MemoryOnly) return;
            Read();
            if (policy.Mode == HistoryRetentionMode.Time) _file.Value.Tests = policy.Kept(_file.Value.Tests!, test => test.StartedAt, DateTimeOffset.Now);
        }

        /// <summary>True when another program changed the file since it was last read or saved here.</summary>
        internal bool ChangedOnDisk => !MemoryOnly && FileStamp.Of(_path) != _seen;

        /// <summary>Reads the file again. A failed read keeps what is shown.</summary>
        internal void Reload() { if (!MemoryOnly) { _seen = FileStamp.Of(_path); _file.Refresh(); } }

        private void Read() { _seen = FileStamp.Of(_path); _file.Load(); }

        private bool Commit(Action<SpeedTestFile> change)
        {
            if (MemoryOnly) { change(_file.Value); return true; }
            bool saved = _file.Commit(change);
            if (saved) _seen = FileStamp.Of(_path);
            return saved;
        }

        /// <summary>
        /// Adds a finished test, or nothing when it is already here. A test the history setting would delete at once is
        /// refused rather than written and lost.
        /// </summary>
        public AdoptResult Add(SavedSpeedTest test, HistoryRetention policy, out bool added)
        {
            bool isNew = false, dropped = false;
            bool saved = Commit(file =>
            {
                isNew = !file.Tests!.Any(test.IsSameTest);
                if (!isNew) return;
                var kept = policy.Kept(file.Tests!.Concat([test]), item => item.StartedAt, DateTimeOffset.Now);
                dropped = !kept.Contains(test);
                if (!dropped) file.Tests = kept;
            });
            added = saved && isNew && !dropped;
            return !saved ? AdoptResult.Failed : dropped ? AdoptResult.NotRetained : AdoptResult.Saved;
        }

        /// <summary>Names one test (empty clears it). True as well when another window deleted it meanwhile.</summary>
        internal bool Rename(SavedSpeedTest test, string name) =>
            Commit(file => { if (file.Tests!.FirstOrDefault(test.IsSameTest) is { } match) match.Name = name; });

        internal bool Remove(SavedSpeedTest test) => Commit(file => file.Tests!.RemoveAll(test.IsSameTest));

        /// <summary>How many tests this setting would delete now.</summary>
        internal int Expiring(HistoryRetention policy) => Tests.Count - policy.Kept(Tests, test => test.StartedAt, DateTimeOffset.Now).Count;

        internal bool Prune(HistoryRetention policy) =>
            Expiring(policy) == 0 || Commit(file => file.Tests = policy.Kept(file.Tests!, test => test.StartedAt, DateTimeOffset.Now));

        /// <summary>Memory-only stores: tests for pictures, without going near a real file.</summary>
        internal void SeedDemo(IEnumerable<SavedSpeedTest> tests) { if (MemoryOnly) _file.Value.Tests = [.. tests]; }

        internal sealed class SpeedTestFile
        {
            public int Version { get; set; } = 1;
            public List<SavedSpeedTest>? Tests { get; set; }
        }
    }

    /// <summary>A file's time and size, to see that another program wrote it.</summary>
    internal static class FileStamp
    {
        internal static (DateTime Written, long Length) Of(string path)
        {
            var file = new FileInfo(path);
            try { return file.Exists ? (file.LastWriteTimeUtc, file.Length) : default; }
            catch (IOException) { return default; }
        }
    }
}
