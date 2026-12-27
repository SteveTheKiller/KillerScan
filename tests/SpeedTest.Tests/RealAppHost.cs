using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using KillerScan;
using KillerScan.Shell;

/// <summary>
/// Builds KillerScan the way it starts for real: new App(), its own InitializeComponent, then App.OnStartup
/// itself with this process's command line, which must carry --demo (KillerScan.exe --demo, screenshot mode).
/// The only differences are the ones a fresh Windows account has: settings live in a throwaway registry key
/// and Locations in a temp folder. Tests then act through the app's own doors (its buttons, tabs and
/// shortcuts) and read what it shows.
///
/// Pictures are of that window only: Capture renders the whole main window, or the whole popup it opened
/// (a menu from its own button), and refuses anything else, so a control a test built or rearranged can
/// never become a picture. The host refuses to start on the user's own desktop, so no window ever opens
/// on Steve's screen (scratch hidden-run.ps1 gives it a hidden one, as for every window test).
/// </summary>
internal static class RealAppHost
{
    [DllImport("advapi32.dll")] private static extern int RegOverridePredefKey(IntPtr key, IntPtr replacement);
    [DllImport("user32.dll")] private static extern IntPtr GetThreadDesktop(int threadId);
    [DllImport("kernel32.dll")] private static extern int GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetUserObjectInformation(IntPtr handle, int index, StringBuilder? info, int length, out int needed);

    /// <summary>The window App startup opened. Nothing else can be captured.</summary>
    internal static MainWindow Window { get; private set; } = null!;

