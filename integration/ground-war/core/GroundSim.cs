using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Mno.Ground;

// What the ground war asks of the campaign it runs in. dcm/WorldGround.cs answers
// from Dynamic Campaign Mod; the tests answer from a small world of their own.
internal interface IWorld
{
    string Seed { get; }                                   // one per campaign: what is left to chance follows from it
    IReadOnlyList<Place> Bases { get; }                    // the campaign's own bases
    string SideOf(string nation);                          // null: not in the war
    string HolderOf(Place p);                              // who holds a place; null: nobody who is in the war
    string Ground(double lat, double lon, string nation);  // whose ground that is
    bool Army(double lat, double lon, string side);       // an army of that side stands on this ground: no column gets through it
    double Garrison(Place b);                              // battalions that stand at a base of the campaign
    int Guns(double lat, double lon, string side);         // the other side's air bases and air defences that reach that point
    bool Handles(GroundWar.Mission m, Place at);           // it takes the fight over: the player is asked
    void Captured(Place p, string side, GroundWar.Mission m);
    void Lost(Place p, string side, string why);           // the troops there are finished
    void Entered(Place p, string side);                    // the first troops of a side go into a country that is in nobody's camp
    void Tell(string side, string what, Place at, double lat, double lon, GroundNews news);
}

// What a message is to the player. All but Plain stop the clock; whether Repelled does is a setting of the campaign's.
internal enum GroundNews
{
    Plain,    // for the log
    Repelled, // the enemy was thrown back
    Ours,     // our troops have arrived, or have taken a place
    Failed,   // what we sent did not get there, or did not win
    Ask,      // there is something to decide
    Battle,   // the player leads the battle for a place
    Seen,     // enemy troops are seen, or go in
    Lost,     // a place is no longer ours
}

// Moves the ground war on, hour by hour, by the rules of GroundRules.cs. No game
// code. Both sides go through the same methods.
internal sealed partial class GroundSim
{
    internal const string Blue = "blue", Red = "red";
    internal static string Other(string side) => side == Blue ? Red : Blue;

    internal readonly GroundRoads Roads, Rails;
    internal readonly IReadOnlyList<Place> Places;
    internal readonly IWorld World;
    internal readonly GroundWar War;
    private readonly Dictionary<string, Place> byId = new Dictionary<string, Place>(StringComparer.Ordinal);
    private DateTime now;
    internal GroundWar.Mission About;                      // the mission that is being told of; null: none

    internal GroundSim(GroundRoads roads, GroundRoads rails, IReadOnlyList<Place> places, IWorld world, GroundWar war)
    {
        now = war.Ticked; Roads = roads; Rails = rails; Places = places.Where(p => p.Kind != "base").ToList(); World = world; War = war;
        foreach (var p in Places) byId[p.Id] = p;
        foreach (var b in world.Bases) byId[b.Id] = b;
        foreach (var p in places.Where(p => p.Kind == "base")) if (byId.TryGetValue(p.Id, out var b)) b.Road = p.Road;
        Hosts(); Fit();
    }

    // Somebody else took it: a landing, or the front of the land war went over it.
    internal void Overrun(Place p) => War.Places.RemoveAll(h => h.Place == p.Id);

    internal Place At(string id) => id != null && byId.TryGetValue(id, out var p) ? p : null;
    internal void Add(Place p) => byId[p.Id] = p;
    internal string Holder(Place p) => World.HolderOf(p) ?? (Host(p.Nation, p.Lat, p.Lon) is Place h ? World.SideOf(h.Nation) : null);

    // A country in nobody's camp that has let one side's forces in, as Libya has Russia's. Round their bases its places are
    // theirs until they are taken, and its roads belong to whoever holds the nearest of those bases. Farther off, and where
    // both sides have a base as in Djibouti, the country keeps out of the war.
    internal const double HostKm = 300;
    private readonly Dictionary<string, List<Place>> hosts = new Dictionary<string, List<Place>>(StringComparer.Ordinal);
    private void Hosts()
    {
        foreach (var b in World.Bases)
            if (World.SideOf(b.Nation) != null && Spot(b) is GroundRoads.Spot s && NationOf(Roads, Roads.Roads[s.Road]) is string land && land[0] == '~')
            { if (!hosts.TryGetValue(land, out var there)) hosts[land] = there = new List<Place>(); there.Add(b); }
        foreach (string land in hosts.Where(h => h.Value.Select(b => World.SideOf(b.Nation)).Distinct().Count() > 1).Select(h => h.Key).ToList()) hosts.Remove(land);
    }
    internal Place Host(string nation, double lat, double lon) => nation != null && hosts.TryGetValue(nation, out var there) ? there.Select(b => (b, km: GroundRoads.Km(lat, lon, b.Lat, b.Lon))).Where(x => x.km <= HostKm).OrderBy(x => x.km).Select(x => x.b).FirstOrDefault() : null;
    private string Whose(double lat, double lon, string nation) => Host(nation, lat, lon) is Place h ? World.HolderOf(h) : World.Ground(lat, lon, nation);

    // The same question always gets the same answer in the same campaign.
    internal double Roll(string what)
    {
        ulong h = 14695981039346656037;
        foreach (char c in World.Seed + "|" + what) { h ^= c; h *= 1099511628211; }
        h ^= h >> 33; h *= 0xff51afd7ed558ccd; h ^= h >> 33; h *= 0xc4ceb9fe1a85ec53; h ^= h >> 33;
        return (h >> 11) / (double)(1UL << 53);
    }

    // ---- Roads and railways as one side finds them -------------------------------------------

    private readonly Dictionary<string, int> ground = new Dictionary<string, int>(StringComparer.Ordinal); private DateTime groundAt;
    private bool through; // as if no army stood in the way, to say why there is none
    private string into;  // a country in nobody's camp whose roads count as the enemy's: what an order to go in would mean
    private static string NationOf(GroundRoads net, GroundRoads.Road r) { var c = net.Countries[r.Country]; return c.Nation.Length > 0 ? c.Nation : "~" + c.Code; }

    // A country that is in nobody's camp, as long as no side has gone in.
    internal bool Neutral(Place p) => Holder(p) == null && World.SideOf(p.Nation) == null;
    internal static string Country(Place p) => p.Land.Length > 0 ? p.Land : p.Nation.Replace('_', ' ');

