using System.Net;
using KillerScan.Engine;

/// <summary>
/// A host that stops waiting for a range scan, as the command line does at its /timeout, can still ask for
/// what the scan had found by then: the devices it finished, and the ones it hadn't looked at yet.
/// </summary>
internal static class PartialScanTests
{
    internal static async Task Run()
    {
        var original = NetworkPlatform.Current;
        try
        {
            NetworkPlatform.Current = new FixturePlatform();
            await AStoppedScanKeepsWhatItFound();
            await AFinishedScanHasNothingLeftToCheck();
            await ANextHopsMacIsNoDevice();
        }
        finally
        {
            NetworkPlatform.Current = original;
            ScanSource.PingOverride = null;
            NetworkScanner.HostnameResolverOverride = null;
        }
        Console.WriteLine("PASS: a stopped scan still hands over the devices it found.");
    }

    private static ScanOptions Only(params string[] features)
    {
        var options = new ScanOptions().Without(string.Join(",", ScanOptions.Features));
        foreach (string feature in features) options = options.WithFeature(feature, true);
        return options;
    }

    private static async Task AStoppedScanKeepsWhatItFound()
    {
        // .5 answers and is checked; .9 answers and its name never comes back; the rest of the range stays silent.
        ScanSource.PingOverride = (address, _) => address.ToString() is "192.0.2.5" or "192.0.2.9"
            ? Task.FromResult((true, 64)) : new TaskCompletionSource<(bool, int)>().Task;
        NetworkScanner.HostnameResolverOverride = address => address.ToString() == "192.0.2.5"
            ? Task.FromResult("printer.lan") : new TaskCompletionSource<string>().Task;
        var scanner = new NetworkScanner(new IsolatedDiscovery());
        Require(scanner.FoundSoFar(out var none).Count == 0 && none.Count == 0, "A scanner that never ran has found nothing.");

        var firstDevice = new TaskCompletionSource<bool>();
        scanner.DeviceFound += _ => firstDevice.TrySetResult(true);
        using var cts = new CancellationTokenSource();
        var scan = scanner.ScanSubnetAsync("192.0.2.1-12", cts.Token, Only("icmp", "dns"));
        Require(await Task.WhenAny(firstDevice.Task, Task.Delay(8000)) == firstDevice.Task, "The answering device is checked while the range is still being searched.");
        cts.Cancel();
        try { await scan; throw new InvalidOperationException("The scan finished although half its range never answered."); }
        catch (OperationCanceledException) { }

        var found = scanner.FoundSoFar(out var notChecked);
        Require(found.Select(device => device.IpAddress).SequenceEqual(new[] { "192.0.2.5", "192.0.2.9" }),
            "Both answering devices are kept, in address order; got " + string.Join(", ", found.Select(device => device.IpAddress)));
        Require(found[0].Hostname == "printer.lan", "The checked device keeps its name; got \"" + found[0].Hostname + "\".");
        Require(notChecked.SequenceEqual(new[] { "192.0.2.9" }), "Only the device it hadn't checked is named; got " + string.Join(", ", notChecked));
        Console.WriteLine("ok - a stopped scan keeps its finished device and the one it was still checking");
    }

    private static async Task AFinishedScanHasNothingLeftToCheck()
    {
        ScanSource.PingOverride = (address, _) => Task.FromResult((address.ToString() is "192.0.2.5" or "192.0.2.9", 64));
        NetworkScanner.HostnameResolverOverride = null;
        foreach (bool full in new[] { true, false })
        {
            var scanner = new NetworkScanner(new IsolatedDiscovery());
            var devices = await scanner.ScanSubnetAsync("192.0.2.1-12", CancellationToken.None, Only("icmp"), full);
            var found = scanner.FoundSoFar(out var notChecked);
            Require(devices.Count == 2 && found.SequenceEqual(devices) && notChecked.Count == 0,
                $"After a finished {(full ? "full" : "quick")} scan, it is the scan's own list; got {found.Count} of {devices.Count}, {notChecked.Count} not checked.");
            await scanner.ScanSubnetAsync("192.0.2.1-2", CancellationToken.None, Only("icmp"), full);
            Require(scanner.FoundSoFar(out _).Count == 0, "The next scan starts from nothing.");
        }
        Console.WriteLine("ok - after a finished scan nothing is left to check");
    }

    private static async Task ANextHopsMacIsNoDevice()
    {
        // A router answers ARP for a whole range with its own MAC. A finished scan drops those entries and keeps
        // the one address that answered for itself, without the borrowed MAC. A stopped one has to say the same.
        NetworkPlatform.Current = new FixturePlatform("192.0.2.1", "192.0.2.2", "192.0.2.3", "192.0.2.4");
        ScanSource.PingOverride = (address, _) => address.ToString() == "192.0.2.4"
            ? Task.FromResult((true, 64)) : new TaskCompletionSource<(bool, int)>().Task;
        NetworkScanner.HostnameResolverOverride = _ => new TaskCompletionSource<string>().Task;
        var scanner = new NetworkScanner(new IsolatedDiscovery());
        var answered = new TaskCompletionSource<bool>();
        scanner.HostAnswered += _ => answered.TrySetResult(true);
        using var cts = new CancellationTokenSource();
        var scan = scanner.ScanSubnetAsync("192.0.2.1-12", cts.Token, Only("icmp", "dns", "neighbor-cache"));
        Require(await Task.WhenAny(answered.Task, Task.Delay(8000)) == answered.Task, "The answering device is announced.");
        cts.Cancel();
        try { await scan; } catch (OperationCanceledException) { }
        var found = scanner.FoundSoFar(out var notChecked);
        Require(found.Count == 1 && found[0].IpAddress == "192.0.2.4" && notChecked.Count == 1,
            "Only the address that answered counts; got " + string.Join(", ", found.Select(device => device.IpAddress)));
        Require(found[0].MacAddress.Length == 0 && found[0].Vendor.Length == 0, "It doesn't take the router's MAC; got \"" + found[0].MacAddress + "\".");
        NetworkPlatform.Current = new FixturePlatform();
        Console.WriteLine("ok - a router's own MAC on many addresses makes no devices in a stopped scan");
    }

    private sealed class FixturePlatform(params string[] cached) : INetworkPlatform
    {
        public IReadOnlyDictionary<string, string> ReadNeighborCache() => cached.ToDictionary(ip => ip, _ => "00:11:22:33:44:55");
        public string ResolveMac(IPAddress address) => string.Empty;
        public void FlushDnsCache() { }
        public (string Interface, string NextHop)? BestRoute(IPAddress address) => ("fixture", "");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
