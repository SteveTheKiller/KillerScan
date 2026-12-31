using System;
using System.Windows.Media;

namespace KillerScan.Services
{
    /// <summary>WCAG contrast arithmetic for theme colors that are derived rather than stated.</summary>
    internal static class ColorContrast
    {
        /// <summary>The color moved toward white or black, whichever the background calls for,
        /// by the smallest step that reads at <paramref name="ratio"/> on <paramref name="background"/>.</summary>
        internal static Color ReadableOn(Color color, Color background, double ratio)
        {
            if (Contrast(color, background) >= ratio) return color;
            Color toward = Luminance(background) < 0.5 ? Colors.White : Colors.Black;
            for (double t = 0.05; t < 1; t += 0.05)
            {
                Color c = Mix(color, toward, t);
                if (Contrast(c, background) >= ratio) return c;
            }
            Color other = toward == Colors.White ? Colors.Black : Colors.White;
            return Contrast(toward, background) >= Contrast(other, background) ? toward : other;
        }

        /// <summary>
        /// Text for the options that sit on the menu hover fill without being picked, such as a card segment's other
        /// choices. The accent marks only the picked option, so this is the plain menu text color, moved only as far
        /// as the fill needs to read at 4.5:1. A theme with a solid caption-style highlight (98SE) takes its own
        /// highlight text, as its hovered menu rows do.
        /// </summary>
        internal static Brush MenuTrackText(System.Windows.ResourceDictionary theme)
        {
            if (theme.Contains("UseDialogCaption") && theme["UseDialogCaption"] is true
                || theme["MenuTextBrush"] is not SolidColorBrush text
                || theme["MenuHoverBrush"] is not SolidColorBrush fill)
                return theme["ComboHighlightTextBrush"] as Brush ?? Brushes.White;
            var brush = new SolidColorBrush(ReadableOn(text.Color, fill.Color, 4.5));
            brush.Freeze();
            return brush;
        }

        // Everything a gray button stands on: the window and the dialogs, the bars, cards, panes, flyouts
        // and menus, About's panel and the file picker. The ones a theme leaves out follow one of these.
        private static readonly string[] ButtonSurfaces =
        {
            "BackgroundBrush", "TitleBarBrush", "FooterBackgroundBrush", "SurfaceBrush", "PaneBrush", "ContentPaneBrush",
            "MenuBackgroundBrush", "AboutPanelBrush", "FileDialogPaneBrush",
        };

        /// <summary>A gray button's fill: the pane color made lighter than the lightest of those surfaces by the 8 steps
        /// KillerUI's tests/ButtonFill asks for. A gradient counts with its lightest stop.</summary>
        internal static Brush ButtonFace(System.Windows.ResourceDictionary theme)
        {
            if (theme["PaneBrush"] is not SolidColorBrush pane) return Brushes.Transparent;
            double lightest = 0;
            foreach (string key in ButtonSurfaces)
            {
                object? surface = theme.Contains(key) ? theme[key] : null;
                if (surface is SolidColorBrush solid && solid.Color.A == 255)
                    lightest = Math.Max(lightest, Lightness(solid.Color));
                else if (surface is GradientBrush gradient)
                    foreach (GradientStop stop in gradient.GradientStops)
                        lightest = Math.Max(lightest, Lightness(stop.Color));
            }
            var fill = new SolidColorBrush(Lighter(pane.Color, lightest + 8));
            fill.Freeze();
            return fill;
        }

        /// <summary>A gray button's hovered fill: the theme's own hover, made lighter where a dark theme's would not be
        /// lighter than the button itself, and never so light that the words on it can't be read.</summary>
        internal static object? ButtonHover(System.Windows.ResourceDictionary theme, string source)
        {
            object? hover = theme.Contains(source) ? theme[source] : null;
            if (hover is not SolidColorBrush wash || theme["ChipFaceBrush"] is not SolidColorBrush face
                || theme["TextBrush"] is not SolidColorBrush text) return hover;
            double rest = Lightness(face.Color);
            if (rest > 50 || Lightness(wash.Color) >= rest + HoverSteps) return hover;
            for (double more = HoverSteps; more > 0; more -= 0.1)
            {
                var fill = new SolidColorBrush(Lighter(wash.Color, rest + more));
                fill.Freeze();
                if (Contrast(text.Color, fill.Color) >= 4.5) return fill;
            }
            return face;
        }

