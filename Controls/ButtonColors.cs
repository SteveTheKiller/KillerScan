#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan.Services;

namespace KillerFamily.Theming;

/// <summary>A theme that names a MarkerBrush, which only Light does, writes its accents in highlighter ink: fills are the flat
/// ink with dark words and never get darker. Every other theme only gets the keys the styles ask for.</summary>
internal static class InkTheme
{
    /// <summary>Run on a theme once its accent and its button brushes are in place.</summary>
    internal static void Finish(ResourceDictionary theme)
    {
        void Give(string key, object? value) { if (!theme.Contains(key)) theme[key] = value; }
        Give("AccentFillBrush", theme["PrimaryBrush"]);        // a flat accent fill; the ink on Light
        Give("OutlineFillBrush", theme[theme["MarkerBrush"] is SolidColorBrush ? "MarkerBrush" : "OutlineBtnBrush"]);   // a fill in the outline's own color
        Give("AccentPressTintBrush", new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0)));
        bool ink = theme["MarkerBrush"] is SolidColorBrush;
        // Trash Polka's buttons show its artwork inside a thin line. Exposure has artwork too, and solid buttons.
        theme["OutlinedButtons"] = theme["ThemeMotif"] is true && theme["FilmMotif"] is not true;
        // The strokes behind headings. A theme can have those without writing its accents in ink, as Trash Polka does.
        if (ink) Give("HeadingMarkerBrush", theme["MarkerBrush"]);
        // What a link has under it: a thick line of ink on Light, elsewhere whatever the app gives it.
        var line = ink && theme["MarkerBrush"] is Brush marker ? Marker.Line(marker) : new TextDecorationCollection();
        theme["LinkLine"] = line;
        theme["LinkUnderline"] = ink ? line : TextDecorations.Underline;
        // Tabs and buttons are cut from paper everywhere but in 98SE. The open tab's name stands on a marker stroke there, so
        // the line at the tab's foot goes.
        bool classic = theme["UseDialogCaption"] is true;
        theme["CutPaper"] = !classic;
        theme["UncutVisibility"] = classic ? Visibility.Visible : Visibility.Hidden;   // what only shows where nothing is cut
        theme["CutVisibility"] = classic ? Visibility.Collapsed : Visibility.Visible;
        theme["UncutOpacity"] = classic ? 1.0 : 0.0;
        theme["SideTabHeight"] = classic ? 26.0 : 30.0;   // a tab at the side of its page
        theme["OffOpacity"] = classic ? 1.0 : 0.5;  // a small button that can't be clicked, which was never faded where nothing is cut
        theme["TabFootLineBrush"] = classic ? theme["TabActiveRingBrush"] : Brushes.Transparent;
        // 98SE's title bars have a plain icon and name. Everywhere else it has the one-piece logo, on the light end of the caption's
        // color, because its accents are too dark for the black letters (AppMark.cs).
        if (classic && theme["DialogTitleBarBrush"] is LinearGradientBrush { GradientStops: { Count: > 0 } caption })
            theme["CaptionLightBrush"] = new SolidColorBrush(caption.OrderBy(stop => stop.Offset).Last().Color);
        Give("PlainTitleSize", 11.0);   // the plain name in a caption. A title bar sets its own (TitleBarSize.cs).
        theme["CaptionSymbolSize"] = classic ? 18.0 : 14.0;   // the font's symbols on tabs and buttons in a title bar
        TabStroke(theme, classic);
        Contrast(theme);
        NameStroke(theme, classic);
        if (ink) Ink(theme);
        MainButton(theme, classic);
        SecondaryButton.Finish(theme);
        DangerButton.Finish(theme);
        CutButtons.Finish(theme, classic);
        CutButtons.IconRoom(theme, classic);
        CutButtons.TableHeads(theme, classic);
        CutButtons.Boxes(theme, classic);
        CutButtons.OnePane(theme, classic);
        // A menu's check mark is in the accent. On Trash Polka's picture that red is lighter, so it's clear on the picture's grays too.
        theme["MenuCheckBrush"] = theme["ThemeMotif"] is true && theme["PrimaryBrush"] is SolidColorBrush accent && theme["MenuBackgroundBrush"] is SolidColorBrush menu
            ? new SolidColorBrush(ColorContrast.ReadableOn(accent.Color, ColorContrast.Mix(menu.Color, Colors.White, 0.2), 4)) : theme["PrimaryBrush"];
        theme["ScrollFadeOpacity"] = classic ? 0.0 : 1.0;   // what scrolls fades out at an edge with more behind it (ScrollFade.cs)
        // A gray button that Enter presses has the focus frame, except where a Windows 98 default button has its black one.
        theme["DefaultFrameVisibility"] = theme["UseDialogCaption"] is true ? Visibility.Collapsed : Visibility.Visible;
    }

    // The ink of the open tab's stroke: Light's own, Trash Polka's heading ink, elsewhere the accent. Light writes on it in its
    // own dark color, the others in black or white, whichever reads better. 98SE has no stroke.
    private static void TabStroke(ResourceDictionary theme, bool classic)
    {
        if (classic || (theme["MarkerBrush"] ?? theme["HeadingMarkerBrush"] ?? theme["PrimaryBrush"]) is not SolidColorBrush stroke) return;
        theme["TabMarkerBrush"] = stroke;
    }

    // With high contrast on there is no stroke, so the open tab's name keeps the text's color, and 98SE has no logo. On Windows a
    // contrast theme brings all of its colors (HighContrastResources.cs). On Linux the theme stays, and only this changes with it.
    private static void Contrast(ResourceDictionary theme)
    {
        bool classic = theme["UseDialogCaption"] is true, high = SystemParameters.HighContrast;
        theme["PlainCaptions"] = classic && !high;
        theme["TabMarkerTextBrush"] = classic || high || theme["MarkerBrush"] is SolidColorBrush || theme["TabMarkerBrush"] is not SolidColorBrush stroke
            ? theme["TextBrush"]
            : theme["WordmarkNameBrush"] is SolidColorBrush name ? name   // Exposure's strokes are dark, and everything on one has the letters of the app's name
            : ColorContrast.Contrast(Colors.Black, stroke.Color) >= ColorContrast.Contrast(Colors.White, stroke.Color) ? Brushes.Black : Brushes.White;
    }

