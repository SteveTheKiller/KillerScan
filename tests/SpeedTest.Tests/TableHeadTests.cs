using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The headings of the tables on Devices, Services and History: a piece of paper for each column with its words over the text below, the
/// tabs on top joined to the pane behind them, and in 98SE the header it had. Sorting and resizing work as before.
/// </summary>
internal static class TableHeadTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Wrong = [];
    private static void Check(bool right, string what) { if (!right) Wrong.Add(what); }

    internal static void Run(MainWindow window)
    {
        window.WindowState = WindowState.Normal; window.Width = 1400; window.Height = 700;
        var scan = (ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", Any)!.GetValue(window)!;
        var devices = (DataGrid)scan.FindName("ResultsGrid");
        var services = (DataGrid)scan.FindName("ServicesGrid");
        devices.Columns.Single(c => c.SortMemberPath == "ColUser").Visibility = Visibility.Visible;
        foreach (Theme theme in new[] { Theme.Dark, Theme.Light, Theme.TrashPolka, Theme.SE98 })
            foreach (double size in new[] { 1, 1.25 })
            {
                AppDoors.Theme(window, theme);
                AppDoors.AppSize(window, size);
                string where = $"{theme} at {size * 100:0}%";
                AppDoors.Tab(window, "scan");
                Heads(window, devices, theme, where + ", Devices");
                Join(window, theme, where + ", Devices");
                AppDoors.Tab(window, "services");
                Heads(window, services, theme, where + ", Services");
                Join(window, theme, where + ", Services");
                OpenHistory(window);
                Heads(window, AppDoors.Descendants(window).OfType<DataGrid>().First(g => g.IsVisible), theme, where + ", History");
            }
        AppDoors.AppSize(window, 1);
        AppDoors.Theme(window, Theme.Dark);
        // From right to left the words start at the other side.
        AppDoors.Language(window, Locale.Ar);
        AppDoors.Tab(window, "scan");
        Heads(window, devices, Theme.Dark, "Arabic, Devices");
        AppDoors.Language(window, Locale.EnUS);
        Works(window, devices);
        if (Wrong.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, Wrong));
        Console.WriteLine("PASS: each heading is a piece of paper with its words over its column, the open tab joins the pane, 98SE has its header, and sorting and resizing work.");
    }

    private static void OpenHistory(MainWindow window)
    {
        AppDoors.Tab(window, "scan");
        if (window.FindName("HistoryList") is not ListBox { IsVisible: true }) AppDoors.Key(window, Key.H, ModifierKeys.Control);
        RealAppHost.Pump(500);
        var list = (ListBox)window.FindName("HistoryList");
        list.SelectedItem = null;
        AppDoors.SelectRow(list, list.Items.OfType<ScanHistoryEntry>().TakeWhile(entry => entry.IsSpeedTest).Count());
        RealAppHost.Pump(600);
    }

    private static List<DataGridColumnHeader> HeadersOf(DataGrid grid) =>
        [.. AppDoors.Descendants(grid).OfType<DataGridColumnHeader>().Where(h => h.IsVisible && h.Column != null)];

    private static void Heads(MainWindow window, DataGrid grid, Theme theme, string where)
    {
        RealAppHost.Pump(300);
        bool cut = theme != Theme.SE98;
        var heads = HeadersOf(grid);
        Check(heads.Count > 1, $"{where}: the table shows {heads.Count} headings.");
        foreach (var head in heads)
        {
            string name = $"{where}, {head.Column.Header}";
            Check(head.ActualHeight == (cut ? 29 : 28), $"{name}: the heading is {head.ActualHeight} high.");
            var face = AppDoors.Descendants(head).OfType<CutFace>().FirstOrDefault();
            Check(face != null && face.IsCut == cut, $"{name}: the heading is {(face == null ? "no piece at all" : face.IsCut ? "cut" : "not cut")}.");
            Check(Equals(head.Foreground, window.FindResource(!cut ? "MutedTextBrush" : theme == Theme.Light ? "TextBrush" : "SecondaryTextBrush")), $"{name}: its words are {head.Foreground}.");
            if (!cut) continue;
            // The first row's text starts where the heading's words start.
            var item = grid.Items[0];
            grid.ScrollIntoView(item);
            var content = head.Column.GetCellContent(item);
            var text = content as TextBlock ?? AppDoors.Descendants(content).OfType<TextBlock>().First();
            var words = AppDoors.Descendants(head).OfType<TextBlock>().First(t => t.Text == (string)head.Column.Header);
            double At(FrameworkElement part)
            {
                Rect box = part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
                return window.FlowDirection == FlowDirection.RightToLeft || content.FlowDirection != FlowDirection.LeftToRight ? box.Right : box.Left;
            }
            Check(Math.Abs(At(words) - At(text)) < 0.6, $"{name}: its words start at {At(words):0.0} and the text below at {At(text):0.0}.");
        }
    }

    // With the tabs on top the open tab and what is under it are one color, right up to the first piece.
    private static void Join(MainWindow window, Theme theme, string where)
    {
        if (theme == Theme.SE98) return;
        window.SetTabPlacement(false);
        RealAppHost.Pump(500);
        var tab = (ViewTab)((System.Collections.IDictionary)typeof(MainWindow).GetField("_viewTabs", Any)!.GetValue(window)!)[where.EndsWith("Devices") ? "scan" : "services"]!;
        var picture = RealAppHost.Capture(window);
        double pixels = picture.PixelWidth / window.ActualWidth;
        Rect at = tab.TransformToAncestor(window).TransformBounds(new Rect(tab.RenderSize));
        var pane = (FrameworkElement)window.FindName("DevicesPane");
        double top = pane.TransformToAncestor(window).Transform(new Point()).Y;
        // Between the stroke's end and the foot, and in the gap over the pieces.
        double Luma(double from, double to)
        {
            int left = (int)((at.Left + 24) * pixels), wide = (int)((at.Width - 48) * pixels), y = (int)Math.Round(from * pixels), high = Math.Max(1, (int)Math.Round(to * pixels) - y);
            var all = new byte[wide * 4 * high];
            picture.CopyPixels(new Int32Rect(left, y, wide, high), all, wide * 4, 0);
            double sum = 0;
            for (int i = 0; i < all.Length; i += 4) sum += 0.0722 * all[i] + 0.7152 * all[i + 1] + 0.2126 * all[i + 2];
            return sum / (all.Length / 4);
        }
        double foot = Math.Max(top, at.Bottom);
        double inTab = Luma(foot - 2, foot - 1), under = Luma(foot, foot + 1);
        Console.WriteLine($"{where}: the tab's foot is {inTab:0.0} and the pane under it {under:0.0}.");
        Check(Math.Abs(inTab - under) < 4, $"{where}: a seam, the open tab's foot is {inTab:0.0} and what is under it {under:0.0}.");
        RealAppHost.Save(picture, Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS"), "heads-top-" + where.Replace(", ", "-").Replace(" ", "-").Replace("%", ""));
        window.SetTabPlacement(true);
        RealAppHost.Pump(300);
    }

    private static void Works(MainWindow window, DataGrid grid)
    {
        RealAppHost.Pump(300);
        var head = HeadersOf(grid).First(h => h.Column.SortMemberPath == "IpSortKey");
        var arrow = AppDoors.Descendants(head).OfType<TextBlock>().Single(t => t.Name == "sortGlyph");
        void Press() { typeof(ButtonBase).GetMethod("OnClick", Any)!.Invoke(head, null); RealAppHost.Pump(300); }
        Press();
        var first = head.SortDirection;
        Check(first != null && arrow.IsVisible, $"A press on IP Address sorts ({first}) and shows its arrow ({arrow.IsVisible}).");
        Press();
        Check(head.SortDirection != null && head.SortDirection != first, "A second press turns the order around.");
        double before = head.ActualWidth;
        var grip = AppDoors.Descendants(head).OfType<Thumb>().Single(t => t.Name == "PART_RightHeaderGripper");
        grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
        grip.RaiseEvent(new DragDeltaEventArgs(30, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        grip.RaiseEvent(new DragCompletedEventArgs(30, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
        RealAppHost.Pump(300);
        Check(Math.Abs(head.ActualWidth - before - 30) < 1, $"Dragging a heading's edge by 30 made it {head.ActualWidth - before:0.0} wider.");
        var past = AppDoors.Descendants(grid).OfType<DataGridColumnHeader>().FirstOrDefault(h => h.Column == null);
        Check(past == null || past.ActualHeight == head.ActualHeight, "The strip past the last column is as high as the headings.");
    }
}
