using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KillerScan.Engine;
using KillerScan.Features.Cli;
using KillerScan.Terminal;

internal static class TerminalSafetyTests
{
    // A relative PATH entry resolves against whatever folder the app runs from, so a pwsh.exe dropped there must
    // never become the terminal's shell.
    private static void RelativePathShell()
    {
        string folder = System.IO.Path.Combine(Environment.CurrentDirectory, "planted-shell");
        System.IO.Directory.CreateDirectory(folder);
        string planted = System.IO.Path.Combine(folder, "pwsh.exe");
        System.IO.File.WriteAllBytes(planted, []);
        string? path = Environment.GetEnvironmentVariable("PATH");
        try
        {
            Environment.SetEnvironmentVariable("PATH", "planted-shell;" + path);
            string shell = (string)typeof(KillerScan.Shell.MainWindow)
                .GetMethod("ResolveTerminalShell", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, null)!;
            if (!System.IO.Path.IsPathRooted(shell) || string.Equals(System.IO.Path.GetFullPath(shell), planted, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A relative PATH entry picked the terminal shell: " + shell);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", path);
            System.IO.Directory.Delete(folder, true);
        }
        Console.WriteLine("PASS: a relative PATH entry never supplies the terminal's pwsh.exe.");
    }

    // Each KillerScan run writes palette-<pid>.txt for its shells; exited runs' files are swept.
    private static void PromptPalettes()
    {
        string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "KillerScan-palettes-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(folder);
        try
        {
            string File(string name) { string path = System.IO.Path.Combine(folder, name); System.IO.File.WriteAllText(path, "ACCENT=#000000\n"); return path; }
            string self = File("palette-10.txt"), alive = File("palette-20.txt"), exited = File("palette-30.txt");
            string reused = File("palette-40.txt"), unrelated = File("palette-notes.txt");
            var starts = new Dictionary<int, DateTime?> { [20] = DateTime.UtcNow.AddHours(-1), [40] = DateTime.UtcNow.AddHours(1) };
            KillerScan.Shell.MainWindow.SweepPromptPalettes(folder, 10, pid => starts.TryGetValue(pid, out var start) ? start : null);
            Require(System.IO.File.Exists(self) && System.IO.File.Exists(alive) && System.IO.File.Exists(unrelated)
                    && !System.IO.File.Exists(exited) && !System.IO.File.Exists(reused),
                "Palette files of exited or reused process IDs are swept; running copies' files and other files stay.");
        }
        finally { System.IO.Directory.Delete(folder, true); }
        Console.WriteLine("PASS: prompt palette files from exited KillerScan runs are swept.");
    }

    internal static void Run()
    {
        PromptPalettes();
        RelativePathShell();
        string hostile ="node\u001b[2J\u001b[H\u001b]2;spoof\a\u001b]133;KillerScan;SpeedTest\a\r\ninjected\t\u009b31m";
        var device = new NetworkDevice { IpAddress = "192.0.2.1", Hostname = hostile, MacAddress = hostile,
            Vendor = hostile, DeviceType = hostile, OpenPorts = new List<int> { 22 } };
        var devices = new List<NetworkDevice> { device };
        foreach (bool ansi in new[] { false, true })
        {
            string table = CliRunner.Table(devices, true, ansi);
            string plain = Regex.Replace(table, "\u001b\\[(?:0|9[0-7]|1;37)m", "");
            Require(!plain.Contains('\u001b') && !plain.Contains('\u009b') && !plain.Contains('\a') && !plain.Contains('\t'),
                "Untrusted controls cannot escape CLI table cells, including plain redirected output.");
            Require(plain.Split(new[] { Environment.NewLine }, StringSplitOptions.None).Length == 3,
                "A hostile device cannot add CLI table rows.");
            Require(plain.Contains("\\x1B") && plain.Contains("\\x0A") && plain.Contains("\\x9B"), "Controls remain visible as escaped evidence.");
            CheckSideEffects(table);
        }
        ForgedShellMarks();
        BracketedPasteEndsAtThePrompt();
        var presentation = new TerminalScanPresentation(_ => "Column", () => 512);
        string embedded = presentation.Result(devices);
        string visible = Regex.Replace(embedded, "\u001b\\[(?:0|3[0-7]|1;37|2K)m?", "");
        Require(!visible.Contains('\u001b') && !visible.Contains('\u009b') && !visible.Contains('\a') && !visible.Contains('\t'), "Embedded results contain only application-owned ANSI sequences.");
        Require(visible.Contains("\\x1B") && visible.Contains("\\x0A") && visible.Contains("\\x9B"), "Embedded results retain escaped control evidence.");
        CheckSideEffects(embedded);
        string json = CliRunner.Render("json", devices, "fixture", "dark", false);
        using var document = JsonDocument.Parse(json);
        Require(document.RootElement[0].GetProperty("Hostname").GetString() == hostile && device.Hostname == hostile,
            "Structured JSON and the underlying device preserve the original network text.");
        Console.WriteLine("PASS: terminal presentation escapes controls while raw JSON preserves device text.");

        void CheckSideEffects(string output)
        {
            var buffer = new TerminalBuffer(1000, 10);
            buffer.OscDispatch(2, "Original title");
            int actions = 0;
            buffer.SpeedTestRequested += () => actions++;
            var parser = new VtParser(buffer);
            byte[] bytes = Encoding.UTF8.GetBytes(output);
            parser.Feed(bytes, bytes.Length);
            Require(buffer.Title == "Original title" && actions == 0, "Actual terminal parsing cannot execute a network-supplied title or application OSC command.");
        }
    }

    /// <summary>A remote host or banner that prints the private shell marks gets nothing; only the
    /// session's own token makes the prompt ready or starts a speed test.</summary>
    private static void ForgedShellMarks()
    {
        var buffer = new TerminalBuffer(80, 5);
        var other = new TerminalBuffer(80, 5);
        int prompts = 0, speedTests = 0;
        buffer.PromptReady += () => prompts++;
        buffer.SpeedTestRequested += () => speedTests++;
        var parser = new VtParser(buffer);
        void Feed(string text) { byte[] bytes = Encoding.UTF8.GetBytes(text); parser.Feed(bytes, bytes.Length); }
        Feed("\u001b]133;B\a\u001b]133;KillerScan;SpeedTest\a");
        Feed("\u001b]133;B;" + other.PromptToken + "\a\u001b]133;KillerScan;SpeedTest;" + other.PromptToken + "\a");
        Feed("\u001b]133;B;\a\u001b]133;KillerScan;SpeedTest;" + buffer.PromptToken + "x\a");
        Require(prompts == 0 && speedTests == 0, "Forged or foreign shell marks must not reach the prompt or speed test.");
        Require(buffer.PromptToken.Length == 32 && buffer.PromptToken != other.PromptToken, "Each terminal gets its own random token.");
        Feed("\u001b]133;KillerScan;SpeedTest;" + buffer.PromptToken + "\a\u001b]133;B;" + buffer.PromptToken + "\a");
        Require(prompts == 1 && speedTests == 1, "The session's own marks still work.");
        Console.WriteLine("PASS: forged shell marks cannot make the prompt ready or start a speed test.");
    }

    /// <summary>Paste skips its multi-line confirmation while bracketed paste is on, and any output
    /// can turn it on (an SSH host, a banner). The local prompt never asks for it, so the mode a
    /// program left behind ends when the session's own prompt mark arrives; a forged mark does not.</summary>
    private static void BracketedPasteEndsAtThePrompt()
    {
        var buffer = new TerminalBuffer(80, 5);
        var parser = new VtParser(buffer);
        void Feed(string text) { byte[] bytes = Encoding.UTF8.GetBytes(text); parser.Feed(bytes, bytes.Length); }
        Feed("\u001b[?2004h");
        Require(buffer.BracketedPaste, "A program can turn bracketed paste on.");
        Feed("\u001b]133;B;" + new TerminalBuffer(80, 5).PromptToken + "\a");
        Require(buffer.BracketedPaste, "A forged prompt mark does not change the mode.");
        Feed("\u001b]133;B;" + buffer.PromptToken + "\a");
        Require(!buffer.BracketedPaste, "The session's own prompt ends bracketed paste, so multi-line pastes are confirmed again.");
        Console.WriteLine("PASS: bracketed paste set by a program ends when the local prompt returns.");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