    /// <param name="minutes">How long the whole run may take before it counts as hung.</param>
    internal static void Run(Action<MainWindow> check, int minutes = 5)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            string scratch = "Software\\KillerScan-RealApp-" + Guid.NewGuid().ToString("N");
            var currentUser = new IntPtr(unchecked((int)0x80000001));
            using var registry = Registry.CurrentUser.CreateSubKey(scratch);
            string locations = Path.Combine(Path.GetTempPath(), "KillerScan-real-locations-" + Guid.NewGuid().ToString("N"));
            string motif = Path.Combine(Path.GetTempPath(), "KillerScan-real-motif-" + Guid.NewGuid().ToString("N"));
            try
            {
                string desktop = DesktopName();
                if (string.Equals(desktop, "Default", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The real app opens a real window: run this on a hidden desktop (scratch hidden-run.ps1), never the Default one.");
                if (RegOverridePredefKey(currentUser, registry.Handle.DangerousGetHandle()) != 0)
                    throw new InvalidOperationException("Could not isolate the app's settings.");
                KillerScan.Services.LocationService.Root = locations;
                // A fresh account has no Trash Polka cache yet, and the user's own one stays untouched. The app's idle
                // prewarm starts this exe as the cache builder, which Program hands to the app's builder like KillerScan.exe.
                KillerScan.Controls.MotifDiskCache.Root = motif;

                // In reality KillerScan.exe is the entry assembly, so pack://application: is its resources.
                // WPF fixes it to the entry assembly the first time anything asks, so it may already hold the test exe.
                if (Application.ResourceAssembly != typeof(App).Assembly)
                    typeof(Application).GetField("_resourceAssembly", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                        .SetValue(null, typeof(App).Assembly);
                // The generated Main does exactly this before Run(). Application's constructor queues Startup on the
                // dispatcher, so the first pump runs App.OnStartup with this process's command line, as a launch does.
                var app = new App();
                app.InitializeComponent();
                Pump(1500);
                var mains = Application.Current.Windows.OfType<MainWindow>().ToList();
                if (mains.Count != 1 || app.MainWindow is not MainWindow main)
                    throw new InvalidOperationException($"App startup opened {mains.Count} main windows; a launch opens one.");
                if (!KillerScan.Services.DemoData.Enabled)
                    throw new InvalidOperationException("The app started without --demo, so it would show this machine's real network. Pass --demo after the test switch.");
                Window = main;
                if (!Window.IsLoaded || !Window.IsVisible) throw new InvalidOperationException("The main window did not open.");
                // In the app every click and key runs inside the dispatcher, which gives its code this context. The check
                // calls the same code from outside it, where answers from a worker would come back on the worker's thread.
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                check(Window);
            }
            catch (Exception ex) { failure = ex; }
            finally
            {
                RegOverridePredefKey(currentUser, IntPtr.Zero);
                try { Registry.CurrentUser.DeleteSubKeyTree(scratch); } catch { }
                Dispatcher.CurrentDispatcher.InvokeShutdown();
                // A prewarm child may still hold the motif folder for a moment; a leftover temp folder is harmless.
                foreach (string folder in new[] { locations, motif })
                    try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        // A hung app must not keep the test alive after the limit below has failed it.
        thread.IsBackground = true;
        thread.Start();
        if (!thread.Join(TimeSpan.FromMinutes(minutes))) throw new TimeoutException($"The real app checks did not finish within {minutes} minutes.");
        if (failure != null) throw new InvalidOperationException("Real app check failed.", failure);
    }

    /// <summary>Lets the app's own dispatcher run: layout, animations, timers.</summary>
    internal static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    /// <summary>
    /// A render of the whole main window, or of a whole popup the app opened (a menu's own window).
    /// Throws for anything else, so a control built or rearranged by a test can never become a picture.
    /// </summary>
    internal static BitmapSource Capture(Visual shown)
    {
        if (PresentationSource.FromVisual(shown) is not HwndSource source)
            throw new InvalidOperationException("Only something the app has on screen can be captured; this has no window.");
        bool main = ReferenceEquals(source.RootVisual, Window);
        bool popup = !main && source.RootVisual is FrameworkElement root
            && root.GetType().Name == "PopupRoot" && IsOwnedByWindow(source.Handle);
        // A dialog the app opened from its own door: a window it owns, shown by the app's thread.
        bool dialog = !main && source.RootVisual is System.Windows.Window owned && OwnedByMain(owned) && IsOwnedByWindow(source.Handle);
        if (!main && !popup && !dialog)
            throw new InvalidOperationException("Only the app's own main window, a popup it opened or a dialog it owns can be captured.");
        Pump(100);
        // The whole window or popup, never a piece lifted out of it: what the real app drew, as it drew it.
        var whole = (FrameworkElement)source.RootVisual;
        var dpi = VisualTreeHelper.GetDpi(whole);
        int width = (int)Math.Ceiling(whole.ActualWidth * dpi.DpiScaleX), height = (int)Math.Ceiling(whole.ActualHeight * dpi.DpiScaleY);
        if (width <= 0 || height <= 0) throw new InvalidOperationException("The window has no size to capture.");
        var image = new RenderTargetBitmap(width, height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        image.Render(whole);
        image.Freeze();
        var pixels = new int[width * height];
        image.CopyPixels(pixels, width * 4, 0);
        if (pixels.All(p => p == pixels[0])) throw new InvalidOperationException("The window drew nothing: a blank picture is a failure, not a result.");
        return image;
    }

    internal static void Save(BitmapSource image, string? folder, string name)
    {
        if (folder == null) return;
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }

    // A popup belongs to the app when the app's own thread made it: WPF popups are top-level windows.
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr hwnd, out int processId);
    private static bool IsOwnedByWindow(IntPtr popup) =>
        GetWindowThreadProcessId(popup, out _) == GetWindowThreadProcessId(new WindowInteropHelper(Window).Handle, out _);

    private static bool OwnedByMain(System.Windows.Window window)
    {
        for (var owner = window.Owner; owner != null; owner = owner.Owner)
            if (ReferenceEquals(owner, Window)) return true;
        return false;
    }

    internal static string DesktopName()
    {
        IntPtr desktop = GetThreadDesktop(GetCurrentThreadId());
        GetUserObjectInformation(desktop, 2, null, 0, out int needed);
        var name = new StringBuilder(Math.Max(needed, 64));
        GetUserObjectInformation(desktop, 2, name, name.Capacity * 2, out _);
        return name.ToString();
    }
}
