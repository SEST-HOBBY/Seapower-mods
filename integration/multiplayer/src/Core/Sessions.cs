using System;
using System.Collections.Generic;

namespace MNO.Multiplayer
{
    /// <summary>What the host's session needs from the host's game.</summary>
    public interface IHostGame
    {
        SessionManifest Manifest();
        string PlayerName { get; }
        /// <summary>True while a battle is running that guests can join.</summary>
        bool BattleRunning { get; }
        /// <summary>Battle time in seconds.</summary>
        double GameSeconds { get; }
        /// <summary>Starts writing a save of the battle as it is now.</summary>
        void BeginSave();
        /// <summary>The finished save, once the game has written all of it.</summary>
        bool TryTakeSave(out byte[] save);
        /// <summary>Every unit's state now.</summary>
        void CollectUnits(List<UnitState> into);
        /// <summary>Carries out a guest's order. Stage 2.</summary>
        void Apply(byte seat, Order order);
        void Log(string line);
    }

    /// <summary>What a guest's session needs from the guest's game.</summary>
    public interface IGuestGame
    {
        SessionManifest Manifest();
        string PlayerName { get; }
        /// <summary>Starts loading the host's save.</summary>
        void LoadSave(byte[] save);
        /// <summary>True once the loaded battle is on screen.</summary>
        bool BattleLoaded { get; }
        void Log(string line);
    }

    public enum GuestState
    {
        Idle,
        Joining,
        Refused,
        ReceivingSave,
        Loading,
        InBattle,
        Lost,
    }

    /// <summary>The host's side of a session: answers joiners, sends each one the
    /// save, then streams unit states to everyone who has it.</summary>
    public sealed class HostSession
    {
        private enum Stage { Welcomed, Saving, Sending, Live }

        private sealed class Guest
        {
            public object Peer; public byte Seat; public byte Team; public string Name; public Stage Stage; public double Since; public bool Ready;
        }

        private readonly ILink _link;
        private readonly IHostGame _game;
        private readonly List<Guest> _guests = new List<Guest>();
        private readonly List<KeyValuePair<object, byte[]>> _incoming = new List<KeyValuePair<object, byte[]>>();
        private readonly List<UnitState> _units = new List<UnitState>();
        private Guest _saveFor;
        private uint _nextTransfer = 1;
        private uint _tick;
        private double _lastSnapshotAt = double.NegativeInfinity;

        public readonly SeatTable Seats = new SeatTable();
        public readonly SharedClock Clock = new SharedClock();

        public int MaxGuests = 7;
        /// <summary>Snapshots a second.</summary>
        public double SnapshotRate = 10;
        /// <summary>Seconds of silence after which a guest is taken to have left.</summary>
        public double Timeout = 20;
        /// <summary>Seconds the game may take to finish writing a save.</summary>
        public double SaveTimeout = 60;
        /// <summary>How long a guest that has the battle may stay silent while its
        /// game loads it. Loading stops the guest's game for longer than Timeout.</summary>
        public double LoadTimeout = 600;
        public const byte HostSeat = 0;
        public const byte CoopTeam = 1;

        public HostSession(ILink link, IHostGame game)
        {
            _link = link; _game = game;
            Seats.Seat(HostSeat, CoopTeam);
        }

        public int GuestCount => _guests.Count;
        public int LiveGuests { get { int n = 0; foreach (var g in _guests) if (g.Stage == Stage.Live) n++; return n; } }
        /// <summary>Guests that have loaded the battle and said so.</summary>
        public int ReadyGuests { get { int n = 0; foreach (var g in _guests) if (g.Ready) n++; return n; } }

