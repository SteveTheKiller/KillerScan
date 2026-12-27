using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

/// <summary>The settings key a test makes is gone after it, however the test ended.</summary>
internal static class TestSettingsKeyTests
{
    internal const string Child = "--test-settings-key-child";

    internal static void Run()
    {
        string hung = Start("limit", kill: false), killed = Start("wait", kill: true);
        Require(!Exists(hung), "A test that runs into its limit leaves no settings key.");
        Require(Exists(killed), "A killed test can't remove its key itself.");
        string mine;
        using (var next = new TestSettingsKey("RealApp"))
        {
            mine = next.Name;
            Require(Exists(mine), "The next test has a key of its own.");
            Require(!Exists(killed), "The next test removes the key of the killed one.");
            using var other = new TestSettingsKey("HistoryTests");
            Require(Exists(mine), "A test leaves the key of one that still runs alone.");
        }
        Require(!Exists(mine), "A test that ends leaves no settings key.");
        Console.WriteLine("PASS: tests leave no settings key behind.");
    }

    /// <summary>The other side: takes the settings over on a thread that never comes back, then ends at a limit or waits to be killed.</summary>
    internal static int RunChild(string how)
    {
        var ready = new ManualResetEventSlim();
        new Thread(() =>
        {
            var settings = new TestSettingsKey("RealApp");
            settings.TakeOver();
            using (var saved = Registry.CurrentUser.CreateSubKey(@"Software\KillerScan\Settings")) saved.SetValue("Theme", "Dark");
            Console.WriteLine(settings.Name);
            Console.Out.Flush();
            ready.Set();
            Thread.Sleep(Timeout.Infinite);
        }) { IsBackground = true }.Start();
        ready.Wait();
        if (how == "wait") Thread.Sleep(Timeout.Infinite);
        return 0;
    }

    private static string Start(string how, bool kill)
    {
        using var child = Process.Start(new ProcessStartInfo(typeof(TestSettingsKeyTests).Assembly.Location, Child + " " + how)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        var line = Task.Run(() => child.StandardOutput.ReadLine());
        Require(line.Wait(20000) && line.Result != null, "The other test starts.");
        if (kill) child.Kill();
        Require(child.WaitForExit(20000), "The other test ends.");
        return line.Result!;
    }

    private static bool Exists(string name)
    {
        using var software = Registry.CurrentUser.OpenSubKey("Software")!;
        return software.GetSubKeyNames().Contains(name);
    }

    private static void Require(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); }
}
