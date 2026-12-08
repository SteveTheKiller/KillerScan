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
            CheckWorkspace();
            CheckTerminal();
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
        Require(locales.Length == 28, $"The family's 28 languages are in the enum (found {locales.Length}).");
        foreach (var locale in locales)
            Require(ShippedLanguages.Ships(LocaleManager.FileFor(locale)), $"KillerScan builds in {locale}'s strings file.");

        // Hindi and Indonesian read left to right and match on first run, including Indonesian's old "in" code.
        Require(LocaleManager.LocaleForCulture(new CultureInfo("hi")) == Locale.HiIN, "Neutral Hindi maps to hi-IN.");
        Require(LocaleManager.LocaleForCulture(new CultureInfo("id")) == Locale.IdID, "Neutral Indonesian maps to id-ID.");
        Require(LocaleManager.LocaleForCulture(new CultureInfo("in")) == Locale.IdID, "Indonesian's old code maps to id-ID.");
        foreach (var locale in new[] { Locale.HiIN, Locale.IdID })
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

        // The language menu lists all 28 and reads each name in its own direction.
        var button = (Button)window.FindName("LangButton");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var radios = Descendants(button.ContextMenu.Items.OfType<MenuItem>().Single().Header as DependencyObject).OfType<RadioButton>().ToList();
        button.ContextMenu.IsOpen = false;
        Require(radios.Count == 28, $"The language menu lists 28 languages (found {radios.Count}).");
        foreach (var (tag, expected) in new[] { ("Ar", FlowDirection.RightToLeft), ("UrPK", FlowDirection.RightToLeft), ("PtBR", FlowDirection.LeftToRight), ("HiIN", FlowDirection.LeftToRight), ("IdID", FlowDirection.LeftToRight) })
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
