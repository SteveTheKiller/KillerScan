#if NET48 || WINDOWS
using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using KillerFamily.Deployment;
using Microsoft.Win32.SafeHandles;

namespace KillerScan.Services
{
    internal enum UpdateKind { User, Machine, Portable }

    /// <summary>What an exe says about itself: whether it is this app, its version, and whether the publisher's signature is valid.</summary>
    internal sealed class UpdateImage(bool product, Version version, bool signed)
    {
        internal bool Product { get; } = product;
        internal Version Version { get; } = version;
        internal bool Signed { get; } = signed;
    }

    /// <summary>The running app an update replaces.</summary>
    internal interface IUpdateApp : IDisposable
    {
        string Path { get; }
        bool WaitForExit(TimeSpan time);
    }

    /// <summary>Everything an update needs from Windows apart from its files. Tests stand in for it.</summary>
    internal interface IUpdateComputer
    {
        string RunningExe { get; }
        bool IsElevated { get; }
        /// <summary>The app's folder in Program Files, whether or not it is installed there.</summary>
        string MachineFolder { get; }
        /// <summary>The app's just-me folder, whether or not it is installed there.</summary>
        string UserFolder { get; }
        string ExeName { get; }
        string AppName { get; }
        string DownloadPage { get; }
        /// <summary>What to do by hand when the companion could not be refreshed.</summary>
        string CompanionRedo { get; }
        /// <summary>The arguments the app is reopened with after an update.</summary>
        string NormalArguments { get; }
        /// <summary>The folder Windows has registered as the all-users install, or null.</summary>
        string? RegisteredMachineFolder();
        UpdateImage Inspect(string exe);
        /// <summary>The process with this id and start time, or null when it has exited.</summary>
        IUpdateApp? FindApp(int id, long start);
        /// <summary>The event the app sets to call an all-users update off (<see cref="UpdateStop"/>), or null when there is none.</summary>
        WaitHandle? OpenStop(string id);
        /// <summary>Takes the lock installs of this folder share. Throws Windows' own error 1618 when it is taken.</summary>
        IDisposable Lock(string folder);
        void RecordVersion(UpdateKind kind, string version);
        void RefreshCompanion(string exe);
        /// <summary>Opens the app, never as administrator.</summary>
        void Open(string exe, string arguments);
        void DeleteAtRestart(string file);
        void Sleep(TimeSpan time);
    }

    /// <summary>
    /// The new version of the app putting itself in place of the installed one. The app starts a checked copy of the
    /// new exe with these switches, and nobody types them. They are permanent: every released version starts the next one
    /// with them, so their shape, the names in <see cref="UpdateFiles"/> and the status file can never change.
    ///
    /// Anyone can start a signed exe with their own arguments, so an argument never decides anything on its own.
    /// </summary>
    internal static class FinishUpdate
    {
        internal const string Argument = "/finish-update";
        internal const string ReopenArgument = "/reopen-after-update";
        /// <summary>Opens the app with a report to tell about, on whichever version ended up in place.</summary>
        internal const string FailedArgument = "--update-failed";

        /// <summary>How long the new copy waits for the app to close.</summary>
        internal static readonly TimeSpan CloseTime = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan ReopenTime = TimeSpan.FromMinutes(10), Poll = TimeSpan.FromMilliseconds(250);
        private const int LockedTries = 10;

        /// <summary>Runs an updater switch and gives the exit code, or null when the arguments are for the app itself.</summary>
        internal static int? Run(string[] args, IUpdateComputer computer)
        {
            if (args.Length == 0) return null;
            try
            {
                if (args[0] == Argument)
                    return Request.TryRead(args, out var request) ? Finish(request, computer) : InstallerExitCodes.SecurityRejected;
                if (args[0] == ReopenArgument)
                    return args.Length == 2 && UpdateFiles.IsId(args[1]) ? Reopen(args[1], computer) : InstallerExitCodes.SecurityRejected;
                return null;
            }
            catch (Exception error) { return InstallerExitCodes.FromException(error); }
        }

