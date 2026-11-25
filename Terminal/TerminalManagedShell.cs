using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KillerScan.Terminal
{
    internal sealed partial class TerminalControl
    {
        private readonly string _bridgeName = "KillerScan-" + Guid.NewGuid().ToString("N");
        private NamedPipeServerStream? _bridge;
        private Task _bridgeWrites = Task.CompletedTask;

        /// <summary>The value this session's shell integration marks must carry; see TerminalBuffer.PromptToken.</summary>
        internal string PromptToken => _buf.PromptToken;

        // Output passes through the shell's console, so ConPTY owns its cursor and history.
        public string ManagedShellSetup =>
            NetworkColorSetup +
            "function global:Invoke-KillerScanSpeedTestBridge { " +
            "$p = [System.IO.Pipes.NamedPipeClientStream]::new('.', '" + _bridgeName + "', [System.IO.Pipes.PipeDirection]::In); " +
            "try { $p.Connect(10000); $r = [System.IO.StreamReader]::new($p, [System.Text.Encoding]::UTF8); " +
            "[Console]::Write(([char]27).ToString() + '[1A' + [char]13 + ([char]27).ToString() + '[2K'); " +
            "[Console]::Write([string]::new([char]10, [Console]::WindowHeight)); " +
            "[Console]::Write(([char]27).ToString() + '[H'); " +
            "while ($null -ne ($line = $r.ReadLine())) { [Console]::Write([System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($line))) } " +
            "} finally { $p.Dispose() } }; " +
            "function global:Invoke-KillerScanSpeedTest { [Console]::Write(([char]27).ToString() + ']133;KillerScan;SpeedTest;" + PromptToken + "' + [char]7) }; " +
            "Set-Alias -Name speedtest -Value Invoke-KillerScanSpeedTest -Scope Global";

        public async Task BeginShellManagedSessionAsync(CancellationToken cancellation)
        {
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (!_atPrompt)
            {
                cancellation.ThrowIfCancellationRequested();
                if (_closed || !HasShell || DateTime.UtcNow >= deadline)
                    throw new IOException("The terminal shell did not become ready.");
                await Task.Delay(20, cancellation);
            }
            var security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!,
                PipeAccessRights.FullControl, AccessControlType.Allow));
            var pipe = _bridge = new NamedPipeServerStream(_bridgeName, PipeDirection.Out, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, security);
            _bridgeWrites = Task.CompletedTask;
            // Esc first: anything typed at the prompt but not yet sent is cleared (PSReadLine and the
            // console's own line editor both revert the line on Esc), so the command is not appended to it.
            Send("\u001b");
            Send("Invoke-KillerScanSpeedTestBridge\r");
            IsManaged = true;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var registration = timeout.Token.Register(() => pipe.Dispose());
            try { await AcceptBridgeClientAsync(pipe, _pty!.ProcessId, timeout.Token); }
            catch { pipe.Dispose(); _bridge = null; IsManaged = false; throw; }
        }

        /// <summary>
        /// The pipe name shows in the shell's command line, so another process running as the user
        /// could connect first. Only the terminal's own shell is kept: anyone else is disconnected
        /// before a byte is written, and the wait goes on for the shell.
        /// </summary>
        internal static async Task AcceptBridgeClientAsync(NamedPipeServerStream pipe, int shellProcessId, CancellationToken cancellation)
        {
            while (true)
            {
                await pipe.WaitForConnectionAsync(cancellation).ConfigureAwait(false);
                if (GetNamedPipeClientProcessId(pipe.SafePipeHandle, out uint client) && client == (uint)shellProcessId) return;
                pipe.Disconnect();
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint clientProcessId);

        private void WriteShellManaged(string text)
        {
            var pipe = _bridge!;
            var bytes = Encoding.ASCII.GetBytes(Convert.ToBase64String(Encoding.UTF8.GetBytes(text)) + "\n");
            _bridgeWrites = _bridgeWrites.ContinueWith(async previous =>
            {
                await previous.ConfigureAwait(false);
                await pipe.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
                await pipe.FlushAsync().ConfigureAwait(false);
            }, TaskScheduler.Default).Unwrap();
        }

        public async Task EndShellManagedSessionAsync()
        {
            try { await _bridgeWrites; }
            finally
            {
                _bridge?.Dispose();
                _bridge = null;
                IsManaged = false;
                ManagedInput = null;
                _cursorOn = true;
                InvalidateVisual();
            }
        }
    }
}
