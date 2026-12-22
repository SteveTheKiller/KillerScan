using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security;
using System.Security.Principal;
using KillerFamily.Deployment;

namespace KillerScan.Services
{
    /// <summary>
    /// The uninstall Windows has registered, done by the installed exe itself. It ends when everything is gone, so its
    /// exit code is the final result. For all users the first copy asks Windows for administrator rights, waits for the
    /// elevated copy and gives its result. What is removed follows from where the exe is, never from an argument.
    /// </summary>
    internal static class SelfUninstall
    {
        internal const string Argument = "/uninstall", SilentArgument = "/uninstall-silent";

        /// <summary>Uninstalls the copy this process runs from, after any question has been asked.</summary>
        /// <param name="request">The arguments after the switch: the id and start time of the process that waits for this one.</param>
        /// <param name="report">Takes the reason when it fails. It is written to the console otherwise.</param>
        internal static int Run(string[] request, Action<string>? report = null) => Run(OwnPath(), Exe(machine: false), Exe(machine: true),
            InstallerExitCodes.IsElevated(), request, Elevate, Remove, report);

        internal static int Run(string exe, string userExe, string machineExe, bool elevated, string[] request,
            Func<int> elevate, Action<bool, WaitingProcess?> remove, Action<string>? report = null)
        {
            report ??= Console.Error.WriteLine;
            try
            {
                bool machine = Same(exe, machineExe);
                if (!machine && !Same(exe, userExe))
                {
                    report("Only an installed KillerScan can uninstall itself. Run the registered uninstall command. No files were removed.");
                    return InstallerExitCodes.Failure;
                }
                WaitingProcess? waiting = null;
                if (request.Length != 0)
                {
                    if (!machine || request.Length != 2
                        || !int.TryParse(request[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                        || !long.TryParse(request[1], NumberStyles.None, CultureInfo.InvariantCulture, out long started))
                        return InstallerExitCodes.SecurityRejected;
                    waiting = new WaitingProcess(id, started);
                }
                if (machine && !elevated) return waiting == null ? elevate() : InstallerExitCodes.AccessDenied;
                remove(machine, waiting);
                return InstallerExitCodes.Success;
            }
            catch (Exception error)
            {
                report("Uninstall failed: " + error.Message);
                return InstallerExitCodes.FromException(error);
            }
        }

        /// <summary>The same exe started as administrator. Its working directory is not the installation, which could
        /// not be deleted while a process stands in it.</summary>
        internal static ProcessStartInfo ElevatedStart(string exe, WaitingProcess waiting) =>
            new(exe, SilentArgument + " " + waiting.Id.ToString(CultureInfo.InvariantCulture) + " " + waiting.Started.ToString(CultureInfo.InvariantCulture))
            { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Environment.SystemDirectory };

        private static int Elevate()
        {
            var (id, started) = UpdateProcess.Current();
            using var elevated = Process.Start(ElevatedStart(OwnPath(), new WaitingProcess(id, started)))
                ?? throw new IOException("The elevated uninstall did not start.");
            elevated.WaitForExit();
            return elevated.ExitCode;
        }

        private static void Remove(bool machine, WaitingProcess? waiting)
        {
            string root = UninstallCompletion.InstallDirectory(machine), aside = RunningImage.NewPlace(machine);
            using var lease = InstallerExitCodes.Acquire(AppInfo.DisplayName, root);
            RunningImage.RemoveMoved(machine);
            RemoveChecked(root, machine, () => UninstallCompletion.RemoveOwned(machine, aside, waiting));
            if (machine) RunningImage.RemoveAtRestart(aside);
            UninstallCompletion.RemoveStaleHelpers(root, current: null);
            // KillerScan and its registration are gone by now, and nothing is left that could try again.
            InstallationFiles.TryRemoveEmpty(root);
        }

        /// <summary>Removes the installation in <paramref name="root"/>, for all users only after its checks passed.</summary>
        internal static void RemoveChecked(string root, bool machine, Action remove)
        {
            using (InstallationFiles.PinDirectory(root, mustExist: true))
            {
                if (machine) RequireTrustedInstallation(root);
                remove();
            }
        }

        /// <summary>Whether an install, update or uninstall of the copy in <paramref name="root"/> is running. Otherwise a
        /// busy uninstall means an open copy, even one in another session that can't be seen from here.</summary>
        internal static bool InstallerRuns(string root)
        {
            try
            {
                InstallerExitCodes.Acquire(AppInfo.DisplayName, root).Dispose();
                return false;
            }
            catch (Win32Exception error) when (error.NativeErrorCode == InstallerExitCodes.Busy) { return true; }
            // An administrator's lock isn't open to anyone else, but it is there.
            catch (UnauthorizedAccessException) { return true; }
        }

        /// <summary>Anyone may start the installed exe as administrator, so it first makes sure that only administrators
        /// can have put it there and that it is the publisher's.</summary>
        private static void RequireTrustedInstallation(string root)
        {
            using var identity = WindowsIdentity.GetCurrent();
            TrustedUpdate.ValidateMachineOwner(root, identity.Owner ?? throw new SecurityException("The administrator's account is unavailable."));
            var signer = CodeSignature.GetSignerInfo(Path.Combine(root, AppInfo.ExeName));
            if (!signer.valid || !CodeSignature.SamePublisher(signer.subject, ReleaseIdentity.PublisherCommonName))
                throw new SecurityException("The installed KillerScan does not match its trusted publisher.");
        }

        private static string Exe(bool machine) => Path.Combine(UninstallCompletion.InstallDirectory(machine), AppInfo.ExeName);

        private static string OwnPath()
        {
            using var self = Process.GetCurrentProcess();
            return self.MainModule!.FileName;
        }

        private static bool Same(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    }
}