        private static int Finish(Request request, IUpdateComputer computer)
        {
            string folder = Path.GetDirectoryName(computer.RunningExe)!;
            // Only an administrator's copy has rights that a swapped folder could turn against someone.
            using var pinned = request.Kind == UpdateKind.Machine ? InstallationFiles.PinDirectory(folder, mustExist: true) : null;
            using var app = computer.FindApp(request.App, request.Start);
            if (app == null) return InstallerExitCodes.SecurityRejected;
            // Windows only knows the path while the app is running, so it is read once, here.
            string target = app.Path;
            // A copy opened through a folder link, a mapped drive or a short name is named by its real path there. All that
            // counts is that it is the app beside this copy. An all-users copy has one path, and works through nothing else.
            string beside = Path.Combine(folder, Path.GetFileName(target));
            if (request.Kind != UpdateKind.Machine && SameFile(target, beside)) target = beside;
            if (!Allowed(request, computer, folder, target)) return InstallerExitCodes.SecurityRejected;

            // Held from before the app hears "ready" until the end, so a No still counts when the app closes right after it.
            using var stop = request.Kind == UpdateKind.Machine ? computer.OpenStop(request.Id) : null;
            // Everything that can go wrong early does so here, while the app is still open.
            var swap = new Swap(request, computer, target);
            swap.Prepare();
            var report = new StringBuilder();
            string end;
            try
            {
                using var status = new UpdateStatus(UpdateFiles.Status(folder, request.Id));
                status.Write(UpdateStatus.Ready);
                end = Closes(app, stop) ? swap.Run(report) : UpdateStatus.LeftOpen;
                if (end == UpdateStatus.Done) LaterStep(request, computer, report, () => computer.RefreshCompanion(target), computer.CompanionRedo);
                if (WriteReport(folder, request, report)) status.Write(UpdateStatus.HasReport);
                status.Write(end);
            }
            finally { swap.Discard(); }

            if (request.Kind == UpdateKind.Machine)
            {
                // A normal copy the app started is waiting to open it. This one is an administrator, and only goes away.
                computer.DeleteAtRestart(computer.RunningExe);
                computer.DeleteAtRestart(UpdateFiles.Status(folder, request.Id));
            }
            else
            {
                try { OpenAgain(computer, target, end, report.Length > 0, request.Id); }
                catch (Exception error)
                {
                    if (report.Length == 0) report.AppendLine(computer.AppName + " " + request.Version + " is in place.").AppendLine();
                    report.AppendLine(computer.AppName + " couldn't be opened again, so open it yourself.").AppendLine(error.Message);
                    WriteReport(folder, request, report);
                }
            }
            return end switch
            {
                UpdateStatus.Done => InstallerExitCodes.Success,
                UpdateStatus.LeftOpen => InstallerExitCodes.Busy,
                _ => InstallerExitCodes.Failure,
            };
        }

        /// <summary>Waits for the app to close, and gives false when it stays open or calls the update off. Without
        /// <paramref name="stop"/> there is only the app to wait for. The event can turn a swap down and never brings one about.</summary>
        private static bool Closes(IUpdateApp app, WaitHandle? stop)
        {
            if (stop == null) return app.WaitForExit(CloseTime);
            for (var waited = TimeSpan.Zero; waited < CloseTime && !stop.WaitOne(0); waited += Poll)
                // Asked once more after the app has closed, because it may have been set in between.
                if (app.WaitForExit(Poll)) return !stop.WaitOne(0);
            return false;
        }

        /// <summary>Waits for the administrator's copy to finish an all-users update, then opens the app as the person at the desktop.</summary>
        private static int Reopen(string id, IUpdateComputer computer)
        {
            string folder = computer.MachineFolder, path = UpdateFiles.Status(folder, id);
            if (computer.IsElevated || !Same(computer.RunningExe, UpdateFiles.Exe(folder, id))
                || !Same(computer.RegisteredMachineFolder(), folder) || !File.Exists(path))
                return InstallerExitCodes.SecurityRejected;
            var state = UpdateStatus.Read(path);
            for (var waited = TimeSpan.Zero; state.End == null && state.Working; waited += Poll)
            {
                if (waited >= ReopenTime) return InstallerExitCodes.Failure;
                computer.Sleep(Poll);
                state = UpdateStatus.Read(path);
            }
            // A copy that died says nothing more. What is in place is checked before it is opened either way.
            OpenAgain(computer, Path.Combine(folder, computer.ExeName), state.End ?? UpdateStatus.Kept, state.HasReport, id);
            return InstallerExitCodes.Success;
        }

        private static void OpenAgain(IUpdateComputer computer, string target, string end, bool told, string id)
        {
            if (end is not (UpdateStatus.Done or UpdateStatus.Kept) || !File.Exists(target)) return;
            // Another installer may have changed what is there, so it has to be this app, from the publisher.
            var image = computer.Inspect(target);
            if (image.Product && image.Signed)
                computer.Open(target, told || end == UpdateStatus.Kept ? FailedArgument + " " + id : computer.NormalArguments);
        }

