using System.Net;
using System.Net.Sockets;
using System.Text;
using KillerScan.Engine;

/// <summary>
/// Switch discovery: the SNMP walk against a loopback agent, and the placement of each device on the switch port
/// that learned its MAC. The fixture network is a router on the core switch's port 1, an edge switch on the core's
/// port 24, and devices on both switches, so every rule (direct port, a port that leads to another switch, the
/// router above the core) has a case.
/// </summary>
internal static class SwitchMapTests
{
    internal static async Task Run()
    {
        Placement();
        NoData();
        UnmanagedSwitch();
        LldpOnly();
        Codec();
        await Walk();
        Console.WriteLine("PASS: switch discovery walks SNMP tables and puts each device on its own switch port.");
    }

    private const string Router = "192.168.1.1", Core = "192.168.1.2", Edge = "192.168.1.3";
    private const string RouterMac = "00:00:00:00:00:01", CoreMac = "00:00:00:00:00:02", EdgeMac = "00:00:00:00:00:03";
    private const string PcMac = "00:00:00:00:00:10", NasMac = "00:00:00:00:00:11", TvMac = "00:00:00:00:00:12";

    private static List<NetworkDevice> Devices() =>
    [
        new() { IpAddress = Router, MacAddress = RouterMac },
        new() { IpAddress = Core, MacAddress = CoreMac },
        new() { IpAddress = Edge, MacAddress = EdgeMac },
        new() { IpAddress = "192.168.1.10", MacAddress = PcMac },
        new() { IpAddress = "192.168.1.11", MacAddress = NasMac.ToLowerInvariant() },
        new() { IpAddress = "192.168.1.12", MacAddress = TvMac.Replace(':', '-') },
    ];

    // Core: router on Gi1, NAS on Gi5, the edge switch and everything behind it on Gi24.
    // Edge: the PC on port 3, the TV on port 7, everything toward the core on port 1.
    private static List<SwitchMap.Bridge> Bridges() =>
    [
        new(Core, [CoreMac], new Dictionary<string, string>
        {
            [RouterMac] = "Gi1", [NasMac] = "Gi5", [EdgeMac] = "Gi24", [PcMac] = "Gi24", [TvMac] = "Gi24",
        }, []),
        new(Edge, [EdgeMac], new Dictionary<string, string>
        {
            [RouterMac] = "port 1", [CoreMac] = "port 1", [NasMac] = "port 1", [PcMac] = "port 3", [TvMac] = "port 7",
        }, []),
    ];

    private static void Placement()
    {
        var map = SwitchMap.Place(Bridges(), Devices(), Router);
        Expect(map, Core, Router, "Gi1");
        Expect(map, Edge, Core, "Gi24");
        Expect(map, "192.168.1.11", Core, "Gi5");
        Expect(map, "192.168.1.10", Edge, "port 3");
        Expect(map, "192.168.1.12", Edge, "port 7");
        Require(!map.ContainsKey(Router), "The router is the top of the tree, under nothing.");
    }

    private static void NoData()
    {
        Require(SwitchMap.Place([], Devices(), Router).Count == 0, "Without a switch that answers, nothing is placed.");
        var devices = Devices();
        devices.Add(new NetworkDevice { IpAddress = "192.168.1.50" });
        var map = SwitchMap.Place(Bridges(), devices, Router);
        Require(!map.ContainsKey("192.168.1.50"), "A device with no MAC is left where it was.");
    }

    // A dumb switch on the edge's port 9 with two devices behind it: both land on port 9, because nothing can see
    // the dumb switch itself.
    private static void UnmanagedSwitch()
    {
        var bridges = Bridges();
        var devices = Devices();
        devices.Add(new NetworkDevice { IpAddress = "192.168.1.20", MacAddress = "00:00:00:00:00:20" });
        devices.Add(new NetworkDevice { IpAddress = "192.168.1.21", MacAddress = "00:00:00:00:00:21" });
        var core = (Dictionary<string, string>)bridges[0].MacPorts;
        var edge = (Dictionary<string, string>)bridges[1].MacPorts;
        foreach (string mac in new[] { "00:00:00:00:00:20", "00:00:00:00:00:21" }) { core[mac] = "Gi24"; edge[mac] = "port 9"; }
        var map = SwitchMap.Place(bridges, devices, Router);
        Expect(map, "192.168.1.20", Edge, "port 9");
        Expect(map, "192.168.1.21", Edge, "port 9");
    }

    // Two switches whose forwarding tables are empty (aged out) still link through LLDP.
    private static void LldpOnly()
    {
        var bridges = new List<SwitchMap.Bridge>
        {
            new(Core, [CoreMac], new Dictionary<string, string> { [RouterMac] = "Gi1" }, [new("Gi24", EdgeMac, null)]),
            new(Edge, [EdgeMac], new Dictionary<string, string>(), [new("port 1", null, Core)]),
        };
        var map = SwitchMap.Place(bridges, Devices(), Router);
        Expect(map, Core, Router, "Gi1");
        Expect(map, Edge, Core, "Gi24");
    }

