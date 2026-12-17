// A shell on a Linux pseudo-terminal, with the same members as the Windows app's ConPTY session (Terminal/ConPty.cs).
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace KillerScan.Terminal;

internal sealed partial class ConPtySession : IDisposable
{
    private readonly SafeFileHandle _master;
    private readonly ManualResetEventSlim _ended = new();
    private int _disposed;

    public Stream Output { get; }
    public Stream Input { get; }
    public int ProcessId { get; }
    public bool HasExited => _ended.IsSet;
    public event Action<int>? Exited;

    private ConPtySession(SafeFileHandle master, int pid)
    {
        (_master, ProcessId) = (master, pid);
        Output = new FileStream(master, FileAccess.Read, 0);
        Input = new FileStream(master, FileAccess.Write, 0);
    }

    public static ConPtySession Start(string commandLine, string workingDir, short cols, short rows)
    {
        string[] args = Split(commandLine);
        if (args.Length == 0) throw new ArgumentException("No program to start.", nameof(commandLine));
        int fd = posix_openpt(O_RDWR | O_NOCTTY | O_CLOEXEC);
        if (fd < 0) throw Failed("posix_openpt", Marshal.GetLastPInvokeError());
        var master = new SafeFileHandle(fd, true);
        try
        {
            if (grantpt(fd) != 0 || unlockpt(fd) != 0) throw Failed("unlockpt", Marshal.GetLastPInvokeError());
            var name = new byte[128];
            int error = ptsname_r(fd, name, name.Length);
            if (error != 0) throw Failed("ptsname_r", error);
            SetSize(fd, cols, rows);
            return new ConPtySession(master, Spawn(args, Encoding.UTF8.GetString(name, 0, Array.IndexOf(name, (byte)0)), workingDir));
        }
        catch { master.Dispose(); throw; }
    }

    /// <summary>
    /// The child starts its own session and then opens the terminal, which makes it the session's controlling one:
    /// that is what turns a Ctrl+C byte into an interrupt. posix_spawn does both without running managed code after a fork.
    /// </summary>
    private static int Spawn(string[] args, string terminal, string workingDir)
    {
        // Larger than the C library's structures, which are 80 and 336 bytes on glibc and smaller on musl.
        nint actions = Marshal.AllocHGlobal(1024), attributes = Marshal.AllocHGlobal(1024), signals = Marshal.AllocHGlobal(1024);
        nint[] argv = Strings(args), envp = Strings(Environment());
        bool actionsReady = false, attributesReady = false;
        try
        {
            Check("posix_spawn_file_actions_init", posix_spawn_file_actions_init(actions));
            actionsReady = true;
            Check("posix_spawnattr_init", posix_spawnattr_init(attributes));
            attributesReady = true;
            Check("addopen", posix_spawn_file_actions_addopen(actions, 0, terminal, O_RDWR, 0));
            Check("adddup2", posix_spawn_file_actions_adddup2(actions, 0, 1));
            Check("adddup2", posix_spawn_file_actions_adddup2(actions, 0, 2));
            if (Directory.Exists(workingDir)) Check("addchdir", posix_spawn_file_actions_addchdir_np(actions, workingDir));
            // .NET ignores some signals, and an ignored signal stays ignored in the program it starts.
            sigfillset(signals); Check("setsigdefault", posix_spawnattr_setsigdefault(attributes, signals));
            sigemptyset(signals); Check("setsigmask", posix_spawnattr_setsigmask(attributes, signals));
            Check("setflags", posix_spawnattr_setflags(attributes, POSIX_SPAWN_SETSIGDEF | POSIX_SPAWN_SETSIGMASK | POSIX_SPAWN_SETSID));
            int error = posix_spawnp(out int pid, args[0], actions, attributes, argv, envp);
            Check(args[0], error);
            return pid;
        }
        finally
        {
            // Destroyed on every path, so a failed setup step does not leak what the C library allocated.
            if (actionsReady) posix_spawn_file_actions_destroy(actions);
            if (attributesReady) posix_spawnattr_destroy(attributes);
            foreach (nint text in argv.Concat(envp)) Marshal.FreeCoTaskMem(text);
            Marshal.FreeHGlobal(actions); Marshal.FreeHGlobal(attributes); Marshal.FreeHGlobal(signals);
        }
    }

    private static IEnumerable<string> Environment()
    {
        foreach (System.Collections.DictionaryEntry pair in System.Environment.GetEnvironmentVariables())
            if (pair.Key is not ("TERM" or "COLORTERM" or "COLUMNS" or "LINES" or "TERM_PROGRAM")) yield return pair.Key + "=" + pair.Value;
        yield return "TERM=xterm-256color";
        yield return "COLORTERM=truecolor";
        yield return "TERM_PROGRAM=KillerScan";
    }
    private static nint[] Strings(IEnumerable<string> values) => [.. values.Select(Marshal.StringToCoTaskMemUTF8), 0];

