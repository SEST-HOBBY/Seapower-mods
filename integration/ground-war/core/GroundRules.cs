using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Mno.Ground;

// Ground missions in Global Command Operations (owner, 1 Jan 2027: "deploy some
// troops or muster up some resources and equipment ... send them down and
// capture another place. Or airlift some and drop them into some open area",
// roads that can be damaged, "except they don't stop things, they slow
// things", worldwide). This file is the record and the numbers, without game
// code; GroundSim.cs moves it on hour by hour, WorldGround.cs fits it to
// Dynamic Campaign Mod, GroundPage.cs shows it.
//
// A mission takes battalions from a base's pool, which runs out and fills again
// slowly, to a real place: by road, by rail on ground of its own side, or by
// air. A place that is held lives on what reaches it. The enemy plays by the
// same rules. What is left to chance depends on the campaign, the mission's
// number and the hour alone, so a save loaded again goes the same way.
internal sealed class GroundWar
{
    internal const string Format = "mno-ground/1";

    // ---- The player's settings ------------------------------------------------------

    internal static readonly string[] Paces = { "off", "seldom", "regularly", "often" };
    internal static readonly double[] PaceDays = { 0, 6, 3.5, 2 };
    internal int Enemy, Allies;
    internal static readonly string[] Maps = { "off", "main roads", "all roads" };
    internal int Map = 1; // the roads on the campaign map
    internal static readonly string[] Asks = { "the commanders", "me, when we attack", "me, always" };
    internal int Ask = 2; // who fights a battle for a place: nobody is asked, the player for his own attacks, and for attacks on his bases too

    // ---- The record -------------------------------------------------------------------

    internal const string Road = "road", Rail = "rail", Drop = "drop", Lift = "lift";
    internal enum Phase { Muster, Riding, Flying, Moving, Arrived, Fighting }

    internal sealed class Mission
    {
        internal int Id, Battalions, Arms, Zone, Turned;       // Arms: 0 motorised, 1 armoured. Zone: where they are dropped
        internal string Side, Nation, From, To, Way, Via = "";  // Via: the station where they leave the train
        internal Phase Phase;
        internal double Strength;                              // battalions still standing
        internal DateTime Begun, Leaves, At;                   // At: how far the record has been moved on
        internal double Lat, Lon, KmDone, KmLeft, HoursLeft, Driven, Wait, Supply = 1; // Wait: hours still to stand (a halt, a bridge that is down)
        internal int Link = -1, Passed = -1; internal double Along; // where they are on the network, and the broken bridge they have been got over
        internal string Why = "";                              // what they stand for
        internal bool Seen, Own;                               // the other side has seen them; the player gave the order
        internal double Of;                                    // how many of them belong to a division that was sent here (Landed)
    }

    internal sealed class Held
    {
        internal string Place, Side, From = "", How = "";      // From: what feeds it; How: in words
        internal double Supply = 1, Troops = 1, Share = 1;     // Share: what reaches it now, of what it needs
        internal DateTime Since, At;
        internal bool Told;                                    // that it runs short
        internal double Of;                                    // how many of Troops belong to a division
    }

    // A division the player asked for, and where he wants it. Order: while it musters, the order it comes of. To: null
    // or empty while it goes where it was meant to go.
    internal sealed class Bound
    {
        internal int Order; internal string Division = "", Name = "", Nation = "", To = ""; internal DateTime Since;
        internal bool There; // it has landed where he sent it, at the front of the land war
    }
    // What is left of divisions that have landed at a base of ours outside the land war: battalions to be sent from there.
    internal sealed class Landed { internal string Place, Side; internal double Battalions; }
    internal readonly List<Bound> Divisions = new List<Bound>();
    internal readonly List<Landed> Ashore = new List<Landed>();
    internal int Asked; // the newest order for a division that has been noted
    internal const int OfDivision = 6, OfBrigade = 3; // battalions of a division at full strength that can go out on missions
    internal const double PortKm = 20;                // they use the airfields and ports so near to the one they landed at

    internal sealed class Hit { internal DateTime At, Until; internal string By; internal bool Rail; }

