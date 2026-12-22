using System;
using System.Collections.Generic;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using KillerScan.Services;

internal static class InstallationTrustPolicyTests
{
    private const string Administrators = "S-1-5-32-544";
    private const string UntrustedCreator = "S-1-5-21-1001-1002-1003-1107";
    private const string TrustedInstaller = "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
    private const string ProtectedRoot = "O:BAG:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)";

    internal static void Run()
    {
        var cases = Matrix();
        var failures = new List<string>();
        foreach (var item in cases)
        {
            try
            {
                bool accepted;
                var security = Descriptor(item.Sddl);
                try
                {
                    TrustedUpdate.ValidateMachineOwner(security, new SecurityIdentifier(item.CreatorOwner));
                    accepted = true;
                }
                catch (SecurityException) { accepted = false; }
                if (accepted != item.Expected)
                    failures.Add("Compiled policy: " + item.Name + ", expected " + item.Expected + ", accepted " + accepted + ".");
            }
            catch (Exception error) { failures.Add("Compiled policy fixture: " + item.Name + ": " + error); }
        }

        // A non-creating preflight can defer creator proof. The staging matrix always
        // supplies the actual creator SID.
        try { TrustedUpdate.ValidateMachineOwner(Descriptor(ProtectedRoot + "(A;OICIIO;GA;;;CO)")); }
        catch (Exception error) { failures.Add("Compiled policy rejected the creator-owner preflight without a staging owner: " + error); }

        if (failures.Count != 0)
            throw new InvalidOperationException("Installation trust policy matrix failed:\n" + string.Join("\n", failures));
        Console.WriteLine("PASS " + cases.Count + " shared installation trust cases and one compiled preflight control.");
    }

    private static List<PolicyCase> Matrix()
    {
        var cases = new List<PolicyCase>();
        // These literal flags and rights describe the security invariant independently
        // of the implementation's access-mask and inheritance calculations.
        var flags = new[]
        {
            "OIIO", "CIIO", "OICIIO", "OINPIO", "CINPIO", "OICINPIO",
            "OIIOID", "CIIOID", "OICIIOID", "OINPIOID", "CINPIOID", "OICINPIOID",
            "", "OI", "CI", "OICI", "ID", "OIID", "CIID", "OICIID"
        };
        foreach (string rights in new[] { "FA", "GA", "GW" })
            foreach (string inheritance in flags)
                cases.Add(new PolicyCase("Users write " + rights + " " + Label(inheritance),
                    ProtectedRoot + "(A;" + inheritance + ";" + rights + ";;;BU)", Administrators, false));
        foreach (string inheritance in flags)
            cases.Add(new PolicyCase("Users read/execute GRGX " + Label(inheritance),
                ProtectedRoot + "(A;" + inheritance + ";GRGX;;;BU)", Administrators, true));

        foreach (string trustee in new[] { "SY", "BA", TrustedInstaller })
            foreach (string rights in new[] { "FA", "GA", "GW" })
                foreach (string inheritance in new[] { "OICI", "OICIIO" })
                    cases.Add(new PolicyCase("Trusted writer " + trustee + " " + rights + " " + inheritance,
                        ProtectedRoot + "(A;" + inheritance + ";" + rights + ";;;" + trustee + ")", Administrators, true));

        cases.Add(new PolicyCase("SYSTEM root owner", "O:SYG:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)", Administrators, true));
        cases.Add(new PolicyCase("TrustedInstaller root owner", "O:" + TrustedInstaller + "G:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)", Administrators, true));
        cases.Add(new PolicyCase("Untrusted root owner", "O:" + UntrustedCreator + "G:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)", Administrators, false));
        cases.Add(new PolicyCase("Missing/null DACL grants access", "O:BAG:BA", Administrators, false));
        cases.Add(new PolicyCase("Present empty DACL denies access", "O:BAG:BAD:", Administrators, true));
        foreach (string rights in new[] { "0x00000002", "0x00000004", "0x00000040", "0x00010000", "0x00040000", "0x00080000" })
            cases.Add(new PolicyCase("Users effective specific write " + rights,
                ProtectedRoot + "(A;;" + rights + ";;;BU)", Administrators, false));

        foreach (string inheritance in new[] { "OIIO", "CIIO", "OICIIO", "OINPIO", "CINPIO", "OICINPIO", "OICIIOID" })
        {
            cases.Add(new PolicyCase("CREATOR_OWNER with trusted creator " + inheritance,
                ProtectedRoot + "(A;" + inheritance + ";GA;;;CO)", Administrators, true));
            cases.Add(new PolicyCase("CREATOR_OWNER with untrusted creator " + inheritance,
                ProtectedRoot + "(A;" + inheritance + ";GA;;;CO)", UntrustedCreator, false));
        }
        cases.Add(new PolicyCase("Untrusted staging owner without CREATOR_OWNER ACE", ProtectedRoot, UntrustedCreator, false));
        return cases;
    }

    private static DirectorySecurity Descriptor(string sddl)
    {
        // Binary replacement preserves the distinction between a missing DACL and
        // a present empty DACL instead of merging a partial SDDL into default ACLs.
        var raw = new RawSecurityDescriptor(sddl);
        var bytes = new byte[raw.BinaryLength];
        raw.GetBinaryForm(bytes, 0);
        var security = new DirectorySecurity();
        security.SetSecurityDescriptorBinaryForm(bytes, AccessControlSections.All);
        return security;
    }

    private static string Label(string flags) => flags.Length == 0 ? "effective" : flags;

    private sealed class PolicyCase
    {
        internal readonly string Name, Sddl, CreatorOwner;
        internal readonly bool Expected;
        internal PolicyCase(string name, string sddl, string creatorOwner, bool expected)
        { Name = name; Sddl = sddl; CreatorOwner = creatorOwner; Expected = expected; }
    }
}
