using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// The battle for a place, fought by the player. When troops he sent arrive, or
// the enemy's stand before a base he commands, Dynamic Campaign Mod is given a
// contact of its own kind, a battle ashore, so its contact screen, its
// auto-resolve, its battle and its debrief work as for a landing. What DCM
// takes from landing ships comes from the column instead: which vehicles there
// are, where they stand and what becomes of them. Ships and aircraft that are
// near can join, as in any contact.
//
// Left to the commander, by the page (F11, Orders), by the contact screen or by
// the campaign, it is settled by the same rules as every other ground mission.
internal static class WorldAttack
{
    private const string HarmonyId = "io.github.sest-hobby.ground-war.attack", Feature = "the battle for a place, fought by the player";
    private static bool on, stopped;
    internal static bool Running => on && !stopped;

    private static Type engagementType, landingType, unitType;
    private static FieldInfo eId, ePoint, eAt, ePlayer, eEnemy, eRanges, eLanding, eAttacks, eRing, eCentre, eHisAt, eTheirAt, eShipJoin, eAirJoin, eApart, lBase, lGroup, lSide, lAshore, lText, planContact, planUnits, planGoals, planOut,
        uTag, uSide, uNation, uUnit, uKind, uPosition, uHeading, uWaypoint, uPath, uGroup, uGroupId, uAshore, uShip, uBattalion, uStrength, uVariant, uPart, uObjective, battlesState, invasionsState, reports, reportId, reportLanding, reportSides, sideVictory, sidePoints, sideRenown, sideDestroyed, simBattles, simInvasions, deploySim, deployContact, garrisonSpots, sections, readAlive;
    private static MethodInfo battlePoints, nextId, rangesAt, shipJoin, heightAround, place, variants, holdPort, strengthAfter, rating, support, noteDefences, garrisonOf, planOf, screenDeployment, part, enemyGone;
    private static object land;
    private static readonly Dictionary<string, FieldInfo> texts = new Dictionary<string, FieldInfo>();

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("Battles for a place are left to the commanders from now on", ex);
    }

    internal static void Bind(Assembly a, out Type battles, out Type invasions, out Type deployment)
    {
        Dcm.Bind(a);
        Type T(string n) => Dcm.T(a, n);
        FieldInfo F(Type t, string n, Type e = null) => Dcm.F(t, n, e);
        MethodInfo M(Type t, string n, Type r, params Type[] p) => Dcm.M(t, n, r, p);
        Type text = typeof(string), number = typeof(double), whole = typeof(int), yes = typeof(bool), height = typeof(Func<,>).MakeGenericType(Dcm.Point, number);
        battles = T("Sim.Battles"); invasions = T("Sim.Invasions"); deployment = T("State.Deployment");
        engagementType = T("State.Engagement"); landingType = T("State.Landing"); unitType = T("State.BattleUnit");
        Type plan = T("State.BattlePlan"), goal = T("State.BattleObjective"), assault = T("Sim.PortAssault"), placed = assault.GetNestedType("Placed", Api.All) ?? throw new MissingMemberException(assault.FullName, "Placed"), report = T("State.BattleReport"), ranges = T("State.ContactRanges"), kind = T("State.BattleUnitKind");
        eId = F(engagementType, "Id", whole); ePoint = F(engagementType, "Point", Dcm.Point); eAt = F(engagementType, "At", typeof(DateTime)); ePlayer = F(engagementType, "PlayerSideId", text); eEnemy = F(engagementType, "EnemySideId", text); eRanges = F(engagementType, "Ranges", ranges);
        eLanding = F(engagementType, "Landing", landingType); eAttacks = F(engagementType, "EnemyAttacks", yes); eRing = F(engagementType, "RingNm", number); eCentre = F(engagementType, "RingCentre", Dcm.Point); eHisAt = F(engagementType, "HisAt", Dcm.Point); eTheirAt = F(engagementType, "TheirAt", Dcm.Point);
        eShipJoin = F(engagementType, "ShipJoinNm", number); eAirJoin = F(engagementType, "AirJoinNm", number); eApart = F(engagementType, "ApartNm", number);
        lBase = F(landingType, "BaseId", text); lGroup = F(landingType, "TaskForceId", whole); lSide = F(landingType, "AttackerSideId", text); lAshore = F(landingType, "Ashore", yes); lText = F(landingType, "GroundText", text);
        planContact = F(plan, "Engagement", engagementType); planUnits = F(plan, "Units", Dcm.List(unitType)); planGoals = F(plan, "Objectives", Dcm.List(goal)); planOut = F(plan, "LandUnitsLeftOut", typeof(List<string>));
        uTag = F(unitType, "Tag", text); uSide = F(unitType, "SideId", text); uNation = F(unitType, "Nation", text); uUnit = F(unitType, "UnitIni", text); uKind = F(unitType, "Kind", kind); uPosition = F(unitType, "Position", Dcm.Point); uHeading = F(unitType, "HeadingDeg", number); uWaypoint = F(unitType, "Waypoint", Dcm.Maybe(Dcm.Point)); uPath = F(unitType, "Path", Dcm.List(Dcm.Point));
        uGroup = F(unitType, "GroupName", text); uGroupId = F(unitType, "GroupId", whole); uAshore = F(unitType, "Ashore", yes); uShip = F(unitType, "AshoreShipId", whole); uBattalion = F(unitType, "AshoreBattalion", whole); uStrength = F(unitType, "AshoreStrength", number); uVariant = F(unitType, "Variant", text); uPart = F(unitType, "Part", yes); uObjective = F(unitType, "Objective", yes);
        land = Enum.Parse(kind, "Land");
        battlesState = F(battles, "_state", Dcm.State); invasionsState = F(invasions, "_state", Dcm.State); reports = F(Dcm.State, "Reports", Dcm.List(report)); reportId = F(report, "EngagementId", whole); reportLanding = F(report, "Landing", text); reportSides = F(report, "Sides"); Type result = T("State.SideResult"); sideVictory = F(result, "Victory", yes); sidePoints = F(result, "Points", whole); sideRenown = F(result, "Renown", whole); sideDestroyed = F(result, "ValueDestroyed", number); battlePoints = M(T("Sim.Scoring"), "BattlePoints", whole, number, yes, yes); simBattles = F(Dcm.Sim, "Battles", battles); simInvasions = F(Dcm.Sim, "Invasions", invasions); noteDefences = M(invasions, "NoteDefences", typeof(void), engagementType); garrisonOf = M(invasions, "AssaultDefenders", typeof(List<string>), Dcm.Base);
        nextId = M(Dcm.State, "NextId", whole); rangesAt = M(battles, "RangesAt", ranges, Dcm.Point); shipJoin = M(T("Sim.ContactRings"), "ShipJoinNm", number, number); heightAround = M(battles, "HeightAround", height, Dcm.Point); part = M(battles, "Part", typeof(void), engagementType);
        place = M(assault, "Place", placed, height, Dcm.Point, Dcm.Point, whole, whole, yes); garrisonSpots = F(placed, "Garrison", Dcm.List(Dcm.Point));
        variants = M(battles, "LandVariants", typeof(List<string>), text, text, text);
        Type units = typeof(IEnumerable<>).MakeGenericType(unitType); holdPort = M(battles, "HoldPort", goal, Dcm.Base, units, units);
        rating = M(T("Data.PortAssaultTables"), "GroundRating", number, text); support = M(invasions, "Support", number, plan, typeof(ICollection<string>), text, yes, typeof(IReadOnlyDictionary<string, Dictionary<string, int>>), typeof(IReadOnlyDictionary<,>).MakeGenericType(text, Dcm.Point));
        strengthAfter = M(assault, "StrengthAfter", number, number, typeof(IEnumerable<ValueTuple<string, bool>>));
        planOf = M(T("Sim.ContactDefaults"), "Plan", plan, Dcm.Sim, engagementType, deployment, yes);
        Type exit = T("Sim.BattleExit"), readback = exit.GetNestedType("Readback", Api.All) ?? throw new MissingMemberException(exit.FullName, "Readback"); readAlive = F(readback, "Alive"); enemyGone = M(exit, "EnemyGone", yes, plan, readback);
        sections = F(T("Sim.Briefing"), "Sections", typeof(List<ValueTuple<string, List<string>>>));
    }

    internal static void Install(Assembly a)
    {
        if (!WorldGround.Running) { Api.Log(Feature + ": not installed, it needs the ground missions"); return; }
        Bind(a, out Type battles, out Type invasions, out Type deployment);
        Type text = typeof(string), plan = planContact.DeclaringType, command = Dcm.T(a, "Sim.CommandBattles"), screen = Api.Type(a, "DynamicCampaignMod.UI.Contact.DeploymentViewModel"), briefing = Dcm.T(a, "Sim.Briefing");
        MethodInfo addAshore = Dcm.M(battles, "AddAshore", typeof(void), plan, Dcm.Base, typeof(Func<string>)), unitsAshore = Dcm.M(battles, "LandUnitsAshore", typeof(int), engagementType),
            garrison = Dcm.M(invasions, "GarrisonUnits", typeof(List<string>), Dcm.Base), lostAt = Dcm.M(invasions, "LostAt", typeof(Dictionary<string, int>), Dcm.Base), onGround = Dcm.M(invasions, "FightAshore", typeof(ICollection<string>), plan, typeof(ICollection<string>), typeof(IReadOnlyDictionary<string, Dictionary<string, int>>), typeof(IReadOnlyDictionary<,>).MakeGenericType(text, Dcm.Point)),
            fought = Dcm.M(invasions, "AshoreFought", typeof(void), plan, landingType, typeof(ICollection<string>)),
            callOff = Dcm.M(invasions, "CallOff", typeof(void), engagementType), garrisonAlone = Dcm.M(invasions, "LeaveToGarrison", typeof(void), engagementType),
            settle = Dcm.M(command, "Settle", text, Dcm.Sim, engagementType, deployment), his = Dcm.M(command, "PlayersBattle", typeof(bool), Dcm.State, engagementType),
            fast = Dcm.M(Dcm.T(a, "Sim.FastForward"), "AutoResolveContact", text, engagementType), build = Dcm.M(Dcm.T(a, "Sim.ContactBriefing"), "Build", briefing, Dcm.Sim, engagementType, deployment),
            chosen = Dcm.M(screen, "PlanOfDeployment", plan, typeof(bool));
        screenDeployment = Dcm.M(screen, "ScreenDeployment", deployment); deploySim = Dcm.F(screen, "_sim", Dcm.Sim); deployContact = Dcm.F(screen, "_engagement", engagementType);
        foreach (string t in new[] { "Title", "Subtitle" }) texts[t] = Dcm.F(screen, "<" + t + ">k__BackingField", text);
        texts["EnemyHint"] = screen.GetFields(Api.All).FirstOrDefault(f => f.FieldType == text && f.Name.Equals("_enemyHint", StringComparison.OrdinalIgnoreCase));
        ConstructorInfo made = screen.GetConstructors(Api.All).Single(c => !c.IsStatic);
        Api.Hooks(addAshore, typeof(WorldAttack), null, nameof(AfterAdded), HarmonyId); Api.Hooks(unitsAshore, typeof(WorldAttack), null, nameof(AfterCounted), HarmonyId);
        Api.Hooks(garrison, typeof(WorldAttack), null, nameof(AfterGarrison), HarmonyId); Api.Hooks(lostAt, typeof(WorldAttack), null, nameof(AfterLostAt), HarmonyId);
        Api.Hooks(onGround, typeof(WorldAttack), nameof(OnGround), null, HarmonyId); Api.Hooks(fought, typeof(WorldAttack), nameof(Fought), null, HarmonyId);
        Api.Hooks(callOff, typeof(WorldAttack), nameof(CalledOff), null, HarmonyId); Api.Hooks(garrisonAlone, typeof(WorldAttack), nameof(Alone), null, HarmonyId);
        Api.Hooks(settle, typeof(WorldAttack), nameof(Settled), null, HarmonyId); Api.Hooks(his, typeof(WorldAttack), null, nameof(AfterHis), HarmonyId); Api.Hooks(fast, typeof(WorldAttack), nameof(Hurried), null, HarmonyId);
        var scored = Dcm.T(a, "Sim.Scoring").GetMethods(Api.All).Single(x => x.Name == "Report" && x.ReturnType == reportId.DeclaringType && x.GetParameters().Length > 1 && x.GetParameters()[0].ParameterType == plan && x.GetParameters()[1].ParameterType == typeof(ICollection<string>));
        Api.Hooks(scored, typeof(WorldAttack), null, nameof(AfterScored), HarmonyId);
        Api.Hooks(enemyGone, typeof(WorldAttack), null, nameof(AfterGone), HarmonyId);
        WorldAttackGround.Install(a, place);
        Api.Hooks(build, typeof(WorldAttack), null, nameof(AfterBriefed), HarmonyId); Api.Hooks(chosen, typeof(WorldAttack), nameof(Planned), null, HarmonyId); Api.Hooks(made, typeof(WorldAttack), null, nameof(AfterShown), HarmonyId);
        on = true;
        Api.Log("GCO ground missions: the player can fight the battle for a place himself (F11, Orders)");
    }

    // ---- The contact ---------------------------------------------------------------------------------------

    // DCM's ids count up from 1; a column's number stands below zero, where it finds no group of ships.
    private const int Below = -500000;
    internal static int Number(GroundWar.Mission m) => Below - m.Id;

    // The mission a contact is about; null: one of DCM's own.
    private static GroundWar.Mission MissionOf(object state, object contact, out WorldGround.Theatre t, out Place at)
    {
        t = null; at = null;
        object landing = contact == null ? null : eLanding.GetValue(contact); if (landing == null) return null;
        int number = (int)lGroup.GetValue(landing); if (number >= Below) return null;
        t = WorldGround.With(state); if (t == null) return null;
        var m = t.War.Missions.FirstOrDefault(x => Number(x) == number); at = m == null ? null : t.Sim.At(m.To);
        return at == null ? null : m;
    }
    internal static bool IsOurs(object state, object contact) => Running && MissionOf(state, contact, out _, out _) != null;
    private static object StateOf(object battles) => battlesState.GetValue(battles);

    // The troops stand before the place: does the player fight it? True: a contact waits for him.
    internal static bool Raise(WorldGround.Theatre t, GroundWar.Mission m, Place at)
    {
        if (!Running) return false;
        try
        {
            object pending = Dcm.Pending.GetValue(t.State);
            if (pending != null) return MissionOf(t.State, pending, out _, out _) == m || Asked(t, m, at); // his turn comes after that one
            if (!Asked(t, m, at) || t.Raised.Contains(m.Id) || Column(m).Count == 0 || !(t.Real(at, m) is object)) return false; // a contact that came to nothing is not put again
            string player = t.Player, holder = GroundSim.Other(m.Side); var start = From(t, m, at);
            object landing = Activator.CreateInstance(landingType, true), e = Activator.CreateInstance(engagementType, true);
            lBase.SetValue(landing, at.Id); lGroup.SetValue(landing, Number(m)); lSide.SetValue(landing, m.Side); lAshore.SetValue(landing, true);
            object here = Dcm.Spot(at.Lat, t.AsDrawn(at.Lon)), column = Dcm.Spot(start.Lat, t.AsDrawn(start.Lon)), battles = simBattles.GetValue(t.Game);
            eId.SetValue(e, nextId.Invoke(t.State, null)); ePoint.SetValue(e, here); eAt.SetValue(e, Dcm.Time(t.State)); ePlayer.SetValue(e, player); eEnemy.SetValue(e, m.Side == player ? holder : m.Side); eLanding.SetValue(e, landing); eAttacks.SetValue(e, m.Side != player);
            eRanges.SetValue(e, rangesAt.Invoke(battles, new[] { here }));
            // Who has to be in it: nobody but who is on the spot. Ships and aircraft in reach can be brought.
            eRing.SetValue(e, RingNm); eCentre.SetValue(e, here); eHisAt.SetValue(e, m.Side == player ? column : here); eTheirAt.SetValue(e, m.Side == player ? here : column); eApart.SetValue(e, GroundAttack.StartKm(m.Way, m.Zone) / 1.852);
            eShipJoin.SetValue(e, shipJoin.Invoke(null, new object[] { RingNm })); eAirJoin.SetValue(e, 250.0);
            t.Raised.Add(m.Id); Dcm.Pending.SetValue(t.State, e); noteDefences.Invoke(simInvasions.GetValue(t.Game), new[] { e });
            t.Tell(player, m.Side == player ? Cap(GroundWar.Count(m.Battalions)) + (m.Battalions == 1 ? " stands" : " stand") + " before " + at.Name + ". You lead the attack." : "Enemy troops attack " + at.Name + ": " + GroundWar.Count(m.Battalions) + ". You lead the defence.", at, at.Lat, at.Lon, GroundNews.Battle);
            return true;
        }
        catch (Exception ex) { Stop(ex); return false; }
    }
    private const double RingNm = 8;
    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

    private static bool Asked(WorldGround.Theatre t, GroundWar.Mission m, Place at) => at.Kind != "fuel" && t.War.Ask > 0 && (m.Side == t.Player ? m.Own : t.War.Ask > 1 && t.HolderOf(at) == t.Player && t.His(at));

    private static (double Lat, double Lon) From(WorldGround.Theatre t, GroundWar.Mission m, Place at)
    {
        var from = t.Sim.At(m.From) ?? at; double km = GroundAttack.StartKm(m.Way, m.Zone);
        var way = m.Way == GroundWar.Drop || m.Way == GroundWar.Lift ? null : t.Sim.Way(from, at, m.Side, m.Arms);
        return GroundAttack.Start(way == null ? null : WorldGround.Roads.Line(way), at.Lat, at.Lon, from.Lat, from.Lon, km);
    }

    // ---- Who stands where --------------------------------------------------------------------------------------

    // Battalion by battalion: its strength and the vehicles it has left.
    private static List<(double Strength, List<string> Units)> Column(GroundWar.Mission m)
    {
        var list = new List<(double, List<string>)>(); Battalion b = WorldBattalions.Army(m.Nation, m.Side, m.From); if (b == null) return list;
        double each = Math.Min(1, m.Strength / m.Battalions); int room = GroundAttack.MostVehicles;
        for (int i = 0; i < m.Battalions && room > 0; i++)
        {
            var units = GroundAttack.Vehicles(b, m.Way, m.Arms, i); units = units.Take(Math.Min(room, GroundAttack.Standing(units.Count, each))).ToList();
            room -= units.Count; list.Add((each, units));
        }
        return list;
    }

    private static void AfterCounted(object __instance, object __0, ref int __result)
    {
        if (!Running) return;
        try { if (MissionOf(StateOf(__instance), __0, out _, out _) is GroundWar.Mission m) __result += Column(m).Sum(c => c.Units.Count); } catch (Exception ex) { Stop(ex); }
    }

    // DCM has set up the garrison, and the goal to destroy it. The column follows, with the goal to stop it when it is the enemy's.
    private static void AfterAdded(object __instance, object __0, object __1, Func<string> __2)
    {
        if (!Running) return;
        try
        {
            object state = StateOf(__instance), contact = planContact.GetValue(__0); if (!(MissionOf(state, contact, out var t, out var at) is GroundWar.Mission m)) return;
            var units = (IList)planUnits.GetValue(__0); var column = Column(m); int count = column.Sum(c => c.Units.Count);
            object here = ePoint.GetValue(contact), height = heightAround.Invoke(__instance, new[] { here }); var start = From(t, m, at);
            double bearing = GroundAttack.Bearing(at.Lat, at.Lon, start.Lat, start.Lon), km = GroundRoads.Km(at.Lat, at.Lon, start.Lat, start.Lon);
            List<(double Lat, double Lon)> spots = null; (double Lat, double Lon) middle = start;
            foreach (int turn in new[] { 0, 30, -30, 60, -60, 90, -90, 135, -135, 180 }) // on dry land, as near to the road they came on as there is room
            {
                var p = GroundAttack.Away(at.Lat, at.Lon, bearing + turn, km); object point = Dcm.Spot(p.Lat, t.AsDrawn(p.Lon));
                var found = Dcm.Each(garrisonSpots.GetValue(place.Invoke(null, new[] { height, point, point, count, 0, false }))).Select(Dcm.At).ToList();
                if (spots == null || found.Count > spots.Count) { spots = found; middle = p; }
                if (found.Count >= count) break;
            }
            double High(double la, double lo) => (double)((Delegate)height).DynamicInvoke(Dcm.Spot(la, lo));
            // DCM turns the garrison to the beach, or to the contact's point, which is the place itself: it stood with its back to the column.
            var had = units.Cast<object>().ToList(); foreach (object u in had.Where(u => (bool)uAshore.GetValue(u) && (bool)uObjective.GetValue(u))) { var p = Dcm.At(uPosition.GetValue(u)); uHeading.SetValue(u, GroundAttack.Bearing(p.Lat, p.Lon, middle.Lat, middle.Lon)); }
            var ours = new List<object>(); int n = 0; string group = Cap(GroundWar.Count(m.Battalions)) + (t.Sim.At(m.From) is Place home ? " of " + home.Name : "");
            for (int i = 0; i < column.Count; i++) foreach (string unit in column[i].Units)
            {
                if (n >= spots.Count) { ((List<string>)planOut.GetValue(__0)).Add(group + ": " + unit); continue; }
                var (la, lo) = spots[n]; var paint = (List<string>)variants.Invoke(__instance, new object[] { unit, m.Nation, m.Side });
                object u = Activator.CreateInstance(unitType, true);
                var route = GroundAttack.Route(High, (la, lo), (at.Lat + (la - middle.Lat) * 0.5, t.AsDrawn(at.Lon) + (lo - t.AsDrawn(middle.Lon)) * 0.5), (at.Lat, t.AsDrawn(at.Lon))).Select(p => Dcm.Spot(p.Lat, p.Lon)).ToList();
                uTag.SetValue(u, __2()); uSide.SetValue(u, m.Side); uNation.SetValue(u, m.Nation); uUnit.SetValue(u, unit); uKind.SetValue(u, land); uPosition.SetValue(u, Dcm.Spot(la, lo)); uHeading.SetValue(u, GroundAttack.Bearing(la, lo, at.Lat, at.Lon));
                uWaypoint.SetValue(u, route.Last()); if (route.Count > 1) { var path = (IList)Activator.CreateInstance(Dcm.List(Dcm.Point)); foreach (object p in route) path.Add(p); uPath.SetValue(u, path); }
                uGroup.SetValue(u, group); uGroupId.SetValue(u, -300000 - m.Id % 90000); uAshore.SetValue(u, true); uShip.SetValue(u, Number(m)); uBattalion.SetValue(u, i); uStrength.SetValue(u, column[i].Strength);
                uVariant.SetValue(u, paint.Count > 0 ? paint[n % paint.Count] : null);
                units.Add(u); ours.Add(u); n++;
            }
            if (m.Side == (string)ePlayer.GetValue(contact)) return;
            Array Of(IEnumerable<object> list) { var all = list.ToArray(); var typed = Array.CreateInstance(unitType, all.Length); for (int i = 0; i < all.Length; i++) typed.SetValue(all[i], i); return typed; }
            object hold = holdPort.Invoke(null, new[] { __1, Of(ours), Of(had.Where(u => (bool)uAshore.GetValue(u) && (bool)uObjective.GetValue(u))) });
            if (hold != null) ((IList)planGoals.GetValue(__0)).Add(hold);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // The garrison of a place is what the rules say stands there, in any battle for it: the troops that took it, or as
    // many as it is worth to its country. A base of the campaign keeps its own, and more when an army stands there or it was warned.
    private static bool plain;
    internal static T Plain<T>(Func<T> ask) { bool was = plain; plain = true; try { return ask(); } finally { plain = was; } } // as DCM itself has it
    private static void AfterGarrison(object __instance, object __0, ref List<string> __result)
    {
        if (!Running || plain || __0 == null || __result == null || __result.Count == 0) return;
        try
        {
            object state = invasionsState.GetValue(__instance); var t = WorldGround.With(state); if (!(t?.Sim.At((string)Dcm.BaseId.GetValue(__0)) is Place p)) return;
            var m = MissionOf(state, Dcm.Pending.GetValue(state), out _, out var at); if (at != p) m = null;
            var held = t.War.At(p.Id); if (p.Base && held == null && m == null) return;
            double stand = Plain(() => t.Sim.Stand(p)); var units = __result;
            if (held != null && t.Sim.At(held.From) is Place home && WorldBattalions.Army(home.Nation, held.Side, held.From) is Battalion b) units = GroundAttack.Vehicles(b, GroundWar.Road, 0, 0);
            __result = Enumerable.Range(0, GroundAttack.Garrison(stand * (m?.Seen == true ? 1.25 : 1))).Select(i => units[i % units.Count]).ToList();
            if (p.Base) foreach (var lost in t.Gone(__0)) __result.AddRange(Enumerable.Repeat(lost.Key, Math.Min(lost.Value, units.Count(u => u == lost.Key)))); // DCM takes them off again
        }
        catch (Exception ex) { Stop(ex); }
    }
    // What a small place lost is in our own record.
    private static void AfterLostAt(object __instance, object __0, ref Dictionary<string, int> __result)
    {
        if (!Running || __0 == null || __result == null || __result.Count == 0) return;
        try { if (WorldGround.With(invasionsState.GetValue(__instance))?.Sim.At((string)Dcm.BaseId.GetValue(__0)) is Place p && !p.Base) __result = new Dictionary<string, int>(); } catch (Exception ex) { Stop(ex); }
    }

    // ---- What comes of it ---------------------------------------------------------------------------------------

    // Both sides still stand when the battle ends, or it was never played: they fight on by our rules, not DCM's for a beach.
    private static object rested; private static GroundWar.Settled rest;
    private static bool OnGround(object __instance, object __0, ICollection<string> __1, object __2, object __3, ref ICollection<string> __result)
    {
        if (!Running) return true;
        try
        {
            object contact = planContact.GetValue(__0); rested = null; if (!(MissionOf(invasionsState.GetValue(__instance), contact, out var t, out var at) is GroundWar.Mission m)) return true;
            var (ours, theirs) = Both(__0, m); double Share(List<object> all) { double whole = all.Sum(Rated); return whole <= 0 ? 0 : all.Where(u => !__1.Contains((string)uTag.GetValue(u))).Sum(Rated) / whole; }
            double a = Share(ours), d = Share(theirs); __result = __1; if (a <= 0 || d <= 0) return false;
            string foe = GroundSim.Other(m.Side); double Guns(string side) => (double)support.Invoke(__instance, new[] { __0, __1, GroundSim.Other(side), false, __2, __3 }); // the ships of a side that lie within 14 nm
            var s = t.Sim.Rest(m, at, a, d, Guns(m.Side), Guns(foe)); var gone = new HashSet<string>(__1);
            int Fall(List<object> all, double left)
            {
                var standing = all.Where(u => !__1.Contains((string)uTag.GetValue(u))).OrderBy(u => t.Sim.Roll("falls " + uTag.GetValue(u))).ToList(); int stay = left <= 0 ? 0 : Math.Max(1, Math.Min(standing.Count, (int)Math.Round(all.Count * left)));
                foreach (object u in standing.Skip(stay)) gone.Add((string)uTag.GetValue(u));
                return standing.Count - stay;
            }
            int lost = Fall(ours, s.Attackers), fell = Fall(theirs, s.Defenders); rested = contact; rest = s; __result = gone;
            lText.SetValue(eLanding.GetValue(contact), "settled on the ground by the commanders: " + lost + " of the attack's vehicles and " + fell + " of the defenders fell in it");
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }
    private static double Rated(object unit) => (double)rating.Invoke(null, new[] { uUnit.GetValue(unit) });
    private static (List<object> Ours, List<object> Theirs) Both(object plan, GroundWar.Mission m)
    {
        var all = Dcm.Each(planUnits.GetValue(plan)).Where(u => uKind.GetValue(u).Equals(land)).ToList();
        return (all.Where(u => (int)uShip.GetValue(u) == Number(m)).ToList(), all.Where(u => !(bool)uPart.GetValue(u) && (string)uSide.GetValue(u) != m.Side && (bool)uObjective.GetValue(u) && (bool)uAshore.GetValue(u)).ToList());
    }

    // DCM counts a land unit only while it can reach a ship or an aircraft of ours, so a minute into the
    // battle it said that no enemy remains and offered to end it. Here the vehicles are the battle.
    private static void AfterGone(object __0, object __1, ref bool __result)
    {
        if (!__result || !Running) return;
        try
        {
            object contact = planContact.GetValue(__0), landing = eLanding.GetValue(contact); int group = landing == null ? 0 : (int)lGroup.GetValue(landing);
            if (group >= Below || !(readAlive.GetValue(__1) is IDictionary alive)) return;
            string player = (string)ePlayer.GetValue(contact);
            __result = !Dcm.Each(planUnits.GetValue(__0)).Any(u => uKind.GetValue(u).Equals(land) && (string)uSide.GetValue(u) != player && ((bool)uObjective.GetValue(u) || (int)uShip.GetValue(u) == group) && alive.Contains((string)uTag.GetValue(u)));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool Fought(object __instance, object __0, object __1, ICollection<string> __2)
    {
        if (!Running) return true;
        try
        {
            object state = invasionsState.GetValue(__instance), contact = planContact.GetValue(__0); if (!(MissionOf(state, contact, out var t, out var at) is GroundWar.Mission m)) return true;
            bool Lives(object u) => !__2.Contains((string)uTag.GetValue(u)); var (ours, theirs) = Both(__0, m);
            double was = m.Strength, left = ours.GroupBy(u => (int)uBattalion.GetValue(u)).Sum(g => (double)strengthAfter.Invoke(null, new object[] { uStrength.GetValue(g.First()), g.Select(u => new ValueTuple<string, bool>((string)uUnit.GetValue(u), Lives(u))).ToList() }));
            int standing = theirs.Count(Lives); var s = new GroundWar.Settled { Taken = standing == 0 && left > 0, Attackers = was <= 0 ? 0 : Math.Min(1, left / was), Defenders = theirs.Count == 0 ? 0 : (double)standing / theirs.Count };
            if (rested == contact) s = rest; rested = null;
            string told = lText.GetValue(__1) as string;
            WorldScore.Change(state, x => t.Sim.Settle(m, at, s, at.Base)); t.Counted(at);
            object report = Dcm.Each(reports.GetValue(state)).LastOrDefault(r => (int)reportId.GetValue(r) == (int)eId.GetValue(contact));
            if (report != null) reportLanding.SetValue(report, at.Name + (s.Taken ? " taken: " : " not taken: ") + ours.Count(Lives) + " of the attack's " + ours.Count + " vehicles and " + standing + " of the " + theirs.Count + " defenders are left" + (told != null ? " (" + told + ")" : "") + ".");
            return false;
        }
        catch (Exception ex) { Stop(ex); return false; }
    }

    // DCM scores a battle by what was sunk or shot down, so a place taken came out as a draw without points.
    // Where it finds no winner, the side that has the place at the end is the winner.
    private static void AfterScored(object __0, ICollection<string> __1, object __result)
    {
        if (!Running || __result == null) return;
        try
        {
            object contact = planContact.GetValue(__0); if (!(MissionOf(WorldGround.Current, contact, out _, out _) is GroundWar.Mission m)) return;
            var sides = (IDictionary)reportSides.GetValue(__result); if (sides.Values.Cast<object>().Any(x => (bool)sideVictory.GetValue(x))) return;
            bool Left(List<object> all) => all.Any(u => !__1.Contains((string)uTag.GetValue(u)));
            var (ours, theirs) = Both(__0, m); bool attack = Left(ours), defence = Left(theirs); if (attack == defence || ours.Count == 0) return;
            string winner = attack ? m.Side : GroundSim.Other(m.Side); if (!sides.Contains(winner)) return;
            object won = sides[winner]; sideVictory.SetValue(won, true);
            sidePoints.SetValue(won, battlePoints.Invoke(null, new object[] { sideDestroyed.GetValue(won), true, winner == (string)ePlayer.GetValue(contact) })); sideRenown.SetValue(won, (int)sideRenown.GetValue(won) + 5);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Not fought by him: the commander on the spot settles it, by the rules of every other mission.
    private static bool ByCommander(object state, object contact)
    {
        if (!Running || !(MissionOf(state, contact, out var t, out var at) is GroundWar.Mission m)) return false;
        if (Dcm.Pending.GetValue(state) == contact) Dcm.Pending.SetValue(state, null);
        WorldScore.Change(state, x => t.Sim.Fight(m, at));
        return true;
    }

    private static bool CalledOff(object __instance, object __0)
    {
        if (!Running) return true;
        try
        {
            object state = invasionsState.GetValue(__instance); if (!(MissionOf(state, __0, out var t, out var at) is GroundWar.Mission m)) return true;
            if (Dcm.Pending.GetValue(state) == __0) Dcm.Pending.SetValue(state, null);
            WorldScore.Change(state, x => t.Sim.Recall(m, Dcm.Time(state)));
            t.Tell(m.Side, "The attack on " + at.Name + " is called off. The troops go home.", at, at.Lat, at.Lon, GroundNews.Plain);
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }
    private static bool Alone(object __instance, object __0) { try { return !ByCommander(invasionsState.GetValue(__instance), __0); } catch (Exception ex) { Stop(ex); return true; } }
    private static bool Settled(object __0, object __1, ref string __result)
    {
        try { if (!ByCommander(Dcm.SimState.GetValue(__0), __1)) return true; __result = "fought by its commander"; return false; } catch (Exception ex) { Stop(ex); return true; }
    }
    private static bool Hurried(object __instance, object __0, ref string __result)
    {
        try { if (!Running || __0 == null || (int)(eLanding.GetValue(__0) is object l ? lGroup.GetValue(l) : 0) >= Below || !ByCommander(WorldGround.Current, __0)) return true; __result = "left to the commander of the troops"; return false; } catch (Exception ex) { Stop(ex); return true; }
    }
    private static void AfterHis(object __0, object __1, ref bool __result) { try { if (Running && MissionOf(__0, __1, out _, out _) != null) __result = true; } catch (Exception ex) { Stop(ex); } }

    // ---- The contact screen ----------------------------------------------------------------------------------------

    // DCM asks for a ship or an aircraft in every battle; here the troops are enough.
    private static bool Planned(object __instance, bool __0, ref object __result)
    {
        if (!Running) return true;
        try
        {
            object sim = deploySim.GetValue(__instance), contact = deployContact.GetValue(__instance); if (MissionOf(Dcm.SimState.GetValue(sim), contact, out _, out _) == null) return true;
            __result = planOf.Invoke(null, new[] { sim, contact, screenDeployment.Invoke(__instance, null), __0 });
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    private static (string Title, string What, string Foe) Words(object contact, WorldGround.Theatre t, GroundWar.Mission m, Place at)
    {
        int vehicles = Column(m).Sum(c => c.Units.Count); bool ours = m.Side == t.Player; string home = t.Sim.At(m.From)?.Name, came = m.Way == GroundWar.Drop ? "dropped from the air" : m.Way == GroundWar.Rail ? "by rail and road" : "by road";
        string force = GroundWar.Count(m.Battalions) + (home != null ? " of " + home : "") + ", " + came + ", " + vehicles + " vehicles";
        return (ours ? "Attack on " + at.Name : "Enemy attack on " + at.Name,
            (ours ? "Our troops stand before " : "Enemy troops stand before ") + at.Name + ": " + force + ". " + (ours ? "It is ours once every defender on the ground is destroyed." : "It holds while one defender on the ground stands."),
            ours ? "You command the vehicles like ships; they fight by themselves when not ordered. Ships and aircraft in reach can come." : "You command the garrison like ships; it fights by itself when not ordered. Ships and aircraft in reach can come.");
    }

    private static void AfterShown(object __instance)
    {
        if (!Running) return;
        try
        {
            object contact = deployContact.GetValue(__instance); if (!(MissionOf(Dcm.SimState.GetValue(deploySim.GetValue(__instance)), contact, out var t, out var at) is GroundWar.Mission m)) return;
            var w = Words(contact, t, m, at); texts["Title"].SetValue(__instance, w.Title); texts["Subtitle"].SetValue(__instance, w.What); texts["EnemyHint"]?.SetValue(__instance, w.Foe);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static string Fuel(double supply) => supply >= 0.75 ? "what it needs" : supply >= 0.4 ? "supplies for a short fight" : "almost nothing left to shoot with";
    private static string Worth(WorldGround.Theatre t, Place at, bool ours) => at.Name + " is " + (at.Base ? "a base of the campaign" : at.Kind == "port" ? "a port, and supplies for a region come in through it" : at.Runway >= 1500 ? "an airfield that takes transport aircraft" : "an airstrip for light aircraft and helicopters") + (ours ? ". The enemy will be back for it if he can." : ". If it falls, the enemy supplies his next step from there.");

    // DCM's sentence about the landing ships gives way to one about the troops.
    private static void AfterBriefed(object __0, object __1, object __result)
    {
        if (!Running || __result == null) return;
        try
        {
            if (!(MissionOf(Dcm.SimState.GetValue(__0), __1, out var t, out var at) is GroundWar.Mission m)) return;
            var w = Words(__1, t, m, at); bool ours = m.Side == t.Player; var all = ((List<(string Title, List<string> Lines)>)sections.GetValue(__result)).ToDictionary(s => s.Title, s => s.Lines);
            if (all.TryGetValue("SITUATION", out var lines))
            {
                int first = lines.FindIndex(l => l.Contains(" nm off " + at.Name) || l.Contains("landing group is ")); if (first >= 0) lines[first] = w.What + " " + w.Foe; else lines.Insert(0, w.What + " " + w.Foe);
                lines.RemoveAll(l => l.StartsWith("Assessment:", StringComparison.Ordinal));
                int worth = lines.FindIndex(l => l.Contains(" can join the action")); lines.Insert(worth < 0 ? lines.Count : worth, "Assessment: " + Worth(t, at, ours));
            }
            if (all.TryGetValue("MISSION", out lines))
            {
                int first = lines.FindIndex(l => l.Contains("landing force ashore") || l.Contains("enemy landing at") || l.Contains("troops ashore or sink")); if (first >= 0) lines[first] = ours ? "Take " + at.Name + ": destroy every defender on the ground." : "Hold " + at.Name + ": destroy the enemy's troops on the ground.";
                int intent = lines.FindIndex(l => l.StartsWith("Commander's intent:", StringComparison.Ordinal)); if (intent >= 0) lines[intent] = "Commander's intent: " + (ours ? "the place in our hands with enough men left to keep it. What is lost here does not come back for days." : "the garrison on its feet when the enemy's troops are not. Nobody else is near enough to take its place.");
            }
            if (all.TryGetValue("EXECUTION", out lines))
            {
                int near = lines.FindIndex(l => l.StartsWith("The enemy is believed", StringComparison.Ordinal)); string where = "The attack comes from " + GroundAttack.StartKm(m.Way, m.Zone).ToString("0") + " km out, " + (m.Way == GroundWar.Drop ? "on foot and in light vehicles" : "along the road") + "; it has " + Fuel(m.Supply) + ".";
                if (near >= 0) lines[near] = where; else lines.Add(where);
            }
            int guards = Dcm.Each(garrisonOf.Invoke(simInvasions.GetValue(__0), new[] { t.Real(at, m) })).Count();
            foreach (var l in all.Values) for (int i = 0; i < l.Count; i++) l[i] = System.Text.RegularExpressions.Regex.Replace(l[i], System.Text.RegularExpressions.Regex.Escape(at.Name) + "'s( defences)?, 0 nm off \\([^)]*\\)", at.Name + "'s garrison (" + guards + " vehicles and guns)");
        }
        catch (Exception ex) { Stop(ex); }
    }
}