    internal readonly List<Mission> Missions = new List<Mission>();
    internal readonly List<Held> Places = new List<Held>();
    internal readonly Dictionary<int, Hit> Down = new Dictionary<int, Hit>();                       // bridges; a railway's from RailBridges on
    internal readonly List<KeyValuePair<int, string>> Targets = new List<KeyValuePair<int, string>>(); // bridges a side has picked to be struck
    internal string Edition = "";                                                                   // of the roads whose numbers are used here
    internal readonly Dictionary<string, KeyValuePair<double, DateTime>> Away = new Dictionary<string, KeyValuePair<double, DateTime>>(StringComparer.Ordinal); // by base: battalions gone, and when that was counted
    internal readonly Dictionary<string, KeyValuePair<double, DateTime>> Worn = new Dictionary<string, KeyValuePair<double, DateTime>>(StringComparer.Ordinal); // by place: the part of its own garrison that fell in an attack it beat off, and when
    internal readonly HashSet<string> Founded = new HashSet<string>(StringComparer.Ordinal);       // places that have become bases of the campaign
    internal readonly Dictionary<string, string> Entered = new Dictionary<string, string>(StringComparer.Ordinal); // countries that were in nobody's camp, and the side whose troops went in first
    internal readonly Dictionary<string, string> Lent = new Dictionary<string, string>(StringComparer.Ordinal);    // such a country's place that became a base: the nation that runs it
    internal readonly List<string> Ended = new List<string>();
    internal int Made, Won, Lost, Opened, Fallen;
    internal DateTime NextEnemy, NextAllies, Ticked;
    internal const int RailBridges = 1000000, Kept = 12;

    internal Held At(string place) => Places.FirstOrDefault(h => h.Place == place);
    internal void Note(DateTime now, string what) { Ended.Insert(0, now.ToString("d MMM", CultureInfo.InvariantCulture) + ": " + what); if (Ended.Count > Kept) Ended.RemoveRange(Kept, Ended.Count - Kept); }

    // ---- Who can be sent ------------------------------------------------------------------

    internal const double RefillDays = 6; // a base has one more battalion ready after so many days
    // How many a base can send when nobody is away.
    internal static int PoolOf(string kind, bool home) => (kind == "NavalBase" ? 3 : kind == "AirBase" ? 2 : 1) + (home ? 2 : 0);
    internal double Ready(string place, int pool, DateTime now)
    {
        if (!Away.TryGetValue(place, out var gone)) return pool;
        return Math.Max(0, pool - Math.Max(0, gone.Key - Math.Max(0, (now - gone.Value).TotalDays) / RefillDays));
    }
    internal void Take(string place, int pool, double battalions, DateTime now) => Away[place] = new KeyValuePair<double, DateTime>(pool - Ready(place, pool, now) + battalions, now);
    internal void GiveBack(string place, int pool, double battalions, DateTime now) { double gone = pool - Ready(place, pool, now) - battalions; if (gone <= 0.01) Away.Remove(place); else Away[place] = new KeyValuePair<double, DateTime>(gone, now); }

    // A garrison that beat off an attack has its losses made good from the country within so many days.
    internal const double MendDays = 10;
    internal double WornNow(string place, DateTime now) => Worn.TryGetValue(place, out var w) ? Math.Max(0, w.Key * (1 - Math.Max(0, (now - w.Value).TotalDays) / MendDays)) : 0;
    internal void Wear(string place, double part, DateTime now) { double was = WornNow(place, now); if (part > 0.01 || was > 0) Worn[place] = new KeyValuePair<double, DateTime>(1 - (1 - was) * (1 - part), now); }

    // By DCM's career ranks (0 task force to 4 theatre): battalions in one mission, and missions at once.
    private static readonly int[] MostBattalions = { 1, 2, 3, 4, 6 }, MostMissions = { 1, 1, 2, 3, 4 };
    internal static int BattalionsFor(int rank) => MostBattalions[Math.Max(0, Math.Min(4, rank))];
    internal static int MissionsFor(int rank) => MostMissions[Math.Max(0, Math.Min(4, rank))];

