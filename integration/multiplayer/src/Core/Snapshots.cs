using System;
using System.Collections.Generic;

namespace MNO.Multiplayer
{
    /// <summary>
    /// What a guest draws a unit from. Snapshots arrive a few times a second, late
    /// and sometimes out of order; drawing a unit at the newest one makes it jump.
    /// The buffer keeps the last few states per unit and gives the state at a time
    /// slightly in the past, between two snapshots that have both arrived.
    /// </summary>
    public sealed class SnapshotBuffer
    {
        private struct Sample { public double T; public UnitState S; }

        private readonly Dictionary<int, List<Sample>> _units = new Dictionary<int, List<Sample>>();

        /// <summary>How far behind the newest snapshot a unit is drawn, in battle
        /// seconds. About two snapshot intervals hides one lost packet.</summary>
        public double Delay = 0.25;

        /// <summary>Longest a unit is carried on along its course when snapshots
        /// stop, before it is held still.</summary>
        public double MaxCarryOn = 1.0;

        public int KeepPerUnit = 16;

        public double NewestTime { get; private set; } = double.NegativeInfinity;

        public int UnitCount => _units.Count;

        public void Add(Snapshot snap)
        {
            for (int i = 0; i < snap.Units.Count; i++) Add(snap.GameSeconds, snap.Units[i]);
        }

        public void Add(double time, UnitState s)
        {
            List<Sample> list;
            if (!_units.TryGetValue(s.UnitId, out list)) { list = new List<Sample>(KeepPerUnit); _units[s.UnitId] = list; }
            int at = list.Count;
            while (at > 0 && list[at - 1].T > time) at--;
            if (at > 0 && list[at - 1].T == time) list[at - 1] = new Sample { T = time, S = s };
            else list.Insert(at, new Sample { T = time, S = s });
            if (list.Count > KeepPerUnit) list.RemoveAt(0);
            if (time > NewestTime) NewestTime = time;
        }

        public void Remove(int unitId) { _units.Remove(unitId); }

        public void Clear() { _units.Clear(); NewestTime = double.NegativeInfinity; }

        /// <summary>The time to draw at, given the newest snapshot.</summary>
        public double RenderTime => NewestTime - Delay;

        /// <summary>The unit's state at <paramref name="time"/>. False when nothing
        /// is known about the unit.</summary>
        public bool TryGet(int unitId, double time, out UnitState state)
        {
            state = default(UnitState);
            List<Sample> list;
            if (!_units.TryGetValue(unitId, out list) || list.Count == 0) return false;

            if (time <= list[0].T) { state = list[0].S; return true; }
            var last = list[list.Count - 1];
            if (time >= last.T)
            {
                state = last.S;
                double ahead = Math.Min(time - last.T, MaxCarryOn);
                if (ahead > 0 && (last.S.Flags & UnitFlags.Destroyed) == 0) CarryOn(ref state, ahead);
                return true;
            }
            int hi = 1;
            while (list[hi].T < time) hi++;
            var a = list[hi - 1];
            var b = list[hi];
            double f = (time - a.T) / (b.T - a.T);
            state = b.S;
            state.Latitude = a.S.Latitude + (b.S.Latitude - a.S.Latitude) * f;
            state.Longitude = a.S.Longitude + WrapDegrees(b.S.Longitude - a.S.Longitude) * f;
            if (state.Longitude > 180) state.Longitude -= 360; else if (state.Longitude < -180) state.Longitude += 360;
            state.Height = (float)(a.S.Height + (b.S.Height - a.S.Height) * f);
            state.Speed = (float)(a.S.Speed + (b.S.Speed - a.S.Speed) * f);
            double course = a.S.Course + WrapDegrees(b.S.Course - a.S.Course) * f;
            course %= 360.0; if (course < 0) course += 360.0;
            state.Course = (float)course;
            state.Flags = f < 1.0 ? a.S.Flags : b.S.Flags;
            return true;
        }

        /// <summary>Shortest signed turn, -180 to 180: 350 to 10 degrees is +20, and
        /// a ship crossing the date line does not travel round the world.</summary>
        public static double WrapDegrees(double d)
        {
            d %= 360.0;
            if (d > 180.0) d -= 360.0; else if (d < -180.0) d += 360.0;
            return d;
        }

        private const double MetresPerDegree = 111194.9266;
        private const double MetresPerSecondPerKnot = 0.514444;

        private static void CarryOn(ref UnitState s, double seconds)
        {
            double dist = s.Speed * MetresPerSecondPerKnot * seconds;
            double rad = s.Course * Math.PI / 180.0;
            double cosLat = Math.Cos(s.Latitude * Math.PI / 180.0);
            s.Latitude += dist * Math.Cos(rad) / MetresPerDegree;
            if (s.Latitude > 90) s.Latitude = 90; else if (s.Latitude < -90) s.Latitude = -90;
            if (Math.Abs(cosLat) > 1e-6) s.Longitude += dist * Math.Sin(rad) / (MetresPerDegree * cosLat);
            if (s.Longitude > 180) s.Longitude -= 360; else if (s.Longitude < -180) s.Longitude += 360;
        }
    }
}

namespace MNO.Multiplayer
{
    /// <summary>
    /// Tells a guest what battle time to draw at between snapshots. The host's
    /// battle clock may run at any speed or stand still; the guest measures how
    /// fast it has been running from the snapshots themselves and runs on at that
    /// speed, never past what a short loss of snapshots would justify.
    /// </summary>
    public sealed class PlaybackClock
    {
        private double _hostAt = double.NaN, _localAt, _rate = 1;
        private double _prevHost = double.NaN, _prevLocal;

        /// <summary>Longest the clock runs on past the newest snapshot, in real seconds.</summary>
        public double MaxRunOn = 1.0;

        public bool Started => !double.IsNaN(_hostAt);
        public double Rate => _rate;

        public void Heard(double hostSeconds, double localNow)
        {
            if (Started && hostSeconds == _hostAt)
            {
                // The same battle time again, a quarter second on: the host is paused.
                if (localNow - _localAt >= 0.25) { _rate = 0; _prevHost = double.NaN; }
                return;
            }
            if (Started && hostSeconds < _hostAt) return; // late
            if (Started && localNow - _localAt > 1e-4)
            {
                if (double.IsNaN(_prevHost)) { _prevHost = _hostAt; _prevLocal = _localAt; }
                // Measured over at least a quarter second so one late packet does not swing it.
                if (localNow - _prevLocal >= 0.25)
                {
                    double r = (hostSeconds - _prevHost) / (localNow - _prevLocal);
                    _rate = r < 0 ? 0 : r > 120 ? 120 : r;
                    _prevHost = hostSeconds; _prevLocal = localNow;
                }
            }
            _hostAt = hostSeconds; _localAt = localNow;
        }

        /// <summary>Battle time to draw at.</summary>
        public double Now(double localNow, double delay)
        {
            if (!Started) return 0;
            double ahead = localNow - _localAt;
            if (ahead < 0) ahead = 0; else if (ahead > MaxRunOn) ahead = MaxRunOn;
            return _hostAt + ahead * _rate - delay * _rate;
        }
    }
}
