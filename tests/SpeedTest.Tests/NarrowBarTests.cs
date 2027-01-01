using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// What gives way when the window is narrow or the app enlarged: Keep Alive's address box gets narrower, so Start and Stop stay
/// clear of the window's buttons, and the footer drops the link speed before the adapter's name.
/// </summary>
internal static class NarrowBarTests
{
    internal static void Run(MainWindow window)
    {
        string? folder = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is { Length: > 0 } set ? set : null;
        var wrong = new List<string>();
        int seen = 0;
        window.WindowState = WindowState.Normal;
        window.Height = 640;
        AppDoors.Key(window, Key.F11);
        RealAppHost.Pump(800);
        var targets = Named<TextBox>("Targets");
        var stop = Named<Button>("StopButton");
        var buttons = (FrameworkElement)window.FindName("CaptionButtons");
        foreach (var (theme, locale) in new[] { (Theme.Dark, Locale.EnUS), (Theme.SE98, Locale.EnUS), (Theme.Dark, Locale.De) })
        {
            AppDoors.Theme(window, theme);
            AppDoors.Language(window, locale);
            foreach (var (size, width) in new[] { (1.0, 1400.0), (1.0, 1025.0), (1.5, 1025.0), (2.0, 1025.0), (2.0, 2200.0), (1.0, 1400.0) })
            {
                AppDoors.AppSize(window, size);
                window.Width = width;
                RealAppHost.Pump(600);
                string at = $"{theme} {locale} at {size * 100:0}% in {width:0}";
                RealAppHost.Save(RealAppHost.Capture(window), folder, $"keepalive-{theme}-{locale}-{size * 100:0}-{width:0}");
                Check(Edge(stop, true) <= Edge(buttons, false), $"{at}: Stop ends at {Edge(stop, true):0} and the window's buttons start at {Edge(buttons, false):0}, the address box is {targets.ActualWidth:0} wide.");
                Check(targets.ActualWidth >= 40, $"{at}: the address box is only {targets.ActualWidth:0} wide.");
                if (width / size >= 1100) Check(targets.ActualWidth == 280, $"{at}: the address box is {targets.ActualWidth:0} wide with room for 280.");
            }
        }

        AppDoors.Theme(window, Theme.Dark);
        AppDoors.Language(window, Locale.EnUS);
        AppDoors.AppSize(window, 1);
        var adapter = (TextBlock)window.FindName("NetworkFooterAdapter");
        var speed = (TextBlock)window.FindName("NetworkFooterSpeed");
        adapter.Text = "  Intel(R) Ethernet Connection I219-LM";
        speed.Text = "  1 Gbps";
        var states = new List<(double Width, bool Adapter, bool Speed)>();
        for (double width = 1500; width >= window.MinWidth; width -= 10)
        {
            window.Width = width;
            RealAppHost.Pump(60);
            states.Add((width, adapter.IsVisible, speed.IsVisible));
            if (adapter.IsVisible) Check(Edge((FrameworkElement)window.FindName("NetworkFooterGroup"), false) >= window.ActualWidth / 2 - 1, $"At {width:0} the network's detail runs into the left half of the footer.");
        }
        string found = string.Join(", ", states.Select(state => $"{state.Width:0}:{(state.Adapter ? "A" : "-")}{(state.Speed ? "S" : "-")}"));
        Check(states[0].Speed && states[0].Adapter, "A wide footer leaves something out. " + found);
        Check(states.Any(state => state.Adapter && !state.Speed), "The adapter's name never stays when only the speed has no room. " + found);
        Check(!states.Any(state => state.Speed && !state.Adapter), "The speed stands there without its adapter. " + found);

        if (wrong.Count > 0) throw new InvalidOperationException($"{wrong.Count} of {seen} checks failed:\n  " + string.Join("\n  ", wrong));
        Console.WriteLine($"PASS: Keep Alive's address box gives way to its buttons, and the footer's speed to the adapter's name ({seen} checks).");

        void Check(bool ok, string what) { seen++; if (!ok) wrong.Add(what); }
        T Named<T>(string name) where T : FrameworkElement => AppDoors.Descendants(window).OfType<T>().First(part => part.Name == name);
        double Edge(FrameworkElement part, bool right) => part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize)) is var box && right ? box.Right : box.Left;
    }

    /// <summary>
    /// The small word switches in History, on its page and above its list: the one in use says so to a screen reader, and the
    /// keyboard stays on the one that was picked.
    /// </summary>
    internal static void HistoryChoices(MainWindow window)
    {
        string? folder = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is { Length: > 0 } set ? set : null;
        var wrong = new List<string>();
        AppDoors.Key(window, Key.H, ModifierKeys.Control);
        RealAppHost.Pump(500);
        var list = (ListBox)window.FindName("HistoryList");
        list.SelectedItem = list.Items.OfType<ScanHistoryEntry>().First(entry => !entry.IsSpeedTest);
        RealAppHost.Pump(800);
        foreach (var names in new[] { new[] { "HistoryAllViewButton", "HistoryChangesViewButton" }, ["HistoryFilterTests", "HistoryFilterScans", "HistoryFilterAll"] })
            foreach (string name in names)
            {
                var choice = Find(name);
                choice.Focus();
                if (Choice(choice) is not { } item) { wrong.Add(name + " doesn't tell a screen reader whether it is on."); continue; }
                item.Select();
                RealAppHost.Pump(400);
                if (!item.IsSelected) wrong.Add(name + " was picked and doesn't say so.");
                if (names.Count(other => Choice(Find(other))?.IsSelected == true) != 1) wrong.Add($"With {name} picked, not exactly one of {string.Join(", ", names)} says it is on.");
                if (!choice.IsKeyboardFocused) wrong.Add($"{name} lost the keyboard to {Keyboard.FocusedElement}.");
                if (!Equals(choice.Foreground, window.FindResource("PrimaryBrush"))) wrong.Add(name + " is on and not in the accent.");
                RealAppHost.Save(RealAppHost.Capture(window), folder, "choice-" + name);
            }
        if (Find("HistoryChangesGrid") is not DataGrid { IsVisible: true }) wrong.Add("Changes was picked last and its table isn't there.");
        if (wrong.Count > 0) throw new InvalidOperationException(string.Join("\n", wrong));
        Console.WriteLine("PASS: the switches in History keep the keyboard and say which one is on.");

        Control Find(string name) => AppDoors.Descendants(window).OfType<Control>().First(part => part.Name == name);
        static ISelectionItemProvider? Choice(Control part) => UIElementAutomationPeer.CreatePeerForElement(part)?.GetPattern(PatternInterface.SelectionItem) as ISelectionItemProvider;
    }
}
