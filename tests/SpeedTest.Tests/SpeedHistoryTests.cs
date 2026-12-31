using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using KillerScan.Engine;
using KillerScan.Features.Cli;
using KillerScan.Services;

/// <summary>
/// Saved speed tests: a file of their own that earlier versions leave alone, the history setting counted apart from the scans,
/// Places that carry them to another PC, and the command that saves one and the one that lists them.
/// </summary>
internal static class SpeedHistoryTests
{
    internal static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "KillerScan-speed-history-" + Guid.NewGuid().ToString("N"));
        string previous = LocationService.Root;
        try
        {
            Store(Path.Combine(root, "store"));
            Transfer(Path.Combine(root, "transfer"));
            LocationService.Root = Path.Combine(root, "cli");
            Command(LocationService.Root);
            Console.WriteLine("PASS: speed tests are saved, kept, moved and listed apart from the scans.");
        }
        finally
        {
            LocationService.Root = previous;
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static void Require(bool ok, string what) { if (!ok) throw new Exception(what); }

    private static SavedSpeedTest Test(DateTimeOffset at, double down = 412.3, string server = "https://speed.killerscan.net/") =>
        new() { StartedAt = at, Endpoint = server, DownloadMbps = down, UploadMbps = 38.6, Source = "KillerScan" };

    private static void Store(string root)
    {
        var catalog = new LocationCatalog(root);
        catalog.Load("Unassigned");
        Require(catalog.Create("Office", out var office) && office != null, "The test Place could not be created.");
        var data = catalog.Open(office!);
        string folder = catalog.DirectoryFor(office!), history = Path.Combine(folder, "history.json"), speeds = Path.Combine(folder, "speedtests.json");
        var device = new NetworkDevice { IpAddress = "192.0.2.5", MacAddress = "00:00:5E:00:53:05" };
        data.History.Record("192.0.2.0/24", [device]);
        data.History.Record("192.0.2.0/24", [device]);
        string scansBefore = File.ReadAllText(history);
        var now = DateTimeOffset.Now;

        Require(data.SpeedTests.Add(Test(now.AddHours(-2)), data.History.Retention, out bool added) == AdoptResult.Saved && added, "A finished speed test is saved.");
        Require(data.SpeedTests.Add(Test(now.AddHours(-2)), data.History.Retention, out added) == AdoptResult.Saved && !added
            && data.SpeedTests.Tests.Count == 1, "The same test sent twice is there once.");
        Require(File.Exists(speeds) && File.ReadAllText(history) == scansBefore, "A speed test goes to its own file and leaves the scans' file alone.");
        Require(!LocationData.StoreFiles.Contains("speedtests.json"), "Speed tests are not one of the files an earlier version checks an export for.");
        Require(data.History.Compare(data.History.Entries.Last()).Previous != null
            && data.History.Compare(data.History.Entries.Last()).Previous!.Speed == null, "A speed test is never a scan's baseline.");

        // Counted apart: the latest two are two scans and two tests.
        for (int i = 1; i < 5; i++) data.SpeedTests.Add(Test(now.AddMinutes(-10 * i), 100 + i), data.History.Retention, out _);
        data.History.Record("192.0.2.0/24", [device]);
        (int Scans, int Tests) asked = default;
        Require(!data.ApplyRetention(new(HistoryRetentionMode.Count, 2), (scans, tests) => { asked = (scans, tests); return false; })
            && asked == (1, 3) && data.SpeedTests.Tests.Count == 5 && data.History.Entries.Count == 3,
            "The confirmation counts scans and speed tests, and No deletes neither. Asked: " + asked);
        Require(data.ApplyRetention(new(HistoryRetentionMode.Count, 2), (_, _) => true)
            && data.History.Entries.Count == 2 && data.SpeedTests.Tests.Select(test => test.DownloadMbps).OrderBy(mbps => mbps).SequenceEqual(new double?[] { 101, 102 }),
            "Keeping the latest two keeps the newest two of each.");
        asked = (-1, -1);
        Require(!data.ApplyRetention(new(HistoryRetentionMode.Count, 1), (scans, tests) => { asked = (scans, tests); return false; }) && asked == (1, 1),
            "Every setting that deletes is confirmed.");
        data.History.Remove(data.History.Entries[0]);
        asked = (-1, -1);
        Require(!data.ApplyRetention(new(HistoryRetentionMode.Count, 1), (scans, tests) => { asked = (scans, tests); return false; }) && asked == (0, 1)
            && data.SpeedTests.Tests.Count == 2, "It is confirmed when only speed tests would go, too.");
        data.ApplyRetention(new(HistoryRetentionMode.Time, Days: 30), (_, _) => true);
        Require(data.SpeedTests.Add(Test(now.AddDays(-40)), data.History.Retention, out added) == AdoptResult.NotRetained && !added
            && data.SpeedTests.Tests.Count == 2, "A test the setting would delete at once is refused, not lost.");

        // One changed from outside is seen and read again, by an open window.
        Require(!data.SpeedTests.ChangedOnDisk && !data.History.ChangedOnDisk, "Nothing changed yet.");
        var other = catalog.Open(office!);
        other.SpeedTests.Add(Test(now.AddMinutes(-1), 555), other.History.Retention, out _);
        other.History.Record("192.0.2.0/24", [device]);
        Require(data.SpeedTests.ChangedOnDisk && data.History.ChangedOnDisk, "Another program's test and scan are noticed.");
        data.SpeedTests.Reload(); data.History.Reload();
        Require(data.SpeedTests.Tests.Any(test => test.DownloadMbps == 555) && !data.SpeedTests.ChangedOnDisk && !data.History.ChangedOnDisk, "They are read again.");

        var named = data.SpeedTests.Tests.First(test => test.DownloadMbps == 555);
        Require(data.SpeedTests.Rename(named, "After the new cable") && catalog.Open(office!).SpeedTests.Tests.Any(test => test.Name == "After the new cable"), "A test can be named.");
        Require(data.SpeedTests.Remove(named) && data.SpeedTests.Tests.All(test => test.DownloadMbps != 555), "A test can be deleted.");

        // A damaged file is refused and left as it is.
        File.WriteAllText(speeds, "{broken");
        var damaged = catalog.Open(office!);
        Require(damaged.SpeedTests.Error != null && damaged.SpeedTests.Add(Test(now), damaged.History.Retention, out _) == AdoptResult.Failed
            && File.ReadAllText(speeds) == "{broken", "A file that can't be read is never written over.");
        Require(damaged.History.LoadError == null && damaged.History.Entries.Count > 0, "The scans don't depend on it.");

        var temporary = LocationData.Temporary();
        Require(!temporary.KeepsSpeedTests && data.KeepsSpeedTests, "While nothing is being saved, speed tests aren't either.");
    }

    private static void Transfer(string root)
    {
        var catalog = new LocationCatalog(root);
        catalog.Load("Unassigned");
        catalog.Create("Home", out var home);
        var data = catalog.Open(home!);
        data.History.Record("192.0.2.0/24", [new NetworkDevice { IpAddress = "192.0.2.5", MacAddress = "00:00:5E:00:53:05" }]);
        data.SpeedTests.Add(Test(DateTimeOffset.Now.AddHours(-1)), data.History.Retention, out _);
        byte[] bytes = LocationTransfer.Export(home!, catalog.DirectoryFor(home!), includeUsernames: false);
        using (var json = JsonDocument.Parse(bytes))
        {
            var file = json.RootElement;
            Require(file.GetProperty("Version").GetInt32() == 1 && !file.GetProperty("Files").TryGetProperty("speedtests.json", out _)
                && file.GetProperty("SpeedTests").GetProperty("Tests").GetArrayLength() == 1,
                "An export carries the speed tests beside its files, where 1.9.0 to 2.0.2 skip them.");
        }
        Require(LocationTransfer.Import(catalog, bytes, out var copy, out string? error) && catalog.Open(copy!).SpeedTests.Tests.Single().DownloadMbps == 412.3
            && catalog.Open(copy!).History.Entries.Count == 1, "An import brings the speed tests along: " + error);

        catalog.Create("Empty", out var empty);
        Require(!Encoding.UTF8.GetString(LocationTransfer.Export(empty!, catalog.DirectoryFor(empty!), false)).Contains("SpeedTests"),
            "A Place without speed tests exports as before.");
        int before = catalog.Items.Count;
        foreach (string bad in new[] { "5", "{\"Version\":1,\"Tests\":7}", "{\"Version\":2,\"Tests\":[]}" })
            Require(!LocationTransfer.Import(catalog, Encoding.UTF8.GetBytes("{\"Format\":\"KillerScan.Location\",\"Version\":1,\"Name\":\"X\",\"Files\":{},\"SpeedTests\":" + bad + "}"), out _, out _)
                && catalog.Items.Count == before, "An import with unusable speed tests is refused and adds nothing: " + bad);
    }

    private static void Command(string root)
    {
        var catalog = new LocationCatalog(root);
        catalog.Load("Unassigned");
        catalog.Create("Office", out var office);
        catalog.Create("Lab", out var lab);
        var gateway = CliRunner.CurrentGateway;
        string file = Path.Combine(root, "result.json");
        var started = DateTimeOffset.Now.AddMinutes(-5);
        JsonObject Result() => new()
        {
            ["startedAt"] = started.ToString("o"), ["endpoint"] = "https://speed.cloudflare.com", ["downloadMbps"] = 91.4, ["uploadMbps"] = 40.2,
            ["idleLatencyMs"] = 12.1, ["jitterMs"] = 0.8, ["downloadLoadedLatencyMs"] = null, ["uploadLoadedLatencyMs"] = 31.5, ["elapsedSeconds"] = 22.4,
            ["downloadStreams"] = 2, ["uploadStreams"] = 2, ["completed"] = true, ["source"] = "KillerMCP"
        };
        void Write(JsonNode node) => File.WriteAllText(file, node.ToJsonString());
        int Count(LocationInfo? place) => catalog.Open(place!).SpeedTests.Tests.Count;
        try
        {
            // The network is a stand-in: no router is asked, and no speed is measured.
            CliRunner.CurrentGateway = () => throw new Exception("A named Place needs no look at the network.");
            Write(Result());
            var saved = Speed("/record", file, "/location", "office", "/json");
            Require(saved.Code == 0, "speedtest --record saves a finished test: exit " + saved.Code + " " + saved.Err);
            using (var json = JsonDocument.Parse(saved.Out))
                Require(json.RootElement.GetProperty("location").GetString() == "Office" && json.RootElement.GetProperty("added").GetBoolean(),
                    "It says which Place it went to: " + saved.Out);
            var kept = catalog.Open(office!).SpeedTests.Tests.Single();
            Require(kept.StartedAt == started && kept.StartedAt.Offset == started.Offset && kept.DownloadMbps == 91.4 && kept.DownloadLoadedLatencyMs == null
                && kept.UploadLoadedLatencyMs == 31.5 && kept.DownloadStreams == 2 && kept.Source == "KillerMCP" && kept.BytesTransferred == null
                && kept.Endpoint == "https://speed.cloudflare.com/", "Every value is kept, with its own time.");
            var twice = Speed("/record", file, "/location", "Office", "/json");
            Require(twice.Code == 0 && Count(office) == 1 && twice.Out.Contains("\"added\":false") && twice.Out.Contains("\"location\":\"Office\""),
                "Sent twice, it is saved once and still succeeds: " + twice.Out + twice.Err);

            // Without a Place, this network's router picks it, and nothing is guessed.
            CliRunner.CurrentGateway = () => "00:00:5E:00:53:01";
            started = started.AddMinutes(1);
            Write(Result());
            var none = Speed("/record", file, "/json");
            Require(none.Code == 3 && none.Err.Length > 0 && none.Out.Length == 0 && Count(office) == 1 && Count(lab) == 0, "With no Place for this network nothing is saved: " + none.Code + none.Err);
            catalog.AddGatewayMac(lab!.Id, "00-00-5E-00-53-01");
            var routed = Speed("/record", file, "/json");
            Require(routed.Code == 0 && routed.Out.Contains("\"location\":\"Lab\"") && Count(lab) == 1, "The Place that knows this router gets it: " + routed.Out + routed.Err);
            catalog.AddGatewayMac(office!.Id, "00-00-5E-00-53-01");
            started = started.AddMinutes(1);
            Write(Result());
            var two = Speed("/record", file, "/json");
            Require(two.Code == 3 && two.Err.Contains("Lab") && two.Err.Contains("Office") && Count(lab) == 1 && Count(office) == 1, "When two Places know the router it saves nothing and names them: " + two.Err);
            CliRunner.CurrentGateway = () => "";
            Require(Speed("/record", file).Code == 3, "Without a router to go by it saves nothing.");

            // A bad file or bad words save nothing and end with 2.
            void Refused(string what, Action<JsonObject> change)
            {
                var node = Result();
                change(node);
                Write(node);
                var answer = Speed("/record", file, "/location", "Office", "/json");
                Require(answer.Code == 2 && answer.Err.Length > 0 && Count(office) == 1, "Refused with a reason: " + what + ", got " + answer.Code + " " + answer.Err);
            }
            Refused("no start time", node => node.Remove("startedAt"));
            Refused("a start time without its offset", node => node["startedAt"] = "2026-12-29T10:00:00");
            Refused("a start time in the future", node => node["startedAt"] = DateTimeOffset.Now.AddDays(3).ToString("o"));
            Refused("no server", node => node.Remove("endpoint"));
            Refused("a server that is no address", node => node["endpoint"] = "somewhere");
            Refused("neither speed", node => { node["downloadMbps"] = null; node.Remove("uploadMbps"); });
            Refused("a negative speed", node => node["uploadMbps"] = -1);
            Refused("a speed in words", node => node["downloadMbps"] = "fast");
            File.WriteAllText(file, "[]");
            Require(Speed("/record", file, "/location", "Office").Code == 2, "A file that holds no result is refused.");
            File.WriteAllText(file, "{broken");
            Require(Speed("/record", file, "/location", "Office").Code == 2, "A broken file is refused.");
            Require(Speed("/record", Path.Combine(root, "missing.json"), "/location", "Office").Code == 2, "A missing file is refused.");
            Write(Result());
            Require(Speed("/record", file, "/location", "Nowhere").Code == 2, "An unknown Place is refused.");
            Require(Speed("/location", "Office").Code == 2, "A Place without a result to save is refused, and no test runs.");
            var half = Result();
            half["uploadMbps"] = null; half["completed"] = false;
            Write(half);
            Require(Speed("/record", file, "/location", "Office").Code == 0 && catalog.Open(office).SpeedTests.Tests.Any(test => test.UploadMbps == null && !test.Completed),
                "One direction is enough.");

            // The history setting is the Place's own: a test too old for it is not written and lost.
            catalog.Open(lab).History.ApplyRetention(new(HistoryRetentionMode.Time, Days: 1), _ => true);
            var old = Result();
            old["startedAt"] = DateTimeOffset.Now.AddDays(-2).ToString("o");
            Write(old);
            var late = Speed("/record", file, "/location", "Lab");
            Require(late.Code == 1 && late.Err.Length > 0 && Count(lab) == 1, "A test the history setting would delete is refused: " + late.Code + late.Err);

            // The history command lists tests among the scans, marked, and gives their figures.
            catalog.Open(office).History.Record("192.0.2.0/24", [new NetworkDevice { IpAddress = "192.0.2.5", MacAddress = "00:00:5E:00:53:05" }]);
            var list = Call(CliRunner.RunHistory, "/location", "Office", "/json");
            using (var json = JsonDocument.Parse(list.Out))
            {
                var rows = json.RootElement.EnumerateArray().ToList();
                Require(rows.Count == 3 && rows[0].GetProperty("kind").GetString() == "scan" && rows[0].GetProperty("speed").ValueKind == JsonValueKind.Null
                    && rows[0].GetProperty("devices").GetInt32() == 1 && rows[2].GetProperty("kind").GetString() == "speedtest"
                    && rows[2].GetProperty("speed").GetProperty("downloadMbps").GetDouble() == 91.4 && rows[2].GetProperty("devices").GetInt32() == 0
                    && rows[2].GetProperty("target").GetString() == "speed.cloudflare.com" && rows[1].GetProperty("completion").GetString() == "Partial",
                    "history /json marks and lists the speed tests: " + list.Out + list.Err);
            }
            var text = Call(CliRunner.RunHistory, "/location", "Office");
            Require(text.Code == 0 && text.Out.Contains("91.4") && text.Out.Contains("peed test"), "The list shows them in words: " + text.Out);
            var one = Call(CliRunner.RunHistory, "3", "/location", "Office", "/json");
            using (var json = JsonDocument.Parse(one.Out))
                Require(json.RootElement.GetProperty("kind").GetString() == "speedtest" && json.RootElement.GetProperty("speed").GetProperty("source").GetString() == "KillerMCP"
                    && json.RootElement.GetProperty("devices").GetArrayLength() == 0, "One test by its number: " + one.Out + one.Err);
            var shown = Call(CliRunner.RunHistory, "3", "/location", "Office");
            Require(shown.Code == 0 && shown.Out.Contains("Download") && shown.Out.Contains("91.4 Mbps") && shown.Out.Contains("KillerMCP"), "And in words: " + shown.Out + shown.Err);
            foreach (string[] words in new[] { new[] { "3", "/compare" }, ["3", "/csv"], ["3", "/html"], ["3", "/export", Path.Combine(root, "x.csv")] })
            {
                var refused = Call(CliRunner.RunHistory, [.. words, "/location", "Office"]);
                Require(refused.Code == 2 && refused.Err.Contains("speed test") && refused.Out.Length == 0, "A speed test has no devices to compare or export: " + string.Join(" ", words) + " " + refused.Err);
            }
            Require(!File.Exists(Path.Combine(root, "x.csv")), "Nothing was exported.");

            // Scripts from before speed tests were saved take run 1 as the latest scan. It still is, with a newer test there.
            catalog.Open(office).SpeedTests.Add(Test(DateTimeOffset.Now.AddMinutes(1), 77), catalog.Open(office).History.Retention, out _);
            var latest = Call(CliRunner.RunHistory, "1", "/location", "Office", "/csv");
            Require(latest.Code == 0 && latest.Out.Contains("192.0.2.5"), "Run 1 is the latest scan: " + latest.Code + latest.Out + latest.Err);
            using (var json = JsonDocument.Parse(Call(CliRunner.RunHistory, "/location", "Office", "/json").Out))
            {
                var rows = json.RootElement.EnumerateArray().ToList();
                Require(rows[0].GetProperty("kind").GetString() == "scan" && rows.Skip(1).All(row => row.GetProperty("kind").GetString() == "speedtest")
                    && rows[1].GetProperty("speed").GetProperty("downloadMbps").GetDouble() == 77, "The speed tests come after the scans, newest first.");
            }

            // Speed tests that can't be read are said to be missing. The scans are all there.
            File.WriteAllText(Path.Combine(root, "locations", lab.Id, SpeedTestStore.FileName), "{broken");
            var partly = Call(CliRunner.RunHistory, "/json");
            using (var json = JsonDocument.Parse(partly.Code == 0 ? partly.Out : "[]"))
                Require(partly.Code == 0 && partly.Err.Contains("Lab") && json.RootElement.EnumerateArray().Any(row => row.GetProperty("kind").GetString() == "scan"),
                    "A damaged speed test file takes no scan away: " + partly.Code + partly.Err);
        }
        finally { CliRunner.CurrentGateway = gateway; }
    }

    private static (int Code, string Out, string Err) Speed(params string[] words) => Call(CliRunner.RunSpeedTest, words);

    private static readonly string[] Flags = ["/json", "/csv", "/html", "/table", "/compare"];

    private static (int Code, string Out, string Err) Call(Func<List<string>, Dictionary<string, string>, TextWriter, TextWriter, int> command, params string[] words)
    {
        var positionals = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < words.Length; i++)
        {
            if (!words[i].StartsWith("/", StringComparison.Ordinal)) { positionals.Add(words[i]); continue; }
            options[words[i]] = Flags.Contains(words[i]) ? "" : words[++i];
        }
        var @out = new StringWriter();
        var err = new StringWriter();
        int code = command(positionals, options, @out, err);
        return (code, @out.ToString().Trim(), err.ToString().Trim());
    }
}
