using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// ============================================================
// Tabs in the title bar (Steve 2026-11-28). With the tabs on top, the window card's "Tabs in title
// bar" tile moves the five view tabs out of their own row and into the title bar's free space,
// right-aligned before the window buttons, with their feet tucked into the pane's top edge just
// below, so the active tab still runs into its page. The tabs keep their icon there, all one width
// (TitleTabMax at most, which fits the longest English title with its icon), and always leave at
// least TitleTabGrab of empty title bar to drag the window by (Steve 2026-11-29).
// A navy Win98 caption has no tabs in it, so on 98SE the same setting puts them in the scan bar's
// row under the caption instead, right-aligned before the device filter, with their feet on the
// page (Steve 2026-11-29). There is nothing to drag there, so that row keeps no TitleTabGrab.
// When the bar or row is too short for that, or the tabs are at the bottom, they sit in their own
// row as before; the setting stays on and they come back up once the window is wide enough again.
// ============================================================
namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        private const double TitleTabMax = 150, TitleTabMin = 120, TitleTabGrab = 120, TitleTabGap = 8;
        private bool _tabsInTitleSetting;
        private bool _tabsInTitle;
        private double _titleTabLeft, _titleTabWidth;
        // The widest view bar and device filter seen so far, so switching views never pushes the
        // tabs out of the title bar and back.
        private double _titleBarWidest, _titleToolsWidest;
        private bool _titleTabsQueued;

        private void BuildTitleBarTabs()
        {
            // On unless turned off on the window card (Steve 2026-11-29).
            _tabsInTitleSetting = App.GetSetting("TabsInTitleBar") != "0";
            // The tabs are clickable inside the caption; the rest of the bar stays the window's to drag.
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(_viewTabBand, true);
            TitleBarGrid.SizeChanged += (_, _) => QueueTitleTabs();
            TitleLeftStack.SizeChanged += (_, _) => QueueTitleTabs();
            CaptionButtons.SizeChanged += (_, _) => QueueTitleTabs();
            // TitleLeftStack stretches across the bar, so a wider scan bar or device filter inside it changes no
            // size above; their own sizes re-run the fit.
            TitleToolbarHost.SizeChanged += (_, _) => QueueTitleTabs();
            // The bar also grows to keep the view bar clear of its edges (Theme.cs SizeTitleBar), and a view bar's
            // height is only known once it is laid out.
            _workspaceToolbar.SizeChanged += (_, e) => { if (e.HeightChanged) SizeTitleBar(); };
            TitleTools.SizeChanged += (_, _) => QueueTitleTabs();
        }

        /// <summary>
        /// Forgets the widest view bar and filter. They are kept so switching views never bounces the tabs, but an app
        /// size, a language or a theme sets every width again, and a wider bar from before would keep them out until a restart.
        /// </summary>
        private void ResetTitleTabWidths()
        {
            _titleBarWidest = _titleToolsWidest = 0;
            QueueTitleTabs();
        }

        private void QueueTitleTabs()
        {
            if (_titleTabsQueued) return;
            _titleTabsQueued = true;
            Dispatcher.BeginInvoke(new System.Action(() => { _titleTabsQueued = false; UpdateTitleTabs(); }), DispatcherPriority.Loaded);
        }

        internal void SetTabsInTitleBar(bool on)
        {
            _tabsInTitleSetting = on;
            App.SetSetting("TabsInTitleBar", on ? "1" : "0");
            UpdateTitleTabs(force: true);
        }

        /// <summary>Puts the tabs in the title bar or their own row, whichever applies at this size.</summary>
        private void UpdateTitleTabs(bool force = false)
        {
            bool fits = TitleTabsFit(out double left, out double width);
            bool moved = fits && (System.Math.Abs(left - _titleTabLeft) > 0.25 || System.Math.Abs(width - _titleTabWidth) > 0.01);
            if (!force && fits == _tabsInTitle && !moved) return;
            _titleTabLeft = left;
            _titleTabWidth = width;
            if (fits != _tabsInTitle || force) { _tabsInTitle = fits; ApplyTabPlacement(); }
            else { FitTabBand(); ApplyTabTuck(); }
        }

        /// <summary>
        /// True when the five tabs fit the title bar at TitleTabMin or wider with TitleTabGrab left to
        /// drag by. Left is the strip's left edge in the title bar, width one tab's width in the band's
        /// own units (the band carries the app size as a LayoutTransform).
        /// </summary>
        private bool TitleTabsFit(out double left, out double width)
        {
            left = 0; width = 0;
            if (!_tabsInTitleSetting || _tabsAtBottom) return false;
            if (Services.ThemeManager.Current == Services.Theme.SE98) return ScanRowTabsFit(out left, out width);
            if (TitleBarGrid.ActualWidth <= 0 || !TitleLeftStack.IsVisible || !CaptionButtons.IsVisible) return false;
            if (TitleToolbarHost.IsVisible) _titleBarWidest = System.Math.Max(_titleBarWidest, TitleToolbarHost.ActualWidth);
            if (TitleTools.IsVisible) _titleToolsWidest = System.Math.Max(_titleToolsWidest, TitleTools.ActualWidth + TitleTools.Margin.Right);
            // The stack stretches across the whole bar, so its own width says nothing; the title ends at
            // its last visible child before the view bar, and the widest view bar seen follows it.
            double titleEnd = 0;
            foreach (UIElement child in TitleLeftStack.Children)
                if (child is FrameworkElement fe && !ReferenceEquals(fe, TitleToolbarHost) && fe.IsVisible)
                    titleEnd = System.Math.Max(titleEnd, fe.TranslatePoint(new Point(fe.ActualWidth + fe.Margin.Right, 0), TitleBarGrid).X);
            double leftEnd = titleEnd + TitleToolbarHost.Margin.Left + _titleBarWidest + TitleToolbarHost.Margin.Right;
            double buttons = CaptionButtons.TranslatePoint(new Point(0, 0), TitleBarGrid).X
                + (TitleTools.IsVisible && ReferenceEquals(TitleTools.Parent, CaptionButtons) ? TitleTools.ActualWidth + TitleTools.Margin.Right : 0);
            double right = buttons - _titleToolsWidest - TitleTabGap;
            int count = _viewTabStrip.Children.Count;
            double scale = _viewTabBand.LayoutTransform is ScaleTransform s && s.ScaleX > 0 ? s.ScaleX : 1;
            double each = System.Math.Min(TitleTabMax * scale, (right - leftEnd - TitleTabGrab) / count);
            if (count == 0 || each < TitleTabMin * scale) return false;
            left = right - each * count;
            width = each / scale;
            return true;
        }

        /// <summary>
        /// 98SE: the tabs fit the scan bar's row (ScaleHost row 0, Theme.cs PlaceClassicToolbar) between the scan bar and
        /// the device filter at TitleTabMin or wider. Left is in ScaleHost, which the app size does not scale.
        /// </summary>
        private bool ScanRowTabsFit(out double left, out double width)
        {
            left = 0; width = 0;
            if (ScaleHost.ActualWidth <= 0 || !ReferenceEquals(TitleToolbarHost.Parent, ScaleHost)) return false;
            // The scan bar stretches across the row until the tabs join it, so its desired width is what it fills.
            if (TitleToolbarHost.IsVisible)
                _titleBarWidest = System.Math.Max(_titleBarWidest, TitleToolbarHost.DesiredSize.Width - TitleToolbarHost.Margin.Right);
            if (TitleTools.IsVisible) _titleToolsWidest = System.Math.Max(_titleToolsWidest, TitleTools.ActualWidth + TitleTools.Margin.Right);
            int count = _viewTabStrip.Children.Count;
            double scale = _viewTabBand.LayoutTransform is ScaleTransform s && s.ScaleX > 0 ? s.ScaleX : 1;
            // The selected Win98 tab stands RetroTabs.Overhang wider each side, so the strip is inset by that in its band.
            double overhang = RetroTabs.Overhang * System.Math.Max(1, _stripScale.Line) * scale;
            double right = ScaleHost.ActualWidth - _titleToolsWidest - TitleTabGap - overhang;
            double each = System.Math.Min(TitleTabMax * scale, (right - _titleBarWidest - TitleTabGap - overhang) / count);
            if (count == 0 || each < TitleTabMin * scale) return false;
            left = right - each * count - overhang;
            width = each / scale;
            return true;
        }

        private bool TabsInScanRow => _tabsInTitle && Services.ThemeManager.Current == Services.Theme.SE98;

        /// <summary>Moves the band between its own row in the workspace, the title bar and 98SE's scan bar row.</summary>
        private void PlaceTabBand()
        {
            Panel target = !_tabsInTitle ? WorkspaceHost : TabsInScanRow ? ScaleHost : TitleBarGrid;
            if (!ReferenceEquals(_viewTabBand.Parent, target))
            {
                (_viewTabBand.Parent as Panel)?.Children.Remove(_viewTabBand);
                target.Children.Add(_viewTabBand);
            }
            if (TabsInScanRow) Grid.SetColumnSpan(_viewTabBand, 2);
            else _viewTabBand.ClearValue(Grid.ColumnSpanProperty);
            if (_tabsInTitle)
            {
                Grid.SetRow(_viewTabBand, 0);
                _viewTabBand.HorizontalAlignment = HorizontalAlignment.Left;
                _viewTabBand.VerticalAlignment = VerticalAlignment.Bottom;
            }
            else
            {
                Grid.SetRow(_viewTabBand, _tabsAtBottom ? 4 : 2);
                _viewTabBand.HorizontalAlignment = HorizontalAlignment.Stretch;
                _viewTabBand.VerticalAlignment = _tabsAtBottom ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            }
            AlignScanRowToolbar();
        }

        /// <summary>98SE: with the tabs in its row the scan bar keeps to its own width, so they never sit over it.</summary>
        private void AlignScanRowToolbar()
        {
            if (ReferenceEquals(TitleToolbarHost.Parent, ScaleHost))
                TitleToolbarHost.HorizontalAlignment = TabsInScanRow ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        }

        // SystemMenu.cs hook: the tile takes the Move and Size row's free spot. It dims with the tabs at the
        // bottom, where the tabs keep their own row.
        partial void AddSystemMenuTiles(List<List<KillerFamily.Controls.CardTile>> groups)
        {
            string caption = Loc("Str_Sys_TabsInTitle") is var s && s != "Str_Sys_TabsInTitle" ? s : "Tabs in title bar";
            bool enabled = !_tabsAtBottom;
            groups[1].Add(new KillerFamily.Controls.CardTile(char.ConvertFromUtf32(0xE737), caption, null,
                () => SetTabsInTitleBar(!_tabsInTitleSetting), false, enabled)
            { Checked = _tabsInTitleSetting, Id = "TabsInTitle" });
        }
    }
}
