using System.ComponentModel;

namespace KillerScan.Services
{
    /// <summary>The process that asked for administrator rights and waits for the elevated uninstall, by its id and
    /// start time (UTC ticks).</summary>
    internal sealed class WaitingProcess(int id, long started)
    {
        internal int Id => id;
        internal long Started => started;

        /// <summary>Whether the running process <paramref name="candidate"/> is this one.</summary>
        internal bool Is(int candidate)
        {
            if (candidate != id) return false;
            try
            {
                using var found = UpdateProcess.Find(id, started);
                return found != null;
            }
            // Another administrator's account may not look at it. Its id is taken for as long as it waits.
            catch (Win32Exception) { return true; }
        }
    }
}
