using System;
using System.Collections.Generic;

namespace MNO.Multiplayer
{
    public static class ProtocolInfo
    {
        /// <summary>Raised on every change to a message layout. Two builds with
        /// different numbers refuse each other in the first message.</summary>
        public const ushort Version = 1;

        /// <summary>First four bytes of every packet: "MNOM". Anything else on the
        /// port is dropped unread.</summary>
        public const uint Magic = 0x4D4F4E4D;

        /// <summary>No single packet is larger than this, so none is split on the
        /// way by a network with a small packet size.</summary>
        public const int MaxPacket = 1000;
    }

    public enum MessageKind : byte
    {
        Hello = 1,
        Welcome = 2,
        Refuse = 3,
        Chunk = 4,
        Snapshot = 5,
        Order = 6,
        ClockRequest = 7,
        ClockState = 8,
        Bye = 9,
        Ready = 10,
    }

    public interface IMessage
    {
        MessageKind Kind { get; }
        void Write(WireWriter w);
    }

    /// <summary>Guest to host, first message.</summary>
    public sealed class Hello : IMessage
    {
        public ushort Protocol = ProtocolInfo.Version;
        public string GameBuild = "";
        public ulong ManifestDigest;
        public string PlayerName = "";
        /// <summary>The team the player asks for; the host decides.</summary>
        public byte WantedTeam;

        public MessageKind Kind => MessageKind.Hello;

        public void Write(WireWriter w) { w.U16(Protocol); w.Str(GameBuild); w.U64(ManifestDigest); w.Str(PlayerName); w.U8(WantedTeam); }

        public static Hello Read(WireReader r)
        {
            return new Hello { Protocol = r.U16(), GameBuild = r.Str(64), ManifestDigest = r.U64(), PlayerName = r.Str(96), WantedTeam = r.U8() };
        }
    }

    /// <summary>Host to guest: you are in, this is your seat and your team.
    ///
    /// Team is in the protocol from the first version so that versus needs no new
    /// handshake. The rule that makes versus possible later is already kept: the
    /// host sends each guest its own snapshots and decides what goes in them, so a
    /// guest on another team can be sent only what its side has detected, and a
    /// guest's order is checked against its seat before the host carries it out.</summary>
    public sealed class Welcome : IMessage
    {
        public byte Seat;
        public byte Team;
        public string HostName = "";

        public MessageKind Kind => MessageKind.Welcome;
        public void Write(WireWriter w) { w.U8(Seat); w.U8(Team); w.Str(HostName); }
        public static Welcome Read(WireReader r) { return new Welcome { Seat = r.U8(), Team = r.U8(), HostName = r.Str(96) }; }
    }

    public enum RefuseReason : byte
    {
        Protocol = 1,
        GameBuild = 2,
        /// <summary>Mods or settings differ. The host's manifest follows as a
        /// chunked transfer of kind <see cref="TransferKind.Manifest"/> so the guest
        /// can list the differences by name.</summary>
        Manifest = 3,
        Full = 4,
        NotHosting = 5,
    }

    public sealed class Refuse : IMessage
    {
        public RefuseReason Reason;
        public string Detail = "";

        public MessageKind Kind => MessageKind.Refuse;
        public void Write(WireWriter w) { w.U8((byte)Reason); w.Str(Detail); }
        public static Refuse Read(WireReader r) { return new Refuse { Reason = (RefuseReason)r.U8(), Detail = r.Str(400) }; }
    }

    public enum TransferKind : byte
    {
        Manifest = 1,
        Save = 2,
        CampaignFile = 3,
    }

    /// <summary>One piece of a large item (the host's save, a manifest).</summary>
    public sealed class Chunk : IMessage
    {
        public const int MaxData = 900;

        public uint TransferId;
        public TransferKind Transfer;
        public uint Index;
        public uint Count;
        public uint TotalLength;
        /// <summary>CRC-32 of the whole item, the same in every chunk.</summary>
        public uint TotalCrc;
        public byte[] Data = new byte[0];

        public MessageKind Kind => MessageKind.Chunk;

        public void Write(WireWriter w)
        {
            w.U32(TransferId); w.U8((byte)Transfer); w.VarU32(Index); w.VarU32(Count);
            w.U32(TotalLength); w.U32(TotalCrc); w.Blob(Data);
        }

        public static Chunk Read(WireReader r)
        {
            return new Chunk
            {
                TransferId = r.U32(), Transfer = (TransferKind)r.U8(), Index = r.VarU32(), Count = r.VarU32(),
                TotalLength = r.U32(), TotalCrc = r.U32(), Data = r.Blob(MaxData),
            };
        }
    }

