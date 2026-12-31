using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using KillerFamily.Controls;

namespace KillerScan.Controls
{
    public partial class ScanWorkspace
    {
        // The grid's columns as the XAML builds them, taken before a saved layout is restored:
        // Reset width and Reset columns put a column back to these.
        private Dictionary<string, (int Index, DataGridLength Width)> _columnDefaults = new();

        private void CaptureColumnDefaults() =>
            _columnDefaults = ColumnMap().ToDictionary(kv => kv.Key, kv => (ResultsGrid.Columns.IndexOf(kv.Value), kv.Value.Width));

        private static bool SameWidth(DataGridLength a, DataGridLength b) =>
            a.UnitType == b.UnitType && (a.UnitType is DataGridLengthUnitType.Auto or DataGridLengthUnitType.SizeToCells
                or DataGridLengthUnitType.SizeToHeader || Math.Abs(a.Value - b.Value) < 0.5);

        private bool WidthChanged(string key) =>
            _columnDefaults.TryGetValue(key, out var d) && !SameWidth(ColumnMap()[key].Width, d.Width);

        private bool LayoutChanged() => ColumnMap().Any(kv =>
            (kv.Value.Visibility != Visibility.Visible && !ComesAndGoes(kv.Key)) || WidthChanged(kv.Key) ||
            (_columnDefaults.TryGetValue(kv.Key, out var d) && kv.Value.DisplayIndex != d.Index));

        // "Logged in" is there only while it has something to say, so whether it shows is no part of the layout.
        private static bool ComesAndGoes(string key) => key == "ColUser";
        private Dictionary<string, DataGridColumn> OfferedColumns()
        {
            bool answers = false;
            LookForAnswers(ref answers);
            return ColumnMap().Where(kv => !ComesAndGoes(kv.Key) || answers).ToDictionary(kv => kv.Key, kv => kv.Value);
        }
        partial void LookForAnswers(ref bool any);
        partial void MapUserColumn(Dictionary<string, DataGridColumn> map);

