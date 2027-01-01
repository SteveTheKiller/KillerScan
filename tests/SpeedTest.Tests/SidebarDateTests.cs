using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// Every saved scan's date in the History sidebar shows in full at the sidebar's default width, as the real app
/// draws it: in every theme, at 100%, 110% and 125% app size, and in the Windows region of every app language.
/// WPF measures each date itself, at the size and in the text mode it is drawn in, so this can't share a
/// measuring mistake with the app. Set KS_SURFACE_SHOTS to keep pictures of Bruised and Mourning.
/// </summary>
internal static class SidebarDateTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly double[] Scales = { 1.0, 1.1, 1.25 };

    internal static void Run(MainWindow window)
    {
        window.Width = 1100; window.Height = 640;
        var location = (LocationData)window.GetType().GetProperty("ShellLocation", Any)!.GetValue(window)!;
        var evening = new DateTimeOffset(2026, 12, 28, 22, 58, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 28)));
        location.History.SeedDemo(Enumerable.Range(0, 7)
            .Select(day => new ScanHistoryEntry { ScannedAt = evening.AddDays(-day).AddHours(-day), Target = "172.16.4.0/24" }));
        Call(window, "OpenSidebar");
        RealAppHost.Pump(600);

        var home = CultureInfo.CurrentCulture;
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        var cut = new List<string>();
        int seen = 0;
        try
        {
            var regions = Enum.GetValues(typeof(Locale)).Cast<Locale>()
                .Select(locale => ((CultureInfo)typeof(LocaleManager).GetMethod("CultureFor", Any)!.Invoke(null, new object[] { locale })!).Name)
                .Distinct().ToList();
            string longest = regions.OrderByDescending(name => evening.ToString("g", CultureInfo.GetCultureInfo(name)).Length).First();

            foreach (string region in new[] { "en-US", longest })
                foreach (Theme theme in Enum.GetValues(typeof(Theme)))
                    foreach (double scale in Scales)
                    {
                        Show(theme, scale, region);
                        if (region == "en-US" && theme is (Theme.Bruised or Theme.Mourning))
                            RealAppHost.Save(RealAppHost.Capture(window), shots, $"dates-{theme}-{scale * 100:0}");
                    }
            foreach (string region in regions) Show(Theme.Bruised, 1.0, region);
        }
        finally { Region(home); }

        if (cut.Count > 0)
            throw new InvalidOperationException($"{cut.Count} of {seen} sidebar date checks are cut off or in the wrong format:\n  " + string.Join("\n  ", cut));
        Console.WriteLine($"PASS: saved scan dates show in full at the default sidebar width ({seen} dates).");

        void Show(Theme theme, double scale, string region)
        {
            Region(CultureInfo.GetCultureInfo(region));
            if (ThemeManager.Current != theme) ThemeManager.Apply(theme);
            // The theme picker's own follow-ups (Theme.cs ThemeRadio_Checked).
            Call(window, "ApplyFlatChrome");
            Call(window, "ApplyAppScale", scale, false);
            Call(window, "RefreshHistoryList");
            window.UpdateLayout();
            Call(window, "RefreshSidebarWidth");
            RealAppHost.Pump(60);
            window.UpdateLayout();

            var list = (ListBox)window.FindName("HistoryList");
            for (int i = 0; i < list.Items.Count; i++)
            {
                if (list.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem row) continue;
                var date = Texts(row).First(text => text is not KillerFamily.Accessibility.Glyph);   // after the row's icon
                double room = date.ActualWidth, size = date.FontSize;
                date.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double needed = date.DesiredSize.Width;
                date.InvalidateMeasure();
                window.UpdateLayout();
                seen++;
                string expected = ((ScanHistoryEntry)list.Items[i]).ScannedAt.ToString("g", CultureInfo.GetCultureInfo(region));
                string where = $"{theme} {scale:P0} {region}: \"{date.Text}\" needs {needed:0.##} of {room:0.##} at size {size:0.##}, sidebar {list.ActualWidth:0.##}";
                if (date.Text != expected) cut.Add($"{where}, not the region's \"{expected}\"");
                else if (needed > room + 0.01) cut.Add(where);
            }
        }
    }

    private static void Region(CultureInfo culture)
    {
        CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
    }

    private static IEnumerable<TextBlock> Texts(DependencyObject node)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            if (child is TextBlock text) yield return text;
            foreach (var deeper in Texts(child)) yield return deeper;
        }
    }

    private static void Call(object target, string name, params object[] args)
    {
        var method = target.GetType().GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length >= args.Length
            && m.GetParameters().Skip(args.Length).All(p => p.IsOptional));
        method.Invoke(target, args.Concat(method.GetParameters().Skip(args.Length).Select(p => p.DefaultValue)).ToArray());
    }
}
