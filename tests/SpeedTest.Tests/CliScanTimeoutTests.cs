using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using KillerScan.Engine;
using KillerScan.Features.Cli;

/// <summary>
/// killerscan scan /timeout ends the scan, not its results: the devices found by then are printed and exported,
/// the status says the scan stopped early, how far it got and which devices it hadn't checked, and exit code 4
/// tells a script the list isn't complete. Nothing is sent: every echo request is answered here.
/// </summary>
internal static class CliScanTimeoutTests
{
    private const string NoNetwork = "neighbor-cache,arp,tcp-liveness,dns,mdns,ssdp,ports,http,tls,ssh,snmp,netbios";

    internal static void Run()
    {
        var seam = typeof(NetworkScanner).Assembly.GetType("KillerScan.Engine.ScanSource")!
            .GetProperty("PingOverride", BindingFlags.NonPublic | BindingFlags.Static) ?? throw new Exception("ScanSource.PingOverride not found.");
        var silent = new TaskCompletionSource<(bool, int)>().Task;
        void Answer(Func<string, int, bool> answers)
        {
            var asked = new Dictionary<string, int>();
            seam.SetValue(null, (Func<IPAddress, int, Task<(bool, int)>>)((address, _) =>
            {
                string ip = address.ToString();
                int time;
                lock (asked) { asked.TryGetValue(ip, out time); asked[ip] = ++time; }
                return answers(ip, time) ? Task.FromResult((true, 64)) : silent;
            }));
        }
        string folder = Path.Combine(Path.GetTempPath(), "KillerScan-timeout-" + Guid.NewGuid().ToString("N"));
        try
        {
            // .5 is found and checked, .9 is found and stops answering while it's checked, the rest stay silent.
            Answer((ip, time) => ip == "192.0.2.5" || ip == "192.0.2.9" && time == 1);
            var clock = Stopwatch.StartNew();
            var (code, text, err) = Scan("192.0.2.1-12", "/json", "/timeout", "2");
            Require(clock.ElapsedMilliseconds < 9000, $"The scan ran {clock.ElapsedMilliseconds} ms past a 2 second limit.");
            Require(text.Contains("192.0.2.5") && text.Contains("192.0.2.9"), "The devices found by then are printed; got \"" + text.Trim() + "\". stderr: " + err);
            Require(code == 4, $"A scan stopped at its limit ends with exit code 4, not {code}.");
            Require(err.Contains("Operation timed out after 2 seconds, ") && err.Contains("2 devices") && err.Contains("%"), "The status says why it stopped, how far it got and what it found: " + err);
            Require(err.Contains("1 of them") && err.Contains("192.0.2.9") && !err.Contains("192.0.2.5"), "The status names only the device it hadn't checked: " + err);
            Require(!err.Contains("KillerScan complete"), "A stopped scan is not called complete: " + err);

            // Exported and quiet, as a script runs it: the file gets the devices and says it isn't a whole scan.
            Directory.CreateDirectory(folder);
            string report = Path.Combine(folder, "scan.html");
            Answer((ip, _) => ip == "192.0.2.5");
            (code, text, err) = Scan("192.0.2.1-12", "/quiet", "/export", report, "/timeout", "2");
            Require(code == 4 && text.Length == 0 && File.Exists(report), $"A quiet stopped scan still writes its export (exit {code}): {err}");
            string html = File.ReadAllText(report);
            Require(html.Contains("192.0.2.5") && html.Contains("Partial scan"), "The report lists the device and calls itself a partial scan.");
            Require(err.Contains("Operation timed out after 2 seconds, ") && err.Contains("1 device "), "/quiet doesn't hide that the list isn't complete: " + err);

            Answer((_, _) => false);
            (code, text, err) = Scan("192.0.2.1-12", "/json", "/fail-empty", "/timeout", "1");
            Require(code == 4 && text.Trim() == "[]" && err.Contains("no devices"), $"Nothing found by the limit is an empty list, not an answer (exit {code}): {text.Trim()} {err}");

            Answer((ip, _) => true);
            (code, text, err) = Scan("192.0.2.5", "/json", "/timeout", "30");
            Require(code == 0 && text.Contains("192.0.2.5") && err.Contains("KillerScan complete"), $"A scan that ends within its limit is a whole one (exit {code}): {err}");

            Answer((_, _) => false);
            (code, text, err) = Command(true, "192.0.2.5", "/json", "/skip", NoNetwork, "/timeout", "1");
            Require(code == 1 && text.Length == 0 && err.Contains("timed out after 1 second"), $"A probe has nothing to hand over and still fails (exit {code}): {text} {err}");
        }
        finally
        {
            seam.SetValue(null, null);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
        Console.WriteLine("PASS: a scan that reaches /timeout keeps the devices it found and says it stopped early.");
    }

    private static (int Code, string Out, string Err) Scan(string target, params string[] args) =>
        Command(false, [target, "/skip", NoNetwork, .. args]);

    private static (int Code, string Out, string Err) Command(bool probe, params string[] args)
    {
        var positionals = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("/", StringComparison.Ordinal)) { positionals.Add(args[i]); continue; }
            options[args[i]] = args[i] is "/json" or "/quiet" or "/fail-empty" ? "" : args[++i];
        }
        var run = typeof(CliRunner).GetMethod("RunDevices", BindingFlags.NonPublic | BindingFlags.Static) ?? throw new Exception("CliRunner.RunDevices not found.");
        var @out = new StringWriter();
        var err = new StringWriter();
        var work = Task.Run(() => (int)run.Invoke(null, new object[] { positionals, options, @out, err, probe })!);
        if (!work.Wait(TimeSpan.FromSeconds(60))) throw new Exception("The command never ended: " + string.Join(" ", args));
        return (work.Result, @out.ToString(), err.ToString());
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
}
