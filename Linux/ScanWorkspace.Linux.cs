using KillerScan.Models;
using KillerScan.Services;

namespace KillerScan.Controls;

// The Devices view's Linux-only pieces.
public partial class ScanWorkspace
{
    private readonly ImageBrush GrainBrush = new();

    /// <summary>Tab leaves a results table in one step, as on Windows; the arrow keys still move inside it.</summary>
    internal static void TabOutOfGrid(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab || sender is not DataGrid grid || (e.KeyModifiers & ~KeyModifiers.Shift) != 0) return;
        var way = e.KeyModifiers == KeyModifiers.Shift ? NavigationDirection.Previous : NavigationDirection.Next;
        var focus = TopLevel.GetTopLevel(grid)?.FocusManager;
        for (int step = 0; step < 256 && grid.IsKeyboardFocusWithin; step++) if (focus?.TryMoveFocus(way) != true) break;
        e.Handled = !grid.IsKeyboardFocusWithin;
    }

    /// <summary>A Type cell's tooltip says why the device has its type. Windows wires it in the cell's style, which Avalonia
    /// has no event setter for, so the cell showed an empty box.</summary>
    static ScanWorkspace() => Avalonia.Controls.ToolTip.ToolTipOpeningEvent.AddClassHandler<DataGridCell>((cell, e) =>
        Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ScanWorkspace>(cell)?.TypeCell_ToolTipOpening(cell, new(e)));

    /// <summary>A results table reached with the keyboard stands on a row, as on Windows (EnterGridCell).</summary>
    private static void EnterGrid(object? sender, FocusChangedEventArgs e)
    {
        if (sender is not DataGrid grid || !ReferenceEquals(e.Source, grid) || e.NavigationMethod is not (NavigationMethod.Tab or NavigationMethod.Directional)) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (grid.IsKeyboardFocusWithin && grid.SelectedItem == null && grid.ItemsSource?.Cast<object>().FirstOrDefault() is { } first)
            {
                grid.SelectedItem = first;
                grid.ScrollIntoView(first, null);
            }
        });
    }
    /// <summary>A table with too little room takes it from its columns here, down to their smallest width, where Windows keeps an
    /// Auto column as wide as its text. The address column's smallest width follows its longest address, so none loses its end.</summary>
    private void KeepAddressesWhole(object? sender, EventArgs e)
    {
        if (ColIp.Width is { IsAuto: true, DesiredValue: var wanted } && wanted > ColIp.MinWidth) ColIp.MinWidth = Math.Ceiling(wanted);
    }
    private void InitializeLinux() { HookEvents(); ResultsGrid.LayoutUpdated += KeepAddressesWhole; ResultsGrid.GotFocus += EnterGrid; ServicesGrid.GotFocus += EnterGrid; _ = TopologyPanShift; ScanMenuButton.ContextMenuOpening += (_, e) => { e.Handled = true; OpenScanMenu(); }; }
    private TranslateTransform TopologyPanShift => TopologyZoomHost.Shift;
    private DataGridColumn ColIp => ResultsGrid.Columns[0];
    private DataGridColumn ColHost => ResultsGrid.Columns[1];
    private DataGridColumn ColMac => ResultsGrid.Columns[2];
    private DataGridColumn ColVendor => ResultsGrid.Columns[3];
    private DataGridColumn ColType => ResultsGrid.Columns[4];
    private DataGridColumn ColPorts => ResultsGrid.Columns[5];
}
