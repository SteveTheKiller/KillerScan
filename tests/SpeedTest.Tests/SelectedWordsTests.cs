using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// Selected words can be read in every theme, in the picture the window draws: in the device filter, which fills a selection
/// in its own strength, and in the Rename dialog, which takes the family's text box style.
/// </summary>
internal static class SelectedWordsTests
{
    internal static void Run(MainWindow window)
    {
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        var wrong = new List<string>();
        // Large, so a letter's strokes have pixels of their full color.
        AppDoors.AppSize(window, 2);
        var page = (KillerScan.Controls.ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
        var filter = (TextBox)page.FindName("FilterInput");
        foreach (Theme theme in Enum.GetValues(typeof(Theme)))
        {
            AppDoors.Theme(window, theme);
            page.FocusFilter();
            RealAppHost.Pump(500);
            Check(filter, "the filter");
            // Its strength depends on the color too: yellow and lavender need a fainter one.
            if (ThemeManager.SupportsAccents(theme))
            {
                var kept = ThemeManager.AccentChoiceFor(theme);
                foreach (Accent accent in Enum.GetValues(typeof(Accent)))
                {
                    ThemeManager.ApplyAccent(theme, accent);
                    page.FocusFilter();
                    Check(filter, $"the filter in {accent}");
                }
                ThemeManager.ApplyAccent(theme, kept);
            }
            filter.Clear();
            var dialog = new KillerScan.Controls.InputDialog("Rename device", "192.0.2.10", "Name:", "", "Save", "Cancel") { Owner = window };
            dialog.Show();
            RealAppHost.Pump(300);
            try { Check((TextBox)dialog.FindName("ValueBox"), "Rename"); }
            finally { dialog.Close(); }

            void Check(TextBox box, string where)
            {
                box.Focus();
                // Short, so the narrow filter doesn't scroll it.
                box.Text = "HH";
                box.SelectAll();
                RealAppHost.Pump(300);
                var picture = RealAppHost.Capture(box);
                RealAppHost.Save(picture, shots, $"selected-{theme}-{where.Replace("the ", "")}");
                var root = (Visual)PresentationSource.FromVisual(box).RootVisual;
                Rect first = box.GetRectFromCharacterIndex(0), last = box.GetRectFromCharacterIndex(2);
                var words = box.TransformToAncestor(root).TransformBounds(new Rect(first.TopLeft, last.BottomRight));
                var area = new Int32Rect((int)words.X + 2, (int)words.Y + 2, (int)words.Width - 4, (int)words.Height - 4);
                var pixels = new byte[area.Width * area.Height * 4];
                picture.CopyPixels(area, pixels, area.Width * 4, 0);
                var colors = Enumerable.Range(0, pixels.Length / 4).Select(i => Color.FromRgb(pixels[i * 4 + 2], pixels[i * 4 + 1], pixels[i * 4]))
                    .GroupBy(color => color).OrderByDescending(group => group.Count()).ToList();
                Color fill = colors[0].Key;
                // The letters are the most different color that isn't a stray pixel.
                double best = colors.Where(group => group.Count() >= 8).Max(group => ColorContrast.Contrast(group.Key, fill));
                Console.WriteLine($"{theme}, {where}: {best:F1}:1 on {fill}.");
                if (best < 4.5) wrong.Add($"{theme}, {where}: selected words have {best:F1}:1 on {fill}.");
            }
        }
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: selected words can be read in every theme, in the filter and in Rename.");
    }
}