    internal static readonly string[] ArmsWords = { "motorised infantry", "tanks and infantry" };
    private static readonly string[] Numbered = { "one", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };
    internal static string Count(double battalions) { int n = Math.Max(1, (int)Math.Round(battalions)); return (n < Numbered.Length ? Numbered[n] : n.ToString()) + (n == 1 ? " battalion" : " battalions"); }

    // The parts of the world whose commanders plan for themselves, so that the war on land is not always the same one.
    internal static string Area(double lat, double lon)
    {
        if (lon > 180) lon -= 360;
        return lat > 53 && lon > -30 && lon < 70 ? "the Baltic and the High North" : lat > 46 && lon > -12 && lon < 42 ? "central Europe" : lat > 10 && lon > -20 && lon < 36 ? "the Mediterranean and North Africa" :
            lat > 5 && lat < 46 && lon >= 36 && lon < 60 ? "the Gulf and the Red Sea" : lat > 0 && lat < 46 && lon >= 60 && lon < 95 ? "South Asia" : lat > 32 && lon >= 115 ? "Korea and Japan" : lat > -12 && lon >= 95 && lon < 150 ? "the South China Sea" :
            lat > 5 && lon < -55 ? "North America and the Caribbean" : lon < -30 ? "South America" : lat <= 10 && lon < 60 ? "southern Africa" : "the rest of the world";
    }
    internal const double Restful = 20;                                                            // days after which a part of the world is as likely as any to see the next mission
    internal readonly Dictionary<string, DateTime> Sent = new Dictionary<string, DateTime>(StringComparer.Ordinal); // side|area and side|place: when its commanders sent troops there last
    internal double Turn(string side, Place p, DateTime now)
    {
        double Since(string where, double least) => Sent.TryGetValue(side + "|" + where, out DateTime last) ? least + (1 - least) * Math.Min(1, Math.Max(0, (now - last).TotalDays) / Restful) : 1;
        return Since(Area(p.Lat, p.Lon), 0.08) * Since(p.Id, 0.2); // nor at the same place again and again
    }
    internal void SentTo(string side, Place p, DateTime now)
    {
        foreach (string old in Sent.Where(s => (now - s.Value).TotalDays > Restful).Select(s => s.Key).ToList()) Sent.Remove(old);
        Sent[side + "|" + Area(p.Lat, p.Lon)] = Sent[side + "|" + p.Id] = now;
    }

    // ---- Movement ------------------------------------------------------------------------------

    // Columns on the march, halts for each vehicle's ills with them: about 45 km/h on a motorway,
    // 20 km/h and less on tracks. After ten hours at the wheel a halt of ten.
    private static readonly double[] RoadKmh = { 45, 38, 30, 18 };
    internal const double Steep = 0.65, Hostile = 0.5, Tanks = 0.85, RailKmh = 35, OffRoadKmh = 9, OnFootKmh = 4, DriveHours = 10, RestHours = 10, Fastest = 45;
    // ground: 0 closed, 1 our side's, 2 the enemy's, where one feels one's way forward.
    internal static double Speed(bool rail, GroundRoads.Road r, int ground, int arms)
    {
        if (ground == 0 || rail && ground != 1) return 0;
        return rail ? RailKmh * (r.Steep ? 0.8 : 1) : RoadKmh[r.Class] * (r.Steep ? Steep : 1) * (ground == 2 ? Hostile : 1) * (arms == 1 ? Tanks : 1);
    }

    // Calling the men in, loading, forming the column; a train or a transport aircraft takes longer to load.
    internal static double MusterHours(string way, int battalions, int arms) => (way == Road ? 6 : way == Rail ? 14 : 12) + 2.0 * battalions + (arms == 1 ? 2 : 0);

    // The whole time on the way, halts with it.
    internal static double WithHalts(double hours, double driven = 0) => hours + Math.Floor(Math.Max(0, driven + hours - 0.01) / DriveHours) * RestHours;

    // ---- Roads, bridges and railways that are hit -------------------------------------------------

