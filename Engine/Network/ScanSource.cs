using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace KillerScan.Engine
{
    /// <summary>
    /// Where this scan's probes come from. The scanner sets <see cref="Current"/> at the start of
    /// a run; it flows through every await and task of that run, so the static probe helpers
    /// bind their sockets, pings and ARP requests without each taking a parameter. Unbound, every
    /// helper behaves exactly as before and the system picks the route.
    /// </summary>
    internal static class ScanSource
    {
        private static readonly AsyncLocal<ScanBinding?> Run = new();

        internal static ScanBinding? Current
        {
            get => Run.Value;
            set => Run.Value = value;
        }

        /// <summary>Tests only: replaces the echo request, the one probe the suite cannot fake through the platform.</summary>
        internal static Func<IPAddress, int, Task<(bool Success, int Ttl)>>? PingOverride { get; set; }

        /// <summary>Tests only: replaces a deep probe's port-check connect, so a host that never answers can be staged.</summary>
        internal static Func<TcpClient, IPAddress, int, Task>? ConnectOverride { get; set; }

        internal static Task Connect(TcpClient client, IPAddress address, int port) =>
            ConnectOverride is { } fake ? fake(client, address, port) : client.ConnectAsync(address, port);

        internal static TcpClient Tcp()
        {
            var client = new TcpClient(AddressFamily.InterNetwork);
            if (Current is { } binding)
            {
                UseAdapter(client.Client, binding);
                client.Client.Bind(new IPEndPoint(binding.LocalAddress, 0));
            }
            return client;
        }

        internal static UdpClient Udp()
        {
            if (Current is not { } binding) return new UdpClient();
            var client = new UdpClient(new IPEndPoint(binding.LocalAddress, 0));
            UseAdapter(client.Client, binding);
            return client;
        }

        /// <summary>
        /// Windows sends from the adapter that owns a socket's address. Linux picks the adapter by
        /// route alone, so there the socket is also tied to the adapter by name. A kernel older than
        /// 5.7 keeps that for root, and the address is still bound.
        /// </summary>
        internal static void UseAdapter(Socket socket, ScanBinding binding)
        {
#if NET
            const int socketLevel = 1, bindToDevice = 25;
            if (!OperatingSystem.IsLinux()) return;
            try { socket.SetRawSocketOption(socketLevel, bindToDevice, System.Text.Encoding.ASCII.GetBytes(binding.InterfaceName + "\0")); }
            catch (SocketException) { }
#endif
        }

        /// <summary>An echo request; bound runs send it from the adapter's address.</summary>
        internal static async Task<(bool Success, int Ttl)> PingAsync(IPAddress address, int timeoutMs)
        {
            if (PingOverride is { } fake) return await fake(address, timeoutMs);
            var binding = Current;
#if NET
            if (OperatingSystem.IsLinux() && await LinuxEcho.SendAsync(address, timeoutMs, binding) is { } echoed) return echoed;
#endif
            // Linux without a ping socket for this account: the targets are on the bound adapter's own
            // network, so the system's ping reaches them through that adapter too.
            if (binding == null || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                using var ping = new Ping();
                // Ping throws for some failures (resources under a wide sweep, no route); that is no
                // reply, and the caller's TCP liveness check still gets its turn.
                try
                {
                    var reply = await ping.SendPingAsync(address, timeoutMs);
                    return (reply.Status == IPStatus.Success, reply.Options?.Ttl ?? 0);
                }
                catch (PingException) { return (false, 0); }
            }
#pragma warning disable CA1416 // only Windows reaches this line
            return await WindowsEcho.SendAsync(binding.LocalAddress, address, timeoutMs);
#pragma warning restore CA1416
        }

        /// <summary>The MAC for an address; bound runs ask on the adapter.</summary>
        internal static string ResolveMac(IPAddress address) =>
            Current is { } binding && NetworkPlatform.Current is IAdapterPlatform platform
                ? platform.ResolveMacOn(address, binding)
                : NetworkPlatform.Current.ResolveMac(address);
    }
}
