using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using KillerScan.Services;
using MainWindow = KillerScan.Shell.MainWindow;

// The tabs make up their mind at every width: a window narrowed and widened again pixel by pixel over the width where they just fit
// the title bar moves them once each way. Tabs that go up, lose the room for it and come down again do so without end, and the
// window freezes. The same as tests/SpeedTest.Tests/TabsSettleTests.cs on Windows.
internal static class TabsSettle
{
    private const int Around = 20;

    /// <param name="maximize">Maximizes the window on a screen of each width and restores it, in place of sizing it.</param>
    internal static void Run(bool maximize)
    {
        KillerScan.App.SetSetting("WindowPlacement", "0,0,1700,560,0");
        var window = new MainWindow();
        window.Show();
        Program.Wait(1500);
        var before = ThemeManager.Current;
        // A new account has its tabs at the bottom.
        window.SetTabPlacement(false);
        var band = (Control)Field("_viewTabBand").GetValue(window)!;
        var bar = window.FindControl<Panel>("TitleBarGrid")!;
        int moves = 0;
        band.AttachedToVisualTree += (_, _) =>
        {
            // A strip that never settles would hang the test as it hangs the app, so it is let go here.
            if (++moves > 20) Field("_tabsInTitleSetting").SetValue(window, false);
        };
        bool Up() => ReferenceEquals(band.Parent, bar);

        foreach (var theme in new[] { Theme.Dark, Theme.SE98 })
        {
            ThemeManager.Apply(theme);
            Call("ApplyFlatChrome");
            foreach (var (display, size) in new[] { (1.0, 1.0), (1.0, 1.25), (1.0, 1.5), (1.25, 1.0), (1.5, 1.0) })
            {
                window.SetRenderScaling(display);
                window.ApplyAppScale(size);
                Program.Wait(500);
                foreach (string view in new[] { "Devices", "Keep Alive" })
                {
                    if (maximize && view != "Devices") continue;
                    if (view == "Devices") Call("ShowScanView", "devices"); else Call("Watch_Click", window, new RoutedEventArgs());
                    Program.Wait(500);
                    string what = $"the tabs move once each way ({theme}, {view}, {display * 100:0}% display, {size * 100:0}% app size)";
                    // The narrowest width with the tabs in the title bar, roughly.
                    int edge = (int)(1600 * size * display);
                    To(edge);
                    bool wide = Up();
                    while (Up() && edge > 800 * display) To(edge -= 20);
                    bool narrow = Up();
                    To(edge + Around);
                    if (!wide || narrow || !Up()) { Program.Check(what, false, $"in the title bar: {wide} at the start, {narrow} at {edge} pixels, {Up()} at {edge + Around}"); continue; }
                    if (maximize)
                    {
                        // From a window too narrow for the tabs and from one wide enough.
                        var faults = new List<string>();
                        int small = Maximize(edge, edge - 150, false, faults), large = Maximize(edge, edge + 150, true, faults);
                        if (small != large) faults.Add($"up from {small} or from {large}, by the window it came from");
                        Program.Check("maximized and restored, " + what, faults.Count == 0, string.Join("; ", faults));
                        Console.WriteLine($"     maximized, up from {small}");
                        continue;
                    }
                    var (down, downAt) = Sweep(edge + Around, edge - Around);
                    bool left = !Up();
                    var (up, upAt) = Sweep(edge - Around, edge + Around);
                    Program.Check(what, down == 1 && left && up == 1 && Up(), $"down {down} times at {downAt}, up {up} times at {upAt}");
                    Console.WriteLine($"     down at {downAt}, up at {upAt}");
                }
            }
        }
        // A Keep Alive that still runs makes the window ask before it closes.
        if (Field("_watchWorkspace").GetValue(window) is { } watch) watch.GetType().GetMethod("Stop_Click", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(watch, [watch, new RoutedEventArgs()]);
        window.SetRenderScaling(1);
        window.ApplyAppScale(1);
        ThemeManager.Apply(before);
        window.SetTabPlacement(true);
        Program.Wait(300);
        window.Close();
        Program.Wait(200);

        (int Moves, string Where) Sweep(int from, int to)
        {
            var where = new List<string>();
            moves = 0;
            int step = Math.Sign(to - from);
            for (int width = from; width != to + step; width += step)
            {
                int had = moves;
                To(width);
                if (moves != had) where.Add(width.ToString());
                if ((bool)Field("_tabsInTitleSetting").GetValue(window)!) continue;
                Field("_tabsInTitleSetting").SetValue(window, true);
                break;
            }
            return (moves, where.Count == 0 ? "no width" : string.Join(", ", where));
        }
        // The narrowest screen that has the tabs in the title bar of a maximized window. The desktop gives a window its state and
        // its size, one after the other, and there is no desktop here, so the test does.
        int Maximize(int edge, int normal, bool upWhenNormal, List<string> faults)
        {
            To(normal);
            var states = new List<(int Width, bool Up)>();
            for (int width = edge - 2 * Around; width <= edge + 3 * Around; width++)
            {
                states.Add((width, Change(WindowState.Maximized, width)));
                if (Change(WindowState.Normal, normal) != upWhenNormal) faults.Add($"restored from {width}, the tabs are {(upWhenNormal ? "down" : "up")}");
            }
            int first = states.FindIndex(state => state.Up);
            if (first <= 0 || states.Skip(first).Any(state => !state.Up)) faults.Add($"from {normal} they don't change places once over the widths: {string.Concat(states.Select(state => state.Up ? "1" : "0"))}");
            return first < 0 ? 0 : states[first].Width;

            bool Change(WindowState to, int width)
            {
                moves = 0;
                window.WindowState = to;
                To(width);
                if (window.WindowState != to) throw new InvalidOperationException($"The window is {window.WindowState}, want {to}.");
                if (moves > 1) faults.Add($"{to} at {width}, they moved {moves} times");
                Field("_tabsInTitleSetting").SetValue(window, true);
                return Up();
            }
        }
        void To(int pixels)
        {
            window.Width = pixels / window.RenderScaling;
            Program.Wait(25);
            if (Math.Abs(window.Bounds.Width * window.RenderScaling - pixels) > 1) throw new InvalidOperationException($"The window is {window.Bounds.Width * window.RenderScaling} pixels wide, want {pixels}.");
        }
        void Call(string name, params object?[] with) => typeof(MainWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, with);
        static FieldInfo Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    }
}