        // How far a hovered fill is from the one at rest. KillerUI's tests/ButtonHover asks for 6.
        private const double HoverSteps = 6.2;

        /// <summary>The hovered fill of a button without a face of its own, on a toolbar or a title bar: the theme's own
        /// hover, or the gray button's face where that hover can't be told from what the button lies on.</summary>
        internal static object? ToolHover(System.Windows.ResourceDictionary theme)
        {
            object? hover = theme.Contains("SurfaceHoverBrush") ? theme["SurfaceHoverBrush"] : null;
            if (hover is not SolidColorBrush wash) return hover;
            double own = Lightness(wash.Color);
            foreach (string key in new[] { "BackgroundBrush", "TitleBarBrush", "FooterBackgroundBrush", "SurfaceBrush", "PaneBrush", "ContentPaneBrush", "MenuBackgroundBrush" })
            {
                object? surface = theme.Contains(key) ? theme[key] : null;
                if (surface is SolidColorBrush solid && solid.Color.A == 255 && Math.Abs(own - Lightness(solid.Color)) < HoverSteps)
                    return theme["ChipFaceBrush"];
                if (surface is GradientBrush gradient)
                    foreach (GradientStop stop in gradient.GradientStops)
                        if (Math.Abs(own - Lightness(stop.Color)) < HoverSteps) return theme["ChipFaceBrush"];
            }
            return hover;
        }

        internal static Color[] ColorsOf(object? brush) => brush switch
        {
            SolidColorBrush solid => new[] { solid.Color },
            GradientBrush gradient => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(gradient.GradientStops, stop => stop.Color)),
            _ => new Color[0],
        };

        /// <summary>The words on a toggle that is on: the accent's own text color, moved only as far as it takes to read
        /// on the middle of the accent fill.</summary>
        internal static Brush ToggleOnText(System.Windows.ResourceDictionary theme)
        {
            Color[] fills = ColorsOf(theme["PrimaryFillBrush"]);
            if (theme["OnPrimaryBrush"] is not SolidColorBrush text || fills.Length == 0) return Brushes.White;
            return Frozen(ReadableOn(text.Color, Mix(fills[0], fills[fills.Length - 1], 0.5), 4.5));
        }

        /// <summary>What lies over an accent fill while its button is hovered: as little white as shows, or black where the
        /// accent is too light for white to show or white would make the words hard to read.</summary>
        internal static Brush AccentHoverTint(System.Windows.ResourceDictionary theme, string fillKey, string textKey) => AccentHoverTint(theme, fillKey, textKey, HoverSteps);

