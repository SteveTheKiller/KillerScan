#if NET
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace KillerScan.Engine
{
    /// <summary>
    /// An echo request over Linux's unprivileged ping socket. System.Net.NetworkInformation.Ping
    /// starts a ping process for every request when the user is not root, and reports no TTL,
    /// which recognition uses.
    /// </summary>
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    internal static class LinuxEcho
    {
        private const int IpLevel = 0, IpTtl = 2, IpReceiveTtl = 12, DontWait = 0x40;

        [StructLayout(LayoutKind.Sequential)]
        private struct IoVector { public IntPtr Base; public nuint Length; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MessageHeader
        {
            public IntPtr Name; public uint NameLength;
            public IntPtr Vectors; public nuint VectorCount;
            public IntPtr Control; public nuint ControlLength;
            public int Flags;
        }

        [DllImport("libc", SetLastError = true)]
        private static extern unsafe nint recvmsg(int socket, MessageHeader* message, int flags);

        /// <summary>The reply and its TTL, or null when this user may not open a ping socket.</summary>
        internal static async Task<(bool Success, int Ttl)?> SendAsync(IPAddress destination, int timeoutMs, ScanBinding? binding)
        {
            Socket socket;
            try { socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Icmp); }
            catch (SocketException) { return null; }
            using (socket)
            using (var deadline = new CancellationTokenSource(timeoutMs))
            {
                try
                {
                    if (binding != null)
                    {
                        ScanSource.UseAdapter(socket, binding);
                        socket.Bind(new IPEndPoint(binding.LocalAddress, 0));
                    }
                    socket.SetRawSocketOption(IpLevel, IpReceiveTtl, BitConverter.GetBytes(1));
                    // Type 8 is an echo request; the kernel fills in the identifier and checksum,
                    // and hands this socket only the replies to its own requests.
                    var request = new byte[8 + 32];
                    request[0] = 8;
                    await socket.SendToAsync(request, SocketFlags.None, new IPEndPoint(destination, 0), deadline.Token).ConfigureAwait(false);
                    var peek = new byte[1];
                    while (true)
                    {
                        await socket.ReceiveAsync(peek.AsMemory(), SocketFlags.Peek, deadline.Token).ConfigureAwait(false);
                        if (Read(socket, destination) is int ttl) return (true, ttl);
                    }
                }
                catch (OperationCanceledException) { return (false, 0); }
                catch (SocketException) { return (false, 0); }
            }
        }

        /// <summary>Takes the waiting datagram and returns its TTL, or null when it isn't the
        /// destination's reply.</summary>
        private static unsafe int? Read(Socket socket, IPAddress destination)
        {
            byte* data = stackalloc byte[128];
            byte* name = stackalloc byte[16];
            // Control data has to start on a pointer boundary.
            nuint* control = stackalloc nuint[16];
            var vector = new IoVector { Base = (IntPtr)data, Length = 128 };
            var message = new MessageHeader
            {
                Name = (IntPtr)name, NameLength = 16,
                Vectors = (IntPtr)(&vector), VectorCount = 1,
                Control = (IntPtr)control, ControlLength = (nuint)(16 * sizeof(nuint))
            };
            nint length = recvmsg((int)socket.Handle, &message, DontWait);
            // A sockaddr_in is the family, the port, then the address.
            if (length < 8 || data[0] != 0 || !new IPAddress(new ReadOnlySpan<byte>(name + 4, 4)).Equals(destination)) return null;
            // A cmsghdr is its whole length, the level and the type, then the value.
            int header = sizeof(nuint) + 2 * sizeof(int);
            byte* next = (byte*)control, end = next + (int)message.ControlLength;
            while (end - next >= header + sizeof(int))
            {
                int size = (int)*(nuint*)next;
                if (*(int*)(next + sizeof(nuint)) == IpLevel && *(int*)(next + sizeof(nuint) + sizeof(int)) == IpTtl)
                    return *(int*)(next + header);
                if (size < header) break;
                next += (size + sizeof(nuint) - 1) & ~(sizeof(nuint) - 1);
            }
            return 0;
        }
    }
}
#endif
