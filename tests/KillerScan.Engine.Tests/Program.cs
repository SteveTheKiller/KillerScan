using System.Net;
using KillerScan.Engine;

internal static class Program
{
    private static int _passed;

    private static async Task<int> Main(string[] args)
    {
        try
        {
            if (args.SequenceEqual(new[] { "--vendor-db" })) { await VendorDatabaseTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--vendor-snapshot" })) { await VendorSnapshotTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--subnet" })) { await Subnet(); Console.WriteLine("PASS: IPv4 subnet boundaries."); return 0; }
            if (args.SequenceEqual(new[] { "--fingerprint-cancellation" })) { await EngineBehaviorTests.HttpFingerprintCancellation(); await EngineBehaviorTests.TlsFingerprintCancellation(); Console.WriteLine("PASS: active HTTP/TLS cancellation closes I/O and skips later ports."); return 0; }
            if (args.SequenceEqual(new[] { "--http-large-pages" })) { await EngineBehaviorTests.HttpLargePages(); Console.WriteLine("PASS: large and stalled root pages keep their title and Server header."); return 0; }
            if (args.SequenceEqual(new[] { "--port-check-cancellation" })) { await EngineBehaviorTests.DeepPortCheckCancellation(); Console.WriteLine("PASS: Stop ends a deep probe's port checks in flight."); return 0; }
            if (args.SequenceEqual(new[] { "--http-redirects" })) { await HttpRedirectTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--mac-cancellation" })) { await MacCancellationTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--arp-sweep" })) { await ArpSweepTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--discovery-recovery" })) { await DiscoveryRecoveryTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--partial-scan" })) { await PartialScanTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--snmp" })) { await SnmpTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--switch-map" })) { await SwitchMapTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--upload-accounting" })) { await UploadAccountingTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--speed-test-tls" })) { await SpeedTestTlsTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--scan-options" })) { await ScanOptionsTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--safe-probes" })) { await SafeProbeTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--netbios" })) { await NetbiosTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--mdns" })) { await MdnsTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--api-contract" })) { await ApiContractTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--dns-budget" })) { await DnsBudgetTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--hostname-ptr" })) { await HostnameCorroborationTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--binding" })) { await BindingTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--recognition" })) { await RecognitionTests.Run(); return 0; }
            if (args.SequenceEqual(new[] { "--access" })) { await AccessTests.Run(); return 0; }
#if NET
            // Needs the network linux-lan.sh builds.
            if (args.SequenceEqual(new[] { "--linux-lan" })) { await LinuxLanTests.Run(); return 0; }
#endif
            await Run("Scan options preserve defaults and validate feature choices", ScanOptionsTests.Run);
            await Run("Targets parse ranges, de-duplicate overlaps and refuse bad input", Targets);
            await Run("The address ceiling counts unique addresses and keeps first-seen order", TargetCeiling);
            await Run("CIDR expansion excludes the network and broadcast addresses", Subnet);
            await Run("ARP output parsing keeps IPv4 device entries with full MAC addresses", ArpParsing);
            await Run("Local network detection skips an adapter without a mask and uses the next one", LocalNetworkPick);
            await Run("Classifier honors manual types, the gateway, DNS and hostname rules", Classifier);
            await Run("Recognition grades a labeled corpus and records its evidence", RecognitionTests.Run);
            await Run("Access records what each endpoint answered", AccessTests.Run);
            await Run("Switch discovery walks SNMP tables and places each device on its switch port", SwitchMapTests.Run);
            await Run("Bundled vendor database loads from the engine assembly", Vendors);
            await Run("Status text is English, numeric and free of double hyphens", StatusText);
            await Run("A trace shows the reply's own time, and a measured one only where there is none", TraceTimes);
            await Run("Quick scan reports stages, devices and host hooks through a fake platform", QuickScan);
            await Run("On-link hosts that answer only ARP are discovered; off-link addresses are not", ArpSweepTests.Run);
            await Run("Discovery recovery retains late responders", DiscoveryRecoveryTests.Run);
            await Run("A stopped scan hands over the devices it found", PartialScanTests.Run);
            await Run("A scan that stalls before it starts says which step it stalled in", StallWatchdogTests.Run);
            await Run("A canceled token stops the scan", Canceled);
            await Run("Full scan preserves HTTP results, manual classification and saved names", EngineBehaviorTests.FullScan);
            await Run("HTTP fingerprint extracts the controlled title and Server header", EngineBehaviorTests.HttpFingerprintResults);
            await Run("Stop cancels a deep probe before device completion", EngineBehaviorTests.DeepProbeCancellation);
            await Run("Stop ends a deep probe's port checks in flight", EngineBehaviorTests.DeepPortCheckCancellation);
            await Run("Large and stalled root pages keep their title and Server header", EngineBehaviorTests.HttpLargePages);
            await Run("Stop cancels the wait for a stalled HTTP fingerprint", EngineBehaviorTests.HttpFingerprintCancellation);
            await Run("Stop cancels the wait for a stalled TLS fingerprint", EngineBehaviorTests.TlsFingerprintCancellation);
            await Run("A speed test tells a bad certificate from a missing server", SpeedTestTlsTests.Run);
            Console.WriteLine("PASS: " + _passed + " engine regression checks.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex);
            return 1;
        }
    }

    private static async Task Run(string name, Func<Task> test)
    {
        await test();
        _passed++;
        Console.WriteLine("ok - " + name);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Task Targets()
    {
        var range = ScanTargets.Parse("192.168.1.10-12, 192.168.1.11");
        Require(range.Ok, "Range and single host should parse");
        Require(range.Addresses.Count == 3, "Overlapping host should collapse, got " + range.Addresses.Count);
        Require(range.Summary == "192.168.1.10-12 +1", "Summary was " + range.Summary);

        var invalid = ScanTargets.Parse("not-an-address");
        Require(invalid.Error == TargetError.Invalid, "Invalid input should be refused");

        var huge = ScanTargets.Parse("10.0.0.0/8");
        Require(huge.Error == TargetError.TooLarge, "A /8 should exceed the address ceiling");

        Require(ScanTargets.Parse("  ").Error == TargetError.Empty, "Blank input should be empty");
        return Task.CompletedTask;
    }

    private static Task TargetCeiling()
    {
        var overlap = ScanTargets.Parse("10.0.0.0/16, 10.0.0.1, 10.0.0.2, 10.0.0.3");
        Require(overlap.Ok, "A /16 plus hosts inside it is 65,534 unique addresses and should parse, got " + overlap.Error + " " + overlap.Detail);
        Require(overlap.Addresses.Count == 65534, "Expected 65,534 unique addresses, got " + overlap.Addresses.Count);

        var tooMany = ScanTargets.Parse("10.0.0.0/16, 10.1.0.1-10.1.0.10");
        Require(tooMany.Error == TargetError.TooLarge, "65,544 unique addresses should exceed the ceiling");
        Require(tooMany.Detail == 65544.ToString("N0"), "TooLarge should report the unique count, got " + tooMany.Detail);

        var ordered = ScanTargets.Parse("10.0.0.5, 10.0.0.1-6");
        Require(string.Join(" ", ordered.Addresses) == "10.0.0.5 10.0.0.1 10.0.0.2 10.0.0.3 10.0.0.4 10.0.0.6",
            "First-seen order was " + string.Join(" ", ordered.Addresses));
        return Task.CompletedTask;
    }

    private static Task Subnet()
    {
        foreach (string invalid in new[] { "2001:db8::/24", "::ffff:192.0.2.1/30", "2001:db8::/32", "192.0.2.0/24/30", "192.0.2.0/", "192.0.2.0/no", "", "invalid" })
        {
            bool rejected = false;
            try { NetworkScanner.GetAddressesInSubnet(invalid); }
            catch (ArgumentException) { rejected = true; }
            catch (FormatException) { rejected = true; }
            Require(rejected, "Invalid or non-IPv4 subnet must be rejected: " + invalid);
        }
        Require(NetworkScanner.GetAddressesInSubnet("192.0.2.0/31").Count == 0, "A /31 retains the existing empty-host contract.");
        foreach (string cidr in new[] { "10.0.0.0/15", "0.0.0.0/0" })
        {
            bool rejected = false;
            try { NetworkScanner.GetAddressesInSubnet(cidr); }
            catch (ArgumentOutOfRangeException ex)
            {
                rejected = ex.ParamName == "cidr" && ex.Message.Contains("65,536", StringComparison.Ordinal);
            }
            Require(rejected, cidr + " should be rejected before its hosts are allocated");
        }

        var list = NetworkScanner.GetAddressesInSubnet("10.0.0.0/30");
        Require(list.Count == 2, "A /30 has two hosts, got " + list.Count);
        Require(list[0].ToString() == "10.0.0.1" && list[1].ToString() == "10.0.0.2", "Unexpected hosts");
        var defaultSubnet = NetworkScanner.GetAddressesInSubnet("192.0.2.0");
        Require(defaultSubnet.Count == 254 && defaultSubnet[0].ToString() == "192.0.2.1" &&
            defaultSubnet[253].ToString() == "192.0.2.254", "An omitted prefix should still use /24");
        Require(NetworkScanner.GetAddressesInSubnet("255.255.255.255/32").Count == 0,
            "A /32 at the last IPv4 address has no expandable hosts");
        return Task.CompletedTask;
    }

    private static Task ArpParsing()
    {
        const string output =
            "Interface: 192.168.1.20 --- 0x7\r\n" +
            "  Internet Address      Physical Address      Type\r\n" +
            "  192.168.1.1           00-00-0c-12-34-56     dynamic\r\n" +
            "  192.168.1.255         ff-ff-ff-ff-ff-ff     static\r\n" +
            "  224.0.0.22            01-00-5e            static\r\n" +
            "  224.0.0.251           01-00-5e-00-00-fb     static\r\n" +
            "  239.255.255.250       01-00-5e-7f-ff-fa     static\r\n" +
            "  192.168.1.40          00-11-32-aa-bb-cc     static\r\n";
        var cache = ArpOutput.Parse(output);
        Require(cache.TryGetValue("192.168.1.1", out var mac) && mac == "00:00:0C:12:34:56", "Gateway MAC should normalize");
        Require(!cache.ContainsKey("192.168.1.255"), "The broadcast row is not a device");
        Require(!cache.ContainsKey("224.0.0.251") && !cache.ContainsKey("239.255.255.250"), "Multicast rows are not devices");
        Require(cache.TryGetValue("192.168.1.40", out mac) && mac == "00:11:32:AA:BB:CC", "A static entry for a real device is kept");
        Require(!cache.ContainsKey("224.0.0.22"), "Short MAC rows are rejected");
        return Task.CompletedTask;
    }

    private static Task LocalNetworkPick()
    {
        var maskless = new LocalNetwork.Candidate
        {
            Type = System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,
            Address = System.Net.IPAddress.Parse("172.20.0.5"), Mask = null, Gateway = "172.20.0.1"
        };
        var wifi = new LocalNetwork.Candidate
        {
            Type = System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211,
            Address = System.Net.IPAddress.Parse("192.168.1.20"), Mask = System.Net.IPAddress.Parse("255.255.255.0"),
            Gateway = "192.168.1.1", Dns = "192.168.1.1", Description = "Test Wi-Fi"
        };
        var net = LocalNetwork.Pick(new[] { maskless, wifi });
        Require(net != null && net.Subnet == "192.168.1.0/24" && net.Gateway == "192.168.1.1" && net.InterfaceLabel == "Wi-Fi",
            "A maskless adapter must not hide the next good one: " + (net?.Subnet ?? "null"));
        Require(LocalNetwork.Pick(new[] { maskless }) == null, "Only a maskless adapter means no local network");
        return Task.CompletedTask;
    }

    private static Task Classifier()
    {
        string oldGateway = NetworkScanner.GatewayIp, oldDns = NetworkScanner.DnsIp;
        var oldLookup = NetworkScanner.ManualTypeLookup;
        try
        {
            NetworkScanner.GatewayIp = "192.168.1.1";
            NetworkScanner.DnsIp = "192.168.1.1";
            Require(NetworkScanner.ClassifyDevice(new NetworkDevice { IpAddress = "192.168.1.1" }) == "Router/DNS",
                "Gateway that serves DNS should be Router/DNS");

            NetworkScanner.DnsIp = "192.168.1.5";
            Require(NetworkScanner.ClassifyDevice(new NetworkDevice { IpAddress = "192.168.1.1" }) == "Router",
                "Gateway that forwards DNS should be Router");

            Require(NetworkScanner.ClassifyDevice(new NetworkDevice { IpAddress = "192.168.1.40", Hostname = "office-synology" }) == "NAS",
                "Hostname keyword should classify a NAS");

            NetworkScanner.ManualTypeLookup = mac => mac == "AA:BB:CC:00:00:01" ? "Printer" : null;
            Require(NetworkScanner.ClassifyDevice(new NetworkDevice
                    { IpAddress = "192.168.1.1", MacAddress = "AA:BB:CC:00:00:01" }) == "Printer",
                "Manual type should win over the gateway rule");
        }
        finally
        {
            NetworkScanner.GatewayIp = oldGateway;
            NetworkScanner.DnsIp = oldDns;
            NetworkScanner.ManualTypeLookup = oldLookup;
        }
        return Task.CompletedTask;
    }

    private static Task Vendors()
    {
        OuiLookup.Load();
        Require(OuiLookup.Count > 10000, "Vendor database looks empty: " + OuiLookup.Count);
        Require(OuiLookup.GetVendor("00:00:0C:12:34:56").IndexOf("Cisco", StringComparison.OrdinalIgnoreCase) >= 0,
            "00:00:0C should be Cisco");
        return Task.CompletedTask;
    }

    private static Task StatusText()
    {
        var all = new[]
        {
            new ScanStatus(ScanStage.Discovering, 256, "192.168.1.0/24"),
            new ScanStatus(ScanStage.ResolvingMacs, 12),
            new ScanStatus(ScanStage.Probing, 12),
            new ScanStatus(ScanStage.ResolvingHosts, 12),
            new ScanStatus(ScanStage.Complete, 12),
        };
        foreach (var status in all)
        {
            string text = status.ToString();
            Require(text.Length > 0 && !text.Contains("--") && text.IndexOf((char)0x2013) < 0 && text.IndexOf((char)0x2014) < 0,
                "Bad status text: " + text);
        }
        Require(all[0].ToString().Contains("192.168.1.0/24"), "Discovering names the target");
        Require(all[4].ToString() == "Scan complete - 12 devices found", "Complete text was " + all[4]);
        return Task.CompletedTask;
    }

    private static Task TraceTimes()
    {
        Require(ConnectionChecks.HopLatency(arrived: true, reported: 0, measured: 9) == 0,
            "A destination that answers in under a millisecond reads 0 ms, not the 9 ms the whole call took");
        Require(ConnectionChecks.HopLatency(arrived: false, reported: 0, measured: 9) == 9,
            "A router's expiry notice carries no time of its own, so the measured one stands in");
        Require(ConnectionChecks.HopLatency(arrived: true, reported: 4, measured: 9) == 4
            && ConnectionChecks.HopLatency(arrived: false, reported: 4, measured: 9) == 4, "A time the reply does carry is used");
        return Task.CompletedTask;
    }

    private sealed class FakePlatform : INetworkPlatform
    {
        public int Flushes;
        public IReadOnlyDictionary<string, string> ReadNeighborCache() => new Dictionary<string, string>();
        public string ResolveMac(IPAddress address) => "00:00:0C:12:34:56";
        public void FlushDnsCache() => Flushes++;
        public (string Interface, string NextHop)? BestRoute(IPAddress address) => ("Fake", "");
    }

    private static async Task QuickScan()
    {
        var oldPlatform = NetworkPlatform.Current;
        var oldCompleted = NetworkScanner.DeviceCompleted;
        var fake = new FakePlatform();
        try
        {
            NetworkPlatform.Current = fake;
            int completedHook = 0;
            NetworkScanner.DeviceCompleted = _ => completedHook++;

            var scanner = new NetworkScanner(new IsolatedDiscovery());
            var stages = new List<ScanStage>();
            var found = new List<NetworkDevice>();
            int lastProgress = -1;
            scanner.StatusChanged += s => { lock (stages) stages.Add(s.Stage); };
            scanner.DeviceFound += d => { lock (found) found.Add(d); };
            scanner.ProgressChanged += p => lastProgress = p;

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            var devices = await scanner.ScanSubnetAsync("127.0.0.1", cts.Token, fullScan: false);

            Require(fake.Flushes == 1, "Scan should flush the DNS cache once");
            Require(devices.Count == 1 && found.Count == 1, "Loopback should be found once, got " + devices.Count);
            Require(devices[0].MacAddress == "00:00:0C:12:34:56", "MAC should come from the platform");
            Require(devices[0].Vendor.IndexOf("Cisco", StringComparison.OrdinalIgnoreCase) >= 0, "Vendor should resolve from the MAC");
            Require(completedHook == 1, "DeviceCompleted should run once per device");
            Require(stages.SequenceEqual(new[] { ScanStage.Discovering, ScanStage.ResolvingMacs, ScanStage.ResolvingHosts, ScanStage.Complete }),
                "Stages were " + string.Join(", ", stages));
            Require(lastProgress == 100, "Progress should finish at 100");
            Require(ConnectionChecks.Route(IPAddress.Loopback)?.Interface == "Fake", "Route should come from the platform");
        }
        finally
        {
            NetworkPlatform.Current = oldPlatform;
            NetworkScanner.DeviceCompleted = oldCompleted;
        }
    }

    private static async Task Canceled()
    {
        var oldPlatform = NetworkPlatform.Current;
        try
        {
            NetworkPlatform.Current = new FakePlatform();
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            try
            {
                await new NetworkScanner(new IsolatedDiscovery()).ScanSubnetAsync("127.0.0.1", cts.Token, fullScan: false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            throw new InvalidOperationException("A canceled scan should throw OperationCanceledException");
        }
        finally
        {
            NetworkPlatform.Current = oldPlatform;
        }
    }
}