    private void Enter(GroundWar.Mission m, Place target)
    {
        if (!Neutral(target)) return;
        War.Entered[target.Nation] = m.Side; ground.Clear();
        World.Entered(target, m.Side);
        string land = Country(target), foe = Other(m.Side);
        World.Tell(m.Side, "Our troops go into " + land + ", which was not in the war. It is on the enemy's side from now on.", target, target.Lat, target.Lon, GroundNews.Plain);
        World.Tell(foe, "Enemy troops go into " + land + ", which was not in the war. It is on our side from now on.", target, target.Lat, target.Lon, GroundNews.Seen);
        War.Note(now, m.Side + " went into " + land);
    }
    private int Open(GroundRoads net, GroundRoads.Road r, string side)
    {
        if (now >= groundAt.AddHours(6) || now < groundAt) { ground.Clear(); groundAt = now; }
        string key = (ReferenceEquals(net, Rails) ? "t" : "r") + r.Number;
        if (!ground.TryGetValue(key, out int who))
        {
            int mid = r.Lat.Length / 2;
            string holder = Whose(r.Lat[mid], r.Lon[mid], NationOf(net, r));
            ground[key] = who = holder == null ? NationOf(net, r) == into ? side == Blue ? 2 : 1 : 0 : (holder == Blue ? 1 : 2) + (World.Army(r.Lat[mid], r.Lon[mid], holder) ? 2 : 0);
        }
        bool ours = (who & 1) == 1 == (side == Blue);
        return who == 0 || !ours && who > 2 && !through ? 0 : ours ? 1 : 2;
    }

    private Func<GroundRoads.Road, double> Speed(GroundRoads net, string side, int arms) =>
        r => { int open = Open(net, r, side); return GroundWar.Speed(ReferenceEquals(net, Rails), r, open, arms); };
    private Func<GroundRoads.Bridge, double> Wait(bool rail, int passed = -1) => b => { int n = b.Number + (rail ? GroundWar.RailBridges : 0); return n == passed ? 0 : War.WaitNow(n, b.Wide, now); };

    internal const double OffRoadKm = 60, StationKm = 20;
    private readonly Dictionary<string, GroundRoads.Spot?> spots = new Dictionary<string, GroundRoads.Spot?>(StringComparer.Ordinal);
    internal GroundRoads.Spot? Spot(Place p, bool rail = false)
    {
        string key = (rail ? "t" : "r") + p.Id;
        if (!spots.TryGetValue(key, out var s)) spots[key] = s = p.Road < 0 ? null : (rail ? Rails : Roads).Nearest(p.Lat, p.Lon, rail ? StationKm : OffRoadKm);
        return s;
    }

    internal GroundRoads.Way Way(Place from, Place to, string side, int arms, double mostHours = 400) =>
        Spot(from) is GroundRoads.Spot a && Spot(to) is GroundRoads.Spot b ? Roads.Find(a, b, Speed(Roads, side, arms), Wait(false), mostHours, GroundWar.Fastest) : null;
    internal GroundRoads.Way Track(Place from, Place to, string side, double mostHours = 400) =>
        Spot(from, true) is GroundRoads.Spot a && Spot(to, true) is GroundRoads.Spot b ? Rails.Find(a, b, Speed(Rails, side, 0), Wait(true), mostHours, GroundWar.RailKmh) : null;

    // The places a road goes to within so many hours, the quickest first, halts counted.
    internal List<(Place Place, double Hours)> Within(Place from, string side, int arms, double mostHours, DateTime at, Func<Place, bool> wanted)
    {
        now = at; var found = new List<(Place, double)>();
        if (!(Spot(from) is GroundRoads.Spot start)) return found;
        var hours = Roads.Spread(start, Speed(Roads, side, arms), Wait(false), mostHours); double km = mostHours * GroundWar.Fastest;
        foreach (var p in Places.Concat(World.Bases)) if (p.Id != from.Id && Math.Abs(p.Lat - from.Lat) * 110 < km && from.Km(p) < km && wanted(p) && Spot(p) is GroundRoads.Spot s && hours(s) is double h && h >= 0) found.Add((p, GroundWar.WithHalts(h) + (start.OffKm + s.OffKm) / GroundWar.OffRoadKmh));
        return found.OrderBy(f => f.Item2).ToList();
    }

    // ---- What an order would mean ------------------------------------------------------------------

    internal sealed class Outlook
    {
        internal string No;                                  // why it cannot be done; null: it can
        internal double Km, Muster, Hours, RailKm, Risk, Odds, Garrison, Share, OffRoad; // Hours: on the way, halts and waits with them
        internal Place Via; internal List<string> Down = new List<string>();
        internal double Whole => Muster + Hours;
    }

    internal (string Name, int Km) Flyers(Place from, string side) => GroundWar.Transport(from != null && World.SideOf(from.Nation) == side ? from.Nation : null);
    internal static bool Transports(Place p) => p.Runway >= 1500 || p.Kind == "AirBase";

