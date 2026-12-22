using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace KillerScan.Services
{
    /// <summary>
    /// Takes the running exe out of its installation folder. Windows doesn't delete a program that is running, but it
    /// can be moved elsewhere on the same drive, so an uninstall run by the installed exe leaves nothing behind there.
    /// </summary>
    internal static class RunningImage
    {
        private const int AccessDenied = 5, SharingViolation = 32, LockViolation = 33;
        private const uint DeleteAtRestart = 0x4; // MOVEFILE_DELAY_UNTIL_REBOOT
        private const string UserPrefix = "KillerScan-uninstalled-", MachinePrefix = ".KillerScan-uninstall-", Extension = ".exe";

        /// <summary>A new place for the running exe: the account's own Temp folder, or Program Files for all users,
        /// where only an administrator can reach it.</summary>
        internal static string NewPlace(bool machine) => Path.Combine(Folder(machine),
            (machine ? MachinePrefix : UserPrefix) + Guid.NewGuid().ToString("N") + Extension);

        // The fixed folder rather than Path.GetTempPath(), because TEMP can name another drive.
        private static string Folder(bool machine) => machine
            ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");

        /// <summary>Moves the exe, and tries again for a few seconds while something such as a virus scanner holds it.
        /// Without flags Windows refuses a move to another drive, where File.Move would copy the file instead.</summary>
        internal static void Move(string from, string to)
        {
            var elapsed = Stopwatch.StartNew();
            while (!MoveFileEx(from, to, 0))
            {
                int error = Marshal.GetLastWin32Error();
                if (error is not (AccessDenied or SharingViolation or LockViolation) || elapsed.Elapsed > TimeSpan.FromSeconds(5))
                    throw new Win32Exception(error);
                Thread.Sleep(250);
            }
        }

        /// <summary>Has Windows delete the moved exe at the next restart. That needs an administrator.</summary>
        internal static void RemoveAtRestart(string moved) => MoveFileEx(moved, null, DeleteAtRestart);

        /// <summary>Deletes exes that earlier uninstalls moved aside. One that can't go stays for the next time.</summary>
        internal static void RemoveMoved(bool machine) => RemoveMoved(Folder(machine), machine);

        internal static void RemoveMoved(string folder, bool machine)
        {
            string prefix = machine ? MachinePrefix : UserPrefix;
            string[] files;
            try { files = Directory.GetFiles(folder, prefix + "*" + Extension); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return; }
            foreach (string file in files)
            {
                // Windows matches more names than the pattern says, so the whole name is checked.
                string name = Path.GetFileName(file);
                if (name.Length != prefix.Length + 32 + Extension.Length || !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || !name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)
                    || !Guid.TryParseExact(name.Substring(prefix.Length, 32), "N", out _)) continue;
                try { File.Delete(file); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileEx(string existing, string? moved, uint flags);
    }
}
