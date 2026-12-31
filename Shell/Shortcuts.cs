using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Controls;

namespace KillerScan.Shell
{
    // Keyboard shortcuts and the F1 list and keyboard-map overlay.
    // The shortcut table feeds both views so their gestures and descriptions stay together.
    public partial class MainWindow
    {
        // (gesture, description resource key, category). Order is the list order within a
        // category and the map tooltip order. The category drives both the list heading a row
        // sits under and the color its key takes on the keyboard map.
        private static readonly (string Keys, string Desc, string Cat)[] ShortcutRows =
        [
            ("F6",              "Str_View_Devices",         "Views"),
            ("F7",              "Str_Services_Title",       "Views"),
            ("F8",              "Str_TT_Topology",          "Views"),
            ("F11",             "Str_View_KeepAlive",       "Views"),
            ("F10",             "Str_Workspace_Terminal",   "Views"),
            ("F9",              "Str_Sidebar_Title",        "Views"),
            ("Ctrl + T",        "Str_Sc_Devices",          "Views"),
            ("Ctrl + Shift + T", "Str_Sc_Terminal",        "Views"),
            ("Ctrl + H",        "Str_History_Title",        "Views"),
            ("Ctrl + Alt + R",  "Str_History_Settings",     "Views"),
            ("Ctrl + Shift + P", "Str_Loc_ManageTitle",     "Views"),
            ("F4",              "Str_TT_SpeedTest",         "Views"),

            ("F5",              "Str_Sc_Scan",              "Scan"),
            ("Esc",             "Str_Sc_Cancel",            "Scan"),
            ("Ctrl + R",        "Str_Sc_Rescan",            "Scan"),
            ("Ctrl + F",        "Str_Sc_Subnet",            "Scan"),
            ("Ctrl + Shift + F", "Str_FilterPlaceholder",   "Scan"),
            ("Ctrl + A",        "Str_Sc_SelectAll",         "Scan"),
            ("Ctrl + E",        "Str_Export_Csv",           "Scan"),
            ("Ctrl + Shift + E", "Str_Export_Html",          "Scan"),
            ("Ctrl + Shift + X", "Str_Export_Txt",           "Scan"),
            ("Ctrl + Shift + G", "Str_Export_WatchPng",      "Scan"),
            ("Ctrl + Shift + J", "Str_Export_SnapJpeg",      "Scan"),
            ("Ctrl + Alt + H",  "Str_Export_SnapSvg",        "Scan"),

            ("Enter",           "Str_Sc_Browser",           "Device"),
            ("F3",              "Str_Sc_Diagnostics",       "Device"),
            ("Ctrl + P",        "Str_Sc_Ping",              "Device"),
            ("Ctrl + D",        "Str_Sc_Rdp",               "Device"),
            ("Ctrl + S",        "Str_Sc_Ssh",               "Device"),
            ("Ctrl + Shift + S", "Str_Sc_SshAs",            "Device"),
            ("Ctrl + C",        "Str_Sc_CopyIp",            "Device"),
            ("Ctrl + Shift + C", "Str_Sc_CopyMac",          "Device"),
            ("Ctrl + Alt + C",  "Str_Sc_CopyHost",          "Device"),
            ("Shift + F10",     "Str_Sc_ContextMenu",       "Device"),
            ("Menu",            "Str_Sc_ContextMenu",       "Device"),
            ("F2",              "Str_Rename_Title",         "Device"),
            ("Ctrl + Alt + N",   "Str_Rename_Clear",         "Device"),
            ("Ctrl + Alt + T",   "Str_Ctx_ClearOverride",    "Device"),
            ("Ctrl + I",         "Str_Rec_Menu",             "Device"),
            ("Ctrl + Shift + B", "Str_Trust_Device",         "Device"),
            ("Ctrl + Shift + C", "Str_Services_CopyEndpoint", "Device"),
            ("Ctrl + Shift + Y", "Str_Services_CopyName",    "Device"),
            ("Ctrl + Alt + P",   "Str_Services_CopyPort",    "Device"),
            ("Ctrl + Shift + H", "Str_History_ToggleView",   "Views"),
            ("Ctrl + Shift + Y", "Str_History_CopyDetails",  "Device"),
            ("Ctrl + Alt + S",   "Str_Loc_NewTitle",         "Views"),
            ("Ctrl + C",        "Str_Watch_CopyAddress",    "Device"),
            ("F3",              "Str_Diag_Refresh",          "Device"),
            ("Ctrl + R",        "Str_Watch_ResetStats",     "Device"),
            ("Delete",          "Str_Watch_Remove",         "Device"),
            ("Ctrl + Shift + C", "Str_Term_Copy",            "App"),
            ("Ctrl + Shift + V", "Str_Term_Paste",           "App"),
            ("Ctrl + Shift + A", "Str_Term_SelectAll",       "App"),
            ("Ctrl + Shift + Y", "Str_Term_CopyAll",         "App"),
            ("Ctrl + Shift + L", "Str_Term_Clear",           "App"),

            ("Ctrl + G",              "Str_Sc_CycleTopologyOrder", "Topology"),
            ("Ctrl + 1",        "Str_Topology_Role",        "Topology"),
            ("Ctrl + 2",        "Str_Col_Type",             "Topology"),
            ("Ctrl + 3",        "Str_Col_Ip",               "Topology"),
            ("Ctrl + 4",        "Str_Col_Vendor",           "Topology"),

            ("Alt + Shift + Up",   "Str_Layout_TabsTop",    "Views"),
            ("Alt + Shift + Down", "Str_Layout_TabsBottom", "Views"),
            ("Alt + Shift + Left", "Str_Sidebar_Left",      "Views"),
            ("Alt + Shift + Right", "Str_Sidebar_Right",    "Views"),
            // The size of the icons beside the results, one step up or down and back to Medium (RailSizes.cs).
            ("Alt + Shift + +",  "Str_Rail_Large",          "Views"),
            ("Alt + Shift + -",  "Str_Rail_Small",          "Views"),
            ("Alt + Shift + 0",  "Str_Rail_Medium",         "Views"),

            ("Ctrl + Shift + +", "Str_Sc_AppBigger",        "App"),
            ("Ctrl + Shift + -", "Str_Sc_AppSmaller",       "App"),
            ("Ctrl + Shift + 0", "Str_Sc_AppReset",         "App"),
            ("Alt + Shift + K", "Str_TT_Theme",             "App"),
            ("Alt + Shift + J", "Str_TT_Language",          "App"),
            ("Alt + Shift + G", "Str_Theme_FilmGrain",      "App"),
            // Mouse gestures (Controls/AltDrag.cs). They have no keycap, so TryParseGesture
            // rejects them and the keyboard map skips them; the list still shows them.
            ("Alt + drag",       "Str_Sc_MoveWindow",       "App"),
            ("Alt + right-drag", "Str_Sc_ResizeWindow",     "App"),
            ("F1",              "Str_Sc_Help",              "App"),
            ("F12",             "Str_Sc_About",             "App"),
            ("Shift + F12",     "Str_KS_ReleaseNotes",      "App"),
            ("Ctrl + ,",        "Str_Settings_Title",       "App"),
            ("Ctrl + Q",        "Str_Tray_Exit",            "App"),
        ];