    internal Outlook Look(Place from, Place to, string side, string way, int battalions, int arms, int zone, DateTime at)
    {
        now = at;
        var o = new Outlook { Muster = GroundWar.MusterHours(way, battalions, arms) };
        bool ours = Holder(to) == side;
        Outlook No(string why) { o.No = why; return o; }
        if (from.Id == to.Id) return No("They are there already.");
        if (Holder(from) != side) return No(from.Name + " is not ours.");
        if (Holder(to) == null && !Neutral(to)) return No("Nobody can say who holds " + to.Name + ".");
        if (Ready(from) < battalions) return No(Ready(from) < 1 ? "No troops are ready at " + from.Name + "." : "Only " + GroundWar.Count(Math.Floor(Ready(from))) + " ready at " + from.Name + ".");
        if (way == GroundWar.Drop || way == GroundWar.Lift)
        {
            o.Km = from.Km(to); o.Hours = o.Km / GroundWar.AirKmh + 1;
            if (!Transports(from)) return No(from.Name + " has no runway for transports.");
            var fly = Flyers(from, side);
            if (o.Km > fly.Km) return No("Too far for the " + fly.Name + ": they reach " + fly.Km.ToString("#,0") + " km.");
            if (arms == 1) return No("Tanks do not go by parachute, and transports bring too few.");
            if (way == GroundWar.Lift)
            {
                if (!ours) return No("Transports only land where we hold the runway.");
                if (!to.Airfield || to.Kind != "AirBase" && to.Runway < 900) return No(to.Name + " has no runway for transports.");
            }
            else
            {
                if (ours) return No("It is ours: fly them in instead.");
                o.OffRoad = GroundWar.DropKm[zone]; o.Hours += o.OffRoad / GroundWar.OnFootKmh;
            }
            o.Risk = GroundWar.AirRisk(World.Guns(to.Lat, to.Lon, side), way == GroundWar.Lift ? 1 : zone);
        }
        else
        {
            var start = from;
            if (way == GroundWar.Rail)
            {
                if (!(Railhead(from, to, side, arms) is ValueTuple<Place, GroundRoads.Way> head)) return No("No railway on our ground goes nearer to " + to.Name + ".");
                o.Via = head.Item1; o.RailKm = head.Item2.Km; o.Hours = head.Item2.Hours; start = head.Item1;
                o.Down.AddRange(head.Item2.Crossed.Where(b => War.WaitNow(b + GroundWar.RailBridges, Rails.Spans[b].Wide, now) > 0).Select(b => Rails.Spans[b].Name));
            }
            bool neutral = Neutral(to); if (neutral) { into = to.Nation; ground.Clear(); }
            GroundRoads.Way road; try { road = Way(start, to, side, arms); } finally { if (neutral) { into = null; ground.Clear(); } }
            if (road == null && Spot(to) != null)
            {
                through = true; bool army; try { army = Way(start, to, side, arms) != null; } finally { through = false; }
                if (army) return No("The enemy's army stands across every road there. Only a drop from the air gets behind it.");
            }
            if (road == null) return No(Spot(to) == null ? "No road goes to " + to.Name + ": only by air or by sea." : "No road goes there that does not cross water or a country that is not in the war.");
            o.Km = road.Km; o.OffRoad = road.OffKm;
            o.Hours += GroundWar.WithHalts(road.Hours - road.Waits) + road.Waits + road.OffKm / GroundWar.OffRoadKmh;
            o.Down.AddRange(road.Crossed.Where(b => War.WaitNow(b, Roads.Spans[b].Wide, now) > 0).Select(b => Roads.Spans[b].Name));
        }
        o.Garrison = ours ? 0 : Stand(to);
        o.Odds = ours ? 1 : GroundWar.Chance(GroundWar.Attack(battalions * (1 - o.Risk), arms, 1), GroundWar.Defence(o.Garrison, 1));
        o.Share = Feed(to, side).Share;
        return o;
    }

    // The own place with a station from which the way is shortest in time.
    private (Place, GroundRoads.Way)? Railhead(Place from, Place to, string side, int arms)
    {
        if (Spot(from, true) == null) return null;
        (Place, GroundRoads.Way)? best = null; double least = (Way(from, to, side, arms)?.Hours is double h ? GroundWar.WithHalts(h) : 1000) - 1;
        foreach (var p in Places.Concat(World.Bases).Where(p => p.Id != from.Id && p.Id != to.Id && p.Km(to) < 400 && p.Km(to) < from.Km(to)).OrderBy(p => p.Km(to)).Where(p => Holder(p) == side && Spot(p, true) != null).Take(6))
        {
            var track = Track(from, p, side, least); var road = track == null ? null : Way(p, to, side, arms, least);
            if (road == null) continue;
            double all = track.Hours + GroundWar.WithHalts(road.Hours);
            if (all < least) { least = all; best = (p, track); }
        }
        return best;
    }

    // Battalions that stand at a place: who took it, the campaign's own garrison at a base, and elsewhere
    // as many as such a place is worth to its country: a platoon at a strip, a battalion at a large airport.
    // Where an army stands on that ground, it joins in.
    internal const double ArmyNear = 3;
    internal double Stand(Place p) => War.At(p.Id)?.Troops ?? Own(p) * (1 - War.WornNow(p.Id, now)) + (World.Army(p.Lat, p.Lon, Holder(p)) ? ArmyNear : 0);
    private double Own(Place p) => (p.Base ? World.Garrison(p) : p.Kind == "fuel" ? 0.8 : p.Kind == "port" ? 0.5 + 0.1 * p.Worth : Math.Max(0.15, Math.Min(1.2, 0.2 * (p.Worth - 1))));

    // Where they still have to go, as a line on the map.
    internal List<(double Lat, double Lon)> Route(GroundWar.Mission m, DateTime at)
    {
        now = at; var line = new List<(double Lat, double Lon)>(); var target = At(m.To); var start = At(m.From);
        if (target == null || start == null || m.Phase == GroundWar.Phase.Arrived) return line;
        if (m.Phase != GroundWar.Phase.Muster) line.Add((m.Lat, m.Lon)); else line.Add((start.Lat, start.Lon));
        bool air = m.Way == GroundWar.Drop || m.Way == GroundWar.Lift;
        var station = m.Via.Length > 0 && m.Phase != GroundWar.Phase.Moving ? At(m.Via) : null;
        void Along(GroundRoads net, GroundRoads.Spot? from, GroundRoads.Spot? to)
        {
            if (from == null || to == null) return;
            var speed = Speed(net, m.Side, m.Arms);
            if (net.Find(from.Value, to.Value, r => Math.Max(speed(r), r.Number == from.Value.Road ? 8 : 0), Wait(ReferenceEquals(net, Rails), m.Passed), 1000, ReferenceEquals(net, Rails) ? GroundWar.RailKmh : GroundWar.Fastest) is GroundRoads.Way way) line.AddRange(net.Line(way));
        }
        GroundRoads.Spot? Here(GroundRoads net, Place p, bool rail)
        {
            if (m.Link < 0 || m.Phase == GroundWar.Phase.Muster) return Spot(p, rail);
            net.Place(m.Link, m.Along, out double la, out double lo); return new GroundRoads.Spot { Road = m.Link, Along = m.Along, Lat = la, Lon = lo };
        }
        if (!air && station != null) { Along(Rails, Here(Rails, start, true), Spot(station, true)); Along(Roads, Spot(station), Spot(target)); }
        else if (!air && (m.Phase == GroundWar.Phase.Muster || m.Link >= 0)) Along(Roads, Here(Roads, start, false), Spot(target));
        line.Add((target.Lat, target.Lon));
        return line;
    }

    // ---- Who can be sent -----------------------------------------------------------------------------

    internal int Pool(Place p) => p.Base ? GroundWar.PoolOf(p.Kind, World.SideOf(p.Nation) == Holder(p)) : 0;
    internal double Ready(Place p)
    {
        if (p.Base && War.At(p.Id) == null) return War.Ready(p.Id, Pool(p), now) + OfDivisions(p);
        return War.At(p.Id) is GroundWar.Held h ? Math.Floor(h.Troops) : 0; // who took a place can go on from there
    }
    internal double Ready(Place p, DateTime at) { now = at; return Ready(p); }

