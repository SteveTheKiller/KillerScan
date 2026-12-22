using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using KillerFamily.Deployment;
using KillerScan.Services;

internal static class UninstallCommandTests
{
    private const string UserExe = @"C:\Users\me\AppData\Local\Programs\KillerScan\KillerScan.exe";
    private const string MachineExe = @"C:\Program Files\KillerScan\KillerScan.exe";

    internal static void Run()
    {
        RegisteredCommands();
        Console.WriteLine("PASS Windows registers the installed exe itself as the uninstall command.");
        Decisions();
        Console.WriteLine("PASS an uninstall removes only the installed copy it runs from, and asks for administrator rights once.");

        RefusesAnUntrustedInstallation();
        Console.WriteLine("PASS an all-users uninstall refuses a folder that isn't the administrators' own.");

        TellsAnInstallerFromAnOpenCopy();
        Console.WriteLine("PASS a busy uninstall knows whether another install or update is the reason.");

        // Another user's KillerScan cannot be inspected; it is a different image, not a reason to abort.
        if (UninstallCompletion.RunsImage(() => throw new Win32Exception(5), UserExe)
            || UninstallCompletion.RunsImage(() => throw new InvalidOperationException("exited"), UserExe)
            || UninstallCompletion.RunsImage(() => @"C:\Users\other\AppData\Local\Programs\KillerScan\KillerScan.exe", UserExe)
            || !UninstallCompletion.RunsImage(() => UserExe.ToUpperInvariant(), UserExe))
            throw new InvalidOperationException("Only a readable process running the owned image blocks uninstall.");
        Console.WriteLine("PASS an unreadable KillerScan process from another session does not block uninstall.");
        InstallationTrustPolicyTests.Run();
    }

    private static void RegisteredCommands()
    {
        // choco/tools/chocolateyUninstall.ps1 and deployment tools run these exactly as registered.
        string programs = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetEnvironmentVariable("ProgramFiles")!;
        string local = Environment.GetEnvironmentVariable("LOCALAPPDATA")!;
        Same("\"" + programs + "\\KillerScan\\KillerScan.exe\" /uninstall", UninstallCompletion.Command(machine: true, silent: false));
        Same("\"" + programs + "\\KillerScan\\KillerScan.exe\" /uninstall-silent", UninstallCompletion.Command(machine: true, silent: true));
        Same("\"" + local + "\\Programs\\KillerScan\\KillerScan.exe\" /uninstall", UninstallCompletion.Command(machine: false, silent: false));
        Same("\"" + local + "\\Programs\\KillerScan\\KillerScan.exe\" /uninstall-silent", UninstallCompletion.Command(machine: false, silent: true));

        var start = SelfUninstall.ElevatedStart(MachineExe, new WaitingProcess(42, 5678));
        Same(MachineExe, start.FileName);
        Same("/uninstall-silent 42 5678", start.Arguments);
        Same(Environment.SystemDirectory, start.WorkingDirectory);
        Require(start.UseShellExecute && start.Verb == "runas", "The all-users uninstall asks Windows for administrator rights.");
    }

