using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// What a place is worth beside its runway (core/Gates.cs), in Dynamic Campaign
// Mod's campaign:
//   * Whoever holds the shore of a strait has a listening post there. Each hour
//     it may hear a submarine of the other side that is near: DCM's own datum
//     (Detection.Datum), so the position ages and is acted on like any other.
//   * An army's transports do not go through a canal on whose bank the enemy
//     stands. They take the way round: they leave as many days later as that is
//     longer (DCM's SailAfter, as for loading in WorldPace.cs).
//   * A satellite ground station is silent while the other side holds a place
//     beside it (WorldSpace.cs), and for a day after.
internal static partial class WorldGround
{
    internal static bool WantGates = true; // GroundGates in sest_runtime.ini
    internal static string Commanders = "1"; // GroundCommanders: who sends help to what it took
    internal static bool Trains = true;      // GroundCommandersRail: the commanders load trains
    internal const double Hears = 1 / 3.0, StationKm = 40;

    private static FieldInfo simDetection, detectionNav, groupId;
    private static PropertyInfo atSea;
    private static MethodInfo datum, kindOf, findPath;
    private static object submarine;

    private static void BindGates(Assembly a)
    {
        Type detection = Dcm.T(a, "Intel.Detection"), mover = Dcm.T(a, "State.Mover"), kind = Dcm.T(a, "State.ContactKind"), nav = Dcm.T(a, "Geo.NavGrid"), group = Dcm.T(a, "State.TaskForce"), text = typeof(string);
        simDetection = Dcm.F(Dcm.Sim, "Detection", detection); datum = Dcm.M(detection, "Datum", typeof(void), text, mover, text); kindOf = Dcm.M(detection, "KindOf", kind, mover); submarine = Enum.Parse(kind, "Submarine");
        detectionNav = Dcm.F(detection, "Nav", nav); findPath = Dcm.M(nav, "FindPath", Dcm.List(Dcm.Point), Dcm.Point, Dcm.Point);
        groupId = Dcm.F(mover, "Id", typeof(int)); atSea = group.GetProperty("AtSea", Api.All);
        if (atSea?.PropertyType != typeof(bool)) throw new MissingMemberException(group.FullName, "AtSea");
    }

    private static void OpenGates(Assembly a)
    {
        WorldPace.Round = Around;
        Api.Log("GCO straits, canals and satellite stations: " + gates.Value.Count + " waters give their shore's holder something (F11, Orders)");
    }

