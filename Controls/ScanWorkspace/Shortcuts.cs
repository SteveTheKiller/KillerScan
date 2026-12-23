using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace KillerScan.Controls
{
    public partial class ScanWorkspace
    {
        public void RescanSelected() => RescanSelected_Click(this, new RoutedEventArgs());
        public void SelectAll()
        {
            if (_showServices) ServicesGrid.SelectAll();
            else ResultsGrid.SelectAll();
            if (_showTopology) UpdateTopologySelectionVisuals();
        }
        public void CycleTopologyOrder()
        {
            SetView("topology");
            SetTopologyOrder((TopologyOrder)(((int)_topologyOrder + 1) % 4));
        }
        public void ShowTopologyOrder(int order)
        {
            if (order < 0 || order > 3) return;
            SetView("topology");
            SetTopologyOrder((TopologyOrder)order);
        }
        /// <summary>
        /// Whether the focused element answers Enter itself: a button (Scan, the Location banner,
        /// the rail, a view tab), a combo box, a list or menu row, a text box. Enter there must
        /// press or commit it, not open the selected device. Grid cells and topology nodes do not
        /// own Enter, so the browser shortcut still works from them.
        /// </summary>
        internal static bool FocusOwnsEnter(IInputElement? focused) =>
            focused is ButtonBase or ComboBox or ComboBoxItem
                or ListBoxItem or MenuItem or TextBoxBase
                // The view tabs are focusable tab surfaces with their own Enter handler.
                or TabSurfaceBorder;

        /// <summary>
        /// The scan bar's own keys while it rides on a view that is not the scan's (History, the
        /// terminal): F5 scans, Esc stops a running scan and Ctrl+F goes to the address box. The
        /// filter's Ctrl+Shift+F stays with the scan views, where the filter shows.
        /// </summary>
        internal bool HandleBarKey(Key key, ModifierKeys modifiers)
        {
            Action? action = (key, modifiers) switch
            {
                (Key.F5, ModifierKeys.None) => Scan,
                (Key.Escape, ModifierKeys.None) when IsScanning => Stop,
                (Key.F, ModifierKeys.Control) => FocusTargets,
                _ => null,
            };
            action?.Invoke();
            return action != null;
        }

        public void HandleKey(KeyEventArgs e)
        {
            if (e.Handled) return;
            var modifiers = Keyboard.Modifiers;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Enter && FocusOwnsEnter(Keyboard.FocusedElement)) return;
            bool ctrl = modifiers.HasFlag(ModifierKeys.Control);
            bool shift = modifiers.HasFlag(ModifierKeys.Shift);
            bool alt = modifiers.HasFlag(ModifierKeys.Alt);
            bool text = Keyboard.FocusedElement is TextBox;
            Action? action = null;
            if (!text && _showServices && HandleServiceShortcut(key, modifiers)) { e.Handled = true; return; }
            if (!text && ((key == Key.Apps && modifiers == ModifierKeys.None) || (key == Key.F10 && modifiers == ModifierKeys.Shift)))
            {
                if (_showTopology && SelectedDevice == null)
                {
                    UpdateTopologyOrderUi();
                    PrepareTopologyCard();
                    TopologyOrderButton.ContextMenu.PlacementTarget = TopologyCanvas;
                    TopologyOrderButton.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                    ((ContextMenu)TopologyOrderButton.ContextMenu).IsOpen = true; e.Handled = true; return;
                }
                PrepareDeviceContextMenu();
                UIElement? target = _showTopology
                    ? TopologyCanvas.Children.OfType<Border>().FirstOrDefault(border => ReferenceEquals(border.Tag, SelectedDevice))
                    : (ResultsGrid.SelectedItem == null ? null : ResultsGrid.ItemContainerGenerator.ContainerFromItem(ResultsGrid.SelectedItem)) as UIElement;
                ResultsGrid.ContextMenu.PlacementTarget = target ?? (_showTopology ? (UIElement)TopologyCanvas : ResultsGrid);
                ResultsGrid.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                ResultsGrid.ContextMenu.IsOpen = true; e.Handled = true; return;
            }
            if (!text && modifiers == ModifierKeys.None && key == Key.F2) action = () => RenameDevice_Click(this, new RoutedEventArgs());
            else if (!text && modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.B) action = () => TrustDevice_Click(this, new RoutedEventArgs());
            else if (!text && modifiers == (ModifierKeys.Control | ModifierKeys.Alt) && key == Key.N) action = () => ClearDeviceName_Click(this, new RoutedEventArgs());
            else if (!text && modifiers == (ModifierKeys.Control | ModifierKeys.Alt) && key == Key.T) action = () => ClearOverride_Click(this, new RoutedEventArgs());
            else if (key == Key.Escape && FilterBox.Visibility == Visibility.Visible) action = CloseFilter;
            else if (key == Key.Escape && IsScanning) action = Stop;
            else if (ctrl && shift && !alt && key == Key.F) action = FocusFilter;
            else if (ctrl && !shift && !alt && key == Key.F) action = FocusTargets;
            else if (ctrl && !shift && !alt && key == Key.E) action = () => Export("csv");
            else if (ctrl && shift && !alt && key == Key.E) action = () => Export("html");
            else if (ctrl && !shift && !alt && key == Key.R) action = RescanSelected;
            else if (ctrl && !shift && !alt && key == Key.I && !text && !_showServices) action = () => WhyType_Click(this, new RoutedEventArgs());
            // Ctrl+G, not an F key: arranging the topology is a thing you do repeatedly while
            // looking at it, so it sits with the other Ctrl chords rather than up on the F row.
            else if (ctrl && !shift && !alt && key == Key.G) action = CycleTopologyOrder;
            else if (ctrl && !shift && !alt && key >= Key.D1 && key <= Key.D4) action = () => ShowTopologyOrder(key - Key.D1);
            else if (ctrl && !shift && !alt && key >= Key.NumPad1 && key <= Key.NumPad4) action = () => ShowTopologyOrder(key - Key.NumPad1);
            else if (ctrl && !text)
            {
                if (key == Key.A && !shift && !alt) action = SelectAll;
                else if (key == Key.C) action = () =>
                {
                    if (shift) CopyMac_Click(this, new RoutedEventArgs());
                    else if (alt) CopyHostname_Click(this, new RoutedEventArgs());
                    else CopyIp_Click(this, new RoutedEventArgs());
                };
                else if (!alt && key == Key.S) action = () => RaiseDeviceAction(shift ? "SshAs" : "Ssh");
                else if (!alt && !shift && key == Key.P) action = () => RaiseDeviceAction("Ping");
                else if (!alt && !shift && key == Key.D) action = () => RaiseDeviceAction("Rdp");
            }
            else if (modifiers == ModifierKeys.None)
            {
                if (key == Key.F5) action = Scan;
                else if (key == Key.F7) action = () => SetView("services");
                else if (key == Key.F8) action = () => SetView("topology");
                else if (key == Key.Enter && !text && SelectedDevice != null) action = () => RaiseDeviceAction("Browser");
            }
            if (action != null) { action(); e.Handled = true; }
        }
        private void Menu_ForwardWheelToGrid(object sender, MouseWheelEventArgs e)
        {
            if (!e.Handled && ScrollTableUnderPointer(e.Delta)) e.Handled = true;
        }

        /// <summary>
        /// Scrolls the device table by a wheel movement when the pointer is over it, for a menu that holds the mouse
        /// while it is open. The table moves as far as it does under the wheel itself. False when it isn't there.
        /// </summary>
        internal bool ScrollTableUnderPointer(int delta)
        {
            var point = Mouse.GetPosition(ResultsGrid);
            if (point.X < 0 || point.Y < 0 || point.X > ResultsGrid.ActualWidth || point.Y > ResultsGrid.ActualHeight) return false;
            if (FindChildScrollViewer(ResultsGrid) is not { } viewer) return false;
            KillerFamily.Controls.WheelScroll.By(viewer,
                -KillerFamily.Controls.WheelScroll.Step(delta, SystemParameters.WheelScrollLines, viewer.ViewportHeight));
            return true;
        }
        private static ScrollViewer? FindChildScrollViewer(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is ScrollViewer scroll) return scroll;
                var found = FindChildScrollViewer(child);
                if (found != null) return found;
            }
            return null;
        }
    }
}
