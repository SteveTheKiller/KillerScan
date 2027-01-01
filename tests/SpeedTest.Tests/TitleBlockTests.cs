using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

/// <summary>
/// KillerPDF 1.9.7's title block on its 29px bar: logo margin 4,0 with a 3px logo shift, file name
/// margin 8,3 and a 3px drop, on the line "Killer" stands on. The logo row takes TitleLogoMargin and TitleLogoTransform, never an app
/// inset, and nothing but ThemeManager sets FileNameTransform. The title row, the drag band and the
/// code that resizes both follow the same bar, and the devices pane keeps the family's 4px gutter.
/// Reads the source only.
/// </summary>
internal static class TitleBlockTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    internal static void Run()
    {
        var root = TestRepository.Find().FullName;
        var manager = File.ReadAllText(Path.Combine(root, "Services", "ThemeManager.cs"));
        foreach (var line in new[]
        {
            "SetIfAbsent(\"TitleBarHeight\", 29.0);",
            "? combined[\"TitleBarPadding\"] : new Thickness(4, 0, 0, 0));",
            "new TranslateTransform(0, captionLogo ? 0 : 3);",
            "new TranslateTransform(0, flatTitle ? 0 : 3);",
            "SetIfAbsent(\"FileNameMargin\", new Thickness(flatTitle ? 16 : 8, flatTitle ? 0 : 3, 12, 0));",
        })
            if (!manager.Contains(line)) throw new InvalidOperationException("ThemeManager.cs lacks: " + line);

        var window = XDocument.Load(Path.Combine(root, "Shell", "MainWindow.xaml"));
        var logo = window.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "LogoBar").Parent!;
        // The row stands in the AppMark, which has the margin and fills the bar.
        if (logo.Parent!.Name.LocalName != "AppMark" || (string?)logo.Parent.Attribute("Margin") != "{DynamicResource TitleLogoMargin}"
            || logo.Parent.Attribute("VerticalAlignment") != null
            || (string?)logo.Attribute("RenderTransform") != "{DynamicResource TitleLogoTransform}")
            throw new InvalidOperationException("The logo row does not take TitleLogoMargin and TitleLogoTransform.");
        var titleRow = window.Descendants().First(e => e.Name.LocalName == "RowDefinition");
        if ((string?)titleRow.Attribute("Height") != "29")
            throw new InvalidOperationException("The title row is not 29 high.");
        var chrome = window.Descendants().Single(e => e.Name.LocalName == "WindowChrome" && e.Attribute("CaptionHeight") != null);
        if ((string?)chrome.Attribute("CaptionHeight") != "29")
            throw new InvalidOperationException("The drag band is not 29 high.");
        if (!File.ReadAllText(Path.Combine(root, "Shell", "Theme.cs")).Contains("TryFindResource(\"TitleBarHeight\")"))
            throw new InvalidOperationException("Theme.cs does not size the title row from TitleBarHeight.");

        foreach (var file in Directory.GetFiles(Path.Combine(root, "Services"), "*.cs").Where(f => !f.EndsWith("ThemeManager.cs", StringComparison.Ordinal)))
            if (File.ReadAllText(file).Contains("d[\"FileNameTransform\"]"))
                throw new InvalidOperationException(Path.GetFileName(file) + " sets FileNameTransform.");

        var defaults = XDocument.Load(Path.Combine(root, "Themes", "App", "Defaults.xaml"));
        var pane = defaults.Root!.Elements().Single(e => (string?)e.Attribute(X + "Key") == "DevicesPaneMargin");
        if (pane.Value != "0,0,4,0") throw new InvalidOperationException("DevicesPaneMargin is not 0,0,4,0.");

        foreach (var theme in Directory.GetFiles(Path.Combine(root, "Themes"), "*.xaml"))
        {
            var bar = Regex.Match(File.ReadAllText(theme), "x:Key=\"TitleBarHeight\"[^>]*>([0-9.]+)<");
            if (bar.Success && !theme.EndsWith("98SE.xaml", StringComparison.Ordinal) && bar.Groups[1].Value != "29")
                throw new InvalidOperationException(Path.GetFileName(theme) + " sets TitleBarHeight " + bar.Groups[1].Value);
        }
    }
}
