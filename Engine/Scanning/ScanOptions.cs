namespace KillerScan.Engine
{
    /// <summary>
    /// Immutable choices for one scan. Defaults preserve the existing behavior. Disabled checks
    /// prevent application probes; enabled traffic can still trigger operating system discovery.
    /// </summary>
    public sealed record ScanOptions
    {
        /// <summary>Reads the hosts this computer already has in its ARP table. Sends nothing.</summary>
        public bool NeighborCache { get; init; } = true;

        /// <summary>Asks for MAC addresses over ARP, which also finds hosts on the local network that ignore pings.</summary>
        public bool Arp { get; init; } = true;

        /// <summary>Pings every address, and keeps the time to live of the reply as a hint at the system.</summary>
        public bool Icmp { get; init; } = true;

        /// <summary>Tries ports 445, 3389, 80, 443 and 22 on an address that doesn't answer a ping, to find hosts
        /// behind a firewall.</summary>
        public bool TcpLiveness { get; init; } = true;

        /// <summary>Asks DNS for the name of each host found.</summary>
        public bool ReverseDns { get; init; } = true;

        /// <summary>Asks the whole network once for mDNS (Bonjour) names and services.</summary>
        public bool Mdns { get; init; } = true;

        /// <summary>Asks the whole network once for SSDP (UPnP) devices.</summary>
        public bool Ssdp { get; init; } = true;

        /// <summary>Tries to connect to the known service ports of each host. A deep scan tries far more. The web,
        /// certificate and SSH checks need the open ports this finds.</summary>
        public bool Ports { get; init; } = true;

        /// <summary>Reads the root page on open web ports: its title, its server and whether it wants a login.</summary>
        public bool Http { get; init; } = true;

        /// <summary>Reads who the certificate on an open TLS port was issued to.</summary>
        public bool Tls { get; init; } = true;

        /// <summary>Reads the line an SSH server on port 22 sends first. Never tries to log in.</summary>
        public bool Ssh { get; init; } = true;

        /// <summary>Asks each host for its description over SNMP, and switches for the port each device is on.</summary>
        public bool Snmp { get; init; } = true;

        /// <summary>Asks each host for its Windows computer name over NetBIOS.</summary>
        public bool Netbios { get; init; } = true;

        /// <summary>
        /// Deep scans send HTTP and TLS payloads to open ports with no known web service only
        /// when this is set. Raw services such as JetDirect printing are never sent payloads.
        /// </summary>
        public bool ProbeUnknownPorts { get; init; }

        /// <summary>Stable, language-independent names shared by hosts.</summary>
        public static IReadOnlyList<string> Features { get; } = Array.AsReadOnly(new[]
        {
            "neighbor-cache", "arp", "icmp", "tcp-liveness", "dns", "mdns", "ssdp",
            "ports", "http", "tls", "ssh", "snmp", "netbios"
        });

        /// <summary>Whether the check with this name from <see cref="Features"/> is on. Throws
        /// <see cref="ArgumentException"/> for a name that isn't in the list.</summary>
        public bool IsEnabled(string feature) => feature switch
        {
            "neighbor-cache" => NeighborCache, "arp" => Arp, "icmp" => Icmp,
            "tcp-liveness" => TcpLiveness, "dns" => ReverseDns, "mdns" => Mdns,
            "ssdp" => Ssdp, "ports" => Ports, "http" => Http, "tls" => Tls,
            "ssh" => Ssh, "snmp" => Snmp, "netbios" => Netbios,
            _ => throw new ArgumentException("Unknown scan feature: " + feature, nameof(feature))
        };

        /// <summary>A copy of these options with one check from <see cref="Features"/> turned on or off. Throws
        /// <see cref="ArgumentException"/> for a name that isn't in the list.</summary>
        public ScanOptions WithFeature(string feature, bool enabled) => feature switch
        {
            "neighbor-cache" => this with { NeighborCache = enabled },
            "arp" => this with { Arp = enabled }, "icmp" => this with { Icmp = enabled },
            "tcp-liveness" => this with { TcpLiveness = enabled },
            "dns" => this with { ReverseDns = enabled }, "mdns" => this with { Mdns = enabled },
            "ssdp" => this with { Ssdp = enabled }, "ports" => this with { Ports = enabled },
            "http" => this with { Http = enabled }, "tls" => this with { Tls = enabled },
            "ssh" => this with { Ssh = enabled }, "snmp" => this with { Snmp = enabled },
            "netbios" => this with { Netbios = enabled },
            _ => throw new ArgumentException("Unknown scan feature: " + feature, nameof(feature))
        };

        /// <summary>Disable a comma-separated list. Unknown and empty names are refused.</summary>
        public ScanOptions Without(string features)
        {
            if (features == null) throw new ArgumentNullException(nameof(features));
            var result = this;
            foreach (string name in features.Split(','))
                result = result.WithFeature(name.Trim().ToLowerInvariant(), false);
            return result;
        }

        /// <summary>The disabled features in a stable order; empty means defaults.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string DisabledFeatures => string.Join(",", Features.Where(feature => !IsEnabled(feature)));
    }
}