    // Days a division's transports lose because the enemy stands at a canal on their way; why, in words.
    private static readonly Dictionary<string, List<(Gate Gate, Lazy<double> Days)>> ways = new Dictionary<string, List<(Gate Gate, Lazy<double> Days)>>(StringComparer.Ordinal); // by the two ports: the canals between them, and the days lost without each
    private static double Around(object state, string from, string to, string side)
    {
        if (!Running || !(With(state) is Theatre t)) return 0;
        object a = Dcm.BaseOf.Invoke(state, new object[] { from }), b = Dcm.BaseOf.Invoke(state, new object[] { to }); if (a == null || b == null) return 0;
        object nav = detectionNav.GetValue(simDetection.GetValue(t.Game));
        IReadOnlyList<(double Lat, double Lon)> Sea((double Lat, double Lon) p, (double Lat, double Lon) q) => Gate.Dense(Dcm.Each(findPath.Invoke(nav, new[] { Dcm.Spot(p.Lat, t.AsDrawn(p.Lon)), Dcm.Spot(q.Lat, t.AsDrawn(q.Lon)) })).Select(Dcm.At).ToList());
        (double, double) Port(object of) { var (la, lo) = Dcm.At(Dcm.Position.Invoke(state, new[] { of })); return (la, lo > 180 ? lo - 360 : lo); }
        if (!ways.TryGetValue(from + "|" + to, out var way))
        {
            var direct = Sea(Port(a), Port(b)); way = new List<(Gate Gate, Lazy<double> Days)>();
            foreach (var g in t.Sim.Gates.Where(g => g.On(direct))) way.Add((g, new Lazy<double>(() => g.Days(direct, Sea))));
            ways[from + "|" + to] = way;
        }
        double days = 0;
        foreach (var (g, longer) in way.Where(x => t.Sim.Shut(x.Gate, side)))
        {
            double more = longer.Value; days += more;
            var at = t.Sim.At(to) ?? t.Sim.Shore(g).FirstOrDefault(); if (at == null) continue;
            t.Tell(side, "The enemy stands at the " + g.Name + ": our transports to " + at.Name + " take the way " + g.Round + ", about " + Math.Max(1, Math.Round(more / Pace.MapFactor)) + " days longer.", at, at.Lat, at.Lon, GroundNews.Plain);
        }
        return days;
    }
    internal sealed partial class Theatre
    {
        private void Listen(DateTime at)
        {
            var posts = new List<(Gate Gate, Place Post, string Side)>();
            foreach (var g in Sim.Gates) foreach (string side in new[] { GroundSim.Blue, GroundSim.Red }) if (Sim.Post(g, side) is Place p) posts.Add((g, p, side));
            object detection = simDetection.GetValue(Game);
            foreach (object f in Dcm.Each(taskForces.GetValue(State)))
            {
                string of = (string)moverSide.GetValue(f); if (!(bool)atSea.GetValue(f, null)) continue;
                var (lat, lon) = Dcm.At(moverPosition.GetValue(f));
                foreach (var (g, post, side) in posts)
                {
                    if (side == of || Math.Abs(g.Lat - lat) > 2 || WorldScore.Miles(g.Lat, g.Lon, lat, lon) > g.HearNm || !kindOf.Invoke(detection, new[] { f }).Equals(submarine)) continue;
                    if (Sim.Roll("heard " + g.Id + " " + groupId.GetValue(f) + " " + at.Ticks / TimeSpan.TicksPerHour) < Hears) { datum.Invoke(detection, new[] { side, f, "our listening post, " + g.Name }); Heard++; }
                }
            }
        }
        internal int Heard;

        // ---- Satellite ground stations --------------------------------------------------------------------

        private readonly Dictionary<string, GroundStation> stations = new Dictionary<string, GroundStation>(StringComparer.Ordinal);
        internal GroundStation StationAt(Place p)
        {
            if (!stations.TryGetValue(p.Id, out var s)) stations[p.Id] = s = GroundStation.All.Where(g => Math.Abs(g.Lat - p.Lat) < 0.5 && GroundRoads.Km(g.Lat, g.Lon, p.Lat, p.Lon) <= StationKm).OrderBy(g => GroundRoads.Km(g.Lat, g.Lon, p.Lat, p.Lon)).FirstOrDefault();
            return s;
        }

        private void Silence(DateTime at)
        {
            var space = WorldSpace.War(State); if (space == null) return;
            foreach (var p in War.Places.Select(h => Sim.At(h.Place)).Concat(bases.Where(b => owner.TryGetValue(b.Id, out string now) && SideOf(b.Nation) is string was && was != now)).Where(p => p != null))
            {
                var s = StationAt(p); string holder = Sim.Holder(p), of = s == null ? null : SideOf(s.Nation);
                if (s == null || of == null || holder == null || of == holder) continue;
                bool before = space.Out(s.Id, at); space.Close(s.Id, at.AddHours(24));
                if (before) continue;
                Tell(of, s.Name + " is silent: the enemy holds " + p.Name + ", " + Math.Round(GroundRoads.Km(s.Lat, s.Lon, p.Lat, p.Lon)) + " km away.", p, p.Lat, p.Lon, GroundNews.Plain);
                Tell(holder, s.Name + " no longer works for the enemy: we hold " + p.Name + ".", p, p.Lat, p.Lon, GroundNews.Plain);
            }
        }
    }
}
