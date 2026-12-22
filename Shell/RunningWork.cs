using System.ComponentModel;
using System.Windows;
using KillerScan.Controls;

namespace KillerScan.Shell
{
    /// <summary>
    /// What stops when KillerScan ends: a scan, a Keep Alive watch, or something in the terminal. Whatever ends the
    /// program asks here first. Closing the window and the tray's Exit come through OnClosing, and Update through
    /// AboutController.AllowsShutdown. This only asks. It never stops the work itself, because an update can still be
    /// turned down after a Yes, and then everything has to be running as before.
    /// </summary>
    public partial class MainWindow
    {
        private ConfirmDialog? _exitQuestion;
        private bool _closeAsking, _closeApproved;

        /// <summary>The running things, each as the line the question shows for it.</summary>
        private List<string> RunningWork()
        {
            var running = new List<string>();
            if (_scanWorkspace?.IsScanning == true) running.Add(Loc("Str_Running_Scan"));
            if (_watchWorkspace?.IsWatching == true) running.Add(Loc("Str_Running_Watch"));
            // A shell waiting at its prompt has nothing to lose, so it doesn't count, as for Ping, SSH and the speed test.
            if (_terminalControl?.HasRunningCommand == true) running.Add(Loc("Str_Running_Terminal"));
            return running;
        }

        /// <summary>True when nothing is running or the user agrees to stop it. While the question is already open, brings
        /// it forward and returns false, so there is never a second one.</summary>
        internal bool AllowsShutdown(bool forUpdate)
        {
            if (_exitQuestion != null) { _exitQuestion.Activate(); return false; }
            // The user said Yes and the window is fading out. Asking now would hold that close, and lose the answer.
            if (_closeApproved && _closeFaded) return false;
            var running = RunningWork();
            if (running.Count == 0) { _agreedToStop = running; return true; }
            // An update can finish downloading while the window is in the tray, and a dialog needs its owner on screen.
            if (!IsVisible || WindowState == WindowState.Minimized) _tray?.ShowWindow();
            var dialog = _exitQuestion = new ConfirmDialog(
                Loc(forUpdate ? "Str_Running_UpdateHeading" : "Str_Running_ExitHeading"),
                Loc("Str_Running_Stops") + "\n- " + string.Join("\n- ", running),
                Loc(forUpdate ? "Str_About_UpdateNow" : "Str_Tray_Exit"),
                Loc("Str_Btn_Cancel")) { Owner = this };
            try { dialog.ShowDialog(); }
            finally { _exitQuestion = null; }
            if (dialog.Confirmed) _agreedToStop = running;
            return dialog.Confirmed;
        }

        // What was running when the user last said Yes, or when there was nothing to ask about.
        private List<string> _agreedToStop = new();

        /// <summary>Getting an update ready takes a few seconds after the user agreed to it. Asks again only if something
        /// else is running by then.</summary>
        internal bool StillAllowsUpdate() => RunningWork().TrueForAll(_agreedToStop.Contains) || AllowsShutdown(forUpdate: true);

        /// <summary>The tray's Exit asks before it starts closing, so after a No the tray works as before.</summary>
#if NET48
        private bool TrayMayExit() => _sessionEnding || (_closeApproved = AllowsShutdown(forUpdate: false));

        // The tray also asks when Windows signs out or shuts down, and a No there refuses it. Watched from before the tray
        // attaches, so this runs first. Another program can still stop the sign-out, so it lasts only for that request.
        private bool _sessionEnding;
        private void WatchSessionEnd()
        {
            SessionEndingCancelEventHandler ending = (_, _) =>
            {
                _sessionEnding = true;
                Dispatcher.BeginInvoke(new Action(() => _sessionEnding = false));
            };
            Application.Current.SessionEnding += ending;
            Closed += (_, _) => { if (Application.Current is { } app) app.SessionEnding -= ending; };
        }
#else
        private bool TrayMayExit() => _closeApproved = AllowsShutdown(forUpdate: false);
#endif

        /// <summary>First in OnClosing: a close that arrives while the question is up waits for its answer.</summary>
        private bool QuestionHoldsClose(CancelEventArgs e)
        {
            if (AppIsEnding(e) || (!_closeAsking && _exitQuestion == null)) return false;
            e.Cancel = true;
            _exitQuestion?.Activate();
            return true;
        }

        /// <summary>In OnClosing once the window is really closing, before it fades. Cancels the close and asks after it, not
        /// inside it: Windows can sign out while the question is open, and WPF can't shut down from within a close.</summary>
        private bool AsksBeforeClosing(CancelEventArgs e)
        {
            if (_closeApproved || _closeFaded || AppIsEnding(e) || RunningWork().Count == 0) return false;
            e.Cancel = true;
            _closeAsking = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try { _closeApproved = AllowsShutdown(forUpdate: false); }
                finally { _closeAsking = false; }
                if (_closeApproved) Close();
            }));
            return true;
        }

        // Signing out, shutting down, and an update the user already agreed to. None of them can wait for an answer.
#if NET48
        // WPF ignores a cancel once this is set. It has no public name (Shell/CloseToTray.cs reads it the same way).
        private static readonly System.Reflection.PropertyInfo? AppShuttingDown = typeof(Application).GetProperty("IsShuttingDown",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        private static bool AppIsEnding(CancelEventArgs _) => AppShuttingDown?.GetValue(null) is true;
#else
        private static bool AppIsEnding(CancelEventArgs e) => e is Avalonia.Controls.WindowClosingEventArgs
            { CloseReason: Avalonia.Controls.WindowCloseReason.ApplicationShutdown or Avalonia.Controls.WindowCloseReason.OSShutdown };
#endif
    }
}