        public void Tick(double now)
        {
            _incoming.Clear();
            _link.Pump(now, _incoming);
            foreach (var kv in _incoming) Handle(kv.Key, kv.Value, now);

            for (int i = _guests.Count - 1; i >= 0; i--)
            {
                var g = _guests[i];
                double heard = Math.Max(_link.LastHeard(g.Peer), g.Since);
                double allowed = (g.Stage == Stage.Live && !g.Ready) ? LoadTimeout : Timeout;
                if (now - heard > allowed) { Drop(g, "no word for " + allowed + " s"); continue; }

                if (g.Stage == Stage.Welcomed && _saveFor == null && _game.BattleRunning)
                {
                    _saveFor = g; g.Stage = Stage.Saving; g.Since = now;
                    _game.BeginSave();
                }
                else if (g.Stage == Stage.Saving && _saveFor == g)
                {
                    byte[] save;
                    if (_game.TryTakeSave(out save))
                    {
                        foreach (var c in Chunker.Split(_nextTransfer++, TransferKind.Save, save)) _link.Send(g.Peer, c, true);
                        _game.Log("Sending the battle to " + g.Name + ": " + save.Length + " bytes");
                        g.Stage = Stage.Sending; g.Since = now; _saveFor = null;
                    }
                    else if (now - g.Since > SaveTimeout)
                    {
                        _link.Send(g.Peer, new Bye { Reason = "The host could not save the battle." }, true);
                        _saveFor = null; g.Stage = Stage.Welcomed; g.Since = now;
                    }
                }
                else if (g.Stage == Stage.Sending && _link.Backlog(g.Peer) == 0)
                {
                    g.Stage = Stage.Live; g.Since = now;
                    _game.Log(g.Name + " has the battle and is loading it");
                }
            }

            if (_game.BattleRunning && now - _lastSnapshotAt >= 1.0 / SnapshotRate && LiveGuests > 0)
            {
                _lastSnapshotAt = now;
                _units.Clear();
                _game.CollectUnits(_units);
                _tick++;
                double t = _game.GameSeconds;
                foreach (var g in _guests)
                {
                    if (g.Stage != Stage.Live) continue;
                    Snapshot snap = null;
                    for (int i = 0; i < _units.Count; i++)
                    {
                        // Stage 1 is co-op: every guest is on the host's team and
                        // sees every unit the host's game has. Versus filters here,
                        // per guest, by Seats.SameTeam and the team's contacts.
                        if (snap == null) snap = new Snapshot { Tick = _tick, GameSeconds = t };
                        snap.Units.Add(_units[i]);
                        if (snap.Units.Count == Snapshot.MaxUnits) { _link.Send(g.Peer, snap, false); snap = null; }
                    }
                    if (snap != null) _link.Send(g.Peer, snap, false);
                }
            }
        }

        private Guest Find(object peer)
        {
            foreach (var g in _guests) if (g.Peer.Equals(peer)) return g;
            return null;
        }

        private void Drop(Guest g, string why)
        {
            _game.Log(g.Name + " left: " + why);
            if (_saveFor == g) _saveFor = null;
            Seats.Leave(g.Seat); Clock.Remove(g.Seat);
            _guests.Remove(g);
            _link.Forget(g.Peer);
        }

