using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillerFamily.Windowing
{
    /// <summary>
    /// The one way a title bar grows with the app size: the icon, the name, everything that rides in the bar and the window's
    /// buttons, as one piece, in every theme. At 100% nothing is touched. In 98SE the buttons fill the bar at every size
    /// (TitleTabs.ClassicButton). Footer does the same for the footer.
    /// <para>It also gives the app's name its room: the bar is Above and Below taller than the theme's TitleBarHeight, and what is in
    /// it stands Above lower. The window's buttons fill the whole bar. Tabs are made for the height Grow returns. Beside the parts they end on the page,
    /// and among them they have to reach down by the parts' own Margin.Bottom, divided by the bar's scale.
    /// 98SE and contrast themes have a plain title and keep their height. The cards that take TitleBarHeight are as they were.</para>
    /// <para>98SE's icon fills the bar: its drawing has 2 over and under it, and 1 in a bar lower than 24. The name is as large as
    /// the bar allows. The app's icon takes TitleIconSize and TitleIconMargin (or MainTitleIconSize and MainTitleIconMargin), the
    /// name PlainTitleSize, and the row they are in TitleLogoMargin. Symbols of the font on tabs and buttons in the bar take
    /// CaptionSymbolSize.</para>
    /// </summary>
    /// <remarks>
    /// Call Grow when the app size, the theme or the display's scale changes, once the window is loaded, when what is in
    /// the bar changes its height, and when a contrast theme goes on or off, which changes the height too
    /// (HighContrastResources.SystemColorsRefreshed):
    ///   double bar = TitleBarSize.Grow(TitleBarParts, tall, _appScale, classic);
    /// Then give the bar's row that height, and take it for WindowChrome's CaptionHeight, which counts from the window's own
    /// frame. The parts are laid out in the bar's own units: divide a width on the screen by TitleTabs.BarScale to compare the two.
    /// A bar whose parts sit in several grids passes the others too. Nothing that Grow scales may have a LayoutTransform or a
    /// Margin of its own or stand inside something the app scales. The panel with the window's buttons takes CaptionButtonsMargin.
    /// The footer goes the same way, at the same moments:
    ///   FooterRow.Height = new GridLength(TitleBarSize.Footer(24, _appScale, FooterParts, FooterGrip));
    /// with every text, link, button and line of the footer in FooterParts and the resize grip in a grid over it. The footer's
    /// ground, its grain and the card's shadow stay outside. Whatever is kept clear of the footer follows the height too.
    /// </remarks>
    public static class TitleBarSize
    {
        private const string Bar = "TitleBarHeight", ButtonHeight = "CaptionButtonHeight", ButtonWidth = "CaptionButtonWidth",
            SideWidth = "TitleSideWidth",   // the button beside the open file's name, as wide as a caption button in 98SE
            ButtonsMargin = "CaptionButtonsMargin", NameSize = "PlainTitleSize", LogoMargin = "TitleLogoMargin", InCaption = "InCaption";
        // KillerNotes and KillerSetup have names of their own for the title bar's icon, and all of them for its margin.
        private static readonly string[] IconSizes = ["TitleIconSize", "MainTitleIconSize"], IconMargins = ["TitleIconMargin", "MainTitleIconMargin"];

        /// <summary>98SE: the blue over and under the icon's drawing, and how large the name is, in a caption this tall.</summary>
        private static (double Free, double Name) ClassicTitle(double bar) => (bar < 24 ? 1 : 2, bar < 21 ? 11 : bar < 24 ? 12 : 14);

        /// <summary>The room over the app's name and under it, added to the theme's height at 100%.</summary>
        public const double Above = 1, Below = 4;

        /// <param name="parts">The grid with everything that is in the bar.</param>
        /// <param name="tall">The bar's height at 100%: the theme's TitleBarHeight, or in 98SE the height its tabs need (TitleTabs.ClassicBar).</param>
        /// <param name="others">More grids with parts of the bar, where one can't hold them all.</param>
        /// <returns>The bar's height in the window, a whole number of pixels off 100%.</returns>
        public static double Grow(Grid parts, double tall, double appSize, bool classic, params Grid[] others)
        {
            double scale = TitleTabs.BarScale(appSize, classic), display = VisualTreeHelper.GetDpi(parts).DpiScaleY;
            bool room = !classic && !SystemParameters.HighContrast;
            // 98SE's tabs are a whole number of units tall, so its bar never loses part of one.
            double Whole(double units) => scale == 1 ? units : (classic ? Math.Ceiling(units * scale * display - 0.01) : Math.Round(units * scale * display)) / display;
            double height = Whole(room ? Above + tall + Below : tall);
            // Whole pixels over the parts at every size, and the rest of the bar under them.
            double above = room ? Math.Max(1, Math.Round(Above * scale * display)) / display : 0, below = room ? height - above - Whole(tall) : 0;
            Fit(parts, height / scale, scale, display, classic, above, below);
            foreach (var other in others) Fit(other, height / scale, scale, display, classic, above, below);
            return height;
        }

        /// <summary>Grows the footer with the app size: its texts, links, dividers, sunken cells and grip, in every theme.</summary>
        /// <param name="tall">The footer's height at 100%, the theme's FooterHeight.</param>
        /// <param name="parts">The grids with everything that is in the footer.</param>
        /// <returns>The footer's height in the window, a whole number of pixels off 100%.</returns>
        public static double Footer(double tall, double appSize, params Grid[] parts)
        {
            double scale = TitleTabs.BarScale(appSize, false), display = parts.Length > 0 ? VisualTreeHelper.GetDpi(parts[0]).DpiScaleY : 1;
            foreach (var grid in parts) Scale(grid, scale);
            return scale == 1 ? tall : Math.Round(tall * scale * display) / display;
        }

        private static void Scale(Grid parts, double scale)
        {
            if ((parts.LayoutTransform is ScaleTransform now ? now.ScaleX : 1) != scale)
            {
                parts.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);
                // Rounding counts in the bar's own units, which aren't pixels off 100%, and letters are smooth there, as in the page.
                if (scale == 1)
                {
                    parts.ClearValue(FrameworkElement.UseLayoutRoundingProperty);
                    parts.ClearValue(TextOptions.TextFormattingModeProperty);
                }
                else
                {
                    parts.UseLayoutRounding = false;
                    TextOptions.SetTextFormattingMode(parts, TextFormattingMode.Ideal);
                }
#if !(NET48 || WINDOWS)
                // Avalonia measures nothing again when rounding goes or comes back. A name laid out at another app size kept its
                // fraction of a pixel at 100%, and moved everything beside it off the pixels.
                foreach (var part in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(parts)) (part as Avalonia.Layout.Layoutable)?.InvalidateMeasure();
#endif
            }
        }

        private static void Fit(Grid parts, double bar, double scale, double display, bool classic, double above, double below)
        {
            Scale(parts, scale);
            // The sizes are the bar's own, so the close buttons of the cards over the page keep the theme's.
            var own = parts.Resources;
            if (own[InCaption] is not true) own[InCaption] = true;   // for AppMark and AppIcon
            if (!classic)
            {
                foreach (string key in new[] { ButtonWidth, SideWidth, NameSize, LogoMargin }) own.Remove(key);
                foreach (string key in IconSizes) own.Remove(key);
                foreach (string key in IconMargins) own.Remove(key);
                if (above > 0)
                {
                    var room = new Thickness(0, above, 0, below);
                    if (parts.Margin != room) parts.Margin = room;
                    // The buttons reach back over the room, up to the bar's own edges.
                    Set(Bar, bar);
                    Set(ButtonHeight, bar);
                    var back = new Thickness(0, -above / scale, 0, -below / scale);
                    if (!(own[ButtonsMargin] is Thickness was && was == back)) own[ButtonsMargin] = back;
                    return;
                }
                foreach (string key in new[] { Bar, ButtonHeight }) own.Remove(key);
            }
            if (own.Contains(ButtonsMargin))
            {
                own.Remove(ButtonsMargin);
                parts.ClearValue(FrameworkElement.MarginProperty);
            }
            if (!classic) return;
            var (width, height) = TitleTabs.ClassicButton(bar, scale * display);
            Set(Bar, bar);
            Set(ButtonHeight, height);
            Set(ButtonWidth, width);
            Set(SideWidth, width);
            // The icon's drawing in whole pixels, with as many over it as under it (AppIcon.cs leaves its file's clear room away).
            var (free, name) = ClassicTitle(bar);
            double pixels = scale * display, edge = Math.Max(1, Math.Floor(free * pixels + 0.5));
            double icon = Math.Max(1, Math.Round(bar * pixels) - 2 * edge) / pixels;   // rounded as the layout rounds the bar
            foreach (string key in IconSizes) Set(key, icon);
            foreach (string key in IconMargins) Around(key, new Thickness(0, 0, 4, 0));
            Around(LogoMargin, new Thickness(edge / pixels, 0, 0, 0));
            Set(NameSize, name);

            void Set(string key, double value)
            {
                if (!(own[key] is double was && was == value)) own[key] = value;
            }
            void Around(string key, Thickness value)
            {
                if (!(own[key] is Thickness was && was == value)) own[key] = value;
            }
        }
    }
}
