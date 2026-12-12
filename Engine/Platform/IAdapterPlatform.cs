using System.Net;

namespace KillerScan.Engine
{
    /// <summary>
    /// What a scan bound to one adapter also needs from the operating system. It is separate from
    /// <see cref="INetworkPlatform"/> because that interface is public and hosts implement it; a
    /// platform without this one answers a bound scan the way it answers any other.
    /// </summary>
    internal interface IAdapterPlatform
    {
        /// <summary>The neighbor cache of the bound adapter alone.</summary>
        IReadOnlyDictionary<string, string> ReadNeighborCacheOn(ScanBinding binding);

        /// <summary>Resolves one host's MAC by asking on the bound adapter, or an empty string.</summary>
        string ResolveMacOn(IPAddress address, ScanBinding binding);
    }
}
