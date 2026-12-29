using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Sest.RuntimeFixes;

// Turns through canals and straits set by MNO (CanalWaypointsRules.cs,
// CanalWaypoints.cs). The rules on made-up ground: which orders get turns, and
// which ones. Then a formation of seven, steered as the game steers ships and
// their stations, through the passages: all of them stay on
// the leader's track and clear of each other. Last the members of the game the
// feature hooks and reads, on the assembly given. What the real ground leaves
// free beside the turns is measured by integration/straits/pilot_turns.py --sail.
// CanalWaypointsTests.exe <flat references> <SEST.RuntimeFixes.dll> [-v [passage]]
static class CanalWaypointsTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static bool words;
    static string refs;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        refs = Path.GetFullPath(args[0]);
        words = args.Contains("-v");
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        PilotWay[] ways = CanalPilot.Ways(true, true);
        Plans(ways);
        // All of them take two minutes (-v): one way through each is enough here, without Magellan's 300 miles.
        string only = args.SkipWhile(a => a != "-v").Skip(1).FirstOrDefault() ?? "";
        for (int i = 0; i < ways.Length; i++)
            foreach (bool back in new[] { false, true })
                if (words ? ways[i].Name.Contains(only) : back == (i % 2 == 1) && !ways[i].Name.Contains("Magellan")) Sail(ways, ways[i], back);
        Bind(Assembly.LoadFrom(Path.GetFullPath(args[1])), Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll")));
        Console.WriteLine("Canal waypoints: " + checks + " checks passed");
    }

    static void Plans(PilotWay[] ways)
    {
        Check(ways.Length == 12 && ways.All(w => w.Lat.Length >= 2 && w.Lat.Length == w.Lon.Length), "twelve passages");
        Check(CanalPilot.Ways(true, false).Length == 2 && CanalPilot.Ways(false, true).Length == 10 && CanalPilot.Ways(false, false).Length == 0, "each switch brings its own");
        PilotWay suez = ways.Single(w => w.Name.Contains("Suez"));
        double north = suez.Lat.Max(), south = suez.Lat.Min();
        // A land from west to east with nothing through it but the canal.
        Func<double, double, bool> land = (lat, lon) => lat < north - 0.03 && lat > south + 0.03;

        List<PilotTurn> down = CanalPilot.Plan(31.6, 32.6, 29.6, 32.5, ways, land), up = CanalPilot.Plan(29.6, 32.5, 31.6, 32.6, ways, land);
        Check(down != null && up != null, "an order across the land gets the canal");
        Check(down.All(t => t.Passage == null || t.Passage == suez.Name) && down.Count(t => t.Passage != null) >= suez.Lat.Length - 2, "every turn of it: " + down.Count);
        Check(down.Zip(down.Skip(1), (a, b) => a.Lat > b.Lat).All(x => x) && up.Zip(up.Skip(1), (a, b) => a.Lat < b.Lat).All(x => x), "in the order they are passed");
        Check(CanalPilot.Plan(31.6, 31.0, 31.6, 33.5, ways, land) == null, "an order over open water is left alone");
        Check(CanalPilot.Plan(31.6, 32.6, 29.6, 32.5, ways, (lat, lon) => false) == null, "no land in between, no turns");
        Check(CanalPilot.Plan(31.6, 32.6, 29.6, 32.5, CanalPilot.Ways(true, false), land) == null, "ShippingCanals=0: no canal, no turns");
        Check(CanalPilot.Plan(20.5, -30, 18.5, -30, ways, (lat, lon) => lat < 20 && lat > 19) == null, "no passage near: as ordered");

        // From the middle of the canal: on to the end, or back, never the whole of it.
        double half = (north + south) / 2;
        int at = Enumerable.Range(0, suez.Lat.Length).OrderBy(i => Math.Abs(suez.Lat[i] - half)).First();
        List<PilotTurn> on = CanalPilot.Plan(suez.Lat[at], suez.Lon[at], 29.6, 32.5, ways, land);
        Check(on != null && on.All(t => t.Lat <= suez.Lat[at] + 1e-6), "a ship in the canal goes on from where it is");
        // To a place in the canal: up to it and no further.
        List<PilotTurn> into = CanalPilot.Plan(31.6, 32.6, suez.Lat[at], suez.Lon[at], ways, land);
        Check(into != null && into.All(t => t.Lat >= suez.Lat[at] - 0.2), "an order into the canal ends there");
        // Between two turns of it nothing is added: the player's own waypoints, and a new leader's copies.
        Check(CanalPilot.Plan(suez.Lat[at], suez.Lon[at], suez.Lat[at + 1], suez.Lon[at + 1], ways, land) == null, "from turn to turn: as ordered");
        Check(CanalPilot.Plan(0, 0, 0, 0, ways, land) == null && CanalPilot.Plan(double.NaN, 0, 1, 1, ways, land) == null, "no order at all");
    }

    // One ship, steered as VesselStates.MovingInFormation and Vessel do it.
    sealed class Hull
    {
        internal double X, Y, Course, Speed, Rudder, Turning, Length, Full, RudderRate, Force, Faster, Station, Beside;
        internal double Off, Worst;

        internal void Step(double[] to, double ordered, double step)
        {
            double off = Degrees(Math.Atan2(to[0] - X, to[1] - Y) - Course);
            double wanted = Math.Max(-25, Math.Min(25, off / 2));
            if (Math.Abs(wanted) > 0.25 && Math.Abs(wanted) < 1) wanted = Math.Sign(wanted);
            Rudder += Math.Max(-RudderRate * step, Math.Min(RudderRate * step, wanted - Rudder));
            if (Math.Abs(Rudder) > 1) ordered = Math.Min(ordered, Full - Math.Min(1, Math.Abs(Rudder) / 25) * Full / 2);
            Speed = Speed < ordered ? Math.Min(ordered, Speed + Faster * step) : Math.Max(ordered, ordered < 0 ? Speed - Faster * step : Speed * Math.Pow(0.995, step / 0.02));
            if (Math.Abs(Rudder) > 0.1)
            {
                double share = Math.Pow(Math.Sin(Math.Abs(Rudder) * Math.PI / 180), 2), moving = Math.Abs(Speed) / Full;
                double effect = Math.Min(1, 2 * moving) * 7 * Math.Min(1, Math.Abs(ordered) / Full) * Math.Sqrt((1 - share) * share) + 2 * moving;
                Turning += Math.Max(-step, Math.Min(step, Math.Sign(Rudder) * Force * effect - Turning));
            }
            else Turning *= Math.Pow(0.97, step / 0.02);
            Course += Turning * step * Math.PI / 180;
            X += Speed * 0.514444 * step * Math.Sin(Course);
            Y += Speed * 0.514444 * step * Math.Cos(Course);
        }

        // Keeping a station: 25 knots more for each 1.1 miles behind it, astern for one just behind the ship.
        internal double Orders(double[] to, double leader)
        {
            double range = Math.Sqrt((to[0] - X) * (to[0] - X) + (to[1] - Y) * (to[1] - Y)) / 1852, off = Degrees(Math.Atan2(to[0] - X, to[1] - Y) - Course);
            if (range > 0.1 && Math.Abs(off) > 90 && range < 1.5) return Speed > 3 ? -Full / 5 : 0;
            return range <= 0.1 ? leader : Math.Min(leader + 25 * (range - 0.1) / 1.1, Full);
        }

        static double Degrees(double angle) { return (angle * 180 / Math.PI % 360 + 540) % 360 - 180; }
    }

    static void Sail(PilotWay[] ways, PilotWay way, bool back)
    {
        double[] lats = back ? way.Lat.Reverse().ToArray() : way.Lat, lons = back ? way.Lon.Reverse().ToArray() : way.Lon;
        double lat0 = lats[0], lon0 = lons[0], wide = 111120 * Math.Cos(way.Lat.Average() * Math.PI / 180);
        Func<double, double, double[]> flat = (lat, lon) => new[] { (lon - lon0) * wide, (lat - lat0) * 111120 };
        Func<Hull, double[]> geo = h => new[] { lat0 + h.Y / 111120, lon0 + h.X / wide };
        List<double[]> marks = Enumerable.Range(0, lats.Length).Select(i => flat(lats[i], lons[i])).ToList();
        double course = Math.Atan2(marks[1][0], marks[1][1]), last = Math.Atan2(marks[marks.Count - 1][0] - marks[marks.Count - 2][0], marks[marks.Count - 1][1] - marks[marks.Count - 2][1]);
        const double Mile = 1852;
        double[] end = marks[marks.Count - 1];
        marks.Add(new[] { end[0] + 12 * Mile * Math.Sin(last), end[1] + 12 * Mile * Math.Cos(last) });

        // Eight miles before the first turn: a carrier, and six escorts and tankers round it.
        Func<double, double, bool, Hull> make = (ahead, side, big) => new Hull
        {
            X = (ahead - 8) * Mile * Math.Sin(course) + side * Mile * Math.Cos(course), Y = (ahead - 8) * Mile * Math.Cos(course) - side * Mile * Math.Sin(course),
            Course = course, Speed = 14, Station = ahead, Beside = side,
            Length = big ? 230 : 155, Full = big ? 20 : 31, RudderRate = 2.5, Force = big ? 0.35 : 0.7, Faster = big ? 0.2 : 0.5,
        };
        Hull leader = make(0, 0, false);
        leader.Length = 333; leader.Full = 32; leader.RudderRate = 1.5; leader.Force = 0.4; leader.Faster = 0.29;
        var others = new[] { make(2, 0, false), make(1, 1.5, false), make(1, -1.5, false), make(-1, 1.5, false), make(-1.5, 0, true), make(-1, -1.5, true) };
        var file = new CanalFile(ways);
        var track = new List<double[]>();
        double nearest = double.MaxValue, time = 0;
        int next = 0, formed = 0, ended = 0;
        const double step = 0.5;
        for (long tick = 0; next < marks.Count; tick++, time += step)
        {
            if (time > 3600 * 60) Check(false, way.Name + ": never through");
            while (next < marks.Count && Math.Sqrt(Math.Pow(marks[next][0] - leader.X, 2) + Math.Pow(marks[next][1] - leader.Y, 2)) < 400) next++;
            if (next == marks.Count) break;
            double[] own = geo(leader);
            file.Move(own[0], own[1]);
            if (tick % 4 == 0)
            {
                List<double[]> left = marks.Skip(next).Select(m => new[] { lat0 + m[1] / 111120, lon0 + m[0] / wide }).ToList();
                if (file.Look(left, others.Select(o => new KeyValuePair<object, double[]>(o, geo(o)))))
                {
                    if (file.Formed) formed++; else ended++;
                    if (words) Console.WriteLine(way.Name + (back ? " back" : "") + ": " + (file.Formed ? "formed" : "ended") + " after " + (time / 60).ToString("0") + " min");
                }
            }
            leader.Step(marks[next], 14, step);
            if (tick % 20 == 0) track.Add(new[] { leader.X, leader.Y });
            foreach (Hull ship in others)
            {
                double[] at = geo(ship), place = file.Formed ? file.Place(ship, at[0], at[1]) : null;
                double[] to = place != null ? flat(place[0], place[1]) : new[]
                {
                    leader.X + Mile * (ship.Station * Math.Sin(leader.Course) + ship.Beside * Math.Cos(leader.Course)),
                    leader.Y + Mile * (ship.Station * Math.Cos(leader.Course) - ship.Beside * Math.Sin(leader.Course)),
                };
                ship.Step(to, ship.Orders(to, leader.Speed), step);
                if (tick % 20 != 0) continue;
                // Off the way in the passage: from the leader's track, or for those ahead of it from the turns.
                if (CanalPilot.ToWay(way, at[0], at[1], out _) < 1 && Between(lats, lons, at))
                {
                    double off = Math.Min(Away(track, ship), Away(marks, ship));
                    if (off > ship.Worst) ship.Worst = off;
                }
                foreach (Hull other in others.Concat(new[] { leader }))
                    if (other != ship) nearest = Math.Min(nearest, Math.Sqrt(Math.Pow(other.X - ship.X, 2) + Math.Pow(other.Y - ship.Y, 2)) - (other.Length + ship.Length) / 2);
            }
        }
        double worst = others.Max(o => o.Worst);
        if (words) Console.WriteLine(way.Name + (back ? " back" : "") + ": off the way " + string.Join(" ", others.Select(o => o.Worst.ToString("0"))) + " m, nearest " + nearest.ToString("0") + " m");
        Check(formed == 1 && ended == 1, way.Name + ": one file, ended at sea (" + formed + ", " + ended + ")");
        Check(worst < 170, way.Name + (back ? " back" : "") + ": every ship on the leader's way, the worst " + worst.ToString("0") + " m off");
        Check(nearest > 60, way.Name + (back ? " back" : "") + ": no ship runs another down, the nearest " + nearest.ToString("0") + " m");
    }

    // Past the first turn and not past the last.
    static bool Between(double[] lats, double[] lons, double[] at)
    {
        int n = lats.Length - 1;
        CanalPilot.ToLeg(at[0], at[1], lats[0], lons[0], lats[1], lons[1], out double first);
        CanalPilot.ToLeg(at[0], at[1], lats[n - 1], lons[n - 1], lats[n], lons[n], out double last);
        double begin = CanalPilot.Nm(at[0], at[1], lats[0], lons[0]), end = CanalPilot.Nm(at[0], at[1], lats[n], lons[n]);
        return (first > 0 || begin > 1) && (last < 1 || end > 1);
    }

    static double Away(List<double[]> line, Hull ship)
    {
        double best = double.MaxValue;
        for (int i = line.Count - 1; i > Math.Max(0, line.Count - 500); i--)
        {
            double x = line[i][0] - line[i - 1][0], y = line[i][1] - line[i - 1][1], px = ship.X - line[i - 1][0], py = ship.Y - line[i - 1][1], size = x * x + y * y;
            double t = size == 0 ? 0 : Math.Max(0, Math.Min(1, (px * x + py * y) / size));
            best = Math.Min(best, Math.Sqrt((px - x * t) * (px - x * t) + (py - y * t) * (py - y * t)));
        }
        return best;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Bind(Assembly rt, Assembly game)
    {
        Type type = rt.GetType("Sest.RuntimeFixes.CanalWaypoints", true), api = rt.GetType("Sest.RuntimeFixes.Api", true);
        type.GetMethod("Bind", All).Invoke(null, new object[] { game });
        var order = (MethodInfo)type.GetField("setWaypoint", All).GetValue(null);
        // Harmony hands arguments over by name.
        foreach (ParameterInfo p in type.GetMethod("Ordered", All).GetParameters().Skip(1))
            Check(order.GetParameters().Any(q => q.Name == p.Name && q.ParameterType == p.ParameterType), "the order's " + p.Name);
        Check((string)order.GetParameters().Single(p => p.Name == "name").DefaultValue == "wp", "a player's order is a waypoint without a name of its own");
        Check(((MethodInfo)type.GetMethod("Tolerance", All).Invoke(null, new object[] { game })).ReturnType == typeof(float), "when a waypoint is reached");
        foreach (string name in new[] { "GoToRelativePoint", "GoToRelativeToStationPoint" })
        {
            MethodInfo update = game.GetType("SeaPower." + name, true).GetMethod("OnUpdate", All | BindingFlags.DeclaredOnly);
            Check(update != null && update.ReturnType == typeof(void) && update.GetParameters().Length == 0, name + " says where a ship of a formation steers");
        }
        MethodInfo turn = game.GetType("SeaPower.UnitFormation", true).GetMethod("PerformConsequetiveTurn", All);
        Check(turn != null && turn.GetParameters().Length == 0 && turn.ReturnType == typeof(void), "the ships' way round their leader");
        Check(game.GetType("SeaPower.GameMain", true).GetMethod("OnDestroy", All) != null, "a mission's end");

        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        // The hooks that go in without Unity; the others are on classes that ask it for its folders.
        MethodInfo hooks = api.GetMethod("Hooks", All);
        foreach (KeyValuePair<MethodInfo, string> hook in new Dictionary<MethodInfo, string>
        {
            { (MethodInfo)type.GetMethod("Tolerance", All).Invoke(null, new object[] { game }), "Reached" },
            { game.GetType("SeaPower.GoToRelativePoint").GetMethod("OnUpdate", All), "Following" },
            { game.GetType("SeaPower.GoToRelativeToStationPoint").GetMethod("OnUpdate", All), "Following" },
        }) { hooks.Invoke(null, new object[] { hook.Key, type, null, hook.Value, "test", null, null }); checks++; }

        // The turns it knows are the ones it sets.
        type.GetMethod("Use", All).Invoke(null, new object[] { true, true });
        var turns = (HashSet<long>)type.GetField("turns", All).GetValue(null);
        Check(turns.Count == CanalPilot.Ways(true, true).Sum(w => w.Lat.Length), "every turn is known by its place: " + turns.Count);
        type.GetMethod("Use", All).Invoke(null, new object[] { false, false });
        Check(turns != type.GetField("turns", All).GetValue(null) && ((HashSet<long>)type.GetField("turns", All).GetValue(null)).Count == 0, "both switches off: none");
    }
}
