using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Engine.SpeedTest;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// Speed tests in the real window's History: the row among the scans, the switch over the list, the page with the figures, the
/// line after a test, and a test another program saves while the window is open. Set KS_SURFACE_SHOTS to keep pictures.
/// </summary>
internal static class SpeedHistoryUiTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Run()
    {
        if (string.Equals(RealAppHost.DesktopName(), "Default", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This opens a real window: run it through tests\\Invoke-HiddenDesktop.ps1.");
        string root = Path.Combine(Path.GetTempPath(), "KillerScan-speed-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        // The window starts on the demo network, so it reads nothing of this computer's, and moves to its own empty data then.
        DemoData.Enabled = true;
        var window = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0, Width = 1000, Height = 600, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.Show();
            Pump(700);
            var scan = (ScanWorkspace)Field(window, "_scanWorkspace")!;
            int seed = Enumerable.Range(1, 900).First(s => DemoData.Generate(new Random(s)).Devices.Count is >= 12 and <= 20);
            scan.GetType().GetField("_demoRng", Any)!.SetValue(scan, new Random(seed));
            Call(scan, "GenerateDemoScan");
            Pump(400);
            var demo = DemoData.Current!;
            var past = DemoData.History(demo);
            DemoData.Enabled = false;
            scan.GetType().GetField("DemoMode", Any)?.SetValue(scan, false);
            LocationService.Root = root;
            LocationService.Load(PlaceNames.First);
            var home = LocationService.Get(LocationService.Items.Single());
            home.History.Adopt(past.Take(5).ToList());
            Call(scan, "EnterLocation", home);
            Pump(200);

            // A finished test goes to the Place in use and says so.
            var newest = Result(412.3, 38.6);
            string line = window.KeepSpeedTest(newest);
            Require(line == "Saved to History in My network." && home.SpeedTests.Tests.Count == 1, "The line after a test says where it went: " + line);
            home.SpeedTests.Add(DemoData.SpeedTests()[1], home.History.Retention, out _);
            home.SpeedTests.Add(DemoData.SpeedTests()[2], home.History.Retention, out _);

            Call(window, "ShowSidebarSection", "history");
            Pump(500);
            var list = (ListBox)window.FindName("HistoryList");
            List<ScanHistoryEntry> Rows() => list.Items.Cast<ScanHistoryEntry>().ToList();
            Require(Rows().Count == 8 && Rows().Count(row => row.IsSpeedTest) == 3 && Rows().SequenceEqual(Rows().OrderByDescending(row => row.ScannedAt)),
                "History lists the scans and the speed tests together, newest first.");
            var rows = Descendants(list).OfType<ListBoxItem>().Where(row => row.DataContext is ScanHistoryEntry).ToList();
            foreach (var row in rows)
            {
                bool test = ((ScanHistoryEntry)row.DataContext).IsSpeedTest;
                var glyph = Descendants(row).OfType<KillerFamily.Accessibility.Glyph>().Single();
                Require(glyph.Text == (test ? "\uE9D2" : "\uE968"), "Each row shows what it is.");
                var figures = Descendants(row).OfType<TextBlock>().Single(text => text.Inlines.OfType<System.Windows.Documents.Run>().Any(run => run.Text == "\uE74B"));
                Require(figures.IsVisible == test, "Only a speed test has the two speeds under its date.");
            }

            // The switch over the list.
            Button Filter(string name) => (Button)window.FindName("HistoryFilter" + name);
            foreach (var (name, scans, tests) in new[] { ("Scans", 5, 0), ("Tests", 0, 3), ("All", 5, 3) })
            {
                Filter(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump(200);
                Require(Rows().Count(row => !row.IsSpeedTest) == scans && Rows().Count(row => row.IsSpeedTest) == tests && !Filter(name).IsEnabled
                    && new[] { "All", "Scans", "Tests" }.Count(other => Filter(other).IsEnabled) == 2, "The switch shows " + name + ".");
            }

            // The page.
            void Select(int index) { list.SelectedIndex = index; Pump(300); Call(window, "ShowHistoryEntry"); Pump(300); }
            Select(Rows().FindIndex(row => row.IsSpeedTest));
            var page = (HistoryWorkspace)Field(window, "_historyWorkspace")!;
            var grid = (DataGrid)page.FindName("HistorySpeedGrid");
            FrameworkElement View(string name) => (FrameworkElement)page.FindName(name);
            string Figure(string name) => grid.Items.Cast<HistoryFigureRow>().Single(row => row.Measurement == name).Result;
            Require(grid.IsVisible && View("HistoryChangesGrid").Visibility == Visibility.Collapsed && View("HistoryAllGrid").Visibility == Visibility.Collapsed
                && View("HistoryChangesViewButton").Visibility == Visibility.Collapsed && View("HistoryAllViewButton").Visibility == Visibility.Collapsed,
                "A speed test shows its one table, with nothing to switch.");
            Require(Figure("Download") == 412.3.ToString("N1") + " Mbps" && Figure("Jitter").EndsWith(" ms") && Figure("Connections, download / upload") == "8 / 4"
                && Figure("Server") == "speed.killerscan.net" && Figure("Measured by") == AppInfo.DisplayName, "The table has the test's figures.");
            Require(page.VisibleDevices().Count == 0, "A speed test never becomes a device report.");
            page.HandleShortcut(System.Windows.Input.Key.H, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift);
            Require(grid.IsVisible, "The view shortcut leaves a speed test as it is.");
            var card = new ContextMenu();
            page.PrepareHistoryCard(grid.ContextMenu, null);
            list.ContextMenu.StaysOpen = true;
            window.PrepareHistoryRunCard((ScanHistoryEntry)list.SelectedItem);
            // A scan right after it has its tables back.
            Select(Rows().FindIndex(row => !row.IsSpeedTest));
            Require(!grid.IsVisible && (View("HistoryChangesGrid").IsVisible || View("HistoryAllGrid").IsVisible) && View("HistoryAllViewButton").IsVisible, "A scan shows its own tables again.");

            // Rename and Delete act on the test, not on a scan.
            var last = Rows().Last(row => row.IsSpeedTest);
            Require(HistoryRuns.Rename(home.History, last, "Bad evening") && home.SpeedTests.Tests.Any(test => test.Name == "Bad evening"), "A speed test can be renamed.");
            Require(HistoryRuns.Delete(home.History, last) && home.SpeedTests.Tests.Count == 2 && home.History.Entries.Count == 5, "Deleting it leaves the scans alone.");

            // Another program saves one while the window is open.
            var other = new LocationCatalog(root);
            other.Load(PlaceNames.First);
            other.Open(home.Info!).SpeedTests.Add(new SavedSpeedTest { StartedAt = DateTimeOffset.Now, Endpoint = "https://speed.cloudflare.com/", DownloadMbps = 91.4, Source = "KillerMCP" },
                home.History.Retention, out _);
            window.RereadHistory();
            Require(Rows()[0].DownText == 91.4.ToString("N1") && Rows()[0].UpText == "- Mbps", "A test saved from outside shows up by itself.");
            home.SpeedTests.Remove(Rows()[0].Speed!);

            var wrong = new List<string>();
            void Expect(bool ok, string what) { if (!ok) wrong.Add(what); }

            // The switch from the keyboard: the button that was pressed can't keep the focus, so the list it filtered gets it.
            AppDoors.Focus(Filter("Scans"));
            AppDoors.Click(Filter("Scans"));
            Expect(!Filter("Scans").IsEnabled && list.IsKeyboardFocusWithin, "After a choice from the keyboard the list has the focus, not " + System.Windows.Input.Keyboard.FocusedElement + ".");
            SetFilter("All");
            void SetFilter(string name) { Filter(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(200); }

            // A run's card is open while another program saves or deletes one. The card still means its own run.
            void OpenRunCard(ScanHistoryEntry run)
            {
                list.SelectedItem = run;
                Pump(200);
                window.PrepareHistoryRunCard(run);
                list.ContextMenu.PlacementTarget = list;
                list.ContextMenu.IsOpen = true;
                Pump(400);
            }
            var oldest = Rows().Last(row => !row.IsSpeedTest);
            OpenRunCard(oldest);
            var outside = other.Open(home.Info!);
            outside.History.Record("198.51.100.0/24", [new NetworkDevice { IpAddress = "198.51.100.7", MacAddress = "00:00:5E:00:53:07" }]);
            window.RereadHistory();
            Require(Rows().Count(row => !row.IsSpeedTest) == 6, "The scan from outside is in the list.");
            try { AppDoors.Dialog<FileDialog>(() => AppDoors.Click(AppDoors.CardTiles(list.ContextMenu).Single(tile => tile.Tile.Id == "Csv").Button), _ => { }); }
            catch (InvalidOperationException ex) { wrong.Add("Export on an open card, after the list was read again: " + ex.Message); }
            Expect(((ScanHistoryEntry)list.SelectedItem).IsSameRun(oldest), "The export is of the card's run.");

            oldest = Rows().Last(row => !row.IsSpeedTest);
            OpenRunCard(oldest);
            Require(outside.History.Remove(oldest), "Another program deletes the card's run.");
            window.RereadHistory();
            AppDoors.Click(Descendants(list.ContextMenu).OfType<Button>().Single(button => System.Windows.Automation.AutomationProperties.GetName(button) == LocaleManager.Loc("Str_History_DeleteScan")));
            Expect(home.History.Entries.Count == 5, $"Delete on that card deletes no other run: {home.History.Entries.Count} of 5 scans are left.");

            // A test belongs to the Place it was started in, like a scan.
            Require(LocationService.Create("Annex", out var annexInfo), "A Place is created.");
            var annex = LocationService.Get(annexInfo!);
            Call(scan, "EnterLocation", annex);
            Pump(200);
            int homeTests = home.SpeedTests.Tests.Count;
            string moved = window.KeepSpeedTest(Result(50, 10), home);
            Expect(moved == "Saved to History in My network." && home.SpeedTests.Tests.Count == homeTests + 1 && annex.SpeedTests.Tests.Count == 0, "A test goes to the Place it was started in: " + moved);

            // Another KillerScan deleted that Place meanwhile. The test isn't written where no list shows it.
            other.Load(PlaceNames.First);
            Require(other.Delete(annexInfo!.Id, out _), "Another program deletes the Place.");
            homeTests = home.SpeedTests.Tests.Count;
            string gone = window.KeepSpeedTest(Result(60, 12), annex);
            Expect(gone == "Saved to History in My network." && home.SpeedTests.Tests.Count == homeTests + 1, "With its Place gone a test goes to My network: " + gone);
            Expect(!Directory.Exists(Path.Combine(root, "locations", annexInfo.Id)), "The deleted Place's folder stays gone.");
            foreach (var extra in home.SpeedTests.Tests.Where(test => test.DownloadMbps is 50 or 60).ToList()) home.SpeedTests.Remove(extra);
            Call(scan, "EnterLocation", home);
            Pump(200);
            Require(wrong.Count == 0, string.Join("\n", wrong));

            // While nothing is being saved, a test isn't either, and the line says so.
            Call(scan, "EnterLocation", LocationData.Temporary());
            Pump(200);
            string unsaved = window.KeepSpeedTest(newest);
            Require(unsaved == "Not saved to History, because nothing is being saved right now." && home.SpeedTests.Tests.Count == 2, "It says why a test isn't saved: " + unsaved);
            Call(scan, "EnterLocation", home);
            Pump(200);

            // Speed tests that can't be read are said to be missing when the window opens. The file stays as it is.
            Call(window, "TellSpeedTestsUnreadable");
            Pump(200);
            Require(!Application.Current.Windows.OfType<ConfirmDialog>().Any(), "Nothing is said while they can be read.");
            string file = home.SpeedTests.FilePath;
            string good = File.ReadAllText(file);
            File.WriteAllText(file, "{broken");
            home.SpeedTests.Load(home.History.Retention);
            AppDoors.Dialog<ConfirmDialog>(() => Call(window, "TellSpeedTestsUnreadable"), notice =>
            {
                string said = ((TextBlock)notice.FindName("HeadingText")).Text + "\n" + ((TextBlock)notice.FindName("DetailText")).Text;
                Require(said.StartsWith("The saved speed tests could not be read") && said.IndexOf(file) > 0 && said.IndexOf(file) == said.LastIndexOf(file), "It names what is missing, and the file once: " + said);
                if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is { Length: > 0 } shots) { Directory.CreateDirectory(shots); Save(notice, null, Path.Combine(shots, "speed-unreadable.png")); }
            });
            Require(File.ReadAllText(file) == "{broken", "The file is left untouched.");
            File.WriteAllText(file, good);
            home.SpeedTests.Load(home.History.Retention);
            Require(home.SpeedTests.Error == null && home.SpeedTests.Tests.Count == 2, "Put right, it is read again.");

            Shots(window, scan, list, demo, Select, Rows);
            Console.WriteLine("PASS: speed tests in the History window.");
        }
        finally
        {
            window.Close();
            DemoData.Enabled = true;
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static void Shots(MainWindow window, ScanWorkspace scan, ListBox list, DemoScan demo, Action<int> select, Func<List<ScanHistoryEntry>> rows)
    {
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        foreach (var (theme, accent) in new[] { (Theme.Dark, Accent.Orange), (Theme.Light, Accent.Yellow), (Theme.SE98, Accent.Blue) })
            foreach (double scale in new[] { 1.0, 1.25 })
            {
                ThemeManager.Apply(theme);
                ThemeManager.ApplyAccent(theme, accent);
                Call(window, "ApplyFlatChrome");
                Call(window, "ApplyAppScale", scale, false);
                Pump(500);
                Call(window, "RefreshSidebarWidth");
                Pump(400);
                string tag = "-" + theme + "-" + (int)(scale * 100);
                select(rows().FindIndex(row => row.IsSpeedTest));
                Save(window, null, Path.Combine(folder, "speed" + tag + ".png"));
                select(rows().FindIndex(row => !row.IsSpeedTest));
                Save(window, null, Path.Combine(folder, "scan" + tag + ".png"));
            }
    }

    private static SpeedTestResult Result(double down, double up)
    {
        void Set(object target, string name, object value) => target.GetType().GetProperty(name, Any)!.SetValue(target, value);
        SpeedTestPhaseResult Phase(double mbps, int streams, double latency)
        {
            var phase = new SpeedTestPhaseResult();
            Set(phase, "Mbps", mbps); Set(phase, "StreamCount", streams); Set(phase, "CompletedDuration", true);
            Set(phase, "BytesTransferred", (long)(mbps * 1e6 / 8 * 15)); Set(phase, "LatencySamples", new[] { latency });
            return phase;
        }
        var result = new SpeedTestResult();
        Set(result, "Endpoint", new Uri("https://speed.killerscan.net/")); Set(result, "StartedAt", DateTimeOffset.UtcNow.AddMinutes(-1));
        Set(result, "Elapsed", TimeSpan.FromSeconds(49)); Set(result, "Download", Phase(down, 8, 31.4)); Set(result, "Upload", Phase(up, 4, 44.9));
        Set(result, "IdleLatencySamples", new[] { 12.1, 13.6, 12.8, 14.0, 12.6 });
        return result;
    }

    internal static void Save(Window window, ContextMenu? menu, string path)
    {
        var root = (FrameworkElement)window.Content;
        root.UpdateLayout();
        const double zoom = 1.5;
        RenderTargetBitmap Of(FrameworkElement part)
        {
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(part.ActualWidth * zoom), (int)Math.Ceiling(part.ActualHeight * zoom), 96 * zoom, 96 * zoom, PixelFormats.Pbgra32);
            bitmap.Render(part);
            return bitmap;
        }
        var image = Of(root);
        if (menu != null)
        {
            var popup = (FrameworkElement)PresentationSource.FromVisual(menu)!.RootVisual;
            var card = Of(popup);
            var at = root.PointFromScreen(popup.PointToScreen(new Point(0, 0)));
            var drawing = new DrawingVisual();
            using (var context = drawing.RenderOpen()) context.DrawImage(card, new Rect(at.X, at.Y, popup.ActualWidth, popup.ActualHeight));
            image.Render(drawing);
        }
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void Require(bool ok, string what) { if (!ok) throw new Exception(what); }
    private static object? Field(object target, string name) => target.GetType().GetField(name, Any)!.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        target.GetType().GetMethods(Any).First(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(target, args);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        ThemeMotif.FinishComposes();
    }
}