        /// <summary>The same with a step of one's own. With <paramref name="middle"/> the words only have to read on the middle of a
        /// gradient, where they stand, so a deep fill gets lighter under the pointer instead of darker.</summary>
        internal static Brush AccentHoverTint(System.Windows.ResourceDictionary theme, string fillKey, string textKey, double steps, bool middle = false)
        {
            Color[] fills = ColorsOf(theme[fillKey]);
            Color text = (theme[textKey] as SolidColorBrush)?.Color ?? Colors.White, under = Middle(theme[fillKey]);
            Color best = Colors.White;
            double most = 0;
            foreach (Color tint in new[] { Colors.White, Colors.Black })
                for (double part = 0.18; part <= 0.5; part += 0.01)
                {
                    double shown = double.MaxValue;
                    bool readable = true;
                    foreach (Color fill in fills)
                    {
                        Color lit = Mix(fill, tint, part);
                        shown = Math.Min(shown, Math.Abs(Lightness(lit) - Lightness(fill)));
                        readable &= middle ? Contrast(text, Mix(under, tint, part)) >= Math.Min(4.5, Contrast(text, under)) : Contrast(text, lit) >= Math.Min(4.5, Contrast(text, fill));
                    }
                    if (!readable) break;
                    if (shown > most) { most = shown; best = Color.FromArgb((byte)Math.Round(part * 255), tint.R, tint.G, tint.B); }
                    if (shown >= steps) return Frozen(best);
                }
            return Frozen(most > 0 ? best : Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));
        }

        /// <summary>What lies over a fill while its button is pressed: black, or white where black can't do it, as little as it
        /// takes to be <paramref name="steps"/> from the fill at rest and from the fill under the pointer.</summary>
        internal static Brush PressTint(System.Windows.ResourceDictionary theme, string fillKey, string textKey, object? hover, double steps)
        {
            Color[] fills = ColorsOf(theme[fillKey]);
            Color text = (theme[textKey] as SolidColorBrush)?.Color ?? Colors.White;
            Color over = (hover as SolidColorBrush)?.Color ?? Colors.Transparent, best = Color.FromArgb(0x38, 0, 0, 0);
            double most = 0;
            foreach (Color tint in new[] { Colors.Black, Colors.White })
                for (double part = 0.1; part <= 0.6; part += 0.01)
                {
                    double told = double.MaxValue;
                    bool readable = true;
                    foreach (Color fill in fills)
                    {
                        double down = Lightness(Mix(fill, tint, part));
                        told = Math.Min(told, Math.Min(Math.Abs(down - Lightness(fill)), Math.Abs(down - Lightness(Mix(fill, Color.FromRgb(over.R, over.G, over.B), over.A / 255.0)))));
                        readable &= Contrast(text, Mix(fill, tint, part)) >= Math.Min(4.5, Contrast(text, fill));
                    }
                    if (!readable) break;
                    if (told > most) { most = told; best = Color.FromArgb((byte)Math.Round(part * 255), tint.R, tint.G, tint.B); }
                    if (told >= steps) return Frozen(best);
                }
            return Frozen(best);
        }

        /// <summary>A fill that is told at a glance from everything it can lie on: the one given where it is <paramref name="steps"/>
        /// lighter than the lightest of them already, else the same color made lighter as far as that takes. In a light theme it
        /// is darker than the darkest. Words in <paramref name="text"/> can be read on it, at the cost of some of the steps.</summary>
        internal static Color Stepped(Color fill, Color[] surfaces, double steps, Color text)
        {
            double least = double.MaxValue, most = 0;
            foreach (Color surface in surfaces)
            {
                double light = Lightness(surface);
                least = Math.Min(least, light);
                most = Math.Max(most, light);
            }
            bool pale = least > 50;
            double own = Lightness(fill);
            if ((pale ? own <= least - steps : own >= most + steps) && Contrast(text, fill) >= 4.5) return fill;
            Color found = fill;
            for (double by = steps; by >= 2; by -= 0.25)
            {
                found = pale ? Darker(fill, least - by) : Lighter(fill, most + by);
                if (Contrast(text, found) >= 4.5) return found;
            }
            return found;
        }

        /// <summary>The color with the lightness asked for, darker or lighter, in its own hue.</summary>
        internal static Color At(Color color, double lightness) => Lightness(color) > lightness ? Darker(color, lightness) : Lighter(color, lightness);

        /// <summary>The color with the lightness asked for, or the nearest one to it that is told from each of these colors by the
        /// steps given with it and carries words in <paramref name="text"/>. One of another hue is told from it as it is. Where
        /// nothing does all of that, it is the one that comes closest. An icon needs a contrast of 3 where a word needs 4.5.
        /// The color is never darker than <paramref name="least"/> or lighter than <paramref name="limit"/>.</summary>
        internal static Color Clear(Color color, double lightness, Color text, (Color From, double Steps)[] others, double ratio = 4.5, double least = 0, double limit = 100)
        {
            Color best = At(color, lightness);
            double most = -1;
            for (double off = 0; off <= 60; off += 0.5)
                foreach (double light in off == 0 ? new[] { lightness } : new[] { lightness - off, lightness + off })
                {
                    if (light < least || light > limit) continue;
                    Color c = At(color, light);
                    if (Contrast(text, c) < ratio) continue;
                    double told = 1;
                    foreach (var (from, steps) in others)
                        if (Apart(c, from) < 22) told = Math.Min(told, Math.Abs(Lightness(c) - Lightness(from)) / steps);
                    if (told > most) { most = told; best = c; }
                    if (told >= 1) return best;
                }
            return best;
        }

        /// <summary>The red given, or the nearest one to it that has a contrast of 3 with each of these surfaces and carries a white
        /// mark at 3. A brighter one is a stronger red before it is a paler one. Where no red does both, the one that shows best on the
        /// surfaces and still carries the mark.</summary>
        internal static Color CloseRed(Color red, Color[] surfaces)
        {
            double full = 255.0 / Math.Max(red.R, Math.Max(red.G, red.B)), most = 0;
            Color best = red;
            for (double off = 0; off <= 1; off += 0.02)
                foreach (bool up in new[] { false, true })
                {
                    double by = up ? 1 + off : 1 - off / 2, strong = Math.Min(by, full);
                    Color c = Color.FromRgb((byte)Math.Round(red.R * strong), (byte)Math.Round(red.G * strong), (byte)Math.Round(red.B * strong));
                    if (by > full) c = Mix(c, Colors.White, by - full);
                    if (Contrast(Colors.White, c) < 3) continue;
                    double told = double.MaxValue;
                    foreach (Color surface in surfaces) told = Math.Min(told, Contrast(c, surface));
                    if (told >= 3) return c;
                    if (told > most) { most = told; best = c; }
                }
            return best;
        }

        /// <summary>A fill's color halfway down.</summary>
        internal static Color Middle(object? brush)
        {
            Color[] stops = ColorsOf(brush);
            return stops.Length == 0 ? Colors.Transparent : Mix(stops[0], stops[stops.Length - 1], 0.5);
        }

        // How different two colors look, in CIE Lab.
        internal static double Apart(Color a, Color b)
        {
            static double[] Lab(Color color)
            {
                static double Line(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
                static double Root(double v) => v > 216.0 / 24389 ? Math.Pow(v, 1.0 / 3) : (24389.0 / 27 * v + 16) / 116;
                double r = Line(color.R), g = Line(color.G), b = Line(color.B), y = Root(0.2126 * r + 0.7152 * g + 0.0722 * b);
                return new[] { 116 * y - 16, 500 * (Root((0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.9505) - y), 200 * (y - Root((0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.089)) };
            }
            double[] one = Lab(a), other = Lab(b);
            return Math.Sqrt(Math.Pow(one[0] - other[0], 2) + Math.Pow(one[1] - other[1], 2) + Math.Pow(one[2] - other[2], 2));
        }

        private static Color Darker(Color color, double lightness)
        {
            for (double by = 1; by > 0; by -= 0.005)
            {
                Color c = Mix(Colors.Black, color, by);
                if (Lightness(c) <= lightness) return c;
            }
            return Colors.Black;
        }

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        internal static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        internal static double Luminance(Color c)
        {
            static double Channel(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        /// <summary>CIE L*, how light a color looks: 0 is black and 100 is white.</summary>
        internal static double Lightness(Color c)
        {
            double y = Luminance(c);
            return y > 216.0 / 24389 ? 116 * Math.Pow(y, 1.0 / 3) - 16 : y * 24389 / 27;
        }

        /// <summary>The color brightened only as far as it takes to be <paramref name="lightness"/> light. It keeps its hue
        /// for as long as it can, and only then goes toward white.</summary>
        internal static Color Lighter(Color color, double lightness)
        {
            int strongest = Math.Max(color.R, Math.Max(color.G, color.B));
            for (double by = 1; strongest > 0 && strongest * by <= 255; by += 0.005)
            {
                Color c = Color.FromRgb((byte)Math.Round(color.R * by), (byte)Math.Round(color.G * by), (byte)Math.Round(color.B * by));
                if (Lightness(c) >= lightness) return c;
            }
            for (int step = 0; step < 255; step++)
            {
                Color c = Mix(color, Colors.White, step / 255.0);
                if (Lightness(c) >= lightness) return c;
            }
            return Colors.White;
        }

        internal static Color Mix(Color a, Color b, double t) => Color.FromArgb(255,
            (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));
    }
}