        /// <summary>
        /// Heading and column for each category, in the order the sections appear. The split is
        /// authored rather than balanced at runtime, so a new shortcut cannot silently move a
        /// whole section across the card.
        /// </summary>
        private static readonly (string Cat, string TitleKey, bool Right)[] ShortcutGroups =
        [
            ("Views",    "Str_KS_Views",    false),
            ("Scan",     "Str_KS_Scan",     false),
            ("Topology", "Str_KS_Topology", false),
            ("Device",   "Str_KS_Device",   true),
            ("App",      "Str_KS_App",      true),
        ];

        // The physical keyboard, layer bindings and board-building code now live in
        // KeyboardMap.cs alongside the rest of the layered map.

        private bool _shortcutMapView;

#if NET48
        // _ctrlShiftHeld stays set after the two are let go, until another key is pressed.
        private bool _zeroKeyDown, _ctrlShiftHeld;

        /// <summary>Windows keeps Ctrl+Shift+0 for switching the input language and takes its key-down,
        /// so only the key-up arrives. The missing press is raised then, whichever key is let go first.</summary>
        private void InitSizeResetKey()
        {
            const ModifierKeys chord = ModifierKeys.Control | ModifierKeys.Shift;
            AddHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler((_, e) =>
            {
                Key key = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, _ => e.Key };
                _zeroKeyDown |= key == Key.D0;
                if (PressedModifiers == chord) _ctrlShiftHeld = true;
                else if (key is not (Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift)) _ctrlShiftHeld = false;
            }), handledEventsToo: true);
            AddHandler(Keyboard.PreviewKeyUpEvent, new KeyEventHandler((_, e) =>
            {
                if ((e.Key == Key.System ? e.SystemKey : e.Key) != Key.D0) return;
                if (!_zeroKeyDown && (_ctrlShiftHeld || PressedModifiers == chord))
                {
                    // Raised on the window, because a terminal would take what is left of the chord for its own Ctrl+0.
                    _missedPressModifiers = chord;
                    try { RaiseEvent(new KeyEventArgs(e.KeyboardDevice, e.InputSource, e.Timestamp, Key.D0) { RoutedEvent = Keyboard.PreviewKeyDownEvent }); }
                    finally { _missedPressModifiers = null; }
                }
                _zeroKeyDown = _ctrlShiftHeld = false;
            }), handledEventsToo: true);
            // Keys let go in another window never report here.
            Deactivated += (_, _) => _zeroKeyDown = _ctrlShiftHeld = false;
        }
