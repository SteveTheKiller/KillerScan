using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Engine;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The names of the device types can be read in every theme and every color: at 4.5 to 1 on both stripes of the table, in the row
/// under the mouse, in the picked row and in the report. What they lie on is taken from the picture of the window, without the words.
/// On the topology map and in a device's card the same colors are a strip and an icon, which need 3 to 1.
/// </summary>
internal static class DeviceTypeColorTests
{
    private static readonly (string Type, string Key)[] Types =
    [
        ("Router", "TypeRouter"), ("Windows", "TypeWindows"), ("Printer", "TypePrinter"), ("Switch/AP", "TypeSwitch"), ("Hypervisor", "TypeHypervisor"),
        ("NAS", "TypeNas"), ("IoT", "TypeIot"), ("Server", "TypeServer"), ("Linux/SSH", "TypeLinux"), ("DNS Server", "TypeDns"),
        ("Home Assistant", "TypeHa"), ("Mobile", "TypeMobile"), ("Camera", "TypeCamera"), ("Smart TV", "TypeSmarttv"), ("Media Streamer", "TypeMedia"),
    ];

    internal static void Run(MainWindow window)
    {
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        var wrong = new List<string>();
        AppDoors.Tab(window, "scan");
        var grid = AppDoors.Descendants(window).OfType<DataGrid>().First(g => g.Name == "ResultsGrid");
        // The mouse itself isn't on a hidden desktop, so the row is told that it is over it.
        var over = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        for (int i = 0; i < grid.Items.Count; i++) ((NetworkDevice)grid.Items[i]).DeviceType = Types[i % Types.Length].Type;
        grid.Items.Refresh();
        RealAppHost.Pump(500);

        int looks = 0;
        foreach (Theme theme in Enum.GetValues(typeof(Theme)))
        {
            AppDoors.Theme(window, theme);
            foreach (Accent accent in Enum.GetValues(typeof(Accent)))
            {
                if (ThemeManager.SupportsAccents(theme)) AppDoors.Accent(window, accent);
                else if (accent != Accent.Green) continue;
                looks++;
                string look = ThemeManager.SupportsAccents(theme) ? $"{theme} {accent}" : theme.ToString();
                AppDoors.ClearSelection(grid);
                var rows = AppDoors.Descendants(grid).OfType<DataGridRow>().Where(row => row.IsVisible).OrderBy(row => row.GetIndex()).ToList();
                if (rows.Count < 10) throw new InvalidOperationException($"Only {rows.Count} rows are showing.");
                rows[4].SetValue(over, true); rows[5].SetValue(over, true);
                grid.SelectedItem = rows[7].Item;
                RealAppHost.Pump(500);
                RealAppHost.Save(RealAppHost.Capture(window), shots, "types-" + look);

                var inks = rows.ToDictionary(row => row, row => Color(Words(row).Foreground));
                var words = AppDoors.Descendants(grid).OfType<TextBlock>().ToList();
                foreach (var block in words) block.Opacity = 0;
                var bare = RealAppHost.Capture(window);
                foreach (var block in words) block.ClearValue(UIElement.OpacityProperty);

                foreach (bool striped in new[] { false, true })
                {
                    // The artwork behind a table isn't the same everywhere, so it's the average of every plain or every striped row.
                    var fill = Average(rows.Take(rows.Count - 2).Where(row => row.GetIndex() is not (4 or 5 or 7) && row.AlternationIndex == (striped ? 1 : 0))
                        .SelectMany(row => Blocks(bare, row, null)).ToList());
                    foreach (var (type, key) in Types) Check($"{look}, {type}, {(striped ? "striped" : "plain")} row", Color(grid.FindResource(key)), fill, 4.5);
                }
                foreach (int at in new[] { 4, 5, 7 })
                    Check($"{look}, {(at == 7 ? "the picked row" : "the row under the mouse")}", inks[rows[at]], Average(Blocks(bare, rows[at], Words(rows[at]))), 4.5);
                // Mourning's pages are dark in a light window, so the page and the window each have their own colors. A card belongs to the window.
                foreach (var (place, from) in new[] { ("TopologyNodeBrush", (FrameworkElement)grid), ("MenuBackgroundBrush", window) })
                    if (from.FindResource(place) is SolidColorBrush { Color: var card })
                        foreach (var (type, key) in Types) Check($"{look}, {type}, strip or icon on {place}", Color(from.FindResource(key)), card, 3);
                foreach (var row in rows) row.SetValue(over, false);
            }
        }
        Report(wrong, Check);
        foreach (string line in wrong) Console.WriteLine("LOW " + line);
        if (looks != 81) wrong.Add($"{looks} looks were checked and not 81.");
        if (wrong.Count > 0) throw new InvalidOperationException($"{wrong.Count} can't be read. The first: {wrong[0]}");
        Console.WriteLine($"PASS: every device type can be read in all {looks} looks, in the table and in the report.");

        void Check(string where, Color words, Color fill, double least)
        {
            double ratio = ColorContrast.Contrast(words, fill);
            if (ratio < least) wrong.Add($"{where}: {ratio:F2}:1, {words} on {fill}");
        }
        static TextBlock Words(DataGridRow row)
        {
            string type = ((NetworkDevice)row.Item).DeviceType;
            return AppDoors.Descendants(row).OfType<TextBlock>().First(block => block.Text == type);
        }
    }

