using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Xml.Linq;
using KillerScan;
using KillerScan.Controls;
using KillerScan.Features.About;
using KillerScan.Models;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// KillerScan asks before it ends while a scan, a Keep Alive watch or something in the terminal is running
/// (Shell/RunningWork.cs). Each run starts the real app and ends it one way, because a process has one Application.
/// </summary>
internal static class ExitQuestionTests
{
    /// <summary>Every way out that a No turns down, then a Yes.</summary>
    internal static void Run(MainWindow window)
    {
        EveryLanguageAsks();
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        void StillOpen(string after) => Require(!closed && window.IsVisible && window.Opacity == 1, $"After {after} the window is still open.");

        Require(Asked(() => Require(window.AllowsShutdown(forUpdate: false), "Nothing is running, so KillerScan may end."), false).Count == 0,
            "Nothing is running, so there is no question.");

        // One thing running, then all three: one question that names each.
        AppDoors.Tab(window, "watch");
        var watch = (NetworkToolsWindow)Field(window, "_watchWorkspace")!;
        Require(watch.IsWatching, "The Keep Alive tab is watching.");
        var asked = Asked(() => Close(window), false);
        One(asked, "Closing with a Keep Alive watch running", "Keep Alive watch");
        Require(!asked[0].Contains("Network scan") && !asked[0].Contains("Terminal session"), "Only what is running is named: " + asked[0]);
        StillOpen("No");

        var scan = (ScanSession)Field(Field(window, "_scanWorkspace")!, "_active")!;
        scan.Cts = new CancellationTokenSource();
        AppDoors.Tab(window, "terminal");
        var terminal = (KillerScan.Terminal.TerminalControl)Field(window, "_terminalControl")!;
        if (!terminal.HasRunningCommand) terminal.BeginManagedSession();
        string? folder = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        foreach (var locale in folder == null ? new[] { Locale.EnUS } : new[] { Locale.De, Locale.Ar, Locale.EnUS })
        {
            LocaleManager.Apply(locale);
            RealAppHost.Pump(400);
            asked = Asked(() => Close(window), false, whileOpen: () => { if (folder != null) RealAppHost.Save(RealAppHost.Capture(Question()), folder, "exit-" + locale); });
            Require(asked.Count == 1, $"Three things running are one question in {locale}, not {asked.Count}.");
        }
        One(asked, "Closing with three things running", "Network scan", "Keep Alive watch", "Terminal session");
        StillOpen("No");
        Require(watch.IsWatching && scan.IsScanning && !scan.Cts.IsCancellationRequested && terminal.HasRunningCommand, "After No everything keeps running.");

        // While the question is up, nothing else gets a second one or closes the window.
        asked = Asked(() => Close(window), false, whileOpen: () =>
        {
            window.Close();
            Require(!window.AllowsShutdown(forUpdate: true), "An update that finishes downloading behind the question doesn't go ahead.");
            RealAppHost.Pump(300);
        });
        One(asked, "Closing again behind the question", "Network scan");
        StillOpen("a second close");

        // Two closes before the question is up.
        One(Asked(() => { window.Close(); window.Close(); }, false), "Closing twice in a row", "Network scan");
        StillOpen("two closes");

        // A minimized window comes back for the question.
        window.WindowState = WindowState.Minimized;
        One(Asked(() => window.Close(), false, whileOpen: () => Require(window.WindowState != WindowState.Minimized, "The question is on screen.")),
            "Closing a minimized window", "Network scan");
        StillOpen("No");

        // The tray's Exit, twice: a No must not leave it dead.
        var tray = (KillerFamily.Shell.CloseToTray)Field(window, "_tray")!;
        for (int i = 1; i <= 2; i++)
        {
            One(Asked(tray.Exit, false), $"The tray's Exit (time {i})", "Network scan");
            StillOpen("No to the tray's Exit");
        }

        // Closing to the tray keeps everything running, so it doesn't ask. After the two Exits above it still hides.
        App.SetSetting(KillerFamily.Shell.CloseToTray.SettingName, "1");
        Require(Asked(() => Close(window), false).Count == 0, "Closing to the tray doesn't ask.");
        Require(!closed && watch.IsWatching, "Closing to the tray keeps everything running.");
        // Exit from the tray does ask, and brings the window back to do it.
        window.Hide();
        One(Asked(tray.Exit, false, whileOpen: () => Require(window.IsVisible, "The window is back for the question.")), "Exit with the window in the tray", "Network scan");
        App.SetSetting(KillerFamily.Shell.CloseToTray.SettingName, "0");

        // Update: the offer is the kit's own dialog and is always accepted here; the question after the download is ours.
        var updates = new FakeUpdates();
        var about = new AboutController(window, updates);
        about.GetType().GetField("_updateTag", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(about, "v9.9.9");
        asked = Asked(about.Update, said => said.Contains("Download and install"), whileOpen: () => { if (updates.Downloads > 0) about.Update(); });
        Require(asked.Count == 2 && asked[1].Contains("Update KillerScan now?") && asked[1].Contains("Terminal session"),
            "Update asks once about what is running, even when pressed again: " + string.Join(" | ", asked));
        Require(updates.Downloads == 1 && updates.Swaps == 0 && !File.Exists(updates.Exe), "After No no update starts and the download is gone.");
        StillOpen("No to the update");

        // Yes, but Windows' own prompt is turned down: everything keeps running, and the next close asks again.
        asked = Asked(about.Update, true);
        Require(asked.Count == 2 && updates.Swaps == 1, $"A Yes starts the update, after {asked.Count} dialogs.");
        StillOpen("an update that could not start");
        Require(watch.IsWatching && scan.IsScanning && terminal.HasRunningCommand, "An update that could not start leaves everything running.");

        // The new version is ready. The same work isn't asked about twice, but something that started meanwhile is.
        Require(Asked(() => Require(window.StillAllowsUpdate(), "The user already agreed to stop this work."), false).Count == 0, "The answer still counts once the update is ready.");
        var running = scan.Cts;
        scan.Cts = null;
        updates.WhileStarting = () => window.Dispatcher.Invoke(() => scan.Cts = running);
        asked = Asked(about.Update, said => !said.Contains("Network scan"));
        Require(asked.Count == 3 && !asked[1].Contains("Network scan") && asked[2].Contains("Network scan"),
            "A scan that started while the update got ready is asked about: " + string.Join(" | ", asked));
        StillOpen("No once the update is ready");
        Require(watch.IsWatching && scan.IsScanning && terminal.HasRunningCommand, "That No leaves everything running.");

        One(Asked(() => Close(window), true), "The close after that", "Network scan");
        Require(closed, "After Yes the window closes.");
        updates.CleanUp();
        Console.WriteLine("PASS: closing, the tray's Exit and Update ask once while something is running, No keeps it all running and Yes closes.");
    }

    /// <summary>Windows signing out ends the program while the question is still open.</summary>
    internal static void Shutdown(MainWindow window)
    {
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        AppDoors.Tab(window, "watch");
        Exception? failure = null;
        Require(Asked(() => SignOut("a watch running"), false).Count == 0, "Signing out doesn't ask.");
        // Another program can still stop the sign-out. KillerScan then carries on, and asks as before.
        var tray = (KillerFamily.Shell.CloseToTray)Field(window, "_tray")!;
        One(Asked(tray.Exit, false), "The tray's Exit after a sign-out that didn't happen", "Keep Alive watch");
        // Application.Run marks the message loop as the app's own, so shutting down ends it, the question's loop included.
        // The host never calls Run, so the mark is set here.
        typeof(Application).GetField("_ownDispatcherStarted", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Application.Current, true);
        // Left unanswered: the shutdown runs from the question's own loop, as it does for a sign-out.
        var asked = Asked(() => Close(window), _ => null, whileOpen: () =>
        {
            try { SignOut("the question open"); Application.Current.Shutdown(); } catch (Exception ex) { failure = ex; }
        });
        Require(failure == null, "Shutting down behind the question works: " + failure);
        Require(asked.Count == 1, $"There was one question, not {asked.Count}.");
        Require(closed, "The window closed without an answer.");
        Console.WriteLine("PASS: a shutdown while the question is open ends KillerScan.");
    }

    /// <summary>A Yes to the tray's Exit is the only question, and a second way out during the closing fade doesn't add one.</summary>
    internal static void TrayYes(MainWindow window)
    {
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        AppDoors.Tab(window, "watch");
        var tray = (KillerFamily.Shell.CloseToTray)Field(window, "_tray")!;
        bool late = true;
        var asked = Asked(() =>
        {
            tray.Exit();
            // An update that finishes downloading while the window fades out.
            if (!closed) late = window.AllowsShutdown(forUpdate: true);
            else late = false;
        }, true);
        One(asked, "The tray's Exit, answered Yes", "Keep Alive watch");
        Require(!late, "No update starts while the window is closing.");
        Require(closed, "After Yes the program ends.");
        Console.WriteLine("PASS: a Yes to the tray's Exit asks once and closes.");
    }

    /// <summary>What WPF does first when Windows asks whether it may sign out. A cancel here refuses the sign-out.</summary>
    private static void SignOut(string when)
    {
        var args = (SessionEndingCancelEventArgs)Activator.CreateInstance(typeof(SessionEndingCancelEventArgs),
            BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { ReasonSessionEnding.Logoff }, null)!;
        typeof(Application).GetMethod("OnSessionEnding", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Application.Current, new object[] { args });
        Require(!args.Cancel, $"KillerScan doesn't refuse a sign-out with {when}.");
    }

    private static void EveryLanguageAsks()
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var tables = Directory.GetFiles(Path.Combine(TestRepository.Find().FullName, "Strings"), "*.xaml");
        Require(tables.Length == Enum.GetValues(typeof(Locale)).Length, $"Every language has a string table, found {tables.Length}.");
        foreach (string table in tables)
        {
            var strings = XDocument.Load(table).Descendants().Where(e => e.Attribute(x + "Key") != null)
                .ToDictionary(e => (string)e.Attribute(x + "Key")!, e => e.Value);
            foreach (string key in new[] { "ExitHeading", "UpdateHeading", "Stops", "Scan", "Watch", "Terminal" })
                Require(strings.TryGetValue("Str_Running_" + key, out var text) && text.Trim().Length > 0, $"{Path.GetFileName(table)} has Str_Running_{key}.");
        }
    }

