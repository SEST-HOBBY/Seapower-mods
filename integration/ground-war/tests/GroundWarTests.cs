using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mno.Ground;

// The ground war's rules without the game: the real roads, railways and places
// of pack/, GCO's own bases, and a world that answers as the campaign would.
//   GroundWarTests.exe <ground-war folder> <campaign.json> [part]
internal static class GroundWarTests
{
    private sealed class TestWorld : IWorld
    {
        internal readonly List<Place> All = new List<Place>();
        internal readonly Dictionary<string, string> Sides = new Dictionary<string, string>(), Owner = new Dictionary<string, string>();
        internal readonly List<string> Said = new List<string>();
        internal int Stops; internal GroundWar War; internal DateTime Now;
        public string Seed { get; set; } = "test";
        public IReadOnlyList<Place> Bases => All;
        public string SideOf(string nation) => nation != null && Sides.TryGetValue(nation, out string s) ? s : null;
        public string HolderOf(Place p) => Owner.TryGetValue(p.Id, out string s) ? s : SideOf(p.Nation);
        public string Ground(double lat, double lon, string nation) => SideOf(nation);
        internal Func<double, double, string, bool> Line = (lat, lon, side) => false;
        public bool Army(double lat, double lon, string side) => Line(lat, lon, side);
        public double Garrison(Place p) => p.Kind == "NavalBase" ? 3 : p.Kind == "AirBase" ? 2 : 1;
        public int Guns(double lat, double lon, string side)
        {
            int n = 0; foreach (var b in All) if (b.Kind == "AirBase" && Math.Abs(b.Lat - lat) < 4.6 && GroundRoads.Km(lat, lon, b.Lat, b.Lon) < 500) n += HolderOf(b) == side ? -1 : 2;
            return Math.Max(0, Math.Min(6, n / 2));
        }
        public bool Handles(GroundWar.Mission m, Place at) => false;
        public void Captured(Place p, string side, GroundWar.Mission m) => Owner[p.Id] = side;
        public void Lost(Place p, string side, string why) => Owner.Remove(p.Id);
        public void Tell(string side, string what, Place at, double lat, double lon, bool stop) { Said.Add(War.Ticked.ToString("dd HH") + " " + side + (stop ? " STOP " : " ") + what); if (stop && side == "blue") Stops++; }
    }

    private static GroundRoads roads, rails; private static List<Place> places; private static string campaign, folder; private static int failed, passed;
    private static void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAILED: " + what); } }
    private static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    private static GroundSim Sim(out TestWorld w, string seed = "test", int enemy = 0, int allies = 0)
    {
        w = new TestWorld { Seed = seed, War = new GroundWar { Enemy = enemy, Allies = allies } };
        foreach (Match s in Regex.Matches(campaign, "\"id\":\\s*\"(blue|red)\",[^\\[\\]{}]*?\"nations\":\\s*\\[([^\\]]*)\\]")) foreach (Match n in Regex.Matches(s.Groups[2].Value, "\"(\\w+)\"")) w.Sides[n.Groups[1].Value] = s.Groups[1].Value;
        foreach (Match b in Regex.Matches(campaign, "\"id\":\\s*\"([^\"]+)\",\\s*\"name\":\\s*\"([^\"]+)\",\\s*\"side\":\\s*\"(\\w+)\",\\s*\"nation\":\\s*\"(\\w+)\",\\s*\"kind\":\\s*\"(AirBase|NavalBase|Port)\",\\s*\"lat\":\\s*([-\\d.]+),\\s*\"lon\":\\s*([-\\d.]+)"))
            w.All.Add(new Place { Base = true, Id = b.Groups[1].Value, Name = b.Groups[2].Value, Nation = b.Groups[4].Value, Kind = b.Groups[5].Value, Lat = D(b.Groups[6].Value), Lon = D(b.Groups[7].Value) > 180 ? D(b.Groups[7].Value) - 360 : D(b.Groups[7].Value), Runway = b.Groups[5].Value == "AirBase" ? 2500 : 0, Worth = 6 });
        return new GroundSim(roads, rails, places, w, w.War);
    }

