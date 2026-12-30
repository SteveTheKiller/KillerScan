using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan.Services;

namespace KillerScan.Controls
{
    // The Place picker: the button in the scan bar, the card it opens and the saved scans in it.
    public partial class ScanWorkspace
    {
        private void UpdateLocationLabel()
        {
            if (LocationLabel == null) return;
            LocationLabel.Text = LocationName;
            // The Location's own icon (LocationIcons); the pin when it has none.
            LocationGlyph.Text = LocationIcons.Glyph(_location.Info is { } shown ? (LocationService.Find(shown.Id) ?? shown).DisplayIcon : null);
            System.Windows.Automation.AutomationProperties.SetName(LocationButton,
                Loc("Str_Loc_Title") + ": " + LocationName);
            // The notes are a glance away on the button, so the gateway or the person to call
            // is visible without opening anything.
            string notes = _location.Info is { } info ? (LocationService.Find(info.Id)?.Notes ?? info.Notes).Trim() : string.Empty;
            LocationButton.ToolTip = notes.Length == 0 ? Loc("Str_Loc_Title") + ": " + LocationName
                : Loc("Str_Loc_Title") + ": " + LocationName + "\n\n" + notes;
        }

        // The picker: a click (or a right-click) opens the dropdown. The sidebar's Locations list
        // is for managing them, through Manage at the foot of the dropdown.
        private void LocationButton_Click(object sender, RoutedEventArgs e) => OpenLocationMenu();

        private void OpenLocationMenu()
        {
            if (!LocationButton.IsEnabled) return;
            var menu = BuildPlaceCard(counts: true);
            LocationButton.ContextMenu = menu;
            menu.IsOpen = true;
        }

        private void LocationButton_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            e.Handled = true;
            OpenLocationMenu();
        }

        // Built again whenever the tab moves, so it doesn't read every Location's history for the counts.
        private ContextMenu BuildLocationMenu() => BuildPlaceCard(counts: false);

        private string ScansIn(LocationInfo info)
        {
            int scans = LocationService.ScanCount(info);
            return scans == 0 && !LocationService.HasSpeedTests(info) ? Loc("Str_Loc_Empty") : string.Format(Loc(ScanStatusText.Counted("Str_Loc_Scans", scans)), scans);
        }

