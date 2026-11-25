using System.IO;
using System.Windows;
using System.Windows.Media;
using KillerScan.Terminal;

namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        private TerminalControl? _terminalControl;
        private bool _terminalPanelDisposed;
        private bool _terminalExited;
        private bool _terminalIsPing;
        private string? _terminalTitle;
        private string? _terminalStatusKey;
        private object? _terminalStatusArgument;
        private int _terminalPromptGeneration;

        private void ToggleTerminalPanel() => NewTerminal();

        /// <param name="command">
        /// An executable and its arguments, launched directly with no shell between. This is
        /// how anything carrying user input has to arrive.
        /// </param>
        /// <param name="shellCommand">
        /// Text run inside the styled PowerShell session once its prompt is up. Only ever code
        /// this app composed itself.
        /// </param>
        /// <summary>The scripted session for demo mode, built from the network on screen.</summary>
        private static string DemoTerminalTranscript() =>
            Services.DemoData.Current is { } scan ? Services.DemoData.TerminalTranscript(scan) : string.Empty;

        private void NewTerminal(string? command = null, string? title = null, string? shellCommand = null, bool managed = false)
        {
            if (_terminalPanelDisposed) return;
            if (_terminalControl == null || command != null || shellCommand != null || _terminalExited || managed || _terminalControl.IsManaged)
            {
                var previousBuffer = _terminalControl?.Buffer;
                if (_terminalControl != null)
                {
                    _workspaceBody.Children.Remove(_terminalControl);
                    _terminalControl.Dispose();
                }
                var terminal = _terminalControl = new TerminalControl();
                if (previousBuffer != null) terminal.Buffer.ImportHistory(previousBuffer);
                _terminalTitle = title;
                _terminalExited = false;
                _terminalIsPing = shellCommand?.StartsWith("ping.exe ", StringComparison.OrdinalIgnoreCase) == true;
                _terminalStatusKey = null;
                _terminalStatusArgument = null;
                terminal.GotKeyboardFocus += (_, _) => UpdateTerminalPanelStatus();
                terminal.PromptReady += () => TerminalPromptReady(terminal);
                terminal.InputRefused += () =>
                {
                    if (_terminalControl != terminal) return;
                    _terminalStatusKey = "Str_Term_InputRefused";
                    _terminalStatusArgument = null;
                    UpdateTerminalPanelStatus();
                };
                terminal.SpeedTestRequested += () =>
                {
                    if (_terminalControl == terminal) StartSpeedTest();
                };
                terminal.Exited += code =>
                {
                    if (_terminalControl != terminal) return;
                    _terminalExited = true;
                    _terminalStatusKey = "Str_Workspace_Exited";
                    _terminalStatusArgument = code;
                    UpdateTerminalPanelStatus();
                };
                terminal.StartFailed += error =>
                {
                    if (_terminalControl != terminal) return;
                    _terminalExited = true;
                    _terminalStatusKey = "Str_Workspace_StartFailed";
                    _terminalStatusArgument = error.Message;
                    UpdateTerminalPanelStatus();
                };
                terminal.LayoutTransform = new ScaleTransform(_appScale, _appScale);
                ShowWorkspaceContent(terminal, "terminal");
                if (managed)
                {
                    terminal.BeginManagedSession();
                    terminal.Focus();
                    UpdateTerminalPanelStatus();
                    return;
                }
                // Demo mode paints a scripted session instead of starting a shell, so a screenshot
                // never carries the real machine's name, paths, or history.
                if (Services.DemoData.Enabled)
                {
                    terminal.ShowScript(DemoTerminalTranscript());
                    _terminalControl.Focus();
                    UpdateTerminalPanelStatus();
                    return;
                }
                EnsureBundledModules();
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (command != null) terminal.Start(command, home);
                else
                {
                    string shell = ResolveTerminalShell();
                    terminal.Start(QuoteArgument(shell) + " -NoLogo" + PromptArgs(terminal.ManagedShellSetup +
                        (string.IsNullOrEmpty(shellCommand) ? "" : "; " + shellCommand), terminal.PromptToken), home);
                }
            }
            else ShowWorkspaceContent(_terminalControl, "terminal");
            _terminalControl.Focus();
            UpdateTerminalPanelStatus();
        }

        /// <summary>
        /// Uses the same shell command and semantic display colors as a typed ping.
        /// </summary>
        private static string PingCommand(string ip) =>
            "ping.exe -t " + ip;

        private bool InterruptTerminalPing()
        {
            if (_workspaceView != "terminal" || !_terminalIsPing || _terminalExited) return false;
            _terminalControl?.Send("\u0003");
            return true;
        }

        private static string ResolveTerminalShell() =>
            ResolveTerminalShellFrom(Environment.GetEnvironmentVariable("PATH") ?? "", File.Exists);

        // Only a fully qualified PATH folder (C:\... or \\server\...) is searched. A relative,
        // drive-relative or root-relative entry resolves against the current folder, which a
        // download folder or a planted pwsh.exe could control.
        internal static string ResolveTerminalShellFrom(string searchPath, Func<string, bool> exists)
        {
            foreach (string entry in searchPath.Split(Path.PathSeparator))
            {
                string directory = entry.Trim().Trim('"');
                bool qualified = directory.StartsWith(@"\\", StringComparison.Ordinal)
                    || directory.Length >= 3 && char.IsLetter(directory[0]) && directory[1] == ':' && (directory[2] == '\\' || directory[2] == '/');
                if (!qualified) continue;
                try
                {
                    string candidate = Path.Combine(directory, "pwsh.exe");
                    if (exists(candidate)) return candidate;
                }
                catch (ArgumentException) { }
            }
            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
                foreach (string version in new[] { "7", "7-preview" })
                {
                    string candidate = Path.Combine(Environment.GetFolderPath(folder), "PowerShell", version, "pwsh.exe");
                    if (exists(candidate)) return candidate;
                }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");
        }

        private async void TerminalPromptReady(TerminalControl terminal)
        {
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
            int generation = ++_terminalPromptGeneration;
            if (_terminalControl != terminal || _terminalPanelDisposed || _terminalExited || _speedTestRun != null) return;
            if (_terminalIsPing)
            {
                _terminalIsPing = false;
                _terminalTitle = null;
                _terminalStatusKey = "Str_Watch_Stopped";
                _terminalStatusArgument = null;
                UpdateTerminalPanelStatus();
            }
            string? statusKey = _terminalStatusKey;
            await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(10));
            if (generation != _terminalPromptGeneration || _terminalControl != terminal ||
                _terminalPanelDisposed || _terminalExited || terminal.HasRunningCommand ||
                _speedTestRun != null || _terminalStatusKey != statusKey) return;
            _terminalTitle = null;
            _terminalStatusKey = "Str_St_Ready";
            _terminalStatusArgument = null;
            UpdateTerminalPanelStatus();
        }

        private void RefreshTerminalPanelTheme()
        {
            _terminalControl?.RefreshTheme();
            UpdateTerminalPanelStatus();
        }

        private void UpdateTerminalPanelStatus()
        {
            if (_workspaceView != "terminal") return;
            string text = _terminalStatusKey == null ? _terminalTitle ?? Loc("Str_Workspace_Terminal")
                : string.Format(Loc(_terminalStatusKey), _terminalStatusArgument);
            // A continuous ping never ends on its own, so the way out belongs on screen while it
            // runs rather than only in the shortcuts overlay.
            if ((_terminalIsPing && !_terminalExited) || _speedTestRun != null) text += "   " + Loc("Str_Workspace_EscStop");
            StatusText.Text = text;
        }

        private void DisposeTerminalPanel()
        {
            _terminalPanelDisposed = true;
            _terminalControl?.Dispose();
        }
    }
}
