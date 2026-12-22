#if NET48 || WINDOWS
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using KillerScan.Controls;
using KillerScan.Services;

namespace KillerScan.Features.About
{
    /// <summary>The app's first moments after an update that finished itself (<see cref="FinishUpdate"/>): it tells what
    /// went wrong, if anything did, and clears away what the update left.</summary>
    internal static class UpdateResult
    {
        /// <summary>Reads what the last update has to tell and starts the cleanup. Call it once at startup, in the running
        /// app only, and pass the answer to <see cref="Tell"/> once the main window shows.</summary>
        internal static UpdateOutcome? Take(string[] args)
        {
            UpdateOutcome? outcome = null;
            try { outcome = SelfUpdate.Outcome(args, Path.GetDirectoryName(UpdateComputer.OwnPath())!); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* Nothing to tell beats not starting. */ }
            SelfUpdate.CleanUp();
            return outcome;
        }

        internal static void Tell(UpdateOutcome? outcome, Window? owner)
        {
            if (outcome != null) Show(Dialog(outcome, Text), outcome, owner);
        }

        private static string Text(string key) => Application.Current.TryFindResource(key) as string ?? key;

        internal static ConfirmDialog Dialog(UpdateOutcome outcome, Func<string, string> loc)
        {
            string current = "v" + AppInfo.Version, close = loc("Str_Sys_Close"), report = loc("Str_UpdateResult_Report");
            if (outcome.Updated)
            {
                string done = string.Format(loc("Str_UpdateResult_StepLeft"), current);
                return outcome.Report != null ? new ConfirmDialog(done, "", report, close) : new ConfirmDialog(done, "", close, notice: true);
            }
            string still = string.Format(loc("Str_UpdateResult_StillOn"), current), page = loc("Str_UpdateResult_Page");
            var dialog = outcome.Version == null ? new ConfirmDialog(still, "", page, close)
                : new ConfirmDialog(string.Format(loc("Str_UpdateResult_Failed"), "v" + outcome.Version), still, page, close);
            if (outcome.Report != null) dialog.AddChoice("report", report);
            return dialog;
        }

        private static void Show(ConfirmDialog dialog, UpdateOutcome outcome, Window? owner)
        {
            if (owner != null) dialog.Owner = owner;
            dialog.ShowDialog();
            if (dialog.Choice == "report" || (outcome.Updated && dialog.Confirmed)) OpenReport(outcome.Report);
            else if (dialog.Confirmed) WebLink.Open(UpdateService.ReleasesUrl);
        }

        private static void OpenReport(string? report)
        {
            if (report == null) return;
            try { using var opened = Process.Start(new ProcessStartInfo(report) { UseShellExecute = true }); }
            catch (Exception) { /* No program opens text files here, or the report is gone. */ }
        }
    }
}
#endif
