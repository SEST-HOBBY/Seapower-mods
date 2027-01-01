using System;
using System.Collections.Generic;
using System.Linq;

namespace Mno.Ground;

// Bridges as targets, for the player and for the commanders of both sides: which
// ones matter now, what a strike does, and what the army behind a front loses by
// it. A bridge that is down never stops anybody: it costs hours (GroundRules.cs).
internal sealed partial class GroundSim
{
    // ---- Every bridge by one number: roads from 0, railways from RailBridges on ------------------

    internal GroundRoads.Bridge Span(int key) { bool rail = key >= GroundWar.RailBridges; var all = (rail ? Rails : Roads).Spans; int n = key - (rail ? GroundWar.RailBridges : 0); return n >= 0 && n < all.Length ? all[n] : null; }
    internal static bool OfRail(int key) => key >= GroundWar.RailBridges;
    internal string SideAt(int key) { var s = Span(key); var net = OfRail(key) ? Rails : Roads; return World.Ground(s.Lat, s.Lon, NationOf(net, net.Roads[s.Road])); }

    // The saved numbers mean these roads and no others. Another edition of the map has others: what was down there is
    // whole again, and whoever was on a road goes on from the nearest one.
    internal string Edition => Roads.Roads.Length + "/" + Roads.Spans.Length + "/" + Rails.Roads.Length + "/" + Rails.Spans.Length;
    private void Fit()
    {
        if (War.Edition == Edition) return;
        if (War.Edition.Length > 0)
        {
            War.Down.Clear(); War.Targets.Clear();
            foreach (var m in War.Missions.Where(m => m.Link >= 0)) { var s = (m.Phase == GroundWar.Phase.Riding ? Rails : Roads).Nearest(m.Lat, m.Lon, OffRoadKm); m.Link = s?.Road ?? -1; m.Along = s?.Along ?? 0; m.Passed = -1; }
        }
        War.Edition = Edition;
    }

    // ---- The armies' roads -----------------------------------------------------------------------------

    // What a front's army lives on comes by road from the bases behind it. The line is looked at in three places
    // or fewer, each from a base far enough back, and once a day.
    internal sealed class Artery { internal string Army, Name, Side; internal DateTime At; internal double Wait; internal readonly List<GroundRoads.Way> Ways = new List<GroundRoads.Way>(); }
    internal readonly Dictionary<string, Artery> Arteries = new Dictionary<string, Artery>(StringComparer.Ordinal);
    internal const double RearKm = 90, ArmyKm = 600, ArmyHours = 30;
    private bool whole; // as if every bridge stood
    // One column finds another bridge. An army's lorries all crowd on it: they lose this much of the wait at the one that is down.
    internal const double Crowded = 0.5;

    internal Artery Supply(string army, string name, string side, IReadOnlyList<(double Lat, double Lon)> line, DateTime at)
    {
        now = at;
        var a = new Artery { Army = army, Name = name, Side = side, At = at }; double lost = 0;
        var bases = World.Bases.Where(b => World.HolderOf(b) == side && War.At(b.Id) == null && Spot(b) != null).ToList();
        foreach (var (lat, lon) in line)
        {
            if (!(Roads.Nearest(lat, lon, OffRoadKm) is GroundRoads.Spot end)) continue;
            foreach (var b in bases.Select(b => (b, km: GroundRoads.Km(b.Lat, b.Lon, lat, lon))).Where(x => x.km < ArmyKm).OrderBy(x => x.km < RearKm ? 10000 - x.km : x.km).Take(2).Select(x => x.b))
            {
                GroundRoads.Way Go() => Roads.Find(Spot(b).Value, end, Speed(Roads, side, 0), r => whole ? 0 : Wait(false)(r), ArmyHours + 40, GroundWar.Fastest);
                var way = Go(); if (way == null) continue;
                if (War.Down.Count > 0)
                {
                    GroundRoads.Way before; whole = true; try { before = Go() ?? way; } finally { whole = false; }
                    lost += Math.Max(way.Hours - before.Hours, Crowded * before.Crossed.Sum(n => War.WaitNow(n, Roads.Spans[n].Wide, now)));
                }
                a.Ways.Add(way); break;
            }
        }
        a.Wait = a.Ways.Count == 0 ? 0 : lost / a.Ways.Count;
        return Arteries[army + "|" + side] = a;
    }

    // ---- Which bridges matter ------------------------------------------------------------------------------

    internal sealed class Crossing { internal int Key; internal GroundRoads.Bridge Span; internal string Why; internal bool Ours; internal double Order; }

