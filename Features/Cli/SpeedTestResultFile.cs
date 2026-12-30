using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using KillerScan.Services;

namespace KillerScan.Features.Cli
{
    /// <summary>
    /// The result file of killerscan speedtest --record: a finished speed test another program measured, such as KillerMCP. Its
    /// names are the ones speedtest --json prints, plus startedAt with its offset. Names it doesn't know are skipped.
    /// </summary>
    internal static class SpeedTestResultFile
    {
        private const long MaxBytes = 256 * 1024;
        private const int MaxText = 200;

        /// <summary>The test in the file, or null with the reason it can't be used.</summary>
        internal static SavedSpeedTest? Read(string path, out string? error)
        {
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists) { error = "there is no file " + path + "."; return null; }
                if (file.Length > MaxBytes) { error = "the file is too large to be a speed test result."; return null; }
                using var json = JsonDocument.Parse(File.ReadAllText(path));
                return Read(json.RootElement, out error);
            }
            catch (JsonException ex) { error = "the file is not valid JSON. " + ex.Message; return null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            { error = "the file could not be read. " + ex.Message; return null; }
        }

        private static SavedSpeedTest? Read(JsonElement root, out string? error)
        {
            if (root.ValueKind != JsonValueKind.Object) { error = "the file holds no speed test result."; return null; }
            string? problem = null;
            JsonElement? Value(string name)
            {
                foreach (var property in root.EnumerateObject())
                    if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                        return property.Value.ValueKind == JsonValueKind.Null ? null : property.Value;
                return null;
            }
            double? Number(string name)
            {
                if (Value(name) is not { } value) return null;
                if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && number >= 0 && !double.IsInfinity(number)) return number;
                problem ??= name + " must be a number of 0 or more, or null.";
                return null;
            }
            long? Whole(string name, long most)
            {
                if (Value(name) is not { } value) return null;
                if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number) && number >= 0 && number <= most) return number;
                problem ??= name + " must be a whole number of 0 or more, or null.";
                return null;
            }
            string Text(string name)
            {
                if (Value(name) is not { } value) return string.Empty;
                if (value.ValueKind != JsonValueKind.String) { problem ??= name + " must be text."; return string.Empty; }
                string text = new([.. value.GetString()!.Where(character => !char.IsControl(character))]);
                return text.Length <= MaxText ? text.Trim() : text[..MaxText].Trim();
            }
            bool Yes(string name, bool otherwise)
            {
                if (Value(name) is not { } value) return otherwise;
                if (value.ValueKind is JsonValueKind.True or JsonValueKind.False) return value.GetBoolean();
                problem ??= name + " must be true or false.";
                return otherwise;
            }

            string when = Text("startedAt"), server = Text("endpoint");
            var test = new SavedSpeedTest
            {
                DownloadMbps = Number("downloadMbps"), UploadMbps = Number("uploadMbps"), IdleLatencyMs = Number("idleLatencyMs"), JitterMs = Number("jitterMs"),
                DownloadLoadedLatencyMs = Number("downloadLoadedLatencyMs"), UploadLoadedLatencyMs = Number("uploadLoadedLatencyMs"),
                ElapsedSeconds = Number("elapsedSeconds"), DownloadStreams = (int?)Whole("downloadStreams", 1000), UploadStreams = (int?)Whole("uploadStreams", 1000),
                BytesTransferred = Whole("bytesTransferred", long.MaxValue), Completed = Yes("completed", true), Source = Text("source"), Adapter = Text("adapter")
            };
            // Without an offset the time would mean another moment on another PC, and the same test could be saved twice.
            bool hasOffset = when.EndsWith("Z", StringComparison.OrdinalIgnoreCase) || (when.Length > 6 && when[^6] is '+' or '-' && when[^3] == ':');
            if (!hasOffset || !DateTimeOffset.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var started))
                problem ??= "startedAt must be the time the test started with its offset, such as 2026-12-29T19:12:04-08:00.";
            else if (started > DateTimeOffset.Now.AddDays(1)) problem ??= "startedAt is in the future.";
            else test.StartedAt = started;
            if (!Uri.TryCreate(server, UriKind.Absolute, out var address) || address.Scheme is not ("https" or "http") || address.Host.Length == 0)
                problem ??= "endpoint must be the server's web address.";
            else test.Endpoint = address.AbsoluteUri;
            if (test.DownloadMbps == null && test.UploadMbps == null) problem ??= "downloadMbps or uploadMbps is needed.";
            error = problem;
            return problem == null ? test : null;
        }
    }
}
