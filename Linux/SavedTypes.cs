using System.Text.Json;
using System.Text.Json.Serialization;
using KillerScan.Features.Cli;
using KillerScan.Services;
namespace KillerFamily.Compat;

/// <summary>Every type the app saves, then every report the command line prints as JSON. Native builds cannot work these out at run time.</summary>
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(List<ScanHistoryEntry>))]
[JsonSerializable(typeof(HistoryArchive.HistoryFile))]
[JsonSerializable(typeof(LocationCatalog.CatalogFile))]
[JsonSerializable(typeof(DevicePreferenceStore.DevicePreferenceData))]
[JsonSerializable(typeof(List<ScanProfile>))]
[JsonSerializable(typeof(LocationTransfer.TransferFile))]
[JsonSerializable(typeof(KillerScan.Terminal.TerminalControl.FontPreference))]
[JsonSerializable(typeof(List<NetworkDevice>))]
[JsonSerializable(typeof(NetworkReport))]
[JsonSerializable(typeof(List<LocationReport>))]
[JsonSerializable(typeof(VendorReport))]
[JsonSerializable(typeof(List<RunReport>))]
[JsonSerializable(typeof(SavedRunReport))]
[JsonSerializable(typeof(CompareReport))]
[JsonSerializable(typeof(PingReport))]
[JsonSerializable(typeof(TraceReport))]
[JsonSerializable(typeof(DiagnoseReport))]
[JsonSerializable(typeof(WatchReport))]
[JsonSerializable(typeof(SpeedReport))]
[JsonSerializable(typeof(SpeedSavedReport))]
[JsonSerializable(typeof(SpeedTestStore.SpeedTestFile))]
internal sealed partial class SavedTypes : JsonSerializerContext;

/// <summary>The --json-check start option: every saved type written, read back and written again.</summary>
internal static class SavedTypesCheck
{
    internal static void Run()
    {
        void Same<T>(string name, T value) { string a = JsonSerializer.Serialize(value); string b = JsonSerializer.Serialize(JsonSerializer.Deserialize<T>(a)!); Console.WriteLine($"JSON {name} {(a == b ? "ok" : "DIFFERS")} {a.Length}"); }
        Same("logins", new Dictionary<string, string> { ["a"] = "b" });
        Same("catalog", new LocationCatalog.CatalogFile());
        Same("preferences", new DevicePreferenceStore.DevicePreferenceData());
        Same("profiles", new List<ScanProfile> { new() });
        Same("transfer", new LocationTransfer.TransferFile { Version = 1, Files = new() { ["x"] = JsonDocument.Parse("{\"n\":1}").RootElement } });
        // How sure a type is and what a port showed are words here, as they are on Windows, not the numbers behind them.
        string scan = CliRunner.Render("json", [new() { IpAddress = "192.0.2.1", Recognition = new() { Confidence = RecognitionConfidence.Medium }, Access = [new() { Evidence = AccessEvidence.SshBanner }] }], "", "dark", noHeader: true);
        Console.WriteLine($"JSON scan {(scan.Contains("\"Confidence\": \"Medium\"") && scan.Contains("\"Evidence\": \"SshBanner\"") ? "ok" : "DIFFERS")} {scan.Length}");
        // Files the ordinary .NET build saved, read and written back here, must come out byte for byte.
        foreach (string path in Directory.GetFiles(AppDataFolder.Path, "*.json"))
        {
            string text = File.ReadAllText(path), back = Path.GetFileName(path) == "history.json"
                ? JsonSerializer.Serialize(JsonSerializer.Deserialize<HistoryArchive.HistoryFile>(text)!, new JsonSerializerOptions { WriteIndented = true })
                : JsonSerializer.Serialize(JsonSerializer.Deserialize<DevicePreferenceStore.DevicePreferenceData>(text)!, new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine($"JSON {Path.GetFileName(path)} {(back == text ? "identical" : "DIFFERS")} {text.Length}");
        }
    }
}
