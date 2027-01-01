using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Smaller Global Command Operations battles with an aim (BattleShape in
// CalmRules.cs; owner, 1 Jan 2027: "The individual game where you are loaded in
// needs to be more efficient ... very detailed engineered scenarios that are
// loaded in or dynamically created").
//
// Dynamic Campaign Mod draws in aircraft from 250 to 300 nm and ships from 100
// to 200 nm, and every airfield in reach launches more. With "Compact" on, in
// GCO only:
//   Battles.InReach           those in contact, called in or bound to them stay;
//                             then the nearest, up to BattleShape.MostASide a side.
//   Battles.FieldsInReach     the fields the battle is about, and one more a side.
//   Battles.AddEnemyTaskForce the enemy's place is moved towards the one the
//                             shape has for him, as far as he makes in an hour.
//   Battles.Plan              one aim (BattleObjective), where DCM has none.
//   ContactBriefing.Of        the aim in the order's MISSION part.
// Whoever is left out stays on the map and carries on. The units keep their
// tags, so DCM brings the results home as always. If no shape fits, the battle
// is DCM's own with fewer joining it.
internal static class WorldBattleSize
{
    private const string HarmonyId = "io.github.sest-hobby.world-battle-size", Core = "DynamicCampaignMod.Core.", Feature = "the GCO battle shapes";
    private static bool on, stopped;
    internal static bool Running => on && !stopped;

    private static FieldInfo battlesOf, battlesState, battlesNav, simState, engagementSide, engagementEnemy, engagementPoint, contacts, ticked, landing, insertion, ranges, closeMin, moverId, moverSide, moverPosition, ships, convoy, airframes, carrierHull, hullId, hullUnit,
        planEngagement, planUnits, objectives, unitTag, unitForce, unitFlight, unitSide, unitPosition, unitHeading, unitIndex, placementPosition, missionBase, baseId, baseName, lat, lon, key, objectiveText, objectiveScore, objectiveTags, failTags, sections, stateDefinition, fogOfWar, intelContacts, identified, catalogField;
    private static MethodInfo inReach, fields, addEnemy, plan, briefing, holders, missionOf, ownerOf, positionOf, openWater, isCarrier, shipSpec, isSubmarine, baseOf, intelOf, speedOf;
    private static ConstructorInfo place;
    private static Type forceType, flightType, objectiveType;
    private static object strikeBase;
    private static FieldInfo missionKind;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, Feature, Install, Stop); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO battle shapes stopped; Dynamic Campaign Mod makes its battles as it ships", ex);
    }

    internal static void Bind(Assembly a)
    {
        Type D(string n) => Api.Type(a, Core + n);
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] parameters) => WorldScore.M(t, n, returns, parameters);
        Type List(Type t) => typeof(List<>).MakeGenericType(t);
        Type text = typeof(string), flag = typeof(bool), whole = typeof(int), number = typeof(double), none = typeof(void);
        Type state = D("State.CampaignState"), sim = D("Sim.CampaignSim"), battles = D("Sim.Battles"), engagement = D("State.Engagement"), mover = D("State.Mover"), hull = D("State.Hull"), battlePlan = D("State.BattlePlan"), unit = D("State.BattleUnit"),
            deployment = D("State.Deployment"), placement = D("State.Placement"), point = D("Geo.GeoPoint"), nav = D("Geo.NavGrid"), site = D("Data.BaseDefinition"), catalog = D("Data.IUnitCatalog"), ship = D("Data.ShipSpec"), task = D("AI.AirMissionTask"),
            brief = D("Sim.Briefing"), definition = D("Data.CampaignDefinition"), intel = D("State.SideIntel"), contact = D("State.Contact"), range = WorldScore.F(engagement, "Ranges").FieldType;
        forceType = D("State.TaskForce"); flightType = D("State.Flight"); objectiveType = D("State.BattleObjective");

        battlesState = F(battles, "_state", state); battlesNav = F(battles, "_nav", nav); catalogField = F(battles, "_catalog", catalog); simState = F(sim, "State", state); battlesOf = F(sim, "Battles", battles); stateDefinition = F(state, "Definition", definition); fogOfWar = F(definition, "fogOfWar", flag);
        engagementSide = F(engagement, "PlayerSideId", text); engagementEnemy = F(engagement, "EnemySideId", text); engagementPoint = F(engagement, "Point", point); contacts = F(engagement, "Contacts", List(mover)); ticked = F(engagement, "Ticked", typeof(HashSet<int>));
        landing = F(engagement, "Landing"); insertion = F(engagement, "Insertion"); ranges = F(engagement, "Ranges"); closeMin = F(range, "CloseMinNm", number);
        moverId = F(mover, "Id", whole); moverSide = F(mover, "SideId", text); moverPosition = F(mover, "Position", point); ships = F(forceType, "Ships", List(hull)); convoy = F(forceType, "Convoy"); airframes = F(flightType, "Airframes"); carrierHull = F(flightType, "CarrierHullId", whole);
        hullId = F(hull, "Id", whole); hullUnit = F(hull, "UnitIni", text);
        planEngagement = F(battlePlan, "Engagement", engagement); planUnits = F(battlePlan, "Units", List(unit)); objectives = F(battlePlan, "Objectives", List(objectiveType));
        unitTag = F(unit, "Tag", text); unitForce = F(unit, "TaskForce", forceType); unitFlight = F(unit, "Flight", flightType); unitSide = F(unit, "SideId", text); unitPosition = F(unit, "Position", point); unitHeading = F(unit, "HeadingDeg", number); unitIndex = F(unit, "ShipIndex", whole);
        placementPosition = F(placement, "Position", point); baseId = F(site, "id", text); baseName = F(site, "name", text); lat = F(point, "Lat", number); lon = F(point, "Lon", number);
        place = point.GetConstructor(new[] { number, number }) ?? throw new MissingMethodException(point.FullName, ".ctor");
        key = F(objectiveType, "Key", text); objectiveText = F(objectiveType, "Text", text); objectiveScore = F(objectiveType, "Score", whole); objectiveTags = F(objectiveType, "UnitTags", typeof(List<string>)); failTags = F(objectiveType, "FailTags", typeof(List<string>));
        sections = F(brief, "Sections", typeof(List<ValueTuple<string, List<string>>>));
        intelContacts = F(intel, "Contacts", typeof(SortedDictionary<,>).MakeGenericType(whole, contact)); identified = F(contact, "Identified", flag);
        missionKind = F(task, "Mission"); missionBase = F(task, "BaseId", text); strikeBase = Enum.Parse(missionKind.FieldType, "StrikeBase");

        inReach = M(battles, "InReach", List(mover), engagement, text, flag); fields = M(battles, "FieldsInReach", List(site), engagement, typeof(ICollection<string>)); holders = M(battles, "RaidHolders", typeof(HashSet<int>), engagement); missionOf = M(battles, "AiMissionOf", task, mover);
        addEnemy = M(battles, "AddEnemyTaskForce", none, battlePlan, forceType, placement, typeof(Func<string>)); plan = M(battles, "Plan", battlePlan, engagement, deployment, flag, flag); briefing = M(D("Sim.ContactBriefing"), "Of", brief, sim, engagement, deployment);
        ownerOf = M(state, "OwnerOf", text, text); positionOf = M(state, "Position", point, site); baseOf = M(state, "Base", site, text); intelOf = M(state, "IntelOf", intel, text); openWater = M(nav, "IsOpenWater", flag, point, whole);
        shipSpec = M(catalog, "Ship", ship, text); isSubmarine = M(catalog, "IsSubmarine", flag, text); speedOf = M(catalog, "ShipSpeedKnots", number, text); isCarrier = M(D("Sim.CarrierAir"), "IsCarrier", flag, catalog, ship, hull);
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO battle shapes") is string refused)
        {
            Api.Log("GCO battle shapes not installed: " + refused);
            return;
        }
        Bind(a);
        WorldNuclear.Ready(a);
        Type me = typeof(WorldBattleSize);
        Api.Postfix(inReach, me, nameof(AfterInReach), HarmonyId);
        Api.Postfix(fields, me, nameof(AfterFields), HarmonyId);
        Api.Hooks(addEnemy, me, nameof(BeforeEnemy), null, HarmonyId);
        Api.Postfix(plan, me, nameof(AfterPlan), HarmonyId);
        Api.Postfix(briefing, me, nameof(AfterBriefing), HarmonyId);
        on = true;
        Api.Log("GCO battle shapes installed: " + BattleShape.MostASide + " a side join where a campaign has them on");
    }

    private static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();
    private static bool Compact(object state) => Running && WorldCalm.Play(state)?.Compact == true;
    private static bool Set(FieldInfo f, object on) => f.GetValue(on) != null;
    private static bool Force(object m) => forceType.IsInstanceOfType(m);
    private static double Miles(object a, object b) => WorldScore.Miles((double)lat.GetValue(a), (double)lon.GetValue(a), (double)lat.GetValue(b), (double)lon.GetValue(b));

    // ---- Who joins ------------------------------------------------------------

    // Postfix on InReach(engagement, side, ignoreTicks), which every part of DCM asks: the
    // contact window, the plan and the quick count all see the same forces.
    internal static void AfterInReach(object __instance, object __0, string __1, bool __2, object __result)
    {
        if (!Running || __0 == null || !(__result is IList list) || list.Count < 2) return;
        try
        {
            object state = battlesState.GetValue(__instance);
            if (!Compact(state) || Set(insertion, __0) || Set(landing, __0)) return;
            object catalog = catalogField.GetValue(__instance);
            var must = new HashSet<int>(Each(contacts.GetValue(__0)).Select(Id));
            must.UnionWith((HashSet<int>)ticked.GetValue(__0));
            if (__1 == (string)engagementEnemy.GetValue(__0)) must.UnionWith((HashSet<int>)holders.Invoke(__instance, new[] { __0 }));
            var homes = new Dictionary<int, int>();
            foreach (object f in Each(list).Where(Force)) foreach (object h in Each(ships.GetValue(f))) homes[(int)hullId.GetValue(h)] = Id(f);
            var all = Each(list).Select(m => Force(m)
                ? new BattleShape.Joiner { Id = Id(m), Must = must.Contains(Id(m)), Count = ((IList)ships.GetValue(m)).Count, Carrier = Each(ships.GetValue(m)).Any(h => Carrier(catalog, h)) }
                : new BattleShape.Joiner { Id = Id(m), Must = must.Contains(Id(m)), Count = flightType.IsInstanceOfType(m) ? ((IList)airframes.GetValue(m)).Count : 0, Home = flightType.IsInstanceOfType(m) && homes.TryGetValue((int)carrierHull.GetValue(m), out int home) ? home : 0 }).ToList();
            var stay = BattleShape.Joins(all);
            for (int i = list.Count - 1; i >= 0; i--) if (!stay.Contains(Id(list[i]))) list.RemoveAt(i);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static int Id(object mover) => (int)moverId.GetValue(mover);

    private static bool Carrier(object catalog, object hull)
    {
        object spec = shipSpec.Invoke(catalog, new[] { hullUnit.GetValue(hull) });
        return spec != null && (bool)isCarrier.Invoke(null, new[] { catalog, spec, hull });
    }

    // Postfix on FieldsInReach(engagement, sources): sources are the fields the battle cannot do without.
    internal static void AfterFields(object __instance, object __0, ICollection<string> __1, object __result)
    {
        if (!Running || __0 == null || !(__result is IList list) || list.Count < 2) return;
        try
        {
            object state = battlesState.GetValue(__instance);
            if (!Compact(state) || Set(insertion, __0) || Set(landing, __0)) return;
            object at = engagementPoint.GetValue(__0);
            var stay = new HashSet<object>(Each(list).Where(b => __1 != null && __1.Contains(baseId.GetValue(b) as string)));
            foreach (var side in Each(list).GroupBy(b => ownerOf.Invoke(state, new[] { baseId.GetValue(b) }) as string ?? ""))
                if (!side.Any(stay.Contains)) stay.Add(side.OrderBy(b => Miles(at, positionOf.Invoke(state, new[] { b }))).First());
            for (int i = list.Count - 1; i >= 0; i--) if (!stay.Contains(list[i])) list.RemoveAt(i);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- The shape ----------------------------------------------------------------

    private sealed class Shaped
    {
        internal BattleShape.Kind Kind;
        internal string Place;
        internal bool Known;
        internal List<object> Enemies;
    }

    private static Shaped Shape(object battles, object state, object engagement)
    {
        string player = engagementSide.GetValue(engagement) as string;
        object catalog = catalogField.GetValue(battles);
        var all = Each(contacts.GetValue(engagement)).ToList();
        var ours = all.Where(m => (string)moverSide.GetValue(m) == player).ToList();
        var theirs = all.Where(m => (string)moverSide.GetValue(m) != player).ToList();
        int subs = theirs.Where(Force).Sum(f => Each(ships.GetValue(f)).Count(h => Boat(catalog, h))), surface = theirs.Where(Force).Sum(f => ((IList)ships.GetValue(f)).Count) - subs;
        string target = theirs.Where(flightType.IsInstanceOfType).Select(f => missionOf.Invoke(battles, new[] { f })).Where(t => t != null && missionKind.GetValue(t).Equals(strikeBase)).Select(t => missionBase.GetValue(t) as string).FirstOrDefault(b => b != null);
        var kind = BattleShape.Of(Set(landing, engagement) || Set(insertion, engagement), ours.Any(m => Force(m) && Set(convoy, m)), ours.Count(Force), surface, subs, target != null);
        var enemies = theirs.Where(m => kind == BattleShape.Kind.BaseRaid ? flightType.IsInstanceOfType(m) : Force(m) && (kind != BattleShape.Kind.Surface || Each(ships.GetValue(m)).Any(h => !Boat(catalog, h)))).ToList();
        object site = target == null ? null : baseOf.Invoke(state, new object[] { target });
        return new Shaped { Kind = kind, Place = site == null ? null : baseName.GetValue(site) as string, Enemies = enemies, Known = enemies.All(m => Known(state, player, m)) };
    }

    private static bool Boat(object catalog, object hull) => (bool)isSubmarine.Invoke(catalog, new[] { hullUnit.GetValue(hull) });

    private static bool Known(object state, string side, object mover)
    {
        if (!(bool)fogOfWar.GetValue(stateDefinition.GetValue(state))) return true;
        var all = (IDictionary)intelContacts.GetValue(intelOf.Invoke(state, new object[] { side }));
        return all.Contains(Id(mover)) && (bool)identified.GetValue(all[Id(mover)]);
    }

    // Prefix on AddEnemyTaskForce(plan, group, placement, tag), before DCM draws up his ships
    // and plots his course. Our own units are in the plan by then.
    internal static void BeforeEnemy(object __instance, object __0, object __1, object __2)
    {
        if (!Running || __1 == null || __2 == null) return;
        try
        {
            object engagement = planEngagement.GetValue(__0), state = battlesState.GetValue(__instance), nav = battlesNav.GetValue(__instance), catalog = catalogField.GetValue(__instance);
            string player = engagementSide.GetValue(engagement) as string;
            if (nav == null || !Compact(state) || (string)moverSide.GetValue(__1) != (string)engagementEnemy.GetValue(engagement) || !Each(contacts.GetValue(engagement)).Contains(__1)) return;
            var shape = Shape(__instance, state, engagement);
            if (shape.Kind == BattleShape.Kind.None || shape.Kind == BattleShape.Kind.BaseRaid) return;
            var leads = Each(planUnits.GetValue(__0)).Where(u => (string)unitSide.GetValue(u) == player && unitForce.GetValue(u) != null && (int)unitIndex.GetValue(u) == 0).ToList();
            object here = placementPosition.GetValue(__2);
            object lead = leads.OrderBy(u => shape.Kind == BattleShape.Kind.Escort && Set(convoy, unitForce.GetValue(u)) ? 0 : 1).ThenBy(u => Miles(here, unitPosition.GetValue(u))).FirstOrDefault();
            if (lead == null) return;
            object from = unitPosition.GetValue(lead);
            var hulls = Each(ships.GetValue(__1)).ToList();
            bool boats = hulls.All(h => Boat(catalog, h));
            double la = (double)lat.GetValue(from), wide = Math.Max(0.05, Math.Cos(la * Math.PI / 180)), east = (double)lon.GetValue(here) - (double)lon.GetValue(from);
            if (east > 180) east -= 360; else if (east < -180) east += 360;
            double x = east * 60 * wide, y = ((double)lat.GetValue(here) - la) * 60;
            double knots = boats ? 8 : Math.Min(20, hulls.Min(h => (double)speedOf.Invoke(catalog, new[] { hullUnit.GetValue(h) })));
            double[] to = BattleShape.Station(shape.Kind, boats, x, y, (double)unitHeading.GetValue(lead), knots, (double)closeMin.GetValue(ranges.GetValue(engagement)));
            if (to[0] == x && to[1] == y) return;
            // Open water all the way, or he stays where he is.
            object At(double f)
            {
                double o = (double)lon.GetValue(from) + (x + (to[0] - x) * f) / 60 / wide;
                return place.Invoke(new object[] { la + (y + (to[1] - y) * f) / 60, o > 180 ? o - 360 : o < -180 ? o + 360 : o });
            }
            for (int i = 1; i <= 8; i++) if (!(bool)openWater.Invoke(nav, new[] { At(i / 8.0), boats ? 50 : 20 })) return;
            // Nor closer to any other of our ships than DCM lets the sides start.
            double near = (double)closeMin.GetValue(ranges.GetValue(engagement));
            if (leads.Any(u => Miles(At(1), unitPosition.GetValue(u)) < near - 0.5)) return;
            placementPosition.SetValue(__2, At(1));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Postfix on Plan(...): the aim, as one of DCM's own. It is met when the attackers are
    // destroyed; an escort fails when the last merchant is lost.
    internal static void AfterPlan(object __instance, object __0, object __result)
    {
        if (!Running || __0 == null || __result == null) return;
        try
        {
            object state = battlesState.GetValue(__instance);
            var goals = (IList)objectives.GetValue(__result);
            if (!Compact(state) || goals.Count > 0) return;
            var shape = Shape(__instance, state, __0);
            if (shape.Kind == BattleShape.Kind.None) return;
            var enemies = new HashSet<object>(shape.Enemies);
            var units = Each(planUnits.GetValue(__result)).ToList();
            object goal = Activator.CreateInstance(objectiveType, true);
            key.SetValue(goal, "MnoAim"); objectiveText.SetValue(goal, BattleShape.Aim(shape.Kind, shape.Place, shape.Known)); objectiveScore.SetValue(goal, 100);
            ((List<string>)objectiveTags.GetValue(goal)).AddRange(units.Where(u => enemies.Contains(unitForce.GetValue(u) ?? unitFlight.GetValue(u))).Select(u => (string)unitTag.GetValue(u)));
            if (((List<string>)objectiveTags.GetValue(goal)).Count == 0) return;
            if (shape.Kind == BattleShape.Kind.Escort)
                ((List<string>)failTags.GetValue(goal)).AddRange(units.Where(u => unitForce.GetValue(u) is object f && (string)unitSide.GetValue(u) == (string)engagementSide.GetValue(__0) && Set(convoy, f)).Select(u => (string)unitTag.GetValue(u)));
            goals.Add(goal);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterBriefing(object __0, object __1, object __result)
    {
        if (!Running || __1 == null || __result == null) return;
        try
        {
            object state = simState.GetValue(__0);
            if (!Compact(state)) return;
            var shape = Shape(battlesOf.GetValue(__0), state, __1);
            if (shape.Kind == BattleShape.Kind.None) return;
            var all = (List<ValueTuple<string, List<string>>>)sections.GetValue(__result);
            int i = all.FindIndex(s => s.Item1 == "MISSION");
            var lines = new[] { BattleShape.Aim(shape.Kind, shape.Place, shape.Known) + ".", BattleShape.Brief(shape.Kind) };
            if (i >= 0) all[i].Item2.AddRange(lines); else all.Add(new ValueTuple<string, List<string>>("MISSION", lines.ToList()));
        }
        catch (Exception ex) { Stop(ex); }
    }
}
