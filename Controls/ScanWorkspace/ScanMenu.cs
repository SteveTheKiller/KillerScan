using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using KillerFamily.Controls;

namespace KillerScan.Controls
{
    // Scan's split chevron, like KillerNotes' New button: a tile card with Deep
    // scan, which turns into Stop while a deep scan runs, and Scan settings, which opens the
    // settings card in its place from the same chevron. The chevron dims during a regular scan,
    // when neither is available, but stays live through a manual deep scan so it can stop it.
    public partial class ScanWorkspace
    {
        private bool CanDeepScan => !DemoMode && ActiveDevices.Count > 0 && _active.Cts == null;
        // What the open card was built for; UpdateDeepScanButton closes it once this changes.
        private (bool Scanning, bool Deep, bool CanDeep, bool Asking) ScanMenuState => (IsScanning, _rescanCts != null, CanDeepScan, _askCts != null);
        private (bool, bool, bool, bool) _scanMenuBuiltFor;
        partial void AddUserTile(List<CardTile> tiles);

        private void ScanMenuButton_Click(object sender, RoutedEventArgs e) => OpenScanMenu();

        /// <summary>
        /// Squares the inner corners of the split pair: Scan keeps its rounded left side, the
        /// chevron its rounded right side. The keys follow the theme, so 98SE stays square all round. New Place in the
        /// sidebar is split the same way. ink and edge are what Trash Polka draws.
        /// </summary>
        internal static void SplitCorners(Button button, string key)
        {
            void Apply()
            {
                button.ApplyTemplate();
                foreach (var part in new[] { "border", "tint", "ink", "edge" })
                    if (button.Template?.FindName(part, button) is Border border)
                        border.SetResourceReference(Border.CornerRadiusProperty, key);
            }
            Apply();
            button.Loaded += (_, _) => Apply();
        }

        internal ContextMenu? OpenScanMenu()
        {
            if (_disposed || !ScanMenuButton.IsEnabled) return null;
            var menu = ScanCards.Menu();
            // It hangs from the whole split button, Scan's left edge down.
            ScanCards.DropFrom(menu, ScanBtn);
            bool deepRunning = _rescanCts != null;
            _scanMenuBuiltFor = ScanMenuState;
            // No heading: the card hangs off Scan, and its tiles sit side by side.
            var tiles = new List<CardTile>
            {
                new CardTile(char.ConvertFromUtf32(deepRunning ? 0xE71A : 0xE721),
                    Loc(deepRunning ? "Str_Btn_Stop" : "Str_Btn_DeepScanAll"), null,
                    () => DeepScanAll_Click(this, new RoutedEventArgs()), false, deepRunning || CanDeepScan)
                    { Id = "DeepScan" },
                new CardTile(char.ConvertFromUtf32(0xE713), Loc("Str_Options_Title"), null,
                    // The tile has already closed this card, so the settings card takes its place.
                    () => OpenScanSettings(),
                    false, !IsScanning)
                    { Id = "ScanSettings" },
            };
            AddUserTile(tiles);
            menu.Items.Add(ScanCards.Grid(menu, tiles.Count, tiles));
            menu.Opened += (_, _) => Dispatcher.BeginInvoke(new System.Action(() =>
            {
                if (menu.IsOpen) ScanCards.FirstTile(menu)?.Focus();
            }), DispatcherPriority.Input);
            ScanMenuButton.ContextMenu = menu;
            menu.IsOpen = true;
            return menu;
        }

        /// <summary>
        /// The scan settings card. The chevron owns it, but it is placed under Scan so it lines up
        /// with the whole split button rather than the narrow arrow half.
        /// </summary>
        internal ContextMenu? OpenScanSettings()
        {
            if (_disposed || IsScanning) return null;
            if (ScanMenuButton.ContextMenu is ContextMenu { IsOpen: true } open) open.IsOpen = false;
            var menu = ScanOptionsMenu.Create(ScanBtn,() => !IsScanning && !_disposed, () => _active.Options,
                value => { if (!_disposed && !IsScanning) _active.Options = value; },
                new ScanOptionsMenu.AdapterHooks(() => AdapterChoice,
                    value => { if (!_disposed && !IsScanning) AdapterChoice = value; },
                    () => DemoMode ? [] : AvailableAdapters()));
            _scanMenuBuiltFor = ScanMenuState;
            ScanMenuButton.ContextMenu = menu;
            menu.IsOpen = true;
            return menu;
        }
    }
}
