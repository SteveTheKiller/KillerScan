using System;
using System.Windows.Interop;
using System.Windows.Media;
using KillerFamily.Shell;
using KillerScan.Shell;

/// <summary>
/// The start after one that a hung graphics driver kept from drawing (Shell/DrawingGuard.cs) opens the real window and leaves
/// the graphics card alone to the end of OnStartup, where RenderModeService once chose again.
/// </summary>
internal static class DrawingGuardTests
{
    /// <summary>Before the app starts. The number belongs to no process, so nothing is waited for.</summary>
    internal static void Prepare() => Environment.SetEnvironmentVariable(DrawingGuard.Variable, int.MaxValue.ToString());

    internal static void Run(MainWindow window)
    {
        if (!DrawingGuard.Again) throw new InvalidOperationException("The start doesn't know that it follows one that couldn't draw.");
        if (!window.IsVisible) throw new InvalidOperationException("The window isn't there.");
        if (RenderOptions.ProcessRenderMode != RenderMode.SoftwareOnly) throw new InvalidOperationException("The second try draws with the graphics card.");
        if (Environment.GetEnvironmentVariable(DrawingGuard.Variable) != null) throw new InvalidOperationException("The programs it starts would take themselves for a second try.");
        Console.WriteLine("PASS: the start after a hung driver opens the window without the graphics card.");
    }
}
