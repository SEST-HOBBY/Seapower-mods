using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// The action zones of ZoneRules.cs on Dynamic Campaign Mod's campaign, in
// Global Command Operations only.
//
// Nothing here is a mission beside the war. The enemy of a zone is a group DCM's
// own game master makes (Cast.Decide and Place): out of its own templates and
// navies, never in sight of the player or within its 300 nm, sailing from a real
// port, and with "Fixed fleet" only out of the ships he still has. The job is
// one of DCM's own orders (Admiralty), so progress, deadline, points and
// promotion are DCM's. His group is made only once the player has decided: a
// zone that nobody answers puts nothing on the map, but he comes back stronger.
//
// The page sets what the player wants; the work is done on the next step of the
// clock. The record is kept with the score, so it needs WorldScore, and the page
// and the stops of WorldCalm.
internal static class WorldZones
{
    private const string HarmonyId = "io.github.sest-hobby.world-zones", Core = "DynamicCampaignMod.Core.", Feature = "the GCO action zones";
    private const double Near = 80, Far = 600, ArrivedNm = 45, GiveUpHours = 36;
    private static bool on, stopped;
    internal static bool Running => on && !stopped;

    private static FieldInfo simState, simBattles, simAdmiralty, simAi, simLanes, simNav, simOrders, route, simCatalog, pending, playerSide, taskForces, aiSides, orders, definitionField, definitionId, bases, baseId, baseName, baseKind,
        moverSide, moverId, moverPosition, ships, convoy, hullUnit, tasks, taskMover, taskSince, patrolPoints, portId, segments, segmentId, segmentSide, segmentMid,
        orderId, orderKind, orderStatus, orderSide, orderTitle, orderBriefing, orderArea, orderAreaNm, orderTarget, orderTargetShips, orderRequired, orderHoldShips, orderBase, orderHours, orderDeadline, orderPoints, orderRenown, orderPenalty,
        wishKind, wishBase, wishRadius, wishHours, wishDays, pointLat, pointLon;
    private static PropertyInfo network, atSea, cast;
    private static MethodInfo advance, formGroup, roleOf, aswShip, kindOf, strengthOf, offer, accept, fits, written, progressOf, where, regionKey, openWater, offset, ownerOf, positionOf, commands, commandsBase, tell, laneName;
    private static Type shipType, orderType, wishType, pointType, patrolType;
    private static object offered, active, completed, failed, admiraltyKind, notice, airBase;
    private static readonly Dictionary<string, object> kinds = new Dictionary<string, object>();

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, Feature, Install, Stop, onMainThread: true); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO action zones stopped; orders already given carry on", ex);
    }

    internal static void Bind(Assembly a)
    {
        Type D(string n) => Api.Type(a, Core + n);
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] parameters) => WorldScore.M(t, n, returns, parameters);
        Type List(Type t) => typeof(List<>).MakeGenericType(t);
        Type Maybe(Type t) => typeof(Nullable<>).MakeGenericType(t);
        PropertyInfo P(Type t, string n, Type expected) => t.GetProperty(n, Api.All) is PropertyInfo p && p.PropertyType == expected ? p : throw new MissingMemberException(t.FullName, n);
        Type text = typeof(string), flag = typeof(bool), whole = typeof(int), number = typeof(double), date = typeof(DateTime), none = typeof(void);
        Type state = D("State.CampaignState"), sim = D("Sim.CampaignSim"), battles = D("Sim.Battles"), admiralty = D("Sim.Admiralty"), ai = D("AI.CampaignAI"), casting = D("AI.Cast"), memory = D("AI.SideAiState"), task = D("AI.AiTask"), commander = D("AI.Commander"),
            lanes = D("Sim.Lanes"), net = D("Sim.LaneNetwork"), segment = D("Sim.LaneSegment"), sailing = D("Sim.Orders"), nav = D("Geo.NavGrid"), mover = D("State.Mover"), force = D("State.TaskForce"), hull = D("State.Hull"), definition = D("Data.CampaignDefinition"), place = D("Data.BaseDefinition"),
            places = D("Data.BaseKind"), status = D("State.OrderStatus"), kind = D("State.OrderKind"), messageKind = D("State.MessageKind"), level = D("State.MessageLevel"), career = D("Sim.Career"), catalog = D("Data.IUnitCatalog");
        orderType = D("State.AdmiraltyOrder"); wishType = D("Data.FirstOrderDefinition"); pointType = D("Geo.GeoPoint"); patrolType = D("AI.PatrolTask"); foreach (string n in new[] { "StationTask", "ReturnTask" }) D("AI." + n);

        simState = F(sim, "State", state); simBattles = F(sim, "Battles", battles); simAdmiralty = F(sim, "Admiralty", admiralty); simAi = F(sim, "AI", ai); simLanes = F(sim, "Lanes", lanes); simNav = F(sim, "Nav", nav); simOrders = F(sim, "Orders", sailing); simCatalog = F(sim, "Catalog", catalog);
        pending = F(state, "PendingEngagement"); playerSide = F(state, "PlayerSideId", text); taskForces = F(state, "TaskForces", List(force)); aiSides = F(state, "AiSides", typeof(Dictionary<,>).MakeGenericType(text, memory)); orders = F(state, "AdmiraltyOrders", List(orderType));
        definitionField = F(state, "Definition", definition); definitionId = F(definition, "id", text); bases = F(definition, "bases", List(place)); baseId = F(place, "id", text); baseName = F(place, "name", text); baseKind = F(place, "kind", places);
        moverSide = F(mover, "SideId", text); moverId = F(mover, "Id", whole); moverPosition = F(mover, "Position", pointType); ships = F(force, "Ships", List(hull)); route = F(mover, "Route"); convoy = F(force, "Convoy"); hullUnit = F(hull, "UnitIni", text); portId = F(force, "PortId", text);
        tasks = F(memory, "Tasks", List(task)); taskMover = F(task, "MoverId", whole); taskSince = F(task, "Since", date); patrolPoints = F(patrolType, "Points", List(pointType));
        network = P(lanes, "Network", net); segments = F(net, "Segments", List(segment)); segmentId = F(segment, "Id", text); segmentSide = F(segment, "SideId", text); segmentMid = F(segment, "Mid", pointType); atSea = P(force, "AtSea", flag); cast = P(ai, "Cast", casting);
        orderId = F(orderType, "Id", whole); orderKind = F(orderType, "Kind", kind); orderStatus = F(orderType, "Status", status); orderSide = F(orderType, "SideId", text); orderTitle = F(orderType, "Title", text); orderBriefing = F(orderType, "Briefing", text); orderArea = F(orderType, "Area", pointType); orderAreaNm = F(orderType, "AreaNm", number);
        orderTarget = F(orderType, "TargetId", whole); orderTargetShips = F(orderType, "TargetShips", whole); orderRequired = F(orderType, "Required", whole); orderHoldShips = F(orderType, "HoldShips", whole); orderBase = F(orderType, "BaseId", text); orderHours = F(orderType, "DurationHours", number); orderDeadline = F(orderType, "Deadline", date);
        orderPoints = F(orderType, "RewardPoints", whole); orderRenown = F(orderType, "RewardRenown", whole); orderPenalty = F(orderType, "PenaltyRenown", whole);
        wishKind = F(wishType, "kind", text); wishBase = F(wishType, "base", text); wishRadius = F(wishType, "radiusNm", number); wishHours = F(wishType, "hours", number); wishDays = F(wishType, "days", number); pointLat = F(pointType, "Lat", number); pointLon = F(pointType, "Lon", number);

        advance = M(sim, "Advance", none, date);
        shipType = typeof(ValueTuple<,>).MakeGenericType(force, whole);
        formGroup = M(sailing, "FormTaskForce", force, typeof(IReadOnlyList<>).MakeGenericType(shipType), text);
        roleOf = M(commander, "RoleOf", commander.GetNestedType("ShipRole", Api.All) ?? D("AI.Commander+ShipRole"), state, catalog, hull); aswShip = M(commander, "AswShip", flag, catalog, hull); kindOf = M(commander, "KindOf", D("AI.Commander+GroupKind"), state, catalog, force);
        foreach (string k in new[] { "Capital", "Escort", "PatrolCraft", "Submarine" }) Enum.Parse(roleOf.ReturnType, k);
        foreach (string k in new[] { "Capital", "SurfaceAction", "Asw", "Patrol", "Submarine" }) Enum.Parse(kindOf.ReturnType, k);
        strengthOf = M(casting, "StrengthOf", number, typeof(IEnumerable<string>));
        offer = M(admiralty, "OfferOrder", orderType, orderType, text); accept = M(admiralty, "Accept", text, orderType); fits = M(admiralty, "Fits", flag, orderType); written = M(admiralty, "Written", orderType, wishType, pointType, text); progressOf = M(admiralty, "ProgressOf", text, orderType);
        where = M(battles, "Where", text, pointType); regionKey = M(D("AI.Rhythm"), "RegionKey", text, state, pointType); openWater = M(nav, "OpenWaterNear", Maybe(pointType), pointType, number, whole, typeof(Func<,>).MakeGenericType(pointType, flag)); offset = M(pointType, "Offset", pointType, pointType, number, number);
        ownerOf = M(state, "OwnerOf", text, text); positionOf = M(state, "Position", pointType, place); commands = M(career, "Commands", flag, state, mover); commandsBase = M(career, "CommandsBase", flag, state, text);
        tell = M(state, "Tell", D("State.SideMessage"), text, text, messageKind, level, Maybe(pointType), whole);
        laneName = M(D("Sim.Missions"), "LaneName", text, segment);

        offered = Enum.Parse(status, "Offered"); active = Enum.Parse(status, "Active"); completed = Enum.Parse(status, "Completed"); failed = Enum.Parse(status, "Failed");
        admiraltyKind = Enum.Parse(messageKind, "Admiralty"); notice = Enum.Parse(level, "Notice"); airBase = Enum.Parse(places, "AirBase");
        foreach (string k in new[] { "Intercept", "HuntSubmarine", "Barrier", "DefendBase" }) kinds[k] = Enum.Parse(kind, k);
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO action zones") is string refused) { Api.Log("GCO action zones not installed: " + refused); return; }
        Bind(a);
        WorldNuclear.Ready(a);
        Api.Postfix(advance, typeof(WorldZones), nameof(AfterAdvance), HarmonyId);
        on = true;
        Api.Log("GCO action zones installed: F11, Situation");
    }

    private static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();
    private static object Point(double lat, double lon) => Activator.CreateInstance(pointType, lat, lon);
    private static object Spot(ActionZones.Zone z) => Point(z.Lat, z.Lon);
    private static object Group(object state, int id) => id == 0 ? null : Each(taskForces.GetValue(state)).FirstOrDefault(t => (int)moverId.GetValue(t) == id);
    private static object Order(object state, int id) => id == 0 ? null : Each(orders.GetValue(state)).FirstOrDefault(o => (int)orderId.GetValue(o) == id);
    private static string Seed(object state) => definitionId.GetValue(definitionField.GetValue(state)) + "|" + CampaignScore.Text(WorldScore.ScoreOf(state).Since);

    internal static ActionZones Of(object state) => !Running || WorldCalm.Play(state) == null ? null : WorldScore.ScoreOf(state)?.Zones;

    // ---- For the page ---------------------------------------------------------------

    internal static int Stage(object state, ActionZones all) =>
        all.StageAt(WorldCalm.Now(state), WorldSpace.War(state) is SpaceWar w && w.Released.Count > 0, WorldNuclear.Rules(state) is NuclearRules n && n.Released.Count > 0);

    internal static string Signature(object state)
    {
        if (!(Of(state) is ActionZones all)) return "";
        return string.Join("|", all.Count, all.Strength, all.Sender, all.Growth, all.Every, all.Made, all.Ended.Count == 0 ? "" : all.Ended[0], string.Join(",", all.Zones.Select(z => z.Id + z.Way + z.Phase + z.Known + z.There + z.Order + z.Group + z.Look.Ticks)));
    }

    // How a zone the player has taken stands, in DCM's own words.
    internal static string Progress(object sim, object state, ActionZones.Zone z)
    {
        object o = Order(state, z.Order);
        if (o == null) return z.Group == 0 ? "He is on his way there. The order follows when he is at sea." : "The order follows within the hour.";
        string said = progressOf.Invoke(simAdmiralty.GetValue(sim), new[] { o }) as string;
        return (string.IsNullOrEmpty(said) ? "Under way" : said) + " | due " + MissileSite.At((DateTime)orderDeadline.GetValue(o));
    }

    internal static void Look(object state, ActionZones.Zone z)
    {
        if (!(WorldSpace.War(state) is SpaceWar w)) return;
        string place = "z:" + z.Id;
        WorldSpace.AskFor(state, new SpaceWar.Ask { Place = place, Name = "action zone " + z.Name, Lat = z.Lat, Lon = z.Lon });
        if (w.Asks.LastOrDefault(a => a.Place == place) is SpaceWar.Ask ask) WorldScore.Change(state, s => z.Look = ask.At);
    }

    internal static void Decide(object state, ActionZones.Zone z, bool take)
    {
        DateTime at = WorldCalm.Now(state);
        WorldScore.Change(state, s => { z.Phase = take ? ActionZones.Phase.Taken : ActionZones.Phase.Left; z.Since = at; z.Until = at.AddHours(ActionZones.CommandersHours); });
    }

    internal static void LetGo(object state, ActionZones.Zone z) => WorldScore.Change(state, s => s.Zones.End(z, ActionZones.Outcome.Passed, WorldCalm.Now(state)));

    // ---- Every hour of the campaign -----------------------------------------------------

    private static object ticked; private static DateTime tick;

    internal static void AfterAdvance(object __instance)
    {
        if (!Running) return;
        try
        {
            object state = simState.GetValue(__instance);
            if (!(Of(state) is ActionZones all) || all.Count == 0 && all.Zones.Count == 0) return;
            DateTime at = WorldCalm.Now(state);
            if (pending.GetValue(state) != null || ReferenceEquals(ticked, state) && at < tick && at > tick.AddHours(-1)) return;
            ticked = state; tick = at.AddHours(1);
            WorldScore.Change(state, s =>
            {
                foreach (var z in all.Zones.ToList()) Tend(__instance, state, all, z, at);
                for (int i = 0; i < ActionZones.MostZones && all.Wants(at); i++) if (!Open(__instance, state, all, at)) { all.Next = at.AddHours(12); break; }
            });
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Say(object state, string what, ActionZones.Zone z) => tell.Invoke(state, new[] { playerSide.GetValue(state), what, admiraltyKind, notice, Spot(z), (object)0 });
    private static void End(object state, ActionZones all, ActionZones.Zone z, ActionZones.Outcome how, DateTime at) { Release(state, z); Say(state, all.End(z, how, at), z); }

    private static void Tend(object sim, object state, ActionZones all, ActionZones.Zone z, DateTime at)
    {
        if (!z.Known && z.Look != default && at >= z.Look) z.Known = true;
        if (z.Phase == ActionZones.Phase.Open) { if (at >= z.Until) End(state, all, z, ActionZones.Outcome.Passed, at); return; }

        bool had = z.Group != 0;
        object group = Enemy(sim, state, all, z, at);
        // A zone he took: every contact with its enemy is put to him. One left to others is met under the usual rules.
        if (group != null && z.Phase == ActionZones.Phase.Taken) WorldScore.ScoreOf(state).Calm.Hold(z.Group, at);
        if (z.Phase == ActionZones.Phase.Left)
        {
            if (had && group == null) End(state, all, z, ActionZones.Outcome.Handled, at);
            else if (at >= z.Until) End(state, all, z, had ? ActionZones.Outcome.Passed : ActionZones.Outcome.Nothing, at);
            return;
        }
        if (z.Order != 0)
        {
            object o = Order(state, z.Order), how = o == null ? null : orderStatus.GetValue(o);
            if (Equals(how, active) || Equals(how, offered)) return;
            End(state, all, z, Equals(how, completed) ? ActionZones.Outcome.Won : Equals(how, failed) ? ActionZones.Outcome.Lost : ActionZones.Outcome.Nothing, at);
            return;
        }
        if (z.Way == ActionZones.Sink && group == null) { if (had || at >= z.Since.AddHours(GiveUpHours)) End(state, all, z, ActionZones.Outcome.Nothing, at); return; }
        Give(sim, state, all, z, group, at);
    }

    // ---- His group --------------------------------------------------------------------------

    private static double StrengthOf(object casting, object group) => (double)strengthOf.Invoke(casting, new object[] { Each(ships.GetValue(group)).Select(h => (string)hullUnit.GetValue(h)).ToList() });

    // The player's strongest group at sea, or what he would send from port: a harbour
    // full of ships is no group. For an air base and a lone boat the least of it.
    private const double YardLeast = 2, YardMost = 8;
    private static double Yardstick(object casting, object state)
    {
        string side = (string)playerSide.GetValue(state);
        var ours = Each(taskForces.GetValue(state)).Where(t => convoy.GetValue(t) == null && (string)moverSide.GetValue(t) == side && (bool)commands.Invoke(null, new[] { state, t })).ToList();
        var sailing = ours.Where(t => (bool)atSea.GetValue(t, null)).ToList();
        var all = (sailing.Count > 0 ? sailing : ours).Select(t => StrengthOf(casting, t)).ToList();
        return Math.Max(YardLeast, Math.Min(YardMost, all.Count == 0 ? 0 : all.Max()));
    }

    // GCO has no patterns to make new groups from (DCM's groupTemplates), and its
    // ships are those of 2028. So his group comes out of his own fleet: one that is
    // at sea without a task that matters, or ships that lie in one port together.
    private sealed class Muster { internal object Group; internal List<object> Ships; internal double Strength, Nm; internal int Count; }
    private const double Reach = 1200; // as far as he sends somebody to a zone
    private const int MostShips = 8;

    private static string Role(object state, object catalog, object ship) => roleOf.Invoke(null, new[] { state, catalog, ship }).ToString();

    private static Muster Choose(object sim, object state, ActionZones all, ActionZones.Zone z, double yard)
    {
        object casting = cast.GetValue(simAi.GetValue(sim), null), catalog = simCatalog.GetValue(sim), to = Spot(z);
        string enemy = CampaignScore.Other((string)playerSide.GetValue(state)), seed = Seed(state);
        double wanted = z.Foe == ActionZones.Submarine ? ActionZones.Boats(z.Power) : yard * ActionZones.Times[z.Power];
        var taken = new HashSet<int>(all.Zones.Where(x => x != z).Select(x => x.Group));
        var near = Each(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) == enemy && convoy.GetValue(t) == null && ((IList)ships.GetValue(t)).Count > 0 && !taken.Contains((int)moverId.GetValue(t)) && WorldCalm.Miles(moverPosition.GetValue(t), to) <= Reach).ToList();
        string kind = z.Foe == ActionZones.Submarine ? "Submarine" : z.Foe == ActionZones.Surface ? "SurfaceAction" : z.Foe == ActionZones.Hunters ? "Asw" : z.Foe == ActionZones.Patrol ? "Patrol" : "Capital";
        var found = new List<Muster>();
        foreach (object t in near.Where(t => (bool)atSea.GetValue(t, null) && Free(state, enemy, t) && kindOf.Invoke(null, new[] { state, catalog, t }).ToString() == kind))
            found.Add(new Muster { Group = t, Count = ((IList)ships.GetValue(t)).Count });
        foreach (var port in near.Where(t => !(bool)atSea.GetValue(t, null) && portId.GetValue(t) != null).GroupBy(t => (string)portId.GetValue(t)).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var pool = port.SelectMany(t => Each(ships.GetValue(t))).Select((h, i) => new { h, role = Role(state, catalog, h), order = ActionZones.Roll(seed, z.Id, port.Key + i) }).OrderBy(x => x.order).ToList();
            var lead = pool.Where(x => kind == "Submarine" ? x.role == "Submarine" : kind == "Patrol" ? x.role == "PatrolCraft" : kind == "Capital" ? x.role == "Capital" : x.role == "Escort" && (kind != "Asw" || (bool)aswShip.Invoke(null, new[] { catalog, x.h }))).Select(x => x.h).ToList();
            if (lead.Count == 0) continue;
            var those = new List<object>();
            if (kind == "Capital") { those.Add(lead[0]); lead = pool.Where(x => x.role == "Escort").Select(x => x.h).ToList(); }
            foreach (object h in lead)
            {
                if (those.Count >= MostShips || those.Count > 0 && Of(casting, those) >= wanted * 0.85 && (kind != "Capital" || those.Count > 2)) break;
                those.Add(h);
            }
            found.Add(new Muster { Group = port.First(), Ships = those, Count = those.Count });
        }
        foreach (var m in found) { m.Strength = z.Foe == ActionZones.Submarine ? m.Count : Of(casting, m.Ships ?? Each(ships.GetValue(m.Group)).ToList()); m.Nm = WorldCalm.Miles(moverPosition.GetValue(m.Group), to); }
        // The one nearest to what was drawn; of two alike the one that is there sooner.
        return found.Where(m => m.Strength > 0).OrderBy(m => Math.Abs(Math.Log(m.Strength / wanted)) + m.Nm / 1500).FirstOrDefault();
    }

    private static double Of(object casting, List<object> those) => (double)strengthOf.Invoke(casting, new object[] { those.Select(h => (string)hullUnit.GetValue(h)).ToList() });
    private static int Power(ActionZones.Zone z, Muster m, double yard) => z.Foe == ActionZones.Submarine ? ActionZones.PowerOfBoats(m.Count) : ActionZones.Grade(m.Strength / yard);

    private static IList Tasks(object state, string side) { object memory = ((IDictionary)aiSides.GetValue(state))[side]; return memory == null ? null : (IList)tasks.GetValue(memory); }
    // Patrols, and the way home from one, are given up for a zone; an attack or an escort is not.
    private static bool Idle(object task) => patrolType.IsInstanceOfType(task) || task.GetType().Name == "StationTask" || task.GetType().Name == "ReturnTask";
    private static bool Free(object state, string side, object group) => Tasks(state, side) is IList list && list.Cast<object>().Where(t => (int)taskMover.GetValue(t) == (int)moverId.GetValue(group)).All(Idle);

    private static object Enemy(object sim, object state, ActionZones all, ActionZones.Zone z, DateTime at)
    {
        string enemy = CampaignScore.Other((string)playerSide.GetValue(state));
        if (z.Group == 0)
        {
            double yard = Yardstick(cast.GetValue(simAi.GetValue(sim), null), state);
            if (!(Choose(sim, state, all, z, yard) is Muster m)) return null; // asked again within the hour
            object made = m.Group;
            if (m.Ships != null)
            {
                string port = (string)portId.GetValue(m.Group);
                var from = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(shipType));
                foreach (object t in Each(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) == enemy && convoy.GetValue(t) == null && !(bool)atSea.GetValue(t, null) && (string)portId.GetValue(t) == port))
                    for (int i = 0; i < ((IList)ships.GetValue(t)).Count; i++) if (m.Ships.Contains(((IList)ships.GetValue(t))[i])) from.Add(Activator.CreateInstance(shipType, t, i));
                made = formGroup.Invoke(simOrders.GetValue(sim), new object[] { from, null });
                if (made == null) return null;
            }
            z.Group = (int)moverId.GetValue(made); z.Power = Power(z, m, yard);
            Api.Log("GCO action zones: " + z.Name + ", " + z.Foe + ", " + m.Count + " ships, strength " + ActionZones.Powers[z.Power] + ", " + m.Nm.ToString("0") + " nm away " + (m.Ships == null ? "at sea" : "in port"));
        }
        object group = Group(state, z.Group);
        if (group != null) Send(state, enemy, z, group, at);
        return group;
    }

    // The zone is over: DCM's own commanders have the group again.
    private static void Release(object state, ActionZones.Zone z)
    {
        if (z.Group == 0 || !(Tasks(state, CampaignScore.Other((string)playerSide.GetValue(state))) is IList list)) return;
        if (list.Cast<object>().FirstOrDefault(t => (int)taskMover.GetValue(t) == z.Group && Ours(t, z)) is object task) list.Remove(task);
    }

    private const double BeatNm = 12;
    private static bool Ours(object task, ActionZones.Zone z) => patrolType.IsInstanceOfType(task) && patrolPoints.GetValue(task) is IList p && p.Count > 0 && WorldCalm.Miles(p[0], Spot(z)) < 1;

    // He goes up and down in the zone, by DCM's own patrol: it takes him out of port when he is
    // ready, there, and home for fuel. A station DCM's commanders would move back to their own place.
    private static void Send(object state, string enemy, ActionZones.Zone z, object group, DateTime at)
    {
        if (WorldCalm.Miles(moverPosition.GetValue(group), Spot(z)) <= ArrivedNm && (bool)atSea.GetValue(group, null)) z.There = true;
        var list = Tasks(state, enemy);
        if (list == null || !Free(state, enemy, group)) return; // his commanders have something more urgent for him
        var has = list.Cast<object>().Where(t => (int)taskMover.GetValue(t) == z.Group).ToList();
        if (has.Any(t => Ours(t, z))) return;
        foreach (object old in has) list.Remove(old);
        object patrol = Activator.CreateInstance(patrolType, true);
        taskMover.SetValue(patrol, z.Group); taskSince.SetValue(patrol, at);
        var points = (IList)patrolPoints.GetValue(patrol);
        points.Add(Spot(z)); points.Add(offset.Invoke(null, new[] { Spot(z), (object)(360 * ActionZones.Roll("beat", z.Id, z.Name)), BeatNm }));
        list.Add(patrol);
        if ((bool)atSea.GetValue(group, null)) ((IList)route.GetValue(group)).Clear(); // the old way is given up; the patrol sets its own course
    }

    // ---- The order ------------------------------------------------------------------------------

    // One of DCM's own orders for this way of going in; null = DCM has nothing of the kind there.
    private static object Draft(object sim, object state, ActionZones.Zone z, string way, object group)
    {
        string side = (string)playerSide.GetValue(state);
        object admiralty = simAdmiralty.GetValue(sim), o;
        double hours = 96;
        if (way == ActionZones.Cover || way == ActionZones.Raid)
        {
            object wish = Activator.CreateInstance(wishType, true);
            wishKind.SetValue(wish, way == ActionZones.Cover ? "coverLane" : "raid"); wishBase.SetValue(wish, z.Ref); wishRadius.SetValue(wish, 25.0); wishHours.SetValue(wish, 18.0); wishDays.SetValue(wish, 4.0);
            o = written.Invoke(admiralty, new[] { wish, Spot(z), side });
            if (o == null) return null;
            hours = way == ActionZones.Raid ? 120 : 96;
        }
        else
        {
            o = Activator.CreateInstance(orderType, true);
            bool boats = z.Foe == ActionZones.Submarine;
            orderKind.SetValue(o, kinds[way == ActionZones.Hold ? "Barrier" : way == ActionZones.Defend ? "DefendBase" : boats ? "HuntSubmarine" : "Intercept"]);
            orderArea.SetValue(o, Spot(z)); orderAreaNm.SetValue(o, 60.0); orderRequired.SetValue(o, way == ActionZones.Hold ? 24 : way == ActionZones.Defend ? 36 : 1);
            if (way == ActionZones.Sink && group != null)
            {
                int n = ((IList)ships.GetValue(group)).Count;
                orderTarget.SetValue(o, z.Group); orderTargetShips.SetValue(o, n); orderRequired.SetValue(o, (n + 1) / 2);
            }
            else if (way != ActionZones.Sink) orderHoldShips.SetValue(o, 1);
            if (way == ActionZones.Defend) orderBase.SetValue(o, z.Ref);
        }
        orderSide.SetValue(o, side);
        orderHours.SetValue(o, hours + z.Nm / 15); // and the way there
        return o;
    }

    private static void Give(object sim, object state, ActionZones all, ActionZones.Zone z, object group, DateTime at)
    {
        object o = Draft(sim, state, z, z.Way, group), admiralty = simAdmiralty.GetValue(sim);
        if (o == null) { End(state, all, z, ActionZones.Outcome.Nothing, at); return; } // the lane or the base is no more
        orderTitle.SetValue(o, ActionZones.Title(z)); orderBriefing.SetValue(o, ActionZones.Briefing(z));
        int points = ActionZones.Reward(z, z.Way);
        orderRenown.SetValue(o, points / 8); orderPenalty.SetValue(o, points / 10); // DCM doubles the first of them
        offer.Invoke(admiralty, new[] { o, playerSide.GetValue(state) });
        orderPoints.SetValue(o, points);
        if (offered.Equals(orderStatus.GetValue(o))) accept.Invoke(admiralty, new[] { o });
        z.Order = (int)orderId.GetValue(o);
    }

    // ---- New zones ------------------------------------------------------------------------------------

    private static List<ActionZones.Spot> Spots(object sim, object state, ActionZones all)
    {
        string side = (string)playerSide.GetValue(state), seed = Seed(state);
        var spots = new List<ActionZones.Spot>();
        var places = Each(bases.GetValue(definitionField.GetValue(state))).Select(b => new { b, id = (string)baseId.GetValue(b), at = positionOf.Invoke(state, new[] { b }) }).ToList();
        var groups = Each(taskForces.GetValue(state)).Where(t => (string)moverSide.GetValue(t) == side && convoy.GetValue(t) == null && (bool)commands.Invoke(null, new[] { state, t })).Select(t => moverPosition.GetValue(t)).ToList();
        // Where he is: his groups, for an air base the field.
        var from = groups.Count > 0 ? groups : places.Where(p => Equals(baseKind.GetValue(p.b), airBase) && (bool)commandsBase.Invoke(null, new object[] { state, p.id })).Select(p => p.at).ToList();
        if (from.Count == 0) return spots;
        object nav = simNav.GetValue(sim);
        object Water(object p) => nav == null ? p : openWater.Invoke(nav, new[] { p, 60.0, 30, null });
        void Add(string place, string id, string name, object at)
        {
            if (at == null) return;
            double nm = from.Min(f => WorldCalm.Miles(f, at));
            if (nm < Near || nm > Far) return;
            spots.Add(new ActionZones.Spot { Place = place, Ref = id, Name = name, Lat = (double)pointLat.GetValue(at), Lon = (double)pointLon.GetValue(at), Nm = nm });
        }
        foreach (var p in places.Where(p => !Equals(baseKind.GetValue(p.b), airBase)))
        {
            string owner = ownerOf.Invoke(state, new object[] { p.id }) as string;
            if (owner != null && from.Min(f => WorldCalm.Miles(f, p.at)) <= Far) Add(owner == side ? ActionZones.Base : ActionZones.Port, p.id, (string)baseName.GetValue(p.b), Water(p.at));
        }
        object net = simLanes.GetValue(sim) is object lanes ? network.GetValue(lanes, null) : null;
        if (net != null) foreach (object g in Each(segments.GetValue(net)).Where(g => (string)segmentSide.GetValue(g) == side)) Add(ActionZones.Lane, (string)segmentId.GetValue(g), laneName.Invoke(null, new[] { g }) as string, segmentMid.GetValue(g));
        for (int i = 0; i < 12; i++)
        {
            object at = offset.Invoke(null, new[] { from[(int)(ActionZones.Roll(seed, all.Made, "from" + i) * from.Count)], 360 * ActionZones.Roll(seed, all.Made, "way" + i), 130 + 320 * ActionZones.Roll(seed, all.Made, "far" + i) });
            at = Water(at);
            if (at != null) Add(ActionZones.Sea, null, null, at);
        }
        foreach (var s in spots) s.Region = regionKey.Invoke(null, new[] { state, Point(s.Lat, s.Lon) }) as string ?? "";
        return spots;
    }

    private static bool Open(object sim, object state, ActionZones all, DateTime at)
    {
        var spots = Spots(sim, state, all);
        object admiralty = simAdmiralty.GetValue(sim); string seed = Seed(state);
        for (int attempt = 0; attempt < 12; attempt++)
        {
            if (!(all.Choose(spots, seed, attempt) is ActionZones.Spot spot)) return false;
            spots.Remove(spot);
            var z = all.Draw(spot, seed, Stage(state, all), at, attempt);
            // Only with somebody of his who could come; what he can send is then how strong he is.
            double yard = Yardstick(cast.GetValue(simAi.GetValue(sim), null), state);
            if (!(Choose(sim, state, all, z, yard) is Muster m)) continue;
            z.Power = Power(z, m, yard);
            if (z.Stage == 0 && all.Strength == 0 && z.Power > ActionZones.MostAtFirst) continue;
            z.Report = ActionZones.ReportOf(z.Power, ActionZones.Roll(seed, z.Id, "report"));
            // DCM's own question whether his forces could do it, for each way in.
            z.Ways.RemoveAll(w => !(Draft(sim, state, z, w, null) is object o) || !(bool)fits.Invoke(admiralty, new[] { o }));
            if (z.Ways.Count == 0) continue;
            z.Way = z.Ways[0];
            string off = where.Invoke(simBattles.GetValue(sim), new[] { Spot(z) }) as string;
            z.Where = z.Place == ActionZones.Sea ? off : z.Place == ActionZones.Lane ? z.Where + ", " + off : z.Where;
            all.Add(z, at);
            Say(state, "New action zone " + z.Name + ". " + ActionZones.Story(z) + ", " + z.Where + ". Strength: " + ActionZones.Estimate(z) + ". F11, Situation: take it, leave it to others or let it go within " + ActionZones.OpenHours.ToString("0") + " hours.", z);
            return true;
        }
        return false;
    }
}
