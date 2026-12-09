using System.Net;

namespace KillerScan.Engine
{
    /// <summary>
    /// Works out which switch port each device is plugged into, from the switches' own tables over SNMP: the bridge
    /// forwarding table (which MAC was learned on which port, BRIDGE-MIB or Q-BRIDGE-MIB) and the LLDP neighbor
    /// table (which switch is on the other end of a port). The router is the top; the switch it hangs off is under it,
    /// further switches under that one, and every device under the switch port that learned its MAC.
    ///
    /// A port that leads to another switch learns every MAC behind that switch too, so a device is put on a switch
    /// port only when no other switch sits between them: if a switch X is on that port and X learned the device on a
    /// port that does not lead back, X is closer. An unmanaged switch has no address and no tables, so the devices
    /// behind it land on the managed port it is plugged into.
    /// </summary>
    public static class SwitchMap
    {
        /// <summary>One switch's tables: its own MACs, each learned MAC's port name, and its LLDP neighbors.</summary>
        public sealed record Bridge(string Ip, IReadOnlyCollection<string> OwnMacs, IReadOnlyDictionary<string, string> MacPorts,
            IReadOnlyList<Neighbor> Neighbors);

        /// <summary>The far end of a port as LLDP reports it: its chassis MAC or management address, either may be missing.</summary>
        public sealed record Neighbor(string LocalPort, string? Mac, string? Ip);

        /// <summary>Where a device hangs: the switch (or the router) above it and the port name between them.</summary>
        public sealed record Link(string ParentIp, string Port);

        // dot1dBaseBridgeAddress.0: a switch answers this; anything else is not a bridge.
        internal static readonly uint[] BridgeAddress = [1, 3, 6, 1, 2, 1, 17, 1, 1, 0];
        private static readonly uint[] BasePortIfIndex = [1, 3, 6, 1, 2, 1, 17, 1, 4, 1, 2];
        private static readonly uint[] IfName = [1, 3, 6, 1, 2, 1, 31, 1, 1, 1, 1];
        private static readonly uint[] IfDescr = [1, 3, 6, 1, 2, 1, 2, 2, 1, 2];
        private static readonly uint[] QFdbPort = [1, 3, 6, 1, 2, 1, 17, 7, 1, 2, 2, 1, 2];
        private static readonly uint[] FdbPort = [1, 3, 6, 1, 2, 1, 17, 4, 3, 1, 2];
        private static readonly uint[] LldpRemChassisSubtype = [1, 0, 8802, 1, 1, 2, 1, 4, 1, 1, 4];
        private static readonly uint[] LldpRemChassisId = [1, 0, 8802, 1, 1, 2, 1, 4, 1, 1, 5];
        private static readonly uint[] LldpRemManAddr = [1, 0, 8802, 1, 1, 2, 1, 4, 2, 1, 3];
        private static readonly uint[] LldpLocPortDesc = [1, 0, 8802, 1, 1, 2, 1, 3, 7, 1, 4];

        /// <summary>"AA:BB:CC:DD:EE:FF" from six bytes; empty for anything else.</summary>
        public static string MacText(byte[] bytes) =>
            bytes.Length == 6 ? string.Join(":", bytes.Select(b => b.ToString("X2"))) : string.Empty;