    private static readonly DateTime Start = new DateTime(2028, 5, 1);
    private static Place P(GroundSim s, string name) => s.World.Bases.Concat(places).First(p => p.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);

    private static int Main(string[] a)
    {
        string pack = Path.Combine(a[0], "pack");
        folder = pack; roads = GroundRoads.Read(File.ReadAllBytes(Path.Combine(pack, "roads.bin"))); rails = GroundRoads.Read(File.ReadAllBytes(Path.Combine(pack, "rail.bin"))); places = Place.Read(File.ReadAllText(Path.Combine(pack, "places.tsv"))); campaign = File.ReadAllText(a[1]);
        var parts = new Dictionary<string, Action> { ["files"] = Files, ["rules"] = Rules, ["convoy"] = Convoy, ["army"] = Army, ["supply"] = Supplied, ["drop"] = Dropped, ["record"] = Record, ["month"] = Month, ["pace"] = Paced, ["map"] = Mapped, ["bridges"] = Bridges, ["battalions"] = Battalions };
        foreach (var p in parts) if (a.Length < 3 || a[2] == p.Key) { var t = System.Diagnostics.Stopwatch.StartNew(); try { p.Value(); } catch (Exception ex) { Check(false, p.Key + ": " + ex); } Console.WriteLine(p.Key + " " + t.ElapsedMilliseconds + " ms"); }
        Console.WriteLine(failed == 0 ? "ground war: all " + passed + " checks passed" : failed + " checks failed");
        return failed == 0 ? 0 : 1;
    }

    private static void Files()
    {
        var s = Sim(out var w);
        Check(roads.Roads.Length > 60000 && rails.Roads.Length > 20000 && places.Count > 4000, "the network and the places are there");
        Check(w.All.Count > 250 && w.Sides.Count == 44, "the campaign's bases and nations are read: " + w.All.Count + ", " + w.Sides.Count);
        Check(places.All(p => w.SideOf(p.Nation) != null), "every place belongs to a nation of the campaign");
        Check(places.Select(p => p.Id).Distinct().Count() == places.Count, "no id twice");
        int road = places.Count(p => s.Spot(p) != null); Console.WriteLine("  a road within " + GroundSim.OffRoadKm + " km: " + road + " of " + places.Count + "; a railway within " + GroundSim.StationKm + " km: " + places.Count(p => s.Spot(p, true) != null));
        Check(road > places.Count * 0.7, "most places have a road");
    }

    // The roads as the map draws them: all of them once, in few lines.
    private static void Mapped()
    {
        var tiles = new RoadTiles(roads);
        double Length(RoadTiles.Line l) { double km = 0; for (int i = 1; i < l.Lat.Length; i++) km += GroundRoads.Km(l.Lat[i - 1], l.Lon[i - 1], l.Lat[i], l.Lon[i]); return km; }
        double all = 0; var whole = RoadTiles.Around(2, 0, 0, 90, 180); foreach (int q in whole) all += tiles.Of(2, q).Sum(Length);
        double want = 0; foreach (var r in roads.Roads) for (int i = 1; i < r.Lat.Length; i++) want += GroundRoads.Km(r.Lat[i - 1], r.Lon[i - 1], r.Lat[i], r.Lon[i]);
        Check(Math.Abs(all / want - 1) < 0.01, "every road is drawn once: " + all.ToString("#,0") + " of " + want.ToString("#,0") + " km");
        Check(RoadTiles.Level(10, true) == -1 && RoadTiles.Level(30, true) == 0 && RoadTiles.Level(200, false) == 1 && RoadTiles.Level(200, true) == 2, "levels");
        foreach (var (name, lat, lon) in new[] { ("Europe", 50.0, 15.0), ("the United States", 39.0, -90.0), ("Japan", 36.0, 138.0) })
            foreach (double ppd in new[] { 22.0, 80, 150, 300 })
            {
                int level = RoadTiles.Level(ppd, true); var t = System.Diagnostics.Stopwatch.StartNew();
                var lines = RoadTiles.Around(level, lat, lon, 1080 / 2 / ppd, 1920 / 2 / ppd).SelectMany(q => tiles.Of(level, q)).ToList();
                Console.WriteLine("  " + name + " at " + ppd + " px a degree: " + lines.Count + " lines, " + lines.Sum(l => l.Lat.Length) + " points, " + t.ElapsedMilliseconds + " ms");
                Check(lines.Count > 0 && lines.Count < GroundRoadsShown, name + " at " + ppd + ": " + lines.Count + " lines");
            }
    }
    private const int GroundRoadsShown = 3000;

