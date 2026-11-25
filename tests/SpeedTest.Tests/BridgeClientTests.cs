using System;
using System.Diagnostics;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using KillerScan.Terminal;

// The speed-test bridge pipe talks only to the terminal's own shell. Another process that
// connects first is dropped, and the bridge keeps waiting for the shell.
internal static class BridgeClientTests
{
    public static async Task Run()
    {
        string name = "KillerScan-test-" + Guid.NewGuid().ToString("N");
        int self = Process.GetCurrentProcess().Id;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        using (var server = new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
        {
            // This process is not the shell, so its connection is refused and the wait goes on.
            var accept = TerminalControl.AcceptBridgeClientAsync(server, self + 1, timeout.Token);
            using var intruder = new NamedPipeClientStream(".", name, PipeDirection.In);
            intruder.Connect(5000);
            await Task.Delay(300);
            Require(!accept.IsCompleted, "A client that is not the shell is not accepted.");
            var buffer = new byte[1];
            int read;
            try { read = intruder.Read(buffer, 0, 1); } catch (System.IO.IOException) { read = 0; }
            Require(read == 0, "The refused client is disconnected without data.");
            timeout.Cancel();
            try { await accept; Require(false, "The wait ends only when canceled."); }
            catch (OperationCanceledException) { }
        }

        using var again = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using (var server = new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
        {
            var accept = TerminalControl.AcceptBridgeClientAsync(server, self, again.Token);
            using var shell = new NamedPipeClientStream(".", name, PipeDirection.In);
            shell.Connect(5000);
            await accept;
            Require(server.IsConnected, "The shell's own connection is accepted.");
        }

        Console.WriteLine("PASS: the speed-test bridge accepts only the terminal's shell.");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
