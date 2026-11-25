using System;
using KillerScan.Services;

/// <summary>The publisher is the exact common name on a pinned signing key, for updates and for the
/// elevated machine uninstall helper alike. A certificate that only copies or contains the name fails.</summary>
internal static class PublisherPinTests
{
    internal static void Run()
    {
        if (ReleaseIdentity.PublisherPublicKeys.Length == 0) throw new InvalidOperationException("No publisher key is pinned.");
        foreach (string key in ReleaseIdentity.PublisherPublicKeys)
            if (!ReleaseIdentity.IsPublisherKey(key.ToLowerInvariant())) throw new InvalidOperationException("A pinned key was refused.");
        if (ReleaseIdentity.IsPublisherKey(new string('A', 64))) throw new InvalidOperationException("An unpinned key was accepted.");
        if (ReleaseIdentity.IsPublisherKey("") || ReleaseIdentity.IsPublisherKey(null)) throw new InvalidOperationException("A missing key was accepted.");
        if (CodeSignature.SamePublisherKey((true, ReleaseIdentity.PublisherCommonName, ReleaseIdentity.PublisherPublicKeys[0]),
                (true, ReleaseIdentity.PublisherCommonName, new string('B', 64))))
            throw new InvalidOperationException("A same-name certificate on another key was accepted.");
        Console.WriteLine("PASS update identity takes only the pinned publisher keys.");

        string check = UninstallCompletion.MachinePublisherCheck;
        if (check.Contains("-notlike") || check.Contains("-like")) throw new InvalidOperationException("The uninstall helper still matches the signer by pattern.");
        if (!check.Contains("-ne $publisher")) throw new InvalidOperationException("The uninstall helper does not compare the signer name exactly.");
        if (!check.Contains("GetPublicKey()")) throw new InvalidOperationException("The uninstall helper does not check the signing key.");
        foreach (string key in ReleaseIdentity.PublisherPublicKeys)
            if (!check.Contains(key)) throw new InvalidOperationException("The uninstall helper is missing a pinned key.");
        Console.WriteLine("PASS the machine uninstall helper takes the exact publisher name on a pinned key.");
    }
}
