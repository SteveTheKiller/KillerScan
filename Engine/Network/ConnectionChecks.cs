using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace KillerScan.Engine
{
    /// <summary>Single checks against one address: a ping, a traceroute, a TCP connection and the route to it. The
    /// app's Keep Alive view and network tools use them.</summary>
    public static class ConnectionChecks
    {
        /// <summary>Reads a list of IP addresses separated by commas, semicolons or line breaks, and drops
        /// repeats. False when any piece isn't an address, or when there are none or more than 16.</summary>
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

        /// <summary>Pings an address once and returns the round trip in milliseconds, or null when no answer came
        /// within 1.2 seconds or the ping couldn't be sent.</summary>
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
            /// <summary>How many hops from this computer the router is, starting at 1.</summary>
            public int Ttl { get; } = ttl;
            /// <summary>The router or host that answered, or null when this hop stayed silent.</summary>
            public IPAddress? Address { get; } = address;
            /// <summary>The round trip to this hop in milliseconds, or null when it stayed silent.</summary>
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

        /// <summary>True when the port accepts a TCP connection within 1.5 seconds. False when it refuses or stays
        /// silent. The connection is closed again without sending anything.</summary>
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

        /// <summary>Waits up to 1.5 seconds for a task that can't be canceled itself, such as a name lookup, then
        /// throws <see cref="TimeoutException"/>. The task is only left behind, not stopped.</summary>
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

        /// <summary>Waits up to 1.5 seconds for a task that can't be canceled itself and returns its result, or
        /// throws <see cref="TimeoutException"/>. The task is only left behind, not stopped.</summary>
        public static async Task<T> BoundedAsync<T>(Task<T> task, CancellationToken token)
        {
            await BoundedAsync((Task)task, token).ConfigureAwait(false);
            return await task.ConfigureAwait(false);
        }

        /// <summary>The interface and next hop the OS would route this address through.</summary>
        public static (string Interface, string NextHop)? Route(IPAddress address) =>
            NetworkPlatform.Current.BestRoute(address);
    }

    /// <summary>The running tally for one address that is checked again and again, such as a Keep Alive target.</summary>
    public sealed class ConnectionSample
    {
        /// <summary>The address being checked, as the caller wrote it.</summary>
        public string Address { get; }

        /// <summary>How many checks have been recorded, answered or not.</summary>
        public int Sent { get; private set; }

        /// <summary>How many of the checks got an answer.</summary>
        public int Received { get; private set; }

        /// <summary>The newest round trip in milliseconds, or null when the newest check got no answer.</summary>
        public long? Latest { get; private set; }

        /// <summary>The mean round trip of the answered checks in milliseconds, or 0 while none has been answered.</summary>
        public double Average => Received == 0 ? 0 : (double)_total / Received;

        /// <summary>The share of checks that got no answer, from 0 to 100.</summary>
        public double Loss => Sent == 0 ? 0 : 100.0 * (Sent - Received) / Sent;

        /// <summary>When the address last started or stopped answering. The first check counts as a change.</summary>
        public DateTimeOffset? Changed { get; private set; }
        private long _total;

        /// <summary>Starts an empty tally for an address.</summary>
        public ConnectionSample(string address) => Address = address;

        /// <summary>Adds one check: its round trip in milliseconds, or null for no answer. Returns true when the
        /// address has just started or stopped answering, and for the first check.</summary>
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