    private static void RefusesAnUntrustedInstallation()
    {
        string folder = Path.Combine(Path.GetTempPath(), "KillerScan-untrusted-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "KillerScan.exe"), "Not KillerScan");
            bool refused = false, removed = false;
            try { SelfUninstall.RemoveChecked(folder, machine: true, () => removed = true); }
            catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException) { refused = true; }
            Require(refused && !removed, "A folder in Temp with an unsigned exe is not an all-users installation.");
            SelfUninstall.RemoveChecked(folder, machine: false, () => removed = true);
            Require(removed, "A just-me installation belongs to the user, so it needs no such check.");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    private static void TellsAnInstallerFromAnOpenCopy()
    {
        string folder = Path.Combine(Path.GetTempPath(), "KillerScan-lock-" + Guid.NewGuid().ToString("N"));
        Require(!SelfUninstall.InstallerRuns(folder), "Nothing holds the lock.");
        // The lock belongs to a thread, so another one stands in for the other installer.
        using var held = new ManualResetEvent(false);
        using var release = new ManualResetEvent(false);
        var installer = new Thread(() => { using (InstallerExitCodes.Acquire("KillerScan", folder)) { held.Set(); release.WaitOne(10000); } });
        installer.Start();
        try { Require(held.WaitOne(10000) && SelfUninstall.InstallerRuns(folder), "Another installer holds the lock."); }
        finally { release.Set(); installer.Join(); }
        Require(!SelfUninstall.InstallerRuns(folder), "It's free again.");
    }

    private static void Decisions()
    {
        int elevations = 0;
        string removed = "";
        int Uninstall(string exe, bool elevated, params string[] request)
        {
            elevations = 0;
            removed = "";
            return SelfUninstall.Run(exe, UserExe, MachineExe, elevated, request, () => { elevations++; return InstallerExitCodes.Busy; },
                (machine, waiting) => removed = (machine ? "machine" : "user") + (waiting == null ? "" : " " + waiting.Id + " " + waiting.Started));
        }

        Require(Uninstall(UserExe.ToUpperInvariant(), false) == 0 && removed == "user" && elevations == 0, "A just-me copy removes itself.");
        Require(Uninstall(UserExe, true) == 0 && removed == "user", "An administrator's just-me copy removes itself too.");
        Require(Uninstall(MachineExe, true) == 0 && removed == "machine" && elevations == 0, "With administrator rights the all-users copy removes itself.");
        Require(Uninstall(MachineExe, false) == InstallerExitCodes.Busy && removed == "" && elevations == 1,
            "Without them it asks once and gives the elevated copy's result.");
        Require(Uninstall(MachineExe, true, "42", "5678") == 0 && removed == "machine 42 5678", "The elevated copy knows who waits for it.");
        Require(Uninstall(MachineExe, false, "42", "5678") == InstallerExitCodes.AccessDenied && removed == "" && elevations == 0,
            "A copy that should have been elevated never asks again.");

        // A build in a scratch folder must never take the installed copy with it.
        Require(Uninstall(@"D:\Downloads\KillerScan.exe", true) == InstallerExitCodes.Failure && removed == "" && elevations == 0, "A portable copy removes nothing.");
        foreach (var request in new[] { new[] { "42" }, new[] { "42", "x" }, new[] { "-1", "5678" }, new[] { "42", "5678", "9" } })
            Require(Uninstall(MachineExe, true, request) == InstallerExitCodes.SecurityRejected && removed == "", "A malformed request is refused.");
        Require(Uninstall(UserExe, true, "42", "5678") == InstallerExitCodes.SecurityRejected && removed == "", "Nobody waits for a just-me uninstall.");

        Require(SelfUninstall.Run(UserExe, UserExe, MachineExe, false, [], () => 0, (_, _) => throw new Win32Exception(InstallerExitCodes.Busy))
            == InstallerExitCodes.Busy, "An open copy gives 1618.");
        Require(SelfUninstall.Run(MachineExe, UserExe, MachineExe, false, [], () => throw new Win32Exception(1223), (_, _) => { })
            == InstallerExitCodes.Cancelled, "Saying No to Windows gives 1223.");
    }

    private static void Same(string expected, string actual) =>
        Require(string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase), "Expected " + expected + " but got " + actual);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static string Decode(string arguments)
    {
        string bootstrap = Bootstrap(arguments);
        Parse(bootstrap);
        var compressed = Regex.Match(bootstrap, @"FromBase64String\('([A-Za-z0-9+/=]+)'\)");
        using var input = new MemoryStream(Convert.FromBase64String(compressed.Groups[1].Value));
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    internal static string Bootstrap(string arguments)
    {
        var encoded = Regex.Match(arguments, @"-EncodedCommand ([A-Za-z0-9+/=]+)$");
        if (encoded.Success) return Encoding.Unicode.GetString(Convert.FromBase64String(encoded.Groups[1].Value));
        var command = Regex.Match(arguments, "-Command \"([^\"]*)\"$", RegexOptions.Singleline);
        if (command.Success) return command.Groups[1].Value;
        throw new InvalidOperationException("The immutable helper has no recognized command bootstrap.");
    }

    internal static void Parse(string script)
    {
        // Parse the actual command without executing any installation or registry operation. The
        // script goes through a file: wrapping an already encoded helper in a second command line
        // would hit the Windows command limit long before the real helper does.
        string file = Path.Combine(Path.GetTempPath(), "KillerScan-parse-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(file, script, new UTF8Encoding(false));
        try
        {
            string check = "$text=[IO.File]::ReadAllText('" + file.Replace("'", "''")
                + "',[Text.Encoding]::UTF8);$tokens=$null;$errors=$null;[Management.Automation.Language.Parser]::ParseInput($text,[ref]$tokens,[ref]$errors)|Out-Null;"
                + "if($errors.Count -ne 0){$errors|ForEach-Object{[Console]::Error.WriteLine($_.Message)};exit 1};exit 0";
            var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                @"WindowsPowerShell\v1.0\powershell.exe"), ImmutablePowerShell.Arguments(check))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using var child = Process.Start(start) ?? throw new IOException("The Windows PowerShell parser did not start.");
            var output = child.StandardOutput.ReadToEndAsync();
            var error = child.StandardError.ReadToEndAsync();
            if (!child.WaitForExit(15000)) { child.Kill(); throw new TimeoutException("The PowerShell parser did not finish."); }
            if (child.ExitCode != 0) throw new InvalidOperationException("Completion command parse failed: " + error.GetAwaiter().GetResult());
            output.GetAwaiter().GetResult();
        }
        finally { File.Delete(file); }
    }
}