        private void Handle(object peer, byte[] payload, double now)
        {
            IMessage m;
            try { m = MessageCodec.Decode(payload); }
            catch (WireException) { return; }

            var g = Find(peer);
            if (m is Hello)
            {
                if (g != null) return; // a repeat
                var hello = (Hello)m;
                var mine = _game.Manifest();
                if (hello.Protocol != ProtocolInfo.Version)
                { Refuse(peer, RefuseReason.Protocol, "The host runs multiplayer version " + ProtocolInfo.Version + ", you run " + hello.Protocol + "."); return; }
                if (!string.Equals(hello.GameBuild, mine.GameBuild, StringComparison.Ordinal))
                { Refuse(peer, RefuseReason.GameBuild, "The host runs Sea Power " + mine.GameBuild + ", you run " + hello.GameBuild + "."); return; }
                if (hello.ManifestDigest != mine.Digest())
                {
                    _link.Send(peer, new Refuse { Reason = RefuseReason.Manifest, Detail = "Your mods or settings differ from the host's." }, true);
                    foreach (var c in Chunker.Split(_nextTransfer++, TransferKind.Manifest, mine.ToBytes())) _link.Send(peer, c, true);
                    _game.Log("Refused " + Clean(hello.PlayerName) + ": mods or settings differ");
                    return;
                }
                if (!_game.BattleRunning) { Refuse(peer, RefuseReason.NotHosting, "The host is not in a battle yet."); return; }
                if (_guests.Count >= MaxGuests) { Refuse(peer, RefuseReason.Full, "The session is full."); return; }

                byte seat = 1;
                while (SeatTaken(seat)) seat++;
                g = new Guest { Peer = peer, Seat = seat, Team = CoopTeam, Name = Clean(hello.PlayerName), Stage = Stage.Welcomed, Since = now };
                _guests.Add(g);
                Seats.Seat(seat, g.Team);
                _link.Send(peer, new Welcome { Seat = seat, Team = g.Team, HostName = _game.PlayerName ?? "" }, true);
                _game.Log(g.Name + " joined in seat " + seat);
                return;
            }
            if (g == null) return; // nothing but a hello is heard from a stranger

            if (m is Order)
            {
                var o = (Order)m;
                if (g.Stage == Stage.Live && Seats.MayOrder(g.Seat, o.UnitId)) _game.Apply(g.Seat, o);
            }
            else if (m is ClockRequest)
            {
                var c = (ClockRequest)m;
                Clock.Set(g.Seat, c.Pause, c.Speed);
            }
            else if (m is Ready)
            {
                if (g.Stage == Stage.Live && !g.Ready) { g.Ready = true; _game.Log(g.Name + " is in the battle"); }
            }
            else if (m is Bye) Drop(g, "said goodbye");
        }

        private bool SeatTaken(byte seat)
        {
            foreach (var g in _guests) if (g.Seat == seat) return true;
            return false;
        }

        private void Refuse(object peer, RefuseReason why, string detail)
        {
            _link.Send(peer, new Refuse { Reason = why, Detail = detail }, true);
            _game.Log("Refused a player: " + detail);
        }