    // What a broken bridge costs a column until it is repaired: a ford or a pontoon ferry, by the river's width.
    private static readonly double[] WaitHours = { 0, 4, 9, 18 }, RepairDays = { 0, 3, 6, 11 };
    internal static double WaitAt(int wide) => WaitHours[Math.Max(1, Math.Min(3, wide))];
    internal double WaitNow(int bridge, int wide, DateTime now)
    {
        if (!Down.TryGetValue(bridge, out var hit) || now >= hit.Until) return 0;
        // The engineers' crossing gets better while the bridge is mended.
        double left = (hit.Until - now).TotalHours / Math.Max(1, (hit.Until - hit.At).TotalHours);
        return WaitAt(wide) * (0.4 + 0.6 * left);
    }
    // How much warhead weight breaks it, as Dynamic Campaign Mod counts it (an Admiralty strike on a railway junction
    // needs 200); under Holds of that it still carries.
    private static readonly double[] Weights = { 0, 120, 240, 480 };
    internal const double Guard = 0.3; // stays behind at a place that was taken, when its troops go on
    internal const double Holds = 0.5; internal const int MostTargets = 6;
    internal static double BreakWeight(int wide) => Weights[Math.Max(1, Math.Min(3, wide))];
    internal static double RepairFor(int wide, double share) => RepairDays[Math.Max(1, Math.Min(3, wide))] * Math.Max(0.4, Math.Min(1.5, share));
    internal static string Day(DateTime t) => t.ToString("d MMM", CultureInfo.InvariantCulture);
    internal void Break(int bridge, int wide, double share, string by, bool rail, DateTime now)
    {
        double days = RepairFor(wide, share);
        DateTime until = now.AddDays(days);
        if (Down.TryGetValue(bridge, out var was) && was.Until > now) until = was.Until.AddDays(days * 0.5); // hit again: longer, not for ever
        if (until > now.AddDays(21)) until = now.AddDays(21);
        Down[bridge] = new Hit { At = now, Until = until, By = by, Rail = rail };
    }
    internal void Mend(DateTime now) { foreach (int b in Down.Where(d => now >= d.Value.Until).Select(d => d.Key).ToList()) Down.Remove(b); }

    // ---- Supply ---------------------------------------------------------------------------------------

    internal const double StockDays = 3, AirShare = 0.35, SeaShare = 0.85, Short = 0.35, Starving = 0.15;
    // Lorries with two drivers run twenty hours a day: a round trip that takes no longer brings all that is needed.
    internal static double RoadShare(double hoursOneWay) => Math.Min(1, 20 / (2 * hoursOneWay + 2));
    internal static double RailShareOf(double hoursOneWay) => Math.Min(1, 40 / (2 * hoursOneWay + 8));
    // A place uses up what it has in StockDays and lives on what reaches it after that.
    internal static double Supply(double now, double share, double hours) => share + (now - share) * Math.Exp(-hours / 24 / StockDays);
    internal static double Fights(double supply) => 0.35 + 0.65 * Math.Max(0, Math.Min(1, supply));
    internal static readonly string[] SupplyWords = { "starving", "short of everything", "getting by", "well supplied" };
    internal static string SupplyWord(double supply) => SupplyWords[supply < Starving ? 0 : supply < Short ? 1 : supply < 0.75 ? 2 : 3];

    // ---- The fight ---------------------------------------------------------------------------------------

    internal struct Settled { internal bool Taken; internal double Attackers, Defenders, Odds; } // what is left of each, as a share

