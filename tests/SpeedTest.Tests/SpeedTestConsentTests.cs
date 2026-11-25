using System;
using System.Threading;
using System.Threading.Tasks;
using KillerScan.Shell;

// Enter starts a speed test only after the consent text is on screen. A key typed or pasted
// before then is dropped, while Esc and Ctrl+C still cancel at any time.
internal static class SpeedTestConsentTests
{
    public static Task Run()
    {
        using var early = new CancellationTokenSource();
        var consent = new SpeedTestConsent(early);
        consent.Input("\r");
        consent.Input("\n");
        Require(!consent.Accepted.IsCompleted, "Enter before the consent text prints does not start the test.");
        consent.Shown();
        Require(!consent.Accepted.IsCompleted, "Enter typed ahead is not replayed when the text prints.");
        consent.Input("\r");
        Require(consent.Accepted.Status == TaskStatus.RanToCompletion, "Enter after the consent text starts the test.");

        using var cancel = new CancellationTokenSource();
        var refused = new SpeedTestConsent(cancel);
        refused.Input("\u001b");
        Require(cancel.IsCancellationRequested, "Esc cancels before the consent text prints.");

        Console.WriteLine("PASS: speed-test consent waits for Enter after the consent text.");
        return Task.CompletedTask;
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
