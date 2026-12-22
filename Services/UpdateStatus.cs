#if NET48 || WINDOWS
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace KillerScan.Services
{
    /// <summary>The names an update's working files have beside the installed exe.</summary>
    internal static class UpdateFiles
    {
        /// <summary>Exactly 32 lowercase hex digits, so an id can never carry a path.</summary>
        internal static bool IsId(string text) => text.Length == IdLength && text.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

        private const string OldMark = ".old-";
        private const int IdLength = 32;

        /// <summary>The name the old exe has while the new one takes its place, and for as long as something still runs from it.</summary>
        internal static string MovedAside(string exe, string id) => exe + OldMark + id;

        /// <summary>Whether this is an old exe that an update or an install moved aside. An install names it as ExecutableDeployment does
        /// (".&lt;id&gt;.bak") or, in an app with an installer of its own, ".previous-&lt;id&gt;". Only the ending counts, because a
        /// portable copy can have any name.</summary>
        internal static bool IsMovedAside(string exe) => EndsWithId(exe, OldMark, "") || EndsWithId(exe, ".previous-", "") || EndsWithId(exe, ".", ".bak");

        private static bool EndsWithId(string exe, string before, string after)
        {
            int id = exe.Length - after.Length - IdLength;
            return id >= before.Length && exe.EndsWith(after, StringComparison.OrdinalIgnoreCase)
                && exe.Substring(0, id).EndsWith(before, StringComparison.OrdinalIgnoreCase) && exe.Skip(id).Take(IdLength).All(Uri.IsHexDigit);
        }

        internal static string Exe(string folder, string id) => Path.Combine(folder, ".update-" + id + ".exe");
        internal static string Status(string folder, string id) => Path.Combine(folder, ".update-" + id + ".status");
        internal static string Report(string folder, string id) => Path.Combine(folder, ".update-" + id + ".txt");

        /// <summary>Not a file: the event that calls an all-users update off (<see cref="UpdateStop"/>). In the namespace all sign-ins
        /// share, so an administrator's copy finds it from any of them.</summary>
        internal static string StopEvent(string id) => @"Global\KillerTools-Stop-Update-" + id;

        /// <summary>Deletes what finished updates left in the app's own folder. A copy that is still working is left alone, and
        /// so is a report, which the app may be about to show; ExecutableDeployment takes those once they are a day old.</summary>
        internal static void RemoveFinished(string folder, Action<TimeSpan> sleep)
        {
            foreach (string status in Directory.GetFiles(folder, ".update-*.status"))
            {
                string id = Path.GetFileNameWithoutExtension(status).Substring(".update-".Length);
                if (!IsId(id) || UpdateStatus.Read(status).Working) continue;
                // The copy that just opened this app may need a moment to end. The status goes last, so a later try finds both.
                if (Delete(Exe(folder, id), sleep)) Delete(status, sleep);
            }
        }

        /// <summary>Deletes a working file, trying for five seconds while something still holds it.</summary>
        internal static bool Delete(string path, Action<TimeSpan> sleep)
        {
            for (int tries = 0; ; tries++)
            {
                try { File.Delete(path); return true; }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    if (tries == 20) return false;
                    sleep(TimeSpan.FromMilliseconds(250));
                }
            }
        }
    }

    /// <summary>
    /// Where an update stands, in a small file beside the new exe: plain ASCII, one word per line, each ended by a line
    /// feed, under a first line that names the format. Released versions read what later versions write, so the words
    /// are permanent. The writer keeps the file open until it exits, which is how a reader tells a slow one from a dead one.
    /// </summary>
    internal sealed class UpdateStatus : IDisposable
    {
        internal const string Header = "KillerTools update status 1";
        internal const string Ready = "ready", HasReport = "report", Done = "done", Kept = "kept", LeftOpen = "left-open", Broken = "broken";

        private readonly FileStream _file;

        internal UpdateStatus(string path)
        {
            _file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            Write(Header);
        }

        internal void Write(string line)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(line + "\n");
            _file.Write(bytes, 0, bytes.Length);
            _file.Flush(true);
        }

        public void Dispose() => _file.Dispose();

        /// <summary>What a status file says right now. Lines it doesn't know, and a last one still being written, are left out.</summary>
        internal static UpdateState Read(string path)
        {
            // Asked first: a writer that finishes in between has written its last line by the time the file is read.
            bool working = IsHeld(path);
            string text = "";
            try
            {
                using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.ASCII);
                text = reader.ReadToEnd();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            string[] lines = text.Substring(0, text.LastIndexOf('\n') + 1).Split('\n');
            if (lines[0] != Header) lines = [];
            return new UpdateState(working, lines.Contains(Ready), lines.Contains(HasReport), lines.FirstOrDefault(l => l is Done or Kept or LeftOpen or Broken));
        }

        private static bool IsHeld(string path)
        {
            try
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                return false;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    /// <summary>One look at a status file: whether its writer is still running, and what it has said so far.</summary>
    internal sealed class UpdateState(bool working, bool ready, bool report, string? end)
    {
        internal bool Working { get; } = working;
        internal bool Ready { get; } = ready;
        internal bool HasReport { get; } = report;
        /// <summary>One of the final words, or null while there is none.</summary>
        internal string? End { get; } = end;
    }
}
#endif