    // An army across the roads: nothing drives through, a drop goes over it, and the supply road is closed too.
    private static void Army()
    {
        var s = Sim(out var w); Place from = P(s, "Gdynia"), to = P(s, "Khrabrovo"), air = P(s, "Lask");
        bool there = true; w.Line = (lat, lon, side) => there && side == "red" && lat > 54.2 && lat < 55.3 && lon > 19 && lon < 23.5 && GroundRoads.Km(lat, lon, to.Lat, to.Lon) > 25; // also the way round through Lithuania
        var road = s.Look(from, to, "blue", "road", 2, 0, 0, Start);
        Check(road.No != null && road.No.Contains("army"), "an army closes the road: " + road.No);
        Check(s.Look(air, to, "blue", "drop", 2, 0, 1, Start).No == null, "but not the sky: " + s.Look(air, to, "blue", "drop", 2, 0, 1, Start).No);
        Check(s.Look(air, to, "blue", "drop", 2, 0, 1, Start).Share < 0.2 || !s.Feed(to, "blue").How.Contains("road"), "behind it nothing comes by road: " + s.Feed(to, "blue").How);
        double weak = s.Stand(to); w.Line = (lat, lon, side) => side == "red" && lat > 54.2 && lat < 55 && lon > 19 && lon < 23.5; Check(s.Stand(to) == weak + GroundSim.ArmyNear, "an army on the spot joins in");
        w.Line = (lat, lon, side) => false;
        Check(s.Look(from, to, "blue", "road", 2, 0, 0, Start.AddHours(7)).No == null, "once it has gone the road is open");
    }

