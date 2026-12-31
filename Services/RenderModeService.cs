using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace KillerScan.Services
{
    /// <summary>
    /// Software rendering only where it is needed, as KillerShell and KillerShot do: remote-control
    /// tools that share the console session (ScreenConnect, Kaseya Live Connect, VNC, TeamViewer)
    /// can show a hardware-rendered WPF window as black. Everywhere else the GPU draws. Forced
    /// software rendering cost every scrolled frame of the What's new notes 45 ms of CPU on Dark
    /// and 115 ms on Trash Polka, against 5 to 8 ms on the GPU (2026-11-28).
    /// </summary>
    internal static class RenderModeService
    {
        // Process names of remote-control agents that capture the console session.
        private static readonly string[] RemoteAgents =
        [
            "ScreenConnect.ClientService", "ScreenConnect.WindowsClient", "AgentMon", "KaseyaRemoteControlHost",
            "TeamViewer", "TeamViewer_Service", "tvnserver", "winvnc", "vncserver", "AnyDesk", "Splashtop", "SRService",
        ];

        internal static bool RemoteControlDetected()
        {
            if (SystemParameters.IsRemoteSession) return true;
            foreach (var name in RemoteAgents)
            {
                try
                {
                    var found = Process.GetProcessesByName(name);
                    bool any = found.Length > 0;
                    foreach (var p in found) p.Dispose();
                    if (any) return true;
                }
                catch { }
            }
            return false;
        }

        /// <summary>Called at startup before any window exists. A start that follows one the graphics driver kept from drawing
        /// (Shell/DrawingGuard.cs) stays without the graphics card.</summary>
        internal static void Apply()
        {
            RenderOptions.ProcessRenderMode = KillerFamily.Shell.DrawingGuard.Again || RemoteControlDetected() ? RenderMode.SoftwareOnly : RenderMode.Default;
        }
    }
}
