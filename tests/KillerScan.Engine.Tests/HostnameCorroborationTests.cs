using KillerScan.Engine;

// A reverse DNS name without a matching forward record is only trusted when the device's own
// mDNS or NetBIOS name says the same thing, so a stale DHCP PTR still cannot name a device.
internal static class HostnameCorroborationTests
{
    internal static Task Run()
    {
        Require(NetworkScanner.PtrMatchesDeviceName("XC-C12789", "XCc12789", ""),
            "A printer PTR matches its own mDNS name despite case and the hyphen.");
        Require(NetworkScanner.PtrMatchesDeviceName("XC-C12789.corp.example", "", "XC-C12789"),
            "A fully qualified PTR matches the NetBIOS name by its first label.");
        Require(!NetworkScanner.PtrMatchesDeviceName("OLD-LAPTOP", "XCc12789", "XCC12789"),
            "A stale PTR for another machine is still rejected.");
        Require(!NetworkScanner.PtrMatchesDeviceName("XC-C12789", "", ""),
            "A PTR with nothing to corroborate it is still rejected.");
        Require(!NetworkScanner.PtrMatchesDeviceName("", "XCc12789", ""),
            "An empty PTR never matches.");
        Console.WriteLine("PASS: an unconfirmed PTR names a device only when the device agrees.");

        // The subject chromedome, a Proxmox node with no DNS record, serves on 8006.
        Require(NetworkScanner.CertificateHostName("CN=chromedome.internal, O=Proxmox Virtual Environment, OU=PVE Cluster Node")
            == "chromedome.internal", "A Proxmox node's own certificate names it.");
        Require(NetworkScanner.CertificateHostName("O=Synology Inc., CN=synology") == "synology",
            "A single-label CN anywhere in the subject names the device.");
        Require(NetworkScanner.CertificateHostName("CN=nas.home.arpa") == "nas.home.arpa", "A name under home.arpa counts.");
        Require(NetworkScanner.CertificateHostName("CN=www.routerlogin.net, O=NETGEAR") == "",
            "A vendor's public site never names a device.");
        Require(NetworkScanner.CertificateHostName("CN=*.example.lan") == "", "A wildcard never names a device.");
        Require(NetworkScanner.CertificateHostName("CN=localhost") == "", "localhost never names a device.");
        Require(NetworkScanner.CertificateHostName("CN=192.168.8.6") == "", "An address never names a device.");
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