    // What the page offers to strike, and what a strike does to the army that needs the bridge.
    private static void Bridges()
    {
        var s = Sim(out var w); var from = w.All.First(b => b.Name.StartsWith("Lask", StringComparison.Ordinal)); var line = new List<(double, double)> { (54.05, 22.9), (52.1, 23.4) };
        w.War.Ticked = Start; var a = s.Supply("baltic", "Baltic", "blue", line, Start); var t = System.Diagnostics.Stopwatch.StartNew(); var all = s.Crossings("red", Start, 24);
        Console.WriteLine("  the army's roads: " + string.Join(", ", a.Ways.Select(x => x.Km.ToString("0") + " km, " + x.Crossed.Count + " bridges")) + "; first to strike " + string.Join("; ", all.Take(3).Select(c => c.Span.Name + " (" + c.Why + ")")) + ", " + t.ElapsedMilliseconds + " ms");
        Check(a.Ways.Count == 2 && a.Wait == 0 && all.Count > 2 && all.All(c => !c.Ours && a.Ways.Any(x => x.Crossed.Contains(c.Key))), "the bridges behind an army are known");
        var big = all.OrderByDescending(c => c.Span.Wide).First(); string said = s.Hit(big.Key, GroundWar.BreakWeight(big.Span.Wide) * 0.4, false, "red", Start, out bool down);
        Check(!down && w.War.Down.Count == 0 && said == "hit, but it still carries", "too light a strike leaves it standing");
        w.War.Targets.Add(new KeyValuePair<int, string>(big.Key, "red")); said = s.Hit(big.Key, GroundWar.BreakWeight(big.Span.Wide), false, "red", Start, out down);
        Check(down && w.War.Targets.Count == 0 && said.StartsWith("down until about ", StringComparison.Ordinal) && w.Said.Count == 1 && w.Said[0].Contains("blue"), "a strike brings it down, and the other side hears of it: " + said + " / " + string.Join(" / ", w.Said));
        foreach (int n in a.Ways.SelectMany(x => x.Crossed).Distinct().Where(n => roads.Spans[n].Wide >= 2 && n != big.Key)) w.War.Break(n, roads.Spans[n].Wide, 1, "red", false, Start);
        var b = s.Supply("baltic", "Baltic", "blue", line, Start.AddHours(6)); Console.WriteLine("  with " + w.War.Down.Count + " bridges down " + b.Wait.ToString("0.0") + " hours more, " + Math.Round(100 * Pace.Crossing(b.Wait)) + " % comes through");
        Check(b.Ways.Count == 2 && b.Wait > 0.5 && Pace.Crossing(b.Wait) > 0.34 && Pace.Crossing(0) == 1, "an army gets less, never nothing");
        Check(s.Supply("baltic", "Baltic", "blue", line, Start.AddDays(20)).Wait == 0 && !s.Crossings("blue", Start, 24).Any(), "whole again after the repair, and nothing known of an enemy who needs no road");
        // Another edition of the map: the numbers mean other roads.
        w.War.Edition = "1/1/1/1"; w.War.Targets.Add(new KeyValuePair<int, string>(3, "blue")); var again = new GroundSim(roads, rails, places, w, w.War); Check(w.War.Down.Count == 0 && w.War.Targets.Count == 0 && w.War.Edition == again.Edition, "numbers of another map are forgotten");
    }

    private static void Battalions()
    {
        var all = Battalion.Read(File.ReadAllText(Path.Combine(folder, "battalions.tsv"))); Sim(out var w); var nations = w.Sides.Keys.ToList();
        Check(nations.Count == 44 && nations.All(n => Battalion.Of(all, n, false) != null && Battalion.Of(all, n, true) != null), "every nation of the campaign has its battalion: " + string.Join(", ", nations.Where(n => Battalion.Of(all, n, false) == null)));
        Check(all.All(b => b.Vehicles.Sum(v => v.Count) == 4 && b.Support.Unit.Length > 0), "four vehicles and one in support");
        Check(Battalion.Of(all, "US", true).Landing && !Battalion.Of(all, "Greece", true).Landing && Battalion.Of(all, "Taiwan", false).Nation == "RoC" && Battalion.Of(all, "Peru", true) == null, "marines where there are any");
    }

    private static void Rules()
    {
        Check(GroundWar.RoadShare(4) == 1 && GroundWar.RoadShare(20) < 0.5 && GroundWar.RoadShare(60) > 0, "a long haul brings less, never nothing");
        Check(GroundWar.Chance(2, 1) > 0.75 && GroundWar.Chance(1, 2) < 0.25 && GroundWar.Chance(1, 0) == 1, "odds");
        Check(GroundWar.WithHalts(8) == 8 && GroundWar.WithHalts(12) == 22 && GroundWar.WithHalts(30) == 50, "halts: " + GroundWar.WithHalts(30));
        var war = new GroundWar(); var at = Start;
        war.Take("b", 3, 2, at); Check(war.Ready("b", 3, at) == 1, "a base runs out"); Check(Math.Abs(war.Ready("b", 3, at.AddDays(6)) - 2) < 1e-9 && war.Ready("b", 3, at.AddDays(30)) == 3, "and fills again slowly");
        war.Break(5, 2, 1, "red", false, at); double first = war.WaitNow(5, 2, at); Check(first > 0 && war.WaitNow(5, 2, at.AddDays(3)) < first && war.WaitNow(5, 2, at.AddDays(7)) == 0, "a bridge slows, less by the day, and is repaired");
        for (int i = 0; i < 20; i++) war.Break(5, 3, 1, "red", false, at); Check(war.Down[5].Until <= at.AddDays(21), "however often it is hit, it opens again");
        for (double f = 0.2; f < 5; f += 0.3) for (double r = 0.05; r < 1; r += 0.3) { var x = GroundWar.Settle(f, 1, r, r); Check(x.Attackers >= 0 && x.Attackers <= 1 && x.Defenders >= 0 && x.Defenders < 1 && x.Taken == (r < x.Odds), "a fight costs both"); }
    }

