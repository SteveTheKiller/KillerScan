using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;

/// <summary>
/// The device card's "Open in separate window" tile opens a card of tiles like the rest of the menu, not a plain list: Ping,
/// SSH and SSH as, in that order, and each asks for its own separate window.
/// </summary>
internal static class SeparateWindowCardTests
{
    internal static void Run()
    {
        ThemeManager.Apply(Theme.Dark);
        var workspace = new ScanWorkspace("192.0.2.0/24", false);
        var window = new Window
        {
            Content = workspace, Width = 1200, Height = 780, Left = 0, Top = 0,
            ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None
        };
        window.Show();
        try
        {
            var device = new NetworkDevice
            {
                IpAddress = "192.0.2.10", MacAddress = "DC:A6:32:8E:4F:B7", Hostname = "raspberrypi",
                Vendor = "Raspberry Pi Trading Ltd", DeviceType = "Workstation", OpenPorts = [22, 80]
            };
            workspace.LoadSnapshot("192.0.2.0/24", [device]);
            RealAppHost.Pump(500);
            ((DataGrid)workspace.FindName("ResultsGrid")).SelectedItem = device;
            var asked = new List<string>();
            workspace.DeviceAction += (_, e) => asked.Add(e.Device.IpAddress + " " + e.Action);

            foreach (int picked in new[] { 0, 1, 2 })
            {
                var tile = CardMenuTestHelpers.DeviceTile(workspace, "External");
                var card = (ContextMenu)workspace.FindName("DeviceCard");
                card.PlacementTarget = workspace;
                card.IsOpen = true;
                RealAppHost.Pump(500);
                AppDoors.Click(tile);
                RealAppHost.Pump(500);
                var opened = AppDoors.OpenMenus().LastOrDefault(menu => !ReferenceEquals(menu, card))
                    ?? throw new InvalidOperationException("Open in separate window opened nothing.");
                var rows = opened.Items.OfType<MenuItem>().Where(row => !CardMenuTestHelpers.IsCardSlot(row)).Select(row => row.Header as string).ToList();
                Require(rows.Count == 0, "Open in separate window is a plain list: " + string.Join(", ", rows));
                var tiles = CardMenuTestHelpers.CardButtons(opened).OfType<Button>().ToList();
                Require(tiles.Select(AutomationProperties.GetName).SequenceEqual(["Ping", "SSH", "SSH as"]),
                    "The card has Ping, SSH and SSH as, in that order: " + string.Join(", ", tiles.Select(AutomationProperties.GetName)));
                AppDoors.Click(tiles[picked]);
                RealAppHost.Pump(300);
                Require(!card.IsOpen && !opened.IsOpen, "A tile ends the whole menu.");
            }
            Require(asked.SequenceEqual(["192.0.2.10 PingExternal", "192.0.2.10 SshExternal", "192.0.2.10 SshAsExternal"]),
                "Each tile asks for its own separate window: " + string.Join(", ", asked));
            Console.WriteLine("PASS: Open in separate window is a card of tiles.");
        }
        finally { window.Close(); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
