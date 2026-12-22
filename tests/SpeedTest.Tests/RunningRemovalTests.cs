using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using KillerScan.Services;

/// <summary>An uninstall run by the installed exe itself. The running program here is a harmless copy of ping named
/// KillerScan.exe, in a temporary folder. Nothing touches a real installation.</summary>
internal static class RunningRemovalTests
{
    internal static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "KillerScan-running-removal-" + Guid.NewGuid().ToString("N"));
        string install = Path.Combine(root, "KillerScan"), image = Path.Combine(install, "KillerScan.exe");
        string aside = Path.Combine(root, "aside.exe");
        Directory.CreateDirectory(install);
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), image);
        long size = new FileInfo(image).Length;
        using var running = Start(image);
        using var second = Start(image);
        try
        {
            CountsOnlyOtherCopies(image, running, second);
            Console.WriteLine("PASS an uninstall doesn't count itself or the process waiting for it as an open copy, and counts any other.");
            MovesARunningImage(install, image, aside, size);
            Console.WriteLine("PASS a running exe is moved out of its folder, comes back when removal fails, and leaves an empty folder that can go.");
            ClearsOnlyItsOwnLeftovers(root);
            Console.WriteLine("PASS a moved exe is cleared later by its exact name.");
        }
        finally
        {
            Stop(running);
            Stop(second);
            Directory.Delete(root, recursive: true);
        }
    }

    private static void CountsOnlyOtherCopies(string image, Process first, Process second)
    {
        long started = second.StartTime.ToUniversalTime().Ticks;
        Require(UninstallCompletion.RunningCopies(image) == 2, "Both open copies count.");
        Require(UninstallCompletion.RunningCopies(image, first.Id) == 1, "The uninstall itself doesn't count.");
        Require(UninstallCompletion.RunningCopies(image, first.Id, new WaitingProcess(second.Id, started)) == 0, "Neither does the process waiting for it.");
        Require(UninstallCompletion.RunningCopies(image, first.Id, new WaitingProcess(second.Id, started - 1)) == 1, "A process with another start time is an open copy.");
        Require(UninstallCompletion.RunningCopies(image, 0, new WaitingProcess(second.Id, started)) == 1, "A third copy still counts.");
        Require(UninstallCompletion.RunningCopies(image + ".other") == 0, "Another image doesn't count.");
    }

    private static void MovesARunningImage(string install, string image, string aside, long size)
    {
        bool registered = true, denied = false;
        try
        {
            RemovalTransaction.Run(install, () => { registered = false; throw new UnauthorizedAccessException("Registry fixture denied."); },
                () => registered = true, aside: aside);
        }
        catch (UnauthorizedAccessException) { denied = true; }
        Require(denied && registered && File.Exists(image) && new FileInfo(image).Length == size && !File.Exists(aside),
            "A removal that fails puts the running exe and its registration back.");

        RemovalTransaction.Run(install, () => registered = false, () => registered = true, aside: aside);
        Require(!registered && !File.Exists(image), "The running exe and its registration are gone from the installation.");
        Require(File.Exists(aside), "The running exe waits outside the installation folder.");
        InstallationFiles.RemoveEmpty(install);
        Require(!Directory.Exists(install), "The empty installation folder goes while the exe still runs.");
    }

    private static void ClearsOnlyItsOwnLeftovers(string folder)
    {
        string id = Guid.NewGuid().ToString("N");
        string user = Path.Combine(folder, "KillerScan-uninstalled-" + id + ".exe"), machine = Path.Combine(folder, ".KillerScan-uninstall-" + id + ".exe");
        string other = Path.Combine(folder, "KillerScan-uninstalled-notes.exe");
        foreach (string file in new[] { user, machine, other }) File.WriteAllText(file, "exe");
        RunningImage.RemoveMoved(folder, machine: false);
        Require(!File.Exists(user) && File.Exists(machine) && File.Exists(other), "A just-me install clears the exes earlier uninstalls left, and only those.");
        RunningImage.RemoveMoved(folder, machine: true);
        Require(!File.Exists(machine) && File.Exists(other), "An all-users install does the same.");
        RunningImage.RemoveMoved(Path.Combine(folder, "missing"), machine: true);
    }

    private static Process Start(string image) =>
        Process.Start(new ProcessStartInfo(image, "-n 120 127.0.0.1")
        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory })!;

    private static void Stop(Process process)
    {
        if (!process.HasExited) process.Kill();
        process.WaitForExit(10000);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
