using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace KillerScan.Services
{
    /// <summary>
    /// Asks a Windows PC for the person at its own screen, over Windows Management Instrumentation, which is part of
    /// Windows and .NET Framework. It reads one value and changes nothing on the other PC. Someone working over Remote
    /// Desktop isn't in that value.
    /// </summary>
    internal sealed class WindowsLoggedInSource : ILoggedInSource
    {
        private const int WmiPort = 135;
        private static readonly TimeSpan Connects = TimeSpan.FromSeconds(3), Answers = TimeSpan.FromSeconds(15);

        public LoggedInAnswer Ask(string address, AdminLogin? login, CancellationToken token)
        {
            bool own = IsThisPc(address);
            // Windows takes no login for the PC it runs on, and doesn't need one there.
            if (own) login = null;
            // Without this a PC whose firewall drops the question holds everything up for its long timeout.
            else if (!Reachable(address, token) || token.IsCancellationRequested) return new(LoggedInKind.NoAnswer);
            try
            {
                var options = new ConnectionOptions
                {
                    Impersonation = ImpersonationLevel.Impersonate,
                    // The strictest level: Windows encrypts what is sent.
                    Authentication = AuthenticationLevel.PacketPrivacy,
                    Timeout = Answers
                };
                if (login != null) { options.Username = login.Name; options.SecurePassword = login.Password; }
                var scope = new ManagementScope($@"\\{(own ? "." : address)}\root\cimv2", options);
                scope.Connect();
                using var search = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT UserName FROM Win32_ComputerSystem"),
                    new EnumerationOptions { Timeout = Answers, ReturnImmediately = true, Rewindable = false });
                using var found = search.Get();
                foreach (ManagementBaseObject pc in found)
                    using (pc) return LoggedInAnswer.From(pc["UserName"] as string);
                return new(LoggedInKind.NoAnswer);
            }
            catch (Exception ex) { return Meaning(ex); }
        }

        /// <summary>What an error from Windows says about the PC. Its text goes nowhere.</summary>
        internal static LoggedInAnswer Meaning(Exception error)
        {
            bool refused = error is UnauthorizedAccessException
                || error is ManagementException { ErrorCode: ManagementStatus.AccessDenied }
                || error is COMException com && unchecked((uint)com.ErrorCode) is
                    0x80070005      // access denied
                    or 0x8007052E   // wrong name or password
                    or 0x8007052F   // not allowed to log in
                    or 0x80070530 or 0x80070531   // not at this hour, not from this PC
                    or 0x80070532 or 0x80070773   // the password has run out or must be changed
                    or 0x80070533 or 0x80070701   // the account is off or has run out
                    or 0x80070569   // may not log in over the network
                    or 0x80070775;  // locked
            return new(refused ? LoggedInKind.Refused : LoggedInKind.NoAnswer);
        }

        private static bool Reachable(string address, CancellationToken token)
        {
            if (!IPAddress.TryParse(address, out var ip)) return false;
            using var client = new TcpClient(ip.AddressFamily);
            try { return client.ConnectAsync(ip, WmiPort).Wait((int)Connects.TotalMilliseconds, token) && client.Connected; }
            catch (Exception ex) when (ex is AggregateException or SocketException or OperationCanceledException) { return false; }
        }

        private static bool IsThisPc(string address) => IPAddress.TryParse(address, out var ip) && (IPAddress.IsLoopback(ip)
            || NetworkInterface.GetAllNetworkInterfaces().Any(card => card.GetIPProperties().UnicastAddresses.Any(own => own.Address.Equals(ip))));
    }
}
