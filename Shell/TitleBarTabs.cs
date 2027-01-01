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
// and may fill the bar up to what is left of them: the app's icon and name are there to drag the window by.
// 98SE does the same with its own gray tabs (RetroTabs.cs): the scan bar rides in its caption too,
// and the open tab stands 2px under the caption's top and runs into the page (KillerUI TitleTabs).
// When the bar is too short for that, or the tabs are at the bottom, they sit in their own
// row as before; the setting stays on and they come back up once the window is wide enough again.
// ============================================================
namespace KillerScan.Shell
{
    public partial class MainWindow
    {
        private const double TitleTabMax = 150, TitleTabMin = 120, TitleTabGap = 8;
        private bool _tabsInTitleSetting;
        private bool _tabsInTitle;
        private double _titleTabLeft, _titleTabWidth;
        // The widest view bar, device filter and tab name seen so far, so nothing pushes the
        // tabs out of the title bar and back.
        private double _titleBarWidest, _titleToolsWidest, _titleNameWidest;
        private bool _titleTabsQueued;

        private void BuildTitleBarTabs()
        {
            // On unless turned off on the window card.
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
            // Keep Alive's address box ends before the window's buttons. TitleBarParts is measured in its own units, so it
            // changes with the app size as well as with the window.
            foreach (var part in new FrameworkElement[] { TitleBarParts, TitleMark, CaptionButtons }) part.SizeChanged += (_, _) => FitToolbarViews();
            // The page moves on every step of the sidebar's slide, and the tabs go along in the same layout pass.
            DevicesPane.LayoutUpdated += (_, _) => LeanTitleTabs();
        }

        // ---- leaning after the page (KillerUI TitleTabs.Lean) ----
        // An open sidebar pushes the page in from one side. Where the page no longer reaches past the tabs, their feet go with
        // its edge and their tops part of the way, so the open tab stands on its page. The tabs are at the bar's right end, so
        // it is a sidebar on the right that gets to them (on the left in a right-to-left window).

        // The widest each tab's icon and name have been, for the same reason as _titleNameWidest.
        private double[] _leanNames = [];
        private (double Width, double From, double To, int Open, double Names) _leanedFor;

        /// <summary>98SE and a Windows contrast theme keep their upright tabs.</summary>
        private bool TabsLean => TryFindResource("CutPaper") is true && !SystemParameters.HighContrast;

        /// <summary>The row between these two places, leaned after the page, or nothing where it stays upright.</summary>
        private KillerFamily.Windowing.LeaningTab[] LeaningRow(double from, double to, double pageFrom, double pageTo, out bool fits)
        {
            fits = true;
            int count = _viewTabStrip.Children.Count, open = 0;
            if (!TabsLean || count == 0 || !(to > from)) return [];
            if (_leanNames.Length != count) _leanNames = new double[count];
            for (int i = 0; i < count; i++)
            {
                if (_viewTabStrip.Children[i] is not ViewTab tab || !(tab.Title.ActualWidth > 0)) return [];   // not laid out yet
                _leanNames[i] = System.Math.Max(_leanNames[i], System.Math.Ceiling(TabIconRoom + tab.Title.ActualWidth) + 1);
                if (tab.View == _workspaceView) open = i;
            }
            return KillerFamily.Windowing.TitleTabs.Lean(from, to, pageFrom, pageTo, open, _leanNames, out fits);
        }

        /// <summary>Gives each tab its place beside an open sidebar, or stands them upright again. Runs after every layout pass,
        /// and does something only when the page, the open tab or a name has changed.</summary>
        private void LeanTitleTabs()
        {
            double wide = _tabsInTitle ? _titleTabWidth * _viewTabStrip.Children.Count : 0, from = 0, to = 0;
            if (DevicesPane.ActualWidth <= 0) return;
            if (wide > 0 && _viewTabStrip.ActualWidth > 0 && _viewTabStrip.IsVisible)
            {
                from = DevicesPane.TranslatePoint(new Point(0, 0), _viewTabStrip).X;
                to = DevicesPane.TranslatePoint(new Point(DevicesPane.ActualWidth, 0), _viewTabStrip).X;
            }
            else wide = 0;
            var row = wide > 0 ? LeaningRow(0, wide, from, to, out _) : [];
            double names = 0;
            int open = -1;
            for (int i = 0; i < row.Length; i++) { names += _leanNames[i]; if (row[i].Open) open = i; }
            var now = (row.Length > 0 ? wide : 0, row.Length > 0 ? from : 0, row.Length > 0 ? to : 0, open, names);
            bool same = now.Item1 == _leanedFor.Width && System.Math.Abs(now.Item2 - _leanedFor.From) < 0.01 && System.Math.Abs(now.Item3 - _leanedFor.To) < 0.01
                && open == _leanedFor.Open && names == _leanedFor.Names;
            if (same) return;
            _leanedFor = now;
            _viewTabStrip.Row = row;
            for (int i = 0; i < _viewTabStrip.Children.Count; i++)
                if (_viewTabStrip.Children[i] is ViewTab tab)
                {
                    Controls.CutTab.SetLean(tab, i < row.Length ? row[i] : null);
                    PlaceCaption(tab);
                }
            FitTabBand();
            // Names that no longer fit take the tabs to their own row, and back once there is room.
            QueueTitleTabs();
        }

