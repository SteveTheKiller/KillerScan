using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The tabs make up their mind at every width. A window narrowed and widened again pixel by pixel over the width where the tabs
/// just fit the title bar moves them once each way. Tabs that go up, lose the room for it and come down again do so without end,
/// and the window freezes.
/// </summary>
internal static class TabsSettleTests
{
    private const int Around = 20;

    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        int widths = 0, moves = 0;
        var band = (FrameworkElement)Field("_viewTabBand").GetValue(window);
        // Where the tabs are is only known from who holds them, and each change of that loads them again.
        band.Loaded += (_, _) =>
        {
            // A strip that never settles would hang the test as it hangs the app, so it is let go here.
            if (++moves > 20) Field("_tabsInTitleSetting").SetValue(window, false);
        };
        bool Up() => ReferenceEquals(band.Parent, window.FindName("TitleBarGrid"));

        window.WindowState = WindowState.Normal;
        window.Left = window.Top = 0;
        window.Height = 560;
        // A new account has its tabs at the bottom.
        AppDoors.Key(window, Key.Up, ModifierKeys.Alt | ModifierKeys.Shift);
        foreach (var theme in new[] { Theme.Dark, Theme.SE98 })
        {
            AppDoors.Theme(window, theme);
            foreach (var (display, size) in new[] { (1.0, 1.0), (1.0, 1.25), (1.0, 1.5), (1.25, 1.0), (1.5, 1.0) })
            {
                Display(window, display);
                AppDoors.AppSize(window, size);
                foreach (var (view, key) in new[] { ("Devices", Key.F6), ("Keep Alive", Key.F11) })
                {
                    AppDoors.Key(window, key);
                    string at = $"{theme}, {view}, {display * 100:0}% display, {size * 100:0}% app size";
                    // The narrowest width with the tabs in the title bar, roughly.
                    int edge = (int)(1600 * size * display);
                    To(edge);
                    if (!Up()) { wrong.Add($"{at}: the tabs aren't in the title bar at {edge} pixels."); continue; }
                    while (Up() && edge > window.MinWidth * display) To(edge -= 20);
                    if (Up()) { wrong.Add($"{at}: the tabs never leave the title bar."); continue; }
                    To(edge + Around);
                    if (!Up()) { wrong.Add($"{at}: the tabs aren't back in the title bar {Around} pixels above {edge}."); continue; }
                    string down = Sweep(edge + Around, edge - Around), up = Sweep(edge - Around, edge + Around);
                    Console.WriteLine($"{at}: down {down}, up {up}");

                    string Sweep(int from, int to)
                    {
                        var where = new List<string>();
                        moves = 0;
                        for (int width = from; width != to + Math.Sign(to - from); width += Math.Sign(to - from))
                        {
                            int before = moves;
                            To(width);
                            widths++;
                            if (moves != before) where.Add($"{width}{(moves - before > 1 ? $" ({moves - before} times)" : "")}");
                            if (!(bool)Field("_tabsInTitleSetting").GetValue(window))
                            {
                                Field("_tabsInTitleSetting").SetValue(window, true);
                                break;
                            }
                        }
                        string found = where.Count == 0 ? "never" : "at " + string.Join(", ", where);
                        if (moves != 1 || Up() != to > from) wrong.Add($"{at}, from {from} to {to} pixels: the tabs moved {moves} times, {found}.");
                        return found;
                    }
                }
            }
            Display(window, 1);
            AppDoors.AppSize(window, 1);
        }
        if (wrong.Count > 0) throw new InvalidOperationException($"{wrong.Count} sweeps are wrong:\n  " + string.Join("\n  ", wrong));
        Console.WriteLine($"PASS: the tabs move once each way at every size ({widths} widths).");

        void To(int pixels)
        {
            double scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
            window.Width = pixels / scale;
            RealAppHost.Pump(25);
            if (Math.Abs(window.ActualWidth * scale - pixels) > 0.6) throw new InvalidOperationException($"The window is {window.ActualWidth * scale:0.#} pixels wide, want {pixels}.");
        }
        static FieldInfo Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    }

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, ref RECT lParam);

    // What Windows sends a window that moves to a screen with another scaling.
    private static void Display(Window window, double scale)
    {
        int dpi = (int)(96 * scale);
        if (VisualTreeHelper.GetDpi(window).PixelsPerInchX == dpi) return;
        var handle = new WindowInteropHelper(window).Handle;
        GetWindowRect(handle, out var rect);
        SendMessage(handle, 0x02E0, (IntPtr)(dpi | dpi << 16), ref rect);
        RealAppHost.Pump(300);
        if (Math.Abs(VisualTreeHelper.GetDpi(window).PixelsPerInchX - dpi) > 0.5) throw new InvalidOperationException($"The window didn't take {dpi} dpi.");
    }
}
