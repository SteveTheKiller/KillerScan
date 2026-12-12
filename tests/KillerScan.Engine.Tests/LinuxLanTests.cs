#if NET
using System.Net;
using KillerScan.Engine;

// The engine on a real Linux network stack. linux-lan.sh builds the network and describes it;
// every MAC, address and route expected here is one that script set with the ip command.
internal static class LinuxLanTests
{
    private static readonly IPAddress Host10 = IPAddress.Parse("10.77.0.10"), Host20 = IPAddress.Parse("10.77.0.20"),
        Host30 = IPAddress.Parse("10.77.0.30"), Nobody = IPAddress.Parse("10.77.0.99");

    internal static async Task Run()
    {
        bool pingSockets = Environment.GetEnvironmentVariable("PING_SOCKETS") != "off";
        var platform = NetworkPlatform.Current;

        Require(platform.BestRoute(Host10) == ("ks0", ""), "A neighbor is on-link through ks0: " + platform.BestRoute(Host10));
        Require(platform.BestRoute(IPAddress.Parse("203.0.113.5")) == ("ks0", "10.77.0.254"), "Elsewhere goes to the default gateway.");
        Require(platform.BestRoute(IPAddress.Parse("198.51.100.5")) == ("ks1", "10.77.0.30"), "A policy-routed network goes through ks1.");
        Require(platform.BestRoute(IPAddress.Parse("192.0.2.5")) == ("ks0", "fe80::1"), "An IPv6 router for an IPv4 network is still a next hop.");
        Passed("routes come from the kernel, policy rules included");

        Require(platform.ResolveMac(Host10) == "02:00:5E:10:00:10", "Host 10's MAC: " + platform.ResolveMac(Host10));
        Require(platform.ResolveMac(IPAddress.Parse("203.0.113.5")) == "", "An address past the router doesn't borrow the router's MAC.");

        // Nothing has asked for host 20 yet, so only the scan's own ARP sweep can find it.
        Require(!platform.ReadNeighborCache().ContainsKey("10.77.0.20"), "Host 20 starts out unknown.");
        var found = await Scan(null);
        Require(found.Keys.SequenceEqual(["10.77.0.1", "10.77.0.2", "10.77.0.10", "10.77.0.20", "10.77.0.254"]),
            "An unbound scan finds every host on ks0's wire: " + string.Join(", ", found.Keys));
        Require(found["10.77.0.10"] == "02:00:5E:10:00:10" && found["10.77.0.20"] == "02:00:5E:10:00:20" && found["10.77.0.254"] == "02:00:5E:10:00:FE",
            "Each host has its own MAC: " + string.Join(", ", found.Values));
        Passed("a whole /24 scan, silent host included");

        Require(platform.ResolveMac(IPAddress.Parse("10.77.0.1")) == "02:00:5E:10:00:01", "This computer's own address gives its own MAC.");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Require(platform.ResolveMac(Nobody) == "", "An unused address has no MAC.");
        Require(clock.Elapsed > NetworkScanner.ArpQuickFailure && clock.Elapsed < TimeSpan.FromSeconds(5),
            "An unused address is asked for long enough that the sweep doesn't ask again: " + clock.Elapsed);
        clock.Restart();
        Require(platform.ResolveMac(IPAddress.Parse("10.78.0.5")) == "" && clock.Elapsed < TimeSpan.FromSeconds(1),
            "A link without ARP, such as WireGuard, is answered at once: " + clock.Elapsed);
        Passed("MAC addresses resolve without root");

        var cache = platform.ReadNeighborCache();
        Require(cache.TryGetValue("10.77.0.10", out var mac) && mac == "02:00:5E:10:00:10", "The neighbor cache lists host 10.");
        Require(!cache.ContainsKey("10.77.0.99"), "An address that never answered isn't in the neighbor cache.");
        Passed("the neighbor cache keeps only hosts that answered");

        if (pingSockets)
        {
            var (success, ttl) = await ScanSource.PingAsync(Host10, 1000);
            Require(success && ttl == 64, $"An unbound ping gets a reply and its TTL: {success}, {ttl}");
        }
        // Without ping sockets .NET runs the system's ping, which Debian installs with no rights of its own.
        bool systemPing = SystemPing(Host10);
        Require((await ScanSource.PingAsync(Host10, 1000)).Success == (pingSockets || systemPing),
            "A ping is answered whenever this user can ping at all: " + systemPing);
        Require(!(await ScanSource.PingAsync(Host20, 500)).Success, "A silent host gives no reply.");
        Passed("ping");

        var local = LocalNetwork.Detect();
        Require(local is { Subnet: "10.77.0.0/24", LocalIp: "10.77.0.1", Gateway: "10.77.0.254" },
            $"The attached network: {local?.Subnet}, {local?.LocalIp}, {local?.Gateway}");
        Passed("the attached network");

        var other = ScanBinding.Find("ks1") ?? throw new InvalidOperationException("ks1 is an available adapter.");
        Require(other.Reaches(IPAddress.Parse("198.51.100.5")) && !other.Reaches(IPAddress.Parse("203.0.113.5")),
            "A scan bound to ks1 reaches what is routed through ks1 and nothing else.");
        var bound = await Scan(other);
        Require(bound.TryGetValue("10.77.0.30", out var boundMac) && boundMac == "02:00:5E:10:00:30", "A scan bound to ks1 finds the host on its wire.");
        Require(!bound.ContainsKey("10.77.0.10") && !bound.ContainsKey("10.77.0.20"),
            "A scan bound to ks1 doesn't reach hosts on ks0's wire: " + string.Join(", ", bound.Keys));
        Passed("a bound scan stays on its own adapter");
        Console.WriteLine("PASS: the engine works on a Linux network as a normal user" + (pingSockets ? "." : ", without ping sockets."));
    }

    private static async Task<SortedList<string, string>> Scan(ScanBinding? binding)
    {
        var scanner = new NetworkScanner(new IsolatedDiscovery()) { Binding = binding };
        var devices = await scanner.ScanSubnetAsync("10.77.0.0/24", CancellationToken.None, new ScanOptions().Without("dns"), fullScan: false);
        Console.WriteLine("     " + scanner.DiscoverySummary);
        var found = new SortedList<string, string>(Comparer<string>.Create((a, b) => Last(a).CompareTo(Last(b))));
        foreach (var device in devices) found.Add(device.IpAddress, device.MacAddress);
        return found;
    }

    private static bool SystemPing(IPAddress address)
    {
        using var ping = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping", "-c 1 -W 1 " + address)
            { RedirectStandardOutput = true, RedirectStandardError = true })!;
        ping.WaitForExit();
        return ping.ExitCode == 0;
    }

    private static int Last(string address) => int.Parse(address.Split('.')[3]);

    private static void Passed(string what) => Console.WriteLine("ok - " + what);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
