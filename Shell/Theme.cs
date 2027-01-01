using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KillerScan.Controls;
using KillerScan.Services;

namespace KillerScan.Shell
{
    // UI shell: the rail's theme flyout (named rows + accent dots) and its language menu.
    // Both moved off the title bar onto the icon rail on 2026-08-11.
    public partial class MainWindow
    {
        /// <summary>
        /// A theme row in the rail's flyout was picked. One handler serves all twelve rows: the
        /// Tag carries the Theme enum name, so adding a theme is one line of XAML.
        ///
        /// Guarded, because <see cref="UpdateThemeSwatchSelection"/> ticks the current row itself
        /// and RadioButton.Checked fires on a programmatic set exactly as it does on a click.
        /// Without the guard, syncing the flyout would re-apply the theme and re-enter this.
        /// </summary>
        private bool _syncingThemeRadios;
        private ContextMenu? _themeContextMenu;

        // Film Grain on or off for every surface (Services/FilmGrain.cs). The menu stays open, the
        // same as a theme pick, so the change can be compared straight away.
        private void FilmGrainCheck_Click(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox check) FilmGrain.Set(check.IsChecked == true);
        }

        // The Killer icons in the file picker, or the system's own (Icons/KillerIcons.cs).
        private void KillerIconsCheck_Click(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox check) KillerIcons.Set(check.IsChecked == true);
        }

        // Alt+Shift+G: Film Grain on or off, kept in step with the theme menu's check box.
        private void ToggleFilmGrain()
        {
            FilmGrain.Set(!FilmGrain.Enabled);
            if (FindName("FilmGrainCheck") is CheckBox filmGrain) filmGrain.IsChecked = FilmGrain.Enabled;
        }

        private void ThemeRadio_Checked(object sender, RoutedEventArgs e)
        {
            if (_syncingThemeRadios) return;
            if (sender is RadioButton rb && rb.Tag is string name && Enum.TryParse<Theme>(name, out var theme))
            {
                CrossFade(() =>
                {
                    ThemeManager.Apply(theme);
                    ApplyThemeBorder(this);   // retint the DWM frame border to the new palette
                    ApplyFlatChrome();
                    UpdateAccentStrip(animate: true);
                    RefreshWorkspaceLocale();
                    RefreshSidebarWidth();   // a theme's font can need a wider panel for the dates
                });
            }
        }

        /// <summary>Changes the window's look and fades the old one into the new one.</summary>
        private void CrossFade(Action change)
        {
            void Change()
            {
                change();
                // Trash Polka draws a new accent's ink on worker threads. The picture of the new look waits for it.
                ThemeMotif.FinishComposes();
            }
            if (Content is FrameworkElement page) ThemeTransition.CrossFade(page, Change);
            else Change();
        }

        /// <summary>
        /// Everything about 98SE that a palette cannot express. Called on every theme change and
        /// once at startup.
        ///
        /// Keyed on the theme rather than on a "is it flat" token because KillerScan has exactly
        /// one flat theme; if a second ever lands, this is the one place that has to learn about it.
        ///
        /// Three things, none of which a ResourceDictionary can do:
        ///   - The pane's drop shadow is a StaticResource Effect, not a DynamicResource-bound
        ///     property, so no theme file can switch it off. Windows 98 had no drop shadows.
        ///   - A Win98 caption carries the window's NAME in plain bold, never a logotype, so the
        ///     wordmark and subtitle collapse and PlainTitle takes over. This is not cosmetic
        ///     preference: the wordmark's two runs are TextBrush and PrimaryBrush, which on 98SE
        ///     are black and navy - both invisible on the navy caption.
        ///   - The version, PORTABLE and the copyright are at full strength on Win98's gray footer, which
        ///     swallows a paler text.
        /// </summary>
        private void ApplyFlatChrome()
        {
            bool flat = ThemeManager.Current == Services.Theme.SE98;

            // The About card's shadow layer. Collapsed rather than Effect-nulled: its inline
            // DropShadowEffect could not be restored after a null, and collapsing the whole layer
            // also removes the second background it paints.
            if (FindName("AboutShadow") is UIElement sh)
                sh.Visibility = flat ? Visibility.Collapsed : Visibility.Visible;
            // The What's new card follows the About card: no shadow on 98SE, and its caption band
            // with the close X shows only there, where the card has a title bar.
            if (FindName("WhatsNewShadow") is UIElement wsh)
                wsh.Visibility = flat ? Visibility.Collapsed : Visibility.Visible;
            if (FindName("WhatsNewCaption") is UIElement wcap)
                wcap.Visibility = flat ? Visibility.Visible : Visibility.Collapsed;
            // The caption band names the card there, so the header row drops its icon and wordmark.
            if (FindName("WhatsNewLogo") is UIElement wlogo)
                wlogo.Visibility = flat ? Visibility.Collapsed : Visibility.Visible;
            // AboutInfoShadow is NOT collapsed here any more: it now carries the info panel's
            // opaque fill (KillerShell construction), and its shadow opacity is the
            // FlyoutShadowOpacity theme token, which 98SE already zeroes.

            var wordmark = flat ? Visibility.Collapsed : Visibility.Visible;
            var plain    = flat ? Visibility.Visible   : Visibility.Collapsed;
            if (FindName("LogoBar")      is UIElement lb) lb.Visibility = wordmark;
            if (FindName("PlainTitle")   is UIElement pt) pt.Visibility = plain;

            foreach (var text in new[] { VersionLabel, PortableBadge, FooterCopyright })
                KillerFamily.Controls.FooterLink.SetRest(text, flat ? 1 : 0.75);

            SizeTitleBar();
            SizeFooter();
            ScaleTabBand();
            DressScanBarButtons();
            UpdateCaptionGlyphs();
        }

        /// <summary>The footer grows with the app size as one piece, as the title bar does (KillerUI TitleBarSize.Footer).</summary>
        private void SizeFooter()
        {
            double tall = KillerFamily.Windowing.TitleBarSize.Footer(24, _appScale, FooterParts, FooterGrip);
            if (RootGrid.RowDefinitions[3].Height.Value == tall) return;
            RootGrid.RowDefinitions[3].Height = new GridLength(tall);
            // Trash Polka pins its ink to the window: a taller footer moves the surfaces over it, so they repaint.
            if (IsLoaded) Dispatcher.BeginInvoke(new Action(Controls.ThemeMotif.Retune), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private double _titleBarHeight = 29;

        /// <summary>Pixels for one unit of the title bar: the app size and the display's scale together.</summary>
        private double BarPixels => BarScale * System.Windows.Media.VisualTreeHelper.GetDpi(TitleBarParts).DpiScaleY;

        /// <summary>
        /// The family's 34px bar (TitleBarHeight, with 1 over it and 4 under it; 29 in a contrast theme), and on 98SE a 27px
        /// caption, the scan bar's buttons with 2px over and under them. All of it grows with the app size as one piece, to whole pixels (KillerUI TitleBarSize), and
        /// the view tabs beside it.
        /// The row, the draggable caption and the window buttons move together, or the strip you can drag stops matching the
        /// bar you can see.
        /// </summary>
        private void SizeTitleBar()
        {
            bool flat = ThemeManager.Current == Services.Theme.SE98;
            double bar = TryFindResource("TitleBarHeight") is double b && b > 0 ? b : 29;
            // The view bar's tallest control, the address box, always keeps at least a pixel over and under it: touching the
            // bar's edge it ran over the pane's border below. At 70% the plain 29 times the size is short.
            double scale = BarScale, pixels = BarPixels;
            double content = TitleToolbarHost.IsVisible && _workspaceToolbar.ActualHeight > 0
                ? Math.Ceiling(_workspaceToolbar.ActualHeight * pixels - 0.01) + 2 : 0;
            // 98SE's caption is the kit's at every size, and the scan bar's buttons are fitted into it (ClassicButtonHeight).
            if (flat) bar = ScanBarButtonHeight + 2 * KillerFamily.Windowing.TitleTabs.Clear;
            if (content > Math.Round(bar * pixels)) bar = content / pixels;
            double h = KillerFamily.Windowing.TitleBarSize.Grow(TitleBarParts, bar, _appScale, flat);
            // Trash Polka pins its ink to the window and repaints a surface only when its size changes. A taller bar moves
            // everything under it down without resizing some of it, like the active tab in its own row, whose ink then
            // sat 7px off the page's at 124%. So every surface repaints once the new bar is laid out.
            if (h != _titleBarHeight && IsLoaded)
                Dispatcher.BeginInvoke(new Action(Controls.ThemeMotif.Retune), System.Windows.Threading.DispatcherPriority.Loaded);
            bool changed = h != _titleBarHeight;
            _titleBarHeight = h;
            // The title bar's tabs are sized from the bar (WorkspaceTabs.cs ApplyTabInsets).
            if (changed && _tabsInTitle)
                foreach (var tab in _viewTabs.Values) ApplyTabInsets(tab);
            if (RootGrid.RowDefinitions.Count > 0) RootGrid.RowDefinitions[0].Height = new GridLength(h);
            SyncDragStrip();
            // The buttons end where the bar does, also where whole pixels or the address box made it another height than the
            // theme's. In 98SE their size is TitleBarSize's.
            if (flat) CaptionButtons.Resources.Remove("CaptionButtonHeight");
            else CaptionButtons.Resources["CaptionButtonHeight"] = h / scale;
            // The device filter stands among the window's buttons, which fill the bar, and keeps to the line of the scan bar.
            Thickness room = TitleBarParts.Margin;
            TitleTools.Margin = new Thickness(0, 0, 6, (room.Bottom - room.Top) / scale);
        }

        /// <summary>
        /// Ends the strip that drags the window where the title bar ends. Windows counts it from the foot of the edge that
        /// resizes the window, so that edge comes off and the frame the bar stands inside goes on. Without this it ran down
        /// into the page, where a click on the top of a column header took hold of the window instead of sorting.
        /// </summary>
        private void SyncDragStrip()
        {
            var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(this);
            if (chrome != null)
                chrome.CaptionHeight = Math.Max(0, WindowFrame.BorderThickness.Top + RootGrid.Margin.Top + _titleBarHeight - chrome.ResizeBorderThickness.Top);
        }

        /// <summary>
        /// Centers the labels of the scan bar's buttons and of Keep Alive's Start and Stop, which sit in the same bar, and
        /// sizes the device filter for the theme.
        /// 98SE's push buttons draw their bevel on whole device pixels, so a button scaled to a fractional height (23px
        /// at 110% is 25.3) shows 25 rows while its text centers on 25.3, and Scan and Location read a row low. On 98SE the
        /// scan bar's buttons fill the caption as the window's own do instead, in whole pixels.
        /// The other themes have no bevel there and keep their 23px.
        /// </summary>
        private void DressScanBarButtons()
        {
            bool flat = ThemeManager.Current == Services.Theme.SE98;
            var labelled = new List<Control>();
            foreach (string name in new[] { "ScanBtn", "ScanMenuButton", "LocationButton" })
                if (_scanWorkspace?.FindName(name) is Control button)
                {
                    button.Height = flat ? ClassicButtonHeight : ScanBarButtonHeight;
                    labelled.Add(button);
                }
            // Keep Alive's Start and Stop stretch to the bar's height, 22px on 98SE. Their bevel needs whole device rows as
            // the scan bar's does, or at 125% its bottom edge lands on half a row and smears, so on 98SE at any other size
            // they are as tall as the scan bar's.
            foreach (string name in new[] { "StartButton", "StopButton" })
                if (_watchWorkspace?.FindName(name) is Control button)
                {
                    button.ClearValue(HeightProperty);
                    button.ClearValue(VerticalAlignmentProperty);
                    if (flat && BarPixels != 1)
                    {
                        button.Height = ClassicButtonHeight;
                        button.VerticalAlignment = VerticalAlignment.Center;
                    }
                    labelled.Add(button);
                }
            QueueCenterLabels(labelled);
            if (_scanWorkspace == null) return;
            // On 98SE the filter is one of the window buttons it stands beside, as KillerShell's search button is: their
            // style, size and line. In the other themes it stays a 26px button of its own.
            double filterHeight = flat ? ScanBarButtonHeight : 26;
            if (_scanWorkspace.FindName("FilterToggleButton") is Button filter)
            {
                filter.SetResourceReference(StyleProperty, flat ? "ChromeButton" : "BareButton");
                if (flat)
                {
                    filter.SetResourceReference(HeightProperty, "CaptionButtonHeight");
                    filter.SetResourceReference(WidthProperty, "CaptionButtonWidth");
                    filter.SetResourceReference(FontSizeProperty, "CaptionSearchGlyphSize");
                }
                else
                {
                    filter.Height = filter.Width = filterHeight;
                    filter.ClearValue(FontSizeProperty);
                }
                filter.Margin = flat ? new Thickness(0) : new Thickness(0, 2, 6, 2);
                filter.VerticalAlignment = VerticalAlignment.Center;
            }
            if (_scanWorkspace.FindName("FilterBox") is FrameworkElement box)
            {
                box.Height = filterHeight;
                box.Margin = flat ? new Thickness(4, 0, 0, 0) : new Thickness(0, 2, 6, 2);
            }
        }

        // Controls/ScanWorkspace.xaml: the scan bar's buttons.
        private const double ScanBarButtonHeight = 23;

        /// <summary>98SE: the height of a button that fills the title bar, the same as the window's own (KillerUI TitleTabs.ClassicButton).</summary>
        private double ClassicButtonHeight =>
            KillerFamily.Windowing.TitleTabs.ClassicButton(_titleBarHeight / BarScale, BarPixels).Height;

        /// <summary>
        /// A text label centered in a button's face sits low, because the font's line box carries its leading over the
        /// capitals, and at a fractional app size the line box lands on part of a device row and rounds either way. So the
        /// label is placed from the font's own metrics instead: its baseline goes on a whole device row, chosen so the
        /// capitals have as much face over them as under, or one row more under, never less
        /// (TitleBarTabsTests.ScanBarCentered). Any padding only moves the label before this places it. It runs after each
        /// layout pass, since a new label, theme, app size or bar height all move the face, and the move is a render
        /// transform, which never starts another layout pass. The scan bar's arrow is placed the same way.
        /// </summary>
        private readonly HashSet<Control> _centeredLabels = new();
        private readonly Dictionary<Control, string> _labelPlacedFor = new();

#if NET48
        private void QueueCenterLabels(IEnumerable<Control> buttons)
        {
            foreach (var button in buttons)
                if (_centeredLabels.Add(button))
                {
                    void Center(object? sender, EventArgs e) => CenterLabel(button);
                    button.LayoutUpdated += Center;
                }
            foreach (var button in _centeredLabels) CenterLabel(button);
        }

        internal static int LabelPictures;   // how often MeasuredInk rendered the window, for the tests

        private void CenterLabel(Control button)
        {
            if (Content is not FrameworkElement root || !button.IsVisible || !root.IsAncestorOf(button)) return;
            var label = FindLabel(button);
            if (label == null || string.IsNullOrEmpty(label.Text)) return;
            var presenter = FindPresenter(button);
            if (presenter == null || !presenter.IsAncestorOf(label)) return;
            if (presenter.RenderTransform is not TranslateTransform shift || shift.IsFrozen)
            {
                // A new transform only reaches the drawn label at the next arrange, and both the outlines and the render
                // below read the drawn one, so the label is placed on the pass after it is installed.
                presenter.RenderTransform = new TranslateTransform();
                _labelPlacedFor.Remove(button);
                presenter.InvalidateArrange();
                return;
            }

            // Past the window's edge, as in a narrow window with a large app, there is nothing to see or to measure. It is
            // measured on the first pass that has it back.
            var shown = label.TransformToVisual(root).TransformBounds(new Rect(label.RenderSize));
            if (shown.Right <= 0 || shown.Left >= root.ActualWidth) { _labelPlacedFor.Remove(button); return; }

            double device = PresentationSource.FromVisual(root)?.CompositionTarget?.TransformToDevice.M22 ?? 1;
            // Presenter units to device rows: the app size and the screen's own scale together.
            var toRoot = presenter.TransformToVisual(root);
            double k = (toRoot.Transform(new Point(0, 1)).Y - toRoot.Transform(new Point(0, 0)).Y) * device;
            if (k <= 0) return;
            // Layout passes run all over the app, a live scan's grid among them, so the text is measured again only when
            // something that moves it has changed: the face, the size, the label, its font or the presenter's place.
            var faceNow = button.TransformToVisual(root).TransformBounds(new Rect(button.RenderSize));
            var at = toRoot.Transform(new Point());
            string key = $"{faceNow.Top:0.###},{faceNow.Bottom:0.###},{k:0.####},{at.Y - shift.Y * k / device:0.###},"
                + $"{label.Text},{label.FontFamily},{label.FontSize},{label.FontWeight},{TextOptions.GetTextFormattingMode(label)},"
                + $"{label.TransformToVisual(presenter).Transform(new Point()).Y:0.###},"
                + string.Join(",", Descendants<KillerFamily.Controls.CutIcon>(presenter).Select(icon => icon.Drawn));
            if (_labelPlacedFor.TryGetValue(button, out var placed) && placed == key) return;
            _labelPlacedFor[button] = key;

            // Where a text's outline sits in its own line box, measured on the font the text actually renders with, so a
            // fallback font is measured as itself, and in the text's own formatting mode, since Display mode lays a line
            // out on the font's GDI metrics and puts the baseline elsewhere than Ideal does. The label's ink runs from the
            // top of its own letters, a round S's overshoot included, down to the baseline, so a descender such as Stop's p
            // never lifts it; an icon glyph beside it, like Location's pin, counts whole.
            FormattedText Line(TextBlock text, string s) => new(s, System.Globalization.CultureInfo.CurrentUICulture,
                text.FlowDirection, new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
                text.FontSize, Brushes.Black, null, TextOptions.GetTextFormattingMode(text), VisualTreeHelper.GetDpi(text).PixelsPerDip);
            // Device rows with the current shift taken back out.
            double Row(Visual part, double y) =>
                (part.TransformToVisual(root).Transform(new Point(0, y)).Y * device) - shift.Y * k;
            var labelLine = Line(label, label.Text);
            // Measured against renders on every theme from 100% to 125%: the capitals' band, a capital H's top down to the
            // baseline, places the label best everywhere except Display-mode text drawn at a fractional size, where the
            // letters' own outlines, a round S's overshoot included, do.
            bool capsBand = TextOptions.GetTextFormattingMode(label) != TextFormattingMode.Display
                || Math.Abs(k - Math.Round(k)) < 0.001;
            var letters = (capsBand ? Line(label, "H") : labelLine).BuildGeometry(new Point()).Bounds;
            double baseline = Row(label, label.Padding.Top + labelLine.Baseline);
            double inkTop = Row(label, label.Padding.Top + letters.Top);
            double inkBottom = capsBand ? baseline : Math.Min(Row(label, label.Padding.Top + letters.Bottom), baseline);
            foreach (var icon in Descendants<KillerFamily.Accessibility.Glyph>(presenter))
            {
                // Under a Killer icon the glyph isn't seen, and the icon is centered by itself below.
                if (!icon.IsVisible || string.IsNullOrEmpty(icon.Text) || icon.Parent is KillerFamily.Controls.CutIcon { Drawn: not null }) continue;
                var bounds = Line(icon, icon.Text).BuildGeometry(new Point()).Bounds;
                if (bounds.IsEmpty) continue;
                inkTop = Math.Min(inkTop, Row(icon, icon.Padding.Top + bounds.Top));
                inkBottom = Math.Max(inkBottom, Row(icon, icon.Padding.Top + bounds.Bottom));
            }

            double top = Math.Round(faceNow.Top * device), bottom = Math.Round(faceNow.Bottom * device);
            // The label's baseline goes on a whole device row; of those, the one whose ink has as much face over it as
            // under, or one row more under, and closest to where layout put it. With outlines, a smoothed edge that covers
            // a quarter of a row or more reads as ink on that row.
            double best = double.NaN, bestScore = double.MaxValue;
            for (double row = Math.Round(baseline) - 8; row <= Math.Round(baseline) + 8; row++)
            {
                double d = row - baseline;
                double over = (capsBand ? Math.Round(inkTop + d) : Math.Floor(inkTop + d + 0.25)) - top;
                double under = bottom - (capsBand ? Math.Round(inkBottom + d) : Math.Ceiling(inkBottom + d - 0.25));
                double score = Math.Abs(under - over - 0.5) * 100 + Math.Abs(d);
                if (score < bestScore) { bestScore = score; best = d; }
            }
            if (double.IsNaN(best)) return;
            // A symbol such as the scan bar's arrow has no capitals or baseline to place it by, so it starts where layout
            // put it and only the measured rows below move it.
            bool words = false;
            foreach (char c in label.Text) words |= char.IsLetterOrDigit(c);
            double y = words ? best / k : 0;
            if (Math.Abs(shift.Y - y) > 0.001) shift.Y = y;

            // The outlines are unhinted, and at a fractional app size the drawn capitals can land a row off them, which left
            // Scan 2px high at 120% and Location 1px low at 110%. So the label's real ink is read from a render of the bar
            // and moved by whole device rows, which leaves its pixels exactly as drawn, only higher or lower.
            if (MeasuredInk(root, button, label, presenter, labelLine, Line, device, top, bottom) is (int first, int last))
            {
                int spaceOver = first - (int)top, spaceUnder = (int)bottom - 1 - last;
                int move = (spaceOver + spaceUnder) / 2 - spaceOver;
                if (move != 0) shift.Y += move / k;
            }
            else if (words) _labelPlacedFor.Remove(button);   // nothing is drawn yet, so the next pass measures the words

            // A Killer icon is taller than the words, so it is centered by itself instead of moving them.
            foreach (var icon in Descendants<KillerFamily.Controls.CutIcon>(presenter))
            {
                if (icon.Drawn is null) { icon.ClearValue(RenderTransformProperty); continue; }
                double middle = icon.TransformToVisual(root).Transform(new Point(0, icon.RenderSize.Height / 2)).Y * device;
                // Only its Y changes afterwards, because a new transform starts another layout pass.
                if (icon.RenderTransform is not TranslateTransform own || own.IsFrozen) icon.RenderTransform = own = new TranslateTransform();
                double off = ((top + bottom) / 2 - middle) / k;
                if (Math.Abs(off) > 0.001) own.Y += off;
            }
        }

        /// <summary>
        /// The first and last device rows of a label's ink in its face, from a render of the window down to the face's
        /// bottom: rows that stand out from the face's own color by 150, or by half the face's strongest contrast where
        /// that is lower (TitleBarTabsTests.Centered reads them the same way). Letters with a descender, such as Stop's p
        /// or a location's g, are left out, so a descender never lifts the label; an icon glyph beside it counts whole.
        /// </summary>
        private static (int, int)? MeasuredInk(Visual root, Control button, TextBlock label, ContentPresenter presenter,
            FormattedText labelLine, Func<TextBlock, string, FormattedText> line, double device, double top, double bottom)
        {
            if (root is not FrameworkElement whole || whole.ActualWidth <= 0) return null;
            var face = button.TransformToVisual(root).TransformBounds(new Rect(button.RenderSize));
            int width = (int)Math.Ceiling(whole.ActualWidth * device);
            int height = (int)Math.Min(Math.Ceiling(whole.ActualHeight * device), bottom + 2);
            if (width <= 0 || height <= 0 || bottom <= top) return null;
            var image = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96 * device, 96 * device, PixelFormats.Pbgra32);
            image.Render(root);
            LabelPictures++;
            var pixels = new byte[width * height * 4];
            image.CopyPixels(pixels, width * 4, 0);

            double scale = (button.TransformToVisual(root).Transform(new Point(0, 1)).Y - button.TransformToVisual(root).Transform(new Point()).Y) * device;
            int left = (int)Math.Round(face.Left * device), right = (int)Math.Round(face.Right * device);
            int from = Math.Max(0, left + (int)Math.Round(6 * scale)), to = Math.Min(width, right - (int)Math.Round(6 * scale));
            int edge = (int)Math.Ceiling(2 * scale), rowTop = (int)top + edge, rowBottom = Math.Min(height, (int)bottom - edge);
            if (to <= from || rowBottom <= rowTop) return null;
            // Columns under a letter that hangs below the baseline, unless every letter hangs, like the scan bar's arrow glyph.
            var skip = new bool[width];
            var toLabel = label.TransformToVisual(root);
            var hangs = new List<int>();
            int letters = 0;
            for (int i = 0; i < label.Text.Length; i++)
            {
                if (char.IsWhiteSpace(label.Text[i])) continue;
                letters++;
                var letter = line(label, label.Text.Substring(i, 1));
                var outline = letter.BuildGeometry(new Point()).Bounds;
                if (!outline.IsEmpty && outline.Bottom > letter.Baseline + label.FontSize * 0.08) hangs.Add(i);
            }
            if (hangs.Count == letters) hangs.Clear();
            foreach (int i in hangs)
            {
                var cell = labelLine.BuildHighlightGeometry(new Point(label.Padding.Left, label.Padding.Top), i, 1)?.Bounds ?? Rect.Empty;
                if (cell.IsEmpty) continue;
                int a = (int)Math.Floor(toLabel.Transform(cell.TopLeft).X * device), b = (int)Math.Ceiling(toLabel.Transform(cell.TopRight).X * device);
                for (int x = Math.Max(from, Math.Min(a, b)); x < Math.Min(to, Math.Max(a, b)); x++) skip[x] = true;
            }
            foreach (var icon in Descendants<KillerFamily.Accessibility.Glyph>(presenter))
            {
                if (!icon.IsVisible || icon.Parent is KillerFamily.Controls.CutIcon { Drawn: not null }) continue;
                var span = icon.TransformToVisual(root).TransformBounds(new Rect(icon.RenderSize));
                for (int x = Math.Max(from, (int)Math.Floor(span.Left * device)); x < Math.Min(to, (int)Math.Ceiling(span.Right * device)); x++) skip[x] = false;
            }
            foreach (var icon in Descendants<KillerFamily.Controls.CutIcon>(presenter))
            {
                if (icon.Drawn is null) continue;
                var span = icon.TransformToVisual(root).TransformBounds(new Rect(icon.RenderSize));
                for (int x = Math.Max(from, (int)Math.Floor(span.Left * device)); x < Math.Min(to, (int)Math.Ceiling(span.Right * device)); x++) skip[x] = true;
            }

            int at = ((int)((top + bottom) / 2) * width + left + (int)Math.Round(4 * scale)) * 4;
            if (at < 0 || at + 2 >= pixels.Length) return null;
            int Ink(int x, int y)
            {
                int i = (y * width + x) * 4;
                return Math.Abs(pixels[i] - pixels[at]) + Math.Abs(pixels[i + 1] - pixels[at + 1]) + Math.Abs(pixels[i + 2] - pixels[at + 2]);
            }
            int strongest = 0;
            for (int y = rowTop; y < rowBottom; y++)
                for (int x = from; x < to; x++) if (!skip[x]) strongest = Math.Max(strongest, Ink(x, y));
            int cutoff = Math.Min(150, strongest / 2), first = -1, last = -1;
            if (strongest == 0) return null;
            for (int y = rowTop; y < rowBottom; y++)
                for (int x = from; x < to; x++)
                    if (!skip[x] && Ink(x, y) > cutoff) { if (first < 0) first = y; last = y; break; }
            return first < 0 ? null : (first, last);
        }

        private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match) yield return match;
                foreach (var nested in Descendants<T>(child)) yield return nested;
            }
        }

        // The button's own text: Location's name rather than its pin glyph, and the text a string Content generates.
        private static TextBlock? FindLabel(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is TextBlock text && child is not KillerFamily.Accessibility.Glyph && !string.IsNullOrEmpty(text.Text)) return text;
                if (FindLabel(child) is { } found) return found;
            }
            return null;
        }

        private static ContentPresenter? FindPresenter(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is ContentPresenter presenter) return presenter;
                if (FindPresenter(child) is { } found) return found;
            }
            return null;
        }
