using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// Satellites in Global Command Operations: what each side's do for it, what
// takes that away, and the steps of a war in orbit up to the nuclear one
// (owner, 1 January 2027: "emphasis on the satellite system and potential
// upgrades to it in terms of constellations and the access to information",
// "tactical anti-satellite weapons in a similar sense to the escalation for
// nuclear war"). MNO's own work from public knowledge; no game types, no other
// mod's code or data, so it can be used and tested on its own. SpaceStations.cs
// has the places on the ground, WorldSpace.cs the campaign, SpacePage.cs F11.
//
// A country has a number of satellites for each of six services. Radar, camera
// and signals satellites fly low: they pass over a place and are gone, and a
// missile reaches them. Communications, navigation and missile warning are far
// out: no missile in this campaign reaches them, they can only be jammed or
// lose their ground stations.
internal sealed class SpaceWar
{
    internal const string Format = "mno-space/1";
    internal const int Services = 6;
    internal static readonly SpaceService[] Each = { SpaceService.Radar, SpaceService.Camera, SpaceService.Signals, SpaceService.Comms, SpaceService.Navigation, SpaceService.Warning };
    internal static bool Low(SpaceService s) => s <= SpaceService.Signals;
    internal static bool Jammable(SpaceService s) => s != SpaceService.Signals && s != SpaceService.Warning;

    // ---- What each country has in 2028 ------------------------------------------
    // Rough numbers, MNO's own estimates of satellites that matter to a war at
    // sea, not a count of everything in orbit: radar, camera, signals,
    // communications, navigation, warning. A country that is not here has none.
    private static readonly Dictionary<string, int[]> start = new Dictionary<string, int[]>(StringComparer.Ordinal)
    {
        ["US"] = new[] { 10, 12, 10, 20, 31, 8 }, ["Russia"] = new[] { 2, 3, 5, 10, 24, 4 },
        ["China"] = new[] { 24, 24, 12, 14, 35, 5 }, // radar and camera: China, below
        ["Japan"] = new[] { 3, 4, 0, 3, 7, 0 }, ["UK"] = new[] { 0, 1, 0, 6, 0, 0 }, ["France"] = new[] { 0, 5, 3, 3, 6, 0 }, ["Germany"] = new[] { 5, 1, 0, 2, 6, 0 },
        ["Italy"] = new[] { 6, 1, 0, 3, 6, 0 }, ["Spain"] = new[] { 1, 0, 0, 2, 3, 0 }, ["India"] = new[] { 4, 6, 1, 8, 7, 0 }, ["Israel"] = new[] { 2, 3, 0, 1, 0, 0 },
        ["South_Korea"] = new[] { 4, 2, 0, 2, 0, 0 }, ["Turkey"] = new[] { 0, 2, 0, 4, 0, 0 }, ["Canada"] = new[] { 3, 0, 0, 1, 0, 0 }, ["Australia"] = new[] { 0, 0, 0, 3, 0, 0 },
        ["UAE"] = new[] { 1, 1, 0, 2, 0, 0 }, ["Brazil"] = new[] { 0, 0, 0, 1, 0, 0 }, ["Pakistan"] = new[] { 0, 2, 0, 2, 0, 0 }, ["Iran"] = new[] { 0, 1, 0, 0, 0, 0 },
        ["North_Korea"] = new[] { 0, 1, 0, 0, 0, 0 }, ["Vietnam"] = new[] { 0, 1, 0, 1, 0, 0 }, ["Indonesia"] = new[] { 0, 0, 0, 2, 0, 0 }, ["Algeria"] = new[] { 0, 2, 0, 1, 0, 0 },
        ["Thailand"] = new[] { 0, 1, 0, 1, 0, 0 }, ["Norway"] = new[] { 0, 0, 0, 1, 0, 0 }, ["Egypt"] = new[] { 0, 1, 0, 1, 0, 0 }, ["Saudi"] = new[] { 0, 0, 0, 2, 0, 0 }
    };
    // SpaceChinaLooks in sest_runtime.ini: China's radar satellites, and as many with a camera. US reports count over 510
    // Chinese reconnaissance satellites. With 24 both sides look at a place about equally often; with 12, as first
    // built, the allies' small fleets gave the other side twice the looks. A campaign keeps the number it was counted
    // with, and one begun with another number is brought to this one when it is loaded, less what it has lost.
    internal const int ChinaFirst = 12, ChinaMost = 48;
    internal static int China
    {
        get => start["China"][0];
        set => start["China"][0] = start["China"][1] = Math.Max(1, Math.Min(ChinaMost, value));
    }