    // Defenders who had time to dig in count half as much again, tanks a third more; supply counts for both.
    internal const double DugIn = 1.5, Armour = 1.3;
    internal static double Attack(double battalions, int arms, double supply) => battalions * (arms == 1 ? Armour : 1) * Fights(supply);
    internal static double Defence(double battalions, double supply) => battalions * DugIn * Fights(supply);
    internal static double Chance(double attack, double defence) { if (defence <= 0.01) return 1; double f = attack / defence; return f * f / (f * f + 1); }
    internal static Settled Settle(double attack, double defence, double roll, double spread)
    {
        double odds = Chance(attack, defence), even = Math.Max(0.15, Math.Min(1, 2 * Math.Min(odds, 1 - odds)));
        bool taken = roll < odds;
        double winner = 1 - (0.08 + 0.37 * even) * (0.8 + 0.4 * spread), loser = Math.Max(0, 0.45 - 0.35 * (1 - even) + 0.2 * (spread - 0.5));
        return new Settled { Taken = taken, Odds = odds, Attackers = defence <= 0.01 ? 1 : taken ? winner : loser, Defenders = taken ? 0 : winner };
    }
    private static readonly string[] OddsWords = { "poor", "against us", "about even", "good", "very good" };
    internal static string OddsWord(double odds) => OddsWords[odds < 0.2 ? 0 : odds < 0.42 ? 1 : odds < 0.6 ? 2 : odds < 0.82 ? 3 : 4];

    // ---- By air --------------------------------------------------------------------------------------------

    internal const double AirKmh = 700, AirReachKm = 3500;
    // Who flies a mission from a nation's own base, and how far out: about four fifths of the range the type has with a
    // battalion's vehicles aboard (Wikipedia, 2 January 2027: C-17A 5,700 km with 58 t, A400M 4,500 km with 30 t, Il-76MD-90A
    // 5,000 km, C-130H 3,800 km; the Y-20 taken as the C-17A). They are the military ones of the same nations' airlift
    // (world-sandbox/landings_airlift.py, FLEETS; the nation's longest-legged). From a place taken from somebody else
    // whoever is at hand flies.
    private static readonly Dictionary<string, (string, int)> Transports = Flying(
        ("C-17As", 4500, "US UK Australia Canada India Qatar UAE Kuwait Netherlands Norway Poland Sweden"), ("Y-20s", 4500, "China"),
        ("A400Ms", 3500, "France Germany Spain Turkey Belgium Indonesia"), ("Il-76s", 4000, "Russia Iran North_Korea Pakistan Algeria Vietnam"));
    private static Dictionary<string, (string, int)> Flying(params (string Name, int Km, string Of)[] types) =>
        types.SelectMany(t => t.Of.Split(' ').Select(n => (n, t))).ToDictionary(x => x.n, x => (x.t.Name, x.t.Km), StringComparer.Ordinal);
    internal static (string Name, int Km) Transport(string nation) => nation == null ? ("transports", (int)AirReachKm) : Transports.TryGetValue(nation, out var t) ? t : ("C-130s", 3000);
    internal static readonly int[] DropKm = { 2, 15, 40 };
    internal static readonly string[] DropWords = { "on the place itself", "close by, about 15 km out", "in open country, about 40 km out" };
    // What a transport flight loses, by how near the enemy's fighters and air defences are: nearest to the place it is worst.
    internal static double AirRisk(int guns, int zone) => Math.Min(0.6, 0.05 * guns + (guns > 0 ? zone == 0 ? 0.18 : zone == 1 ? 0.06 : 0 : 0));
    internal static string RiskWord(double risk) => risk <= 0.01 ? "none known" : risk < 0.12 ? "low" : risk < 0.28 ? "real" : "high";

    // ---- Kept with the saved game -----------------------------------------------------------------------------

    private static string T(DateTime t) => t == default ? "" : t.ToString("s", CultureInfo.InvariantCulture);
    private static DateTime T(object t) => (string)t == "" ? default : DateTime.ParseExact((string)t, "s", CultureInfo.InvariantCulture);
    private static List<object> Numbers(params double[] all) => all.Select(v => (object)Math.Round(v, 7)).ToList();
    private static double[] Numbers(Dictionary<string, object> from, string key) => ((List<object>)from[key]).Select(v => Convert.ToDouble(v, CultureInfo.InvariantCulture)).ToArray();
    private static string[] Words(Dictionary<string, object> from, string key) => ((List<object>)from[key]).Cast<string>().ToArray();

