using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Controls;
using KillerFamily.Accessibility;
using KillerScan.Services;

namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        // The five views are permanent tabs joined to the content pane, below it by default and
        // above it on request (KillerShell's placement choice, same strings and shortcuts). The
        // active tab wears the pane's own fill and edge, open on the side it shares with the pane,
        // so the pane and its tab read as one sheet; the pane squares its corners on that side.
        // The pane's corner on the tab side, beside a tab that is not at an end. The active tab's own tops come from
        // TabCornerRadius (8px, KillerPDF's tab).
        private const double TabRadius = 3.0;
        private readonly Dictionary<string, ViewTab> _viewTabs = [];
        // One row, equal shares: the tabs span the pane's width, as KillerShell's do, until each is ViewTabMaxWidth
        // wide. Past that a wide window would stretch five tabs into long empty bars, so the strip stops and sits at
        // the pane's left, with the last tab curving into the pane's top like the others.
        private const double ViewTabMaxWidth = 200;
        private readonly System.Windows.Controls.Primitives.UniformGrid _viewTabStrip = new()
        {
            Rows = 1, UseLayoutRounding = true, SnapsToDevicePixels = true, HorizontalAlignment = HorizontalAlignment.Left
        };
        private bool _stripAtRightEdge = true;

        /// <summary>True when the strip runs to the pane's right edge, so the last tab's side drops straight into it.</summary>
        private bool StripReachesRightEdge()
        {
            // In the title bar the strip ends short of the window buttons, well inside the pane's width.
            if (_tabsInTitle) return false;
            double reach = _viewTabStrip.ActualWidth + _viewTabStrip.Margin.Left + _viewTabStrip.Margin.Right;
            return _viewTabBand.ActualWidth <= 0 || reach >= _viewTabBand.ActualWidth - 0.5;
        }
        private bool _tabsAtBottom = true;

        // The strip sits in a band that carries KillerShell's TabBandShadow (Controls/FilePane.xaml):
        // a shadow rising from the pane, darkest at the pane's edge and feathered out at both
        // ends, so the tabs read as sitting in front of it. The active tab's opaque face covers it.
        // Unclipped: laid out a fraction of a pixel short, as it is at app sizes like 110%, a plain grid cuts the selected
        // 98SE tab off at the band's foot, above the last of the page's edge it covers.
        private readonly Grid _viewTabBand = new KillerFamily.Layout.UnclippedGrid { UseLayoutRounding = true };
        private readonly Border _viewTabBandShadow = new() { IsHitTestVisible = false, RenderTransformOrigin = GradientPoint.At(0.5, 0.5) };

        private void BuildTabBandShadow()
        {
            var fall = new LinearGradientBrush { StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(0, 1) };
            fall.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0));
            fall.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0.45));
            fall.GradientStops.Add(new GradientStop(Color.FromArgb(0x59, 0, 0, 0), 1));
            fall.Freeze();
            var ends = new LinearGradientBrush { StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(1, 0) };
            ends.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 255, 255, 255), 0));
            ends.GradientStops.Add(new GradientStop(Color.FromArgb(0xFF, 255, 255, 255), 0.06));
            ends.GradientStops.Add(new GradientStop(Color.FromArgb(0xFF, 255, 255, 255), 0.94));
            ends.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 255, 255, 255), 1));
            ends.Freeze();
            _viewTabBandShadow.Background = fall;
            _viewTabBandShadow.OpacityMask = ends;
            // 0 on a flat theme, so 98SE's strip stays flat, and 0 on Trash Polka, whose tabs sit on the inked window.
            _viewTabBandShadow.SetResourceReference(UIElement.OpacityProperty, "TabStripFadeOpacity");
            // The shadow sits behind the tabs only, so it ends where a capped strip ends.
            _viewTabBandShadow.HorizontalAlignment = HorizontalAlignment.Left;
            _viewTabBand.Children.Add(_viewTabBandShadow);
            _viewTabBand.Children.Add(_viewTabStrip);
            _viewTabStrip.SizeChanged += (_, _) => FitTabBand();
            _viewTabBand.SizeChanged += (_, _) => FitTabBand();
        }

        /// <summary>Keeps the band shadow under the strip and restyles the end tab and the pane's corner when the
        /// strip starts or stops reaching the pane's right edge.</summary>
        private void FitTabBand()
        {
            // A left-aligned grid would shrink to its labels, so the strip takes the band's width up to the cap.
            double room = _viewTabBand.ActualWidth - _viewTabStrip.Margin.Left - _viewTabStrip.Margin.Right;
            double fit = Math.Min(room, Math.Max(ViewTabMaxWidth, WidestTabName()) * _viewTabStrip.Children.Count);
            // In the title bar the width comes from the bar's free space (Shell/TitleBarTabs.cs), not the band's.
            if (_tabsInTitle) { room = 1; fit = _titleTabWidth * _viewTabStrip.Children.Count; }
            if (room > 0 && (double.IsNaN(_viewTabStrip.Width) || Math.Abs(_viewTabStrip.Width - fit) > 0.01)) _viewTabStrip.Width = fit;
            _viewTabBandShadow.Margin = new Thickness(_viewTabStrip.Margin.Left, 0, 0, 0);
            _viewTabBandShadow.Width = _viewTabStrip.ActualWidth;
            bool atEdge = StripReachesRightEdge();
            if (atEdge == _stripAtRightEdge) return;
            _stripAtRightEdge = atEdge;
            UpdateWorkspaceNavigation();
        }

        // The icon at a tab's start and the gap after it. The name stays clear of both.
        private const double TabIconRoom = 20;

        /// <summary>How wide a tab must be to show the longest of the names in the current language. All tabs are one width.</summary>
        private double WidestTabName()
        {
            double widest = 0;
            foreach (UIElement child in _viewTabStrip.Children)
                if (child is ViewTab tab)
                    widest = Math.Max(widest, tab.Title.ActualWidth + TabIconRoom + tab.Padding.Left + tab.Padding.Right
                        + tab.BorderThickness.Left + tab.BorderThickness.Right);
            return Math.Ceiling(widest) + 1;
        }

        /// <summary>
        /// The name stands in the middle of the whole tab. In a tab too narrow for that it moves toward the icon, because the
        /// other side has nothing to keep clear of, and only a name longer than all of that is cut.
        /// </summary>
        private static void PlaceTabName(Grid content, Grid name, TextBlock title)
        {
            double free = Math.Floor(content.ActualWidth - TabIconRoom - title.ActualWidth);
            var margin = new Thickness(TabIconRoom, 0, Math.Max(0, Math.Min(TabIconRoom, free)), 0);
            if (name.Margin != margin) name.Margin = margin;
        }

        private void BuildWorkspaceNavigation()
        {
            _tabsAtBottom = App.GetSetting("TabsAtBottom") != "0";
            AddViewTab("scan", "Str_View_Devices", "", "F6 / Ctrl+T", () => ShowScanView("devices"));
            AddViewTab("services", "Str_Services_Title", "", "F7", () => ShowScanView("services"));
            AddViewTab("topology", "Str_View_Topology", "", "F8", () => ShowScanView("topology"));
            AddViewTab("watch", "Str_View_KeepAlive", "", "F11", () => Watch_Click(this, new RoutedEventArgs()));
            AddViewTab("terminal", "Str_Workspace_Terminal", "", "F10 / Ctrl+Shift+T", NewTerminalView);
            // Above the pane and its sunken-edge layers, so the active tab's fill covers the pane
            // border where the two join.
            BuildTabBandShadow();
            Panel.SetZIndex(_viewTabBand, 12);
            _viewTabBand.ContextMenu = ScanCards.Menu();
            ((ContextMenu)_viewTabBand.ContextMenu).Opened += (_, _) => BuildTabPlacementMenu((ContextMenu)_viewTabBand.ContextMenu);
            WorkspaceHost.Children.Add(_viewTabBand);
            BuildTabScrollShadow();
            BuildTitleBarTabs();
            ApplyTabPlacement();
            // A theme sets every width again, so the widest bar and filter from the old theme are forgotten, and
            // 98SE paints its own tabs (Shell/RetroTabs.cs).
            Services.ThemeManager.ThemeChanged += () => Dispatcher.BeginInvoke(
                new Action(() => { ResetTitleTabWidths(); UpdateTitleTabs(force: true); }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void AddViewTab(string view, string key, string glyph, string shortcut, Action action)
        {
            var title = new TextBlock
            {
                FontSize = 12, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
                TextTrimming = TextTrimming.None, TextWrapping = TextWrapping.NoWrap, RenderTransform = new TranslateTransform()
            };
            title.SetResourceReference(TextBlock.TextProperty, key);
            title.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
            // A title too long for the tab (a narrow window, a long translation) fades out on the right and scrolls to its
            // end while the pointer is on the tab, as KillerPDF's do (#528). The horizontal StackPanel lays the title out
            // at full length so the scroll never runs out of letters. The clip is only as wide as the title when the
            // title fits, and PlaceTabName centres it.
            var label = new Border
            {
                ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center,
                Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { title } }
            };
            // The open tab's name stands on a marker stroke where the theme has ink. The stroke reaches past the words.
            var mark = new KillerFamily.Theming.MarkerBack { Margin = new Thickness(-7, -3, -8, -3), Visibility = Visibility.Collapsed };
            mark.SetResourceReference(KillerFamily.Theming.MarkerBack.WordsProperty, key);
            var name = new Grid { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(TabIconRoom, 0, TabIconRoom, 0) };
            name.Children.Add(mark);
            name.Children.Add(label);
            // Icon at the tab's left edge, title centred in the whole tab.
            var content = new Grid { VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(new Glyph
            {
                Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left
            });
            content.Children.Add(name);
            content.SizeChanged += (_, _) => PlaceTabName(content, name, title);
            // Another language or theme gives the name another length, and every tab is as wide as the longest needs.
            title.SizeChanged += (_, _) => { PlaceTabName(content, name, title); FitTabBand(); QueueTitleTabs(); };
            // The grain layer sits under the content; only the active tab shows it, because its
            // opaque fill hides the row's shared grain.
            var grainLayer = new Border { IsHitTestVisible = false, Opacity = 0, Margin = new Thickness(-14, -6, -16, -6) };
            grainLayer.SetResourceReference(Border.BackgroundProperty, "GrainTileBrush");
            // The scroll shadow's share of the active tab: above the fill and grain, below the icon
            // and title, and inside the accent ring (TabSurfaceBorder clips the child to the face).
            var shadeLayer = new Border { IsHitTestVisible = false, Margin = grainLayer.Margin, Visibility = Visibility.Collapsed,
                RenderTransformOrigin = GradientPoint.At(0.5, 0.5) };
            shadeLayer.SetResourceReference(UIElement.OpacityProperty, "EdgeShadowOpacity");   // as strong as the list's own cue, which it joins
            // KillerPDF's accent line on the active tab's foot, fading out at both ends. The margins reach past the
            // padding to sit 10px in from each side, over the two rows just inside the pane's edge.
            var accentLine = new Border
            {
                IsHitTestVisible = false, Height = 2, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(-4, 0, -6, -5), SnapsToDevicePixels = true, Visibility = Visibility.Collapsed,
                OpacityMask = AccentLineMask
            };
            accentLine.SetResourceReference(Border.BackgroundProperty, "TabFootLineBrush");
            Panel.SetZIndex(accentLine, 7);
            var body = new Grid();
            body.Children.Add(grainLayer);
            body.Children.Add(shadeLayer);
            body.Children.Add(content);
            body.Children.Add(accentLine);
            // KillerShell's tabInk: the active tab's Trash Polka ink. The kit's TabSurfaceBorder never takes a motif
            // itself (it clears one and resets its face to the menu brush, which left the active tab see-through), so
            // the ink rides this layer. No background of its own, so on every other theme it draws nothing. ZIndex -1
            // draws it under everything.
            var inkLayer = new Border { IsHitTestVisible = false, Margin = grainLayer.Margin, Visibility = Visibility.Collapsed };
            Panel.SetZIndex(inkLayer, -1);
            body.Children.Add(inkLayer);
            // The hover line on a tab that isn't open: the accent line's place and fade in the kit's TabHoverLineBrush,
            // the accent drained to gray and dimmed.
            var hoverLine = new Border
            {
                IsHitTestVisible = false, Height = 2, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = accentLine.Margin, SnapsToDevicePixels = true, Visibility = Visibility.Collapsed,
                OpacityMask = AccentLineMask
            };
            hoverLine.SetResourceReference(Border.BackgroundProperty, "TabHoverLineBrush");
            Panel.SetZIndex(hoverLine, 7);
            body.Children.Add(hoverLine);
            var tab = new ViewTab(action, () => _workspaceView == view)
            {
                Child = body, Padding = new Thickness(14, 6, 16, 6), MinWidth = 0,
                Cursor = Cursors.Hand, Focusable = true, Tag = view, View = view,
                Grain = grainLayer, Shade = shadeLayer, Caption = content, Title = title, Mark = mark, AccentLine = accentLine, Ink = inkLayer, HoverLine = hoverLine
            };
            // KillerShell's FilePane.TabFootEdge and TabFootShade: the foot's curves land on the pane's measured edge line
            // at every app size and take on the strip's shadow where they land.
            tab.FootEdge = DevicesPane;
            tab.FootShade = _viewTabBandShadow;
            // The ink and grain reach out past the tab's sides under its foot's curves (TabSurfaceBorder.FaceBleed), so
            // the face inside each curve carries the same texture as the tab instead of a flat fill.
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TabSurfaceBorder.FaceBleedProperty, typeof(TabSurfaceBorder))
                .AddValueChanged(tab, (_, _) => ApplyTabInsets(tab));
            // A theme's TabStripeThickness can change the outline without a restyle; the padding follows it.
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(Border.BorderThicknessProperty, typeof(TabSurfaceBorder))
                .AddValueChanged(tab, (_, _) => ApplyTabInsets(tab));
            Controls.TabTitleScroll.SetHoverSource(label, tab);
            tab.SetResourceReference(TextElement.ForegroundProperty, "MutedTextBrush");
            tab.SetResourceReference(TabSurfaceBorder.DividerBrushProperty, "PaneBorderBrush");
            tab.RenderTransformOrigin = GradientPoint.At(0.5, 0.5);
            content.RenderTransformOrigin = GradientPoint.At(0.5, 0.5);
            tab.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, key);
            var tip = new TextBlock();
            var caption = new System.Windows.Documents.Run();
            caption.SetResourceReference(System.Windows.Documents.Run.TextProperty, key);
            if (tip.Inlines is { } words) { words.Add(caption); words.Add(" (" + shortcut + ")"); }
            tab.ToolTip = tip;
            tab.MouseEnter += (_, _) => ShowTabHoverLine(tab, true);
            tab.MouseLeave += (_, _) => ShowTabHoverLine(tab, false);
            tab.MouseLeftButtonUp += (_, e) => { action(); e.Handled = true; };
            tab.KeyDown += (_, e) =>
            {
                if (e.Key is not (Key.Enter or Key.Space)) return;
                action(); e.Handled = true;
            };
            _viewTabs.Add(view, tab);
            _viewTabStrip.Children.Add(tab);
        }

        /// <summary>
        /// The tab's padding and the layers that reach out through it. In the title bar the tab is 2px shorter than
        /// the bar, 27px at 100%, so it stands clear of the bar's top, and keeps its icon (Steve 2026-11-29). The padding takes the tab's own
        /// border off the inset, so the icon and title sit at the same spot whether the tab is active (1px outline),
        /// inactive (right divider) or just left of the active one (no divider): selecting a tab used to push them
        /// 1px down and right. The grain, shade and ink still reach the face's edges (and past its sides under the
        /// foot's curves, FaceBleed), and the accent line still sits 10px in from each side, just inside the pane's edge.
        /// </summary>
        private const double TitleTabClear = 2, TabTitleHeight = 16;

        private void ApplyTabInsets(ViewTab tab)
        {
            // The row's tab stays 29px tall with its title where the active one always had it, 7px down. The title bar
            // grows with the app size to whole pixels (Theme.cs SizeTitleBar) while the band scales exactly, so there the
            // tab's height is set in screen pixels from the bar's: 27 tall, 6 above the 16px title and 5 below at 100%.
            var inset = new Thickness(14, 7, 16, 6);
            double row = 0;
            if (_tabsInTitle)
            {
                double scale = _viewTabBand.LayoutTransform is ScaleTransform s && s.ScaleX > 0 ? s.ScaleX : 1;
                if (Services.ThemeManager.Current == Services.Theme.SE98)
                {
                    // The open tab gives up the same 2px at its top and gets them back at its foot, which covers the page's
                    // two edge lines, so the row is as tall as the caption. It is the row that has the height, not the tabs:
                    // a closed one stops a step short of it at both ends (RetroTabs.StyleTab), and asking for all of it
                    // too it pushed the row up and lost the foot of its title. Each title stands in the middle of its tab.
                    row = Math.Round(_titleBarHeight / scale);
                    inset = new Thickness(14, 1, 16, 1);
                }
                else
                {
                    double room = Math.Max(2, (_titleBarHeight - TitleTabClear) / scale - TabTitleHeight);
                    inset = new Thickness(14, room / 2 + 0.5, 16, room / 2 - 0.5);
                }
            }
            // 98SE: a Win98 tab is short. The family's 98SE tab padding (KillerUI TabPadding) sets its height in its own row,
            // not the 29px the other themes' tabs have there; at 29 they ran up into the caption.
            else if (Services.ThemeManager.Current == Services.Theme.SE98)
            {
                var family = TryFindResource("TabPadding") is Thickness t ? t : new Thickness(8, 4, 5, 4);
                inset = new Thickness(14, family.Top, 16, family.Bottom);
            }
            if (_viewTabStrip.MinHeight != row) _viewTabStrip.MinHeight = row;
            Thickness b = tab.BorderThickness;
            var pad = new Thickness(Math.Max(0, inset.Left - b.Left), Math.Max(0, inset.Top - b.Top),
                Math.Max(0, inset.Right - b.Right), Math.Max(0, inset.Bottom - b.Bottom));
            if (tab.Padding != pad) tab.Padding = pad;
            Thickness bleed = tab.FaceBleed;
            var reach = new Thickness(-pad.Left + bleed.Left, -pad.Top, -pad.Right + bleed.Right, -pad.Bottom);
            tab.Grain.Margin = reach;
            // With the tabs on top the shade is the tab's whole colour in the shadow, so it reaches into the feet's curves
            // like the grain and ink: stopping at the face left each foot light beside a dark tab, a square corner.
            tab.Shade.Margin = _tabsAtBottom ? new Thickness(-pad.Left, -pad.Top, -pad.Right, -pad.Bottom) : reach;
            tab.AccentLine.Margin = new Thickness(10 - pad.Left, 0, 10 - pad.Right, 1 - pad.Bottom);
            tab.Ink.Margin = reach;
            tab.HoverLine.Margin = tab.AccentLine.Margin;
        }

        /// <summary>The hover line shows while the pointer is on a tab that isn't the open one.</summary>
        private void ShowTabHoverLine(ViewTab tab, bool over) =>
            tab.HoverLine.Visibility = over && tab.View != _workspaceView ? Visibility.Visible : Visibility.Collapsed;

        private static readonly Transform FlipVertical = (Transform)new ScaleTransform(1, -1).GetAsFrozen();

        private static readonly Brush AccentLineMask = BuildAccentLineMask();

        private static Brush BuildAccentLineMask()
        {
            var mask = new LinearGradientBrush { StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(1, 0) };
            mask.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0));
            mask.GradientStops.Add(new GradientStop(Color.FromArgb(0xFF, 0, 0, 0), 0.3));
            mask.GradientStops.Add(new GradientStop(Color.FromArgb(0xFF, 0, 0, 0), 0.7));
            mask.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 1));
            mask.Freeze();
            return mask;
        }

        private void StyleViewTab(ViewTab tab)
        {
            // KillerPDF's tab, on the kit's TabSurfaceBorder (Controls/TabSurfaceBorder.cs). The
            // active tab is the page's own fill and grain, outlined in PaneBorderBrush at
            // TabStripeThickness with 8px tops, its foot curving out into the pane's border, and a
            // fading accent line along the foot, so the tab and the page are one sheet. Inactive tabs
            // are bare, split by TabDividerFadeBrush, with a gray hover line in the accent line's place. The control
            // only knows a top strip, so a bottom strip is the same tab drawn upside down with
            // its contents turned back (KillerShell's TabPlacementTransform).
            bool active = tab.View == _workspaceView;
            bool bottom = _tabsAtBottom;
            Border grain = tab.Grain, ink = tab.Ink;
            tab.AccentLine.Visibility = tab.Mark.Visibility = Visibility.Collapsed;
            ShowTabHoverLine(tab, tab.IsMouseOver);
            Controls.ThemeMotif.SetPart(ink, Controls.MotifPart.None);
            ink.Visibility = Visibility.Collapsed;
            tab.InkBrushKey = null;
            tab.RenderTransform = bottom ? FlipVertical : Transform.Identity;
            tab.Caption.RenderTransform = bottom ? FlipVertical : Transform.Identity;
            tab.Shade.RenderTransform = bottom ? FlipVertical : Transform.Identity;
            int index = _viewTabStrip.Children.IndexOf(tab);
            int last = _viewTabStrip.Children.Count - 1;
            // A tab on the pane's left or right edge runs its side straight down into the pane's border; there is no
            // top edge there for its foot to curve into.
            // In the title bar the strip lands inside the pane's top edge, so the first tab curves out on both sides.
            tab.FlareLeft = index != 0 || _tabsInTitle;
            tab.FlareRight = index != last || !_stripAtRightEdge;
            // 98SE: Win98's own tab control, drawn by RetroTabs (Shell/RetroTabs.cs).
            bool retro = Services.ThemeManager.Current == Services.Theme.SE98;
            grain.Opacity = 0;
            // On top of a table (Devices, Services) the tab joins the column header, not the page, so it takes the
            // header's colour and the two read as one band.
            bool onHeader = TabOnHeader(tab.View);
            string face = onHeader ? "TableHeaderBrush" : "ScanContentPaneBrush";
            // 98SE: the selected Terminal tab opens into the terminal's screen, so it wears the screen and its text,
            // with the tabs above the page or below it.
            bool retroTerminal = retro && active && tab.View == "terminal";
            RetroTabs.StyleTab(tab, retro, active, bottom, _stripScale, retroTerminal ? "TerminalBackgroundBrush" : face);
            if (retroTerminal) tab.SetResourceReference(TextElement.ForegroundProperty, "TerminalForegroundBrush");
            if (retro) { ApplyTabInsets(tab); return; }
            if (active)
            {
                // KillerPDF's tab: 8px tops (TabCornerRadius), outlined in the pane's own border, which the foot curves
                // out into, with the accent line along the foot.
                tab.SetResourceReference(Border.CornerRadiusProperty, "TabCornerRadius");
                tab.AccentLine.Visibility = tab.Mark.Visibility = Visibility.Visible;
                tab.SetResourceReference(Border.BackgroundProperty, face);
                // Trash Polka: a tab on the page paints the page's pinned piece, so the ink runs through the join with
                // no seam. The column header has no ink, so a tab joined to it stays without ink too.
                if (!onHeader)
                {
                    // The terminal and the two tables (DevicesPane) meet their tab at screen strength, so the tab matches
                    // them, as KillerShell's tool tabs match their screens.
                    bool screen = tab.View is "terminal" or "scan" or "services";
                    Controls.ThemeMotif.SetBaseBrush(ink, screen ? "TerminalBackgroundBrush" : face);
                    Controls.ThemeMotif.SetScreen(ink, screen);
                    Controls.ThemeMotif.SetPart(ink, Controls.MotifPart.Window);
                    ink.Visibility = Visibility.Visible;
                    // The foot's curves fill with the ink's own ground (FilePane.ActiveTabInkBrush).
                    tab.InkBrushKey = screen ? "TerminalBackgroundBrush" : face;
                }
                tab.SetResourceReference(Border.BorderBrushProperty, "PaneBorderBrush");
                tab.SetResourceReference(Border.BorderThicknessProperty, "TabStripeThickness");
                tab.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
                // The column header carries the film grain, so a tab joined to it does too and the two stay one band.
                grain.SetResourceReference(UIElement.OpacityProperty, "GrainOpacity");
            }
            else
            {
                tab.CornerRadius = new CornerRadius(0);
                tab.Background = Brushes.Transparent;
                tab.SetResourceReference(Border.BorderBrushProperty, "TabDividerFadeBrush");
                // The active tab is the divider on its own sides, so the tab just left of it drops its divider too
                // (KillerPDF's BeforeActive), as the last tab does at the pane's edge.
                bool beforeActive = index < last && (_viewTabStrip.Children[index + 1] as ViewTab)?.View == _workspaceView;
                // A capped strip's last tab ends short of the pane's edge, so it keeps its divider to close the row.
                tab.BorderThickness = (index == last && _stripAtRightEdge) || beforeActive ? new Thickness(0) : new Thickness(0, 0, 1, 0);
                tab.SetResourceReference(TextElement.ForegroundProperty, "MutedTextBrush");
                grain.Opacity = 0;
            }
            // After the border is set, so the padding can take it off the inset.
            ApplyTabInsets(tab);
        }

        /// <summary>True for a view whose active tab sits on its table's column header: Devices and Services with the
        /// tabs on top.</summary>
        private bool TabOnHeader(string view) => !_tabsAtBottom && view is "scan" or "services";

        private void BuildTabPlacementMenu(ContextMenu menu)
        {
            // The tabs card: a Top and a Bottom tile two across, no heading, the place in use checked
            // (Steve 2026-11-28). Rebuilt as it opens.
            var card = ScanCards.Prepare(menu);
            card.Items.Add(ScanCards.Grid(card, 2, new[] { false, true }.Select(bottom =>
                new KillerFamily.Controls.CardTile(bottom ? "" : "", Loc(bottom ? "Str_Layout_Bottom" : "Str_Layout_Top"),
                    bottom ? "Alt+Shift+Down" : "Alt+Shift+Up", () => SetTabPlacement(bottom))
                { Id = bottom ? "TabsBottom" : "TabsTop", Checked = bottom == _tabsAtBottom }).ToList()));
        }

        internal void SetTabPlacement(bool bottom)
        {
            if (_tabsAtBottom == bottom) return;
            _tabsAtBottom = bottom;
            App.SetSetting("TabsAtBottom", bottom ? "1" : "0");
            // Tabs at the bottom leave the title bar; back on top they return to it if it was on.
            UpdateTitleTabs(force: true);
        }

        /// <summary>
        /// Puts the strip on its side of the pane and squares the pane's corners there. With the
        /// tabs on top the table's header loses its top rounding, since the tabs sit on it; with
        /// them below, the header keeps it and the pane's foot squares instead.
        /// </summary>
        private void ApplyTabPlacement()
        {
            PlaceTabBand();
            // Darkest against the pane: at the band's foot for a top strip, its head for a bottom one.
            _viewTabBandShadow.RenderTransform = _tabsAtBottom ? FlipVertical : Transform.Identity;
            _stripScale = StripScaleNow();
            RetroTabs.ApplyBand(_viewTabBand, _viewTabStrip, Services.ThemeManager.Current == Services.Theme.SE98, _tabsAtBottom, _stripScale);
            UpdateWorkspaceNavigation();
            // 98SE insets the strip in a band that keeps its size, so nothing else narrows it to match: too wide, it was
            // cut at its left end, and the first tab had no left edge until the window was resized.
            FitTabBand();
        }

        private RetroTabs.StripScale _stripScale = RetroTabs.StripScale.One;

        private RetroTabs.StripScale StripScaleNow() =>
            new(VisualTreeHelper.GetDpi(_viewTabBand).DpiScaleY, _viewTabBand.LayoutTransform is ScaleTransform s && s.ScaleX > 0 ? s.ScaleX : 1);

        /// <summary>
        /// KillerShell's TabSideCorners (Shell/Tabs.cs): the pane keeps its full radius on the side
        /// away from the tabs. On the tab side a corner is square where the active tab is the end
        /// tab, so the pane's edge runs straight up into the tab, and TabRadius anywhere else.
        /// </summary>
        private void ApplyPaneCorners()
        {
            double r = PaneRadius(), t = Math.Min(TabRadius, r);
            // In the title bar the tabs land inside the pane's top edge, clear of both corners.
            bool left = !_tabsInTitle && (_viewTabStrip.Children[0] as ViewTab)?.View == _workspaceView;
            bool right = _stripAtRightEdge && (_viewTabStrip.Children[^1] as ViewTab)?.View == _workspaceView;
            double l = left ? 0 : _tabsInTitle ? r : t, rt = right ? 0 : _tabsInTitle ? r : t;
            var corners = _tabsAtBottom ? new CornerRadius(r, r, rt, l) : new CornerRadius(l, rt, r, r);
            DevicesPane.CornerRadius = corners;
            DevicesPaneShadow.CornerRadius = corners;
            // Every view draws its own frame and grain inside the pane from these two keys, so
            // they are overridden for the pane's subtree and square on the tab side with it.
            TerminalLayout.Resources["PanelCornerRadius"] = corners;
            TerminalLayout.Resources["PaneGrainCornerRadius"] = corners;
            ApplyTabTuck();
            ClipWorkspaceSurface();
        }

        /// <summary>
        /// The strip overlaps the pane's edge so the active tab's fill covers that line. The family
        /// tab (KillerPDF) tucks 1px: its last row must be the pane's border row, because its foot
        /// curves out along that row (TabSurfaceBorder.DrawFlare). Off whole device rows, by app size
        /// and Windows scaling together, it tucks one stroke more, or the pane's border shows as a
        /// line under the active tab (KillerUI TabTuck, Steve 2026-11-28). 98SE tucks the page's two
        /// edge lines, which its own edges are cut for (RetroTabs.StripScale), and below the page the
        /// kit's 2px. Runs again on app size, Loaded and DpiChanged.
        /// </summary>
        private void ApplyTabTuck()
        {
            double tuck = 2;
            if (Services.ThemeManager.Current == Services.Theme.SE98 && !_tabsAtBottom)
            {
                var scale = StripScaleNow();
                tuck = scale.Tuck;
                if (!scale.Same(_stripScale))
                {
                    _stripScale = scale;
                    RetroTabs.ApplyBand(_viewTabBand, _viewTabStrip, true, false, scale);
                    foreach (var tab in _viewTabs.Values) StyleViewTab(tab);
                    FitTabBand();
                }
            }
            if (Services.ThemeManager.Current != Services.Theme.SE98)
            {
                double stroke = _tabsAtBottom ? DevicesPane.BorderThickness.Bottom : DevicesPane.BorderThickness.Top;
                tuck = 1 + KillerFamily.Windowing.TabTuck.Extra(KillerFamily.Windowing.TabTuck.OffWholeRows(_viewTabBand), stroke);
            }
            // In the title bar the band sits at the bar's foot, its tabs tucked into the pane's top edge below.
            var margin = _tabsInTitle ? new Thickness(_titleTabLeft, 0, 0, -tuck)
                : _tabsAtBottom ? new Thickness(0, -tuck, 0, 0) : new Thickness(0, 0, 0, -tuck);
            if (_viewTabBand.Margin != margin) _viewTabBand.Margin = margin;
        }

        private double PaneRadius() => TryFindResource("PaneCornerRadiusValue") is double d && d >= 0 ? d : 6.0;

        private void UpdateWorkspaceNavigation()
        {
            foreach (var tab in _viewTabs.Values) StyleViewTab(tab);
            ApplyPaneCorners();
        }

        /// <summary>
        /// The address box of each view bar that has one. Its width is set by the fit, so the
        /// fit measures the bar as if the box were at its preferred width; measuring it at the
        /// width the last fit left it made every squeeze compound on the one before.
        /// </summary>
        private readonly Dictionary<string, FrameworkElement> _viewToolbarTargets = [];
        private const double TargetPreferredWidth = 220;
        private const double TargetFloor = 40;

        /// <summary>
        /// Gives a view's address box whatever the bar has left, between its floor and its
        /// preferred width. The view buttons used to share this bar; the tabs took them off it,
        /// so the box only has the view's own controls to fit beside. The scan bar also fits its
        /// filter box, so it finishes that itself.
        /// </summary>
        private void FitToolbarViews()
        {
            if (_workspaceToolbar.ActualWidth <= 0) return;
            string key = _viewToolbars.ContainsKey(_workspaceView) ? _workspaceView : "scan";
            if (key == "scan" || !_viewToolbarTargets.TryGetValue(key, out var target)
                || !_viewToolbars.TryGetValue(key, out var toolbar)) return;
            var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
            toolbar.InvalidateMeasure();
            toolbar.Measure(unbounded);
            double others = toolbar.DesiredSize.Width + toolbar.Margin.Left + toolbar.Margin.Right
                - (double.IsNaN(target.Width) ? target.DesiredSize.Width : target.Width);
            target.Width = Math.Max(TargetFloor, Math.Min(TargetPreferredWidth, _workspaceToolbar.ActualWidth - others));
        }

        // ── The bottom scroll shadow ─────────────────────────────────────────────────────────
        // After KillerShell's TabScrollShadow (Controls/FilePane.xaml, FilePane.xaml.cs): with the tabs
        // below, the shade that says "more below" runs 28px up from the pane's foot, clear at the top and
        // darkest at the foot, easing out over the active tab's column. The tab carries that darkness
        // from 7px below the join, faded up into the rows and out at its sides, so it blends instead of
        // reading as a darker rectangle (Steve 2026-11-28). The
        // list's own bottom cue steps aside while it shows, so the two never stack. Hidden at the end
        // of the list. With the tabs on top the list's own top cue does the pane's part, with the
        // active tab's column eased out of it, and the tab carries the shade up from 7px above the
        // join the same way (Steve 2026-11-29).

        private const double ScrollShadowReach = 28;
        private readonly Border _tabScrollShadow = new()
        {
            IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed
        };
        private ScrollViewer? _shadowScroller;

        private void BuildTabScrollShadow()
        {
            _tabScrollShadow.SetResourceReference(UIElement.OpacityProperty, "EdgeShadowOpacity");
            Grid.SetRow(_tabScrollShadow, 3);
            Grid.SetRowSpan(_tabScrollShadow, 2);
            Panel.SetZIndex(_tabScrollShadow, 30);
            WorkspaceHost.Children.Add(_tabScrollShadow);
            WorkspaceHost.LayoutUpdated += (_, _) => UpdateTabScrollShadow();
        }

        /// <summary>The tallest vertical scroller in the active view: the list the shadow belongs to.</summary>
        private ScrollViewer? ActiveListScroller()
        {
            ScrollViewer? best = null;
            void Walk(DependencyObject node)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                {
                    var child = VisualTreeHelper.GetChild(node, i);
                    if (child is UIElement { IsVisible: false }) continue;
                    if (child is ScrollViewer sv && sv.ComputedVerticalScrollBarVisibility == Visibility.Visible
                        && (best == null || sv.ActualHeight > best.ActualHeight)) best = sv;
                    Walk(child);
                }
            }
            Walk(TerminalLayout);
            return best;
        }

        private string? _shadowScrollerView;
        // Unchanged geometry keeps the brushes it already has instead of building new ones each pass.
        private (double, double, double, double, double, double, double, ViewTab?) _shadowShape;

        private void UpdateTabScrollShadow()
        {
            // LayoutUpdated fires after every layout pass in the window, so the visual tree is walked
            // for the list's scroller only when the view changed or the one found before left the screen.
            var scroller = _shadowScroller is { IsVisible: true } known && _shadowScrollerView == _workspaceView ? known
                : ActiveListScroller();
            _shadowScrollerView = _workspaceView;
            if (!ReferenceEquals(scroller, _shadowScroller))
            {
                if (_shadowScroller != null)
                {
                    _shadowScroller.ScrollChanged -= ShadowScroller_ScrollChanged;
                    _shadowScroller.Resources.Remove("ScrollBottomCueBrush");
                    TopCue(_shadowScroller)?.ClearValue(UIElement.OpacityMaskProperty);
                }
                _shadowScroller = scroller;
                _shadowShape = default;
                if (scroller != null) scroller.ScrollChanged += ShadowScroller_ScrollChanged;
            }
            _viewTabs.TryGetValue(_workspaceView, out var face);
            // Below the list, the shade says "more below"; above it, with the tabs on top, "more above".
            bool on = scroller != null && DevicesPane.ActualHeight > 0 && face != null && face.ActualHeight > 0
                && (_tabsAtBottom ? scroller.VerticalOffset < scroller.ScrollableHeight - 0.5 : scroller.VerticalOffset > 0.5);
            bool below = on && _tabsAtBottom;
            var topCue = scroller == null ? null : TopCue(scroller);
            if (scroller != null)
            {
                bool hidden = scroller.Resources.Contains("ScrollBottomCueBrush");
                if (below && !hidden) scroller.Resources["ScrollBottomCueBrush"] = Brushes.Transparent;
                else if (!below && hidden) scroller.Resources.Remove("ScrollBottomCueBrush");
                if ((!on || below) && topCue?.ReadLocalValue(UIElement.OpacityMaskProperty) != DependencyProperty.UnsetValue)
                    topCue?.ClearValue(UIElement.OpacityMaskProperty);
            }
            var visibility = below ? Visibility.Visible : Visibility.Collapsed;
            if (_tabScrollShadow.Visibility != visibility) _tabScrollShadow.Visibility = visibility;
            // A tab on a table's column header stays clear: the list's top cue starts under the header, which never
            // takes the shade, so a shaded tab read as a dark block on the lighter header.
            bool shadeTab = on && !TabOnHeader(_workspaceView);
            foreach (var each in _viewTabs.Values)
                if ((!shadeTab || !ReferenceEquals(each, face)) && each.Shade.Visibility != Visibility.Collapsed) each.Shade.Visibility = Visibility.Collapsed;
            if (!on || face == null) { _shadowShape = default; return; }

            // Measured from the real positions, relative to the shadow's own grid row. TransformToVisual, since
            // tabs in the title bar sit outside WorkspaceHost.
            Point origin = new(0, WorkspaceHost.RowDefinitions[0].ActualHeight + WorkspaceHost.RowDefinitions[1].ActualHeight
                + WorkspaceHost.RowDefinitions[2].ActualHeight);
            Rect pane = DevicesPane.TransformToAncestor(WorkspaceHost).TransformBounds(new Rect(DevicesPane.RenderSize));
            Rect tab = face.TransformToVisual(WorkspaceHost).TransformBounds(new Rect(face.RenderSize));
            double top = _tabsAtBottom ? pane.Bottom - ScrollShadowReach : pane.Top;
            var shape = (top, pane.X, pane.Width, tab.X, tab.Top, tab.Width, tab.Height, (ViewTab?)face);
            if (shape.Equals(_shadowShape)) return;
            _shadowShape = shape;
            if (below) ShadeBelowList(origin, pane, tab, top);
            else if (topCue?.ReadLocalValue(UIElement.OpacityMaskProperty) != DependencyProperty.UnsetValue)
            {
                // With the tabs on top, the list's own top cue runs the pane's whole width, under the active tab too:
                // the tab sits in the shadow and wears its darkest shade, so the cue fades down from the tab's colour.
                topCue?.ClearValue(UIElement.OpacityMaskProperty);
            }
            if (shadeTab) ShadeActiveTab(face, _tabsAtBottom ? pane.Bottom : pane.Top);
        }

        /// <summary>The list's own top scroll cue (ScrollTopCue in its template).</summary>
        private static Border? TopCue(ScrollViewer scroller)
        {
            if (scroller.TryFindResource("ScrollTopCue") is not Style style) return null;
            if (VisualTreeHelper.GetChildrenCount(scroller) == 0 || VisualTreeHelper.GetChild(scroller, 0) is not Panel root) return null;
            return root.Children.OfType<Border>().FirstOrDefault(border => ReferenceEquals(border.Style, style));
        }

        /// <summary>A horizontal mask, opaque except over the tab's column, easing out over ColumnEase px each side.</summary>
        private static Brush ColumnHole(Rect tab, double width)
        {
            var mask = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute,
                StartPoint = GradientPoint.Px(0, 0), EndPoint = GradientPoint.Px(width, 0) };
            mask.GradientStops.Add(new GradientStop(Colors.Black, Math.Max(0, (tab.X - ColumnEase) / width)));
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, Math.Max(0, tab.X / width)));
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, Math.Min(1, tab.Right / width)));
            mask.GradientStops.Add(new GradientStop(Colors.Black, Math.Min(1, (tab.Right + ColumnEase) / width)));
            mask.Freeze();
            return mask;
        }

        private void ShadeBelowList(Point origin, Rect pane, Rect tab, double top)
        {
            // The list's part: an overlay over the pane's foot only.
            Thickness stroke = DevicesPane.BorderThickness;
            CornerRadius radius = DevicesPane.CornerRadius;
            Geometry clip = Controls.PickerBorder.RoundedGeometry(
                new Rect(pane.X + stroke.Left, 0, Math.Max(0, pane.Width - stroke.Left - stroke.Right), ScrollShadowReach),
                new Size(0, 0), new Size(0, 0),
                new Size(Math.Max(0, radius.BottomRight - stroke.Right / 2), radius.BottomRight),
                new Size(Math.Max(0, radius.BottomLeft - stroke.Left / 2), radius.BottomLeft));
            clip.Freeze();
            // The fade ends at the pane's foot, and the active tab's column stays clear of it, easing out
            // over ColumnEase px each side, so the rows run on into the tab as one sheet and the tab keeps
            // the page's own colour. The cue still shows on the foot either side of the tab.
            double width = Math.Max(1, WorkspaceHost.ActualWidth);
            var margin = new Thickness(0, top - origin.Y, 0, 0);
            if (_tabScrollShadow.Margin != margin) _tabScrollShadow.Margin = margin;
            if (_tabScrollShadow.Height != ScrollShadowReach) _tabScrollShadow.Height = ScrollShadowReach;
            // Always: the clip's bounds are the same whichever tab the hole is cut under, so a
            // bounds check kept the first tab's hole after a view switch.
            _tabScrollShadow.Clip = clip;
            _tabScrollShadow.OpacityMask = ColumnHole(tab, width);
            _tabScrollShadow.Background = ShadowSlice(0, ScrollShadowReach, ScrollShadowReach);
        }

        /// <summary>
        /// The tab's part (Steve 2026-11-28): the list's darkness, starting TabShadeInset px past the pane's
        /// edge and fading into the rows' own colour over that stretch, and easing out at both sides over
        /// ColumnEase px, so it reads as a soft patch rather than a rectangle. Below the list it runs down
        /// into the tab from the pane's foot; above it, with the tabs on top, up into the tab from the
        /// pane's top (Steve 2026-11-29). The layer is flipped back to screen orientation like the label,
        /// so its coordinates are the screen's either way.
        /// </summary>
        private void ShadeActiveTab(ViewTab face, double edge)
        {
            Border shade = face.Shade;
            shade.Visibility = Visibility.Visible;
            // Just shown, the layer has no size until the next pass; build its brushes then.
            if (shade.RenderSize.Width <= 0) { _shadowShape = default; return; }
            if (!_tabsAtBottom)
            {
                // Tabs on top: the whole tab is in the shadow, the top cue's darkest shade, flat.
                shade.Background = TabInShadow;
                shade.ClearValue(UIElement.OpacityMaskProperty);
                return;
            }
            Rect layer = shade.TransformToVisual(WorkspaceHost).TransformBounds(new Rect(shade.RenderSize));
            double join = edge - layer.Top;
            var down = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute,
                StartPoint = GradientPoint.Px(0, join), EndPoint = GradientPoint.Px(0, join + (_tabsAtBottom ? TabShadeInset : -TabShadeInset)) };
            down.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0));
            down.GradientStops.Add(new GradientStop(Color.FromArgb(0x80, 0, 0, 0), 1));
            down.Freeze();
            double w = Math.Max(1, layer.Width), ease = Math.Min(ColumnEase, w / 2);
            var sides = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute,
                StartPoint = GradientPoint.Px(0, 0), EndPoint = GradientPoint.Px(w, 0) };
            sides.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            sides.GradientStops.Add(new GradientStop(Colors.Black, ease / w));
            sides.GradientStops.Add(new GradientStop(Colors.Black, 1 - ease / w));
            sides.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            sides.Freeze();
            shade.Background = down;
            shade.OpacityMask = sides;
        }

        /// <summary>The top cue's darkest stop (ScrollTopCue in Controls.xaml), which the active tab wears under it.</summary>
        private static readonly Brush TabInShadow = Frozen(new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)));
        private static Brush Frozen(Brush brush) { brush.Freeze(); return brush; }

        private const double ColumnEase = 12;
        private const double TabShadeInset = 7;

        /// <summary>
        /// One slice of the scroll shadow's single gradient (KillerShell's stops: clear, 0x38 at
        /// half, 0x80 at the foot), for an element whose top sits <paramref name="offset"/> px into
        /// a gradient <paramref name="span"/> px tall and which is <paramref name="height"/> px tall.
        /// </summary>
        private static Brush ShadowSlice(double offset, double height, double span)
        {
            var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute,
                StartPoint = GradientPoint.Px(0, -offset), EndPoint = GradientPoint.Px(0, span - offset) };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x38, 0, 0, 0), 0.5));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x80, 0, 0, 0), 1));
            brush.Freeze();
            return brush;
        }

        private void ShadowScroller_ScrollChanged(object? sender, ScrollChangedEventArgs e) => UpdateTabScrollShadow();

        private void NewTerminalView()
        {
            if (_terminalControl?.IsManaged == true)
            {
                ShowWorkspaceContent(_terminalControl, "terminal");
                _terminalControl.Focus();
            }
            else NewTerminal();
        }
    }

    /// <summary>A view tab (Devices, Services, Topology, Keep Alive, Terminal). Its peer gives
    /// screen readers the tab role, which tab is showing, and a way to switch to it.</summary>
    internal sealed class ViewTab : Controls.TabSurfaceBorder
    {
        internal ViewTab(Action activate, Func<bool> isActive)
        {
            _activate = activate;
            _isActive = isActive;
            FocusVisualStyle = AccessibleControls.FocusStyleFor(this);
        }

        /// <summary>The view this tab opens: scan, services, topology, watch or terminal.</summary>
        internal string View { get; init; } = string.Empty;

        // The tab's layers, all in its child: the film grain, the list's scroll shadow, the icon with the title, the
        // stroke behind the open tab's name, the open tab's line, the Trash Polka ink and the line under the pointer.
        internal Border Grain { get; init; } = new();
        internal Border Shade { get; init; } = new();
        internal FrameworkElement Caption { get; init; } = new();
        internal TextBlock Title { get; init; } = new();
        internal KillerFamily.Theming.MarkerBack Mark { get; init; } = new();
        internal Border AccentLine { get; init; } = new();
        internal Border Ink { get; init; } = new();
        internal Border HoverLine { get; init; } = new();

        /// <summary>98SE with the tabs above the page: the Win98 tab RetroTabs.DrawTopEdges
        /// draws, since the kit's TabSurfaceBorder only knows the bottom strip's edges.</summary>
        public static readonly DependencyProperty RetroTopEdgesProperty = DependencyProperty.Register(
            nameof(RetroTopEdges), typeof(bool), typeof(ViewTab),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public bool RetroTopEdges
        {
            get => GetValue(RetroTopEdgesProperty) is true;
            set => SetValue(RetroTopEdgesProperty, value);
        }

        private RetroTabs.StripScale _retroScale = RetroTabs.StripScale.One;
        /// <summary>How the strip's units land on the screen, for the 98SE edges.</summary>
        internal RetroTabs.StripScale RetroScale
        {
            set { if (_retroScale.Same(value)) return; _retroScale = value; InvalidateVisual(); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (!RetroTopEdges) { base.OnRender(dc); return; }
            // A selected tab with no foot curve on a side stands on the page's own edge there (StyleViewTab), so its side
            // runs straight down into the page's instead of stepping into a top edge that is not there.
            RetroTabs.DrawTopEdges(dc, this, Background, _retroScale, _isActive(), first: !FlareLeft, last: !FlareRight);
        }

        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new ViewTabPeer(this);

        private sealed class ViewTabPeer(ViewTab tab) : System.Windows.Automation.Peers.FrameworkElementAutomationPeer(tab),
            System.Windows.Automation.Provider.ISelectionItemProvider
        {
            protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() =>
                System.Windows.Automation.Peers.AutomationControlType.TabItem;
            protected override string GetClassNameCore() => "ViewTab";
            protected override bool IsKeyboardFocusableCore() => true;
            protected override string GetNameCore() => System.Windows.Automation.AutomationProperties.GetName(tab);
            public override object? GetPattern(System.Windows.Automation.Peers.PatternInterface patternInterface) =>
                patternInterface == System.Windows.Automation.Peers.PatternInterface.SelectionItem ? this : base.GetPattern(patternInterface);

            public bool IsSelected => tab._isActive();
            public System.Windows.Automation.Provider.IRawElementProviderSimple? SelectionContainer => null;
            public void Select() => tab._activate();
            public void AddToSelection() => tab._activate();
            public void RemoveFromSelection() { }
        }

        private readonly Action _activate;
        private readonly Func<bool> _isActive;
    }
}
