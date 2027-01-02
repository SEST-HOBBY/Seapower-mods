using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using MNO.Multiplayer;

internal static class Tests
{
    private static int _checks, _failed;
    private static string _test = "";

    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) { _failed++; Console.WriteLine("FAIL " + _test + ": " + what); }
    }

    private static void Near(double a, double b, double tol, string what) { Check(Math.Abs(a - b) <= tol, what + " (" + a + " vs " + b + ")"); }

    private static bool Throws<T>(Action a) where T : Exception
    {
        try { a(); } catch (T) { return true; } catch (Exception) { return false; }
        return false;
    }

    private static int Main()
    {
        var tests = new (string, Action)[]
        {
            ("wire round trip", WireRoundTrip),
            ("messages round trip", MessagesRoundTrip),
            ("bad input never crashes the decoder", DecoderFuzz),
            ("manifest digest", ManifestDigest),
            ("manifest differences", ManifestDifferences),
            ("manifest of 215 mods, one moved", ManifestOneMoved),
            ("chunks", Chunks),
            ("chunks refuse forged and damaged data", ChunksHostile),
            ("quantising", Quantising),
            ("snapshot fits one packet", SnapshotSize),
            ("snapshot buffer", SnapshotBuffering),
            ("shared clock", Clock),
            ("playback clock", Playback),
            ("seats and teams", Seats),
            ("reliable link over a bad network", ReliableOverLoss),
            ("reliable link ignores forgeries", ReliableHostile),
            ("udp: mismatch is refused with the differences by name", UdpRefusal),
            ("udp: join, receive the save, follow ships, give an order", UdpSession),
            ("session: a guest joins a running battle and follows it", SessionJoin),
            ("session: a guest with another mod version is told which", SessionRefused),
            ("session: strangers, wrong builds and silence", SessionEdges),
        };
        foreach (var t in tests)
        {
            _test = t.Item1;
            int before = _failed;
            try { t.Item2(); } catch (Exception e) { _failed++; Console.WriteLine("FAIL " + _test + ": threw " + e); }
            Console.WriteLine((before == _failed ? "ok   " : "FAIL ") + _test);
        }
        Console.WriteLine(_checks + " checks, " + _failed + " failed, " + tests.Length + " tests");
        return _failed == 0 ? 0 : 1;
    }

    private static void WireRoundTrip()
    {
        var w = new WireWriter();
        w.U8(200); w.Bool(true); w.U16(65535); w.I16(-2); w.U32(4000000000); w.I32(-5); w.U64(ulong.MaxValue); w.I64(long.MinValue);
        w.VarU32(0); w.VarU32(127); w.VarU32(128); w.VarU32(uint.MaxValue); w.Str("Ελλάς 海军 ø"); w.Str(null); w.Blob(new byte[] { 1, 2, 3 });
        var r = new WireReader(w.ToArray());
        Check(r.U8() == 200 && r.Bool() && r.U16() == 65535 && r.I16() == -2 && r.U32() == 4000000000 && r.I32() == -5, "small numbers");
        Check(r.U64() == ulong.MaxValue && r.I64() == long.MinValue, "large numbers");
        Check(r.VarU32() == 0 && r.VarU32() == 127 && r.VarU32() == 128 && r.VarU32() == uint.MaxValue, "variable numbers");
        Check(r.Str(64) == "Ελλάς 海军 ø" && r.Str(64) == "", "text");
        Check(r.Blob(8).SequenceEqual(new byte[] { 1, 2, 3 }), "bytes");
        r.ExpectEnd();
        Check(Throws<WireException>(() => new WireReader(new byte[] { 1 }).U32()), "short read is refused");
        Check(Throws<WireException>(() => new WireReader(new byte[] { 200, 1, 65 }).Str(10)), "over-long field is refused");
        Check(Throws<WireException>(() => new WireReader(new byte[] { 2, 0xC3, 0x28 }).Str(10)), "bad UTF-8 is refused");
        Check(Throws<WireException>(() => new WireReader(new byte[] { 255, 255, 255, 255, 255 }).VarU32()), "over-large number is refused");
        Check(StableHash.Crc32(System.Text.Encoding.ASCII.GetBytes("123456789")) == 0xCBF43926, "CRC-32 known answer");
        Check(StableHash.Fnv64(System.Text.Encoding.ASCII.GetBytes("a")) == 0xaf63dc4c8601ec8cUL, "FNV-1a known answer");
    }

    private static void MessagesRoundTrip()
    {
        var hello = (Hello)MessageCodec.Decode(MessageCodec.Encode(new Hello { GameBuild = "0.9.3-261216b", ManifestDigest = 0x1122334455667788, PlayerName = "Roly" }));
        Check(hello.Protocol == ProtocolInfo.Version && hello.GameBuild == "0.9.3-261216b" && hello.ManifestDigest == 0x1122334455667788 && hello.PlayerName == "Roly", "hello");
        var order = (Order)MessageCodec.Decode(MessageCodec.Encode(new Order { Sequence = 7, UnitId = 1234, What = OrderKind.AddWaypoint, TargetId = -1, A = -33.86, B = 151.2, N = 2 }));
        Check(order.Sequence == 7 && order.UnitId == 1234 && order.What == OrderKind.AddWaypoint && order.A == -33.86 && order.B == 151.2 && order.N == 2, "order");
        var cs = (ClockState)MessageCodec.Decode(MessageCodec.Encode(new ClockState { Paused = true, Speed = 30, DecidedBySeat = 3 }));
        Check(cs.Paused && cs.Speed == 30 && cs.DecidedBySeat == 3, "clock state");
        var refuse = (Refuse)MessageCodec.Decode(MessageCodec.Encode(new Refuse { Reason = RefuseReason.Manifest, Detail = "3 differences" }));
        Check(refuse.Reason == RefuseReason.Manifest && refuse.Detail == "3 differences", "refuse");
        var nan = MessageCodec.Encode(new Order { A = double.NaN });
        Check(Throws<WireException>(() => MessageCodec.Decode(nan)), "an order with a non-number is refused");
        var extra = MessageCodec.Encode(new Bye { Reason = "x" }).Concat(new byte[] { 0 }).ToArray();
        Check(Throws<WireException>(() => MessageCodec.Decode(extra)), "trailing bytes are refused");
    }

    private static void DecoderFuzz()
    {
        var rng = new Random(20261231);
        var valid = new List<byte[]>
        {
            MessageCodec.Encode(new Hello { GameBuild = "0.9.3", PlayerName = "p" }),
            MessageCodec.Encode(MakeSnapshot(1, 10.0, 20)),
            MessageCodec.Encode(Chunker.Split(1, TransferKind.Save, new byte[2000])[1]),
            MessageCodec.Encode(new Order { UnitId = 5, What = OrderKind.Engage }),
        };
        int other = 0;
        for (int i = 0; i < 200000; i++)
        {
            byte[] data;
            if (i % 2 == 0) { data = new byte[rng.Next(0, 80)]; rng.NextBytes(data); if (data.Length > 0) data[0] = (byte)rng.Next(0, 11); }
            else
            {
                data = (byte[])valid[rng.Next(valid.Count)].Clone();
                int flips = rng.Next(1, 4);
                for (int k = 0; k < flips; k++) data[rng.Next(data.Length)] = (byte)rng.Next(256);
                if (rng.Next(4) == 0) Array.Resize(ref data, rng.Next(data.Length + 1));
            }
            try { MessageCodec.Decode(data); }
            catch (WireException) { }
            catch (Exception) { other++; }
        }
        Check(other == 0, other + " inputs raised something other than a refusal");
    }

    private static SessionManifest Manifest(int mods, int seed = 1)
    {
        var m = new SessionManifest { GameBuild = "0.9.3-261216b" };
        for (int i = 0; i < mods; i++) m.Mods.Add(new ModEntry((3800000000L + i * 7919L).ToString(), "upd-" + (1790000000 + i * seed), i));
        m.Settings["Runtime"] = "1.31.0";
        m.Settings["ClockCatchUp"] = "1";
        m.Settings["NetworkGuidance"] = "1";
        return m;
    }

    private static void ManifestDigest()
    {
        var a = Manifest(215);
        var b = new SessionManifest { GameBuild = a.GameBuild };
        foreach (var m in a.Mods.AsEnumerable().Reverse()) b.Mods.Add(new ModEntry(m.Id.ToUpperInvariant(), m.Version, m.Order));
        foreach (var kv in a.Settings.Reverse()) b.Settings[kv.Key] = kv.Value;
        Check(a.Digest() == b.Digest(), "same facts built in another order give the same digest");
        Check(a.Digest() == SessionManifest.FromBytes(a.ToBytes()).Digest(), "digest survives the wire");

        var c = Manifest(215); c.Mods[100].Version = "upd-1"; Check(a.Digest() != c.Digest(), "a mod's version changes the digest");
        c = Manifest(215); c.Mods.RemoveAt(214); Check(a.Digest() != c.Digest(), "a missing mod changes the digest");
        c = Manifest(215); c.Mods[3].Order = 4; c.Mods[4].Order = 3; Check(a.Digest() != c.Digest(), "load order changes the digest");
        c = Manifest(215); c.Settings["ClockCatchUp"] = "0"; Check(a.Digest() != c.Digest(), "a battle setting changes the digest");
        c = Manifest(215); c.GameBuild = "0.9.3-261116"; Check(a.Digest() != c.Digest(), "the game build changes the digest");

        var x = new SessionManifest(); x.Mods.Add(new ModEntry("a\tb", "c", 0));
        var y = new SessionManifest(); y.Mods.Add(new ModEntry("a", "b\tc", 0));
        Check(x.Digest() != y.Digest(), "a tab in a name cannot imitate another field");
        Check(Throws<WireException>(() => SessionManifest.FromBytes(new byte[] { 1, 0, 1, 0, 255, 255, 255, 255, 15 })), "a forged mod count is refused");
    }

    private static void ManifestDifferences()
    {
        var host = Manifest(10);
        Check(SessionManifest.Compare(host, Manifest(10)).Count == 0, "equal manifests have no differences");

        var guest = Manifest(10);
        guest.GameBuild = "0.9.3-261116";
        guest.Mods[2].Version = "old";
        guest.Mods.RemoveAt(5);
        guest.Mods.Add(new ModEntry("extra-mod", "1", 99));
        guest.Settings["ClockCatchUp"] = "0";
        guest.Settings.Remove("NetworkGuidance");
        var d = SessionManifest.Compare(host, guest);
        Check(d.Count == 6, "six differences found, got " + d.Count + ": " + string.Join(" | ", d));
        Check(d.Any(x => x.Kind == DifferenceKind.GameBuild && x.Guest == "0.9.3-261116"), "game build named");
        Check(d.Any(x => x.Kind == DifferenceKind.ModVersion && x.Subject == host.Mods[2].Id && x.Guest == "old"), "version difference named");
        Check(d.Any(x => x.Kind == DifferenceKind.ModMissingHere && x.Subject == host.Mods[5].Id), "mod the guest lacks named");
        Check(d.Any(x => x.Kind == DifferenceKind.ModMissingThere && x.Subject == "extra-mod"), "mod the host lacks named");
        Check(d.Any(x => x.Kind == DifferenceKind.Setting && x.Subject == "ClockCatchUp"), "setting named");
        Check(d.Any(x => x.Kind == DifferenceKind.Setting && x.Subject == "NetworkGuidance" && x.Guest == "(not set)"), "unset setting named");
        Check(d.All(x => x.ToString().Length > 10), "every difference reads as a sentence");
    }

    private static void ManifestOneMoved()
    {
        var host = Manifest(215);
        var guest = Manifest(215);
        // The guest loads mod 10 at place 200 instead.
        foreach (var m in guest.Mods) { if (m.Order == 10) m.Order = 200; else if (m.Order > 10 && m.Order <= 200) m.Order--; }
        var d = SessionManifest.Compare(host, guest);
        Check(d.Count == 1 && d[0].Kind == DifferenceKind.ModOrder && d[0].Subject == host.Mods[10].Id, "one moved mod is one line, got " + d.Count);
        Check(d.Count == 1 && d[0].Host == "11" && d[0].Guest == "201", "places are given as the player counts them");

        // A missing mod does not mark the mods after it as out of order.
        guest = Manifest(215); guest.Mods.RemoveAt(0);
        d = SessionManifest.Compare(host, guest);
        Check(d.Count == 1 && d[0].Kind == DifferenceKind.ModMissingHere, "one missing mod is one line, got " + d.Count);
    }

    private static void Chunks()
    {
        var rng = new Random(7);
        var save = new byte[8 * 1024 * 1024 + 123];
        rng.NextBytes(save);
        var chunks = Chunker.Split(42, TransferKind.Save, save);
        Check(chunks.All(c => MessageCodec.Encode(c).Length + ReliableEndpoint.HeaderSize <= ProtocolInfo.MaxPacket), "every chunk fits one packet");
        var order = Enumerable.Range(0, chunks.Count).OrderBy(_ => rng.Next()).ToList();
        var asm = new ChunkAssembler();
        int dups = 0; ChunkResult last = ChunkResult.Accepted;
        foreach (int i in order)
        {
            var c = (Chunk)MessageCodec.Decode(MessageCodec.Encode(chunks[i]));
            last = asm.Add(c);
            if (!asm.IsComplete && rng.Next(10) == 0) { if (asm.Add(c) == ChunkResult.Duplicate) dups++; }
        }
        Check(last == ChunkResult.Complete && asm.IsComplete, "8 MB save completes from shuffled chunks");
        Check(asm.Item != null && asm.Item.SequenceEqual(save), "the save is byte for byte the same");
        Check(dups > 0, "repeated chunks are recognised");
        Check(asm.Add(chunks[0]) == ChunkResult.Duplicate, "a late repeat after completion is harmless");

        var empty = Chunker.Split(1, TransferKind.Manifest, new byte[0]);
        var a2 = new ChunkAssembler();
        Check(empty.Count == 1 && a2.Add(empty[0]) == ChunkResult.Complete && a2.Item.Length == 0, "an empty item transfers");
        var exact = new byte[Chunk.MaxData * 3]; rng.NextBytes(exact);
        var a3 = new ChunkAssembler(); ChunkResult r3 = ChunkResult.Accepted;
        foreach (var c in Chunker.Split(2, TransferKind.Save, exact)) r3 = a3.Add(c);
        Check(r3 == ChunkResult.Complete && a3.Item.SequenceEqual(exact), "an item of exactly three chunks transfers");
    }

    private static void ChunksHostile()
    {
        var item = new byte[5000]; new Random(3).NextBytes(item);
        var chunks = Chunker.Split(9, TransferKind.Save, item);

        var asm = new ChunkAssembler();
        chunks[2].Data[10] ^= 0xFF;
        ChunkResult last = ChunkResult.Accepted;
        foreach (var c in chunks) last = asm.Add(c);
        Check(last == ChunkResult.Rejected && !asm.IsComplete && asm.Item == null, "a damaged save is refused, not loaded");
        chunks[2].Data[10] ^= 0xFF;

        asm = new ChunkAssembler(1024 * 1024);
        Check(asm.Add(new Chunk { TransferId = 1, Count = 100000, TotalLength = 90000000, Data = new byte[900] }) == ChunkResult.Rejected, "a transfer over the size limit is refused");
        asm = new ChunkAssembler();
        Check(asm.Add(new Chunk { TransferId = 1, Count = 5, TotalLength = 100, Data = new byte[100] }) == ChunkResult.Rejected, "a chunk count that does not fit the length is refused");
        asm = new ChunkAssembler();
        asm.Add(chunks[0]);
        Check(asm.Add(new Chunk { TransferId = 9, Transfer = TransferKind.Save, Index = 77, Count = chunks[0].Count, TotalLength = 5000, TotalCrc = chunks[0].TotalCrc, Data = new byte[900] }) == ChunkResult.Rejected, "a chunk index past the end is refused");
        asm = new ChunkAssembler();
        asm.Add(chunks[0]);
        var other = Chunker.Split(10, TransferKind.Save, item)[1];
        Check(asm.Add(other) == ChunkResult.Rejected && asm.Received == 1, "a chunk of another transfer does not mix in");
    }

    private static void Quantising()
    {
        var rng = new Random(11);
        double worstDeg = 0, worstCourse = 0;
        for (int i = 0; i < 100000; i++)
        {
            double lat = rng.NextDouble() * 180 - 90;
            worstDeg = Math.Max(worstDeg, Math.Abs(Quantise.DegreesBack(Quantise.Degrees(lat)) - lat));
            float c = (float)(rng.NextDouble() * 360);
            worstCourse = Math.Max(worstCourse, Math.Abs(SnapshotBuffer.WrapDegrees(Quantise.CourseBack(Quantise.Course(c)) - c)));
        }
        Check(worstDeg <= 0.5e-7 + 1e-12, "position error at most 5e-8 degrees (about 6 mm)");
        Check(worstCourse <= 360.0 / 65536 / 2 + 1e-4, "course error at most 0.003 degrees");
        Check(Quantise.Course(360f) == 0 && Quantise.Course(-90f) == Quantise.Course(270f), "course wraps");
        Check(Quantise.Course(359.999f) == 0, "a course just under 360 rounds to north, not past the scale");
        Check(Quantise.SpeedBack(Quantise.Speed(31.4f)) == 31.4f && Quantise.Speed(-5) == 0 && Quantise.Speed(99999) == 65535, "speed clamps");
        Check(Quantise.Degrees(double.NaN) == 0 && Quantise.Height(float.NaN) == 0 && Quantise.Course(float.NaN) == 0 && Quantise.Course(float.PositiveInfinity) == 0, "non-numbers never reach the wire");
        Near(Quantise.HeightBack(Quantise.Height(-312.34f)), -312.3, 0.051, "depth to 10 cm");
    }

    private static Snapshot MakeSnapshot(uint tick, double t, int units)
    {
        var s = new Snapshot { Tick = tick, GameSeconds = t };
        for (int i = 0; i < units; i++)
            s.Units.Add(new UnitState { UnitId = 1000 + i, Latitude = -30 + i * 0.01, Longitude = 150 + t * 0.0001, Height = 0, Course = 90, Speed = 20, Flags = UnitFlags.None });
        return s;
    }

    private static void SnapshotSize()
    {
        var s = MakeSnapshot(1, 5, Snapshot.MaxUnits);
        var bytes = MessageCodec.Encode(s);
        Check(Snapshot.MaxUnits >= 40, "at least 40 units per packet, got " + Snapshot.MaxUnits);
        Check(bytes.Length + ReliableEndpoint.HeaderSize <= ProtocolInfo.MaxPacket, "a full snapshot fits one packet: " + bytes.Length + " bytes");
        var back = (Snapshot)MessageCodec.Decode(bytes);
        Check(back.Units.Count == Snapshot.MaxUnits && back.Tick == 1 && back.GameSeconds == 5, "full snapshot round trip");
        Near(back.Units[3].Latitude, s.Units[3].Latitude, 1e-7, "latitude survives");
        s.Units.Add(new UnitState());
        Check(Throws<InvalidOperationException>(() => MessageCodec.Encode(s)), "an over-full snapshot is refused at the sender");
    }

    private static void SnapshotBuffering()
    {
        var buf = new SnapshotBuffer { Delay = 0.25 };
        UnitState got;
        Check(!buf.TryGet(1, 0, out got), "an unknown unit gives nothing");

        buf.Add(10.0, new UnitState { UnitId = 1, Latitude = 10, Longitude = 20, Course = 350, Speed = 10, Height = -50 });
        buf.Add(11.0, new UnitState { UnitId = 1, Latitude = 10.2, Longitude = 20.4, Course = 10, Speed = 20, Height = -150 });
        Check(buf.TryGet(1, 10.5, out got), "known unit");
        Near(got.Latitude, 10.1, 1e-9, "latitude half way"); Near(got.Longitude, 20.2, 1e-9, "longitude half way");
        Near(got.Speed, 15, 1e-4, "speed half way"); Near(got.Height, -100, 1e-3, "depth half way");
        Near(got.Course, 0, 1e-3, "a turn from 350 to 10 passes through north, not south");
        Near(buf.RenderTime, 10.75, 1e-12, "render time trails the newest snapshot");

        buf.Add(10.5, new UnitState { UnitId = 1, Latitude = 10.05, Longitude = 20.2, Course = 0, Speed = 15 });
        buf.TryGet(1, 10.25, out got);
        Near(got.Latitude, 10.025, 1e-9, "a snapshot that arrives late is put in its place");

        buf.Add(20.0, new UnitState { UnitId = 2, Latitude = 0, Longitude = 179.9, Course = 90, Speed = 30 });
        buf.Add(21.0, new UnitState { UnitId = 2, Latitude = 0, Longitude = -179.9, Course = 90, Speed = 30 });
        buf.TryGet(2, 20.5, out got);
        Check(Math.Abs(Math.Abs(got.Longitude) - 180) < 1e-6, "crossing the date line goes the short way, got " + got.Longitude);

        buf.Add(30.0, new UnitState { UnitId = 3, Latitude = 0, Longitude = 0, Course = 0, Speed = 20 });
        buf.TryGet(3, 30.5, out got);
        Near(got.Latitude, 20 * 0.514444 * 0.5 / 111194.9266, 1e-9, "with no newer snapshot the ship carries on along its course");
        UnitState later; buf.TryGet(3, 99.0, out later);
        Near(later.Latitude, 20 * 0.514444 * 1.0 / 111194.9266, 1e-9, "but for no more than a second");

        buf.Add(40.0, new UnitState { UnitId = 4, Latitude = 5, Speed = 20, Flags = UnitFlags.Destroyed });
        buf.TryGet(4, 40.9, out got);
        Check(got.Latitude == 5, "a sunk ship does not carry on");

        var many = new SnapshotBuffer();
        for (int i = 0; i < 100; i++) many.Add(i, new UnitState { UnitId = 9, Latitude = i });
        many.TryGet(9, 0, out got);
        Check(got.Latitude == 84, "only the last 16 states are kept");
        many.Remove(9); Check(many.UnitCount == 0, "a removed unit is forgotten");
    }

    private static void Clock()
    {
        var c = new SharedClock();
        var s = c.Decide(); Check(!s.Paused && s.Speed == 1, "nobody asking means real time");
        c.Set(0, false, 30); c.Set(1, false, 5); c.Set(2, false, 60);
        s = c.Decide(); Check(!s.Paused && s.Speed == 5 && s.DecidedBySeat == 1, "the slowest wish wins");
        c.Set(2, true, 60);
        s = c.Decide(); Check(s.Paused && s.DecidedBySeat == 2 && s.Speed == 5, "anyone may pause");
        c.Remove(2); c.Remove(1);
        s = c.Decide(); Check(!s.Paused && s.Speed == 30, "a player who leaves no longer counts");
        c.Set(0, false, 9999); Check(c.Decide().Speed == c.MaxSpeed, "speed is capped");
        c.Set(0, false, 0); Check(c.Decide().Speed == 1, "speed is at least real time");
    }

    private static void Playback()
    {
        var c = new PlaybackClock();
        Check(!c.Started && c.Now(5, 0.25) == 0, "nothing to draw before the first snapshot");
        for (int i = 0; i <= 20; i++) c.Heard(100 + i * 0.1, 50 + i * 0.1);       // real time
        Near(c.Rate, 1, 1e-6, "real time is measured as 1");
        Near(c.Now(52.05, 0.25), 101.8, 1e-6, "between snapshots the clock runs on smoothly");
        Near(c.Now(60, 0.25), 102.75, 1e-6, "but for no more than a second when snapshots stop");
        for (int i = 1; i <= 20; i++) c.Heard(102 + i * 1.0, 52 + i * 0.1);       // 10x compression
        Near(c.Rate, 10, 1e-6, "time compression on the host is followed");
        Near(c.Now(54.05, 0.25), 122 + 0.5 - 2.5, 1e-6, "and the delay scales with it");
        c.Heard(121, 54.2); Near(c.Now(54.0, 0), 122, 1e-6, "a late snapshot does not turn the clock back");
        var p = new PlaybackClock();
        for (int i = 0; i <= 10; i++) p.Heard(300 + i * 0.1, 10 + i * 0.1);
        for (int i = 1; i <= 10; i++) p.Heard(301, 11 + i * 0.1);                 // paused host repeats its time
        Check(p.Rate == 0, "a paused host is drawn as paused");
        Near(p.Now(30, 0.25), 301, 1e-9, "and the battle stands still on the guest");
        for (int i = 1; i <= 10; i++) p.Heard(301 + i * 0.1, 40 + i * 0.1);
        Near(p.Rate, 1, 1e-6, "and runs again when the host does");
    }

    private static void Seats()
    {
        var t = new SeatTable();
        t.Seat(0, 1); t.Seat(1, 1); t.Seat(2, 2);
        t.UnitJoinsTeam(100, 1); t.UnitJoinsTeam(101, 1); t.UnitJoinsTeam(200, 2);
        Check(t.MayOrder(0, 100) && t.MayOrder(1, 100), "teammates may order an unassigned unit");
        Check(!t.MayOrder(2, 100) && !t.MayOrder(0, 200), "the other team may not");
        Check(!t.MayOrder(9, 100) && !t.MayOrder(0, 999), "an unknown seat or unit may not");
        Check(t.Assign(100, 1) && t.MayOrder(1, 100) && !t.MayOrder(0, 100), "an assigned unit takes orders from its player only");
        Check(!t.Assign(200, 0), "a unit cannot be given to a player of another team");
        t.LockUnitsToPlayers = false; Check(t.MayOrder(0, 100), "with locking off, any teammate may order it");
        t.LockUnitsToPlayers = true;
        t.Leave(1); Check(t.MayOrder(0, 100) && !t.MayOrder(1, 100), "a leaving player's units go back to the team");
        Check(t.SameTeam(0, 101) && !t.SameTeam(2, 101), "snapshots can tell own units from the other side's");
        t.UnitGone(101); Check(!t.MayOrder(0, 101), "a lost unit takes no orders");
        var w = (Welcome)MessageCodec.Decode(MessageCodec.Encode(new Welcome { Seat = 3, Team = 2, HostName = "h" }));
        Check(w.Seat == 3 && w.Team == 2 && w.HostName == "h", "seat and team travel in the welcome");
    }

    private sealed class BadNetwork
    {
        private readonly Random _rng;
        private readonly double _loss, _dup;
        private readonly List<(double due, byte[] packet, ReliableEndpoint to)> _air = new List<(double, byte[], ReliableEndpoint)>();
        public BadNetwork(int seed, double loss, double dup) { _rng = new Random(seed); _loss = loss; _dup = dup; }

        public void Carry(IEnumerable<byte[]> packets, ReliableEndpoint to, double now)
        {
            foreach (var p in packets)
            {
                if (_rng.NextDouble() < _loss) continue;
                _air.Add((now + 0.01 + _rng.NextDouble() * 0.08, p, to));       // 10 to 90 ms: reorders freely
                if (_rng.NextDouble() < _dup) _air.Add((now + 0.01 + _rng.NextDouble() * 0.08, p, to));
            }
        }

        public void Deliver(double now)
        {
            for (int i = _air.Count - 1; i >= 0; i--)
                if (_air[i].due <= now) { _air[i].to.Receive(_air[i].packet, _air[i].packet.Length, now); _air.RemoveAt(i); }
        }
    }

    private static void ReliableOverLoss()
    {
        var a = new ReliableEndpoint(); var b = new ReliableEndpoint();
        var net = new BadNetwork(5, 0.30, 0.10);
        const int n = 3000;
        for (int i = 0; i < n; i++) { var w = new WireWriter(); w.U32((uint)i); w.Bytes(new byte[200], 0, 200); a.Send(w.ToArray(), true); }
        for (int i = 0; i < 50; i++) { var w = new WireWriter(); w.U32(0xFFFF0000u + (uint)i); a.Send(w.ToArray(), false); }
        b.Send(new byte[] { 9 }, true);

        var got = new List<uint>(); int loose = 0; bool backOk = false;
        double now = 0;
        for (int step = 0; step < 200000 && (got.Count < n || a.Backlog > 0 || !backOk); step++)
        {
            now += 0.005;
            net.Carry(a.Poll(now), b, now);
            net.Carry(b.Poll(now), a, now);
            net.Deliver(now);
            byte[] m;
            while ((m = b.NextDelivered()) != null)
            {
                uint v = new WireReader(m).U32();
                if (v >= 0xFFFF0000u) loose++; else got.Add(v);
            }
            while ((m = a.NextDelivered()) != null) backOk = m.Length == 1 && m[0] == 9;
        }
        Check(got.Count == n, "all " + n + " reliable messages arrive with 30% loss, got " + got.Count);
        Check(got.Select((v, i) => v == (uint)i).All(x => x), "in the order sent, each once");
        Check(loose > 0 && loose <= 55, "unreliable messages may be lost but most arrive: " + loose + " of 50 (duplicates possible)");
        Check(a.Backlog == 0 && a.Resends > 0, "the sender knows everything arrived (resends: " + a.Resends + ")");
        Check(backOk, "the other direction works at the same time");
        Check(now < 120, "3,000 messages took " + now.ToString("0.0") + " s of link time");
    }

    private static void ReliableHostile()
    {
        var a = new ReliableEndpoint(); var b = new ReliableEndpoint();
        a.Send(new byte[] { 1 }, true); a.Send(new byte[] { 2 }, true);
        var packets = a.Poll(0);
        // A forged ack for packets never sent must not make the sender forget them.
        var w = new WireWriter(); w.U32(ProtocolInfo.Magic); w.U8(2); w.U32(0); w.U32(1000);
        var forged = w.ToArray(); a.Receive(forged, forged.Length, 0);
        Check(a.Backlog == 2, "a forged acknowledgement is ignored");
        a.Receive(new byte[] { 1, 2, 3 }, 3, 0); a.Receive(new byte[40], 40, 0); a.Receive(null, 0, 0); a.Receive(new byte[2000], 2000, 0);
        Check(a.Dropped == 4, "short, foreign, missing and over-long packets are dropped");
        // Far-future sequence numbers cannot fill memory.
        for (uint s = 100000; s < 100500; s++) { var p = new WireWriter(); p.U32(ProtocolInfo.Magic); p.U8(1); p.U32(s); p.U32(0); p.U8(7); var x = p.ToArray(); b.Receive(x, x.Length, 0); }
        Check(b.NextDelivered() == null && b.Dropped == 500, "packets far ahead of the sequence are not stored");
        b.Receive(packets[1], packets[1].Length, 0); b.Receive(packets[0], packets[0].Length, 0); b.Receive(packets[0], packets[0].Length, 0);
        var first = b.NextDelivered(); var second = b.NextDelivered();
        Check(first != null && second != null && first[0] == 1 && second[0] == 2 && b.NextDelivered() == null, "swapped and repeated packets still arrive once, in order");
    }

    private static List<Incoming> PumpBoth(UdpLink a, UdpLink b, ref double now, List<Incoming> otherSide)
    {
        now += 0.002;
        otherSide.AddRange(b.Pump(now));
        var mine = a.Pump(now);
        System.Threading.Thread.Sleep(1);
        return mine;
    }

    private static void UdpRefusal()
    {
        var hostManifest = Manifest(215);
        var guestManifest = Manifest(215); guestManifest.Mods[42].Version = "upd-older"; guestManifest.Settings["ClockCatchUp"] = "0";

        using (var host = UdpLink.Host(IPAddress.Loopback, 0))
        using (var guest = UdpLink.Guest(new IPEndPoint(IPAddress.Loopback, host.LocalPort)))
        {
            var hostEp = new IPEndPoint(IPAddress.Loopback, host.LocalPort);
            guest.Send(hostEp, new Hello { GameBuild = guestManifest.GameBuild, ManifestDigest = guestManifest.Digest(), PlayerName = "guest" }, true);

            double now = 0; Refuse refuse = null; var asm = new ChunkAssembler(1024 * 1024);
            var atHost = new List<Incoming>();
            for (int i = 0; i < 3000 && !(refuse != null && asm.IsComplete); i++)
            {
                foreach (var inc in PumpBoth(guest, host, ref now, atHost))
                {
                    var m = MessageCodec.Decode(inc.Payload);
                    if (m is Refuse) refuse = (Refuse)m; else if (m is Chunk) asm.Add((Chunk)m);
                }
                foreach (var inc in atHost)
                {
                    var hello = MessageCodec.Decode(inc.Payload) as Hello;
                    if (hello == null) continue;
                    if (hello.ManifestDigest != hostManifest.Digest())
                    {
                        host.Send(inc.From, new Refuse { Reason = RefuseReason.Manifest, Detail = "mods or settings differ" }, true);
                        foreach (var c in Chunker.Split(1, TransferKind.Manifest, hostManifest.ToBytes())) host.Send(inc.From, c, true);
                    }
                }
                atHost.Clear();
            }
            Check(refuse != null && refuse.Reason == RefuseReason.Manifest, "the guest is refused");
            Check(asm.IsComplete && asm.Kind == TransferKind.Manifest, "the host's list of 215 mods reaches the guest");
            if (asm.IsComplete)
            {
                var d = SessionManifest.Compare(SessionManifest.FromBytes(asm.Item), guestManifest);
                Check(d.Count == 2 && d[0].Kind == DifferenceKind.ModVersion && d[0].Subject == hostManifest.Mods[42].Id && d[1].Subject == "ClockCatchUp",
                    "the guest can name exactly what differs: " + string.Join(" | ", d));
            }
        }
    }

    private static void UdpSession()
    {
        var manifest = Manifest(215);
        var save = new byte[2 * 1024 * 1024]; new Random(99).NextBytes(save);

        using (var host = UdpLink.Host(IPAddress.Loopback, 0))
        using (var guest = UdpLink.Guest(new IPEndPoint(IPAddress.Loopback, host.LocalPort)))
        {
            var hostEp = new IPEndPoint(IPAddress.Loopback, host.LocalPort);
            guest.Send(hostEp, new Hello { GameBuild = manifest.GameBuild, ManifestDigest = Manifest(215).Digest(), PlayerName = "guest" }, true);

            double now = 0; Welcome welcome = null; var asm = new ChunkAssembler(); var buffer = new SnapshotBuffer();
            IPEndPoint guestEp = null; Order orderAtHost = null; bool orderSent = false; uint tick = 0; int snapshots = 0;
            var atHost = new List<Incoming>();
            for (int i = 0; i < 60000 && orderAtHost == null; i++)
            {
                foreach (var inc in PumpBoth(guest, host, ref now, atHost))
                {
                    var m = MessageCodec.Decode(inc.Payload);
                    if (m is Welcome) welcome = (Welcome)m;
                    else if (m is Chunk) asm.Add((Chunk)m);
                    else if (m is Snapshot) { buffer.Add((Snapshot)m); snapshots++; }
                }
                foreach (var inc in atHost)
                {
                    var m = MessageCodec.Decode(inc.Payload);
                    if (m is Hello && ((Hello)m).ManifestDigest == manifest.Digest())
                    {
                        guestEp = inc.From;
                        host.Send(guestEp, new Welcome { Seat = 1, HostName = "host" }, true);
                        foreach (var c in Chunker.Split(7, TransferKind.Save, save)) host.Send(guestEp, c, true);
                    }
                    else if (m is Order) orderAtHost = (Order)m;
                }
                atHost.Clear();
                // Once the save is across, the host streams ships steaming east.
                if (guestEp != null && host.Backlog(guestEp) == 0 && i % 5 == 0)
                    host.Send(guestEp, MakeSnapshot(++tick, tick * 0.1, 30), false);
                if (asm.IsComplete && snapshots >= 20 && !orderSent)
                {
                    guest.Send(hostEp, new Order { Sequence = 1, UnitId = 1003, What = OrderKind.SetCourse, A = 270 }, true);
                    orderSent = true;
                }
            }
            Check(welcome != null && welcome.Seat == 1, "the guest is welcomed and seated");
            Check(asm.IsComplete && asm.Item.SequenceEqual(save), "a 2 MB save crosses UDP byte for byte");
            UnitState s; bool have = buffer.TryGet(1003, buffer.RenderTime, out s);
            Check(have && Math.Abs(s.Latitude - (-29.97)) < 1e-6 && s.Longitude > 150 && s.Course == 90, "the guest can place the host's ships between snapshots");
            Check(buffer.UnitCount == 30, "all 30 ships are known to the guest");
            Check(orderAtHost != null && orderAtHost.UnitId == 1003 && orderAtHost.What == OrderKind.SetCourse && orderAtHost.A == 270, "the guest's order reaches the host");
        }
    }

    private sealed class FakeHostGame : IHostGame
    {
        public SessionManifest M = Tests.Manifest(215, 1);
        public bool Running = true;
        public double T;
        public byte[] Save;
        public int SaveDelayTicks = 5, SaveAsked, Ships = 60;
        public List<string> Lines = new List<string>();
        public List<Order> Applied = new List<Order>();
        public SessionManifest Manifest() { return M; }
        public string PlayerName => "Host";
        public bool BattleRunning => Running;
        public double GameSeconds => T;
        public void BeginSave() { SaveAsked++; _wait = SaveDelayTicks; }
        private int _wait = -1;
        public bool TryTakeSave(out byte[] save) { save = null; if (_wait < 0) return false; if (_wait-- > 0) return false; save = Save; _wait = -1; return true; }
        public void CollectUnits(List<UnitState> into)
        {
            for (int i = 0; i < Ships; i++) into.Add(new UnitState { UnitId = 500 + i, Latitude = 10 + i * 0.01, Longitude = 100 + T * 0.0001, Course = 90, Speed = 20 });
        }
        public void Apply(byte seat, Order order) { Applied.Add(order); }
        public void Log(string line) { Lines.Add(line); }
    }

    private sealed class FakeGuestGame : IGuestGame
    {
        public SessionManifest M = Tests.Manifest(215, 1);
        public byte[] Loaded; public int LoadTicks = 10;
        public SessionManifest Manifest() { return M; }
        public string PlayerName => "Guest\u0007<b>";
        public void LoadSave(byte[] save) { Loaded = save; }
        public bool BattleLoaded => Loaded != null && LoadTicks-- <= 0;
        public void Log(string line) { }
    }

    private static void RunSessions(HostSession host, FakeHostGame hg, GuestSession guest, ref double now, int maxSteps, Func<bool> done)
    {
        for (int i = 0; i < maxSteps && !done(); i++)
        {
            now += 0.01; hg.T += 0.01;
            if (host != null) host.Tick(now);
            guest.Tick(now);
            if (i % 4 == 0) System.Threading.Thread.Sleep(1);
        }
    }

    private static void SessionJoin()
    {
        var hg = new FakeHostGame { Save = new byte[3 * 1024 * 1024] }; new Random(4).NextBytes(hg.Save);
        var gg = new FakeGuestGame();
        using (var hl = UdpLink.Host(IPAddress.Loopback, 0))
        {
            var hostEp = new IPEndPoint(IPAddress.Loopback, hl.LocalPort);
            using (var gl = UdpLink.Guest(hostEp))
            {
                var host = new HostSession(hl, hg);
                var guest = new GuestSession(gl, hostEp, gg);
                double now = 0;
                guest.Join(now);
                RunSessions(host, hg, guest, ref now, 200000, () => guest.State == GuestState.InBattle && guest.Units.UnitCount == hg.Ships);
                Check(guest.State == GuestState.InBattle, "the guest reaches the battle, state " + guest.State + " " + guest.Reason);
                Check(guest.Seat == 1 && guest.Team == HostSession.CoopTeam && guest.HostName == "Host", "seated on the host's team");
                Check(hg.SaveAsked == 1, "the host saved once");
                Check(gg.Loaded != null && gg.Loaded.SequenceEqual(hg.Save), "the guest loaded the host's 3 MB save, byte for byte");
                Check(guest.Units.UnitCount == 60, "60 ships, more than one packet holds, all reach the guest: " + guest.Units.UnitCount);
                UnitState s;
                Check(guest.Units.TryGet(559, guest.Units.RenderTime, out s) && Math.Abs(s.Latitude - 10.59) < 1e-6 && s.Longitude > 100, "the last ship is where the host has it");
                Check(hg.Lines.Any(l => l.StartsWith("Guest<b> joined") == false && l.Contains("Guestb joined")), "the guest's name is cleaned before it is shown: " + string.Join(" / ", hg.Lines.Take(2)));

                host.Seats.UnitJoinsTeam(503, HostSession.CoopTeam);
                guest.SendOrder(new Order { Sequence = 1, UnitId = 503, What = OrderKind.SetSpeed, A = 12 });
                guest.SendOrder(new Order { Sequence = 2, UnitId = 9999, What = OrderKind.SetSpeed, A = 12 });
                RunSessions(host, hg, guest, ref now, 5000, () => hg.Applied.Count > 0);
                RunSessions(host, hg, guest, ref now, 200, () => false);
                Check(hg.Applied.Count == 1 && hg.Applied[0].UnitId == 503, "an order for a unit of the guest's team is carried out; one for an unknown unit is not");

                guest.Leave();
                RunSessions(host, hg, guest, ref now, 5000, () => host.GuestCount == 0);
                Check(host.GuestCount == 0 && guest.State == GuestState.Lost, "leaving frees the seat");
            }
        }
    }

    private static void SessionRefused()
    {
        var hg = new FakeHostGame { Save = new byte[10] };
        var gg = new FakeGuestGame(); gg.M.Mods[7].Version = "upd-stale"; gg.M.Mods.RemoveAt(100);
        using (var hl = UdpLink.Host(IPAddress.Loopback, 0))
        {
            var hostEp = new IPEndPoint(IPAddress.Loopback, hl.LocalPort);
            using (var gl = UdpLink.Guest(hostEp))
            {
                var host = new HostSession(hl, hg); var guest = new GuestSession(gl, hostEp, gg);
                double now = 0; guest.Join(now);
                RunSessions(host, hg, guest, ref now, 50000, () => guest.State == GuestState.Refused);
                Check(guest.State == GuestState.Refused && host.GuestCount == 0 && hg.SaveAsked == 0, "refused before any save is made");
                Check(guest.Differences.Count == 2, "two differences named, got " + guest.Differences.Count);
                Check(guest.Differences.Any(d => d.Kind == DifferenceKind.ModVersion && d.Subject == hg.M.Mods[7].Id && d.Guest == "upd-stale"), "the stale mod is named");
                Check(guest.Differences.Any(d => d.Kind == DifferenceKind.ModMissingHere && d.Subject == hg.M.Mods[100].Id), "the missing mod is named");
            }
        }
    }

    private static void SessionEdges()
    {
        // Wrong game build: refused in words, no mod list sent.
        var hg = new FakeHostGame { Save = new byte[10] };
        var gg = new FakeGuestGame(); gg.M.GameBuild = "0.9.3-261116";
        using (var hl = UdpLink.Host(IPAddress.Loopback, 0))
        {
            var hostEp = new IPEndPoint(IPAddress.Loopback, hl.LocalPort);
            var host = new HostSession(hl, hg);
            double now = 0;
            using (var gl = UdpLink.Guest(hostEp))
            {
                var guest = new GuestSession(gl, hostEp, gg);
                guest.Join(now);
                RunSessions(host, hg, guest, ref now, 50000, () => guest.State == GuestState.Refused);
                Check(guest.State == GuestState.Refused && guest.Reason.Contains("0.9.3-261216b") && guest.Reason.Contains("0.9.3-261116"), "a different game version is refused in words: " + guest.Reason);
            }
            // A stranger who never said hello cannot give orders.
            using (var sl = UdpLink.Guest(hostEp))
            {
                host.Seats.UnitJoinsTeam(500, HostSession.CoopTeam);
                sl.Send(hostEp, new Order { UnitId = 500, What = OrderKind.CeaseFire }, true);
                for (int i = 0; i < 300; i++) { now += 0.01; sl.Pump(now); host.Tick(now); if (i % 4 == 0) System.Threading.Thread.Sleep(1); }
                Check(hg.Applied.Count == 0 && host.GuestCount == 0, "an order from someone who never joined is ignored");
            }
            // Not in a battle: refused, and told why.
            hg.Running = false;
            using (var gl = UdpLink.Guest(hostEp))
            {
                var guest = new GuestSession(gl, hostEp, new FakeGuestGame());
                guest.Join(now);
                RunSessions(host, hg, guest, ref now, 50000, () => guest.State == GuestState.Refused);
                Check(guest.State == GuestState.Refused && guest.Reason.Contains("not in a battle"), "joining a host with no battle is refused in words");
            }
            hg.Running = true;
            // The host goes silent: the guest gives up; the guest goes silent: the host frees the seat.
            using (var gl = UdpLink.Guest(hostEp))
            {
                var guest = new GuestSession(gl, hostEp, new FakeGuestGame()) { Timeout = 3 };
                host.Timeout = 3;
                guest.Join(now);
                RunSessions(host, hg, guest, ref now, 50000, () => guest.State == GuestState.InBattle);
                Check(guest.State == GuestState.InBattle && host.GuestCount == 1, "joined before the silence test");
                RunSessions(null, hg, guest, ref now, 2000, () => guest.State == GuestState.Lost);
                Check(guest.State == GuestState.Lost && guest.Reason.Contains("No word"), "a guest notices a silent host");
                for (int i = 0; i < 2000 && host.GuestCount > 0; i++) { now += 0.01; host.Tick(now); }
                Check(host.GuestCount == 0, "a host frees the seat of a silent guest");
            }
        }
    }
}