    // Any side can buy pictures and lines from companies.
    private static readonly int[] bought = { 1, 2, 0, 3, 6, 0 };

    internal static int Began(string nation, SpaceService s) => start.TryGetValue(nation, out var n) ? n[(int)s] : 0;

    // ---- The record, kept with the score -----------------------------------------

    internal sealed class Jam { internal string By; internal SpaceService Service; internal DateTime From; }
    internal sealed class Lift { internal string Side, Nation, Site; internal SpaceService Service; internal DateTime At; }
    internal sealed class Ask { internal string Place, Name; internal double Lat, Lon; internal DateTime Given, At; }
    internal sealed class Look { internal string Side, Source; internal int Mover; internal double Lat, Lon; internal bool Known; internal DateTime Seen, At; }

    internal readonly SortedDictionary<string, int[]> Fleet = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
    internal readonly SortedDictionary<string, double[]> Wear = new SortedDictionary<string, double[]>(StringComparer.Ordinal); // debris: parts of a satellite lost
    internal readonly Dictionary<string, DateTime> Shut = new Dictionary<string, DateTime>();    // a struck station
    internal readonly Dictionary<string, int> Fired = new Dictionary<string, int>();             // missiles against satellites gone from a station
    internal readonly Dictionary<string, int> Tries = new Dictionary<string, int>();             // every shot at a satellite by side, misses too
    internal readonly Dictionary<string, DateTime> Released = new Dictionary<string, DateTime>();
    internal readonly Dictionary<string, string> Why = new Dictionary<string, string>();
    internal readonly Dictionary<string, int> Shot = new Dictionary<string, int>();              // satellites a side has shot down
    internal readonly Dictionary<string, DateTime> Next = new Dictionary<string, DateTime>();    // an AI's next step: "red jam", "blue lift" ...
    internal readonly List<Jam> Jams = new List<Jam>();
    internal readonly List<Lift> Lifts = new List<Lift>();
    internal readonly List<Ask> Asks = new List<Ask>();
    internal readonly List<Look> Looks = new List<Look>();   // pictures on their way to whoever needs them
    internal double Debris;
    internal DateTime Day;                                   // the last day debris took its toll
    internal DateTime? Burst;                                // a nuclear warhead went off in orbit
    internal bool Hunted;                                    // the enemy plans on what it has found, in this campaign
    internal int New, Under;                                 // groups located and looks of the enemy's since the last message about them
    internal string Newest = "";
    internal DateTime ToldAt, WarnedAt;                        // when those messages were last due
    internal bool Changed;                                   // satellites came or went: their passes are to be worked out anew. Not saved.

    internal int[] Of(string nation)
    {
        if (!Fleet.TryGetValue(nation, out var n)) Fleet[nation] = n = start.TryGetValue(nation, out var began) ? (int[])began.Clone() : new int[Services];
        return n;
    }

    // ---- How well a service works for a side ----------------------------------------

    internal int Count(IEnumerable<string> nations, SpaceService s) => (Burst != null && Low(s) ? 0 : bought[(int)s]) + nations.Sum(n => Of(n)[(int)s]); // a burst takes the companies' too
    internal static int BeganWith(IEnumerable<string> nations, SpaceService s) => bought[(int)s] + nations.Sum(n => Began(n, s));

    internal const double GroundShare = 0.6;  // what a side loses with every station of a service out; the rest goes by other ways
    internal const double JamShare = 0.35;    // what one jamming takes, of what is left
    internal const double JamHours = 12, JamRest = 12; // how long it lasts, and until the same transmitters can do it again
    internal const int JamMost = 3;           // at once, for one side

