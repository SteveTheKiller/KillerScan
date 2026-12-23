using System;
using System.Collections.Generic;
using System.Linq;

namespace KillerScan.Engine.SpeedTest
{
    /// <summary>The settings of one speed test. The engine refuses values outside the ranges given here with
    /// <see cref="SpeedTestFailureKind.InvalidConfiguration"/>.</summary>
    public sealed class SpeedTestOptions
    {
        /// <summary>The server to test against. It has to be HTTPS, unless it runs on this computer.</summary>
        public Uri Endpoint { get; set; } = new Uri("https://speed.killerscan.net/");

        /// <summary>How long each direction is measured, from 0.1 seconds to 1 minute.</summary>
        public TimeSpan PhaseDuration { get; set; } = TimeSpan.FromSeconds(15);

        /// <summary>How long each direction runs before its measurement starts, up to 10 seconds, so the connection
        /// is at full speed by then. Zero skips the warmup.</summary>
        public TimeSpan WarmupDuration { get; set; } = TimeSpan.FromSeconds(9);

        /// <summary>The most connections to use at once, from 1 to 8. Cloudflare's public service gets at most 2.</summary>
        public int MaximumStreams { get; set; } = 8;

        /// <summary>The most data one direction may use, warmup included, from 8 bytes to 3 GiB. A direction that
        /// reaches it stops early.</summary>
        public long ByteBudgetPerPhase { get; set; } = 3L * 1024 * 1024 * 1024;

        /// <summary>How long a single request may take before it counts as failed, from 0.1 to 30 seconds.</summary>
        public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(20);

        /// <summary>The most bytes to download in one request, up to 250 MB. Slow connections get smaller requests, and
        /// the engine never asks for more than 8 MiB, or 25 MB from Cloudflare's public service.</summary>
        public int DownloadPayloadBytes { get; set; } = 8 * 1024 * 1024;

        /// <summary>The most bytes to upload in one request, up to 50 MB. Slow connections get smaller requests, and the
        /// engine never sends more than 4 MiB, or 10 MB to Cloudflare's public service.</summary>
        public int UploadPayloadBytes { get; set; } = 4 * 1024 * 1024;

        /// <summary>How many round trips to time before the transfers start, from 5 to 20.</summary>
        public int IdleLatencySampleCount { get; set; } = 5;
    }

    /// <summary>The parts of a speed test, in the order they run.</summary>
    public enum SpeedTestPhase
    {
        /// <summary>Timing round trips while nothing else uses the connection.</summary>
        IdleLatency,
        /// <summary>Downloading to bring the connection up to speed. It doesn't count toward the result.</summary>
        DownloadWarmup,
        /// <summary>Measuring the download, and the latency while it runs.</summary>
        Download,
        /// <summary>Uploading to bring the connection up to speed and to find how many connections help. It doesn't
        /// count toward the result.</summary>
        UploadWarmup,
        /// <summary>Measuring the upload, and the latency while it runs.</summary>
        Upload,
        /// <summary>The test is over and its result is ready.</summary>
        Completed,
    }

    /// <summary>Why a speed test could not be finished.</summary>
    public enum SpeedTestFailureKind
    {
        /// <summary>The endpoint or a limit in the <see cref="SpeedTestOptions"/> isn't allowed. Nothing was sent.</summary>
        InvalidConfiguration,
        /// <summary>A request took longer than <see cref="SpeedTestOptions.RequestTimeout"/>.</summary>
        Timeout,
        /// <summary>The endpoint couldn't be reached, for example because its name or the network is down.</summary>
        EndpointUnavailable,
        /// <summary>The secure connection was refused, for example over an untrusted certificate. Only .NET Framework
        /// tells this apart; newer .NET reports <see cref="EndpointUnavailable"/>.</summary>
        TlsFailure,
        /// <summary>The endpoint answered with an HTTP error, given in <see cref="SpeedTestException.StatusCode"/>.</summary>
        HttpError,
        /// <summary>The endpoint asked for fewer requests (HTTP 429). <see cref="SpeedTestException.RetryAfter"/> says
        /// how long to wait when the endpoint did.</summary>
        RateLimited,
        /// <summary>The answer wasn't a usable one: the wrong size, compressed, from a cache, or without a proper
        /// acknowledgment of the upload.</summary>
        InvalidResponse,
        /// <summary>A transfer broke off, or none had been confirmed when the time was up.</summary>
        TransferFailed,
        /// <summary>Cloudflare wanted to check for a bot instead of answering.</summary>
        Challenged,
    }

    /// <summary>A speed test that could not be finished, with the reason in <see cref="Kind"/>. The message is in
    /// English and meant for logs.</summary>
    public sealed class SpeedTestException(SpeedTestFailureKind kind, string message, Exception? innerException = null,
        int? statusCode = null, TimeSpan? retryAfter = null) : Exception(message, innerException)
    {
        /// <summary>What went wrong, for choosing the text to show.</summary>
        public SpeedTestFailureKind Kind { get; } = kind;

        /// <summary>The HTTP status the endpoint answered with, or null when the failure wasn't about one.</summary>
        public int? StatusCode { get; } = statusCode;

        /// <summary>How long the endpoint asked to wait before the next request, or null when it didn't say.</summary>
        public TimeSpan? RetryAfter { get; } = retryAfter;
    }

    /// <summary>One progress report from a running speed test.</summary>
    public sealed class SpeedTestProgress
    {
        /// <summary>The part of the test the report is about.</summary>
        public SpeedTestPhase Phase { get; internal set; }

        /// <summary>The average speed since the measurement started, in megabits per second. Null outside the two
        /// measurements and until the first data has moved.</summary>
        public double? Mbps { get; internal set; }

