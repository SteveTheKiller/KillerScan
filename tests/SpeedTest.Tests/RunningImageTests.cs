using System;
using System.IO;
using System.Reflection;
using System.Security;
using System.Security.Cryptography;
using KillerScan.Services;

/// <summary>The elevated silent install copies the image this process actually mapped, not the file
/// now at its start path, and with a signature required it refuses an unsigned image.</summary>
internal static class RunningImageTests
{
    internal static void Run()
    {
        string folder = Path.Combine(Path.GetTempPath(), "KillerScan-running-image-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string destination = Path.Combine(folder, "KillerScan.exe");
            try
            {
                ExecutableDeployment.InstallRunningImage(destination, requireSignature: true);
                throw new InvalidOperationException("An unsigned running image was installed with a signature required.");
            }
            catch (SecurityException) { }
            catch (InvalidDataException) { }
            if (File.Exists(destination)) throw new InvalidOperationException("A refused install left a file behind.");

            ExecutableDeployment.InstallRunningImage(destination, requireSignature: false);
            string self = System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName;
            if (Hash(destination) != Hash(self)) throw new InvalidOperationException("The installed copy is not the running image.");
            Console.WriteLine("PASS: the silent install copies the mapped running image and refuses it unsigned.");
        }
        finally { try { Directory.Delete(folder, true); } catch { } }
    }

    private static string Hash(string path)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream));
    }
}
