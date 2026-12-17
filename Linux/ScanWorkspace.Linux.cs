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
    private void InitializeLinux() { HookEvents(); _ = TopologyPanShift; ScanMenuButton.ContextMenuOpening += (_, e) => { e.Handled = true; OpenScanMenu(); }; }
    private TranslateTransform TopologyPanShift => TopologyZoomHost.Shift;
    private DataGridColumn ColIp => ResultsGrid.Columns[0];
    private DataGridColumn ColHost => ResultsGrid.Columns[1];
    private DataGridColumn ColMac => ResultsGrid.Columns[2];
    private DataGridColumn ColVendor => ResultsGrid.Columns[3];
    private DataGridColumn ColType => ResultsGrid.Columns[4];
    private DataGridColumn ColPorts => ResultsGrid.Columns[5];
}