#endif

        // A test puts its own here, because the release notes open in the browser.
        private Action? _openReleaseNotes = null;

        private ModifierKeys? _missedPressModifiers = null;

        /// <summary>The modifiers held now. Keyboard.Modifiers reads the real keyboard; tests set the scan workspace's override.</summary>
        private ModifierKeys PressedModifiers => _missedPressModifiers ?? ScanWorkspace.KeyboardModifiersOverride ?? Keyboard.Modifiers;

        // Wired from MainWindow.xaml (PreviewKeyDown on the window) so the keys work wherever
        // focus is, including inside the results grid.
        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Handled) return;
            // The What's new card is modal: Esc closes it and the app's shortcuts wait behind it.
            if (WhatsNewOwnsKey(e)) return;
            var modifiers = PressedModifiers;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (HandleHistorySettingsShortcut(key, modifiers)) { e.Handled = true; return; }
            // Let WPF open the focused rail icon's own menu before history's table
            // shortcut handler can redirect Menu / Shift+F10 into the saved rows.
            if (HistoryButton.IsKeyboardFocusWithin &&
                (key == Key.Apps || (key == Key.F10 && modifiers == ModifierKeys.Shift))) return;
            // Ctrl+Alt+S saved a scan; saved scans are Locations now, so it makes a new one.
            if (key == Key.S && modifiers == (ModifierKeys.Control | ModifierKeys.Alt)
                && Keyboard.FocusedElement is not TextBox and not KillerScan.Terminal.TerminalControl)
            { NewLocation_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
            // History's keys act on its selected run, but not on a focused button or list row
            // elsewhere (the rail, the Locations list): Enter there belongs to that control.
            bool focusOutsideHistory = _historyWorkspace?.IsKeyboardFocusWithin != true
                && Keyboard.FocusedElement is ButtonBase or ListBoxItem;
            if (_workspaceView == "history" && !focusOutsideHistory && _historyWorkspace?.HandleShortcut(
                key, modifiers, Keyboard.FocusedElement is TextBox) == true)
            { e.Handled = true; return; }
            if (_workspaceView == "watch" && _watchWorkspace?.HandleShortcut(key, modifiers) == true)
            { e.Handled = true; return; }
            bool ctrl = modifiers.HasFlag(ModifierKeys.Control);
            bool shift = modifiers.HasFlag(ModifierKeys.Shift);
            bool alt = modifiers.HasFlag(ModifierKeys.Alt);
            // App Settings (AppSettings.cs), the settings key every Killer Tools app shares. A shell
            // has no use for Ctrl+, so it is taken from a focused terminal or text box too.
            if (key == Key.OemComma && modifiers == ModifierKeys.Control)
            {
                ShowAppSettings();
                e.Handled = true; return;
            }
            // A shell in the terminal owns its Ctrl chords (Ctrl+E end of line, Ctrl+T transpose);
            // only Ctrl+Shift+T, which closes that panel, and Ctrl+, above are taken from it.
            bool inTerminal = Keyboard.FocusedElement is KillerScan.Terminal.TerminalControl;
            if (ctrl && !alt)
            {
                if (key == Key.T && (shift || !inTerminal))
                {
                    if (shift) ToggleTerminalPanel(); else NewScan();
                    e.Handled = true; return;
                }
            }
            if (ctrl && !shift && !alt && key == Key.E && !inTerminal)
            {
                _scanWorkspace?.Export("csv");
                e.Handled = true; return;
            }
            if (ctrl && shift && !alt && !inTerminal)
            {
                string? format = key switch
                {
                    Key.E => "html",
                    Key.X => "txt",
                    Key.G => "png",
                    Key.J => "jpg",
                    _ => null,
                };
                if (format != null)
                {
                    _scanWorkspace?.Export(format);
                    e.Handled = true; return;
                }
            }
            if (ctrl && alt && !shift && key == Key.H && !inTerminal)
            {
                _scanWorkspace?.Export("svg");
                e.Handled = true; return;
            }
            if (alt && shift && !ctrl && key is Key.Up or Key.Down)
            {
                SetTabPlacement(key == Key.Down);
                e.Handled = true; return;
            }
            if (alt && shift && !ctrl && key is Key.Left or Key.Right)
            {
                // The arrow of the side you see: mirrored, the logical right column shows on the left.
                if (!e.IsRepeat) SidebarSideShortcut(Services.MirroredKeys.Logical(key, FlowDirection) == Key.Right);
                e.Handled = true; return;
            }
            // Alt+Shift+Plus, Minus and 0 size the icons beside the results. The number pad's 0 arrives without Shift, which HandleKey knows.
            if (RailSizes.SizeFor(key, modifiers) is { } icons)
            {
                if (!e.IsRepeat) RailSizes.Choose(icons);
                e.Handled = true; return;
            }
            if (RailSizes.HandleKey(e)) return;
            if (alt && shift && !ctrl && key == Key.G)
            {
                if (!e.IsRepeat) ToggleFilmGrain();
                e.Handled = true; return;
            }
            if (alt && shift && !ctrl && key is Key.K or Key.J)
            {
                if (!e.IsRepeat)
                {
                    if (key == Key.K) ThemeButton_Click(ThemeButton, new RoutedEventArgs());
                    else LangButton_Click(LangButton, new RoutedEventArgs());
                }
                e.Handled = true; return;
            }
            if (key == Key.Q && modifiers == ModifierKeys.Control && !inTerminal)
            {
                // Handled first: the tray takes the next key for the end of an exit the user turned down.
                e.Handled = true;
                if (!e.IsRepeat) _tray?.Exit();
                return;
            }
            if (key == Key.F12 && modifiers == ModifierKeys.Shift && !inTerminal)
            {
                if (!e.IsRepeat) (_openReleaseNotes ?? _about.OpenReleaseNotes)();
                e.Handled = true; return;
            }
            if (key == Key.Escape)
            {
                if (ShortcutsOverlay.Visibility == Visibility.Visible) { HideShortcuts(); e.Handled = true; return; }
                if (AboutOverlay.Visibility == Visibility.Visible) { AboutClose_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
                if (_workspaceView == "terminal" && _speedTestRun != null)
                {
                    _speedTestRun.Cancel(); e.Handled = true; return;
                }
                if (InterruptTerminalPing()) { e.Handled = true; return; }
            }
            if (modifiers == ModifierKeys.None && Keyboard.FocusedElement is KillerScan.Terminal.TerminalControl)
            {
                if (key == Key.F4) { SpeedTestButton_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
                if (key == Key.F10) { NewTerminal(); e.Handled = true; return; }
            }
            if (Keyboard.FocusedElement is KillerScan.Terminal.TerminalControl) return;
            if (modifiers == ModifierKeys.None)
            {
                switch (key)
                {
                    case Key.F1: ToggleShortcuts(); e.Handled = true; return;
                    case Key.F3: Diagnose_Click(this, new RoutedEventArgs()); e.Handled = true; return;
                    case Key.F4: SpeedTestButton_Click(this, new RoutedEventArgs()); e.Handled = true; return;
                    // F6, F7, F8, F10 and F11 open the views. F9 is the family's sidebar key, so
                    // Keep Alive moved from it to F11.
                    case Key.F6: ShowScanView("devices"); e.Handled = true; return;
                    case Key.F7: ServicesButton_Click(this, new RoutedEventArgs()); e.Handled = true; return;
                    case Key.F8: TopologyButton_Click(this, new RoutedEventArgs()); e.Handled = true; return;
                    case Key.F9:
                        if (!e.IsRepeat) ToggleSidebar();
                        e.Handled = true; return;
                    case Key.F11:
                        if (ActiveScan?.SelectedDevice != null) ActiveScan.WatchSelected(); else Watch_Click(this, new RoutedEventArgs());
                        e.Handled = true; return;
                    case Key.F10: NewTerminal(); e.Handled = true; return;
                    case Key.F12:
                        if (AboutOverlay.Visibility == Visibility.Visible) FadeOverlayOut(AboutOverlay);
                        else ShowAboutOverlay();
                        e.Handled = true; return;
                }
            }
            if (ctrl && !shift && !alt)
            {
                switch (key)
                {
                    // Ctrl+H rather than an F key: history is a panel you open beside your work,
                    // like the profiles list, not a view you switch to. Terminals never see this,
                    // because a focused terminal returns above and keeps its own ^H.
                    case Key.H: HistoryButton_Click(this, new RoutedEventArgs()); e.Handled = true; return;
                }
            }
            if (ctrl && shift && !alt)
            {
                switch (key)
                {
                    // Profiles gave up F10 to the Terminal view. It sits with history
                    // instead: both are panels beside your work rather than views.
                    case Key.P: ShowLocationsSection(); e.Handled = true; return;
                    case Key.OemPlus: case Key.Add:
                        ApplyAppScale(_appScale + 0.05, persist: true); e.Handled = true; return;
                    case Key.OemMinus: case Key.Subtract:
                        ApplyAppScale(_appScale - 0.05, persist: true); e.Handled = true; return;
                    case Key.D0: case Key.NumPad0:
                        ApplyAppScale(1.0, persist: true); e.Handled = true; return;
                }
            }
            // The Locations list owns its keys (Enter, F2, Delete, the menu key); the scan tab would
            // otherwise take F2 and Enter for the selected device first.
            if (LocationsList.IsKeyboardFocusWithin) { LocationList_KeyDown(LocationsList, e); return; }
            if (ActiveScan != null) ActiveScan.HandleKey(e);
            // History and the terminal carry the scan bar, so its keys work there too. A focused
            // shell returned above and keeps F5, Esc and Ctrl+F for itself.
            else if (ScanBarRidesAlong && _scanWorkspace!.HandleBarKey(key, modifiers)) e.Handled = true;
        }

        // Title-bar "?" button (MainWindow.xaml), matching KillerNotes and KillerPDF.
        private void ShortcutHelp_Click(object sender, RoutedEventArgs e) => ToggleShortcuts();

        private void ToggleShortcuts()
        {
            if (ShortcutsOverlay.Visibility == Visibility.Visible) HideShortcuts();
            else ShowShortcuts();
        }

        private void ShowShortcuts()
        {
            if (!_shortcutsFollow)
            {
                // Keys and strokes have the colors of the theme they were made in.
                _shortcutsFollow = true;
                Services.ThemeManager.ThemeChanged += () => { if (ShortcutsOverlay.Visibility == Visibility.Visible) ApplyShortcutView(_shortcutMapView, layer: _kbPicked); };
            }
            ApplyShortcutView(read: true);
            FadeOverlayIn(ShortcutsOverlay);
        }

        // Same fade-out the About overlay uses (About.cs), so both dismiss identically.
        private void HideShortcuts() => FadeOverlayOut(ShortcutsOverlay);

        // Click-away and the close X.
        private void ShortcutsOverlay_Click(object sender, MouseButtonEventArgs e) => HideShortcuts();
        private void ShortcutsCard_Click(object sender, MouseButtonEventArgs e) => e.Handled = true;
        private void ShortcutsClose_Click(object sender, RoutedEventArgs e) => HideShortcuts();

        private void ShortcutListView_Click(object sender, RoutedEventArgs e) => ApplyShortcutView(false, persist: true);
        private void ShortcutMapView_Click(object sender, RoutedEventArgs e) => ApplyShortcutView(true, persist: true);

        private void ApplyShortcutView(bool map = false, bool persist = false, bool read = false, KbLayer layer = KbLayer.Base)
        {
            if (read) map = App.GetSetting("ShortcutsMapView") == "1";
            _shortcutMapView = map;
            if (persist) App.SetSetting("ShortcutsMapView", map ? "1" : "0");

            ShortcutListHost.Visibility = map ? Visibility.Collapsed : Visibility.Visible;
            ShortcutMapHost.Visibility = map ? Visibility.Visible : Visibility.Collapsed;
            // Active tab is foreground only, matching KillerPDF.
            ShortcutListViewButton.SetResourceReference(ForegroundProperty,
                map ? "MutedTextBrush" : "PrimaryBrush");
            ShortcutMapViewButton.SetResourceReference(ForegroundProperty,
                map ? "PrimaryBrush" : "MutedTextBrush");
            // Two columns need room; the map needs more still, and keys cut from paper are larger.
            bool cut = PaperKey.Cut(this);
            ShortcutCardGrid.MaxWidth = map ? cut ? 1180 : 900 : cut ? 840 : 760;
            ShowShortcutSwitch(map, cut);
            if (map) BuildKeyboardMap(layer); else BuildShortcutRows();
        }

        private bool _shortcutsFollow;
        private SlideSwitch? _shortcutSwitch;
        private RadioButton? _shortcutListChoice, _shortcutMapChoice;

        // List or keyboard is one sliding switch where the theme cuts its pieces from paper (KillerUI ShortcutsOverlay). It stands where
        // the card has its two buttons, which 98SE and a contrast theme keep.
        private void ShowShortcutSwitch(bool map, bool cut)
        {
            if (_shortcutSwitch == null)
            {
                if (!cut || ShortcutListViewButton.Parent is not Panel buttons) return;
                RadioButton Choice(string words, bool forMap)
                {
                    var choice = new RadioButton { GroupName = "ShortcutView" };
                    choice.SetResourceReference(ContentControl.ContentProperty, words);
                    // Checked and not Click: a screen reader picks it without a click.
                    choice.Checked += (_, _) => { if (_shortcutMapView != forMap) ApplyShortcutView(forMap, persist: true); };
                    return choice;
                }
                _shortcutListChoice = Choice("Str_KS_ViewList", false);
                _shortcutMapChoice = Choice("Str_KS_ViewKeyboard", true);
                _shortcutSwitch = new SlideSwitch { Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _shortcutListChoice, _shortcutMapChoice } } };
                buttons.Children.Insert(0, _shortcutSwitch);
            }
            (map ? _shortcutMapChoice : _shortcutListChoice)!.IsChecked = true;
            _shortcutSwitch.Visibility = cut ? Visibility.Visible : Visibility.Collapsed;
            ShortcutListViewButton.Visibility = ShortcutMapViewButton.Visibility = cut ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>Fill the list once. Rebuilt on every show so a language switch is picked up.</summary>
        private void BuildShortcutRows()
        {
            BuildShortcutColumn(ShortcutLeftColumn, right: false);
            BuildShortcutColumn(ShortcutRightColumn, right: true);
            ShortcutsTitle.Text = Loc("Str_Shortcuts_Title");
            ShortcutsHint.Text = Loc("Str_Sc_Hint");
        }

        /// <summary>
        /// One column of category sections. Each column is its own shared-size scope, so the
        /// gesture column sizes to the widest gesture in that column rather than being dragged
        /// wide by a long one on the other side.
        /// </summary>
        private void BuildShortcutColumn(StackPanel host, bool right)
        {
            host.Children.Clear();
            Grid.SetIsSharedSizeScope(host, true);

            bool cut = PaperKey.Cut(this);
            int place = right ? 500 : 0;   // how each small key is cut
            var groups = ShortcutGroups.Where(g => g.Right == right).ToArray();
            for (int s = 0; s < groups.Length; s++)
            {
                var (cat, titleKey, _) = groups[s];
                if (cut)
                {
                    var stroke = PaperKey.Stroke(this, Loc(titleKey), "KsCat" + cat);
                    stroke.Margin = new Thickness(0, s == 0 ? 0 : 12, 0, 7);
                    host.Children.Add(stroke);
                }
                var header = new TextBlock
                {
                    Text = Loc(titleKey),
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, s == 0 ? 0 : 14, 0, 5),
                };
                // The category's own color, the same key the keyboard map lights its keys with,
                // so a section reads as the same color in both views.
                header.SetResourceReference(TextBlock.ForegroundProperty, "KsCat" + cat);
                if (!cut) host.Children.Add(header);

                var rows = ShortcutRows.Where(r => r.Cat == cat).ToArray();
                for (int i = 0; i < rows.Length; i++)
                {
                    var (keys, descKey, _) = rows[i];
                    var row = new Grid { Margin = new Thickness(0, 0, 0, i == rows.Length - 1 ? 0 : 4) };
                    row.ColumnDefinitions.Add(new ColumnDefinition
                    { Width = GridLength.Auto, SharedSizeGroup = "KsKeys", MinWidth = 112 });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    var k = new TextBlock
                    {
                        Text = keys,
                        FontSize = 11,
                        Margin = new Thickness(0, 0, 12, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Right,
                    };
                    k.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                    if (cut)
                    {
                        row.Margin = new Thickness(0);
                        var pieces = PaperKey.Keys(this, keys.Replace(" + ", "+"), place);
                        pieces.Margin = new Thickness(0, 0, 6, 0);
                        row.Children.Add(pieces);
                        place += 5;
                    }
                    else row.Children.Add(k);

                    var d = new TextBlock
                    {
                        Text = ShortcutDescription(keys, descKey),
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    if (cut) { d.VerticalAlignment = VerticalAlignment.Top; d.Margin = new Thickness(0, 3, 0, 3); }
                    d.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                    Grid.SetColumn(d, 1);
                    row.Children.Add(d);

                    host.Children.Add(row);
                }
            }
        }

        // BuildKeyboardMap and the keycap builder now live in KeyboardMap.cs.

        private string ShortcutDescription(string keys, string descriptionKey)
        {
            // Mirrored, Alt+Shift+Left puts the sidebar in the logical right column, which shows on the
            // left; the right-to-left strings files name that column by the side you see.
            if (FlowDirection == FlowDirection.RightToLeft && descriptionKey is "Str_Sidebar_Left" or "Str_Sidebar_Right")
                descriptionKey = descriptionKey == "Str_Sidebar_Left" ? "Str_Sidebar_Right" : "Str_Sidebar_Left";
            if (keys.StartsWith("Ctrl + ", StringComparison.Ordinal) &&
                keys.Length == 8 && keys[^1] is >= '1' and <= '4')
                return $"{Loc("Str_TT_TopologyOrder")} {Loc(descriptionKey)}";
            string? scope = descriptionKey.StartsWith("Str_Term_", StringComparison.Ordinal) ? "Str_Workspace_Terminal"
                : descriptionKey.StartsWith("Str_Services_Copy", StringComparison.Ordinal) ? "Str_Services_Title"
                : descriptionKey.StartsWith("Str_Watch_", StringComparison.Ordinal) || descriptionKey == "Str_Diag_Refresh" ? "Str_View_KeepAlive"
                : descriptionKey.StartsWith("Str_Rail_", StringComparison.Ordinal) ? "Str_KS_RailSize"
                : descriptionKey is "Str_Sidebar_Left" or "Str_Sidebar_Right" ? "Str_Sidebar_Title"
                : descriptionKey is "Str_History_CopyDetails" or "Str_History_ToggleView" ? "Str_History_Title" : null;
            return scope == null ? Loc(descriptionKey) : Loc(scope) + ": " + Loc(descriptionKey);
        }

        // Opens the online help / how-to page in the user's default browser.
        private void OnlineHelp_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo("https://killerscan.net/help.html#shortcuts") { UseShellExecute = true });
            }
            catch { }
        }
    }
}