#endif

        private void UpdateCaptionGlyphs()
        {
            if (MaximizeGlyph == null) return;
            // On 98SE the kit reads the glyph and draws Windows 98's mark in its place (Controls/RetroCaptionFace.cs).
            MaximizeGlyph.Text = ((char)(WindowState == WindowState.Maximized ? 0xE923 : 0xE922)).ToString();
        }

        // The accent swatches are pieces of paper stretched down the strip, each with a cut of its own
        // (WireAccentStripHover), as in the kit's theme picker.
        private void AccentStripDot_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is CutFace swatch && swatch.Tag is string name && Enum.TryParse<Accent>(name, out var accent))
            {
                CrossFade(() =>
                {
                    ThemeManager.ApplyAccent(ThemeManager.Saved, accent);
                    UpdateThemeSwatchSelection();   // ring colors follow the accent
                    RingAccentStrip();
                    RefreshWorkspaceLocale();
                });
            }
        }

        /// <summary>Ticks the row for the theme that is actually active. Called at startup and
        /// whenever the flyout opens, so a theme restored from settings shows as selected.</summary>
        private void UpdateThemeSwatchSelection()
        {
            if (FindName("ThemeRadios") is not Panel panel) return;
            string current = ThemeManager.Saved.ToString();   // the person's own choice, also while Black stands in
            if (FindName("FilmGrainCheck") is CheckBox filmGrain)
            {
                filmGrain.IsChecked = FilmGrain.Enabled;
                filmGrain.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Loc("Str_Theme_FilmGrain"), "Alt+Shift+G");
            }
            if (FindName("KillerIconsCheck") is CheckBox killerIcons)
            {
                killerIcons.IsChecked = KillerIcons.Enabled;
                killerIcons.ToolTip = Loc(KillerIcons.TipKey);
            }
            _syncingThemeRadios = true;
            try
            {
                foreach (var child in panel.Children)
                    if (child is RadioButton rb && rb.Tag is string name)
                        rb.IsChecked = name == current;
            }
            finally { _syncingThemeRadios = false; }
        }

        private void ThemeButton_Click(object sender, RoutedEventArgs e)
        {
            // Family standard: theme and locale both use ContextMenu. The old transparent Popup
            // followed different DPI placement math and rasterized its text without ClearType.
            // Move the existing named XAML content once so all theme handlers remain intact.
            if (_themeContextMenu == null &&
                FindName("ThemePopup") is Popup oldPopup &&
                FindName("ThemeMenuContent") is Grid content)
            {
                if (content.Parent is Panel parent) parent.Children.Remove(content);
                oldPopup.IsOpen = false;
                // The card's padding is zeroed below and the content carries the inset, so the
                // hover rows, the accent pills, the first row and Film Grain all sit 8px from the
                // card's outer edge: 1px border plus 15 less the row's -8 on the left, 5 plus the
                // pills' 2 on the right, 7 top and bottom. Same numbers as the kit's ThemePicker.
                content.Margin = new Thickness(15, 7, 5, 7);

#if NET48
                var itemStyle = new Style(typeof(MenuItem));
                var itemTemplate = new ControlTemplate(typeof(MenuItem));
                var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
                presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
                presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                itemTemplate.VisualTree = presenter;
                itemStyle.Setters.Add(new Setter(Control.TemplateProperty, itemTemplate));

                _themeContextMenu = new ContextMenu { ItemContainerStyle = itemStyle, Padding = new Thickness(0) };
                _themeContextMenu.Items.Add(content);
#else
                _themeContextMenu = new ContextMenu { Padding = new Thickness(0) };
                _themeContextMenu.Items.Add(new MenuItem { Header = content, StaysOpenOnClick = true, Style = (Style)FindResource("PanelMenuItem") });
#endif
                _themeContextMenu.PreviewMouseWheel += Menu_ForwardWheelToGrid;
                FlyoutPlacement.CloseOnSecondClick(_themeContextMenu, ThemeButton);
            }

            if (_themeContextMenu == null) return;
            FlyoutPlacement.Attach(_themeContextMenu, null);   // large: always the corner
            _themeContextMenu.IsOpen = true;

            // Sync on OPEN: the theme can have changed since the menu was last visited.
            UpdateThemeSwatchSelection();
            UpdateAccentStrip(animate: false);
            Anim.FadeIn(_themeContextMenu);
        }

        private static readonly (Accent Accent, string Hex)[] DarkStripColors =
            [(Accent.Red, "#DD504B"), (Accent.Orange, "#E8962C"), (Accent.Yellow, "#EAD900"), (Accent.Green, "#1EA54C"),
             (Accent.Teal, "#1FB8A8"), (Accent.Blue, "#4580D9"), (Accent.Purple, "#B982E3"), (Accent.Magenta, "#FF52C9")];
        private static readonly (Accent Accent, string Hex)[] LightStripColors =
            [(Accent.Red, "#FF6F61"), (Accent.Orange, "#FF9F33"), (Accent.Yellow, "#FFE81A"), (Accent.Green, "#6BE45C"),
             (Accent.Teal, "#38DCCB"), (Accent.Blue, "#5CC4FF"), (Accent.Purple, "#BB80FF"), (Accent.Magenta, "#FF7AD0")];
        private static readonly (Accent Accent, string Hex)[] BlackStripColors =
            [(Accent.Red, "#FF2929"), (Accent.Orange, "#FF910A"), (Accent.Yellow, "#FFEB00"), (Accent.Green, "#00FF66"),
             (Accent.Teal, "#0AFFE7"), (Accent.Blue, "#298DFF"), (Accent.Purple, "#B829FF"), (Accent.Magenta, "#FF2BBD")];
        private static readonly (Accent Accent, string Hex)[] SE98StripColors =
            [(Accent.Red, "#800000"), (Accent.Orange, "#A05000"), (Accent.Yellow, "#EAD900"), (Accent.Green, "#006000"),
             (Accent.Teal, "#008080"), (Accent.Blue, "#000080"), (Accent.Purple, "#5A376E"), (Accent.Magenta, "#750052")];
        // Blood, Ember, Yellow, Moss, Teal, Cobalt, Violet, Rose.
        private static readonly (Accent Accent, string Hex)[] TrashPolkaStripColors =
            [(Accent.Red, "#D7263D"), (Accent.Orange, "#EE7B22"), (Accent.Yellow, "#EED500"), (Accent.Green, "#7A9A3A"),
             (Accent.Teal, "#1E9A96"), (Accent.Blue, "#3A6FD0"), (Accent.Purple, "#8A4CC2"), (Accent.Magenta, "#E4588E")];

        // Oxblood, Rust, Dark amber, Bottle green, Deep teal, Prussian blue, Aubergine, Wine.
        private static readonly (Accent Accent, string Hex)[] ExposureStripColors =
            [(Accent.Red, "#5A070A"), (Accent.Orange, "#6A2308"), (Accent.Yellow, "#5F3805"), (Accent.Green, "#0C3A1B"),
             (Accent.Teal, "#053E42"), (Accent.Blue, "#082A55"), (Accent.Purple, "#3E1650"), (Accent.Magenta, "#580B2E")];

        private static readonly (Accent Accent, string Hex)[] BruisedStripColors =
            [(Accent.Red, "#CC1A2B"), (Accent.Orange, "#E3701D"), (Accent.Yellow, "#EDD22E"), (Accent.Green, "#138A42"),
             (Accent.Teal, "#1A8888"), (Accent.Blue, "#1A7DB0"), (Accent.Purple, "#991FE8"), (Accent.Magenta, "#C63288")];

        private static readonly (Accent Accent, string Hex)[] SepulchreStripColors =
            [(Accent.Red, "#8F5654"), (Accent.Orange, "#9D5113"), (Accent.Yellow, "#EDD14D"), (Accent.Green, "#507153"),
             (Accent.Teal, "#487074"), (Accent.Blue, "#4E6A8F"), (Accent.Purple, "#6E5F8C"), (Accent.Magenta, "#865772")];

        private static readonly (Accent Accent, string Hex)[] MourningStripColors =
            [(Accent.Red, "#D197A1"), (Accent.Orange, "#DBA682"), (Accent.Yellow, "#DBCD88"), (Accent.Green, "#9CB999"),
             (Accent.Teal, "#99CEC2"), (Accent.Blue, "#9EC5E1"), (Accent.Purple, "#AEA3C3"), (Accent.Magenta, "#C89EC3")];

        private static readonly (Accent Accent, string Hex)[] DeliriumStripColors =
            [(Accent.Red, "#641D25"), (Accent.Orange, "#6E3A0C"), (Accent.Yellow, "#73510A"), (Accent.Green, "#0E4B31"),
             (Accent.Teal, "#365B58"), (Accent.Blue, "#17326F"), (Accent.Purple, "#5E1764"), (Accent.Magenta, "#6E144C")];

        private static (Accent Accent, string Hex)[] StripColorsFor(Theme family) => family switch
        {
            Services.Theme.Light => LightStripColors,
            Services.Theme.Black => BlackStripColors,
            Services.Theme.SE98 => SE98StripColors,
            Services.Theme.TrashPolka => TrashPolkaStripColors,
            Services.Theme.Exposure => ExposureStripColors,
            Services.Theme.Bruised => BruisedStripColors,
            Services.Theme.Mourning => MourningStripColors,
            Services.Theme.Delirium => DeliriumStripColors,
            Services.Theme.Sepulchre => SepulchreStripColors,
            _ => DarkStripColors,
        };

        private Theme _stripFamily = Services.Theme.Dark;
        private bool _stripOpen;
        // 7 gap from the divider, the 26px pill, its 2px right margin: no slack, so the pill's
        // right edge lands 8px inside the card (the content's 5 plus the 1px border).
        private const double AccentStripWidth = 35;
        private CutFace[] StripDots =>
            [AccentStripDot0, AccentStripDot1, AccentStripDot2, AccentStripDot3, AccentStripDot4, AccentStripDot5, AccentStripDot6, AccentStripDot7];

        // Each pill shows its accent the way a selection does: the palette's own SelectionBg
        // gradient, read from that accent's theme file. 98SE keeps its flat Win98 swatches.
        private static readonly Dictionary<(Theme, Accent), Brush> AccentStripBrushes = [];

        private static Brush AccentStripBrush(Theme family, Accent accent, string flatHex)
        {
            if (AccentStripBrushes.TryGetValue((family, accent), out var cached)) return cached;
            Brush? gradient = null;
            if (family != Services.Theme.SE98)
            {
                // The accent a family bakes into its base palette has no overlay of its own.
                string path = accent.ToString() == ThemeAccentRules.BakedAccent(family.ToString())
                    ? $"Themes/{family}.xaml"
                    : $"Themes/Accents/{family}/{accent}.xaml";
                var palette = new ResourceDictionary
                {
                    Source = new Uri($"/KillerScan;component/{path}", UriKind.Relative)
                };
                // Bruised selects in a cream that is the same in most of its colors, and Mourning in a second color. So there a pill
                // shows the color itself, shaded as a selection is.
                if ((family == Services.Theme.Bruised ? palette["SelectionAccent"] : family == Services.Theme.Mourning ? palette["TableHeadPaperBrush"] : null) is SolidColorBrush { Color: var own })
                {
                    var shaded = new LinearGradientBrush { StartPoint = Services.GradientPoint.At(0, 0), EndPoint = Services.GradientPoint.At(0, 1) };
                    shaded.GradientStops.Add(new GradientStop(own, 0));
                    shaded.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(own.R * 0.84), (byte)(own.G * 0.84), (byte)(own.B * 0.84)), 1));
                    gradient = shaded;
                }
                // Delirium selects in a second color too, and its windows go from one color to another. A pill shows both, from top to bottom.
                else if (family == Services.Theme.Delirium && palette["BackgroundBrush"] is LinearGradientBrush ground)
                {
                    var both = new LinearGradientBrush { StartPoint = Services.GradientPoint.At(0, 0), EndPoint = Services.GradientPoint.At(0, 1) };
                    foreach (var stop in ground.GradientStops) both.GradientStops.Add(new GradientStop(stop.Color, stop.Offset));
                    gradient = both;
                }
                else gradient = (palette["SelectionBg"] as Brush)?.CloneCurrentValue();
            }
            Brush brush = gradient ?? new SolidColorBrush((Color)ColorConverter.ConvertFromString(flatHex));
            brush.Freeze();
            AccentStripBrushes[(family, accent)] = brush;
            return brush;
        }

        private bool _stripHoverWired;

        // The pills lift a little under the mouse (KillerNotes). The dots are declared in
        // MainWindow.xaml, so the transform and the hover hooks are attached once, here.
        private void WireAccentStripHover()
        {
            if (_stripHoverWired) return;
            _stripHoverWired = true;
            int place = 0;
            foreach (var dot in StripDots)
            {
                CutTab.SetPlace(dot, place++);
                dot.Stands = true;
                dot.SetResourceReference(Border.CornerRadiusProperty, "AccentSwatchCornerRadius");
                dot.RenderTransformOrigin = Services.GradientPoint.At(0.5, 0.5);
                dot.RenderTransform = new ScaleTransform();
                dot.MouseEnter += (_, _) => RingAccentStrip();
                dot.MouseLeave += (_, _) => RingAccentStrip();
            }
        }

        private void PopulateAccentStrip(Theme family)
        {
            WireAccentStripHover();
            var colors = StripColorsFor(family);
            var dots = StripDots;
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i].Background = AccentStripBrush(family, colors[i].Accent, colors[i].Hex);
                dots[i].Tag = colors[i].Accent.ToString();
                dots[i].ToolTip = colors[i].Accent.ToString();
            }
            _stripFamily = family;
            RingAccentStrip();
        }

        private void RingAccentStrip()
        {
            var activeRing = TryFindResource("TextBrush") as Brush ?? Brushes.White;
            var chosen = ThemeManager.AccentChoiceFor(_stripFamily).ToString();
            foreach (var dot in StripDots)
            {
                bool selected = dot.Tag as string == chosen;
                dot.BorderBrush = dot.IsMouseOver || selected ? activeRing : Brushes.Transparent;
                dot.BorderThickness = new Thickness(dot.IsMouseOver || selected ? 2 : 1);
                bool pop = dot.IsMouseOver && _stripFamily != Services.Theme.SE98;
                if (dot.RenderTransform is ScaleTransform scale)
                {
                    scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                        new DoubleAnimation(pop ? 1.06 : 1, Anim.Length(Anim.HoverMs)));
                    scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                        new DoubleAnimation(pop ? 1.03 : 1, Anim.Length(Anim.HoverMs)));
                }
            }
        }

        private void UpdateAccentStrip(bool animate)
        {
            animate &= Anim.Enabled;
            var current = ThemeManager.Saved;
            bool show = ThemeManager.SupportsAccents(current);
            if (show)
            {
                if (animate && _stripOpen && _stripFamily != current)
                {
                    var target = current;
                    // Out and back in take one fade together.
                    var fadeOut = new DoubleAnimation(1, 0, Anim.Length(Anim.FadeMs / 2));
                    fadeOut.Completed += (_, _) =>
                    {
                        PopulateAccentStrip(target);
                        AccentStrip.BeginAnimation(OpacityProperty,
                            new DoubleAnimation(0, 1, Anim.Length(Anim.FadeMs / 2)));
                    };
                    AccentStrip.BeginAnimation(OpacityProperty, fadeOut);
                }
                else PopulateAccentStrip(current);
            }
            SlideAccentStrip(show, animate);
        }

        private void SlideAccentStrip(bool show, bool animate)
        {
            if (show == _stripOpen && animate) return;
            _stripOpen = show;
            AccentStripHost.BeginAnimation(WidthProperty, null);
            if (!animate)
            {
                AccentStripHost.Width = show ? AccentStripWidth : 0;
                return;
            }
            double from = double.IsNaN(AccentStripHost.Width) ? AccentStripHost.ActualWidth : AccentStripHost.Width;
            var animation = new DoubleAnimation(from, show ? AccentStripWidth : 0,
                Anim.Length(Anim.TileMs))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            animation.Completed += (_, _) =>
            {
                AccentStripHost.BeginAnimation(WidthProperty, null);
                AccentStripHost.Width = _stripOpen ? AccentStripWidth : 0;
            };
            AccentStripHost.BeginAnimation(WidthProperty, animation);
        }

        // ---- Language menu ----

        private void RailLanguage_Opening(object sender, ContextMenuEventArgs e)
        {
            e.Handled = true;
            LangButton_Click(sender, new RoutedEventArgs());
        }

        private void LangButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { ContextMenu: ContextMenu menu })
            {
                BuildLanguageMenu(menu);
                FlyoutPlacement.Attach(menu, null);   // large: always the corner
                menu.IsOpen = true;
                Anim.FadeIn(menu);
            }
        }

        // English pinned on top; the rest alphabetical by locale code (the file name). Native name on
        // the left, code right-aligned in the flyout.
        private static readonly (Services.Locale Loc, string Name, string Code)[] Languages =
        [
            (Services.Locale.EnUS, "English",    "en-US"),
            (Services.Locale.Ar,   "العربية",    "ar"),
            (Services.Locale.Bn,   "বাংলা",       "bn"),
            (Services.Locale.CsCZ, "Čeština",    "cs-CZ"),
            (Services.Locale.De,   "Deutsch",    "de-DE"),
            (Services.Locale.Es,   "Español",    "es"),
            (Services.Locale.FaIR, "فارسی",      "fa-IR"),
            (Services.Locale.Fr,   "Français",   "fr-FR"),
            (Services.Locale.HeIL, "עברית",      "he-IL"),
            (Services.Locale.HiIN, "हिन्दी",      "hi-IN"),
            (Services.Locale.HuHU, "Magyar",      "hu-HU"),
            (Services.Locale.IdID, "Bahasa Indonesia", "id-ID"),
            (Services.Locale.ItIT, "Italiano",    "it-IT"),
            (Services.Locale.JaJP, "日本語",      "ja-JP"),
            (Services.Locale.KkKZ, "Қазақша",    "kk-KZ"),
            (Services.Locale.KoKR, "한국어",      "ko-KR"),
            (Services.Locale.NbNO, "Norsk bokmål",      "nb-NO"),
            (Services.Locale.NlNL, "Nederlands",  "nl-NL"),
            (Services.Locale.PlPL, "Polski",      "pl-PL"),
            (Services.Locale.PtBR, "Português (Brasil)",    "pt-BR"),
            (Services.Locale.RuRU, "Русский",    "ru-RU"),
            (Services.Locale.SlSI, "Slovenščina", "sl-SI"),
            (Services.Locale.SvSE, "Svenska",    "sv-SE"),
            (Services.Locale.ThTH, "ไทย",         "th-TH"),
            (Services.Locale.TrTR, "Türkçe",     "tr-TR"),
            (Services.Locale.UkUA, "Українська", "uk-UA"),
            (Services.Locale.UrPK, "اردو",       "ur-PK"),
            (Services.Locale.ViVN, "Tiếng Việt", "vi-VN"),
            (Services.Locale.ZhCN, "中文 (简体)", "zh-CN"),
            (Services.Locale.ZhTW, "中文 (繁體)", "zh-TW"),
        ];

        // KillerUI's language menu: a cut row for each language with its flag, its own name on the left and the plain
        // code on the right. The current one is a picked row. Hosted through the same pass-through MenuItem container
        // the theme flyout uses, so the radios render as rows instead of menu entries.
        private void BuildLanguageMenu(ContextMenu menu)
        {
            menu.Items.Clear();
            menu.Padding = new Thickness(0);   // the columns' margin is the whole 8px edge, as in the theme menu

            // Up to three columns, as many as the window has room for (LanguageColumns.cs).
            var columns = new Controls.LanguageColumns();
            // Only the languages this app builds in, so no row leaves it on English (ShippedLanguages.cs).
            var shipped = Array.FindAll(Languages, l => Services.ShippedLanguages.Ships(Services.LocaleManager.FileFor(l.Loc)));
            var current = Services.LocaleManager.Current;

            foreach (var (loc, name, code) in shipped)
            {
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var flag = KillerScan.Controls.LanguageFlags.Badge(loc);
                flag.Margin = new Thickness(0, 0, 8, 0);
                // The row's own font (UiFont already falls back for other scripts), so the ring centers on the capitals.
                var nameBlock = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center };
                // Each name reads in its own language's direction, so the Brazilian Portuguese name keeps
                // its parentheses in a right-to-left menu and the Arabic name keeps its order in a left-to-right one.
                nameBlock.FlowDirection = Services.LayoutDirection.For(new System.Globalization.CultureInfo(code));
                Grid.SetColumn(nameBlock, 1);
                var codeBlock = new TextBlock
                {
                    Text = code,
                    Margin = new Thickness(12, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right,
                };
                Grid.SetColumn(codeBlock, 2);
                grid.Children.Add(flag);
                grid.Children.Add(nameBlock);
                grid.Children.Add(codeBlock);

                var radio = new RadioButton
                {
                    GroupName = "LangGroup",
                    Content = grid,
                    Tag = loc.ToString(),
                    Style = TryFindResource("LanguageRow") as Style,
                };
                // The code is quieter than the name, except on the picked row's own color.
                void Code(object? sender, RoutedEventArgs? e) => codeBlock.SetResourceReference(TextBlock.ForegroundProperty, radio.IsChecked == true ? "LanguagePickedCodeBrush" : "MutedTextBrush");
                radio.Checked += Code;
                radio.Unchecked += Code;
                radio.IsChecked = loc == current;
                Code(null, null);
                // Subscribed after IsChecked is set, so building the menu never fires a locale apply.
                radio.Checked += Lang_Checked;
                columns.Children.Add(radio);
            }

            // PanelMenuItem is the gutter-free container for custom menu panels, as in KillerUI.
            menu.Items.Add(new MenuItem
            {
                Header = columns,
                StaysOpenOnClick = true,
                Style = (Style)FindResource("PanelMenuItem"),
            });
        }

        private void Lang_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag
                && Enum.TryParse<Services.Locale>(tag, out var loc)
                && loc != Services.LocaleManager.Current)
            {
                var before = Services.LayoutDirection.Current;
                // LocaleChanged relocalizes the code-built UI; see OnShellLocaleChanged.
                Services.LocaleManager.Apply(loc);
                // The window turns with the language, but the open menu is a popup of its own that keeps its old
                // direction and corner. Turn it and place it again on the rail's new side, still open, once this
                // click is done. It is never closed and reopened for this: reopened under the click that picked,
                // it came back on screen with IsOpen already false, so nothing could close it.
                if (Services.LayoutDirection.Current != before && LangButton.ContextMenu is ContextMenu { IsOpen: true } menu)
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
                    {
                        if (!menu.IsOpen) return;   // closed meanwhile (Esc, a click away): leave it closed
                        menu.FlowDirection = Services.LayoutDirection.Current;
                        FlyoutPlacement.Attach(menu, null);
                        // A popup works out its place again whenever an offset changes.
                        menu.HorizontalOffset = 1;
                        menu.HorizontalOffset = 0;
                    });
            }
        }

        /// <summary>Look up a localized string; falls back to the key name if missing.</summary>
        private string Loc(string key) => Application.Current.TryFindResource(key) as string ?? key;


        // The theme flyout and context menus take mouse capture while open (StaysOpen=False),
        // which otherwise swallows the wheel. If the cursor is over the device table, forward the
        // wheel to its scroll viewer so the list still scrolls without closing the menu first.
        private void Menu_ForwardWheelToGrid(object sender, MouseWheelEventArgs e)
        {
            if (!e.Handled && ActiveScan?.ScrollTableUnderPointer(e.Delta) == true) e.Handled = true;
        }

        private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T hit) return hit;
                if (FindDescendant<T>(child) is T deeper) return deeper;
            }
            return null;
        }
    }
}
