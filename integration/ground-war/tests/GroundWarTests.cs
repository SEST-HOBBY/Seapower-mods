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
        public string SideOf(string nation) => nation != null && Sides.TryGetValue(nation, out string s) ? s : nation != null && War.Entered.TryGetValue(nation, out string by) ? GroundSim.Other(by) : null;
        internal readonly List<string> Went = new List<string>();
        public void Entered(Place p, string side) => Went.Add(side + " " + p.Nation);
        public string HolderOf(Place p) => Owner.TryGetValue(p.Id, out string s) ? s : SideOf(p.Nation);
        public string Ground(double lat, double lon, string nation) => SideOf(nation);
        internal Func<double, double, string, bool> Line = (lat, lon, side) => false;
        public bool Army(double lat, double lon, string side) => Line(lat, lon, side);
        internal int Guard = -1;
        public double Garrison(Place p) => Guard >= 0 ? Guard : p.Kind == "NavalBase" ? 3 : p.Kind == "AirBase" ? 2 : 1;
        public int Guns(double lat, double lon, string side)
        {
            int n = 0; foreach (var b in All) if (b.Kind == "AirBase" && Math.Abs(b.Lat - lat) < 4.6 && GroundRoads.Km(lat, lon, b.Lat, b.Lon) < 500) n += HolderOf(b) == side ? -1 : 2;
            return Math.Max(0, Math.Min(6, n / 2));
        }
        public bool Handles(GroundWar.Mission m, Place at) => false;
        public void Captured(Place p, string side, GroundWar.Mission m) => Owner[p.Id] = side;
        public void Lost(Place p, string side, string why) => Owner.Remove(p.Id);
        public void Tell(string side, string what, Place at, double lat, double lon, GroundNews news) { bool stop = news != GroundNews.Plain && news != GroundNews.Repelled; Said.Add(War.Ticked.ToString("dd HH") + " " + side + (stop ? " STOP " : " ") + what); if (stop && side == "blue") Stops++; }
    }

    private static GroundRoads roads, rails; private static List<Place> places; private static List<Gate> gates; private static string campaign, folder; private static int failed, passed;
    private static void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAILED: " + what); } }
    private static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    private static GroundSim Sim(out TestWorld w, string seed = "test", int enemy = 0, int allies = 0)
    {
        w = new TestWorld { Seed = seed, War = new GroundWar { Enemy = enemy, Allies = allies } };
        foreach (Match s in Regex.Matches(campaign, "\"id\":\\s*\"(blue|red)\",[^\\[\\]{}]*?\"nations\":\\s*\\[([^\\]]*)\\]")) foreach (Match n in Regex.Matches(s.Groups[2].Value, "\"(\\w+)\"")) w.Sides[n.Groups[1].Value] = s.Groups[1].Value;
        foreach (Match b in Regex.Matches(campaign, "\"id\":\\s*\"([^\"]+)\",\\s*\"name\":\\s*\"([^\"]+)\",\\s*\"side\":\\s*\"(\\w+)\",\\s*\"nation\":\\s*\"(\\w+)\",\\s*\"kind\":\\s*\"(AirBase|NavalBase|Port)\",\\s*\"lat\":\\s*([-\\d.]+),\\s*\"lon\":\\s*([-\\d.]+)"))
            w.All.Add(new Place { Base = true, Id = b.Groups[1].Value, Name = b.Groups[2].Value, Nation = b.Groups[4].Value, Kind = b.Groups[5].Value, Lat = D(b.Groups[6].Value), Lon = D(b.Groups[7].Value) > 180 ? D(b.Groups[7].Value) - 360 : D(b.Groups[7].Value), Runway = b.Groups[5].Value == "AirBase" ? 2500 : 0, Worth = 6 });
        return new GroundSim(roads, rails, places, w, w.War) { Gates = gates };
    }

    private static readonly DateTime Start = new DateTime(2028, 5, 1);
    private static Place P(GroundSim s, string name) => s.World.Bases.Concat(places).First(p => p.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);

    private static int Main(string[] a)
    {
        string pack = Path.Combine(a[0], "pack");
        folder = pack; roads = GroundRoads.Read(File.ReadAllBytes(Path.Combine(pack, "roads.bin"))); rails = GroundRoads.Read(File.ReadAllBytes(Path.Combine(pack, "rail.bin"))); gates = Gate.Read(File.ReadAllText(Path.Combine(pack, "gates.tsv"))); places = Place.Read(File.ReadAllText(Path.Combine(pack, "places.tsv"))); campaign = File.ReadAllText(a[1]);
        var parts = new Dictionary<string, Action> { ["files"] = Files, ["routes"] = Routes, ["reach"] = Reached, ["attack"] = Attacked, ["spread"] = Spread, ["staff"] = Staffed, ["trains"] = Trained, ["rules"] = Rules, ["convoy"] = Convoy, ["landed"] = Landed, ["army"] = Army, ["supply"] = Supplied, ["drop"] = Dropped, ["record"] = Record, ["month"] = Month, ["pace"] = Paced, ["map"] = Mapped, ["bridges"] = Bridges, ["battalions"] = Battalions, ["waters"] = Waters, ["neutral"] = Neutral, ["hosted"] = Hosted };
        foreach (var p in parts) if (a.Length < 3 || a[2] == p.Key) { var t = System.Diagnostics.Stopwatch.StartNew(); try { p.Value(); } catch (Exception ex) { Check(false, p.Key + ": " + ex); } Console.WriteLine(p.Key + " " + t.ElapsedMilliseconds + " ms"); }
        Console.WriteLine(failed == 0 ? "ground war: all " + passed + " checks passed" : failed + " checks failed");
        return failed == 0 ? 0 : 1;
    }

    private static void Files()
    {
        var s = Sim(out var w);
        Check(roads.Roads.Length > 60000 && rails.Roads.Length > 20000 && places.Count > 4000, "the network and the places are there");
        Check(w.All.Count > 250 && w.Sides.Count == 44, "the campaign's bases and nations are read: " + w.All.Count + ", " + w.Sides.Count);
        Check(places.All(p => w.SideOf(p.Nation) != null || p.Nation[0] == '~' && p.Land.Length > 2), "every place belongs to a nation of the campaign, or to a country that is named");
        Check(places.Select(p => p.Id).Distinct().Count() == places.Count, "no id twice");
        int road = places.Count(p => s.Spot(p) != null); Console.WriteLine("  a road within " + GroundSim.OffRoadKm + " km: " + road + " of " + places.Count + "; a railway within " + GroundSim.StationKm + " km: " + places.Count(p => s.Spot(p, true) != null));
        Check(road > places.Count * 0.7, "most places have a road");
    }

    // Long roads of every continent against the length their own encyclopedia article gives.
    private static void Routes()
    {
        double worst = 0;
        foreach (var (name, la, lo, lb, lob, km) in new[]
        {
            ("Seoul to Busan", 37.566, 126.978, 35.18, 129.075, 416.0), ("Milan to Naples", 45.4642, 9.19, 40.8518, 14.2681, 760), ("San Diego to the Canadian border", 32.543, -117.03, 49.002, -122.757, 2223),
            ("Darwin to Port Augusta", -12.45, 130.85, -32.49, 137.77, 2720), ("Beijing to Shanghai", 39.90, 116.40, 31.23, 121.47, 1262), ("Cape Town to Beitbridge", -33.92, 18.42, -22.22, 30.0, 1929),
            ("Lahore to Islamabad", 31.55, 74.34, 33.69, 73.05, 375), ("Dammam to Jeddah", 26.43, 50.10, 21.54, 39.17, 1395), ("Arica to Puerto Montt", -18.48, -70.32, -41.47, -72.94, 3000),
            ("Moscow to Arkhangelsk", 55.75, 37.62, 64.54, 40.54, 1271), ("Moscow to Novorossiysk", 55.75, 37.62, 44.72, 37.77, 1517), ("Cairo to Alexandria", 30.04, 31.24, 31.2, 29.92, 220),
            ("Oslo to Trondheim", 59.91, 10.75, 63.43, 10.4, 494), ("Hanoi to Ho Chi Minh City", 21.03, 105.85, 10.82, 106.63, 1719), ("Mombasa to Nairobi", -4.05, 39.67, -1.29, 36.82, 485)
        })
        {
            var way = roads.Find(roads.Nearest(la, lo, 40).Value, roads.Nearest(lb, lob, 40).Value, r => name.StartsWith("Hanoi") && roads.Countries[r.Country].Code != "VNM" ? 0 : GroundWar.Speed(false, r, 1, 0), b => 0); // not through Laos
            double off = way.Km / km - 1; worst = Math.Max(worst, Math.Abs(off)); Console.WriteLine("  " + name + ": " + way.Km.ToString("0") + " km, " + km.ToString("0") + " published, " + (off * 100).ToString("+0;-0") + " %");
            Check(Math.Abs(off) < 0.15, name + " is " + way.Km + " km long, not " + km);
        }
    }

    // Commanders who send help to what they took, against how they were: the same six wars of 45 days both ways.
    // Over 90 days they also hold more at the end (README).
    private static void Staffed()
    {
        string[] names = { "as before", "since then" }, what = { "missions", "blue took", "red took", "beaten off", "help sent", "blue holds", "red holds" }; var sum = new double[2, 7];
        System.Threading.Tasks.Parallel.For(0, 12, k =>
        {
            var s = Sim(out var w, "staff" + k % 6, 2, 2); int how = k / 6; s.Helps = side => how == 1; var seen = new HashSet<int>(); var n = new double[7];
            for (int h = 0; h <= 1080; h += 6)
            {
                s.Step(Start.AddHours(h));
                foreach (var m in w.War.Missions) if (seen.Add(m.Id)) { n[0]++; if (s.Holder(s.At(m.To)) == m.Side) n[4]++; }
            }
            n[1] = w.Said.Count(x => x.Contains(" blue STOP Our troops have taken")); n[2] = w.Said.Count(x => x.Contains(" red STOP Our troops have taken")); n[3] = w.Said.Count(x => x.Contains(" The attack on "));
            n[5] = w.War.Places.Count(p => p.Side == "blue"); n[6] = w.War.Places.Count(p => p.Side == "red");
            lock (sum) for (int j = 0; j < 7; j++) sum[how, j] += n[j];
        });
        for (int how = 0; how < 2; how++) Console.WriteLine("  " + names[how].PadRight(10) + ": " + string.Join(", ", what.Select((x, j) => x + " " + sum[how, j])));
        Check(sum[0, 4] == 0 && sum[1, 4] >= 10, "places that were taken get help");
        Check(Math.Abs(sum[1, 0] / sum[0, 0] - 1) < 0.1, "no more missions than before");
        Check(sum[1, 3] < sum[0, 3], "fewer attacks are beaten off");
    }

    // Commanders who may load a train, against those who only know the road: the same four wars of 60 days both ways.
    private static void Trained()
    {
        var sum = new double[2, 6]; string[] what = { "missions", "by rail", "hours from order to arrival", "blue took", "red took", "beaten off" }; var clock = System.Diagnostics.Stopwatch.StartNew(); var some = new List<string>();
        System.Threading.Tasks.Parallel.For(0, 8, k =>
        {
            var s = Sim(out var w, "trains" + k % 4, 3, 3); int how = k / 4; s.Trains = side => how == 1; var seen = new HashSet<int>(); var n = new double[6];
            for (int h = 0; h <= 1440; h += 6)
            {
                s.Step(Start.AddHours(h));
                foreach (var m in w.War.Missions) if (seen.Add(m.Id)) { n[0]++; n[2] += m.HoursLeft; if (m.Way == GroundWar.Rail) { n[1]++; lock (some) if (some.Count < 6) some.Add(m.Side + ": " + s.At(m.From).Name + " > " + s.At(m.To).Name + ", " + m.HoursLeft.ToString("0") + " h"); } }
            }
            n[3] = w.Said.Count(x => x.Contains(" blue STOP Our troops have taken")); n[4] = w.Said.Count(x => x.Contains(" red STOP Our troops have taken")); n[5] = w.Said.Count(x => x.Contains(" The attack on "));
            lock (sum) for (int j = 0; j < 6; j++) sum[how, j] += n[j];
        });
        for (int how = 0; how < 2; how++) { sum[how, 2] = Math.Round(sum[how, 2] / sum[how, 0], 1); Console.WriteLine("  " + (how == 0 ? "roads only" : "with trains") + ": " + string.Join(", ", what.Select((x, j) => x + " " + sum[how, j]))); }
        foreach (string x in some) Console.WriteLine("  " + x);
        Check(sum[0, 1] == 0 && sum[1, 1] >= 5, "the commanders send troops by rail");
        Check(Math.Abs(sum[1, 0] / sum[0, 0] - 1) < 0.1, "and no more missions than before");
    }

    // Nobody plays: where the commanders of both sides send troops in a month.
    private static void Spread()
    {
        var where = new SortedDictionary<string, int[]>(StringComparer.Ordinal); int all = 0, most = 0; double longest = 0;
        for (int i = 0; i < 6; i++)
        {
            var s = Sim(out var w, "spread" + i, 2, 2); var seen = new HashSet<int>(); var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int h = 0; h <= 720; h += 6) { double was = clock.Elapsed.TotalMilliseconds; s.Step(Start.AddHours(h)); longest = Math.Max(longest, clock.Elapsed.TotalMilliseconds - was);
                foreach (var m in w.War.Missions) if (seen.Add(m.Id)) { var to = s.At(m.To); string key = GroundWar.Area(to.Lat, to.Lon) + ", " + m.Side; if (!where.TryGetValue(key, out var n)) where[key] = n = new int[2]; n[m.Way == GroundWar.Drop ? 1 : 0]++; all++; } most = Math.Max(most, w.War.Missions.Count); }
        }
        foreach (var p in where) Console.WriteLine("  " + p.Key + ": " + p.Value[0] + " by road, " + p.Value[1] + " from the air"); Console.WriteLine("  " + all + " missions in six months, at most " + most + " at once, six hours in " + longest.ToString("0") + " ms at most");
        Check(where.Keys.Select(k => k.Split(',')[0]).Distinct().Count() >= 6, "the war on land goes round the world");
    }

    // The battle for a place: who is in it, where they start, and that it comes out as the commander would have had it.
    private static void Attacked()
    {
        var army = Battalion.Read(File.ReadAllText(Path.Combine(folder, "battalions.tsv"))); int tanks = 0;
        foreach (var b in army.Where(b => !b.Landing))
        {
            var column = GroundAttack.Vehicles(b, GroundWar.Road, 0, 0); var heavy = GroundAttack.Vehicles(b, GroundWar.Road, 1, 1); var drop = GroundAttack.Vehicles(b, GroundWar.Drop, 0, 0);
            string Role(string unit) => b.Units.First(u => u.Unit == unit).Role;
            Check(column.Count == b.Vehicles.Sum(v => v.Count) + 1 && column.Contains(b.Support.Unit), b.Name + ": the whole battalion and its guns");
            Check(drop.Count == 4 && (drop.All(u => Role(u) != "Tank" && Role(u) != "Artillery") || b.Vehicles.All(v => v.Role == "Tank" || v.Role == "Artillery")), b.Name + ": nothing heavy by parachute");
            Check(drop.Count(u => Role(u) == "AntiAir") <= 1 || b.Vehicles.All(v => v.Role == "AntiAir" || v.Role == "Tank"), b.Name + ": no more than one vehicle in four against aircraft by parachute");
            if (heavy.Count(u => Role(u) == "Tank") > b.Vehicles.Where(v => v.Role == "Tank").Sum(v => v.Count)) tanks++;
        }
        Check(tanks > 30, "an armoured column has more tanks: " + tanks + " nations");
        Check(GroundAttack.Standing(5, 1) == 5 && GroundAttack.Standing(5, 0.5) == 3 && GroundAttack.Standing(5, 0.05) == 1, "a battered battalion has fewer vehicles");
        Check(GroundAttack.Garrison(0.15) == 1 && GroundAttack.Garrison(2) == 8 && GroundAttack.Garrison(40) == GroundAttack.MostVehicles, "a strip has a platoon, a base its battalions, and the battle stays small");
        // On the road they come by, that far out, and never on the far side of the place.
        var s = Sim(out var w); int near = 0, all = 0;
        foreach (var from in w.All.Where((b, i) => i % 9 == 0)) foreach (var to in places.Where(p => p.Nation == from.Nation && from.Km(p) < 300).Take(3))
        {
            var way = s.Way(from, to, w.SideOf(from.Nation), 0); if (way == null || way.Km < 15) continue;
            var line = roads.Line(way); var at = GroundAttack.Start(line, to.Lat, to.Lon, from.Lat, from.Lon, 6); all++;
            double off = GroundRoads.Km(at.Lat, at.Lon, to.Lat, to.Lon), road = Enumerable.Range(1, line.Count - 1).Min(i => Enumerable.Range(0, 21).Min(k => GroundRoads.Km(line[i].Lat + (line[i - 1].Lat - line[i].Lat) * k / 20, line[i].Lon + (line[i - 1].Lon - line[i].Lon) * k / 20, at.Lat, at.Lon))), end = GroundRoads.Km(line.Last().Lat, line.Last().Lon, to.Lat, to.Lon); if (Math.Abs(off - 6) < 0.1 && (road < 0.5 || Math.Abs(end - 6 - GroundRoads.Km(line.Last().Lat, line.Last().Lon, at.Lat, at.Lon)) < 0.3)) near++; else if (from.Km(to) > 8) Console.WriteLine("  " + from.Name + " > " + to.Name + ": " + off.ToString("0.0") + " km out, " + road.ToString("0.0") + " km off the road");
        }
        Console.WriteLine("  start points: " + near + " of " + all + " six kilometres out on the road"); Check(all > 40 && near >= all * 0.95, "they start on the road they came by");
        var (la, lo) = GroundAttack.Start(null, 10, 179.99, 10, -179, 6); Check(Math.Abs(GroundAttack.Bearing(10, 179.99, 10, -179) - 90) < 1 && Math.Abs(GroundRoads.Km(la, lo, 10, 179.99) - 6) < 0.1, "across the date line too");
        // The way in: straight where it is dry, round a bay, to the shore where there is no way. Never through water.
        {
            (double, double) start = (0.05, 0), aim = (0.005, 0.002), place = (0, 0); double Km(double a, double b) => Math.Sqrt(a * a + b * b) * 111.2;
            bool Dry(Func<double, double, double> h, List<(double Lat, double Lon)> way) { var p = start; foreach (var q in way) { for (int i = 0; i <= 200; i++) if (h(p.Item1 + (q.Lat - p.Item1) * i / 200, p.Item2 + (q.Lon - p.Item2) * i / 200) < 1) return false; p = q; } return true; }
            Func<double, double, double> land = (a, b) => 20, bay = (a, b) => Km(a - 0.025, b) < 0.8 ? -5 : 20, strait = (a, b) => a > 0.02 && a < 0.03 ? -5 : 20;
            var straight = GroundAttack.Route(land, start, aim, place); Check(straight.Count == 1 && straight[0] == aim, "straight to its own aim");
            var round = GroundAttack.Route(bay, start, aim, place); Check(round.Count == 2 && round[1] == aim && Dry(bay, round), "round a bay, dry all the way");
            var shore = GroundAttack.Route(strait, start, aim, place); Check(shore.Count == 1 && shore[0].Lat >= 0.03 && shore[0].Lat < 0.032 && Dry(strait, shore), "no way across: it stops at the shore");
            var line = GroundAttack.Route(land, (0, 179.99), (0, 180.02), (0, 180.02)); Check(line.Count == 1, "across the date line");
        }
        // Settled by the commander, or left where it stands by the player: the same.
        int same = 0, guns = 0, hurt = 0, n = 0;
        foreach (string seed in Enumerable.Range(0, 200).Select(i => "a" + i))
        {
            GroundWar.Mission M() => new GroundWar.Mission { Id = 1, Side = "blue", Nation = "Poland", From = P(s, "Gdynia").Id, To = P(s, "Khrabrovo").Id, Way = GroundWar.Road, Battalions = 2, Strength = 1.8, Arms = 1 };
            s = Sim(out w, seed); var goal = P(s, "Khrabrovo"); var m = M(); var rest = s.Rest(m, goal, 1, 1, 0, 0); var alone = s.Fight(M(), goal); n++;
            if (rest.Taken == alone.Taken && Math.Abs(rest.Attackers - alone.Attackers) < 1e-9 && Math.Abs(rest.Defenders - alone.Defenders) < 1e-9) same++;
            s = Sim(out w, seed); if (s.Rest(M(), goal, 1, 1, 0.5, 0).Taken) guns++; if (s.Rest(M(), goal, 0.5, 1, 0, 0).Taken) hurt++; if (alone.Taken) n += 1000;
        }
        int won = n / 1000; n %= 1000; Console.WriteLine("  of " + n + " attacks: " + same + " the same both ways, won " + won + ", with a cruiser's guns " + guns + ", after half the column was lost " + hurt);
        Check(same == n && guns > won && hurt < won && hurt > 0, "the battle and the commander settle alike; guns help, losses tell");
        // A garrison that beat them off is weaker for some days; who holds the place later does not inherit that.
        s = Sim(out w); var at2 = P(s, "Khrabrovo"); double whole = s.Stand(at2); w.War.Wear(at2.Id, 0.5, Start); s.Step(Start); s.Step(Start.AddHours(1)); double half = s.Stand(at2); s.Step(Start.AddDays(5)); double later = s.Stand(at2); for (int d = 6; d < 13; d++) s.Step(Start.AddDays(d));
        Check(Math.Abs(half / whole - 0.5) < 0.02 && later > half && Math.Abs(s.Stand(at2) - whole) < 1e-6, "its losses are made good within ten days: " + half + " " + later + " " + whole);
        var kept = GroundWar.Load(w.War.Save()); Check(kept.Worn.Count == w.War.Worn.Count && kept.Ask == 2, "kept with the game"); var old = w.War.Save(); old.Remove("worn"); ((List<object>)old["set"]).RemoveAt(3); Check(GroundWar.Load(old) is GroundWar g && g.Ask == 2 && g.Worn.Count == 0, "a game saved before that loads");
    }

    // The owner's plan of 1 January 2027: something to take near every base, and roads through the narrow places of the world.
    private static void Reached()
    {
        var s = Sim(out var w); int before = 0, near = 0, road = 0, air = 0, any = 0; var none = new List<string>();
        var all = w.All.Concat(places).ToList();
        foreach (var b in w.All)
        {
            bool Foe(Place p) => p.Nation[0] == '~' || w.SideOf(p.Nation) != w.SideOf(b.Nation);
            if (w.All.Any(p => Foe(p) && b.Km(p) <= 400)) before++;
            var goals = all.Where(p => Foe(p) && b.Km(p) <= 400).ToList(); if (goals.Count > 0) near++;
            bool drive = false; var from = s.Spot(b);
            if (from != null && goals.Count > 0) { var far = roads.Spread(from.Value, r => 60, x => 0, 10); drive = goals.Any(p => s.Spot(p) is GroundRoads.Spot to && far(to) * 60 <= 600); }
            bool fly = all.Any(p => Foe(p) && b.Km(p) <= GroundWar.AirReachKm) && all.Any(x => x.Base && GroundSim.Transports(x) && w.SideOf(x.Nation) == w.SideOf(b.Nation) && x.Km(b) < 400);
            if (drive) road++; if (fly) air++; if (drive || fly) any++; else none.Add(b.Name);
        }
        Console.WriteLine("  of " + w.All.Count + " bases: " + before + " had an enemy base within 400 km, " + near + " now have a place to take there, " + road + " by road within 600 km, " + air + " by air from a runway within 400 km, " + (w.All.Count - any) + " nothing" + (none.Count > 0 ? ": " + string.Join(", ", none.Take(12)) : ""));
        Check(near > before && road > 60 && any > w.All.Count * 0.8, "most bases have something to take");   // the rest lie deep in their own side's land
        foreach (var (name, a, b, c, d, most) in new[] {
            ("Suwalki gap, Warsaw to Kaunas", 52.23, 21.01, 54.90, 23.90, 1.4), ("Kola, Kirkenes to Murmansk", 69.72, 30.05, 68.97, 33.08, 2.0), ("north Norway, Tromso to Kirkenes", 69.65, 18.96, 69.72, 30.05, 2.2),
            ("Karelia, Saint Petersburg to Murmansk", 59.94, 30.31, 68.97, 33.08, 1.5), ("Hormuz, Bandar Abbas to Shiraz", 27.18, 56.27, 29.61, 52.53, 1.7), ("Zagros, Baghdad to Hamadan", 33.31, 44.37, 34.80, 48.52, 1.5), ("Gulf head, Kuwait to Basra", 29.37, 47.98, 30.51, 47.78, 1.5),
            ("Suez, Cairo to Suez", 30.04, 31.24, 29.97, 32.55, 1.4), ("Sinai, Suez to El Arish", 29.97, 32.55, 31.13, 33.80, 2.2), ("Red Sea, Port Sudan to Suakin", 19.62, 37.22, 19.10, 37.33, 1.5), ("Panama, Panama City to Colon", 8.98, -79.52, 9.36, -79.90, 1.9),
            ("Korea, Seoul to Pyongyang", 37.57, 126.98, 39.02, 125.75, 1.6), ("Korea, Seoul to Busan", 37.57, 126.98, 35.18, 129.08, 1.5), ("Caribbean, Havana to Guantanamo", 23.11, -82.37, 20.14, -75.21, 1.5), ("North Africa, Tripoli to Benghazi", 32.89, 13.19, 32.12, 20.07, 1.8) })
        {
            var x = roads.Nearest(a, b, 30); var y = roads.Nearest(c, d, 30); var way = x == null || y == null ? null : roads.Find(x.Value, y.Value, r => 60, q => 0);
            double straight = GroundRoads.Km(a, b, c, d); Console.WriteLine("  " + name + ": " + (way == null ? "no road" : Math.Round(way.Km) + " km by road, " + Math.Round(straight) + " straight, " + way.Crossed.Count + " bridges"));
            Check(way != null && way.Km < straight * most, name);
        }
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
        // Greece's C-130s turn back where Britain's C-17As still fly.
        bool Far(Place p, Place q) { double km = GroundRoads.Km(p.Lat, p.Lon, q.Lat, q.Lon); return km > 3100 && km < 4400; }
        List<Place> Bases(string nation) => s.World.Bases.Where(p => p.Nation == nation && p.Kind == "AirBase" && s.Holder(p) == "blue").ToList();
        var (greek, british) = (Bases("Greece")[0], Bases("UK"));
        var (b, far) = s.World.Bases.Concat(places).Where(p => s.Holder(p) == "red" && p.Airfield && Far(greek, p)).SelectMany(p => british.Where(x => Far(x, p)).Select(x => (x, p))).First();
        string short_ = s.Look(greek, far, "blue", "drop", 1, 0, 1, Start).No, long_ = s.Look(b, far, "blue", "drop", 1, 0, 1, Start).No;
        Check(short_ == "Too far for the C-130s: they reach 3,000 km.", greek.Name + " to " + far.Name + ": " + short_);
        Check(long_ == null, b.Name + " to " + far.Name + ": " + long_);
        double weak = s.Stand(to); w.Line = (lat, lon, side) => side == "red" && lat > 54.2 && lat < 55 && lon > 19 && lon < 23.5; Check(s.Stand(to) == weak + GroundSim.ArmyNear, "an army on the spot joins in");
        w.Line = (lat, lon, side) => false;
        Check(s.Look(from, to, "blue", "road", 2, 0, 0, Start.AddHours(7)).No == null, "once it has gone the road is open");

        // The direct road closes ahead of a column: the player's men go the long way and he is told, a commander's go home.
        foreach (bool own in new[] { true, false })
        {
            s = Sim(out w); from = P(s, "Gdynia"); to = P(s, "Khrabrovo"); bool shut = false; w.War.Ticked = Start;
            w.Line = (lat, lon, side) => shut && side == "red" && lat > 54 && lat < 54.75 && lon > 19.9 && lon < 21;
            Check(s.Order(from, to, "blue", "road", 2, 0, 0, own, Start) == null, "they have their orders");
            double ahead = w.War.Missions[0].KmLeft; shut = true; s.Step(Start.AddHours(12)); // closed while they form up
            string told = string.Join(" / ", w.Said); Console.WriteLine("  " + ahead.ToString("0") + " km to go when the road closes: " + told);
            Check(told.Contains("The road to Khrabrovo Airport is closed"), "nobody says that the road is closed: " + told);
            Check(own ? w.War.Missions.Count == 1 && w.War.Missions[0].KmLeft > ahead * 1.6 : w.War.Missions.Count == 0, "the player's column goes round, a commander's goes home");
            int once = w.Said.Count(x => x.Contains("is closed")); s.Step(Start.AddHours(24)); Check(w.Said.Count(x => x.Contains("is closed")) == once, "said once");
        }

        // The same place is not gone for again and again.
        double fresh = w.War.Turn("red", to, Start); w.War.SentTo("red", to, Start); var beside = P(s, "Gdynia");
        Check(fresh == 1 && w.War.Turn("red", to, Start) < w.War.Turn("red", beside, Start) && w.War.Turn("red", to, Start.AddDays(30)) == 1, "the place rests, then its part of the world, then both are as before");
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

    // Straits and canals: what holding their shore does.
    private static void Waters()
    {
        var s = Sim(out var w); Gate G(string id) => gates.First(g => g.Id == id);
        var bare = gates.Where(g => s.Shore(g).Count == 0).Select(g => g.Name).ToList(); Check(gates.Count > 60 && bare.Count == 0, "every water has a place on its shore: " + string.Join(", ", bare));
        Console.WriteLine("  held at the start: " + string.Join("; ", new[] { "blue", "red" }.Select(x => x + " " + gates.Count(g => s.Post(g, x) != null))) + ", nobody listens at " + gates.Count(g => s.Post(g, "blue") == null && s.Post(g, "red") == null));
        // Days lost round the capes, against the distances of the shipping tables.
        var suez = G("suez"); var panama = G("panama");
        List<(double Lat, double Lon)> Way(params double[] p) { var all = new List<(double Lat, double Lon)>(); for (int i = 0; i < p.Length; i += 2) all.Add((p[i], p[i + 1])); return Gate.Dense(all); }
        var gulf = Way(51.9, 3.5, 48.8, -5.8, 36.0, -6.2, 37.3, 11.0, 31.6, 32.3, 30.58, 32.3, 29.9, 32.6, 12.6, 43.4, 12.5, 54.0, 25.0, 58.0); var levant = Way(34.9, 35.5, 31.6, 32.3, 30.58, 32.3, 29.9, 32.6, 12.6, 43.4, 11.6, 43.2); var coast = Way(36.9, -76.0, 20.0, -74.0, 9.4, -79.9, 9.12, -79.72, 8.9, -79.5, 7.0, -80.5, 32.6, -117.3);
        Check(suez.On(gulf) && !panama.On(gulf) && panama.On(coast) && !suez.On(coast) && !suez.On(Way(51.9, 3.5, 36.9, -76.0)), "which way goes through which canal");
        // The sea by hand: the legs these three voyages need. From the Levant the short way to the Cape is the canal.
        IReadOnlyList<(double Lat, double Lon)> Sea((double Lat, double Lon) p, (double Lat, double Lon) q)
        {
            var cape = Way(36.0, -6.2, 21.0, -18.5, 14.8, -18.0, 4.0, -12.0, -35.3, 18.2); var east = Way(-35.3, 18.2, -35.0, 24.0, -26.0, 36.0, -12.0, 43.0, 10.0, 52.0);
            if (q.Lat < -50) return p.Lon > -80 ? Way(p.Lat, p.Lon, 20.0, -65.0, -5.0, -34.0, -35.0, -52.0, -56.6, -67.0) : Way(p.Lat, p.Lon, 20.0, -107.0, -45.0, -77.0, -56.6, -67.0);
            if (q.Lat < -30) return p.Lat > 45 ? Way(51.9, 3.5, 48.8, -5.8, 43.5, -10.0).Concat(cape).ToList() : p.Lon < 0 ? cape : p.Lon > 40 ? Way(p.Lat, p.Lon, 12.5, 52.0).Concat(Enumerable.Reverse(east)).ToList() : Way(34.9, 35.5, 30.58, 32.3, 12.6, 43.4, 10.0, 52.0, -35.3, 18.2);
            return p.Lat > 30 && q.Lon > 0 ? Way(p.Lat, p.Lon, 30.58, 32.3, q.Lat, q.Lon) : Way(p.Lat, p.Lon, 34.0, 25.0, 37.3, 11.0, q.Lat, q.Lon);
        }
        double africa = suez.Days(gulf, Sea), horn = panama.Days(coast, Sea), whole = suez.Days(levant, Sea); Console.WriteLine("  days more: Rotterdam to the Gulf round Africa " + africa.ToString("0.0") + ", Tartus to Djibouti " + whole.ToString("0.0") + ", Norfolk to San Diego round Cape Horn " + horn.ToString("0.0"));
        Check(africa > 11 && africa < 15 && whole > 21 && whole < 31 && horn > 19 && horn < 25, "the way round is as long as on the sea");
        Check(s.Shut(suez, "red") && !s.Shut(suez, "blue") && !s.Shut(panama, "red") && !s.Shut(panama, "blue"), "Suez is in Egypt's hands, Panama in nobody's");
        // A post is lost with the place.
        var hormuz = G("hormuz"); Check(s.Post(hormuz, "red") != null && s.Post(hormuz, "blue") == null, "Iran listens at Hormuz");
        foreach (var b in s.Shore(hormuz).Where(p => p.Base)) w.Owner[b.Id] = "blue"; Check(s.Post(hormuz, "red") == null && s.Post(hormuz, "blue") != null, "until its bases are taken");
        var visby = P(s, "Visby Airport"); Check(s.GatesAt(visby).Any(g => g.Id == "gotland") && s.Post(G("gotland"), "red") == null && s.Key(visby) > 1.5, "Gotland hears the Baltic");
        w.Owner[visby.Id] = "red"; var held = new GroundWar.Held { Place = visby.Id, Side = "red", Supply = 1 }; w.War.Places.Add(held); Check(s.Post(G("gotland"), "red") == visby, "a captured airfield has a post"); held.Supply = 0.2; Check(s.Post(G("gotland"), "red") == null, "but not without supplies");
    }
    // A country that is in nobody's camp: what it takes to go in, and what comes of it.
    private static void Neutral()
    {
        var s = Sim(out var w); var at = Start; s.Step(at); var canal = P(s, "Panama Pacifico"); var colon = P(s, "Port of Colon");
        var from = w.All.Where(b => b.Kind == "AirBase" && s.Holder(b) == "blue" && s.Ready(b, at) >= 2).OrderBy(b => b.Km(canal)).First(); Console.WriteLine("  " + from.Name + " to " + canal.Name + ": " + from.Km(canal).ToString("0") + " km");
        Check(s.Neutral(canal) && GroundSim.Country(canal) == "Panama" && s.Holder(canal) == null && !s.Neutral(from), "Panama is not in the war");
        Check(s.Look(from, canal, "blue", GroundWar.Road, 1, 0, 0, at).No != null, "no road goes there from Florida");
        string no = s.Order(from, canal, "blue", GroundWar.Drop, 2, 0, 1, true, at); Check(no == null && w.Went.Count == 0, "troops can be dropped there, and nothing has happened yet: " + no);
        for (int h = 0; h < 96 && w.War.At(canal.Id) == null; h++) s.Step(at = at.AddHours(1));
        Check(w.War.At(canal.Id)?.Side == "blue" && w.Went.SequenceEqual(new[] { "blue ~PAN" }) && w.War.Entered["~PAN"] == "blue", "they have it, and the country counts as entered once: " + string.Join(",", w.Went) + " / " + string.Join(" / ", w.Said));
        Check(s.Holder(colon) == "red" && !s.Neutral(colon) && s.Shut(gates.First(g => g.Id == "panama"), "red"), "the rest of the country is on the enemy's side now, and the canal is closed to him");
        Check(s.Ready(canal, at) >= 1 && s.Look(canal, colon, "blue", GroundWar.Road, 1, 0, 0, at) is GroundSim.Outlook o && o.No == null && o.Km > 50 && o.Km < 130, "its roads are open from there: " + s.Look(canal, colon, "blue", GroundWar.Road, 1, 0, 0, at).No);
        Check(s.Order(canal, colon, "blue", GroundWar.Road, 1, 0, 0, true, at) == null, "on by road"); for (int h = 0; h < 72 && s.Holder(colon) != "blue"; h++) s.Step(at = at.AddHours(1));
        Check(w.Went.Count == 1, "no second price for the same country"); Console.WriteLine("  " + string.Join("\n  ", w.Said.Where(x => x.Contains("blue")).Take(8)));
        var back = GroundWar.Load(w.War.Save()); w.War.Lent["x"] = "US"; Check(back.Entered["~PAN"] == "blue" && GroundWar.Load(w.War.Save()).Lent["x"] == "US", "kept with the saved game");
        // By road from the country beside it: the roads are looked at as the enemy's before anybody has gone in.
        var t = Sim(out var v); t.Step(Start); v.Sides.Remove("Poland"); var berlin = v.All.First(b => b.Nation == "Germany" && b.Kind == "AirBase" && t.Ready(b, Start) >= 1 && t.Spot(b) != null); var near = places.Where(p => p.Nation == "Poland" && p.Kind == "airfield" && p.Road >= 0).OrderBy(p => p.Km(berlin)).First();
        var look = t.Look(berlin, near, "blue", GroundWar.Road, 1, 0, 0, Start); Check(look.No == null && v.War.Entered.Count == 0, "and by road over the border: " + berlin.Name + " to " + near.Name + ": " + look.No); Console.WriteLine("  " + berlin.Name + " to " + near.Name + ", " + look.Km.ToString("0") + " km");
        // Left to themselves the commanders go into no such country.
        var c = Sim(out var x, "calm", 3, 3); c.Step(Start); for (int d = 1; d <= 20; d++) c.Step(Start.AddDays(d)); Check(x.War.Made > 3 && x.Went.Count == 0, "the commanders leave neutral countries alone: " + x.War.Made + " missions"); Console.WriteLine("  " + x.War.Made + " missions in 20 days, " + x.Said.Count(l => l.Contains("down ")) + " from the air");
    }

    // Libya is in nobody's camp, but Russia has bases there: from Tobruk, once it is taken, the road goes on.
    private static void Hosted()
    {
        var s = Sim(out var w); var at = Start; s.Step(at); Place tobruk = P(s, "Tobruk Forward"), khadim = P(s, "Al-Khadim"), runway = P(s, "Tobruk International"), tripoli = P(s, "Mitiga"), benina = P(s, "Benina"), marsa = w.All.Where(b => b.Nation == "Egypt" && s.Spot(b) != null).OrderBy(b => b.Km(tobruk)).First();
        Check(s.Holder(runway) == "red" && s.Holder(benina) == "red" && s.Holder(tripoli) == null && s.Neutral(tripoli) && !s.Neutral(runway), "the places round the bases are the enemy's, Tripoli nobody's");
        Check(s.Holder(places.First(p => p.Nation == "~OMN")) == null && s.Holder(places.First(p => p.Nation == "~SOM")) == null && s.Host("~DJI", 11.5, 43.1) == null, "where both sides have a base, or none is near, a country keeps out of it");
        var back = s.Look(khadim, marsa, "red", GroundWar.Road, 1, 0, 0, at); Check(back.No == null && back.Km > 500, "the enemy has that road too: " + back.No);
        w.Owner[tobruk.Id] = "blue"; at = at.AddHours(7); s.Step(at);
        var o = s.Look(tobruk, khadim, "blue", GroundWar.Road, 1, 0, 0, at); Console.WriteLine("  Tobruk to Al-Khadim: " + o.Km.ToString("0") + " km by road, " + o.OffRoad.ToString("0") + " beside it, " + o.Whole.ToString("0") + " hours, chance " + o.Odds.ToString("0.00"));
        Check(o.No == null && o.Km > 300 && o.Km < 650 && o.Whole < 72, "from Tobruk to Al-Khadim by road: " + o.No + " " + o.Km);
        Check(s.Look(tobruk, runway, "blue", GroundWar.Road, 1, 0, 0, at) is GroundSim.Outlook near && near.No == null && near.Km < 60, "its own runway lies outside the town");
        Check(s.Look(tobruk, tripoli, "blue", GroundWar.Road, 1, 0, 0, at).No == null, "and even Tripoli can be reached, for a price");
        Check(s.Order(tobruk, runway, "blue", GroundWar.Road, 1, 0, 0, true, at) == null, "off they go"); for (int h = 0; h < 48 && w.War.At(runway.Id) == null && w.War.Missions.Count > 0; h++) s.Step(at = at.AddHours(1));
        Check(w.Went.Count == 0 && w.War.Entered.Count == 0, "nobody went into a neutral country"); Console.WriteLine("  " + string.Join("\n  ", w.Said.Where(x => x.Contains("blue")).Take(6)));
        // From a place that was taken its battalion can go on, and a guard stays there.
        w.War.Places.RemoveAll(h => h.Place == runway.Id); w.Owner[runway.Id] = "blue"; w.War.Places.Add(new GroundWar.Held { Place = runway.Id, Side = "blue", Troops = 1, Supply = 1, At = at });
        Check(s.Ready(runway, at) == 1 && s.Order(runway, khadim, "blue", GroundWar.Road, 1, 0, 0, true, at) == null, "on from the runway"); for (int h = 0; h < 6; h++) s.Step(at = at.AddHours(1));
        Check(s.Holder(runway) == "blue" && w.War.At(runway.Id)?.Troops >= 0.3 && s.Ready(runway, at) == 0, "a guard stays at the runway");
        var crete = P(s, "Souda Bay airfield"); Check(s.Look(crete, runway, "blue", GroundWar.Lift, 1, 0, 0, at).No == null, "and battalions fly in from Crete: " + s.Look(crete, runway, "blue", GroundWar.Lift, 1, 0, 0, at).No);
    }

    private static void Battalions()
    {
        var all = Battalion.Read(File.ReadAllText(Path.Combine(folder, "battalions.tsv"))); Sim(out var w); var nations = w.Sides.Keys.ToList();
        Check(nations.Count == 44 && nations.All(n => Battalion.Of(all, n, false) != null && Battalion.Of(all, n, true) != null), "every nation of the campaign has its battalion: " + string.Join(", ", nations.Where(n => Battalion.Of(all, n, false) == null)));
        Check(all.All(b => b.Vehicles.Sum(v => v.Count) == 4 && b.Support.Unit.Length > 0), "four vehicles and one in support");
        Check(Battalion.Of(all, "US", true).Landing && !Battalion.Of(all, "Greece", true).Landing && Battalion.Of(all, "Taiwan", false).Nation == "RoC" && Battalion.Of(all, "Peru", true) == null, "marines where there are any");
        // Several for one army: each place keeps its own, all of them come up, and without a place it is the first.
        string line = "\tJapanese\t2*a:Carrier,2*b:Tank\tc:Artillery\n", text = Battalion.Format + "\nJapan\tgarrison" + line + "Japan\tgarrison 2" + line.Replace("a:", "d:") + "Japan\tgarrison 3" + line.Replace("a:", "e:") + "Japan\tlanding" + line;
        var three = Battalion.Read(text); var at = w.All.ToDictionary(b => b.Id, b => Battalion.Of(three, "Japan", false, b.Id).Kind);
        Check(at.Values.GroupBy(k => k).Count() == 3 && at.Values.GroupBy(k => k).All(g => g.Count() > at.Count / 5) && at.Values.All(k => k != "landing"), "the places share them out: " + string.Join(", ", at.Values.GroupBy(k => k).Select(g => g.Key + " " + g.Count())));
        Check(at.All(p => Battalion.Of(Battalion.Read(text), "Japan", false, p.Key).Kind == p.Value) && Battalion.Of(three, "Japan", false).Kind == "garrison" && Battalion.Of(three, "Japan", true, "x").Kind == "landing", "always the same at one place, the first without one, the marines as before");
        Check(Battalion.Choice(three, "Japan", false, at.First(p => p.Value == "garrison 2").Key).Select(b => b.Kind).SequenceEqual(new[] { "garrison 2", "garrison 3", "garrison" }) && !Battalion.Choice(three, "Peru", false, "x").Any(), "and the others stand in for one that can't be used");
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

    // A division that has come ashore at a base: who may send it, and what becomes of it.
    private static void Landed()
    {
        var s = Sim(out var w); s.Step(Start); var port = P(s, "Support Activity Souda Bay"); var field = w.All.Where(b => b.Kind == "AirBase" && b.Km(port) < GroundWar.PortKm).OrderBy(b => b.Km(port)).First(); var far = P(s, "Sigonella");
        double own = s.Ready(field), away = s.Ready(far); Check(s.Most(field, 0) == GroundWar.BattalionsFor(0), "without one the rank decides");
        s.Land(port, 5.4, Start);
        Check(Math.Abs(s.Ready(field) - own - 5.4) < 1e-9 && s.Ready(far) == away && s.Most(field, 0) == 5 && s.Most(port, 0) == 5, "it is ready at the port and the airfield beside it, and goes as one");
        var goal = places.Where(x => w.SideOf(x.Nation) == "red" && x.Kind == "airfield").OrderBy(x => x.Km(field)).First();
        Check(s.Order(field, goal, "blue", GroundWar.Drop, 5, 0, 0, true, Start) == null, "five battalions at once"); var m = w.War.Missions.Single();
        Check(m.Of == 5 && Math.Abs(s.OfDivisions(port) - 0.4) < 1e-9 && Math.Abs(s.Ready(field) - own - 0.4) < 1e-9, "they are the division's, not the base's: " + m.Of + ", " + s.OfDivisions(port));
        s.Recall(m, Start); for (int h = 1; h < 24; h++) s.Step(Start.AddHours(h)); Check(w.War.Missions.Count == 0 && Math.Abs(s.OfDivisions(port) - 5.4) < 1e-9 && Math.Abs(s.Ready(field) - own) - 5.4 < 1e-9, "called back they are there again: " + s.OfDivisions(port));
        w.War.Divisions.Add(new GroundWar.Bound { Order = 7, Division = "d", Name = "Test division \u2192 Baltic (X)", Nation = "US", To = port.Id, Since = Start, There = true }); w.War.Asked = 9;
        var back = GroundWar.Load(w.War.Save()); var b = back.Divisions.Single(); Check(b.Order == 7 && b.Division == "d" && b.Name.Contains("\u2192") && b.Nation == "US" && b.To == port.Id && b.Since == Start && b.There && back.Asked == 9 && Math.Abs(back.Ashore.Single().Battalions - 5.4) < 1e-9, "the record keeps them");
        var old = w.War.Save(); old.Remove("bound"); old.Remove("ashore"); old.Remove("asked"); Check(GroundWar.Load(old).Divisions.Count == 0, "and one from before opens");
        // It takes a place and can go on from there.
        s.Land(port, 0.6, Start.AddDays(1)); w.Guard = 0; Check(s.Order(field, goal, "blue", GroundWar.Drop, 6, 0, 1, true, Start.AddDays(1)) == null, "six"); w.War.Missions.Single().Strength = 400;
        for (int h = 24; h < 96 && w.War.Missions.Count > 0; h++) s.Step(Start.AddHours(h)); var held = w.War.At(goal.Id);
        Check(held != null && held.Of > 3 && held.Of <= held.Troops && s.Most(goal, 0) >= 3, "it holds the place and can go on: " + (held == null ? "lost" : held.Of + " of " + held.Troops));
        s.Land(port, 3, Start.AddDays(5)); w.Owner[port.Id] = "red"; s.Step(Start.AddDays(5)); Check(w.War.Ashore.Count == 0 && w.Said.Any(x => x.Contains("blue STOP") && x.Contains("lost with the base")), "with the port it is lost");
        // The other commanders never send it.
        s = Sim(out w, "landed", 0, 3); s.Step(Start); s.Land(P(s, "Support Activity Souda Bay"), 6, Start); for (int d = 1; d <= 25; d++) s.Step(Start.AddDays(d)); Check(w.War.Made > 0 && w.War.Ashore.Single().Battalions == 6, "the other commanders leave it where it is: " + w.War.Made + " missions");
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
        var s3 = Sim(out var w3, "record", 3, 3); foreach (var p in owner) w3.Owner[p.Key] = p.Value; w3.War = half; s3 = new GroundSim(roads, rails, places, w3, half) { Gates = gates }; for (int d = 9; d <= 16; d++) s3.Step(Start.AddDays(d)); w3.War = half;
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
