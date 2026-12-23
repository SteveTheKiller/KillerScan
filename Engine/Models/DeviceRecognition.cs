using System.Text.Json.Serialization;

namespace KillerScan.Engine
{
    /// <summary>
    /// How sure the classifier is of a device's type. A grade, not a probability, and never a
    /// claim that the device is authentic: every protocol string it reads is self-reported.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<RecognitionConfidence>))]
    public enum RecognitionConfidence
    {
        /// <summary>Only weak hints: a name, a MAC vendor, a port pattern, or a fallback guess.</summary>
        Low,
        /// <summary>One protocol answer supports the type, or several weak hints add up strongly.</summary>
        Medium,
        /// <summary>Two or more different protocols agree and nothing close disagrees.</summary>
        High,
        /// <summary>A technician set the type. The automatic result is kept alongside.</summary>
        Manual,
    }

    /// <summary>
    /// Why a device got its type: the signals behind it, other types it could be, and how sure
    /// the classifier is. Old saved scans have none, which reads as "no evidence recorded".
    /// </summary>
    public sealed class DeviceRecognition
    {
        /// <summary>The type shown for the device: the manual type when one is set.</summary>
        public string Type { get; set; } = "Unknown";
        /// <summary>How sure the classifier is of <see cref="Type"/>, or Manual when a technician chose it.</summary>
        public RecognitionConfidence Confidence { get; set; }

        /// <summary>What the evidence alone says, even when a manual type overrides it.</summary>
        public string AutomaticType { get; set; } = "Unknown";
        /// <summary>How sure the classifier is of <see cref="AutomaticType"/>. A manual type doesn't change it.</summary>
        public RecognitionConfidence AutomaticConfidence { get; set; }

        /// <summary>Signals that support <see cref="AutomaticType"/>, strongest first.</summary>
        public List<RecognitionSignal> Signals { get; set; } = [];

        /// <summary>Other types the evidence pointed to, strongest first.</summary>
        public List<RecognitionCandidate> Alternatives { get; set; } = [];

        /// <summary>True when an unrelated type scored close to the winner.</summary>
        public bool Conflict { get; set; }
    }

    /// <summary>
    /// One observation that counted toward a type. <see cref="Source"/> is a stable,
    /// language-independent family name (see <see cref="RecognitionSources"/>), and
    /// <see cref="Detail"/> is the value seen, such as a port list or an HTTP title. For
    /// <see cref="RecognitionSources.Fallback"/> the detail is a stable rule key instead.
    /// </summary>
    public sealed class RecognitionSignal
    {
        /// <summary>Where the observation came from: one of the names in <see cref="RecognitionSources"/>.</summary>
        public string Source { get; set; } = string.Empty;

        /// <summary>The value that was seen, on one line and cut at 80 characters, or a rule key when no value decided.</summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>The points this observation gave its type. Zero for the default gateway and for a fallback rule,
        /// which decide without scoring.</summary>
        public int Weight { get; set; }
    }

    /// <summary>Another type the evidence pointed to, for showing what else a device could be.</summary>
    public sealed class RecognitionCandidate
    {
        /// <summary>The device type as the scanner stores it, in English, such as "Printer".</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>The points its signals add up to. A type needs at least 6 to be listed.</summary>
        public int Score { get; set; }
    }

    /// <summary>The source families a signal can come from.</summary>
    public static class RecognitionSources
    {
        /// <summary>A technician chose the type. The classifier doesn't list this as a signal itself: it reports a
        /// manual type through <see cref="RecognitionConfidence.Manual"/>.</summary>
        public const string Manual = "manual";
        /// <summary>The device has the address of the network's default gateway, so it is the router.</summary>
        public const string Gateway = "gateway";
        /// <summary>The device's name contains a telling word, such as "synology" or "roku".</summary>
        public const string Hostname = "hostname";
        /// <summary>The company the MAC address is registered to makes this kind of device.</summary>
        public const string Vendor = "vendor";
        /// <summary>The open TCP ports are typical of the type, such as 9100 for a printer.</summary>
        public const string Ports = "ports";
        /// <summary>The time to live of the ping reply, which starts at 128 on Windows and at 64 on Linux.</summary>
        public const string Ttl = "ttl";
        /// <summary>The title or the Server header of the device's web page.</summary>
        public const string Http = "http";
        /// <summary>The subject of the certificate the device showed on a TLS port.</summary>
        public const string Tls = "tls";
        /// <summary>The line an SSH server sends before any login.</summary>
        public const string Ssh = "ssh";
        /// <summary>The system description the device gave over SNMP.</summary>
        public const string Snmp = "snmp";
        /// <summary>The computer name the device gave over NetBIOS.</summary>
        public const string NetBios = "netbios";
        /// <summary>A service the device announced over mDNS (Bonjour), such as printing or casting.</summary>
        public const string Mdns = "mdns";
        /// <summary>The server text the device sent over SSDP (UPnP).</summary>
        public const string Ssdp = "ssdp";
        /// <summary>No type scored high enough, so one of the <see cref="RecognitionRules"/> made a broad guess.</summary>
        public const string Fallback = "fallback";

        /// <summary>
        /// Families where the device itself answered a protocol. Names, vendors, ports and TTLs
        /// are inferences from the outside and count as weak hints.
        /// </summary>
        public static bool IsProtocol(string source) =>
            source is Http or Tls or Ssh or Snmp or NetBios or Mdns or Ssdp;
    }

    /// <summary>Stable keys for the fallback rules used when no type scored high enough.</summary>
    public static class RecognitionRules
    {
        /// <summary>A randomized MAC address and at most three open ports, as phones and tablets have: Mobile.</summary>
        public const string PrivateMacFewPorts = "private-mac-few-ports";
        /// <summary>Port 22 is open and nothing says it is Windows or network gear: Linux/SSH.</summary>
        public const string SshPort = "ssh-port";
        /// <summary>File sharing (445) or Remote Desktop (3389) is open: Windows.</summary>
        public const string WindowsPorts = "windows-ports";
        /// <summary>Port 80 or 443 is open and its page gave no clue: Web Device.</summary>
        public const string WebPort = "web-port";
        /// <summary>No open ports, on hardware from a known PC maker, which is usually a computer in standby: Windows.</summary>
        public const string PcVendorNoPorts = "pc-vendor-no-ports";
        /// <summary>It has a MAC address and no open ports, as bulbs, plugs and sensors do: IoT.</summary>
        public const string NoPortsWithMac = "no-ports-with-mac";
        /// <summary>Neither an open port nor a MAC address to go by: the type stays Unknown.</summary>
        public const string NoEvidence = "no-evidence";
        /// <summary>Ports are open, but none that any other rule knows: Other.</summary>
        public const string OpenPortsOnly = "open-ports-only";
    }
}
