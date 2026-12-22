#if NET48 || WINDOWS
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace KillerScan.Services
{
    /// <summary>
    /// Starts a program with the desktop's own rights from a process that runs as administrator, so nothing the user did
    /// not start as administrator ends up as one. It works only when the desktop belongs to this same account and session
    /// and is itself not an administrator's; anything else throws, and nothing starts.
    /// </summary>
    internal static class DesktopLaunch
    {
        private const uint QueryLimited = 0x1000, QueryDuplicateAssign = 0xB, PrimaryRights = 0x18B, UnicodeEnvironment = 0x400;
        private const int TokenElevation = 20, ImpersonationLevel = 2, PrimaryToken = 1;

        /// <summary>Starts <paramref name="exe"/> in its own folder and gives the new process.</summary>
        internal static SafeProcessHandle Start(string exe, string arguments)
        {
            IntPtr shell = GetShellWindow();
            if (shell == IntPtr.Zero || GetWindowThreadProcessId(shell, out uint shellId) == 0) throw new IOException("The normal desktop shell is unavailable.");
            using (var self = Process.GetCurrentProcess())
            using (var shellProcess = Process.GetProcessById((int)shellId))
                if (shellProcess.SessionId != self.SessionId) throw new IOException("The shell is in another session.");

            IntPtr process = OpenProcess(QueryLimited, false, shellId), token = IntPtr.Zero, primary = IntPtr.Zero, environment = IntPtr.Zero;
            if (process == IntPtr.Zero) throw LastError();
            try
            {
                if (!OpenProcessToken(process, QueryDuplicateAssign, out token)) throw LastError();
                using (var shellUser = new WindowsIdentity(token))
                using (var current = WindowsIdentity.GetCurrent())
                    if (shellUser.User == null || shellUser.User != current.User) throw new IOException("The shell belongs to another account.");
                if (!GetTokenInformation(token, TokenElevation, out int elevated, sizeof(int), out int returned) || returned != sizeof(int) || elevated != 0)
                    throw new IOException("The desktop itself runs as administrator.");
                // Windows refuses the shell's own token here with access denied. A primary copy that can adjust its session
                // and defaults is what CreateProcessWithToken accepts.
                if (!DuplicateTokenEx(token, PrimaryRights, IntPtr.Zero, ImpersonationLevel, PrimaryToken, out primary)) throw LastError();
                if (!CreateEnvironmentBlock(out environment, primary, false)) throw LastError();
                var startup = new StartupInfo { Size = Marshal.SizeOf(typeof(StartupInfo)), Desktop = @"winsta0\default" };
                if (!CreateProcessWithToken(primary, 0, exe, new StringBuilder(Quote(exe) + " " + arguments), UnicodeEnvironment,
                        environment, Path.GetDirectoryName(exe)!, ref startup, out var started))
                    throw LastError();
                CloseHandle(started.Thread);
                return new SafeProcessHandle(started.Process, ownsHandle: true);
            }
            finally
            {
                if (environment != IntPtr.Zero) DestroyEnvironmentBlock(environment);
                if (primary != IntPtr.Zero) CloseHandle(primary);
                if (token != IntPtr.Zero) CloseHandle(token);
                CloseHandle(process);
            }
        }

        /// <summary>One argument, in quotes. Text that could end them early is refused.</summary>
        internal static string Quote(string value)
        {
            if (value.IndexOfAny(['"', '\r', '\n']) >= 0) throw new IOException("The launch path is invalid.");
            int slashes = value.Length - value.TrimEnd('\\').Length;
            return "\"" + value + new string('\\', slashes) + "\"";
        }

        private static Win32Exception LastError() => new(Marshal.GetLastWin32Error());

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct StartupInfo
        {
            public int Size;
            public string? Reserved, Desktop, Title;
            public int X, Y, Width, Height, XChars, YChars, Fill, Flags;
            public short Show, ReservedSize;
            public IntPtr ReservedBytes, Input, Output, Error;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInfo
        {
            public IntPtr Process, Thread;
            public uint ProcessId, ThreadId;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DuplicateTokenEx(IntPtr token, uint access, IntPtr attributes, int level, int type, out IntPtr duplicate);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int length, out int returned);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("userenv.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateEnvironmentBlock(out IntPtr environment, IntPtr token, [MarshalAs(UnmanagedType.Bool)] bool inherit);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("userenv.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyEnvironmentBlock(IntPtr environment);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("advapi32.dll", EntryPoint = "CreateProcessWithTokenW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateProcessWithToken(IntPtr token, uint flags, string application, StringBuilder command, uint creation,
            IntPtr environment, string directory, ref StartupInfo startup, out ProcessInfo process);
    }
}
#endif
