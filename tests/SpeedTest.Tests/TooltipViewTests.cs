using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Engine;
using KillerScan.Shell;

/// <summary>
/// A tooltip goes with what it describes: a shortcut that changes the view, or one that opens a dialog, takes down the
/// tooltip of the device the mouse still rests on. Runs the real app.
/// </summary>
internal static class TooltipViewTests
{
    internal static void Run(MainWindow window)
    {
        AppDoors.Key(window, Key.F8);
        RealAppHost.Pump(1500);
        var node = AppDoors.Descendants(window).OfType<Border>().FirstOrDefault(b => b.IsVisible && b.Tag is NetworkDevice && b.ToolTip is string)
            ?? throw new InvalidOperationException("The topology map shows no device with a tooltip.");
        var tip = Open(node);
        AppDoors.Key(window, Key.F7);
        RealAppHost.Pump(600);
        if (node.IsVisible) throw new InvalidOperationException("F7 did not leave the topology map.");
        if (tip.IsOpen) throw new InvalidOperationException("The device's tooltip is still up after F7 changed the view.");

        AppDoors.Key(window, Key.F8);
        RealAppHost.Pump(1000);
        node = AppDoors.Descendants(window).OfType<Border>().First(b => b.IsVisible && b.Tag is NetworkDevice && b.ToolTip is string);
        tip = Open(node);
        RealAppHost.Pump(600);
        if (!tip.IsOpen) throw new InvalidOperationException("The tooltip went away by itself while its device was still there.");
        tip.IsOpen = false;
        Console.WriteLine("PASS: a tooltip goes away with the view it belongs to.");
    }

    // As WPF opens it for a resting mouse: a tooltip of its own around the text, placed on the element.
    private static ToolTip Open(FrameworkElement on)
    {
        var tip = new ToolTip { Content = on.ToolTip, PlacementTarget = on };
        tip.IsOpen = true;
        RealAppHost.Pump(300);
        if (!tip.IsOpen) throw new InvalidOperationException("The tooltip did not open.");
        return tip;
    }
}
