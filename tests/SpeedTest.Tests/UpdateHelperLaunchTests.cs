using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using KillerScan.Services;

/// <summary>
/// Runs the real unelevated self-update helper through the same launch the app uses, with a copy of cmd.exe
/// standing in for the downloaded update. Relaunch and the recovery report are recorded instead of opened.
/// The elevated path is the trusted machine helper, covered by <see cref="UpdateHandoffTests"/>.
/// </summary>
internal static class UpdateHelperLaunchTests
{
    private static readonly byte[] Original = Encoding.UTF8.GetBytes("original inert application image");
    // cmd.exe carries no embedded signature, so the publisher check is replaced and checked on its own.
    private static readonly string Signer = new string('A', 40);

    internal static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "KillerScan-update-helper-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            // Every helper limits modules to Windows PowerShell's own folder before any cmdlet can
            // autoload one planted in the user's Documents (review D2-001). The only statement allowed
            // ahead of the reset is an assignment that keeps the user's value for the reopened app.
            string arguments = ImmutablePowerShell.Arguments("exit 0");
            string bootstrap = UninstallCommandTests.Bootstrap(arguments);
            Require(bootstrap.StartsWith("$env:KillerOriginalPSModulePath=$env:PSModulePath;$env:PSModulePath=[IO.Path]::Combine($PSHOME,'Modules');", StringComparison.Ordinal),
                "The immutable helper saves the user's PSModulePath, then resets it before anything else runs.");
            Console.WriteLine("PASS every PowerShell helper loads modules only from Windows PowerShell's own folder.");

