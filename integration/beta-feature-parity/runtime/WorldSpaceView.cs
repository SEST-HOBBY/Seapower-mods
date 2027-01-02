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
    internal double[] Place;                                     // where that force is now
    internal SpaceTarget Target;                                 // what ours look at: the enemy chosen on the map, or that force
    internal SpaceRoute Route;                                   // where that force will be, null without one
    internal bool Knows;                                         // the enemy plans on the truth in this campaign, not on what it found
    internal double Delay;                                       // minutes until a picture is with the player

    internal readonly List<SpaceShip> Ships = new List<SpaceShip>();
    internal readonly List<SpaceLaunch> Launches = new List<SpaceLaunch>();
    internal SpaceScene Scene => new SpaceScene { Now = Now, Enemy = Enemy, Own = Own, Ships = Ships, Launches = Launches, Force = Place };

    internal SpaceOver Next(SpaceCraft c, DateTime from) => (c.Ours ? Own : Enemy).FirstOrDefault(l => ReferenceEquals(l.Orbit, c.Orbit) && l.At >= from.AddMinutes(-1));
}

internal static partial class WorldSpace
{
    private static readonly Dictionary<string, DateTime> waiting = new Dictionary<string, DateTime>();
    private static object sightOf;
    private static FieldInfo routeOf, legPoint, legStops, leavingUntil, contactIdentified;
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
        contactIdentified = WorldScore.F(contact, "Identified", typeof(bool)); contactCount = WorldScore.F(contact, "Count", typeof(int)); contactSource = WorldScore.F(contact, "Source", typeof(string));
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
                s.Ships.Add(new SpaceShip { Ours = true, Name = moverName.GetValue(t) as string, Lat = w.Lat, Lon = w.Lon, By = w.By, Seen = w.Seen, Nm = spot == null ? 0 : WorldScore.Miles(spot[0], spot[1], w.Lat, w.Lon) });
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

    // The enemy the player chose on the map, as his own side knows him: a group
    // at the place of its last report, never where it really is, or a base. Null
    // for anything a satellite does not look for: aircraft and submarines.
    private static SpaceTarget TargetOf(object state, string player, object chosen, string city)
    {
        if (chosen != null)
        {
            if (!moverSide.DeclaringType.IsInstanceOfType(chosen) || (string)moverSide.GetValue(chosen) == player) return null;
            var known = (System.Collections.IDictionary)intelContacts.GetValue(intelOf.Invoke(state, new object[] { player })); int id = (int)moverId.GetValue(chosen);
            if (!known.Contains(id)) return null;
            object c = known[id];
            if (contactKind.GetValue(c).ToString() != "Surface") return null;
            var q = Point(contactPosition.GetValue(c));
            string name = contactIdentified != null && (bool)contactIdentified.GetValue(c) ? contactName.GetValue(c) as string : null;
            return new SpaceTarget { Name = string.IsNullOrEmpty(name) ? "the contact you chose" : name, Place = "c:" + id, Lat = q[0], Lon = q[1] };
        }
        if (city == null) return null;
        object b = WorldNuclear.Bases(state).FirstOrDefault(x => WorldNuclear.Name(x) == city && WorldNuclear.Owner(state, x) is string side && side != player);
        if (b == null) return null;
        var p = Point(WorldNuclear.Position(state, b));
        return new SpaceTarget { Name = city, Place = (string)baseId.GetValue(b), Field = Equals(baseKind.GetValue(b), airBase), Lat = p[0], Lon = p[1] };
    }

    // The button that turns a satellite to it: the same order, and the same looks
    // a day, as on F11, Orders.
    private static void Order(object state, SpaceWar w, string player, SpaceTarget t)
    {
        DateTime at = Now(state); int rank = Rank(state), left = SpaceWar.AsksADay(rank) - w.AskedToday(at);
        t.Reach = Within(t.Lat, t.Lon, SpaceWar.ReachNm(rank));
        var due = w.Asks.Where(a => a.Name != null && a.Place == t.Place).OrderBy(a => a.At).FirstOrDefault();
        t.May = due == null && left > 0;
        t.Order = due != null ? "A satellite is turned to it: pictures at " + SpaceViewRules.Clock(due.At, at)
            : left <= 0 ? "No more looks for you today"
            : "Turn a satellite to it: " + w.AskHours(player, Nations(state, player), at).ToString("0") + " h, " + left + " left today";
    }

