using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace KillerScan.Engine
{
    /// <summary>Windows implementation: arp.exe, iphlpapi and dnsapi.</summary>
#if NET
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
#endif
    public sealed class WindowsNetworkPlatform : INetworkPlatform, IAdapterPlatform
    {
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(int destIp, int srcIp, byte[] macAddr, ref int macLen);

        [DllImport("dnsapi.dll", ExactSpelling = true)]
        private static extern bool DnsFlushResolverCache();

        [StructLayout(LayoutKind.Sequential)]
        private struct ForwardRow
        {
            public uint Destination, Mask, Policy, NextHop, InterfaceIndex, Type, Protocol,
                Age, NextHopAs, Metric1, Metric2, Metric3, Metric4, Metric5;
        }

        [DllImport("iphlpapi.dll")]
        private static extern uint GetBestRoute(uint destination, uint source, out ForwardRow route);

        /// <summary>Starts watching for network changes, so adapter names are read again after one.</summary>
        public WindowsNetworkPlatform()
        {
            // An adapter renamed, or an index reused after a VPN reconnects, would otherwise keep
            // its old name here and make a bound scan refuse a target it can reach.
            NetworkChange.NetworkAddressChanged += (_, _) => _interfaceNames.Clear();
        }

        /// <summary>Reads the system ARP cache via arp -a.</summary>
        public IReadOnlyDictionary<string, string> ReadNeighborCache() => RunArp("-a");

        /// <summary>
        /// The ARP cache of the one adapter with this address (arp -a -N). A bound scan seeds
        /// hosts only from its own adapter, even when another adapter carries the same subnet.
        /// </summary>
        IReadOnlyDictionary<string, string> IAdapterPlatform.ReadNeighborCacheOn(ScanBinding binding) => RunArp("-a -N " + binding.LocalAddress);

        /// <summary>
        /// The arp.exe start info. The full System32 path and working directory matter: a bare name
        /// makes Windows look in the application folder and the current folder first, so a portable
        /// copy run from Downloads would start any arp.exe that happened to sit beside it.
        /// </summary>
        internal static ProcessStartInfo ArpStart(string arguments)
        {
            string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            return new ProcessStartInfo(Path.Combine(system, "arp.exe"), arguments)
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = system
            };
        }

        /// <summary>
        /// Windows' neighbor cache limit per interface, from netsh, or null when it cannot be read.
        /// Client Windows defaults to 256 and Server to 1024. netsh's labels are localized, so a
        /// non-English Windows reports null rather than a guess.
        /// </summary>
        internal static int? ReadNeighborCacheLimit()
        {
            try
            {
                string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
                using var proc = Process.Start(new ProcessStartInfo(Path.Combine(system, "netsh.exe"), "interface ipv4 show global")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = system
                });
                if (proc == null) return null;
                var output = proc.StandardOutput.ReadToEndAsync().ObserveFault();
                if (!proc.WaitForExit(3000))
                {
                    try { proc.Kill(); } catch { }
                    return null;
                }
                return ParseNeighborCacheLimit(output.GetAwaiter().GetResult());
            }
            catch { return null; }
        }

        internal static int? ParseNeighborCacheLimit(string netshOutput)
        {
            var match = System.Text.RegularExpressions.Regex.Match(netshOutput, @"Neighbor Cache Limit\s*:\s*(\d+)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return match.Success && int.TryParse(match.Groups[1].Value, out int limit) ? limit : null;
        }

        private static IReadOnlyDictionary<string, string> RunArp(string arguments)
        {
            try
            {
                using var proc = Process.Start(ArpStart(arguments));
                if (proc == null) return new Dictionary<string, string>();
                // Read asynchronously so the deadline bounds a stalled arp.exe instead of the read.
                var output = proc.StandardOutput.ReadToEndAsync().ObserveFault();
                if (!proc.WaitForExit(3000))
                {
                    try { proc.Kill(); } catch { }
                    return new Dictionary<string, string>();
                }
                return output.Wait(1000) ? ArpOutput.Parse(output.Result) : new Dictionary<string, string>();
            }
            catch { }
            return new Dictionary<string, string>();
        }

        /// <summary>Asks for one address's MAC with Windows' SendARP and waits for the answer. An address nobody
        /// uses holds the call for about 4 seconds and then gives an empty string.</summary>
        public string ResolveMac(IPAddress address) => ResolveMacFrom(address, null);

        string IAdapterPlatform.ResolveMacOn(IPAddress address, ScanBinding binding) => ResolveMacFrom(address, binding.LocalAddress);

        /// <summary>ARP from a given local address, which makes Windows ask on that adapter.</summary>
        private static string ResolveMacFrom(IPAddress address, IPAddress? source)
        {
            try
            {
                byte[] mac = new byte[6];
                int macLen = mac.Length;
                int ipInt = BitConverter.ToInt32(address.GetAddressBytes(), 0);
                int sourceInt = source == null ? 0 : BitConverter.ToInt32(source.GetAddressBytes(), 0);
                int result = SendARP(ipInt, sourceInt, mac, ref macLen);
                if (result == 0)
                {
                    string macStr = string.Join(":", mac.Select(b => b.ToString("X2")));
                    if (macStr != "00:00:00:00:00:00")
                        return macStr;
                }
            }
            catch { }
            return string.Empty;
        }

        /// <summary>Clears the DNS cache Windows keeps for every program, as ipconfig /flushdns does. A failure is
        /// ignored, because the scan works without it.</summary>
        public void FlushDnsCache()
        {
            try { DnsFlushResolverCache(); }
            catch { }
        }

        /// <summary>The adapter and next hop Windows' routing table gives for an IPv4 address. The next hop is empty
        /// when the address is on the adapter's own network. Null for IPv6 and when there is no route.</summary>
        public (string Interface, string NextHop)? BestRoute(IPAddress address)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork) return null;
            if (GetBestRoute(BitConverter.ToUInt32(address.GetAddressBytes(), 0), 0, out var route) != 0) return null;
            return (InterfaceName(route.InterfaceIndex),
                route.NextHop == 0 ? string.Empty : new IPAddress(route.NextHop).ToString());
        }

        // A bound scan asks for the route of every target, so adapter names are cached by index
        // and the adapter list is only reread when an index is not in the cache.
        private readonly System.Collections.Concurrent.ConcurrentDictionary<uint, string> _interfaceNames = new();

        private string InterfaceName(uint index)
        {
            if (_interfaceNames.TryGetValue(index, out var name)) return name;
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    if (adapter.GetIPProperties().GetIPv4Properties() is { } v4) _interfaceNames[(uint)v4.Index] = adapter.Name;
                }
                catch (NetworkInformationException) { }
            }
            return _interfaceNames.TryGetValue(index, out name) ? name : index.ToString();
        }
    }

    /// <summary>Parses arp -a output lines such as "192.168.1.1  00-00-5e-00-53-01  dynamic".</summary>
    internal static class ArpOutput
    {
        internal static Dictionary<string, string> Parse(string output)
        {
            var cache = new Dictionary<string, string>();
            foreach (var line in output.Split('\n'))
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                var parts = trimmed.Split([' '], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    string ip = parts[0];
                    string mac = parts[1].Replace('-', ':').ToUpperInvariant();
                    // The group bit marks broadcast (FF:FF:...) and multicast (01:00:5E:...) rows,
                    // which arp -a always lists but which are never devices.
                    if (IPAddress.TryParse(ip, out _) && mac.Length == 17 && mac.Contains(':')
                        && int.TryParse(mac.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out int first)
                        && (first & 1) == 0 && mac != "00:00:00:00:00:00")   // an unresolved, "invalid" row
                        cache[ip] = mac;
                }
            }
            return cache;
        }
    }
}
