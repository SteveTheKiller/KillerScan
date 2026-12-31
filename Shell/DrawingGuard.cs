#nullable enable
#if NET48 || WINDOWS
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KillerFamily.Shell
{
    /// <summary>
    /// Watches the first drawing. WPF loads the graphics driver for it, also when it will draw without the graphics card,
    /// and waits for as long as the driver takes. A driver that hangs there would leave a process with no window that
    /// keeps a processor core busy until somebody ends it. Such a start is ended after 10 seconds and tried once more,
    /// without the graphics card. A slow PC that is still loading gets up to a minute.
    /// <para>In an app: <c>KillerFamily.Shell.DrawingGuard.Watch(e.Args);</c> in OnStartup, after the helpers without a window,
    /// before anything draws (the grain, a theme, a window) and before the app takes a message that can only be read once. An app
    /// that looks for a running one first asks for <see cref="Again"/> before it looks. Behind the arguments go the switches that open a window, such as "--demo". A start
    /// with any other switch or word isn't watched and never ended: it may be an update, an installation or a command that
    /// somebody waits for. An app that sets RenderOptions.ProcessRenderMode itself asks <see cref="Again"/> as well.</para>
    /// </summary>
    /// <remarks>
    /// A driver that hangs while it loads keeps Windows' loader lock. From then on this process can't start a thread, load
    /// a library or end in the usual way. So both threads run, and all they call is looked up, before the drawing starts.
    /// </remarks>
    internal static class DrawingGuard
    {
        /// <summary>Set for a start that follows one that couldn't draw, to the number of that process.</summary>
        internal const string Variable = "KILLER_DRAWING_AGAIN";

        internal const int FirstLimit = 10_000;
        internal const int SecondLimit = 60_000;   // nothing comes after it, so a slow PC gets its time
        private const int Grace = 5_000;
        private const uint Loading = 100;   // memory pages a second that a process touches for the first time while it still loads

        /// <summary>This process follows one that couldn't draw, so it leaves the graphics card alone. The programs that
        /// it starts don't get to know. Whoever asks first waits until the other one is gone, and with it all it held.</summary>
        internal static bool Again { get; } = TakeVariable();

        private static bool TakeVariable()
        {
            string? last = Environment.GetEnvironmentVariable(Variable);
            if (string.IsNullOrEmpty(last)) return false;
            Environment.SetEnvironmentVariable(Variable, null);
            try
            {
                if (int.TryParse(last, out int id))
                    using (var process = Process.GetProcessById(id)) process.WaitForExit(Grace);
            }
            catch (Exception) { }   // it's gone already, or Windows doesn't let us look
            return true;
        }

        /// <summary>Whether a start with these arguments opens the app's window: none, a file or a folder, or one of the
        /// switches the app names.</summary>
        internal static bool OpensAWindow(string[] args, params string[] switches)
            => args.Length == 0 || Array.Exists(switches, one => string.Equals(one, args[0], StringComparison.OrdinalIgnoreCase))
                || !args[0].StartsWith("/", StringComparison.Ordinal) && !args[0].StartsWith("-", StringComparison.Ordinal)
                    && (File.Exists(args[0]) || Directory.Exists(args[0]));

        /// <summary>Draws one dot and watches it, in a start that opens a window.</summary>
        /// <param name="switches">The app's switches that open its window.</param>
        internal static void Watch(string[] args, params string[] switches) => Watch(args, null, switches);

        /// <param name="launcher">For an app whose portable copy is unpacked by a launcher that waits for it and cleans up: how
        /// the launcher's two variables begin, such as KILLERPDF_LAUNCHER for KILLERPDF_LAUNCHER_PATH and _PID. The second try
        /// goes through the launcher then, which unpacks a copy of its own.</param>
        internal static void Watch(string[] args, string? launcher, string[] switches) => Watch(args, launcher, switches, Dot);

        internal static void Watch(string[] args, string? launcher, string[] switches, Action draw)
        {
            if (Again) RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            if (Debugger.IsAttached || !Again && !OpensAWindow(args, switches)) return;
            string? program = null, folder = null;
            if (!Again && (program = RunningLauncher(launcher)) != null) folder = Path.GetDirectoryName(program);
            else if (!Again)
                using (var me = Process.GetCurrentProcess()) program = me.MainModule!.FileName;
            Run(draw, Again ? SecondLimit : FirstLimit, program,Marshal.PtrToStringUni(GetCommandLineW()) ?? "", endCode: 1, folder);
        }

        /// <summary>The same for a process without a window that nobody would end. It isn't started again, and its real work has
        /// no time limit.</summary>
        internal static void TryOut() => Run(Dot, SecondLimit, null, "", endCode: 1);

        private static void Dot() => _ = new WriteableBitmap(1, 1, 96, 96, PixelFormats.Bgra32, null);

        private static string? RunningLauncher(string? variables)
        {
            if (variables == null || Environment.GetEnvironmentVariable(variables + "_PATH") is not { Length: > 0 } path
                || !int.TryParse(Environment.GetEnvironmentVariable(variables + "_PID"), out int id)) return null;
            try
            {
                using var process = Process.GetProcessById(id);
                return string.Equals(process.MainModule?.FileName, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) ? path : null;
            }
            catch (Exception) { return null; }   // it has ended, or it belongs to somebody else
        }

        /// <param name="program">What to start when the drawing takes too long, or null to only end.</param>
        /// <param name="folder">The folder it starts in, or null for this process' own.</param>
        internal static void Run(Action draw, int milliseconds, string? program, string command, int endCode, string? folder = null)
        {
            foreach (var method in typeof(DrawingGuard).GetMethods(BindingFlags.Static | BindingFlags.NonPublic))
                if (method.IsDefined(typeof(DllImportAttribute), false)) Marshal.Prelink(method);
            var line = new StringBuilder(command, command.Length + 1);   // Windows may write into it
            var startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
            var memory = new MemoryCounters { Size = Marshal.SizeOf<MemoryCounters>() };
            IntPtr self = GetCurrentProcess();
            string number;
            using (var me = Process.GetCurrentProcess()) number = me.Id.ToString();
            K32GetProcessMemoryInfo(self, ref memory, memory.Size);
            int state = 0;   // 1: it has drawn. 2: it took too long.

            using var done = new ManualResetEvent(false);
            using var ready = new CountdownEvent(2);
            Thread Start(Action watch)
            {
                RuntimeHelpers.PrepareDelegate(watch);
                var thread = new Thread(() => { ready.Signal(); watch(); }) { IsBackground = true, Name = "First drawing" };
                thread.Start();
                return thread;
            }

            var first = Start(() =>
            {
                if (done.WaitOne(milliseconds)) return;
                // A driver that hangs loads nothing more. A slow PC does.
                K32GetProcessMemoryInfo(self, ref memory, memory.Size);
                for (int waited = milliseconds; waited < SecondLimit; waited += 1000)
                {
                    uint before = memory.PageFaults;
                    if (done.WaitOne(1000)) return;
                    K32GetProcessMemoryInfo(self, ref memory, memory.Size);
                    if (unchecked(memory.PageFaults - before) < Loading) break;
                }
                if (Interlocked.CompareExchange(ref state, 2, 0) != 0) return;
                if (program != null)
                {
                    SetEnvironmentVariableW(Variable, number);
                    CreateProcessW(program, line, IntPtr.Zero, IntPtr.Zero, false, NoConsoleWindow, IntPtr.Zero, folder, ref startup, out _);
                }
                TerminateProcess(self, endCode);
            });
            // Starting a program can wait for the loader lock too. This process ends either way.
            var second = Start(() =>
            {
                while (!done.WaitOne(1000))
                    if (Volatile.Read(ref state) == 2 && !done.WaitOne(Grace)) TerminateProcess(self, endCode);
            });
            ready.Wait();

            try { draw(); }
            finally
            {
                bool inTime = Interlocked.CompareExchange(ref state, 1, 0) == 0;
                if (!inTime) Thread.Sleep(Timeout.Infinite);   // the next one is already on its way, and this one is ending
                done.Set();
                first.Join();
                second.Join();
            }
        }

        private const uint NoConsoleWindow = 0x08000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfo
        {
            public int Size;
            public IntPtr Reserved, Desktop, Title;
            public int X, Y, Width, Height, CharsWide, CharsHigh, Fill, Flags;
            public short Show, ReservedSize;
            public IntPtr ReservedData, Input, Output, Error;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInfo { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryCounters
        {
            public int Size;
            public uint PageFaults;
            public IntPtr PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool, PeakNonPagedPool, NonPagedPool, PagefileUse, PeakPagefileUse;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll")] private static extern IntPtr GetCommandLineW();
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll")] private static extern bool K32GetProcessMemoryInfo(IntPtr process, ref MemoryCounters counters, int size);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool SetEnvironmentVariableW(string name, string value);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll")] private static extern bool TerminateProcess(IntPtr process, int code);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessW(string program, StringBuilder command, IntPtr processAccess, IntPtr threadAccess, bool inherit,
            uint flags, IntPtr environment, string? folder, ref StartupInfo startup, out ProcessInfo process);
    }
}
#endif
