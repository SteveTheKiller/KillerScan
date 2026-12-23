namespace KillerScan.Engine
{
    /// <summary>The stage a subnet scan has reached.</summary>
    public enum ScanStage
    {
        /// <summary>Ping, TCP liveness and ARP discovery. <see cref="ScanStatus.Label"/> is the target summary.</summary>
        Discovering,
        /// <summary>Resolving MAC addresses. <see cref="ScanStatus.Count"/> is the number of live hosts.</summary>
        ResolvingMacs,
        /// <summary>Full port and fingerprint probes. <see cref="ScanStatus.Count"/> is the number of hosts.</summary>
        Probing,
        /// <summary>Quick scan name and vendor resolution. <see cref="ScanStatus.Count"/> is the number of hosts.</summary>
        ResolvingHosts,
        /// <summary>Finished. <see cref="ScanStatus.Count"/> is the number of devices found.</summary>
        Complete,
    }

    /// <summary>
    /// A scan progress report. The engine reports the stage and its numbers only; the host turns
    /// them into text in the reader's language.
    /// </summary>
    public readonly struct ScanStatus
    {
        /// <summary>Reports that a scan has reached a stage, with the number and the targets that stage is about.</summary>
        public ScanStatus(ScanStage stage, int count = 0, string label = "")
        {
            Stage = stage;
            Count = count;
            Label = label;
        }

        /// <summary>How far the scan has come. It also decides what <see cref="Count"/> counts.</summary>
        public ScanStage Stage { get; }

        /// <summary>The number that goes with the stage: addresses to search while discovering, and hosts or devices
        /// after that.</summary>
        public int Count { get; }

        /// <summary>The scan's targets in short form, such as "192.168.9.0/24 +2", while discovering. Empty in the
        /// later stages.</summary>
        public string Label { get; }

        /// <summary>English text for hosts without their own strings, such as the CLI and tests.</summary>
        public override string ToString() => Stage switch
        {
            ScanStage.Discovering    => $"Discovering hosts on {Label}...",
            ScanStage.ResolvingMacs  => $"Resolving {Count} MAC addresses...",
            ScanStage.Probing        => $"Probing {Count} alive hosts...",
            ScanStage.ResolvingHosts => $"Resolving {Count} hosts...",
            ScanStage.Complete       => $"Scan complete - {Count} devices found",
            _                        => Stage.ToString(),
        };
    }
}
