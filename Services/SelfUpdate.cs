#if NET48 || WINDOWS
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;

namespace KillerScan.Services
{
    /// <summary>The running app's side of an update that finishes itself (<see cref="FinishUpdate"/>), for an app that set
    /// FinishesItself in its ChooseUpdateTarget.</summary>
    internal static class SelfUpdate
    {
        /// <summary>The update that waits for this app to close, or null.</summary>
        internal static UpdateHandoff? Pending { get; private set; }

        /// <summary>Whether another window or an install updated the app since this window opened, so this one still runs from the old
        /// exe that was moved aside. It can't update anything then, and ending it and opening the app again gives the new version.</summary>
        internal static bool IsReplaced()
        {
            // Asked of Windows, because the path this process remembers for its own exe is still the one it was started from.
            var (id, start) = UpdateProcess.Current();
            using var self = UpdateProcess.Find(id, start);
            try { return self != null && UpdateFiles.IsMovedAside(self.Path); }
            catch (Win32Exception) { return false; }   // The drive it was started from is gone.
        }

        /// <summary>Puts a checked copy of the download beside <paramref name="installed"/>, starts it, and returns once it
        /// is ready to take over. Anything else throws, and the app stays open.</summary>
        internal static void Start(string download, string? version, string installed, UpdateKind kind, UpdateService.Platform platform)
        {
            Pending = null;
            // Before anyone is asked for permission. The new version's copy refuses this too.
            if (IsReplaced()) throw new InvalidOperationException("The app was updated while this window was open.");
            var launcher = new UpdateLauncher();
            if (kind == UpdateKind.Machine)
            {
                Pending = StartMachine(installed, launcher, platform.IsElevated(), copy => TrustedUpdate.Start(download, version, platform, copy));
                return;
            }

            string id = Guid.NewGuid().ToString("N"), requested = ReleaseIdentity.NormalizeVersion(version), hash = UpdateImagePublication.VerifiedHash(download);
            using (new FileStream(download, FileMode.Open, FileAccess.Read, FileShare.Read))
                TrustedUpdate.Stage(download, UpdateFiles.Exe(Path.GetDirectoryName(installed)!, id), hash,
                    image => ReleaseIdentity.Verify(image, requested, requireInstalledSignature: false));
            var (app, start) = UpdateProcess.Current();
            Pending = UpdateHandoff.Start(installed, id, kind, app, start, requested, hash, launcher);
            UpdateService.DiscardDownload(download);
        }

        /// <summary>An all-users update: <paramref name="startCopy"/> gets the update's id and returns once the administrator's copy
        /// is ready. That one goes away by itself if the app stays open.</summary>
        internal static UpdateHandoff StartMachine(string installed, IUpdateLauncher launcher, bool elevated, Action<string> startCopy)
        {
            string id = Guid.NewGuid().ToString("N");
            var stop = UpdateStop.Create(id);
            bool ready = false;
            try
            {
                startCopy(id);
                ready = true;
                return UpdateHandoff.StartReopener(installed, id, launcher, stop);
            }
            catch (Exception) when (ready && elevated)
            {
                // Windows won't start anything at normal rights from here. The update still goes ahead, and the app stays closed.
                return UpdateHandoff.WithoutReopener(installed, id, launcher, stop);
            }
            catch
            {
                // The app is about to say the update failed, so it must not happen anyway once the app closes.
                stop?.Set();
                stop?.Dispose();
                throw;
            }
        }

        /// <summary>What the last update has to tell, for an app that was opened with <see cref="FinishUpdate.FailedArgument"/>.
        /// Null for any other start, and when there is nothing in <paramref name="folder"/>, the app's own, to tell about.</summary>
        internal static UpdateOutcome? Outcome(string[] args, string folder)
        {
            if (args.Length != 2 || args[0] != FinishUpdate.FailedArgument || !UpdateFiles.IsId(args[1])) return null;
            string status = UpdateFiles.Status(folder, args[1]), report = UpdateFiles.Report(folder, args[1]);
            if (!File.Exists(status)) return null;
            var state = UpdateStatus.Read(status);
            bool updated = state.End == UpdateStatus.Done;
            if (updated ? !state.HasReport : state.End is not (null or UpdateStatus.Kept)) return null;
            string? version = null;
            try { version = ReleaseIdentity.ReadIdentity(UpdateFiles.Exe(folder, args[1])).Version!.ToString(3); }
            catch (Exception) { /* It is gone or damaged, which may be why the update failed. */ }
            return new UpdateOutcome(updated, version, File.Exists(report) ? report : null);
        }

        /// <summary>Deletes what finished updates left beside this exe, in the background. Call it once the outcome was read.
        /// In Program Files Windows does it at the next restart.</summary>
        internal static void CleanUp()
        {
            var computer = new UpdateComputer();
            string folder = Path.GetDirectoryName(computer.RunningExe)!;
            if (FinishUpdate.Same(folder, computer.MachineFolder)) return;
            Task.Run(() =>
            {
                try { UpdateFiles.RemoveFinished(folder, computer.Sleep); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* The next start tries again. */ }
            });
        }
    }

    /// <summary>What a finished update has to tell: whether the new version is in place, which version that was, and the report beside the app.</summary>
    internal sealed class UpdateOutcome(bool updated, string? version, string? report)
    {
        internal bool Updated { get; } = updated;
        /// <summary>The new version, or null when its file is gone.</summary>
        internal string? Version { get; } = version;
        internal string? Report { get; } = report;
    }
}
#endif
