using System;
using System.IO;

namespace KillerScan.Services
{
    internal static class RemovalTransaction
    {
        /// <summary>The registry and shortcut boundary participates before owned bytes are discarded.</summary>
        /// <param name="aside">Set when the image is the exe running this. It can't be deleted yet, so it is moved
        /// here, outside the installation, and stays for the caller.</param>
        /// <param name="stillOpen">Asked once the image has moved and nothing new can start from it: whether another
        /// copy is open. Then everything goes back.</param>
        internal static void Run(string directory, Action removeRegistration, Action restoreRegistration, Action? notifyEnvironment = null, string? aside = null,
            Func<bool>? stillOpen = null)
        {
            using (InstallationFiles.PinDirectory(directory))
            {
                string image = Path.Combine(directory, AppInfo.ExeName);
                string retired = aside ?? image + ".uninstall-" + Guid.NewGuid().ToString("N");
                Action<string, string> move = aside == null ? File.Move : RunningImage.Move;
                bool moved = false, metadataStarted = false;
                try
                {
                    if (File.Exists(image))
                    {
                        if ((File.GetAttributes(image) & FileAttributes.ReparsePoint) != 0)
                            throw new UnauthorizedAccessException("Uninstall cannot remove a linked image: " + image);
                        // A cleanup tool may have removed the Temp folder it goes to.
                        if (aside != null) Directory.CreateDirectory(Path.GetDirectoryName(aside)!);
                        move(image, retired);
                        moved = true;
                        if (stillOpen?.Invoke() == true)
                            throw new System.ComponentModel.Win32Exception(KillerFamily.Deployment.InstallerExitCodes.Busy);
                    }
                    metadataStarted = true;
                    removeRegistration();
                    // A mapped image can be renamed but not deleted. Access denied on the renamed copy
                    // means a copy is still running, most likely in another user's session that could
                    // not be inspected, so it is reported as busy (retry later, 1618), not as denied.
                    if (moved && aside == null)
                        try { File.Delete(retired); }
                        catch (UnauthorizedAccessException) { throw new IOException("KillerTools is still running in another session.", unchecked((int)0x80070020)); }
                    if (File.Exists(image) || (aside == null && File.Exists(retired)))
                        throw new IOException("Owned installation files remain. Removal was not completed.");
                    // Backups and update working files are ours too, whatever their age: nothing will
                    // recover from them once the app is gone. A missed one only keeps the folder; it
                    // never fails a removal that already succeeded. Copies marked to keep stay.
                    foreach (string leftover in ExecutableDeployment.UninstallLeftovers(directory, AppInfo.ExeName))
                        try { File.Delete(Path.Combine(directory, leftover)); }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                }
                catch (Exception failure)
                {
                    Exception? recovery = null;
                    try
                    {
                        if (moved && File.Exists(retired))
                        {
                            if (File.Exists(image)) throw new IOException("A replacement image occupies the installation path.");
                            move(retired, image);
                        }
                    }
                    catch (Exception error) { recovery = error; }
                    try { if (metadataStarted) restoreRegistration(); }
                    catch (Exception error) { recovery = recovery == null ? error : new AggregateException(recovery, error); }
                    if (metadataStarted) Notify(notifyEnvironment);
                    if (recovery != null)
                        throw new IOException("Uninstall failed and recovery is incomplete. Retain: " + image + " and " + retired,
                            new AggregateException(failure, recovery));
                    throw;
                }
            }
            Notify(notifyEnvironment);
        }

        private static void Notify(Action? notifyEnvironment)
        {
            try { notifyEnvironment?.Invoke(); }
            catch (Exception error) { Console.Error.WriteLine("Environment notification failed: " + error.Message); }
        }
    }
}