    // The report's own colors, as its page states them for every theme: on the table and in the row under the mouse.
    private static void Report(List<string> wrong, Action<string, Color, Color, double> check)
    {
        string page = ReportExport.BuildHtml([], "192.0.2.0/24", "dark");
        var all = Regex.Matches(page, @"(?m)^(html[^{\s]*)\{((?:--[a-z-]+:[^;]+;)+)\}").Cast<Match>().Select(m => (On: m.Groups[1].Value,
            Values: Regex.Matches(m.Groups[2].Value, @"--([a-z-]+):([^;]+);").Cast<Match>().ToDictionary(v => v.Groups[1].Value, v => v.Groups[2].Value))).ToList();
        if (!page.Contains("tr:hover .type{color:var(--row,var(--text))}")) wrong.Add("The report's row under the mouse doesn't have words of one color.");
        if (!page.Contains(".type{font-weight:600;color:var(--row,var(--text))}")) wrong.Add("In the report, a type without a color of its own doesn't have the color of the text.");
        var themes = all.Where(rule => rule.On.StartsWith("html.theme-", StringComparison.Ordinal)).Select(rule => rule.On.Substring(11)).Distinct().ToList();
        if (themes.Count != 39) wrong.Add($"The report has {themes.Count} themes.");
        foreach (string theme in themes)
        {
            var values = new Dictionary<string, string>();
            foreach (var rule in all.Where(rule => rule.On == "html" || rule.On == "html.theme-" + theme || rule.On.StartsWith("html[class*=", StringComparison.Ordinal) && ("theme-" + theme).Contains(rule.On.Substring(12).TrimEnd(']')))
                .OrderBy(rule => rule.On == "html" ? 0 : rule.On.StartsWith("html[", StringComparison.Ordinal) ? 1 : 2))
                foreach (var pair in rule.Values) values[pair.Key] = pair.Value;
            Color Of(string name) => (Color)ColorConverter.ConvertFromString(values[name]);
            // Mourning's table has words of its own, as its page is light and its table dark.
            var own = Regex.Match(page, $@"html\[class\*=theme-{theme.Split('-')[0]}\] td\{{[^}}]*--row:(#\w+)");
            var row = own.Success ? (Color)ColorConverter.ConvertFromString(own.Groups[1].Value) : Of("text");
            check($"Report, {theme}, the row under the mouse", row, Of("hover"), 4.5);
            check($"Report, {theme}, a type without a color of its own", row, Of("pane"), 4.5);
            foreach (string type in values.Keys.Where(name => name.StartsWith("t-", StringComparison.Ordinal))) check($"Report, {theme}, {type}", Of(type), Of("pane"), 4.5);
        }
    }

    // Squares of 12 pixels, each with its average: over the whole row, or only where a word stands.
    private static List<Color> Blocks(BitmapSource image, DataGridRow row, FrameworkElement? place)
    {
        var root = (Visual)PresentationSource.FromVisual(row).RootVisual;
        var at = row.TransformToAncestor(root).TransformBounds(new Rect(row.RenderSize));
        if (place != null)
        {
            var word = place.TransformToAncestor(root).TransformBounds(new Rect(place.RenderSize));
            at = new Rect(word.X, at.Y, Math.Max(24, word.Width), at.Height);
        }
        at.Inflate(place == null ? -24 : 0, -4);
        at.Intersect(new Rect(0, 0, image.PixelWidth, image.PixelHeight));
        int width = (int)at.Width, height = (int)at.Height;
        var pixels = new byte[width * height * 4];
        image.CopyPixels(new Int32Rect((int)at.X, (int)at.Y, width, height), pixels, width * 4, 0);
        var blocks = new List<Color>();
        for (int x = 0; x + 12 <= width; x += 12)
        {
            double r = 0, g = 0, b = 0; int count = 0;
            for (int y = 0; y < height; y++)
                for (int i = x; i < x + 12; i++) { int p = (y * width + i) * 4; b += pixels[p]; g += pixels[p + 1]; r += pixels[p + 2]; count++; }
            blocks.Add(System.Windows.Media.Color.FromRgb((byte)Math.Round(r / count), (byte)Math.Round(g / count), (byte)Math.Round(b / count)));
        }
        return blocks;
    }

    private static Color Average(List<Color> colors) => System.Windows.Media.Color.FromRgb(
        (byte)Math.Round(colors.Average(c => c.R)), (byte)Math.Round(colors.Average(c => c.G)), (byte)Math.Round(colors.Average(c => c.B)));

    private static Color Color(object brush) => ((SolidColorBrush)brush).Color;
}