        /// <summary>A MAC in any common spelling (colons, dashes, dots, either case) as "AA:BB:CC:DD:EE:FF"; empty if invalid.</summary>
        public static string NormalizeMac(string? text)
        {
            string hex = new((text ?? string.Empty).Where(Uri.IsHexDigit).ToArray());
            if (hex.Length != 12) return string.Empty;
            return string.Join(":", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2).ToUpperInvariant()));
        }

        /// <summary>
        /// Asks every device whether it is a switch, reads the tables of each that is, and sets each device's SwitchIp
        /// and SwitchPort. Devices with nothing to go on are cleared. A switch that stays silent costs one timeout;
        /// the whole step stops at the budget and places what it has by then.
        /// </summary>
        public static async Task DiscoverAsync(IReadOnlyList<NetworkDevice> devices, string gatewayIp, string community,
            CancellationToken ct, TimeSpan? budget = null)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(budget ?? TimeSpan.FromSeconds(20));
            var bridges = new System.Collections.Concurrent.ConcurrentBag<Bridge>();
            using var gate = new SemaphoreSlim(64);
            var reads = devices.Where(d => IPAddress.TryParse(d.IpAddress, out var a) && a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                .Select(async device =>
                {
                    await gate.WaitAsync(limit.Token).ConfigureAwait(false);
                    try
                    {
                        var client = new Snmp(IPAddress.Parse(device.IpAddress), community) { Timeout = 800 };
                        if (await ReadBridgeAsync(client, device.IpAddress, limit.Token).ConfigureAwait(false) is { } bridge) bridges.Add(bridge);
                    }
                    finally { gate.Release(); }
                });
            try { await Task.WhenAll(reads).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
            ct.ThrowIfCancellationRequested();

            // The scan is awaited from the window, so the placement runs on the pool, not the UI thread.
            var found = bridges.ToList();
            var map = await Task.Run(() => Place(found, devices, gatewayIp), ct).ConfigureAwait(false);
            foreach (var device in devices)
            {
                if (map.TryGetValue(device.IpAddress, out var link)) { device.SwitchIp = link.ParentIp; device.SwitchPort = link.Port; }
                else { device.SwitchIp = string.Empty; device.SwitchPort = string.Empty; }
            }
        }

        /// <summary>One switch's tables, or null when the address is not a switch (or the community is wrong).</summary>
        internal static async Task<Bridge?> ReadBridgeAsync(Snmp client, string ip, CancellationToken ct)
        {
            var own = await client.GetAsync(BridgeAddress, ct).ConfigureAwait(false);
            string ownMac = own == null ? string.Empty : MacText(own.Value);
            if (ownMac.Length == 0) return null;

            var ifIndex = new Dictionary<uint, long>();
            foreach (var row in await client.WalkAsync(BasePortIfIndex, ct).ConfigureAwait(false)) ifIndex[Last(row.Oid)] = row.Number;
            var names = new Dictionary<long, string>();
            foreach (var row in await client.WalkAsync(IfName, ct).ConfigureAwait(false)) if (row.Text.Length > 0) names[Last(row.Oid)] = row.Text;
            if (names.Count == 0)
                foreach (var row in await client.WalkAsync(IfDescr, ct).ConfigureAwait(false)) if (row.Text.Length > 0) names[Last(row.Oid)] = row.Text;
            string PortName(long port) =>
                ifIndex.TryGetValue((uint)port, out long index) && names.TryGetValue(index, out string? name) ? name : "port " + port;

            var macPorts = new Dictionary<string, string>();
            // Q-BRIDGE lists a MAC once per VLAN, so a big switch's table runs well past the walk's usual cap.
            var fdb = await client.WalkAsync(QFdbPort, ct, FdbLimit).ConfigureAwait(false);
            if (fdb.Count == 0) fdb = await client.WalkAsync(FdbPort, ct, FdbLimit).ConfigureAwait(false);
            foreach (var row in fdb)
            {
                // The index ends in the MAC's six octets (Q-BRIDGE puts the VLAN's filtering database id before it).
                // Port 0 is the switch itself.
                if (row.Number <= 0 || row.Oid.Length < 6) continue;
                var octets = row.Oid.Skip(row.Oid.Length - 6).ToArray();
                if (octets.Any(o => o > 255)) continue;
                string mac = MacText([.. octets.Select(o => (byte)o)]);
                if (mac.Length > 0 && !macPorts.ContainsKey(mac)) macPorts[mac] = PortName(row.Number);
            }

            var neighbors = new List<Neighbor>();
            var subtypes = (await client.WalkAsync(LldpRemChassisSubtype, ct).ConfigureAwait(false)).ToDictionary(r => Index(r.Oid, LldpRemChassisSubtype), r => r.Number);
            var chassis = await client.WalkAsync(LldpRemChassisId, ct).ConfigureAwait(false);
            var addresses = new Dictionary<string, string>();
            foreach (var row in await client.WalkAsync(LldpRemManAddr, ct).ConfigureAwait(false))
            {
                // timeMark.localPort.remIndex.addrSubtype(1 = IPv4).length(4).a.b.c.d
                var parts = row.Oid.Skip(LldpRemManAddr.Length).ToArray();
                if (parts.Length == 9 && parts[3] == 1 && parts[4] == 4 && parts.Skip(5).All(p => p <= 255))
                    addresses[string.Join(".", parts.Take(3))] = string.Join(".", parts.Skip(5));
            }
            var portDesc = new Dictionary<uint, string>();
            foreach (var row in await client.WalkAsync(LldpLocPortDesc, ct).ConfigureAwait(false)) if (row.Text.Length > 0) portDesc[Last(row.Oid)] = row.Text;
            foreach (var row in chassis)
            {
                string index = Index(row.Oid, LldpRemChassisId);
                var parts = row.Oid.Skip(LldpRemChassisId.Length).ToArray();
                if (parts.Length != 3) continue;
                string? mac = subtypes.TryGetValue(index, out long subtype) && subtype == 4 ? MacText(row.Value) : null;
                addresses.TryGetValue(index, out string? address);
                if (string.IsNullOrEmpty(mac) && address == null) continue;
                // LLDP's local port number matches the bridge port number on the switches this reads; its own
                // description is the fallback when the bridge table has no name for it.
                string port = ifIndex.ContainsKey(parts[1]) ? PortName(parts[1])
                    : portDesc.TryGetValue(parts[1], out string? desc) ? desc : "port " + parts[1];
                neighbors.Add(new Neighbor(port, string.IsNullOrEmpty(mac) ? null : mac, address));
            }
            return new Bridge(ip, [ownMac], macPorts, neighbors);
        }

        // A forwarding table's row cap: 64k rows is every MAC on 16 VLANs of a 4k-entry switch.
        private const int FdbLimit = 65536;

        private static string Index(uint[] oid, uint[] root) => string.Join(".", oid.Skip(root.Length));

        private static uint Last(uint[] oid) => oid[oid.Length - 1];

        /// <summary>
        /// Places every device it can: each switch under the switch (or router) it connects up to, and each other
        /// device under the switch port nearest it. The router itself is the top and is never placed.
        /// </summary>
        public static Dictionary<string, Link> Place(IReadOnlyList<Bridge> bridges, IReadOnlyList<NetworkDevice> devices, string gatewayIp)
        {
            var result = new Dictionary<string, Link>();
            if (bridges.Count == 0) return result;
            var byIp = new Dictionary<string, Bridge>();
            foreach (var bridge in bridges) byIp[bridge.Ip] = bridge;
            var deviceMac = new Dictionary<string, string>();
            foreach (var device in devices)
            {
                string mac = NormalizeMac(device.MacAddress);
                if (mac.Length > 0) deviceMac[device.IpAddress] = mac;
            }

            // Every MAC a switch answers to, and every switch a MAC belongs to.
            var bridgeMacs = byIp.ToDictionary(p => p.Key, p =>
            {
                var set = new HashSet<string>(p.Value.OwnMacs.Select(NormalizeMac).Where(m => m.Length > 0));
                if (deviceMac.TryGetValue(p.Key, out string? mac)) set.Add(mac);
                return set;
            });
            var macOwner = new Dictionary<string, string>();
            foreach (var pair in bridgeMacs) foreach (string mac in pair.Value) macOwner[mac] = pair.Key;
            var ports = byIp.ToDictionary(p => p.Key, p =>
            {
                var table = new Dictionary<string, string>();
                foreach (var entry in p.Value.MacPorts)
                {
                    string mac = NormalizeMac(entry.Key);
                    if (mac.Length > 0 && !table.ContainsKey(mac)) table[mac] = entry.Value;
                }
                return table;
            });

            // How many MACs each port learned, and the switches each port leads to, worked out once: the placement
            // asks these for every device and every switch pair, and a big table rescanned each time adds up.
            var load = ports.ToDictionary(p => p.Key, p => p.Value.GroupBy(e => e.Value).ToDictionary(g => g.Key, g => g.Count()));
            var toward = new Dictionary<(string, string), HashSet<string>>();

            string? PortOf(string bridge, string mac) => ports[bridge].TryGetValue(mac, out string? port) ? port : null;

            // The other switches a port leads to: one whose MAC was learned there, or LLDP's neighbor on it.
            HashSet<string> Toward(string bridge, string port)
            {
                if (toward.TryGetValue((bridge, port), out var known)) return known;
                var found = new HashSet<string>();
                foreach (string mac in bridgeMacs.Where(b => b.Key != bridge).SelectMany(b => b.Value))
                    if (PortOf(bridge, mac) == port && macOwner.TryGetValue(mac, out string? owner) && owner != bridge) found.Add(owner);
                foreach (var neighbor in byIp[bridge].Neighbors.Where(n => n.LocalPort == port))
                    if (Resolve(neighbor) is { } other && other != bridge) found.Add(other);
                toward[(bridge, port)] = found;
                return found;
            }

            string? Resolve(Neighbor neighbor)
            {
                if (neighbor.Mac != null && macOwner.TryGetValue(NormalizeMac(neighbor.Mac), out string? owner)) return owner;
                return neighbor.Ip != null && byIp.ContainsKey(neighbor.Ip) ? neighbor.Ip : null;
            }

            // The port on bridge that node sits on with no switch between them, or null.
            string? Direct(string bridge, string node, IEnumerable<string> macs)
            {
                foreach (string mac in macs)
                {
                    if (PortOf(bridge, mac) is not { } port) continue;
                    bool closer = Toward(bridge, port).Any(other => other != node
                        && PortOf(other, mac) is { } far && !Toward(other, far).Contains(bridge));
                    if (!closer) return port;
                }
                return null;
            }

            int Load(string bridge, string port) => load[bridge].TryGetValue(port, out int count) ? count : 0;

            (string Bridge, string Port)? Nearest(string node, IReadOnlyCollection<string> macs) =>
                byIp.Keys.Where(b => b != node)
                    .Select(b => (Bridge: b, Port: Direct(b, node, macs)))
                    .Where(c => c.Port != null)
                    .OrderBy(c => Load(c.Bridge, c.Port!)).ThenBy(c => c.Bridge, StringComparer.Ordinal)
                    .Select(c => ((string, string)?)(c.Bridge, c.Port!)).FirstOrDefault();

            // Switch to switch: the forwarding tables, then LLDP for a pair whose tables have aged out.
            var edges = byIp.Keys.ToDictionary(b => b, _ => new Dictionary<string, string>());
            foreach (string a in byIp.Keys)
                foreach (string b in byIp.Keys.Where(b => b != a))
                    if (Direct(b, a, bridgeMacs[a]) is { } port) edges[b][a] = port;
            foreach (var bridge in byIp.Values)
                foreach (var neighbor in bridge.Neighbors)
                    if (Resolve(neighbor) is { } other && other != bridge.Ip && !edges[bridge.Ip].ContainsKey(other))
                        edges[bridge.Ip][other] = neighbor.LocalPort;
            string? Between(string from, string to) =>
                edges[from].TryGetValue(to, out string? port) ? port : edges[to].TryGetValue(from, out port) ? port : null;

            // The top: the router itself when it reads as a switch, otherwise the switch the router is plugged into.
            var roots = new List<string>();
            if (byIp.ContainsKey(gatewayIp)) roots.Add(gatewayIp);
            else if (deviceMac.TryGetValue(gatewayIp, out string? routerMac) && Nearest(gatewayIp, [routerMac]) is { } top)
            {
                roots.Add(top.Bridge);
                result[top.Bridge] = new Link(gatewayIp, top.Port);
            }
            // Switches with no path up to the router still form their own trees.
            roots.AddRange(byIp.Keys.Where(b => !roots.Contains(b)).OrderByDescending(b => ports[b].Count).ThenBy(b => b, StringComparer.Ordinal));
            var seen = new HashSet<string>();
            foreach (string root in roots)
            {
                if (!seen.Add(root)) continue;
                var queue = new Queue<string>([root]);
                while (queue.Count > 0)
                {
                    string parent = queue.Dequeue();
                    foreach (string child in edges[parent].Keys.Concat(edges.Where(e => e.Value.ContainsKey(parent)).Select(e => e.Key))
                                 .Distinct().OrderBy(c => c, StringComparer.Ordinal))
                    {
                        if (!seen.Add(child)) continue;
                        result[child] = new Link(parent, Between(parent, child) ?? string.Empty);
                        queue.Enqueue(child);
                    }
                }
            }

            foreach (var pair in deviceMac)
            {
                // Switches are placed above; the router stays the top once a switch hangs off it.
                if (byIp.ContainsKey(pair.Key)) continue;
                if (pair.Key == gatewayIp && roots.Count > 0 && result.ContainsKey(roots[0])) continue;
                if (Nearest(pair.Key, [pair.Value]) is { } spot) result[pair.Key] = new Link(spot.Bridge, spot.Port);
            }
            return result;
        }
    }
}
