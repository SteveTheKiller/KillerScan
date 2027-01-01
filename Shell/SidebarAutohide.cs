using System.Windows;
using System.Windows.Controls;

namespace KillerScan.Shell
{
    // Autohide rail (Shell/RailAutohide.cs) in this window: with the setting on, a folded sidebar's rail leaves the
    // window, and comes back over the results when the mouse rests at that edge.
    public partial class MainWindow
    {
        private const string RailAutohideSetting = "SidebarRailAutohide";

        private RailAutohide? _railAutohide;
        // The strip holds the chevron and every rail button, so it is the whole rail. It is as wide as the app size makes it (Sidebar.cs ScaleSidebar).
        private RailAutohide Autohide => _railAutohide ??= new RailAutohide(ScaleHost, DevicesPane, () => RailW, SidebarToggleStrip) { Ground = RailGround };

        private static bool RailAutohides => App.GetSetting(RailAutohideSetting) == "1";
        private bool RailAway => _railAutohide?.Away == true;

        // The free part of the rail opens and closes the sidebar, as its chevron does.
        private RailToggle? _railToggle;

        /// <summary>The first fold waits for the window: the rail listens to its frame, which isn't there before.</summary>
        private void InitRailAutohide()
        {
            _railToggle = new RailToggle(RailGrid, SidebarToggleBtn, () => RailButtons) { JustOut = () => _railAutohide?.JustOut == true };
            // The two cards of the rail that FlyoutPlacement doesn't place. History's export card is made each time (ShellExports.cs).
            foreach (var card in new[] { _sidebarCard, _scanWorkspace?.ExportButton.ContextMenu })
                if (card is ContextMenu menu) Autohide.KeepFor(menu);
            Loaded += (_, _) => { if (!RailAway) HideRail(shown: false); };
        }

        /// <summary>Takes a folded sidebar's rail off the results when the setting is on. shown: it stays out until the
        /// mouse has left it.</summary>
        private void HideRail(bool shown)
        {
            if (!_sidebarCollapsed || !RailAutohides || !IsLoaded) return;
            SidebarCol.BeginAnimation(ColumnDefinition.WidthProperty, null);
            SidebarCol.Width = new GridLength(0);
            Autohide.Fold(_sidebarRight ? SidebarSide.Right : SidebarSide.Left, shown);
            ApplyPaneInset();
        }

        /// <summary>Puts the rail back beside the results.</summary>
        private void ShowRail()
        {
            if (!RailAway) return;
            Autohide.Release();
            SidebarCol.Width = new GridLength(RailW);
            ApplyPaneInset();
        }

        /// <summary>Another size was picked for the icons. The panel keeps its width, and the results give or take the
        /// difference.</summary>
        private void ResizeRail()
        {
            RailGrid.UpdateLayout();   // whether the icons fit goes by their new size (FittingRailScale)
            RefreshSidebarWidth();
            UpdateSidebarSideMenu();
        }

        private void ToggleRailAutohide()
        {
            App.SetSetting(RailAutohideSetting, RailAutohides ? "0" : "1");
            if (RailAutohides) HideRail(shown: true);
            else ShowRail();
            UpdateSidebarSideMenu();
        }

        /// <summary>The pane touches the rail and keeps the theme's gap to the window's edge. The gap changes sides with the
        /// sidebar, and is on both while the rail is away, when both are window edges.</summary>
        private void ApplyPaneInset()
        {
            ScaleHost.Resources.Remove("DevicesPaneMargin");
            if ((_sidebarRight || RailAway) && Application.Current.TryFindResource("DevicesPaneMargin") is Thickness inset)
                ScaleHost.Resources["DevicesPaneMargin"] = new Thickness(inset.Right, inset.Top, RailAway ? inset.Right : inset.Left, inset.Bottom);
        }
    }
}