    internal bool Out(string station, DateTime now) => Shut.TryGetValue(station, out DateTime until) && until > now;
    internal DateTime? OutUntil(string station, DateTime now) => Out(station, now) ? Shut[station] : (DateTime?)null;
    internal void Close(string station, DateTime until) { if (!Shut.TryGetValue(station, out DateTime had) || had < until) Shut[station] = until; }

    internal static IEnumerable<GroundStation> Stations(ICollection<string> nations, StationRole role) => GroundStation.All.Where(g => g.Does(role) && nations.Contains(g.Nation));

    internal double Ground(ICollection<string> nations, SpaceService s, DateTime now)
    {
        int all = 0, lost = 0;
        foreach (var g in Stations(nations, GroundStation.RoleOf(s))) { all++; if (Out(g.Id, now)) lost++; }
        return all == 0 ? 1 : 1 - GroundShare * lost / all;
    }

    internal int JamsOn(string side, SpaceService s, DateTime now) => Jams.Count(j => j.By == CampaignScore.Other(side) && j.Service == s && j.From <= now && now < j.From.AddHours(JamHours));

    // 0 to 1: the share of a side's satellites of this kind that it has the use of now.
    internal double Share(string side, ICollection<string> nations, SpaceService s, DateTime now) =>
        Ground(nations, s, now) * Math.Pow(1 - JamShare, JamsOn(side, s, now));

    // 0 to 1: how well a side is served, against what a war across an ocean needs.
    private static readonly double[] need = { 10, 10, 10, 12, 24, 5 };
    internal double Level(string side, ICollection<string> nations, SpaceService s, DateTime now) =>
        Math.Min(1, Count(nations, s) / need[(int)s]) * Share(side, nations, s, now);

    internal static string Words(double level) => level >= 0.8 ? "good" : level >= 0.5 ? "fair" : level >= 0.25 ? "poor" : level > 0.02 ? "very poor" : "none";

    // ---- What that does -----------------------------------------------------------

    // A side whose eyes over the sea (radar and signals) are down to this share
    // of what it began with no longer knows where the other's ships are.
    internal const double BlindShare = 0.4;
    internal double Eyes(string side, ICollection<string> nations, DateTime now)
    {
        double had = 0, has = 0;
        foreach (var s in new[] { SpaceService.Radar, SpaceService.Signals })
        {
            had += BeganWith(nations, s);
            has += Count(nations, s) * Share(side, nations, s, now);
        }
        return had <= 0 ? 1 : Math.Min(1, has / had);
    }
    internal bool Blind(string side, ICollection<string> nations, DateTime now) => Eyes(side, nations, now) < BlindShare;

    // Land-attack missiles find their target by satellite navigation, and by
    // other means less well: the share of their weight that arrives on target.
    internal const double WithoutNavigation = 0.7;
    internal double Aim(string side, ICollection<string> nations, DateTime now) => WithoutNavigation + (1 - WithoutNavigation) * Math.Min(1, Level(side, nations, SpaceService.Navigation, now));

    // Missiles that are told of their target's moves by satellite in flight.
    internal const double LinkLevel = 0.4;
    internal bool Links(string side, ICollection<string> nations, DateTime now) => Level(side, nations, SpaceService.Comms, now) >= LinkLevel;

    // A side that no longer sees missiles coming keeps a finger closer to the
    // trigger: its own nuclear missiles are released sooner (NuclearRules.LosingShare).
    internal const double WarningLevel = 0.5, NervousShare = 0.45;
    internal bool Warned(string side, ICollection<string> nations, DateTime now) =>
        BeganWith(nations, SpaceService.Warning) == 0 || Level(side, nations, SpaceService.Warning, now) >= WarningLevel * Math.Min(1, BeganWith(nations, SpaceService.Warning) / need[(int)SpaceService.Warning]);