    // For one side: what its own troops and aircraft could break to hold up the other, the most pressing first.
    internal List<Crossing> Crossings(string side, DateTime at, int most)
    {
        now = at; string foe = Other(side); var found = new Dictionary<int, Crossing>();
        void Add(int key, string why, double order)
        {
            if (found.TryGetValue(key, out var had) && had.Order <= order) return;
            var s = Span(key); if (s == null) return;
            found[key] = new Crossing { Key = key, Span = s, Why = why, Order = order, Ours = SideAt(key) == side };
        }
        foreach (var m in War.Missions.Where(m => m.Side == foe && m.Seen && m.Way != GroundWar.Drop && m.Way != GroundWar.Lift && m.Link >= 0 && (m.Phase == GroundWar.Phase.Moving || m.Phase == GroundWar.Phase.Riding)))
        {
            bool rail = m.Phase == GroundWar.Phase.Riding; var net = rail ? Rails : Roads; var goal = At(rail ? m.Via : m.To);
            if (goal == null || !(Spot(goal, rail) is GroundRoads.Spot end)) continue;
            var speed = Speed(net, foe, m.Arms);
            var way = net.Find(new GroundRoads.Spot { Road = m.Link, Along = m.Along, Lat = m.Lat, Lon = m.Lon }, end, r => Math.Max(speed(r), r.Number == m.Link ? 8 : 0), Wait(rail, m.Passed), 400, rail ? GroundWar.RailKmh : GroundWar.Fastest);
            if (way == null) continue;
            string who = "the enemy's " + GroundWar.Count(m.Battalions) + " for " + At(m.To).Name;
            foreach (int n in way.Crossed) { var s = net.Spans[n]; double km = GroundRoads.Km(m.Lat, m.Lon, s.Lat, s.Lon); Add(n + (rail ? GroundWar.RailBridges : 0), "about " + Math.Round(km) + " km ahead of " + who, km - s.Wide * 30); }
        }
        foreach (var h in War.Places.Where(h => h.Side == foe))
        {
            var p = At(h.Place); var b = At(h.From);
            if (p == null || b == null || !(Way(b, p, foe, 0, 60) is GroundRoads.Way way)) continue;
            foreach (int n in way.Crossed) Add(n, "on the road that feeds the enemy at " + p.Name, 1000 - Roads.Spans[n].Wide * 100);
        }
        foreach (var a in Arteries.Values.Where(a => a.Side == foe)) foreach (var way in a.Ways) foreach (int n in way.Crossed)
            Add(n, "on a supply road of the enemy's army, " + a.Name, 2000 - Roads.Spans[n].Wide * 200 - 300 * a.Ways.Count(w => w.Crossed.Contains(n)));
        return found.Values.Where(c => War.WaitNow(c.Key, c.Span.Wide, now) <= 0).OrderBy(c => c.Order).ThenBy(c => c.Key).Take(most).ToList();
    }

    // ---- Striking them -----------------------------------------------------------------------------------------

    // At dawn each side's aircraft go for a bridge on the other's way, if it knows of one and has the aircraft near.
    private void Strike(string side)
    {
        int pace = side == Red ? War.Enemy : War.Allies;
        if (pace == 0 || Roll("bridge " + side + now.ToString("yyyyMMdd")) > 0.12 * pace) return;
        string foe = Other(side);
        foreach (var c in Crossings(side, now, 30).Where(c => !c.Ours).OrderBy(c => c.Order < 1000 ? 0 : 1).ThenBy(c => Roll("which " + c.Key + now.ToString("yyyyMMdd"))))
        {
            if (World.Guns(c.Span.Lat, c.Span.Lon, foe) == 0) continue;
            Break(c.Key, 0.6 + 0.6 * Roll("bombs " + c.Key + now.Ticks), side, now);
            return;
        }
    }

    // A strike with so much warhead weight. What is said of it is short: the campaign's own report says the rest.
    internal string Hit(int key, double weight, bool nuclear, string by, DateTime at, out bool down)
    {
        now = at; var s = Span(key); double share = nuclear ? 1.5 : weight / GroundWar.BreakWeight(s.Wide);
        down = share >= GroundWar.Holds;
        if (!down) return "hit, but it still carries";
        bool again = War.WaitNow(key, s.Wide, at) > 0;
        Break(key, share, by, at, false);
        War.Targets.RemoveAll(t => t.Key == key && t.Value == by);
        return (again ? "down for longer" : "down") + " until about " + GroundWar.Day(War.Down[key].Until);
    }

    internal void Break(int key, double share, string by, DateTime at, bool tell = true)
    {
        now = at; bool rail = OfRail(key); var s = Span(key);
        War.Break(key, s.Wide, share, by, rail, at);
        foreach (var a in Arteries.Values) if (a.Ways.Any(w => w.Crossed.Contains(key))) a.At = default; // look at that road again soon
        string what = (rail ? "The railway bridge" : "The road bridge") + " over the " + s.River + (s.Town.Length == 0 ? "" : " at " + s.Town), until = GroundWar.Day(War.Down[key].Until), hours = Math.Round(War.WaitNow(key, s.Wide, at)).ToString("0");
        if (tell) World.Tell(by, what + " is down. It slows every column by about " + hours + " hours until about " + until + ".", null, s.Lat, s.Lon, GroundNews.Plain);
        World.Tell(Other(by), what + (SideAt(key) == by ? " has been blown up by the enemy" : " has been hit") + ". Our columns lose about " + hours + " hours there until it is repaired, about " + until + ".", null, s.Lat, s.Lon, GroundNews.Plain);
    }
}
