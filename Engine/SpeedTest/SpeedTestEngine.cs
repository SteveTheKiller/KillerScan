using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace KillerScan.Engine.SpeedTest
{
    /// <summary>A bounded HTTP throughput test against a compatible endpoint. Download counts
    /// bytes read from the response stream. Upload counts payload written to the HTTP transport
    /// during the timed phase, including in-flight requests, and requires a valid server acknowledgment.
    /// These payload counts exclude HTTP headers and TLS framing. Written upload bytes may still be buffered.</summary>
    public sealed class SpeedTestEngine
    {
        private const int BufferSize = 64 * 1024;

        /// <summary>
        /// Runs one whole test: the latency of the idle connection, then the download, then the upload, each direction
        /// after its own warmup. <paramref name="progress"/> hears about every latency sample and, during a transfer,
        /// about ten times a second. Throws <see cref="SpeedTestException"/> with the reason when the test can't be
        /// finished, and <see cref="OperationCanceledException"/> when it is canceled.
        /// </summary>
        public async Task<SpeedTestResult> RunAsync(SpeedTestOptions options,
            IProgress<SpeedTestProgress>? progress, CancellationToken token)
        {
            var settings = ValidateAndCopy(options);
            token.ThrowIfCancellationRequested();
            var started = DateTimeOffset.UtcNow;
            var clock = Stopwatch.StartNew();
            using var transferHandler = CreateHandler(settings.MaximumStreams);
            // Framework handlers write to the same host's ServicePoint connection limit.
            // Latency probes run sequentially, but must not lower the transfer pool's limit.
            using var latencyHandler = CreateHandler(settings.MaximumStreams);
            using var transfers = new HttpClient(transferHandler) { Timeout = Timeout.InfiniteTimeSpan };
            using var latency = new HttpClient(latencyHandler) { Timeout = Timeout.InfiniteTimeSpan };
            var idle = new List<double>();

            // Establish TLS and the latency connection before collecting idle samples.
            await PreflightAsync(latency, settings, token).ConfigureAwait(false);
            for (int i = 0; i < settings.IdleLatencySampleCount; i++)
            {
                var milliseconds = await LatencyAsync(latency, settings, token).ConfigureAwait(false);
                idle.Add(milliseconds);
                progress?.Report(new SpeedTestProgress
                {
                    Phase = SpeedTestPhase.IdleLatency, LatencyMs = milliseconds, Elapsed = clock.Elapsed
                });
                if (i + 1 < settings.IdleLatencySampleCount)
                    await Task.Delay(IsCloudflareEndpoint(settings.Endpoint) ? 250 : 100, token).ConfigureAwait(false);
            }

            var download = await DirectionAsync(false, transfers, latency, settings, progress, token).ConfigureAwait(false);
            // Let the connection settle before the reverse direction's warmup.
            await Task.Delay(250, token).ConfigureAwait(false);
            var upload = await DirectionAsync(true, transfers, latency, settings, progress, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var result = new SpeedTestResult
            {
                Endpoint = settings.Endpoint, StartedAt = started, Elapsed = clock.Elapsed,
                IdleLatencySamples = idle.AsReadOnly(), Download = download, Upload = upload
            };
            progress?.Report(new SpeedTestProgress { Phase = SpeedTestPhase.Completed, Elapsed = clock.Elapsed });
            return result;
        }

        private static HttpClientHandler CreateHandler(int streams) => new()
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            UseCookies = false,
            MaxConnectionsPerServer = streams
        };

        private static SpeedTestOptions ValidateAndCopy(SpeedTestOptions? options)
        {
            if (options?.Endpoint == null || !options.Endpoint.IsAbsoluteUri ||
                (options.Endpoint.Scheme != Uri.UriSchemeHttps &&
                 !(options.Endpoint.Scheme == Uri.UriSchemeHttp && options.Endpoint.IsLoopback)) ||
                !string.IsNullOrEmpty(options.Endpoint.UserInfo) ||
                !string.IsNullOrEmpty(options.Endpoint.Query) || !string.IsNullOrEmpty(options.Endpoint.Fragment))
                throw new SpeedTestException(SpeedTestFailureKind.InvalidConfiguration,
                    "A compatible HTTPS speed-test endpoint is required. HTTP is allowed only on loopback for testing.");
            if (options.MaximumStreams < 1 || options.MaximumStreams > 8 ||
                options.PhaseDuration < TimeSpan.FromMilliseconds(100) || options.PhaseDuration > TimeSpan.FromMinutes(1) ||
                options.WarmupDuration < TimeSpan.Zero || options.WarmupDuration > TimeSpan.FromSeconds(10) ||
                options.RequestTimeout < TimeSpan.FromMilliseconds(100) || options.RequestTimeout > TimeSpan.FromSeconds(30) ||
                options.ByteBudgetPerPhase < 8 || options.ByteBudgetPerPhase > 3L * 1024 * 1024 * 1024 ||
                options.DownloadPayloadBytes < 1 || options.DownloadPayloadBytes > 250 * 1000 * 1000 ||
                options.UploadPayloadBytes < 1 || options.UploadPayloadBytes > 50 * 1000 * 1000 ||
                options.IdleLatencySampleCount < 5 || options.IdleLatencySampleCount > 20)
                throw new SpeedTestException(SpeedTestFailureKind.InvalidConfiguration,
                    "The speed-test duration, stream count, byte budget, payload, or latency sample count is outside its supported range.");
            bool publicService = IsCloudflareEndpoint(options.Endpoint);
            // Snapshot mutable UI options. Public-service ceilings keep requests larger and
            // less frequent; the private Worker uses its deployed protocol limits.
            return new SpeedTestOptions
            {
                Endpoint = new Uri(options.Endpoint.AbsoluteUri.TrimEnd('/') + "/"),
                MaximumStreams = Math.Min(options.MaximumStreams, publicService ? 2 : 8), PhaseDuration = options.PhaseDuration,
                WarmupDuration = options.WarmupDuration, RequestTimeout = options.RequestTimeout,
                ByteBudgetPerPhase = options.ByteBudgetPerPhase,
                DownloadPayloadBytes = Math.Min(options.DownloadPayloadBytes, publicService ? 25 * 1000 * 1000 : 8 * 1024 * 1024),
                UploadPayloadBytes = Math.Min(options.UploadPayloadBytes, publicService ? 10 * 1000 * 1000 : 4 * 1024 * 1024),
                IdleLatencySampleCount = options.IdleLatencySampleCount
            };
        }

        private static async Task<SpeedTestPhaseResult> DirectionAsync(bool upload, HttpClient transfers,
            HttpClient latency, SpeedTestOptions options, IProgress<SpeedTestProgress>? progress, CancellationToken token)
        {
            var direction = ValidateAndCopy(options);
            long warmupBudget = options.ByteBudgetPerPhase / 3;
            long warmupBytes = 0, warmupScheduled = 0;
            int maximum = direction.MaximumStreams;
            var payloadSizes = new int[maximum];
            bool adaptive = maximum > 2 && options.WarmupDuration >= TimeSpan.FromSeconds(3);
            int selected = adaptive ? 2 : maximum;
            double best = 0;
            int stages = adaptive ? (maximum > 4 ? 3 : 2) : 1;
            var stageDuration = TimeSpan.FromTicks(options.WarmupDuration.Ticks / stages);
            for (int streams = selected; streams <= maximum; streams = Math.Min(maximum, streams * 2))
            {
                direction.MaximumStreams = streams;
                // Seed newly added streams with the learned per-stream request size so they
                // don't start from the small default; established streams keep their own.
                int learnedPayload = payloadSizes.Max();
                if (learnedPayload > 0)
                    for (int i = 0; i < streams; i++)
                        if (payloadSizes[i] == 0) payloadSizes[i] = learnedPayload;
                var warmup = await TransferPhaseAsync(upload, true, (warmupBudget - warmupScheduled) / stages,
                    stageDuration, transfers, latency, direction, progress, token, payloadSizes).ConfigureAwait(false);
                warmupBytes += warmup.BytesTransferred;
                warmupScheduled += warmup.BytesScheduled;
                double speed = warmup.Mbps.GetValueOrDefault();
                // Ignore small warmup variance while accepting scaling that the earlier
                // 10% threshold missed on fast links.
                if (best == 0 || speed >= best * 1.05) { best = speed; selected = streams; }
                if (!adaptive || streams == maximum || warmup.ByteBudgetReached) break;
                stages--;
            }
            // Short download bursts do not predict sustained throughput. Keep the full
            // connection count for measurement rather than scaling back after warmup.
            direction.MaximumStreams = upload ? selected : maximum;
            int finalPayload = payloadSizes.Max();
            if (finalPayload > 0)
                for (int i = 0; i < direction.MaximumStreams; i++)
                    if (payloadSizes[i] == 0) payloadSizes[i] = finalPayload;
            var measured = await TransferPhaseAsync(upload, false, options.ByteBudgetPerPhase - warmupScheduled,
                options.PhaseDuration, transfers, latency, direction, progress, token, payloadSizes).ConfigureAwait(false);
            measured.WarmupBytes = warmupBytes;
            measured.BytesScheduled += warmupScheduled;
            return measured;
        }

        private sealed class Counters
        {
            private readonly object _gate = new();
            private long _bytes;
            private long _scheduled;
            private int _acknowledgments;
            private bool _ended;
            private TimeSpan _elapsed;
            public readonly Stopwatch Clock = Stopwatch.StartNew();
            public int ActiveStreams;
            public int PeakStreams;
            public Exception? Failure;
            public int Acknowledgments { get { lock (_gate) return _acknowledgments; } }

            public int Reserve(int requested, long budget)
            {
                lock (_gate)
                {
                    if (_ended) return 0;
                    int reserved = (int)Math.Min(requested, budget - _scheduled);
                    _scheduled += reserved;
                    return reserved;
                }
            }
            public void Add(int bytes) { lock (_gate) { if (!_ended) _bytes += bytes; } }
            public void Acknowledge() { lock (_gate) { if (!_ended) _acknowledgments++; } }
            public void End() { lock (_gate) { if (!_ended) { _elapsed = Clock.Elapsed; _ended = true; } } }
            public (long Bytes, long Scheduled, TimeSpan Elapsed) Snapshot()
            {
                lock (_gate) return (_bytes, _scheduled, _ended ? _elapsed : Clock.Elapsed);
            }
            public void Enter()
            {
                lock (_gate)
                {
                    ActiveStreams++;
                    PeakStreams = Math.Max(PeakStreams, ActiveStreams);
                }
            }
            public void Leave() { lock (_gate) ActiveStreams--; }
        }

        private static async Task<SpeedTestPhaseResult> TransferPhaseAsync(bool upload, bool warmup,
            long budget, TimeSpan duration, HttpClient client, HttpClient latencyClient, SpeedTestOptions options,
            IProgress<SpeedTestProgress>? progress, CancellationToken token, int[]? payloadSizes = null)
        {
            token.ThrowIfCancellationRequested();
            if (duration == TimeSpan.Zero)
                return new SpeedTestPhaseResult { CompletedDuration = true };

            var phase = upload ? (warmup ? SpeedTestPhase.UploadWarmup : SpeedTestPhase.Upload)
                               : (warmup ? SpeedTestPhase.DownloadWarmup : SpeedTestPhase.Download);
            var counters = new Counters();
            var samples = new List<double>();
            int failedSamples = 0;
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            using var endRegistration = stop.Token.Register(counters.End);
            progress?.Report(new SpeedTestProgress { Phase = phase });

            // A timer can fire a fraction of a millisecond early, often on Linux, and a phase cut
            // short by that much would be reported as limited instead of completed.
            async Task EndAfterDurationAsync()
            {
                try
                {
                    for (var left = duration - counters.Clock.Elapsed; left > TimeSpan.Zero; left = duration - counters.Clock.Elapsed)
                        await Task.Delay((int)Math.Ceiling(left.TotalMilliseconds), stop.Token).ConfigureAwait(false);
                    stop.Cancel();
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            }

            async Task WorkerAsync(int index)
            {
                try
                {
                    // Start each comparison with its full connection count.
                    stop.Token.ThrowIfCancellationRequested();
                    counters.Enter();
                    try
                    {
                        var buffer = new byte[BufferSize];
                        if (upload)
                            using (var random = RandomNumberGenerator.Create()) random.GetBytes(buffer);
                        int maximumPayload = upload ? options.UploadPayloadBytes : options.DownloadPayloadBytes;
                        bool publicService = IsCloudflareEndpoint(options.Endpoint);
                        int payload = Math.Min(payloadSizes?[index] > 0 ? payloadSizes[index] :
                            (publicService ? 100000 : BufferSize), maximumPayload);
                        int serverErrors = 0;
                        while (!stop.IsCancellationRequested)
                        {
                            int size = counters.Reserve(payload, budget);
                            if (size == 0) break;
                            var exchange = Stopwatch.StartNew();
                            try
                            {
                                if (upload)
                                    await UploadAsync(client, options, size, buffer, counters.Add, counters.Acknowledge, stop.Token).ConfigureAwait(false);
                                else
                                    await DownloadAsync(client, options, size, buffer, counters.Add, stop.Token).ConfigureAwait(false);
                            }
                            // One server error on a stream drops that exchange, not the whole test:
                            // among hundreds of requests a single 5xx is a blip. A second on the
                            // same stream fails the phase, and 429 is never retried here.
                            catch (SpeedTestException ex) when (ex.Kind == SpeedTestFailureKind.HttpError
                                && ex.StatusCode is >= 500 and <= 599 && !stop.IsCancellationRequested && ++serverErrors == 1)
                            {
                                continue;
                            }
                            // Keep acknowledgments frequent on slow links without imposing tiny
                            // HTTP requests on fast links. Configured payload sizes are ceilings.
                            double next = size * 1000d / Math.Max(1, exchange.Elapsed.TotalMilliseconds);
                            payload = (int)Math.Min(maximumPayload, Math.Max(Math.Min(16 * 1024, maximumPayload), next));
                            payloadSizes?[index] = payload;
                        }
                    }
                    finally { counters.Leave(); }
                }
                catch (Exception ex)
                {
                    if (!stop.IsCancellationRequested)
                    {
                        Interlocked.CompareExchange(ref counters.Failure, ex, null);
                        stop.Cancel();
                    }
                }
            }

            async Task ReportAsync()
            {
                try
                {
                    while (true)
                    {
                        await Task.Delay(100, stop.Token).ConfigureAwait(false);
                        var (bytes, _, elapsed) = counters.Snapshot();
                        progress?.Report(new SpeedTestProgress
                        {
                            Phase = phase, BytesTransferred = bytes, Elapsed = elapsed,
                            Mbps = warmup ? null : SpeedTestMetrics.MegabitsPerSecond(bytes, elapsed),
                            ActiveStreams = Volatile.Read(ref counters.ActiveStreams)
                        });
                    }
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            }

            async Task LoadedLatencyAsync()
            {
                if (warmup) return;
                try
                {
                    while (true)
                    {
                        // Wait for the payload workers to put traffic on the connection first.
                        await Task.Delay(IsCloudflareEndpoint(options.Endpoint) ? 1000 : 200, stop.Token).ConfigureAwait(false);
                        try
                        {
                            var milliseconds = await LatencyAsync(latencyClient, options, stop.Token).ConfigureAwait(false);
                            if (!stop.IsCancellationRequested)
                            {
                                samples.Add(milliseconds);
                                var (bytes, _, elapsed) = counters.Snapshot();
                                progress?.Report(new SpeedTestProgress
                                {
                                    Phase = phase, BytesTransferred = bytes, Elapsed = elapsed,
                                    Mbps = SpeedTestMetrics.MegabitsPerSecond(bytes, elapsed),
                                    LatencyMs = milliseconds, ActiveStreams = Volatile.Read(ref counters.ActiveStreams)
                                });
                            }
                        }
                        catch (SpeedTestException ex)
                        {
                            switch (LatencyFailure(ex, stop.IsCancellationRequested))
                            {
                                case LatencyFailureAction.FailPhase:
                                    Interlocked.CompareExchange(ref counters.Failure, ex, null);
                                    stop.Cancel();
                                    return;
                                case LatencyFailureAction.CountSample:
                                    failedSamples++;
                                    break;
                                default:
                                    return;
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            }

            var ending = EndAfterDurationAsync();
            var reports = ReportAsync();
            var loadedLatency = LoadedLatencyAsync();
            try
            {
                await Task.WhenAll(Enumerable.Range(0, options.MaximumStreams).Select(WorkerAsync)).ConfigureAwait(false);
            }
            finally
            {
                counters.End();
                stop.Cancel();
                await Task.WhenAll(ending, reports, loadedLatency).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            if (counters.Failure != null) throw Normalize(counters.Failure);
            var (finalBytes, finalScheduled, finalElapsed) = counters.Snapshot();
            // Serialized payload can exist without a successful server exchange. Require an
            // acknowledgment to establish endpoint validity while retaining sent-byte throughput.
            if (!warmup && (upload ? counters.Acknowledgments == 0 : finalBytes == 0))
                throw new SpeedTestException(SpeedTestFailureKind.TransferFailed,
                    upload ? "No upload payload was acknowledged before the measurement ended."
                           : "No download payload was received before the measurement ended.");
            var result = new SpeedTestPhaseResult
            {
                BytesTransferred = finalBytes, BytesScheduled = finalScheduled, Elapsed = finalElapsed,
                Mbps = SpeedTestMetrics.MegabitsPerSecond(finalBytes, finalElapsed),
                StreamCount = counters.PeakStreams, ByteBudgetReached = finalScheduled >= budget,
                CompletedDuration = finalElapsed >= duration, LatencySamples = samples.AsReadOnly(),
                FailedLatencySamples = failedSamples
            };
            progress?.Report(new SpeedTestProgress
            {
                Phase = phase, BytesTransferred = result.BytesTransferred, Elapsed = result.Elapsed,
                Mbps = warmup ? null : result.Mbps, LatencyMs = result.LoadedLatencyMs, ActiveStreams = 0, IsPhaseComplete = true
            });
            return result;
        }

        private static HttpRequestMessage Request(SpeedTestOptions options, HttpMethod method, string path, int bytes)
        {
            var uri = new Uri(options.Endpoint, path + "?bytes=" + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "&r=" + Guid.NewGuid().ToString("N"));
            var request = new HttpRequestMessage(method, uri);
            request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
            request.Headers.AcceptEncoding.ParseAdd("identity");
            request.Headers.ExpectContinue = false;
            return request;
        }

        private static void ValidateResponse(HttpResponseMessage response)
        {
            // Cloudflare marks challenge pages with this header whatever the status, so a bot or WAF
            // challenge is named instead of reported as an unexplained HTTP error.
            if (response.Headers.TryGetValues("cf-mitigated", out var mitigated) &&
                mitigated.Any(value => value.IndexOf("challenge", StringComparison.OrdinalIgnoreCase) >= 0))
                throw new SpeedTestException(SpeedTestFailureKind.Challenged,
                    "Cloudflare challenged the request (HTTP " + (int)response.StatusCode + ").", statusCode: (int)response.StatusCode);
            if (response.StatusCode != HttpStatusCode.OK)
                throw new SpeedTestException((int)response.StatusCode == 429 ? SpeedTestFailureKind.RateLimited : SpeedTestFailureKind.HttpError,
                    "The speed-test endpoint returned HTTP " + (int)response.StatusCode + Origin(response) + ".",
                    statusCode: (int)response.StatusCode, retryAfter: ReadRetryAfter(response));
            if (response.Content.Headers.ContentEncoding.Any(encoding => !encoding.Equals("identity", StringComparison.OrdinalIgnoreCase)))
                throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The speed-test endpoint compressed the payload.");
            if (response.Headers.Age.HasValue && response.Headers.Age.Value > TimeSpan.Zero)
                throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The speed-test endpoint returned a cached response.");
        }

        private static async Task DownloadAsync(HttpClient client, SpeedTestOptions options, int bytes,
            byte[] buffer, Action<int> count, CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(options.RequestTimeout);
            using var request = Request(options, HttpMethod.Get, "__down", bytes);
            using var requestCancellation = timeout.Token.Register(() => DisposeCanceled(request));
            try
            {
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                ValidateResponse(response);
                if (response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value != bytes)
                    throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The download payload length did not match the request.");
                using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var streamCancellation = timeout.Token.Register(() => DisposeCanceled(stream));
                int received = 0;
                while (received < bytes)
                {
                    int read = await stream.ReadAsync(buffer, 0, Math.Min(buffer.Length, bytes - received), timeout.Token).ConfigureAwait(false);
                    if (read == 0)
                        throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The download payload ended before its declared length.");
                    received += read;
                    count(read);
                }
                if (await stream.ReadAsync(buffer, 0, 1, timeout.Token).ConfigureAwait(false) != 0)
                    throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The download payload exceeded the requested length.");
            }
            catch (Exception ex) { throw RequestFailure(ex, token, timeout.Token); }
        }

        private static async Task UploadAsync(HttpClient client, SpeedTestOptions options, int bytes,
            byte[] buffer, Action<int> count, Action acknowledge, CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(options.RequestTimeout);
            using var request = Request(options, HttpMethod.Post, "__up", bytes);
            var payload = new PayloadContent(bytes, buffer, count, timeout.Token);
            request.Content = payload;
            using var requestCancellation = timeout.Token.Register(() => DisposeCanceled(request));
            try
            {
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                ValidateResponse(response);
                using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var streamCancellation = timeout.Token.Register(() => DisposeCanceled(stream));
                var reply = new byte[1025];
                int length = 0;
                while (length < reply.Length)
                {
                    int read = await stream.ReadAsync(reply, length, reply.Length - length, timeout.Token).ConfigureAwait(false);
                    if (read == 0) break;
                    length += read;
                }
                if (length == reply.Length)
                    throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The upload acknowledgment was too large.");
                ValidateUploadAcknowledgment(options.Endpoint, response, Encoding.UTF8.GetString(reply, 0, length), payload.BytesSerialized, bytes);
                timeout.Token.ThrowIfCancellationRequested();
                acknowledge();
            }
            catch (Exception ex) { throw RequestFailure(ex, token, timeout.Token); }
        }

        private static void ValidateUploadAcknowledgment(Uri endpoint, HttpResponseMessage response,
            string body, int serializedBytes, int expectedBytes)
        {
            if (serializedBytes != expectedBytes)
                throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The upload did not serialize the complete payload.");

            // Cloudflare's public speed-test API acknowledges uploads with an empty 200
            // response and server timing. Other endpoints must provide the exact byte count.
            bool cloudflare = IsCloudflareEndpoint(endpoint);
            if (cloudflare)
            {
                bool timing = response.Headers.TryGetValues("Server-Timing", out var values) && values.Any(value =>
                    value.Split(',').Any(metric => metric.Trim().StartsWith("cfSpeedWorker;", StringComparison.Ordinal) &&
                        metric.Split(';').Any(part => part.Trim().StartsWith("dur=", StringComparison.Ordinal) &&
                            double.TryParse(part.Trim()[4..], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out double duration) && duration >= 0 &&
                            !double.IsInfinity(duration) && !double.IsNaN(duration))));
                if (body.Length != 0 || !timing || response.Content.Headers.ContentType?.MediaType != "text/plain")
                    throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse,
                        "Cloudflare returned an unexpected upload acknowledgment" + Received(response, body));
            }
            else
            {
                try
                {
                    using var json = JsonDocument.Parse(body);
                    if (json.RootElement.ValueKind != JsonValueKind.Object ||
                        !json.RootElement.TryGetProperty("bytes", out var value) || value.ValueKind != JsonValueKind.Number ||
                        !value.TryGetInt64(out long acknowledged) || acknowledged != expectedBytes)
                        throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse,
                            "The endpoint did not acknowledge the exact upload size" + Received(response, body));
                }
                catch (JsonException ex)
                {
                    throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse,
                        "The endpoint returned an invalid upload acknowledgment" + Received(response, body), ex);
                }
            }
        }

        /// <summary>What actually came back, on one bounded line, so a proxy or filter that rewrote the
        /// reply can be identified from the error alone.</summary>
        private static string Received(HttpResponseMessage response, string body)
        {
            string type = response.Content.Headers.ContentType?.MediaType ?? "no content type";
            string text = new string(body.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            if (text.Length > 120) text = text.Substring(0, 120) + "...";
            return ": HTTP " + (int)response.StatusCode + ", " + type + ", " + (text.Length == 0 ? "empty body" : "body \"" + text + "\"") + ".";
        }

        /// <summary>Who answered an error: a Cloudflare Ray ID means the request reached Cloudflare,
        /// and its absence points at something between the user and Cloudflare, such as a security
        /// product or proxy. The Ray ID also finds the request in the Worker's logs.</summary>
        private static string Origin(HttpResponseMessage response)
        {
            string ray = response.Headers.TryGetValues("cf-ray", out var rays) ? rays.FirstOrDefault() ?? "" : "";
            string server = response.Headers.Server?.ToString() ?? "";
            string type = response.Content?.Headers.ContentType?.MediaType ?? "no content type";
            static string Clean(string value) => new string(value.Where(c => !char.IsControl(c)).Take(80).ToArray()).Trim();
            return " (" + type + (server.Length > 0 ? ", server " + Clean(server) : "")
                + (ray.Length > 0 ? ", Cloudflare Ray " + Clean(ray) : ", no Cloudflare Ray ID") + ")";
        }

        private static bool IsCloudflareEndpoint(Uri endpoint) => endpoint.Scheme == Uri.UriSchemeHttps && endpoint.Port == 443 &&
            endpoint.Host.Equals("speed.cloudflare.com", StringComparison.OrdinalIgnoreCase) && endpoint.AbsolutePath == "/" &&
            string.IsNullOrEmpty(endpoint.Query) && string.IsNullOrEmpty(endpoint.Fragment) && string.IsNullOrEmpty(endpoint.UserInfo);

        private static TimeSpan? ReadRetryAfter(HttpResponseMessage response)
        {
            var retry = response.Headers.RetryAfter;
            if (retry?.Delta is TimeSpan delay) return delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
            if (retry?.Date is DateTimeOffset date)
            {
                var remaining = date - DateTimeOffset.UtcNow;
                return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
            }
            return null;
        }

        private static async Task PreflightAsync(HttpClient client, SpeedTestOptions options, CancellationToken token)
        {
            try { await LatencyAsync(client, options, token).ConfigureAwait(false); }
            catch (SpeedTestException ex) when (ex.Kind == SpeedTestFailureKind.RateLimited &&
                ex.RetryAfter is TimeSpan wait && wait <= TimeSpan.FromSeconds(5))
            {
                // Retry once, only before measurements. A longer cooldown or another 429 is
                // returned to the caller; no retry delays are hidden in throughput results.
                await Task.Delay(ex.RetryAfter!.Value < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : ex.RetryAfter.Value, token).ConfigureAwait(false);
                await LatencyAsync(client, options, token).ConfigureAwait(false);
            }
        }

        internal enum LatencyFailureAction { CountSample, FailPhase, Ignore }

        /// <summary>What a failed loaded-latency sample does to its phase. A failure that lands
        /// after the phase stopped is ignored, so one late bad reply cannot throw away a finished
        /// measurement; before that, a rate limit ends the phase and anything else is one failed sample.</summary>
        internal static LatencyFailureAction LatencyFailure(SpeedTestException ex, bool phaseStopped) =>
            phaseStopped ? LatencyFailureAction.Ignore
            : ex.Kind == SpeedTestFailureKind.RateLimited ? LatencyFailureAction.FailPhase
            : LatencyFailureAction.CountSample;

        private static async Task<double> LatencyAsync(HttpClient client, SpeedTestOptions options, CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(options.RequestTimeout);
            using var request = Request(options, HttpMethod.Get, "__down", 0);
            using var requestCancellation = timeout.Token.Register(() => DisposeCanceled(request));
            var clock = Stopwatch.StartNew();
            try
            {
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                ValidateResponse(response);
                if (response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value != 0)
                    throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The latency response must have an empty body.");
                using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var streamCancellation = timeout.Token.Register(() => DisposeCanceled(stream));
                if (await stream.ReadAsync(new byte[1], 0, 1, timeout.Token).ConfigureAwait(false) != 0)
                    throw new SpeedTestException(SpeedTestFailureKind.InvalidResponse, "The latency response must have an empty body.");
                timeout.Token.ThrowIfCancellationRequested();
                return clock.Elapsed.TotalMilliseconds;
            }
            catch (Exception ex) { throw RequestFailure(ex, token, timeout.Token); }
        }

        private sealed class PayloadContent : HttpContent
        {
            private readonly int _length;
            private readonly byte[] _buffer;
            private readonly Action<int> _count;
            private readonly CancellationToken _token;
            private int _serialized;
            public int BytesSerialized => Volatile.Read(ref _serialized);
            public PayloadContent(int length, byte[] buffer, Action<int> count, CancellationToken token)
            {
                _length = length; _buffer = buffer; _count = count; _token = token;
                Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                Headers.ContentLength = length;
            }
            protected override bool TryComputeLength(out long length) { length = _length; return true; }
#if NET
            protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
#else
            protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
#endif
            {
                using var cancellation = _token.Register(() => DisposeCanceled(stream));
                for (int sent = 0; sent < _length;)
                {
                    _token.ThrowIfCancellationRequested();
                    int size = Math.Min(_buffer.Length, _length - sent);
                    await stream.WriteAsync(_buffer, 0, size, _token).ConfigureAwait(false);
                    Interlocked.Add(ref _serialized, size);
                    // Count successful HTTP transport writes before cutoff, including buffered
                    // payload in requests that are still in flight when the phase ends.
                    _count(size);
                    sent += size;
                }
            }
        }

        private static void DisposeCanceled(IDisposable resource)
        {
            // Framework HTTP upload streams can throw while closing an incomplete request.
            // Cancellation still aborts the transfer, but the timer callback must not throw.
            try { resource.Dispose(); }
            catch (IOException) { }
            catch (WebException) { }
            catch (ObjectDisposedException) { }
        }

        private static Exception RequestFailure(Exception error, CancellationToken parent, CancellationToken timeout)
        {
            if (parent.IsCancellationRequested) return new OperationCanceledException(parent);
            if (timeout.IsCancellationRequested)
                return new SpeedTestException(SpeedTestFailureKind.Timeout, "The speed-test endpoint did not respond within the request timeout.", error);
            return Normalize(error);
        }

        private static SpeedTestException Normalize(Exception error)
        {
            if (error is SpeedTestException testError) return testError;
            for (Exception? inner = error; inner != null; inner = inner.InnerException)
            {
                if (inner is WebException web)
                {
                    var kind = web.Status == WebExceptionStatus.TrustFailure || web.Status == WebExceptionStatus.SecureChannelFailure
                        ? SpeedTestFailureKind.TlsFailure : web.Status == WebExceptionStatus.Timeout
                        ? SpeedTestFailureKind.Timeout : SpeedTestFailureKind.EndpointUnavailable;
                    return new SpeedTestException(kind, "The speed-test endpoint could not be reached.", error);
                }
#if NET
                // .NET's own client has no WebException inside; it says here what went wrong.
                if (inner is HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError })
                    return new SpeedTestException(SpeedTestFailureKind.TlsFailure, "The speed-test endpoint could not be reached.", error);
#endif
            }
            return new SpeedTestException(error is HttpRequestException ? SpeedTestFailureKind.EndpointUnavailable : SpeedTestFailureKind.TransferFailed,
                "The speed-test transfer failed.", error);
        }
    }
}
