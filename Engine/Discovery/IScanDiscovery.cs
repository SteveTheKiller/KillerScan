namespace KillerScan.Engine
{
    /// <summary>Network-wide service discovery transport used during a subnet scan.</summary>
    public interface IScanDiscovery
    {
        /// <summary>Asks every device on the network for its mDNS (Bonjour) name and services, and returns the
        /// answers by the IPv4 address they belong to. A scan carries on without them when this fails.</summary>
        Task<Dictionary<string, MulticastDiscovery.MdnsInfo>> CollectMdnsAsync(CancellationToken ct);

        /// <summary>Asks every device on the network to answer over SSDP (UPnP), and returns the server text each
        /// one sent by its IPv4 address. A scan carries on without them when this fails.</summary>
        Task<Dictionary<string, string>> CollectSsdpAsync(CancellationToken ct);
    }

    internal sealed class MulticastScanDiscovery : IScanDiscovery
    {
        public Task<Dictionary<string, MulticastDiscovery.MdnsInfo>> CollectMdnsAsync(CancellationToken ct) => MulticastDiscovery.CollectMdnsAsync(ct);
        public Task<Dictionary<string, string>> CollectSsdpAsync(CancellationToken ct) => MulticastDiscovery.CollectSsdpAsync(ct);
    }
}
