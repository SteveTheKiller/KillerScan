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
/// and the window freezes. The same goes for a window that is maximized on a screen of each of those widths and restored again.
/// </summary>
internal static class TabsSettleTests
{
    private const int Around = 20;

    internal static void Run(MainWindow window) => Run(window, maximize: false);
    internal static void Maximized(MainWindow window) => Run(window, maximize: true);

    private static void Run(MainWindow window, bool maximize)
    {
        var wrong = new List<string>();
        int widths = 0, moves = 0, screen = 0;
        // The newest hook is asked first, so a maximized window gets the width the test wants in place of the screen's.
        HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)!.AddHook((IntPtr _, int message, IntPtr _, IntPtr at, ref bool handled) =>
        {
            if (message != 0x0024 || screen == 0) return IntPtr.Zero;
            // MINMAXINFO: a reserved point, then the maximized size, its place, and the smallest and the largest size.
            int[] numbers = [0, 0, screen, 900, 0, 0, 200, 200, 4000, 4000];
            Marshal.Copy(numbers, 0, at, numbers.Length);
            handled = true;
            return IntPtr.Zero;
        });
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
                    if (maximize && key != Key.F6) continue;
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
                    if (maximize)
                    {
                        // From a window too narrow for the tabs and from one wide enough.
                        int narrow = Maximize(edge - 150, false), wide = Maximize(edge + 150, true);
                        Console.WriteLine($"{at}: maximized, the tabs are in the title bar from {narrow} pixels on, and from {wide} out of a wide window");
                        if (narrow != wide) wrong.Add($"{at}: the same maximized width has its tabs up or not, by the window it came from ({narrow} and {wide}).");
                        continue;
                    }
                    string down = Sweep(edge + Around, edge - Around), up = Sweep(edge - Around, edge + Around);
                    Console.WriteLine($"{at}: down {down}, up {up}");

                    // The narrowest screen that has the tabs in the title bar of a maximized window.
                    int Maximize(int normal, bool upWhenNormal)
                    {
                        To(normal);
                        var states = new List<(int Width, bool Up)>();
                        for (int width = edge - 2 * Around; width <= edge + 3 * Around; width++)
                        {
                            screen = width;
                            states.Add((width, Change(WindowState.Maximized, width, null)));
                            screen = 0;
                            Change(WindowState.Normal, normal, upWhenNormal);
                            widths++;
                        }
                        int first = states.FindIndex(state => state.Up);
                        if (first <= 0 || states.Skip(first).Any(state => !state.Up)) wrong.Add($"{at}, maximized from {normal}: the tabs don't change places once over the widths: {string.Concat(states.Select(state => state.Up ? "1" : "0"))}.");
                        return first < 0 ? 0 : states[first].Width;
                    }

                    bool Change(WindowState to, int width, bool? want)
                    {
                        moves = 0;
                        window.WindowState = to;
                        RealAppHost.Pump(40);
                        double is_ = window.ActualWidth * VisualTreeHelper.GetDpi(window).DpiScaleX;
                        if (window.WindowState != to || Math.Abs(is_ - width) > 1) throw new InvalidOperationException($"{at}: the window is {window.WindowState} and {is_:0.#} pixels wide, want {to} and {width}.");
                        if (moves > 1 || want is { } there && Up() != there) wrong.Add($"{at}, {to} at {width}: the tabs moved {moves} times and are {(Up() ? "up" : "down")}.");
                        Field("_tabsInTitleSetting").SetValue(window, true);
                        return Up();
                    }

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