    // The standard the plan sets: the same convoy timed before a strike, after it and after the repair.
    private static void Convoy()
    {
        double Run(Action<GroundSim, GroundRoads.Way> before, out double km, out string log)
        {
            var s = Sim(out var w); var from = P(s, "Lask Air"); var to = P(s, "Lublin");
            s.Step(Start); var way = s.Way(from, to, "blue", 0); before(s, way);
            var o = s.Look(from, to, "blue", GroundWar.Road, 2, 0, 0, Start); Check(o.No == null, "an order by road: " + o.No);
            Check(s.Order(from, to, "blue", GroundWar.Road, 2, 0, 0, true, Start) == null, "given");
            var m = w.War.Missions[0]; DateTime at = Start; while (w.War.Missions.Count > 0 && at < Start.AddDays(20)) { at = at.AddHours(1); s.Step(at); }
            km = m.KmDone; log = string.Join(" / ", w.Said); Check(Math.Abs(km - way.Km) < way.Km * 0.05 + 10, "drives the way it was shown: " + km + " of " + way.Km);
            Check(Math.Abs((at - Start).TotalHours - o.Whole) <= Math.Max(4, o.Whole * 0.15), "arrives when it was told: " + (at - Start).TotalHours + " h, " + o.Whole.ToString("0.0") + " said");
            return (at - Start).TotalHours;
        }
        double free = Run((s, way) => { }, out double km1, out string log1);
        int Widest(GroundRoads.Way way) => way.Crossed.OrderByDescending(n => roads.Spans[n].Wide).First();
        void All(GroundSim s, GroundRoads.Way way, DateTime at) { string river = roads.Spans[Widest(way)].River; foreach (var b in roads.Spans.Where(b => b.River == river)) s.War.Break(b.Number, b.Wide, 1, "red", false, at); }
        double one = Run((s, way) => s.Break(Widest(way), 1, "red", Start), out double km2, out _), every = Run((s, way) => All(s, way, Start), out double km3, out _), mended = Run((s, way) => All(s, way, Start.AddDays(-15)), out _, out _);
        Console.WriteLine("  convoy " + free + " h over " + km1.ToString("0") + " km; its largest bridge down " + one + " h over " + km2.ToString("0") + " km; every bridge over that river down " + every + " h over " + km3.ToString("0") + " km; after the repair " + mended + " h. " + log1);
        Check(one >= free && km2 > km1, "round a single bridge there is another way"); Check(every > free + 3 && every < free + 40, "bridges that are down slow and do not stop"); Check(mended == free, "after the repair as before");
    }