    internal static string TurnTo(object sim, SpaceTarget t)
    {
        object state = simState.GetValue(sim);
        return !(War(state) is SpaceWar w) || w.Asks.Any(a => a.Name != null && a.Place == t.Place) ? null
            : AskFor(state, new SpaceWar.Ask { Place = t.Place, Name = t.Place.StartsWith("c:", StringComparison.Ordinal) ? "the last known place of " + (t.Name == "the contact you chose" ? "a contact" : t.Name) : t.Name, Lat = t.Lat, Lon = t.Lon });
    }

    // at: the time the map shows, later than the campaign's own with the time
    // preview. chosen: the group of ships chosen on the map, or null;
    // city: the name of the base chosen there, or null.
    // sent: the groups whose pictures came in since the last call, or null.
    internal static SpaceSight Sight(object sim, object chosen, DateTime at, ICollection<SpaceCraft> sent, string city = null)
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
        DateTime last = s.Now.AddHours(SpaceViewRules.AheadHours + 1), end = s.Now.AddHours(SpaceViewRules.AheadHours);
        s.Place = spot;
        s.Route = force != null ? RouteOf(force, s.Now, last) : spot != null ? new SpaceRoute(spot[0], spot[1], s.Now) : null;
        // The player's own groups on their way; his bases when he has none.
        var ways = his.Where(t => ReferenceEquals(t, force) || (bool)commands.Invoke(null, new[] { state, t })).Select(t => RouteOf(t, s.Now, at.AddMinutes(SpaceViewRules.SoonMinutes))).ToList();
        if (ways.Count == 0) ways = day.Near.Select(n => new SpaceRoute(n[0], n[1], s.Now)).ToList();
        if (force != null && !string.IsNullOrEmpty(moverName.GetValue(force) as string)) s.Force = (string)moverName.GetValue(force);
        s.Target = TargetOf(state, player, chosen, city);
        if (s.Target != null) Order(state, w, player, s.Target);
        else if (spot != null) s.Target = new SpaceTarget { Name = s.Force, Lat = spot[0], Lon = spot[1] };
        // An enemy has his last known place, ours are followed along their route.
        var aim = s.Target?.Place != null ? new SpaceRoute(s.Target.Lat, s.Target.Lon, s.Now) : s.Route;
        s.Knows = !PlansOnContacts(state, w, enemy);
        s.Delay = w.Delay(Rank(state), player, Nations(state, player), s.Now);

        var satellites = new Dictionary<string, int>();
        foreach (string side in new[] { player, enemy })
            foreach (var g in w.Groups(Nations(state, side))) satellites[side + ":" + g.Service + ":" + g.Index] = g.Satellites;
        DateTime soon = at.AddMinutes(SpaceViewRules.SoonMinutes);
        var near = new HashSet<SpaceOrbit>();
        List<SpacePass> theirLooks = new List<SpacePass>(), ourLooks = new List<SpacePass>();
        foreach (var p in day.Passes)
        {
            bool Over(SpaceRoute way) { var n = way.At(p.End); return p.Covers(n[0], n[1]); }
            bool mine = p.Orbit.Side == player;
            if (s.Route != null && p.End >= s.Now && p.Start <= end && Over(mine ? aim : s.Route)) (mine ? ourLooks : theirLooks).Add(p);
            if (p.End >= at && p.Start <= soon && !near.Contains(p.Orbit) && ways.Any(Over)) near.Add(p.Orbit);
        }
        if (s.Route != null)
        {
            s.Enemy = SpaceViewRules.Over(theirLooks, s.Route, s.Now, end);
            s.Own = SpaceViewRules.Over(ourLooks, aim, s.Now, end);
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
