#if NET
using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace KillerScan.Engine
{
    /// <summary>Linux implementation: the kernel's neighbor table and routes, read without root.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    public sealed class LinuxNetworkPlatform : INetworkPlatform, IAdapterPlatform
    {
        [DllImport("libc", SetLastError = true)]
        private static extern int socket(int domain, int type, int protocol);

        [DllImport("libc", SetLastError = true)]
        private static extern int close(int descriptor);

        [DllImport("libc", SetLastError = true)]
        private static extern nint send(int descriptor, byte[] buffer, nuint length, int flags);

        [DllImport("libc", SetLastError = true)]
        private static extern nint recv(int descriptor, byte[] buffer, nuint length, int flags);

        [DllImport("libc", SetLastError = true)]
        private static extern int ioctl(int descriptor, nuint request, byte[] argument);

        [DllImport("libc", SetLastError = true)]
        private static extern IntPtr if_indextoname(uint index, byte[] name);

        [DllImport("libc", SetLastError = true)]
        private static extern uint if_nametoindex(string name);

        /// <summary>How long one address is asked for. The kernel sends three ARP requests a second
        /// apart and gives up after the third second.</summary>
        private static readonly TimeSpan ResolveTimeout = TimeSpan.FromSeconds(3.2);
        private static readonly TimeSpan StaleTimeout = TimeSpan.FromSeconds(8.5);
        private const int PollMs = 50;

        /// <summary>The kernel's neighbor table for every adapter, from /proc/net/arp. Empty when that file can't
        /// be read.</summary>
        public IReadOnlyDictionary<string, string> ReadNeighborCache() => ReadNeighbors(null);

        IReadOnlyDictionary<string, string> IAdapterPlatform.ReadNeighborCacheOn(ScanBinding binding) => ReadNeighbors(binding.InterfaceName);

        private static IReadOnlyDictionary<string, string> ReadNeighbors(string? device)
        {
            try { return LinuxNeighborTable.Parse(File.ReadAllText("/proc/net/arp"), device); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new Dictionary<string, string>();
        }

        /// <summary>Past a router there is only the router's MAC, so an off-link address has none.</summary>
        public string ResolveMac(IPAddress address) =>
            Route(address) is { NextHop: "" } route ? Resolve(address, route.Interface, null) : string.Empty;

        string IAdapterPlatform.ResolveMacOn(IPAddress address, ScanBinding binding) => Resolve(address, binding.InterfaceName, binding);

        /// <summary>
        /// Linux has no call that asks for one address, and sending ARP directly takes root. Any
        /// datagram to an on-link address makes the kernel ask, so an empty one goes to the discard
        /// port and the neighbor table is watched for the answer. A silent address takes the whole
        /// timeout, which is how the scanner tells it from a request that never went out.
        /// </summary>
        private static string Resolve(IPAddress address, string device, ScanBinding? binding)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork) return string.Empty;
            try
            {
                if (OwnMac(address) is { } own) return own;
                // Loopback and point-to-point links such as WireGuard have no MAC addresses.
                if (!UsesArp(device)) return string.Empty;
                using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                // The kernel keeps a host's entry for minutes after it leaves, marked stale, so only an
                // entry it has confirmed lately counts. Without the netlink answer, any entry does.
                var state = NeighborState(address, device);
                if (state is { Confirmed: true, Mac: { } fresh }) return fresh;
                if (state == null && Neighbor(probe, address, device) is { } known) return known;
                if (binding != null)
                {
                    ScanSource.UseAdapter(probe, binding);
                    probe.Bind(new IPEndPoint(binding.LocalAddress, 0));
                }
                probe.SendTo([], new IPEndPoint(address, 9));
                // A stale entry is checked again only after the kernel's 5-second delay, and a host that
                // left takes three more one-second tries to fail, so it gets longer than a new address.
                var timeout = state is { Mac: not null } ? StaleTimeout : ResolveTimeout;
                var clock = Stopwatch.StartNew();
                while (clock.Elapsed < timeout)
                {
                    Thread.Sleep(PollMs);
                    if (NeighborState(address, device) is { } now)
                    {
                        if (now is { Confirmed: true, Mac: { } answered }) return answered;
                        if (now.Failed) break;
                    }
                    else if (Neighbor(probe, address, device) is { } answered) return answered;
                }
            }
            catch (SocketException) { }
            catch (NetworkInformationException) { }
            return string.Empty;
        }

        private static string? OwnMac(IPAddress address)
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    if (!adapter.GetIPProperties().UnicastAddresses.Any(unicast => unicast.Address.Equals(address))) continue;
                }
                catch (NetworkInformationException) { continue; }
                return LinuxNeighborTable.Format(adapter.GetPhysicalAddress().GetAddressBytes()) ?? string.Empty;
            }
            return null;
        }

        private static bool UsesArp(string device)
        {
            const int loopback = 0x8, noArp = 0x80;
            try
            {
                string flags = File.ReadAllText("/sys/class/net/" + device + "/flags").Trim();
                return (int.Parse(flags.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) & (loopback | noArp)) == 0;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (FormatException) { return false; }
        }

        /// <summary>One entry of the neighbor table. The sweep asks for hundreds of addresses at
        /// once, so each looks up its own entry instead of reading the whole table.</summary>
        private static string? Neighbor(Socket any, IPAddress address, string device)
        {
            const nuint getArpEntry = 0x8954;   // SIOCGARP
            const int complete = 0x2;
            // struct arpreq: the address, the MAC and the netmask as 16-byte sockaddrs with the
            // flags before the netmask, then the device name.
            var request = new byte[16 + 16 + 4 + 16 + 16];
            request[0] = (byte)AddressFamily.InterNetwork;
            address.GetAddressBytes().CopyTo(request, 4);
            byte[] name = Encoding.ASCII.GetBytes(device);
            if (name.Length > 15) return null;
            name.CopyTo(request, 52);
            if (ioctl((int)any.Handle, getArpEntry, request) != 0) return null;
            if ((BitConverter.ToInt32(request, 32) & complete) == 0) return null;
            return LinuxNeighborTable.Format(request.AsSpan(18, 6));
        }

        /// <summary>The kernel's own state for one neighbor entry, through rtnetlink, or null when the
        /// kernel cannot answer for a single address (before Linux 4.20).</summary>
        private static LinuxNeighborMessage.Entry? NeighborState(IPAddress address, string device)
        {
            uint index = if_nametoindex(device);
            if (index == 0) return null;
            const int netlink = 16, raw = 3, closeOnExec = 0x80000;
            int descriptor = socket(netlink, raw | closeOnExec, 0);
            if (descriptor < 0) return null;
            try
            {
                byte[] request = LinuxNeighborMessage.Request(address, index);
                if (send(descriptor, request, (nuint)request.Length, 0) != request.Length) return null;
                var reply = new byte[4096];
                int length = (int)recv(descriptor, reply, (nuint)reply.Length, 0);
                return length > 0 ? LinuxNeighborMessage.Parse(reply.AsSpan(0, length)) : null;
            }
            finally { close(descriptor); }
        }

        /// <summary>Asks systemd-resolved to forget its answers. Nothing waits for it, and a system
        /// without it has no shared cache to clear.</summary>
        public void FlushDnsCache()
        {
            const string resolvectl = "/usr/bin/resolvectl";
            if (!File.Exists(resolvectl)) return;
            try
            {
                var start = new ProcessStartInfo(resolvectl)
                {
                    RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = "/"
                };
                // A locked-down system refuses instead of asking the user for a password.
                start.ArgumentList.Add("--no-ask-password");
                start.ArgumentList.Add("flush-caches");
                Process.Start(start)?.Dispose();
            }
            catch (System.ComponentModel.Win32Exception) { }
        }

        /// <summary>The adapter and next hop the kernel would use for an IPv4 address, VPN routes included. The next
        /// hop is empty when the address is on the adapter's own network. Null for IPv6 and when there is no route.</summary>
        public (string Interface, string NextHop)? BestRoute(IPAddress address) => Route(address);

        /// <summary>
        /// Asks the kernel which way it would send to this address. /proc/net/route lists only the
        /// main table, and VPNs such as WireGuard put their routes in others.
        /// </summary>
        private static (string Interface, string NextHop)? Route(IPAddress address)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork) return null;
            const int netlink = 16, raw = 3, closeOnExec = 0x80000;
            int descriptor = socket(netlink, raw | closeOnExec, 0);
            if (descriptor < 0) return null;
            try
            {
                byte[] request = LinuxRouteMessage.Request(address);
                if (send(descriptor, request, (nuint)request.Length, 0) != request.Length) return null;
                var reply = new byte[4096];
                int length = (int)recv(descriptor, reply, (nuint)reply.Length, 0);
                if (length <= 0 || LinuxRouteMessage.Parse(reply.AsSpan(0, length)) is not { } route) return null;
                var name = new byte[16];
                if (if_indextoname(route.Index, name) == IntPtr.Zero) return null;
                return (Encoding.ASCII.GetString(name, 0, Array.IndexOf(name, (byte)0)), route.NextHop);
            }
            finally { close(descriptor); }
        }
    }

    /// <summary>The rtnetlink question "how would you reach this address" and its answer.</summary>
    internal static class LinuxRouteMessage
    {
        private const int Header = 16, RouteHeader = 12;

        internal static byte[] Request(IPAddress address)
        {
            var message = new byte[Header + RouteHeader + 8];
            BitConverter.TryWriteBytes(message.AsSpan(0), message.Length);
            BitConverter.TryWriteBytes(message.AsSpan(4), (ushort)26);  // RTM_GETROUTE
            BitConverter.TryWriteBytes(message.AsSpan(6), (ushort)1);   // NLM_F_REQUEST
            message[Header] = (byte)AddressFamily.InterNetwork;
            message[Header + 1] = 32;                                   // the whole address
            BitConverter.TryWriteBytes(message.AsSpan(Header + RouteHeader), (ushort)8);
            BitConverter.TryWriteBytes(message.AsSpan(Header + RouteHeader + 2), (ushort)1); // RTA_DST
            address.GetAddressBytes().CopyTo(message, Header + RouteHeader + 4);
            return message;
        }

        /// <summary>The adapter's index and the next hop, empty when the address is on-link, or
        /// null when there is no route.</summary>
        internal static (uint Index, string NextHop)? Parse(ReadOnlySpan<byte> reply)
        {
            const ushort newRoute = 24, outgoing = 4, gateway = 5, via = 18;
            if (reply.Length < Header + RouteHeader || BitConverter.ToUInt16(reply[4..]) != newRoute) return null;
            int end = Math.Min(reply.Length, BitConverter.ToInt32(reply));
            uint index = 0;
            string nextHop = string.Empty;
            for (int at = Header + RouteHeader; at + 4 <= end;)
            {
                int size = BitConverter.ToUInt16(reply[at..]);
                if (size < 4 || at + size > end) break;
                var value = reply.Slice(at + 4, size - 4);
                switch (BitConverter.ToUInt16(reply[(at + 2)..]))
                {
                    case outgoing when value.Length == 4: index = BitConverter.ToUInt32(value); break;
                    case gateway when value.Length == 4: nextHop = new IPAddress(value).ToString(); break;
                    // An IPv4 network behind an IPv6 router: the family, then the address.
                    case via when value.Length is 6 or 18: nextHop = new IPAddress(value[2..]).ToString(); break;
                }
                at += (size + 3) & ~3;
            }
            return index == 0 ? null : (index, nextHop);
        }
    }

    /// <summary>The rtnetlink question "what do you know about this neighbor" and its answer.</summary>
    internal static class LinuxNeighborMessage
    {
        private const int Header = 16, NeighborHeader = 12;
        private const ushort Incomplete = 0x01, Reachable = 0x02, Failed = 0x20, NoArp = 0x40, Permanent = 0x80;

        /// <summary>Confirmed is true only for an entry the kernel trusts now. Failed means the
        /// kernel asked and got no answer. No entry at all is neither.</summary>
        internal sealed record Entry(string? Mac, bool Confirmed, bool Failed);

        internal static byte[] Request(IPAddress address, uint index)
        {
            var message = new byte[Header + NeighborHeader + 8];
            BitConverter.TryWriteBytes(message.AsSpan(0), message.Length);
            BitConverter.TryWriteBytes(message.AsSpan(4), (ushort)30);  // RTM_GETNEIGH
            BitConverter.TryWriteBytes(message.AsSpan(6), (ushort)1);   // NLM_F_REQUEST
            message[Header] = (byte)AddressFamily.InterNetwork;
            BitConverter.TryWriteBytes(message.AsSpan(Header + 4), index);
            BitConverter.TryWriteBytes(message.AsSpan(Header + NeighborHeader), (ushort)8);
            BitConverter.TryWriteBytes(message.AsSpan(Header + NeighborHeader + 2), (ushort)1); // NDA_DST
            address.GetAddressBytes().CopyTo(message, Header + NeighborHeader + 4);
            return message;
        }

        /// <summary>The entry, a failed one when the kernel says there is none, or null when the
        /// kernel cannot answer this question at all.</summary>
        internal static Entry? Parse(ReadOnlySpan<byte> reply)
        {
            const ushort newNeighbor = 28, error = 2, linkAddress = 2;
            const int noEntry = -2;  // ENOENT
            if (reply.Length < Header) return null;
            ushort kind = BitConverter.ToUInt16(reply[4..]);
            if (kind == error)
                return reply.Length >= Header + 4 && BitConverter.ToInt32(reply[Header..]) == noEntry ? new Entry(null, false, false) : null;
            if (kind != newNeighbor || reply.Length < Header + NeighborHeader) return null;
            ushort state = BitConverter.ToUInt16(reply[(Header + 8)..]);
            int end = Math.Min(reply.Length, BitConverter.ToInt32(reply));
            string? mac = null;
            for (int at = Header + NeighborHeader; at + 4 <= end;)
            {
                int size = BitConverter.ToUInt16(reply[at..]);
                if (size < 4 || at + size > end) break;
                if (BitConverter.ToUInt16(reply[(at + 2)..]) == linkAddress) mac = LinuxNeighborTable.Format(reply.Slice(at + 4, size - 4));
                at += (size + 3) & ~3;
            }
            bool confirmed = (state & (Reachable | Permanent | NoArp)) != 0;
            bool failed = (state & (Failed | Incomplete)) == Failed;
            return new Entry(mac, confirmed && mac != null, failed);
        }
    }

    /// <summary>Parses /proc/net/arp: the address, hardware type, flags, MAC, mask and device.</summary>
    internal static class LinuxNeighborTable
    {
        internal static Dictionary<string, string> Parse(string table, string? device)
        {
            var cache = new Dictionary<string, string>();
            foreach (string line in table.Split('\n').Skip(1))
            {
                string[] fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (fields.Length < 6 || !IPAddress.TryParse(fields[0], out _)) continue;
                if (device != null && fields[5] != device) continue;
                // An address that is being asked for, or never answered, has no complete flag.
                if (!fields[2].StartsWith("0x", StringComparison.Ordinal)
                    || !int.TryParse(fields[2].AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int flags)
                    || (flags & 0x2) == 0) continue;
                byte[] mac;
                try { mac = Convert.FromHexString(fields[3].Replace(":", "")); }
                catch (FormatException) { continue; }
                if (Format(mac) is { } text) cache[fields[0]] = text;
            }
            return cache;
        }

        /// <summary>XX:XX:XX:XX:XX:XX, or null for a blank, broadcast or multicast address.</summary>
        internal static string? Format(ReadOnlySpan<byte> mac)
        {
            if (mac.Length != 6 || (mac[0] & 1) != 0 || mac.IndexOfAnyExcept((byte)0) < 0) return null;
            return string.Join(":", mac.ToArray().Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
        }
    }
}
#endif
