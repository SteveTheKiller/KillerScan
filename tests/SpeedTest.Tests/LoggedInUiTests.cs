using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;
using KillerScan.Shell;
using Microsoft.Win32;

/// <summary>
/// Who is logged in, in the real window: the tile, the column and the login box. Leaks runs the app's own saving and
/// exporting after a login and looks for it in everything that was written. Words measures every language. Set
/// KS_SURFACE_SHOTS to keep pictures.
/// </summary>
internal static class LoggedInUiTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Wrong = [];
    private static int _checks;

    private sealed class Pcs(Func<string, string?, LoggedInAnswer> answer) : ILoggedInSource
    {
        internal readonly List<(string Address, string? Login)> Asked = [];
        public LoggedInAnswer Ask(string address, AdminLogin? login, CancellationToken token)
        {
            lock (Asked) Asked.Add((address, login?.Name));
            return answer(address, login?.Name);
        }
    }

    private static readonly LoggedInAnswer Refused = new(LoggedInKind.Refused), NoAnswer = new(LoggedInKind.NoAnswer), Nobody = new(LoggedInKind.Nobody);

    internal static void Run(MainWindow window)
    {
        window.WindowState = WindowState.Normal;
        window.Left = window.Top = 0; window.Width = 1500; window.Height = 900;
        var scan = (ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", Any)!.GetValue(window)!;
        var grid = (DataGrid)scan.FindName("ResultsGrid");
        RealAppHost.Pump(600);
        for (int i = 0; i < 4; i++)
        {
            var device = grid.Items.OfType<NetworkDevice>().ElementAt(i * 2 + 1);
            device.DeviceType = "Windows"; device.Hostname = "office-0" + i + ".lan";
        }
        var pcs = scan.ScannedDevices.Where(d => d.DeviceType.StartsWith("Windows")).OrderBy(d => d.IpSortKey).ToList();
        DataGridColumn Column() => grid.Columns.Single(c => c.SortMemberPath == "ColUser");
        TextBlock Cell(NetworkDevice device) { grid.ScrollIntoView(device); RealAppHost.Pump(60); return (TextBlock)Column().GetCellContent(device); }

        // Demo mode's people: no box, and the column comes up after Hostname.
        Check(Column().Visibility == Visibility.Collapsed, "the column is hidden until somebody asks");
        Tile(scan);
        Settle(scan);
        Check(Column().Visibility == Visibility.Visible, "asking shows the column");
        Check(Column().DisplayIndex == ((DataGridColumn)scan.FindName("ColHost")).DisplayIndex + 1, "the column stands after Hostname");
        Check(pcs.All(pc => Cell(pc).Text.Length > 0), "every Windows PC has an answer");
        Check(scan.ScannedDevices.Except(pcs).Take(6).All(d => Cell(d).Text.Length == 0), "other devices have none");
        Check(scan.Status == string.Format(Loc("Str_Login_Done"), pcs.Count(pc => scan.AnswerOf(pc)?.Kind == LoggedInKind.Named), pcs.Count), "the status counts the names: " + scan.Status);

        // A PC per answer, and a login that is refused, then given up.
        var source = new Pcs((address, _) => address == pcs[0].IpAddress ? new(LoggedInKind.Named, "ACME\\sarah")
            : address == pcs[1].IpAddress ? Nobody : address == pcs[2].IpAddress ? NoAnswer : Refused);
        scan.LoggedInSource = source;
        int refusing = pcs.Count - 3, boxes = 0;
        PasswordBox? left = null;
        var drive = OnBox(box =>
        {
            boxes++;
            var texts = Texts(box);
            if (boxes == 1)
            {
                Check(texts.Contains(string.Format(Loc(refusing == 1 ? "Str_Login_NeedOne" : "Str_Login_Need"), refusing)), "the box says how many PCs need the login");
                Check(texts.Contains(Loc("Str_Login_Domain")) && texts.Contains(Loc("Str_Login_Promise")) && texts.Contains(Loc("Str_Login_Trust")), "the box has the hint, the promise and the warning");
                Save(box, "login");
                Ok(box); RealAppHost.Pump(200);
                Check(box.IsVisible, "an empty box doesn't close");
                Fill(box, "ACME\\admin", "");
                Ok(box); RealAppHost.Pump(200);
                Check(box.IsVisible && Password(box).IsKeyboardFocused, "without a password the cursor goes to it");
                Fill(box, "ACME\\admin", "test only");
                Ok(box);
                return;
            }
            // One in five of the demo network's devices has no name, and the box says its address then.
            string host = pcs[3].Hostname.Length > 0 ? pcs[3].Hostname : pcs[3].IpAddress;
            Check(texts.Contains(string.Format(Loc("Str_Login_Refused"), host) + "\n" + Loc("Str_Login_Stopped")), "the second box names the PC that refused");
            Check(((TextBox)box.FindName("ValueBox")).Text == "ACME\\admin" && Password(box).SecurePassword.Length == 0, "the name is kept and the password isn't");
            Save(box, "login-refused");
            Fill(box, "ACME\\admin", "test only");
            left = Password(box);
            AppDoors.Click((Button)box.FindName("CancelButton"));
        });
        Tile(scan);
        Settle(scan);
        drive.Stop();
        Check(boxes == 2, $"two boxes, not {boxes}");
        Check(source.Asked.Count(a => a.Login != null) == 1, "the refused login went to one PC");
        Check(HeldLogin.Current == null, "Cancel leaves no login");
        Check(left is { SecurePassword.Length: 0 }, "Cancel leaves no password in the closed box");
        Says(pcs[0], "sarah", "ACME\\sarah"); Says(pcs[1], Loc("Str_Login_Nobody"), Loc("Str_Login_NobodyWhy"));
        Says(pcs[2], Loc("Str_Login_NoAnswer"), Loc("Str_Login_NoAnswerWhy")); Says(pcs[3], Loc("Str_Login_NoAccess"), Loc("Str_Login_NoAccessWhy"));
        void Says(NetworkDevice pc, string text, string why)
        {
            var cell = Cell(pc);
            Check(cell.Text == text && (string?)cell.ToolTip == why && AutomationProperties.GetHelpText(cell) == why, $"\"{text}\" and why, not \"{cell.Text}\"");
        }

        // A language switch says it all in the new language.
        AppDoors.Language(window, Locale.De); RealAppHost.Pump(400);
        Check((string)Column().Header == Loc("Str_Col_User") && Cell(pcs[1]).Text == Loc("Str_Login_Nobody") && Loc("Str_Login_Nobody") == "Niemand", "the column follows the language");
        AppDoors.Language(window, Locale.EnUS); RealAppHost.Pump(400);

        // Sorting by it puts the names first, and another column's sort takes over again.
        Sort(grid, Column());
        Check(ReferenceEquals(grid.Items[0], pcs[0]), "sorted by it, the PC with a name comes first");
        Save(window, "list");
        Sort(grid, (DataGridColumn)scan.FindName("ColIp"));
        Check(grid.Items.OfType<NetworkDevice>().Select(d => d.IpSortKey).SequenceEqual(scan.ScannedDevices.Select(d => d.IpSortKey).OrderBy(k => k)), "sorted by address again");
        Check(Column().SortDirection == null, "only one column is marked as sorted");

        // The clipboard and a saved layout know nothing about it.
        Check(Column().OnCopyingCellClipboardContent(pcs[0]) == null, "a copied row has no name in it");
        typeof(ScanWorkspace).GetMethod("SaveColumnLayout", Any)!.Invoke(scan, null);
        Check(App.GetSetting("GridColumns")!.Split('|').Single(p => p.StartsWith("ColUser:")).EndsWith(":h"), "the layout keeps the column hidden for the next start");

        // A device scanned again keeps its name, although it is a new device now.
        int at = ((System.Collections.ObjectModel.ObservableCollection<NetworkDevice>)scan.ScannedDevices).IndexOf(pcs[0]);
        var again = new NetworkDevice { IpAddress = pcs[0].IpAddress, Hostname = pcs[0].Hostname, DeviceType = "Windows" };
        ((System.Collections.ObjectModel.ObservableCollection<NetworkDevice>)scan.ScannedDevices)[at] = again;
        RealAppHost.Pump(200);
        Check(Cell(again).Text == "sarah", "a rescanned device keeps its name");

        // Closing to the tray is closing, to the person at the PC.
        var held = Login("ACME\\admin");
        HeldLogin.Hold(held);
        App.SetSetting(KillerFamily.Shell.CloseToTray.SettingName, "1");
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        window.Close(); RealAppHost.Pump(600);
        Check(!closed, "with the option on, closing goes to the tray");
        Check(HeldLogin.Current == null && held.IsForgotten, "closing to the tray forgets the login");
        App.SetSetting(KillerFamily.Shell.CloseToTray.SettingName, "0");
        ((KillerFamily.Shell.CloseToTray)typeof(MainWindow).GetField("_tray", Any)!.GetValue(window)!).ShowWindow(); RealAppHost.Pump(400);

        // Stop while a PC takes its time: the list is free at once, and the late answer is dropped.
        using (var slow = new ManualResetEventSlim())
        {
            scan.LoggedInSource = new Pcs((_, _) => { slow.Wait(10000); return new(LoggedInKind.Named, "late"); });
            string before = scan.Status;
            Tile(scan); RealAppHost.Pump(300);
            Check(Asking(scan), "asking goes on");
            Tile(scan); RealAppHost.Pump(200);
            Check(!Asking(scan) && scan.Status == before, "Stop ends it at once and puts the status back");
            slow.Set(); RealAppHost.Pump(500);
            Check(Cell(again).Text == "sarah", "a late answer changes nothing");
        }

        // A new scan starts without names, and "Scan without saving" has no such tile.
        // Somebody hid every other column by then: one of those has to stay, or there is no header left to right-click.
        foreach (var column in grid.Columns.Where(c => c != Column()).ToList()) typeof(ScanWorkspace).GetMethod("SetColumnShown", Any)!.Invoke(scan, [column, false]);
        Check(Column().Visibility == Visibility.Visible, "the column is on show before the new scan");
        scan.Scan(); RealAppHost.Pump(600);
        Check(Column().Visibility == Visibility.Collapsed, "a new scan hides the column");
        Check(grid.Columns.Any(c => c.Visibility == Visibility.Visible), "the table keeps a column when \"Logged in\" goes");
        typeof(ScanWorkspace).GetMethod("ResetColumns", Any)!.Invoke(scan, null);

        // Another Place is another customer, whose PCs must not get this one's login.
        for (int i = 0; i < 60 && scan.IsScanning; i++) RealAppHost.Pump(250);
        var here = LocationService.Items.First(item => item.Id == ((LocationData)typeof(ScanWorkspace).GetField("_location", Any)!.GetValue(scan)!).Info!.Id);
        held = Login("ACME\\admin");
        HeldLogin.Hold(held);
        scan.OpenLocation(here);
        Check(HeldLogin.Current == held, "opening the Place in use keeps the login");
        Check(scan.OpenLocation(LocationService.Items.First(item => item != here)), "another Place opens");
        Check(HeldLogin.Current == null && held.IsForgotten, "another Place forgets the login");
        typeof(ScanWorkspace).GetField("_location", Any)!.SetValue(scan, LocationData.Temporary());
        var card = Card(scan);
        Check(AppDoors.CardTiles(card).All(t => t.Tile.Id != "LoggedInUsers"), "Scan without saving doesn't offer it");
        AppDoors.Close(card);
        Done("the tile, the column and the login box");
    }

    /// <summary>A login and a name, and then everything the app saves and exports: neither is in any of it.</summary>
    internal static void Leaks()
    {
        const string password = "Sesame-7f3a-Quokka", admin = "LEAKCORP\\overlord", person = "LEAKCORP\\zebrafish", host = "leak-host.lan";
        string root = Path.Combine(Path.GetTempPath(), "KillerScan-leaks-" + Guid.NewGuid().ToString("N"));
        string? tmp = Environment.GetEnvironmentVariable("TMP");
        // This process's temporary files go in there as well, so they are searched too.
        Directory.CreateDirectory(Path.Combine(root, "temp"));
        Environment.SetEnvironmentVariable("TMP", Path.Combine(root, "temp"));
        var started = DateTime.UtcNow.AddSeconds(-2);
        bool demo = DemoData.Enabled;
        string appData = AppDataFolder.Path;
        // Demo mode writes nothing, which would make this pass for free.
        DemoData.Enabled = false; AppDataFolder.Path = root; LocationService.Root = root;
        var statuses = new StringBuilder();
        try
        {
            ThemeManager.Apply(Theme.Dark);
            LocationService.Load("My network");
            var scan = new ScanWorkspace("192.0.2.0/24", false);
            var window = new Window { Content = scan, Width = 1200, Height = 780, Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None };
            window.Show();
            if (!LocationService.Create("Leak test", out var place) || place == null) throw new InvalidOperationException("No Place to save in: " + LocationService.LoadError + LocationService.SaveError);
            scan.SetLocation(LocationService.Get(place));
            scan.StateChanged += (_, _) => statuses.AppendLine(scan.Status);
            scan.LoadSnapshot("192.0.2.0/24", [.. Enumerable.Range(10, 4).Select(i => new NetworkDevice
                { IpAddress = "192.0.2." + i, MacAddress = "DC:A6:32:8E:4F:" + i, Hostname = i == 10 ? host : "pc-" + i, DeviceType = "Windows", OpenPorts = [135, 445] })]);
            RealAppHost.Pump(400);
            var pcs = new Pcs((address, login) => login == null || login != admin ? Refused
                : address.EndsWith("13") ? throw new InvalidOperationException("The network path was not found.") : new LoggedInAnswer(LoggedInKind.Named, person));
            scan.LoggedInSource = pcs;
            int boxes = 0;
            var drive = OnBox(box => { Fill(box, boxes++ == 0 ? "LEAKCORP\\typo" : admin, password); Ok(box); });
            // From the message loop, like a click. Outside of it the box would come up on another thread.
            var asking = window.Dispatcher.InvokeAsync(scan.AskWhoIsLoggedIn).Task.Unwrap();
            for (int i = 0; i < 100 && !asking.IsCompleted; i++) RealAppHost.Pump(100);
            drive.Stop();
            if (!asking.IsCompleted) throw new TimeoutException("Asking didn't end.");
            asking.GetAwaiter().GetResult();
            Check(boxes == 2 && scan.ScannedDevices.Count(d => scan.AnswerOf(d)?.Name == person) == 3, "the login got through and found the names");
            Check(HeldLogin.Current?.Name == admin, "the login is held while KillerScan is open");

            // Everything that saves or exports, by the app's own code.
            typeof(ScanWorkspace).GetMethod("RecordCompletedRun", Any)!.Invoke(scan, [new ScanOptions(), false, ScanCompletion.Complete]);
            typeof(ScanWorkspace).GetMethod("SaveColumnLayout", Any)!.Invoke(scan, null);
            File.WriteAllText(Path.Combine(root, "export.csv"), ReportExport.BuildCsv(scan.ScannedDevices));
            File.WriteAllText(Path.Combine(root, "export.html"), ReportExport.BuildSnapshotHtml(scan.ScannedDevices, "192.0.2.0/24", "dark",
                DateTimeOffset.Now, ScanCompletion.Complete, null, "My network", ""));
            File.WriteAllText(Path.Combine(root, "devices.json"), System.Text.Json.JsonSerializer.Serialize(scan.ScannedDevices));
            var location = (LocationData)typeof(ScanWorkspace).GetField("_location", Any)!.GetValue(scan)!;
            Check(location.Info != null, "the scan belongs to a Place");
            File.WriteAllBytes(Path.Combine(root, "place.file"), LocationTransfer.Export(location.Info!, Path.Combine(root, "locations", location.Info!.Id), true));
            window.Close();
            scan.Dispose();
            RealAppHost.Pump(400);
            Check(HeldLogin.Current == null, "closing the window forgets the login");

            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .Concat(Directory.Exists(appData) ? Recent(appData, started) : []).Distinct().ToList();
            bool found = false;
            int read = 0;
            foreach (string file in files)
            {
                byte[] bytes;
                try { using var open = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); bytes = new byte[open.Length]; _ = open.Read(bytes, 0, bytes.Length); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                read++;
                if (Has(bytes, host)) found = true;
                foreach (string secret in new[] { password, "overlord", "LEAKCORP", "zebrafish" })
                    Check(!Has(bytes, secret), $"{Path.GetFileName(file)} contains \"{secret}\"");
            }
            Check(Has(Encoding.UTF8.GetBytes("x\"" + password + "\""), password) && Has(Encoding.Unicode.GetBytes("x\"" + password + "\""), password), "the search finds a password that is there");
            // The device's own name has to turn up, or the search looks in the wrong place.
            Check(found && files.Any(f => Path.GetFileName(f).IndexOf("history", StringComparison.OrdinalIgnoreCase) >= 0), $"the saved scan is among the {read} files that were searched");
            string settings = Settings(Registry.CurrentUser);
            Check(settings.Contains("ColUser"), "the settings were searched");
            foreach (string text in new[] { settings, statuses.ToString() })
                foreach (string secret in new[] { password, "overlord", "LEAKCORP", "zebrafish" })
                    Check(text.IndexOf(secret, StringComparison.OrdinalIgnoreCase) < 0, $"the settings or the status line contain \"{secret}\"");
            Check(statuses.Length > 0, "the status line was watched");
            Done($"a login and the names it found are in none of {read} files, the settings or the status line");
        }
        finally
        {
            HeldLogin.Forget();
            DemoData.Enabled = demo; AppDataFolder.Path = appData;
            Environment.SetEnvironmentVariable("TMP", tmp);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>Every language, at 100, 125 and 150 percent app size and at 125 percent Windows scaling: each line of the
    /// box stands on one row, no button or tile is cut, and the column's words have their room.</summary>
    internal static void Words(MainWindow window)
    {
        window.WindowState = WindowState.Normal;
        window.Left = window.Top = 0; window.Width = 1500; window.Height = 900;
        var scan = (ScanWorkspace)typeof(MainWindow).GetField("_scanWorkspace", Any)!.GetValue(window)!;
        var grid = (DataGrid)scan.FindName("ResultsGrid");
        var pcs = grid.Items.OfType<NetworkDevice>().Take(4).ToList();
        foreach (var pc in pcs) pc.DeviceType = "Windows";
        foreach (var (size, scaling) in new[] { (1.0, 96), (1.25, 96), (1.5, 96), (1.0, 120) })
        {
            AppDoors.AppSize(window, size);
            if (scaling != 96) Scale(window, scaling);
            foreach (Locale locale in Enum.GetValues(typeof(Locale)))
            {
                AppDoors.Language(window, locale); RealAppHost.Pump(120);
                string where = $"{locale}, size {size * 100:0}, Windows {scaling * 100 / 96}";
                foreach (bool refused in new[] { false, true })
                {
                    var box = new InputDialog(6, refused ? "front-pc.lan" : null, refused ? "ACME\\admin" : "") { Owner = window, ShowActivated = false };
                    var look = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                    look.Tick += (_, _) =>
                    {
                        look.Stop();
                        if (scaling != 96) { Scale(box, scaling); RealAppHost.Pump(80); }
                        foreach (var text in AppDoors.Descendants(box).OfType<TextBlock>().Where(t => t.IsVisible && t.Text.Trim().Length > 1))
                        {
                            int rows = Rows(text), meant = text.Text.Split('\n').Length;
                            Check(rows == meant, $"{where}: \"{text.Text}\" takes {rows} rows, not {meant}");
                        }
                        foreach (var button in AppDoors.Descendants(box).OfType<Button>().Where(b => b.IsVisible && b.Content is string { Length: > 1 }))
                            Check(Fits(button), $"{where}: the button \"{button.Content}\" is cut");
                        if (locale is Locale.De or Locale.Ar or Locale.ThTH or Locale.JaJP or Locale.EnUS) Save(box, $"words-{locale}-{size * 100:0}-{scaling}{(refused ? "-refused" : "")}");
                        box.Close();
                    };
                    look.Start();
                    box.ShowDialog();
                }

                scan.LoggedInSource = new Pcs((address, _) => address == pcs[0].IpAddress ? new(LoggedInKind.Named, "sarah") : address == pcs[1].IpAddress ? Nobody : NoAnswer);
                _ = scan.AskWhoIsLoggedIn();
                Settle(scan);
                typeof(ScanWorkspace).GetMethod("Note", Any)!.Invoke(scan, [pcs[3], Refused]);
                RealAppHost.Pump(120);
                var column = grid.Columns.Single(c => c.SortMemberPath == "ColUser");
                foreach (var pc in pcs)
                {
                    var cell = (TextBlock)column.GetCellContent(pc);
                    Check(Needed(cell) <= cell.ActualWidth + 0.6, $"{where}: \"{cell.Text}\" is cut in the list");
                }
                var header = AppDoors.Descendants(grid).OfType<System.Windows.Controls.Primitives.DataGridColumnHeader>().Single(h => h.Column == column);
                var caption = AppDoors.Descendants(header).OfType<TextBlock>().First(t => t.Text == Loc("Str_Col_User"));
                Check(Needed(caption) <= caption.ActualWidth + 0.6, $"{where}: the header \"{caption.Text}\" is cut");

                var card = Card(scan);
                var tile = AppDoors.CardTiles(card).Single(t => t.Tile.Id == "LoggedInUsers").Button;
                foreach (var text in AppDoors.Descendants(tile).OfType<TextBlock>().Where(t => t.Text == Loc("Str_Login_Users")))
                {
                    Check(Rows(text) <= 2, $"{where}: the tile \"{text.Text}\" takes {Rows(text)} rows");
                    Check(text.TextTrimming == TextTrimming.None || Rows(text) > 1 || Needed(text) <= text.ActualWidth + 0.6, $"{where}: the tile \"{text.Text}\" is cut");
                }
                if (locale is Locale.EnUS or Locale.De or Locale.Ar or Locale.PlPL) { Save(card, $"words-card-{locale}-{size * 100:0}-{scaling}"); AppDoors.Close(card); Save(window, $"words-list-{locale}-{size * 100:0}-{scaling}"); }
                else AppDoors.Close(card);
            }
            if (scaling != 96) Scale(window, 96);
        }
        AppDoors.Language(window, Locale.EnUS);
        Done("the login box, the list and the tile fit in every language");
    }

    // ---- the doors ----

    private static ContextMenu Card(ScanWorkspace scan)
    {
        AppDoors.Click((Button)scan.FindName("ScanMenuButton")); RealAppHost.Pump(350);
        return ((Button)scan.FindName("ScanMenuButton")).ContextMenu!;
    }

    private static void Tile(ScanWorkspace scan)
    {
        var card = Card(scan);
        var (button, tile) = AppDoors.CardTiles(card).Single(t => t.Tile.Id == "LoggedInUsers");
        Check(tile.Enabled, "the tile can be pressed");
        AppDoors.Click(button);
    }

    private static bool Asking(ScanWorkspace scan) => typeof(ScanWorkspace).GetField("_askCts", Any)!.GetValue(scan) != null;
    private static void Settle(ScanWorkspace scan)
    {
        RealAppHost.Pump(50);
        for (int i = 0; i < 200 && Asking(scan); i++) RealAppHost.Pump(50);
        if (Asking(scan)) throw new TimeoutException("Asking didn't end.");
    }

    // ShowDialog doesn't come back until the box closes, so it is answered from a timer.
    private static DispatcherTimer OnBox(Action<InputDialog> answer)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        var seen = new HashSet<InputDialog>();
        timer.Tick += (_, _) =>
        {
            if (Application.Current.Windows.OfType<InputDialog>().FirstOrDefault(w => w.IsVisible && w.IsLoaded && !seen.Contains(w)) is not { } box) return;
            seen.Add(box);
            RealAppHost.Pump(400);
            answer(box);
        };
        timer.Start();
        return timer;
    }

    private static PasswordBox Password(InputDialog box) => AppDoors.Descendants(box).OfType<PasswordBox>().Single();
    private static void Fill(InputDialog box, string name, string password) { ((TextBox)box.FindName("ValueBox")).Text = name; Password(box).Password = password; }
    private static void Ok(InputDialog box) => AppDoors.Click((Button)box.FindName("OkButton"));
    private static List<string> Texts(DependencyObject root) => [.. AppDoors.Descendants(root).OfType<TextBlock>().Select(t => t.Text)];
    private static string Loc(string key) => LocaleManager.Loc(key);

    private static void Sort(DataGrid grid, DataGridColumn column)
    {
        typeof(DataGrid).GetMethod("PerformSort", Any)!.Invoke(grid, [column]);
        RealAppHost.Pump(200);
    }

    private static AdminLogin Login(string name)
    {
        var password = new SecureString();
        password.AppendChar('x');
        return new AdminLogin(name, password);
    }

    // ---- measuring ----

    private static int Rows(TextBlock text)
    {
        int rows = 0;
        for (var line = text.ContentStart; line != null; line = line.GetLineStartPosition(1)) rows++;
        return rows;
    }

    private static double Needed(TextBlock text)
    {
        var copy = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight, FontStyle = text.FontStyle, Padding = text.Padding };
        TextOptions.SetTextFormattingMode(copy, TextOptions.GetTextFormattingMode(text));
        // Letters are a little wider or narrower at another scaling, and a copy outside a window would have 100%.
        VisualTreeHelper.SetRootDpi(copy, VisualTreeHelper.GetDpi(text));
        copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return copy.DesiredSize.Width;
    }

    private static bool Fits(Button button) => AppDoors.Descendants(button).OfType<TextBlock>().Where(t => t.Text.Length > 0).All(t => Needed(t) <= t.ActualWidth + 0.6)
        && button.DesiredSize.Width <= button.ActualWidth + button.Margin.Left + button.Margin.Right + 0.6;

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, ref RECT lParam);

    // What Windows sends a window that moves to a screen with another scaling.
    private static void Scale(Window window, int dpi)
    {
        var handle = new WindowInteropHelper(window).Handle;
        double now = VisualTreeHelper.GetDpi(window).PixelsPerInchX;
        GetWindowRect(handle, out var rect);
        rect.R = rect.L + (int)Math.Round((rect.R - rect.L) * dpi / now); rect.B = rect.T + (int)Math.Round((rect.B - rect.T) * dpi / now);
        SendMessage(handle, 0x02E0, (IntPtr)(dpi | dpi << 16), ref rect);
        RealAppHost.Pump(150);
        if (Math.Abs(VisualTreeHelper.GetDpi(window).PixelsPerInchX - dpi) > 0.5) throw new InvalidOperationException($"The window didn't take {dpi} dpi.");
    }

    // ---- searching ----

    private static IEnumerable<string> Recent(string folder, DateTime since)
    {
        var folders = new Stack<string>([folder]);
        while (folders.Count > 0)
        {
            string here = folders.Pop();
            string[] files = [], inside = [];
            try { files = Directory.GetFiles(here); inside = Directory.GetDirectories(here); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            foreach (string next in inside) folders.Push(next);
            foreach (string file in files)
            {
                bool recent = false;
                try { recent = File.GetLastWriteTimeUtc(file) >= since && new FileInfo(file).Length < 64 << 20; } catch (IOException) { } catch (UnauthorizedAccessException) { }
                if (recent) yield return file;
            }
        }
    }

    private static bool Has(byte[] bytes, string text) =>
        Encoding.GetEncoding(28591).GetString(bytes) is var raw
        && new[] { Encoding.UTF8, Encoding.Unicode }.Any(e => raw.IndexOf(Encoding.GetEncoding(28591).GetString(e.GetBytes(text)), StringComparison.OrdinalIgnoreCase) >= 0);

    private static string Settings(RegistryKey key)
    {
        var all = new StringBuilder();
        foreach (string name in key.GetValueNames()) all.AppendLine(name + "=" + (key.GetValue(name) is string[] many ? string.Join(",", many) : key.GetValue(name) is byte[] raw ? Encoding.Unicode.GetString(raw) + Encoding.UTF8.GetString(raw) : key.GetValue(name)));
        foreach (string name in key.GetSubKeyNames()) using (var inside = key.OpenSubKey(name)) if (inside != null) all.Append(Settings(inside));
        return all.ToString();
    }

    private static void Save(DependencyObject what, string name)
    {
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        RealAppHost.Save(RealAppHost.Capture((Visual)what), folder, name);
    }

    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) Wrong.Add(what);
    }

    private static void Done(string what)
    {
        if (Wrong.Count > 0) throw new InvalidOperationException($"{Wrong.Count} of {_checks} checks failed:\n" + string.Join("\n", Wrong.Take(60)));
        Console.WriteLine($"PASS: {what}, {_checks} checks.");
    }
}
