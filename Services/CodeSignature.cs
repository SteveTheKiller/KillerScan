using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;

namespace KillerScan.Services
{
    /// <summary>
    /// Authenticode state and content hash of the running exe.
    ///
    /// Reading a certificate out of a file only proves a certificate is embedded; it does not prove
    /// the signature validates. WinVerifyTrust does the full chain check, so a tampered or badly
    /// signed build cannot present its publisher as verified.
    /// </summary>
    internal static class CodeSignature
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_FILE_INFO
        {
            public uint   cbStruct;
            public IntPtr pcwszFilePath;   // LPCWSTR
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_DATA
        {
            public uint   cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint   dwUIChoice;          // 2 = WTD_UI_NONE
            public uint   fdwRevocationChecks; // 1 = WTD_REVOKE_WHOLECHAIN
            public uint   dwUnionChoice;       // 1 = WTD_CHOICE_FILE
            public IntPtr pUnion;              // -> WINTRUST_FILE_INFO
            public uint   dwStateAction;       // 0 = WTD_STATEACTION_IGNORE
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint   dwProvFlags;         // 0x80 = WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT
            public uint   dwUIContext;
            public IntPtr pSignatureSettings;
        }

        private static readonly Guid WTD_VERIFY_GENERIC =
            new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false,
                   CharSet = CharSet.Unicode)]
        private static extern uint WinVerifyTrust(
            IntPtr hwnd, ref Guid pgActionID, IntPtr pWVTData);

        /// <summary>Reads the running exe's Authenticode certificate for display and validates the
        /// signature, including chain revocation. An offline revocation server permits a second
        /// cache-only integrity and chain check; other trust failures remain rejected.</summary>
        internal static (bool valid, string subject, string thumb) GetSignerInfo()
        {
            try { return GetSignerInfo(Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty); }
            catch { return (false, "(unavailable)", "(none)"); }
        }

        internal static (bool valid, string subject, string thumb) GetSignerInfo(string exePath)
        {
            var (valid, subject, thumb, _, _) = Inspect(exePath);
            return (valid, subject, thumb);
        }

        /// <summary>The signature state of <paramref name="exePath"/> with the SHA-256 of the verified
        /// signer's public key (upper-case hex, empty when there is no signer), read from the same
        /// WinVerifyTrust state that decided the result.</summary>
        internal static (bool valid, string subject, string thumb, string key) GetVerifiedSigner(string exePath)
        {
            var (valid, subject, thumb, _, key) = Inspect(exePath);
            return (valid, subject, thumb, key);
        }

        /// <summary>True when both signatures validate, name the same publisher, and the candidate's
        /// signing key is one of the pinned publisher keys (<see cref="ReleaseIdentity.IsPublisherKey"/>).
        /// A certificate that only copies the publisher's name never matches.</summary>
        internal static bool SamePublisherKey((bool valid, string subject, string key) current,
            (bool valid, string subject, string key) candidate)
            => current.valid && candidate.valid && SamePublisher(current.subject, candidate.subject)
                && ReleaseIdentity.IsPublisherKey(candidate.key);

        /// <summary>
        /// Whether <paramref name="candidate"/> may replace the signed exe at
        /// <paramref name="current"/>. A copy with a valid signature only accepts a replacement
        /// whose signature also validates and names the same publisher (<see cref="SamePublisher"/>).
        /// Publisher identity is the certificate subject's common name, never the thumbprint: a renewed
        /// certificate has a new thumbprint, and can carry new address fields, for the same publisher.
        /// A copy whose own signature is present but fails accepts nothing. An unsigned copy (a local or
        /// development build) has no publisher to hold a replacement to, and accepts it as before.
        /// </summary>
        internal static bool MayReplace(string current, string candidate)
        {
            try
            {
                // Keep the current bytes stable while distinguishing an unsigned local image
                // from a signed image whose verification failed or could not be completed.
                using var currentImage = new FileStream(current, FileMode.Open, FileAccess.Read, FileShare.Read);
                var (currentValid, currentSubject, _, currentPublisher, currentKey) = Inspect(current);
                if (!currentValid)
                    return currentPublisher.Length == 0 && IsUnsignedImage(currentImage);
                var (candidateValid, candidateSubject, _, _, candidateKey) = Inspect(candidate);
                return SamePublisherKey((currentValid, currentSubject, currentKey), (candidateValid, candidateSubject, candidateKey));
            }
            catch { return false; }
        }

        /// <summary>True when two certificate subjects, as simple names (the common name), name the same
        /// publisher. Case-insensitive; an empty or placeholder subject never matches. Thumbprints play
        /// no part, so a renewed certificate of the same publisher matches.</summary>
        internal static bool SamePublisher(string? current, string? candidate)
        {
            current = current?.Trim(); candidate = candidate?.Trim();
            return !string.IsNullOrEmpty(current) && !string.IsNullOrEmpty(candidate)
                && current != "(not signed)" && current != "(unavailable)"
                && string.Equals(current, candidate, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsUnsignedImage(FileStream image)
        {
            // A missing certificate is conclusive only for a readable PE with an empty
            // certificate directory. A malformed or unreadable signature must fail closed.
            using var reader = new BinaryReader(image, System.Text.Encoding.UTF8, leaveOpen: true);
            if (image.Length < 64 || reader.ReadUInt16() != 0x5a4d) return false;
            image.Position = 0x3c;
            uint pe = reader.ReadUInt32();
            if (pe < 64 || (long)pe + 24 > image.Length) return false;
            image.Position = pe;
            if (reader.ReadUInt32() != 0x00004550) return false;
            image.Position = pe + 20;
            ushort optionalSize = reader.ReadUInt16();
            long optional = (long)pe + 24;
            if (optional + optionalSize > image.Length) return false;
            image.Position = optional;
            ushort magic = reader.ReadUInt16();
            int directories = magic == 0x10b ? 96 : magic == 0x20b ? 112 : 0;
            if (directories == 0 || optionalSize < directories + 40) return false;
            image.Position = optional + directories - 4;
            if (reader.ReadUInt32() < 5) return false;
            image.Position = optional + directories + 32;
            return reader.ReadUInt32() == 0 && reader.ReadUInt32() == 0;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("wintrust.dll", ExactSpelling = true)]
        private static extern IntPtr WTHelperProvDataFromStateData(IntPtr stateData);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("wintrust.dll", ExactSpelling = true)]
        private static extern IntPtr WTHelperGetProvSignerFromChain(
            IntPtr providerData, uint signerIndex, [MarshalAs(UnmanagedType.Bool)] bool counterSigner, uint counterSignerIndex);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("wintrust.dll", ExactSpelling = true)]
        private static extern IntPtr WTHelperGetProvCertFromChain(IntPtr signer, uint certIndex);

        /// <summary>The signer certificate of the verification whose state <paramref name="dataPtr"/>
        /// holds (WTD_STATEACTION_VERIFY), or null when the file carries no signer. It is read from the
        /// provider data WinVerifyTrust produced, never from the file again, so the certificate shown
        /// is the one that was verified even if the file changes afterwards.</summary>
        private static X509Certificate2? ReadVerifiedSigner(IntPtr dataPtr)
        {
            var data = Marshal.PtrToStructure<WINTRUST_DATA>(dataPtr);
            if (data.hWVTStateData == IntPtr.Zero) return null;
            IntPtr provider = WTHelperProvDataFromStateData(data.hWVTStateData);
            if (provider == IntPtr.Zero) return null;
            IntPtr signer = WTHelperGetProvSignerFromChain(provider, 0, false, 0);
            if (signer == IntPtr.Zero) return null;
            IntPtr entry = WTHelperGetProvCertFromChain(signer, 0);
            if (entry == IntPtr.Zero) return null;
            // CRYPT_PROVIDER_CERT: DWORD cbStruct, then the PCCERT_CONTEXT, pointer aligned.
            IntPtr context = Marshal.ReadIntPtr(entry, IntPtr.Size);
            return context == IntPtr.Zero ? null : new X509Certificate2(context);
        }

        // CRYPT_PROVIDER_SGNR up to pChainContext; the marshaler works out the padding per architecture.
        [StructLayout(LayoutKind.Sequential)]
        private struct ProviderSigner
        {
            public uint cbStruct; public uint verifyAsOfLow; public uint verifyAsOfHigh;
            public uint csCertChain; public IntPtr pasCertChain; public uint dwSignerType; public IntPtr psSigner;
            public uint dwError; public uint csCounterSigners; public IntPtr pasCounterSigners; public IntPtr pChainContext;
        }

        /// <summary>The dwErrorStatus of the chain WinVerifyTrust built for the first signer of the
        /// verification held in <paramref name="dataPtr"/>, or CERT_TRUST_REVOCATION_STATUS_UNKNOWN
        /// when that chain can't be read, so an unreadable chain never counts as checked.</summary>
        private static uint ReadSignerChainErrors(IntPtr dataPtr)
        {
            const uint unknown = 0x40;
            var data = Marshal.PtrToStructure<WINTRUST_DATA>(dataPtr);
            if (data.hWVTStateData == IntPtr.Zero) return unknown;
            IntPtr provider = WTHelperProvDataFromStateData(data.hWVTStateData);
            if (provider == IntPtr.Zero) return unknown;
            IntPtr signer = WTHelperGetProvSignerFromChain(provider, 0, false, 0);
            if (signer == IntPtr.Zero) return unknown;
            int offset = (int)Marshal.OffsetOf<ProviderSigner>(nameof(ProviderSigner.pChainContext));
            if (Marshal.ReadInt32(signer) < offset + IntPtr.Size) return unknown;
            IntPtr chain = Marshal.ReadIntPtr(signer, offset);
            // CERT_CHAIN_CONTEXT: DWORD cbSize, then CERT_TRUST_STATUS { dwErrorStatus, dwInfoStatus }.
            return chain == IntPtr.Zero ? unknown : (uint)Marshal.ReadInt32(chain, 4);
        }

        /// <summary>The status the trust decision sees. Windows' default offline-OK policy makes
        /// WinVerifyTrust return 0 when the revocation server can't be reached; the signer chain still
        /// carries CERT_TRUST_REVOCATION_STATUS_UNKNOWN or CERT_TRUST_IS_OFFLINE_REVOCATION, and that is
        /// reported as CRYPT_E_REVOCATION_OFFLINE so an elevated check refuses it.</summary>
        internal static uint EffectiveStatus(uint status, uint chainErrors) =>
            status == 0 && (chainErrors & 0x01000040u) != 0 ? 0x80092013u : status;

        private static void CloseVerification(IntPtr dataPtr)
        {
            var data = Marshal.PtrToStructure<WINTRUST_DATA>(dataPtr);
            if (data.hWVTStateData == IntPtr.Zero) return;
            data.dwStateAction = 2; // WTD_STATEACTION_CLOSE
            Marshal.StructureToPtr(data, dataPtr, false);
            var actionId = WTD_VERIFY_GENERIC;
            WinVerifyTrust(IntPtr.Zero, ref actionId, dataPtr);
        }

        /// <summary><paramref name="afterVerify"/> is a test seam: it runs right after each
        /// WinVerifyTrust call, before the signer is read from that call's state. <paramref name="allowOfflineRetry"/>
        /// defaults to whether this process is not elevated.</summary>
        internal static (bool valid, string subject, string thumb, string publisher, string key) Inspect(string exePath, Action? afterVerify = null,
            bool? allowOfflineRetry = null)
        {
            if (exePath.Length == 0) return (false, "(unavailable)", "(none)", string.Empty, string.Empty);
            X509Certificate2? signer = null;
            var pathPtr    = Marshal.StringToHGlobalUni(exePath);
            var fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
            var dataPtr     = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_DATA>());
            try
            {
                Marshal.StructureToPtr(new WINTRUST_FILE_INFO
                {
                    cbStruct      = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                    pcwszFilePath = pathPtr
                }, fileInfoPtr, false);

                // The signer is read from the state of the verification that decides the result (the
                // last call, which is the cache-only retry after an offline revocation server), and
                // the state is closed straight after, so nothing re-reads the file by path.
                bool valid = VerifyTrust((revocation, flags) =>
                {
                    Marshal.StructureToPtr(new WINTRUST_DATA
                    {
                        cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(), dwUIChoice = 2,
                        dwUnionChoice = 1, pUnion = fileInfoPtr,
                        fdwRevocationChecks = revocation, dwProvFlags = flags,
                        dwStateAction = 1 // WTD_STATEACTION_VERIFY
                    }, dataPtr, false);
                    var actionId = WTD_VERIFY_GENERIC;
                    uint status = WinVerifyTrust(IntPtr.Zero, ref actionId, dataPtr);
                    try
                    {
                        afterVerify?.Invoke();
                        var fresh = ReadVerifiedSigner(dataPtr);
                        signer?.Dispose();
                        signer = fresh;
                        // Only the whole-chain revocation call is read this way; the cache-only retry
                        // asked for no revocation check, so its chain is expected to say unknown.
                        if (revocation == 1) status = EffectiveStatus(status, ReadSignerChainErrors(dataPtr));
                    }
                    finally { CloseVerification(dataPtr); }
                    return status;
                }, allowOfflineRetry ?? !IsElevated());
                return Describe(valid, signer);
            }
            catch { return Describe(false, signer); }
            finally
            {
                signer?.Dispose();
                Marshal.FreeHGlobal(dataPtr);
                Marshal.FreeHGlobal(fileInfoPtr);
                Marshal.FreeHGlobal(pathPtr);
            }
        }

        private static (bool valid, string subject, string thumb, string publisher, string key) Describe(bool valid, X509Certificate2? cert)
        {
            if (cert == null) return (false, "(not signed)", "(none)", string.Empty, string.Empty);
            var subj = cert.GetNameInfo(X509NameType.SimpleName, false);
            return (valid,
                string.IsNullOrEmpty(subj) ? cert.Subject : subj,
                string.IsNullOrEmpty(cert.Thumbprint) ? "(none)" : cert.Thumbprint,
                cert.Subject ?? string.Empty,
                PublicKeyHash(cert));
        }

        // net48 has neither Convert.ToHexString nor SHA256.HashData.
        private static string PublicKeyHash(X509Certificate2 cert)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(cert.GetPublicKey())).Replace("-", "");
        }

        /// <summary>Whether this process runs with administrator rights. An elevated process never
        /// accepts a signature whose revocation check could not finish.</summary>
        internal static bool IsElevated()
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return true; }
        }

        internal static bool VerifyTrust(Func<uint, uint, uint> nativeVerify) => VerifyTrust(nativeVerify, !IsElevated());

        internal static bool VerifyTrust(Func<uint, uint, uint> nativeVerify, bool allowOfflineRetry)
        {
            uint status = nativeVerify(1, 0x80);
            if (status == 0) return true;
            // Only a revocation server that could not be reached permits an integrity and trusted-chain
            // retry. Windows reports that as CRYPT_E_REVOCATION_OFFLINE or, when its offline-OK policy is
            // off, CERT_E_REVOCATION_FAILURE. A revoked certificate is never retried, and an elevated
            // install or update never retries at all: it waits until revocation can be checked.
            return allowOfflineRetry && (status == 0x80092013 || status == 0x800B010E) && nativeVerify(0, 0x1010) == 0;
        }

        /// <summary>SHA-256 of the running exe as lower-case hex. Slow on a large file, so callers
        /// run it off the UI thread.</summary>
        internal static string ExeSha256()
        {
            try
            {
                var path = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "(unavailable)";
                using var sha = SHA256.Create();
                using var fs  = File.OpenRead(path);
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
            }
            catch { return "(unavailable)"; }
        }
    }
}
