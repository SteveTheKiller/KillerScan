using System.Threading;
using System.Threading.Tasks;

namespace KillerScan.Shell
{
    /// <summary>
    /// The terminal speed test's consent gate. Enter counts only after the consent text is on
    /// screen, so a key typed ahead or pasted in before it prints cannot start a test the user
    /// has not read. Esc and Ctrl+C cancel at any point.
    /// </summary>
    internal sealed class SpeedTestConsent
    {
        private readonly CancellationTokenSource _cancellation;
        private readonly TaskCompletionSource<bool> _accepted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private volatile bool _shown;

        internal SpeedTestConsent(CancellationTokenSource cancellation) => _cancellation = cancellation;

        internal Task Accepted => _accepted.Task;

        /// <summary>Call after the consent text is written. Input before this point is dropped.</summary>
        internal void Shown() => _shown = true;

        internal void Input(string input)
        {
            if (input == "\u001b" || input == "\u0003") _cancellation.Cancel();
            else if (_shown && (input == "\r" || input == "\n")) _accepted.TrySetResult(true);
        }

        internal void Cancel() => _accepted.TrySetCanceled();
    }
}