        /// <summary>A leaning tab has its icon and name side by side, as near to its middle as its edges allow. An upright one has
        /// the icon at its start and the name in its middle, and the one look turns into the other as the row starts to lean.</summary>
        private void PlaceCaption(ViewTab tab)
        {
            var caption = tab.Caption;
            int place = _viewTabStrip.Children.IndexOf(tab);
            if (Controls.CutTab.GetLean(tab) is not { } lean || place < 0 || place >= _leanNames.Length)
            {
                if (caption.HorizontalAlignment == HorizontalAlignment.Stretch) return;
                caption.HorizontalAlignment = HorizontalAlignment.Stretch;
                caption.Width = double.NaN;
                caption.Margin = new Thickness(0);
                return;
            }
            Thickness pad = tab.Padding, line = tab.BorderThickness;
            double own = _leanNames[place], upright = System.Math.Max(own, lean.Width - pad.Left - pad.Right - line.Left - line.Right);
            double middle = (pad.Left + line.Left + lean.Width - pad.Right - line.Right) / 2;
            double at = middle + (lean.Center(own) - lean.Left - middle) * lean.Amount;
            // The room beside a name is kept by the row, so the tab's own padding takes none of it.
            double shift = at - (lean.Width + line.Left - line.Right) / 2;
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            caption.Width = upright + (own - upright) * lean.Amount;
            caption.Margin = new Thickness(shift - pad.Left, 0, -shift - pad.Right, 0);
        }

        /// <summary>
        /// Forgets the widest view bar, filter and tab name. They are kept so switching views never bounces the tabs, but an app
        /// size, a language or a theme sets every width again, and a wider bar from before would keep them out until a restart.
        /// </summary>
        private void ResetTitleTabWidths()
        {
            _titleBarWidest = _titleToolsWidest = _titleNameWidest = 0;
            _leanNames = [];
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
        /// True when the five tabs fit the title bar at TitleTabMin or wider, with TitleTabGap on both
        /// sides, and their names still fit when an open sidebar makes them lean. Left is the strip's left edge in the title bar, width one tab's width in the band's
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
            // The size of the bar's parts, and of the band when it is up there. The widths above are the parts' own.
            double scale = BarScale;
            double leftEnd = titleEnd + (TitleToolbarHost.Margin.Left + _titleBarWidest + TitleToolbarHost.Margin.Right) * scale;
            double buttons = CaptionButtons.TranslatePoint(new Point(0, 0), TitleBarGrid).X
                + (TitleTools.IsVisible && ReferenceEquals(TitleTools.Parent, CaptionButtons) ? (TitleTools.ActualWidth + TitleTools.Margin.Right) * scale : 0);
            double right = buttons - _titleToolsWidest * scale - TitleTabGap;
            int count = _viewTabStrip.Children.Count;
            // The open Win98 tab stands RetroTabs.Overhang wider each side, so the strip is inset by that in its band.
            double overhang = Services.ThemeManager.Current == Services.Theme.SE98
                ? RetroTabs.Overhang * new RetroTabs.StripScale(VisualTreeHelper.GetDpi(_viewTabBand).DpiScaleY, scale).Line * scale : 0;
            // A tab is never narrower than the longest name in this language needs, and grows past the usual width for it.
            // A name can measure wider up here than in the row. Fitting by the last measurement alone sent the tabs up and
            // down without end, so the widest one counts.
            double name = _titleNameWidest = System.Math.Max(_titleNameWidest, WidestTabName());
            double each = System.Math.Min(System.Math.Max(TitleTabMax, name) * scale, (right - leftEnd - KillerFamily.Windowing.TitleTabs.Grab - 2 * overhang) / count);
            if (count == 0 || each < System.Math.Max(TitleTabMin, name) * scale) return false;
            left = right - each * count - 2 * overhang;
            width = each / scale;
            // Beside an open sidebar there can be room on the bar and too little of it over the page.
            if (DevicesPane.ActualWidth <= 0) return true;
            double page = DevicesPane.TranslatePoint(new Point(0, 0), TitleBarGrid).X, pageEnd = DevicesPane.TranslatePoint(new Point(DevicesPane.ActualWidth, 0), TitleBarGrid).X;
            LeaningRow(0, width * count, (page - left) / scale, (pageEnd - left) / scale, out bool fits);
            return fits;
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
            ScaleTabBand();
        }

        /// <summary>The size of the title bar and what rides in it (KillerUI TitleTabs).</summary>
        private double BarScale =>
            KillerFamily.Windowing.TitleTabs.BarScale(_appScale, Services.ThemeManager.Current == Services.Theme.SE98);

        /// <summary>The tabs take the title bar's size while they are up there and the page's in their own row. They stand
        /// beside the parts TitleBarSize grows, because they join the page's edge on whole pixels. Called when the app size,
        /// the theme or the tabs' place changes.</summary>
        private void ScaleTabBand()
        {
            double to = _tabsInTitle ? BarScale : _appScale > 0 ? _appScale : 1;
            if (!(_viewTabBand.LayoutTransform is ScaleTransform now && now.ScaleX == to)) _viewTabBand.LayoutTransform = new ScaleTransform(to, to);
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
