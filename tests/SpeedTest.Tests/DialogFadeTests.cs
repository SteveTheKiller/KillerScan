using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using KillerScan.Controls;

/// <summary>
/// A prompt fades out when it's answered, whichever button answers it, and a second press while it fades doesn't
/// change the answer. With animations off it closes at once.
/// </summary>
internal static class DialogFadeTests
{
    internal static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;   // no main window here
        foreach (string answer in new[] { "OkButton", "CancelButton" })
        {
            string other = answer == "OkButton" ? "CancelButton" : "OkButton";
            var (dialog, seen) = Ask(prompt =>
            {
                Press(prompt, answer);
                bool fading = prompt.IsVisible;
                Press(prompt, other);
                RealAppHost.Pump(60);
                double halfway = prompt.Opacity;
                return fading && prompt.IsVisible && halfway is > 0 and < 1;
            });
            Require(seen, $"A prompt answered with {answer} fades out.");
            Require(dialog.Confirmed == (answer == "OkButton"), $"A second press while it fades doesn't change the answer {answer} gave.");
        }

        Anim.Enabled = false;
        try
        {
            var (_, open) = Ask(prompt => { Press(prompt, "OkButton"); return prompt.IsVisible; });
            Require(!open, "With animations off a prompt closes at once.");
        }
        finally { Anim.Enabled = true; }
        Console.WriteLine("PASS: prompts fade out and keep their answer.");
    }

    /// <summary>Shows a prompt the way the app does and runs <paramref name="act"/> once it's up.</summary>
    private static (ConfirmDialog Dialog, bool Seen) Ask(Func<ConfirmDialog, bool> act)
    {
        bool seen = false;
        Exception? failure = null;
        var dialog = new ConfirmDialog("Delete the scan?", "It can't be brought back.", "Delete");
        dialog.Destructive();
        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        clock.Tick += (_, _) =>
        {
            clock.Stop();
            try { seen = act(dialog); }
            catch (Exception ex) { failure = ex; dialog.Close(); }
        };
        clock.Start();
        dialog.ShowDialog();
        if (failure != null) throw failure;
        return (dialog, seen);
    }

    // As a click does it, which for a Cancel button also closes the window a second time.
    private static void Press(Window dialog, string name)
        => typeof(ButtonBase).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke((Button)dialog.FindName(name), null);

    private static void Require(bool right, string what)
    {
        if (!right) throw new InvalidOperationException(what);
    }
}