#if !(NET48 || WINDOWS)
    static InkTheme() => SystemParameters.StaticPropertyChanged += (_, e) =>
    {
        if (e.PropertyName != nameof(SystemParameters.HighContrast) || Application.Current is not { } app) return;
        foreach (var theme in app.Resources.MergedDictionaries.OfType<ResourceDictionary>().Where(one => one.Contains("PlainCaptions")).ToList()) Contrast(theme);
    };
#endif

    // The stroke behind an app's name, in the color its word has without one. The letters are the wordmark pictures' own: bone
    // where it has a contrast of 3 on the stroke, or charcoal. Light and Trash Polka name their stroke themselves.
    private static void NameStroke(ResourceDictionary theme, bool classic)
    {
        if (classic || theme.Contains("HeadingMarkerBrush") || (theme["AccentLogo"] ?? theme["PrimaryBrush"]) is not SolidColorBrush stroke) return;
        Color bone = Color.FromRgb(0xF0, 0xE8, 0xE2), charcoal = Color.FromRgb(0x34, 0x33, 0x2D);
        theme["HeadingMarkerBrush"] = stroke;
        theme["HeadingMarkerTextBrush"] = new SolidColorBrush(ColorContrast.Contrast(bone, stroke.Color) >= 3 ? bone : charcoal);
    }

    // The main button has the selection's color and its gradient, with no edge. Trash Polka's buttons show their artwork, so there
    // it is OutlineButton: see through with an outline in the accent, and it fills with that color under the pointer.
    private static void MainButton(ResourceDictionary theme, bool classic)
    {
        bool artwork = theme["OutlinedButtons"] is true;
        // The outline button fills with that color under the pointer too. Minimize and maximize keep the accent.
        theme["CaptionHoverTextBrush"] = theme["OutlineHoverTextBrush"];
        if (!classic)
        {
            theme["OutlineHoverBrush"] = theme["SelectionBg"];
            theme["OutlineHoverTextBrush"] = theme["SelectionFg"];
        }
        if (artwork)
        {
            theme["PrimaryButtonFaceBrush"] = Brushes.Transparent;
            theme["PrimaryButtonTextBrush"] = theme["OutlineTextBrush"];
            theme["PrimaryButtonHoverTintBrush"] = theme["SelectionBg"];
        }
        else if (!classic)
        {
            theme["PrimaryButtonFaceBrush"] = theme["SelectionBg"];
            theme["PrimaryButtonTextBrush"] = theme["SelectionFg"];
        }
        // Exposure's fills are dark and its accent is bright, so a toggle that is on has the words of what is picked and not the accent's.
        if (theme["FilmMotif"] is true)
        {
            theme["ToggleOnTextBrush"] = theme["SelectionFg"];
            theme["ToggleOnHoverTintBrush"] = ColorContrast.AccentHoverTint(theme, "PrimaryFillBrush", "ToggleOnTextBrush");
        }
        theme["PrimaryButtonEdgeBrush"] = artwork ? theme["OutlineRestBrush"] : Brushes.Transparent;
        theme["PrimaryButtonPressTintBrush"] = theme[artwork ? "OutlinePressedFillBrush" : "AccentPressTintBrush"];
        theme["PrimaryButtonHoverTextBrush"] = theme[artwork ? "SelectionFg" : "PrimaryButtonTextBrush"];
    }

    private static void Ink(ResourceDictionary theme)
    {
        theme["PrimaryFillBrush"] = theme["PrimaryButtonFaceBrush"] = theme["PrimaryFillBaseBrush"];
        theme["OutlineHoverBrush"] = theme["OutlineHoverFillBaseBrush"];
        // Under the pointer a button is its fill and nothing else: no edge around it in the dark color of the thin accents
        // or of the words. Pressed, an outline button is as pale as a filled one is under the pointer.
        if (theme["OutlineHoverFillBaseBrush"] is SolidColorBrush full && theme["AccentHoverTintBrush"] is SolidColorBrush { Color: var over })
        {
            byte Pale(byte of, byte with) => (byte)(of + (with - of) * over.A / 255);
            theme["OutlinePressedFillBrush"] = new SolidColorBrush(Color.FromRgb(Pale(full.Color.R, over.R), Pale(full.Color.G, over.G), Pale(full.Color.B, over.B)));
        }
        theme["ChipHoverEdgeBrush"] = theme["ChipEdgeBrush"];
        if (theme["CaptionHoverBrush"] is GradientBrush) theme["CaptionHoverBrush"] = theme["OutlineHoverFillBaseBrush"];
        theme["ToggleOnTextBrush"] = theme["OnPrimaryBrush"];
        theme["PrimaryButtonHoverTintBrush"] = theme["ToggleOnHoverTintBrush"] = theme["AccentHoverTintBrush"];
    }
}

