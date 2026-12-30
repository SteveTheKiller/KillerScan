using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KillerScan.Features.Cli
{
    /// <summary>
    /// Writes what the commands print for /json. Every report is a named type with a line of its own in Linux/SavedTypes.cs,
    /// because a native build cannot look up the properties of an unnamed one while it runs.
    /// </summary>
    internal static class CliReports
    {
        // Scripts and KillerMCP read these texts. A property is printed under its own name with a small first letter, in the
        // order it is declared here, so renaming or moving one changes what they get.
        private static readonly JsonSerializerOptions Line = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        private static readonly JsonSerializerOptions Page = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

        internal static string OnOneLine<T>(T report) => JsonSerializer.Serialize(report, Line);
        internal static string Indented<T>(T report) => JsonSerializer.Serialize(report, Page);
    }

    internal sealed record NetworkReport(string Interface, string Adapter, string LocalIp, string Subnet, string Gateway, string Dns, bool Wireless, long LinkSpeed);

    internal sealed record LocationReport(string Id, string Name, string Customer, string LastTargets, string LastAdapter);

    internal sealed record VendorReport(string Mac, string Vendor, bool Known);

    /// <summary>One line of the history list.</summary>
    internal sealed record RunReport(int Number, string ScannedAt, string Location, string Target, string Name, int Devices, string Completion, string Adapter,
        string Kind, SavedSpeedReport? Speed);

    /// <summary>What a saved speed test measured. Speed is null for a scan, whose Kind is "scan" and not "speedtest".</summary>
    internal sealed record SavedSpeedReport(string Endpoint, double? DownloadMbps, double? UploadMbps, double? IdleLatencyMs, double? JitterMs,
        double? DownloadLoadedLatencyMs, double? UploadLoadedLatencyMs, double? ElapsedSeconds, int? DownloadStreams, int? UploadStreams,
        long? BytesTransferred, bool Completed, string Source);

    /// <summary>The answer of speedtest --record. KillerMCP reads the location.</summary>
    internal sealed record SpeedSavedReport(bool Saved, bool Added, string Location, string StartedAt);

    /// <summary>One saved run with its devices.</summary>
    internal sealed record SavedRunReport(string ScannedAt, string Location, string Target, string Name, string Completion, string Adapter, List<DeviceReport> Devices,
        string Kind, SavedSpeedReport? Speed);

    internal sealed record DeviceReport(string IpAddress, string Hostname, string MacAddress, string Vendor, string DeviceType, List<int> OpenPorts);

    /// <summary>A device that differs from the baseline, with what it was there.</summary>
    internal sealed record ChangedDeviceReport(string IpAddress, string Hostname, string MacAddress, string Vendor, string DeviceType, List<int> OpenPorts, DeviceReport? Before);

    internal sealed record BaselineReport(string ScannedAt, string Target);

    internal sealed record CompareReport(string ScannedAt, string Location, string Target, string Completion, BaselineReport? Baseline,
        List<DeviceReport> Added, List<DeviceReport> Removed, List<ChangedDeviceReport> Changed);

    internal sealed record PingReport(string Target, string Address, int Sent, int Received, double LossPercent, List<PingSample> Replies);

    internal sealed record WatchReport(int Count, int IntervalSeconds, bool StoppedEarly, List<PingSample> Samples);

    internal sealed record TraceReport(string Target, string Address, List<TraceSample> Hops);

    internal sealed record PortReport(int Port, bool Open);

    internal sealed record DiagnoseReport(string Target, string Address, string ReverseDns, long? PingMs, string? Route, string? NextHop, List<PortReport> Ports);

    internal sealed record SpeedReport(string Endpoint, double? DownloadMbps, double? UploadMbps, double? IdleLatencyMs, double? JitterMs,
        double? DownloadLoadedLatencyMs, double? UploadLoadedLatencyMs, double ElapsedSeconds);

    // These two have always been printed with capital first letters.
    internal sealed class PingSample
    {
        [JsonPropertyName("Sequence")] public int Sequence { get; set; }
        [JsonPropertyName("Address")] public string Address { get; set; } = "";
        [JsonPropertyName("Success")] public bool Success { get; set; }
        [JsonPropertyName("LatencyMs")] public long? LatencyMs { get; set; }
    }

    internal sealed class TraceSample
    {
        [JsonPropertyName("Hop")] public int Hop { get; set; }
        [JsonPropertyName("Address")] public string? Address { get; set; }
        [JsonPropertyName("LatencyMs")] public long? LatencyMs { get; set; }
        [JsonPropertyName("Arrived")] public bool Arrived { get; set; }
    }
}
