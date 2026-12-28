using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace KillerScan.Services
{
    /// <summary>What an uninstall removes: the installed exe, its shortcuts and its registration, all or nothing.</summary>
    internal static class UninstallCompletion
    {
        private const string ProductKey = @"Software\KillerScan";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KillerScan";
        private static readonly string[] ProductValues = { "Installed", "InstallPath", "Version" };
        private static readonly string[] UninstallValues = { "DisplayName", "DisplayVersion", "Publisher",
            "InstallLocation", "DisplayIcon", "UninstallString", "QuietUninstallString", "NoModify", "NoRepair" };

        internal static string InstallDirectory(bool machine) => machine
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "KillerScan")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "KillerScan");

        /// <summary>
        /// The interactive uninstall's questions, asked before anything is removed and before Windows
        /// asks for administrator rights. Removal refuses an installation that is still running
        /// (RemoveOwned), so an open copy is named here while the user can still close it. Returns 0 to
        /// go on, Cancelled when the user declines, and Busy when a copy is still open and they cancel
        /// instead.
        /// </summary>
        internal static int ConfirmInteractive(string image, Func<string, int> otherRunningCopies, Func<bool> askUninstall, Func<bool> askToCloseThenRetry)
        {
            if (!askUninstall()) return KillerFamily.Deployment.InstallerExitCodes.Cancelled;
            while (otherRunningCopies(image) > 0)
                if (!askToCloseThenRetry()) return KillerFamily.Deployment.InstallerExitCodes.Busy;
            return 0;
        }

        /// <summary>How many processes other than this one run <paramref name="image"/>, by the rule RemoveOwned uses.</summary>
        internal static int OtherRunningCopies(string image) => RunningCopies(image, OwnId());

        /// <summary>How many processes run <paramref name="image"/>, leaving out <paramref name="self"/>, an exe that removes
        /// itself, and <paramref name="waiting"/>, the one that asked for administrator rights and waits for this one.</summary>
        /// <param name="aside">Where the exe was moved while copies may run. Windows then gives the old path for some
        /// questions and this one for others.</param>
        internal static int RunningCopies(string image, int self = 0, WaitingProcess? waiting = null, string? aside = null)
        {
            int count = 0;
            foreach (var process in Process.GetProcessesByName("KillerScan"))
                using (process)
                    if (process.Id != self
                        && (RunsImage(() => PathOf(process), image) || (aside != null && RunsImage(() => CurrentPathOf(process), aside)))
                        && waiting?.Is(process.Id) != true) count++;
            return count;
        }

        private static int OwnId()
        {
            using var current = Process.GetCurrentProcess();
            return current.Id;
        }

        /// <summary>The exe a process runs. A copy open as administrator only answers the smaller question, and so does one that
        /// is just starting: it has no modules yet, where .NET Framework throws a NullReferenceException.</summary>
        private static string? PathOf(Process process)
        {
            try { return process.MainModule?.FileName; }
            catch (Exception error) when (error is Win32Exception or NullReferenceException) { return CurrentPathOf(process); }
        }

        private static string CurrentPathOf(Process process)
        {
            using var limited = new UpdateProcess(OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, process.Id));
            return limited.Path;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

        /// <summary>
        /// What to tell the user after the elevated removal of a conflicting all-users copy exits:
        /// nothing on success, that it is still open when it was busy, and the code otherwise.
        /// </summary>
        internal static string? ConflictRemovalMessage(int exitCode, Func<string, string> text) => exitCode switch
        {
            0 => null,
            KillerFamily.Deployment.InstallerExitCodes.Busy => text("Str_Conflict_Busy"),
            _ => string.Format(System.Globalization.CultureInfo.CurrentCulture, text("Str_Conflict_Failed"), exitCode),
        };

        /// <summary>The uninstall command Windows has registered: the installed exe itself (<see cref="SelfUninstall"/>).</summary>
        internal static string Command(bool machine, bool silent) => "\"" + Path.Combine(InstallDirectory(machine), "KillerScan.exe") + "\" "
            + (silent ? SelfUninstall.SilentArgument : SelfUninstall.Argument);

        /// <summary>
        /// The removal step of the PowerShell command that 2.0.0 and earlier registered. An update leaves that command
        /// in place, and it runs against this exe: it copies the exe to .uninstall-&lt;id&gt; in the installation folder,
        /// starts the copy with /complete-uninstall, and deletes it afterward. So that switch, this folder check and
        /// /confirm-uninstall have to stay as they are.
        /// </summary>
        internal static int Complete(string scope)
        {
            try
            {
                bool machine = scope == "machine";
                if (!machine && scope != "user") throw new ArgumentException("Invalid uninstall scope.");
                if (machine && !KillerFamily.Deployment.InstallerExitCodes.IsElevated())
                    throw new UnauthorizedAccessException("Machine uninstall requires administrator access.");
                string root = InstallDirectory(machine);
                string current = Process.GetCurrentProcess().MainModule!.FileName;
                string stage = Path.GetDirectoryName(current)!;
                string stageName = Path.GetFileName(stage);
                if (!string.Equals(Path.GetDirectoryName(stage), root, StringComparison.OrdinalIgnoreCase)
                    || !stageName.StartsWith(".uninstall-", StringComparison.Ordinal)
                    || !Guid.TryParseExact(stageName.Substring(11), "N", out _)
                    || !string.Equals(Path.GetFileName(current), "KillerScan.exe", StringComparison.OrdinalIgnoreCase))
                    throw new UnauthorizedAccessException("The completion helper must run from its owned installation staging directory.");
                using var lease = KillerFamily.Deployment.InstallerExitCodes.Acquire("KillerScan", root);
                using var pinned = InstallationFiles.PinDirectory(stage);
                string image = Path.Combine(root, "KillerScan.exe");
                using (var original = new FileStream(image, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var helper = new FileStream(current, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var sha = SHA256.Create())
                    if (!sha.ComputeHash(original).SequenceEqual(sha.ComputeHash(helper)))
                        throw new InvalidDataException("The installed image changed after preparation. Nothing was removed.");
                RemoveOwned(machine);
                RemoveStaleHelpers(root, stage);
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return KillerFamily.Deployment.InstallerExitCodes.FromException(error);
            }
        }

        /// <summary>
        /// Removes the helper folders earlier uninstalls left behind, such as one refused because
        /// the app was running. Only a folder named .uninstall-&lt;32 hex&gt; holding nothing but the
        /// helper copy is touched, and never <paramref name="current"/>, the one running now. The
        /// installation is already gone by now, so anything that cannot go simply stays.
        /// </summary>
        internal static void RemoveStaleHelpers(string root, string? current)
        {
            string[] folders;
            try { folders = Directory.GetDirectories(root, ".uninstall-*"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
            foreach (string folder in folders)
            {
                if (current != null && string.Equals(Path.GetFullPath(folder), Path.GetFullPath(current), StringComparison.OrdinalIgnoreCase)) continue;
                if (!Guid.TryParseExact(Path.GetFileName(folder).Substring(".uninstall-".Length), "N", out _)) continue;
                string helper = Path.Combine(folder, "KillerScan.exe");
                try
                {
                    if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) continue;
                    var entries = Directory.GetFileSystemEntries(folder);
                    if (entries.Length != 1 || !string.Equals(entries[0], helper, StringComparison.OrdinalIgnoreCase)) continue;
                    if ((File.GetAttributes(helper) & FileAttributes.ReparsePoint) != 0) continue;
                    File.Delete(helper);
                    Directory.Delete(folder, recursive: false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }

        /// <param name="aside">Set when the installed exe itself runs this: where it is moved to.</param>
        /// <param name="waiting">The process waiting for this one, which runs the installed exe too.</param>
        internal static void RemoveOwned(bool machine, string? aside = null, WaitingProcess? waiting = null)
        {
            string directory = InstallDirectory(machine);
            string image = Path.Combine(directory, "KillerScan.exe");
            if (RunningCopies(image, aside == null ? 0 : OwnId(), waiting) > 0)
                throw new Win32Exception(KillerFamily.Deployment.InstallerExitCodes.Busy);
            using (var registration = new Registration(machine))
                RemovalTransaction.Run(directory, registration.Remove, registration.Restore, CommandLinePath.BroadcastEnvironmentChange, aside,
                    aside == null ? null : () => RunningCopies(image, OwnId(), waiting, aside) > 0);
            string menu = Path.Combine(Environment.GetFolderPath(machine
                ? Environment.SpecialFolder.CommonPrograms : Environment.SpecialFolder.Programs), "KillerScan");
            InstallationFiles.TryRemoveEmpty(menu);
        }

        /// <summary>Whether a process is running <paramref name="image"/>. A process that exited
        /// first, or that belongs to another user or session and cannot be inspected, is a different
        /// image as far as this installation is concerned, so it never blocks removal.</summary>
        internal static bool RunsImage(Func<string?> mainModule, string image)
        {
            try { return string.Equals(mainModule(), image, StringComparison.OrdinalIgnoreCase); }
            catch (InvalidOperationException) { return false; }
            catch (Win32Exception) { return false; }
        }

        private sealed class Registration : IDisposable
        {
            private readonly RegistryKey? _product, _uninstall;
            private readonly RegistryKey _environment;
            private readonly Values _productValues, _uninstallValues, _path;
            private readonly string _directory;
            private readonly List<(string Path, byte[] Bytes)> _shortcuts = new();
            private readonly List<IDisposable> _pins = new();

            internal Registration(bool machine)
            {
                _directory = InstallDirectory(machine);
                var hive = machine ? Registry.LocalMachine : Registry.CurrentUser;
                // A copy placed by hand, a half-finished install or a registry cleaner can leave the
                // files without these keys. A missing key has nothing to unregister; the files still go.
                _product = hive.OpenSubKey(ProductKey, writable: true);
                _uninstall = hive.OpenSubKey(UninstallKey, writable: true);
                _environment = hive.OpenSubKey(machine ? @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment" : "Environment", writable: true)
                    ?? throw new IOException("The environment registration is unavailable.");
                _productValues = new Values(_product, ProductValues);
                _uninstallValues = new Values(_uninstall, UninstallValues);
                _path = new Values(_environment, new[] { "Path" });
                string menu = Path.Combine(Environment.GetFolderPath(machine
                    ? Environment.SpecialFolder.CommonPrograms : Environment.SpecialFolder.Programs), "KillerScan");
                CaptureShortcut(Path.Combine(menu, "KillerScan.lnk"));
                if (!machine) CaptureShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "KillerScan.lnk"));
            }

            private void CaptureShortcut(string path)
            {
                _pins.Add(InstallationFiles.PinDirectory(Path.GetDirectoryName(path)!));
                if (!File.Exists(path)) return;
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException("Uninstall cannot read a linked shortcut: " + path);
                _shortcuts.Add((path, File.ReadAllBytes(path)));
            }

            internal void Remove()
            {
                CommandLinePath.RemoveFrom(_environment, _directory);
                foreach (var shortcut in _shortcuts) InstallationFiles.RemoveShortcut(shortcut.Path);
                _productValues.Remove();
                _uninstallValues.Remove();
            }

            internal void Restore()
            {
                var errors = new List<Exception>();
                foreach (var values in new[] { _productValues, _uninstallValues, _path })
                    try { values.Restore(); } catch (Exception error) { errors.Add(error); }
                foreach (var shortcut in _shortcuts)
                    try
                    {
                        if (File.Exists(shortcut.Path))
                        {
                            if (!File.ReadAllBytes(shortcut.Path).SequenceEqual(shortcut.Bytes))
                                throw new IOException("A replacement shortcut was preserved: " + shortcut.Path);
                        }
                        else
                            using (var output = new FileStream(shortcut.Path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            { output.Write(shortcut.Bytes, 0, shortcut.Bytes.Length); output.Flush(true); }
                    }
                    catch (Exception error) { errors.Add(error); }
                if (errors.Count != 0) throw new AggregateException(errors);
            }

            public void Dispose()
            {
                foreach (var pin in _pins) pin.Dispose();
                _environment.Dispose(); _uninstall?.Dispose(); _product?.Dispose();
            }
        }

        private sealed class Values
        {
            private readonly RegistryKey? _key;
            private readonly Dictionary<string, (object? Value, RegistryValueKind Kind)> _values = new();
            /// <summary>A null key is an absent registration: nothing to remove and nothing to restore.</summary>
            internal Values(RegistryKey? key, string[] names)
            {
                _key = key;
                if (key == null) return;
                foreach (string name in names)
                {
                    object? value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    _values.Add(name, (value, value == null ? RegistryValueKind.None : key.GetValueKind(name)));
                }
            }
            internal void Remove() { foreach (string name in _values.Keys) _key!.DeleteValue(name, false); }
            internal void Restore()
            {
                foreach (var value in _values)
                    if (value.Value.Value == null) _key!.DeleteValue(value.Key, false);
                    else _key!.SetValue(value.Key, value.Value.Value, value.Value.Kind);
            }
        }
    }
}
