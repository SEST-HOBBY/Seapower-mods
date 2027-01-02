using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// "Forward a week" in Global Command Operations (owner, 1 Jan 2027, on a card:
// "You set rules for fuel, contacts, HQ orders and when to wake you. Your staff
// follows them for a week, then you get one report").
//
// The run is WorldSkip's, seven days long. While it runs the player's staff
// looks round once an hour of the campaign and gives the orders that the player
// could give himself, through Dynamic Campaign Mod's own ones:
//   fuel and missiles  ReturnToPort at the level chosen, or when the way home
//                      begins to be too long; then out again, to the old task
//   contacts           DCM's own break-away, where the order says to avoid. An
//                      important battle is never the staff's: it stops the clock
//   orders of HQ       kept open for the player, or those that an idle group can
//                      reach in time are taken; an operation only where a
//                      commander below says he can carry it out
//   when to wake him   a base attacked, a ship lost, war will down by so much
// What only says that a group has nothing to do does not stop it. Only groups
// that are the player's own to command are touched. The line of what was done
// stands in DCM's report at the end. The rules are in WeekRules.cs.
//
// For GCO only, and off with "Forward a day". On a fault the run goes on
// without the staff, with one log line.
internal static class WorldWeek
{
    private const string HarmonyId = "io.github.sest-hobby.world-week", Feature = "the GCO forward a week";
    internal const double RoundHours = 1;

    private static bool on, stopped;
    internal static bool Running => on && !stopped && WorldSkip.Running;

    private static FieldInfo stateNow, playerSide, taskForces, orders, operations, definitionField, fog, defending, commandTree,
        simState, simMissions, simLogistics, simOrders, simBattles, simAdmiralty, simLanes, simCatalog, simFlagship, runSim, runStops, battlesState, logisticsCatalog,
        moverId, moverSide, moverName, moverPosition, moverRoute, moverMission, ships, portId, convoy, hullId, hullUnit, hullFuel, hullDamage, hullLoan, endurance, routePoint,
        missionKind, missionPoint, missionArea, missionShape, missionTarget, missionBase, missionSegment, missionCell,
        pointLat, pointLon, baseId, baseName, engagementContacts, engagementSide, engagementLanding, engagementFailed, contacts, identified, contactCount,
        knownMover, knownCount, knownIdentified, orderId, orderSide, orderStatus, orderKind, orderOperation, orderArea, orderAreaNm, orderSegment, orderHours, orderRequired, orderDeadline, orderTitle, orderTarget, orderHold,
        operationSide, operationStatus, operationName, operationHanded, choiceNode, choiceGreyed, choiceMark, choiceWho, nodeId;
    private static readonly Dictionary<string, FieldInfo> stopFields = new Dictionary<string, FieldInfo>();
    private static PropertyInfo runRunning;
    private static MethodInfo commands, direct, fuelLevel, ammoLevel, speedOf, resupplyPort, returnToPort, assign, cancel, hunt, patrol, coverLane, landingGroup, sortie, setCourse, repair, distance, shipSpec, baseOf, intelOf,
        avoidsByItself, breakAway, avoid, importance, importanceOf, strengthOf, strengthKnown, accept, acceptOperation, fits, plainHold, holdsArea, holdNeeded, holdingWarship, asw, subHunter, warship, phasesOf, handDownTo, handDown, choice, will, after, end;
    private static Type missionType, pointType, groupType, knownType;
    private static object offered, active, completed, pausedPhase, idleStop, ammoStop, reached, byPlayer, needsOrders, willStop, markFull;
    private static readonly string[] Protecting = { "Escort", "Cover", "CoverLane", "GuardBase", "CoverLanding" };
    private static readonly string[] Resumed = { "Patrol", "Hunt", "Search", "Escort", "Cover", "CoverLane", "GuardBase", "CoverLanding", "Follow" };

