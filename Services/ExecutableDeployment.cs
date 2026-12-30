using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace KillerScan.Services
{
    internal static class ExecutableDeployment
    {
        internal sealed class FileOperations
        {
            internal Action<Stream, Stream> Copy = (input, output) => input.CopyTo(output);
            internal Action<string, string, string?> Replace = File.Replace;
            internal Action<string, string> Move = File.Move;
            internal Action<string> Delete = File.Delete;
        }

        internal static void Install(string source, string destination)
            => Install(source, destination, new FileOperations());

        internal static void Install(string source, string destination, FileOperations files)
            => Install(source, destination, files, verifyStaged: null);

        /// <summary>Copies <paramref name="source"/> to a staged file beside <paramref name="destination"/> and publishes it
        /// only when <paramref name="verifyStaged"/> returns. That check runs on the copy that will be published, in the
        /// destination's own folder, so a source swapped after an earlier check on its path can't be published in its place.</summary>
        internal static void Install(string source, string destination, FileOperations files, Action<string>? verifyStaged)
        {
            source = Path.GetFullPath(source);
            destination = Path.GetFullPath(destination);
            if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase)) return;
            using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
            Install(input, destination, files, verifyStaged);
        }

        /// <summary>Publishes the bytes of <paramref name="input"/>, a stream the caller holds open
        /// (for the silent install, <see cref="OpenRunningImage"/>), at <paramref name="destination"/>.
        /// The staged copy must hash to exactly what the stream held, or nothing is published.</summary>
        internal static void Install(Stream input, string destination, FileOperations files)
            => Install(input, destination, files, verifyStaged: null);

        /// <param name="verifyStaged">Runs on the staged copy's path after its hash matched, while
        /// that copy is still held against writers; it throws to stop the publication.</param>
        private static void Install(Stream input, string destination, FileOperations files, Action<string>? verifyStaged)
        {
            destination = Path.GetFullPath(destination);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            string staged = destination + "." + Guid.NewGuid().ToString("N") + ".new";
            bool retainStaged = false;
            try
            {
                input.Position = 0;
                {
                    byte[] expected;
                    using (var hash = SHA256.Create()) expected = hash.ComputeHash(input);
                    input.Position = 0;
                    using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        files.Copy(input, output);
                        output.Flush(true);
                    }
                    using (var copy = new FileStream(staged, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var hash = SHA256.Create())
                    {
                        byte[] actual = hash.ComputeHash(copy);
                        if (copy.Length != input.Length || !System.Linq.Enumerable.SequenceEqual(expected, actual))
                            throw new InvalidDataException("The staged executable does not match the complete source.");
                        verifyStaged?.Invoke(staged);
                    }
                }
                Publish(staged, destination, files, ref retainStaged);
            }
            finally
            {
                if (!retainStaged) TryDelete(staged, files);
            }
        }

        /// <summary>
        /// The elevated silent install's copy step (KSH-SEC-02). It copies the image this process
        /// actually mapped (<see cref="OpenRunningImage"/>), never whatever file now sits at the
        /// path it started from, and publishes the copy only when its bytes hash to the held image.
        /// With <paramref name="requireSignature"/> the copy must also carry a valid signature from
        /// the release publisher, so another signed program can never land under the app's
        /// registration. Pass false only for an unsigned development build.
        /// </summary>
        internal static void InstallRunningImage(string destination, bool requireSignature)
        {
            using var image = OpenRunningImage();
            // Started from the installed location: the held image is the destination, and the
            // handle that denies deletion would make the replace fail.
            string? existing = FinalNtPath(Path.GetFullPath(destination));
            if (existing != null && string.Equals(existing, FinalNtPath(image.SafeFileHandle), StringComparison.OrdinalIgnoreCase)) return;
            Install(image, destination, new FileOperations(), staged =>
            {
                if (!requireSignature) return;
                var signer = CodeSignature.GetSignerInfo(staged);
                if (!signer.valid || !CodeSignature.SamePublisher(signer.subject, ReleaseIdentity.PublisherCommonName))
                    throw new SecurityException("The installed copy is not signed by the publisher.");
            });
        }

        /// <summary>
        /// Opens the exe this process was started from, read-only, denying writers, renames and
        /// deletion while the stream is held. The file is found through the mapped image's own
        /// section (GetMappedFileName follows a rename), and after the open the held handle's final
        /// path must still be the mapped image's, so a file swapped in at the start path is never
        /// read in its place.
        /// </summary>
        internal static FileStream OpenRunningImage()
        {
            IntPtr module = GetModuleHandleW(IntPtr.Zero);
            if (module == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            string mapped = MappedName(module);
            // The handle is closed on every path except the one that hands it to the stream.
            SafeFileHandle? handle = CreateFileW(@"\\?\GLOBALROOT" + mapped, 0x80000000 /* GENERIC_READ */, 1 /* FILE_SHARE_READ */,
                IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
            try
            {
                if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                // Compare file identities, never path strings. The mapped name keeps the form the exe
                // was started through, 8.3 short names included (winget runs installers from a short
                // TEMP such as C:\Users\ADMINI~1\...), while a final path is always the long one.
                if (!SameFile(handle, @"\\?\GLOBALROOT" + MappedName(module)))
                    throw new SecurityException("The running image changed while it was being opened.");
                var stream = new FileStream(handle, FileAccess.Read);
                handle = null;
                return stream;
            }
            finally { handle?.Dispose(); }
        }

        private static string FinalNtPath(SafeFileHandle handle)
        {
            var final = new char[32768];
            uint length = GetFinalPathNameByHandleW(handle, final, (uint)final.Length, 2 /* VOLUME_NAME_NT */);
            if (length == 0 || length >= final.Length) throw new Win32Exception(Marshal.GetLastWin32Error());
            return new string(final, 0, (int)length);
        }

        /// <summary>The NT path of the file at <paramref name="path"/> after links are followed, or
        /// null when nothing is there. Opened for attributes only, so it never conflicts with a
        /// handle that denies writers or deletion.</summary>
        private static string? FinalNtPath(string path)
        {
            using var handle = CreateFileW(path, 0x80 /* FILE_READ_ATTRIBUTES */, 7 /* share read, write, delete */,
                IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
            return handle.IsInvalid ? null : FinalNtPath(handle);
        }

        /// <summary>True when <paramref name="path"/> names the file <paramref name="held"/> has open,
        /// matched by volume serial and file id, so short names, case and links never matter. The
        /// path is opened for attributes only, which never conflicts with the held handle.</summary>
        private static bool SameFile(SafeFileHandle held, string path)
        {
            using var other = CreateFileW(path, 0x80 /* FILE_READ_ATTRIBUTES */, 7 /* share read, write, delete */,
                IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
            if (other.IsInvalid) return false;
            byte[] a = FileId(held), b = FileId(other);
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static byte[] FileId(SafeFileHandle handle)
        {
            var info = new byte[24]; // FILE_ID_INFO: 8-byte volume serial number, then the 16-byte file id
            if (!GetFileInformationByHandleEx(handle, 18 /* FileIdInfo */, info, (uint)info.Length))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return info;
        }

        private static string MappedName(IntPtr module)
        {
            var name = new char[32768];
            uint length = K32GetMappedFileNameW(GetCurrentProcess(), module, name, (uint)name.Length);
            if (length == 0 || length >= name.Length) throw new Win32Exception(Marshal.GetLastWin32Error());
            return new string(name, 0, (int)length);
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetModuleHandleW(IntPtr moduleName);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint K32GetMappedFileNameW(IntPtr process, IntPtr address, [Out] char[] name, uint size);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security,
            uint disposition, uint flags, IntPtr template);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, [Out] char[] path, uint size, uint flags);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, [Out] byte[] info, uint size);

        /// <summary>
        /// Deletes the backups earlier publications left beside <paramref name="destination"/>. Replacing
        /// a running exe renames the mapped image to its backup, which cannot be deleted until that
        /// process exits, so it is cleared by the next publication or uninstall instead. Only regular
        /// files named exactly "&lt;destination&gt;.&lt;32 hex&gt;.bak" are touched, and one still in use, or one a failed
        /// publication kept for recovery (marked by a ".keep" file beside it), stays.
        /// </summary>
        internal static void RemoveRetiredBackups(string destination) => RemoveRetiredBackups(destination, new FileOperations());

        private static void RemoveRetiredBackups(string destination, FileOperations files)
        {
            string? directory = Path.GetDirectoryName(destination);
            if (directory == null || !Directory.Exists(directory)) return;
            string prefix = Path.GetFileName(destination) + ".";
            string[] candidates;
            try { candidates = Directory.GetFiles(directory, prefix + "*.bak"); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (string path in candidates)
            {
                string name = Path.GetFileName(path);
                if (name.Length != prefix.Length + 32 + 4
                    || !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || !Guid.TryParseExact(name.Substring(prefix.Length, 32), "N", out _))
                    continue;
                try
                {
                    if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) continue;
                    // A failed publication told the user to keep this backup for recovery.
                    if (File.Exists(path + KeepMarker)) continue;
                }
                catch { continue; }
                TryDelete(path, files);
            }
            RemovePublicationLeftovers(destination, files);
        }

        /// <summary>
        /// The self-update publication names its working files "&lt;exe&gt;.old-", ".new-" and ".restore-"
        /// plus 32 hex, and the trusted path stages ".update-&lt;32 hex&gt;.exe" with a report beside it.
        /// A cleanup that failed (the old image still mapped by another session) leaves them, and
        /// they would keep the folder at uninstall. They go once the installed exe is in place and
        /// they are over a day old, so a recovery copy from a failed update is never taken while
        /// it could still matter. The trusted staging (TrustedUpdate.Stage) runs this with the
        /// installed exe once its own copy is verified.
        /// </summary>
        internal static void RemovePublicationLeftovers(string installedExe) => RemovePublicationLeftovers(installedExe, new FileOperations());

        private static void RemovePublicationLeftovers(string destination, FileOperations files)
        {
            string? directory = Path.GetDirectoryName(destination);
            if (directory == null || !File.Exists(destination)) return;
            string exe = Path.GetFileName(destination);
            string[] all;
            try { all = Directory.GetFiles(directory); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (string path in all)
            {
                if (!IsPublicationLeftover(Path.GetFileName(path), exe)) continue;
                try
                {
                    if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) continue;
                    if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < TimeSpan.FromDays(1)) continue;
                    if (File.Exists(path + KeepMarker)) continue;
                }
                catch { continue; }
                TryDelete(path, files);
            }
        }

        private static bool IsPublicationLeftover(string name, string exe)
        {
            foreach (string marker in new[] { ".old-", ".new-", ".restore-", ".install-", ".previous-", ".failed-" })
                if (name.Length == exe.Length + marker.Length + 32 && name.StartsWith(exe + marker, StringComparison.OrdinalIgnoreCase)
                    && Guid.TryParseExact(name.Substring(exe.Length + marker.Length), "N", out _))
                    return true;
            // An update's staged exe with its report, or with the status and report of one that finishes itself (UpdateFiles).
            const int idEnd = 8 + 32; // ".update-" and the id
            return name.Length > idEnd && name.StartsWith(".update-", StringComparison.OrdinalIgnoreCase)
                && Guid.TryParseExact(name.Substring(8, 32), "N", out _)
                && name.Substring(idEnd).ToLowerInvariant() is ".exe" or ".exe.recovery.txt" or ".status" or ".txt";
        }

        private static bool IsRetiredBackup(string name, string exe)
        {
            string prefix = exe + ".";
            return name.Length == prefix.Length + 32 + 4 && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)
                && Guid.TryParseExact(name.Substring(prefix.Length, 32), "N", out _);
        }

        /// <summary>
        /// The update working files in an install folder, by name, for an uninstall to take along with
        /// the installed files. Age does not matter here: nothing is coming back to recover from them,
        /// and they would keep the folder. A recovery copy marked to keep stays, since a failed
        /// publication told the user it was there.
        /// </summary>
        internal static string[] UninstallLeftovers(string directory, string exe)
        {
            string[] all;
            try { all = Directory.GetFiles(directory); }
            catch (IOException) { return []; }
            catch (UnauthorizedAccessException) { return []; }
            var leftovers = new System.Collections.Generic.List<string>();
            foreach (string path in all)
            {
                string name = Path.GetFileName(path);
                if (!IsPublicationLeftover(name, exe) && !IsRetiredBackup(name, exe)) continue;
                try
                {
                    if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) continue;
                    if (File.Exists(path + KeepMarker)) continue;
                }
                catch { continue; }
                leftovers.Add(name);
            }
            return leftovers.ToArray();
        }

        private static void Publish(string staged, string destination, FileOperations files, ref bool retainStaged)
        {
            RemoveRetiredBackups(destination, files);
            string backup = destination + "." + Guid.NewGuid().ToString("N") + ".bak";
            try
            {
                if (File.Exists(destination))
                {
                    try
                    {
                        files.Replace(staged, destination, backup);
                        TryDelete(backup, files);
                        return;
                    }
                    catch (IOException) { retainStaged = File.Exists(backup) || !File.Exists(destination); }
                    catch (PlatformNotSupportedException) { }
                }
                if (File.Exists(destination))
                {
                    if (File.Exists(backup)) { retainStaged = true; throw new IOException("The replacement left both destination and backup files."); }
                    files.Move(destination, backup);
                    retainStaged = true;
                }
                files.Move(staged, destination);
                retainStaged = false;
                TryDelete(backup, files);
            }
            catch (Exception publicationError)
            {
                if (!File.Exists(destination))
                {
                    retainStaged = true;
                    string recovery = File.Exists(backup) ? backup : staged;
                    try
                    {
                        string restored = destination + "." + Guid.NewGuid().ToString("N") + ".restore";
                        File.Copy(recovery, restored);
                        files.Move(restored, destination);
                        if (recovery == staged) { retainStaged = false; return; }
                    }
                    catch (Exception recoveryError)
                    {
                        throw RecoveryError(staged, backup, new AggregateException(publicationError, recoveryError));
                    }
                }
                if (retainStaged) throw RecoveryError(staged, backup, publicationError);
                throw;
            }
        }

        private const string KeepMarker = ".keep";

        internal static void RemoveCompanionIfUnowned(string machineImage, string companion)
        {
            if (File.Exists(machineImage)) return;
            File.Delete(companion);
            if (File.Exists(companion)) throw new IOException("The companion helper remains after removal.");
        }

        /// <summary>Marks the backup as a recovery file before naming it, so a later publication leaves it alone.</summary>
        private static IOException RecoveryError(string staged, string backup, Exception error)
        {
            if (File.Exists(backup)) { try { File.WriteAllText(backup + KeepMarker, string.Empty); } catch { } }
            return new IOException("The executable could not be published. Recovery files were kept. Staged: " + staged + ". Backup: " + backup, error);
        }

        private static void TryDelete(string path, FileOperations files)
        {
            try { files.Delete(path); } catch { }
        }
    }
}
