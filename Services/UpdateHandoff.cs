#if NET48 || WINDOWS
using System;
using System.Globalization;
using System.IO;
using System.Security;

namespace KillerScan.Services
{
    /// <summary>A copy of the new exe that was started for an update.</summary>
    internal interface IUpdateChild : IDisposable
    {
        bool HasExited { get; }
        int ExitCode { get; }
        /// <summary>Stops it and waits until it is gone.</summary>
        void Kill();
    }

    /// <summary>Starts processes and keeps time. Tests stand in for it.</summary>
    internal interface IUpdateLauncher
    {
        /// <summary>With <paramref name="asDesktopUser"/>, never as administrator, even when this process is one.</summary>
        IUpdateChild Start(string exe, string arguments, bool asDesktopUser);
        TimeSpan Now { get; }
        void Sleep(TimeSpan time);
    }

    /// <summary>The new version's copy ended early or never got ready. Its exit code is an installer exit code, or null when it hung.</summary>
    internal sealed class UpdateCopyException : Exception
    {
        internal UpdateCopyException(int? exitCode) : base(exitCode is int code
            ? "The new version stopped with exit code " + code.ToString(CultureInfo.InvariantCulture) + "."
            : "The new version didn't start within a minute.") => ExitCode = exitCode;

        internal int? ExitCode { get; }
    }

    /// <summary>
    /// The app's side of an update: a checked copy of the new exe is running beside the installed one, and has said it is
    /// ready to take over. The app stays open until then, so a new version that can't run costs nothing.
    /// </summary>
    internal sealed class UpdateHandoff
    {
        private static readonly TimeSpan ReadyTime = TimeSpan.FromMinutes(1), Poll = TimeSpan.FromMilliseconds(250);
        /// <summary>Closing takes a moment, so the copy stops counting as waiting a little before it gives up.</summary>
        private static readonly TimeSpan Margin = TimeSpan.FromSeconds(10);

        private readonly string _installed, _id;
        private readonly IUpdateChild _child;
        private readonly IUpdateLauncher _launcher;
        private readonly TimeSpan _ready;
        /// <summary>False for an all-users update, where the files belong to an administrator's copy this app can't stop.</summary>
        private readonly bool _owned;

        private UpdateHandoff(string installed, string id, IUpdateChild child, IUpdateLauncher launcher, bool owned)
        {
            _installed = installed; _id = id; _child = child; _launcher = launcher; _owned = owned; _ready = launcher.Now;
        }

        private static string Folder(string installed) => Path.GetDirectoryName(installed)!;

        /// <summary>Starts the checked copy beside <paramref name="installed"/> and returns once it is ready to take over.
        /// Anything else throws, with the copy stopped and its files gone.</summary>
        internal static UpdateHandoff Start(string installed, string id, UpdateKind kind, int app, long start, string version, string sha256, IUpdateLauncher launcher)
        {
            string folder = Folder(installed);
            IUpdateChild? child = null;
            FileStream? held = null;
            try
            {
                // Held until the copy is ready, so what was checked is what Windows and .NET load.
                held = new FileStream(UpdateFiles.Exe(folder, id), FileMode.Open, FileAccess.Read, FileShare.Read);
                if (!FinishUpdate.Hash(held).Equals(sha256, StringComparison.OrdinalIgnoreCase)) throw new SecurityException("The new version changed after it was checked.");
                child = launcher.Start(UpdateFiles.Exe(folder, id), string.Join(" ", FinishUpdate.Argument, kind.ToString().ToLowerInvariant(),
                    app.ToString(CultureInfo.InvariantCulture), start.ToString(CultureInfo.InvariantCulture), version, sha256, id), asDesktopUser: false);
                var limit = launcher.Now + ReadyTime;
                while (true)
                {
                    if (child.HasExited) throw new UpdateCopyException(child.ExitCode);
                    if (UpdateStatus.Read(UpdateFiles.Status(folder, id)).Ready) return new UpdateHandoff(installed, id, child, launcher, owned: true);
                    if (launcher.Now >= limit) throw new UpdateCopyException(null);
                    launcher.Sleep(Poll);
                }
            }
            catch
            {
                if (child != null) Stop(child);
                held?.Dispose();
                RemoveFiles(installed, id, launcher);
                throw;
            }
            finally { held?.Dispose(); }
        }

        /// <summary>For an all-users update: starts the normal copy that opens the app again once the administrator's copy is done.</summary>
        internal static UpdateHandoff StartReopener(string installed, string id, IUpdateLauncher launcher)
        {
            var child = launcher.Start(UpdateFiles.Exe(Folder(installed), id), FinishUpdate.ReopenArgument + " " + id, asDesktopUser: true);
            // It only ends early when it can't run or refuses, and it does both at once.
            for (var limit = launcher.Now + TimeSpan.FromSeconds(1); launcher.Now < limit;)
            {
                launcher.Sleep(Poll);
                if (!child.HasExited) continue;
                int code = child.ExitCode;
                child.Dispose();
                throw new UpdateCopyException(code);
            }
            return new UpdateHandoff(installed, id, child, launcher, owned: false);
        }

        /// <summary>Whether closing the app now still leads to the update.</summary>
        internal bool StillWaiting => !_child.HasExited && _launcher.Now - _ready < FinishUpdate.CloseTime - Margin;

        /// <summary>Calls the update off. An all-users one can't be stopped from here, and gives up by itself while the app stays open.</summary>
        internal void Cancel()
        {
            if (!_owned) return;
            Stop(_child);
            RemoveFiles(_installed, _id, _launcher);
        }

        /// <summary>Waits until the copy ends and gives its last word, or null when it died without one. This only returns
        /// while the app is open, so there is normally just one thing to hear: that the copy gave up waiting.</summary>
        internal string? WaitForEnd()
        {
            while (!_child.HasExited) _launcher.Sleep(Poll);
            string? end = UpdateStatus.Read(UpdateFiles.Status(Folder(_installed), _id)).End;
            if (_owned && end is null or UpdateStatus.LeftOpen) RemoveFiles(_installed, _id, _launcher);
            return end;
        }

        private static void Stop(IUpdateChild child)
        {
            try { if (!child.HasExited) child.Kill(); }
            catch (Exception) { /* It ended by itself in between, or its files stay for a later cleanup. */ }
        }

        private static void RemoveFiles(string installed, string id, IUpdateLauncher launcher)
        {
            string folder = Folder(installed);
            foreach (string path in new[] { installed + ".new-" + id, UpdateFiles.Exe(folder, id), UpdateFiles.Status(folder, id) })
                UpdateFiles.Delete(path, launcher.Sleep);
        }
    }
}
#endif
