using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace KillerScan.Engine
{
    public static class ConnectionChecks
    {
        public static bool TryTargets(string text, out IPAddress[] addresses)
        {
            var parts = text.Split([',', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            var parsed = new List<IPAddress>();
            foreach (string part in parts)
            {
                if (!IPAddress.TryParse(part.Trim(), out var address)) { addresses = []; return false; }
                if (!parsed.Contains(address)) parsed.Add(address);
            }
            addresses = [.. parsed];
            return addresses.Length is > 0 and <= 16;
        }

        /// <summary>Test seam: replaces the real ping, as ScanSource.PingOverride does for scans.</summary>
        internal static Func<IPAddress, Task<long?>>? PingOverride;

        public static async Task<long?> PingAsync(IPAddress address)
        {
            if (PingOverride is { } fake) return await fake(address).ConfigureAwait(false);
            using var ping = new Ping();
            try
            {
                var reply = await ping.SendPingAsync(address, 1200).ConfigureAwait(false);
                return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
            }
            catch (PingException) { return null; }
            catch (SocketException) { return null; }
        }

        /// <summary>One traceroute hop: who answered, and how long it took.</summary>
        public readonly struct Hop(int ttl, IPAddress? address, long? latency, bool arrived)
        {
            public int Ttl { get; } = ttl;
            public IPAddress? Address { get; } = address;
            public long? Latency { get; } = latency;
            /// <summary>True once a hop is the destination itself, so the caller stops walking.</summary>
            public bool Arrived { get; } = arrived;
        }

        /// <summary>
        /// Walks the path to <paramref name="address"/> by raising the TTL one hop at a time.
        /// A router that drops the expiry notice shows as a timeout rather than ending the walk,
        /// because a single silent hop in the middle is normal and says nothing about the rest.
        /// </summary>
        /// <remarks>
        /// Reports each hop through <paramref name="report"/> as it lands rather than returning a
        /// list, so the caller can fill a table live. net48 has no IAsyncEnumerable without an
        /// extra package, and one callback is not worth taking that dependency for.
        /// </remarks>
        public static async Task TraceAsync(IPAddress address, int maxHops, Action<Hop> report,
            CancellationToken token)
        {
#if !NET
            var buffer = new byte[32];
#else
            // The first ping also pays for loading the ping code, which would be added to the first hop.
            try { using var warm = new Ping(); await warm.SendPingAsync(IPAddress.Loopback, 500).ConfigureAwait(false); }
            catch (Exception error) when (error is PingException or SocketException) { }
#endif
            for (int ttl = 1; ttl <= maxHops; ttl++)
            {
                token.ThrowIfCancellationRequested();
                using var ping = new Ping();
                PingReply? reply = null;
                // Windows reports RoundtripTime 0 on a TTL-expired notice, so every hop but the
                // last would read 0 ms. Time the exchange here instead and use that throughout.
                var clock = System.Diagnostics.Stopwatch.StartNew();
                try
                {
#if NET
                    // No payload of our own: without root, Linux and macOS only send the default one.
                    reply = await ping.SendPingAsync(address, TimeSpan.FromSeconds(2), null,
                        new PingOptions(ttl, true), token).ConfigureAwait(false);
#else
                    reply = await ping.SendPingAsync(address, 2000, buffer,
                        new PingOptions(ttl, true)).ConfigureAwait(false);
#endif
                }
                catch (PingException) { }
                catch (SocketException) { }
                clock.Stop();
                token.ThrowIfCancellationRequested();

                // A router that answers "unreachable" is the end of the path, as tracert treats it:
                // its hop is shown with its address and the walk stops instead of timing out to the
                // hop limit.
                if (reply is { Status: IPStatus.DestinationHostUnreachable or IPStatus.DestinationNetworkUnreachable
                        or IPStatus.DestinationProtocolUnreachable or IPStatus.DestinationPortUnreachable } unreachable
                    && unreachable.Address != null && !unreachable.Address.Equals(System.Net.IPAddress.Any))
                {
                    report(new Hop(ttl, unreachable.Address, unreachable.RoundtripTime > 0 ? unreachable.RoundtripTime : clock.ElapsedMilliseconds, false));
                    break;
                }
                // An expired hop is TtlExpired on Windows and TimeExceeded everywhere else.
                if (reply == null || reply.Status is not (IPStatus.Success or IPStatus.TtlExpired or IPStatus.TimeExceeded))
                {
                    report(new Hop(ttl, null, null, false));
                    continue;
                }
                bool arrived = reply.Status == IPStatus.Success;
                report(new Hop(ttl, reply.Address, HopLatency(arrived, reply.RoundtripTime, clock.ElapsedMilliseconds), arrived));
                if (arrived) return;
            }
        }

        // Prefer the stack's own figure, where zero on a real reply means under a millisecond.
        // Windows does not fill it in on a TTL-expired notice, so the measured time stands in.
        internal static long HopLatency(bool arrived, long reported, long measured) => arrived || reported > 0 ? reported : measured;

        public static async Task<bool> TcpAsync(IPAddress address, int port, CancellationToken token)
        {
            using var client = new TcpClient(address.AddressFamily);
            try
            {
                await BoundedAsync(client.ConnectAsync(address, port), token).ConfigureAwait(false);
                return client.Connected;
            }
            catch (SocketException) { return false; }
            catch (TimeoutException) { return false; }
        }

        public static async Task BoundedAsync(Task task, CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            var winner = await Task.WhenAny(task, Task.Delay(1500, timeout.Token)).ConfigureAwait(false);
            if (winner != task)
            {
                // DNS cannot be canceled on net48. Observe a late fault without holding up the UI.
                _ = task.ObserveFault();
                token.ThrowIfCancellationRequested();
                throw new TimeoutException();
            }
            timeout.Cancel();
            await task.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
        }

        public static async Task<T> BoundedAsync<T>(Task<T> task, CancellationToken token)
        {
            await BoundedAsync((Task)task, token).ConfigureAwait(false);
            return await task.ConfigureAwait(false);
        }

        /// <summary>The interface and next hop the OS would route this address through.</summary>
        public static (string Interface, string NextHop)? Route(IPAddress address) =>
            NetworkPlatform.Current.BestRoute(address);
    }

    public sealed class ConnectionSample
    {
        public string Address { get; }
        public int Sent { get; private set; }
        public int Received { get; private set; }
        public long? Latest { get; private set; }
        public double Average => Received == 0 ? 0 : (double)_total / Received;
        public double Loss => Sent == 0 ? 0 : 100.0 * (Sent - Received) / Sent;
        public DateTimeOffset? Changed { get; private set; }
        private long _total;
        public ConnectionSample(string address) => Address = address;
        public bool Record(long? latency, DateTimeOffset time)
        {
            bool changed = Sent == 0 || Latest.HasValue != latency.HasValue;
            Sent++;
            Latest = latency;
            if (latency.HasValue) { Received++; _total += latency.Value; }
            if (changed) Changed = time;
            return changed;
        }
    }
}