    // What is left of a division landed here or so near by that it uses this base too.
    private IEnumerable<GroundWar.Landed> Near(Place p) => War.Ashore.Where(l => l.Side == Holder(p) && (l.Place == p.Id || At(l.Place) is Place q && q.Km(p) <= GroundWar.PortKm)).OrderBy(l => l.Place != p.Id);
    internal double OfDivisions(Place p) => War.At(p.Id) is GroundWar.Held h ? Math.Min(h.Of, h.Troops) : p.Base ? Near(p).Sum(l => l.Battalions) : 0;
    // A rank says how many of the bases' battalions go at once; a division goes as one.
    internal int Most(Place from, int rank) => Math.Max(GroundWar.BattalionsFor(rank), Math.Min(GroundWar.OfDivision, (int)Math.Floor(OfDivisions(from) + 1e-6)));

    // A division goes ashore at a base of ours: what is left of it can be sent on from there.
    internal double Land(Place p, double battalions, DateTime at)
    {
        now = at; string side = Holder(p); if (battalions <= 0 || side == null) return 0;
        if (War.At(p.Id) is GroundWar.Held h) { h.Troops += battalions; h.Of += battalions; }
        else Ashore(p, side, battalions);
        return battalions;
    }
    private void Ashore(Place p, string side, double battalions)
    {
        var l = Near(p).FirstOrDefault(x => x.Side == side); // those of a port and of the airfield beside it are one
        if (l == null) War.Ashore.Add(l = new GroundWar.Landed { Place = p.Id, Side = side });
        l.Battalions += battalions;
    }
    // Where the enemy has come, nobody of it is left.
    private void Ashore()
    {
        foreach (var l in War.Ashore.ToList())
        {
            var p = At(l.Place);
            if (p != null && Holder(p) == l.Side) { if (l.Battalions < 0.05 && !War.Missions.Any(m => m.Of > 0 && m.Side == l.Side)) War.Ashore.Remove(l); continue; }
            War.Ashore.Remove(l);
            if (p != null && l.Battalions >= 0.5) World.Tell(l.Side, GroundWar.Count(l.Battalions) + " of our division at " + p.Name + " are lost with the base.", p, p.Lat, p.Lon, GroundNews.Lost);
        }
    }
    // Who goes: of a division first, then of the base's own.
    private double Leave(Place from, int battalions, bool own)
    {
        double of = own ? Math.Min(battalions, OfDivisions(from)) : 0; // the other commanders leave it alone
        if (War.At(from.Id) is GroundWar.Held h) { h.Troops = Math.Max(GroundWar.Guard, h.Troops - battalions); h.Of = Math.Max(0, Math.Min(h.Of - of, h.Troops)); return of; }
        double left = of;
        foreach (var l in Near(from).ToList()) { double n = Math.Min(left, l.Battalions); l.Battalions -= n; left -= n; }
        if (battalions - of > 1e-6) War.Take(from.Id, Pool(from), battalions - of, now);
        return of;
    }

    internal string Order(Place from, Place to, string side, string way, int battalions, int arms, int zone, bool own, DateTime at, string why = "")
    {
        var o = Look(from, to, side, way, battalions, arms, zone, at);
        if (o.No != null) return o.No;
        double of = Leave(from, battalions, own);
        War.Missions.Add(new GroundWar.Mission
        {
            Id = ++War.Made, Side = side, Nation = from.Nation, From = from.Id, To = to.Id, Way = way, Via = o.Via?.Id ?? "", Battalions = battalions, Strength = battalions, Of = of, Arms = arms, Zone = zone, Own = own, Why = why,
            Phase = GroundWar.Phase.Muster, Begun = at, Leaves = at.AddHours(o.Muster), At = at, Lat = from.Lat, Lon = from.Lon, KmLeft = o.RailKm + o.Km, HoursLeft = o.Hours
        });
        return null;
    }

    // They turn round: on the way home nobody meets them.
    internal void Recall(GroundWar.Mission m, DateTime at)
    {
        now = at; War.Missions.Remove(m);
        if (At(m.From) is Place home && Holder(home) == m.Side) GiveBack(home, m);
    }
    private void GiveBack(Place p, GroundWar.Mission m)
    {
        double of = Math.Min(m.Of, m.Strength);
        if (War.At(p.Id) is GroundWar.Held h) { h.Troops += m.Strength; h.Of += of; return; }
        if (!p.Base) return;
        if (of > 0) Ashore(p, m.Side, of);
        if (m.Strength - of > 1e-6) War.GiveBack(p.Id, Pool(p), m.Strength - of, now);
    }

    // ---- Every hour --------------------------------------------------------------------------------------

    internal void Step(DateTime to)
    {
        if (War.Ticked == default || War.Ticked > to) { War.Ticked = to; War.NextEnemy = to.AddDays(3); War.NextAllies = to.AddDays(3.5); return; }
        for (int i = 0; i < 72 && War.Ticked.AddHours(1) <= to; i++)
        {
            now = War.Ticked = War.Ticked.AddHours(1);
            War.Mend(now); if (War.Ashore.Count > 0) Ashore();
            foreach (var m in War.Missions.ToList()) { About = m; Move(m); }
            About = null;
            if (now.Hour % 6 == 0) foreach (var h in War.Places.ToList()) Live(h);
            if (now.Hour == 5) foreach (string side in new[] { Blue, Red }) Strike(side);
            Think(Red); Think(Blue);
        }
        if (War.Ticked.AddHours(1) <= to) War.Ticked = to;
    }

    private void Move(GroundWar.Mission m)
    {
        var target = At(m.To); var from = At(m.From);
        if (target == null || from == null) { War.Missions.Remove(m); return; }
        switch (m.Phase)
        {
            case GroundWar.Phase.Muster:
                if (Holder(from) != m.Side) { War.Missions.Remove(m); return; } // overrun before they left
                if (now < m.Leaves) return;
                Enter(m, target);
                if (m.Way == GroundWar.Drop || m.Way == GroundWar.Lift) { m.Phase = GroundWar.Phase.Flying; m.HoursLeft = from.Km(target) / GroundWar.AirKmh + 1; return; }
                m.Phase = m.Via.Length > 0 ? GroundWar.Phase.Riding : GroundWar.Phase.Moving;
                PutOn(m, from, m.Phase == GroundWar.Phase.Riding);
                return;
            case GroundWar.Phase.Flying:
                m.HoursLeft -= 1; double left = Math.Max(0, Math.Min(1, m.HoursLeft / (from.Km(target) / GroundWar.AirKmh + 1)));
                m.Lat = target.Lat + (from.Lat - target.Lat) * left; m.Lon = target.Lon + GroundRoadsTurn(from.Lon - target.Lon) * left;
                if (m.HoursLeft <= 0) Land(m, target);
                return;
            case GroundWar.Phase.Riding:
                var station = At(m.Via);
                if (Drive(m, station, Rails)) { m.Phase = GroundWar.Phase.Moving; m.KmLeft = 0; PutOn(m, station, false); }
                return;
            case GroundWar.Phase.Moving:
                if (Meet(m, target)) return;
                if (m.Way == GroundWar.Drop) m.Supply = GroundWar.Supply(m.Supply, GroundWar.AirShare * 0.5, 1); // what they carry, and a little by parachute
                if (m.Link < 0 ? Walk(m, target) : Drive(m, target, Roads)) Arrive(m, target);
                return;
            case GroundWar.Phase.Arrived:
                if (!World.Handles(m, target)) Fight(m, target);
                return;
        }
    }

