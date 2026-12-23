using System.Net;

namespace KillerScan.Engine
{
    /// <summary>
    /// One device a scan found: where it is, what it is called, which ports it has open and what it said about
    /// itself. A text field the scan learned nothing for is empty rather than null.
    /// </summary>
    public class NetworkDevice
    {
        /// <summary>The device's IPv4 address, such as "192.168.1.20".</summary>
        public string IpAddress { get; set; } = string.Empty;

        // Every value below that a device can choose is length-bounded by DeviceText, whether it
        // arrives from a probe or from saved history.
        private string _hostname = string.Empty, _httpTitle = string.Empty, _httpServer = string.Empty,
            _sshBanner = string.Empty, _tlsSubject = string.Empty, _smbOs = string.Empty, _snmpDescr = string.Empty,
            _netbiosName = string.Empty, _ssdpServer = string.Empty;

        /// <summary>The name to show for the device. It comes from reverse DNS, or from mDNS, NetBIOS or its
        /// certificate when DNS has none, and the host may replace it with one the user gave.</summary>
        public string Hostname { get => _hostname; set => _hostname = DeviceText.Clean(value, DeviceText.NameLength); }

        /// <summary>The hardware address as XX:XX:XX:XX:XX:XX. Empty for a device behind a router, whose MAC never
        /// reaches this computer.</summary>
        public string MacAddress { get; set; } = string.Empty;
        // Never null, whatever a saved or imported file holds: the classifier and filters read them.
        private string _vendor = string.Empty;
        private List<int> _openPorts = [];
        private List<string> _mdnsServices = [];
        /// <summary>The company the MAC address is registered to, or <see cref="NetworkScanner.VendorRandomized"/>
        /// when the device made its address up.</summary>
        public string Vendor { get => _vendor; set => _vendor = value ?? string.Empty; }

        /// <summary>The device's type as it is stored and exported, always in English, such as "Printer".
        /// <see cref="DeviceTypeDisplay"/> is the one to show.</summary>
        public string DeviceType { get; set; } = "Unknown";

        /// <summary>
        /// The type as it appears on screen. Sorting the Type column reads this rather than the
        /// English key behind it, so the order the grid shows is alphabetical in the language the
        /// reader is actually looking at. Resolved on each read, not cached, because a locale
        /// change rewrites every one of these without touching the devices themselves.
        /// The host supplies the translation through <see cref="DeviceTypeDisplayResolver"/>;
        /// without one the English key is shown.
        /// </summary>
        public string DeviceTypeDisplay => DeviceTypeDisplayResolver?.Invoke(DeviceType) ?? DeviceType;

        /// <summary>Turns a stored device type key into display text. Set once by the host.</summary>
        public static Func<string, string>? DeviceTypeDisplayResolver { get; set; }

        /// <summary>The TCP ports that accepted a connection. Empty after a quick scan, which tries none.</summary>
        public List<int> OpenPorts { get => _openPorts; set => _openPorts = value ?? []; }

        /// <summary>
        /// Why the device got its type, set with <see cref="DeviceType"/> by the scanner.
        /// Null for devices that were never assessed, such as older saved results.
        /// </summary>
        public DeviceRecognition? Recognition { get; set; }

        /// <summary>
        /// Web endpoints that answered during the scan. Other open ports are added by
        /// <see cref="DeviceAccess.ForDevice"/>. Null when no web response was recorded.
        /// </summary>
        public List<AccessEndpoint>? Access { get; set; }

        // -- Active fingerprint fields (populated by scanner) --
        /// <summary>The time to live left in the device's ping reply, a hint at its operating system. Null when it
        /// didn't answer a ping.</summary>
        public int? Ttl { get; set; }

        /// <summary>The title of the first web page on the device that said something useful.</summary>
        public string HttpTitle { get => _httpTitle; set => _httpTitle = DeviceText.Clean(value, DeviceText.TextLength); }

        /// <summary>The web server the device names in its Server header, such as "Microsoft-IIS/10.0".</summary>
        public string HttpServer { get => _httpServer; set => _httpServer = DeviceText.Clean(value, DeviceText.TextLength); }

        /// <summary>The line the SSH server on port 22 sends before any login, such as "SSH-2.0-OpenSSH_9.6".</summary>
        public string SshBanner { get => _sshBanner; set => _sshBanner = DeviceText.Clean(value, DeviceText.TextLength); }

        /// <summary>Who the device's TLS certificate was issued to, such as "CN=nas.example.com". The certificate
        /// isn't checked, so this is only what the device claims.</summary>
        public string TlsSubject { get => _tlsSubject; set => _tlsSubject = DeviceText.Clean(value, DeviceText.TextLength); }

        /// <summary>The operating system the device names over Windows file sharing. The scanner doesn't ask for it
        /// yet, so it is empty unless the host sets it.</summary>
        public string SmbOs { get => _smbOs; set => _smbOs = DeviceText.Clean(value, DeviceText.TextLength); }

        /// <summary>The device's own description of its hardware and software, from SNMP's sysDescr.</summary>
        public string SnmpDescr { get => _snmpDescr; set => _snmpDescr = DeviceText.Clean(value, DeviceText.TextLength); }

        /// <summary>The computer name the device gave over NetBIOS, which Windows answers even when its shares are
        /// locked down.</summary>
        public string NetbiosName { get => _netbiosName; set => _netbiosName = DeviceText.Clean(value, DeviceText.NameLength); }

        /// <summary>The services the device announced over mDNS (Bonjour). A scan keeps at most 64.</summary>
        public List<string> MdnsServices { get => _mdnsServices; set => _mdnsServices = value ?? []; }

        /// <summary>The software the device names in its SSDP (UPnP) answer, or its device ID when it names none.</summary>
        public string SsdpServer { get => _ssdpServer; set => _ssdpServer = DeviceText.Clean(value, DeviceText.TextLength); }

        // -- Where the device is plugged in (SwitchMap, from the switches' own SNMP tables) --
        private string _switchIp = string.Empty, _switchPort = string.Empty;
        /// <summary>The switch (or, for the top switch, the router) this device hangs off; empty when unknown.</summary>
        public string SwitchIp { get => _switchIp; set => _switchIp = DeviceText.Clean(value, DeviceText.NameLength); }
        /// <summary>The port name between this device and SwitchIp, as the switch names it; empty when unknown.</summary>
        public string SwitchPort { get => _switchPort; set => _switchPort = DeviceText.Clean(value, DeviceText.NameLength); }

        /// <summary>The open ports as one line of text for a table, such as "80, 443", or "-" when there are none.</summary>
        public string OpenPortsDisplay =>
            OpenPorts.Count > 0 ? string.Join(", ", OpenPorts) : "-";

        /// <summary>
        /// Numeric IP value for proper sorting.
        /// </summary>
        public uint IpSortKey
        {
            get
            {
                if (IPAddress.TryParse(IpAddress, out var addr))
                {
                    var bytes = addr.GetAddressBytes();
                    return (uint)(bytes[0] << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3]);
                }
                return 0;
            }
        }
    }
}
