#if NET48 || WINDOWS
using System;
using System.Globalization;
using System.IO;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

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
    /// How the app calls an all-users update off. The copy that waits belongs to an administrator, so the app can't stop it, and
    /// sets this event instead. Set means "don't install". It says nothing else, and an update never depends on it: where it can't
    /// be made or opened there is none, and the copy waits for the app to close as it would without it.
    /// </summary>
    internal static class UpdateStop
    {
        /// <summary>Made before the administrator's copy starts. Only the app's own user can set it. An administrator's copy, which
        /// may run as another account, can only wait for it.</summary>
        internal static EventWaitHandle? Create(string id)
        {
            try
            {
                var security = new EventWaitHandleSecurity();
                security.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User!, EventWaitHandleRights.FullControl, AccessControlType.Allow));
                foreach (var type in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
                    security.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(type, null), EventWaitHandleRights.Synchronize, AccessControlType.Allow));
                security.SetAccessRuleProtection(true, false);
#if NET8_0_OR_GREATER
                var stop = EventWaitHandleAcl.Create(false, EventResetMode.ManualReset, UpdateFiles.StopEvent(id), out bool made, security);
#else
                var stop = new EventWaitHandle(false, EventResetMode.ManualReset, UpdateFiles.StopEvent(id), out bool made, security);
#endif
                if (made) return stop;
                stop.Dispose();
            }
            catch (Exception) { /* No event, so No can't reach the copy. It still gives up by itself while the app stays open. */ }
            return null;
        }

        /// <summary>The app's event, with the right to wait for it and no other, or null.</summary>
        internal static WaitHandle? Open(string id)
        {
            try
            {
#if NET8_0_OR_GREATER
                return EventWaitHandleAcl.OpenExisting(UpdateFiles.StopEvent(id), EventWaitHandleRights.Synchronize);
#else
                return EventWaitHandle.OpenExisting(UpdateFiles.StopEvent(id), EventWaitHandleRights.Synchronize);
#endif
            }
            catch (Exception) { return null; }
        }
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
        /// <summary>Calls an all-users update off, or null when there is none.</summary>
        private readonly EventWaitHandle? _stop;
        private volatile bool _calledOff;

        private UpdateHandoff(string installed, string id, IUpdateChild child, IUpdateLauncher launcher, bool owned, EventWaitHandle? stop = null)
        {
            _installed = installed; _id = id; _child = child; _launcher = launcher; _owned = owned; _stop = stop; _ready = launcher.Now;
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

        /// <summary>For an all-users update: starts the normal copy that opens the app again once the administrator's copy is done.
        /// <paramref name="stop"/> is what <see cref="Cancel"/> sets.</summary>
        internal static UpdateHandoff StartReopener(string installed, string id, IUpdateLauncher launcher, EventWaitHandle? stop = null)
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
            return new UpdateHandoff(installed, id, child, launcher, owned: false, stop);
        }

        /// <summary>For an all-users update that nothing will open the app after: only the administrator's copy is there to watch.</summary>
        internal static UpdateHandoff WithoutReopener(string installed, string id, IUpdateLauncher launcher, EventWaitHandle? stop)
            => new(installed, id, new WaitingCopy(UpdateFiles.Status(Folder(installed), id)), launcher, owned: false, stop);

        /// <summary>The administrator's copy, seen through its status file, which it keeps open until it ends.</summary>
        private sealed class WaitingCopy(string status) : IUpdateChild
        {
            public bool HasExited => !UpdateStatus.Read(status).Working;
            public int ExitCode => throw new NotSupportedException();
            public void Kill() => throw new NotSupportedException();
            public void Dispose() { }
        }

        /// <summary>Whether closing the app now still leads to the update.</summary>
        internal bool StillWaiting => !_calledOff && !_child.HasExited && _launcher.Now - _ready < FinishUpdate.CloseTime - Margin;

        /// <summary>Calls the update off. An all-users one is only told so, and its copies end and clean up by themselves. Without
        /// an event to tell it with, it gives up by itself while the app stays open.</summary>
        internal void Cancel()
        {
            if (!_owned)
            {
                if (_stop != null) _calledOff = _stop.Set();
                return;
            }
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