    private static double GroundRoadsTurn(double lon) => lon > 180 ? lon - 360 : lon < -180 ? lon + 360 : lon;

    private void PutOn(GroundWar.Mission m, Place p, bool rail)
    {
        m.Lat = p.Lat; m.Lon = p.Lon; m.Link = -1; m.Passed = -1;
        if (!(Spot(p, rail) is GroundRoads.Spot s)) return;
        m.Link = s.Road; m.Along = s.Along; m.Wait += s.OffKm / GroundWar.OffRoadKmh;
    }

    // One hour on a road or a railway. True: they have come to the end of it.
    private bool Drive(GroundWar.Mission m, Place to, GroundRoads net)
    {
        bool rail = ReferenceEquals(net, Rails);
        double hour = 1;
        if (m.Wait > 0) { double stand = Math.Min(m.Wait, hour); m.Wait -= stand; hour -= stand; if (hour <= 0) return false; }
        if (!(Spot(to, rail) is GroundRoads.Spot goal)) return Stuck(m);
        net.Place(m.Link, m.Along, out double la, out double lo);
        var speed = Speed(net, m.Side, m.Arms);
        var way = net.Find(new GroundRoads.Spot { Road = m.Link, Along = m.Along, Lat = la, Lon = lo }, goal, r => r.Number == m.Link ? Math.Max(speed(r), 8) : speed(r), Wait(rail, m.Passed), 1000, rail ? GroundWar.RailKmh : GroundWar.Fastest);
        if (way == null) return Stuck(m);
        m.Turned = 0;
        // The road ahead has been closed and there is a way round. It may be very long: the player is told, others go home.
        if (m.KmLeft > 0 && way.Km > m.KmLeft * 1.6 + 60)
        {
            if (!m.Own) { World.Tell(m.Side, "The road to " + to.Name + " is closed. " + Who(m) + (One(m) ? " turns back." : " turn back."), to, la, lo, GroundNews.Plain); Recall(m, now); return false; }
            World.Tell(m.Side, "The road to " + to.Name + " is closed. The way round is " + Math.Round(way.Km - m.KmLeft).ToString("#,0", CultureInfo.InvariantCulture) + " km longer. Our troops take it unless you call them back.", to, la, lo, GroundNews.Ask);
        }
        int next = 0; // the bridges ahead, in order
        foreach (var leg in way.Legs)
        {
            var r = net.Roads[leg.Road]; double v = Math.Max(speed(r), 8), from = leg.From, dir = leg.To >= leg.From ? 1 : -1;
            m.Link = leg.Road;
            while (true)
            {
                GroundRoads.Bridge stop = null;
                for (int i = next; i < way.Crossed.Count; i++)
                {
                    var b = net.Spans[way.Crossed[i]]; if (b.Road != leg.Road) break;
                    if ((b.Along - from) * dir < 0) { next = i + 1; continue; }
                    int n = b.Number + (rail ? GroundWar.RailBridges : 0);
                    if (n != m.Passed && War.WaitNow(n, b.Wide, now) > 0) { stop = b; break; }
                }
                double end = stop?.Along ?? leg.To, km = Math.Abs(end - from) / 1000, can = v * hour;
                if (!rail) { double wheel = GroundWar.DriveHours - m.Driven; if (can > v * wheel) can = v * Math.Max(0, wheel); }
                double go = Math.Min(km, can);
                from += dir * go * 1000; m.Along = from; m.KmDone += go; hour -= go / v; m.Driven += go / v;
                if (!rail && m.Driven >= GroundWar.DriveHours - 1e-6) { m.Driven = 0; m.Wait = GroundWar.RestHours; }
                if (go < km - 1e-9 || m.Wait > 0) { Stand(m, net, way); return false; }
                if (stop == null) break;
                int down = stop.Number + (rail ? GroundWar.RailBridges : 0);
                m.Wait = War.WaitNow(down, stop.Wide, now); m.Passed = down;
                Stand(m, net, way);
                return false;
            }
        }
        m.Link = -1; m.Lat = goal.Lat; m.Lon = goal.Lon;
        return rail;
    }

    private void Stand(GroundWar.Mission m, GroundRoads net, GroundRoads.Way way)
    {
        net.Place(m.Link, m.Along, out m.Lat, out m.Lon);
        m.KmLeft = Math.Max(0, way.Km - 0); m.HoursLeft = way.Hours + m.Wait;
    }

    // No way is open any more: after a day of looking they go home.
    private bool Stuck(GroundWar.Mission m)
    {
        if (++m.Turned == 1 && m.Own) World.Tell(m.Side, "The enemy's army stands across every road to " + At(m.To).Name + ". Our troops wait for a day.", At(m.To), m.Lat, m.Lon, GroundNews.Plain);
        if (m.Turned < 24) return false;
        World.Tell(m.Side, Who(m) + " for " + At(m.To).Name + (One(m) ? " finds no open way and turns back." : " find no open way and turn back."), At(m.To), m.Lat, m.Lon, m.Own ? GroundNews.Failed : GroundNews.Plain);
        Recall(m, now);
        return false;
    }

    // The last stretch, off the road.
    private bool Walk(GroundWar.Mission m, Place to)
    {
        double hour = 1;
        if (m.Wait > 0) { double stand = Math.Min(m.Wait, hour); m.Wait -= stand; hour -= stand; if (hour <= 0) return false; }
        double km = GroundRoads.Km(m.Lat, m.Lon, to.Lat, to.Lon), v = m.Way == GroundWar.Drop ? GroundWar.OnFootKmh : GroundWar.OffRoadKmh, go = Math.Min(km, v * hour);
        m.KmDone += go; m.KmLeft = km - go; m.HoursLeft = m.KmLeft / v;
        if (km <= v * hour + 0.2) { m.Lat = to.Lat; m.Lon = to.Lon; return true; }
        m.Lat += (to.Lat - m.Lat) * go / km; m.Lon += GroundRoadsTurn(to.Lon - m.Lon) * go / km;
        return false;
    }

