using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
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
                ThemeManager.Apply(theme);
                ApplyThemeBorder(this);   // retint the DWM frame border to the new palette
                ApplyFlatChrome();
                UpdateAccentStrip(animate: true);
                RefreshWorkspaceLocale();
                UpdateSidebarFades();
                RefreshSidebarWidth();   // a theme's font can need a wider panel for the dates
            }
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
        ///   - A Win98 caption is 18px, not 32. The row height and WindowChrome.CaptionHeight have
        ///     to move together or the draggable strip stops matching the bar you can see.
        /// </summary>
        private void ApplyFlatChrome()
        {
            bool flat = ThemeManager.Current == Theme.SE98;

            RaisePageBevel(flat);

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

            // The classic caption carries the original 16-pixel small icon.
            if (FindName("TitleIcon") is FrameworkElement icon)
            {
                icon.Width = icon.Height = flat ? 16 : 27;
                icon.Margin = new Thickness(0, 0, flat ? 5 : 7, 0);
            }

            SizeTitleBar();
            PlaceClassicToolbar(flat);
            SnapScanBarButtons();
            UpdateCaptionGlyphs();
        }

        private double _titleBarHeight = 29;

        /// <summary>
        /// The family's 29px bar (TitleBarHeight) everywhere but the 18px Win98 caption. Outside 98SE the scan bar
        /// and the view tabs ride in the bar and grow with the app size, so the bar grows with them, to whole pixels
        /// (Steve 2026-11-29: at 125% Scan was 28.75px tall in a 29px bar and the address box touched both edges).
        /// 98SE moves both to their own rows, so its caption stays fixed. The row, the draggable caption and the
        /// window buttons move together, or the strip you can drag stops matching the bar you can see.
        /// </summary>
        private const double Win98CaptionButtonWidth = 16, Win98CaptionButtonHeight = 14;

        private void SizeTitleBar()
        {
            bool flat = ThemeManager.Current == Theme.SE98;
            double bar = TryFindResource("TitleBarHeight") is double b && b > 0 ? b : 29;
            // The view bar's tallest control, the address box, always keeps at least a pixel over and under it: touching the
            // bar's edge it ran over the pane's border below (Steve 2026-11-29). At 70% the plain 29 times the size is short.
            // The view bar's own height times the size, since layout rounds the scaled host down past the box's last fraction.
            double scale = _appScale > 0 ? _appScale : 1;
            double content = !flat && TitleToolbarHost.IsVisible && _workspaceToolbar.ActualHeight > 0
                ? Math.Ceiling(_workspaceToolbar.ActualHeight * scale - 0.01) + 2 : 0;
            double h = flat ? 18 : Math.Max(Math.Round(bar * scale), content);
            // Trash Polka pins its ink to the window and repaints a surface only when its size changes. A taller bar moves
            // everything under it down without resizing some of it, like the active tab in its own row, whose ink then
            // sat 7px off the page's at 124%. So every surface repaints once the new bar is laid out.
            if (h != _titleBarHeight && IsLoaded)
                Dispatcher.BeginInvoke(new Action(Controls.ThemeMotif.Retune), System.Windows.Threading.DispatcherPriority.Loaded);
            bool changed = h != _titleBarHeight;
            _titleBarHeight = h;
            // The title bar's tabs are sized from the bar (WorkspaceTabs.cs ApplyTabInsets).
            if (changed && _tabsInTitle)
                foreach (var tab in _viewTabs.Values) ApplyTabInsets((Controls.TabSurfaceBorder)tab);
            if (FindName("RootGrid") is System.Windows.Controls.Grid root && root.RowDefinitions.Count > 0)
                root.RowDefinitions[0].Height = new GridLength(h);
            var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(this);
            chrome?.CaptionHeight = h;
            // The window's own value outranks the theme's. Win98's caption buttons are 16x14, 2px in from the top and
            // bottom of its 18px caption (ScanCaptionButtonsMargin), where the kit's 20x18 fill it edge to edge.
            if (flat)
            {
                Resources["CaptionButtonHeight"] = Win98CaptionButtonHeight;
                Resources["CaptionButtonWidth"] = Win98CaptionButtonWidth;
            }
            else
            {
                Resources["CaptionButtonHeight"] = h;
                Resources.Remove("CaptionButtonWidth");
            }
        }

        /// <summary>
        /// 98SE's push buttons draw their bevel on whole device pixels, so a button scaled to a fractional height (23px
        /// at 110% is 25.3) shows 25 rows while its text centers on 25.3, and Scan and Location read a row low. On 98SE the
        /// scan bar's buttons take the nearest whole height at the app size instead. Layout rounding works in the bar's own
        /// units, under its scale, and would round that height straight back to 23, so those buttons go without it there.
        /// The other themes have no bevel there and keep their 23px.
        /// </summary>
        private void SnapScanBarButtons()
        {
            bool flat = ThemeManager.Current == Theme.SE98;
            double scale = _appScale > 0 ? _appScale : 1;
            var labelled = new List<Control>();
            foreach (string name in new[] { "ScanBtn", "ScanMenuButton", "LocationButton" })
                if (_scanWorkspace?.FindName(name) is Control button)
                {
                    button.Height = flat ? Math.Round(ScanBarButtonHeight * scale) / scale : ScanBarButtonHeight;
                    if (flat && scale != 1) button.UseLayoutRounding = false;
                    else button.ClearValue(UseLayoutRoundingProperty);
                    labelled.Add(button);
                }
            // Keep Alive's Start and Stop sit in the same bar and stretch to its height, 22px on 98SE. Their bevel needs whole
            // device rows as the scan bar's does, or at 125% its bottom edge lands on half a row and smears, so on 98SE at a
            // fractional size CenterLabel trims the stretched height to whole rows once layout has made it.
            foreach (string name in new[] { "StartButton", "StopButton" })
                if (_watchWorkspace?.FindName(name) is Control button)
                {
                    button.ClearValue(HeightProperty);
                    button.ClearValue(VerticalAlignmentProperty);
                    if (flat && scale != 1) { button.UseLayoutRounding = false; _wholeRowHeights.Add(button); }
                    else { button.ClearValue(UseLayoutRoundingProperty); _wholeRowHeights.Remove(button); }
                    labelled.Add(button);
                }
            QueueCenterLabels(labelled);
            if (_scanWorkspace == null) return;
            // 98SE puts the filter at the scan bar's right end, so it takes the bar's 23px square. In the other themes it
            // stays the caption's 26px button.
            double filterHeight = flat ? Math.Round(ScanBarButtonHeight * scale) / scale : 26;
            if (_scanWorkspace.FindName("FilterToggleButton") is FrameworkElement filter)
            {
                filter.Height = filterHeight;
                filter.Width = filterHeight;
                filter.Margin = flat ? new Thickness(0) : new Thickness(0, 2, 6, 2);
                filter.VerticalAlignment = VerticalAlignment.Center;
            }
            if (_scanWorkspace.FindName("FilterBox") is FrameworkElement box)
            {
                box.Height = filterHeight;
                box.Margin = flat ? new Thickness(4, 0, 0, 0) : new Thickness(0, 2, 6, 2);
            }
            // On 98SE the filter's right edge lines up with the page's, as Win98 lines a dialog's buttons up with its tab
            // page, rather than standing on the frame, where its edge and the frame's read as one zebra stripe.
            double pageInset = flat && ScaleHost.TryFindResource("DevicesPaneMargin") is Thickness inset ? inset.Right : 0;
            TitleTools.Margin = flat ? new Thickness(0, 0, pageInset, 0) : new Thickness(0, 0, 6, 0);
        }

        // Controls/ScanWorkspace.xaml: the scan bar's buttons.
        private const double ScanBarButtonHeight = 23;

        /// <summary>
        /// A text label centered in a button's face sits low, because the font's line box carries its leading over the
        /// capitals, and at a fractional app size the line box lands on part of a device row and rounds either way. So the
        /// label is placed from the font's own metrics instead: its baseline goes on a whole device row, chosen so the
        /// capitals have as much face over them as under, or one row more under, never less (Steve 2026-11-29, told twice;
        /// TitleBarTabsTests.ScanBarCentered). Any padding only moves the label before this places it. It runs after each
        /// layout pass, since a new label, theme, app size or bar height all move the face, and the move is a render
        /// transform, which never starts another layout pass. The scan bar's arrow is placed the same way.
        /// </summary>
        private readonly HashSet<Control> _centeredLabels = new(), _wholeRowHeights = new();
        private readonly Dictionary<Control, string> _labelPlacedFor = new();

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

        private void CenterLabel(Control button)
        {
            if (Content is not Visual root || !button.IsVisible || !root.IsAncestorOf(button)) return;
            if (_wholeRowHeights.Contains(button) && double.IsNaN(button.Height) && button.ActualHeight > 0)
            {
                // The stretched height to whole device rows, held at the slot's top, which the bar keeps on a whole row.
                var place = button.TransformToVisual(root);
                double rows = (place.Transform(new Point(0, button.ActualHeight)).Y - place.Transform(new Point()).Y)
                    * (PresentationSource.FromVisual(root)?.CompositionTarget?.TransformToDevice.M22 ?? 1);
                button.VerticalAlignment = VerticalAlignment.Top;
                button.Height = button.ActualHeight * Math.Round(rows) / rows;
                return;
            }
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
                + $"{label.Text},{label.FontFamily},{label.FontSize},{label.FontWeight},{TextOptions.GetTextFormattingMode(label)}";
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
                if (!icon.IsVisible || string.IsNullOrEmpty(icon.Text)) continue;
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
            if (MeasuredInk(root, button, label, presenter, labelLine, Line, device, top, bottom) is not (int first, int last)) return;
            int spaceOver = first - (int)top, spaceUnder = (int)bottom - 1 - last;
            int move = (spaceOver + spaceUnder) / 2 - spaceOver;
            if (move != 0) shift.Y += move / k;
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
                if (!icon.IsVisible) continue;
                var span = icon.TransformToVisual(root).TransformBounds(new Rect(icon.RenderSize));
                for (int x = Math.Max(from, (int)Math.Floor(span.Left * device)); x < Math.Min(to, (int)Math.Ceiling(span.Right * device)); x++) skip[x] = false;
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

        private Panel? _toolbarCaptionParent, _filterCaptionParent;

        private void PlaceClassicToolbar(bool classic)
        {
            if (classic) ScaleHost.SetResourceReference(Panel.BackgroundProperty, "BackgroundBrush");
            else ScaleHost.ClearValue(Panel.BackgroundProperty);
            _toolbarCaptionParent ??= TitleToolbarHost.Parent as Panel;
            _filterCaptionParent ??= TitleTools.Parent as Panel;
            Move(TitleToolbarHost, _toolbarCaptionParent, first: false);
            Move(TitleTools, _filterCaptionParent, first: true);

            void Move(FrameworkElement control, Panel? captionParent, bool first)
            {
                Panel? destination = classic ? ScaleHost : captionParent;
                if (destination == null || ReferenceEquals(control.Parent, destination)) return;
                (control.Parent as Panel)?.Children.Remove(control);
                if (!classic && first) destination.Children.Insert(0, control);
                else destination.Children.Add(control);
                Grid.SetRow(control, 0);
                Grid.SetColumn(control, 0);
                Grid.SetColumnSpan(control, 2);
                control.HorizontalAlignment = classic && first ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
                // ScaleHost turns text to Ideal and layout rounding off at a fractional app size (AppScale.cs). In the
                // caption the bar keeps the window's Display text and rounding, which its buttons are centered for; under
                // ScaleHost's, Location sat 1.5px high at 125% and Scan and Location 1px low at 110% on 98SE. So the bar
                // keeps the window's text and rounding wherever it sits.
                if (classic)
                {
                    TextOptions.SetTextFormattingMode(control, TextOptions.GetTextFormattingMode(this));
                    TextOptions.SetTextRenderingMode(control, TextOptions.GetTextRenderingMode(this));
                    control.UseLayoutRounding = UseLayoutRounding;
                }
                else
                {
                    control.ClearValue(TextOptions.TextFormattingModeProperty);
                    control.ClearValue(TextOptions.TextRenderingModeProperty);
                    control.ClearValue(UseLayoutRoundingProperty);
                }
            }
            AlignScanRowToolbar();
        }

        /// <summary>
        /// The theme draws the pane as Win32's sunken edge (MainWindow.xaml, the four PaneBevel
        /// layers). With the view tabs joined to it, the pane is a Win98 tab control's PAGE, which
        /// is raised: white top and left, black right and foot with #808080 inside them. So on
        /// 98SE the same four layers are turned around here: the white layer takes the top and
        /// left, the black one the right and foot on the outside, the #808080 one the right and
        /// foot inside, and the #dfdfdf one draws nothing. The strip covers the page's edge on
        /// its own side with its join line (RetroTabs). Any other theme keeps its own values.
        /// </summary>
        private void RaisePageBevel(bool flat)
        {
            if (FindName("PaneBevelDark") is not System.Windows.Controls.Border dark
                || FindName("PaneBevelLight") is not System.Windows.Controls.Border light
                || FindName("PaneBevelDark2") is not System.Windows.Controls.Border dark2
                || FindName("PaneBevelLight2") is not System.Windows.Controls.Border light2) return;
            if (flat)
            {
                // Win98's page edge is two pixels a side: white then #dfdfdf on the top and left, #808080 then black on
                // the right and foot. The strip's page line (RetroTabs) lies on the pane's white top row. Layers paint
                // in this order: #808080, white, black, #dfdfdf, so the margins keep each from covering the next one's
                // corner, and the #dfdfdf ring covers the first column header's own white top.
                light.Margin = new Thickness(0);
                light.BorderThickness = new Thickness(1, 1, 0, 0);
                dark2.Margin = new Thickness(0);
                dark2.BorderThickness = new Thickness(0, 0, 1, 1);
                dark.Margin = new Thickness(1);
                dark.BorderThickness = new Thickness(0, 0, 1, 1);
                light2.Margin = new Thickness(1, 1, 2, 2);
                light2.BorderThickness = new Thickness(1, 1, 0, 0);
                return;
            }
            light.ClearValue(FrameworkElement.MarginProperty);
            light.SetResourceReference(System.Windows.Controls.Border.BorderThicknessProperty, "PaneBevelDarkThickness");
            dark.ClearValue(FrameworkElement.MarginProperty);
            dark.SetResourceReference(System.Windows.Controls.Border.BorderThicknessProperty, "PaneBevelLightThickness");
            dark2.SetResourceReference(FrameworkElement.MarginProperty, "PaneBevelInnerMargin");
            dark2.SetResourceReference(System.Windows.Controls.Border.BorderThicknessProperty, "PaneBevel2LightThickness");
            light2.SetResourceReference(FrameworkElement.MarginProperty, "PaneBevelInnerMargin");
            light2.SetResourceReference(System.Windows.Controls.Border.BorderThicknessProperty, "PaneBevel2DarkThickness");
        }

        private void UpdateCaptionGlyphs()
        {
            if (MaximizeGlyph == null) return;
            bool classic = ThemeManager.Current == Theme.SE98;
            bool restored = WindowState == WindowState.Maximized;
            MaximizeGlyph.Text = ((char)(restored ? 0xE923 : 0xE922)).ToString();
            foreach (var glyph in new UIElement[] { MinimizeGlyph, MaximizeGlyph, CloseGlyph })
                glyph.Visibility = classic ? Visibility.Collapsed : Visibility.Visible;
            ClassicMinimizeGlyph.Visibility = ClassicCloseGlyph.Visibility = classic ? Visibility.Visible : Visibility.Collapsed;
            ClassicMaximizeGlyph.Visibility = classic && !restored ? Visibility.Visible : Visibility.Collapsed;
            ClassicRestoreGlyph.Visibility = classic && restored ? Visibility.Visible : Visibility.Collapsed;
        }

        // KillerShell's accent pills: AccentDot borders (AccentSwatchCornerRadius) stretched down
        // the strip. They were ThemeSwatch buttons, whose template is an Ellipse, so stretching
        // them drew tall ovals instead of the family's pills.
        private void AccentStripDot_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is Border b && b.Tag is string name && Enum.TryParse<Accent>(name, out var accent))
            {
                ThemeManager.ApplyAccent(ThemeManager.Current, accent);
                UpdateThemeSwatchSelection();   // ring colors follow the accent
                RingAccentStrip();
                RefreshWorkspaceLocale();
            }
        }

        /// <summary>Ticks the row for the theme that is actually active. Called at startup and
        /// whenever the flyout opens, so a theme restored from settings shows as selected.</summary>
        private void UpdateThemeSwatchSelection()
        {
            if (FindName("ThemeRadios") is not Panel panel) return;
            string current = ThemeManager.Current.ToString();
            if (FindName("FilmGrainCheck") is CheckBox filmGrain)
            {
                filmGrain.IsChecked = FilmGrain.Enabled;
                filmGrain.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Loc("Str_Theme_FilmGrain"), "Alt+Shift+G");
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
                FindName("ThemePopup") is System.Windows.Controls.Primitives.Popup oldPopup &&
                FindName("ThemeMenuContent") is Grid content)
            {
                if (content.Parent is Panel parent) parent.Children.Remove(content);
                oldPopup.IsOpen = false;
                // The card's padding is zeroed below and the content carries the inset, so the
                // hover rows, the accent pills, the first row and Film Grain all sit 8px from the
                // card's outer edge: 1px border plus 15 less the row's -8 on the left, 5 plus the
                // pills' 2 on the right, 7 top and bottom. Same numbers as the kit's ThemePicker.
                content.Margin = new Thickness(15, 7, 5, 7);

                var itemStyle = new Style(typeof(MenuItem));
                var itemTemplate = new ControlTemplate(typeof(MenuItem));
                var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
                presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
                presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                itemTemplate.VisualTree = presenter;
                itemStyle.Setters.Add(new Setter(Control.TemplateProperty, itemTemplate));

                _themeContextMenu = new ContextMenu { ItemContainerStyle = itemStyle, Padding = new Thickness(0) };
                _themeContextMenu.Items.Add(content);
                _themeContextMenu.PreviewMouseWheel += Menu_ForwardWheelToGrid;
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
            [(Accent.Red, "#931A1A"), (Accent.Orange, "#C7710F"), (Accent.Yellow, "#EAD900"), (Accent.Green, "#1B5E20"),
             (Accent.Teal, "#0D827E"), (Accent.Blue, "#18608E"), (Accent.Purple, "#5A1690"), (Accent.Magenta, "#A60070")];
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

        private static (Accent Accent, string Hex)[] StripColorsFor(Theme family) => family switch
        {
            Theme.Light => LightStripColors,
            Theme.Black => BlackStripColors,
            Theme.SE98 => SE98StripColors,
            Theme.TrashPolka => TrashPolkaStripColors,
            _ => DarkStripColors,
        };

        private Theme _stripFamily = Theme.Dark;
        private bool _stripOpen;
        // 7 gap from the divider, the 26px pill, its 2px right margin: no slack, so the pill's
        // right edge lands 8px inside the card (the content's 5 plus the 1px border).
        private const double AccentStripWidth = 35;
        private const double AccentStripSlideMs = 180;
        private Border[] StripDots =>
            [AccentStripDot0, AccentStripDot1, AccentStripDot2, AccentStripDot3, AccentStripDot4, AccentStripDot5, AccentStripDot6, AccentStripDot7];

        // Each pill shows its accent the way a selection does: the palette's own SelectionBg
        // gradient, read from that accent's theme file. 98SE keeps its flat Win98 swatches.
        private static readonly Dictionary<(Theme, Accent), Brush> AccentStripBrushes = [];

        private static Brush AccentStripBrush(Theme family, Accent accent, string flatHex)
        {
            if (AccentStripBrushes.TryGetValue((family, accent), out var cached)) return cached;
            Brush brush;
            if (family == Theme.SE98)
                brush = (Brush)new BrushConverter().ConvertFromString(flatHex)!;
            else
            {
                // The accent a family bakes into its base palette has no overlay of its own.
                string path = accent.ToString() == ThemeAccentRules.BakedAccent(family.ToString())
                    ? $"Themes/{family}.xaml"
                    : $"Themes/Accents/{family}/{accent}.xaml";
                var palette = new ResourceDictionary
                {
                    Source = new Uri($"/KillerScan;component/{path}", UriKind.Relative)
                };
                brush = ((Brush)palette["SelectionBg"]).CloneCurrentValue();
            }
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
            foreach (var dot in StripDots)
            {
                dot.RenderTransformOrigin = new Point(0.5, 0.5);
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
                bool pop = dot.IsMouseOver && _stripFamily != Theme.SE98;
                if (dot.RenderTransform is ScaleTransform scale)
                {
                    scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                        new DoubleAnimation(pop ? 1.06 : 1, TimeSpan.FromMilliseconds(100)));
                    scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                        new DoubleAnimation(pop ? 1.03 : 1, TimeSpan.FromMilliseconds(100)));
                }
                dot.Effect = pop
                    ? new System.Windows.Media.Effects.DropShadowEffect
                    { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1, Opacity = 0.25 }
                    : null;
            }
        }

        private void UpdateAccentStrip(bool animate)
        {
            var current = ThemeManager.Current;
            bool show = ThemeManager.SupportsAccents(current);
            if (show)
            {
                if (animate && _stripOpen && _stripFamily != current)
                {
                    var target = current;
                    var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(90));
                    fadeOut.Completed += (_, _) =>
                    {
                        PopulateAccentStrip(target);
                        AccentStrip.BeginAnimation(OpacityProperty,
                            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(90)));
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
                TimeSpan.FromMilliseconds(AccentStripSlideMs))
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
            LangButton_Click(sender, e);
        }

        private void LangButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.ContextMenu != null)
            {
                BuildLanguageMenu(b.ContextMenu);
                FlyoutPlacement.Attach(b.ContextMenu, null);   // large: always the corner
                b.ContextMenu.IsOpen = true;
                Anim.FadeIn(b.ContextMenu);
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
            (Services.Locale.PlPL, "Polski",      "pl-PL"),
            (Services.Locale.PtBR, "Português (Brasil)",    "pt-BR"),
            (Services.Locale.RuRU, "Русский",    "ru-RU"),
            (Services.Locale.SlSI, "Slovenščina", "sl-SI"),
            (Services.Locale.SvSE, "Svenska",    "sv-SE"),
            (Services.Locale.TrTR, "Türkçe",     "tr-TR"),
            (Services.Locale.UkUA, "Українська", "uk-UA"),
            (Services.Locale.UrPK, "اردو",       "ur-PK"),
            (Services.Locale.ViVN, "Tiếng Việt", "vi-VN"),
            (Services.Locale.ZhCN, "中文 (简体)", "zh-CN"),
            (Services.Locale.ZhTW, "中文 (繁體)", "zh-TW"),
        ];

        // Family standard (KillerPDF is the reference): ThemeRadio rows in a bare panel, autonym
        // on the left, the plain locale code right-aligned in MutedTextBrush - no parentheses, no
        // menu checkmark. Hosted through the same pass-through MenuItem container the theme
        // flyout uses, so the radios render as rows instead of menu entries.
        private void BuildLanguageMenu(ContextMenu menu)
        {
            menu.Items.Clear();
            menu.Padding = new Thickness(0);   // the columns' margin is the whole 8px edge, as in the theme menu

            // KillerUI's language menu: each hover row sits 8px from the card's outer edge, and the
            // divider sits 8px from the hover boxes on both sides.
            var columns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(15, 7, 5, 7) };
            // 226 = the old 200 plus the 18px flag and its 8px gap, so long names keep their room.
            var left = new StackPanel { Width = 226 };
            var right = new StackPanel { Width = 226 };
            var divider = new Border
            {
                Width = 1,
                Margin = new Thickness(6, 8, 16, 8),
                Opacity = 0.18,
                IsHitTestVisible = false,
                OpacityMask = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
                    GradientStops =
                    {
                        new GradientStop(Colors.Transparent, 0),
                        new GradientStop(Colors.Black, 0.15),
                        new GradientStop(Colors.Black, 0.85),
                        new GradientStop(Colors.Transparent, 1),
                    },
                },
            };
            divider.SetResourceReference(Border.BackgroundProperty, "TextBrush");
            columns.Children.Add(left);
            columns.Children.Add(divider);
            columns.Children.Add(right);
            // The rows take the language lists' spacing in place of the flyout rows' (on 98SE those are
            // packed menu rows). Horizontal padding stays the radio row's.
            var radioPad = (Thickness)Application.Current.FindResource("ThemeRadioPadding");
            var rowPad = (Thickness)Application.Current.FindResource("LanguageRowPadding");
            columns.Resources["ThemeRadioMargin"] = (Thickness)Application.Current.FindResource("LanguageRowMargin");
            columns.Resources["ThemeRadioPadding"] = new Thickness(radioPad.Left, rowPad.Top, radioPad.Right, rowPad.Bottom);
            // Only the languages this app builds in, so no row leaves it on English (ShippedLanguages.cs).
            var shipped = Array.FindAll(Languages, l => Services.ShippedLanguages.Ships(Services.LocaleManager.FileFor(l.Loc)));
            int half = (shipped.Length + 1) / 2;
            int index = 0;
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
                codeBlock.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                Grid.SetColumn(codeBlock, 2);
                grid.Children.Add(flag);
                grid.Children.Add(nameBlock);
                grid.Children.Add(codeBlock);

                var radio = new RadioButton
                {
                    GroupName = "LangGroup",
                    Content = grid,
                    Tag = loc.ToString(),
                    Style = TryFindResource("ThemeRadio") as Style,
                    IsChecked = loc == current,
                };
                // Subscribed after IsChecked is set, so building the menu never fires a locale apply.
                radio.Checked += Lang_Checked;
                (index++ < half ? left : right).Children.Add(radio);
            }
            // The rows' 8px gap is for between rows; under the last one it would double the bottom edge.
            foreach (var column in new[] { left, right })
                if (column.Children.Count > 0 && column.Children[column.Children.Count - 1] is FrameworkElement last)
                    last.Margin = new Thickness(last.Margin.Left, last.Margin.Top, last.Margin.Right, 0);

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
                // direction and corner. Reopen it on the rail's new side, still open, once this click is done.
                if (Services.LayoutDirection.Current != before && LangButton.ContextMenu is { IsOpen: true } menu)
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
                    {
                        if (!menu.IsOpen) return;   // closed meanwhile (Esc, a click away): leave it closed
                        menu.IsOpen = false;
                        BuildLanguageMenu(menu);
                        FlyoutPlacement.Attach(menu, null);
                        menu.IsOpen = true;
                        // Keyboard users keep their place on the language they just picked.
                        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
                            FindDescendant<RadioButton>(menu, r => r.IsChecked == true)?.Focus());
                    });
            }
        }

        private static T? FindDescendant<T>(DependencyObject root, Func<T, bool> match) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T hit && match(hit)) return hit;
                if (FindDescendant(child, match) is T deeper) return deeper;
            }
            return null;
        }

        /// <summary>Look up a localized string; falls back to the key name if missing.</summary>
        private string Loc(string key) => Application.Current.TryFindResource(key) as string ?? key;


        // The theme flyout and context menus take mouse capture while open (StaysOpen=False),
        // which otherwise swallows the wheel. If the cursor is over the device table, forward the
        // wheel to its scroll viewer so the list still scrolls without closing the menu first.
        private void Menu_ForwardWheelToGrid(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled) return;
            if (ActiveScan?.FindName("ResultsGrid") is not DataGrid grid) return;

            var pos = Mouse.GetPosition(grid);
            if (pos.X < 0 || pos.Y < 0 || pos.X > grid.ActualWidth || pos.Y > grid.ActualHeight) return;

            if (FindDescendant<ScrollViewer>(grid) is not ScrollViewer sv) return;
            if (sv.CanContentScroll)
                sv.ScrollToVerticalOffset(sv.VerticalOffset + (e.Delta > 0 ? -3 : 3));   // row units
            else
                sv.ScrollToVerticalOffset(sv.VerticalOffset - e.Delta);                   // pixel units
            e.Handled = true;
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