    // The packet layer: a community outside ASCII goes out byte for byte, and an OID part too big for 32 bits is
    // refused rather than cut down to some other, valid-looking OID.
    private static void Codec()
    {
        byte[] request = Snmp.Request("réseau", 0x41000001, 0xa0, SwitchMap.BridgeAddress, 0);
        Require(Snmp.TryReadRequest(request, out string community, out _, out _, out _) && community == "réseau",
            $"A non-ASCII community survives the trip, not \"{community}\".");

        uint[] oid = [1, 3, 6, 1, 4, 1, uint.MaxValue];
        byte[] reply = Snmp.Response("public", 0x41000002, oid, 0x02, [1]);
        Require(Snmp.TryReadResponse(reply, "public", 0x41000002, out var rows) && rows[0].Oid.Last() == uint.MaxValue,
            "The largest 32-bit OID part reads back whole.");
        // uint.MaxValue is 8F FF FF FF 7F; a first digit of 9F makes the same five bytes hold 33 bits.
        int at = Enumerable.Range(0, reply.Length - 4).First(i => reply[i] == 0x8f && reply[i + 1] == 0xff && reply[i + 4] == 0x7f);
        reply[at] = 0x9f;
        Require(!Snmp.TryReadResponse(reply, "public", 0x41000002, out _), "An OID part past 32 bits drops the reply.");
    }

    private static void Expect(Dictionary<string, SwitchMap.Link> map, string ip, string parent, string port) =>
        Require(map.TryGetValue(ip, out var link) && link.ParentIp == parent && link.Port == port,
            $"{ip} sits under {parent} on {port}, not {(map.TryGetValue(ip, out var got) ? got.ParentIp + " on " + got.Port : "nothing")}.");

    // A loopback agent answers GETBULK with the core switch's tables, one row per reply so the walk has to page.
    private static async Task Walk()
    {
        var rows = new SortedDictionary<string, (uint[] Oid, byte Tag, byte[] Value)>(StringComparer.Ordinal);
        void Row(string oid, byte tag, byte[] value)
        {
            uint[] parts = oid.Split('.').Select(uint.Parse).ToArray();
            rows[string.Join(".", parts.Select(p => p.ToString("D10")))] = (parts, tag, value);
        }
        Row("1.3.6.1.2.1.17.1.1.0", 0x04, Mac(CoreMac));
        Row("1.3.6.1.2.1.17.1.4.1.2.1", 0x02, [10]);
        Row("1.3.6.1.2.1.17.1.4.1.2.5", 0x02, [50]);
        Row("1.3.6.1.2.1.17.1.4.1.2.24", 0x02, [0x01, 0x04]);
        Row("1.3.6.1.2.1.31.1.1.1.1.10", 0x04, Encoding.ASCII.GetBytes("Gi1"));
        Row("1.3.6.1.2.1.31.1.1.1.1.50", 0x04, Encoding.ASCII.GetBytes("Gi5"));
        Row("1.3.6.1.2.1.31.1.1.1.1.260", 0x04, Encoding.ASCII.GetBytes("Gi24"));
        Row("1.3.6.1.2.1.17.7.1.2.2.1.2.1.0.0.0.0.0.1", 0x02, [1]);
        Row("1.3.6.1.2.1.17.7.1.2.2.1.2.1.0.0.0.0.0.17", 0x02, [5]);
        Row("1.3.6.1.2.1.17.7.1.2.2.1.2.1.0.0.0.0.0.3", 0x02, [24]);
        Row("1.3.6.1.2.1.17.7.1.2.2.1.2.1.0.0.0.0.0.2", 0x02, [0]);
        Row("1.3.6.1.4.1.9.9.9", 0x04, Encoding.ASCII.GetBytes("past the tables"));

        using var agent = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)agent.Client.LocalEndPoint!).Port;
        using var stop = new CancellationTokenSource();
        var serve = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                UdpReceiveResult request;
                try { request = await agent.ReceiveAsync(); } catch { return; }
                if (!Snmp.TryReadRequest(request.Buffer, out string community, out int id, out byte pdu, out uint[] asked)) continue;
                if (community != "secret") continue;
                string key = string.Join(".", asked.Select(p => p.ToString("D10")));
                (uint[] Oid, byte Tag, byte[] Value) answer = pdu == 0xa0
                    ? rows.TryGetValue(key, out var exact) ? exact : (asked, (byte)0x80, [])
                    : rows.Where(r => string.CompareOrdinal(r.Key, key) > 0).Select(r => r.Value).DefaultIfEmpty((asked, (byte)0x82, [])).First();
                byte[] reply = Snmp.Response(community, id, answer.Oid, answer.Tag, answer.Value);
                await agent.SendAsync(reply, reply.Length, request.RemoteEndPoint);
            }
        });

        var client = new Snmp(IPAddress.Loopback, "secret", port);
        Require(await client.GetAsync(SwitchMap.BridgeAddress, CancellationToken.None) is { Tag: 0x04 } own && SwitchMap.MacText(own.Value) == CoreMac,
            "A GET reads the switch's own bridge address.");
        var bridge = await SwitchMap.ReadBridgeAsync(client, Core, CancellationToken.None);
        Require(bridge != null, "The agent reads as a switch.");
        Require(bridge!.OwnMacs.Contains(CoreMac), "The switch knows its own MAC.");
        Require(bridge.MacPorts.Count == 3 && bridge.MacPorts[RouterMac] == "Gi1" && bridge.MacPorts[NasMac] == "Gi5" && bridge.MacPorts[EdgeMac] == "Gi24",
            "The forwarding table maps each MAC to its port's name, skipping the switch's own entry on port 0: "
                + string.Join(", ", bridge.MacPorts.Select(p => p.Key + "=" + p.Value)) + ".");
        var wrong = new Snmp(IPAddress.Loopback, "public", port) { Timeout = 300 };
        Require(await SwitchMap.ReadBridgeAsync(wrong, Core, CancellationToken.None) == null, "The wrong community reads nothing.");
        stop.Cancel();
        agent.Close();
        try { await serve; } catch { }
    }

    private static byte[] Mac(string text) => text.Split(':').Select(b => Convert.ToByte(b, 16)).ToArray();

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