    private void Land(GroundWar.Mission m, Place target)
    {
        double risk = GroundWar.AirRisk(World.Guns(target.Lat, target.Lon, m.Side), m.Way == GroundWar.Lift ? 1 : m.Zone), lost = risk * 1.6 * Roll("flight " + m.Id);
        m.Strength *= 1 - lost;
        if (lost > 0.02) World.Tell(m.Side, Who(m) + " lost about " + Math.Round(lost * 100) + " % on the flight to " + target.Name + ".", target, target.Lat, target.Lon, GroundNews.Plain);
        if (m.Way == GroundWar.Lift) { Arrive(m, target); return; }
        double km = GroundWar.DropKm[m.Zone], turn = Roll("zone " + m.Id) * 2 * Math.PI;
        // The drop zone: that far out, on ground a road goes near, so not in the sea.
        for (int i = 0; i < 8; i++, turn += Math.PI / 4)
        {
            m.Lat = target.Lat + Math.Cos(turn) * km / 111.2; m.Lon = GroundRoadsTurn(target.Lon + Math.Sin(turn) * km / 111.2 / Math.Max(0.1, Math.Cos(target.Lat * Math.PI / 180)));
            if (km < 5 || Roads.Nearest(m.Lat, m.Lon, 8) != null) break;
        }
        m.KmLeft = GroundRoads.Km(m.Lat, m.Lon, target.Lat, target.Lon); m.HoursLeft = m.KmLeft / GroundWar.OnFootKmh + 3;
        m.Link = -1; m.Phase = GroundWar.Phase.Moving; m.Supply = 1; m.Wait = 3; // finding each other in the dark
        World.Tell(m.Side, Who(m) + (One(m) ? " is down " : " are down ") + GroundWar.DropWords[m.Zone].Replace("about ", "") + " at " + target.Name + ".", target, m.Lat, m.Lon, GroundNews.Plain);
    }

    private static bool One(GroundWar.Mission m) => Math.Round((double)m.Battalions) <= 1;
    private static string Who(GroundWar.Mission m) { string n = GroundWar.Count(m.Battalions); return char.ToUpperInvariant(n[0]) + n.Substring(1); }

    // The other side looks for them, and hits what it has seen from the air. True: nothing is left.
    private bool Meet(GroundWar.Mission m, Place target)
    {
        string foe = Other(m.Side), here = m.Link >= 0 ? Whose(m.Lat, m.Lon, NationOf(Roads, Roads.Roads[m.Link])) : Holder(target);
        bool theirs = here == foe;
        if (!m.Seen && Roll("seen " + m.Id + " " + now.Ticks / TimeSpan.TicksPerHour) < (theirs ? 0.06 + (m.KmLeft < 30 ? 0.2 : 0) : 0.01))
        {
            m.Seen = true;
            World.Tell(foe, "Enemy troops seen on the move: " + GroundWar.Count(m.Battalions) + (m.Way == GroundWar.Drop ? " on foot, dropped from the air" : " on the road") + ", probably for " + target.Name + ".", target, m.Lat, m.Lon, GroundNews.Seen);
            if (m.Own) World.Tell(m.Side, "Our troops on the way to " + target.Name + " have been seen. " + target.Name + " is warned.", target, m.Lat, m.Lon, GroundNews.Plain);
        }
        if (!m.Seen || now.Hour % 12 != 7) return false;
        int planes = World.Guns(m.Lat, m.Lon, m.Side);
        double hit = Math.Min(0.18, 0.03 * planes) * Roll("raid " + m.Id + " " + now.Ticks / TimeSpan.TicksPerHour);
        if (hit < 0.01) return false;
        m.Strength *= 1 - hit;
        if (m.Strength > 0.15) return false;
        War.Missions.Remove(m); War.Lost++;
        World.Tell(m.Side, Who(m) + " for " + target.Name + (One(m) ? " was" : " were") + " destroyed from the air on the way.", target, m.Lat, m.Lon, m.Own ? GroundNews.Failed : GroundNews.Plain);
        War.Note(now, "troops for " + target.Name + " destroyed on the way");
        return true;
    }

    private void Arrive(GroundWar.Mission m, Place target)
    {
        m.Lat = target.Lat; m.Lon = target.Lon; m.KmLeft = m.HoursLeft = 0;
        if (Holder(target) != m.Side) { m.Phase = GroundWar.Phase.Arrived; return; }
        War.Missions.Remove(m);
        GiveBack(target, m);
        World.Tell(m.Side, Who(m) + (One(m) ? " has arrived at " : " have arrived at ") + target.Name + ".", target, target.Lat, target.Lon, m.Own ? GroundNews.Ours : GroundNews.Plain);
    }

    // ---- The fight, as the commanders settle it ------------------------------------------------------------

    internal double Defence(Place target, string side, bool warned) => GroundWar.Defence(Stand(target) * (warned ? 1.25 : 1), War.At(target.Id)?.Supply ?? 1);

    // What the battle left standing of both, each a part of what it began with, fights on by the same rules; guns of
    // ships off the coast count for their side. Nothing lost and no guns: what the commander would have got.
    internal GroundWar.Settled Rest(GroundWar.Mission m, Place target, double attackers, double defenders, double ours, double theirs)
    {
        var s = GroundWar.Settle(GroundWar.Attack(m.Strength * attackers, m.Arms, m.Supply) * (1 + ours), Defence(target, Other(m.Side), m.Seen) * defenders * (1 + theirs), Roll("fight " + m.Id), Roll("cost " + m.Id));
        s.Attackers *= attackers; s.Defenders *= defenders;
        return s;
    }
    internal GroundWar.Settled Fight(GroundWar.Mission m, Place target) => Fight(m, target, Roll("fight " + m.Id), Roll("cost " + m.Id));
    internal GroundWar.Settled Fight(GroundWar.Mission m, Place target, double roll, double spread)
    {
        double attack = GroundWar.Attack(m.Strength, m.Arms, m.Supply);
        var s = GroundWar.Settle(attack, Defence(target, Other(m.Side), m.Seen), roll, spread);
        Settle(m, target, s);
        return s;
    }

