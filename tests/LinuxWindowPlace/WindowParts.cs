using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;
using Cursors = KillerFamily.Compat.Cursors;
using MainWindow = KillerScan.Shell.MainWindow;

// Parts of the Linux window that once differed from the Windows one, each checked on the real window.
internal static class WindowParts
{
    internal static void Run()
    {
        TranslationLoadsWithoutWatchers();
        FadesIn();
        var window = Open(640, 420);
        // Wide enough for both scroll bars.
        var column = Table(window).Columns.First(one => one.SortMemberPath == "IpSortKey");
        double narrow = column.MinWidth;
        column.MinWidth = 400;
        Program.Wait(300);
        CornerMatchesTheScrollBars(window);
        ScrollBarsLookAsOnWindows(window);
        column.MinWidth = narrow;
        FilterSaysWhatItIs(window);
        WheelMovesAsOnWindows(window);
        BlankCellsAreReadAsUnknown(window);
        SwitchComesBeforeDismiss(window);
        MenuKeysOpenTheCard(window);
        DialogsFollowTheAppSize(window);
        SelectedWordsCanBeRead(window);
        Close(window);
        FilterCoversNothing();
        ClosedWindowKeepsItsPlace();
        EdgesSizeTheWindow();
        ArrowKeysSizeAndMoveTheWindow();
        SecondClickClosesTheMenu();
        TerminalLoadsOnlyItsFonts();
        EveryAppsKeysWork();
        HeadingsStandOverTheirColumns();
        SettingsColumnsAreEven();
        LightTypesCanBeRead();
        RailHidesAndComesBack();
        SidebarGrowsWithTheApp();
        NewPlaceIsASplitButton();
        SubmenusOpenOnTheirSide();
        OpenLanguageMenuChangesSides();
        FailedUpdateIsTold();
        AppImageUpdateIsTold();
        PackageUpdateIsTold();   // the last one, because from then on this program is no longer the one on the disk
    }

    [System.Runtime.InteropServices.DllImport("libc")] private static extern int inotify_init();
    [System.Runtime.InteropServices.DllImport("libc")] private static extern int close(int file);

