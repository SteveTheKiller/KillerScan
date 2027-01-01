using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using KillerScan.Shell;

/// <summary>
/// App Settings, from the source: the About card no longer carries the app-wide boxes, the gear sits
/// directly below Theme in Theme's style and is the rail's outermost edge button, Ctrl+, opens the
/// window from every field, each box in the window still reaches the handler that saves it, the
/// window follows the family spacing rule, and every language has the three new strings. Reads files
/// only; no window is shown.
/// </summary>
internal static class AppSettingsLayoutTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    internal static void Run()
    {
        string root = TestRepository.Find().FullName;
        string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { root }.Concat(parts).ToArray()));

        // The About card keeps its identity rows and the update button. The settings boxes and the
        // vendor database rows are gone from it.
        var main = XDocument.Load(Path.Combine(root, "Shell", "MainWindow.xaml"));
        XElement Named(XDocument doc, string name) => doc.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);
        var about = Named(main, "AboutOverlay");
        foreach (string gone in new[] { "AboutStartupUpdateCheck", "AboutShowShortcutsInMenus", "AboutWhatsNewCheck",
                     "AboutDbBlock", "AboutDbUpdateLink", "AboutDbStatus" })
            Require(!main.Descendants().Any(e => (string?)e.Attribute(X + "Name") == gone), "MainWindow.xaml still has " + gone + ".");
        Require(about.Descendants().Any(e => (string?)e.Attribute(X + "Name") == "AboutUpdateButton"), "The About card lost AboutUpdateButton.");

        // The gear is the last rail button, directly below Theme, with Theme's style and glyph size.
        var rail = Named(main, "RailButtons").Elements().Where(e => e.Attribute(X + "Name") != null).ToList();
        int theme = rail.FindIndex(e => (string?)e.Attribute(X + "Name") == "ThemeButton");
        Require(theme >= 0 && theme + 1 < rail.Count && (string?)rail[theme + 1].Attribute(X + "Name") == "SettingsButton",
            "SettingsButton does not follow ThemeButton on the rail.");
        var gear = rail[theme + 1];
        foreach (string attribute in new[] { "Style", "FontSize" })
            Require((string?)gear.Attribute(attribute) == (string?)rail[theme].Attribute(attribute), "The gear's " + attribute + " differs from Theme's.");
        Require((string?)gear.Attribute("Content") == "", "The gear is not glyph E713.");
        Require((string?)gear.Attribute("Click") == "SettingsButton_Click", "The gear does not open App Settings.");
        Require(gear.ToString().Contains("(Ctrl+,)"), "The gear's tooltip does not show Ctrl+,.");
        Require(MainWindow.RailEdgeNames.FirstOrDefault() == "SettingsButton", "The gear is not first in the rail's edge list.");

        // Ctrl+, is in the shortcut table and is taken before any field or the terminal sees it.
        string shortcuts = Read("Shell", "Shortcuts.cs");
        Require(System.Text.RegularExpressions.Regex.IsMatch(shortcuts, "\\(\"Ctrl \\+ ,\",\\s*\"Str_Settings_Title\",\\s*\"App\"\\)"),
            "The shortcut table lacks Ctrl + ,.");
        // Every heading the shortcut list draws has a shortcut under it; an empty category shows a bare heading.
        foreach (System.Text.RegularExpressions.Match group in System.Text.RegularExpressions.Regex.Matches(shortcuts,
                     "\\(\"(\\w+)\",\\s*\"Str_KS_\\w+\",\\s*(?:true|false)\\)"))
            Require(System.Text.RegularExpressions.Regex.IsMatch(shortcuts, "\"Str_\\w+\",\\s*\"" + group.Groups[1].Value + "\"\\)"),
                "The shortcut list has a " + group.Groups[1].Value + " heading with no shortcuts under it.");
        int comma = shortcuts.IndexOf("key == Key.OemComma && modifiers == ModifierKeys.Control", StringComparison.Ordinal);
        int terminal = shortcuts.IndexOf("bool inTerminal", StringComparison.Ordinal);
        Require(comma >= 0 && terminal > comma, "Ctrl+, is not handled ahead of the terminal and text-box checks.");
        Require(shortcuts.IndexOf("ShowAppSettings();", comma, StringComparison.Ordinal) is int call && call > comma && call < terminal,
            "Ctrl+, does not open App Settings.");

        // Each box in the window reaches the handler the About card's box used.
        string wiring = Read("Shell", "AppSettings.cs");
        foreach (string line in new[]
        {
            "dialog.StartupUpdateCheckBox.Click += AboutStartupUpdateCheck_Click;",
            "dialog.WhatsNewBox.Click += AboutWhatsNewCheck_Click;",
            "Mirror(dialog.StartupUpdateCheckBox, AboutStartupUpdateCheck);",
            "Mirror(dialog.WhatsNewBox, AboutWhatsNewCheck);",
            "Owner = this",
            "dialog.DbUpdateButton.Click += AboutDbUpdate_Click;",
            "_about.ShowVendorDb();",
            "dialog.CloseToTrayBox.IsChecked = App.GetSetting(KillerFamily.Shell.CloseToTray.SettingName) == \"1\";",
            "dialog.CloseToTrayBox.Click += (_, _) => App.SetSetting(KillerFamily.Shell.CloseToTray.SettingName,",
        })
            Require(wiring.Contains(line), "AppSettings.cs lacks: " + line);

        // Close to system tray: the main window attaches the family tray and asks it first on every close.
        string shell = Read("Shell", "MainWindow.xaml.cs");
        Require(shell.Contains("_tray = KillerFamily.Shell.CloseToTray.Attach(this, \"KillerScan\", Loc,"), "MainWindow does not attach CloseToTray.");
        int closing = shell.IndexOf("protected override void OnClosing(CancelEventArgs e)", StringComparison.Ordinal);
        int hide = shell.IndexOf("if (_tray?.HideInstead(e) == true)", StringComparison.Ordinal);
        int fade = shell.IndexOf("Anim.FadeOutAndClose(this, ref _closeFaded)", StringComparison.Ordinal);
        Require(closing >= 0 && hide > closing && fade > hide, "OnClosing does not ask the tray before the close fade.");
        // Linux asks its own half of the tray at the same point, and offers the box wherever the desktop has a tray.
        int keep = shell.IndexOf("if (_tray?.KeepRunning(e) == true) return;", StringComparison.Ordinal);
        Require(keep > closing && fade > keep, "OnClosing does not ask the Linux tray before the close fade.");
        int attach = shell.IndexOf("_tray = KillerFamily.Shell.CloseToTray.Attach(", StringComparison.Ordinal);
        Require(shell.LastIndexOf("#endif", attach, StringComparison.Ordinal) > shell.LastIndexOf("#if NET48", attach, StringComparison.Ordinal),
            "The tray is attached on Windows only.");
        Require(wiring.Contains("if (!KillerFamily.Shell.CloseToTray.Available) dialog.CloseToTrayBox.Visibility = Visibility.Collapsed;"),
            "App Settings does not follow whether the Linux desktop has a tray.");

        // The window: its title uses a hyphen, it is a plain window with no boxes around the settings,
        // the content sits 8px in from the sides in two columns 32px apart, as KillerPDF's: Behavior and
        // Switch discovery on the left, Startup and the vendor database on the right. Every box is a SettingsCheck row that
        // lights up under the pointer, labels wrap, and the only button is Close, at the right, docked
        // to the foot of the vendor database's column.
        var dialog = XDocument.Load(Path.Combine(root, "Controls", "AppSettingsDialog.xaml"));
        Require((string?)dialog.Root!.Attribute("Title") == "KillerScan - App Settings", "The window title is not \"KillerScan - App Settings\".");
        Require(Read("Controls", "AppSettingsDialog.xaml.cs").Contains("Title = \"KillerScan - \" + Loc(\"Str_Settings_Title\");"),
            "The window title is not built from Str_Settings_Title with a hyphen.");
        var body = Named(dialog, "SettingsBody");
        Require(body.Name.LocalName == "Grid" && (string?)body.Attribute("Margin") == "8,6,8,8", "The settings are not 8px from the window's sides and bottom and 6px under the title.");
        var widths = body.Descendants().Where(e => e.Name.LocalName == "ColumnDefinition").Select(e => (string?)e.Attribute("Width")).ToList();
        Require(widths.SequenceEqual(new[] { "*", "32", "*" }), "The settings are not two equal columns 32px apart.");
        Require(Named(dialog, "CloseButton").Attribute("IsDefault")?.Value == "True", "Close is not the default button.");
        string?[] HeadingsIn(XElement column) => column.Elements().Where(e => (string?)e.Attribute("Style") == "{StaticResource SettingsHeading}")
            .Select(e => (string?)e.Attribute("Text")).ToArray();
        var left = Named(dialog, "SettingsLeft");
        var right = Named(dialog, "SettingsRight");
        Require((string?)left.Attribute("Grid.Column") == "0" && (string?)right.Attribute("Grid.Column") == "2", "The columns are not in place.");
        Require(HeadingsIn(left).SequenceEqual(new[] { "{DynamicResource Str_Settings_Behavior}", "{DynamicResource Str_Settings_Switches}" }),
            "The left column is not Behavior, then Switch discovery.");
        Require(HeadingsIn(right).SequenceEqual(new[] { "{DynamicResource Str_Settings_Startup}", "{DynamicResource Str_Settings_VendorDb}" }),
            "The right column is not Startup, then the vendor database.");
        var rows = Named(dialog, "VendorDbRows").Elements().Select(e => (string?)e.Attribute(X + "Name")).ToArray();
        Require(rows.SequenceEqual(new[] { "DbInfoBlock", "DbStatusBlock", "DbUpdateButton" }),
            "The vendor database rows are not the info line, the status line, then the update button.");
        var update = Named(dialog, "DbUpdateButton");
        Require(update.Name.LocalName == "Button" && (string?)update.Attribute("Style") == "{StaticResource SurfaceButton}",
            "The vendor database update is not a SurfaceButton.");
        Require(left.Elements().Any(e => (string?)e.Attribute(X + "Name") == "CloseToTrayBox"), "Behavior lacks Close to system tray.");
        Require(left.Elements().Any(e => (string?)e.Attribute(X + "Name") == "AnimationsBox"), "Behavior lacks Animations.");
        Require(!body.Descendants().Any(e => e.Name.LocalName == "Border"), "The settings are boxed in again.");
        Require(!dialog.Descendants().Any(e => e.Name.LocalName == "Style" && (string?)e.Attribute(X + "Key") == "SettingsBox"),
            "The SettingsBox style is back.");
        string? Setter(XElement style, string property) => (string?)style.Elements()
            .Single(e => (string?)e.Attribute("Property") == property).Attribute("Value");
        var heading = dialog.Descendants().Single(e => e.Name.LocalName == "Style" && (string?)e.Attribute(X + "Key") == "SettingsHeading");
        Require(Setter(heading, "Margin") == "0,0,0,6", "The headings do not sit 6px above their settings.");
        var check = dialog.Descendants().Single(e => e.Name.LocalName == "Style" && (string?)e.Attribute(X + "Key") == "SettingsCheck");
        Require((string?)check.Attribute("BasedOn") == "{StaticResource ThemeCheck}", "SettingsCheck is not the ThemeCheck row.");
        foreach (var box in dialog.Descendants().Where(e => e.Name.LocalName == "CheckBox"))
        {
            Require(box.Descendants().Any(t => t.Name.LocalName == "TextBlock" && (string?)t.Attribute("TextWrapping") == "Wrap"),
                (string?)box.Attribute(X + "Name") + "'s label does not wrap.");
            Require((string?)box.Attribute("Style") == "{StaticResource SettingsCheck}" && box.Attribute("Margin") == null,
                (string?)box.Attribute(X + "Name") + " is not a SettingsCheck row.");
        }
        var footer = dialog.Descendants().Where(e => e.Name.LocalName == "Button" && (string?)e.Attribute("Style") != "{StaticResource OverlayCloseButton}"
            && (string?)e.Attribute(X + "Name") != "DbUpdateButton").ToList();
        Require(footer.Count == 1 && (string?)footer[0].Attribute("IsCancel") == "True" && (string?)footer[0].Attribute("HorizontalAlignment") == "Right"
                && footer[0].Parent == right && (string?)footer[0].Attribute("DockPanel.Dock") == "Bottom",
            "The only button is not Close at the right, docked under the vendor database, pressed by Escape.");

        // Every dialog caption shows the app icon on every theme, 98SE's plain caption included, pinned
        // to the band's top by TitleIconMargin (centering 27 in 32 lands on a half pixel), so it sits
        // as far down as DialogTitleBarPadding puts it in. The three settings captions sit inside the
        // 98SE frame as ConfirmDialog's does, and their plain titles read "KillerScan - Name".
        foreach (string file in new[] { "AppSettingsDialog", "HistorySettingsDialog", "TerminalFontDialog", "ConfirmDialog", "InputDialog", "FileDialog" })
        {
            var doc = XDocument.Load(Path.Combine(root, "Controls", file + ".xaml"));
            var icon = Named(doc, "TitleIcon");
            Require((string?)icon.Attribute("VerticalAlignment") == "Top" && (string?)icon.Attribute("Margin") == "{DynamicResource TitleIconMargin}",
                file + "'s caption icon is not pinned to TitleIconMargin's top.");
            Require(!icon.Ancestors().Any(a => ((string?)a.Attribute("Visibility") ?? "").Contains("DialogWordmarkVisibility")),
                file + "'s caption icon hides with the wordmark, so 98SE loses it.");
            if (file is "AppSettingsDialog" or "HistorySettingsDialog" or "TerminalFontDialog")
            {
                var row = Named(doc, "CaptionRow");
                // The row stands in the AppMark, which has the margin.
                var mark = row.Parent!;
                Require(mark.Name.LocalName == "AppMark" && mark.Attribute("VerticalAlignment") == null
                    && (string?)row.Attribute("VerticalAlignment") == "Stretch" && (string?)mark.Attribute("Margin") == "{DynamicResource DialogTitleBarPadding}",
                    file + "'s caption row does not fill the band from DialogTitleBarPadding.");
                Require((string?)mark.Parent!.Parent!.Attribute("Margin") == "{DynamicResource DialogCaptionInset}", file + "'s caption is not inside the 98SE frame.");
                var plain = row.Elements().Single(e => (string?)e.Attribute("Visibility") == "{DynamicResource DialogPlainTitleVisibility}");
                var runs = plain.Elements().Select(r => (string?)r.Attribute("Text")).ToArray();
                Require(runs.Length == 3 && runs[0] == "KillerScan" && runs[1] == " - ", file + "'s plain title is not \"KillerScan - Name\".");
                Require(doc.Descendants().Any(e => (string?)e.Attribute("BorderThickness") == "{DynamicResource DialogOuterBorderThickness}"),
                    file + " draws the card ring round the 98SE frame.");
            }
        }

        // 98SE: a SurfaceButton (the vendor database's Update) stands raised at rest, as Close does,
        // with OutlineButton's four bevel layers, and every one swaps on press so it sinks.
        string controls = Read("Controls", "Controls.xaml");
        int surface = controls.IndexOf("<Style x:Key=\"SurfaceButton\"", StringComparison.Ordinal);
        int surfaceEnd = controls.IndexOf("</Style>", surface, StringComparison.Ordinal);
        string surfaceStyle = controls.Substring(surface, surfaceEnd - surface);
        foreach (string layer in new[] { "rbLight", "rbDark", "rbInnerLight", "rbOuterDark" })
        {
            Require(surfaceStyle.Contains("x:Name=\"" + layer + "\""), "SurfaceButton lacks the " + layer + " bevel layer.");
            int pressed = surfaceStyle.IndexOf("<Trigger Property=\"IsPressed\"", StringComparison.Ordinal);
            Require(surfaceStyle.IndexOf("TargetName=\"" + layer + "\" Property=\"BorderBrush\"", pressed, StringComparison.Ordinal) > pressed,
                "SurfaceButton's " + layer + " does not change on press.");
        }

        // Every language carries the window's title and its three headings.
        var strings = Directory.GetFiles(Path.Combine(root, "Strings"), "*.xaml");
        Require(strings.Length > 1, "No string files found.");
        foreach (string file in strings)
        {
            var keys = XDocument.Load(file).Root!.Elements().Select(e => (string?)e.Attribute(X + "Key")).ToHashSet();
            foreach (string key in new[] { "Str_Settings_Title", "Str_Settings_Startup", "Str_Settings_Behavior", "Str_Settings_VendorDb",
                         "Str_About_CloseToTray", "Str_About_CloseToTrayHint", "Str_Tray_Open", "Str_Tray_Exit" })
                Require(keys.Contains(key), Path.GetFileName(file) + " lacks " + key + ".");
        }

        Console.WriteLine("PASS: App Settings holds the app-wide settings, opens from Ctrl+, and the gear, and follows the dialog spacing.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