    // ---- Who gets to see it --------------------------------------------------------
    // By a commander's place in the ladder (0 a task force ... 4 and up the
    // theatre): how far around his own forces pictures reach him, after how many
    // minutes, and how many looks a day he may ask for.
    internal static double ReachNm(int rank) => rank <= 0 ? 500 : rank == 1 ? 750 : rank == 2 ? 1500 : rank == 3 ? 3000 : 99999;
    internal static double Minutes(int rank) => rank <= 0 ? 40 : rank == 1 ? 30 : rank == 2 ? 20 : rank == 3 ? 12 : 8;
    internal static int AsksADay(int rank) => rank <= 0 ? 1 : rank == 1 ? 2 : rank == 2 ? 3 : rank == 3 ? 4 : 6;
    internal const double SlowMost = 3; // without communications satellites it takes this many times as long

    internal double Delay(int rank, string side, ICollection<string> nations, DateTime now) =>
        Minutes(rank) * (SlowMost - (SlowMost - 1) * Math.Min(1, Level(side, nations, SpaceService.Comms, now)));

    internal const double AskNm = 200, AskSoonest = 2, AskLatest = 24;
    // Hours until a satellite can be turned to a place: the more there are, the sooner.
    internal double AskHours(string side, ICollection<string> nations, DateTime now)
    {
        double looks = Count(nations, SpaceService.Radar) * Share(side, nations, SpaceService.Radar, now) + 0.5 * Count(nations, SpaceService.Camera) * Share(side, nations, SpaceService.Camera, now);
        return looks <= 0 ? AskLatest : Math.Max(AskSoonest, Math.Min(AskLatest, 48 / looks));
    }
    internal int AskedToday(DateTime now) => Asks.Count(a => a.Given > now.AddHours(-24));

    // ---- The satellites as they pass ------------------------------------------------
    // A pass on the map stands for a group of satellites that fly side by side:
    // up to Tracks groups for a service, each with a swath as wide as its
    // satellites' together. So the looks a day follow the number of satellites,
    // and a day's passes are not worked out for fifty of them.
    internal const int Tracks = 3;
    private static readonly double[] swath = { 150, 120, 400 };
    private static readonly double[] inclination = { 97.4, 97.9, 63.4 }, minutes = { 95.2, 96.6, 107.4 };
    internal const double SwathMost = 1400;

    internal sealed class Group { internal SpaceService Service; internal int Index, Satellites; internal double SwathNm, Inclination, Minutes; }

    internal List<Group> Groups(ICollection<string> nations)
    {
        var groups = new List<Group>();
        foreach (var s in Each.Where(Low))
        {
            int n = Count(nations, s), tracks = Math.Min(Tracks, n);
            for (int i = 0; i < tracks; i++)
            {
                int of = n / tracks + (i < n % tracks ? 1 : 0);
                groups.Add(new Group { Service = s, Index = i, Satellites = of, SwathNm = Math.Min(SwathMost, of * swath[(int)s]), Inclination = inclination[(int)s], Minutes = minutes[(int)s] });
            }
        }
        return groups;
    }

    // Whether this pass brings anything, with stations out and jamming: the same
    // answer for the same pass every time it is asked. draw: 0 to 1, from the pass.
    internal bool Works(string side, ICollection<string> nations, SpaceService s, DateTime now, double draw) => draw < Share(side, nations, s, now);

    internal static double Draw(string text)
    {
        uint h = 2166136261;
        foreach (char c in text) h = unchecked((h ^ c) * 16777619);
        h ^= h >> 15; h = unchecked(h * 2246822519); h ^= h >> 13; h = unchecked(h * 3266489917); h ^= h >> 16;
        return h / 4294967296.0;
    }

    // ---- Jamming, from the first day ----------------------------------------------------

    // Transmitters: a side's working stations that jam, and those it built.
    internal int Jammers(ICollection<string> nations, int built, DateTime now) => Math.Min(JamMost, Stations(nations, StationRole.Jam).Count(g => !Out(g.Id, now)) + built);
    internal int JamsFree(string side, ICollection<string> nations, int built, DateTime now) =>
        Math.Max(0, Jammers(nations, built, now) - Jams.Count(j => j.By == side && now < j.From.AddHours(JamHours + JamRest)));