        /// <summary>
        /// The Place card: where this tab is, with Edit in the header, over the Places to switch to with how many scans
        /// each holds, and Scan without saving. A Place with saved scans lists them. Then the verbs as full rows of three:
        /// Save scan, New and Manage always, and Rename scan, Delete scan and Export where there are saved scans.
        /// </summary>
        private ContextMenu BuildPlaceCard(bool counts)
        {
            var menu = ScanCards.Menu();
            ScanCards.DropFrom(menu, LocationButton);
            bool editable = LocationService.Editable && !DemoMode;
            bool own = editable && _location.Info != null && !_location.IsShared;
            // Read through the catalog, as LocationName does: the tab's Info is the copy taken when it was chosen.
            var current = _location.Info is { } held ? LocationService.Find(held.Id) ?? held : null;
            menu.Items.Add(KillerFamily.Controls.CardBuilder.Header(current?.ToString() ?? LocationName,
                Loc(_location.IsTemporary ? "Str_Loc_TemporaryHint" : "Str_Loc_SavesHere"),
                KillerFamily.Controls.CardBuilder.HeaderGlyph(LocationIcons.Glyph(current?.DisplayIcon), "PrimaryBrush"),
                actions: own ? EditButton(menu) : null));
            foreach (var info in LocationService.Items.OrderBy(item => item.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            {
                var captured = info;
                var item = new DetailMenuItem
                {
                    Header = info.ToString(),
                    InputGestureText = counts ? ScansIn(info) : string.Empty,
                    IsCheckable = true,
                    IsChecked = _location.Info?.Id == info.Id
                };
                item.Click += (_, _) => SetLocation(LocationService.Get(captured));
                menu.Items.Add(item);
            }
            var unsaved = new MenuItem { IsCheckable = true, IsChecked = _location.IsTemporary, Uid = "ScanUnsaved" };
            unsaved.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Str_Loc_ScanUnsaved");
            unsaved.Click += (_, _) => SetLocation(LocationData.Temporary());
            menu.Items.Add(unsaved);

            // This Location's saved scans, under the Locations: a click loads one into the scan
            // bar, ready to scan. A nicknamed scan shows its target on the right.
            var scans = SavedScansHere();
            if (scans.Count > 0)
            {
                menu.Items.Add(new Separator());
                foreach (var profile in scans)
                {
                    var captured = profile;
                    var item = new DetailMenuItem
                    {
                        Header = ScanLabel(profile),
                        InputGestureText = HasNickname(profile) ? profile.Target : string.Empty,
                        Icon = MenuGlyph.Create(0xE81C),
                        IsEnabled = !IsScanning,
                    };
                    item.Click += (_, _) => LoadSavedScan(captured);
                    menu.Items.Add(item);
                }
            }

            // The verbs, as tiles: a tile with a list opens it beside itself. Only the actions that have a
            // shortcut show one (Shell/Shortcuts.cs).
            var save = BuildSaveScanItem();
            bool canSave = editable && !IsScanning;
            var verbs = new List<KillerFamily.Controls.CardTile>
            {
                save.Items.Count > 0
                    ? ScanCards.Flyout("\uE74E", Loc("Str_Loc_SaveScan"), null, ScanCards.RowsOf(save), canSave) with { Id = "SaveScan", Mirror = true }
                    : new("\uE74E", Loc("Str_Loc_SaveScan"), null,
                        () => save.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)), false, canSave) { Id = "SaveScan" },
                new("\uE710", Loc("Str_Loc_New"), "Ctrl+Alt+S", NewLocation, false, canSave) { Id = "New", Shown = Loc("Str_Card_New") },
                new("\uE707", Loc("Str_Loc_Manage"), "Ctrl+Shift+P", () => ManageLocationsRequested?.Invoke(this, EventArgs.Empty)) { Id = "Manage" },
            };
            if (own && scans.Count > 0)
            {
                verbs.Add(ScanCards.Flyout("\uE8AC", Loc("Str_History_Rename"), null,
                    ScanCards.RowsOf(ScanSubmenu("Str_History_Rename", 0xE8AC, scans, RenameSavedScan)), !IsScanning) with { Id = "RenameScan", Mirror = true });
                verbs.Add(ScanCards.Flyout("\uE74D", Loc("Str_Loc_DeleteScan"), null,
                    ScanCards.RowsOf(ScanSubmenu("Str_Loc_DeleteScan", 0xE74D, scans, DeleteSavedScan)), !IsScanning) with { Id = "DeleteScan", Mirror = true });
                verbs.Add(new("\uEDE1", Loc("Str_Loc_Export"), null, ExportLocation) { Id = "Export", Shown = Loc("Str_Card_Export") });
            }
            menu.Items.Add(ScanCards.Grid(menu, verbs));
            return menu;
        }

        /// <summary>Edit in the card's header, where a card for one thing has its Delete: the same button with a pencil.</summary>
        private Button EditButton(ContextMenu card)
        {
            string name = Loc("Str_Loc_Edit").TrimEnd('.');
            var button = new Button
            {
                Content = "\uE70F", Uid = "Edit", ToolTip = KillerFamily.Controls.CardBuilder.Tip(name, "F2"),
                // The toolbar style carries no icon font, so the glyph names the font the tiles draw with.
                FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
            };
            button.SetResourceReference(FrameworkElement.StyleProperty, "ToolbarButton");
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            System.Windows.Automation.AutomationProperties.SetAcceleratorKey(button, "F2");
            button.Click += (_, _) => { card.IsOpen = false; RenameLocation(); };
            return button;
        }