    [Flags]
    public enum UnitFlags : byte
    {
        None = 0,
        Destroyed = 1,
        Submerged = 2,
        Airborne = 4,
    }

    /// <summary>Where one unit is, as the host's game has it. 23 bytes on the wire.
    /// Position to about 1 cm, height to 10 cm, course to 0.0055 degrees.</summary>
    public struct UnitState
    {
        public int UnitId;
        public double Latitude;
        public double Longitude;
        /// <summary>Metres above the sea, negative below.</summary>
        public float Height;
        /// <summary>Degrees, 0 to 360.</summary>
        public float Course;
        /// <summary>Knots.</summary>
        public float Speed;
        public UnitFlags Flags;

        public const int WireSize = 4 + 4 + 4 + 4 + 2 + 2 + 1 + 2;

        public void Write(WireWriter w)
        {
            w.I32(UnitId);
            w.I32(Quantise.Degrees(Latitude));
            w.I32(Quantise.Degrees(Longitude));
            w.I32(Quantise.Height(Height));
            w.U16(Quantise.Course(Course));
            w.U16(Quantise.Speed(Speed));
            w.U8((byte)Flags);
            w.U16(0); // reserved: pitch/roll for aircraft, stage 4
        }

        public static UnitState Read(WireReader r)
        {
            var s = new UnitState();
            s.UnitId = r.I32();
            s.Latitude = Quantise.DegreesBack(r.I32());
            s.Longitude = Quantise.DegreesBack(r.I32());
            s.Height = Quantise.HeightBack(r.I32());
            s.Course = Quantise.CourseBack(r.U16());
            s.Speed = Quantise.SpeedBack(r.U16());
            s.Flags = (UnitFlags)r.U8();
            r.U16();
            return s;
        }
    }

    public static class Quantise
    {
        public static int Degrees(double d)
        {
            if (double.IsNaN(d)) d = 0;
            if (d > 180) d = 180; else if (d < -180) d = -180;
            return (int)Math.Round(d * 1e7);
        }
        public static double DegreesBack(int q) { return q / 1e7; }

        public static int Height(float m)
        {
            if (float.IsNaN(m)) m = 0;
            double v = Math.Round(m * 10.0);
            if (v > int.MaxValue) v = int.MaxValue; else if (v < int.MinValue) v = int.MinValue;
            return (int)v;
        }
        public static float HeightBack(int q) { return q / 10f; }

        public static ushort Course(float deg)
        {
            if (float.IsNaN(deg) || float.IsInfinity(deg)) deg = 0;
            double d = deg % 360.0;
            if (d < 0) d += 360.0;
            return (ushort)((long)Math.Round(d * 65536.0 / 360.0) & 0xFFFF);
        }
        public static float CourseBack(ushort q) { return (float)(q * 360.0 / 65536.0); }

        /// <summary>0 to 6553.5 knots in tenths: enough for a hypersonic missile.</summary>
        public static ushort Speed(float kn)
        {
            if (float.IsNaN(kn) || kn < 0) kn = 0;
            double v = Math.Round(kn * 10.0);
            return (ushort)(v > 65535 ? 65535 : v);
        }
        public static float SpeedBack(ushort q) { return q / 10f; }
    }

    /// <summary>Host to guests: a batch of unit states at one moment of the battle.
    /// A battle with many units is sent as several snapshots with the same tick.</summary>
    public sealed class Snapshot : IMessage
    {
        /// <summary>Most states that fit one packet with the header.</summary>
        public const int MaxUnits = (ProtocolInfo.MaxPacket - 40) / UnitState.WireSize;

        public uint Tick;
        /// <summary>Battle time in seconds since the mission started.</summary>
        public double GameSeconds;
        public readonly List<UnitState> Units = new List<UnitState>();

        public MessageKind Kind => MessageKind.Snapshot;

        public void Write(WireWriter w)
        {
            if (Units.Count > MaxUnits) throw new InvalidOperationException("too many units for one snapshot");
            w.U32(Tick); w.I64(BitConverter.DoubleToInt64Bits(GameSeconds)); w.U8((byte)Units.Count);
            for (int i = 0; i < Units.Count; i++) Units[i].Write(w);
        }

        public static Snapshot Read(WireReader r)
        {
            var s = new Snapshot { Tick = r.U32(), GameSeconds = BitConverter.Int64BitsToDouble(r.I64()) };
            if (double.IsNaN(s.GameSeconds) || double.IsInfinity(s.GameSeconds)) throw new WireException("bad time");
            int n = r.U8();
            if (n > MaxUnits) throw new WireException("too many units");
            for (int i = 0; i < n; i++) s.Units.Add(UnitState.Read(r));
            return s;
        }
    }

