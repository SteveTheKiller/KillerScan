using System;
using System.Reflection;
using System.Windows.Input;
using KillerScan.Shell;

/// <summary>Windows takes the key-down of Ctrl+Shift+0 for its input language switch, so the reset works from the key-up.</summary>
internal static class SizeResetKeyTests
{
    internal static void Run(MainWindow window)
    {
        const ModifierKeys chord = ModifierKeys.Control | ModifierKeys.Shift;
        var scale = typeof(MainWindow).GetField("_appScale", BindingFlags.Instance | BindingFlags.NonPublic)!;
        double Size() => (double)scale.GetValue(window)!;

        AppDoors.AppSize(window, 1.1);
        // AppSize pressed 0 and never let it go. Where the press does arrive, its key-up does nothing more.
        AppDoors.KeyUp(window, Key.D0, chord);
        Require(Size() == 1.1, "The key-up after a key-down that did arrive leaves the app size alone.");

        AppDoors.KeyUp(window, Key.D0, ModifierKeys.Control);
        Require(Size() == 1.1, "The key-up of Ctrl+0 leaves the app size alone.");
        AppDoors.KeyUp(window, Key.D0, chord);
        Require(Size() == 1, "The key-up of Ctrl+Shift+0 resets the app size.");

        // Letting Ctrl or Shift go before 0 still resets: the press was made while both were down.
        foreach (var (first, left) in new[] { (Key.LeftCtrl, ModifierKeys.Shift), (Key.LeftShift, ModifierKeys.Control) })
        {
            Enlarge(window);
            HoldChord(window);
            AppDoors.KeyUp(window, first, left);
            AppDoors.KeyUp(window, Key.D0, left);
            Require(Size() == 1, $"Ctrl+Shift+0 resets the app size with {first} let go first.");
        }
        Enlarge(window);
        HoldChord(window);
        ReleaseChord(window);
        AppDoors.KeyUp(window, Key.D0, ModifierKeys.None);
        Require(Size() == 1, "Ctrl+Shift+0 resets the app size with Ctrl and Shift both let go first.");

        // Ctrl+Shift tapped for a language switch, and an ordinary 0 typed after it.
        Enlarge(window);
        HoldChord(window);
        ReleaseChord(window);
        AppDoors.Key(window, Key.D0);
        AppDoors.KeyUp(window, Key.D0, ModifierKeys.None);
        Require(Size() == 1.1, "A 0 typed after Ctrl+Shift leaves the app size alone.");

        HoldChord(window);
        AppDoors.Key(window, Key.LeftAlt, chord | ModifierKeys.Alt);
        AppDoors.KeyUp(window, Key.D0, ModifierKeys.Alt);
        Require(Size() == 1.1, "Ctrl+Alt+Shift+0 leaves the app size alone.");

        // Keys let go in another window never report here, so leaving this one forgets them.
        HoldChord(window);
        Leave(window);
        AppDoors.KeyUp(window, Key.D0, ModifierKeys.None);
        Require(Size() == 1.1, "A 0 let go after leaving and returning to the window leaves the app size alone.");
        AppDoors.Key(window, Key.D0);
        Leave(window);
        AppDoors.KeyUp(window, Key.D0, chord);
        Require(Size() == 1, "Ctrl+Shift+0 resets the app size after a 0 was let go in another window.");
        Console.WriteLine("PASS: Ctrl+Shift+0 resets the app size when Windows delivers only its key-up, whichever key is let go first.");
    }

    // AppSize presses 0 and never lets it go.
    private static void Enlarge(MainWindow window)
    {
        AppDoors.AppSize(window, 1.1);
        AppDoors.KeyUp(window, Key.D0, ModifierKeys.Control | ModifierKeys.Shift);
    }

    private static void HoldChord(MainWindow window)
    {
        AppDoors.Key(window, Key.LeftCtrl, ModifierKeys.Control);
        AppDoors.Key(window, Key.LeftShift, ModifierKeys.Control | ModifierKeys.Shift);
    }

    private static void ReleaseChord(MainWindow window)
    {
        AppDoors.KeyUp(window, Key.LeftCtrl, ModifierKeys.Shift);
        AppDoors.KeyUp(window, Key.LeftShift, ModifierKeys.None);
    }

    /// <summary>What WPF calls when another window becomes active.</summary>
    private static void Leave(MainWindow window) =>
        typeof(System.Windows.Window).GetMethod("OnDeactivated", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, new object[] { EventArgs.Empty });

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