        /// <summary>The data moved so far in this phase, in bytes.</summary>
        public long BytesTransferred { get; internal set; }

        /// <summary>How long this phase has been running. For <see cref="SpeedTestPhase.IdleLatency"/> and
        /// <see cref="SpeedTestPhase.Completed"/> it counts from the start of the test.</summary>
        public TimeSpan Elapsed { get; internal set; }

        /// <summary>The round trip that was just timed, in milliseconds, or the median of them all in the last report of
        /// a measurement. Null in reports without one.</summary>
        public double? LatencyMs { get; internal set; }

        /// <summary>How many connections are moving data right now.</summary>
        public int ActiveStreams { get; internal set; }

        /// <summary>True in the last report of a warmup or a measurement.</summary>
        public bool IsPhaseComplete { get; internal set; }
    }

    /// <summary>What was measured in one direction, download or upload.</summary>
    public sealed class SpeedTestPhaseResult
    {
        /// <summary>The average speed over the whole measurement in megabits per second, or null when no data moved.</summary>
        public double? Mbps { get; internal set; }

        /// <summary>The data moved during the measurement, in bytes. The warmup isn't included.</summary>
        public long BytesTransferred { get; internal set; }

        /// <summary>How long the measurement really ran.</summary>
        public TimeSpan Elapsed { get; internal set; }

        /// <summary>The data moved during the warmup, in bytes, which doesn't count toward the speed.</summary>
        public long WarmupBytes { get; internal set; }

        /// <summary>The data all requests of this direction asked for, in bytes, warmup included. It can be more than
        /// was moved, because the requests still open at the end are cut off.</summary>
        public long BytesScheduled { get; internal set; }

        /// <summary>The most connections that were moving data at the same time.</summary>
        public int StreamCount { get; internal set; }

        /// <summary>True when the measurement used up all the data it was allowed.</summary>
        public bool ByteBudgetReached { get; internal set; }

        /// <summary>True when the measurement ran for its full time instead of stopping early.</summary>
        public bool CompletedDuration { get; internal set; }

        /// <summary>The round trips timed while the transfer was running, in milliseconds, in the order they were taken.</summary>
        public IReadOnlyList<double> LatencySamples { get; internal set; } = [];

        /// <summary>The median round trip while the transfer was running, in milliseconds, or null without samples. Far
        /// above the idle latency, it means the connection stalls under load.</summary>
        public double? LoadedLatencyMs => SpeedTestMetrics.Median(LatencySamples);

        /// <summary>How much the round trips varied while the transfer was running, in milliseconds, or null with fewer
        /// than two samples.</summary>
        public double? LoadedJitterMs => SpeedTestMetrics.Jitter(LatencySamples);

        /// <summary>How many round trips failed while the transfer was running. They aren't in
        /// <see cref="LatencySamples"/>.</summary>
        public int FailedLatencySamples { get; internal set; }
    }

    /// <summary>Everything a finished speed test measured.</summary>
    public sealed class SpeedTestResult
    {
        /// <summary>The server the test ran against.</summary>
        public Uri Endpoint { get; internal set; } = null!;

        /// <summary>When the test started, in UTC.</summary>
        public DateTimeOffset StartedAt { get; internal set; }

        /// <summary>How long the whole test took, from the first request to the end of the upload.</summary>
        public TimeSpan Elapsed { get; internal set; }

        /// <summary>The download measurement.</summary>
        public SpeedTestPhaseResult Download { get; internal set; } = null!;

        /// <summary>The upload measurement.</summary>
        public SpeedTestPhaseResult Upload { get; internal set; } = null!;

        /// <summary>The round trips timed before the transfers, in milliseconds, in the order they were taken.</summary>
        public IReadOnlyList<double> IdleLatencySamples { get; internal set; } = [];

        /// <summary>The median round trip of the idle connection, in milliseconds.</summary>
        public double? IdleLatencyMs => SpeedTestMetrics.Median(IdleLatencySamples);

        /// <summary>How much the round trips of the idle connection varied, in milliseconds.</summary>
        public double? JitterMs => SpeedTestMetrics.Jitter(IdleLatencySamples);
    }

    /// <summary>HTTP round-trip latency includes endpoint processing. Jitter is the mean
    /// absolute difference between consecutive successful round trips, in milliseconds.</summary>
    public static class SpeedTestMetrics
    {
        /// <summary>The average speed in megabits per second, counting a megabit as a million bits. Null when no data
        /// moved or no time passed.</summary>
        public static double? MegabitsPerSecond(long bytes, TimeSpan elapsed) =>
            bytes > 0 && elapsed.TotalSeconds > 0 ? bytes * 8d / elapsed.TotalSeconds / 1000000d : null;

        /// <summary>The middle value of the samples, or the mean of the middle two. Negative and undefined samples are
        /// left out, and the result is null when none remain.</summary>
        public static double? Median(IEnumerable<double> samples)
        {
            var values = samples.Where(IsSample).OrderBy(value => value).ToArray();
            if (values.Length == 0) return null;
            int middle = values.Length / 2;
            return values.Length % 2 == 0 ? (values[middle - 1] + values[middle]) / 2 : values[middle];
        }

        /// <summary>The average difference between each sample and the one before it. Negative and undefined samples are
        /// left out, and the result is null when fewer than two remain.</summary>
        public static double? Jitter(IEnumerable<double> samples)
        {
            var values = samples.Where(IsSample).ToArray();
            if (values.Length < 2) return null;
            double difference = 0;
            for (int i = 1; i < values.Length; i++) difference += Math.Abs(values[i] - values[i - 1]);
            return difference / (values.Length - 1);
        }

        private static bool IsSample(double value) => value >= 0 && !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
