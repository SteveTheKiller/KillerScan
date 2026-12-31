using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using KillerScan.Controls;
using KillerScan.Services;

namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        private HistoryWorkspace? _historyWorkspace;

        private void HistorySettingsMenu_Opening(object sender, ContextMenuEventArgs e)
        {
            PrepareHistorySettingsCard();
            if (HistoryButton.ContextMenu is ContextMenu card) FlyoutPlacement.Attach(card, HistoryButton);
        }

        /// <summary>The history card: its title over This Location and All Locations, the one in use checked, and Settings.</summary>
        internal void PrepareHistorySettingsCard()
        {
            if (HistoryButton.ContextMenu is not ContextMenu menu) return;
            bool canShowAll = LocationService.Loaded && !DemoData.Enabled && LocationService.Items.Count > 0;
            var card = ScanCards.Prepare(menu);
            // The History rail button's own icon, as on the History view's card.
            card.Items.Add(ScanCards.Header(card, Loc("Str_History_Title"), Loc("Str_History_Show"),
                icon: KillerFamily.Controls.CardBuilder.HeaderGlyph("", "PrimaryBrush")));
            card.Items.Add(ScanCards.Grid(card,
                new[]
                {
                    new KillerFamily.Controls.CardTile("", Loc("Str_History_ThisLocation"), null, () => SetHistoryAllLocations(false))
                        { Id = "ThisLocation", Checked = !_historyAllLocations },
                    new KillerFamily.Controls.CardTile("", Loc("Str_History_AllLocations"), null, () => SetHistoryAllLocations(true), false, canShowAll)
                        { Id = "AllLocations", Shown = Loc("Str_History_AllShort"), Checked = _historyAllLocations },
                },
                new[]
                {
                    new KillerFamily.Controls.CardTile("", Loc("Str_History_Settings"), "Ctrl+Alt+R", () => HistorySettings_Click(this, new RoutedEventArgs()))
                        { Id = "Settings", Drawing = KillerFamily.Controls.IconDrawing.GearClock },
                }));
        }

        private bool HandleHistorySettingsShortcut(Key key, ModifierKeys modifiers)
        {
            if (!IsHistorySettingsShortcut(key, modifiers)) return false;
            HistorySettings_Click(this, new RoutedEventArgs());
            return true;
        }

        private static bool IsHistorySettingsShortcut(Key key, ModifierKeys modifiers) =>
            key == Key.R && modifiers == (ModifierKeys.Control | ModifierKeys.Alt);

        private void HistorySettings_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new HistorySettingsDialog(ShellLocation.History.Retention, ApplyHistoryRetention) { Owner = this };
            dialog.ShowDialog();
        }

        private bool ApplyHistoryRetention(HistoryRetention policy)
        {
            bool applied = ShellLocation.ApplyRetention(policy, (removed, tests) =>
            {
                var confirmation = CreateHistoryRemovalConfirmation(removed, tests,
                    OwnedWindows.OfType<HistorySettingsDialog>().FirstOrDefault() ?? (Window)this);
                confirmation.ShowDialog();
                return confirmation.Confirmed;
            });
            if (applied)
            {
                RefreshHistoryList();
                if (_workspaceView == "history") ShowHistoryEntry();
            }
            return applied;
        }

        /// <summary>Asks before a setting deletes, with how many scans and how many speed tests would go.</summary>
        private ConfirmDialog CreateHistoryRemovalConfirmation(int removed, int tests, Window? owner = null)
        {
            var dialog = new ConfirmDialog(Loc("Str_History_Settings"),
                tests == 0 ? string.Format(Loc("Str_History_RemoveConfirm"), removed)
                    : removed == 0 ? string.Format(Loc("Str_History_RemoveTestsConfirm"), tests)
                    : string.Format(Loc("Str_History_RemoveBothConfirm"), removed, tests),
                Loc(tests == 0 ? "Str_History_Delete" : "Str_Card_Delete"), Loc("Str_Btn_Cancel"));
            if (owner != null) dialog.Owner = owner;
            dialog.OkButton.Width = double.NaN;
            dialog.OkButton.MinWidth = 80;
            dialog.DefaultToCancel();   // pruned scans can't be brought back
            return dialog;
        }

        /// <summary>
        /// Ctrl+H and the rail button open the history sidebar and show the selected snapshot.
        /// Pressing it again with the sidebar already open closes it, so the one control both
        /// reveals and dismisses the panel.
        /// </summary>
        private void HistoryButton_Click(object sender, RoutedEventArgs e)
        {
            ShortcutsOverlay.Visibility = Visibility.Collapsed;
            AboutOverlay.Visibility = Visibility.Collapsed;
            bool wasOpen = !_sidebarCollapsed && _sidebarSection == "history";
            ShowSidebarSection("history");
            if (!wasOpen) ShowHistoryEntry();
        }

        /// <summary>
        /// Set while the list is being repopulated. Swapping the workspace from inside the
        /// selection event that a repopulate raises re-enters the list's container generator
        /// mid-measure, which throws. The caller drives the pane once the list has settled.
        /// </summary>
        private bool _syncingHistory;

        private void RefreshHistoryList()
        {
            _syncingHistory = true;
            try
            {
                var selected = HistoryList.SelectedItem as ScanHistoryEntry;
                var entries = HistoryEntries();
                HistoryList.ItemsSource = entries;
                HistoryList.SelectedItem = HistoryRuns.Selection(entries, selected);
            }
            finally { _syncingHistory = false; }
        }

        /// <summary>Whether History lists every Location rather than the scan workspace's.</summary>
        private bool _historyAllLocations = App.GetSetting("HistoryAllLocations") == "1";

        /// <summary>
        /// Newest first. Each entry keeps the store it came from, so its baseline is picked from
        /// its own Location, and is labeled with that Location when every Location is listed.
        /// </summary>
        // Any run can be deleted from the list: right-click Delete, or the Delete key.
        private void InitHistoryDelete()
        {
            WatchHistoryFiles();
            // The saved-scan card: the run's name over its date and target, and its two verbs.
            // Rebuilt as it opens, so the header and the captions follow the selection and the
            // current language.
            HistoryList.ContextMenu = ScanCards.Menu();
            HistoryList.PreviewMouseRightButtonDown += (_, e) =>
            {
                if (ItemsControl.ContainerFromElement(HistoryList, e.OriginalSource as DependencyObject) is ListBoxItem row)
                    row.IsSelected = true;
            };
            HistoryList.ContextMenuOpening += (_, e) =>
            {
                if (HistoryList.SelectedItem is not ScanHistoryEntry entry) { e.Handled = true; return; }
                PrepareHistoryRunCard(entry);
            };
            HistoryList.PreviewKeyDown += (_, e) =>
            {
                if (System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.None) return;
                if (e.Key == System.Windows.Input.Key.Delete) DeleteSelectedHistoryEntry();
                else if (e.Key == System.Windows.Input.Key.F2) RenameSelectedHistoryEntry();
                else return;
                e.Handled = true;
            };
        }

        /// <summary>The saved-scan card: the run's name over its date and target, Delete in the header, then
        /// Rename and the run's CSV and HTML exports as tiles. The exports write what the History pane shows for
        /// that run, the same files its own card and Ctrl+E write. All of them mean the card's own run: the list can be
        /// read again while the card is open, and then another run can be the selected one.</summary>
        internal void PrepareHistoryRunCard(ScanHistoryEntry entry)
        {
            if (HistoryList.ContextMenu is not ContextMenu menu) return;
            var card = ScanCards.Prepare(menu);
            string when = entry.ScannedAt.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture);
            card.Items.Add(ScanCards.Header(card, entry.DisplayName, entry.DisplayName == entry.Target ? when : when + "  ·  " + entry.Target,
                Loc(entry.IsSpeedTest ? "Str_History_DeleteTest" : "Str_History_DeleteScan"), "Delete", () => DeleteHistoryEntry(entry)));
            if (entry.IsSpeedTest)
            {
                // No devices, so nothing to export.
                card.Items.Add(ScanCards.Grid(card, new[]
                {
                    new KillerFamily.Controls.CardTile("\uE8AC", Loc("Str_History_RenameTest"), "F2", () => RenameHistoryEntry(entry)) { Id = "Rename", Shown = Loc("Str_Card_Rename") },
                }));
                return;
            }
            bool devices = entry.Devices.Count > 0;
            card.Items.Add(ScanCards.Grid(card, new[]
            {
                new KillerFamily.Controls.CardTile("\uE8AC", Loc("Str_History_Rename"), "F2", () => RenameHistoryEntry(entry)) { Id = "Rename", Shown = Loc("Str_Card_Rename") },
                new KillerFamily.Controls.CardTile("", Loc("Str_Export_Csv"), "Ctrl+E", () => ExportHistoryRun(entry, html: false), false, devices) { Id = "Csv" },
                new KillerFamily.Controls.CardTile("", Loc("Str_Export_Html"), "Ctrl+Shift+E", () => ExportHistoryRun(entry, html: true), false, devices) { Id = "Html", Icon = "code" },
            }));
        }

        // The card can open before the deferred selection change has shown the run, so the pane is pointed
        // at it first; the export then writes that run and not the one shown before the right-click.
        private void ExportHistoryRun(ScanHistoryEntry entry, bool html)
        {
            if (HistoryList.SelectedItem is not ScanHistoryEntry now || !ReferenceEquals(now.Owner, entry.Owner) || !now.IsSameRun(entry)) return;
            ShowHistoryEntry();
            if (html) _historyWorkspace!.ExportHtml();
            else _historyWorkspace!.ExportCsv();
        }

        // A scan is named so one Location can keep several networks apart; an empty name
        // goes back to showing the target.
        private void RenameSelectedHistoryEntry()
        {
            if (HistoryList.SelectedItem is ScanHistoryEntry entry) RenameHistoryEntry(entry);
        }

        private void RenameHistoryEntry(ScanHistoryEntry entry)
        {
            var dialog = new InputDialog(Loc(entry.IsSpeedTest ? "Str_History_RenameTest" : "Str_History_Rename").TrimEnd('.'), entry.Target, Loc("Str_Rename_Label"), entry.Name,
                Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = this };
            dialog.ShowDialog();
            if (!dialog.Confirmed) return;
            HistoryRuns.Rename(entry.Owner ?? ShellLocation.History, entry, (dialog.Value ?? string.Empty).Trim());
            RefreshHistoryList();
            RefreshLocationsList();
            // The list now holds a fresh copy of the run; the pane is told, as it is after a delete.
            if (_workspaceView == "history") ShowHistoryEntry();
        }

        private void DeleteSelectedHistoryEntry()
        {
            if (HistoryList.SelectedItem is ScanHistoryEntry entry) DeleteHistoryEntry(entry);
        }

        private void DeleteHistoryEntry(ScanHistoryEntry entry)
        {
            HistoryRuns.Delete(entry.Owner ?? ShellLocation.History, entry);
            RefreshHistoryList();
            RefreshLocationsList();
            // The refresh selects another run without raising its change, so the pane is told here;
            // otherwise it would keep showing (and exporting) the run that was just deleted.
            ShowHistoryEntry();
        }

        private List<ScanHistoryEntry> HistoryEntries()
        {
            var sources = _historyAllLocations && LocationService.Loaded && !DemoData.Enabled && LocationService.Items.Count > 0
                ? LocationService.Items.Select(info => (Name: info.DisplayName, Data: LocationService.Get(info))).ToList()
                : [(Name: string.Empty, Data: ShellLocation)];
            var entries = new List<ScanHistoryEntry>();
            foreach (var (name, data) in sources)
            {
                var store = data.History;
                if (_historyFilter != "tests")
                    foreach (var entry in store.Entries)
                    {
                        entry.Owner = store;
                        entry.LocationName = name;
                        entries.Add(entry);
                    }
                // Speed tests join the scans here and nowhere else, so none can become a scan's baseline.
                if (_historyFilter != "scans")
                    foreach (var test in data.SpeedTests.Tests)
                    {
                        var entry = ScanHistoryEntry.ForSpeedTest(test, data.SpeedTests);
                        entry.Owner = store;
                        entry.LocationName = name;
                        entries.Add(entry);
                    }
            }
            return [.. entries.OrderByDescending(entry => entry.ScannedAt)];
        }

        /// <summary>What the list shows: "all", "scans" or "tests". It starts with all of it every time.</summary>
        private string _historyFilter = "all";

        private void HistoryFilter_Click(object sender, RoutedEventArgs e) { if (sender is FrameworkElement { Tag: string filter }) SetHistoryFilter(filter); }

        internal void SetHistoryFilter(string filter)
        {
            _historyFilter = filter;
            var buttons = new[] { HistoryFilterAll, HistoryFilterScans, HistoryFilterTests };
            bool fromKeyboard = buttons.Any(button => button.IsKeyboardFocused && !button.IsMouseOver);
            // The one in use can't be clicked, which is also what paints it in the accent.
            foreach (var button in buttons) button.IsEnabled = !Equals(button.Tag, filter);
            RefreshHistoryList();
            if (_workspaceView == "history") ShowHistoryEntry();
            // A button that can't be clicked loses the focus, and Tab would start over from the window.
            if (fromKeyboard) HistoryList.Focus();
        }

        private readonly System.Windows.Threading.DispatcherTimer _historyWatch = new() { Interval = TimeSpan.FromSeconds(5) };

        /// <summary>
        /// A scan or speed test another program saves, such as one from the command line, shows up here by itself: the files'
        /// dates are looked at when the window comes to the front and every few seconds while History is on screen.
        /// </summary>
        private void WatchHistoryFiles()
        {
            _historyWatch.Tick += (_, _) => { if ((!_sidebarCollapsed && _sidebarSection == "history") || _workspaceView == "history") RereadHistory(); };
            Activated += (_, _) => RereadHistory();
            Closed += (_, _) => _historyWatch.Stop();
            _historyWatch.Start();
        }

        internal void RereadHistory()
        {
            if (DemoData.Enabled || !LocationService.RereadHistory()) return;
            RefreshHistoryList();
            // Only a page with nothing on it follows; one showing a run keeps it.
            if (_workspaceView == "history" && _historyWorkspace is { IsEmpty: true }) ShowHistoryEntry();
        }

        private void SetHistoryAllLocations(bool all)
        {
            if (all == _historyAllLocations) return;
            _historyAllLocations = all;
            App.SetSetting("HistoryAllLocations", _historyAllLocations ? "1" : "0");
            RefreshHistoryList();
            if (_workspaceView == "history") ShowHistoryEntry();
        }

        /// <summary>
        /// Offered once after the first paint when the history file exists but cannot be read.
        /// The file is never overwritten while unreadable, so this only explains and retries.
        /// </summary>
        private void OfferHistoryRecovery()
        {
            var history = ShellLocation.History;
            while (history.LoadError is { } error)
            {
                string message = string.Format(Loc("Str_History_LoadFailed"), error, history.HistoryPath);
                if (MessageBox.Show(this, message, AppInfo.DisplayName, MessageBoxButton.YesNo, MessageBoxImage.Warning)
                    != MessageBoxResult.Yes) break;
                history.Load();
            }
            RefreshHistoryList();
            _historyWorkspace?.RefreshLocale();
        }

        /// <summary>Said once after the first paint when the speed tests exist but can't be read. The scans don't depend on them.</summary>
        private void TellSpeedTestsUnreadable()
        {
            if (ShellLocation.SpeedTests is { LoadError: { } error } tests)
                // The reason starts with the file's path, which the notice names at its end.
                ConfirmDialog.ShowNotice(string.Format(Loc("Str_Speed_LoadFailed"), error.Replace(tests.FilePath, "").Trim(), tests.FilePath), this);
        }

        /// <summary>
        /// Offered once after the first paint when the Location catalog could not be read or the
        /// first-start move into the first Place failed. The original files stay in use meanwhile.
        /// </summary>
        private void OfferLocationRecovery()
        {
            if (LocationService.LoadError is not { } error) return;
            MessageBox.Show(this, string.Format(Loc("Str_Loc_LoadFailed"), error), AppInfo.DisplayName,
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        /// <summary>The Location the scan workspace is in, which the sidebar lists follow.</summary>
        private LocationData ShellLocation => _scanWorkspace?.Location ?? (_startLocation ??= LocationService.Initial());
        private LocationData? _startLocation;

        private void HistoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingHistory) return;
            // Deferred for the same reason: let the list finish its own layout pass before the
            // workspace underneath it is replaced.
            Dispatcher.BeginInvoke(new Action(ShowHistoryEntry),
                System.Windows.Threading.DispatcherPriority.Background);
        }

        private void ShowHistoryEntry()
        {
            if (_historyWorkspace == null)
            {
                _historyWorkspace = new HistoryWorkspace
                {
                    LayoutTransform = new ScaleTransform(_appScale, _appScale),
                    HistorySource = () => ShellLocation.History
                };
                _historyWorkspace.UseTableHeaderStyle(_scanWorkspace?.ResultsGrid.ColumnHeaderStyle);
                _workspaceSummary.Children.Add(_historyWorkspace.DetachSummary());
                _workspaceSummary.LayoutTransform = new ScaleTransform(_appScale, _appScale);
                _historyWorkspace.CurrentScanRequested += () => ShowScanView("devices");
                _historyWorkspace.SidebarRequested += () => HistoryButton_Click(this, new RoutedEventArgs());
                _historyWorkspace.ScanRequested += () => { ShowScanView("devices"); _scanWorkspace?.Scan(); };
            }
            _historyWorkspace.ShowEntry(HistoryList.SelectedItem as ScanHistoryEntry);
            ShowWorkspaceContent(_historyWorkspace, "history");
        }
    }
}