    // What a fight leaves behind, whoever fought it.
    // counted: the campaign keeps the losses of its own garrison itself.
    internal void Settle(GroundWar.Mission m, Place target, GroundWar.Settled s, bool counted = false)
    {
        string foe = Holder(target) ?? Other(m.Side); About = m;
        War.Missions.Remove(m);
        m.Strength *= s.Attackers;
        if (s.Taken)
        {
            War.Won++;
            War.Places.RemoveAll(h => h.Place == target.Id); War.Worn.Remove(target.Id);
            World.Captured(target, m.Side, m);
            if (World.SideOf(target.Nation) == m.Side) { if (At(m.From) is Place own && Holder(own) == m.Side) GiveBack(own, m); } // back in its own country's hands
            else
            {
                var held = new GroundWar.Held { Place = target.Id, Side = m.Side, Troops = m.Strength, Of = Math.Min(m.Of, m.Strength), Supply = m.Supply, Since = now, At = now };
                War.Places.Add(held);
                var feed = Feed(target, m.Side); held.Share = feed.Share; held.From = feed.From; held.How = feed.How;
            }
            World.Tell(m.Side, "Our troops have taken " + target.Name + ".", target, target.Lat, target.Lon, GroundNews.Ours);
            World.Tell(foe, "The enemy has taken " + target.Name + ".", target, target.Lat, target.Lon, GroundNews.Lost);
            War.Note(now, target.Name + " taken by " + m.Side);
            // Whoever lost it thinks about it soon.
            DateTime soon = now.AddHours(Math.Round(30 + 48 * Roll("answer " + m.Id)));
            if (foe == Red && War.NextEnemy > soon) War.NextEnemy = soon; if (foe == Blue && War.NextAllies > soon) War.NextAllies = soon;
            return;
        }
        War.Lost++;
        if (War.At(target.Id) is GroundWar.Held h) h.Troops *= s.Defenders; else if (!counted) War.Wear(target.Id, 1 - s.Defenders, now);
        if (m.Strength > 0.1 && m.Way != GroundWar.Drop && At(m.From) is Place home && Holder(home) == m.Side) GiveBack(home, m);
        World.Tell(m.Side, "The attack on " + target.Name + " has failed" + (m.Strength > 0.1 && m.Way != GroundWar.Drop ? "; what is left goes home." : "; nobody came back."), target, target.Lat, target.Lon, m.Own ? GroundNews.Failed : GroundNews.Plain);
        World.Tell(foe, "The enemy has attacked " + target.Name + " and was thrown back.", target, target.Lat, target.Lon, m.Seen ? GroundNews.Repelled : GroundNews.Plain);
        War.Note(now, "attack on " + target.Name + " by " + m.Side + " failed");
    }

    // ---- What reaches a place ------------------------------------------------------------------------------------

    internal struct Fed { internal double Share; internal string From, How; internal GroundRoads.Way Road; }

    internal Fed Feed(Place p, string side)
    {
        var best = new Fed { Share = 0.05, From = "", How = "cut off: only what comes by parachute" };
        void Try(double share, Place from, string how, GroundRoads.Way road = null) { if (share > best.Share + 0.01) best = new Fed { Share = share, From = from.Id, How = how, Road = road }; }
        var near = World.Bases.Where(b => b.Id != p.Id && War.At(b.Id) == null && World.HolderOf(b) == side).Select(b => (b, km: b.Km(p))).OrderBy(x => x.km).Take(12).ToList();
        foreach (var (b, km) in near.Where(x => x.km < 900).Take(5))
        {
            if (best.Share >= 0.99) break;
            var road = Way(b, p, side, 0, 60);
            if (road != null) Try(GroundWar.RoadShare(road.Hours + road.OffKm / GroundWar.OffRoadKmh), b, "by road from " + b.Name + ", " + Math.Round(road.Km).ToString("#,0") + " km" + (road.Waits > 0 ? ", held up at a bridge" : ""), road);
            if (Track(b, p, side, 60) is GroundRoads.Way track) Try(GroundWar.RailShareOf(track.Hours), b, "by rail from " + b.Name + ", " + Math.Round(track.Km).ToString("#,0") + " km" + (track.Waits > 0 ? ", held up at a bridge" : ""));
        }
        if (p.Port && near.FirstOrDefault(x => x.b.Port && x.km < 2500).b is Place port) Try(GroundWar.SeaShare, port, "by sea from " + port.Name);
        if (p.Airfield && p.Runway >= 900 && near.FirstOrDefault(x => x.b.Kind == "AirBase" && x.km < 2500).b is Place air) Try(GroundWar.AirShare * (World.Guns(p.Lat, p.Lon, side) > 1 ? 0.6 : 1), air, "by air from " + air.Name);
        return best;
    }

    private void Live(GroundWar.Held h)
    {
        var p = At(h.Place);
        if (p == null || Holder(p) != h.Side) { War.Places.Remove(h); return; } // somebody else has it: a landing, or the front went over it
        double hours = Math.Max(0, Math.Min(48, (now - h.At).TotalHours)); h.At = now;
        var feed = Feed(p, h.Side); h.Share = feed.Share; h.From = feed.From; h.How = feed.How;
        h.Supply = GroundWar.Supply(h.Supply, h.Share, hours);
        if (h.Supply < GroundWar.Short && !h.Told) { h.Told = true; World.Tell(h.Side, "Our troops at " + p.Name + " run short: " + h.How + ".", p, p.Lat, p.Lon, GroundNews.Plain); }
        if (h.Supply > 0.6) h.Told = false;
        // Too little to live on: men and vehicles are lost day by day until nobody can hold the place.
        if (h.Supply < GroundWar.Starving) h.Troops *= Math.Pow(0.9, hours / 24);
        else if (h.Supply > 0.75 && h.Troops < 1) h.Troops = Math.Min(1, h.Troops + 0.05 * hours / 24);
        if (h.Troops >= 0.2) return;
        War.Places.Remove(h); War.Fallen++;
        World.Lost(p, h.Side, "without supply");
        World.Tell(h.Side, "Our troops at " + p.Name + " had no supplies left and have given it up.", p, p.Lat, p.Lon, GroundNews.Lost);
        War.Note(now, p.Name + " given up for want of supply");
    }

    // ---- The commanders of both sides --------------------------------------------------------------------------------

    internal const double PlanKm = 450, PlanHours = 72;

    private void Think(string side)
    {
        int pace = side == Red ? War.Enemy : War.Allies;
        if (pace == 0 || now < (side == Red ? War.NextEnemy : War.NextAllies)) return;
        double days = GroundWar.PaceDays[pace] * (0.7 + 0.6 * Roll("pace " + side + now.Ticks / TimeSpan.TicksPerHour));
        bool sent = War.Missions.Count(m => m.Side == side && !m.Own) <= pace && (Helps(side) && Reinforce(side) || Send(side));
        DateTime next = now.AddHours(Math.Round(24 * (sent ? days : Math.Min(days, 1.5))));
        if (side == Red) War.NextEnemy = next; else War.NextAllies = next;
    }

