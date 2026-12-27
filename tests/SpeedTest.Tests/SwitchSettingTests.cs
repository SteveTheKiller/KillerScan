using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// App Settings' switch discovery: a line under the heading says what the word in the box is for, whole in every language, and
/// the word stands at the start of the box, as in the family's other text fields. Runs the real app. Set KS_SURFACE_SHOTS to keep the
/// pictures of Dark, Light and 98SE at 100% and 125%.
/// </summary>
internal static class SwitchSettingTests
{
    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        window.Width = 1100;
        window.Height = 700;
        void Open(Action<AppSettingsDialog> look) =>
            AppDoors.Dialog(() => AppDoors.Key(window, Key.OemComma, ModifierKeys.Control), look);

        foreach (double size in new[] { 1.0, 1.25 })
        {
            AppDoors.AppSize(window, size);
            foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.SE98 })
            {
                AppDoors.Theme(window, theme);
                Open(dialog =>
                {
                    if (shots is { Length: > 0 }) RealAppHost.Save(RealAppHost.Capture(dialog), shots, $"snmp-{theme}-{size * 100:0}");
                    var box = dialog.SnmpCommunityBox;
                    double into = box.GetRectFromCharacterIndex(0).X;
                    if (into > 16) wrong.Add($"{theme} at {size:P0}: the word starts {into:0.#} px into the box, like a label on a button");
                });
            }
        }
        foreach (Locale locale in Enum.GetValues(typeof(Locale)))
        {
            AppDoors.Language(window, locale);
            RealAppHost.Pump(150);
            Open(dialog =>
            {
                string words = (string)dialog.FindResource("Str_Settings_SnmpCommunityHint");
                var line = AppDoors.Descendants(dialog).OfType<TextBlock>().FirstOrDefault(t => t.IsVisible && t.Text == words);
                if (line == null) { wrong.Add($"{locale}: no line says what the box is for"); return; }
                if (!words.Contains("public")) wrong.Add($"{locale}: the line doesn't name the word to leave");
                var whole = new TextBlock { Text = words, FontFamily = line.FontFamily, FontSize = line.FontSize, TextWrapping = TextWrapping.Wrap, FlowDirection = line.FlowDirection, Language = line.Language };
                System.Windows.Media.TextOptions.SetTextFormattingMode(whole, System.Windows.Media.TextOptions.GetTextFormattingMode(line));
                whole.Measure(new Size(line.ActualWidth, double.PositiveInfinity));
                if (whole.DesiredSize.Height > line.ActualHeight + 0.6) wrong.Add($"{locale}: the line needs {whole.DesiredSize.Height:0.#} and has {line.ActualHeight:0.#}");
                Rect box = dialog.SnmpCommunityBox.TransformToAncestor(dialog).TransformBounds(new Rect(dialog.SnmpCommunityBox.RenderSize));
                var column = (FrameworkElement)dialog.SnmpCommunityBox.Parent;
                Rect room = column.TransformToAncestor(dialog).TransformBounds(new Rect(column.RenderSize));
                if (box.Bottom > room.Bottom + 0.6) wrong.Add($"{locale}: the box runs {box.Bottom - room.Bottom:0.#} below its column");
            });
        }
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(" | ", wrong));
        Console.WriteLine("PASS: the switch setting says what it is for in every language, and its box reads as a text field.");
    }
}