    /// <summary>Splits a command line the way the shared files quote one (MainWindow.QuoteArgument): double quotes, with a
    /// backslash only special in front of a quote.</summary>
    internal static string[] Split(string line)
    {
        var args = new List<string>(); var word = new StringBuilder(); bool quoted = false, any = false;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '\\')
            {
                int slashes = 1;
                while (i + 1 < line.Length && line[i + 1] == '\\') { slashes++; i++; }
                bool beforeQuote = i + 1 < line.Length && line[i + 1] == '"';
                word.Append('\\', beforeQuote ? slashes / 2 : slashes); any = true;
                if (beforeQuote && slashes % 2 == 1) { word.Append('"'); i++; }
            }
            else if (line[i] == '"') { quoted = !quoted; any = true; }
            else if (line[i] == ' ' && !quoted) { if (any) args.Add(word.ToString()); word.Clear(); any = false; }
            else { word.Append(line[i]); any = true; }
        }
        if (any) args.Add(word.ToString());
        return [.. args];
    }

    public void WatchForExit() => new Thread(() =>
    {
        int status, result;
        while ((result = waitpid(ProcessId, out status, 0)) < 0 && Marshal.GetLastPInvokeError() == EINTR) { }
        _ended.Set();
        // A signal reports as 128 plus its number, as a shell reports it.
        Exited?.Invoke(result < 0 ? -1 : (status & 0x7f) != 0 ? 128 + (status & 0x7f) : (status >> 8) & 0xff);
    }) { IsBackground = true, Name = "Terminal exit" }.Start();

    public void Resize(short cols, short rows)
    {
        bool held = false;
        try { _master.DangerousAddRef(ref held); SetSize((int)_master.DangerousGetHandle(), cols, rows); }
        catch (ObjectDisposedException) { }
        finally { if (held) _master.DangerousRelease(); }
    }

    /// <summary>Hangs up as closing a terminal window does, then ends whatever ignored that.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        if (!HasExited) { kill(-ProcessId, SIGHUP); kill(-ProcessId, SIGCONT); }
        if (!_ended.Wait(2000)) { kill(-ProcessId, SIGKILL); _ended.Wait(2000); }
        _master.Dispose();
    }

    private static void SetSize(int fd, short cols, short rows) { ushort[] size = [(ushort)rows, (ushort)cols, 0, 0]; ioctl(fd, TIOCSWINSZ, size); }
    private static void Check(string what, int error) { if (error != 0) throw Failed(what, error); }
    private static IOException Failed(string what, int error) => new(what + ": " + Marshal.GetPInvokeErrorMessage(error));

    private const int O_RDWR = 2, O_NOCTTY = 0x100, O_CLOEXEC = 0x80000, EINTR = 4, SIGHUP = 1, SIGKILL = 9, SIGCONT = 18;
    private const short POSIX_SPAWN_SETSIGDEF = 4, POSIX_SPAWN_SETSIGMASK = 8, POSIX_SPAWN_SETSID = 0x80;
    private const nuint TIOCSWINSZ = 0x5414;
    [DllImport("libc", SetLastError = true)] private static extern int posix_openpt(int flags);
    [DllImport("libc", SetLastError = true)] private static extern int grantpt(int fd);
    [DllImport("libc", SetLastError = true)] private static extern int unlockpt(int fd);
    [DllImport("libc")] private static extern int ptsname_r(int fd, byte[] name, nint length);
    [DllImport("libc")] private static extern int ioctl(int fd, nuint request, ushort[] size);
    [DllImport("libc")] private static extern int kill(int pid, int signal);
    [DllImport("libc", SetLastError = true)] private static extern int waitpid(int pid, out int status, int options);
    [DllImport("libc")] private static extern int sigfillset(nint set);
    [DllImport("libc")] private static extern int sigemptyset(nint set);
    [DllImport("libc")] private static extern int posix_spawn_file_actions_init(nint actions);
    [DllImport("libc")] private static extern int posix_spawn_file_actions_destroy(nint actions);
    [DllImport("libc")] private static extern int posix_spawn_file_actions_addopen(nint actions, int fd, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, uint mode);
    [DllImport("libc")] private static extern int posix_spawn_file_actions_adddup2(nint actions, int fd, int target);
    [DllImport("libc")] private static extern int posix_spawn_file_actions_addchdir_np(nint actions, [MarshalAs(UnmanagedType.LPUTF8Str)] string path);
    [DllImport("libc")] private static extern int posix_spawnattr_init(nint attributes);
    [DllImport("libc")] private static extern int posix_spawnattr_destroy(nint attributes);
    [DllImport("libc")] private static extern int posix_spawnattr_setflags(nint attributes, short flags);
    [DllImport("libc")] private static extern int posix_spawnattr_setsigdefault(nint attributes, nint signals);
    [DllImport("libc")] private static extern int posix_spawnattr_setsigmask(nint attributes, nint signals);
    [DllImport("libc")] private static extern int posix_spawnp(out int pid, [MarshalAs(UnmanagedType.LPUTF8Str)] string file, nint actions, nint attributes, nint[] argv, nint[] envp);
}