    // --lang-file watches the file for saves. An account that has no file watchers left still gets its translation.
    private static void TranslationLoadsWithoutWatchers()
    {
        string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "killerscan-translation.xaml");
        System.IO.File.WriteAllText(file, """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:sys="clr-namespace:System;assembly=mscorlib">
              <sys:String x:Key="Str_Btn_Cancel">Not now, thanks</sys:String>
            </ResourceDictionary>
            """);
        var taken = new List<int>();
        string problem = "";
        bool full = false;
        try
        {
            // Straight from the system, because each of .NET's own brings a thread along and an account may have thousands.
            while (!full && taken.Count < 100000)
            {
                int one = inotify_init();
                if (one < 0) full = true; else taken.Add(one);
            }
            LocaleManager.ExternalFile = file;
            try { LocaleManager.Initialize(); }
            catch (Exception error) { problem = error.GetType().Name + ": " + error.Message; }
        }
        finally
        {
            foreach (int one in taken) close(one);
        }
        string shown = Avalonia.Application.Current!.TryFindResource("Str_Btn_Cancel", out object? text) ? text as string ?? "" : "nothing";
        Program.Check("a translation file loads when no file watchers are left", full && problem == "" && shown == "Not now, thanks", $"all taken {full}, shown \"{shown}\", {problem}");
        LocaleManager.ExternalFile = null;
        LocaleManager.Initialize();
        System.IO.File.Delete(file);
    }

    // In the picture the window draws, for the filter, which fills a selection in its own strength.
    private static unsafe void SelectedWordsCanBeRead(MainWindow window)
    {
        var page = Page(window);
        var box = page.FindControl<TextBox>("FilterInput")!;
        var before = ThemeManager.Current;
        var wrong = new List<string>();
        // Large, so a letter's strokes have pixels of their full color.
        window.ApplyAppScale(2);
        foreach (Theme theme in Enum.GetValues<Theme>())
        {
            ThemeManager.Apply(theme);
            page.FocusFilter();
            Until(() => { box.Focus(); return box.IsKeyboardFocusWithin; });
            box.Text = "HH";
            box.SelectAll();
            Program.Wait(300);
            var words = box.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.TextPresenter>().First();
            var area = new Rect(0, 0, words.TextLayout.WidthIncludingTrailingWhitespace, words.TextLayout.Height)
                .TransformToAABB(words.TransformToVisual(window)!.Value).Deflate(3);
            using var shot = window.CaptureRenderedFrame()!;
            if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is { Length: > 0 } folder)
                shot.Save(System.IO.Path.Combine(folder, $"selected-linux-{theme}.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            using var pixels = shot.Lock();
            bool red = pixels.Format == Avalonia.Platform.PixelFormat.Rgba8888;
            var colors = new Dictionary<Color, int>();
            for (int y = (int)area.Top; y < area.Bottom; y++)
                for (int x = (int)area.Left; x < area.Right; x++)
                {
                    byte* at = (byte*)pixels.Address + y * pixels.RowBytes + x * 4;
                    var color = Color.FromRgb(at[red ? 0 : 2], at[1], at[red ? 2 : 0]);
                    colors[color] = colors.GetValueOrDefault(color) + 1;
                }
            var fill = colors.MaxBy(one => one.Value).Key;
            double best = colors.Where(one => one.Value >= 8).Max(one => ColorContrast.Contrast(one.Key, fill));
            if (best < 4.5) wrong.Add($"{theme} {best:F1}:1 on {fill}");
        }
        Program.Check("selected words in the filter can be read in every theme", wrong.Count == 0, string.Join(", ", wrong));
        page.ClearFilter();
        ThemeManager.Apply(before);
        window.ApplyAppScale(1);
    }

    // KillerScan's own dialogs are as much larger as the app is. The kit's checks cover the question box and the file picker.
    private static void DialogsFollowTheAppSize(MainWindow window)
    {
        var dialogs = new (string Name, Func<KillerFamily.Compat.Window> Make)[]
        {
            ("App Settings", () => new AppSettingsDialog()),
            ("Rename", () => new InputDialog("Rename device", "192.168.1.20", "Name:", "printer", "Save", "Cancel")),
            ("History settings", () => new HistorySettingsDialog(new HistoryRetention(HistoryRetentionMode.SaveAll, 100, 30), _ => true)),
            ("Terminal font", () => new TerminalFontDialog("Consolas", 11)),
        };
        foreach (var (name, make) in dialogs)
        {
            Size At(double scale)
            {
                window.ApplyAppScale(scale);
                Size size = default;
                var dialog = make();
                dialog.Owner = window;
                DispatcherTimer.RunOnce(() => { size = dialog.ClientSize; dialog.Close(); }, TimeSpan.FromMilliseconds(700));
                // As the app does: each has a ShowDialog of its own.
                switch (dialog)
                {
                    case AppSettingsDialog one: one.ShowDialog(); break;
                    case InputDialog one: one.ShowDialog(); break;
                    case HistorySettingsDialog one: one.ShowDialog(); break;
                    case TerminalFontDialog one: one.ShowDialog(); break;
                }
                Program.Wait(300);
                return size;
            }
            Size plain = At(1), large = At(1.5), again = At(1);
            Program.Check($"{name} follows the app size", Math.Abs(large.Width / plain.Width - 1.5) < .04 && Math.Abs(large.Height / plain.Height - 1.5) < .06 && again == plain,
                $"{plain} at 100%, {large} at 150%, {again} back at 100%");
        }
        window.ApplyAppScale(1);
    }

    private static MainWindow Open(int width, int height)
    {
        KillerScan.App.SetSetting("WindowPlacement", $"200,100,{width},{height},0");
        var window = new MainWindow();
        window.Show();
        Program.Wait(1500);
        return window;
    }

    private static void Close(MainWindow window)
    {
        window.Close();
        Program.Wait(200);
    }

    // Every edge and corner sizes the window and shows its arrows, in both reading directions, but for the corner the close
    // button fills. The grip pulls the corner it stands in.
    private static void EdgesSizeTheWindow()
    {
        var window = Open(1000, 700);
        foreach (var language in new[] { Locale.EnUS, Locale.FaIR })
        {
            LocaleManager.Apply(language);
            Program.Wait(1200);
            string there = language == Locale.EnUS ? "" : ", in Persian";
            double w = window.Bounds.Width, h = window.Bounds.Height;
            foreach (var (what, at, arrows) in new[]
            {
                ("left edge", new Point(2, 300), Cursors.SizeWE), ("right edge", new Point(w - 2, 300), Cursors.SizeWE),
                ("top edge", new Point(w / 2, 1), Cursors.SizeNS), ("bottom edge", new Point(w / 2, h - 2), Cursors.SizeNS),
                ("top left corner", new Point(1, 1), Cursors.SizeNWSE), ("top right corner", new Point(w - 1, 1), Cursors.SizeNESW),
                ("bottom left corner", new Point(2, h - 2), Cursors.SizeNESW), ("bottom right corner", new Point(w - 2, h - 2), Cursors.SizeNWSE),
            })
            {
                window.MouseMove(at);
                if (what == (language == Locale.FaIR ? "top left corner" : "top right corner"))
                {
                    // The button is square and reaches right into the corner, so a click there closes the window.
                    var button = (window.InputHitTest(at) as Visual)?.GetSelfAndVisualAncestors().OfType<Button>().FirstOrDefault();
                    bool closes = button?.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Name == "CloseGlyph") == true;
                    Program.Check($"the {what} is the close button's{there}", closes && window.Cursor == null, $"there is {button?.Name ?? button?.ToString() ?? "no button"}, the pointer is {window.Cursor?.ToString() ?? "the usual arrow"}");
                    continue;
                }
                Program.Check($"the {what} sizes the window{there}", window.Cursor == arrows, $"the pointer is {window.Cursor?.ToString() ?? "the usual arrow"}");
            }
            window.MouseMove(new Point(w / 2, h / 2));
            Program.Check($"the middle of the window doesn't size it{there}", window.Cursor == null, $"the pointer is {window.Cursor}");

            // The inner part of the grip lies past the edge, so there it answers for itself.
            var grip = window.FindControl<Canvas>("ResizeGripDots")!;
            var inner = grip.TranslatePoint(new Point(3, 3), window)!.Value;
            window.MouseMove(inner);
            bool left = inner.X < w / 2;
            Program.Check($"the grip pulls its own corner{there}", left == (language == Locale.FaIR) && grip.Cursor == (left ? Cursors.SizeNESW : Cursors.SizeNWSE),
                $"it stands {(left ? "left" : "right")} at {inner}, its pointer is {grip.Cursor}");
        }
        // A maximized window has no edges to pull.
        LocaleManager.Apply(Locale.EnUS);
        window.WindowState = WindowState.Maximized;
        Program.Wait(400);
        window.MouseMove(new Point(2, 300));
        Program.Check("a maximized window's edge doesn't size it", window.Cursor == null, $"the pointer is {window.Cursor}");
        Close(window);
    }

    // After Size and Move on the window card the arrow keys do it, as on Windows. Enter keeps it, and Esc puts the window back.
    private static void ArrowKeysSizeAndMoveTheWindow()
    {
        var window = Open(1000, 700);
        void Press(Key key, PhysicalKey physical, RawInputModifiers held = RawInputModifiers.None)
        {
            window.KeyPress(key, held, physical, null);
            window.KeyRelease(key, held, physical, null);
            Program.Wait(60);
        }
        ContextMenu? Card() => typeof(MainWindow).GetField("_sysMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window) as ContextMenu;
        void Choose(string tile)
        {
            Press(Key.Space, PhysicalKey.Space, RawInputModifiers.Alt);
            Until(() => Card() is { IsOpen: true });
            Program.Wait(300);
            var press = Card()!.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == tile));
            Program.Check($"the window card has {tile}", press != null, "it doesn't");
            press?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Until(() => Card()?.IsOpen != true);
        }
        var (size, place) = (window.ClientSize, window.Position);
        Choose("Size");
        Press(Key.Right, PhysicalKey.ArrowRight);
        Press(Key.Down, PhysicalKey.ArrowDown);
        Press(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.Control);
        Program.Check("the arrow keys size the window, a pixel at a time with Ctrl", window.ClientSize == new Size(size.Width + 10, size.Height + 11), $"{size} became {window.ClientSize}");
        Press(Key.Escape, PhysicalKey.Escape);
        Program.Check("Esc puts its size back", window.ClientSize == size, $"{size} became {window.ClientSize}");
        Choose("Move");
        Press(Key.Left, PhysicalKey.ArrowLeft);
        Press(Key.Enter, PhysicalKey.Enter);
        Press(Key.Left, PhysicalKey.ArrowLeft);   // the window has its keys again
        Program.Check("the arrow keys move the window until Enter", window.Position == place.WithX(place.X - 10), $"{place} became {window.Position}");
        Close(window);
    }

    // Autohide rail: the window opens without its icons, and they come over the results when the mouse rests at that edge.
    private static void RailHidesAndComesBack()
    {
        KillerScan.App.SetSetting("SidebarRailAutohide", "1");
        foreach (string side in new[] { "Left", "Right" })
        {
            KillerScan.App.SetSetting("SidebarSide", side);
            var window = Open(1000, 700);
            var strip = window.FindControl<Control>("SidebarToggleStrip")!;
            Rect Pane() => Program.OnScreen(window.FindControl<Control>("DevicesPane")!);
            var alone = Pane();
            double edge = side == "Left" ? alone.Left - window.Position.X : window.Position.X + window.Width - alone.Right;
            Program.Check($"the rail on the {side} starts away", strip.Opacity == 0 && edge < 8, $"opacity {strip.Opacity}, the results are {edge} from the edge");
            double x = side == "Left" ? 2 : window.Width - 2;
            window.MouseMove(new Point(x, 301)); window.MouseMove(new Point(x, 300));
            Until(() => strip.Opacity == 1);
            Program.Wait(400);
            var rail = Program.OnScreen(strip);
            double from = side == "Left" ? rail.Left - window.Position.X : window.Position.X + window.Width - rail.Right;
            Program.Check($"the rail on the {side} comes out over the results", strip.Opacity == 1 && Math.Abs(from) <= 2 && Pane() == alone, $"opacity {strip.Opacity}, {from} from the edge, results {alone} became {Pane()}");
            window.MouseMove(new Point(500, 300));
            Until(() => strip.Opacity == 0);
            Program.Check($"the rail on the {side} goes again", strip.Opacity == 0 && Pane() == alone, $"opacity {strip.Opacity}");
            // Open and folded again.
            var toggle = window.FindControl<Button>("SidebarToggleBtn")!;
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Program.Wait(600);
            Program.Check($"the sidebar on the {side} opens beside the results", strip.Opacity == 1 && Pane().Width < alone.Width - 100, $"results {Pane()}");
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Program.Wait(400);
            Until(() => strip.Opacity == 0);
            Program.Check($"the sidebar on the {side} folds and the rail goes with it", strip.Opacity == 0 && Pane() == alone, $"opacity {strip.Opacity}, results {alone} became {Pane()}");
            Close(window);
        }
        KillerScan.App.SetSetting("SidebarRailAutohide", "0");
        KillerScan.App.SetSetting("SidebarSide", "Left");
    }

    // The sidebar and its icons grow with the app size, open and folded, and the results stay beside them. In a low window
    // the icons stop growing before they reach the chevron. What the Place card's rows say at the right ends in one line.
    private static void SidebarGrowsWithTheApp()
    {
        var window = Open(1500, 1000);
        T Part<T>(string name) where T : Control => window.FindControl<T>(name)!;
        Rect On(string name) => Program.OnScreen(Part<Control>(name));
        void Press(string name, int wait) { Part<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Program.Wait(wait); }
        double rowAt100 = 0, openAt100 = 0;
        foreach (double size in new[] { 1.0, 1.25, 2.0, 1.0 })
        {
            window.ApplyAppScale(size); Program.Wait(500);
            Rect icon = On("SettingsButton"), pane = On("DevicesPane");
            Program.Check($"the rail grows at {size * 100}%", Math.Abs(icon.Width - 28 * size) < 1.1 && Math.Abs(pane.Left - window.Position.X - 32 * size) < 2, $"the icon is {icon.Width} wide, the results start at {pane.Left - window.Position.X}");
            Press("LocationsButton", 900);
            var row = Program.OnScreen(Part<ListBox>("LocationsList").ContainerFromIndex(0)!);
            double open = On("DevicesPane").Left - window.Position.X;
            if (rowAt100 == 0) { rowAt100 = row.Height; openAt100 = open; }
            Program.Check($"the open sidebar grows at {size * 100}%", Math.Abs(row.Height - rowAt100 * size) < 1.6 * size && Math.Abs(open - openAt100 * size) < 4 && row.Right <= On("SettingsButton").Left + 1,
                $"the row is {row.Height} high, the results start at {open}, at 100% {rowAt100} and {openAt100}, the row ends at {row.Right}, the icon starts at {On("SettingsButton").Left}");
            Picture($"places-{size * 100}");
            Press("HistoryButton", 700);
            var speeds = Part<ListBox>("HistoryList").GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsVisible && text.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Any(run => run.Text?.EndsWith("Mbps") == true) == true).ToList();
            Program.Check($"no speed is cut off at {size * 100}%", speeds.Count > 0 && speeds.All(text => text.TextLayout.TextLines.All(line => !line.HasCollapsed)), $"{speeds.Count} speed tests, {speeds.Count(text => text.TextLayout.TextLines.Any(line => line.HasCollapsed))} cut off");
            Picture($"history-{size * 100}");
            Press("SidebarToggleBtn", 900);
            Program.Check($"the folded sidebar at {size * 100}%", Math.Abs(On("DevicesPane").Left - pane.Left) < 1.1, $"the results start at {On("DevicesPane").Left}, before {pane.Left}");
        }
        window.ApplyAppScale(2); window.Height = 560; Program.Wait(700);
        var first = Program.OnScreen(Part<StackPanel>("RailButtons").Children.First(one => one.IsVisible));
        Program.Check("the rail fits a low window", first.Top >= On("SidebarToggleBtn").Bottom - 1 && On("SettingsButton").Bottom <= On("RailGround").Bottom + 1 && On("SettingsButton").Width is >= 28 and < 56,
            $"the first icon starts at {first.Top}, the chevron ends at {On("SidebarToggleBtn").Bottom}, an icon is {On("SettingsButton").Width} wide");
        window.ApplyAppScale(1); Program.Wait(500);

        var location = Page(window).FindControl<Button>("LocationButton")!;
        location.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Program.Wait(700);
        var details = location.ContextMenu!.GetVisualDescendants().OfType<DetailMenuItem>()
            .Select(one => one.GetVisualDescendants().OfType<TextBlock>().First(text => text.Name == "Gesture")).Where(text => text.IsVisible).ToList();
        var ends = details.Select(text => (text.Text, Box: Program.OnScreen(text))).ToList();
        string seen = string.Join(", ", ends.Select(one => $"\"{one.Text}\" {one.Box.Left:0.#} to {one.Box.Right:0.#}"));
        Program.Check("the Place card's details end in one line", ends.Count >= 1 && ends.Max(one => one.Box.Right) - ends.Min(one => one.Box.Right) < 1.5 && details.All(text => text.HorizontalAlignment == Avalonia.Layout.HorizontalAlignment.Right), seen);
        Close(window);

        void Picture(string name)
        {
            if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
            using var shot = window.CaptureRenderedFrame()!;
            shot.Save(System.IO.Path.Combine(folder, $"sidebar-linux-{name}.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }
    }

    // New Place and its arrow half above the Places: the words show in full in every language, also in the narrowest
    // sidebar, and the arrow opens a card with New Place and Import Place under it. A second click closes it.
    private static void NewPlaceIsASplitButton()
    {
        var window = Open(1500, 1000);
        var add = window.FindControl<Button>("NewLocationButton")!;
        if (window.FindControl<Button>("NewLocationMenuButton") is not { } arrow || window.FindControl<TextBlock>("NewLocationLabel") is not { } label)
        {
            Program.Check("New Place has an arrow half", false, "there is none");
            Close(window);
            return;
        }
        window.FindControl<Button>("LocationsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Program.Wait(900);
        var grip = window.FindControl<Avalonia.Controls.Primitives.Thumb>("SidebarResizeGrip")!;
        foreach (bool dragged in new[] { false, true })
            foreach (double size in new[] { 1.0, 1.25 })
            {
                window.ApplyAppScale(size); Program.Wait(300);
                var cut = new List<string>();
                foreach (Locale language in Enum.GetValues<Locale>())
                {
                    LocaleManager.Apply(language);
                    Program.Wait(40);
                    if (dragged) { grip.RaiseEvent(new Avalonia.Input.VectorEventArgs { RoutedEvent = Avalonia.Controls.Primitives.Thumb.DragDeltaEvent, Vector = new Vector(-400, 0) }); Program.Wait(40); }
                    double room = add.Bounds.Width;
                    add.InvalidateMeasure();
                    add.Measure(Size.Infinity);
                    double needs = add.DesiredSize.Width;
                    add.InvalidateMeasure();
                    Program.Wait(20);
                    if (label.Text != LocaleManager.Loc("Str_Loc_NewTitle") || needs > room + 0.5) cut.Add($"{language} \"{label.Text}\" needs {needs:0.#} of {room:0.#}");
                    string heading = window.FindControl<TextBlock>("SidebarHeading")!.Text ?? "", fold = (ToolTip.GetTip(window.FindControl<Button>("SidebarToggleBtn")!) as string) ?? "";
                    if (heading != LocaleManager.Loc("Str_Loc_ManageTitle")) cut.Add($"{language} heads the Places \"{heading}\"");
                    if (!fold.StartsWith(LocaleManager.Loc("Str_TT_CollapseSidebar"))) cut.Add($"{language} says \"{fold}\" on the open sidebar's arrow");
                    if (language is Locale.EnUS or Locale.PlPL or Locale.FaIR) Picture($"{size * 100}-{language}{(dragged ? "-narrow" : "")}");
                }
                Program.Check($"New Place shows its words in every language at {size * 100}%{(dragged ? " in the narrowest sidebar" : "")}", cut.Count == 0, string.Join(", ", cut));
            }
        LocaleManager.Apply(Locale.EnUS);
        foreach (double size in new[] { 1.0, 1.25, 2.0 })
        {
            window.ApplyAppScale(size); Program.Wait(500);
            Rect one = Program.OnScreen(add), two = Program.OnScreen(arrow);
            Program.Check($"New Place's two halves at {size * 100}%", Math.Abs(one.Height - 30 * size) < 1.1 && Math.Abs(two.Height - 30 * size) < 1.1 && Math.Abs(two.Left - one.Right - size) < 1.1, $"New Place is at {one}, the arrow at {two}");
            var states = new List<bool>();
            for (int click = 0; click < 3; click++)
            {
                var at = arrow.TranslatePoint(new Point(arrow.Bounds.Width / 2, arrow.Bounds.Height / 2), window)!.Value;
                window.MouseMove(at); window.MouseDown(at, MouseButton.Left); window.MouseUp(at, MouseButton.Left);
                Program.Wait(500);
                states.Add(arrow.ContextMenu?.IsOpen == true);
            }
            Program.Check($"a second click on New Place's arrow closes its card at {size * 100}%", states.SequenceEqual([true, false, true]), $"open after each click: {string.Join(", ", states)}");
            var words = arrow.ContextMenu!.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
            Program.Check($"the card has New Place and Import Place at {size * 100}%", words.Contains("New Place") && words.Contains("Import Place"), string.Join(", ", words));
            var card = Program.OnScreen(arrow.ContextMenu!.GetVisualDescendants().OfType<Control>().First(one => one.Name == "MenuRoot"));
            Program.Check($"the card opens under the arrow at {size * 100}%", card.Top - two.Bottom is > -1 and < 6 && card.Left < two.Right && card.Right > two.Left, $"the arrow is at {two}, the card at {card}");
            Picture($"card-{size * 100}");
            arrow.ContextMenu!.Close(); Program.Wait(300);
        }
        window.ApplyAppScale(1); Program.Wait(300);
        Close(window);

        void Picture(string name)
        {
            if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
            using var shot = window.CaptureRenderedFrame()!;
            shot.Save(System.IO.Path.Combine(folder, $"new-place-linux-{name}.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }
    }

    // Waits until something has happened, however busy the computer is. What never happens fails its check.
    internal static void Until(Func<bool> done)
    {
        for (int step = 0; step < 100 && !done(); step++) Program.Wait(50);
    }

    // The window's content comes up from nothing in a moment, as on Windows, and always ends fully drawn.
    private static void FadesIn()
    {
        KillerScan.App.SetSetting("WindowPlacement", "200,100,1000,700,0");
        var window = new MainWindow();
        var content = window.FindControl<Control>("RootGrid")!;
        var seen = new List<double>();
        content.PropertyChanged += (_, e) => { if (e.Property == Visual.OpacityProperty) seen.Add(content.Opacity); };
        window.Show();
        Until(() => seen.Any(value => value < 1) && content.Opacity == 1);
        Program.Check("the window fades in", seen.Any(value => value < 1) && content.Opacity == 1, $"opacity went {string.Join(", ", seen.Select(value => value.ToString("0.##")))}");
        Close(window);
    }

    // The square between the device table's two scroll bars has their color, not one of the toolkit's.
    private static void CornerMatchesTheScrollBars(MainWindow window)
    {
        var corner = Table(window).GetVisualDescendants().OfType<Rectangle>().FirstOrDefault(part => part.Name == "PART_BottomRightCorner");
        window.TryFindResource("ScrollTrackBrush", window.ActualThemeVariant, out object? track);
        Program.Check("the corner between the scroll bars has their color", corner is { IsEffectivelyVisible: true } && corner.Bounds.Width > 0 && track is IBrush && Same(corner.Fill, (IBrush)track),
            $"it is {corner?.Fill}, the scroll bars {track}, shown {corner?.IsEffectivelyVisible}");
    }

    // The device table keeps exactly the bar's width for its scroll bar, so the bar stands at the table's edge and the rows run up to
    // it. In 98SE the arrows are Windows' own: 1, 3 and 5 pixels at 100%, and whole pixels of one color at any other size.
    private static void ScrollBarsLookAsOnWindows(MainWindow window)
    {
        var scale = typeof(MainWindow).GetMethod("ApplyAppScale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var before = ThemeManager.Current;
        foreach (var (theme, width) in new[] { (Theme.SE98, 16), (Theme.Dark, 12), (Theme.Light, 12) })
        {
            ThemeManager.Apply(theme);
            foreach (var (display, size) in new[] { (1.0, 1.0), (1.25, 1.0), (1.5, 1.0), (2.0, 1.0), (1.0, 1.25), (1.5, 1.1) })
            {
                window.SetRenderScaling(display);
                scale.Invoke(window, [size, false]);
                Program.Wait(500);
                string at = $"{theme}, {display * 100:0}% display, {size * 100:0}% app size";
                var table = Table(window);
                var bar = table.GetVisualDescendants().OfType<ScrollBar>().First(part => part.Name == "PART_VerticalScrollbar");
                var rows = table.GetVisualDescendants().OfType<Control>().First(part => part.Name == "PART_RowsPresenter");
                double left = bar.TranslatePoint(new Point(0, 0), table)!.Value.X, right = left + bar.Bounds.Width, end = rows.TranslatePoint(new Point(rows.Bounds.Width, 0), table)!.Value.X;
                Program.Check($"the table's scroll bar stands at its edge and the rows reach it ({at})",
                    bar.IsEffectivelyVisible && bar.Bounds.Width == width && Math.Abs(right - table.Bounds.Width) < 0.01 && Math.Abs(end - left) < 0.01,
                    $"the bar is {bar.Bounds.Width} wide from {left} to {right} of {table.Bounds.Width}, the rows end at {end}");
                if (theme != Theme.SE98) continue;
                ArrowsAreSharp(window, table, display * size, at);
                // The strip over the bar isn't a title of its own, so it has no light line on its left.
                var light = table.GetVisualDescendants().OfType<Control>().First(part => part.Name == "PART_TopRightCornerHeader")
                    .GetVisualDescendants().OfType<Border>().First(part => part.Name == "hdrLight");
                Program.Check($"the header has no light line over the scroll bar ({at})", light.BorderThickness.Left == 0 || light.Margin.Left <= -light.BorderThickness.Left, $"margin {light.Margin}, line {light.BorderThickness}");
            }
        }
        window.SetRenderScaling(1);
        scale.Invoke(window, [1.0, false]);
        ThemeManager.Apply(before);
        Program.Wait(500);
    }

    private static readonly Dictionary<string, string[]> WindowsArrows = new()
    {
        ["up"] = ["5,7", "6,6 6,7 6,8", "7,5 7,6 7,7 7,8 7,9"], ["down"] = ["8,5 8,6 8,7 8,8 8,9", "9,6 9,7 9,8", "10,7"],
        ["left"] = ["5,8", "6,7 6,8", "7,6 7,7 7,8", "8,7 8,8", "9,8"], ["right"] = ["5,7", "6,7 6,8", "7,7 7,8 7,9", "8,7 8,8", "9,7"],
    };

    private static unsafe void ArrowsAreSharp(MainWindow window, Control table, double unit, string at)
    {
        double display = window.RenderScaling;
        using var shot = window.CaptureRenderedFrame()!;
        using var pixels = shot.Lock();
        Program.Check($"both scroll bars show ({at})", table.GetVisualDescendants().OfType<ScrollBar>().Count(part => part.IsEffectivelyVisible) == 2, "one is missing");
        foreach (var bar in table.GetVisualDescendants().OfType<ScrollBar>().Where(part => part.IsEffectivelyVisible))
            foreach (var button in bar.GetVisualDescendants().OfType<RepeatButton>().Where(part => part.Name is "PART_LineUpButton" or "PART_LineDownButton"))
            {
                bool first = button.Name == "PART_LineUpButton";
                string way = bar.Orientation == Avalonia.Layout.Orientation.Vertical ? first ? "up" : "down" : first ? "left" : "right";
                Point corner = button.TranslatePoint(new Point(0, 0), window)!.Value * display;
                int x = (int)Math.Round(corner.X), y = (int)Math.Round(corner.Y), side = (int)Math.Round(16 * unit), edge = (int)Math.Ceiling(3 * unit);
                var rows = new List<string>();
                var colors = new HashSet<uint>();
                for (int j = edge; j < side - edge; j++)
                {
                    var row = new List<string>();
                    for (int i = edge; i < side - edge; i++)
                    {
                        uint color = *(uint*)(pixels.Address + (y + j) * pixels.RowBytes + (x + i) * 4) & 0xFFFFFF;
                        colors.Add(color);
                        if (color != 0xC0C0C0) row.Add($"{j},{i}");
                    }
                    if (row.Count > 0) rows.Add(string.Join(" ", row));
                }
                if (unit == 1) Program.Check($"the {way} arrow is Windows' own", rows.SequenceEqual(WindowsArrows[way]), string.Join(" | ", rows));
                Program.Check($"the {way} arrow is sharp ({at})", colors.Count == 2 && rows.Count >= 3 * unit - 0.5, $"{colors.Count} colors, {rows.Count} rows");
            }
    }

    // The empty filter box says what it filters until it's typed in or has the keyboard.
    private static void FilterSaysWhatItIs(MainWindow window)
    {
        var page = Page(window);
        var box = page.FindControl<TextBox>("FilterInput")!;
        string words = (string)KillerScan.App.Current!.FindResource("Str_FilterPlaceholder")!;
        bool Shown() => ((Visual)box.Parent!).GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == words && text.IsEffectivelyVisible && text.Bounds.Width > 20);

        page.FocusFilter();
        Until(() => { box.Focus(); return box.IsKeyboardFocusWithin && !Shown(); });
        bool typing = Shown();
        page.FindControl<TextBox>("SubnetInput")!.Focus();
        Until(Shown);
        bool empty = Shown();
        box.Text = "printer";
        Until(() => !Shown());
        bool filled = Shown();
        page.ClearFilter();
        Program.Check("the empty filter box says what it is", !typing && empty && !filled, $"the hint shows with the keyboard in it {typing}, empty {empty}, with text {filled}");
    }

    // An enlarged app in a small window: the app's name makes room before the filter covers the button beside Scan, and the
    // name and the target box are back once there is room again.
    private static void FilterCoversNothing()
    {
        var window = Open(1025, 700);
        var page = Page(window);
        Control Part(string name) => page.FindControl<Control>(name)!;
        double Edge(Control part, bool end) => part.TranslatePoint(new Point(end ? part.Bounds.Width : 0, 0), window)!.Value.X;
        var name = window.FindControl<Control>("LogoBar")!;
        // Of the icon and the name in one piece, the icon alone stays.
        var mark = window.FindControl<AppMark>("TitleMark")!;
        bool NameShown() => mark.HasPiece ? mark.Shows == AppMarkPart.Whole : name.Opacity == 1;
        void Look(string when, bool nameShown, bool targetShown)
        {
            Program.Wait(700);
            double ends = Edge(Part("LocationButton"), true), starts = Edge(Part("FilterToggleButton"), false);
            Program.Check($"the filter covers nothing {when}", ends <= starts && NameShown() == nameShown && Part("SubnetInput").IsVisible == targetShown,
                $"the button ends at {ends:F0}, the filter starts at {starts:F0}, the name's opacity is {name.Opacity}, the target box shows {Part("SubnetInput").IsVisible}");
            if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is not { Length: > 0 } folder) return;
            using var shot = window.CaptureRenderedFrame()!;
            shot.Save(System.IO.Path.Combine(folder, $"filter-linux-{when.Replace(' ', '-').Replace("%", "")}.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }
        void Toggle() => Part("FilterToggleButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Look("at 100%", nameShown: true, targetShown: true);
        window.ApplyAppScale(2);
        Look("at 200%", nameShown: false, targetShown: true);
        Toggle();
        Look("at 200% while open", nameShown: false, targetShown: false);
        Toggle();
        Look("at 200% closed again", nameShown: false, targetShown: true);
        window.ApplyAppScale(1);
        Look("back at 100%", nameShown: true, targetShown: true);
        Close(window);
    }

    // One notch of the wheel moves the device table, and any other view, 40 pixels for each of the desktop's three lines.
    private static void WheelMovesAsOnWindows(MainWindow window)
    {
        var bar = Table(window).GetVisualDescendants().OfType<ScrollBar>().First(part => part.Name == "PART_VerticalScrollbar");
        double before = bar.Value;
        Turn(window, Table(window), -1);
        double down = bar.Value - before;
        Turn(window, Table(window), 1);
        Program.Check("a notch of the wheel moves the device table 120 pixels", bar.Maximum > 120 && down == 120 && bar.Value == before,
            $"down {down}, back at {bar.Value}, {bar.Maximum} to scroll");

        var view = new ScrollViewer { Content = new Border { Height = 3000 } };
        var other = new Window { Width = 300, Height = 200, Content = view };
        other.Show();
        Program.Wait(200);
        Turn(other, view, -1);
        Program.Check("a notch of the wheel moves any other view 120 pixels", view.Offset.Y == 120, $"it moved {view.Offset.Y}");
        other.Close();
    }

    private static void Turn(Window window, Control over, int notches)
    {
        window.MouseWheel(over.TranslatePoint(new Point(over.Bounds.Width / 2, over.Bounds.Height / 2), window)!.Value, new Vector(0, notches));
        Program.Wait(300);
    }

    // A device without a name has an empty cell, which a screen reader reads as unknown instead of the row's type name.
    private static void BlankCellsAreReadAsUnknown(MainWindow window)
    {
        string unknown = (string)KillerScan.App.Current!.FindResource("Str_Dev_Unknown")!;
        var read = new List<string>();
        int blank = 0, named = 0;
        foreach (var cell in Table(window).GetVisualDescendants().OfType<DataGridCell>().Where(cell => cell.IsEffectivelyVisible && cell.DataContext is NetworkDevice))
        {
            var device = (NetworkDevice)cell.DataContext!;
            int column = Array.IndexOf(cell.GetVisualParent()!.GetVisualChildren().OfType<DataGridCell>().ToArray(), cell);
            if (column != 1) continue;
            string name = ControlAutomationPeer.CreatePeerForElement(cell).GetName();
            if (string.IsNullOrEmpty(device.Hostname)) { blank++; if (name != unknown) read.Add($"a blank one \"{name}\""); }
            else { named++; if (name == unknown) read.Add($"{device.Hostname} \"{name}\""); }
        }
        Program.Check("a blank host name is read as unknown", blank > 0 && named > 0 && read.Count == 0, $"{blank} blank, {named} named, read {string.Join(", ", read.Distinct())}");
    }

    // The bar that offers a Location: Tab goes from Switch, the main choice, to Dismiss, and then leaves the bar.
    private static void SwitchComesBeforeDismiss(MainWindow window)
    {
        var page = Page(window);
        var bar = page.FindControl<Border>("LocationSuggestion")!;
        bar.IsVisible = true;
        Program.Wait(200);
        page.FindControl<Button>("LocationSuggestionSwitch")!.Focus(NavigationMethod.Tab);
        string first = Focused(window);
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        string second = Focused(window);
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        bool left = window.FocusManager!.GetFocusedElement() is Visual now && now != bar && !bar.IsVisualAncestorOf(now);
        Program.Check("Tab goes from Switch to Dismiss and on", first == "LocationSuggestionSwitch" && second == "LocationSuggestionDismiss" && left,
            $"it went from {first} to {second}, then to {Focused(window)}");
        bar.IsVisible = false;
    }

    private static string Focused(Window window) => window.FocusManager!.GetFocusedElement() is Control { } on ? on.Name is { Length: > 0 } name ? name : on.GetType().Name : "nothing";

    // The Menu key and Shift+F10 open the selected device's card.
    private static void MenuKeysOpenTheCard(MainWindow window)
    {
        var card = Table(window).ContextMenu!;
        foreach (var (name, key, physical, held) in new[] { ("the Menu key", Key.Apps, PhysicalKey.ContextMenu, RawInputModifiers.None), ("Shift+F10", Key.F10, PhysicalKey.F10, RawInputModifiers.Shift) })
        {
            Table(window).SelectedIndex = 1;
            Table(window).Focus();
            Until(() => Table(window).IsKeyboardFocusWithin);
            window.KeyPress(key, held, physical, null);
            Until(() => card.IsOpen);
            bool pressed = card.IsOpen;
            window.KeyRelease(key, held, physical, null);
            Program.Wait(500);
            Program.Check($"{name} opens the device's card", pressed && card.IsOpen, $"open after the press {pressed}, after letting go {card.IsOpen}");
            card.Close();
            Until(() => !card.IsOpen);
        }
    }

    // A window that closes saves where it was last, so the next one opens there.
    private static void ClosedWindowKeepsItsPlace()
    {
        foreach (bool maximized in new[] { false, true })
        {
            var window = Open(1000, 700);
            window.Position = new PixelPoint(260, 140);
            Program.Wait(200);
            if (maximized) { window.WindowState = WindowState.Maximized; Program.Wait(300); }
            Close(window);
            string? saved = KillerScan.App.GetSetting("WindowPlacement");
            Program.Check($"a {(maximized ? "maximized" : "moved")} window saves its place as it closes", saved == $"260,140,1000,700,{(maximized ? 1 : 0)}", $"it saved {saved}");
        }
    }

    // A second click on a rail icon closes its menu. Menus are drawn in the window itself here. On a real screen each is a window of
    // its own, whose room for the shadow lies over part of the icons, and this can't show what a click there does.
    private static void SecondClickClosesTheMenu()
    {
        var window = Open(1000, 700);
        ContextMenu? Theme() => (ContextMenu?)typeof(MainWindow).GetField("_themeContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window);
        ContextMenu? Sidebar() => window.FindControl<Border>("SidebarToggleStrip")!.ContextMenu;
        ContextMenu? Language() =>window.FindControl<Button>("LangButton")!.ContextMenu;
        foreach (var language in new[] { Locale.EnUS, Locale.FaIR })
        {
            LocaleManager.Apply(language);
            Program.Wait(1200);
            string there = language == Locale.EnUS ? "" : ", in Persian";
            // A right click on the theme icon opens the rail's own card.
            foreach (var (name, what, menu, buttons) in new[] { ("ThemeButton", "theme", (Func<ContextMenu?>)Theme, new[] { MouseButton.Left }),
                ("LangButton", "language", Language, [MouseButton.Left, MouseButton.Right]), ("ThemeButton", "theme", Sidebar, [MouseButton.Right]) })
                foreach (var button in buttons)
                {
                    var states = new List<bool>();
                    for (int click = 0; click < 3; click++)
                    {
                        Click(name, button);
                        states.Add(menu()?.IsOpen == true);
                    }
                    Program.Check($"a second {(button == MouseButton.Left ? "click" : "right-click")} on the {what} icon closes its menu{there}", states.SequenceEqual([true, false, true]),
                        $"open after each click: {string.Join(", ", states)}");
                    menu()?.Close();
                    Program.Wait(300);
                }
            Click("ThemeButton", MouseButton.Left);
            bool first = Theme()?.IsOpen == true;
            Click("LangButton", MouseButton.Left);
            Program.Check($"a click on another icon opens that one's menu{there}", first && Theme()?.IsOpen == false && Language()?.IsOpen == true,
                $"the theme menu was open {first}, then {Theme()?.IsOpen}, the language menu {Language()?.IsOpen}");
            Language()?.Close();
            Program.Wait(300);
        }
        LocaleManager.Apply(Locale.EnUS);
        Close(window);

        void Click(string name, MouseButton button)
        {
            var icon = window.FindControl<Control>(name)!;
            var at = icon.TranslatePoint(new Point(icon.Bounds.Width / 2, icon.Bounds.Height / 2), window)!.Value;
            window.MouseMove(at);
            window.MouseDown(at, button);
            window.MouseUp(at, button);
            Program.Wait(400);
        }
    }

    // Each heading of a table is a piece of paper in a row 29 high with its words over the text below. 98SE has its header of 28.
    private static void HeadingsStandOverTheirColumns()
    {
        var before = ThemeManager.Current;
        var window = Open(1200, 640);
        foreach (Theme theme in new[] { Theme.Dark, Theme.SE98 })
        {
            ThemeManager.Apply(theme);
            foreach (string view in new[] { "devices", "services" })
            {
                Page(window).SetView(view);
                Program.Wait(600);
                var table = Page(window).FindControl<DataGrid>(view == "devices" ? "ResultsGrid" : "ServicesGrid")!;
                var heads = table.GetVisualDescendants().OfType<DataGridColumnHeader>().Where(head => head.IsEffectivelyVisible && head.Content is string { Length: > 0 }).ToList();
                var row = table.GetVisualDescendants().OfType<DataGridRow>().Where(one => one.IsEffectivelyVisible).OrderBy(one => one.Bounds.Y).First();
                var wrong = new List<string>();
                bool cut = theme != Theme.SE98;
                foreach (var head in heads)
                {
                    var face = head.GetVisualDescendants().OfType<CutFace>().FirstOrDefault();
                    if (face?.IsCut != cut || head.Bounds.Height != (cut ? 29 : 28)) wrong.Add($"{head.Content}: cut {face?.IsCut}, {head.Bounds.Height} high");
                    if (!cut) continue;
                    double left = Left(head, table);
                    double words = Left(head.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == (string)head.Content!), table);
                    var cell = row.GetVisualDescendants().OfType<DataGridCell>().First(one => Math.Abs(Left(one, table) - left) < 1);
                    double text = Left(cell.GetVisualDescendants().OfType<TextBlock>().First(), table);
                    if (Math.Abs(words - text) > 0.6) wrong.Add($"{head.Content}: its words start at {words}, the text at {text}");
                }
                Program.Check($"the headings stand over their columns ({theme}, {view})", heads.Count > 3 && wrong.Count == 0, $"{heads.Count} headings; {string.Join("; ", wrong)}");
            }
        }
        Page(window).SetView("devices");
        ThemeManager.Apply(before);
        Close(window);

        static double Left(Control part, DataGrid table) => part.TranslatePoint(new Point(0, 0), table)!.Value.X;
    }

    // In Light each type's word reads at 4.5:1 on a striped row, which is 10% black on the pane's paper (#DADADA with its grain).
    private static void LightTypesCanBeRead()
    {
        var before = ThemeManager.Current;
        var window = Open(1200, 640);
        ThemeManager.Apply(Theme.Light);
        Program.Wait(700);
        var stripe = Color.FromRgb(196, 196, 196);
        string[] words = [.. new[] { "Router", "Windows", "Printer", "Switch", "Hypervisor", "Nas", "Iot", "Server", "Linux", "Dns", "Ha", "Mobile", "Camera", "Smarttv", "Media" }.Select(name => "Type" + name)];
        var weak = words.Where(key => !(window.TryFindResource(key, window.ActualThemeVariant, out object? found) && found is ISolidColorBrush ink && ColorContrast.Contrast(ink.Color, stripe) >= 4.5)).ToList();
        Program.Check("the device types can be read in Light", weak.Count == 0, string.Join(", ", weak));
        if (Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS") is { Length: > 0 } shots)
            using (var shot = window.CaptureRenderedFrame()!) shot.Save(System.IO.Path.Combine(shots, "types-linux-Light.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        ThemeManager.Apply(before);
        Close(window);
    }

    // App Settings' columns stand 32 apart and in English end together. In every language each button and field stays in its column with
    // all its words, on two lines where they need them. From right to left the first column is the right one.
    private static void SettingsColumnsAreEven()
    {
        var before = ThemeManager.Current;
        var window = Open(1000, 700);
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        var opened = typeof(MainWindow).GetField("_openSettings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var (theme, language) in Enum.GetValues<Locale>().Select(one => (Theme.Dark, one)).Append((Theme.SE98, Locale.EnUS)))
        {
            ThemeManager.Apply(theme);
            LocaleManager.Apply(language);
            Program.Wait(700);
            string wrong = "it never opened";
            DispatcherTimer.RunOnce(() =>
            {
                if (opened.GetValue(window) is not AppSettingsDialog dialog) return;
                T Part<T>(string name) where T : Control => dialog.FindControl<T>(name)!;
                Rect At(Control part)
                {
                    Point one = part.TranslatePoint(new Point(0, 0), dialog)!.Value, two = part.TranslatePoint(new Point(part.Bounds.Width, part.Bounds.Height), dialog)!.Value;
                    return new Rect(new Point(Math.Min(one.X, two.X), Math.Min(one.Y, two.Y)), new Point(Math.Max(one.X, two.X), Math.Max(one.Y, two.Y)));
                }
                var (first, second) = (At(Part<Control>("SettingsLeft")), At(Part<Control>("SettingsRight")));
                if (first.Left > second.Left) (first, second) = (second, first);
                var update = Part<Button>("DbUpdateButton");
                double ends = At(Part<Control>("SnmpCommunityBox")).Bottom - At(Part<Control>("CloseButton")).Bottom, free = At(Part<Control>("CloseButton")).Top - At(update).Bottom;
                var wrongs = new List<string>();
                if (Math.Abs(second.Left - first.Right - 32) > 0.6) wrongs.Add($"{second.Left - first.Right} apart");
                if (language == Locale.EnUS && (Math.Abs(ends) > 30 || free > 30)) wrongs.Add($"they end {ends} apart with {free} free above Close");
                foreach (var column in new[] { Part<Control>("SettingsLeft"), Part<Control>("SettingsRight") })
                {
                    Rect room = At(column);
                    foreach (var part in column.GetVisualDescendants().OfType<Control>().Where(one => one.IsEffectivelyVisible && one is Button or TextBox or CheckBox))
                        if (At(part) is var at && (at.Left < room.Left - 5 || at.Right > room.Right + 0.6 || at.Bottom > room.Bottom + 0.6)) wrongs.Add($"{part.Name} leaves its column");
                    foreach (var words in column.GetVisualDescendants().OfType<TextBlock>().Where(one => one.IsEffectivelyVisible && one.Text?.Length > 1))
                    {
                        Rect holder = words.FindAncestorOfType<Button>() is { } button ? At(button) : room, at = At(words);
                        if (at.Left < holder.Left - 0.6 || at.Right > holder.Right + 0.6 || words.TextLayout.Width > words.Bounds.Width + 0.6 || words.TextLayout.Height > words.Bounds.Height + 0.6)
                            wrongs.Add($"\"{words.Text}\" needs {words.TextLayout.Width} by {words.TextLayout.Height} and has {words.Bounds.Size}");
                    }
                }
                wrong = string.Join("; ", wrongs);
                if (shots is { Length: > 0 } && language is Locale.EnUS or Locale.De or Locale.Ar) using (var shot = dialog.CaptureRenderedFrame()!) shot.Save(System.IO.Path.Combine(shots, $"settings-linux-{theme}-{language}.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                dialog.Close();
            }, TimeSpan.FromMilliseconds(900));
            window.ShowAppSettings();
            Program.Wait(300);
            Program.Check($"App Settings' columns are even and 32 apart ({theme}, {language})", wrong.Length == 0, wrong);
        }
        LocaleManager.Apply(Locale.EnUS);
        ThemeManager.Apply(before);
        Close(window);
    }

    // Alt+Shift+K the themes, Alt+Shift+J the languages, Shift+F12 the release notes, Ctrl+Q the end. A terminal keeps Ctrl+Q.
    private static void EveryAppsKeysWork()
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var window = Open(1000, 700);
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        int notes = 0;
        typeof(MainWindow).GetField("_openReleaseNotes", any)!.SetValue(window, new Action(() => notes++));
        ContextMenu? Theme() => (ContextMenu?)typeof(MainWindow).GetField("_themeContextMenu", any)!.GetValue(window);
        ContextMenu? Language() => window.FindControl<Button>("LangButton")!.ContextMenu;
        foreach (var (key, physical, menu, other, what) in new[] { (Key.K, PhysicalKey.K, (Func<ContextMenu?>)Theme, (Func<ContextMenu?>)Language, "theme"), (Key.J, PhysicalKey.J, Language, Theme, "language") })
        {
            Table(window).Focus();
            Press(key, physical, RawInputModifiers.Alt | RawInputModifiers.Shift);
            Program.Check($"Alt+Shift+{key} opens the {what} menu", menu()?.IsOpen == true && other()?.IsOpen != true, $"open {menu()?.IsOpen}, the other one {other()?.IsOpen}");
            menu()?.Close();
            Program.Wait(300);
        }
        Table(window).Focus();
        Press(Key.F12, PhysicalKey.F12, RawInputModifiers.Shift);
        Program.Check("Shift+F12 opens the release notes", notes == 1, $"{notes} times");

        Press(Key.F10, PhysicalKey.F10, RawInputModifiers.None);
        KillerScan.Terminal.TerminalControl? terminal = null;
        Until(() => (terminal = window.GetVisualDescendants().OfType<KillerScan.Terminal.TerminalControl>().FirstOrDefault(shown => shown.IsEffectivelyVisible)) != null);
        terminal?.Focus();
        Until(() => terminal?.IsFocused == true);
        bool focused = terminal?.IsFocused == true;
        Press(Key.Q, PhysicalKey.Q, RawInputModifiers.Control);
        Program.Wait(1000);
        Program.Check("Ctrl+Q stays the terminal's", focused && !closed && window.IsVisible, $"the terminal had the keyboard {focused}, closed {closed}");
        if (closed) return;

        window.FindControl<Button>("ThemeButton")!.Focus();
        Press(Key.Q, PhysicalKey.Q, RawInputModifiers.Control);
        Until(() => closed);
        Program.Check("Ctrl+Q ends KillerScan", closed, "the window is still open");
        if (!closed) Close(window);

        void Press(Key key, PhysicalKey physical, RawInputModifiers held)
        {
            window.KeyPress(key, held, physical, null);
            window.KeyRelease(key, held, physical, null);
            Program.Wait(400);
        }
    }

    private const int ManyFonts = 120;
    internal static string ManyFontsFolder = "";

    // Fonts nobody needs, each a family of its own: copies of the app's font under other names.
    internal static void InstallManyFonts(string folder, [System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        Directory.CreateDirectory(folder);
        byte[] whole = File.ReadAllBytes(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(source)!, "../../Fonts/KillerSansUI-Regular.ttf")), own = System.Text.Encoding.BigEndianUnicode.GetBytes("Killer Sans UI");
        var places = new List<int>();
        for (int at = whole.AsSpan().IndexOf(own); at >= 0;)
        {
            places.Add(at);
            int next = whole.AsSpan(at + own.Length).IndexOf(own);
            at = next < 0 ? -1 : at + own.Length + next;
        }
        for (int number = 0; number < ManyFonts; number++)
        {
            byte[] name = System.Text.Encoding.BigEndianUnicode.GetBytes($"Spare font {number:000}");   // as long as the font's own name
            foreach (int at in places) name.CopyTo(whole, at);
            File.WriteAllBytes(System.IO.Path.Combine(folder, $"spare-{number:000}.ttf"), whole);
        }
    }

    // The terminal needs two or three fonts, and never loads all that are installed to find them. With two thousand the window
    // stood still for eleven seconds.
    private static void TerminalLoadsOnlyItsFonts()
    {
        int installed = FontManager.Current.SystemFonts.Count(family => family.Name.StartsWith("Spare font", StringComparison.Ordinal));
        var window = Open(1000, 700);
        int before = Loaded();
        Table(window).Focus();
        window.KeyPress(Key.F10, RawInputModifiers.None, PhysicalKey.F10, null);
        window.KeyRelease(Key.F10, RawInputModifiers.None, PhysicalKey.F10, null);
        KillerScan.Terminal.TerminalControl? terminal = null;
        Until(() => (terminal = window.GetVisualDescendants().OfType<KillerScan.Terminal.TerminalControl>().FirstOrDefault(shown => shown.IsEffectivelyVisible)) != null);
        Program.Wait(300);
        int opened = Loaded() - before;
        Program.Check("the terminal opens without loading every installed font", installed == ManyFonts && terminal != null && opened < 5, $"it loaded {opened} of {installed} spare fonts, shown {terminal != null}");

        // A character that none of the terminal's own fonts has: a snowman is in DejaVu Sans, which these systems come with.
        var find = typeof(KillerScan.Terminal.TerminalControl).GetMethod("SystemFaceFor", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        var face = (GlyphTypeface?)find.Invoke(null, [0x2603]);
        Program.Check("a rare character is drawn from the font that has it, without loading the others", face?.CharacterToGlyphMap.ContainsGlyph(0x2603) == true && Loaded() - before < 5,
            $"found in {face?.FamilyName ?? "none"}, {Loaded() - before} spare fonts loaded");
        Close(window);

        static int Loaded() => File.ReadLines("/proc/self/maps").Where(line => line.Contains(ManyFontsFolder)).Select(line => line[line.IndexOf('/')..]).Distinct().Count();
    }

    // A submenu opens beside its menu: on its right, and on its left in a language read from right to left.
    private static void SubmenusOpenOnTheirSide()
    {
        var window = Open(1000, 700);
        var gaps = new List<double>();
        foreach (var language in new[] { Locale.EnUS, Locale.FaIR })
        {
            LocaleManager.Apply(language);
            Program.Wait(1200);
            var outer = new KillerFamily.Compat.MenuItem { Header = "Outer" };
            outer.Items.Add(new KillerFamily.Compat.MenuItem { Header = "Inner" });
            var menu = new KillerFamily.Compat.ContextMenu { PlacementTarget = window.FindControl<Control>("DevicesPane")!, Placement = PlacementMode.Center };
            menu.Items.Add(outer);
            menu.IsOpen = true;
            Until(() => menu.IsOpen && outer.Bounds.Width > 0);
            Program.Wait(500);
            outer.IsSubMenuOpen = true;
            var row = (Control)outer.Items[0]!;
            Until(() => row.IsEffectivelyVisible && row.Bounds.Width > 0);
            Program.Wait(300);
            Rect first = Program.OnScreen(outer), inner = Program.OnScreen(row);
            gaps.Add(language == Locale.EnUS ? inner.Left - first.Right : first.Left - inner.Right);
            menu.Close();
            Program.Wait(200);
        }
        // As on Windows, its card starts 2 pixels inside the row it belongs to, and its own rows 5 pixels inside the card.
        Program.Check("a submenu opens beside its menu on either side", gaps[0] == 3 && gaps[1] == 3, $"{gaps[0]} pixels to the right in English, {gaps[1]} to the left in Persian");
        LocaleManager.Apply(Locale.EnUS);
        Close(window);
    }

    // A language read from right to left, picked in the open language menu, takes the menu to the rail's new side with it.
    private static void OpenLanguageMenuChangesSides()
    {
        var window = Open(1000, 700);
        var button = window.FindControl<Button>("LangButton")!;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var menu = button.ContextMenu!;
        RadioButton? pick = null;
        Until(() => (pick = menu.GetVisualDescendants().OfType<RadioButton>().FirstOrDefault(row => row.Tag as string == nameof(Locale.FaIR))) != null);
        pick!.IsChecked = true;
        Program.Wait(1500);
        Program.Beside("the open language menu moves beside the rail's new side", window, menu, true, "LangButton-moved");
        menu.Close();
        Program.Wait(200);
        LocaleManager.Apply(Locale.EnUS);
        Close(window);
    }

    // After an update that couldn't put the new AppImage in place, the old copy says so when it opens again, once.
    private static void FailedUpdateIsTold()
    {
        string folder = Directory.CreateTempSubdirectory("ks-appimage-").FullName, image = System.IO.Path.Combine(folder, "KillerScan.AppImage");
        var (appImage, start) = (LinuxUpdate.AppImage, LinuxUpdate.Start);
        try
        {
            System.Diagnostics.ProcessStartInfo? helper = null;
            LinuxUpdate.AppImage = () => image;
            LinuxUpdate.Start = info => { helper = info; return true; };
            File.WriteAllText(image, "#!/bin/sh\n");
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(image, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            UpdateService.StartSwap(System.IO.Path.Combine(folder, "gone"), "9.9.9");   // a download that isn't there can't take the old one's place
            using (var ended = System.Diagnostics.Process.Start("true")!) { ended.WaitForExit(); helper!.ArgumentList[3] = ended.Id.ToString(); }
            helper.RedirectStandardError = true;
            using (var swap = System.Diagnostics.Process.Start(helper)!) swap.WaitForExit(10_000);

            string first = Told(), second = Told();
            Program.Check("an update that failed is told when the old copy opens again, once", first.Contains("v9.9.9") && first.Contains("v" + AppInfo.Version) && second == "nothing",
                $"it said {first}, then {second}");
        }
        finally
        {
            (LinuxUpdate.AppImage, LinuxUpdate.Start) = (appImage, start);
            Directory.Delete(folder, true);
        }
    }

    // Opens the app's window the way a start does and reads the dialog it puts up.
    private static string Told()
    {
        string said = "nothing";
        DemoData.Enabled = false;   // the demo window keeps such messages to itself
        try
        {
            KillerScan.App.SetSetting("WindowPlacement", "200,100,1000,700,0");
            KillerScan.App.SetSetting("CheckForUpdatesOnStartup", "0");   // no question to GitHub from a test
            var window = new MainWindow();
            using var reads = ReadDialogs(window, words => said = words);
            window.Show();
            Program.Wait(2500);
            Close(window);
        }
        finally { DemoData.Enabled = true; }
        return said;
    }

    // A dialog holds the window until it's closed, so it's read and closed from a timer.
    private static IDisposable ReadDialogs(MainWindow window, Action<string> read) => DispatcherTimer.Run(() =>
    {
        foreach (var dialog in window.OwnedWindows.Where(dialog => dialog.IsVisible).ToArray())
        {
            string words = string.Join(" / ", dialog.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && text.Text?.Length > 1).Select(text => text.Text));
            if (words.Length == 0) continue;
            read(words);
            dialog.Close();
        }
        return true;
    }, TimeSpan.FromMilliseconds(100));

    // Update gives a packaged copy its package manager's command. Once that command has put the new version in place, a window
    // that is still open says so, instead of giving the same command again. The upgrade is real: like dpkg and rpm, this test
    // moves another file to where its own program is.
    private static void PackageUpdateIsTold()
    {
        string program = Environment.ProcessPath!;
        if (System.IO.Path.GetFileName(program) != "LinuxWindowPlace")
        {
            Program.Check("a package update under an open window is told", false, $"the test has to run as its own program, and this one is {program}");
            return;
        }
        var ask = LinuxUpdate.Ask;
        try
        {
            LinuxUpdate.Ask = (name, _) => name == "dpkg-query" ? "killerscan: /opt/KillerScan/KillerScan\n" : null;
            UpdateIsTold("a package update under an open window is told", "--only-upgrade killerscan", program, () => File.Copy(program, program + ".new", true));
        }
        finally { LinuxUpdate.Ask = ask; }
    }

    // The same for an AppImage that another window updated. The program runs from the folder the AppImage mounted, which stays
    // as it was, so only the AppImage file itself shows it.
    private static void AppImageUpdateIsTold()
    {
        string image = System.IO.Path.Combine(Environment.GetEnvironmentVariable("HOME")!, "KillerScan-x86_64.AppImage");
        File.WriteAllText(image, "the version that runs");
        var running = LinuxUpdate.AppImage;
        try
        {
            LinuxUpdate.AppImage = () => image;
            LinuxUpdate.FailedSwapTold = false;   // or Update goes to the release page
            LinuxUpdate.RememberImage();
            UpdateIsTold("an AppImage update under an open window is told", "v9.9.9", image, () => File.WriteAllText(image + ".new", "the version another window downloaded"));
        }
        finally
        {
            LinuxUpdate.AppImage = running;
            LinuxUpdate.RememberImage();
        }
    }

    // Presses Update in About before and after the new version, which download leaves beside the program, is moved to where the program is.
    private static void UpdateIsTold(string what, string offer, string program, Action download)
    {
        var handler = UpdateService.Handler;
        DemoData.Enabled = false;   // the demo window asks nobody for a new version
        try
        {
            UpdateService.Handler = new NewerRelease();
            KillerScan.App.SetSetting("CheckForUpdatesOnStartup", "0");
            var window = Open(1000, 700);
            string said = "nothing";
            using var reads = ReadDialogs(window, words => said = words);
            typeof(MainWindow).GetMethod("ShowAboutOverlay", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(window, null);
            var update = window.FindControl<Button>("AboutUpdateButton")!;
            Until(() => update.IsEffectivelyVisible && update.IsEffectivelyEnabled);
            string Pressed()
            {
                said = "nothing";
                update.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Until(() => said != "nothing");
                return said;
            }

            string before = Pressed();
            download();
            File.Move(program + ".new", program, true);
            string after = Pressed();
            Program.Check(what, before.Contains(offer) && after.Contains("was updated while this window was open") && !after.Contains(offer),
                $"before the update it said {before}, and after it {after}");
            Close(window);
        }
        finally
        {
            UpdateService.Handler = handler;
            DemoData.Enabled = true;
        }
    }

    // GitHub's answer that there is a newer version.
    private sealed class NewerRelease : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage { Content = new StringContent("""{"tag_name":"v9.9.9","draft":false,"prerelease":false}"""), RequestMessage = request });
    }

    private static ScanWorkspace Page(MainWindow window) => window.GetVisualDescendants().OfType<ScanWorkspace>().First();

    private static DataGrid Table(MainWindow window) => Page(window).FindControl<DataGrid>("ResultsGrid")!;

    private static bool Same(IBrush? one, IBrush? other) =>
        ReferenceEquals(one, other) || one is ISolidColorBrush a && other is ISolidColorBrush b && a.Color == b.Color && a.Opacity == b.Opacity;
}
