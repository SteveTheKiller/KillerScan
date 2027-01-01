using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KillerScan.Controls;

namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        /// <summary>
        /// The history sidebar. KillerScan was the last app in the family whose rail had no
        /// panel behind it; this gives it one, following KillerNotes exactly. Collapsed, the
        /// lane is the rail's own width, so the window looks as it always did.
        /// </summary>
        private bool _sidebarCollapsed = true;

        /// <summary>The panel's width at 100% app size, as the user dragged it. It grows with the app size.</summary>
        private double _sidebarBaseWidth = SidebarDefaultPx;

        /// <summary>False until the user drags the panel. Until then it is as wide as the longest saved-scan date needs.</summary>
        private bool _sidebarWidthSaved;
        private bool _sidebarRight;

        private const double SidebarMinPx = 170;
        private const double SidebarDefaultPx = 176;
        private const double SidebarMaxPx = 480;

        // ScaleHost isn't scaled in this window (Workspace.cs ApplyAppScaleTo), so the panel and the rail each carry the app
        // size, and every width of the column is in the window's own units.
        private double PanelScale => _appScale > 0 ? _appScale : 1;
        private double _railScale = 1;

        /// <summary>The rail's width in the window. Whole pixels, so the results beside it keep a sharp edge.</summary>
        private double RailW => Math.Ceiling(RailBase * _railScale);

        /// <summary>The rail's width at 100% app size: the theme's, or that of the size chosen on the sidebar card (RailSizes.cs).</summary>
        private double RailBase => TryFindResource("RailColumnWidth") is GridLength width ? width.Value : RailSizes.Width;

        /// <summary>
        /// The open panel's width in the window. The default fits the widest date at full size. A width the user drags to is
        /// kept as is: narrower rows draw their text up to 15% smaller before trimming it (ShrinkToFit). It grows with the
        /// app size, but a wide one stops at the widest a drag allows, so the results keep their room.
        /// </summary>
        private double PanelW
        {
            get
            {
                double least = LeastPanelWidth(), usual = Math.Max(Math.Max(SidebarDefaultPx, least), DateFitLogicalWidth());
                return Math.Ceiling(Math.Min((_sidebarWidthSaved ? Math.Max(_sidebarBaseWidth, least) : usual) * PanelScale, Math.Max(SidebarMaxPx, usual * PanelScale)));
            }
        }

        /// <summary>The narrowest panel a drag allows, in logical units: never too narrow for the words on New Place.</summary>
        private double LeastPanelWidth()
        {
            var face = new Typeface(NewLocationButton.FontFamily, FontStyles.Normal, NewLocationButton.FontWeight, FontStretches.Normal);
#if NET48
            // At 100% Windows draws text with whole-pixel letters, which is the widest it gets at any app size.
            double words = new FormattedText(Loc("Str_Loc_NewTitle"), CultureInfo.CurrentCulture, FlowDirection, face, NewLocationButton.FontSize,
                Brushes.Black, null, TextFormattingMode.Display, VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
#else
            double words = new FormattedText(Loc("Str_Loc_NewTitle"), CultureInfo.CurrentCulture, FlowDirection, face, NewLocationButton.FontSize,
                Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
#endif
            // The plus sign, both halves, the row's margins, and 3 for the panel's edge and rounding.
            return Math.Max(SidebarMinPx, Math.Ceiling(words + Controls.MenuGlyph.Width(12) + NewLocationLabel.Margin.Left + NewLocationButton.Padding.Left + NewLocationButton.Padding.Right
                + NewLocationMenuButton.Width + NewLocationMenuButton.Margin.Left + LocationsFooter.Margin.Left + LocationsFooter.Margin.Right + 3));
        }

        /// <summary>Gives the panel and the rail the app size. The rail stops growing where the window is too low for it, so
        /// no icon leaves the window or reaches the chevron.</summary>
        private void ScaleSidebar()
        {
            _railScale = FittingRailScale();
            HistorySidebar.LayoutTransform = PanelScale == 1 ? Transform.Identity : new ScaleTransform(PanelScale, PanelScale);
            RailGrid.LayoutTransform = _railScale == 1 ? Transform.Identity : new ScaleTransform(_railScale, _railScale);
            RailButtons.Width = RailBase;
            SidebarToggleStrip.Width = RailW;
            SidebarClip.Margin = _sidebarRight ? new Thickness(RailW, 0, 0, 0) : new Thickness(0, 0, RailW, 0);
            SidebarResizeGrip.Margin = SidebarClip.Margin;
        }

        private double FittingRailScale()
        {
            double room = RailGround.ActualHeight;
            double needs = SidebarToggleBtn.DesiredSize.Height + RailButtons.Margin.Bottom;
            foreach (UIElement icon in RailButtons.Children) needs += icon.DesiredSize.Height;
            return room > 0 && needs > 0 ? Math.Min(PanelScale, Math.Max(1, room / needs)) : PanelScale;
        }

        /// <summary>
        /// The narrowest panel, in logical units, that shows the widest possible saved-scan date and
        /// a speed test's two speeds in full at their normal size. Measured with the font the rows actually draw in, so the default
        /// width holds in every theme and at every app zoom.
        /// </summary>
        private double DateFitLogicalWidth()
        {
            string widest = new DateTimeOffset(2026, 12, 28, 22, 58, 0, TimeSpan.Zero)
                .ToString("g", CultureInfo.CurrentCulture);
#if NET48
            var row = HistoryList.Items.Count > 0
                ? HistoryList.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem
                : null;
#else
            var row = HistoryList.ContainerFromIndex(0) as ListBoxItem;
#endif
            TextBlock? date = row == null ? null : FirstTextBlock(row);
            var face = date != null
                ? new Typeface(date.FontFamily, date.FontStyle, date.FontWeight, date.FontStretch)
                : new Typeface(HistoryList.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            // The unshrunk size: a row already drawn smaller must not talk the default width down.
            double size = date != null ? ShrinkToFit.BaseSize(date) : 13;
            double Wide(string what, Typeface with, double at) => new FormattedText(what, CultureInfo.CurrentCulture, FlowDirection, with, at,
                Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
            // Where dates are short, a speed test's line is the longer one: both speeds at 11 and its two arrows at 9.
            var plain = new Typeface(face.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            double text = Math.Max(Wide(widest, face, size), Wide(" " + 888.8.ToString("N1", CultureInfo.CurrentCulture) + "    " + 888.8.ToString("N1", CultureInfo.CurrentCulture) + " Mbps", plain, 11) + 2 * 9);
            // The icon and its gap (8) with 2 for the edge 98SE draws, row padding (9 each side), the list's own margins and border, and the scrollbar when
            // a long history shows one.
            // A list that isn't showing still has the bar of the last time it was.
            double scrollbar = HistoryList.Visibility == Visibility.Visible && FirstScrollBar(HistoryList) is { IsVisible: true } bar ? bar.ActualWidth : 0;
            return Math.Ceiling(text + Controls.MenuGlyph.Width(13) + 10 + 18 + HistoryList.Margin.Left + HistoryList.Margin.Right + 4 + scrollbar);
        }

        private static TextBlock? FirstTextBlock(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is TextBlock text and not KillerFamily.Accessibility.Glyph) return text;
                if (FirstTextBlock(child) is TextBlock found) return found;
            }
            return null;
        }

        private static ScrollBar? FirstScrollBar(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is ScrollBar { Orientation: Orientation.Vertical } bar) return bar;
                if (FirstScrollBar(child) is ScrollBar found) return found;
            }
            return null;
        }

        private void InitSidebar()
        {
            // The sidebar card: its title over a Left and a Right tile, the side in use checked, Autohide rail and the rail's three sizes.
            var menu = ScanCards.Menu();
            menu.Placement = PlacementMode.MousePoint;
            _sidebarCard = menu;
            SidebarToggleStrip.ContextMenu = menu;
            FlyoutPlacement.CloseOnSecondRightClick(SidebarToggleStrip);
            SidebarToggleBtn.ToolTipOpening += (_, _) =>
                SidebarToggleBtn.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Loc(_sidebarCollapsed ? "Str_TT_ExpandSidebar" : "Str_TT_CollapseSidebar"),
                    "F9");
            menu.Closed += (_, _) => UpdateSidebarSideMenu();   // what changed while it was open
            menu.PreviewKeyDown += (_, e) => { if (RailSizes.HandleKey(e)) menu.IsOpen = false; };
            RailSizes.Changed += ResizeRail;   // SidebarAutohide.cs
            Closed += (_, _) => RailSizes.Changed -= ResizeRail;
            InitNewLocationButton();   // LocationsSidebar.cs
            SidebarHeading.SetResourceReference(TextBlock.TextProperty, "Str_History_Title");
            SelectSidebarSide(string.Equals(App.GetSetting(SidebarSides.SettingName), "Right", StringComparison.OrdinalIgnoreCase), save: false);
            KillerScan.Services.ThemeManager.ThemeChanged += RefreshSidebarTheme;
            Closed += (_, _) => KillerScan.Services.ThemeManager.ThemeChanged -= RefreshSidebarTheme;
            // Always starts closed; a rail button opens it. Restoring the last open state brought
            // History back on every launch whatever was open before.
            _sidebarCollapsed = true;
            if (SavedPanelWidth() is { } width)
            {
                _sidebarBaseWidth = width;
                _sidebarWidthSaved = true;
            }
            ApplySidebarState();
            InitRailAutohide();   // SidebarAutohide.cs
            RailGround.SizeChanged += (_, _) => { if (Math.Abs(FittingRailScale() - _railScale) > 0.001) RefreshSidebarWidth(); };
        }

        private const string PanelWidthSetting = "SidebarWidthAt100";

        /// <summary>
        /// The width the user dragged the panel to, at 100% app size. Up to 2.0.2 it was saved under another name as the
        /// width in the window times the app size, beside text that didn't grow with the app. Divided by the app size it
        /// shows the same part of each row. The old setting stays, for somebody who goes back.
        /// </summary>
        private double? SavedPanelWidth()
        {
            static double? Number(string name) =>
                double.TryParse(App.GetSetting(name), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && value > 0 ? value : null;
            EnsureAppScaleConfigured();
            // A wide panel below 100% has a larger number than it is wide.
            if (Number(PanelWidthSetting) is { } now) return Math.Min(SidebarMaxPx / AppScaleMin, now);
            if (Number("HistorySidebarWidth") is not { } old) return null;
            // The app size itself is restored after the sidebar.
            double size = Math.Max(AppScaleMin, Math.Min(AppScaleMax, Number("AppScale") ?? 1));
            return Math.Min(SidebarMaxPx, Math.Max(SidebarMinPx, old)) / size;
        }

        private void SelectSidebarSide(bool right, bool save = true)
        {
            // An autohide rail goes back into its column first, and leaves again from the new side.
            bool railOut = _railAutohide?.IsOut == true;
            ShowRail();
            if (_sidebarRight != right)
            {
                var first = ScaleHost.ColumnDefinitions[0];
                ScaleHost.ColumnDefinitions.RemoveAt(0);
                ScaleHost.ColumnDefinitions.Add(first);
                foreach (UIElement child in ScaleHost.Children)
                    Grid.SetColumn(child, 2 - Grid.GetColumn(child) - Grid.GetColumnSpan(child));
            }
            _sidebarRight = right;
            if (save) App.SetSetting(SidebarSides.SettingName, right ? "Right" : "Left");
            RailButtons.HorizontalAlignment = right ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            SidebarToggleStrip.HorizontalAlignment = right ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            RailButtons.Margin = right ? new Thickness(0, 0, 2, 6) : new Thickness(2, 0, 0, 6);
            SidebarToggleBtn.HorizontalAlignment = right ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            SidebarResizeGrip.HorizontalAlignment = right ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            FlyoutPlacement.UsePane(DevicesPane, RootGrid, right ? SidebarSide.Right : SidebarSide.Left);
            RefreshSidebarTheme();
            if (railOut) HideRail(shown: true);
        }

        private void SidebarSideShortcut(bool right)
        {
            if (right == _sidebarRight) ToggleSidebar();
            else SelectSidebarSide(right);
        }

        /// <summary>Fills the card ahead of time: the kit makes a card wide enough for its longest key only before it opens.</summary>
        private void UpdateSidebarSideMenu()
        {
            if (_sidebarCard is not { IsOpen: false }) return;
            var card = ScanCards.Prepare(_sidebarCard);
            card.Items.Add(ScanCards.Header(card, Loc("Str_Sidebar_Title"), Loc("Str_Sidebar_Side")));
            // A right-to-left interface mirrors the window, so the logical left column shows on the right.
            // The icon and the key go by the side you see; the right-to-left strings files already name
            // Str_Sidebar_Left as the right.
            bool mirrored = KillerScan.Services.LayoutDirection.Current == FlowDirection.RightToLeft;   // the window turns only as it loads
            card.Items.Add(ScanCards.Grid(card, new[] { SidebarSide.Left, SidebarSide.Right }.Select(side =>
                new KillerFamily.Controls.CardTile((side == SidebarSide.Right) != mirrored ? "" : "", Loc(side.StringKey()),
                    (side == SidebarSide.Right) != mirrored ? "Alt+Shift+Right" : "Alt+Shift+Left",
                    () => SelectSidebarSide(side == SidebarSide.Right))
                { Id = "Side" + side, Checked = side == (_sidebarRight ? SidebarSide.Right : SidebarSide.Left) })
                .Append(new KillerFamily.Controls.CardTile("\uE77A", Loc("Str_Sidebar_AutohideRail"), null, ToggleRailAutohide)
                { Id = "RailAutohide", Checked = RailAutohides }).Concat(RailSizes.Tiles(Loc)).ToList()));
        }

        private ContextMenu? _sidebarCard;


        private void RefreshSidebarTheme()
        {
            ApplyPaneInset();
            ApplySidebarState();
            UpdateSidebarSideMenu();
        }

        // ---- Sections -----------------------------------------------------------------
        // The panel hosts one section at a time. Switching while it is open cross-fades in
        // place, because sliding the whole panel shut and open again to change what is in it
        // reads as the sidebar flinching.

        private string _sidebarSection = "history";

        /// <summary>
        /// Shows a section, opening the panel if it is shut. Pressing the rail button of the
        /// section already on screen closes the panel, so one control both opens and dismisses.
        /// </summary>
        private void ShowSidebarSection(string section)
        {
            if (!_sidebarCollapsed && _sidebarSection == section) { ToggleSidebar(); return; }
            bool fade = !_sidebarCollapsed;
            SetSidebarSection(section, fade);
            OpenSidebar();
        }

        private void SetSidebarSection(string section, bool fade)
        {
            FrameworkElement ListFor(string name) => name switch
            {
                "locations" => LocationsList,
                _ => HistoryList
            };
            var incoming = ListFor(section);
            var outgoing = ListFor(_sidebarSection);
            _sidebarSection = section;
            SidebarSectionIcon.Text = ((char)(section switch { "locations" => 0xE707, _ => 0xE81C })).ToString();
            SidebarHeading.SetResourceReference(TextBlock.TextProperty,
                section switch { "locations" => "Str_Loc_ManageTitle", _ => "Str_History_Title" });
            LocationsFooter.Visibility = section == "locations" ? Visibility.Visible : Visibility.Collapsed;
            HistoryFilter.Visibility = section == "locations" ? Visibility.Collapsed : Visibility.Visible;
            // Every list but the incoming one is hidden, whichever was showing before.
            foreach (var list in new FrameworkElement[] { HistoryList, LocationsList })
                if (list != incoming && list != outgoing) list.Visibility = Visibility.Collapsed;
            RefreshSidebarSection();
            UpdateSidebarRailTags();

            if (!fade)
            {
                outgoing.Visibility = Visibility.Collapsed;
                // A list that faded out before is still held at 0 by that fade.
                incoming.BeginAnimation(OpacityProperty, null);
                incoming.Opacity = 1;
                incoming.Visibility = Visibility.Visible;
                return;
            }
            Anim.FadeOut(outgoing, () =>
            {
                if (_sidebarSection != section) return;   // another list was asked for meanwhile
                outgoing.Visibility = Visibility.Collapsed;
                incoming.Visibility = Visibility.Visible;
                WidenForScrollBar();
                Anim.FadeIn(incoming);
            });
        }

        /// <summary>An open sidebar that changes to a History long enough to scroll gets the room its scroll bar takes.</summary>
        private void WidenForScrollBar()
        {
            if (_sidebarCollapsed || _sidebarWidthSaved || _sidebarSection != "history") return;
            HistoryList.UpdateLayout();
            if (PanelW + RailW > SidebarCol.Width.Value + 0.5) RefreshSidebarWidth();
        }

        private void RefreshSidebarSection()
        {
            if (_sidebarSection == "locations") RefreshLocationsList();
            else RefreshHistoryList();
        }

        /// <summary>Lights the rail button whose section is showing.</summary>
        private void UpdateSidebarRailTags()
        {
            bool open = !_sidebarCollapsed;
            HistoryButton.Tag = open && _sidebarSection == "history" ? "on" : null;
            LocationsButton.Tag = open && _sidebarSection == "locations" ? "on" : null;
        }

        private void SidebarToggle_Click(object sender, RoutedEventArgs e) => ToggleSidebar();

        private void ToggleSidebar()
        {
            _sidebarCollapsed = !_sidebarCollapsed;
            App.SetSetting("HistorySidebarOpen", _sidebarCollapsed ? "0" : "1");
            ApplySidebarState(animate: true);
        }

        /// <summary>Opens the sidebar if it is shut. Used by the history entry points.</summary>
        private void OpenSidebar()
        {
            if (!_sidebarCollapsed) return;
            _sidebarCollapsed = false;
            App.SetSetting("HistorySidebarOpen", "1");
            ApplySidebarState(animate: true);
        }

        /// <summary>The chevron points where the panel is going, per the family standard. A right-to-left
        /// window shows the panel on its other side but draws the icon font's arrows as they are, so the
        /// arrow swaps there. Set from a char code, never a literal glyph: pasted PUA characters have been
        /// corrupted by tooling in this family before.</summary>
        private void UpdateSidebarChevron()
        {
            bool pointRight = (_sidebarCollapsed != _sidebarRight) != (FlowDirection == FlowDirection.RightToLeft);
            SidebarToggleBtn.Content = ((char)(pointRight ? 0xE76C : 0xE76B)).ToString();
        }

        /// <summary>A language switch turned the window, so the chevron turns with it.</summary>
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == FlowDirectionProperty) UpdateSidebarChevron();
        }

        private int _sidebarSlide;

        private void ApplySidebarState(bool animate = false)
        {
            int slide = ++_sidebarSlide;
            bool railOut = _railAutohide?.IsOut == true;
            double from = RailAway ? RailW : SidebarCol.ActualWidth;
            ShowRail();
            ScaleSidebar();   // a theme can have a rail of another width
            UpdateSidebarChevron();
            SidebarToggleBtn.SetResourceReference(ToolTipProperty,
                _sidebarCollapsed ? "Str_TT_ExpandSidebar" : "Str_TT_CollapseSidebar");
            SidebarResizeGrip.Visibility = _sidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;

            if (!_sidebarCollapsed)
            {
                HistorySidebar.Visibility = Visibility.Visible;
                // Fill the panel whenever it opens, including a restore at startup. The refresh
                // is guarded against raising selection, so this shows the list without dragging
                // the workspace over to the history view.
                RefreshSidebarSection();
                if (!_sidebarWidthSaved) HistoryList.UpdateLayout();   // the width depends on whether the list scrolls
            }
            double target = _sidebarCollapsed ? RailW : PanelW + RailW;
            UpdateSidebarRailTags();

            if (!animate || !Anim.Enabled)
            {
                SettleSidebar(target, railOut);
                return;
            }

            // Freeze the panel at its open width against the outside edge, so the closing tween wipes
            // it behind the clip instead of reflowing its contents into a sliver.
            double frozen = PanelW;
#if NET48
            frozen /= PanelScale;   // WPF takes a scaled element's width before its scale, the Linux grid after it
#endif
            HistorySidebar.Width = frozen;
            HistorySidebar.HorizontalAlignment = _sidebarRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;

            var anim = new GridLengthAnimation
            {
                From = from,
                To = target,
                Duration = Anim.Length(Anim.FoldMs),
                EasingFunction = Anim.FoldEase
            };
            anim.Completed += (_, _) =>
            {
                if (slide != _sidebarSlide) return;   // the sidebar was set another way meanwhile
                SettleSidebar(target, railOut: true);
            };
            SidebarCol.BeginAnimation(ColumnDefinition.WidthProperty, anim);
        }

        /// <summary>The sidebar at rest: its column at this width, and the panel filling it or out of the way.</summary>
        private void SettleSidebar(double width, bool railOut)
        {
            SidebarCol.BeginAnimation(ColumnDefinition.WidthProperty, null);
            SidebarCol.Width = new GridLength(width);
            HistorySidebar.ClearValue(WidthProperty);
            HistorySidebar.HorizontalAlignment = HorizontalAlignment.Stretch;
            if (_sidebarCollapsed) HistorySidebar.Visibility = Visibility.Collapsed;
            HideRail(shown: railOut);
        }

        /// <summary>Gives the sidebar the app size and its width again: after a new app size, a theme with another font, or a
        /// window height that lets the rail grow. The lists are left as they are.</summary>
        internal void RefreshSidebarWidth()
        {
            _sidebarSlide++;
            bool railOut = _railAutohide?.IsOut == true;
            ShowRail();
            ScaleSidebar();
            // The usual width leaves room for the list's scroll bar, and the new size decides whether there is one.
            if (!_sidebarCollapsed && !_sidebarWidthSaved) HistoryList.UpdateLayout();
            SettleSidebar(_sidebarCollapsed ? RailW : PanelW + RailW, railOut);
        }

        private void SidebarResizeGrip_DragDelta(object? sender, DragDeltaEventArgs e)
        {
            // Driven straight off the pointer with no tween; a tween here reads as lag.
            double least = LeastPanelWidth() * PanelScale;
            double next = Math.Min(Math.Max(SidebarMaxPx, least), Math.Max(least,
                SidebarCol.ActualWidth - RailW + (_sidebarRight ? -e.HorizontalChange : e.HorizontalChange)));
            _sidebarBaseWidth = next / PanelScale;
            _sidebarWidthSaved = true;
            SidebarCol.BeginAnimation(ColumnDefinition.WidthProperty, null);
            SidebarCol.Width = new GridLength(next + RailW);
        }

        private void SidebarResizeGrip_DragCompleted(object? sender, DragCompletedEventArgs e) =>
            App.SetSetting(PanelWidthSetting, _sidebarBaseWidth.ToString("0.##", CultureInfo.InvariantCulture));
    }
}