        /// <summary>The column header a right-click landed on, or null when it was not on the header row.</summary>
        private static DataGridColumnHeader? HeaderAt(DependencyObject? source)
        {
            for (var node = source; node != null;
                 node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
            {
                if (node is DataGridColumnHeader header) return header;
                if (node is DataGridRow or DataGrid) return null;
            }
            return null;
        }

        /// <summary>
        /// The column card, opened by a right-click on the header row in place of the device card: the column's
        /// name over Hide column, Reset width and Reset columns, and a Columns list that shows or hides each one.
        /// Off any column (the empty header past the last one) it keeps only the tiles for every column.
        /// </summary>
        internal ContextMenu OpenColumnCard(DataGridColumn? column)
        {
            var map = OfferedColumns();
            string? key = column == null ? null : map.FirstOrDefault(kv => ReferenceEquals(kv.Value, column)).Key;
            var card = ScanCards.Menu();
            card.PlacementTarget = ResultsGrid;
            card.Placement = PlacementMode.MousePoint;
            card.Items.Add(ScanCards.Header(card, key == null ? Loc("Str_ColCard_Columns") : column!.Header?.ToString() ?? key,
                key == null ? null : Loc("Str_ColCard_Meta"), icon: CardBuilder.HeaderGlyph("\uE8A9", "PrimaryBrush")));

            // A tile that would do nothing is left off, not dimmed: Hide column while another
            // column is on show, Reset width once this one was resized, Reset columns once anything moved.
            var tiles = new List<CardTile>();
            if (key != null && CanHide(column!))
                tiles.Add(new CardTile("", Loc("Str_ColCard_Hide"), null, () => SetColumnShown(column!, false)) { Id = "HideColumn", Drawing = IconDrawing.EyeOff });
            if (key != null && WidthChanged(key))
                tiles.Add(new CardTile("", Loc("Str_ColCard_ResetWidth"), null, () => ResetColumnWidth(key)) { Id = "ResetWidth", Icon = "size-reset" });
            if (LayoutChanged())
                tiles.Add(new CardTile("\uE777", Loc("Str_ColCard_ResetAll"), null, ResetColumns) { Id = "ResetColumns" });
            var rows = map.Values.OrderBy(c => c.DisplayIndex).Select(c =>
            {
                bool on = c.Visibility == Visibility.Visible;
                var row = new MenuItem { Header = c.Header?.ToString(), IsCheckable = true, IsChecked = on, IsEnabled = !on || CanHide(c) };
                var target = c;
                row.Click += (_, _) => SetColumnShown(target, row.IsChecked);
                return (object)row;
            });
            tiles.Add(ScanCards.Flyout("", Loc("Str_ColCard_Columns"), null, rows) with { Id = "ColumnList" });
            // One or two tiles narrow the card to their width rather than leave empty cells.
            card.Items.Add(tiles.Count < ScanCards.Columns ? ScanCards.Grid(card, tiles.Count, tiles) : ScanCards.Grid(card, tiles));
            card.IsOpen = true;
            return card;
        }

        private void SetColumnShown(DataGridColumn column, bool shown)
        {
            if (!shown && !CanHide(column)) return;
            column.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            SaveColumnLayout();
        }

        // The last column on show stays: a grid with no columns has nothing left to right-click. "Logged in" doesn't count,
        // because it goes by itself with the next scan.
        private bool CanHide(DataGridColumn column) =>
            ColumnMap().Any(kv => kv.Value != column && !ComesAndGoes(kv.Key) && kv.Value.Visibility == Visibility.Visible);

        private void ResetColumnWidth(string key)
        {
            if (!_columnDefaults.TryGetValue(key, out var d)) return;
            ColumnMap()[key].Width = d.Width;
            if (key == "ColMac") FitMacColumn();
            SaveColumnLayout();
        }

        private void ResetColumns()
        {
            var map = ColumnMap();
            foreach (var kv in map)
            {
                if (!ComesAndGoes(kv.Key)) kv.Value.Visibility = Visibility.Visible;
                if (_columnDefaults.TryGetValue(kv.Key, out var d)) kv.Value.Width = d.Width;
            }
            foreach (var kv in _columnDefaults.OrderBy(kv => kv.Value.Index))
                if (map.TryGetValue(kv.Key, out var col) && kv.Value.Index >= 0 && kv.Value.Index < ResultsGrid.Columns.Count)
                    col.DisplayIndex = kv.Value.Index;
            FitMacColumn();
            SaveColumnLayout();
        }
        private Dictionary<string, DataGridColumn> ColumnMap()
        {
            var map = new Dictionary<string, DataGridColumn>
            {
                ["ColIp"]     = ColIp,
                ["ColHost"]   = ColHost,
                ["ColMac"]    = ColMac,
                ["ColVendor"] = ColVendor,
                ["ColType"]   = ColType,
                ["ColPorts"]  = ColPorts,
            };
            MapUserColumn(map);
            return map;
        }

        /// <summary>
        /// Keeps the MAC column at least as wide as a full address in the grid's current font,
        /// so neither a drag, a saved width from an older version nor a wider theme font can cut
        /// one off. The widest hex digit stands in for every position.
        /// </summary>
        private void FitMacColumn()
        {
            var sample = new System.Windows.Media.FormattedText("DD:DD:DD:DD:DD:DD",
                System.Globalization.CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight,
                new System.Windows.Media.Typeface(ResultsGrid.FontFamily, ResultsGrid.FontStyle, System.Windows.FontWeights.SemiBold, ResultsGrid.FontStretch),
                ResultsGrid.FontSize, System.Windows.Media.Brushes.Black,
                System.Windows.Media.VisualTreeHelper.GetDpi(this).PixelsPerDip);
            // Cell padding, the gridline and the sort glyph's room in the header.
            double needed = Math.Ceiling(sample.WidthIncludingTrailingWhitespace) + 24;
            ColMac.MinWidth = Math.Max(110, needed);
            if (ColMac.Width.IsAbsolute && ColMac.Width.Value < ColMac.MinWidth)
                ColMac.Width = new DataGridLength(ColMac.MinWidth);
        }

        /// <summary>
        /// A table with too little room takes it from its columns, down to their smallest width, and cuts the text in them off.
        /// The IP and Type columns' smallest width follows their longest text: an address without its last digits is another device's.
        /// </summary>
        private void KeepAddressesWhole(object? sender, EventArgs e)
        {
            foreach (var column in new DataGridColumn[] { ColIp, ColType })
            {
                double wanted = column.Width.IsAuto ? Math.Ceiling(column.Width.DesiredValue) : 0;
                if (wanted > column.MinWidth) column.MinWidth = wanted;
            }
        }

        private void SaveColumnLayout()
        {
            try
            {
                var parts = ColumnMap().Select(kv =>
                {
                    var c = kv.Value;
                    string w = c.Width.UnitType == DataGridLengthUnitType.Pixel
                        ? c.Width.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                        : "-";
                    // A hidden column carries a fourth field; a shown one keeps the three older versions read.
                    return $"{kv.Key}:{c.DisplayIndex}:{w}" + (c.Visibility == Visibility.Visible && !ComesAndGoes(kv.Key) ? "" : ":h");
                });
                App.SetSetting("GridColumns", string.Join("|", parts));
            }
            catch { /* best-effort */ }
        }

        private void RestoreColumnLayout()
        {
            string? s = App.GetSetting("GridColumns");
            if (string.IsNullOrWhiteSpace(s)) return;
            try
            {
                var map = ColumnMap();
                int count = ResultsGrid.Columns.Count;
                var order = new List<(DataGridColumn Col, int Idx)>();
                foreach (string part in s!.Split('|'))
                {
                    string[] f = part.Split(':');
                    if (f.Length is not (3 or 4) || !map.TryGetValue(f[0], out var col)) continue;
                    if (f.Length == 4 && f[3] == "h") col.Visibility = Visibility.Collapsed;
                    if (int.TryParse(f[1], out int idx) && idx >= 0 && idx < count)
                        order.Add((col, idx));
                    if (f[2] != "-" &&
                        double.TryParse(f[2], System.Globalization.NumberStyles.Float,
                                        System.Globalization.CultureInfo.InvariantCulture, out double w) &&
                        w > 0)
                        col.Width = new DataGridLength(w);
                }
                foreach (var (col, idx) in order.OrderBy(o => o.Idx))
                    col.DisplayIndex = idx;
                // A layout saved before 2.1.0 has no place for "Logged in", which its numbers push to the end.
                if (map.TryGetValue("ColUser", out var user) && !order.Any(o => o.Col == user))
                    user.DisplayIndex = ColHost.DisplayIndex + (user.DisplayIndex > ColHost.DisplayIndex ? 1 : 0);
                // A hand-edited setting that hides them all would leave nothing to right-click.
                if (map.Values.All(c => c.Visibility != Visibility.Visible))
                    foreach (var kv in map) if (!ComesAndGoes(kv.Key)) kv.Value.Visibility = Visibility.Visible;
            }
            catch { /* best-effort */ }
        }

        /// <summary>
        /// Lets a trimmed cell's tooltip open only when the text was actually cut, so a value
        /// that fits is not repeated back on hover.
        /// </summary>
#if NET48
        private void TrimmedCell_ToolTipOpening(object sender, ToolTipEventArgs e)
#else
        private void TrimmedCell_ToolTipOpening(object? sender, CancelRoutedEventArgs e)
#endif
        {
            if (sender is not TextBlock block || string.IsNullOrEmpty(block.Text)) { e.Handled = true; return; }
            var typeface = new System.Windows.Media.Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch);
            var text = new System.Windows.Media.FormattedText(block.Text, System.Globalization.CultureInfo.CurrentCulture,
                block.FlowDirection, typeface, block.FontSize, System.Windows.Media.Brushes.Black,
                System.Windows.Media.VisualTreeHelper.GetDpi(block).PixelsPerDip);
            double room = block.ActualWidth - block.Padding.Left - block.Padding.Right;
            if (text.WidthIncludingTrailingWhitespace <= room + 0.5) e.Handled = true;
        }
    }
}
