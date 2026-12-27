// The window's own Linux half: its frame, and what the shared shell files call that is not part of this port.
using System.Windows.Input;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using KillerFamily.Compat;
using KillerFamily.Controls;
using KillerScan.Controls;
using KillerScan.Services;

namespace KillerScan.Shell;

// ---- Window frame: WindowChrome.cs, rewritten (its Windows version is Win32 calls) ----
public partial class MainWindow
{
    private void InitializeLinux()
    {
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        WindowShadow.Give(this);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);   // gray smoothing, as the Windows app draws
        HookEvents();
        TitleIcon.Source = AppIcon.Main;
        using (var icon = Avalonia.Platform.AssetLoader.Open(new Uri("avares://KillerScan/Resources/ks-icon.ico"))) Icon = new WindowIcon(icon);
        TitleBarGrid.Background = Brushes.Transparent;   // so its empty parts take the pointer
        TitleBarGrid.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || InChrome(e.Source as Visual)) return;
            if (e.ClickCount == 2) MaximizeBtn_Click(this, new RoutedEventArgs());
            else BeginMoveDrag(e);
        };
        InitializeSystemMenu();
        // The edges size the window, as wide as in MainWindow.xaml, whose own line for it isn't translated.
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { ResizeBorderThickness = new Thickness(8) });
        // Read on every hover, so the arrows follow a language switch.
        ResizeGripDots.PointerEntered += (_, _) => ResizeGripDots.Cursor = GripCorner == WindowEdge.SouthWest ? Cursors.SizeNESW : Cursors.SizeNWSE;
        Loaded += (_, _) =>
        {
            Report();
            Dispatcher.BeginInvoke(new Action(TellFailedUpdate), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        };
        FooterLink.AddClickHandler(VersionLabel, (_, _) => { ShortcutsOverlay.Visibility = System.Windows.Visibility.Collapsed; ShowAboutOverlay(); });
        // A row gets its own card and its own opening handler, as the Windows list's row style gives it.
        LocationsList.ContainerPrepared += (_, e) =>
        {
            if (e.Container.ContextMenu != null) return;
            e.Container.ContextMenu = ScanCards.Menu();
            e.Container.ContextMenuOpening += LocationRow_ContextMenuOpening;
        };
    }
    // After an update that couldn't put the new AppImage in place, the old copy says so as it opens, in the words the Windows app uses.
    private void TellFailedUpdate()
    {
        if (DemoData.Enabled || !LinuxUpdate.TakeFailedSwap(out string? version)) return;
        LinuxUpdate.FailedSwapTold = true;
        string still = string.Format(Loc("Str_UpdateResult_StillOn"), "v" + AppInfo.Version), page = Loc("Str_UpdateResult_Page"), close = Loc("Str_Sys_Close");
        var dialog = version == null ? new ConfirmDialog(still, "", page, close) : new ConfirmDialog(string.Format(Loc("Str_UpdateResult_Failed"), "v" + version), still, page, close);
        dialog.Owner = this;
        dialog.ShowDialog();
        if (dialog.Confirmed) WebLink.Open(UpdateService.ReleasesUrl);
    }
    private static bool InChrome(Visual? at)
    {
        for (; at != null; at = at.GetVisualParent())
            if (at is StyledElement e && Wpf.GetInChrome(e)) return true;
        return false;
    }
    private void MainWindow_SourceInitialized(object? sender, EventArgs e) => KillerFamily.Windowing.WorkAreaFit.Fit(this);
    private void MinimizeBtn_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeBtn_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void CloseBtn_Click(object? sender, RoutedEventArgs e) => Close();
    protected override void OnStateChanged(EventArgs e)
    {
        if (WindowState == WindowState.Maximized) WindowFrame.BorderThickness = new Thickness(0);
        else WindowFrame.SetResourceReference(Border.BorderThicknessProperty, "WindowEdgeThickness");
        UpdateCaptionGlyphs();
    }
    private void ResizeGrip_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (WindowState != WindowState.Normal || e.Pressed == null) return;
        e.Handled = true;
        BeginResizeDrag(GripCorner, e.Pressed);
    }
    // In a language that reads right to left the grip stands in the bottom left corner.
    private WindowEdge GripCorner => ResizeGripDots.FlowDirection == FlowDirection.RightToLeft ? WindowEdge.SouthWest : WindowEdge.SouthEast;
    private ColumnDefinition SidebarCol => ScaleHost.ColumnDefinitions.First(column => !column.Width.IsStar);   // it changes ends with the sidebar
    private void FadeInContent() => StartupFade.In(RootGrid);
    private void ApplyGrainTexture() => GrainTexture.Apply(this, "GrainBrush", "TitleGrainBrush", "ToolbarGrainBrush", "StatusGrainBrush", "FlyoutGrainBrush");
    private static void ApplyThemeBorder(Window _) { }   // the window draws its own frame here
    private void QueueCenterLabels(IEnumerable<Control> buttons) { }

    // ---- Start options and timings for the proof ----
    private void Report()
    {
        App.Mark("window open");
        if (App.Args.Contains("--times"))
            Avalonia.Threading.DispatcherTimer.RunOnce(() => { App.Mark("3 s later"); GC.Collect(2, GCCollectionMode.Aggressive, true, true); App.Mark("after collecting"); }, TimeSpan.FromSeconds(3));
        var work = _scanWorkspace!;
        if (App.Args.Contains("--max")) WindowState = WindowState.Maximized;
        if (App.Option("tabs") is { } tabs) SetTabPlacement(tabs != "top");
        if (App.Option("sidebar") is { } section) ShowSidebarSection(section);
        // A mistyped number is ignored, like an unknown theme, so the app still starts.
        if (App.Option("scale") is { } scale && double.TryParse(scale, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double size)) ApplyAppScale(size);
        if (App.Option("view") is { } view) ShowScanView(view);
        // What the right-click list on the dock or taskbar icon opens (Package/KillerScan.desktop).
        switch (App.Option("show"))
        {
            case "keep-alive": Watch_Click(this, new RoutedEventArgs()); break;
            case "history": HistoryButton_Click(this, new RoutedEventArgs()); break;
            case "speed": StartSpeedTest(); break;
        }
        if (App.Option("select") is { } n && int.TryParse(n, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int row)) ((DataGrid)work.FindName("ResultsGrid")!).SelectedIndex = row;
        if (App.Option("filter") is { } f) { work.FocusFilter(); ((TextBox)work.FindName("FilterInput")!).Text = f; }
#if !KSNATIVE || KSDRIVER
        if (App.Option("click") is { } clicks) _ = ClickThrough(clicks.Split(',')).ContinueWith(t => Console.WriteLine("DRIVER FAILED " + t.Exception), System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
#endif
        if (!App.Args.Contains("--autoscan")) return;
        work.HistoryRecorded += (_, _) => { foreach (var d in work.ScannedDevices) Console.WriteLine($"DEVICE {d.IpAddress}|{d.Hostname}|{(d.MacAddress.Length > 0 ? "mac" : "")}|{d.Vendor}|{d.DeviceType}|{d.OpenPortsDisplay}"); };
        work.Scan();
    }

#if !KSNATIVE || KSDRIVER
    // The menus among them: Avalonia's own list has every window, where the kit's Windows has only the app's.
    private static IReadOnlyList<Avalonia.Controls.Window> OpenWindows =>
        (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Windows ?? [];

    // Presses each named control (or x:y point) as the pointer would: through the window's own raw input, so hit testing,
    // capture and handlers all run. A right: or wheel: prefix changes the button. Test only, by reflection.
    private async Task ClickThrough(string[] targets)
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        foreach (string target in targets)
        {
        await Task.Delay(900);
        if (target.StartsWith("dump:"))
        {
            for (Visual? v = OpenWindows.SelectMany(w => w.GetVisualDescendants()).OfType<Control>().FirstOrDefault(c => c.Name == target[5..]); v != null; v = v.GetVisualParent())
                Console.WriteLine($"  {v.GetType().Name} '{(v as Control)?.Name}' {v.Bounds} want {(v as Control)?.DesiredSize} {(v as Control)?.VerticalAlignment} valid {(v as Control)?.IsArrangeValid} {(v as Control)?.IsMeasureValid}");
            continue;
        }
        if (target.StartsWith("wait:")) { await Task.Delay(int.Parse(target[5..]) * 1000); continue; }
        var typing = OpenWindows.LastOrDefault(w => w.FocusManager?.GetFocusedElement() != null && w.IsActive) ?? this;
        if (target == "key:F24") { foreach (var w in OpenWindows) Console.WriteLine($"WINDOW {w.GetType().Name} active {w.IsActive} focus {w.FocusManager?.GetFocusedElement()}"); continue; }
        if (target.StartsWith("type:"))
        {
            typing.FocusManager?.GetFocusedElement()?.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = target[5..].Replace('_', ' ').Replace('+', ',') });
            Console.WriteLine($"TYPED into {typing.FocusManager?.GetFocusedElement()}"); continue;
        }
        if (target.StartsWith("key:"))
        {
            var press = KeyGesture.Parse(target[4..]);
            foreach (var route in new[] { InputElement.KeyDownEvent, InputElement.KeyUpEvent })
                // Posted, so a dialog the key opens does not hold up the next step.
                Avalonia.Threading.Dispatcher.UIThread.Post(() => (typing.FocusManager?.GetFocusedElement() ?? typing).RaiseEvent(new KeyEventArgs { RoutedEvent = route, Key = press.Key, KeyModifiers = press.KeyModifiers, Source = typing }));
            await Task.Delay(150);
            Console.WriteLine($"KEY {press} to {typing.GetType().Name}, now on {typing.FocusManager?.GetFocusedElement()}"); continue;
        }
        string name = target; string button = "Left";
        if (name.StartsWith("right:")) { button = "Right"; name = name[6..]; }
        // drag:<name>:<dx>:<dy> carries it that far and lets go; hold: the same without letting go. glyph:<hex> is an icon button.
        Vector? carry = null; bool letGo = !name.StartsWith("hold:");
        if (name.StartsWith("drag:") || name.StartsWith("hold:")) { var d = name.Split(':'); name = d.Length > 4 ? d[1] + ":" + d[2] : d[1]; carry = new Vector(double.Parse(d[^2]), double.Parse(d[^1])); }
        bool hover = name.StartsWith("hover:"); if (hover) name = name[6..];
        string? glyph = name.StartsWith("glyph:") ? ((char)Convert.ToInt32(name[6..], 16)).ToString() : null;
        if (glyph != null) name = "glyph";
        name = name.Replace('_', ' ');
        // A menu is a window of its own, so it gets its own input; the newest one is looked in first.
        TopLevel window = this; Control? control = null; Point at = default;
        if (!name.Contains(':'))
        {
            foreach (var top in Enumerable.Reverse(KillerFamily.Compat.ContextMenu.OpenNow).SelectMany(m => m.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>().Where(p => p.IsOpen).Select(p => p.Child is { } child ? TopLevel.GetTopLevel(child) : null).Prepend(TopLevel.GetTopLevel(m))).Concat(OpenWindows.Reverse()).OfType<TopLevel>())
                if ((control = top.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => (c.Name == name || c.Uid == name || c.Tag as string == name || c is Avalonia.Controls.Button && Avalonia.Automation.AutomationProperties.GetName(c) == name || glyph != null && c is Avalonia.Controls.Button { Content: string icon } && icon == glyph || c is MenuItem { Header: string h } && h == name) && c.IsEffectivelyVisible)) != null) { window = top; break; }
            if (control == null) { Console.WriteLine($"CLICK {name}: not found"); continue; }
            at = Avalonia.VisualExtensions.TranslatePoint(control, new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        }
        else if (name.StartsWith("pop:"))   // a point inside the newest open menu
        {
            var xy = name.Split(':'); at = new Point(double.Parse(xy[1]), double.Parse(xy[2]));
            if (KillerFamily.Compat.ContextMenu.OpenNow.LastOrDefault() is { } menu && TopLevel.GetTopLevel(menu) is { } top) window = top;
        }
        else { var xy = name.Split(':'); at = new Point(double.Parse(xy[0]), double.Parse(xy[1])); }
        object impl = typeof(TopLevel).GetProperty("PlatformImpl", any)!.GetValue(window)!;
        var input = (Delegate)impl.GetType().GetInterfaces().First(i => i.Name == "ITopLevelImpl").GetProperty("Input")!.GetValue(impl)!;
        var asm = typeof(InputElement).Assembly;
        var type = asm.GetType("Avalonia.Input.Raw.RawPointerEventType")!;
        var mouse = Activator.CreateInstance(asm.GetType("Avalonia.Input.MouseDevice")!, any | System.Reflection.BindingFlags.OptionalParamBinding, null, new object?[] { Type.Missing }, null)!;
        var root = input.Target!.GetType().GetInterfaces().Any(i => i.Name == "IInputRoot") ? input.Target : typeof(TopLevel).GetProperty("InputRoot", any)!.GetValue(window);
        var make = asm.GetType("Avalonia.Input.Raw.RawPointerEventArgs")!.GetConstructors(any).First(c => c.GetParameters() is { Length: 6 } p && p[4].ParameterType == typeof(Point));
        void Send(string kind, Point at, RawInputModifiers held) =>
            input.DynamicInvoke(make.Invoke([mouse, (ulong)Environment.TickCount64, root, Enum.Parse(type, kind), at, held]));
            Send("Move", at, RawInputModifiers.None);
            if (hover) { Console.WriteLine($"HOVER {target} at {at.X:0},{at.Y:0}"); continue; }
            Send(button + "ButtonDown", at, button == "Left" ? RawInputModifiers.LeftMouseButton : RawInputModifiers.RightMouseButton);
            for (int step = 1; carry is { } far && step <= 12; step++) { Send("Move", at + far * step / 12, RawInputModifiers.LeftMouseButton); await Task.Delay(40); }
            if (!letGo) { Console.WriteLine($"HELD {name}"); continue; }
            if (carry is { } moved) at += moved;
            // Posted, because a click that opens a dialog does not return until the dialog closes.
            Avalonia.Threading.Dispatcher.UIThread.Post(() => Send(button + "ButtonUp", at, RawInputModifiers.None));
            await Task.Delay(400);
            Console.WriteLine($"CLICK {target} at {at.X:0},{at.Y:0}: state {WindowState}, sidebar {SidebarCol.ActualWidth:0}, menus {KillerFamily.Compat.ContextMenu.OpenNow.Count}, status '{StatusText.Text}'");
            foreach (var p in KillerFamily.Compat.ContextMenu.OpenNow.SelectMany(m => m.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>()).Where(p => p.IsOpen)) Console.WriteLine($"  POPUP at {Avalonia.VisualExtensions.PointToScreen(TopLevel.GetTopLevel(p.Child!)!, default)} offset {p.HorizontalOffset} {p.VerticalOffset}");
            foreach (var m in KillerFamily.Compat.ContextMenu.OpenNow) Console.WriteLine($"  MENU {m.Bounds} items {m.ItemCount} at {(TopLevel.GetTopLevel(m) is { } top ? Avalonia.VisualExtensions.PointToScreen(top, default) + " " + top.ClientSize : "no window")}");
        }
    }
#endif
}

public partial class MainWindow
{
    /// <summary>The shared window wires this to the portable badge, which Linux never shows:
    /// the package manager installs the app.</summary>
    private void Install_Click(object sender, RoutedEventArgs e) { }
    /// <summary>A tool that is not installed is named in a dialog instead of ending the app.</summary>
    private void StartTool(Action start)
    {
        try { start(); }
        catch (Exception ex) when (ex is FileNotFoundException or System.ComponentModel.Win32Exception) { ConfirmDialog.ShowNotice(ex.Message, this); }
    }
}