    internal string Disturb(string side, ICollection<string> nations, int built, SpaceService s, DateTime now)
    {
        if (!Jammable(s)) return "They cannot be jammed.";
        if (JamsFree(side, nations, built, now) <= 0) return "No transmitter is free for it now.";
        Jams.Add(new Jam { By = side, Service = s, From = now });
        return null;
    }

    // ---- New satellites ----------------------------------------------------------------

    internal static double LiftDays(SpaceService s) => Low(s) ? 4 : 10;
    internal static int LiftCost(SpaceService s) => Low(s) ? 150 : 400; // Dynamic Campaign Mod's points
    internal const int MoreAtMost = 8;                                  // beyond what a country began with
    internal static int LiftGives(SpaceService s) => Low(s) ? 2 : 1;    // small ones go up two at a time

    internal List<GroundStation> Pads(ICollection<string> nations, DateTime now) =>
        Stations(nations, StationRole.Launch).Where(g => !Out(g.Id, now) && Lifts.All(l => l.Site != g.Id)).ToList();

    internal bool Room(string nation, SpaceService s) =>
        Of(nation)[(int)s] + Lifts.Where(l => l.Nation == nation && l.Service == s).Sum(l => LiftGives(s)) < Began(nation, s) + MoreAtMost;

    internal Lift Send(string side, GroundStation pad, SpaceService s, DateTime now)
    {
        var lift = new Lift { Side = side, Nation = pad.Nation, Site = pad.Id, Service = s, At = now.AddDays(LiftDays(s)) };
        Lifts.Add(lift);
        return lift;
    }

    // A rocket waits for its pad to be repaired.
    internal List<Lift> Up(DateTime now)
    {
        var gone = new List<Lift>();
        foreach (var l in Lifts.Where(l => l.At <= now).ToList())
        {
            if (OutUntil(l.Site, now) is DateTime until) { l.At = until.AddDays(1); continue; }
            Of(l.Nation)[(int)l.Service] += LiftGives(l.Service);
            Lifts.Remove(l); gone.Add(l); Changed |= Low(l.Service);
        }
        return gone;
    }

    // ---- Shooting satellites down ------------------------------------------------------
    // Locked like nuclear weapons, a step below them: until a side is at
    // LosingShare of its war will and behind, or the other side has done it.
    internal const double LosingShare = 0.6;
    internal const string First = "first", Loses = "losing", Ordered = "ordered";
    internal const double Hits = 0.75, HitsOld = 0.4;       // a missile made for it; an older SM-3, whose reach ends just below most of them
    internal const double FirstWill = -12, ShotAiHours = 30, AnswerHours = 6;
    internal const double DebrisLoss = 0.004;               // of every country's low satellites a day, for each one shot down

    internal static bool Never; // SpaceWeapons=0 in sest_runtime.ini
    internal bool Open(string side) => !Never && side != null && Released.ContainsKey(side);
    internal static bool Losing(double will, double start, double enemy) => start > 0 && will <= LosingShare * start && will < enemy;

    internal bool Release(string side, string why, DateTime at)
    {
        if (Never || side == null || Open(side)) return false;
        Released[side] = at; Why[side] = why; Next[side + " shot"] = at.AddHours(AnswerHours);
        return true;
    }

    internal int Left(GroundStation g) => Math.Max(0, g.Missiles - (Fired.TryGetValue(g.Id, out int n) ? n : 0));
    internal List<GroundStation> Batteries(ICollection<string> nations, DateTime now) => Stations(nations, StationRole.Shoot).Where(g => Left(g) > 0 && !Out(g.Id, now)).ToList();

    // The country of a side that has most satellites of a kind.
    internal string Target(IEnumerable<string> nations, SpaceService s) => nations.Where(n => Of(n)[(int)s] > 0).OrderByDescending(n => Of(n)[(int)s]).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault();

    // What a side would shoot at first: the kind the enemy has the most use of.
    internal SpaceService Best(IEnumerable<string> enemies) => Target(enemies, SpaceService.Radar) != null ? SpaceService.Radar : Target(enemies, SpaceService.Signals) != null ? SpaceService.Signals : SpaceService.Camera;

    // The number of a side's next shot: part of its draw, so that a miss does not repeat itself while the clock stands still.
    internal int Try(string by) => Tries[by] = (Tries.TryGetValue(by, out int n) ? n : 0) + 1;

