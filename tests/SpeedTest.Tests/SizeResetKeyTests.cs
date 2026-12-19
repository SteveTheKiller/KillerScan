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
        Console.WriteLine("PASS: Ctrl+Shift+0 resets the app size when Windows delivers only its key-up.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
