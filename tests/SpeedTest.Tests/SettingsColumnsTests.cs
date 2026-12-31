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
/// App Settings' two columns: about as long as each other in English, 32 apart, and in every language each field and button stays in
/// its own column with its words whole. Tab goes down the first column, then down the second. Runs the real app. Set KS_SURFACE_SHOTS
/// to keep the pictures.
/// </summary>
internal static class SettingsColumnsTests
{
    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        window.Width = 1100;
        window.Height = 700;
        void Open(Action<AppSettingsDialog> look) =>
            AppDoors.Dialog(() => AppDoors.Key(window, Key.OemComma, ModifierKeys.Control), look);

        void Columns(AppSettingsDialog dialog, string where, bool even)
        {
            RealAppHost.Pump(400);
            Rect At(FrameworkElement part) => part.TransformToAncestor(dialog.SettingsBody).TransformBounds(new Rect(part.RenderSize));
            Rect left = At(dialog.SettingsLeft), right = At(dialog.SettingsRight);
            double size = dialog.SettingsBody.TransformToAncestor(dialog).TransformBounds(new Rect(0, 0, 100, 100)).Width / 100;
            if (right.Left - left.Right < 31.5) wrong.Add($"{where}: the columns are {right.Left - left.Right:0.#} apart");
            double ends = At(dialog.SnmpCommunityBox).Bottom, other = At(dialog.DbUpdateButton).Bottom;
            Console.WriteLine($"{where}: the columns end at {ends:0} and {other:0}, Close at {At(dialog.CloseButton).Bottom:0}, {dialog.ActualWidth / size:0} by {dialog.ActualHeight / size:0}.");
            // Close is the end of the second column, with no more than a row of 30 left free above it.
            double last = At(dialog.CloseButton).Bottom, free = At(dialog.CloseButton).Top - other;
            if (even && (Math.Abs(ends - last) > 30 || free > 30)) wrong.Add($"{where}: the columns end {Math.Abs(ends - last):0} apart, with {free:0} free above Close");
            foreach (var (column, box) in new[] { (dialog.SettingsLeft as FrameworkElement, left), (dialog.SettingsRight, right) })
            {
                foreach (var part in AppDoors.Descendants(column).OfType<Control>().Where(c => c.IsVisible && c is Button or TextBox or CheckBox))
                    if (At(part) is var at && (at.Left < box.Left - 5 || at.Right > box.Right + 0.6 || at.Bottom > box.Bottom + 0.6)) wrong.Add($"{where}: {part.Name} leaves its column");
                foreach (var text in AppDoors.Descendants(column).OfType<TextBlock>().Where(t => t.IsVisible && t.Text.Length > 0 && t.FontFamily.Source.IndexOf("MDL2", StringComparison.Ordinal) < 0))
                {
                    var whole = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight, TextWrapping = text.TextWrapping, FlowDirection = text.FlowDirection, Language = text.Language };
                    System.Windows.Media.TextOptions.SetTextFormattingMode(whole, System.Windows.Media.TextOptions.GetTextFormattingMode(text));
                    whole.Measure(new Size(text.TextWrapping == TextWrapping.Wrap ? text.ActualWidth + 0.5 : double.PositiveInfinity, double.PositiveInfinity));
                    // A text too wide for its button keeps its size and is clipped.
                    bool clipped = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(text) != null;
                    if (clipped || whole.DesiredSize.Height >text.ActualHeight + 0.6 || whole.DesiredSize.Width > text.ActualWidth + 0.6) wrong.Add($"{where}: \"{text.Text}\" is cut off");
                    bool label = text != dialog.DbInfoBlock && text != dialog.DbStatusBlock && text.Text != (string)dialog.FindResource("Str_Settings_SnmpCommunityHint");
                    whole.TextWrapping = TextWrapping.NoWrap;
                    whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    if (label && text.ActualHeight > whole.DesiredSize.Height * 2 + 0.6) wrong.Add($"{where}: \"{text.Text}\" takes more than two lines");
                }
            }
        }

        foreach (var theme in new[] { Theme.SE98, Theme.Dark })
        {
            AppDoors.Theme(window, theme);
            foreach (double size in new[] { 1.25, 1 })
            {
                AppDoors.AppSize(window, size);
                foreach (var locale in theme == Theme.Dark && size == 1 ? Enum.GetValues(typeof(Locale)).Cast<Locale>() : [Locale.EnUS])
                {
                    AppDoors.Language(window, locale);
                    RealAppHost.Pump(150);
                    Open(dialog =>
                    {
                        Columns(dialog, $"{theme}, {locale}, {size * 100:0}%", locale == Locale.EnUS);
                        if (shots is { Length: > 0 }) RealAppHost.Save(RealAppHost.Capture(dialog), shots, $"settings-{theme}-{locale}-{size * 100:0}");
                    });
                }
                AppDoors.Language(window, Locale.EnUS);
            }
        }

        string[] order = ["ShowShortcutsBox", "CloseToTrayBox", "AnimationsBox", "SnmpCommunityBox", "StartupUpdateCheckBox", "WhatsNewBox", "DbUpdateButton", "CloseButton"];
        Open(dialog =>
        {
            dialog.ShowShortcutsBox.Focus();
            var stops = new List<string>();
            for (int i = 0; i < order.Length; i++)
            {
                stops.Add((Keyboard.FocusedElement as FrameworkElement)?.Name ?? "nothing");
                (Keyboard.FocusedElement as UIElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            }
            if (!stops.SequenceEqual(order)) wrong.Add("Tab goes " + string.Join(", ", stops));
        });
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: App Settings' columns are even and 32 apart, and everything stays whole in its own column in every language.");
    }
}
