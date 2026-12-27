using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

/// <summary>
/// A registry key of the test's own that stands in for the user's settings while the app runs in this process. It goes when
/// the test ends. A test that hangs until its limit takes it along as the process exits, and what a killed one leaves behind
/// goes at the start of the next.
/// </summary>
internal sealed class TestSettingsKey : IDisposable
{
    [DllImport("advapi32.dll")] private static extern int RegOverridePredefKey(IntPtr key, IntPtr replacement);
    private static readonly IntPtr CurrentUser = new(unchecked((int)0x80000001));
    private readonly RegistryKey _key;
    private int _gone;

    /// <summary>The key's name under HKEY_CURRENT_USER\Software.</summary>
    internal string Name { get; }

    /// <param name="kind">"RealApp" or "HistoryTests", the start of the name after "KillerScan-".</param>
    internal TestSettingsKey(string kind)
    {
        RemoveAbandoned();
        Name = "KillerScan-" + kind + "-" + Process.GetCurrentProcess().Id + "-" + Guid.NewGuid().ToString("N");
        _key = Registry.CurrentUser.CreateSubKey("Software\\" + Name);
        AppDomain.CurrentDomain.ProcessExit += Exit;
    }

    /// <summary>From here on this process reads and writes the key where it asks for the user's settings.</summary>
    internal void TakeOver()
    {
        if (RegOverridePredefKey(CurrentUser, _key.Handle.DangerousGetHandle()) != 0) throw new InvalidOperationException("Could not isolate the app's settings.");
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _gone, 1) != 0) return;
        AppDomain.CurrentDomain.ProcessExit -= Exit;
        RegOverridePredefKey(CurrentUser, IntPtr.Zero);
        _key.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree("Software\\" + Name, false);
    }

    private void Exit(object? sender, EventArgs e) => Dispose();

    // Only a name with a process number, which no key of the app's has, and only when that process is gone.
    private static void RemoveAbandoned()
    {
        using var software = Registry.CurrentUser.OpenSubKey("Software", true)!;
        foreach (string name in software.GetSubKeyNames())
        {
            string[] parts = name.Split('-');
            if (parts.Length == 4 && parts[0] == "KillerScan" && parts[1] is "RealApp" or "HistoryTests" && int.TryParse(parts[2], out int process)
                && Guid.TryParseExact(parts[3], "N", out _) && !Runs(process)) software.DeleteSubKeyTree(name, false);
        }
    }

    private static bool Runs(int id)
    {
        try { using var process = Process.GetProcessById(id); return !process.HasExited; }
        catch (ArgumentException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return true; }
    }
}
