using System.Linq;
using System.Windows;

namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        private const string RailOrderSetting = "RailOrder";

        /// <summary>The App Settings gear, theme, language and shortcuts, from the rail's bottom edge.</summary>
        internal static readonly string[] RailEdgeNames = ["SettingsButton", "ThemeButton", "LangButton", "ShortcutsButton"];

        /// <summary>The rail buttons that can be dragged into any order, in their default order.</summary>
        internal static readonly string[] RailMovableNames = ["SpeedTestButton", "LocationsButton", "HistoryButton"];

        // The family rail order (RailOrder): the App Settings gear, theme, language and shortcuts hold
        // the rail's edge, the gear outermost so it is the last icon, directly below Theme. The speed
        // test, saved scans and history buttons can be dragged into any order above them.
        private void InitRailOrder()
            => RailOrder.Attach(RailButtons,
                RailEdgeNames.Select(RailButton).ToList(),
                RailMovableNames.Select(RailButton).ToList(),
                // The saved-scans button became Locations; a saved order keeps its place.
                App.GetSetting(RailOrderSetting)?.Replace("ProfilesButton", "LocationsButton"), value => App.SetSetting(RailOrderSetting, value));

        /// <summary>A rail button by its name in MainWindow.xaml. A name that isn't there stops the start, so a renamed button can't drop off the rail unnoticed.</summary>
        private FrameworkElement RailButton(string name) => FindName(name) as FrameworkElement
            ?? throw new InvalidOperationException($"MainWindow.xaml has no rail button named {name}.");
    }
}
