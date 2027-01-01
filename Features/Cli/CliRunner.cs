using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using KillerScan.Models;
using KillerScan.Services;
using KillerScan.Engine.SpeedTest;

namespace KillerScan.Features.Cli
{
    // Headless commands use the same scanner, classifier, overrides, OUI database and report
    // writer as the GUI. Progress is stderr; result data is stdout.
    internal static class CliRunner
    {
#if NET48
        private const int AttachParentProcess = -1;
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int nStdHandle);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetStdHandle(int nStdHandle, IntPtr hHandle);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint GetFileType(IntPtr hFile);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);
        private const int StdOutputHandle = -11;
        private const int StdErrorHandle = -12;
        private const uint FileTypeDisk = 0x0001;
        private const uint FileTypePipe = 0x0003;
        private const uint EnableVirtualTerminalProcessing = 0x0004;
#endif

        // ANSI color state, per stream. True only when that stream is a real interactive console
        // (not redirected or piped) whose VT processing could be enabled - so CSV/JSON piped to a
        // file, and everything written by /export, stays free of escape codes.
        private static bool _outAnsi, _errAnsi;

        private const string AnsiReset = "\x1b[0m";
        private const string AnsiIp = "\x1b[96m";      // bright cyan
        private const string AnsiHost = "\x1b[97m";    // bright white
        private const string AnsiMac = "\x1b[93m";     // bright yellow
        private const string AnsiType = "\x1b[95m";    // bright magenta
        private const string AnsiPorts = "\x1b[92m";   // bright green
        private const string AnsiGood = "\x1b[92m";    // bright green
        private const string AnsiBad = "\x1b[91m";     // bright red
        private const string AnsiDim = "\x1b[90m";
        // Brand prefix on the scan/probe status line, so a driving process (Cojack, etc.) or a
        // human watching the console knows which tool is running. Kept on stderr - the CSV/JSON/
        // HTML pipe is untouched. "Killer" in bright white, "Scan" in the app's orange from the
        // logo (256-color 208), then a divider. Both halves fall back to plain text on a console
        // without VT support.
        private const string AnsiBrandKiller = "\x1b[97m";
        private const string AnsiBrandScan   = "\x1b[38;5;208m";
        private static string BrandPrefix(bool ansi) =>
            ansi ? AnsiBrandKiller + "Killer" + AnsiBrandScan + "Scan" + AnsiReset + " | "
                 : "KillerScan | ";

#if NET48
        /// <summary>Returns true when the given std stream is an interactive console; enables VT
        /// escape processing on it so ANSI colors render (a no-op on Windows Terminal, required
        /// on classic conhost).</summary>
        private static bool TryEnableVt(int stdHandle)
        {
            try
            {
                IntPtr handle = GetStdHandle(stdHandle);
                if (handle == IntPtr.Zero || !GetConsoleMode(handle, out uint mode)) return false;
                return (mode & EnableVirtualTerminalProcessing) != 0
                    || SetConsoleMode(handle, mode | EnableVirtualTerminalProcessing);
            }
            catch { return false; }
        }

        private static bool IsRedirected(int stdHandle)
        {
            try
            {
                IntPtr handle = GetStdHandle(stdHandle);
                if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return false;
                uint type = GetFileType(handle);
                return type == FileTypeDisk || type == FileTypePipe;
            }
            catch { return false; }
        }