        /// <summary>A player's name is shown and logged, so it is cut to one short
        /// line of printable characters.</summary>
        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Player";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in name)
            {
                if (sb.Length >= 32) break;
                if (!char.IsControl(ch) && ch != '<' && ch != '>') sb.Append(ch);
            }
            string s = sb.ToString().Trim();
            return s.Length == 0 ? "Player" : s;
        }
    }

    /// <summary>A guest's side of a session.</summary>
    public sealed class GuestSession
    {
        private readonly ILink _link;
        private readonly IGuestGame _game;
        private readonly object _host;
        private readonly List<KeyValuePair<object, byte[]>> _incoming = new List<KeyValuePair<object, byte[]>>();
        private ChunkAssembler _transfer;
        private bool _refusedForManifest;
        private double _since, _lastKeepAlive;
        private bool _started;

        public readonly SnapshotBuffer Units = new SnapshotBuffer();

        public GuestState State { get; private set; } = GuestState.Idle;
        public byte Seat { get; private set; }
        public byte Team { get; private set; }
        public string HostName { get; private set; } = "";
        /// <summary>Why the session ended or never began, in words for the player.</summary>
        public string Reason { get; private set; } = "";
        /// <summary>When refused over mods or settings: each difference, by name.</summary>
        public List<Difference> Differences { get; private set; } = new List<Difference>();
        public uint ChunksReceived => _transfer == null ? 0 : _transfer.Received;
        public uint ChunksExpected => _transfer == null ? 0 : _transfer.Expected;

        public double Timeout = 20;
        public int MaxSaveBytes = Chunker.MaxItem;

        public GuestSession(ILink link, object host, IGuestGame game) { _link = link; _host = host; _game = game; }

        public void Join(double now)
        {
            if (State != GuestState.Idle) return;
            var m = _game.Manifest();
            _link.Send(_host, new Hello { GameBuild = m.GameBuild, ManifestDigest = m.Digest(), PlayerName = _game.PlayerName ?? "" }, true);
            State = GuestState.Joining; _since = now; _started = true;
        }

        public void Leave()
        {
            if (!_started || State == GuestState.Lost || State == GuestState.Refused) return;
            _link.Send(_host, new Bye { Reason = "left" }, true);
            State = GuestState.Lost; Reason = "You left the session.";
        }

        public void SendOrder(Order o) { if (State == GuestState.InBattle) _link.Send(_host, o, true); }

        public void Tick(double now)
        {
            _incoming.Clear();
            _link.Pump(now, _incoming);
            foreach (var kv in _incoming)
            {
                if (!kv.Key.Equals(_host)) continue;
                IMessage m;
                try { m = MessageCodec.Decode(kv.Value); } catch (WireException) { continue; }
                Handle(m, now);
            }

            if (State == GuestState.Loading && _game.BattleLoaded)
            {
                State = GuestState.InBattle; _since = now;
                _link.Send(_host, new Ready(), true);
                _game.Log("In the host's battle");
            }
            bool waiting = State == GuestState.Joining || State == GuestState.ReceivingSave || State == GuestState.InBattle;
            if (waiting && now - Math.Max(_link.LastHeard(_host), _since) > Timeout)
            {
                State = GuestState.Lost; Reason = "No word from the host for " + Timeout + " seconds.";
            }
            // The host counts silence too; snapshots flow one way, so say something.
            if ((State == GuestState.InBattle || State == GuestState.Loading) && now - _lastKeepAlive > 2)
            {
                _lastKeepAlive = now;
                _link.Send(_host, new ClockRequest { Pause = false, Speed = 1 }, false);
            }
        }

        private void Handle(IMessage m, double now)
        {
            if (m is Welcome && State == GuestState.Joining)
            {
                var w = (Welcome)m;
                Seat = w.Seat; Team = w.Team; HostName = HostSession.Clean(w.HostName);
                State = GuestState.ReceivingSave; _since = now;
                _transfer = new ChunkAssembler(MaxSaveBytes);
            }
            else if (m is Refuse && State == GuestState.Joining)
            {
                var r = (Refuse)m;
                Reason = r.Detail;
                if (r.Reason == RefuseReason.Manifest)
                {
                    _refusedForManifest = true;
                    _transfer = new ChunkAssembler(4 * 1024 * 1024);
                    _since = now; // stay in Joining until the host's list has arrived
                }
                else State = GuestState.Refused;
            }
            else if (m is Chunk && _transfer != null)
            {
                var c = (Chunk)m;
                var want = _refusedForManifest ? TransferKind.Manifest : TransferKind.Save;
                if (c.Transfer != want) return;
                var result = _transfer.Add(c);
                _since = now;
                if (result == ChunkResult.Rejected && !_transfer.IsComplete)
                {
                    if (_transfer.Received == 0) { State = _refusedForManifest ? GuestState.Refused : GuestState.Lost; if (!_refusedForManifest) Reason = "The battle arrived damaged."; }
                    return;
                }
                if (result != ChunkResult.Complete) return;
                if (_refusedForManifest)
                {
                    try { Differences = SessionManifest.Compare(SessionManifest.FromBytes(_transfer.Item), _game.Manifest()); }
                    catch (WireException) { Differences = new List<Difference>(); }
                    State = GuestState.Refused;
                }
                else if (State == GuestState.ReceivingSave)
                {
                    State = GuestState.Loading;
                    _game.Log("Battle received: " + _transfer.Item.Length + " bytes");
                    _game.LoadSave(_transfer.Item);
                }
            }
            else if (m is Snapshot && (State == GuestState.Loading || State == GuestState.InBattle))
            {
                Units.Add((Snapshot)m);
            }
            else if (m is Bye)
            {
                State = GuestState.Lost; Reason = ((Bye)m).Reason;
            }
        }
    }
}