    // The run under way: only while it runs.
    private static WeakReference campaign;
    private static object sim, ours;
    private static DateTime round;
    private static double willThen; private static WeakReference willOf;
    private static HashSet<int> hulls;
    private static readonly HashSet<int> noPort = new HashSet<int>();

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, Feature, Install, Stop, onMainThread: true); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true; sim = ours = null;
        Api.LogFailure("GCO forward a week stopped; a run under way goes on without the staff", ex);
    }

    internal static void Bind(Assembly a)
    {
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] with) => WorldScore.M(t, n, returns, with);
        Type D(string n) => Api.Type(a, "DynamicCampaignMod.Core." + n);
        Type List(Type t) => typeof(List<>).MakeGenericType(t);
        Type Maybe(Type t) => typeof(Nullable<>).MakeGenericType(t);
        Type text = typeof(string), flag = typeof(bool), whole = typeof(int), number = typeof(double), date = typeof(DateTime), none = typeof(void);
        Type state = D("State.CampaignState"), simType = D("Sim.CampaignSim"), missions = D("Sim.Missions"), logistics = D("Sim.Logistics"), sailing = D("Sim.Orders"), battles = D("Sim.Battles"), admiralty = D("Sim.Admiralty"), lanes = D("Sim.Lanes"), catalog = D("Data.IUnitCatalog"),
            mover = D("State.Mover"), hull = D("State.Hull"), spec = D("Data.ShipSpec"), route = D("State.RoutePoint"), kind = D("State.MissionKind"), place = D("Data.BaseDefinition"), engagement = D("State.Engagement"), order = D("State.AdmiraltyOrder"), operation = D("State.AdmiraltyOperation"), status = D("State.OrderStatus"),
            tree = D("State.CommandTree"), node = D("State.CommandNode"), pick = D("Sim.HandDownChoice"), run = D("Sim.FastForward"), stop = D("State.FastForwardStop"), stops = D("Sim.FastForwardStops"), weight = D("Sim.BattleImportance"), facts = weight.GetNestedType("Facts", Api.All), commander = D("AI.Commander"), definition = D("Data.CampaignDefinition"),
            intel = D("State.SideIntel"), contact = D("State.Contact");
        missionType = D("State.GroupMission"); pointType = D("Geo.GeoPoint"); groupType = D("State.TaskForce"); knownType = D("Intel.KnownEnemy");

        stateNow = F(state, "Now", date); playerSide = F(state, "PlayerSideId", text); taskForces = F(state, "TaskForces", List(groupType)); orders = F(state, "AdmiraltyOrders", List(order)); operations = F(state, "Operations", List(operation)); definitionField = F(state, "Definition", definition); fog = F(definition, "fogOfWar", flag);
        defending = F(state, "Defending"); commandTree = F(state, "Command", tree);
        simState = F(simType, "State", state); simMissions = F(simType, "Missions", missions); simLogistics = F(simType, "Logistics", logistics); simOrders = F(simType, "Orders", sailing); simBattles = F(simType, "Battles", battles); simAdmiralty = F(simType, "Admiralty", admiralty); simLanes = F(simType, "Lanes", lanes); simCatalog = F(simType, "Catalog", catalog); simFlagship = F(simType, "FlagshipId", whole);
        runSim = F(run, "_sim", simType); runStops = F(run, "_stops", stops); battlesState = F(battles, "_state", state);
        runRunning = run.GetProperty("Running", Api.All) is PropertyInfo p && p.PropertyType == flag ? p : throw new MissingMemberException(run.FullName, "Running");
        moverId = F(mover, "Id", whole); moverSide = F(mover, "SideId", text); moverName = F(mover, "Name", text); moverPosition = F(mover, "Position", pointType); moverRoute = F(mover, "Route", List(route)); moverMission = F(mover, "Mission", missionType); routePoint = F(route, "Point", pointType);
        ships = F(groupType, "Ships", List(hull)); portId = F(groupType, "PortId", text); convoy = F(groupType, "Convoy"); hullId = F(hull, "Id", whole); hullUnit = F(hull, "UnitIni", text); hullFuel = F(hull, "Fuel", number); hullDamage = F(hull, "Damage", number); hullLoan = F(hull, "LoanedFor", whole); endurance = F(spec, "EnduranceNm", number);
        missionKind = F(missionType, "Kind", kind); missionPoint = F(missionType, "Point", pointType); missionArea = F(missionType, "AreaNm", number); missionShape = F(missionType, "Area", List(pointType)); missionTarget = F(missionType, "TargetId", whole); missionBase = F(missionType, "BaseId", text); missionSegment = F(missionType, "SegmentId", text); missionCell = F(missionType, "CellId", text);
        foreach (string k in Protecting.Concat(Resumed).Concat(new[] { "ReturnToPort", "Replenish", "Refuel" })) Enum.Parse(kind, k);
        pointLat = F(pointType, "Lat", number); pointLon = F(pointType, "Lon", number); baseId = F(place, "id", text); baseName = F(place, "name", text);
        engagementContacts = F(engagement, "Contacts", List(mover)); engagementSide = F(engagement, "PlayerSideId", text); engagementLanding = F(engagement, "Landing"); engagementFailed = F(engagement, "AvoidFailed", flag); contacts = F(intel, "Contacts"); identified = F(contact, "Identified", flag); contactCount = F(contact, "Count", whole);
        knownMover = F(knownType, "MoverId", whole); knownCount = F(knownType, "Count", whole); knownIdentified = F(knownType, "Identified", flag);
        orderId = F(order, "Id", whole); orderSide = F(order, "SideId", text); orderStatus = F(order, "Status", status); orderKind = F(order, "Kind", D("State.OrderKind")); orderOperation = F(order, "OperationId", whole); orderArea = F(order, "Area", pointType); orderAreaNm = F(order, "AreaNm", number); orderSegment = F(order, "SegmentId", text); orderHours = F(order, "DurationHours", number); orderRequired = F(order, "Required", whole);
        orderDeadline = F(order, "Deadline", date); orderTitle = F(order, "Title", text); orderTarget = F(order, "TargetId", whole); orderHold = F(order, "HoldShips", whole);
        operationSide = F(operation, "SideId", text); operationStatus = F(operation, "Status", status); operationName = F(operation, "Name", text); operationHanded = F(operation, "HandedTo", whole); choiceNode = F(pick, "Node", node); choiceGreyed = F(pick, "Greyed", text); choiceMark = F(pick, "Mark"); choiceWho = F(pick, "Who", text); nodeId = F(node, "Id", whole);
        foreach (string n in new[] { "BaseAttacked", "BaseThreatened", "GroupsIdleOrLow", "CommanderNeedsOrders" }) stopFields[n] = F(stops, n, flag);

        commands = M(D("Sim.Career"), "Commands", flag, state, mover); direct = M(tree, "DirectlyCommanded", flag, state, groupType);
        fuelLevel = M(logistics, "FuelLevel", number, groupType); ammoLevel = M(logistics, "AmmoLevel", number, hull); speedOf = M(logistics, "SpeedOf", number, groupType, catalog); repair = M(logistics, "HoursToRepair", number, groupType);
        resupplyPort = M(missions, "ResupplyPort", place, groupType); returnToPort = M(missions, "ReturnToPort", text, groupType, place); assign = M(missions, "Assign", text, groupType, missionType); cancel = M(missions, "Cancel", none, mover); hunt = M(missions, "Hunt", text, groupType, pointType, number, List(pointType)); patrol = M(missions, "Patrol", text, groupType, pointType, number, List(pointType)); coverLane = M(missions, "CoverLane", text, groupType, text); landingGroup = M(missions, "LandingGroup", flag, groupType);
        sortie = M(sailing, "Sortie", text, groupType, flag, flag); setCourse = M(sailing, "SetCourse", text, mover, pointType, flag, flag, flag, flag); distance = M(pointType, "DistanceNm", number, pointType, pointType); shipSpec = M(catalog, "Ship", spec, text); baseOf = M(state, "Base", place, text); intelOf = M(state, "IntelOf", intel, text);
        avoidsByItself = M(battles, "AvoidsByItself", flag, engagement); breakAway = M(battles, "BreakAwayAllowed", flag, engagement); avoid = M(battles, "Avoid", flag, engagement, flag); importance = M(weight, "Why", text, facts); importanceOf = M(weight, "Of", facts, simType, engagement, whole); strengthOf = M(commander, "StrengthOf", number, catalog, groupType); strengthKnown = M(commander, "StrengthOf", number, state, catalog, knownType);
        accept = M(admiralty, "Accept", text, order); acceptOperation = M(admiralty, "Accept", text, operation); fits = M(admiralty, "Fits", flag, order); plainHold = M(admiralty, "PlainHold", flag, order); holdsArea = M(admiralty, "HoldsArea", flag, order); holdNeeded = M(admiralty, "HoldNeeded", whole, order); holdingWarship = M(admiralty, "HoldingWarship", flag, hull); asw = M(admiralty, "Asw", flag, hull); subHunter = M(admiralty, "SubHunter", flag, hull); warship = M(lanes, "Warship", flag, groupType);
        phasesOf = M(admiralty, "PhasesOf", typeof(IEnumerable<>).MakeGenericType(order), operation); handDownTo = M(admiralty, "HandDownTo", typeof(IEnumerable<>).MakeGenericType(node), tree); handDown = M(admiralty, "HandDown", text, operation, whole); choice = M(admiralty, "Choice", pick, tree, operation, order, node);
        will = M(D("Sim.WarWill"), "Of", number, state, text); after = M(run, "After", none, run.GetNestedType("Before", Api.All)); end = M(run, "End", none, stop, text, Maybe(pointType), whole, text);

        offered = Enum.Parse(status, "Offered"); active = Enum.Parse(status, "Active"); completed = Enum.Parse(status, "Completed"); markFull = Enum.Parse(choiceMark.FieldType, "None");
        pausedPhase = Enum.Parse(stop, "AdmiraltyPhase"); idleStop = Enum.Parse(stop, "GroupIdle"); ammoStop = Enum.Parse(stop, "LowAmmo"); reached = Enum.Parse(stop, "DateReached"); byPlayer = Enum.Parse(stop, "Player"); needsOrders = Enum.Parse(stop, "CommanderNeedsOrders"); willStop = Enum.Parse(stop, "WarWillThreshold");
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO forward a week") is string refused) { Api.Log("GCO forward a week not installed: " + refused); return; }
        Bind(a);
        WorldNuclear.Ready(a);
        Api.Postfix(after, typeof(WorldWeek), nameof(AfterStep), HarmonyId);
        Api.Postfix(avoidsByItself, typeof(WorldWeek), nameof(AfterAvoidsByItself), HarmonyId);
        Api.Postfix(avoid, typeof(WorldWeek), nameof(AfterAvoid), HarmonyId);
        on = true;
        Api.Log("GCO forward a week installed: FAST-FORWARD, at the top right");
    }

    // ---- The run --------------------------------------------------------------------

    internal static WeekOrders Of(object state) => !Running ? null : WorldScore.ScoreOf(state)?.Week;

    private static IEnumerable<object> Each(object list) => list == null ? Enumerable.Empty<object>() : ((IEnumerable)list).Cast<object>();
    private static object Call(MethodInfo m, object on, params object[] with)
    {
        try { return m.Invoke(on, with); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    private static object Group(object state, int id) => Each(taskForces.GetValue(state)).FirstOrDefault(t => (int)moverId.GetValue(t) == id);
    private static double Apart(object from, object to) => (double)Call(distance, null, from, to);
    private static string Name(object group) => (string)moverName.GetValue(group);
    private static string Percent(double part) => Math.Round(part * 100).ToString(CultureInfo.InvariantCulture) + " %";

    // The player's own groups: not a convoy, not another command's, not released to a commander.
    private static List<object> Mine(object state) => Each(taskForces.GetValue(state)).Where(t => Own(state, t)).ToList();
    private static bool Own(object state, object t) => groupType.IsInstanceOfType(t) && (string)moverSide.GetValue(t) == (string)playerSide.GetValue(state) && convoy.GetValue(t) == null && ((IList)ships.GetValue(t)).Count > 0
        && (bool)Call(commands, null, state, t) && (bool)Call(direct, null, state, t);

    // What DCM's own fast-forward stops for, while a week is run.
    internal static void Stops(object state, object stops)
    {
        if (!(Of(state) is WeekOrders w)) return;
        stopFields["BaseAttacked"].SetValue(stops, w.WakeBase); stopFields["BaseThreatened"].SetValue(stops, w.WakeBase);
        stopFields["GroupsIdleOrLow"].SetValue(stops, false); stopFields["CommanderNeedsOrders"].SetValue(stops, false);
    }

    internal static void Begin(object theSim, object state, object stops, bool goOn)
    {
        if (!Running) return;
        try
        {
            sim = theSim; ours = stops; campaign = new WeakReference(state); round = (DateTime)stateNow.GetValue(state);
            hulls = Hulls(state); noPort.Clear();
            if (goOn && willOf != null && ReferenceEquals(willOf.Target, state)) return;
            willThen = Will(state); willOf = new WeakReference(state);
            WorldScore.Change(state, s => s.Week.Tally.Clear());
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool Under(object state) => Running && ours != null && campaign != null && ReferenceEquals(campaign.Target, state);
    private static double Will(object state) => (double)Call(will, null, state, playerSide.GetValue(state));
    private static HashSet<int> Hulls(object state) => new HashSet<int>(Mine(state).SelectMany(t => Each(ships.GetValue(t))).Where(h => (int)hullLoan.GetValue(h) == 0).Select(h => (int)hullId.GetValue(h)));

    // Before FastForward.End in a week of ours; false = the run goes on.
    internal static bool Ends(object why, ref string text)
    {
        if (!Running) return true;
        if (pausedPhase.Equals(why) || idleStop.Equals(why) || ammoStop.Equals(why)) return false;
        if (WorldSkip.IsOffer(why)) return true; // an offer of HQ's, which WorldSkip looks at
        try
        {
            object state = campaign?.Target;
            if (state != null && Under(state) && (reached.Equals(why) || byPlayer.Equals(why)) && Of(state) is WeekOrders w)
                text = (text + "\n" + w.Summary(WorldSkip.Waiting(state))).Trim();
        }
        catch (Exception ex) { Stop(ex); }
        sim = ours = null;
        return true;
    }

    internal static void Over() => sim = ours = null;

    // After each minute of the run.
    internal static void AfterStep(object __instance)
    {
        if (ours == null || !Running) return;
        try
        {
            if (!ReferenceEquals(runStops.GetValue(__instance), ours) || !(bool)runRunning.GetValue(__instance, null)) return;
            object state = simState.GetValue(sim);
            DateTime now = (DateTime)stateNow.GetValue(state);
            if (now < round) return;
            round = now.AddHours(RoundHours);
            WorldScore.Change(state, s => Round(state, s.Week, now));
            Wake(__instance, state, Of(state));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Wake(object run, object state, WeekOrders w)
    {
        if (w == null) return;
        var was = hulls; hulls = Hulls(state);
        if (w.WakeShip)
        {
            var afloat = new HashSet<int>(Each(taskForces.GetValue(state)).SelectMany(t => Each(ships.GetValue(t))).Select(h => (int)hullId.GetValue(h)));
            int lost = was.Count(h => !afloat.Contains(h));
            if (lost > 0) { Call(end, run, needsOrders, lost == 1 ? "You have lost a ship. The battle report says how." : "You have lost " + lost + " ships. The battle reports say how.", null, 0, null); return; }
        }
        double now = Will(state);
        if (!w.Fell(willThen, now)) return;
        string text = "Our war will is down by " + Math.Round(willThen - now).ToString(CultureInfo.InvariantCulture) + ", to " + Math.Round(now).ToString(CultureInfo.InvariantCulture) + ".";
        willThen = now; // the next one counts from here
        Call(end, run, willStop, text, null, 0, null);
    }

    private static void Round(object state, WeekOrders w, DateTime now)
    {
        var mine = Mine(state);
        Jobs(state, w);
        Port(state, w, mine, now);
        if (w.Offers == 1) Take(state, w, mine, now);
    }

    // ---- Fuel and missiles --------------------------------------------------------------

    private static double Ammo(object group) { object l = simLogistics.GetValue(sim); return Each(ships.GetValue(group)).Min(h => (double)Call(ammoLevel, l, h)); }
    private static double Fuel(object group) => (double)Call(fuelLevel, null, group);
    private static object Spec(object hull) => Call(shipSpec, simCatalog.GetValue(sim), hullUnit.GetValue(hull));
    // Miles left in the thirstiest ship; no end for nuclear ones.
    private static double Range(object group) => Each(ships.GetValue(group)).Min(h => (double)endurance.GetValue(Spec(h)) is double far && far > 0 && !double.IsInfinity(far) ? far * (double)hullFuel.GetValue(h) : double.PositiveInfinity);
    private static string Kind(object group) => moverMission.GetValue(group) is object m ? missionKind.GetValue(m).ToString() : null;

    private static void Port(object state, WeekOrders w, List<object> mine, DateTime now)
    {
        object missions = simMissions.GetValue(sim), logistics = simLogistics.GetValue(sim);
        foreach (var gone in w.Gone.ToList())
        {
            object t = mine.FirstOrDefault(x => (int)moverId.GetValue(x) == gone.Group);
            bool atSea = t != null && portId.GetValue(t) == null;
            // Lost, given to another, or sent elsewhere by the player.
            if (t == null || atSea && (gone.InPort || Kind(t) != "ReturnToPort")) { w.Gone.Remove(gone); continue; }
            if (atSea) continue;
            if (!gone.InPort) { gone.InPort = true; gone.Since = now; }
            double hours = (now - gone.Since).TotalHours;
            if (!WeekOrders.Ready(Fuel(t), Ammo(t), hours) || hours < WeekOrders.MostInPort && (double)Call(repair, logistics, t) > 0) continue;
            if (Call(sortie, simOrders.GetValue(sim), t, false, false) != null) continue; // a storm, a refit: asked again in an hour
            w.Gone.Remove(gone); w.Served[gone.Group] = now; w.Count("back");
            WorldScore.Say(state, "Staff: " + Name(t) + (Resume(state, t, gone) ? " has refuelled and rearmed, and returns to its task." : " has refuelled and rearmed, and returns to where it was."));
        }
        if (w.Level == 0) return;
        foreach (object t in mine)
        {
            int id = (int)moverId.GetValue(t); string kind = Kind(t);
            if (portId.GetValue(t) != null || w.Of(id) != null || kind == "ReturnToPort" || kind == "Replenish" || kind == "Refuel" || (bool)Call(landingGroup, missions, t)) continue;
            double fuel = Fuel(t), ammo = Ammo(t), range = Range(t);
            object port = null; double way = 0;
            if (range < 6000) { port = Call(resupplyPort, missions, t); if (port != null) way = Apart(moverPosition.GetValue(t), WorldSkip.PositionOf(state, port)); }
            if (!w.GoHome(id, fuel, ammo, range, way, now)) { noPort.Remove(id); continue; }
            port = port ?? Call(resupplyPort, missions, t);
            var gone = Task(t); gone.Since = now;
            string why = port == null ? "no port" : (string)Call(returnToPort, missions, t, port);
            if (why != null)
            {
                if (noPort.Add(id)) { w.Count("noport"); WorldScore.Say(state, "Staff: " + Name(t) + " is low on fuel or missiles, but no port of ours can take it."); }
                continue;
            }
            w.Gone.Add(gone); w.Count("sent");
            WorldScore.Say(state, "Staff: " + Name(t) + " goes to " + baseName.GetValue(port) + " to refuel and rearm (fuel " + Percent(fuel) + ", missiles " + Percent(ammo) + ").");
        }
    }

    // What the group was doing. Without a mission: where its course led, or where it lay.
    private static WeekOrders.Away Task(object t)
    {
        object at = moverPosition.GetValue(t), m = moverMission.GetValue(t); var way = (IList)moverRoute.GetValue(t);
        if (m == null && way.Count > 0) at = routePoint.GetValue(way[way.Count - 1]);
        var gone = new WeekOrders.Away { Group = (int)moverId.GetValue(t), Lat = (double)pointLat.GetValue(at), Lon = (double)pointLon.GetValue(at) };
        if (m == null || !Resumed.Contains(missionKind.GetValue(m).ToString())) return gone;
        object point = missionPoint.GetValue(m);
        gone.Kind = missionKind.GetValue(m).ToString(); gone.Base = (string)missionBase.GetValue(m); gone.Segment = (string)missionSegment.GetValue(m); gone.Cell = (string)missionCell.GetValue(m);
        gone.TaskLat = (double)pointLat.GetValue(point); gone.TaskLon = (double)pointLon.GetValue(point); gone.Area = (double)missionArea.GetValue(m); gone.Target = (int)missionTarget.GetValue(m);
        foreach (object p in Each(missionShape.GetValue(m))) { gone.Shape.Add((double)pointLat.GetValue(p)); gone.Shape.Add((double)pointLon.GetValue(p)); }
        return gone;
    }

    private static object Point(double lat, double lon) => Activator.CreateInstance(pointType, lat, lon);

    // True = the old task again; else it goes back to where it was.
    private static bool Resume(object state, object t, WeekOrders.Away gone)
    {
        if (gone.Kind != null)
        {
            object m = Activator.CreateInstance(missionType, true);
            missionKind.SetValue(m, Enum.Parse(missionKind.FieldType, gone.Kind)); missionPoint.SetValue(m, Point(gone.TaskLat, gone.TaskLon)); missionArea.SetValue(m, gone.Area); missionTarget.SetValue(m, gone.Target);
            missionBase.SetValue(m, gone.Base); missionSegment.SetValue(m, gone.Segment); missionCell.SetValue(m, gone.Cell);
            if (gone.Shape.Count > 0)
            {
                var shape = (IList)Activator.CreateInstance(missionShape.FieldType);
                for (int i = 0; i + 1 < gone.Shape.Count; i += 2) shape.Add(Point(gone.Shape[i], gone.Shape[i + 1]));
                missionShape.SetValue(m, shape);
            }
            if (Call(assign, simMissions.GetValue(sim), t, m) == null) return true;
        }
        Course(t, gone.Lat, gone.Lon);
        return false;
    }

    private static void Course(object t, double lat, double lon)
    {
        Call(cancel, simMissions.GetValue(sim), t);
        Call(setCourse, simOrders.GetValue(sim), t, Point(lat, lon), false, false, false, false);
    }

    // ---- Contacts -------------------------------------------------------------------------

    internal static void AfterAvoidsByItself(object __instance, object __0, ref bool __result)
    {
        if (__result || ours == null || !Running) return;
        try
        {
            object state = battlesState.GetValue(__instance);
            if (!Under(state) || !(Of(state) is WeekOrders w)) return;
            if ((bool)engagementFailed.GetValue(__0) || engagementLanding.GetValue(__0) != null || !(bool)Call(breakAway, null, __0)) return;
            string side = (string)engagementSide.GetValue(__0);
            var all = Each(engagementContacts.GetValue(__0)).ToList();
            var us = all.Where(m => (string)moverSide.GetValue(m) == side).ToList();
            if (us.Count == 0 || !us.All(m => Own(state, m))) return;
            // An important battle is the player's.
            if (Call(importance, null, Call(importanceOf, null, sim, __0, simFlagship.GetValue(sim))) != null) return;
            var him = all.Where(m => (string)moverSide.GetValue(m) != side).ToList();
            bool protects = us.Any(t => Protects(state, t)) || him.Any(m => Target(state, side, (int)moverId.GetValue(m)));
            object catalog = simCatalog.GetValue(sim);
            __result = w.Avoids(protects, us.Sum(t => (double)Call(strengthOf, null, catalog, t)), him.Where(m => groupType.IsInstanceOfType(m)).Sum(m => Seen(state, side, catalog, m)));
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterAvoid(object __instance, bool __1, bool __result)
    {
        if (!__result || !__1 || ours == null || !Running) return;
        try { object state = battlesState.GetValue(__instance); if (Under(state)) WorldScore.Change(state, s => s.Week.Count("avoided")); }
        catch (Exception ex) { Stop(ex); }
    }

    private static IEnumerable<object> Active(object state, string side) => Each(orders.GetValue(state)).Where(o => (string)orderSide.GetValue(o) == side && active.Equals(orderStatus.GetValue(o)));
    private static bool Target(object state, string side, int mover) => Active(state, side).Any(o => (int)orderTarget.GetValue(o) == mover);
    private static bool Protects(object state, object t) => Kind(t) is string kind && Protecting.Contains(kind)
        || Active(state, (string)playerSide.GetValue(state)).Any(o => (bool)Call(holdsArea, null, o) && Apart(moverPosition.GetValue(t), orderArea.GetValue(o)) <= (double)orderAreaNm.GetValue(o));

    // As our side knows him: an unidentified group is so many ships of a usual kind.
    private static double Seen(object state, string side, object catalog, object him)
    {
        int id = (int)moverId.GetValue(him); object known = Activator.CreateInstance(knownType, true);
        var all = (IDictionary)contacts.GetValue(Call(intelOf, state, side));
        object contact = all.Contains(id) ? all[id] : null; int count = contact == null ? 0 : (int)contactCount.GetValue(contact);
        bool sure = !(bool)fog.GetValue(definitionField.GetValue(state)) || contact != null && (bool)identified.GetValue(contact);
        knownMover.SetValue(known, id); knownCount.SetValue(known, count > 0 ? count : ((IList)ships.GetValue(him)).Count); knownIdentified.SetValue(known, sure);
        return (double)Call(strengthKnown, null, state, catalog, known);
    }

    // ---- Orders of HQ -----------------------------------------------------------------------

    private static void Jobs(object state, WeekOrders w)
    {
        foreach (var job in w.Jobs.ToList())
        {
            object o = Each(orders.GetValue(state)).FirstOrDefault(x => (int)orderId.GetValue(x) == job.Order), t = Group(state, job.Group);
            if (o != null && active.Equals(orderStatus.GetValue(o))) { if (t == null) w.Jobs.Remove(job); continue; }
            w.Jobs.Remove(job);
            w.Count(o != null && completed.Equals(orderStatus.GetValue(o)) ? "done" : "failed");
            if (t == null || !Own(state, t)) continue;
            if (w.Of(job.Group) is WeekOrders.Away gone) { gone.Kind = null; gone.Lat = job.Lat; gone.Lon = job.Lon; continue; } // in port: then back to where it was
            string kind = Kind(t);
            if (portId.GetValue(t) != null || kind != null && kind != "Hunt" && kind != "Patrol" && kind != "CoverLane") continue; // the player has other plans for it
            object port = job.Port == null ? null : Call(baseOf, state, job.Port);
            if (port == null || Call(returnToPort, simMissions.GetValue(sim), t, port) != null) Course(t, job.Lat, job.Lon);
        }
    }

    private static void Take(object state, WeekOrders w, List<object> mine, DateTime now)
    {
        string side = (string)playerSide.GetValue(state); object admiralty = simAdmiralty.GetValue(sim);
        int room = WeekOrders.JobsAtOnce - w.Jobs.Count - Each(operations.GetValue(state)).Count(o => (string)operationSide.GetValue(o) == side && active.Equals(operationStatus.GetValue(o)));
        if (room <= 0) return;
        var free = mine.Where(t => Free(state, w, t)).ToList();
        foreach (object o in Each(orders.GetValue(state)).Where(o => (string)orderSide.GetValue(o) == side && offered.Equals(orderStatus.GetValue(o)) && (int)orderOperation.GetValue(o) == 0).ToList())
        {
            if (room <= 0) return;
            string kind = orderKind.GetValue(o).ToString(); bool sub = kind == "HuntSubmarine", lane = kind == "CoverLane";
            if (!sub && !lane && !(bool)Call(plainHold, null, o) || !(bool)Call(fits, admiralty, o)) continue;
            object t = free.Where(x => Can(admiralty, x, o, sub, lane) && InTime(x, o)).OrderBy(x => Apart(moverPosition.GetValue(x), orderArea.GetValue(o))).FirstOrDefault();
            if (t == null || !Give(state, w, t, o, sub, lane, admiralty)) continue;
            free.Remove(t); room--;
        }
        object tree = commandTree.GetValue(state);
        foreach (object op in Each(operations.GetValue(state)).Where(o => (string)operationSide.GetValue(o) == side && offered.Equals(operationStatus.GetValue(o))).ToList())
        {
            if (room <= 0) return;
            object phase = Each(Call(phasesOf, admiralty, op)).FirstOrDefault(); if (phase == null) continue;
            // Who below can carry out its first phase, counted as if it began now.
            object deadline = orderDeadline.GetValue(phase), pick = null;
            try
            {
                orderDeadline.SetValue(phase, now.AddHours((double)orderHours.GetValue(phase)));
                pick = Each(Call(handDownTo, admiralty, tree)).Select(n => Call(choice, admiralty, tree, op, phase, n)).FirstOrDefault(c => choiceGreyed.GetValue(c) == null && markFull.Equals(choiceMark.GetValue(c)));
            }
            finally { orderDeadline.SetValue(phase, deadline); }
            if (pick == null || Call(acceptOperation, admiralty, op) != null || !active.Equals(operationStatus.GetValue(op))) continue;
            string why = (string)Call(handDown, admiralty, op, nodeId.GetValue(choiceNode.GetValue(pick)));
            w.Count("operations"); room--;
            WorldScore.Say(state, "Staff: took Operation " + operationName.GetValue(op) + (why == null ? " and gave it to " + choiceWho.GetValue(pick) + "." : ". It waits for your orders: " + why));
        }
    }

    // Nothing to do, sound and fuelled, and not the player's flagship.
    private static bool Free(object state, WeekOrders w, object t)
    {
        int id = (int)moverId.GetValue(t);
        return !w.Busy(id) && moverMission.GetValue(t) == null && ((IList)moverRoute.GetValue(t)).Count == 0 && id != (int)simFlagship.GetValue(sim) && !((IDictionary)defending.GetValue(state)).Contains(id)
            && !(bool)Call(landingGroup, simMissions.GetValue(sim), t) && Each(ships.GetValue(t)).All(h => (double)hullDamage.GetValue(h) <= 0.1) && Fuel(t) >= Math.Max(0.7, WeekOrders.Levels[w.Level]) && Ammo(t) >= 0.6;
    }

    private static bool Can(object admiralty, object t, object o, bool sub, bool lane)
    {
        if (lane) return (bool)Call(warship, simLanes.GetValue(sim), t);
        var all = Each(ships.GetValue(t)).ToList();
        if (sub) return all.Any(h => (bool)Call(subHunter, admiralty, h));
        bool route = orderKind.GetValue(o).ToString() == "ClearRoute";
        return ((int)orderHold.GetValue(o) > 0 ? all.Count : all.Count(h => (bool)Call(holdingWarship, admiralty, h) && (!route || (bool)Call(asw, admiralty, h)))) >= (int)Call(holdNeeded, null, o);
    }

    private static bool InTime(object t, object o)
    {
        double way = Apart(moverPosition.GetValue(t), orderArea.GetValue(o)) * 1.3, knots = (double)Call(speedOf, null, t, simCatalog.GetValue(sim)) * 3; // DCM sails groups at three times their speed
        return knots > 0 && way / knots + (int)orderRequired.GetValue(o) < (double)orderHours.GetValue(o) * 0.9 && way * 2 < Range(t);
    }

    private static bool Give(object state, WeekOrders w, object t, object o, bool sub, bool lane, object admiralty)
    {
        object missions = simMissions.GetValue(sim), at = moverPosition.GetValue(t), area = orderArea.GetValue(o); string port = (string)portId.GetValue(t);
        if (port != null && Call(sortie, simOrders.GetValue(sim), t, false, false) != null) return false;
        double reach = (double)orderAreaNm.GetValue(o);
        string why = lane ? (string)Call(coverLane, missions, t, orderSegment.GetValue(o)) : (string)Call(sub ? hunt : patrol, missions, t, area, reach >= 60 ? 40.0 : 20.0, null);
        if (why == null) why = (string)Call(accept, admiralty, o);
        if (why != null)
        {
            object back = port == null ? null : Call(baseOf, state, port);
            Call(cancel, missions, t);
            if (back != null) Call(returnToPort, missions, t, back);
            return false;
        }
        w.Jobs.Add(new WeekOrders.Job { Order = (int)orderId.GetValue(o), Group = (int)moverId.GetValue(t), Port = port, Lat = (double)pointLat.GetValue(at), Lon = (double)pointLon.GetValue(at) });
        w.Count("taken");
        WorldScore.Say(state, "Staff: took \"" + orderTitle.GetValue(o) + "\" and sent " + Name(t) + ".");
        return true;
    }
}
