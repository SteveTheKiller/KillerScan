#if NET48 || WINDOWS
using System;
using System.IO;

namespace KillerScan.Services
{
    /// <summary>APP-OWNED: what KillerScan's own uninstall removes, the single file its portable installer put there.</summary>
    internal static partial class InstallationFiles
    {
        internal static void Remove(string directory)
        {
            directory = Path.GetFullPath(directory);
            if (Path.GetDirectoryName(directory) == null)
                throw new UnauthorizedAccessException("Cleanup cannot remove a volume root.");
            using (PinDirectory(directory))
            {
                string image = Path.Combine(directory, "KillerScan.exe");
                if (File.Exists(image))
                {
                    if ((File.GetAttributes(image) & FileAttributes.ReparsePoint) != 0)
                        throw new UnauthorizedAccessException("Cleanup cannot remove a linked installation image: " + image);
                    File.Delete(image);
                }
            }
            RemoveEmpty(directory);
        }

        internal static void RemoveEmpty(string directory)
        {
            string full = Path.GetFullPath(directory);
            var parent = Path.GetDirectoryName(full);
            if (parent == null) throw new UnauthorizedAccessException("Cleanup cannot remove a volume root.");
            using (PinDirectory(parent))
            {
                if (!Directory.Exists(full)) return;
                if ((File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException("Cleanup cannot traverse a linked directory: " + full);
                if (Directory.GetFileSystemEntries(full).Length != 0)
                {
                    Console.Error.WriteLine("Unrelated contents were preserved in: " + full);
                    return;
                }
                // Nonrecursive deletion never removes a late arrival or a link's target.
                Directory.Delete(full, recursive: false);
            }
        }

        /// <summary>For a folder left after a removal that already succeeded: one that can't go, such as a folder
        /// something still uses, stays without turning that into a failure.</summary>
        internal static void TryRemoveEmpty(string directory)
        {
            try { RemoveEmpty(directory); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            { Console.Error.WriteLine("An empty folder could not be removed: " + directory + ". " + error.Message); }
        }

        internal static void RemoveShortcut(string path)
        {
            string full = Path.GetFullPath(path);
            if (!string.Equals(Path.GetFileName(full), "KillerScan.lnk", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Cleanup only owns the KillerScan shortcut.", nameof(path));
            using (PinDirectory(Path.GetDirectoryName(full)!)) File.Delete(full);
        }
    }
}
#endif
