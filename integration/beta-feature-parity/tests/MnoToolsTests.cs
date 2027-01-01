using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// MNO's own contacts window, strike planner and tactical map layers (owner,
// 27 Dec 2026). The arithmetic, sorting, timing, rings and switches first, with
// the shipped rule classes; then the plugin against the game given: the hooks,
// every member of the game that the new classes use, and the windows' markup
// (well formed, its names all there, its view models real public types).
// Args: flat references, candidate SEST.RuntimeFixes.dll, sest_runtime.ini
// [another Seapower-Scripts.dll to check the members against].
// No Unity and no Noesis runtime: how the windows look and feel is the PC test's.
static class MnoToolsTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly string[] New = { "MnoWindow", "ToolUi", "TacticalPicture", "ContactsWindow", "StrikePlanner", "StrikePanel", "StrikeMenu", "MapTools", "RangeMenu", "MnoTools", "AircraftGrouping", "SalvoSelect", "PalletRelease", "CostNames", "CostBoard" };
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static void Near(double a, double b, double by, string why) => Check(Math.Abs(a - b) <= by, why + ": " + a + " is not " + b);

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        Arithmetic(); Words(); Arcs(); Lists(); Timing(); RingsAndRadar(); MenuEntries(); FarRings(); Groups(); Salvo(); Switches(File.ReadAllLines(args[2]));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Hooks(rt, game);
        Markup(rt);
        Ranges(rt, args.Length > 3 ? args[3] : Path.Combine(refs, "Seapower-Scripts.dll"));
        int members = Members(args[1], refs, Path.Combine(refs, "Seapower-Scripts.dll"));
        Symbols(Path.Combine(refs, "Seapower-Scripts.dll"));
        if (args.Length > 3) { members += Members(args[1], refs, args[3]); Symbols(args[3]); }
        Console.WriteLine("MNO's own tools: " + checks + " checks passed (closest approach, intercept, sorting, strike timing, rings, switches; hooks, markup and " + members + " uses of the game's members" +
            (args.Length > 3 ? " on both builds" : "") + "); no Unity, no PC gameplay claim.");
    }

    static void Arithmetic()
    {
        Check(TacticalRules.Closest(0, 10, 0, -20, out double s, out double nm), "head-on closes"); Near(s, 1800, 0.1, "head-on time"); Near(nm, 0, 1e-9, "head-on range");
        Check(TacticalRules.Closest(3, 10, 0, -20, out s, out nm), "passing closes"); Near(nm, 3, 1e-9, "passing range");
        Check(!TacticalRules.Closest(0, 10, 0, 20, out s, out nm), "opening has no nearest to come"); Near(nm, 10, 1e-9, "opening: the range now");
        Check(!TacticalRules.Closest(0, 10, 0.1, 0.1, out _, out _), "alike motion has none");
        Near(TacticalRules.Intercept(0, 60, 0, 0, 600), 360, 0.01, "still target");
        Near(TacticalRules.Intercept(0, 60, 0, 300, 600), 720, 0.01, "tail chase");
        Near(TacticalRules.Intercept(0, 60, 0, -600, 600), 180, 0.01, "equal speeds, head-on");
        Check(double.IsNaN(TacticalRules.Intercept(0, 60, 0, 700, 600)), "a faster target opening is never caught");
        Check(double.IsNaN(TacticalRules.Intercept(0, 60, 0, 0, 0)), "no speed, no answer");
        double t = TacticalRules.Intercept(30, 40, 200, -100, 900) / 3600;
        Near(Math.Sqrt(Math.Pow(30 + 200 * t, 2) + Math.Pow(40 - 100 * t, 2)), 900 * t, 1e-6, "crossing target is met where it will be");
        for (double b = 0; b < 360; b += 7) { TacticalRules.Polar(b, 12, out double e, out double n); Near(TacticalRules.Bearing(e, n), b, 1e-6, "bearing there and back"); }
    }

    static void Words()
    {
        Check(TacticalRules.Degrees(359.7) == "000" && TacticalRules.Degrees(-5) == "355" && TacticalRules.Degrees(7) == "007" && TacticalRules.Degrees(double.NaN) == "", "bearings");
        Check(TacticalRules.Range(9.94) == "9.9" && TacticalRules.Range(9.96) == "10" && TacticalRules.Range(double.NaN) == "", "ranges");
        Check(TacticalRules.Clock(45) == "0:45" && TacticalRules.Clock(725) == "12:05" && TacticalRules.Clock(3725) == "1:02:05" && TacticalRules.Clock(-7) == "-0:07" && TacticalRules.Clock(double.NaN) == "?", "clock");
        Check(TacticalRules.Age(0) == "now" && TacticalRules.Age(42) == "42 s" && TacticalRules.Age(185) == "3 min" && TacticalRules.Age(3900) == "1 h 05" && TacticalRules.Age(double.NaN) == "", "ages");
        Check(TacticalRules.Feet(31249) == "31,200" && TacticalRules.Feet(243) == "240", "heights");
    }

    static void Arcs()
    {
        var u = TacticalRules.Union(new[] { new double[] { 0, 60 }, new double[] { 180, 60 } });
        Check(u.Count == 2 && u.Any(a => a[0] == 330 && a[1] == 390) && u.Any(a => a[0] == 150 && a[1] == 210), "an arc over the bow stays one arc");
        u = TacticalRules.Union(new[] { new double[] { 90, 200 }, new double[] { 270, 200 } });
        Check(u.Count == 1 && u[0][0] == 0 && u[0][1] == 360, "two sides that overlap make a whole ring");
        Check(TacticalRules.Union(new[] { new double[] { 0, 360 }, new double[] { 5, 10 } }).Count == 1, "one whole ring is enough");
        Check(TacticalRules.Union(new double[0][]).Count == 0, "no arc, no part");
        var ring = TacticalRules.Sector(0, 360, 5);
        Check(ring.All(p => p[1] == 5) && Math.Abs(ring[0][0] - ring[ring.Count - 1][0]) < 1e-9, "a ring closes");
        var sector = TacticalRules.Sector(330, 390, 5);
        Check(sector[0][1] == 0 && sector[sector.Count - 1][1] == 0 && sector.Skip(1).Take(sector.Count - 2).All(p => p[0] >= 329.9 || p[0] <= 30.1), "a sector runs out from the unit and back");
    }

    static void Lists()
    {
        ContactRow R(int track, double range, string name, ContactKind kind = ContactKind.Surface, ContactSide side = ContactSide.Unknown, bool live = true) =>
            new ContactRow { Track = track, Range = range, Name = name, Kind = kind, Side = side, Live = live };
        var rows = new List<ContactRow> { R(3, 20, "b"), R(1, double.NaN, ""), R(2, 5, "A"), R(4, 20, "c") };
        string Order() => string.Join(",", rows.Select(r => r.Track));
        ContactListRules.Sort(rows, ContactColumn.Range, false); Check(Order() == "2,3,4,1", "range, nearest first: " + Order());
        ContactListRules.Sort(rows, ContactColumn.Range, true); Check(Order() == "3,4,2,1", "range, farthest first, unknown still last: " + Order());
        ContactListRules.Sort(rows, ContactColumn.Name, false); Check(Order() == "2,3,4,1", "names: " + Order());
        ContactListRules.Sort(rows, ContactColumn.Track, true); Check(Order() == "4,3,2,1", "tracks: " + Order());
        foreach (ContactColumn c in Enum.GetValues(typeof(ContactColumn))) { ContactListRules.Sort(rows, c, false); ContactListRules.Sort(rows, c, true); }
        Check(rows.Count == 4, "every column sorts");
        var sub = R(9, 1, "", ContactKind.Submarine, ContactSide.Hostile, false);
        Check(ContactListRules.Shows(sub, 0, 0, true) && !ContactListRules.Shows(sub, 0, 0, false) && !ContactListRules.Shows(sub, 1 << 2, 0, true) && !ContactListRules.Shows(sub, 0, 1 << 1, true) && ContactListRules.Shows(sub, 1 << 1, 1 << 2, true), "filters");
        foreach (ContactKind k in Enum.GetValues(typeof(ContactKind))) Check(ContactListRules.Group(k) >= 0 && ContactListRules.Group(k) < ContactListRules.Groups.Length && ContactListRules.KindText(k).Length > 0, "kind " + k);
        Check(ContactListRules.FirstRow(1000, 18, 10, 8) == 2 && ContactListRules.FirstRow(0, 18, 0, 0) == 0 && ContactListRules.FirstRow(37, 18, 100, 8) == 2, "rows in view");
        Check(ContactListRules.Parse(ContactListRules.Encode(ContactColumn.Seen, true, 5, 9, false), out var s, out bool d, out int g, out int sd, out bool l) && s == ContactColumn.Seen && d && g == 5 && sd == 9 && !l, "choices kept");
        foreach (string bad in new[] { null, "", "1|99|0|0|0|1", "2|1|0|0|0|1", "1|1|0|64|0|1", "1|a|0|0|0|0" })
            Check(!ContactListRules.Parse(bad, out s, out d, out g, out sd, out l) && s == ContactColumn.Range && l, "a bad file gives the usual choices: " + bad);
    }

    static void Timing()
    {
        // Three flights together: the longest is ordered after the lead, all arrive at one time.
        var flights = new[] { 300.0, 120, 45 };
        var none = new[] { 0.0, 0, 0 };
        double t = StrikeRules.Arrival(1000, flights, none, 5);
        Near(t, 1305, 1e-9, "arrival");
        for (int i = 0; i < 3; i++) { double at = StrikeRules.OrderAt(t, 0, flights[i]); Check(at >= 1005 - 1e-9, "no order before the lead"); Near(at + flights[i], t, 1e-9, "arrives with the rest"); }
        // In turn, 10 s apart, the last one with the longest way.
        flights = new[] { 45.0, 120, 300 };
        var turn = Enumerable.Range(0, 3).Select(i => StrikeRules.Offset(i, true, 10)).ToArray();
        t = StrikeRules.Arrival(0, flights, turn, 5);
        Near(t, 285, 1e-9, "arrival in turn");
        for (int i = 0; i < 3; i++) Check(StrikeRules.OrderAt(t, turn[i], flights[i]) >= 5 - 1e-9, "in turn: no order before the lead");
        Check(double.IsNaN(StrikeRules.Arrival(0, new double[0], new double[0], 5)) && double.IsNaN(StrikeRules.Arrival(0, new[] { double.NaN }, new double[1], 5)), "nothing to time");
        Check(StrikeRules.After(true, 0, 2) == StrikeState.Ordered && StrikeRules.After(true, 1, 2) == StrikeState.Firing && StrikeRules.After(false, 1, 2) == StrikeState.Away && StrikeRules.After(true, 2, 2) == StrikeState.Away && StrikeRules.After(false, 0, 2) == StrikeState.NotFired, "what became of an order");
        Check(StrikeRules.Text(StrikeState.Waiting, 65, 0, 2, 0) == "fires in 1:05" && StrikeRules.Text(StrikeState.Away, 0, 1, 2, 0) == "1 of 2 away" && StrikeRules.Text(StrikeState.Away, 0, 2, 2, 12) == "away, late by 0:12", "states in words");
        Check(StrikeRules.TimeOfDay(86390, 40) == "00:01" && StrikeRules.TimeOfDay(50400, 125) == "14:02" && StrikeRules.TimeOfDay(-3600, 0) == "23:00" && StrikeRules.TimeOfDay(double.NaN, 0) == "?", "time of day");
        Near(StrikeRules.WholeMinute(50407, 0), 53, 1e-9, "next whole minute"); Near(StrikeRules.WholeMinute(50400, 60), 60, 1e-9, "already whole");
        Near(StrikeRules.Moved(500, 10, 400, 0), 1100, 1e-9, "later"); Check(StrikeRules.Moved(500, -10, 400, 50) > 400 && StrikeRules.Moved(86000, 60, 400, 0) == 86000, "never past, never a day");
        Check(StrikeRules.Step(3, -5, 60) == 0 && StrikeRules.Step(58, 5, 60) == 60, "steps stay in bounds");
        FlyIn();
    }

    // Aircraft that fly to a launch point first, and the plan's bars.
    static void FlyIn()
    {
        // 200 nm north of it, standing still; the weapon carries 100 nm, 480 kt, nose on.
        Check(StrikeRules.FlyIn(0, 200, 0, 0, 100, 2, 480, 0, out var w), "it can fly there");
        Near(w.Nm, 115, 0.1, "way to the launch"); Near(w.Seconds, 862.5, 1, "time to the launch"); Near(w.North, 130, 0.1, "the point lies farther in"); Near(w.East, 0, 1e-6, "straight on");
        Check(StrikeRules.FlyIn(0, 200, 0, 0, 100, 2, 480, 180, out var back), "nose away"); Near(back.Seconds - w.Seconds, 60, 1, "the turn takes a minute");
        // A crossing target is met where it will be: the launch is at the planned share of the reach.
        foreach (double course in new[] { 0.0, 90, 200, 315 })
        {
            Check(StrikeRules.FlyIn(-90, 160, 300, -60, 60, 1, 450, course, out w), "crossing target");
            double e = -90 + 300 * w.Seconds / 3600, n = 160 - 60 * w.Seconds / 3600, d = Math.Sqrt(e * e + n * n);
            Near(d - w.Nm, 60 * StrikeRules.LaunchShare, 0.5, "the launch is at its reach"); Near(TacticalRules.Bearing(w.East, w.North), TacticalRules.Bearing(e, n), 0.5, "towards where it will be");
            Check(w.PointNm > w.Nm, "the point is beyond the launch");
        }
        Check(!StrikeRules.FlyIn(0, 200, 0, 700, 100, 2, 480, 0, out _), "a target that outruns it");
        Check(!StrikeRules.FlyIn(0, 200, 0, 0, 0, 2, 480, 0, out _) && !StrikeRules.FlyIn(0, 200, 0, 0, double.NaN, 2, 480, 0, out _) && !StrikeRules.FlyIn(0, 200, 0, 0, 100, 2, 20, 0, out _) && !StrikeRules.FlyIn(0, 200, 0, 0, 5, 5, 480, 0, out _), "no reach, no speed, no room");
        Check(StrikeRules.FlyIn(0, 90, 0, 0, 100, 2, 480, 0, out w) && w.Nm == 5 && w.Seconds > 0, "just inside its reach");
        Check(StrikeRules.FuelLasts(100, 300) && !StrikeRules.FuelLasts(100, 210), "there and back");
        // Ship in range with 300 s of flight, aircraft that needs 900 s: the ship waits, the aircraft leaves at the lead.
        double need = StrikeRules.Need(600, 200), t = StrikeRules.Arrival(0, new[] { 300, need }, new double[2], 5);
        Near(t, 5 + need, 1e-9, "the aircraft sets the time"); Check(t - need >= 5 - 1e-9 && t - 300 > 500 && t - 200 > t - need + 600, "order of events");
        var bar = StrikeRules.Bar(0, 100, 600, 800, 1000);
        Near(bar[0], 0.1, 1e-9, "waits"); Near(bar[1], 0.5, 1e-9, "flies"); Near(bar[2], 0.2, 1e-9, "weapon"); Near(bar[3], 0.2, 1e-9, "rest");
        bar = StrikeRules.Bar(0, double.NaN, 600, 800, 800); Check(bar[1] == 0 && bar[0] == 0.75 && bar[3] == 0, "no flight in between");
        foreach (var b in new[] { StrikeRules.Bar(700, 100, 600, 800, 1000), StrikeRules.Bar(5, double.NaN, double.NaN, 9, 20), StrikeRules.Bar(5, 1, 2, 3, 4) }) { Near(b.Sum(), 1, 1e-9, "shares"); Check(b.All(x => x >= 0), "no negative share"); }
        Check(StrikeRules.Reach(1, 1, 0, "") == "in range" && StrikeRules.Reach(12, 10, 2, "") == "10 in range" && StrikeRules.Reach(4, 4, 0, "") == "all in range" && StrikeRules.Reach(4, 0, 4, "38 nm short") == "38 nm short" && StrikeRules.Reach(2, 0, 0, "") == "out of range", "reach in words");
        Check(StrikeRules.Rounds(1, -1, 4) == 1 && StrikeRules.Rounds(4, 1, 4) == 4 && StrikeRules.Rounds(2, 1, 4) == 3 && StrikeRules.Rounds(1, 1, 0) == 1, "rounds stay within what is aboard");
        Check(StrikeRules.Done(StrikeState.LeftOut) && !StrikeRules.Done(StrikeState.Flying), "states that end");
    }

    static void RingsAndRadar()
    {
        MapToolsRules.Weapon W(string n, int target, double nm, params double[][] arcs) => new MapToolsRules.Weapon { Name = n, Target = target, Nm = nm, Arcs = arcs.ToList() };
        var rings = MapToolsRules.Rings(new[] { W("short", 0, 10), W("long", 0, 90), W("gun", 1, 13, new double[] { 0, 270 }), W("none", 2, 0) }, 90, false);
        Check(rings.Count == 2 && rings[0].Label == "long 90 nm" && rings[0].Parts.Count == 1, "the farthest weapon of each kind");
        Check(rings[1].Parts.Count == 1 && Math.Abs(rings[1].LabelBearing - 90) < 1e-6, "a gun forward points where the ship heads");
        Check(MapToolsRules.Rings(new[] { W("x", 0, 5) }, 0, true)[0].Style == MapToolStyle.Known, "a contact's ring has its own look");
        Check(MapToolsRules.Radar("r", 200, 20, 0).Nm == 20 && MapToolsRules.Radar("r", 15, 20, 0).Nm == 15 && MapToolsRules.Radar("r", 0, 20, 0) == null, "radar: range or horizon");
        Check(MapToolsRules.Parse(MapToolsRules.Encode(new[] { true, false, true })).SequenceEqual(new[] { true, false, true }) && MapToolsRules.Parse("junk").All(x => !x), "layers kept, off at first");
    }

    // The right-click menu's lists, and the rings of one entry.
    static void MenuEntries()
    {
        MapToolsRules.Weapon W(string n, int target, double nm, params double[][] arcs) => new MapToolsRules.Weapon { Name = n, Target = target, Nm = nm, Arcs = arcs.ToList() };
        var e = MapToolsRules.Entries(new[] { W("gun", 1, 13, new double[] { 0, 270 }), W("SAM", 0, 90), W("gun", 1, 13, new double[] { 180, 270 }), W("", 0, 5), W("none", 0, 0), W("far", 0, double.PositiveInfinity) });
        Check(e.Count == 2 && e[0].Name == "SAM" && e[1].Name == "gun" && e[1].Arcs.Count == 2 && MapToolsRules.Text(e[1]) == "gun 13 nm", "one entry a name, the farthest first");
        Check(MapToolsRules.One(e[1], 0, false, 0).Parts.Count == 1 && MapToolsRules.One(e[1], 0, false, 0).Parts[0].All(q => q[1] == 13), "a gun fore and one aft make a whole ring");
        foreach (var pair in new[] { new[] { W("r", 3, 40, new double[] { 0, 90 }), W("r", 3, 60) }, new[] { W("r", 3, 60), W("r", 3, 40, new double[] { 0, 90 }) } })
        {
            var m = MapToolsRules.Entries(pair);
            Check(m.Count == 1 && m[0].Nm == 60 && m[0].Arcs.Count == 0, "one that sees all round makes the entry all round");
        }
        var given = W("one", 0, 5, new double[] { 0, 90 });
        MapToolsRules.Entries(new[] { given, W("one", 0, 5, new double[] { 90, 90 }) });
        Check(given.Arcs.Count == 1, "the lists given stay as they were");
        Check(MapToolsRules.View(-181, 181, 40) == null && MapToolsRules.View(-180, 180, 40) == null, "all round has no arc");
        var v = MapToolsRules.View(-60, 60, 350); Check(v[0] == 350 && v[1] == 120, "a view ahead turns with its mount");
        v = MapToolsRules.View(0, 90, 0); Check(v[0] == 45 && v[1] == 90, "a view to starboard");
        v = MapToolsRules.View(120, -120, 0); Check(v[0] == 180 && v[1] == 120, "a view over the stern");
        Check(MapToolsRules.One(W("r", 3, 9), 0, true, 0).Style == MapToolStyle.Radar && MapToolsRules.One(W("s", 4, 9), 0, true, 0).Style == MapToolStyle.Sonar && MapToolsRules.One(W("w", 1, 9), 0, true, 0).Style == MapToolStyle.Known && MapToolsRules.One(W("w", 1, 9), 0, false, 0).Style == MapToolStyle.Surface, "looks");
    }

    // A ballistic missile's ring (3,900 nm) on a map zoomed in stopped the game
    // for half a minute a frame (30 Dec 2026): lines are cut to the map's view.
    static void FarRings()
    {
        const double W = 2560, H = 1440, Beyond = 20;
        // The points written, and how long all lines together are.
        (int Points, double Length) Draw(IList<double[]> ring, StormMapGeometry.Project project)
        {
            var sb = new System.Text.StringBuilder();
            StormMapGeometry.AppendClipped(sb, ring, project, -Beyond, -Beyond, W + Beyond, H + Beyond);
            double length = 0, px = 0, py = 0; int points = 0;
            var words = sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i += 2)
            {
                var xy = words[i + 1].Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Check((words[i] == "M" || words[i] == "L" && points > 0) && xy[0] >= -Beyond - 0.1 && xy[0] <= W + Beyond + 0.1 && xy[1] >= -Beyond - 0.1 && xy[1] <= H + Beyond + 0.1, "every point is in the view: " + words[i] + " " + words[i + 1]);
                if (words[i] == "L") length += Math.Sqrt((xy[0] - px) * (xy[0] - px) + (xy[1] - py) * (xy[1] - py));
                px = xy[0]; py = xy[1]; points++;
            }
            return (points, length);
        }
        foreach (double nm in new double[] { 20, 250, 3900, 8100 })
            foreach (double zoom in new[] { 0.1, 1, 7.8, 60, 2000 })
                foreach (double off in new[] { 0, nm * zoom })
                {
                    var ring = TacticalRules.Sector(0, 360, nm).Select(q => { TacticalRules.Polar(q[0], q[1], out double e, out double n); return new[] { e, n }; }).ToList();
                    var d = Draw(ring, (double e, double n, out double x, out double y) => { x = W / 2 + e * zoom - off; y = H / 2 - n * zoom; return true; });
                    Check(d.Length <= 4 * (W + H), nm + " nm at " + zoom + " px a mile: " + d.Length + " px of line");
                    if (off > 0) Check(d.Points >= 2, nm + " nm at " + zoom + " px a mile: its edge is drawn where it crosses the view");
                    else if (nm * zoom > 1600) Check(d.Points == 0, nm + " nm at " + zoom + " px a mile: nothing to draw round the view");
                    else if (nm * zoom < H / 2) Check(d.Points == ring.Count && Math.Abs(d.Length - 2 * Math.PI * nm * zoom) < 0.01 * d.Length + 2, nm + " nm at " + zoom + " px a mile: a whole ring in view stays whole");
                }
        var line = new[] { new double[] { 0, 0 }, new double[] { 100, 0 }, new double[] { 200, 0 }, new double[] { 300, 0 }, new double[] { 400, 0 } };
        Check(Draw(line, (double a, double b, out double x, out double y) => { x = a == 200 ? double.NaN : a; y = b; return true; }).Length == 200, "a point that is no number breaks the line");
        Check(Draw(line, (double a, double b, out double x, out double y) => { x = a == 200 ? double.PositiveInfinity : a; y = b; return true; }).Length == 200, "so does an endless one");
        Check(Draw(line, (double a, double b, out double x, out double y) => { x = a; y = b; return a != 200; }).Length == 200, "so does one behind the globe");
        Check(Draw(new[] { new double[] { -5000, 700 }, new double[] { 5000, 700 } }, (double a, double b, out double x, out double y) => { x = a; y = b; return true; }).Length == W + 2 * Beyond, "a line across the view is cut at both sides");

        Check(!MapToolsRules.OnGlobe(18, 200) && !MapToolsRules.OnGlobe(-60, 1000) && MapToolsRules.OnGlobe(18, 3900) && MapToolsRules.OnGlobe(80, 600) && MapToolsRules.OnGlobe(-80, 600), "rings far out or over a pole are drawn on the globe");
        for (double b = 0; b < 360; b += 15)
        {
            StormMapGeometry.Destination(18, 109, b, 8100, out double lat, out double lon);
            Check(Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180 && Math.Abs(StormMapGeometry.DistanceNm(18, 109, lat, lon) - 8100) < 1, "over the pole the ring keeps its distance");
        }
    }

    // Several weapons in flight, one new target.
    static void Salvo()
    {
        Check(!SalvoSelectRules.IsBox(10, 10, 14, 7) && SalvoSelectRules.IsBox(10, 10, 10, 30) && SalvoSelectRules.IsBox(10, 10, 2, 10), "a click or a box");
        Check(SalvoSelectRules.Inside(5, 5, 10, 10, 0, 0) && SalvoSelectRules.Inside(5, 5, 0, 10, 10, 0) && !SalvoSelectRules.Inside(11, 5, 10, 10, 0, 0), "a box drawn in any direction");
        Check(SalvoSelectRules.Takes(true, true, false, false) && SalvoSelectRules.Takes(true, false, true, false) && SalvoSelectRules.Takes(true, false, false, true) && !SalvoSelectRules.Takes(true, false, false, false) && !SalvoSelectRules.Takes(false, true, true, true), "only weapons that can take a target");
        Check(SalvoSelectRules.Picked(14, 0) == "14 weapons selected: right-click a target" && SalvoSelectRules.Picked(1, 3) == "1 weapon selected (3 more can't be retargeted): right-click a target" && SalvoSelectRules.Picked(0, 0) == "None of your weapons in flight there" && SalvoSelectRules.Picked(0, 4) == "Those 4 weapons can't take a new target", "what was selected");
        Check(SalvoSelectRules.Ordered(14, 14, false) == "14 weapons sent to the new target" && SalvoSelectRules.Ordered(12, 14, true) == "12 of 14 sent to that point" && SalvoSelectRules.Ordered(0, 3, false) == "None of the 3 could be sent to the new target", "what became of the order");
    }

    static void Groups()
    {
        Check(AircraftGroupingRules.Wide(true, 4, true, false), "a flight groups");
        Check(!AircraftGroupingRules.Wide(false, 4, true, false), "off: the game's own distance");
        Check(!AircraftGroupingRules.Wide(true, 1, true, false), "a single aircraft stays as it is");
        Check(!AircraftGroupingRules.Wide(true, 4, false, false), "a formation with a ship stays as it is");
        Check(!AircraftGroupingRules.Wide(true, 4, true, true), "a selected wingman opens the flight");
        Near(AircraftGroupingRules.Reach("110"), 110, 0, "distance"); Near(AircraftGroupingRules.Reach(""), 110, 0, "no distance given");
        Near(AircraftGroupingRules.Reach("-5"), 110, 0, "a wrong distance"); Near(AircraftGroupingRules.Reach("10"), 39.375, 0, "never nearer than the game's own"); Near(AircraftGroupingRules.Reach("9999"), 200, 0, "a limit");
        Check(AircraftGroupingRules.Choice(null, true) && !AircraftGroupingRules.Choice(null, false) && AircraftGroupingRules.Choice("1\n", false) && !AircraftGroupingRules.Choice("0", true), "the saved choice wins");
    }

    // What the grouping reaches by name, and that its copy of the game's symbol
    // description leaves no member out.
    static void Symbols(string gamePath)
    {
        using var game = AssemblyDefinition.ReadAssembly(gamePath);
        TypeDefinition T(string n) => game.MainModule.GetType("SeapowerUI." + n);
        Check(T("MapUnitViewModel").Fields.Any(f => f.Name == "IconLabel" && f.FieldType.Name == "MapLabelCandidate"), "MapUnitViewModel.IconLabel in " + gamePath);
        Check(T("MapLabelCandidate").Properties.Any(p => p.Name == "Descriptor" && p.SetMethod != null && p.PropertyType.Name == "MapLabelDescriptor"), "MapLabelCandidate.Descriptor in " + gamePath);
        var d = T("MapLabelDescriptor");
        var has = d.Fields.Where(f => !f.IsStatic && !f.IsPrivate).Select(f => f.Name).Concat(d.Properties.Select(p => p.Name)).OrderBy(n => n, StringComparer.Ordinal);
        string expected = "AnchorRadius,Compose,ConnectorCeilingLayer,ConnectorTemplate,ConnectorTemplateKey,IsIcon,KernelReach,Lines,MinPixels,Policy,PreferredSide";
        Check(string.Join(",", has) == expected, "members of MapLabelDescriptor in " + gamePath + ": " + string.Join(",", has));
    }

    static void Switches(string[] ini)
    {
        Check(MnoToolsRules.On("1", false) && !MnoToolsRules.On("1", true) && MnoToolsRules.On("2", true) && !MnoToolsRules.On("0", false), "switches");
        bool Key(string k) => k.Length == 1 || k.StartsWith("F");
        var c = MnoToolsRules.Parse(" ctrl + F6", Key);
        Check(c != null && c.Ctrl && !c.Shift && c.Key == "F6" && MnoToolsRules.Text(c) == "Ctrl+F6", "a key");
        foreach (string bad in new[] { "none", "", "Ctrl+", "F6+F7", null }) Check(MnoToolsRules.Parse(bad, Key) == null, "no key: " + bad);
        Check(MnoToolsRules.Hint(null, null) == null && MnoToolsRules.Hint("A", "B") == "MNO: A opens the contacts window, B the strike planner.", "hint");
        foreach (string line in new[] { "ContactsWindow=1", "ContactsWindowKey=Ctrl+F6", "StrikePlanner=1", "StrikePlannerKey=Ctrl+F8", "MapTools=1", "AircraftGrouping=1", "AircraftGroupingPixels=110", "SalvoSelect=1", "PalletRelease=1", "PalletTargets=1" }) Check(ini.Contains(line), "sest_runtime.ini holds " + line);
    }

    static void Hooks(Assembly rt, Assembly game)
    {
        foreach (string name in new[] { "MnoTools", "MapTools", "RangeMenu", "StrikeMenu", "SalvoSelect", "PalletRelease" })
        {
            var type = rt.GetType("Sest.RuntimeFixes." + name, true);
            var plan = (Array)type.GetMethod("Plan", All).Invoke(null, new object[] { game });
            Check(plan.Length > 0, name + " hooks something");
            foreach (object h in plan)
            {
                var t = h.GetType();
                var target = (MethodBase)t.GetField("Target", All).GetValue(h);
                Check(target != null && target.GetMethodBody() != null, name + " target");
                foreach (string f in new[] { "Before", "After" })
                {
                    string callback = (string)t.GetField(f, All).GetValue(h);
                    if (callback != null) Check(type.GetMethod(callback, All) != null, name + "." + callback);
                }
            }
        }
    }

    // The one game method that differs between the builds is found by its shape.
    static void Ranges(Assembly rt, string gamePath)
    {
        rt.GetType("Sest.RuntimeFixes.TacticalPicture", true).GetMethod("Bind", All).Invoke(null, null);
        using var game = AssemblyDefinition.ReadAssembly(gamePath);
        var m = game.MainModule.GetType("SeaPower.ObjectBase").Methods.Where(x => x.Name == "GetMaxEngagementRanges").ToList();
        Check(m.Count == 1 && m[0].Parameters.Take(5).Select(p => p.ParameterType.Name).SequenceEqual(new[] { "ObjectBase", "Ammunition", "Boolean", "Boolean", "Boolean" }) && m[0].Parameters.Skip(5).All(p => p.IsOptional), "GetMaxEngagementRanges in " + gamePath);
    }

    static void Markup(Assembly rt)
    {
        string window = (string)rt.GetType("Sest.RuntimeFixes.MnoWindow", true).GetMethod("Markup", All).Invoke(null, null);
        var doc = XDocument.Parse(window);
        XNamespace p = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var templates = doc.Root.Elements(p + "DataTemplate").ToList();
        Check(templates.Count == 2, "a template for each window");
        foreach (var t in templates)
        {
            string name = ((string)t.Attribute("DataType")).Replace("{x:Type sest:", "").TrimEnd('}');
            var model = rt.GetType("Sest.RuntimeFixes." + name, true);
            Check(model.IsPublic && model.GetProperty("Title") != null && model.GetConstructor(Type.EmptyTypes) != null, "view model " + name);
            Check(t.ToString().Contains("{Binding Title}") && t.ToString().Contains("SestToolHost"), "template " + name);
        }
        foreach (string type in new[] { "ContactsWindow", "StrikePanel", "ToolUi" })
            foreach (var f in rt.GetType("Sest.RuntimeFixes." + type, true).GetFields(All).Where(f => f.IsLiteral && f.Name.EndsWith("Xaml")))
            {
                var x = XDocument.Parse((string)f.GetRawConstantValue());
                Check(x.Root.Name.Namespace == p, type + "." + f.Name + " is well formed");
                foreach (var g in x.Descendants().Where(e => e.Attribute("Grid.Column") != null))
                {
                    var grid = g.Ancestors(p + "Grid").First();
                    Check((int)g.Attribute("Grid.Column") < grid.Element(p + "Grid.ColumnDefinitions").Elements().Count(), type + "." + f.Name + " columns");
                }
                var names = x.Descendants().Select(e => (string)e.Attribute("Name")).Where(n => n != null).ToList();
                Check(names.Count == names.Distinct().Count(), type + "." + f.Name + " names once each");
            }
        // Every name the code looks for is in the markup of its class.
        using var asm = AssemblyDefinition.ReadAssembly(rt.Location);
        foreach (string type in new[] { "ContactsWindow", "StrikePanel" })
        {
            var fields = rt.GetType("Sest.RuntimeFixes." + type, true).GetFields(All).Where(f => f.IsLiteral && f.Name.EndsWith("Xaml")).Select(f => (string)f.GetRawConstantValue()).ToList();
            int looked = 0;
            foreach (var m in Methods(asm.MainModule.GetType("Sest.RuntimeFixes." + type)))
                foreach (var i in m.Body.Instructions.Where(i => i.OpCode.Code == Code.Call && ((MethodReference)i.Operand).Name == "Find" && ((MethodReference)i.Operand).DeclaringType.Name == "ToolUi"))
                {
                    if (i.Previous.OpCode.Code != Code.Ldstr) continue;
                    looked++;
                    Check(fields.Any(x => x.Contains(" Name='" + i.Previous.Operand + "'")), type + " finds " + i.Previous.Operand);
                }
            Check(looked >= 6, type + ": names looked for");
        }
    }

    static IEnumerable<MethodDefinition> Methods(TypeDefinition t) => t.Methods.Where(m => m.HasBody).Concat(t.NestedTypes.SelectMany(Methods));

    // Every game member the new classes use, resolved in the game file given.
    static int Members(string candidate, string refs, string gamePath)
    {
        using var game = AssemblyDefinition.ReadAssembly(gamePath, new ReaderParameters { AssemblyResolver = Resolver(refs) });
        using var asm = AssemblyDefinition.ReadAssembly(candidate, new ReaderParameters { AssemblyResolver = Resolver(refs) });
        var seen = new HashSet<string>();
        var missing = new List<string>();
        foreach (string type in New)
        {
            var t = asm.MainModule.GetType("Sest.RuntimeFixes." + type);
            Check(t != null, "class " + type);
            foreach (var m in Methods(t))
                foreach (var i in m.Body.Instructions)
                {
                    if (!(i.Operand is MemberReference r) || r is TypeReference) continue;
                    var d = r.DeclaringType?.GetElementType();
                    if (d == null || d.Scope.Name != "Seapower-Scripts") continue;
                    if (!seen.Add(r.FullName)) continue;
                    var home = game.MainModule.GetType(d.FullName);
                    Check(home != null, "type " + d.FullName);
                    // Generic ones are matched by name and number of arguments: their types read "!0" here.
                    bool loose = r.DeclaringType.IsGenericInstance || r is GenericInstanceMethod;
                    bool ok = false;
                    for (var h = home; h != null && !ok; h = h.BaseType?.Resolve())
                        ok = r is FieldReference f ? h.Fields.Any(x => x.Name == f.Name && (loose || x.FieldType.FullName == f.FieldType.FullName))
                            : h.Methods.Any(x => x.Name == r.Name && (loose ? x.Parameters.Count == ((MethodReference)r).Parameters.Count : x.ReturnType.FullName == ((MethodReference)r).ReturnType.FullName &&
                                x.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(((MethodReference)r).Parameters.Select(p => p.ParameterType.FullName))));
                    checks++;
                    if (!ok) missing.Add(r.FullName);
                }
        }
        Check(missing.Count == 0, "not in " + gamePath + ":\n  " + string.Join("\n  ", missing));
        Check(seen.Count > 60, "the new classes use the game (" + seen.Count + ")");
        return seen.Count;
    }

    static DefaultAssemblyResolver Resolver(string refs) { var r = new DefaultAssemblyResolver(); r.AddSearchDirectory(refs); return r; }
}