            byte[] standIn = File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, "cmd.exe"));
            LaunchShape(root, standIn);

            var ran = Case(root, "verified", standIn, standIn);
            Require(ran.Exit == 0 && ran.Target.SequenceEqual(standIn) && ran.Relaunched && !ran.ReportShown && !ran.DownloadLeft,
                "A verified update is published from the command-line helper and relaunched: " + ran);
            var swapped = Case(root, "swapped", standIn.Concat(new byte[] { 0 }).ToArray(), standIn);
            // The refused update leaves the installed copy untouched, reopens it and shows why.
            Require(swapped.Exit != 0 && swapped.Target.SequenceEqual(Original) && swapped.Relaunched && swapped.ReportShown,
                "A download replaced after verification is refused, the installed copy reopens and its recovery report is shown: " + swapped);
            Console.WriteLine("PASS the unelevated update helper publishes only the verified image and refuses a swapped download.");

            // The elevated helper has no window to report in, so a refused update reopens the
            // installed copy instead of leaving KillerScan closed with nothing said.
            var refused = Case(root, "elevated-swapped", standIn.Concat(new byte[] { 0 }).ToArray(), standIn, elevated: true);
            Require(refused.Exit != 0 && refused.Target.SequenceEqual(Original) && refused.Relaunched && !refused.ReportShown,
                "A refused elevated publication relaunches the installed copy: " + refused);
            Console.WriteLine("PASS a failed elevated publication reopens the installed KillerScan.");

            // Reopening can fail on its own (an administrator from another account, no desktop). The
            // update is finished by then, so it still succeeds and leaves no backup behind.
            var reopenFails = Case(root, "reopen-fails", standIn, standIn, elevated: true, relaunchFails: true);
            Require(reopenFails.Exit == 0 && reopenFails.Target.SequenceEqual(standIn) && !reopenFails.DownloadLeft
                    && !Directory.EnumerateFiles(Path.Combine(root, "reopen-fails"), "*.old*").Any(),
                "A relaunch failure after a finished publication is not reported as a failed update: " + reopenFails);
            Console.WriteLine("PASS a relaunch failure leaves a finished update finished.");
            ElevatedRelaunch(root, standIn);

            // Downloads from earlier attempts are swept; recent ones and other files are not.
            string temp = Path.Combine(root, "temp");
            Directory.CreateDirectory(temp);
            string old = Path.Combine(temp, "KillerScan_update_" + Guid.NewGuid().ToString("N") + ".exe");
            string recent = Path.Combine(temp, "KillerScan_update_" + Guid.NewGuid().ToString("N") + ".exe");
            string other = Path.Combine(temp, "KillerScan_update_notes.exe");
            foreach (string file in new[] { old, old + ".recovery.txt", recent, other }) File.WriteAllBytes(file, Original);
            foreach (string file in new[] { old, old + ".recovery.txt", other }) File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-2));
            UpdateService.SweepStaleDownloads(temp, DateTime.UtcNow);
            Require(!File.Exists(old) && !File.Exists(old + ".recovery.txt") && File.Exists(recent) && File.Exists(other),
                "Only update downloads and reports older than an hour are swept.");
            Console.WriteLine("PASS stale update downloads and their reports are swept.");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    // The cases above record the relaunch instead of running it, and only a real one proves Windows
    // accepts the token, so this needs an elevated process on the signed-in desktop, which CI has not.
    private static void ElevatedRelaunch(string root, byte[] standIn)
    {
        using var self = Process.GetCurrentProcess();
        if (!KillerFamily.Deployment.InstallerExitCodes.IsElevated()
            || !Process.GetProcessesByName("explorer").Any(shell => shell.SessionId == self.SessionId))
        {
            Console.WriteLine("SKIP the real elevated relaunch needs an elevated process on the signed-in desktop.");
            return;
        }
        string name = "relaunch-" + Guid.NewGuid().ToString("N");
        string target = Path.Combine(root, name + ".exe");
        File.WriteAllBytes(target, standIn);
        string script = "$ErrorActionPreference='Stop'\n" + UpdateImagePublication.Guard
            + "\n[KillerUpdateGuard]::Launch('" + target + "','',$true)";
        using var helper = Process.Start(UpdateService.HelperStart(script)) ?? throw new IOException("The update helper did not start.");
        if (!helper.WaitForExit(60000)) { helper.Kill(); throw new TimeoutException("The update helper did not finish."); }
        Process[] started = Process.GetProcessesByName(name);
        try
        {
            Require(helper.ExitCode == 0 && started.Length == 1,
                "An elevated helper starts the app with the desktop shell's token: exit " + helper.ExitCode + ", started " + started.Length);
        }
        finally
        {
            foreach (var process in started) { process.Kill(); process.WaitForExit(10000); process.Dispose(); }
        }
        Console.WriteLine("PASS an elevated helper really starts the app with the desktop shell's token.");
    }

    private static void LaunchShape(string root, byte[] standIn)
    {
        string download = Path.Combine(root, "launch.exe");
        File.WriteAllBytes(download, standIn);
        UpdateImagePublication.RememberVerified(download, Hash(standIn), Signer);
        int starts = 0;
        Exception? refusal = null;
        try
        {
            UpdateService.StartSwap(download, "9.9.9", new UpdateService.Platform
            {
                CanWrite = _ => true,
                Start = _ => { starts++; return null; }
            });
        }
        catch (Exception error) { refusal = error; }
        // The new version puts itself in place, so its publisher is checked here, before anything runs.
        Require(refusal is System.Security.SecurityException && starts == 0, "An update without KillerScan's signature is refused before anything starts: " + refusal);
        Require(File.ReadAllBytes(download).SequenceEqual(standIn), "A refused update leaves its download alone.");
        Require(!Directory.EnumerateFiles(AppDomain.CurrentDomain.BaseDirectory, ".update-*").Any(), "A refused update leaves nothing beside the app.");
        Console.WriteLine("PASS an update starts no PowerShell, and one without KillerScan's signature never runs.");
    }

    private sealed class Outcome
    {
        internal int Exit;
        internal byte[] Target = Array.Empty<byte>();
        internal bool Relaunched, ReportShown, DownloadLeft;
        public override string ToString() => "exit " + Exit + ", relaunched " + Relaunched + ", report shown " + ReportShown;
    }

    private static Outcome Case(string root, string name, byte[] download, byte[] verified, bool elevated = false, bool relaunchFails = false)
    {
        string folder = Path.Combine(root, name);
        Directory.CreateDirectory(folder);
        string target = Path.Combine(folder, "KillerScan.exe");
        string path = Path.Combine(folder, "download.exe");
        File.WriteAllBytes(target, Original);
        File.WriteAllBytes(path, download);
        UpdateImagePublication.RememberVerified(path, Hash(verified), Signer);
        string relaunched = Path.Combine(folder, "relaunched.txt");
        string shown = Path.Combine(folder, "report-shown.txt");
        string overrides = (relaunchFails ? "$ops.Relaunch = { param($plan) throw 'The shell belongs to another account.' }\n"
                : "$ops.Relaunch = { param($plan) [IO.File]::WriteAllText('" + relaunched + "', 'yes') }\n") +
            "$ops.ShowReport = { param($path) [IO.File]::WriteAllText('" + shown + "', $path) }\n" +
            "$ops.Publisher = { param($path, $plan) $plan.Thumb -eq '" + Signer + "' }\n" +
            // The stand-in installed copy carries no signature, so its certificate identity is replaced
            // too: recovery reopens only an image whose identity was recorded before publication.
            "$ops.VerifiedTargetThumb = { param($path, $signer) '" + Signer + "' }";
        // The elevated publication never opens a report window; TrustedUpdate builds it without one.
        string script = UpdateImagePublication.Script(path, target, elevated, "https://example.invalid/releases", "KillerScan",
            showReport: !elevated, overrides: overrides);
        using var process = Process.Start(UpdateService.HelperStart(script)) ?? throw new IOException("The update helper did not start.");
        if (!process.WaitForExit(60000)) { process.Kill(); throw new TimeoutException("The update helper did not finish."); }
        return new Outcome { Exit = process.ExitCode, Target = File.ReadAllBytes(target), Relaunched = File.Exists(relaunched),
            ReportShown = File.Exists(shown), DownloadLeft = File.Exists(path) };
    }

    private static string Hash(byte[] bytes)
    {
        using var sha256 = SHA256.Create();
        return BitConverter.ToString(sha256.ComputeHash(bytes)).Replace("-", "");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