    internal Dictionary<string, object> Save() => new Dictionary<string, object>
    {
        ["format"] = Format, ["set"] = Numbers(Enemy, Allies, Map, Ask), ["tally"] = Numbers(Made, Won, Lost, Opened, Fallen), ["next"] = new List<object> { T(NextEnemy), T(NextAllies), T(Ticked) }, ["ended"] = Ended.Cast<object>().ToList(), ["founded"] = Founded.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
        ["missions"] = Missions.Select(m => (object)new Dictionary<string, object>
        {
            ["n"] = Numbers(m.Id, m.Battalions, m.Arms, m.Zone, m.Turned, (int)m.Phase, m.Link, m.Passed, m.Seen ? 1 : 0, m.Own ? 1 : 0), ["at"] = Numbers(m.Strength, m.Lat, m.Lon, m.KmDone, m.KmLeft, m.HoursLeft, m.Driven, m.Wait, m.Along, m.Supply, m.Of),
            ["words"] = new List<object> { m.Side, m.Nation ?? "", m.From, m.To, m.Way, m.Why, m.Via }, ["when"] = new List<object> { T(m.Begun), T(m.Leaves), T(m.At) }
        }).ToList(),
        ["places"] = Places.Select(h => (object)new Dictionary<string, object> { ["words"] = new List<object> { h.Place, h.Side, h.From, h.How }, ["n"] = Numbers(h.Supply, h.Troops, h.Share, h.Told ? 1 : 0, h.Of), ["when"] = new List<object> { T(h.Since), T(h.At) } }).ToList(),
        ["down"] = Down.Select(d => (object)new Dictionary<string, object> { ["n"] = Numbers(d.Key, d.Value.Rail ? 1 : 0), ["words"] = new List<object> { d.Value.By ?? "", T(d.Value.At), T(d.Value.Until) } }).ToList(),
        ["targets"] = Targets.Select(t => (object)new Dictionary<string, object> { ["n"] = Numbers(t.Key), ["words"] = new List<object> { t.Value } }).ToList(), ["edition"] = Edition,
        ["entered"] = Entered.ToDictionary(e => e.Key, e => (object)e.Value), ["sent"] = Sent.ToDictionary(a => a.Key, a => (object)T(a.Value)), ["worn"] = Worn.ToDictionary(w => w.Key, w => (object)new List<object> { Math.Round(w.Value.Key, 4), T(w.Value.Value) }), ["lent"] = Lent.OrderBy(l => l.Key, StringComparer.Ordinal).Select(l => (object)(l.Key + "=" + l.Value)).ToList(),
        ["bound"] = Divisions.Select(b => (object)new Dictionary<string, object> { ["n"] = Numbers(b.Order, b.There ? 1 : 0), ["words"] = new List<object> { b.Division, b.Name, b.Nation, b.To, T(b.Since) } }).ToList(),
        ["asked"] = Numbers(Asked), ["ashore"] = Ashore.Select(l => (object)new Dictionary<string, object> { ["n"] = Numbers(l.Battalions), ["words"] = new List<object> { l.Place, l.Side } }).ToList(),
        ["away"] = Away.ToDictionary(a => a.Key, a => (object)new List<object> { Math.Round(a.Value.Key, 3), T(a.Value.Value) })
    };

