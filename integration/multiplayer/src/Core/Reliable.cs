using System;
using System.Collections.Generic;

namespace MNO.Multiplayer
{
    /// <summary>
    /// One side of a link to one other player, with no socket in it: bytes in, bytes
    /// out, time passed in by the caller. That makes loss, reordering and duplicates
    /// testable without a network.
    ///
    /// Two kinds of message share the link. Reliable ones (handshake, save chunks,
    /// orders, clock) arrive once, in the order sent, however many packets are lost.
    /// Unreliable ones (snapshots) are sent once and may be lost, because a newer one
    /// is already on its way.
    ///
    /// Packet: magic u32, flags u8, sequence u32, ack u32, payload.
    /// "ack" is the next reliable sequence this side is waiting for.
    /// </summary>
    public sealed class ReliableEndpoint
    {
        private const byte FlagReliable = 1;
        private const byte FlagAckOnly = 2;
        public const int HeaderSize = 13;
        public const int MaxPayload = ProtocolInfo.MaxPacket - HeaderSize;

        private sealed class Pending { public uint Seq; public byte[] Payload; public double SentAt; public int Sends; }

        private readonly Queue<byte[]> _unsentReliable = new Queue<byte[]>();
        private readonly List<Pending> _inFlight = new List<Pending>();
        private readonly Queue<byte[]> _unreliableOut = new Queue<byte[]>();
        private readonly SortedDictionary<uint, byte[]> _early = new SortedDictionary<uint, byte[]>();
        private readonly Queue<byte[]> _delivered = new Queue<byte[]>();
        private uint _nextSendSeq;
        private uint _nextExpected;
        private bool _ackOwed;

        /// <summary>Reliable packets allowed in flight at once.</summary>
        public int Window = 64;
        /// <summary>Seconds before an unacknowledged packet is sent again.</summary>
        public double ResendAfter = 0.2;
        /// <summary>Out-of-order packets held while an earlier one is missing.</summary>
        public int MaxEarly = 256;

        public double LastHeardAt { get; private set; } = double.NegativeInfinity;
        public int Resends { get; private set; }
        public int Dropped { get; private set; }

        /// <summary>Reliable messages not yet acknowledged by the other side.</summary>
        public int Backlog => _unsentReliable.Count + _inFlight.Count;

        public void Send(byte[] payload, bool reliable)
        {
            if (payload == null) throw new ArgumentNullException(nameof(payload));
            if (payload.Length > MaxPayload) throw new ArgumentException("message larger than one packet");
            if (reliable) _unsentReliable.Enqueue(payload); else _unreliableOut.Enqueue(payload);
        }

        public void Send(IMessage m, bool reliable) { Send(MessageCodec.Encode(m), reliable); }

        /// <summary>Packets to put on the wire now.</summary>
        public List<byte[]> Poll(double now)
        {
            var outp = new List<byte[]>();
            for (int i = 0; i < _inFlight.Count; i++)
            {
                var p = _inFlight[i];
                // Back off on repeated loss, up to 8 times the base wait.
                double wait = ResendAfter * Math.Min(8, 1 << Math.Min(p.Sends - 1, 3));
                if (now - p.SentAt >= wait)
                {
                    p.SentAt = now; p.Sends++; Resends++;
                    outp.Add(Packet(FlagReliable, p.Seq, p.Payload));
                }
            }
            while (_inFlight.Count < Window && _unsentReliable.Count > 0)
            {
                var p = new Pending { Seq = _nextSendSeq++, Payload = _unsentReliable.Dequeue(), SentAt = now, Sends = 1 };
                _inFlight.Add(p);
                outp.Add(Packet(FlagReliable, p.Seq, p.Payload));
            }
            while (_unreliableOut.Count > 0) outp.Add(Packet(0, 0, _unreliableOut.Dequeue()));
            if (_ackOwed && outp.Count == 0) outp.Add(Packet(FlagAckOnly, 0, null));
            _ackOwed = false;
            return outp;
        }

        private byte[] Packet(byte flags, uint seq, byte[] payload)
        {
            var w = new WireWriter(HeaderSize + (payload == null ? 0 : payload.Length));
            w.U32(ProtocolInfo.Magic); w.U8(flags); w.U32(seq); w.U32(_nextExpected);
            if (payload != null) w.Bytes(payload, 0, payload.Length);
            return w.ToArray();
        }

        /// <summary>Takes one packet from the wire. Anything malformed is counted and
        /// dropped; this never throws on network input.</summary>
        public void Receive(byte[] packet, int length, double now)
        {
            if (packet == null || length < HeaderSize || length > ProtocolInfo.MaxPacket || length > packet.Length) { Dropped++; return; }
            var r = new WireReader(packet, 0, length);
            if (r.U32() != ProtocolInfo.Magic) { Dropped++; return; }
            byte flags = r.U8();
            if ((flags & ~(FlagReliable | FlagAckOnly)) != 0) { Dropped++; return; }
            uint seq = r.U32();
            uint ack = r.U32();
            LastHeardAt = now;

            // Everything before "ack" has arrived on the other side. An ack beyond
            // what was ever sent is a forgery or a stale link: ignore it.
            if (ack <= _nextSendSeq)
                _inFlight.RemoveAll(p => p.Seq < ack);

            if ((flags & FlagAckOnly) != 0) return;

            int n = length - HeaderSize;
            var payload = new byte[n];
            Buffer.BlockCopy(packet, HeaderSize, payload, 0, n);

            if ((flags & FlagReliable) == 0) { _delivered.Enqueue(payload); return; }

            _ackOwed = true;
            if (seq < _nextExpected) return;               // seen already
            if (seq > _nextExpected)
            {
                if (seq - _nextExpected > (uint)MaxEarly) { Dropped++; return; }
                if (!_early.ContainsKey(seq)) _early[seq] = payload;
                return;
            }
            _delivered.Enqueue(payload);
            _nextExpected++;
            byte[] next;
            while (_early.TryGetValue(_nextExpected, out next))
            {
                _early.Remove(_nextExpected);
                _delivered.Enqueue(next);
                _nextExpected++;
            }
        }

        /// <summary>Next message that arrived, or null.</summary>
        public byte[] NextDelivered() { return _delivered.Count > 0 ? _delivered.Dequeue() : null; }
    }
}