/// <summary>The gray button beside the accent one: the same shape and shading without the color, and no outline.
/// SecondaryGrayBrush is its gray and everything else follows from it. A theme that names one gets that gray. For the others
/// it is worked out here, so that it can be told from every surface it stands on.</summary>
internal static class SecondaryButton
{
    // Steps of lightness (CIE L*, 0 is black and 100 is white). Middle is the gray of a dark theme.
    // Hover is seen at a glance, as on every button (CutButtons). Pressed is the way back in a dark theme, and further on in a light one.
    // A light theme has less room between its surfaces and the words, so its gray is shaded less, and not at all while it is pressed.
    private const double Middle = 62, Apart = 8.2, Pressed = 7, LightPressed = 6;
    internal const double Hover = 14, Shade = 5.5, LightShade = 3;

    // The file picker's list pane is not here: its buttons stand on the window below it.
    private static readonly string[] Surfaces =
    {
        "BackgroundBrush", "TitleBarBrush", "FooterBackgroundBrush", "SurfaceBrush", "PaneBrush", "ContentPaneBrush",
        "MenuBackgroundBrush", "AboutPanelBrush",
    };

    /// <summary>Run on a theme once its accent button is in place.</summary>
    internal static void Finish(ResourceDictionary theme)
    {
        // A Windows 98 button is told by its bevel and Trash Polka's by its artwork and its outline.
        if (theme["UseDialogCaption"] is true || theme["OutlinedButtons"] is true || theme["PrimaryButtonFaceBrush"] is not Brush primary)
        {
            theme["SecondaryGrayBrush"] = theme["SecondaryFaceBrush"] = theme["ChipFaceBrush"];
            theme["SecondaryHoverFaceBrush"] = theme["ChipHoverFaceBrush"];
            theme["SecondaryPressedFaceBrush"] = theme["SurfaceBrush"];
            theme["SecondaryTextBrush"] = theme["TextBrush"];
            theme["SecondaryEdgeBrush"] = theme["ChipEdgeBrush"];
            theme["SecondaryHoverEdgeBrush"] = theme["ChipHoverEdgeBrush"];
            return;
        }
        double[] under = Surfaces.SelectMany(key => ColorsOf(theme.Contains(key) ? theme[key] : null)).Select(ColorContrast.Lightness).ToArray();
        bool light = under.Min() > 50;
        // One gray for all accents of a theme, shaded from top to bottom where the accent button is.
        double shade = ColorsOf(primary).Length > 1 ? light ? LightShade : Shade : 0;
        if (!theme.Contains("SecondaryGrayBrush"))
            theme["SecondaryGrayBrush"] = Frozen(new SolidColorBrush(Gray(light ? under.Min() - Apart - shade : Math.Max(Middle, under.Max() + Apart + shade))));
        double gray = theme["SecondaryGrayBrush"] is SolidColorBrush { Color: var named } ? ColorContrast.Lightness(named) : Middle;
        // A theme can name a paper with a color of its own, which keeps it in every state.
        Color? paper = theme["SecondaryGrayBrush"] is SolidColorBrush { Color: var own } && (own.R != own.G || own.G != own.B) ? own : null;
        Color Tone(double lightness) => paper is { } color ? ColorContrast.At(color, lightness) : Gray(lightness);
        Brush Face(double by) => shade == 0 ? Frozen(new SolidColorBrush(Tone(gray + by)))
            : Frozen(GradientPoint.Down(Tone(gray + by + shade), Tone(gray + by - shade)));
        theme["SecondaryFaceBrush"] = Face(0);
        // A gray that is deep for a light theme has no room to get darker under its dark words. It gets lighter, as in a dark theme.
        bool darker = light && ColorContrast.Contrast(Colors.Black, Tone(gray - Hover - LightPressed)) >= 4.6;
        theme["SecondaryHoverFaceBrush"] = Face(darker ? -Hover : Hover);
        double pressed = darker ? Hover + LightPressed : Pressed;
        theme["SecondaryPressedFaceBrush"] = darker ? Frozen(new SolidColorBrush(Tone(gray - pressed))) : Face(-pressed);
        var words = (theme["OnPrimaryBrush"] as SolidColorBrush)?.Color ?? Colors.Black;
        theme["SecondaryTextBrush"] = Frozen(new SolidColorBrush(Darker(words, Tone(gray - pressed - (darker ? 0 : shade)))));
        theme["SecondaryEdgeBrush"] = theme["SecondaryHoverEdgeBrush"] = Brushes.Transparent;
    }

    private static Brush Frozen(Brush brush) { brush.Freeze(); return brush; }

    private static Color[] ColorsOf(object? brush) => brush switch
    {
        SolidColorBrush { Color.A: 255 } solid => new[] { solid.Color },
        GradientBrush gradient => gradient.GradientStops.Select(stop => stop.Color).ToArray(),
        _ => Array.Empty<Color>(),
    };

    // The words of an accent fill, darker only as far as the pressed gray needs.
    private static Color Darker(Color words, Color under)
    {
        if (ColorContrast.Luminance(words) > ColorContrast.Luminance(under)) return Colors.Black;
        for (double part = 1; part > 0; part -= 0.05)
        {
            var c = Color.FromRgb((byte)(words.R * part), (byte)(words.G * part), (byte)(words.B * part));
            if (ColorContrast.Contrast(c, under) >= 4.6) return c;
        }
        return Colors.Black;
    }

    private static Color Gray(double lightness) => Enumerable.Range(0, 256).Select(v => Color.FromRgb((byte)v, (byte)v, (byte)v))
        .OrderBy(c => Math.Abs(ColorContrast.Lightness(c) - lightness)).First();
}

