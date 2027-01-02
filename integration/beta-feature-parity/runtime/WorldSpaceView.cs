using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// What the map shows of the satellites (SpaceView.cs), read from the same
// orbits, passes, clock and pictures on their way that find ships in
// WorldSpace.cs. Nothing here changes the campaign.
internal sealed class SpaceSight
{
    internal DateTime Now;
    internal readonly List<SpaceCraft> Crafts = new List<SpaceCraft>();
    internal readonly List<SpaceFar> Far = new List<SpaceFar>();
    internal string Force = "your forces";                       // the force the looks are worked out for
    internal List<SpaceOver> Enemy = new List<SpaceOver>(), Own = new List<SpaceOver>();
    internal List<SpaceOver> Coming = new List<SpaceOver>();     // both sides' looks at it, for the map: a day of them, as the map looks ahead
    internal SpaceRoute Route;                                   // where that force will be, null without one
    internal bool Knows;                                         // the enemy plans on the truth in this campaign, not on what it found
    internal double Delay;                                       // minutes until a picture is with the player

    internal readonly List<SpaceShip> Ships = new List<SpaceShip>();
    internal readonly List<SpaceLaunch> Launches = new List<SpaceLaunch>();
    internal SpaceScene Scene(IEnumerable<SpaceOver> passes, Func<SpaceOrbit, bool> ours) => new SpaceScene { Passes = passes, Ours = ours, Ships = Ships, Launches = Launches };

    internal SpaceOver Next(SpaceCraft c, DateTime from) => (c.Ours ? Own : Enemy).FirstOrDefault(l => ReferenceEquals(l.Orbit, c.Orbit) && l.At >= from.AddMinutes(-1));
}

internal static partial class WorldSpace
{
    private static readonly Dictionary<string, DateTime> waiting = new Dictionary<string, DateTime>();
    private static object sightOf;
    private static FieldInfo routeOf, legPoint, legStops, leavingUntil;
    private static MethodInfo mapKnots, leavingPort;
    private static FieldInfo contactCount, contactSource, salvosOf, launchedAt, launchedFrom, salvoKnots;

    // Asked for by SpaceView, so that a member missing here leaves the satellites' own work alone.
    internal static void BindSight(Assembly a)
    {
        Type contact = Api.Type(a, Core + "State.Contact"), salvo = Api.Type(a, Core + "State.Salvo");
        Type mover = Api.Type(a, Core + "State.Mover"), leg = Api.Type(a, Core + "State.RoutePoint"), force = Api.Type(a, Core + "State.TaskForce");
        routeOf = WorldScore.F(mover, "Route", typeof(List<>).MakeGenericType(leg)); legPoint = WorldScore.F(leg, "Point", Api.Type(a, Core + "Geo.GeoPoint")); legStops = WorldScore.F(leg, "Stop", typeof(bool));
        leavingUntil = WorldScore.F(force, "LeavingPortUntil", typeof(DateTime)); leavingPort = WorldScore.M(force, "LeavingPort", typeof(bool), typeof(DateTime));
        mapKnots = WorldScore.M(Api.Type(a, Core + "Sim.Movement"), "MapKnots", typeof(double), mover);
        contactCount = WorldScore.F(contact, "Count", typeof(int)); contactSource = WorldScore.F(contact, "Source", typeof(string));
        salvosOf = WorldScore.F(Api.Type(a, Core + "State.CampaignState"), "Salvos", typeof(List<>).MakeGenericType(salvo));
        salvoKnots = WorldScore.F(salvo, "SpeedKnots", typeof(double));
        launchedAt = WorldScore.F(salvo, "LaunchedAt", typeof(DateTime)); launchedFrom = WorldScore.F(salvo, "LaunchedFrom", Api.Type(a, Core + "Geo.GeoPoint"));
    }

    // When the enemy's satellites last saw a group of ours, by its number: written where
    // their passes are flown (Flown), so it is the look itself and no guess of the map's.
    private static readonly Dictionary<int, SpaceShip> watched = new Dictionary<int, SpaceShip>();
    private static object watchedOf;

    private static void Watched(object state, object group, double la, double lo, SpaceService by, DateTime at)
    {
        if (!ReferenceEquals(watchedOf, state)) { watchedOf = state; watched.Clear(); }
        watched[(int)moverId.GetValue(group)] = new SpaceShip { Ours = true, Lat = la, Lon = lo, By = by, Seen = at };
    }