    private static void Supplied()
    {
        double Run(bool cut, out string how)
        {
            var s = Sim(out var w); s.Step(Start); var p = places.Where(x => w.SideOf(x.Nation) == "red" && x.Kind == "airfield").OrderBy(x => w.All.Where(b => b.Nation == "Poland" || b.Nation == "Lithuania" || b.Nation == "Norway").Min(b => b.Km(x))).First(x => s.Spot(x) != null && s.Way(w.All.Where(b => w.HolderOf(b) == "blue").OrderBy(b => b.Km(x)).First(), x, "blue", 0, 60) != null);
            w.Owner[p.Id] = "blue"; w.War.Places.Add(new GroundWar.Held { Place = p.Id, Side = "blue", Troops = 1, Since = Start, At = Start });
            if (cut) foreach (var b in w.All) if (w.SideOf(b.Nation) == "blue") w.Owner[b.Id] = "red";
            for (int d = 1; d <= 10; d++) s.Step(Start.AddDays(d)); how = p.Name + ": " + (w.War.Places.FirstOrDefault()?.How ?? "gone"); return w.War.Places.FirstOrDefault()?.Supply ?? 0;
        }
        double fed = Run(false, out string a), starved = Run(true, out string b2);
        Console.WriteLine("  after ten days supplied " + fed.ToString("0.00") + " (" + a + "), cut off " + starved.ToString("0.00") + " (" + b2 + ")");
        Check(fed > 0.6 && starved < 0.15, "a place that is cut off falls behind one that is supplied");
    }

    private static void Dropped()
    {
        var s = Sim(out var w); s.Step(Start); var from = P(s, "Konya"); var to = places.Where(x => w.SideOf(x.Nation) == "red" && x.Kind == "airfield").OrderBy(x => x.Km(from)).First();
        Check(s.Look(from, to, "blue", GroundWar.Lift, 1, 0, 0, Start).No != null, "nobody lands where the enemy holds the runway"); Check(s.Look(from, to, "blue", GroundWar.Drop, 1, 1, 0, Start).No != null, "no tanks by parachute");
        for (int zone = 0; zone < 3; zone++)
        {
            s = Sim(out w, "drop" + zone); s.Step(Start); var o = s.Look(from, to, "blue", GroundWar.Drop, 2, 0, zone, Start); Check(o.No == null && s.Order(from, to, "blue", GroundWar.Drop, 2, 0, zone, true, Start) == null, "a drop: " + o.No);
            for (int h = 1; h < 72; h++) s.Step(Start.AddHours(h)); Check(w.War.Missions.Count == 0, "and it is over in three days"); Console.WriteLine("  " + o.Km.ToString("0") + " km, odds " + o.Odds.ToString("0.00") + ", risk " + o.Risk.ToString("0.00") + ": " + string.Join(" / ", w.Said.Where(x => x.Contains(" blue"))));
        }
    }