/// <summary>The colors of the buttons that are cut from paper (CutFace.cs), by one rule in every theme. Rest and hover are Glance
/// steps of lightness apart, so the change is seen at once. Pressed is halfway back in a dark theme and further on in a light one,
/// and what is on has the selection's color. An icon has no face at rest, a word has a quiet one, and nothing has an outline.
/// 98SE keeps every color it had, under the same names.</summary>
internal static class CutButtons
{
    private const double Glance = 14, Told = 7, HardlyTold = 2.5;

    // What a button can stand on. The red and the accent ones bring their own fill.
    private static readonly string[] Surfaces =
        { "BackgroundBrush", "TitleBarBrush", "FooterBackgroundBrush", "SurfaceBrush", "PaneBrush", "ContentPaneBrush", "MenuBackgroundBrush" };

    /// <summary>The room the Killer icons (CutIcon.cs) need in the kit's own places. 98SE keeps the sizes for its smaller ones.</summary>
    internal static void IconRoom(ResourceDictionary theme, bool classic)
    {
        theme["MenuIconColumn"] = new GridLength(classic ? 16 : 28);   // 20, and the gap up to the words
        theme["MenuCheckMargin"] = new Thickness(classic ? 0 : 4.5, 0, 0, 0);   // in the middle under the icons
        theme["SmallGlyphButtonSize"] = classic ? 20.0 : 26.0;
        theme["ViewButtonHeight"] = classic ? 24.0 : 26.0;
        theme["PickerButtonHeight"] = classic ? 22.0 : 26.0;
    }

    /// <summary>The headings of tables (HeadFace in CutFace.cs): pieces in the color of the gray buttons, white on Light's gray paper, with their words
    /// in line with the text of its column. The words stand in the middle of the heading, which is one above the middle of the piece.
    /// Every other row has a quiet tint to keep track of the lines (RowStrip). 98SE and a contrast theme keep their header and their rows.</summary>
    internal static void TableHeads(ResourceDictionary theme, bool classic)
    {
        theme["TableHeadMinHeight"] = classic ? 0.0 : 29.0;
        theme["TableHeadPadding"] = classic ? new Thickness(8, 0, 8, 0) : new Thickness(10, 0, 6, 0);
        // About 6% white, or 10% black in Light. RowAltBrush stays as it is: it fills more than table rows.
        if (!classic && theme["RowAltBrush"] is SolidColorBrush { Color: var alt })
            theme["GridRowAltBrush"] = Frozen(Color.FromArgb((byte)Math.Round(alt.A * (ColorContrast.Lightness(alt) > 50 ? 0.64 : 1.28)), alt.R, alt.G, alt.B));
        theme["FileRowAltBrush"] = classic ? Brushes.Transparent : theme["GridRowAltBrush"];   // Windows 98 has no stripes in its file window
        // A picked row has the selection's color and words, as in every list.
        theme["GridRowSelectedBrush"] = theme[classic ? "RowSelectedBrush" : "SelectionBg"];
        theme["GridRowSelectedTextBrush"] = theme[classic ? "PrimaryBrush" : "SelectionFg"];
        if (!classic) theme["GridSelectedTextBrush"] = theme["SelectionFg"];
        // The headings have the gray buttons' colors. On Light's gray paper they are white, and on the white paper of its file window gray.
        bool light = !classic && Opaque(theme["PaneBrush"]) is { Length: > 0 } pane && ColorContrast.Lightness(pane[0]) > 50;
        object? words = theme[light ? "TextBrush" : "SecondaryTextBrush"];
        theme["TableHeadBrush"] = classic ? theme["TableHeaderBrush"] : light ? Frozen(Color.FromRgb(0xFB, 0xFB, 0xFB)) : theme["SecondaryFaceBrush"];
        theme["TableHeadHoverBrush"] = classic ? theme["RowHoverBrush"] : light ? Frozen(Color.FromRgb(0xDC, 0xDC, 0xDC)) : theme["SecondaryHoverFaceBrush"];
        theme["PickerHeadBrush"] = light ? Frozen(Color.FromRgb(0xC8, 0xC8, 0xC8)) : theme["TableHeadBrush"];
        theme["PickerHeadHoverBrush"] = light ? Frozen(Color.FromRgb(0xAC, 0xAC, 0xAC)) : theme["TableHeadHoverBrush"];
        // A theme can name a paper for them alone (TableHeadPaperBrush), shaded as its gray buttons are. Those keep theirs.
        if (!classic && theme["TableHeadPaperBrush"] is SolidColorBrush { Color: var paper })
        {
            double rest = ColorContrast.Lightness(paper), shade = theme["SecondaryFaceBrush"] is not GradientBrush ? 0 : light ? SecondaryButton.LightShade : SecondaryButton.Shade;
            Brush Face(double by)
            {
                Brush face = shade == 0 ? new SolidColorBrush(ColorContrast.At(paper, rest + by))
                    : GradientPoint.Down(ColorContrast.At(paper, rest + by + shade), ColorContrast.At(paper, rest + by - shade));
                face.Freeze();
                return face;
            }
            theme["TableHeadBrush"] = theme["PickerHeadBrush"] = Face(0);
            bool darker = light && words is SolidColorBrush ink && ColorContrast.Contrast(ink.Color, ColorContrast.At(paper, rest - SecondaryButton.Hover - shade)) >= 4.6;
            theme["TableHeadHoverBrush"] = theme["PickerHeadHoverBrush"] = Face(darker ? -SecondaryButton.Hover : SecondaryButton.Hover);
        }
        theme["TableHeadTextBrush"] = classic ? theme["MutedTextBrush"] : words;
        theme["TableHeadHoverTextBrush"] = classic ? theme["TextBrush"] : words;
        theme["TableHeadArrowBrush"] = classic ? theme["PrimaryBrush"] : words;
        theme["TableHeadPressedTextBrush"] = theme[classic ? "TextBrush" : "SelectionFg"];
        theme["TableHeadPressedArrowBrush"] = theme[classic ? "PrimaryBrush" : "SelectionFg"];
        theme["PickerHeadTextBrush"] = classic ? theme["DimTextBrush"] : words;
        theme["PickerHeadHoverTextBrush"] = classic ? theme["ToolHoverTextBrush"] : words;
        // A file's name has the text's full color, its size and its date are a step softer.
        theme["FileNameTextBrush"] = theme[classic ? "MutedTextBrush" : "TextBrush"];
        theme["FileMetaTextBrush"] = theme[classic ? "DimTextBrush" : "MutedTextBrush"];
        theme["PickerSizeHeadMargin"] = new Thickness(0, 0, classic ? -7 : 6, 0);   // over its numbers: the sort arrow's gap is the other 4
        theme["PickerDateHeadMargin"] = new Thickness(classic ? 23 : 10, 0, 0, 0);  // over its dates
        theme["PickerLineMargin"] = classic ? new Thickness(2, 1, 2, 1) : new Thickness(0);
        theme["PickerLinePadding"] = classic ? new Thickness(8, 5, 8, 5) : new Thickness(10, 6, 10, 6);
        theme["PickerLinesPadding"] = classic ? new Thickness(2, 4, 2, 4) : new Thickness(2, 0, 2, 4);   // the first row begins right under the headings
    }

