using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The What's new card (Shell/WhatsNew.cs) shows the running version's changelog once after an
/// update, read from the CHANGELOG.md the app embeds. These pin the parser against the real
/// changelog and the card's markup and strings. Reads the source only.
/// </summary>
internal static class WhatsNewTests
{
    internal static void Run()
    {
        CurrentVersionHasNotes();
        ChangelogIsEmbedded();
        ParsesSummarySectionsAndContinuationLines();
        AnyOtherLevelTwoHeadingEndsTheVersion();
        NewerComparesVersionsNotText();
        CardAndStringsAreThere();
        AnUndatedVersionIsUnreleased();
        Console.WriteLine("PASS: What's new card regression suite (7 selected).");
    }

    private static void AnUndatedVersionIsUnreleased()
    {
        const string log = "# Log\n\n## [2.0.2] - Unreleased\n\n- New.\n\n## [2.0.1] - 2026-12-22\n\n- It said Unreleased once.\n\n## [1.1.3]\n\n- Old.\n";
        foreach (var (version, unreleased) in new[] { ("2.0.2", true), ("2.0.1", false), ("1.1.3", false), ("3.0.0", false) })
            Require(WhatsNewBuild.SaysUnreleased(log, version) == unreleased, version + (unreleased ? " is unreleased." : " counts as released."));
        Require(!WhatsNewBuild.SaysUnreleased("", "2.0.2"), "A build with no changelog counts as released.");
        Require(WhatsNewBuild.IsUnreleased(typeof(AppInfo).Assembly, "0.0.1"), "A build with its debug file beside it is a test build, whatever its changelog says.");
    }

    private static void CurrentVersionHasNotes()
    {
        string root = TestRepository.Find().FullName;
        string version = Regex.Match(File.ReadAllText(Path.Combine(root, "KillerScan.csproj")), @"<Version>([^<]+)</Version>").Groups[1].Value;
        ReleaseNotes? notes = ReleaseNotes.FromChangelog(File.ReadAllText(Path.Combine(root, "CHANGELOG.md")), version);
        Require(notes != null && notes.Sections.Count > 0, "CHANGELOG.md has notes for the csproj version " + version + ".");
        foreach (var section in notes!.Sections)
            Require(ReleaseNotes.HeadingKey(section.Heading) != null, "The heading \"" + section.Heading + "\" has a translated key.");
        // Two bullets run together ("shows it.- While") would read as one in the card.
        foreach (string item in notes.Sections.SelectMany(s => s.Items))
            Require(!Regex.IsMatch(item, @"\.- \S"), "No two bullets run together: " + item);
    }

    private static void ChangelogIsEmbedded()
    {
        string csproj = File.ReadAllText(Path.Combine(TestRepository.Find().FullName, "KillerScan.csproj"));
        Require(csproj.IndexOf("<EmbeddedResource Include=\"CHANGELOG.md\" LogicalName=\"CHANGELOG.md\" />", StringComparison.Ordinal) >= 0,
            "KillerScan.csproj embeds CHANGELOG.md under its plain name.");
        Require(ReleaseNotes.LoadEmbedded(typeof(ReleaseNotes).Assembly, AppInfo.Version) != null,
            "The built app carries notes for its own version.");
    }

    private static void ParsesSummarySectionsAndContinuationLines()
    {
        const string log = "# Log\n\n## [2.0.0] - Unreleased\n\nA summary\nover two lines.\n\n### Fixed\n\n- One [link](http://x) and **bold**.\n  carried on.\n- Two `code`.\n\n### Added\n\n- Three.\n\n## [1.0.0] - 2026-01-01\n\n### Fixed\n\n- Old.\n";
        ReleaseNotes notes = ReleaseNotes.FromChangelog(log, "v2.0.0-pre+abc")!;
        Require(notes.Version == "2.0.0", "The version is normalized.");
        Require(notes.Summary == "A summary over two lines.", "The summary paragraph joins its lines.");
        Require(notes.Sections.Select(s => s.Heading).SequenceEqual(new[] { "Fixed", "Added" }), "Sections keep the changelog's order.");
        Require(notes.Sections[0].Items.SequenceEqual(new[] { "One link and bold. carried on.", "Two code." }),
            "Links keep their text, emphasis drops, and continuation lines join their bullet.");
        Require(ReleaseNotes.FromChangelog(log, "3.0.0") == null, "A version with no section has no notes.");
    }

    private static void AnyOtherLevelTwoHeadingEndsTheVersion()
    {
        const string log = "## [1.0.0] - 2026-01-01\n\n### Fixed\n\n- New.\n\n## Previously released as KillerFind\n\n- Old.\n";
        Require(ReleaseNotes.FromChangelog(log, "1.0.0")!.Sections.Single().Items.SequenceEqual(new[] { "New." }),
            "Any other level-two heading ends the version.");
    }

    private static void NewerComparesVersionsNotText()
    {
        foreach (var (current, seen, newer) in new (string, string?, bool)[]
        {
            ("1.9.8", "1.9.7", true), ("1.9.8", "1.9.8", false), ("1.9.7", "1.9.8", false),
            ("1.10.0", "1.9.8", true), ("1.9.8", null, true), ("1.9.8", "garbage", true),
        })
            Require(ReleaseNotes.IsNewer(current, seen) == newer, "IsNewer(" + current + ", " + (seen ?? "null") + ") is " + newer + ".");
    }

    private static void CardAndStringsAreThere()
    {
        string root = TestRepository.Find().FullName;
        string xaml = File.ReadAllText(Path.Combine(root, "Shell", "MainWindow.xaml"));
        foreach (string name in new[] { "WhatsNewOverlay", "WhatsNewTitle", "WhatsNewList", "WhatsNewScroller", "WhatsNewShowCheck" })
            Require(xaml.IndexOf("x:Name=\"" + name + "\"", StringComparison.Ordinal) >= 0, "MainWindow.xaml names " + name + ".");
        string[] keys = { "Str_WhatsNew_Title", "Str_WhatsNew_GotIt", "Str_WhatsNew_ShowAfterUpdates", "Str_WhatsNew_Security",
            "Str_WhatsNew_Fixed", "Str_WhatsNew_Changed", "Str_WhatsNew_Added", "Str_WhatsNew_Removed", "Str_WhatsNew_Deprecated" };
        foreach (string file in Directory.GetFiles(Path.Combine(root, "Strings"), "*.xaml"))
        {
            string text = File.ReadAllText(file);
            foreach (string key in keys)
                Require(text.IndexOf("x:Key=\"" + key + "\"", StringComparison.Ordinal) >= 0, Path.GetFileName(file) + " has " + key + ".");
            Require(Regex.Match(text, "x:Key=\"Str_WhatsNew_Title\">([^<]*)<").Groups[1].Value.IndexOf("{0}", StringComparison.Ordinal) >= 0,
                Path.GetFileName(file) + "'s What's new title carries {0}.");
        }
    }

    private static void Require(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException("Failed: " + what);
    }
}
