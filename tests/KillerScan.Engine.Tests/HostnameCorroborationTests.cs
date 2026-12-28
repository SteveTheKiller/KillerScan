using KillerScan.Engine;

// A reverse DNS name without a matching forward record is only trusted when the device's own
// mDNS or NetBIOS name says the same thing, so a stale DHCP PTR still cannot name a device.
internal static class HostnameCorroborationTests
{
    internal static Task Run()
    {
        Require(NetworkScanner.PtrMatchesDeviceName("XC-A00001", "XCa00001", ""),
            "A printer PTR matches its own mDNS name despite case and the hyphen.");
        Require(NetworkScanner.PtrMatchesDeviceName("XC-A00001.corp.example", "", "XC-A00001"),
            "A fully qualified PTR matches the NetBIOS name by its first label.");
        Require(!NetworkScanner.PtrMatchesDeviceName("OLD-LAPTOP", "XCa00001", "XCA00001"),
            "A stale PTR for another machine is still rejected.");
        Require(!NetworkScanner.PtrMatchesDeviceName("XC-A00001", "", ""),
            "A PTR with nothing to corroborate it is still rejected.");
        Require(!NetworkScanner.PtrMatchesDeviceName("", "XCa00001", ""),
            "An empty PTR never matches.");
        Console.WriteLine("PASS: an unconfirmed PTR names a device only when the device agrees.");

        // The subject pve-node, a Proxmox node with no DNS record, serves on 8006.
        Require(NetworkScanner.CertificateHostName("CN=pve-node.internal, O=Proxmox Virtual Environment, OU=PVE Cluster Node")
            == "pve-node.internal", "A Proxmox node's own certificate names it.");
        Require(NetworkScanner.CertificateHostName("O=Synology Inc., CN=synology") == "synology",
            "A single-label CN anywhere in the subject names the device.");
        Require(NetworkScanner.CertificateHostName("CN=nas.home.arpa") == "nas.home.arpa", "A name under home.arpa counts.");
        Require(NetworkScanner.CertificateHostName("CN=www.routerlogin.net, O=NETGEAR") == "",
            "A vendor's public site never names a device.");
        Require(NetworkScanner.CertificateHostName("CN=*.example.lan") == "", "A wildcard never names a device.");
        Require(NetworkScanner.CertificateHostName("CN=localhost") == "", "localhost never names a device.");
        Require(NetworkScanner.CertificateHostName("CN=192.0.2.6") == "", "An address never names a device.");
        Require(NetworkScanner.CertificateHostName("CN=Proxmox Virtual Environment") == "", "Words with spaces never name a device.");
        Require(NetworkScanner.CertificateHostName("O=Acme") == "" && NetworkScanner.CertificateHostName("") == "",
            "A subject with no CN names nothing.");
        Console.WriteLine("PASS: a certificate names a device only with its own private host name.");
        return Task.CompletedTask;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