    internal bool Hit(string by, string nation, SpaceService s, double chance, double roll)
    {
        if (!Low(s) || roll >= chance || Of(nation)[(int)s] <= 0) return false;
        Of(nation)[(int)s]--;
        Shot[by] = (Shot.TryGetValue(by, out int n) ? n : 0) + 1;
        Debris++; Changed = true;
        return true;
    }

    // Once a campaign day: fragments hit whoever flies there, neutral countries too.
    internal List<KeyValuePair<string, SpaceService>> Wears(DateTime now)
    {
        var lost = new List<KeyValuePair<string, SpaceService>>();
        if (Day == default) { Day = now.Date; return lost; }
        for (; Day < now.Date; Day = Day.AddDays(1))
        {
            if (Debris <= 0) continue;
            foreach (string nation in Fleet.Keys.ToList())
                foreach (var s in Each.Where(Low))
                {
                    if (!Wear.TryGetValue(nation, out var worn)) Wear[nation] = worn = new double[3];
                    worn[(int)s] += Of(nation)[(int)s] * DebrisLoss * Debris;
                    if (worn[(int)s] < 1) continue;
                    worn[(int)s] -= 1; Of(nation)[(int)s]--; Changed = true;
                    lost.Add(new KeyValuePair<string, SpaceService>(nation, s));
                }
            Debris *= 0.98; // some of it comes down
        }
        return lost;
    }

    // ---- The step beyond: a nuclear warhead set off in orbit -------------------------------
    // What if: nobody has done it in a war. The test of 9 July 1962 (Starfish
    // Prime) ruined several of the few satellites there were. Only once nuclear
    // weapons are released, and it is the use of one.
    internal const double BurstLeaves = 0.3;
    internal static bool NoBurst; // SpaceNuclearBurst=0 in sest_runtime.ini

    // Every country's low satellites, that of the side that did it included. Returns how many are gone.
    internal int Blast(DateTime now)
    {
        int gone = 0;
        foreach (string nation in start.Keys) Of(nation);
        foreach (var n in Fleet.Values)
            for (int s = 0; s < 3; s++) { int left = (int)(n[s] * BurstLeaves); gone += n[s] - left; n[s] = left; }
        Burst = now; Changed = true;
        return gone;
    }

    // ---- Kept with a saved game ----------------------------------------------------------

    internal void Forget(DateTime now)
    {
        Jams.RemoveAll(j => j.From.AddHours(JamHours + JamRest) <= now);
        Asks.RemoveAll(a => a.At <= now && a.Given <= now.AddHours(-24));
        foreach (string k in Shut.Where(p => p.Value <= now).Select(p => p.Key).ToList()) Shut.Remove(k);
    }

    internal Dictionary<string, object> Save()
    {
        string T(DateTime t) => CampaignScore.Text(t);
        Dictionary<string, object> Dates(Dictionary<string, DateTime> all) => all.ToDictionary(p => p.Key, p => (object)T(p.Value));
        Dictionary<string, object> Numbers(Dictionary<string, int> all) => all.ToDictionary(p => p.Key, p => (object)(double)p.Value);
        return new Dictionary<string, object>
        {
            ["format"] = Format, ["china"] = (double)China,
            ["fleet"] = Fleet.ToDictionary(p => p.Key, p => (object)p.Value.Select(n => (object)(double)n).ToList()),
            ["wear"] = Wear.ToDictionary(p => p.Key, p => (object)p.Value.Select(n => (object)n).ToList()),
            ["shut"] = Dates(Shut), ["fired"] = Numbers(Fired), ["released"] = Dates(Released), ["why"] = Why.ToDictionary(p => p.Key, p => (object)p.Value),
            ["shot"] = Numbers(Shot), ["tries"] = Numbers(Tries), ["next"] = Dates(Next),
            ["jams"] = Jams.Select(j => (object)new List<object> { j.By, (double)(int)j.Service, T(j.From) }).ToList(),
            ["lifts"] = Lifts.Select(l => (object)new List<object> { l.Side, l.Nation, l.Site, (double)(int)l.Service, T(l.At) }).ToList(),
            ["asks"] = Asks.Select(a => (object)new List<object> { a.Place, a.Name, a.Lat, a.Lon, T(a.Given), T(a.At) }).ToList(),
            ["looks"] = Looks.Select(l => (object)new List<object> { l.Side, l.Source, (double)l.Mover, l.Lat, l.Lon, l.Known, T(l.Seen), T(l.At) }).ToList(),
            ["debris"] = Debris, ["day"] = T(Day), ["burst"] = Burst is DateTime b ? T(b) : "", ["hunted"] = Hunted,
            ["news"] = new List<object> { (double)New, (double)Under, Newest ?? "", T(ToldAt), T(WarnedAt) }
        };
    }

