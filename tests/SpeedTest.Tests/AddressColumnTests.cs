using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// Every IP address and every device type in the device table shows to its last letter at every app size, also when the window has
/// too little room for all the columns. Two addresses without their last digits look like one device.
/// </summary>
internal static class AddressColumnTests
{
    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        // The demo network is another one in every run, and a short one fits everywhere.
        string[] types = ["Windows Server", "Workstation", "Printer", "Router"];
        AppDoors.Descendants(window).OfType<ScanWorkspace>().First(one => one.IsVisible).LoadSnapshot("192.168.150.0/24",
            [.. Enumerable.Range(105, 24).Select(i => new NetworkDevice
            {
                IpAddress = $"192.168.150.{i}", MacAddress = $"DC:A6:32:8E:4F:{i:X2}", Hostname = $"workstation-{i}.office.example",
                Vendor = "Raspberry Pi Trading Ltd", DeviceType = types[i % 4], OpenPorts = [22, 80, 443, 5900]
            })]);
        foreach (var theme in new[] { Theme.SE98, Theme.Dark })
        {
            AppDoors.Theme(window, theme);
            foreach (double width in new[] { 1900.0, 1200, 800 })
            {
                window.Width = width;
                foreach (double size in new[] { 1, 1.5, 2, 2.35, 2.5, 1.25, 1 })
                {
                    AppDoors.AppSize(window, size);
                    RealAppHost.Pump(400);
                    Look(window, wrong, $"{theme}, {size * 100:0}% in a window {width:0} wide");
                    if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder || size < 2.5) continue;
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(RealAppHost.Capture(window)));
                    using var file = System.IO.File.Create(System.IO.Path.Combine(folder, $"addresses-{theme}-{width:0}.png"));
                    png.Save(file);
                }
            }
        }
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: every IP address and device type in the device table is whole at every app size.");
    }

    private static void Look(MainWindow window, List<string> wrong, string at)
    {
        var grid = AppDoors.Descendants(window).OfType<DataGrid>().First(one => one.Name == "ResultsGrid" && one.IsVisible);
        foreach (string path in new[] { "IpSortKey", "DeviceTypeDisplay" })
        {
            var column = grid.Columns.First(one => one.SortMemberPath == path);
            grid.ScrollIntoView(grid.Items[0], column);
            RealAppHost.Pump(60);
            int seen = 0;
            foreach (var device in grid.Items.OfType<NetworkDevice>())
            {
                if (column.GetCellContent(device) is not FrameworkElement content) continue;
                var text = content as TextBlock ?? AppDoors.Descendants(content).OfType<TextBlock>().FirstOrDefault(one => one.Text.Length > 0);
                if (text == null) continue;
                DependencyObject cell = text;
                while (cell is not DataGridCell) cell = VisualTreeHelper.GetParent(cell);
                seen++;
                double needs = new FormattedText(text.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, Brushes.Black,
                    null, TextOptions.GetTextFormattingMode(text), VisualTreeHelper.GetDpi(text).PixelsPerDip).Width;
                double room = ((DataGridCell)cell).ActualWidth - text.TransformToAncestor((DataGridCell)cell).Transform(new Point(0, 0)).X;
                if (room + 0.5 >= needs) continue;
                wrong.Add($"{at}: {text.Text} has {room:0.0} of the {needs:0.0} it needs, in a column of {column.ActualWidth:0.0}.");
                break;
            }
            if (seen == 0) wrong.Add($"{at}: nothing shows in {path}.");
        }
    }
}