#endif

        private static string PaintErr(string text, string code) => _errAnsi ? code + TerminalText.Escape(text) + AnsiReset : TerminalText.Escape(text);

        /// <summary>Little stderr spinner shown while a scan or probe runs on an interactive
        /// console. Skipped when stderr is redirected (a \r animation would be garbage in a log),
        /// and when /quiet or /progress already own the status stream.</summary>
        private sealed class Spinner : IDisposable
        {
            private static readonly char[] Frames = ['|', '/', '-', '\\'];
            private readonly TextWriter _err;
            private readonly string _label;
            private readonly int _visibleLength;
            private readonly Thread _thread;
            private volatile bool _running = true;

            /// <summary>The label may carry ANSI color codes; visibleLength is its on-screen
            /// character count, used to wipe the line without wrapping past it.</summary>
            internal Spinner(TextWriter err, string label, int visibleLength)
            {
                _err = err;
                _label = label;
                _visibleLength = visibleLength;
                _thread = new Thread(Run) { IsBackground = true };
                _thread.Start();
            }

            private void Run()
            {
                int frame = 0;
                while (_running)
                {
                    try { _err.Write($"\r{AnsiMac}{Frames[frame++ % Frames.Length]}{AnsiReset} {_label}"); } catch { return; }
                    Thread.Sleep(120);
                }
            }

            public void Dispose()
            {
                _running = false;
                try { _thread.Join(300); } catch { }
                // Wipe the spinner line so the results start on a clean row.
                try { _err.Write("\r" + new string(' ', _visibleLength + 2) + "\r"); } catch { }
            }
        }

        private static readonly string[] ValueOptions =
        [
            "/export", "--export", "/output", "--output", "/format", "--format",
            "/sort", "--sort", "/filter", "--filter", "/type", "--type",
            "/vendor-filter", "--vendor-filter", "/ports", "--ports", "/limit", "--limit",
            "/timeout", "--timeout", "/theme", "--theme", "/count", "--count",
            "/interval", "--interval", "/max-hops", "--max-hops", "/location", "--location", "/skip", "--skip",
            "/max-seconds", "--max-seconds",
            "/adapter", "--adapter", "/log", "--log", "/record", "--record"
        ];

        /// <summary>
        /// Places were called Locations up to 2.0.2, and scripts and KillerMCP say it that way, so /location and
        /// locations keep working and everything after this reads only those. A word that is another option's value
        /// is left alone: /export places names a file.
        /// </summary>
        internal static string[] WithPlaceNames(string[] args)
        {
            var result = (string[])args.Clone();
            for (int i = 0; i < result.Length; i++)
            {
                if (Eq(result[i], "/place") || Eq(result[i], "--place")) result[i] = "/location";
                else if (Eq(result[i], "/places") || Eq(result[i], "--places")) result[i] = "/locations";
                if (ValueOptions.Any(option => Eq(option, result[i]))) i++;
            }
            return result;
        }

        /// <summary>
        /// Finds the Location a command line names, by ID or by name in any letter case. The first Place also answers to
        /// every name it has had, unless another one was given that name. Returns null with a usage message when nothing
        /// matches or more than one Location shares the name.
        /// </summary>
        internal static LocationInfo? ResolveLocation(string text, IReadOnlyList<LocationInfo> items, out string? error)
        {
            error = null;
            string wanted = text.Trim();
            if (wanted.Length == 0) { error = "/place needs a Place name."; return null; }
            if (items.FirstOrDefault(item => string.Equals(item.Id, wanted, StringComparison.OrdinalIgnoreCase)) is { } byId) return byId;
            var named = items.Where(item => !(item.IsFirst && PlaceNames.IsDefault(item.Name))
                && string.Equals(item.Name, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (named.Count == 0 && PlaceNames.IsDefault(wanted) && items.FirstOrDefault(item => item.IsFirst && PlaceNames.IsDefault(item.Name)) is { } first)
                return first;
            if (named.Count == 1) return named[0];
            error = named.Count == 0
                ? $"no Place is named \"{wanted}\"."
                : $"more than one Place is named \"{wanted}\". Use its ID instead: {string.Join(", ", named.Select(item => item.Id))}.";
            return null;
        }

        /// <summary>The connected adapter /adapter names, by Windows name or address, or null with a message.</summary>
        internal static ScanBinding? ResolveAdapter(string text, IReadOnlyList<ScanBinding> available, out string? error)
        {
            error = null;
            string wanted = text.Trim();
            var found = System.Net.IPAddress.TryParse(wanted, out var address)
                ? available.FirstOrDefault(b => b.LocalAddress.Equals(address))
                : available.FirstOrDefault(b => string.Equals(b.InterfaceName, wanted, StringComparison.OrdinalIgnoreCase));
            if (found != null) return found;
            error = $"no connected adapter is named \"{wanted}\"." + (available.Count == 0 ? " No adapters are connected."
                : " Connected: " + string.Join(", ", available.Select(b => $"{b.InterfaceName} ({b.LocalAddress}/{b.PrefixLength})")) + ".");
            return null;
        }

        /// <summary>
        /// True, with a message, when a target is neither on the bound adapter's network nor
        /// routed through it by Windows.
        /// </summary>
        internal static bool OffLinkTarget(ScanBinding binding, IEnumerable<System.Net.IPAddress> targets, out string? error)
        {
            foreach (var address in targets)
            {
                if (binding.Reaches(address, out string route)) continue;
                error = binding.Unreachable(address, route) + " Leave out /adapter to scan it.";
                return true;
            }
            error = null;
            return false;
        }

        /// <summary>
        /// The checks /skip turns off, by the same names Scan settings saves (dns, http, ...).
        /// No /skip means every check; an empty or unknown name is a usage error.
        /// </summary>
        internal static bool ParseSkip(string? value, out ScanOptions options, out string? error)
        {
            options = new ScanOptions();
            error = null;
            if (value == null) return true;
            try
            {
                options = options.Without(value);
                return true;
            }
            catch (ArgumentException)
            {
                var unknown = value.Split(',').Select(name => name.Trim()).FirstOrDefault(name =>
                    name.Length == 0 || !ScanOptions.Features.Contains(name.ToLowerInvariant()));
                error = (unknown is { Length: > 0 } ? $"\"{unknown}\" is not a check name." : "/skip needs check names.") +
                    " Use any of: " + string.Join(", ", ScanOptions.Features) + ".";
                return false;
            }
        }

        /// <summary>
        /// Records a finished command-line scan in its Location: one history entry, then the
        /// Known list. Status lines go to stderr; the in-app terminal reads the keyed form.
        /// </summary>
        internal static void RecordToLocation(LocationData location, string caption, string targets,
            IReadOnlyList<NetworkDevice> devices, bool quick, TextWriter err, bool quiet, bool keyed, ScanOptions? scanOptions = null,
            string adapter = "", ScanNetwork? network = null)
        {
            // A quick scan never probes a host, so it runs none of the probe checks and never
            // becomes the baseline for a full one that skips only some of them.
            var options = scanOptions ?? new ScanOptions();
            if (quick) options = options.Without("ports,http,tls,ssh,snmp,netbios");
            var history = location.History;
            if (!history.Record(caption, targets, devices, ScanCompletion.Complete, options, deep: false, adapter, network).Saved)
                err.WriteLine(PaintErr("Warning: the scan could not be saved to history - " + Flatten(history.SaveError), AnsiBad));
            if (devices.Count == 0) return;
            var seen = location.Devices.Observe(devices);
            if (!seen.Saved)
                err.WriteLine(PaintErr("Warning: known devices could not be saved - " + Flatten(location.Devices.SaveError), AnsiBad));
            if (keyed)
            {
                if (seen.BaselineCreated) err.WriteLine(ScanStatusText.Counted("Str_St_KnownBaseline", devices.Count) + "|" + devices.Count);
                else if (seen.NewDevices.Count > 0) err.WriteLine(ScanStatusText.Counted("Str_St_UnknownDevices", seen.NewDevices.Count) + "|" + seen.NewDevices.Count);
            }
            else if (!quiet)
            {
                if (seen.BaselineCreated) err.WriteLine(devices.Count == 1 ? "Baseline set: 1 device is now known. It is not approved yet."
                    : $"Baseline set: {devices.Count} devices are now known. None are approved yet.");
                else if (seen.NewDevices.Count > 0) err.WriteLine(seen.NewDevices.Count == 1 ? "Alert: 1 device is new since the baseline."
                    : $"Alert: {seen.NewDevices.Count} devices are new since the baseline.");
            }
        }

        private static readonly string[] FlagOptions =
        [
            "/terminal-progress", "/compare", "--compare",
            "/quick", "--quick", "/full", "--full", "/quiet", "--quiet",
            "/progress", "--progress", "/descending", "--descending", "/desc", "--desc",
            "/no-header", "--no-header", "/fail-empty", "--fail-empty", "/demo", "--demo",
            "/json", "--json", "/csv", "--csv", "/html", "--html", "/table", "--table"
        ];

        private static readonly string[] HtmlThemes =
        [
            "dark", "light", "black", "98se", "trashpolka", "exposure", "bruised",
            "mourning", "delirium", "sepulchre", "decay"
        ];

        // Three colors of Bruised and two of Delirium were themes of their own before 2.1.0, and scripts still name them.
        private static readonly string[] OldHtmlThemes = ["blood", "greed", "cyanotic", "malaise", "ectoplasm"];

        // Bruised, Mourning, Delirium and Sepulchre also take a color, as the report names it: bruised-green.
        private static bool IsHtmlTheme(string theme) =>
            HtmlThemes.Concat(OldHtmlThemes).Contains(theme, StringComparer.OrdinalIgnoreCase) || (theme.Contains('-') && ReportExport.PaletteOf(theme) != null);

        private static string HtmlThemeUsage =>
            "/theme must name one of: " + string.Join(", ", HtmlThemes) + ". bruised, mourning, delirium and sepulchre also take a color, such as bruised-green.";

        /// <summary>
        /// Where the uiscan command is, or -1. It has to come first, after any demo switch, because
        /// a later word can be a value: /location uiscan names a Location and must not open the app.
        /// </summary>
        internal static int UiScanIndex(string[] args)
        {
            int index = 0;
            while (index < args.Length && (Eq(args[index], "/demo") || Eq(args[index], "--demo"))) index++;
            return index < args.Length && (Eq(args[index], "/uiscan") || Eq(args[index], "--uiscan") || Eq(args[index], "uiscan")) ? index : -1;
        }

        internal static bool TryRunCli(string[] args, out int exitCode)
        {
            exitCode = 0;
            if (args is null || args.Length == 0) return false;
            args = KillerFamily.CommandLine.CommandLineEntry.GetArguments(args,
                ["scan", "probe", "network", "places", "locations", "history", "vendor", "ping", "trace", "diagnose", "watch", "speedtest", "version"], "--") ?? args;
            args = WithPlaceNames(args);
            string? command = args.FirstOrDefault(a => IsHelp(a) || IsVersion(a) ||
                Eq(a, "/scan") || Eq(a, "--scan") || Eq(a, "/probe") || Eq(a, "--probe") ||
                Eq(a, "/network") || Eq(a, "--network") || Eq(a, "/locations") || Eq(a, "--locations") ||
                Eq(a, "/vendor") || Eq(a, "--vendor") || Eq(a, "/history") || Eq(a, "--history") ||
                Eq(a, "/ping") || Eq(a, "--ping") || Eq(a, "/trace") || Eq(a, "--trace") ||
                Eq(a, "/diagnose") || Eq(a, "--diagnose") || Eq(a, "/watch") || Eq(a, "--watch") ||
                Eq(a, "/speedtest") || Eq(a, "--speedtest"));
            if (command is null) return false;

            // CLI mode runs on the WPF dispatcher thread inside OnStartup, where a
            // DispatcherSynchronizationContext is current. The commands below block with
            // GetAwaiter().GetResult() while the scanner's awaits (no ConfigureAwait(false))
            // post their continuations back to that context - a guaranteed deadlock, seen in
            // the field as a /scan that prints its status line and then hangs forever with
            // /export never written. Dropping the context sends every continuation to the
            // thread pool instead. Safe here: the CLI never returns to the GUI - App.OnStartup
            // calls Shutdown as soon as this method returns.
            SynchronizationContext.SetSynchronizationContext(null);

            var (@out, err) = OpenConsole();
            if (IsHelp(command)) { @out.WriteLine(HelpText()); return true; }
            if (IsVersion(command)) { @out.WriteLine(AppInfo.Version); return true; }

            // Disposed after the catch below, so an error that escapes a command still reaches the log.
            LogWriter? log = null;
            try
            {
                var (positionals, options, parseError) = ParseArgs(args, command);
                // Read straight from args too, so a usage error still lands in the log.
                int logAt = Array.FindLastIndex(args, a => Eq(a, "/log") || Eq(a, "--log"));
                string? logPath = Value(options, "/log", "--log")
                    ?? (logAt >= 0 && logAt + 1 < args.Length ? args[logAt + 1] : null);
                options.Remove("/log"); options.Remove("--log");
                // "/log /json" names no file: the next option is not a path.
#if NET48
                if (logPath != null && (logPath.StartsWith("/", StringComparison.Ordinal) || logPath.StartsWith("--", StringComparison.Ordinal)))
#else
                // A path starts with a slash here, so only a real option counts as one.
                if (logPath != null && (logPath.StartsWith("--", StringComparison.Ordinal) || ValueOptions.Concat(FlagOptions).Any(o => Eq(o, logPath))))
#endif
                {
                    parseError ??= "/log needs a file path.";
                    logPath = null;
                }
                if (logPath != null)
                {
                    try { log = new LogWriter(err, logPath); err = log; }
                    catch (Exception ex) { parseError ??= "cannot write the log " + logPath + ": " + Flatten(ex.Message); }
                }
                if (parseError != null) { err.WriteLine(PaintErr("Error: " + parseError, AnsiBad)); exitCode = 2; }
                else if (Eq(command, "/network") || Eq(command, "--network"))
                    exitCode = RunNetwork(positionals, options, @out, err);
                else if (Eq(command, "/locations") || Eq(command, "--locations"))
                    exitCode = RunLocations(positionals, options, @out, err);
                else if (Eq(command, "/vendor") || Eq(command, "--vendor"))
                    exitCode = RunVendor(positionals, options, @out, err);
                else if (Eq(command, "/history") || Eq(command, "--history"))
                    exitCode = RunHistory(positionals, options, @out, err);
                else if (Eq(command, "/ping") || Eq(command, "--ping"))
                    exitCode = RunPing(positionals, options, @out, err);
                else if (Eq(command, "/trace") || Eq(command, "--trace"))
                    exitCode = RunTrace(positionals, options, @out, err);
                else if (Eq(command, "/diagnose") || Eq(command, "--diagnose"))
                    exitCode = RunDiagnose(positionals, options, @out, err);
                else if (Eq(command, "/watch") || Eq(command, "--watch"))
                    exitCode = RunWatch(positionals, options, @out, err);
                else if (Eq(command, "/speedtest") || Eq(command, "--speedtest"))
                    exitCode = RunSpeedTest(positionals, options, @out, err);
                else
                    exitCode = RunDevices(positionals, options, @out, err,
                        probe: Eq(command, "/probe") || Eq(command, "--probe"));
            }
            catch (Exception ex) { err.WriteLine(PaintErr("Error: " + Flatten(ex.Message), AnsiBad)); exitCode = 1; }
            finally { log?.Dispose(); }
            return true;
        }

        internal static int RunNetwork(List<string> positionals, Dictionary<string, string> options,
                                      TextWriter @out, TextWriter err)
        {
            if (positionals.Count > 0 || !Only(options, "/json", "--json")) return Usage(err, "/network takes no targets and accepts /json.");
            var net = LocalNetwork.Detect();
            if (net is null) return Usage(err, "no active IPv4 network was found.", 1);
            if (Has(options, "/json", "--json"))
            {
                @out.WriteLine(CliReports.OnOneLine(new NetworkReport(net.InterfaceLabel, net.AdapterName, net.LocalIp, net.Subnet,
                    net.Gateway, net.Dns, net.Wireless, net.LinkSpeed)));
                return 0;
            }
            @out.WriteLine("INTERFACE  " + TerminalText.Escape(net.InterfaceLabel));
            @out.WriteLine("LOCAL IP   " + net.LocalIp);
            @out.WriteLine("SUBNET     " + net.Subnet);
            @out.WriteLine("GATEWAY    " + (net.Gateway.Length == 0 ? "-" : net.Gateway));
            @out.WriteLine("DNS        " + (net.Dns.Length == 0 ? "-" : net.Dns));
            return 0;
        }

        /// <summary>
        /// Lists the saved Locations so a script or agent can find the name or ID /place takes.
        /// Notes are left out: they are free text, and nothing here needs them.
        /// </summary>
        internal static int RunLocations(List<string> positionals, Dictionary<string, string> options,
                                         TextWriter @out, TextWriter err)
        {
            if (positionals.Count > 0 || !Only(options, "/json", "--json"))
                return Usage(err, "/places takes no targets and accepts /json.");
            var found = LocationCatalog.ReadExisting(LocationService.Root, out string? error);
            if (error != null) return Usage(err, "Places are unavailable - " + Flatten(error), 1);
            var items = found.OrderBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
            if (Has(options, "/json", "--json"))
            {
                @out.WriteLine(CliReports.OnOneLine(items.Select(item =>
                    new LocationReport(item.Id, item.DisplayName, item.Customer, item.LastTargets, item.LastAdapter)).ToList()));
                return 0;
            }
            if (items.Count == 0) { @out.WriteLine("No Places yet."); return 0; }
            string Row(string name, string id, string customer, string targets) =>
                name.PadRight(items.Max(item => TerminalText.Escape(item.DisplayName).Length) + 2) + id.PadRight(34) + customer.PadRight(items.Max(item => TerminalText.Escape(item.Customer).Length) + 2) + targets;
            @out.WriteLine(Row("NAME", "ID", "CUSTOMER", "LAST TARGETS").TrimEnd());
            foreach (var item in items)
                @out.WriteLine(Row(TerminalText.Escape(item.DisplayName), item.Id, TerminalText.Escape(item.Customer), TerminalText.Escape(item.LastTargets)).TrimEnd());
            return 0;
        }

        internal static int RunVendor(List<string> positionals, Dictionary<string, string> options,
                                     TextWriter @out, TextWriter err)
        {
            if (!Only(options, "/json", "--json") || positionals.Count != 1) return Usage(err, "/vendor needs exactly one MAC address and accepts /json.");
            string normalized = new([.. positionals[0].Where(Uri.IsHexDigit)]);
            if (normalized.Length != 12) return Usage(err, "the MAC address must contain 12 hex digits.");
            OuiLookup.Load();
            string vendor = OuiLookup.GetVendor(positionals[0]);
            bool known = vendor.Length > 0;
            // An address a device made up for itself has no maker, and a scan says so. Group addresses are nobody's.
            if (!known && (Convert.ToByte(normalized.Substring(0, 2), 16) & 0x03) == 0x02) vendor = NetworkScanner.VendorRandomized;
            if (Has(options, "/json", "--json"))
            {
                string mac = string.Join(":", Enumerable.Range(0, 6).Select(i => normalized.Substring(i * 2, 2).ToUpperInvariant()));
                @out.WriteLine(CliReports.OnOneLine(new VendorReport(mac, vendor, known)));
            }
            else @out.WriteLine(vendor.Length == 0 ? "Unknown" : TerminalText.Escape(vendor));
            return known ? 0 : 3;
        }

        /// <summary>A saved run and the Location it came from, for the history command.</summary>
        private sealed record HistoryRun(ScanHistoryEntry Entry, string Location, HistoryStore Store);

        /// <summary>
        /// Lists the saved scans and then the speed tests, each newest first, or shows one by its number in that list or its scannedAt, in any
        /// scan output format or as a comparison with its baseline. Every Location is read unless /place names
        /// one. Nothing is written: retention the app would apply on load is applied here in memory only.
        /// </summary>
        internal static int RunHistory(List<string> positionals, Dictionary<string, string> options,
                                       TextWriter @out, TextWriter err)
        {
            if (Has(options, "/demo", "--demo")) return Usage(err, "history does not work with /demo.");
            if (positionals.Count > 1 || !Only(options, "/location", "--location", "/compare", "--compare", "/json", "--json",
                    "/csv", "--csv", "/html", "--html", "/table", "--table", "/format", "--format", "/export", "--export",
                    "/output", "--output", "/theme", "--theme", "/no-header", "--no-header", "/quiet", "--quiet"))
                return Usage(err, "/history takes at most one run, /place and /json, or with a run /compare and the scan output options.");
            bool compare = Has(options, "/compare", "--compare");
            if (positionals.Count == 0 && (compare || options.Keys.Any(name => !Eq(name, "/json") && !Eq(name, "--json") && !Eq(name, "/location") && !Eq(name, "--location"))))
                return Usage(err, "/compare and the export options need a run: killerscan history <run>.");

            var items = LocationCatalog.ReadExisting(LocationService.Root, out string? catalogError);
            if (catalogError != null) return Usage(err, "Places are unavailable - " + Flatten(catalogError), 1);
            var catalog = new LocationCatalog(LocationService.Root);
            var sources = new List<(string Name, string Path)>();
            if (Value(options, "/location", "--location") is { } locationText)
            {
                var info = ResolveLocation(locationText, items, out string? resolveError);
                if (info == null) return Usage(err, resolveError!);
                sources.Add((info.DisplayName, Path.Combine(catalog.DirectoryFor(info), "history.json")));
            }
            else if (items.Count > 0) sources.AddRange(items.Select(info => (info.DisplayName, Path.Combine(catalog.DirectoryFor(info), "history.json"))));
            // Before the first start moves it into the first Place, the history is the app-wide file.
            else sources.Add(("", Path.Combine(LocationService.Root, "history.json")));

            var runs = new List<HistoryRun>();
            foreach (var (name, path) in sources)
            {
                var store = new HistoryStore(path);
                store.LoadReadOnly();
                if (store.LoadError is { } loadError)
                    return Usage(err, "the history " + (name.Length > 0 ? "of \"" + name + "\" " : "") + "could not be read - " + Flatten(loadError), 1);
                runs.AddRange(store.Entries.Select(entry => new HistoryRun(entry, name, store)));
                var tests = new SpeedTestStore(Path.Combine(Path.GetDirectoryName(path)!, SpeedTestStore.FileName));
                tests.LoadReadOnly(store.Retention);
                // They are a file of their own, so the scans are listed without them.
                if (tests.Error is { } testError)
                    err.WriteLine(PaintErr("Warning: the speed tests " + (name.Length > 0 ? "of \"" + name + "\" " : "") + "are missing here, because they could not be read - " + Flatten(testError), AnsiBad));
                else runs.AddRange(tests.Tests.Select(test => new HistoryRun(ScanHistoryEntry.ForSpeedTest(test, tests), name, store)));
            }
            // The scans keep the numbers they had before speed tests were saved: 1 is the latest scan, as scripts expect.
            runs = [.. runs.OrderBy(run => run.Entry.IsSpeedTest).ThenByDescending(run => run.Entry.ScannedAt)];
            static string When(DateTimeOffset at) => at.ToString("o", CultureInfo.InvariantCulture);
            static string Kind(ScanHistoryEntry run) => run.Speed == null ? "scan" : "speedtest";
            static SavedSpeedReport? Figures(ScanHistoryEntry run) => run.Speed is not { } test ? null
                : new(test.Endpoint, test.DownloadMbps, test.UploadMbps, test.IdleLatencyMs, test.JitterMs, test.DownloadLoadedLatencyMs, test.UploadLoadedLatencyMs,
                    test.ElapsedSeconds, test.DownloadStreams, test.UploadStreams, test.BytesTransferred, test.Completed, test.Source);
            static string Measured(double? value, string unit) =>
                value is { } number ? number.ToString("0.##", CultureInfo.InvariantCulture) + " " + unit : "not measured";
            static string InWords(ScanHistoryEntry run) => run.Speed is not { } test ? run.DisplayName
                : (test.Name.Length > 0 ? test.Name : "Speed test") + ": " + Measured(test.DownloadMbps, "down") + ", " + Measured(test.UploadMbps, "up Mbps");

            if (positionals.Count == 0)
            {
                if (Has(options, "/json", "--json"))
                {
                    @out.WriteLine(CliReports.OnOneLine(runs.Select((run, index) => new RunReport(index + 1, When(run.Entry.ScannedAt), run.Location, run.Entry.Target,
                        run.Entry.Name, run.Entry.Devices.Count, run.Entry.Completion.ToString(), run.Entry.Adapter, Kind(run.Entry), Figures(run.Entry))).ToList()));
                    return 0;
                }
                if (runs.Count == 0) { @out.WriteLine("No saved scans yet."); return 0; }
                var rows = runs.Select((run, index) => new[]
                {
                    (index + 1).ToString(CultureInfo.InvariantCulture),
                    run.Entry.ScannedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                    TerminalText.Escape(run.Location), TerminalText.Escape(InWords(run.Entry)),
                    run.Entry.Speed != null ? "-" : run.Entry.Devices.Count.ToString(CultureInfo.InvariantCulture), run.Entry.Completion.ToString()
                }).ToList();
                string[] headers = ["#", "SCANNED", "PLACE", "SCAN", "DEVICES", "STATUS"];
                var width = headers.Select((header, c) => Math.Max(header.Length, rows.Max(row => row[c].Length))).ToArray();
                string Line(string[] cells) => string.Join("  ", cells.Select((cell, c) => c == cells.Length - 1 ? cell : cell.PadRight(width[c]))).TrimEnd();
                @out.WriteLine(Line(headers));
                @out.WriteLine(Line([.. width.Select(w => new string('-', w))]));
                foreach (var row in rows) @out.WriteLine(Line(row));
                return 0;
            }

            // A run is its number in the list or the scannedAt from /json, which stays put when a new scan lands.
            string wanted = positionals[0];
            HistoryRun? found;
            bool byNumber = int.TryParse(wanted, NumberStyles.None, CultureInfo.InvariantCulture, out int number);
            if (byNumber)
                found = number >= 1 && number <= runs.Count ? runs[number - 1] : null;
            else if (DateTimeOffset.TryParseExact(wanted, "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at))
            {
                var matches = runs.Where(run => run.Entry.ScannedAt == at).ToList();
                if (matches.Select(run => run.Location).Distinct().Count() > 1)
                    return Usage(err, "runs in more than one Place were saved at " + wanted + ". Add /place to pick one.");
                found = matches.FirstOrDefault();
            }
            else return Usage(err, "a run is its number from killerscan history or its scannedAt from history /json.");
            if (found == null) return Usage(err, "no saved scan is " + (byNumber ? "number " + wanted : "from " + wanted) + ".", 3);
            var entry = found.Entry;
            static DeviceReport Saved(HistoricalDevice device) =>
                new(device.IpAddress, device.Hostname, device.MacAddress, device.Vendor, device.DeviceType, device.OpenPorts);

            if (entry.Speed is { } speed)
            {
                if (!Only(options, "/location", "--location", "/json", "--json"))
                    return Usage(err, "this run is a speed test, which has no devices to compare or export. It accepts /place and /json.");
                if (Has(options, "/json", "--json"))
                {
                    @out.WriteLine(CliReports.Indented(new SavedRunReport(When(entry.ScannedAt), found.Location, entry.Target, entry.Name,
                        entry.Completion.ToString(), entry.Adapter, [], Kind(entry), Figures(entry))));
                    return 0;
                }
                void Fact(string label, string value) => @out.WriteLine(label.PadRight(24) + TerminalText.Escape(value));
                @out.WriteLine(TerminalText.Escape(entry.Name.Length > 0 ? entry.Name : "Speed test") + "  " + entry.ScannedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                if (found.Location.Length > 0) Fact("Place", found.Location);
                Fact("Download", Measured(speed.DownloadMbps, "Mbps"));
                Fact("Upload", Measured(speed.UploadMbps, "Mbps"));
                Fact("Idle latency", Measured(speed.IdleLatencyMs, "ms"));
                Fact("Jitter", Measured(speed.JitterMs, "ms"));
                Fact("Latency, downloading", Measured(speed.DownloadLoadedLatencyMs, "ms"));
                Fact("Latency, uploading", Measured(speed.UploadLoadedLatencyMs, "ms"));
                Fact("Server", speed.Server);
                if (speed.Source.Length > 0) Fact("Measured by", speed.Source);
                if (!speed.Completed) @out.WriteLine("A data limit ended this test early.");
                return 0;
            }

            if (compare)
            {
                if (!Only(options, "/location", "--location", "/compare", "--compare", "/json", "--json"))
                    return Usage(err, "/compare accepts /place and /json.");
                var comparison = found.Store.Compare(entry);
                // Without a baseline every device would come back as added, which a script would read as change.
                var baseline = comparison.Previous;
                IReadOnlyList<HistoricalDevice> added = baseline == null ? Array.Empty<HistoricalDevice>() : comparison.Added;
                var before = baseline?.Devices.GroupBy(device => device.Identity, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.Last(), StringComparer.OrdinalIgnoreCase)
                    ?? new Dictionary<string, HistoricalDevice>(StringComparer.OrdinalIgnoreCase);
                if (Has(options, "/json", "--json"))
                {
                    @out.WriteLine(CliReports.OnOneLine(new CompareReport(When(entry.ScannedAt), found.Location, entry.Target, entry.Completion.ToString(),
                        baseline == null ? null : new BaselineReport(When(baseline.ScannedAt), baseline.Target),
                        [.. added.Select(Saved)], [.. comparison.Removed.Select(Saved)],
                        [.. comparison.Changed.Select(device => new ChangedDeviceReport(device.IpAddress, device.Hostname, device.MacAddress,
                            device.Vendor, device.DeviceType, device.OpenPorts, before.TryGetValue(device.Identity, out var old) ? Saved(old) : null))])));
                    return 0;
                }
                string Stamp(ScanHistoryEntry run) => run.ScannedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                if (baseline == null)
                {
                    @out.WriteLine($"{Stamp(entry)} {TerminalText.Escape(entry.DisplayName)} has no earlier complete run of the same targets and checks to compare with.");
                    return 0;
                }
                @out.WriteLine($"{Stamp(entry)} {TerminalText.Escape(entry.DisplayName)} against {Stamp(baseline)} {TerminalText.Escape(baseline.DisplayName)}");
                if (entry.Completion != ScanCompletion.Complete) @out.WriteLine("This run did not finish, so nothing is counted as removed.");
                string Describe(HistoricalDevice device) => TerminalText.Escape(string.Join("  ", new[] { device.IpAddress, device.MacAddress, device.Hostname }
                    .Where(part => !string.IsNullOrEmpty(part))));
                string Ports(HistoricalDevice device) => device.OpenPorts.Count == 0 ? "none" : string.Join(",", device.OpenPorts);
                foreach (var device in added) @out.WriteLine("ADDED    " + Describe(device));
                foreach (var device in comparison.Removed) @out.WriteLine("REMOVED  " + Describe(device));
                foreach (var device in comparison.Changed)
                    @out.WriteLine("CHANGED  " + Describe(device) + (before.TryGetValue(device.Identity, out var old)
                        ? "  ports " + Ports(old) + " -> " + Ports(device) : ""));
                if (added.Count + comparison.Removed.Count + comparison.Changed.Count == 0) @out.WriteLine("No changes.");
                return 0;
            }

            bool quiet = Has(options, "/quiet", "--quiet"), noHeader = Has(options, "/no-header", "--no-header");
            string? exportPath = Value(options, "/export", "--export", "/output", "--output");
            if (exportPath != null && exportPath.Length == 0) return Usage(err, "/export needs a file path.");
            var (format, formatFromExtension) = ResolveFormat(options, Value(options, "/format", "--format"), exportPath);
            if (format.Length == 0) return Usage(err, "format must be table, csv, json, or html, with only one format selected.");
            string theme = Value(options, "/theme", "--theme") ?? "dark";
            if (!IsHtmlTheme(theme)) return Usage(err, HtmlThemeUsage);
            var devices = entry.Devices.Select(saved => new NetworkDevice
            {
                IpAddress = saved.IpAddress, Hostname = saved.Hostname, MacAddress = saved.MacAddress,
                Vendor = saved.Vendor, DeviceType = saved.DeviceType, OpenPorts = [.. saved.OpenPorts]
            }).OrderBy(device => device.IpSortKey).ToList();
            string body = format switch
            {
                "json" => CliReports.Indented(new SavedRunReport(When(entry.ScannedAt), found.Location, entry.Target, entry.Name,
                    entry.Completion.ToString(), entry.Adapter, [.. entry.Devices.Select(Saved)], Kind(entry), null)),
                // The report is dated when the run happened, the way History's own HTML export is.
                "html" => ReportExport.BuildSnapshotHtml(devices, entry.Target, theme.Equals("98se", StringComparison.OrdinalIgnoreCase) ? "se98" : theme.ToLowerInvariant(),
                    entry.ScannedAt, entry.Completion, location: found.Location, adapter: entry.Adapter),
                _ => Render(format, devices, entry.Target, theme, noHeader)
            };
            if (!quiet)
            {
                bool showTable = _outAnsi && (format == "table" || formatFromExtension);
                @out.WriteLine(showTable ? Table(devices, !noHeader, ansi: true) : _outAnsi ? ConsoleSafe(body) : body);
            }
            if (exportPath != null)
            {
                try
                {
                    string full = Path.GetFullPath(exportPath);
                    string? dir = Path.GetDirectoryName(full);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    ExportFile.WriteText(full, body, new UTF8Encoding(false));
                    if (!quiet) err.WriteLine(PaintErr("Wrote " + full, AnsiGood));
                }
                catch (Exception ex) { err.WriteLine(PaintErr("Error: could not write the export - " + Flatten(ex.Message), AnsiBad)); return 1; }
            }
            return 0;
        }

        private static int RunPing(List<string> positionals, Dictionary<string, string> options,
                                   TextWriter @out, TextWriter err)
        {
            if (positionals.Count != 1 || !Only(options, "/count", "--count", "/json", "--json"))
                return Usage(err, "/ping needs one IPv4 address or hostname and accepts /count and /json.");
            if (!TryResolveIPv4(positionals[0], out var address)) return Usage(err, "the ping target could not be resolved.");
            int count = ParsePositive(options, "/count", "--count");
            if (count == -1 || count > 20) return Usage(err, "/count must be from 1 to 20.");
            if (count == 0) count = 4;
            var replies = new List<PingSample>();
            for (int i = 1; i <= count; i++)
            {
                long? latency = ConnectionChecks.PingAsync(address).GetAwaiter().GetResult();
                replies.Add(new PingSample { Sequence = i, Address = address.ToString(), Success = latency.HasValue, LatencyMs = latency });
            }
            int received = replies.Count(reply => reply.Success);
            var result = new PingReport(positionals[0], address.ToString(), count, received, 100d * (count - received) / count, replies);
            if (Has(options, "/json", "--json")) @out.WriteLine(CliReports.OnOneLine(result));
            else
            {
                foreach (var reply in replies) @out.WriteLine(reply.Success ? $"Reply from {address}: {reply.LatencyMs} ms" : $"No reply from {address}");
                @out.WriteLine($"Sent {count}, received {received}, lost {count - received} ({result.LossPercent:0.#}%).");
            }
            return received > 0 ? 0 : 3;
        }

        private static int RunTrace(List<string> positionals, Dictionary<string, string> options,
                                    TextWriter @out, TextWriter err)
        {
            if (positionals.Count != 1 || !Only(options, "/max-hops", "--max-hops", "/json", "--json"))
                return Usage(err, "/trace needs one IPv4 address or hostname and accepts /max-hops and /json.");
            if (!TryResolveIPv4(positionals[0], out var address)) return Usage(err, "the trace target could not be resolved.");
            int maxHops = ParsePositive(options, "/max-hops", "--max-hops");
            if (maxHops == -1 || maxHops > 64) return Usage(err, "/max-hops must be from 1 to 64.");
            if (maxHops == 0) maxHops = 30;
            var hops = new List<TraceSample>();
            ConnectionChecks.TraceAsync(address, maxHops, hop => hops.Add(new TraceSample
            {
                Hop = hop.Ttl, Address = hop.Address?.ToString(), LatencyMs = hop.Latency, Arrived = hop.Arrived
            }), CancellationToken.None).GetAwaiter().GetResult();
            if (Has(options, "/json", "--json")) @out.WriteLine(CliReports.OnOneLine(new TraceReport(positionals[0], address.ToString(), hops)));
            else foreach (var hop in hops) @out.WriteLine($"{hop.Hop,2}  {hop.Address ?? "*"}  {(hop.LatencyMs.HasValue ? hop.LatencyMs + " ms" : "*")}");
            return hops.Any(hop => hop.Arrived) ? 0 : 3;
        }

        /// <summary>The reverse DNS name, or empty when the lookup fails or outlasts <paramref name="timeout"/>. An unreachable
        /// DNS server, the case diagnose exists for, would otherwise hold the command through the resolver's retries.</summary>
        internal static string ReverseName(IPAddress address, Func<IPAddress, Task<IPHostEntry>> lookup, TimeSpan timeout)
        {
            Task<IPHostEntry> pending;
            try { pending = lookup(address); } catch { return ""; }
            try
            {
                if (!pending.Wait(timeout)) { _ = pending.ContinueWith(t => _ = t.Exception, TaskScheduler.Default); return ""; }
                return pending.Result.HostName ?? "";
            }
            catch { return ""; }
        }

        private static int RunDiagnose(List<string> positionals, Dictionary<string, string> options,
                                       TextWriter @out, TextWriter err)
        {
            if (positionals.Count != 1 || !Only(options, "/ports", "--ports", "/json", "--json"))
                return Usage(err, "/diagnose needs one IPv4 address or hostname and accepts /ports and /json.");
            if (!TryResolveIPv4(positionals[0], out var address)) return Usage(err, "the diagnostic target could not be resolved.");
            int[] ports = ParsePorts(Value(options, "/ports", "--ports")) ?? [22, 80, 443, 445, 3389];
            if (ports.Length == 0) return Usage(err, "/ports must be comma-separated numbers from 1 to 65535.");
            string reverse = ReverseName(address, Dns.GetHostEntryAsync, TimeSpan.FromSeconds(3));
            long? ping = ConnectionChecks.PingAsync(address).GetAwaiter().GetResult();
            var route = ConnectionChecks.Route(address);
            var checks = ports.Select(port => new PortReport(port, ConnectionChecks.TcpAsync(address, port, CancellationToken.None).GetAwaiter().GetResult())).ToList();
            if (Has(options, "/json", "--json"))
                @out.WriteLine(CliReports.OnOneLine(new DiagnoseReport(positionals[0], address.ToString(), reverse, ping, route?.Interface, route?.NextHop, checks)));
            else
            {
                @out.WriteLine("ADDRESS     " + address);
                @out.WriteLine("REVERSE DNS " + (reverse.Length == 0 ? "-" : TerminalText.Escape(reverse)));
                @out.WriteLine("PING        " + (ping.HasValue ? ping + " ms" : "no reply"));
                @out.WriteLine("ROUTE       " + TerminalText.Escape((route?.Interface ?? "-") + (string.IsNullOrEmpty(route?.NextHop) ? "" : " via " + route?.NextHop)));
                foreach (var check in checks) @out.WriteLine($"TCP {check.Port,-5} {(check.Open ? "open" : "closed")}");
            }
            return ping.HasValue || checks.Any(check => check.Open) ? 0 : 3;
        }

        private static int RunWatch(List<string> positionals, Dictionary<string, string> options,
                                    TextWriter @out, TextWriter err)
        {
            if (positionals.Count == 0 || !Only(options, "/count", "--count", "/interval", "--interval", "/json", "--json", "/max-seconds", "--max-seconds"))
                return Usage(err, "/watch needs one to 16 IPv4 addresses and accepts /count, /interval, /max-seconds and /json.");
            if (!ConnectionChecks.TryTargets(string.Join(",", positionals), out var targets))
                return Usage(err, "/watch needs one to 16 IPv4 addresses.");
            int count = ParsePositive(options, "/count", "--count");
            int interval = ParsePositive(options, "/interval", "--interval");
            int maximumSeconds = ParsePositive(options, "/max-seconds", "--max-seconds");
            if (count == -1 || count > 60) return Usage(err, "/count must be from 1 to 60.");
            if (interval == -1 || interval > 60) return Usage(err, "/interval must be from 1 to 60 seconds.");
            if (maximumSeconds == -1 || maximumSeconds > 600) return Usage(err, "/max-seconds must be from 1 to 600 seconds.");
            if (count == 0) count = 4;
            if (interval == 0) interval = 1;
            var samples = new List<PingSample>();
            using var deadline = new CancellationTokenSource();
            if (maximumSeconds > 0) deadline.CancelAfter(TimeSpan.FromSeconds(maximumSeconds));
            bool stoppedEarly = false;
            for (int sequence = 1; sequence <= count; sequence++)
            {
                foreach (var target in targets)
                {
                    if (deadline.IsCancellationRequested) { stoppedEarly = true; break; }
                    // A ping still waiting on its timeout when the cap runs out is dropped, so
                    // /max-seconds is a hard limit rather than one ping's timeout late.
                    var ping = ConnectionChecks.PingAsync(target);
                    if (Task.WaitAny(ping, Task.Delay(Timeout.Infinite, deadline.Token)) != 0) { stoppedEarly = true; break; }
                    long? latency = ping.GetAwaiter().GetResult();
                    samples.Add(new PingSample { Sequence = sequence, Address = target.ToString(), Success = latency.HasValue, LatencyMs = latency });
                }
                if (stoppedEarly) break;
                if (sequence < count && deadline.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(interval))) { stoppedEarly = true; break; }
            }
            if (Has(options, "/json", "--json")) @out.WriteLine(CliReports.OnOneLine(new WatchReport(count, interval, stoppedEarly, samples)));
            else if (stoppedEarly) err.WriteLine($"Stopped at the /max-seconds limit after {samples.Count} sample(s).");
            if (!Has(options, "/json", "--json")) foreach (var sample in samples) @out.WriteLine($"{sample.Sequence,2}  {sample.Address,-15}  {(sample.Success ? sample.LatencyMs + " ms" : "no reply")}");
            return samples.Any(sample => sample.Success) ? 0 : 3;
        }

        /// <summary>The MAC address of this network's router, or empty. Tests answer for it.</summary>
        internal static Func<string> CurrentGateway { get; set; } = ScanNetwork.CurrentGatewayMac;

        internal static int RunSpeedTest(List<string> positionals, Dictionary<string, string> options,
                                        TextWriter @out, TextWriter err)
        {
            if (Value(options, "/record", "--record") is { } resultFile)
                return RecordSpeedTest(resultFile, positionals, options, @out, err);
            if (positionals.Count > 0 || !Only(options, "/json", "--json"))
                return Usage(err, "/speedtest takes no target and accepts /json. With /record it saves a finished test and also accepts /place.");
            var result = new SpeedTestEngine().RunAsync(new SpeedTestOptions(), null, CancellationToken.None).GetAwaiter().GetResult();
            var output = new SpeedReport(result.Endpoint.ToString(), result.Download.Mbps, result.Upload.Mbps, result.IdleLatencyMs, result.JitterMs,
                result.Download.LoadedLatencyMs, result.Upload.LoadedLatencyMs, result.Elapsed.TotalSeconds);
            if (Has(options, "/json", "--json")) @out.WriteLine(CliReports.OnOneLine(output));
            else
            {
                @out.WriteLine($"Download  {output.DownloadMbps:0.##} Mbps");
                @out.WriteLine($"Upload    {output.UploadMbps:0.##} Mbps");
                @out.WriteLine($"Latency   {output.IdleLatencyMs:0.##} ms");
                @out.WriteLine($"Jitter    {output.JitterMs:0.##} ms");
            }
            return 0;
        }

        /// <summary>
        /// Saves a finished speed test to a Place's History. It measures nothing and sends nothing. Without /place it goes to the
        /// one Place that knows this network's router, and to none when there isn't exactly one: a result is never guessed into
        /// another site's History.
        /// </summary>
        private static int RecordSpeedTest(string path, List<string> positionals, Dictionary<string, string> options, TextWriter @out, TextWriter err)
        {
            if (positionals.Count > 0 || !Only(options, "/record", "--record", "/location", "--location", "/json", "--json"))
                return Usage(err, "/speedtest /record takes one file and accepts /place and /json.");
            if (SpeedTestResultFile.Read(path, out string? fileError) is not { } test) return Usage(err, fileError!);
            var items = LocationCatalog.ReadExisting(LocationService.Root, out string? catalogError);
            if (catalogError != null) return Usage(err, "Places are unavailable - " + Flatten(catalogError), 1);
            LocationInfo? place;
            if (Value(options, "/location", "--location") is { } wanted)
            {
                place = ResolveLocation(wanted, items, out string? resolveError);
                if (place == null) return Usage(err, resolveError!);
            }
            else
            {
                var known = LocationCatalog.Matching(items, CurrentGateway());
                if (known.Count > 1)
                    return Usage(err, "nothing was saved, because more than one Place knows this network's router: "
                        + string.Join(", ", known.Select(item => item.DisplayName)) + ". Name one with /place.", 3);
                if (known.Count == 0)
                    return Usage(err, "nothing was saved, because no Place knows this network's router. Scan this network in KillerScan once, or name a Place with /place.", 3);
                place = known[0];
            }
            // The Place's own history setting decides how long the test is kept, so it has to be readable.
            string folder = new LocationCatalog(LocationService.Root).DirectoryFor(place);
            var history = new HistoryStore(Path.Combine(folder, "history.json"));
            history.LoadReadOnly();
            if (history.LoadError is { } unreadable) return Usage(err, $"the history of \"{place.DisplayName}\" could not be read - {Flatten(unreadable)}", 1);
            var store = new SpeedTestStore(Path.Combine(folder, SpeedTestStore.FileName));
            switch (store.Add(test, history.Retention, out bool added))
            {
                case AdoptResult.Failed: return Usage(err, "the speed test could not be saved - " + Flatten(store.Error), 1);
                case AdoptResult.NotRetained:
                    return Usage(err, $"the speed test was not saved, because the history setting of \"{place.DisplayName}\" would delete it at once.", 1);
            }
            if (Has(options, "/json", "--json"))
                @out.WriteLine(CliReports.OnOneLine(new SpeedSavedReport(true, added, place.DisplayName, test.StartedAt.ToString("o", CultureInfo.InvariantCulture))));
            else
                @out.WriteLine((added ? "Saved to History in " : "Already in the History of ") + TerminalText.Escape(place.DisplayName) + ".");
            return 0;
        }

        private static bool TryResolveIPv4(string target, out IPAddress address)
        {
            if (IPAddress.TryParse(target, out address!) && address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) return true;
            try
            {
                address = Dns.GetHostAddresses(target).First(candidate => candidate.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
                return true;
            }
            catch { address = IPAddress.None; return false; }
        }

        private static bool Only(Dictionary<string, string> options, params string[] allowed) =>
            options.Keys.All(key => allowed.Any(name => Eq(key, name)));

        /// <summary>How long one startup step of a command-line scan may take before the run
        /// gives up and names it. Generous: the slowest normal step, a Locations load from a
        /// network share, takes a few seconds.</summary>
        internal static readonly TimeSpan StartupStallLimit = TimeSpan.FromSeconds(60);

        private static int RunDevices(List<string> positionals, Dictionary<string, string> options,
                                      TextWriter @out, TextWriter err, bool probe)
        {
            bool quiet = Has(options, "/quiet", "--quiet");
            bool quick = Has(options, "/quick", "--quick");
            bool progress = Has(options, "/progress", "--progress");
            bool terminalProgress = Has(options, "/terminal-progress");
            bool noHeader = Has(options, "/no-header", "--no-header");
            bool failEmpty = Has(options, "/fail-empty", "--fail-empty");
            string? exportPath = Value(options, "/export", "--export", "/output", "--output");
            var (format, formatFromExtension) = ResolveFormat(options, Value(options, "/format", "--format"), exportPath);
            if (format.Length == 0) return Usage(err, "format must be table, csv, json, or html, with only one format selected.");
            if (exportPath != null && exportPath.Length == 0) return Usage(err, "/export needs a file path.");
            IPAddress? probeIp = null;
            if (probe && positionals.Count != 1) return Usage(err, "/probe needs exactly one IPv4 address.");
            if (probe && (!IPAddress.TryParse(positionals[0], out probeIp) || probeIp.GetAddressBytes().Length != 4))
                return Usage(err, "/probe currently accepts an IPv4 address, not a hostname.");

            // Screenshot mode: same fabricated-network generator the GUI's --demo uses, so the
            // console output never shows a real environment. Scan only; no network is touched.
            bool demo = Has(options, "/demo", "--demo");
            if (demo && probe) return Usage(err, "/demo works with /scan only.");
            DemoScan? demoScan = demo ? DemoData.Generate(new Random()) : null;

            // One scan in fifty once sat for minutes before printing anything, with no CPU and no
            // sockets. Until the scan reports its first status, each step must finish within
            // StartupStallLimit, or the run ends with a message naming the step instead of hanging
            // the RMM job that started it.
            using var watchdog = new StallWatchdog(StartupStallLimit, step =>
            {
                try
                {
                    err.WriteLine(PaintErr($"KillerScan stalled for {StartupStallLimit.TotalSeconds:0} seconds while {step}. Run it again, and if it stalls again, send this line.", AnsiBad));
                    err.Flush();
                }
                catch { }
                Environment.Exit(3);
            });
            watchdog.Step("detecting the local network");

            string targetText = string.Join(",", positionals);
            ScanTargetResult? parsed = null;
            if (!probe && !demo)
            {
                if (targetText.Length == 0)
                {
                    var local = LocalNetwork.Detect();
                    if (local is null) return Usage(err, "no active IPv4 network was found. Give a target such as /scan 192.168.1.0/24.");
                    targetText = local.Subnet;
                }
                else LocalNetwork.Detect();
                parsed = ScanTargets.Parse(targetText);
                if (!parsed.Ok) return Usage(err, parsed.Error == TargetError.TooLarge
                    ? $"that is {parsed.Detail} addresses; the ceiling is {ScanTargets.MaxAddresses:N0}."
                    : $"\"{parsed.Detail}\" is not a CIDR block, host, or range.");
            }

            int timeout = ParsePositive(options, "/timeout", "--timeout");
            if (timeout == -1) return Usage(err, "/timeout must be a positive number of seconds.");
            int limit = ParsePositive(options, "/limit", "--limit");
            if (limit == -1) return Usage(err, "/limit must be a positive integer.");
            string theme = Value(options, "/theme", "--theme") ?? "dark";
            if (!IsHtmlTheme(theme)) return Usage(err, HtmlThemeUsage);
            int[]? ports = ParsePorts(Value(options, "/ports", "--ports"));
            if (ports != null && ports.Length == 0) return Usage(err, "/ports must be comma-separated numbers from 1 to 65535.");

            if (!ParseSkip(Value(options, "/skip", "--skip"), out var scanOptions, out string? skipError))
                return Usage(err, skipError!);

            // With /adapter every probe leaves through that adapter, and only its own network can
            // be scanned. Without it Windows picks the route, as before.
            ScanBinding? binding = null;
            if (Value(options, "/adapter", "--adapter") is { } adapterText)
            {
                if (demo) return Usage(err, "/adapter does not work with /demo.");
                binding = ResolveAdapter(adapterText, ScanBinding.Available(), out string? adapterError);
                if (binding == null) return Usage(err, adapterError!);
                var reach = probe ? [probeIp!] : parsed!.Addresses;
                if (OffLinkTarget(binding, reach, out string? offLink)) return Usage(err, offLink!);
            }

            // With /place both commands apply its names and types. Only a scan records
            // history and updates Known; a probe changes no saved Location data.
            // Without it, nothing saved is read and nothing is written.
            string? locationText = Value(options, "/location", "--location");
            LocationData? location = null;
            if (locationText != null)
            {
                if (demo) return Usage(err, "/place does not work with /demo.");
                watchdog.Step("loading Places");
                if (!LocationService.Loaded) LocationService.Load(PlaceNames.First);
                if (LocationService.LoadError is { } locationError)
                    return Usage(err, "Places are unavailable - " + Flatten(locationError), 1);
                var info = ResolveLocation(locationText, LocationService.Items, out string? resolveError);
                if (info == null) return Usage(err, resolveError!);
                location = LocationService.Get(info);
            }

            watchdog.Step("loading the vendor list");
            OuiLookup.Load();
            using var cts = new CancellationTokenSource();
            void OnCancel(object? sender, ConsoleCancelEventArgs e) { e.Cancel = true; cts.Cancel(); }
            try { Console.CancelKeyPress += OnCancel; } catch { }

            // How far the scan came, for the message of one that stops at its time limit.
            ScanStage? stage = null;
            int percent = 0;
            string? stopped = null;
            var scanner = new NetworkScanner
            {
                ManualTypes = mac => location?.Overrides.Get(mac),
                Completed = device => location?.Devices.Apply(device),
                Binding = binding
            };
            AttachProgress(scanner, err, terminalProgress, progress && !quiet);
            scanner.StatusChanged += status => { stage = status.Stage; watchdog.Disarm(); };
            scanner.ProgressChanged += reached => percent = Math.Max(percent, reached);
            string target = probe ? positionals[0] : demo ? demoScan!.Subnet : parsed!.Summary;
            string suffix = probe ? "..." : $" ({(demo ? 254 : parsed!.Addresses.Count):N0} addresses)...";
            string verb = probe ? "deep-probing " : "scanning ";
            // Interactive console gets the animated spinner on the same line, with the target in
            // the IP color and the spinner glyph in the MAC color; a redirected stderr gets the
            // plain one-shot line so logs stay clean. Prefixed with the BrandPrefix so a driving
            // process (Cojack, etc.) that reads stderr can see which tool is running the scan.
            Spinner? spinner = null;
            if (!quiet && !progress)
            {
                if (_errAnsi)
                    spinner = new Spinner(err, BrandPrefix(true) + verb + AnsiIp + target + AnsiReset + suffix,
                        (BrandPrefix(false) + verb + target + suffix).Length);
                else err.WriteLine(BrandPrefix(false) + verb + target + suffix);
            }

            List<NetworkDevice> devices;
            if (demo)
            {
                // A short beat so the spinner is visible (and screenshottable), then the
                // fabricated device list - nothing on the wire.
                watchdog.Disarm();
                if (spinner != null) Thread.Sleep(1500);
                spinner?.Dispose(); spinner = null;
                try { Console.CancelKeyPress -= OnCancel; } catch { }
                devices = [.. demoScan!.Devices];
            }
            else
            try
            {
                watchdog.Step(probe ? "starting the probe" : "flushing the DNS cache and starting the scan");
                Task<List<NetworkDevice>> operation = probe
                    ? ProbeAsListAsync(scanner, probeIp!.ToString(), scanOptions, cts.Token)
                    : scanner.ScanSubnetAsync(targetText, cts.Token, scanOptions, fullScan: !quick);
                watchdog.Disarm();
                if (timeout > 0)
                {
                    var deadline = Task.Delay(TimeSpan.FromSeconds(timeout));
                    if (Task.WhenAny(operation, deadline).GetAwaiter().GetResult() != operation)
                    {
                        var (reached, doing) = (percent, stage);
                        cts.Cancel();
                        // The canceled scan lets go of its devices first, so nothing changes them while they're written.
                        bool ended = Task.WhenAny(operation, Task.Delay(StopWait)).GetAwaiter().GetResult() == operation;
                        spinner?.Dispose(); spinner = null;
                        if (probe)
                        {
                            err.WriteLine(PaintErr($"Operation timed out after {Seconds(timeout)}.", AnsiBad));
                            return 1;
                        }
                        // The last device can come in while the limit runs out, and then it is a whole scan.
                        if (!ended || operation.Status != TaskStatus.RanToCompletion)
                        {
                            var soFar = scanner.FoundSoFar(out var notChecked);
                            stopped = StoppedEarly(timeout, reached, doing, soFar.Count, notChecked);
                            if (location?.Info is { } unrecorded) stopped += $" The run isn't in the history of {unrecorded.DisplayName}, because it isn't a whole scan.";
                            operation = Task.FromResult(soFar);
                        }
                    }
                }
                devices = operation.GetAwaiter().GetResult();
                // What each discovery phase found, so a report of a wrong count says which pass
                // lost the hosts. Stderr, so it never lands in an exported or piped result.
                if (!quiet && !probe && stopped == null && scanner.DiscoverySummary.Length > 0)
                {
                    err.WriteLine("Discovery: " + scanner.DiscoverySummary + ".");
                    if (scanner.DiscoveryDetail.Length > 0)
                        err.WriteLine("Discovery detail: " + scanner.DiscoveryDetail + ".");
                }
            }
            catch (OperationCanceledException)
            {
                spinner?.Dispose(); spinner = null;
                err.WriteLine(PaintErr("Operation canceled.", AnsiBad));
                return 1;
            }
            finally
            {
                spinner?.Dispose();
                try { Console.CancelKeyPress -= OnCancel; } catch { }
            }

            // History and the Known list get everything the scan found, before display filters. A scan that stopped
            // early is recorded by neither, as in the window: a device it never reached would read as gone.
            if (location != null && !probe && !demo && stopped == null)
            {
                string adapter = binding?.InterfaceName ?? string.Empty;
                ScanNetwork network;
                try { network = ScanNetwork.Identify(targetText, adapter.Length > 0 ? adapter : ScanNetwork.RouteAdapter(targetText), ScanNetwork.Macs(devices)); }
                catch (Exception ex) when (ex is not OutOfMemoryException) { network = ScanNetwork.Unknown; }
                // The Location can be deleted in the app while this scan runs. Writing then would
                // recreate its folder as an orphan nobody can open, so the run is not recorded.
                if (location.Info is { } info && !LocationService.StillExists(info.Id))
                    err.WriteLine(PaintErr("Warning: Place \"" + info.DisplayName + "\" was deleted during the scan, so the run was not recorded.", AnsiBad));
                else
                    RecordToLocation(location, parsed!.Summary, targetText, devices, quick, err, quiet, terminalProgress, scanOptions, adapter, network);
            }

            devices = ApplyFilters(devices, options, ports);
            var sorted = ApplySort(devices, Value(options, "/sort", "--sort"),
                Has(options, "/descending", "--descending", "/desc", "--desc"), err);
            if (sorted is null) return 2;
            devices = sorted;
            if (limit > 0) devices = [.. devices.Take(limit)];

            string label = probe ? positionals[0] : demo ? demoScan!.Subnet : parsed!.Summary;
            // The plain body is what exports and pipes receive; an interactive console gets the
            // colorized table instead. That includes the case where the format is csv/json/html
            // only because the /export extension picked it - the FILE gets that format, but raw
            // CSV on a live console helps nobody. An EXPLICIT /csv, /json or /format choice is
            // honored on stdout as-is (that is the scripting contract), just without colors.
            string body = Render(format, devices, label, theme, noHeader, stopped == null ? ScanCompletion.Complete : ScanCompletion.Partial);
            bool showTable = _outAnsi && (format == "table" || formatFromExtension);
            // On a live console, device-chosen text (a hostname with ESC sequences) must not reach
            // the terminal as control codes, so an explicit format is shown with them written as
            // \xNN. Line breaks and tabs stay. Redirected output and exported files are untouched.
            if (!quiet)
                @out.WriteLine(showTable ? Table(devices, !noHeader, ansi: true) : _outAnsi ? ConsoleSafe(body) : body);
            // Said even with /quiet: it is the one thing the rows can't show.
            if (stopped != null) err.WriteLine(PaintErr(stopped, AnsiBad));
            if (exportPath != null)
            {
                try
                {
                    string full = Path.GetFullPath(exportPath);
                    string? dir = Path.GetDirectoryName(full);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    ExportFile.WriteText(full, body, new UTF8Encoding(false));
                    if (!quiet) err.WriteLine(PaintErr("Wrote " + full, AnsiGood));
                }
                catch (Exception ex) { err.WriteLine(PaintErr("Error: could not write the export - " + Flatten(ex.Message), AnsiBad)); return 1; }
            }
            if (!quiet)
            {
                err.WriteLine($"{devices.Count} matching device{(devices.Count == 1 ? "" : "s")}.");
                if (stopped == null) err.WriteLine(PaintErr("KillerScan complete.", AnsiGood));
                // Interactive consoles only.
                if (_errAnsi) (err is LogWriter log ? log.Console : err).WriteLine(PaintErr("Press ENTER to exit", AnsiDim));
            }
            return stopped != null ? StoppedAtLimit : devices.Count == 0 && failEmpty ? 3 : 0;
        }

        /// <summary>Exit code of a scan that reached /timeout: the rows are what it had found by then.</summary>
        internal const int StoppedAtLimit = 4;

        // How long a scan canceled at its limit gets to end before its devices are read anyway.
        private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(2);

        private static string Seconds(int count) => count == 1 ? "1 second" : count + " seconds";

        /// <summary>What a scan that reached /timeout says: how far it came, what it had found, and which of those
        /// devices it hadn't checked yet.</summary>
        private static string StoppedEarly(int timeout, int percent, ScanStage? stage, int found, List<string> notChecked)
        {
            const int named = 10;
            string doing = stage switch
            {
                null => "before it could send anything",
                ScanStage.Discovering => $"{percent}% through, while it was still looking for devices",
                ScanStage.ResolvingMacs => $"{percent}% through, while it was reading MAC addresses",
                ScanStage.ResolvingHosts => $"{percent}% through, while it was looking up names",
                _ => $"{percent}% through, while it was checking the devices it found",
            };
            // The first words are the ones a timeout has always had, for whoever looks for them (KillerMCP does).
            string text = $"Operation timed out after {Seconds(timeout)}, {doing}. It had found {(found == 0 ? "no" : found.ToString())} device{(found == 1 ? "" : "s")} by then.";
            if (notChecked.Count > 0)
                text += (notChecked.Count == 1 ? (found == 1 ? " It" : " 1 of them") + " wasn't checked yet, so its details are missing: "
                        : $" {notChecked.Count} of them weren't checked yet, so their details are missing: ")
                    + string.Join(", ", notChecked.Take(named)) + (notChecked.Count > named ? $" and {notChecked.Count - named} more" : "") + ".";
            return text + " A longer /timeout scans the whole range.";
        }

        private static async Task<List<NetworkDevice>> ProbeAsListAsync(
            NetworkScanner scanner, string ip, ScanOptions options, CancellationToken cancellationToken)
        {
            return [await scanner.DeepProbeHostAsync(ip, cancellationToken, options)];
        }

        private static List<NetworkDevice> ApplyFilters(List<NetworkDevice> devices,
            Dictionary<string, string> options, int[]? ports)
        {
            string? text = Value(options, "/filter", "--filter");
            string? type = Value(options, "/type", "--type");
            string? vendor = Value(options, "/vendor-filter", "--vendor-filter");
            IEnumerable<NetworkDevice> query = devices;
            if (!string.IsNullOrWhiteSpace(text)) query = query.Where(d => SearchText(d).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
            if (!string.IsNullOrWhiteSpace(type)) query = query.Where(d => d.DeviceType.IndexOf(type, StringComparison.OrdinalIgnoreCase) >= 0);
            if (!string.IsNullOrWhiteSpace(vendor)) query = query.Where(d => d.Vendor.IndexOf(vendor, StringComparison.OrdinalIgnoreCase) >= 0);
            if (ports is { Length: > 0 }) query = query.Where(d => ports.Any(d.OpenPorts.Contains));
            return [.. query];
        }

        private static List<NetworkDevice>? ApplySort(List<NetworkDevice> devices, string? field,
            bool descending, TextWriter err)
        {
            field = (field ?? "ip").ToLowerInvariant();
            Func<NetworkDevice, object>? key = field switch
            {
                "ip" => d => d.IpSortKey, "hostname" or "host" => d => d.Hostname,
                "mac" => d => d.MacAddress, "vendor" => d => d.Vendor,
                "type" => d => d.DeviceType, "ports" => d => d.OpenPorts.Count, _ => null,
            };
            if (key is null) { err.WriteLine("Error: /sort must be ip, hostname, mac, vendor, type, or ports."); return null; }
            return descending ? [.. devices.OrderByDescending(key)] : [.. devices.OrderBy(key)];
        }

        private static string ConsoleSafe(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (char character in text)
                if ((character < 0x20 && character is not ('\r' or '\n' or '\t')) || character is >= (char)0x7f and <= (char)0x9f)
                    result.Append("\\x").Append(((int)character).ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
                else result.Append(character);
            return result.ToString();
        }

        internal static string Render(string format, List<NetworkDevice> devices, string label,
                                     string theme, bool noHeader, ScanCompletion completion = ScanCompletion.Complete) => format switch
        {
            "csv" => Csv(devices, !noHeader),
            "json" => JsonSerializer.Serialize(devices, new JsonSerializerOptions { WriteIndented = true }),
            "html" => ReportExport.BuildSnapshotHtml(devices, label, theme.Equals("98se", StringComparison.OrdinalIgnoreCase) ? "se98" : theme.ToLowerInvariant(),
                DateTimeOffset.Now, completion),
            _ => Table(devices, !noHeader),
        };

        internal static string Table(List<NetworkDevice> devices, bool header, bool ansi = false)
        {
            string[] headers = ["IP ADDRESS", "HOSTNAME", "MAC ADDRESS", "VENDOR", "TYPE", "OPEN PORTS"];
            var rows = devices.Select(d => new[] { d.IpAddress, d.Hostname, d.MacAddress, d.Vendor, d.DeviceType, d.OpenPortsDisplay }
                .Select(TerminalText.Escape).ToArray()).ToList();
            foreach (var row in rows) row[3] = Clip(row[3], 32);
            var width = new int[headers.Length];
            for (int c = 0; c < headers.Length; c++)
            { width[c] = header ? headers[c].Length : 0; foreach (var row in rows) width[c] = Math.Max(width[c], (row[c] ?? "").Length); }
            var sb = new StringBuilder();
            // Colors wrap the ALREADY-PADDED cell so escape codes never disturb column alignment.
            string ColorFor(int c) => c switch
            {
                0 => AnsiIp, 1 => AnsiHost, 2 => AnsiMac, 4 => AnsiType, 5 => AnsiPorts, _ => "",
            };
            void Row(string[] cells, string forceColor)
            {
                for (int c = 0; c < cells.Length; c++)
                {
                    string cell = c == cells.Length - 1 ? cells[c] ?? "" : (cells[c] ?? "").PadRight(width[c]) + "  ";
                    string color = forceColor.Length > 0 ? forceColor : ColorFor(c);
                    sb.Append(ansi && color.Length > 0 ? color + cell + AnsiReset : cell);
                }
                sb.AppendLine();
            }
            if (header)
            {
                Row(headers, ansi ? "\x1b[1;37m" : "");
                Row([.. width.Select(w => new string('-', w))], ansi ? AnsiDim : "");
            }
            foreach (var row in rows) Row(row, "");
            return sb.ToString().TrimEnd();
        }

        internal static string Csv(List<NetworkDevice> devices, bool header)
        {
            var sb = new StringBuilder();
            if (header) sb.AppendLine(ReportExport.CsvHeader);
            foreach (var d in devices) sb.AppendLine(string.Join(",", ReportExport.CsvValues(d).Select(CsvCell)));
            return sb.ToString().TrimEnd();
        }

        private static string CsvCell(string? value)
        { value = ReportExport.SpreadsheetSafeValue(value); return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value; }

        private static string SearchText(NetworkDevice d) => string.Join(" ", d.IpAddress, d.Hostname,
            d.MacAddress, d.Vendor, d.DeviceType, d.OpenPortsDisplay, d.HttpTitle, d.HttpServer,
            d.SshBanner, d.TlsSubject, d.SmbOs, d.SnmpDescr, d.NetbiosName, string.Join(" ", d.MdnsServices), d.SsdpServer);

        /// <summary>Resolves the output format. FromExtension is true only when nothing explicit
        /// chose it and the /export file extension did - the one case where the console display
        /// may substitute the table while the file keeps the extension's format.</summary>
        private static (string Format, bool FromExtension) ResolveFormat(
            Dictionary<string, string> options, string? explicitFormat, string? path)
        {
            var flags = new[] { ("table", Has(options, "/table", "--table")), ("csv", Has(options, "/csv", "--csv")),
                ("json", Has(options, "/json", "--json")), ("html", Has(options, "/html", "--html")) }
                .Where(x => x.Item2).Select(x => x.Item1).ToList();
            if (flags.Count > 1 || (flags.Count == 1 && explicitFormat != null)) return ("", false);
            if (flags.Count == 1) return (flags[0], false);
            if (explicitFormat != null) return (new[] { "table", "csv", "json", "html" }.Contains(explicitFormat, StringComparer.OrdinalIgnoreCase) ? explicitFormat.ToLowerInvariant() : "", false);
            if (path != null)
            { string ext = Path.GetExtension(path).ToLowerInvariant(); if (ext is ".html" or ".htm") return ("html", true); if (ext == ".json") return ("json", true); if (ext == ".csv") return ("csv", true); }
            return ("table", false);
        }

        private static int[]? ParsePorts(string? value)
        {
            if (value is null) return null;
            var result = new List<int>();
            foreach (string part in value.Split(','))
                if (!int.TryParse(part.Trim(), out int port) || port is < 1 or > 65535) return [];
                else result.Add(port);
            return [.. result.Distinct()];
        }

        private static int ParsePositive(Dictionary<string, string> options, params string[] names)
        { string? value = Value(options, names); if (value is null) return 0; return int.TryParse(value, out int n) && n > 0 ? n : -1; }

        private static string HelpText() => string.Join(Environment.NewLine,
        [
            $"KillerScan {AppInfo.Version} command line", "", "Usage: killerscan <command> [options]",
            "Existing /command and --command forms stay compatible.", "", "COMMANDS",
            "  killerscan scan [targets]        scan one or several CIDRs, hosts, or ranges",
            "  killerscan uiscan [targets]      open the interface and begin scanning",
            "  killerscan probe <IPv4>          deep-probe one host, including ports 1-1024",
            "  killerscan network               show the detected interface, subnet, gateway, and DNS",
            "  killerscan places                list saved Places and their IDs; changes nothing",
            // KillerMCP looks for the older lines here and further down before it offers a Place, so their words stay.
            "  killerscan locations             the same list, under its earlier name",
            "  killerscan history [run]         list saved scans and speed tests, or show, export or compare one; changes nothing",
            "  killerscan vendor <MAC>          look up a MAC address in the offline OUI database",
            "  killerscan ping <target>         send a bounded set of ICMP checks",
            "  killerscan trace <target>        trace the network path to an IPv4 target",
            "  killerscan diagnose <target>     check name resolution, reverse DNS, ping, route, and TCP ports",
            "  killerscan watch <targets>       sample up to 16 IPv4 targets for availability",
            "  killerscan speedtest             run the native KillerSpeed test",
            // KillerMCP looks for "speedtest --record" before it offers to save a test.
            "  killerscan speedtest --record <file.json>   save a finished test to History; runs no test",
            "  killerscan version               print the version             /help  show this text", "",
            "SCAN AND PROBE OPTIONS",
            "  /quick                 discovery only; skip fingerprinting and the full port pass",
            "  /full                  the default: fingerprinting and the full port pass",
            "  /progress              write status and progress every 5% to stderr",
            "  /timeout <seconds>     stop after this long",
            "                        scan: prints the devices found so far and returns exit code 4",
            "  /filter <text>         keep rows matching any displayed or fingerprint field",
            "  /type <text>           keep matching device types",
            "  /vendor-filter <text>  keep matching vendors",
            "  /ports <p,p,...>       keep devices with any listed open port",
            "  /sort <field>          ip, hostname, mac, vendor, type, or ports",
            "  /descending            reverse the selected sort (or /desc)",
            "  /limit <count>         keep the first N rows after filtering and sorting",
            "  /fail-empty            return exit code 3 when no rows remain",
            "  /demo                  fabricated network for screenshots; scans nothing (with /scan)",
            "  /place <name|id>       apply a saved Place's device names and types",
            "                        scan: records history and updates its Known list",
            "                        probe: changes neither history nor the Known list",
            "                        without /place, nothing saved is read or written",
            "  /location <name|id>    the same as /place, under its earlier name",
            "  /skip <check,...>      turn checks off: " + string.Join(", ", ScanOptions.Features),
            "  /adapter <name|ip>     send every probe from one adapter; only its own network is reachable", "",
            "PING, TRACE, DIAGNOSE AND WATCH OPTIONS",
            "  /count <n>             ping: 1 to 20 checks (default 4); watch: 1 to 60 rounds (default 4)",
            "  /interval <seconds>    watch: 1 to 60 seconds between rounds (default 1)",
            "  /max-hops <n>          trace: 1 to 64 hops (default 30)",
            "  /ports <p,p,...>       diagnose: the TCP ports to try (default 22,80,443,445,3389)",
            "  /max-seconds <n>       stop watch after 1 to 600 seconds and keep the samples so far", "", "HISTORY OPTIONS",
            "  [run]                  its number in the list (1 is newest) or its scannedAt from /json",
            "  /place <name|id>       only that Place's runs; without it, every Place",
            "  /compare               what changed since the run's baseline, the last complete run like it",
            "                        a run also takes /format, /export, /theme and /no-header",
            "                        a speed test takes only /json", "", "SPEED TEST OPTIONS",
            "  /record <file.json>    save the finished test in the file: startedAt with its offset, endpoint,",
            "                        downloadMbps and uploadMbps (one can be null), and optionally idleLatencyMs, jitterMs,",
            "                        downloadLoadedLatencyMs, uploadLoadedLatencyMs, elapsedSeconds, downloadStreams,",
            "                        uploadStreams, bytesTransferred, completed, source and adapter",
            "  /place <name|id>       the Place it goes to; without it, the one that knows this network's router",
            "                        sent twice, a test is saved once", "", "OUTPUT OPTIONS",
            "  /format <kind>         table, csv, json, or html",
            "  /table | /csv | /json | /html   shorthand for /format",
            "  /export <path>         write output; extension selects format unless overridden (or /output)",
            "  /no-header             omit table and CSV headings",
            "  /theme <name>          HTML theme (dark, light, black, 98se, trashpolka, exposure, or a grunge theme);",
            "                        bruised, mourning, delirium and sepulchre also take a color, such as bruised-green",
            "  /quiet                 suppress stdout and status; normally paired with /export",
#if NET48
            "  /log <path>            also write status, progress and errors to a file; use it from",
            "                        PowerShell, which never hands a GUI app its 2> redirect",
#else
            "  /log <path>            also write status, progress and errors to a file",
#endif
            "", "TARGET EXAMPLES",
            "  192.168.1.0/24   192.168.1.7   192.168.1.10-50",
            "  killerscan uiscan 192.168.1.10-50",
            "  killerscan scan 10.0.0.0/24,10.0.1.0/24 /json /ports 22,443 /sort vendor",
            "  killerscan probe 192.168.1.20 /json /export host.json /timeout 30",
            "  killerscan scan /quick /progress /filter printer /csv /no-header",
            "  killerscan ping gateway.local /count 4 /json",
            "  killerscan trace 1.1.1.1 /max-hops 20 /json",
            "  killerscan diagnose 192.168.1.20 /ports 22,80,443 /json",
            "  killerscan watch 192.168.1.1 192.168.1.20 /count 6 /interval 2 /json",
            "  killerscan speedtest /json",
            "  killerscan network /json   killerscan vendor 00:11:22:33:44:55 /json",
            "  killerscan history /place Office /json",
            "  killerscan history 1 /compare   killerscan history 2 /export run.html /theme trashpolka", "",
            $"Several targets may be separate or comma-delimited; overlaps are deduplicated and the ceiling is {ScanTargets.MaxAddresses:N0} addresses.",
            "Ctrl+C cancels. Exit codes: 0 success, 1 failure/cancel/timeout, 2 usage, 3 empty/not found,",
            "4 scan stopped at /timeout with the devices found so far.",
#if NET48
            "Because this is a GUI-subsystem EXE, cmd scripts should use `start /wait`; PowerShell",
            "scripts should use `Start-Process -Wait` when they need the exit code."
#endif
        ]);

        private static (List<string>, Dictionary<string, string>, string?) ParseArgs(string[] args, string command)
        {
            var positionals = new List<string>();
            var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // Options and targets may come before the command as well as after it: the window
            // accepts /demo anywhere, and an option placed first must never be dropped silently.
            int commandAt = Array.FindIndex(args, a => Eq(a, command));
            for (int i = 0; i < args.Length; i++)
            {
                if (i == commandAt) continue;
                string a = args[i];
                if (a.StartsWith("/", StringComparison.Ordinal) || a.StartsWith("-", StringComparison.Ordinal))
                {
                    if (ValueOptions.Any(o => Eq(o, a)))
                    { if (i + 1 >= args.Length) return (positionals, options, a + " needs a value."); options[a] = args[++i]; }
                    else if (FlagOptions.Any(o => Eq(o, a))) options[a] = "";
                    else return (positionals, options, "unknown option " + a + ".");
                }
                else positionals.Add(a.TrimEnd(','));
            }
            return (positionals, options, null);
        }

        private static bool Has(Dictionary<string, string> options, params string[] names) => names.Any(options.ContainsKey);
        private static string? Value(Dictionary<string, string> options, params string[] names)
        { foreach (string name in names) if (options.TryGetValue(name, out string? value)) return value; return null; }
        private static int Usage(TextWriter err, string message, int code = 2) { err.WriteLine(PaintErr("Error: " + message, AnsiBad)); return code; }
        private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        private static bool IsHelp(string a) => Eq(a, "/help") || Eq(a, "--help") || Eq(a, "-h") || Eq(a, "/?") || Eq(a, "-?");
        private static bool IsVersion(string a) => Eq(a, "/version") || Eq(a, "--version") || Eq(a, "-v");
        private static string Clip(string? value, int max) => (value ?? "").Length <= max ? value ?? "" : value![..(max - 3)] + "...";
        private static string Flatten(string? value) => TerminalText.Escape(value).Trim();

#if NET48
        /// <summary>
        /// Attaches the parent console whenever stdout or stderr still needs it, so
        /// <c>killerscan /scan /json &gt; devices.json</c> keeps its errors on screen. Inherited pipe
        /// and file handles are preserved: attaching can replace them with console handles, which
        /// would leave a downstream process with no scan data, so each redirected handle is put back.
        /// </summary>
        internal static void AttachKeepingRedirects(Func<int, bool> isRedirected, Func<int, IntPtr> get,
            Action<int, IntPtr> set, Func<bool> attach)
        {
            bool outRedirected = isRedirected(StdOutputHandle), errRedirected = isRedirected(StdErrorHandle);
            if (outRedirected && errRedirected) return;
            IntPtr savedOut = outRedirected ? get(StdOutputHandle) : IntPtr.Zero;
            IntPtr savedErr = errRedirected ? get(StdErrorHandle) : IntPtr.Zero;
            if (!attach()) return;
            if (outRedirected) set(StdOutputHandle, savedOut);
            if (errRedirected) set(StdErrorHandle, savedErr);
        }
#endif

        /// <summary>
        /// Wires the scanner's progress events to the error stream. The scanner raises these from
        /// many threads at once, so the writer is synchronized and the percent step check is atomic.
        /// </summary>
        internal static void AttachProgress(NetworkScanner scanner, TextWriter err, bool terminalProgress, bool showProgress)
        {
            err = TextWriter.Synchronized(err);
            if (terminalProgress)
            {
                int found = 0;
                scanner.DeviceFound += _ => err.WriteLine("Devices: " + Interlocked.Increment(ref found));
            }
            int lastProgress = -1;
            if (showProgress)
            {
                // The in-app terminal reads key|argument lines and localizes them itself.
                scanner.StatusChanged += s => err.WriteLine(terminalProgress ? ScanStatusText.Protocol(s) : s.ToString());
                scanner.ProgressChanged += p =>
                {
                    if (ClaimProgress(ref lastProgress, p))
                    {
                        string percent = $"{p}%";
                        if (_errAnsi && !terminalProgress) percent = "\x1b[94m" + percent + AnsiReset;
                        err.WriteLine("Progress: " + percent);
                    }
                };
            }
        }
        /// <summary>True for exactly one caller per reported step; 100 always reports.</summary>
        private static bool ClaimProgress(ref int last, int p)
        {
            while (true)
            {
                int seen = Volatile.Read(ref last);
                if (p != 100 && p < seen + 5) return false;
                if (Interlocked.CompareExchange(ref last, p, seen) == seen) return true;
            }
        }
        /// <summary>
        /// The status stream for /log: everything still reaches the console, and a plain copy
        /// goes to the file. PowerShell starts a GUI-subsystem exe without waiting and without
        /// passing its 2> redirect, so a file the app writes itself is the only capture that
        /// works there. Colors are stripped and spinner frames, which redraw with a carriage
        /// return, are left out of the file.
        /// </summary>
        internal sealed class LogWriter : TextWriter
        {
            private static readonly System.Text.RegularExpressions.Regex Ansi =
                new("\u001b\\[[0-9;?]*[A-Za-z]", System.Text.RegularExpressions.RegexOptions.Compiled);
            private readonly TextWriter _console;
            private readonly StreamWriter _file;
            private readonly object _gate = new();

            public LogWriter(TextWriter console, string path)
            {
                _console = console;
                _file = new StreamWriter(Path.GetFullPath(path), append: false, new UTF8Encoding(false)) { AutoFlush = true };
            }

            public override Encoding Encoding => _file.Encoding;

            /// <summary>The console alone, for prompts that mean nothing in a log file.</summary>
            internal TextWriter Console => _console;

            public override void Write(char value) => Write(value.ToString());

            // A buffer arrives whole, so the spinner and ANSI filters see the complete text
            // instead of the base class's one-character-at-a-time fallback.
            public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

            public override void Write(string? value)
            {
                if (value is null) return;
                lock (_gate)
                {
                    _console.Write(value);
                    if (value.IndexOf('\r') < 0) _file.Write(Ansi.Replace(value, ""));
                }
            }

            public override void WriteLine(string? value)
            {
                lock (_gate)
                {
                    _console.WriteLine(value);
                    if (value is null || value.IndexOf('\r') < 0) _file.WriteLine(Ansi.Replace(value ?? "", ""));
                }
            }

            public override void WriteLine() => WriteLine("");

            public override void Flush() { lock (_gate) { _console.Flush(); _file.Flush(); } }

            protected override void Dispose(bool disposing)
            {
                if (disposing) lock (_gate) _file.Dispose();
                base.Dispose(disposing);
            }
        }

        private static (TextWriter, TextWriter) OpenConsole()
        {
            try
            {
#if NET48
                AttachKeepingRedirects(IsRedirected, GetStdHandle, (id, handle) => SetStdHandle(id, handle),
                    () => AttachConsole(AttachParentProcess));
                _outAnsi = TryEnableVt(StdOutputHandle);
                _errAnsi = TryEnableVt(StdErrorHandle);
#else
                // NO_COLOR (no-color.org) and a dumb terminal turn the colors off.
                bool colors = string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("NO_COLOR")) &&
                    System.Environment.GetEnvironmentVariable("TERM") != "dumb";
                _outAnsi = colors && !Console.IsOutputRedirected;
                _errAnsi = colors && !Console.IsErrorRedirected;
#endif
                var @out = TextWriter.Synchronized(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
                var err = TextWriter.Synchronized(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
                Console.SetOut(@out);
                Console.SetError(err);
                return (@out, err);
            }
            catch { }
            return (TextWriter.Null, TextWriter.Null);
        }
    }
}