    public enum OrderKind : byte
    {
        SetCourse = 1,
        SetSpeed = 2,
        SetDepthOrHeight = 3,
        AddWaypoint = 4,
        ClearWaypoints = 5,
        SensorOnOff = 6,
        WeaponsStatus = 7,
        Engage = 8,
        CeaseFire = 9,
    }

    /// <summary>Guest to host: what the player asked a unit to do. The host checks
    /// that the seat may order that unit, then carries it out with the game's own
    /// calls, so every mod's changes to that order apply once, on the host.</summary>
    public sealed class Order : IMessage
    {
        public uint Sequence;
        public int UnitId;
        public OrderKind What;
        public int TargetId;
        public double A;
        public double B;
        public int N;

        public MessageKind Kind => MessageKind.Order;

        public void Write(WireWriter w)
        {
            w.U32(Sequence); w.I32(UnitId); w.U8((byte)What); w.I32(TargetId);
            w.I64(BitConverter.DoubleToInt64Bits(A)); w.I64(BitConverter.DoubleToInt64Bits(B)); w.I32(N);
        }

        public static Order Read(WireReader r)
        {
            var o = new Order
            {
                Sequence = r.U32(), UnitId = r.I32(), What = (OrderKind)r.U8(), TargetId = r.I32(),
                A = BitConverter.Int64BitsToDouble(r.I64()), B = BitConverter.Int64BitsToDouble(r.I64()), N = r.I32(),
            };
            if (double.IsNaN(o.A) || double.IsInfinity(o.A) || double.IsNaN(o.B) || double.IsInfinity(o.B))
                throw new WireException("bad number in order");
            return o;
        }
    }

    /// <summary>A player's wish for the battle's speed.</summary>
    public sealed class ClockRequest : IMessage
    {
        public bool Pause;
        /// <summary>Time compression wanted, 1 = real time.</summary>
        public ushort Speed = 1;

        public MessageKind Kind => MessageKind.ClockRequest;
        public void Write(WireWriter w) { w.Bool(Pause); w.U16(Speed); }
        public static ClockRequest Read(WireReader r) { return new ClockRequest { Pause = r.Bool(), Speed = r.U16() }; }
    }

    /// <summary>Host to guests: the speed the battle now runs at, and whose wish set it.</summary>
    public sealed class ClockState : IMessage
    {
        public bool Paused;
        public ushort Speed = 1;
        public byte DecidedBySeat;

        public MessageKind Kind => MessageKind.ClockState;
        public void Write(WireWriter w) { w.Bool(Paused); w.U16(Speed); w.U8(DecidedBySeat); }
        public static ClockState Read(WireReader r) { return new ClockState { Paused = r.Bool(), Speed = r.U16(), DecidedBySeat = r.U8() }; }
    }

    public sealed class Bye : IMessage
    {
        public string Reason = "";
        public MessageKind Kind => MessageKind.Bye;
        public void Write(WireWriter w) { w.Str(Reason); }
        public static Bye Read(WireReader r) { return new Bye { Reason = r.Str(200) }; }
    }

    /// <summary>The guest has loaded the host's battle and is looking at it.</summary>
    public sealed class Ready : IMessage
    {
        public MessageKind Kind => MessageKind.Ready;
        public void Write(WireWriter w) { }
        public static Ready Read(WireReader r) { return new Ready(); }
    }

    /// <summary>Turns messages into bytes and back: one kind byte, then the body.</summary>
    public static class MessageCodec
    {
        public static byte[] Encode(IMessage m)
        {
            var w = new WireWriter(128);
            w.U8((byte)m.Kind);
            m.Write(w);
            return w.ToArray();
        }

        /// <summary>Reads one message. Throws <see cref="WireException"/> and nothing
        /// else on bad input.</summary>
        public static IMessage Decode(byte[] data)
        {
            var r = new WireReader(data);
            var kind = (MessageKind)r.U8();
            IMessage m;
            switch (kind)
            {
                case MessageKind.Hello: m = Hello.Read(r); break;
                case MessageKind.Welcome: m = Welcome.Read(r); break;
                case MessageKind.Refuse: m = Refuse.Read(r); break;
                case MessageKind.Chunk: m = Chunk.Read(r); break;
                case MessageKind.Snapshot: m = Snapshot.Read(r); break;
                case MessageKind.Order: m = Order.Read(r); break;
                case MessageKind.ClockRequest: m = ClockRequest.Read(r); break;
                case MessageKind.ClockState: m = ClockState.Read(r); break;
                case MessageKind.Bye: m = Bye.Read(r); break;
                case MessageKind.Ready: m = Ready.Read(r); break;
                default: throw new WireException("unknown message kind " + (byte)kind);
            }
            r.ExpectEnd();
            return m;
        }
    }
}