    private static void Record()
    {
        var s = Sim(out var w, "record", 3, 3); for (int d = 0; d <= 16; d++) s.Step(Start.AddDays(d));
        var heard = w.Said.ToList(); s.Break(100, 1, "red", Start.AddDays(16)); s.Break(7 + GroundWar.RailBridges, 1, "blue", Start.AddDays(16)); w.War.Targets.Add(new KeyValuePair<int, string>(12, "blue"));
        string Text(object o) => o is Dictionary<string, object> d ? "{" + string.Join(",", d.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + ":" + Text(p.Value))) + "}" : o is List<object> l ? "[" + string.Join(",", l.Select(Text)) + "]" : Convert.ToString(o, CultureInfo.InvariantCulture);
        var kept = w.War.Save(); var back = GroundWar.Load(kept); Check(back != null && Text(back.Save()) == Text(kept), "the record comes back as it was saved"); Check(w.War.Made > 2, "and there was something in it: " + w.War.Made);
        var pace = new Pace(); pace.Taken["a"] = Start; pace.Broke["b"] = Start; pace.Of("f", "red").Spent = true; Check(Text(Pace.Load(pace.Save()).Save()) == Text(pace.Save()), "the pace's record too");
        // The same campaign goes the same way again, also when it is saved and loaded in between.
        var s2 = Sim(out var w2, "record", 3, 3); for (int d = 0; d <= 8; d++) s2.Step(Start.AddDays(d)); var owner = w2.Owner; var half = GroundWar.Load(w2.War.Save()); var said = w2.Said.ToList();
        var s3 = Sim(out var w3, "record", 3, 3); foreach (var p in owner) w3.Owner[p.Key] = p.Value; w3.War = half; s3 = new GroundSim(roads, rails, places, w3, half); for (int d = 9; d <= 16; d++) s3.Step(Start.AddDays(d)); w3.War = half;
        var both = said.Concat(w3.Said).ToList(); for (int i = 0; i < Math.Max(both.Count, heard.Count); i++) if (i >= both.Count || i >= heard.Count || both[i] != heard[i]) { Console.WriteLine("  first difference " + i + " of " + said.Count + "+" + w3.Said.Count + "/" + heard.Count); break; }
        Check(both.SequenceEqual(heard), "loading changes nothing");
    }

    // Thirty days without a player, both sides at the middle setting.
    private static void Month()
    {
        var s = Sim(out var w, "month", 2, 2); var t = System.Diagnostics.Stopwatch.StartNew();
        for (int h = 0; h <= 720; h++) s.Step(Start.AddHours(h));
        Console.WriteLine("  30 days in " + t.ElapsedMilliseconds + " ms: missions " + w.War.Made + ", won " + w.War.Won + ", lost " + w.War.Lost + ", places held " + w.War.Places.Count + ", given up " + w.War.Fallen + ", bridges down " + w.War.Down.Count + ", clock stops for blue " + w.Stops);
        foreach (string x in w.Said.Where(x => x.Contains(" blue ")).Take(40)) Console.WriteLine("    " + x);
        int red = w.Said.Count(x => x.Contains("red STOP Our troops have taken")), blue = w.Said.Count(x => x.Contains("blue STOP Our troops have taken"));
        Console.WriteLine("  taken by red " + red + ", by blue " + blue);
        Check(red > 0 && blue > 0, "both sides take places"); Check(t.ElapsedMilliseconds < 20000, "and it does not hold the clock up");
    }

    private static void Paced()
    {
        Check(Pace.LoadHours(3600) * 3 == 120 && Pace.UnloadHours(300) * 3 == 24, "loading by sea");
        var p = new Pace(); p.Taken["c"] = Start; Check(p.FightFactor("c", Start.AddDays(1), Start) == 1 && Math.Abs(p.FightFactor("c", Start.AddDays(7), Start) - Pace.Prepared) < 1e-9 && p.FightFactor("x", Start.AddDays(1), Start) == Pace.PreparedAtFirst && p.FightFactor("x", Start.AddDays(9), Start) == Pace.Prepared, "ground is dug in over a week");
        p.BrokeThrough("d", Start); double first = p.LeastHours("d", 25, false, Start.AddDays(1)); Check(first < 24 && p.LeastHours("d", 25, false, Start.AddDays(4)) > 30, "a breakthrough runs itself out"); p.BrokeThrough("d", Start.AddDays(4)); Check(!p.Exploits("d", Start.AddDays(4)), "and the next one takes time"); p.BrokeThrough("d", Start.AddDays(7)); Check(p.Exploits("d", Start.AddDays(7)), "but comes");
        var s = p.Of("f", "red"); double days = 0; while (!s.Spent && days < 30) { Pace.Step(s, 1, 1, 60, 0, 1); days += 1 / 24.0; } Console.WriteLine("  an all-out attack lasts " + days.ToString("0.0") + " days"); Check(days > 2 && days < 5, "an attack uses the stock up"); double rest = 0; while (s.Spent && rest < 30) { Pace.Step(s, 1, 0, 60, 0, 1); rest += 1 / 24.0; } Console.WriteLine("  and then a pause of " + rest.ToString("0.0")); Check(rest > 2 && rest < 6, "and needs a pause");
        Check(Pace.Factor(s) == 1 && Pace.Factor(new Pace.Stock { Days = 0 }) == Pace.Least, "supply shows in the fight");
    }
}
