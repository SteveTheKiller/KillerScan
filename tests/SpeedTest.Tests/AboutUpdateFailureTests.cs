using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using KillerScan.Features.About;
using KillerScan.Services;

/// <summary>
/// A downloaded update that fails its checksum or signature is refused, and the releases page is
/// no remedy for that, so About says so instead of treating it like a network blip. A helper that
/// could not start offers the releases page, except after a declined UAC prompt, which is the
/// user's own answer. Every language carries both messages.
/// </summary>
internal static class AboutUpdateFailureTests
{
    internal static void Run()
    {
        Require(!AboutController.OffersManualDownload(new Win32Exception(1223)),
            "A declined UAC prompt does not offer the releases page.");
        Require(AboutController.OffersManualDownload(new IOException("The update helper did not start.")),
            "A helper that could not start offers the releases page.");

        // The dialog is translated, so the reason in it is a number or Windows' own text, never an English sentence of ours.
        Require(AboutController.FailureDetail(new UpdateCopyException(1625)) == "1625", "A new version that stopped gives its code.");
        Require(AboutController.FailureDetail(new UpdateHelperException(5)) == "5", "So does the administrator's step.");
        Require(AboutController.FailureDetail(new UpdateCopyException(1618)) == new Win32Exception(1618).Message, "Windows explains 1618 well.");
        Require(AboutController.FailureDetail(new UpdateCopyException(null)) == new Win32Exception(1460).Message, "A new version that hung timed out.");
        Require(AboutController.FailureDetail(new IOException("The disk is full.")) == "The disk is full.", "Any other failure keeps its text.");

        string dir = TestRepository.Find().FullName;
        Require(File.Exists(Path.Combine(dir, "Strings", "en-US.xaml")), "The string tables are found.");
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var tables = Directory.GetFiles(Path.Combine(dir, "Strings"), "*.xaml");
        int languages = Enum.GetValues(typeof(KillerScan.Services.Locale)).Length;
        Require(tables.Length == languages, $"Every one of the {languages} languages has a string table, found {tables.Length}.");
        foreach (var table in tables)
        {
            var strings = XDocument.Load(table).Descendants()
                .Where(e => e.Attribute(x + "Key") != null)
                .ToDictionary(e => (string)e.Attribute(x + "Key")!, e => e.Value);
            string name = Path.GetFileName(table);
            Require(strings.TryGetValue("Str_About_UpdateNotVerified", out var refused) && refused.Trim().Length > 0,
                name + " says a refused update was not installed.");
            Require(strings.TryGetValue("Str_About_UpdateHandoffFailed", out var failed) && failed.Contains("{0}"),
                name + " says the update could not start and shows the reason.");
            foreach (var (key, takesText) in new[] { ("Str_About_CheckFailed", false), ("Str_About_AlreadyUpdated", true),("Str_UpdateResult_Failed", true),
                ("Str_UpdateResult_StillOn", true), ("Str_UpdateResult_StepLeft", true), ("Str_UpdateResult_Report", false), ("Str_UpdateResult_Page", false) })
                Require(strings.TryGetValue(key, out var text) && text.Trim().Length > 0 && text.Contains("{0}") == takesText,
                    name + " has " + key + ".");
            Require(strings["Str_About_AlreadyUpdated"].Contains("{1}") && strings.TryGetValue("Str_Tray_Exit", out var exit) && exit.Trim().Length > 0,
                name + " says which command ends an app that stays in the notification area.");
        }
        Console.WriteLine("PASS: About reports a refused update and a failed hand-off in every language.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
