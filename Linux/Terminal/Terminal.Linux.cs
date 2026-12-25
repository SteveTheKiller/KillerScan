// The terminal's Linux half: which shell it starts and how, and the speed test's session inside it.
using KillerScan.Services;
using KillerScan.Terminal;

namespace KillerScan.Terminal
{
    internal sealed partial class TerminalControl
    {
        /// <summary>The value this session's shell marks must carry; see TerminalBuffer.PromptToken.</summary>
        internal string PromptToken => _buf.PromptToken;

        // No console host sits between the shell and this control here, so the speed test writes straight to the screen
        // and needs no pipe through the shell.
        private readonly IDisposable? _bridge = null;
        private void WriteShellManaged(string text) { }

        public async Task BeginShellManagedSessionAsync(CancellationToken cancellation)
        {
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (!_atPrompt)
            {
                cancellation.ThrowIfCancellationRequested();
                if (_closed || !HasShell || DateTime.UtcNow >= deadline) throw new IOException("The terminal shell did not become ready.");
                await Task.Delay(20, cancellation);
            }
            Send("\u0005\u0015");   // end of line, then erase it: anything typed but not sent is cleared
            await Task.Delay(60, cancellation);
            Drain();
            ClearScreen();
            IsManaged = true;
            _cursorOn = false;
        }

        public Task EndShellManagedSessionAsync()
        {
            IsManaged = false;
            ManagedInput = null;
            _cursorOn = true;
            Send("\r");   // the shell prints its prompt again under the results
            InvalidateVisual();
            return Task.CompletedTask;
        }
    }
}

namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        private static void EnsureBundledModules() { }   // PowerShell modules

        /// <summary>The bash command line: our start file, with this session's values in its environment. env replaces itself
        /// with the shell, so none of them stays on a command line other users can read.</summary>
        private static string ShellCommandLine(string? run, string token)
        {
            EnsurePromptScript();
            WritePromptPalette();
            string start = Path.Combine(PromptDir, "start.bash");
            WriteIfDifferent(start, ReadResource("KillerScan.Terminal.start.bash"));
            string Set(string name, string value) => QuoteArgument(name + "=" + value) + " ";
            // The AppImage and an unpacked copy aren't on PATH, so the short commands are told where this copy is.
            return "env " + Set("KS_TOKEN", token) + Set("KS_EXE", Environment.ProcessPath ?? "killerscan") + Set("KS_STATE", PromptPalettePath) + Set("KS_PROMPT_FILE", PromptScriptPath)
                + (string.IsNullOrEmpty(run) ? "" : Set("KS_RUN", run)) + "bash --rcfile " + QuoteArgument(start) + " -i";
        }
    }
}

namespace KillerScan.Services
{
    /// <summary>The programs device actions start, by full path (the Windows half is Services/SystemTools.cs).</summary>
    internal static class SystemTools
    {
        internal static string Path(string exe)
        {
            string name = exe.EndsWith(".exe", StringComparison.Ordinal) ? exe[..^4] : exe;
            // Shown in a dialog, so it is in the app's language.
            return Find(name) ?? throw new FileNotFoundException(string.Format(LocaleManager.Loc("Str_Linux_ToolMissing"), name));
        }
        private static string? Find(string name) => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':')
            .Where(System.IO.Path.IsPathRooted).Select(folder => System.IO.Path.Combine(folder, name)).FirstOrDefault(File.Exists);

        internal static string WorkingDirectory => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        /// <summary>Runs a command in a window of the desktop's own terminal.</summary>
        internal static void OpenTerminal(string command)
        {
            string terminal = new[] { "x-terminal-emulator", "konsole", "foot", "kgx", "gnome-terminal", "xfce4-terminal", "xterm" }.Select(Find).FirstOrDefault(p => p != null)
                ?? throw new FileNotFoundException(LocaleManager.Loc("Str_Linux_NoTerminal"));
            var args = ConPtySession.Split(command);
            Start(terminal, [System.IO.Path.GetFileName(terminal) is "gnome-terminal" or "kgx" ? "--" : "-e", Path(args[0]), .. args[1..]]);
        }
        internal static void OpenRemoteDesktop(string address)
        {
            if (Find("remmina") is { } remmina) { Start(remmina, ["-c", "rdp://" + address]); return; }
            OpenTerminal((Find("xfreerdp3") != null ? "xfreerdp3" : "xfreerdp") + " /v:" + address);
        }
        private static void Start(string program, string[] args) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(program, args) { WorkingDirectory = WorkingDirectory });
    }
}