    // The commanders send help to a place they took that is about to be attacked or has too few troops (ini GroundCommanders,
    // WorldGround.cs). Help counts as their mission, so the pace stays the same.
    internal Func<string, bool> Helps = side => true;
    private const double Thin = 1.5;

    // They take the train where it brings the troops there sooner than the road, loading included, or where the road is too
    // long (ini GroundCommandersRail, WorldGround.cs).
    internal Func<string, bool> Trains = side => true;
    private bool ByRail(Place from, Place to, string side, int n, int arms, bool road)
    {
        if (!Trains(side) || Spot(from, true) == null || from.Km(to) < 100) return false; // loading a train takes longer than such a drive
        var rail = Look(from, to, side, GroundWar.Rail, n, arms, 0, now);
        return rail.No == null && rail.Hours <= PlanHours && (!road || rail.Whole < Look(from, to, side, GroundWar.Road, n, arms, 0, now).Whole);
    }

    // A base of the campaign keeps the garrison it has, whoever is sent there; a place that was taken has who stands in it.
    private bool Reinforce(string side)
    {
        var from = World.Bases.Where(b => World.HolderOf(b) == side && War.At(b.Id) == null && Ready(b) - OfDivisions(b) >= 1).ToList(); if (from.Count == 0) return false;
        var coming = new HashSet<string>(War.Missions.Where(m => m.Side == side).Select(m => m.To));
        var wishes = new List<(double Hours, double Worth, Place P)>();
        foreach (var h in War.Places.Where(h => h.Side == side && !coming.Contains(h.Place)))
        {
            var p = At(h.Place); if (p == null || h.Supply < GroundWar.Short) continue; // more mouths do not help where nothing gets through
            double hours = War.Missions.Where(m => m.Side != side && m.To == p.Id && m.Seen).Select(m => m.HoursLeft).DefaultIfEmpty(double.MaxValue).Min();
            if (hours < double.MaxValue || h.Troops < Thin) wishes.Add((hours, p.Worth, p));
        }
        foreach (var (hours, _, p) in wishes.OrderBy(w => w.Hours).ThenByDescending(w => w.Worth).ThenBy(w => w.P.Id, StringComparer.Ordinal).Take(3))
            foreach (var b in from.Where(b => b.Id != p.Id && Math.Abs(b.Lat - p.Lat) < 4.1 && b.Km(p) < PlanKm).OrderBy(b => b.Km(p)).Take(2))
            {
                int n = Math.Min(2, (int)(Ready(b) - OfDivisions(b)));
                foreach (string way in new[] { ByRail(b, p, side, n, 0, true) ? GroundWar.Rail : GroundWar.Road, GroundWar.Lift })
                {
                    var o = Look(b, p, side, way, n, 0, 0, now); if (o.No != null || o.Risk > 0.2 || o.Muster + o.Hours > Math.Min(hours, PlanHours)) continue;
                    if (Order(b, p, side, way, n, 0, 0, false, now) == null) return true;
                }
            }
        return false;
    }

    // The best target within reach of a base that has troops: what is worth most, lies near and can be had.
    private bool Send(string side)
    {
        string foe = Other(side), stamp = side + War.Made + now.ToString("yyyyMMdd");
        var from = World.Bases.Where(b => World.HolderOf(b) == side && Ready(b) - OfDivisions(b) >= 1).ToList(); // a division is the player's to send
        if (from.Count == 0) return false;
        var taken = new HashSet<string>(War.Missions.Where(m => m.Side == side).Select(m => m.To));
        var open = Places.Concat(War.Places.Where(h => h.Side == foe).Select(h => At(h.Place)).Where(p => p != null && p.Base));
        var wishes = new List<(double score, Place from, Place to)>();
        foreach (var p in open)
        {
            if (taken.Contains(p.Id) || Holder(p) != foe) continue;
            Place near = null; double km = PlanKm;
            foreach (var b in from) if (Math.Abs(b.Lat - p.Lat) < 4.1 && b.Km(p) is double d && d < km) { km = d; near = b; }
            if (near == null) continue;
            double lost = War.At(p.Id) != null && World.SideOf(p.Nation) == side ? 4 : 1; // what was ours comes first
            wishes.Add((p.Worth * lost * Key(p) * War.Turn(side, p, now) / (1 + km / 120) * (0.6 + 0.8 * Roll("wish " + stamp + p.Id)), near, p));
        }
        bool Gone(Place p) { War.SentTo(side, p, now); return true; }
        foreach (var (score, b, p) in wishes.OrderByDescending(w => w.score).Take(40))
        {
            double garrison = GroundWar.Defence(Stand(p), War.At(p.Id)?.Supply ?? 1); int most = (int)Math.Min(4, Ready(b) - OfDivisions(b)), arms = Roll("arms " + stamp + p.Id) < 0.5 ? 1 : 0;
            int n = 1; while (n < most && GroundWar.Chance(GroundWar.Attack(n, arms, 1), garrison) < 0.65) n++;
            if (GroundWar.Chance(GroundWar.Attack(n, arms, 1), garrison) < 0.5) continue;
            bool road = Way(b, p, side, arms, PlanHours) is GroundRoads.Way way && way.Km < Math.Max(200, b.Km(p) * 2.5);
            string land = ByRail(b, p, side, n, arms, road) ? GroundWar.Rail : road ? GroundWar.Road : null;
            if (land != null) { if (Order(b, p, side, land, n, arms, 0, false, now) == null) return Gone(p); continue; }
            // No road: a drop from the air, where few guns are and somebody can reach them afterwards, and not every time.
            if (!Transports(b) || n > 2 || War.Missions.Any(m => m.Side == side && !m.Own && m.Way == GroundWar.Drop) || Roll("drop " + stamp + p.Id) < 0.4) continue;
            int zone = World.Guns(p.Lat, p.Lon, side) > 1 ? 2 : 1;
            if (GroundWar.AirRisk(World.Guns(p.Lat, p.Lon, side), zone) > 0.2 || Feed(p, side).Share < GroundWar.Short) continue;
            if (GroundWar.Chance(GroundWar.Attack(n, 0, 1), garrison) < 0.55) continue;
            if (Order(b, p, side, GroundWar.Drop, n, 0, zone, false, now) == null) return Gone(p);
        }
        return false;
    }
}