    /// <summary>An empty checkbox and the ring of a radio button have the edge and the fill of a text field. What is ticked or picked has the
    /// theme's color. 98SE keeps its white wells, and a contrast theme its lines.</summary>
    internal static void Boxes(ResourceDictionary theme, bool classic)
    {
        theme["EmptyBoxEdgeBrush"] = theme[classic ? "DimTextBrush" : "InputEdgeBrush"];
        // A row of a language menu (LanguageRow) is a piece in the selection's color while it is picked, and has a circle only here.
        theme["LanguageCircleVisibility"] = classic ? Visibility.Visible : Visibility.Collapsed;
        theme["LanguagePickedTextBrush"] = theme[classic ? "PrimaryBrush" : "SelectionFg"];
        theme["LanguagePickedHoverTextBrush"] = theme[classic ? "RadioHoverFgBrush" : "SelectionFg"];
        theme["LanguagePickedCodeBrush"] = theme[classic ? "MutedTextBrush" : "SelectionFg"];
        if (classic) return;
        theme["CheckBoxBorderBrush"] = theme["InputEdgeBrush"];
        theme["CheckBoxBackgroundBrush"] = theme["RadioWellBrush"] = theme["TextFieldBrush"];
        // So has a closed drop-down, both kinds of it.
        theme["ComboFieldBrush"] = theme["DropDownFieldBrush"] = theme["TextFieldBrush"];
        // The lines of a folder tree (TreeMark in CutFace.cs): the text's color at 40%. Its triangles are gray while folded, and open ones
        // have the theme's color. On light paper that is the color of a picked row, because the accent's own is dark there.
        if (theme["TextBrush"] is not SolidColorBrush { Color: var text }) return;
        theme["TreeCutLineBrush"] = Frozen(Color.FromArgb(0x66, text.R, text.G, text.B));
        bool light = ColorContrast.Lightness(text) < 50;
        byte gray = light ? (byte)0x7A : (byte)0x9A;
        theme["TreeFoldedBrush"] = Frozen(Color.FromRgb(gray, gray, gray));
        theme["TreeOpenBrush"] = light && theme["AccentFillBrush"] is Brush fill ? fill : theme["PrimaryBrush"];
    }