    private static void One(List<string> asked, string what, params string[] names)
    {
        Require(asked.Count == 1, $"{what} asks once, not {asked.Count} times.");
        foreach (string name in names) Require(asked[0].Contains(name), $"{what} names \"{name}\": {asked[0]}");
    }

    /// <summary>The title bar's X.</summary>
    private static void Close(MainWindow window)
    {
        DependencyObject at = (DependencyObject)window.FindName("CloseGlyph");
        while (at is not ButtonBase) at = LogicalTreeHelper.GetParent(at);
        AppDoors.Click((ButtonBase)at);
    }

    private static ConfirmDialog Question() => Application.Current.Windows.OfType<ConfirmDialog>().Last(d => d.IsVisible);

    private static List<string> Asked(Action door, bool yes, Action? whileOpen = null) => Asked(door, _ => yes, whileOpen);

    /// <summary>Runs a door and answers every question it leads to (null leaves it open). Returns what each one said.</summary>
    private static List<string> Asked(Action door, Func<string, bool?> yes, Action? whileOpen = null)
    {
        var said = new List<string>();
        var seen = new HashSet<Window>();
        Exception? failure = null;
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) =>
        {
            if (Application.Current?.Windows.OfType<ConfirmDialog>().LastOrDefault(d => d.IsVisible && d.IsLoaded && !seen.Contains(d)) is not { } dialog) return;
            seen.Add(dialog);
            try
            {
                RealAppHost.Pump(300);
                string text = ((TextBlock)dialog.FindName("HeadingText")).Text + "\n" + ((TextBlock)dialog.FindName("DetailText")).Text;
                said.Add(text);
                whileOpen?.Invoke();
                if (dialog.IsVisible && yes(text) is bool answer) AppDoors.Click((ButtonBase)dialog.FindName(answer ? "OkButton" : "CancelButton"));
            }
            catch (Exception ex) { failure ??= ex; dialog.Close(); }
        };
        timer.Start();
        // From the dispatcher, as a click arrives, so what the door awaits comes back to this thread.
        bool done = false;
        Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() =>
        {
            try { door(); }
            catch (Exception ex) { failure ??= ex; }
            finally { done = true; }
        }));
        while (!done && !Dispatcher.CurrentDispatcher.HasShutdownStarted) RealAppHost.Pump(100);
        if (!Dispatcher.CurrentDispatcher.HasShutdownStarted) RealAppHost.Pump(1500);
        timer.Stop();
        if (failure != null) throw new InvalidOperationException(failure.Message, failure);
        return said;
    }

    private static object? Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>GitHub and the new version's copy. Starting it fails the way a declined UAC prompt does, or runs WhileStarting.</summary>
    private sealed class FakeUpdates : IAboutUpdateOperations
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "KillerScan-exit-question-" + Guid.NewGuid().ToString("N"));
        internal int Downloads, Swaps;
        internal string Exe => Path.Combine(_folder, "KillerScan.exe");
        public Task<string?> CheckAsync(Version? current) => Task.FromResult<string?>(null);
        public Task<string> DownloadAsync(string tag)
        {
            Downloads++;
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Exe, "");
            return Task.FromResult(Exe);
        }
        internal Action? WhileStarting;
        public void StartSwap(string path, string version)
        {
            Swaps++;
            if (WhileStarting == null) throw new Win32Exception(1223);
            WhileStarting();
        }
        internal void CleanUp() { try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } }
    }
}
