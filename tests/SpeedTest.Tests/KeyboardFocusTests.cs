using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation.Peers;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using KillerScan.Controls;
using KillerScan.Shell;
using KillerScan.Engine;

internal static class KeyboardFocusTests
{
    private static int _checks;
    internal static void Run()
    {
        KillerFamily.Accessibility.AccessibleControls.Initialize();
        var bare = new Button { Content = "Settings", Style = (Style)Application.Current.FindResource("BareButton") };
        var custom = new Style(typeof(Control));
        var deliberate = new Button { Content = "Custom", FocusVisualStyle = custom };
        var link = new Hyperlink(new Run("Steve the Killer"));
        var panel = new StackPanel();
        panel.Children.Add(bare);
        panel.Children.Add(deliberate);
        panel.Children.Add(new TextBlock(link));
        var window = new Window
        {
            Content = panel, Width = 500, Height = 300, Left = -20000, Top = -20000,
            ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None
        };
        window.Show();
        try
        {
            Pump();
            Require(HasFamilyRing(bare.FocusVisualStyle), "A normal BareButton uses the themed family ring instead of the WPF default black cue.");
            Require(ReferenceEquals(deliberate.FocusVisualStyle, custom), "A deliberate custom focus visual is preserved.");
            link.Focus();
            Pump();
            Require(HasFamilyRing(link.FocusVisualStyle), "A visible hyperlink receives the family keyboard focus ring.");
            var tab = new ViewTab(() => { }, () => false) { Focusable = true };
            Require(HasFamilyRing(tab.FocusVisualStyle), "An inactive view tab has the family focus ring independently of selection.");
            using var workspace = new ScanWorkspace("192.0.2.0/24", false);
            var first = new NetworkDevice { IpAddress = "192.0.2.10" };
            var second = new NetworkDevice { IpAddress = "192.0.2.11" };
            workspace.LoadSnapshot("192.0.2.0/24", [first, second]);
            window.Content = workspace;
            Pump();
            var grid = (DataGrid)workspace.FindName("ResultsGrid");
            Require(grid.Focus(), "The device table accepts keyboard entry.");
            Pump();
            Require(Keyboard.FocusedElement is DataGridCell, "Entering the populated device table focuses a native cell instead of an empty container stop.");
            var cell = (DataGridCell)Keyboard.FocusedElement;
            var peer = UIElementAutomationPeer.CreatePeerForElement(cell)!;
            Require(peer.GetName() == "192.0.2.10", "The focused first cell announces its IP address through UI Automation.");
            Require(grid.SelectedItems.Contains(first), "The entry row is selected so table entry has visible feedback.");
            cell.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(cell), 0, Key.Down)
            { RoutedEvent = Keyboard.KeyDownEvent });
            Pump();
            Require(ReferenceEquals(grid.CurrentItem, second), "The standard DataGrid Down key moves to the next row.");
            var gridPeer = UIElementAutomationPeer.CreatePeerForElement(grid)!;
            Require(gridPeer.GetName() == (string)Application.Current.FindResource("Str_View_Devices") &&
                !string.IsNullOrWhiteSpace(gridPeer.GetHelpText()), "The table has a localized UI Automation name and keyboard help.");
            cell = (DataGridCell)Keyboard.FocusedElement;
            cell.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(cell), 0, Key.Tab)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Pump();
            Require(!grid.IsKeyboardFocusWithin, "Tab leaves the table in one step.");
            grid.Focus();
            Pump();
            Require(ReferenceEquals(grid.CurrentItem, second), "Reentering the table keeps the current device.");
            var services = (DataGrid)workspace.FindName("ServicesGrid");
            var servicesPeer = UIElementAutomationPeer.CreatePeerForElement(services)!;
            Require(servicesPeer.GetName() == (string)Application.Current.FindResource("Str_Services_Title") &&
                !string.IsNullOrWhiteSpace(servicesPeer.GetHelpText()), "The Services table also has a localized UI Automation name and keyboard help.");
            workspace.LoadSnapshot("192.0.2.0/24", []);
            grid.Focus();
            Pump();
            Require(grid.IsKeyboardFocused && HasFamilyRing(grid.FocusVisualStyle), "An empty table takes the keyboard and keeps a ring for high contrast.");
            Require(DrawsRing(window, cell.FocusVisualStyle), "The table cell with the keyboard has a ring around it.");
            Require(SystemParameters.HighContrast || !DrawsRing(window, grid.FocusVisualStyle), "No ring is drawn around a whole table.");
        }
        finally { window.Close(); }
        CheckTitleBarDrags();
        CheckInputDialogKeys();
        Console.WriteLine($"PASS: button, hyperlink and tab focus styles, table entry and native navigation ({_checks} checks).");
    }

    /// <summary>
    /// A title-bar press that arrives with the button already up makes DragMove throw, and the app has
    /// no unhandled-exception handler. An unshown window never reaches that throw, so this checks the
    /// source shape: every dialog's DragMove call sits inside a try that swallows InvalidOperationException.
    /// </summary>
    private static void CheckTitleBarDrags()
    {
        foreach (string name in new[] { "ConfirmDialog", "InputDialog", "HistorySettingsDialog", "TerminalFontDialog", "AppSettingsDialog" })
        {
            string source = System.IO.File.ReadAllText(System.IO.Path.Combine(TestRepository.Find().FullName, "Controls", name + ".xaml.cs"));
            int calls = 0;
            for (int at = source.IndexOf("DragMove()", StringComparison.Ordinal); at >= 0; at = source.IndexOf("DragMove()", at + 1, StringComparison.Ordinal))
            {
                calls++;
                string before = source.Substring(Math.Max(0, at - 12), Math.Min(12, at));
                string after = source.Substring(at, Math.Min(200, source.Length - at));
                Require(before.Contains("try {") && after.Contains("catch (System.InvalidOperationException)") || before.Contains("try {") && after.Contains("catch (InvalidOperationException)"),
                    name + " guards DragMove against a title-bar press with the button already up.");
            }
            Require(calls > 0, name + " still drags from its title bar.");
        }
    }
    /// <summary>Escape cancels and Enter confirms from the buttons too, while the notes box keeps Enter as a new line.</summary>
    private static void CheckInputDialogKeys()
    {
        var dialog = new InputDialog("Heading", "Detail", "Label", "value", "OK", "Cancel");
        var notes = (TextBox)dialog.FindName("NotesBox");
        Require(((Button)dialog.FindName("CancelButton")).IsCancel, "Escape cancels the input dialog from any control, not only the name box.");
        Require(((Button)dialog.FindName("OkButton")).IsDefault && notes.AcceptsReturn,
            "Enter confirms the input dialog, and the notes box still takes Enter as a new line.");
    }
    private static bool HasFamilyRing(Style? style)
    {
        if (style == null) return false;
        var visual = new Control { Style = style };
        visual.ApplyTemplate();
        return VisualTreeHelper.GetChildrenCount(visual) > 0 &&
            VisualTreeHelper.GetChild(visual, 0).GetType().FullName == "KillerFamily.Accessibility.FocusRing";
    }

    /// <summary>Whether a focus style puts anything on the screen, which its template alone doesn't tell. The ring picks its
    /// color when it loads, so it has to be in a shown window.</summary>
    private static bool DrawsRing(Window window, Style? style)
    {
        if (style == null) return false;
        var visual = new Control { Style = style, Width = 60, Height = 40, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        window.Content = visual;
        Pump();
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(60, 40, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        var pixels = new byte[60 * 40 * 4];
        picture.CopyPixels(pixels, 60 * 4, 0);
        return Array.Exists(pixels, value => value != 0);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static void Require(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(message);
    }
}
