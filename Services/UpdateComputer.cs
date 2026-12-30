#if NET48 || WINDOWS
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using KillerFamily.Deployment;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace KillerScan.Services
{
    /// <summary>The Windows side of <see cref="FinishUpdate"/>, for the app that <see cref="AppInfo"/> describes.</summary>
    internal sealed partial class UpdateComputer : IUpdateComputer
    {
        /// <summary>Set for the new version's copy, so a missing .NET runtime ends it at once instead of behind a message box.</summary>
        internal const string NoRuntimeMessage = "DOTNET_DISABLE_GUI_ERRORS";

        public string RunningExe { get; } = OwnPath();
        public bool IsElevated => InstallerExitCodes.IsElevated();
        public string MachineFolder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppInfo.DisplayName);
        public string UserFolder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppInfo.DisplayName);
        public string ExeName => AppInfo.ExeName;
        public string AppName => AppInfo.DisplayName;
        public string DownloadPage => UpdateService.ReleasesUrl;
        public string CompanionRedo => "The " + AppInfo.UpdateCompanionName + " wasn't updated. To update it, run " + AppInfo.DisplayName + " as administrator with "
            + AppInfo.UpdateCompanionArguments + ".";
        public string NormalArguments => UpdateService.RelaunchArgument.Length == 0 ? "" : DesktopLaunch.Quote(UpdateService.RelaunchArgument);

        private static string UninstallKey => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppInfo.DisplayName;

        internal static string OwnPath()
        {
            using var self = Process.GetCurrentProcess();
            return self.MainModule!.FileName!;
        }

        public string? RegisteredMachineFolder()
        {
            using var key = Registry.LocalMachine.OpenSubKey(UninstallKey);
            return key?.GetValue("InstallLocation") as string;
        }

        public UpdateImage Inspect(string exe)
        {
            try
            {
                var name = ReleaseIdentity.ReadIdentity(exe);
                var signer = CodeSignature.GetSignerInfo(exe);
                return new UpdateImage(name.Name == AppInfo.DisplayName, name.Version!,
                    signer.valid && CodeSignature.SamePublisher(signer.subject, ReleaseIdentity.PublisherCommonName));
            }
            // An exe that says nothing about itself isn't this app.
            catch (SecurityException) { return new UpdateImage(false, new Version(0, 0, 0, 0), false); }
        }

        public IUpdateApp? FindApp(int id, long start)
        {
            // An administrator who isn't the person at the desktop may only look at their process with this right on.
            if (IsElevated) try { Process.EnterDebugMode(); } catch (Win32Exception) { }
            return UpdateProcess.Find(id, start);
        }

        public WaitHandle? OpenStop(string id) => UpdateStop.Open(id);

        public IDisposable Lock(string folder) => InstallerExitCodes.Acquire(AppInfo.DisplayName, folder);

        public void RecordVersion(UpdateKind kind, string version)
        {
            var root = kind == UpdateKind.Machine ? Registry.LocalMachine : Registry.CurrentUser;
            using (var uninstall = root.CreateSubKey(UninstallKey))
            {
                uninstall.SetValue("DisplayVersion", version);
                uninstall.SetValue("Publisher", "Steve the Killer");
            }
            using var app = root.CreateSubKey(@"Software\" + AppInfo.DisplayName);
            app.SetValue("Version", version);
        }

        public void RefreshCompanion(string exe)
        {
            if (AppInfo.UpdateCompanionPath.Length == 0 || !File.Exists(AppInfo.UpdateCompanionPath)) return;
            using var installer = Process.Start(CompanionStart(exe, IsElevated)) ?? throw new IOException("The " + AppInfo.UpdateCompanionName + " installer didn't start.");
            if (!installer.WaitForExit(30000)) throw new IOException("The " + AppInfo.UpdateCompanionName + " installer hasn't finished.");
            if (installer.ExitCode != 0) throw new IOException("The " + AppInfo.UpdateCompanionName + " installer stopped with exit code "
                + installer.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
        }

        /// <summary>APP HOOK: runs right before a permission prompt. Throw to refuse it, for example when the environment that
        /// the administrator's copy would inherit can't be trusted.</summary>
        static partial void BeforePermissionPrompt();

        /// <summary>How the companion's installer starts: with a permission prompt, unless this is an administrator already.</summary>
        internal static ProcessStartInfo CompanionStart(string exe, bool elevated)
        {
            var start = new ProcessStartInfo(exe, AppInfo.UpdateCompanionArguments)
            { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Environment.SystemDirectory };
            if (elevated) return start;
            BeforePermissionPrompt();
            start.UseShellExecute = true;
            start.Verb = "runas";
            return start;
        }

        public void Open(string exe, string arguments)
        {
            if (IsElevated) { DesktopLaunch.Start(exe, arguments).Dispose(); return; }
            var start = new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)! };
            using var app = StartChild(start, noRuntimeMessage: null) ?? throw new IOException(AppInfo.DisplayName + " didn't start.");
        }

        /// <summary>Starts a process with this one's variables, except that <see cref="NoRuntimeMessage"/> is as given, or absent.</summary>
        internal static Process? StartChild(ProcessStartInfo start, string? noRuntimeMessage)
        {
#if NET48
            // .NET Framework's list of a new process's variables throws when two names differ only by case, such as HTTP_PROXY
            // and http_proxy. Without that list the new process inherits them all, so this one's own setting changes for the start.
            string? own = Environment.GetEnvironmentVariable(NoRuntimeMessage);
            Environment.SetEnvironmentVariable(NoRuntimeMessage, noRuntimeMessage);
            try { return Process.Start(start); }
            finally { Environment.SetEnvironmentVariable(NoRuntimeMessage, own); }
#else
            if (noRuntimeMessage == null) start.EnvironmentVariables.Remove(NoRuntimeMessage);
            else start.EnvironmentVariables[NoRuntimeMessage] = noRuntimeMessage;
            return Process.Start(start);
#endif
        }

        // Best effort: a file Windows won't take now goes when the next update or an uninstall cleans up.
        public void DeleteAtRestart(string file) => MoveFileEx(file, null, 0x4 /* MOVEFILE_DELAY_UNTIL_REBOOT */);

        public void Sleep(TimeSpan time) => Thread.Sleep(time);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileEx(string existing, string? replacement, int flags);
    }

    /// <summary>Starts the new version's copies for <see cref="UpdateHandoff"/>, without a window or a runtime message box.</summary>
    internal sealed class UpdateLauncher : IUpdateLauncher
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public TimeSpan Now => _clock.Elapsed;
        public void Sleep(TimeSpan time) => Thread.Sleep(time);

        public IUpdateChild Start(string exe, string arguments, bool asDesktopUser)
        {
            if (asDesktopUser && InstallerExitCodes.IsElevated()) return UpdateProcess.StartAsDesktopUser(exe, arguments);
            var start = new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)! };
            var process = UpdateComputer.StartChild(start, noRuntimeMessage: "1") ?? throw new IOException("The new version didn't start.");
            return new UpdateProcess(process.SafeHandle);
        }
    }

    /// <summary>One process, held by a handle, so every question about it is about the same one even when its id is used again.</summary>
    internal sealed class UpdateProcess : IUpdateApp, IUpdateChild
    {
        private const uint Synchronize = 0x100000, QueryLimited = 0x1000;
        private const int InvalidParameter = 87;

        /// <summary>This object's own from the moment it exists, and closed only by <see cref="Dispose"/>.</summary>
        private readonly SafeProcessHandle _handle;

        internal UpdateProcess(SafeProcessHandle handle) => _handle = handle;

        private UpdateProcess(string exe, string arguments) => _handle = DesktopLaunch.Start(exe, arguments);

        private UpdateProcess(int id, out int error)
        {
            _handle = OpenProcess(Synchronize | QueryLimited, false, id);
            error = Marshal.GetLastWin32Error();
        }

        /// <summary>Starts a program with the desktop's rights, as <see cref="DesktopLaunch"/> does.</summary>
        internal static UpdateProcess StartAsDesktopUser(string exe, string arguments) => new(exe, arguments);

        /// <summary>This process, the way <see cref="Find"/> looks for it.</summary>
        internal static (int id, long start) Current()
        {
            using var self = Process.GetCurrentProcess();
            return (self.Id, StartTime(self.SafeHandle));
        }

        /// <summary>The running process with this id and start time (UTC ticks), or null when there is none.</summary>
        internal static UpdateProcess? Find(int id, long start)
        {
            var found = new UpdateProcess(id, out int error);
            try
            {
                if (found._handle.IsInvalid) return error == InvalidParameter ? null : throw new Win32Exception(error);
                if (StartTime(found._handle) != start || found.HasExited) return null;
                var result = found;
                found = null;
                return result;
            }
            finally { found?.Dispose(); }
        }

        public string Path
        {
            get
            {
                var text = new StringBuilder(32768);
                int length = text.Capacity;
                return QueryFullProcessImageName(_handle, 0, text, ref length) ? text.ToString() : throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        public bool HasExited => WaitForExit(TimeSpan.Zero);

        public int ExitCode => GetExitCodeProcess(_handle, out int code) ? code : throw new Win32Exception(Marshal.GetLastWin32Error());

        public bool WaitForExit(TimeSpan time) => WaitForSingleObject(_handle, (uint)time.TotalMilliseconds) switch
        {
            0 => true,
            0x102 /* WAIT_TIMEOUT */ => false,
            _ => throw new Win32Exception(Marshal.GetLastWin32Error()),
        };

        public void Kill()
        {
            // A process that ends by itself in between can't be stopped any more, and that is just as good.
            if (!TerminateProcess(_handle, InstallerExitCodes.Cancelled) && !HasExited) throw new Win32Exception(Marshal.GetLastWin32Error());
            WaitForExit(TimeSpan.FromSeconds(10));
        }

        public void Dispose() => _handle.Dispose();

        private static long StartTime(SafeProcessHandle process) => GetProcessTimes(process, out long created, out _, out _, out _)
            ? DateTime.FromFileTimeUtc(created).Ticks : throw new Win32Exception(Marshal.GetLastWin32Error());

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessTimes(SafeProcessHandle process, out long created, out long exited, out long kernel, out long user);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryFullProcessImageName(SafeProcessHandle process, int flags, StringBuilder path, ref int length);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetExitCodeProcess(SafeProcessHandle process, out int code);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TerminateProcess(SafeProcessHandle process, int code);
    }
}
#endif
