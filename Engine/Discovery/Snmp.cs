using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace KillerScan.Engine
{
    /// <summary>
    /// A small SNMPv2c client for reading a switch's tables: GET one value, or walk a table with GETBULK. Read only;
    /// it never sends a SET. Every reply is checked against the request's id and community and parsed with bounded
    /// BER reads, the same rules as SnmpResponse, so a malformed or spoofed packet is dropped rather than trusted.
    /// </summary>
    public sealed class Snmp
    {
        private readonly IPAddress _address;
        private readonly string _community;
        private readonly int _port;

        /// <summary>Prepares a client for one device, which it will ask with the given read community. Nothing is
        /// sent until <see cref="GetAsync"/> or <see cref="WalkAsync"/> is called.</summary>
        public Snmp(IPAddress address, string community, int port = 161)
        {
            _address = address ?? throw new ArgumentNullException(nameof(address));
            _community = community ?? string.Empty;
            _port = port;
        }

        /// <summary>How long one request waits for its reply, in milliseconds.</summary>
        public int Timeout { get; init; } = 1000;

        /// <summary>One OID and its value as the agent sent it: the BER tag and the raw content bytes.</summary>
        public sealed record Binding(uint[] Oid, byte Tag, byte[] Value)
        {
            /// <summary>The value as a number, for INTEGER, Counter, Gauge and TimeTicks; 0 for anything else.</summary>
            public long Number
            {
                get
                {
                    if (Tag is not (0x02 or 0x41 or 0x42 or 0x43 or 0x46) || Value.Length is 0 or > 9) return 0;
                    long result = Tag == 0x02 && (Value[0] & 0x80) != 0 ? -1 : 0;
                    foreach (byte b in Value) result = (result << 8) | b;
                    return result;
                }
            }

            /// <summary>The value read as UTF-8 text, for names and descriptions, without the spaces around it or
            /// the zero bytes some agents add at the end.</summary>
            public string Text => Encoding.UTF8.GetString(Value).TrimEnd('\0').Trim();

            /// <summary>True when the agent said there is no such value, or the walk ran past the end.</summary>
            public bool Missing => Tag is 0x80 or 0x81 or 0x82 or 0x05;
        }

        /// <summary>GET one value; null when the agent stays silent, refuses, or has no such object.</summary>
        public async Task<Binding?> GetAsync(uint[] oid, CancellationToken ct)
        {
            var reply = await ExchangeAsync(0xa0, oid, 0, ct).ConfigureAwait(false);
            return reply is [{ Missing: false } only] && Same(only.Oid, oid) ? only : null;
        }

        /// <summary>Every row under root, in order, up to limit rows. Stops at the first row outside the table.</summary>
        public async Task<List<Binding>> WalkAsync(uint[] root, CancellationToken ct, int limit = 8192)
        {
            var rows = new List<Binding>();
            uint[] next = root;
            while (rows.Count < limit)
            {
                var reply = await ExchangeAsync(0xa5, next, 24, ct).ConfigureAwait(false);
                if (reply == null || reply.Count == 0) break;
                foreach (var row in reply)
                {
                    // Past the table, past the end, or not moving forward (a broken agent looping): done.
                    if (row.Missing || !Under(row.Oid, root) || Compare(row.Oid, next) <= 0) return rows;
                    rows.Add(row);
                    next = row.Oid;
                    if (rows.Count >= limit) return rows;
                }
            }
            return rows;
        }

        private async Task<List<Binding>?> ExchangeAsync(byte pdu, uint[] oid, int repetitions, CancellationToken ct)
        {
            int id = NewId();
            byte[] request = Request(_community, id, pdu, oid, repetitions);
            try
            {
                using var udp = ScanSource.Udp();
                udp.Client.SendTimeout = Timeout;
                // Connected, so only the queried address and port can answer.
                udp.Connect(_address, _port);
                await udp.SendAsync(request, request.Length).ConfigureAwait(false);
                var deadline = Task.Delay(Timeout, ct);
                while (true)
                {
                    var receive = udp.ReceiveAsync().ObserveFault();
                    if (await Task.WhenAny(receive, deadline).ConfigureAwait(false) != receive) { ct.ThrowIfCancellationRequested(); return null; }
                    // Awaited, not .Result: a host with nothing on the port answers "unreachable", which arrives here
                    // as a SocketException and means "not a switch".
                    if (TryReadResponse((await receive.ConfigureAwait(false)).Buffer, _community, id, out var bindings)) return bindings;
                }
            }
            catch (OperationCanceledException) { throw; }
            // Every socket failure means the same thing here: no answer.
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { return null; }
        }

        private static int NewId()
        {
            var bytes = new byte[4];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return ((bytes[0] & 0x3f) | 0x40) << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3];
        }

        internal static bool Under(uint[] oid, uint[] root) => oid.Length > root.Length && Same(oid.Take(root.Length).ToArray(), root);

        private static bool Same(uint[] a, uint[] b) => a.Length == b.Length && a.SequenceEqual(b);

        private static int Compare(uint[] a, uint[] b)
        {
            for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            return a.Length.CompareTo(b.Length);
        }

        // ── BER ──────────────────────────────────────────────────────────────────────────────

        /// <summary>A v2c request: GET (0xa0), GETNEXT (0xa1) or GETBULK (0xa5, with max-repetitions) for one OID.</summary>
        internal static byte[] Request(string community, int id, byte pdu, uint[] oid, int repetitions) =>
            Message(community, pdu, id, 0, pdu == 0xa5 ? repetitions : 0, oid, 0x05, []);

        /// <summary>A one-binding v2c response, for the loopback agent the self-tests run.</summary>
        internal static byte[] Response(string community, int id, uint[] oid, byte tag, byte[] value) =>
            Message(community, 0xa2, id, 0, 0, oid, tag, value);

        private static byte[] Message(string community, byte pdu, int id, int second, int third, uint[] oid, byte tag, byte[] value) =>
            Pack(0x30, Pack(0x02, Integer(1)), Pack(0x04, Encoding.UTF8.GetBytes(community)),
                Pack(pdu, Pack(0x02, Integer(id)), Pack(0x02, Integer(second)), Pack(0x02, Integer(third)),
                    Pack(0x30, Pack(0x30, Pack(0x06, EncodeOid(oid)), Pack(tag, value)))));

        private static byte[] Pack(byte tag, params byte[][] parts)
        {
            int length = parts.Sum(p => p.Length);
            var head = new List<byte> { tag };
            if (length < 0x80) head.Add((byte)length);
            else if (length <= 0xff) head.AddRange([0x81, (byte)length]);
            else if (length <= 0xffff) head.AddRange([0x82, (byte)(length >> 8), (byte)length]);
            else head.AddRange([0x83, (byte)(length >> 16), (byte)(length >> 8), (byte)length]);
            return [.. head, .. parts.SelectMany(p => p)];
        }

        private static byte[] Integer(long value)
        {
            var bytes = new List<byte>();
            do { bytes.Insert(0, (byte)value); value >>= 8; }
            while (!(value == 0 && (bytes[0] & 0x80) == 0) && !(value == -1 && (bytes[0] & 0x80) != 0));
            return [.. bytes];
        }

        internal static byte[] EncodeOid(uint[] oid)
        {
            if (oid.Length < 2) throw new ArgumentException("An OID has at least two parts.", nameof(oid));
            var bytes = new List<byte>();
            void Part(ulong value)
            {
                var chunk = new Stack<byte>();
                chunk.Push((byte)(value & 0x7f));
                while ((value >>= 7) > 0) chunk.Push((byte)(0x80 | (value & 0x7f)));
                bytes.AddRange(chunk);
            }
            Part(oid[0] * 40UL + oid[1]);
            foreach (uint part in oid.Skip(2)) Part(part);
            return [.. bytes];
        }

        private static bool DecodeOid(Reader r, out uint[] oid)
        {
            oid = [];
            var parts = new List<uint>();
            ulong value = 0;
            int digits = 0;
            while (!r.Empty)
            {
                byte b = r.Byte();
                if (++digits > 5) return false;
                value = (value << 7) | (uint)(b & 0x7f);
                if ((b & 0x80) != 0) continue;
                // Five digits hold 35 bits; a part past 32 would be cut down to some other OID, so the packet is refused.
                if (value > uint.MaxValue + (parts.Count == 0 ? 80UL : 0UL)) return false;
                if (parts.Count == 0)
                {
                    uint first = value < 80 ? (uint)(value / 40) : 2;
                    parts.Add(first);
                    parts.Add((uint)(value - first * 40));
                }
                else parts.Add((uint)value);
                value = 0;
                digits = 0;
            }
            if (digits != 0 || parts.Count < 2) return false;
            oid = [.. parts];
            return true;
        }

        internal static bool TryReadResponse(byte[] bytes, string community, int id, out List<Binding> bindings)
        {
            bindings = [];
            if (!TryReadMessage(bytes, out string got, out int gotId, out byte pdu, out int error, out var list)) return false;
            if (pdu != 0xa2 || got != community || gotId != id || error != 0) return false;
            bindings = list;
            return true;
        }

        /// <summary>Reads a request the way an agent would, for the loopback agent the self-tests run.</summary>
        internal static bool TryReadRequest(byte[] bytes, out string community, out int id, out byte pdu, out uint[] oid)
        {
            oid = [];
            if (!TryReadMessage(bytes, out community, out id, out pdu, out _, out var list) || list.Count != 1) return false;
            oid = list[0].Oid;
            return true;
        }

        private static bool TryReadMessage(byte[] bytes, out string community, out int id, out byte pdu, out int error, out List<Binding> bindings)
        {
            community = string.Empty; id = 0; pdu = 0; error = 0; bindings = [];
            var packet = new Reader(bytes, 0, bytes.Length);
            if (!packet.Read(0x30, out var message) || !packet.Empty) return false;
            if (!message.Integer(out long version) || version != 1) return false;
            if (!message.Read(0x04, out var name)) return false;
            // UTF-8 both ways, so a community typed outside ASCII goes out as its own bytes instead of "?".
            community = Encoding.UTF8.GetString(bytes, name.Position, name.End - name.Position);
            if (message.Empty) return false;
            pdu = message.Peek();
            if (pdu is not (0xa0 or 0xa1 or 0xa2 or 0xa5) || !message.Read(pdu, out var body) || !message.Empty) return false;
            if (!body.Integer(out long gotId) || !body.Integer(out long status) || !body.Integer(out _)) return false;
            id = (int)gotId;
            error = (int)status;
            if (!body.Read(0x30, out var list) || !body.Empty) return false;
            while (!list.Empty)
            {
                if (!list.Read(0x30, out var binding) || !binding.Read(0x06, out var oidBytes) || !DecodeOid(oidBytes, out var oid)) return false;
                if (binding.Empty) return false;
                byte tag = binding.Peek();
                if (!binding.Read(tag, out var value) || !binding.Empty) return false;
                bindings.Add(new Binding(oid, tag, bytes.Skip(value.Position).Take(value.End - value.Position).ToArray()));
            }
            return true;
        }

        private sealed class Reader(byte[] bytes, int start, int length)
        {
            internal int Position = start;
            internal readonly int End = start + length;
            internal bool Empty => Position == End;
            internal byte Peek() => bytes[Position];
            internal byte Byte() => bytes[Position++];

            internal bool Read(byte tag, out Reader value)
            {
                value = null!;
                if (End - Position < 2 || bytes[Position] != tag) return false;
                Position++;
                int first = bytes[Position++];
                long size = first;
                if ((first & 0x80) != 0)
                {
                    int count = first & 0x7f;
                    if (count == 0 || count > 4 || count > End - Position) return false;
                    size = 0;
                    for (int i = 0; i < count; i++) size = (size << 8) | bytes[Position++];
                }
                if (size > End - Position) return false;
                value = new Reader(bytes, Position, (int)size);
                Position += (int)size;
                return true;
            }

            internal bool Integer(out long result)
            {
                result = 0;
                if (!Read(0x02, out var value)) return false;
                int count = value.End - value.Position;
                if (count < 1 || count > 8) return false;
                result = (bytes[value.Position] & 0x80) == 0 ? 0 : -1;
                while (!value.Empty) result = (result << 8) | value.Byte();
                return true;
            }
        }
    }
}