    private static void Ships(object state, SpaceSight s, string player, object force, double[] spot)
    {
        foreach (object c in ((System.Collections.IDictionary)intelContacts.GetValue(intelOf.Invoke(state, new object[] { player }))).Values)
        {
            // The last report of it is a satellite's; a later one by radar or aircraft takes its place.
            if (!(contactSource.GetValue(c) is string source) || !source.StartsWith("satellite ", StringComparison.Ordinal)) continue;
            var seen = (DateTime)contactSeen.GetValue(c);
            if (seen > s.Now || (s.Now - seen).TotalHours > SpaceShip.Hours) continue;
            var q = Point(contactPosition.GetValue(c));
            // By the satellites of that name, another mod's too.
            var by = day.Orbits.FirstOrDefault(o => source == "satellite " + satName.GetValue(o.Shown) + " pass")?.Service ?? SpaceService.Radar;
            s.Ships.Add(new SpaceShip { Lat = q[0], Lon = q[1], Ships = (int)contactCount.GetValue(c), By = by, Seen = seen, Nm = spot == null ? 0 : WorldScore.Miles(spot[0], spot[1], q[0], q[1]) });
        }
        if (!ReferenceEquals(watchedOf, state)) return;
        // His own groups and the one he chose, not the whole navy's.
        var his = All(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) == player).ToList();
        var own = his.Where(t => ReferenceEquals(t, force) || (bool)commands.Invoke(null, new[] { state, t })).ToList();
        foreach (object t in own)
            if (watched.TryGetValue((int)moverId.GetValue(t), out var w) && w.Seen <= s.Now && (s.Now - w.Seen).TotalHours <= SpaceShip.Hours)
            {
                // Where it was seen, as the enemy has it: the ships have sailed on since.
                s.Ships.Add(new SpaceShip { Ours = true, Lat = w.Lat, Lon = w.Lon, By = w.By, Seen = w.Seen, Nm = spot == null ? 0 : WorldScore.Miles(spot[0], spot[1], w.Lat, w.Lon) });
            }
    }

    // Launches of ballistic missiles, seen by satellites of ours: none without them,
    // whatever radars on the ground may still warn.
    private static void Launched(object state, SpaceSight s, string player)
    {
        bool warned = s.Far.Any(f => f.Ours && f.Level > 0.02) && Warned(state, player);
        foreach (object v in All(salvosOf.GetValue(state)))
        {
            bool ours = (string)moverSide.GetValue(v) == player;
            if (!ours && !warned) continue;
            var at = (DateTime)launchedAt.GetValue(v);
            if (at > s.Now || (s.Now - at).TotalMinutes > SpaceLaunch.Minutes) continue;
            var weapon = (string)salvoWeapon.GetValue(v) ?? "";
            if (!climbs.TryGetValue(weapon, out double feet)) climbs[weapon] = feet = Climb(weapon);
            if (!SpaceLaunch.Ballistic(weapon, (double)salvoKnots.GetValue(v), feet)) continue;
            var q = Point(launchedFrom.GetValue(v));
            s.Launches.Add(new SpaceLaunch { Ours = ours, Lat = q[0], Lon = q[1], At = at });
        }
    }

    // How high a missile climbs, in feet, as its file has it: read once for each.
    // DCM's own list of weapons does not have it. 0: it does not say.
    private static readonly Dictionary<string, double> climbs = new Dictionary<string, double>();
    internal static Func<string, double> Climb = weapon =>
    {
        try { return SeaPower.Utils.openIniFile("/ammunition", "/" + weapon + ".ini", logErrors: false)?.readValue("Guidance", "MaxLoftAlt", 0f, performLogging: false) ?? 0; }
        catch (Exception ex) { Api.LogFailure("GCO satellite view: how high " + weapon + " climbs could not be read; told by its speed", ex); return 0; }
    };

    // The planned route of a force, at the speed it makes on the map now: three times
    // what its ships do, and less in heavy seas. New orders change it with the next look.
    private static SpaceRoute RouteOf(object t, DateTime now, DateTime until)
    {
        var at = Point(moverPosition.GetValue(t));
        if (mapKnots == null) return new SpaceRoute(at[0], at[1], now);
        DateTime leaves = (bool)leavingPort.Invoke(t, new object[] { now }) ? (DateTime)leavingUntil.GetValue(t) : now;
        return SpaceRoute.Of(at[0], at[1], now, leaves, (double)mapKnots.Invoke(null, new[] { t }),
            ((System.Collections.IList)routeOf.GetValue(t)).Cast<object>().Select(l => { var q = Point(legPoint.GetValue(l)); return (q[0], q[1], (bool)legStops.GetValue(l)); }), until);
    }

    internal static DateTime SimNow(object sim) => Now(simState.GetValue(sim));
    internal static bool Shows(object sim) => Running && sim != null && War(simState.GetValue(sim)) != null;

    // at: the time the map shows, later than the campaign's own with the time
    // preview. chosen: the group of ships chosen on the map, or null.
    // sent: the groups whose pictures came in since the last call, or null.
    internal static SpaceSight Sight(object sim, object chosen, DateTime at, ICollection<SpaceCraft> sent)
    {
        object state = simState.GetValue(sim);
        if (!(War(state) is SpaceWar w) || !(bool)fog.GetValue(definitionField.GetValue(state))) return null;
        // A campaign just loaded and standing still has no passes yet. The
        // campaign's own turn at this same minute works them out.
        if (day == null || !ReferenceEquals(day.State, state)) update.Invoke(simSatellites.GetValue(sim), null);
        if (day == null || !ReferenceEquals(day.State, state)) return null;
        string player = Player(state), enemy = CampaignScore.Other(player);
        var s = new SpaceSight { Now = Now(state) };
        bool live = (at - s.Now).TotalMinutes < 1;
        if (!ReferenceEquals(sightOf, state)) { sightOf = state; waiting.Clear(); }

        // The force the panel speaks of: the one chosen, else the first of his own.
        var all = All(taskForces.GetValue(state)).ToList();
        var his = all.Where(t => (string)moverSide.GetValue(t) == player).ToList();
        object force = chosen != null && moverSide.DeclaringType.IsInstanceOfType(chosen) && (string)moverSide.GetValue(chosen) == player ? chosen
            : his.FirstOrDefault(t => (bool)commands.Invoke(null, new[] { state, t })) ?? his.FirstOrDefault();
        double[] spot = force != null ? Point(moverPosition.GetValue(force)) : day.Near.FirstOrDefault();
        DateTime last = s.Now.AddHours(2 * SpaceViewRules.AheadHours + 1);
        s.Route = force != null ? RouteOf(force, s.Now, last) : spot != null ? new SpaceRoute(spot[0], spot[1], s.Now) : null;
        // The player's own groups on their way; his bases when he has none.
        var ways = his.Where(t => ReferenceEquals(t, force) || (bool)commands.Invoke(null, new[] { state, t })).Select(t => RouteOf(t, s.Now, at.AddMinutes(SpaceViewRules.SoonMinutes))).ToList();
        if (ways.Count == 0) ways = day.Near.Select(n => new SpaceRoute(n[0], n[1], s.Now)).ToList();
        if (force != null && !string.IsNullOrEmpty(moverName.GetValue(force) as string)) s.Force = (string)moverName.GetValue(force);
        s.Knows = !PlansOnContacts(state, w, enemy);
        s.Delay = w.Delay(Rank(state), player, Nations(state, player), s.Now);

        var satellites = new Dictionary<string, int>();
        foreach (string side in new[] { player, enemy })
            foreach (var g in w.Groups(Nations(state, side))) satellites[side + ":" + g.Service + ":" + g.Index] = g.Satellites;
        DateTime soon = at.AddMinutes(SpaceViewRules.SoonMinutes);
        var near = new HashSet<SpaceOrbit>();
        var comes = new List<SpacePass>();
        foreach (var p in day.Passes)
        {
            bool Over(SpaceRoute way) { var n = way.At(p.End); return p.Covers(n[0], n[1]); }
            if (s.Route != null && p.End >= s.Now && p.Start <= s.Now.AddHours(2 * SpaceViewRules.AheadHours) && Over(s.Route)) comes.Add(p);
            if (p.End >= at && p.Start <= soon && !near.Contains(p.Orbit) && ways.Any(Over)) near.Add(p.Orbit);
        }
        if (s.Route != null)
        {
            s.Coming = SpaceViewRules.Over(comes, s.Route, s.Now, s.Now.AddHours(2 * SpaceViewRules.AheadHours));
            s.Enemy = SpaceViewRules.Over(comes.Where(p => p.Orbit.Side != player), s.Route, s.Now, s.Now.AddHours(SpaceViewRules.AheadHours));
            s.Own = SpaceViewRules.Over(comes.Where(p => p.Orbit.Side == player), s.Route, s.Now, s.Now.AddHours(SpaceViewRules.AheadHours));
        }

        foreach (var o in day.Orbits)
        {
            bool ours = o.Side == player;
            var c = new SpaceCraft { Orbit = o, Ours = ours, Near = near.Contains(o), Satellites = satellites.TryGetValue(o.Id, out int n) ? n : 1 };
            c.Level = w.Level(o.Side, Nations(state, o.Side), o.Service, s.Now);
            o.At(at, out double la, out double lo);
            if (o.Service == SpaceService.Camera)
            {
                if (SpaceOrbit.Sun(la, lo, at) < SpacePass.Light) c.Blind = "too little light below";
                // How the clouds will lie later is not known.
                else if (live && (bool)cloudy.Invoke(day.Watch, new[] { place.Invoke(new object[] { la, lo }) })) c.Blind = "cloud below";
            }
            // Only the player's own forces: which enemy radiates he learns with the picture.
            else if (o.Service == SpaceService.Signals && !ours && live)
                c.Hears = his.Any(t =>
                {
                    var q = Point(moverPosition.GetValue(t));
                    return WorldScore.Miles(q[0], q[1], la, lo) <= o.SwathNm / 2 && (bool)sees.Invoke(day.Watch, new[] { o.Shown, t });
                });
            s.Crafts.Add(c);
        }
        Pending(state, w, s, player, sent);

        foreach (string side in new[] { player, enemy })
            foreach (string nation in Nations(state, side))
                if (w.Of(nation)[(int)SpaceService.Warning] is int k && k > 0)
                    s.Far.Add(new SpaceFar { Nation = nation, Ours = side == player, Loop = nation == "Russia", Satellites = k, Level = Math.Min(1, w.Level(side, Nations(state, side), SpaceService.Warning, s.Now)) });
        if (contactSource != null) { Ships(state, s, player, force, spot); Launched(state, s, player); }
        return s;
    }

    // Pictures of ours on their way: which group took them, and when they are
    // with the player. A picture has the kind of its satellites, the place and
    // the time; the group is the one whose pass over that place had just ended.
    private static void Pending(object state, SpaceWar w, SpaceSight s, string player, ICollection<SpaceCraft> sent)
    {
        foreach (var l in w.Looks)
        {
            if (l.Side != player || l.At <= s.Now) continue;
            var c = s.Crafts.FirstOrDefault(x => x.Ours && l.Source == "satellite " + satName.GetValue(x.Orbit.Shown) + " pass" &&
                day.Passes.Any(p => ReferenceEquals(p.Orbit, x.Orbit) && p.End <= l.Seen && p.End > l.Seen.AddMinutes(-30) && p.Covers(l.Lat, l.Lon)));
            if (c != null && (c.Waiting == null || l.At < c.Waiting)) c.Waiting = l.At;
        }
        foreach (var c in s.Crafts.Where(c => c.Ours))
        {
            if (c.Waiting is DateTime at) waiting[c.Orbit.Id] = at;
            else if (waiting.TryGetValue(c.Orbit.Id, out DateTime was))
            {
                waiting.Remove(c.Orbit.Id);
                if (was <= s.Now) sent?.Add(c);
            }
        }
    }

    // The places on the ground that can take a picture from our satellites now.
    internal static List<double[]> Receivers(object sim)
    {
        object state = simState.GetValue(sim);
        return !(War(state) is SpaceWar w) ? new List<double[]>() : StationsOf(state, Player(state))
            .Where(g => (g.Does(StationRole.Radar) || g.Does(StationRole.Camera) || g.Does(StationRole.Signals)) && !w.Out(g.Id, Now(state))).Select(g => new[] { g.Lat, g.Lon }).ToList();
    }
}