        private List<ScanProfile> SavedScansHere() => _location.IsTemporary ? []
            : _location.SavedScans.Items.OrderBy(ScanLabel, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>A name other than the target itself (a blank save stores the target as the name).</summary>
        private static bool HasNickname(ScanProfile profile) => profile.Name.Trim().Length > 0
            && !string.Equals(profile.Name.Trim(), profile.Target.Trim(), StringComparison.OrdinalIgnoreCase);

        private static string ScanLabel(ScanProfile profile) => HasNickname(profile) ? profile.Name.Trim() : profile.Target;

        /// <summary>Puts a saved scan's target, settings and adapter into the scan bar. Scanning is
        /// a separate press, so loading and running stay distinct.</summary>
        internal void LoadSavedScan(ScanProfile profile)
        {
            if (IsScanning) return;
            LoadProfile(profile);
            _runDeepAfterScan = profile.DeepScanAfter;
            _deepAfterTarget = profile.Target;
            AdapterChoice = profile.Adapter ?? string.Empty;
            _loadedScan = profile;
        }

        // The saved scan last loaded from the picker, so saving it out of the migrated holding
        // Location moves it rather than copying it.
        private ScanProfile? _loadedScan;

        private void MoveOutOfHolding(LocationInfo target, string? name)
        {
            if (!SaveScanInto(LocationService.Get(target), name)) return;
            if (_loadedScan is { } moved && _location.SavedScans.Items.Contains(moved)
                && string.Equals(moved.Target.Trim(), Targets.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                _loadedScan = null;
                DeleteSavedScan(moved);
            }
        }

        private MenuItem ScanSubmenu(string key, int glyph, List<ScanProfile> scans, Action<ScanProfile> act)
        {
            var parent = new MenuItem { Icon = MenuGlyph.Create(glyph), IsEnabled = !IsScanning };
            parent.SetResourceReference(HeaderedItemsControl.HeaderProperty, key);
            foreach (var profile in scans)
            {
                var captured = profile;
                var item = new MenuItem { Header = ScanLabel(profile) };
                item.Click += (_, _) => act(captured);
                parent.Items.Add(item);
            }
            return parent;
        }

        private MenuItem MenuText(string key, Action click, bool enabled = true, int glyph = 0, string gesture = "")
        {
            var item = new MenuItem { IsEnabled = enabled, InputGestureText = gesture };
            if (glyph != 0) item.Icon = MenuGlyph.Create(glyph);
            item.SetResourceReference(HeaderedItemsControl.HeaderProperty, key);
            item.Click += (_, _) => click();
            return item;
        }

        /// <summary>
        /// Save scan: inside a Location it asks for an optional name and saves the scan bar there.
        /// While nothing is being saved it opens a list of Locations (and New Location) to save into,
        /// which also moves the results there.
        /// </summary>
        private MenuItem BuildSaveScanItem()
        {
            var save = new MenuItem { Icon = MenuGlyph.Create(0xE74E), IsEnabled = !IsScanning };
            save.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Str_Loc_SaveScan");
            if (!_location.IsTemporary && !InImportedScans)
            {
                save.Click += (_, _) =>
                {
                    var dialog = new InputDialog(Loc("Str_Loc_SaveScan"), Targets.Trim(), Loc("Str_Rename_Label"),
                        string.Empty, Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
                    dialog.ShowDialog();
                    if (dialog.Confirmed) SaveCurrentScan(dialog.Value);
                };
                return save;
            }
            foreach (var info in LocationService.Items.Where(item => !LocationService.IsImportedScans(item))
                         .OrderBy(item => item.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            {
                var captured = info;
                var item = new MenuItem { Header = info.ToString() };
                item.Click += (_, _) =>
                {
                    // Optional name; blank keeps the target as its label.
                    var dialog = new InputDialog(Loc("Str_Loc_SaveScan"), captured.ToString(), Loc("Str_Rename_Label"),
                        string.Empty, Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
                    dialog.ShowDialog();
                    if (!dialog.Confirmed) return;
                    if (InImportedScans) MoveOutOfHolding(captured, dialog.Value);
                    else SaveResultsTo(LocationService.Get(captured), dialog.Value);
                };
                save.Items.Add(item);
            }
            if (save.Items.Count > 0) save.Items.Add(new Separator());
            save.Items.Add(MenuText("Str_Loc_New", CreateLocationAndSave, true, 0xE710));
            return save;
        }

        /// <summary>Renames a saved scan of this Location. A blank name goes back to the target,
        /// which is what an un-nicknamed scan shows.</summary>
        private void RenameSavedScan(ScanProfile profile)
        {
            // The store is taken before the dialog, so the rename lands in the Location the menu
            // showed even if this tab moves while the dialog is open.
            var store = _location.SavedScans;
            var dialog = new InputDialog(Loc("Str_History_Rename"), profile.Target, Loc("Str_Rename_Label"),
                HasNickname(profile) ? profile.Name : string.Empty, Loc("Str_Rename_Save"), Loc("Str_Btn_Cancel")) { Owner = Window.GetWindow(this) };
            dialog.ShowDialog();
            if (!dialog.Confirmed) return;
            string name = dialog.Value.Trim();
            if (name.Length == 0) name = profile.Target;
            if (name == profile.Name) return;
            // Only a failed write asks. A taken name has its own message, and a scan another window
            // deleted simply leaves the list.
            bool taken = false;
            PersistenceFeedback.Attempt(() => store.Rename(profile, name, out taken) || taken || store.SaveError == null, () => store.SaveError);
            if (taken) StatusText.Text = string.Format(Loc("Str_Loc_ScanNameTaken"), name);
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }

        private void DeleteSavedScan(ScanProfile profile)
        {
            var store = _location.SavedScans;
            PersistenceFeedback.Check(store.Delete(profile), store.Retry, () => store.SaveError);
            if (InImportedScans) SavedScansEmptied?.Invoke(this, EventArgs.Empty);
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The migrated holding Location lost a scan; the shell retires it once empty.</summary>
        public event EventHandler? SavedScansEmptied;
    }
}