    internal static GroundWar Load(Dictionary<string, object> kept)
    {
        if (!(kept.TryGetValue("format", out object format) && format as string == Format)) return null;
        double[] set = Numbers(kept, "set"), tally = Numbers(kept, "tally"); var next = (List<object>)kept["next"];
        var g = new GroundWar { Enemy = (int)set[0], Allies = (int)set[1], Map = (int)set[2], Ask = set.Length > 3 ? Math.Max(0, Math.Min(2, (int)set[3])) : 2, Made = (int)tally[0], Won = (int)tally[1], Lost = (int)tally[2], Opened = (int)tally[3], Fallen = (int)tally[4], NextEnemy = T(next[0]), NextAllies = T(next[1]), Ticked = T(next[2]) };
        g.Ended.AddRange(Words(kept, "ended")); g.Founded.UnionWith(Words(kept, "founded"));
        foreach (Dictionary<string, object> k in (List<object>)kept["missions"])
        {
            double[] n = Numbers(k, "n"), a = Numbers(k, "at"); string[] w = Words(k, "words"); var t = ((List<object>)k["when"]).Select(T).ToArray();
            g.Missions.Add(new Mission
            {
                Id = (int)n[0], Battalions = (int)n[1], Arms = (int)n[2], Zone = (int)n[3], Turned = (int)n[4], Phase = (Phase)(int)n[5], Link = (int)n[6], Passed = (int)n[7], Seen = n[8] == 1, Own = n[9] == 1,
                Strength = a[0], Lat = a[1], Lon = a[2], KmDone = a[3], KmLeft = a[4], HoursLeft = a[5], Driven = a[6], Wait = a[7], Along = a[8], Supply = a[9], Of = a.Length > 10 ? a[10] : 0, Side = w[0], Nation = w[1], From = w[2], To = w[3], Way = w[4], Why = w[5], Via = w[6], Begun = t[0], Leaves = t[1], At = t[2]
            });
        }
        foreach (Dictionary<string, object> k in (List<object>)kept["places"])
        {
            double[] n = Numbers(k, "n"); string[] w = Words(k, "words"); var t = ((List<object>)k["when"]).Select(T).ToArray();
            g.Places.Add(new Held { Place = w[0], Side = w[1], From = w[2], How = w[3], Supply = n[0], Troops = n[1], Share = n[2], Told = n[3] == 1, Of = n.Length > 4 ? n[4] : 0, Since = t[0], At = t[1] });
        }
        foreach (Dictionary<string, object> k in (List<object>)kept["down"]) { double[] n = Numbers(k, "n"); string[] w = Words(k, "words"); g.Down[(int)n[0]] = new Hit { Rail = n[1] == 1, By = w[0], At = T((object)w[1]), Until = T((object)w[2]) }; }
        if (kept.TryGetValue("targets", out object targets)) foreach (Dictionary<string, object> k in (List<object>)targets) g.Targets.Add(new KeyValuePair<int, string>((int)Numbers(k, "n")[0], Words(k, "words")[0]));
        if (kept.TryGetValue("edition", out object edition)) g.Edition = (string)edition;
        if (kept.TryGetValue("entered", out object entered)) foreach (var e in (Dictionary<string, object>)entered) g.Entered[e.Key] = (string)e.Value;
        if (kept.TryGetValue("sent", out object sent)) foreach (var p in (Dictionary<string, object>)sent) g.Sent[p.Key] = T(p.Value);
        if (kept.TryGetValue("worn", out object worn)) foreach (var p in (Dictionary<string, object>)worn) { var v = (List<object>)p.Value; g.Worn[p.Key] = new KeyValuePair<double, DateTime>(Convert.ToDouble(v[0], CultureInfo.InvariantCulture), T(v[1])); }
        if (kept.TryGetValue("bound", out object bound)) foreach (Dictionary<string, object> k in (List<object>)bound) { double[] n = Numbers(k, "n"); string[] w = Words(k, "words"); g.Divisions.Add(new Bound { Order = (int)n[0], There = n[1] == 1, Division = w[0], Name = w[1], Nation = w[2], To = w[3], Since = T((object)w[4]) }); }
        if (kept.ContainsKey("asked")) g.Asked = (int)Numbers(kept, "asked")[0];
        if (kept.TryGetValue("ashore", out object ashore)) foreach (Dictionary<string, object> k in (List<object>)ashore) { string[] w = Words(k, "words"); g.Ashore.Add(new Landed { Place = w[0], Side = w[1], Battalions = Numbers(k, "n")[0] }); }
        if (kept.ContainsKey("lent")) foreach (string l in Words(kept, "lent")) g.Lent[l.Split('=')[0]] = l.Split('=')[1];
        foreach (var p in (Dictionary<string, object>)kept["away"]) { var v = (List<object>)p.Value; g.Away[p.Key] = new KeyValuePair<double, DateTime>(Convert.ToDouble(v[0], CultureInfo.InvariantCulture), T(v[1])); }
        return g;
    }
}