        /// <summary>A step after a swap that worked. Nothing in it can undo the swap, so a failure only goes into the report.</summary>
        private static void LaterStep(Request request, IUpdateComputer computer, StringBuilder report, Action step, string redo)
        {
            try { step(); }
            catch (Exception error)
            {
                if (report.Length == 0) report.AppendLine(computer.AppName + " " + request.Version + " is in place, but one step after the update didn't finish.");
                report.AppendLine().AppendLine(redo).AppendLine(error.Message);
            }
        }

        private static bool WriteReport(string folder, Request request, StringBuilder report)
        {
            if (report.Length == 0) return false;
            try { File.WriteAllText(UpdateFiles.Report(folder, request.Id), report.ToString()); return true; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
        }

        /// <summary>Whether this copy may replace <paramref name="target"/>, the running app's exe. The folder is always this
        /// copy's own, and both files speak for themselves; the arguments only have to agree with them.</summary>
        private static bool Allowed(Request request, IUpdateComputer computer, string folder, string target)
        {
            if (!Same(computer.RunningExe, UpdateFiles.Exe(folder, request.Id)) || !Same(Path.GetDirectoryName(target), folder)) return false;
            // Another window or an install updated the app already, and this one runs from the old exe that was moved aside.
            if (UpdateFiles.IsMovedAside(target)) return false;
            bool machine = Same(folder, computer.MachineFolder);
            if (machine != (request.Kind == UpdateKind.Machine) || Same(folder, computer.UserFolder) != (request.Kind == UpdateKind.User)) return false;
            // Only an administrator can put a file in this folder, and Windows has to know it as the all-users install.
            if (machine && (!computer.IsElevated || !Same(computer.RegisteredMachineFolder(), folder) || !Same(Path.GetFileName(target), computer.ExeName)))
                return false;
            // The checksum only catches a mix-up or a damaged copy. The signature and the version are the proof.
            if (!Hash(computer.RunningExe).Equals(request.Sha256, StringComparison.OrdinalIgnoreCase)) return false;
            var fresh = computer.Inspect(computer.RunningExe);
            var installed = computer.Inspect(target);
            return fresh.Product && fresh.Signed && fresh.Version.ToString(3) == request.Version
                && installed.Product && installed.Signed && fresh.Version > installed.Version;
        }

        internal static bool Same(string? left, string right) => left != null
            && string.Equals(left.TrimEnd('\\'), right.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>Whether two paths lead to one and the same file on disk.</summary>
        private static bool SameFile(string left, string right)
        {
            if (Same(left, right)) return true;
            if (!File.Exists(left) || !File.Exists(right)) return false;
            // Both stay open while they are compared, because a file's number can be used again once it is gone.
            using var one = new FileStream(left, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var other = new FileStream(right, FileMode.Open, FileAccess.Read, FileShare.Read);
            return GetFileInformationByHandle(one.SafeFileHandle, out var first) && GetFileInformationByHandle(other.SafeFileHandle, out var second)
                && first.Volume == second.Volume && first.IndexHigh == second.IndexHigh && first.IndexLow == second.IndexLow;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FileInformation
        {
            internal uint Attributes;
            internal System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
            internal uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInformation information);

        internal static string Hash(string path)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return Hash(file);
        }

        internal static string Hash(Stream file)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        }

        /// <summary>Puts the new exe in place, with the old one kept until the new one has passed its check.</summary>
        private sealed class Swap(Request request, IUpdateComputer computer, string target)
        {
            // The names the family's cleanup and uninstall already know (ExecutableDeployment).
            private readonly string _fresh = target + ".new-" + request.Id, _old = UpdateFiles.MovedAside(target, request.Id);
            private string _original = "";
            private bool _prepared;

            internal void Prepare()
            {
                _original = Hash(target);
                File.Copy(computer.RunningExe, _fresh);
                _prepared = true;
                if (!Hash(_fresh).Equals(request.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    Discard();
                    throw new IOException("The new version could not be copied.");
                }
            }

            internal void Discard()
            {
                if (_prepared) TryDelete(_fresh);
            }

            /// <summary>Gives the status line the update ends with. Anything but done has its reason in the report.</summary>
            internal string Run(StringBuilder report)
            {
                IDisposable held;
                // The app has closed by now, so whatever keeps this from starting has to end in the earlier version opening again.
                try { held = Lock(); }
                catch (Exception error)
                {
                    return Kept(report, error is Win32Exception { NativeErrorCode: InstallerExitCodes.Busy }
                        ? "There was another install or update of " + computer.AppName + " running." : error.Message);
                }
                using (held)
                {
                    try
                    {
                        // Another window's update may have put this same version in place while this one waited.
                        if (!IsNew(target)) PutInPlace();
                    }
                    catch (Exception error)
                    {
                        if (!File.Exists(_old) || PutBack()) return Kept(report, error.Message);
                        // The cleanup of old update files leaves a backup with this beside it (ExecutableDeployment.KeepMarker).
                        try { File.WriteAllText(_old + ".keep", ""); } catch (Exception) { /* The report still names it. */ }
                        report.AppendLine("The update to " + computer.AppName + " " + request.Version + " failed, and the earlier version couldn't be put back.")
                            .AppendLine(error.Message).AppendLine()
                            .AppendLine("The earlier version is here: " + _old)
                            .AppendLine("Download " + computer.AppName + ": " + computer.DownloadPage);
                        return UpdateStatus.Broken;
                    }
                    // Still under the lock, so an install that starts next can't have its version overwritten by this one.
                    if (request.Kind != UpdateKind.Portable)
                        LaterStep(request, computer, report, () => computer.RecordVersion(request.Kind, request.Version),
                            "Windows may still list the earlier version. Installing " + computer.AppName + " " + request.Version + " again puts that right.");
                    return UpdateStatus.Done;
                }
            }

            /// <summary>Another window's update has the folder only while it swaps, so a taken one is asked for again, once a second.</summary>
            private IDisposable Lock()
            {
                for (int tries = 0; ; tries++)
                {
                    try { return computer.Lock(Path.GetDirectoryName(target)!); }
                    catch (Win32Exception error) when (tries < LockedTries && error.NativeErrorCode == InstallerExitCodes.Busy)
                    {
                        computer.Sleep(TimeSpan.FromSeconds(1));
                    }
                }
            }

            private bool IsNew(string path) => Hash(path).Equals(request.Sha256, StringComparison.OrdinalIgnoreCase);

            private void PutInPlace()
            {
                if (Hash(target) != _original || !IsNew(_fresh)) throw new IOException("A file changed while the update waited for the app to close.");
                var attributes = File.GetAttributes(target);
                if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(target, attributes & ~FileAttributes.ReadOnly);
                WhileLocked(() => File.Replace(_fresh, target, _old), () => File.Exists(target) && File.Exists(_fresh));
                var image = IsNew(target) ? computer.Inspect(target) : null;
                if (image is not { Product: true, Signed: true }) throw new SecurityException("The new version didn't pass its check after it was put in place.");
                TryDelete(_old);
            }

            private string Kept(StringBuilder report, string reason)
            {
                report.AppendLine("The update to " + computer.AppName + " " + request.Version + " didn't go through, and the earlier version is still in place.")
                    .AppendLine(reason).AppendLine().AppendLine("Download " + computer.AppName + ": " + computer.DownloadPage);
                return UpdateStatus.Kept;
            }

            private bool PutBack()
            {
                try
                {
                    WhileLocked(() =>
                    {
                        if (File.Exists(target)) File.Replace(_old, target, null);
                        else File.Move(_old, target);
                    }, () => File.Exists(_old));
                    return Hash(target) == _original;
                }
                catch (Exception) { return false; }
            }

            /// <summary>A virus scanner can hold an exe for a moment after the app closes, so a refused step is tried again,
            /// once a second, for as long as the files are still where they were.</summary>
            private void WhileLocked(Action step, Func<bool> untouched)
            {
                for (int tries = 0; ; tries++)
                {
                    try { step(); return; }
                    catch (Exception error) when (tries < LockedTries && error is IOException or UnauthorizedAccessException && untouched())
                    {
                        computer.Sleep(TimeSpan.FromSeconds(1));
                    }
                }
            }

            private static void TryDelete(string path)
            {
                try { File.Delete(path); } catch (Exception) { /* A later cleanup gets it. */ }
            }
        }

        private readonly struct Request(UpdateKind kind, int app, long start, string version, string sha256, string id)
        {
            internal readonly UpdateKind Kind = kind;
            internal readonly int App = app;
            internal readonly long Start = start;
            internal readonly string Version = version, Sha256 = sha256, Id = id;

            internal static bool TryRead(string[] args, out Request request)
            {
                request = default;
                if (args.Length != 7) return false;
                UpdateKind? kind = args[1] switch
                {
                    "user" => UpdateKind.User,
                    "machine" => UpdateKind.Machine,
                    "portable" => UpdateKind.Portable,
                    _ => null,
                };
                if (kind == null
                    || !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out int app) || app <= 0
                    || !long.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out long start) || start <= 0
                    || !System.Version.TryParse(args[4], out var version) || version.Build < 0 || version.ToString(3) != args[4]
                    || args[5].Length != 64 || !args[5].All(Uri.IsHexDigit)
                    || !UpdateFiles.IsId(args[6]))
                    return false;
                request = new Request(kind.Value, app, start, args[4], args[5], args[6]);
                return true;
            }
        }
    }
}
#endif
