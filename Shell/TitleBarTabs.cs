using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// ============================================================
// Tabs in the title bar. With the tabs on top, the window card's "Tabs in title
// bar" tile moves the five view tabs out of their own row and into the title bar's free space,
// right-aligned before the window buttons, with their feet tucked into the pane's top edge just
// below, so the active tab still runs into its page. The tabs keep their icon there, all one width
// (TitleTabMax at most, or as much as the longest name in the language needs, so no name is cut),
// and always leave at least TitleTabGrab of empty title bar to drag the window by.
// 98SE does the same with its own gray tabs (RetroTabs.cs): the scan bar rides in its caption too,
// and the open tab stands 2px under the caption's top and runs into the page (KillerUI TitleTabs).
// When the bar is too short for that, or the tabs are at the bottom, they sit in their own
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
        // The widest view bar, device filter and tab name seen so far, so nothing pushes the
        // tabs out of the title bar and back.
        private double _titleBarWidest, _titleToolsWidest, _titleNameWidest;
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
        /// Forgets the widest view bar, filter and tab name. They are kept so switching views never bounces the tabs, but an app
        /// size, a language or a theme sets every width again, and a wider bar from before would keep them out until a restart.
        /// </summary>
        private void ResetTitleTabWidths()
        {
            _titleBarWidest = _titleToolsWidest = _titleNameWidest = 0;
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
                + (TitleTools.IsVisible && ReferenceEquals(TitleTools.Parent, CaptionButtons) ? (TitleTools.ActualWidth + TitleTools.Margin.Right) * CaptionScale : 0);
            double right = buttons - _titleToolsWidest * CaptionScale - TitleTabGap;
            int count = _viewTabStrip.Children.Count;
            // The size the band has in the title bar, whichever it has now.
            double scale = BarScale;
            // The open Win98 tab stands RetroTabs.Overhang wider each side, so the strip is inset by that in its band.
            double overhang = Services.ThemeManager.Current == Services.Theme.SE98
                ? RetroTabs.Overhang * new RetroTabs.StripScale(VisualTreeHelper.GetDpi(_viewTabBand).DpiScaleY, scale).Line * scale : 0;
            // A tab is never narrower than the longest name in this language needs, and grows past the usual width for it.
            // A name can measure wider up here than in the row. Fitting by the last measurement alone sent the tabs up and
            // down without end, so the widest one counts.
            double name = _titleNameWidest = System.Math.Max(_titleNameWidest, WidestTabName());
            double each = System.Math.Min(System.Math.Max(TitleTabMax, name) * scale, (right - leftEnd - TitleTabGrab - 2 * overhang) / count);
            if (count == 0 || each < System.Math.Max(TitleTabMin, name) * scale) return false;
            left = right - each * count - 2 * overhang;
            width = each / scale;
            return true;
        }

        /// <summary>Moves the band between its own row in the workspace and the title bar.</summary>
        private void PlaceTabBand()
        {
            Panel target = _tabsInTitle ? TitleBarGrid : WorkspaceHost;
            if (!ReferenceEquals(_viewTabBand.Parent, target))
            {
                (_viewTabBand.Parent as Panel)?.Children.Remove(_viewTabBand);
                target.Children.Add(_viewTabBand);
            }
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
            ScaleTitleBarParts();
        }

        /// <summary>The size of the title bar and what rides in it (KillerUI TitleTabs).</summary>
        private double BarScale =>
            KillerFamily.Windowing.TitleTabs.BarScale(_appScale, Services.ThemeManager.Current == Services.Theme.SE98);

        /// <summary>The size of the name and the window buttons. Only 98SE's title bar grows as one piece.</summary>
        private double CaptionScale => Services.ThemeManager.Current == Services.Theme.SE98 ? BarScale : 1;

        /// <summary>The scan bar, and the tabs while they are up there, take the title bar's size, and in 98SE the icon, the
        /// name and the window buttons do too. In their own row the tabs take the page's. Called when the app size, the
        /// theme or the tabs' place changes.</summary>
        private void ScaleTitleBarParts()
        {
            Scale(TitleNameHost, CaptionScale);
            Scale(CaptionButtonsHost, CaptionScale);
            Scale(_workspaceToolbar, BarScale);
            Scale(_viewTabBand, _tabsInTitle ? BarScale : _appScale > 0 ? _appScale : 1);
            static void Scale(FrameworkElement part, double to)
            {
                if (!(part.LayoutTransform is ScaleTransform now && now.ScaleX == to)) part.LayoutTransform = new ScaleTransform(to, to);
            }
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