    // A record of a later format is not read: null, and the war in orbit begins anew.
    internal static SpaceWar Load(Dictionary<string, object> kept)
    {
        if (!(kept.TryGetValue("format", out object format) && (string)format == Format)) return null;
        var w = new SpaceWar { Changed = true };
        Dictionary<string, object> D(string key) => (Dictionary<string, object>)kept[key];
        List<List<object>> L(string key) => ((List<object>)kept[key]).Cast<List<object>>().ToList();
        DateTime T(object t) => CampaignScore.Time(t);
        foreach (var p in D("fleet")) { var n = ((List<object>)p.Value).Select(x => (int)(double)x).ToArray(); if (n.Length == Services) w.Fleet[p.Key] = n; }
        int counted = kept.TryGetValue("china", out object china) ? (int)(double)china : ChinaFirst;
        if (counted != China && w.Fleet.TryGetValue("China", out var c) && (string)kept["burst"] == "")
            for (int s = 0; s < 2; s++) c[s] = Math.Max(0, c[s] + China - counted);
        foreach (var p in D("wear")) { var n = ((List<object>)p.Value).Cast<double>().ToArray(); if (n.Length == 3) w.Wear[p.Key] = n; }
        foreach (var p in D("shut")) w.Shut[p.Key] = T(p.Value);
        foreach (var p in D("fired")) w.Fired[p.Key] = (int)(double)p.Value;
        foreach (var p in D("released")) w.Released[p.Key] = T(p.Value);
        foreach (var p in D("why")) w.Why[p.Key] = (string)p.Value;
        foreach (var p in D("shot")) w.Shot[p.Key] = (int)(double)p.Value;
        if (kept.ContainsKey("tries")) foreach (var p in D("tries")) w.Tries[p.Key] = (int)(double)p.Value;
        foreach (var p in D("next")) w.Next[p.Key] = T(p.Value);
        foreach (var j in L("jams")) w.Jams.Add(new Jam { By = (string)j[0], Service = (SpaceService)(int)(double)j[1], From = T(j[2]) });
        foreach (var l in L("lifts")) w.Lifts.Add(new Lift { Side = (string)l[0], Nation = (string)l[1], Site = (string)l[2], Service = (SpaceService)(int)(double)l[3], At = T(l[4]) });
        foreach (var a in L("asks")) w.Asks.Add(new Ask { Place = (string)a[0], Name = (string)a[1], Lat = (double)a[2], Lon = (double)a[3], Given = T(a[4]), At = T(a[5]) });
        foreach (var l in L("looks")) w.Looks.Add(new Look { Side = (string)l[0], Source = (string)l[1], Mover = (int)(double)l[2], Lat = (double)l[3], Lon = (double)l[4], Known = (bool)l[5], Seen = T(l[6]), At = T(l[7]) });
        w.Debris = (double)kept["debris"]; w.Day = T(kept["day"]); w.Hunted = (bool)kept["hunted"];
        if (kept.TryGetValue("news", out object news) && news is List<object> q) { w.New = (int)(double)q[0]; w.Under = (int)(double)q[1]; w.Newest = (string)q[2]; w.ToldAt = T(q[3]); w.WarnedAt = T(q[4]); }
        if ((string)kept["burst"] is string burst && burst.Length > 0) w.Burst = T(burst);
        return w;
    }
}
