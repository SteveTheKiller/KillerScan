using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerFamily.Windowing;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// KillerScan's own dialogs are drawn at the app's size: each opens the way a person opens it at 100, 150 and 250%, is as much
/// larger as the app is, or as large as the screen holds, and keeps its last button in reach.
/// </summary>
internal static class DialogAppSizeTests
{
    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        var doors = new (string Name, Action<MainWindow, Action<Window>> Open)[]
        {
            ("App Settings", (w, look) => AppDoors.Dialog<AppSettingsDialog>(() => AppDoors.Key(w, Key.OemComma, ModifierKeys.Control), look)),
            ("Rename", (w, look) => { OnDevice(w); AppDoors.Dialog<InputDialog>(() => AppDoors.Key(w, Key.F2), look); }),
            ("History settings", (w, look) => { OnDevice(w); AppDoors.Dialog<HistorySettingsDialog>(() => AppDoors.Key(w, Key.R, ModifierKeys.Control | ModifierKeys.Alt), look); }),
            ("Terminal font", TerminalFont),
        };
        foreach (var theme in new[] { Theme.Dark, Theme.SE98 })
        {
            AppDoors.Theme(window, theme);
            var plain = new Dictionary<string, Size>();
            foreach (double size in new[] { 1, 1.5, 2.5, 1 })
            {
                AppDoors.AppSize(window, size);
                foreach (var (name, open) in doors)
                    open(window, dialog =>
                    {
                        RealAppHost.Pump(500);
                        string at = $"{theme}, {name} at {size * 100:0}%";
                        var now = new Size(dialog.ActualWidth, dialog.ActualHeight);
                        double drawn = DialogScale.Drawn(dialog);
                        Save(dialog, $"dialog-{theme}-{name.Replace(' ', '-')}-{size * 100:0}");
                        if (size == 1)
                        {
                            if (drawn != 1) wrong.Add($"{at}: drawn at {drawn:0.###}.");
                            if (plain.TryGetValue(name, out var first) && (Math.Abs(first.Width - now.Width) > 1 || Math.Abs(first.Height - now.Height) > 1))
                                wrong.Add($"{at}: it was {first} before the app was enlarged and is {now} after.");
                            plain[name] = now;
                            return;
                        }
                        var screen = SystemParameters.WorkArea;
                        // Every one of them fits on the test's screen at 150%. At 250% the screen can be what stops it.
                        double holds = Math.Min(screen.Width / plain[name].Width, screen.Height / plain[name].Height);
                        if (drawn < size - .01 && (size < 2 || drawn < holds * .9)) wrong.Add($"{at}: drawn at {drawn:0.###}, and the screen holds {holds:0.##}.");
                        if (Math.Abs(now.Width / plain[name].Width - drawn) > .04 * drawn) wrong.Add($"{at}: {now.Width:0} wide, from {plain[name].Width:0} at 100%.");
                        if (Math.Abs(now.Height / plain[name].Height - drawn) > .06 * drawn) wrong.Add($"{at}: {now.Height:0} high, from {plain[name].Height:0} at 100%.");
                        if (now.Height > screen.Height + 1 || now.Width > screen.Width + 1) wrong.Add($"{at}: {now} is larger than the screen, {screen.Size}.");
                        foreach (var button in AppDoors.Descendants(dialog).OfType<Button>().Where(b => b.IsVisible && b.ActualWidth > 0))
                        {
                            var box = button.TransformToAncestor(dialog).TransformBounds(new Rect(button.RenderSize));
                            if (box.Right > now.Width + 1 || box.Bottom > now.Height + 1 || box.Left < -1 || box.Top < -1)
                                wrong.Add($"{at}: the button {button.Content} at {box} is outside the dialog, {now}.");
                        }
                    });
            }
        }
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, wrong));
        Console.WriteLine("PASS: App Settings, Rename, History settings and Terminal font follow the app size at 150 and 250%, in Dark and 98SE.");
    }

    private static void OnDevice(MainWindow window)
    {
        AppDoors.Tab(window, "scan");
        var grid = AppDoors.Descendants(window).OfType<DataGrid>().First(one => one.Name == "ResultsGrid" && one.IsVisible);
        AppDoors.SelectRow(grid, 0);
        AppDoors.Focus(grid);
    }

    private static void TerminalFont(MainWindow window, Action<Window> look)
    {
        AppDoors.Tab(window, "terminal");
        RealAppHost.Pump(500);
        // What the Font tile on the terminal's card runs. The tile itself starts in the card's drawer, and --trash-polka-surfaces takes it from there.
        var terminal = AppDoors.Descendants(window).OfType<KillerScan.Terminal.TerminalControl>().First(t => t.IsVisible);
        var choose = typeof(KillerScan.Terminal.TerminalControl).GetMethod("ChooseFont", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        AppDoors.Dialog<TerminalFontDialog>(() => choose.Invoke(terminal, null), look);
        AppDoors.Tab(window, "scan");
    }

    private static void Save(Window dialog, string name)
    {
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(RealAppHost.Capture(dialog)));
        using var file = System.IO.File.Create(System.IO.Path.Combine(folder, name + ".png"));
        png.Save(file);
    }
}
