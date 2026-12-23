using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using KillerScan.Controls;
using KillerScan.Shell;

/// <summary>
/// A target KillerScan can't scan gets a message in the footer. Pressing Enter again on the same target leaves the
/// same words there, and a screen reader has to hear them again, or the second press seems to do nothing. This
/// listens to the real window the way a screen reader does.
/// </summary>
internal static class RefusedScanTests
{
    internal static void Run(MainWindow window)
    {
        var scan = AppDoors.Descendants(window).OfType<ScanWorkspace>().First(s => s.IsVisible);
        // A demo scan never reads the target, so this pane goes on as a real one. Nothing here starts a scan.
        scan.GetType().GetField("DemoMode", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(scan, false);
        var targets = (TextBox)scan.FindName("SubnetInput");
        var footer = (TextBlock)window.FindName("StatusText");

        var heard = new List<string>();
        AutomationEventHandler listen = (sender, _) =>
        {
            string name = ((AutomationElement)sender).Current.Name;
            lock (heard) heard.Add(name);
        };
        IntPtr handle = new WindowInteropHelper(window).Handle;
        // The window answers from this thread, so a listener on it has to work from another one.
        Away(() => Automation.AddAutomationEventHandler(AutomationElementIdentifiers.LiveRegionChangedEvent,
            AutomationElement.FromHandle(handle), TreeScope.Subtree, listen));
        try
        {
            foreach (string target in new[] { "abc", "10.0.0.0/8" })
            {
                targets.Text = target;
                RealAppHost.Pump(300);
                string before = footer.Text;
                var first = Enter();
                string message = footer.Text;
                if (message == before) throw new InvalidOperationException($"Enter on {target} leaves \"{message}\" in the footer.");
                // Windows hands one announcement to this listener more than once, so the presses are compared with each other.
                if (first.Count == 0 || first.Any(said => said != message))
                    throw new InvalidOperationException($"The first Enter on {target} was heard as [{string.Join(" | ", first)}].");
                for (int press = 2; press <= 3; press++)
                {
                    var again = Enter();
                    if (footer.Text != message) throw new InvalidOperationException($"Enter {press} on {target} changed the footer to \"{footer.Text}\".");
                    if (!again.SequenceEqual(first))
                        throw new InvalidOperationException($"Enter {press} on {target} was heard as [{string.Join(" | ", again)}] instead of [{string.Join(" | ", first)}].");
                }
                // From another view the press brings the scan view back, which says its message. Once is still enough.
                window.GetType().GetMethod("ShowHistoryEntry", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, null);
                RealAppHost.Pump(300);
                if (footer.Text == message) throw new InvalidOperationException("History still shows the scan's message.");
                foreach (string from in new[] { "History", "the scan view after History" })
                {
                    var back = Enter();
                    if (footer.Text != message || !back.SequenceEqual(first))
                        throw new InvalidOperationException($"Enter on {target} from {from} was heard as [{string.Join(" | ", back)}], with \"{footer.Text}\" in the footer.");
                }
            }
        }
        finally { Away(() => Automation.RemoveAllEventHandlers()); }
        Console.WriteLine("PASS: every Enter on a target that can't be scanned is announced, and each one once.");

        List<string> Enter()
        {
            lock (heard) heard.Clear();
            AppDoors.Focus(targets);
            AppDoors.KeyOn(targets, Key.Enter);
            RealAppHost.Pump(700);
            lock (heard) return heard.ToList();
        }
    }

    private static void Away(Action work)
    {
        var task = Task.Run(work);
        while (!task.IsCompleted) RealAppHost.Pump(20);
        task.GetAwaiter().GetResult();
    }
}