    /// <summary>The file window's places and files lie on one piece of paper. Windows 98 has a sunken list for each.</summary>
    internal static void OnePane(ResourceDictionary theme, bool classic)
    {
        theme["PickerOnePaneVisibility"] = classic ? Visibility.Collapsed : Visibility.Visible;
        theme["PickerPanesVisibility"] = classic ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Run on a theme once all of its buttons are in place.</summary>
    internal static void Finish(ResourceDictionary theme, bool classic)
    {
        void Same(string key, string source) => theme[key] = theme[source];
        // Under the pointer an icon keeps its color on the wider step, where the accent would be hard to see.
        Same("ToolHoverTextBrush", classic ? "PrimaryBrush" : "TextBrush");
        Same("OnTextBrush", classic ? "PrimaryBrush" : "SelectionFg");
        Same("DayPickedTextBrush", classic ? "OnPrimaryBrush" : "SelectionFg");
        // The words on a switch that the piece isn't on: quieter than the text, and still easy to read on the track.
        Same("SlideTextBrush", "MutedTextBrush");
        // The track has a pane's color. On light paper that is lighter than the window, and its edge was the darkest line around, so there it
        // is a little darker than the window and has the soft edge of a card.
        bool paper = !classic && Opaque(theme["PaneBrush"]) is { Length: > 0 } pane && ColorContrast.Lightness(pane[0]) > 50;
        Same("SlideTrackBrush", paper ? "CardBorderBrush" : "PaneBrush");
        Same("SlideEdgeBrush", paper ? "AppBorderBrush" : "InputBorderBrush");
        if (!classic && theme["MutedTextBrush"] is SolidColorBrush { Color: var muted } && Opaque(theme[paper ? "SlideTrackBrush" : "TextFieldBrush"]) is { Length: > 0 } track)
            theme["SlideTextBrush"] = Frozen(ColorContrast.ReadableOn(muted, track[0], 4.6));
        Same("SwitchOnTextBrush", classic ? "ToggleOnTextBrush" : "SelectionFg");
        Same("ChipPressedTextBrush", classic ? "SelectionFg" : "TextBrush");
        Same("QuietTextBrush", classic ? "MutedTextBrush" : "TextBrush");
        Same("ChipTextBrush", classic ? "MenuTextBrush" : "TextBrush");
        Same("QuietHoverTextBrush", "ToolHoverTextBrush");
        Same("ChipOverTextBrush", "ChipTextBrush");
        Same("BareTextBrush", "OutlineTextBrush");
        Same("BareFaceBrush", "OutlineFaceBrush");
        bool artwork = theme["OutlinedButtons"] is true;
        Same("IconButtonEdgeBrush", "ChipEdgeBrush");
        Same("IconButtonHoverEdgeBrush", "ChipHoverEdgeBrush");
        // The open database's name in the title bar and the button beside it. A caption button on 98SE.
        Same("TitleNameTextBrush", "CaptionGlyphBrush");
        Same("TitleHoverTextBrush", "OutlineHoverTextBrush");
        Same("TitlePressedTextBrush", "SelectionFg");
        if (classic || theme["TextBrush"] is not SolidColorBrush { Color: var text }) return;

        Color[] under = Surfaces.SelectMany(key => Opaque(theme.Contains(key) ? theme[key] : null)).ToArray();
        if (under.Length == 0) return;
        Color on = ColorContrast.Middle(theme["SelectionBg"]);
        Color hover = ColorContrast.Stepped(Wash("ToolHoverFaceBrush"), under, Glance, text);
        // It stands behind an icon, which may be a little less clear than a word so that it isn't darker than everything around it.
        hover = ColorContrast.Clear(hover, ColorContrast.Lightness(hover), text, under.Select(c => (c, Glance - 2)).Append((on, Told)).ToArray(), 3.8);
        theme["ToolHoverFaceBrush"] = Frozen(hover);
        // A row of a list under the pointer: the same step, and there it stands behind words. It is lighter than what it lies on in a
        // dark theme and darker in a light one, so it never turns black.
        Color line = ColorContrast.Stepped(Wash("RowHoverBrush"), under, Glance, text);
        bool dark = ColorContrast.Lightness(text) > 50;
        double from = dark ? under.Max(ColorContrast.Lightness) : under.Min(ColorContrast.Lightness);
        Color Row(double ratio) => ColorContrast.Clear(line, dark ? Math.Max(ColorContrast.Lightness(line), from + Glance) : ColorContrast.Lightness(line), text,
            under.Select(c => (c, Glance - 2)).Append((on, Told)).ToArray(), ratio, dark ? from : 0, dark ? 100 : from);
        Color pointed = Row(4.5);
        // Decay's picked row is so close that the words get a little less contrast, as on its quiet buttons.
        if (Math.Abs(ColorContrast.Lightness(pointed) - ColorContrast.Lightness(on)) < Told - 1 && ColorContrast.Apart(pointed, on) < 22) pointed = Row(4.2);
        theme["RowHoverBrush"] = Frozen(pointed);
        // A bar or a title strip may be a little closer to the pressed fill than the window, a pane or a card.
        Color[] main = new[] { "BackgroundBrush", "PaneBrush", "MenuBackgroundBrush" }.SelectMany(key => Opaque(theme[key]).Append(ColorContrast.Middle(theme[key]))).ToArray();
        theme["ToolPressedFaceBrush"] = Frozen(Pressed(hover, under, main, on, text, 3));
        Color[] menu = Opaque(theme["MenuBackgroundBrush"]);
        if (menu.Length > 0 && theme["MenuHoverBrush"] is SolidColorBrush { Color: var row })
        {
            // The words on it take a color that reads there (MenuHoverTextBrush), so the fill is free to be as far off as it has to.
            Color words = ColorContrast.Luminance(row) < 0.18 ? Colors.White : Colors.Black, lit = ColorContrast.Stepped(row, menu, Glance, words);
            theme["MenuHoverBrush"] = Frozen(lit);
            theme["MenuPressedFaceBrush"] = Frozen(Pressed(lit, menu, menu, on, words));
            // One option under the pointer in a card's row of options, whose strip has the menu's hover color.
            double strip = ColorContrast.Lightness(lit);
            theme["TrackHoverFaceBrush"] = Frozen(ColorContrast.Clear(lit, words == Colors.White ? strip + Glance : strip - Glance, words, new[] { (on, Told) }));
        }

        // A small button with a word of its own, such as a chip in a card. Where the hover is too light for the theme's words, they
        // turn dark on it, as on a gray button. In a light theme it is darker than what it lies on too, or it would vanish.
        // At rest it is told from what is on, whose color is close to the gray in Decay. It is a little lighter there.
        Color[] quiet = Opaque(theme["ChipFaceBrush"]);
        Color gray = quiet.Length > 0 ? quiet[0] : under[0], face = gray;
        double light = ColorContrast.Lightness(gray);
        if (light <= 50) face = ColorContrast.Clear(gray, light, text, new[] { (on, Told - 1) }, 4.2, light);
        theme["QuietFaceBrush"] = Frozen(face);
        light = ColorContrast.Lightness(face);
        double up = light > 50 ? Math.Min(light - Glance, under.Min(ColorContrast.Lightness) - Told) : light + Glance;
        Color WordsOn(double lightness) => ColorContrast.Contrast(text, ColorContrast.At(face, lightness)) >= 4.5 ? text : Color.FromRgb(0x11, 0x11, 0x11);
        Color overWords = WordsOn(up), over = ColorContrast.Clear(face, up, overWords, new[] { (face, Glance - 2), (on, Told) });
        theme["QuietHoverFaceBrush"] = Frozen(over);
        theme["QuietHoverTextBrush"] = theme["ChipOverTextBrush"] = Frozen(overWords);
        double half = light > 50 ? ColorContrast.Lightness(over) - Told : (light + ColorContrast.Lightness(over)) / 2;
        Color downWords = WordsOn(half), down = Pressed(over, new[] { face }, new[] { face }, on, downWords);
        theme["QuietPressedFaceBrush"] = Frozen(down);
        theme["ChipPressedTextBrush"] = Frozen(downWords);
        // A button an app draws itself keeps the theme's words under the pointer, so its fill stops where they can still be read.
        Color plain = ColorContrast.Clear(gray, up, text, new[] { (gray, HardlyTold) });

        // The outline button's fill, pressed: a darker shade of it that is told and whose words can be read. Trash Polka's main
        // button is one of those.
        if (theme["SelectionFg"] is SolidColorBrush { Color: var picked })
        {
            // One without a face at rest stands right on the window or a pane.
            var around = main.Append(ColorContrast.Middle(theme["SecondaryFaceBrush"])).Append(on).Select(c => (c, Told)).ToArray();
            theme["OutlinePressedFillBrush"] = Frozen(ColorContrast.Clear(on, ColorContrast.Lightness(on) * 0.72, picked, around));
            if (artwork) Same("PrimaryButtonPressTintBrush", "OutlinePressedFillBrush");
        }
        Same("TitleNameTextBrush", "TextBrush");
        Same("TitleHoverTextBrush", "QuietHoverTextBrush");
        Same("TitlePressedTextBrush", "ChipPressedTextBrush");

        // What is on: lighter under the pointer, darker pressed.
        theme["OnHoverTintBrush"] = ColorContrast.AccentHoverTint(theme, "SelectionBg", "SelectionFg", Told);
        theme["OnPressTintBrush"] = ColorContrast.PressTint(theme, "SelectionBg", "SelectionFg", theme["OnHoverTintBrush"], Told);
        // Trash Polka's buttons show their artwork inside their thin line, and fill under the pointer.
        if (artwork) { theme["SecondaryPressedFaceBrush"] = theme["IconButtonPressedFaceBrush"] = theme["QuietPressedFaceBrush"]; return; }
        theme["ChipHoverBrush"] = theme["ChipHoverFaceBrush"] = theme["ButtonHoverFaceBrush"] = Frozen(plain);
        theme["IconButtonFaceBrush"] = theme["IconButtonEdgeBrush"] = theme["IconButtonHoverEdgeBrush"] = Brushes.Transparent;
        Same("IconButtonHoverFaceBrush", "ToolHoverFaceBrush");
        Same("IconButtonPressedFaceBrush", "ToolPressedFaceBrush");
        // The outline button has lost its outline: at rest it is the gray button, and it still fills with the accent.
        Same("OutlineFaceBrush", "SecondaryFaceBrush");
        Same("OutlineTextBrush", "SecondaryTextBrush");
        theme["OutlineRestBrush"] = Brushes.Transparent;
        theme["PrimaryButtonHoverTintBrush"] = ColorContrast.AccentHoverTint(theme, "PrimaryButtonFaceBrush", "PrimaryButtonTextBrush", Glance, true);
        theme["PrimaryButtonPressTintBrush"] = ColorContrast.PressTint(theme, "PrimaryButtonFaceBrush", "PrimaryButtonTextBrush", theme["PrimaryButtonHoverTintBrush"], Told);

        Color Wash(string key) => theme[key] is SolidColorBrush { Color.A: 255 } wash ? wash.Color : theme["SurfaceHoverBrush"] is SolidColorBrush own ? own.Color : under[0];
    }

    // Halfway between what the button lies on and its hover, or half as far again where that is dark on light. It moves on from
    // there as far as it takes to be told from the hover, from what is on and from what it lies on, past the hover if need be, but
    // never to the other side of what it lies on: a button in a dark theme doesn't turn black.
    private static Color Pressed(Color hover, Color[] under, Color[] main, Color on, Color text, double ratio = 4.5)
    {
        double to = ColorContrast.Lightness(hover), least = under.Min(ColorContrast.Lightness), most = under.Max(ColorContrast.Lightness);
        var others = under.Select(c => (c, 3.0)).Concat(main.Select(c => (c, Told - 1))).Append((hover, Told - 1)).Append((on, Told - 1)).ToArray();
        return to > most ? ColorContrast.Clear(hover, (most + to) / 2, text, others, ratio, least: main.Max(ColorContrast.Lightness))
            : ColorContrast.Clear(hover, to - Math.Max(Told, (least - to) / 2), text, others, ratio, limit: main.Min(ColorContrast.Lightness));
    }

    private static Color[] Opaque(object? brush) => ColorContrast.ColorsOf(brush).Where(c => c.A == 255).ToArray();

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

/// <summary>The button that deletes, discards or replaces something: the main button in red. DangerFillBrush is its red and
/// everything else follows from it. A theme that names one gets that red. 98SE keeps its gray raised button, with its words in
/// DangerRed.</summary>
internal static class DangerButton
{
    // For a theme whose DangerRed is a pale one, made for words on a dark pane. White reads on this one at 4.5:1.
    private static readonly Color Red = Color.FromRgb(0xD9, 0x3A, 0x3A);

    private static readonly string[] Painted =
    {
        "PrimaryButtonFaceBrush", "PrimaryButtonTextBrush", "PrimaryButtonHoverTextBrush", "PrimaryButtonHoverTintBrush",
        "PrimaryButtonPressTintBrush", "PrimaryButtonEdgeBrush", "OutlineTextBrush", "OutlineHoverTextBrush",
    };

    /// <summary>Run on a theme once its accent button is in place.</summary>
    internal static void Finish(ResourceDictionary theme)
    {
        if (!theme.Contains("DangerFillBrush"))
            theme["DangerFillBrush"] = theme["DangerRed"] is SolidColorBrush own && ColorContrast.Contrast(Colors.White, own.Color) >= 4.5
                ? own : Frozen(new SolidColorBrush(Red));
        Color red = theme["DangerFillBrush"] is SolidColorBrush named ? named.Color : Red;
        Close(theme);
        // Shaded from top to bottom where the selection is, and never lighter than the red itself, for the words' sake.
        theme["DangerFillFaceBrush"] = theme["UseDialogCaption"] is not true && theme["SelectionBg"] is GradientBrush
            ? Frozen(GradientPoint.Down(red, Darker(red, 0.8))) : theme["DangerFillBrush"];
        theme["DangerFillTextBrush"] = On(red);
        theme["DangerHoverTintBrush"] = Frozen(new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0)));
        theme["DangerPressTintBrush"] = Frozen(new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)));
    }

    /// <summary>The amber of the ! of a question on that window. Where the usual one is hard to read, it is the theme's WarnBrush if
    /// that reads better. 98SE keeps the usual one.</summary>
    internal static Brush Notice(object? window, object? warn, bool classic)
    {
        Color? ground = (window as SolidColorBrush)?.Color;
        Color usual = ground is { } card && card.R * 0.299 + card.G * 0.587 + card.B * 0.114 > 140 ? Color.FromRgb(176, 112, 0) : Color.FromRgb(255, 190, 80);
        if (!classic && ground is { } on && warn is SolidColorBrush own)
        {
            double reads = ColorContrast.Contrast(usual, on);
            if (reads < 4.5 && ColorContrast.Contrast(own.Color, on) > reads) return own;
        }
        return Frozen(new SolidColorBrush(usual));
    }

    // What a close button can stand on.
    private static readonly string[] Surfaces =
        { "BackgroundBrush", "TitleBarBrush", "SurfaceBrush", "PaneBrush", "ContentPaneBrush", "MenuBackgroundBrush" };

    // The X that closes: red at rest on a card, a dialog and a tab, and white on a red piece under the pointer. The window's own
    // has the same red. It is one red for a theme, picked so that it stands out from everything it can lie on.
    private static void Close(ResourceDictionary theme)
    {
        bool classic = theme["UseDialogCaption"] is true;
        theme["CloseMarkBrush"] = theme[classic ? "MutedTextBrush" : "DangerRed"];
        if (classic) return;
        theme["AboutCloseFg"] = theme["DangerRed"];
        Color red = ColorContrast.CloseRed(Color.FromRgb(0xC4, 0x2B, 0x1C),
            Surfaces.SelectMany(key => ColorContrast.ColorsOf(theme.Contains(key) ? theme[key] : null)).Where(c => c.A == 255).ToArray());
        theme["CloseRedBrush"] = theme["CaptionCloseHoverBrush"] = Frozen(new SolidColorBrush(red));
        theme["CloseRedPressedBrush"] = Frozen(new SolidColorBrush(Darker(red, 0.72)));
    }

    /// <summary>Makes a button the red one. The styles read their brushes by key, so the button's own resources answer those
    /// keys. They are copies: a window that stays open through a theme change paints its button again. A Windows contrast theme
    /// keeps its own colors, so there it is the plain outline button.</summary>
    internal static void Paint(Button button)
    {
        foreach (string key in Painted) button.Resources.Remove(key);
        bool classic = button.TryFindResource("UseDialogCaption") is true;
        bool contrast = KillerFamily.Accessibility.HighContrastResources.GetIsActive(button) || SystemParameters.HighContrast;
        button.Style = (Style)button.FindResource(classic || contrast ? "OutlineButton" : "PrimaryButton");
        if (contrast) return;
        void Take(string key, object? value) { if (value != null) button.Resources[key] = value; }
        if (!classic)
        {
            Take("PrimaryButtonFaceBrush", button.TryFindResource("DangerFillFaceBrush"));
            Take("PrimaryButtonTextBrush", button.TryFindResource("DangerFillTextBrush"));
            Take("PrimaryButtonHoverTextBrush", button.TryFindResource("DangerFillTextBrush"));
            Take("PrimaryButtonHoverTintBrush", button.TryFindResource("DangerHoverTintBrush"));
            Take("PrimaryButtonPressTintBrush", button.TryFindResource("DangerPressTintBrush"));
            Take("PrimaryButtonEdgeBrush", Brushes.Transparent);   // Trash Polka's main button is an outline in the accent
            return;
        }
        Take("OutlineTextBrush", button.TryFindResource("DangerRed"));
        Take("OutlineHoverTextBrush", button.TryFindResource("DangerRed"));
    }

    // White, or near-black where that reads better.
    private static Brush On(Color red)
    {
        var dark = Color.FromRgb(0x14, 0x14, 0x14);
        return ColorContrast.Contrast(Colors.White, red) >= ColorContrast.Contrast(dark, red) ? Brushes.White : Frozen(new SolidColorBrush(dark));
    }

    private static Brush Frozen(Brush brush) { brush.Freeze(); return brush; }

    private static Color Darker(Color c, double part) => Color.FromRgb((byte)(c.R * part), (byte)(c.G * part), (byte)(c.B * part));
}
