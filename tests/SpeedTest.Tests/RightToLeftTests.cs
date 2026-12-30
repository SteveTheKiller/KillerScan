using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Controls;
using KillerScan.Engine;
using KillerScan.Services;
using KillerScan.Shell;

// Arabic, Hebrew, Persian and Urdu turn the interface around (Services/LayoutDirection.cs). What has a
// direction of its own stays left to right: addresses, paths, the terminal and the topology drawing.
internal static class RightToLeftTests
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static int _checks;

    private static readonly (string Culture, Locale Locale, string File)[] RightToLeft =
    [
        ("ar-EG", Locale.Ar, "ar"),
        ("he-IL", Locale.HeIL, "he-IL"),
        ("fa-IR", Locale.FaIR, "fa-IR"),
        ("ur-PK", Locale.UrPK, "ur-PK"),
    ];

    internal static void Run()
    {
        CheckLanguages();
        CheckGrip();
        CheckReport();
        LayoutDirection.Install();
        try
        {
            CheckWindow();
            CheckTabTitles();
            CheckWorkspace();
            CheckTerminal();
            CheckFileDialog();
        }
        finally { Apply(Locale.EnUS); }
        Console.WriteLine($"PASS: right-to-left languages, window direction and left-to-right islands ({_checks} checks).");
    }

    private static void CheckLanguages()
    {
        foreach (var (culture, locale, file) in RightToLeft)
        {
            Require(LocaleManager.LocaleForCulture(new CultureInfo(culture)) == locale, $"Windows in {culture} starts KillerScan in {locale}.");
            Require(LocaleManager.FileFor(locale) == file, $"{locale} loads Strings/{file}.xaml.");
            var direction = LayoutDirection.For(LocaleManager.CultureFor(locale));
            Require(direction == FlowDirection.RightToLeft, $"{locale} reads right to left.");
        }
        Require(LocaleManager.LocaleForCulture(new CultureInfo("he")) == Locale.HeIL, "Neutral Hebrew maps to he-IL.");
        Require(LayoutDirection.For(LocaleManager.CultureFor(Locale.De)) == FlowDirection.LeftToRight, "German stays left to right.");

        var locales = Enum.GetValues(typeof(Locale)).Cast<Locale>().ToArray();
        Require(locales.Length == 30, $"The family's 30 languages are in the enum (found {locales.Length}).");
        foreach (var locale in locales)
            Require(ShippedLanguages.Ships(LocaleManager.FileFor(locale)), $"KillerScan builds in {locale}'s strings file.");

        // Hindi, Indonesian, Dutch and Thai read left to right and match on first run, including Indonesian's old "in" code.
        Require(LocaleManager.LocaleForCulture(new CultureInfo("hi")) == Locale.HiIN, "Neutral Hindi maps to hi-IN.");
        Require(LocaleManager.LocaleForCulture(new CultureInfo("id")) == Locale.IdID, "Neutral Indonesian maps to id-ID.");
        Require(LocaleManager.LocaleForCulture(new CultureInfo("in")) == Locale.IdID, "Indonesian's old code maps to id-ID.");
        foreach (string culture in new[] { "nl", "nl-NL", "nl-BE" })
            Require(LocaleManager.LocaleForCulture(new CultureInfo(culture)) == Locale.NlNL, $"Windows in {culture} starts KillerScan in Dutch.");
        foreach (string culture in new[] { "th", "th-TH" })
            Require(LocaleManager.LocaleForCulture(new CultureInfo(culture)) == Locale.ThTH, $"Windows in {culture} starts KillerScan in Thai.");
        foreach (var locale in new[] { Locale.HiIN, Locale.IdID, Locale.NlNL, Locale.ThTH })
            Require(LayoutDirection.For(LocaleManager.CultureFor(locale)) == FlowDirection.LeftToRight, $"{locale} stays left to right.");
    }

    private static void CheckGrip()
    {
        Require(LayoutDirection.GripHitTest(FlowDirection.RightToLeft) == 16 && LayoutDirection.GripHitTest(FlowDirection.LeftToRight) == 17,
            "The resize grip drags the bottom-left corner of a mirrored window and the bottom-right otherwise.");
        Require(LayoutDirection.GripCursor(FlowDirection.RightToLeft) == Cursors.SizeNESW, "The mirrored grip shows the matching diagonal cursor.");
    }

    private static void CheckReport()
    {
        try
        {
            Apply(Locale.Ar);
            var device = new NetworkDevice { IpAddress = "192.0.2.1", MacAddress = "AA:BB:CC:DD:EE:FF" };
            string html = ReportExport.BuildSnapshotHtml([device], "192.0.2.0/24", "dark", DateTimeOffset.Now, ScanCompletion.Complete);
            Require(html.Contains("<html lang='ar' dir='rtl'"), "An Arabic report reads right to left.");
            Require(html.Contains(".mono{font-family:Consolas,monospace;direction:ltr;unicode-bidi:isolate}"),
                "Addresses and ports in a report keep their left-to-right order.");
            Apply(Locale.EnUS);
            html = ReportExport.BuildSnapshotHtml([device], "192.0.2.0/24", "dark", DateTimeOffset.Now, ScanCompletion.Complete);
            Require(html.Contains("<html lang='en-US' dir='ltr'"), "An English report reads left to right.");
        }
        finally { Apply(Locale.EnUS); }
    }

    private static void CheckWindow()
    {
        var window = new MainWindow();
        Layout(window);
        Require(window.FlowDirection == FlowDirection.LeftToRight, "English opens left to right.");
        Apply(Locale.Ar);
        Require(window.FlowDirection == FlowDirection.RightToLeft, "Switching to Arabic turns the open window around.");

        // The language menu lists all 30 and reads each name in its own direction.
        var button = (Button)window.FindName("LangButton");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var radios = Descendants(button.ContextMenu.Items.OfType<MenuItem>().Single().Header as DependencyObject).OfType<RadioButton>().ToList();
        button.ContextMenu.IsOpen = false;
        Require(radios.Count == 30, $"The language menu lists 30 languages (found {radios.Count}).");
        foreach (var (tag, expected) in new[] { ("Ar", FlowDirection.RightToLeft), ("UrPK", FlowDirection.RightToLeft), ("PtBR", FlowDirection.LeftToRight), ("HiIN", FlowDirection.LeftToRight), ("IdID", FlowDirection.LeftToRight), ("NlNL", FlowDirection.LeftToRight), ("ThTH", FlowDirection.LeftToRight) })
        {
            var name = ((Grid)radios.Single(r => (string)r.Tag == tag).Content).Children.OfType<TextBlock>().First();
            Require(name.FlowDirection == expected, $"The {tag} name reads {expected} in the menu.");
        }

        // The copyright line is English and keeps its sign in front.
        Require(((FrameworkElement)window.FindName("FooterCopyright")).FlowDirection == FlowDirection.LeftToRight,
            "The footer copyright stays left to right.");
        Require(((FrameworkElement)window.FindName("LogoBar")).FlowDirection == FlowDirection.LeftToRight,
            "The wordmark keeps its brand layout.");

        // Alt+Shift+arrow goes by the side you see: mirrored, Left on screen is the logical right.
        Require(MirroredKeys.Logical(Key.Left, FlowDirection.RightToLeft) == Key.Right
            && MirroredKeys.Logical(Key.Right, FlowDirection.RightToLeft) == Key.Left
            && MirroredKeys.Logical(Key.Left, FlowDirection.LeftToRight) == Key.Left
            && MirroredKeys.Logical(Key.Up, FlowDirection.RightToLeft) == Key.Up,
            "Left and Right swap only in a mirrored window.");

        Apply(Locale.EnUS);
        Require(window.FlowDirection == FlowDirection.LeftToRight, "Switching back to English turns the window back.");
        window.Close();
    }

    // A tab named with nothing but a date and time has no letter to say which way it reads, and still shows its
    // beginning when it is too long for the tab. In Arabic digits the beginning is at the right.
    private static void CheckTabTitles()
    {
        foreach (string digits in new[] { "20261219143022555", "2026-12-19 14-30-22", "2026.12.19 14.30.22" })
            foreach (string text in new[] { digits, new string(digits.Select(c => c >= '0' && c <= '9' ? (char)(c - '0' + 0x0660) : c).ToArray()) })
                foreach (var window in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
                {
                    var title = new TextBlock { Text = text, FontFamily = new FontFamily("Segoe UI"), FontSize = 15 };
                    var run = new StackPanel { Orientation = Orientation.Horizontal, Children = { title } };
                    var clip = new Border { ClipToBounds = true, Child = run };
                    var tab = new Border { Width = 100, Height = 30, FlowDirection = window, Child = clip };
                    TabTitleScroll.SetHoverSource(clip, tab);
                    tab.Measure(new Size(tab.Width, tab.Height));
                    tab.Arrange(new Rect(0, 0, tab.Width, tab.Height));
                    tab.UpdateLayout();
                    Require(title.ActualWidth > clip.ActualWidth, $"'{text}' is too long for the tab.");
                    var first = title.ContentStart.GetInsertionPosition(System.Windows.Documents.LogicalDirection.Forward);
                    var second = first.GetNextInsertionPosition(System.Windows.Documents.LogicalDirection.Forward)!;
                    var place = title.TransformToAncestor(clip);
                    foreach (var edge in new[] { first.GetCharacterRect(System.Windows.Documents.LogicalDirection.Forward), second.GetCharacterRect(System.Windows.Documents.LogicalDirection.Backward) })
                    {
                        double x = place.Transform(edge.TopLeft).X;
                        Require(x >= -0.5 && x <= clip.ActualWidth + 0.5, $"'{text}' shows its first digit in a {window} window (it is at {x:0.0} of {clip.ActualWidth:0.0}).");
                    }
                }
    }

    private static void CheckWorkspace()
    {
        Apply(Locale.HeIL);
        using var workspace = new ScanWorkspace("192.0.2.0/24", false);
        foreach (var name in new[] { "SubnetInput", "LocalIpLabel", "GatewayLabel", "DnsLabel", "TopologyScrollViewer" })
            Require(((FrameworkElement)workspace.FindName(name)).FlowDirection == FlowDirection.LeftToRight, $"{name} stays left to right.");
        foreach (var name in new[] { "ColHost", "ColMac", "ColVendor", "ColPorts" })
        {
            var style = ((DataGridTextColumn)workspace.FindName(name)).ElementStyle;
            Require(Setters(style).Any(s => s.Property == FrameworkElement.FlowDirectionProperty && Equals(s.Value, FlowDirection.LeftToRight)),
                $"{name} values stay left to right.");
        }
        var ipTemplate = ((DataGridTemplateColumn)workspace.FindName("ColIp")).CellTemplate.LoadContent();
        Require(Descendants(ipTemplate).OfType<TextBlock>().Any(t => t.FlowDirection == FlowDirection.LeftToRight),
            "The address column stays left to right.");
    }

    private static void CheckTerminal()
    {
        var terminal = new KillerScan.Terminal.TerminalControl();
        Require(terminal.FlowDirection == FlowDirection.LeftToRight, "The terminal draws left to right in every language.");
    }

    // A folder path reads left to right in every language, and the path box, sort button and file
    // list carry their own screen reader names in each of the 30 languages.
    private static void CheckFileDialog()
    {
        var names = new[] { "Str_FD_Location", "Str_FD_Sort", "Str_FD_Files" };
        Apply(Locale.EnUS);
        var english = names.Select(n => Application.Current.TryFindResource(n) as string).ToArray();
        foreach (var locale in Enum.GetValues(typeof(Locale)).Cast<Locale>())
        {
            Apply(locale);
            foreach (var name in names)
                Require(Application.Current.TryFindResource(name) is string { Length: > 0 }, $"{locale} names {name}.");
        }

        Apply(Locale.Ar);
        var dialog = new FileDialog(FileDialogMode.Open);
        try
        {
            var path = (TextBox)dialog.FindName("PathBox");
            Require(LogicalTreeHelper.GetParent(path) is Grid { FlowDirection: FlowDirection.LeftToRight },
                "The file dialog's path box and its chevron stay left to right.");
            string location = (string)Application.Current.FindResource("Str_FD_Location");
            Require(System.Windows.Automation.AutomationProperties.GetName(path) == location && location != english[0],
                "The path box is named Location in Arabic, not by the path in it.");
            Require(System.Windows.Automation.AutomationProperties.GetName((Button)dialog.FindName("SortButton")) == (string)Application.Current.FindResource("Str_FD_Sort"),
                "The sort button has a screen reader name.");
            Require(System.Windows.Automation.AutomationProperties.GetName((ListBox)dialog.FindName("FileList")) == (string)Application.Current.FindResource("Str_FD_Files"),
                "The file list is named Files.");
        }
        finally { dialog.Close(); }
    }

    private static IEnumerable<Setter> Setters(Style? style)
    {
        for (; style != null; style = style.BasedOn)
            foreach (var setter in style.Setters.OfType<Setter>()) yield return setter;
    }

    private static void Apply(Locale locale)
    {
        var manager = typeof(LocaleManager);
        manager.GetField("_current", Static)!.SetValue(null, locale);
        manager.GetMethod("ApplyInternal", Static)!.Invoke(null, new object[] { locale });
        ((Action?)manager.GetField("LocaleChanged", Static)!.GetValue(null))?.Invoke();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject? root)
    {
        if (root == null) yield break;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void Layout(Window window)
    {
        var content = (FrameworkElement)window.Content;
        content.Measure(new Size(1200, 800));
        content.Arrange(new Rect(0, 0, 1200, 800));
        content.UpdateLayout();
    }

    private static void Require(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(message);
    }
}
