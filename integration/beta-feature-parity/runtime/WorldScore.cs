using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// The score and the neutral countries of Global Command Operations, on
// Dynamic Campaign Mod's campaign (CampaignScoreRules.cs has the rules).
//
// DCM tells of each thing once: Lanes.RecordSinking for every loss on a sea
// lane, raid or battle; LaneFlow.Remember for every delivery; Battles.Keep for
// every battle report; Battles.NeutralShipsSunk for neutral ships. Postfixes
// there count; one on CampaignSim.Advance turns the days. DCM's campaign is
// changed in three ways only, all through its own means: credits from friendly
// countries, their reports as contacts, and messages.
//
// The record travels in the save itself: CampaignSave.Write's text gets one
// more member after DCM's own, which DCM's reader passes over, and
// CampaignSave.Read's campaign gets its record back. So every save has the
// score it was made with, and a save still opens without MNO.
internal static class WorldScore
{
    private const string HarmonyId = "io.github.sest-hobby.world-score";
    private const string Key = ",\"SestGco\":";
    private const string Core = "DynamicCampaignMod.Core.";

    private sealed class World
    {
        internal CampaignScore Score;
        internal object Sim;
        internal List<Port> Ports;
    }
    private sealed class Port { internal string Nation; internal double Lat, Lon; }

    // By campaign state: a state is made or read once per started or loaded game.
    private static readonly ConditionalWeakTable<object, World> worlds = new ConditionalWeakTable<object, World>();
    private static readonly Dictionary<string, KeyValuePair<Dictionary<string, string>, List<Port>>> maps = new Dictionary<string, KeyValuePair<Dictionary<string, string>, List<Port>>>(StringComparer.OrdinalIgnoreCase);
    private static bool stopped;

    private static FieldInfo simFlow, simDetection, lanesState, flowState, battlesState, definitionField, now, playerSide, points, taskForces;
    private static FieldInfo laneSide, reportPoint, reportWhere, reportAt, reportSides, resultDestroyed, resultVictory;
    private static FieldInfo planEngagement, planNeutrals, engagementPoint, unitKind, unitTag, lat, lon;
    private static FieldInfo moverSide, moverPosition, definitionId, definitionFile, sides, sideId, sideNations;
    private static FieldInfo simState, forceConvoy;
    private static PropertyInfo atSea;
    private static MethodInfo needOf, tell, pays, ownPoints, datum, kindOf;
    private static FieldInfo lanesData, planUnits, unitTagOf, unitSide, unitIni, unitForce, unitHull, hullName, hullId, convoyEscort, readAlive, readDestroyed, readEnded, readDamage, simCatalog;
    private static MethodInfo addTonnage, tonnageOf, merchantTonnage, shipOf, hasRole, leave;
    private static MethodInfo recordSinking, remember, keep, neutralShipsSunk, advance, write, read;
    private static object otherKind, notice, routine, surface;

    internal static void Start(Assembly native) =>
        DcmAttach.When(native, "the GCO score", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO score stopped; the campaign goes on without it", ex);
    }

    internal static FieldInfo F(Type t, string name, Type expected = null)
    {
        for (var b = t; b != null; b = b.BaseType)
            if (b.GetField(name, Api.All) is FieldInfo f && !f.IsStatic && (expected == null || f.FieldType == expected)) return f;
        throw new MissingFieldException(t.FullName, name);
    }

    internal static MethodInfo M(Type t, string name, Type returns, params Type[] parameters)
    {
        var m = t.GetMethod(name, Api.All, null, parameters, null);
        return m != null && m.ReturnType == returns ? m : throw new MissingMethodException(t.FullName, name);
    }

    internal static void Bind(Assembly a)
    {
        Type D(string name) => Api.Type(a, Core + name);
        Type state = D("State.CampaignState"), definition = D("Data.CampaignDefinition"), side = D("Data.SideDefinition"), geo = D("Geo.GeoPoint"),
            sim = D("Sim.CampaignSim"), lanes = D("Sim.Lanes"), flow = D("Sim.LaneFlow"), battles = D("Sim.Battles"), detection = D("Intel.Detection"),
            lane = D("Sim.SupplyLane"), report = D("State.BattleReport"), result = D("State.SideResult"), plan = D("State.BattlePlan"),
            engagement = D("State.Engagement"), neutral = D("State.NeutralUnit"), mover = D("State.Mover"), force = D("State.TaskForce"),
            save = D("State.CampaignSave"), career = D("Sim.Career"), messageKind = D("State.MessageKind"), messageLevel = D("State.MessageLevel"),
            contact = D("State.ContactKind"), text = typeof(string), number = typeof(double), date = typeof(DateTime), none = typeof(void);

        simState = F(sim, "State", state); simFlow = F(sim, "Flow", flow); simDetection = F(sim, "Detection", detection);
        lanesState = F(lanes, "_state", state); flowState = F(flow, "_state", state); battlesState = F(battles, "_state", state);
        definitionField = F(state, "Definition", definition); now = F(state, "Now", date); playerSide = F(state, "PlayerSideId", text);
        points = F(state, "Points", typeof(Dictionary<string, int>)); taskForces = F(state, "TaskForces");
        definitionId = F(definition, "id", text); definitionFile = F(definition, "FilePath", text); sides = F(definition, "sides");
        sideId = F(side, "id", text); sideNations = F(side, "nations", typeof(List<string>));
        laneSide = F(lane, "SideId", text);
        reportPoint = F(report, "Point", typeof(Nullable<>).MakeGenericType(geo)); reportWhere = F(report, "Where", text);
        reportAt = F(report, "At", date); reportSides = F(report, "Sides");
        resultDestroyed = F(result, "ValueDestroyed", number); resultVictory = F(result, "Victory", typeof(bool));
        planEngagement = F(plan, "Engagement", engagement); planNeutrals = F(plan, "Neutrals"); engagementPoint = F(engagement, "Point", geo);
        unitKind = F(neutral, "Kind", D("State.NeutralKind")); unitTag = F(neutral, "Tag", text);
        lat = F(geo, "Lat", number); lon = F(geo, "Lon", number);
        moverSide = F(mover, "SideId", text); moverPosition = F(mover, "Position", geo); forceConvoy = F(force, "Convoy");
        atSea = force.GetProperty("AtSea", Api.All);
        if (atSea?.PropertyType != typeof(bool)) throw new MissingMemberException(force.FullName, "AtSea");

        needOf = M(flow, "NeedOf", number, text);
        tell = M(state, "Tell", D("State.SideMessage"), text, text, messageKind, messageLevel, typeof(Nullable<>).MakeGenericType(geo), typeof(int));
        pays = M(D("Sim.Economy"), "Pays", typeof(bool), state, text);
        ownPoints = M(career, "OwnPoints", typeof(bool), state, text);
        datum = M(detection, "Datum", none, text, mover, text);
        kindOf = M(detection, "KindOf", contact, mover);
        surface = Enum.Parse(contact, "Surface");
        otherKind = Enum.Parse(messageKind, "Other");
        notice = Enum.Parse(messageLevel, "Notice"); routine = Enum.Parse(messageLevel, "Routine");

        recordSinking = M(lanes, "RecordSinking", none, text, geo, date, typeof(int), number, number);
        remember = M(flow, "Remember", none, lane, D("State.LaneDelivery"), number, number);
        keep = M(battles, "Keep", none, state, report);
        neutralShipsSunk = battles.GetMethods(Api.All).Single(m => m.Name == "NeutralShipsSunk" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == plan);
        advance = M(sim, "Advance", none, date);

        Type exit = D("Sim.BattleExit"), unit = D("State.BattleUnit"), hull = D("State.Hull"), convoy = D("State.Convoy"), ship = D("Data.ShipSpec");
        var readback = exit.GetNestedType("Readback", Api.All) ?? throw new MissingMemberException(exit.FullName, "Readback");
        var places = typeof(IReadOnlyDictionary<,>).MakeGenericType(text, geo);
        planUnits = F(plan, "Units"); unitTagOf = F(unit, "Tag", text); unitSide = F(unit, "SideId", text); unitIni = F(unit, "UnitIni", text);
        unitForce = F(unit, "TaskForce", force); unitHull = F(unit, "Hull", hull); hullName = F(hull, "Name", text); hullId = F(hull, "Id", typeof(int));
        convoyEscort = F(convoy, "EscortId", typeof(int));
        readAlive = F(readback, "Alive", places); readEnded = F(readback, "Ended", places); readDestroyed = F(readback, "Destroyed", typeof(ICollection<string>));
        readDamage = F(readback, "Damage", typeof(IReadOnlyDictionary<string, double>));
        simCatalog = F(sim, "Catalog"); shipOf = M(D("Data.IUnitCatalog"), "Ship", ship, text); hasRole = M(ship, "HasRole", typeof(bool), text);
        lanesData = F(state, "SeaLanes"); addTonnage = M(lanesData.FieldType, "AddTonnage", none, text, number);
        tonnageOf = M(lanesData.FieldType, "TonnageOf", number, text); merchantTonnage = M(flow, "MerchantTonnageOf", number, text);
        leave = exit.GetMethods(Api.All).Single(m => m.Name == "Leave" && m.GetParameters().Length == 3 && m.GetParameters()[2].ParameterType == readback);
        var header = save.GetNestedType("Header", Api.All) ?? throw new MissingMemberException(save.FullName, "Header");
        write = M(save, "Write", text, state, header);
        read = M(save, "Read", state, text, definition, header.MakeByRefType(), text.MakeByRefType());
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO score") is string refused)
        {
            Api.Log("GCO score not installed: " + refused);
            return;
        }
        Bind(a);
        Api.Postfix(write, typeof(WorldScore), nameof(AfterWrite), HarmonyId);
        Api.Postfix(read, typeof(WorldScore), nameof(AfterRead), HarmonyId);
        Api.Hooks(advance, typeof(WorldScore), nameof(BeforeAdvance), nameof(AfterAdvance), HarmonyId);
        Api.Postfix(recordSinking, typeof(WorldScore), nameof(AfterSinking), HarmonyId);
        Api.Postfix(remember, typeof(WorldScore), nameof(AfterDelivery), HarmonyId);
        Api.Postfix(keep, typeof(WorldScore), nameof(AfterReport), HarmonyId);
        Api.Hooks(leave, typeof(WorldScore), nameof(BeforeLeave), nameof(AfterLeave), HarmonyId);
        Api.Postfix(neutralShipsSunk, typeof(WorldScore), nameof(AfterNeutrals), HarmonyId);
        Api.Log("GCO score installed: raids, deliveries, battles and neutral ships count in Global Command Operations, and neutral countries take sides over them (F11)");
    }

    // ---- The record of a campaign ------------------------------------------

    // Null outside Global Command Operations and before DCM is bound.
    private static World Of(object state)
    {
        if (stopped || state == null || definitionField == null) return null;
        var definition = definitionField.GetValue(state);
        if (definition == null || !GcoCampaigns.IsWorld(definitionId.GetValue(definition) as string)) return null;
        lock (worlds)
        {
            if (!worlds.TryGetValue(state, out var w)) worlds.Add(state, w = new World { Score = new CampaignScore((DateTime)now.GetValue(state)) });
            if (w.Ports == null) Settle(w, definition);
            return w;
        }
    }

    // For WorldNuclear.cs, whose record travels with this one. Changes go
    // through Change: under the lock, and the player hears of opinions.
    internal static CampaignScore ScoreOf(object state) => Of(state)?.Score;
    internal static string SideOfMover(object mover) => moverSide.GetValue(mover) as string;

    internal static void Change(object state, Action<CampaignScore> change)
    {
        if (Of(state) is World w) lock (w) Watched(w, state, () => change(w.Score));
    }

    // The neutral countries of this line-up, their ports from GCO's own
    // campaign.json (the campaign itself leaves neutrals out), and an opinion
    // for each country the record does not have yet.
    private static void Settle(World w, object definition)
    {
        string file = definitionFile.GetValue(definition) as string;
        if (!maps.TryGetValue(file, out var map))
        {
            var root = (Dictionary<string, object>)StormSidecar.ParseJson(File.ReadAllText(file).TrimStart('\uFEFF'));
            map = new KeyValuePair<Dictionary<string, string>, List<Port>>(WorldSidesRules.Own(root), ((List<object>)root["bases"]).Cast<Dictionary<string, object>>()
                .Select(b => new Port { Nation = b["nation"] as string, Lat = (double)b["lat"], Lon = (double)b["lon"] }).ToList());
            maps[file] = map;
        }
        var lineup = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (object s in (IEnumerable)sides.GetValue(definition))
            foreach (string nation in (List<string>)sideNations.GetValue(s)) lineup[nation] = sideId.GetValue(s) as string;
        w.Ports = map.Value.Where(p => map.Key.ContainsKey(p.Nation) && !lineup.ContainsKey(p.Nation)).ToList();
        foreach (string n in w.Score.Opinions.Keys.Where(lineup.ContainsKey).ToList()) w.Score.Opinions.Remove(n);
        foreach (string n in w.Ports.Select(p => p.Nation).Distinct())
            if (!w.Score.Opinions.ContainsKey(n)) w.Score.Opinions[n] = CampaignScore.Start(n, map.Key, lineup);
    }

    private static List<string> Near(World w, object point, double nm)
    {
        if (point == null) return new List<string>();
        double la = (double)lat.GetValue(point), lo = (double)lon.GetValue(point);
        return w.Ports.Where(p => Miles(p.Lat, p.Lon, la, lo) <= nm).Select(p => p.Nation).Distinct().ToList();
    }

    internal static double Miles(double lat1, double lon1, double lat2, double lon2)
    {
        const double rad = Math.PI / 180;
        double s1 = Math.Sin((lat2 - lat1) * rad / 2), s2 = Math.Sin((lon2 - lon1) * rad / 2);
        return 2 * 3440.065 * Math.Asin(Math.Min(1, Math.Sqrt(s1 * s1 + Math.Cos(lat1 * rad) * Math.Cos(lat2 * rad) * s2 * s2)));
    }

    // ---- What Dynamic Campaign Mod tells ------------------------------------

    internal static void AfterSinking(object __instance, string __0, DateTime __2, int __3, double __4)
    {
        if (stopped) return;
        try
        {
            if (Of(lanesState.GetValue(__instance)) is World w)
                lock (w) w.Score.Sunk(__0, Share(w, __0, __4), __4, __3, __2);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Tonnes as a share of what the side's lanes need in all.
    private static double Share(World w, string side, double tonnes)
    {
        double need = w.Sim == null || side == null ? 0 : (double)needOf.Invoke(simFlow.GetValue(w.Sim), new object[] { side });
        return need > 0 ? tonnes / need : 0;
    }

    // Remember(lane, record, loadedT, quality): quality percent of the load arrives.
    internal static void AfterDelivery(object __instance, object __0, double __2, double __3)
    {
        if (stopped) return;
        try
        {
            if (!(Of(flowState.GetValue(__instance)) is World w)) return;
            string side = laneSide.GetValue(__0) as string;
            double arrived = __2 * __3 / 100, need = side == null ? 0 : (double)needOf.Invoke(__instance, new object[] { side });
            if (need > 0) lock (w) w.Score.Delivered(side, arrived / need, arrived);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterReport(object __0, object __1)
    {
        if (stopped) return;
        try
        {
            if (__1 == null || !(Of(__0) is World w)) return;
            var bySide = (IDictionary)reportSides.GetValue(__1);
            var results = bySide.Keys.Cast<string>().ToDictionary(k => k, k => bySide[k]);
            var winners = results.Where(r => (bool)resultVictory.GetValue(r.Value)).Select(r => r.Key).ToList();
            var near = Near(w, reportPoint.GetValue(__1), CampaignScore.CoastNm);
            lock (w)
                w.Score.Battle(results.Select(r => new KeyValuePair<string, double>(r.Key, (double)resultDestroyed.GetValue(r.Value))),
                    winners.Count == 1 ? winners[0] : null, near, reportWhere.GetValue(__1) as string ?? "at sea", (DateTime)reportAt.GetValue(__1));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // __1: (Tag, BySideId, Name, ByAllies) of every neutral sunk in the battle.
    internal static void AfterNeutrals(object __instance, object __0, object __1)
    {
        if (stopped) return;
        try
        {
            object state = battlesState.GetValue(__instance);
            if (!(Of(state) is World w)) return;
            var kinds = new Dictionary<string, string>();
            foreach (object n in (IEnumerable)planNeutrals.GetValue(__0))
                if (unitTag.GetValue(n) is string tag) kinds[tag] = unitKind.GetValue(n).ToString();
            var ships = new Dictionary<string, int>(); var boats = new Dictionary<string, int>();
            foreach (object s in (IEnumerable)__1)
            {
                string tag = s.GetType().GetField("Item1").GetValue(s) as string, by = s.GetType().GetField("Item2").GetValue(s) as string;
                if (tag == null || by == null || !kinds.TryGetValue(tag, out var kind)) continue;
                var count = kind == "Merchant" ? ships : kind == "Fishing" ? boats : null;
                if (count != null) count[by] = (count.TryGetValue(by, out int c) ? c : 0) + 1;
            }
            object point = engagementPoint.GetValue(planEngagement.GetValue(__0));
            lock (w)
                foreach (string by in ships.Keys.Union(boats.Keys))
                    Watched(w, state, () => w.Score.NeutralsSunk(by, ships.TryGetValue(by, out int s) ? s : 0, boats.TryGetValue(by, out int b) ? b : 0, Near(w, point, CampaignScore.OutcryNm), (DateTime)now.GetValue(state)));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Ships taken over or abandoned (SupplyPrizes.cs) ---------------------

    // Swapped by the tests, which have no sea.
    internal static Func<List<SupplyPrizes.Afloat>> Sea = SupplyPrizes.Read;
    private static bool blind;

    // BattleExit.Leave(sim, plan, readback) settles a battle the player leaves.
    // A supply ship lost afloat joins the destroyed there, so DCM itself takes
    // her and her cargo from her side, with everything it does for a loss.
    internal static void BeforeLeave(object __0, object __1, object __2, out object[] __state)
    {
        __state = null;
        if (stopped) return;
        try
        {
            object state = simState.GetValue(__0);
            if (!(Of(state) is World w)) return;
            w.Sim = __0;
            List<SupplyPrizes.Afloat> ships;
            try { ships = Sea(); }
            catch (Exception ex)
            {
                // Another game build: the score goes on, no ship is taken over.
                if (!blind) { blind = true; Api.LogFailure("GCO score: ships taken over or abandoned cannot be read on this game build", ex); }
                return;
            }
            var byTag = ((IEnumerable)planUnits.GetValue(__1)).Cast<object>().Where(u => unitHull.GetValue(u) != null).GroupBy(u => (string)unitTagOf.GetValue(u)).ToDictionary(g => g.Key, g => g.First());
            ships.RemoveAll(s => !byTag.ContainsKey(s.Tag));
            object catalog = simCatalog.GetValue(__0);
            foreach (var s in ships)
            {
                object u = byTag[s.Tag], hull = unitHull.GetValue(u);
                s.Side = unitSide.GetValue(u) as string;
                s.Name = hullName.GetValue(hull) as string ?? "";
                string ini = unitIni.GetValue(u) as string ?? "";
                object convoy = unitForce.GetValue(u) is object force ? forceConvoy.GetValue(force) : null;
                object spec = shipOf.Invoke(catalog, new object[] { ini });
                s.Supply = ini.StartsWith("civ_", StringComparison.Ordinal) || convoy != null && (int)convoyEscort.GetValue(convoy) != (int)hullId.GetValue(hull) && !s.Armed ||
                    spec != null && ((bool)hasRole.Invoke(spec, new object[] { "Merchant" }) || (bool)hasRole.Invoke(spec, new object[] { "RAS" }));
            }
            var prizes = SupplyPrizes.Judge(ships);
            if (prizes.Count == 0) return;
            var gone = new HashSet<string>(prizes.Select(p => p.Ship.Tag));
            readDestroyed.SetValue(__2, new HashSet<string>(((ICollection<string>)readDestroyed.GetValue(__2) ?? new string[0]).Concat(gone)));
            foreach (var f in new[] { readAlive, readEnded, readDamage })
                if (f.GetValue(__2) is IEnumerable all) f.SetValue(__2, Without(all, f.FieldType.GetGenericArguments()[1], gone));
            __state = new[] { state, prizes };
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static object Without(IEnumerable all, Type value, HashSet<string> gone) =>
        typeof(WorldScore).GetMethod(nameof(Left), Api.All).MakeGenericMethod(value).Invoke(null, new object[] { all, gone });
    private static Dictionary<string, T> Left<T>(IEnumerable<KeyValuePair<string, T>> all, HashSet<string> gone) =>
        all.Where(p => !gone.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value);

    internal static void AfterLeave(object[] __state)
    {
        if (stopped || __state == null) return;
        try
        {
            object state = __state[0];
            if (!(Of(state) is World w)) return;
            string player = playerSide.GetValue(state) as string;
            foreach (var g in ((List<SupplyPrizes.Prize>)__state[1]).GroupBy(p => p.By))
            {
                var taken = g.Where(p => p.Taken).Select(p => p.Ship.Name).ToList();
                var left = g.Where(p => !p.Taken).Select(p => p.Ship.Name).ToList();
                lock (w) Watched(w, state, () => w.Score.Prizes(g.Key, taken.Count, left.Count, (DateTime)now.GetValue(state)));
                Join(w, state, g.Key, taken.Count);
                string whose = g.Key == player ? "enemy" : "of our";
                string Ships(int n) => n + " " + whose + (n == 1 ? " supply ship" : " supply ships");
                if (taken.Count > 0)
                    Tell(state, (g.Key == player ? "We boarded and took over " : "The enemy boarded and took over ") + Ships(taken.Count) + ": " + string.Join(", ", taken) + ". " +
                        (g.Key == player ? "Prizes fill gaps in our merchant fleet." : "Prizes fill gaps in the enemy's merchant fleet."), notice);
                if (left.Count > 0)
                    Tell(state, Ships(left.Count) + " abandoned by the crew, dead in the water: " + string.Join(", ", left) + ". Lost to " + (g.Key == player ? "the enemy" : "us") + " without being sunk.", notice);
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // A ship taken over fills a gap in the captor's merchant fleet, never more
    // than its lanes need.
    private static void Join(World w, object state, string side, int ships)
    {
        object flow = simFlow.GetValue(w.Sim), data = lanesData.GetValue(state);
        double room = (double)needOf.Invoke(flow, new object[] { side }) - (double)tonnageOf.Invoke(data, new object[] { side });
        double tonnes = Math.Min(room, ships * (double)merchantTonnage.Invoke(flow, new object[] { side }));
        if (tonnes > 0) addTonnage.Invoke(data, new object[] { side, tonnes });
    }

    // Deliveries and raids come inside Advance and need the sim's own lanes.
    internal static void BeforeAdvance(object __instance)
    {
        if (stopped) return;
        try { if (Of(simState.GetValue(__instance)) is World w) w.Sim = __instance; }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterAdvance(object __instance)
    {
        if (stopped) return;
        try
        {
            object state = simState.GetValue(__instance);
            if (!(Of(state) is World w)) return;
            var at = (DateTime)now.GetValue(state);
            lock (w)
            {
                if (WorldRules.Turn(state, w.Score, at) is string rules) Say(state, rules);
                // Reports every six hours, opinions and credits once a day.
                if (at >= w.Score.Watch) { w.Score.Watch = at.AddHours(6); if (w.Ports.Count > 0) Watch(w, state); }
                if (at.Date > w.Score.Day)
                {
                    // One pass however long the step: DCM itself steps in minutes.
                    w.Score.Day = at.Date;
                    if (w.Ports.Count > 0) { Watched(w, state, () => w.Score.NextDay(Flags(w, state))); Pay(w, state); Muster(w, state, at.Date); }
                }
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Friends -------------------------------------------------------------

    private static List<object> Groups(World w, object state)
    {
        object detection = simDetection.GetValue(w.Sim);
        return ((IEnumerable)taskForces.GetValue(state)).Cast<object>()
            .Where(t => (bool)atSea.GetValue(t, null) && forceConvoy.GetValue(t) == null && kindOf.Invoke(detection, new[] { t }).Equals(surface)).ToList();
    }

    // Each country with warships of one side only within sight of its ports.
    private static Dictionary<string, string> Flags(World w, object state)
    {
        var flags = new Dictionary<string, string>();
        foreach (object t in Groups(w, state))
        {
            string side = moverSide.GetValue(t) as string;
            foreach (string n in Near(w, moverPosition.GetValue(t), CampaignScore.FlagNm))
                flags[n] = flags.TryGetValue(n, out var other) && other != side ? "" : side;
        }
        return flags;
    }

    // Friendly countries report the enemy's surface groups off their coasts.
    private static void Watch(World w, object state)
    {
        var friends = w.Score.Sides.Keys.ToDictionary(s => s, s => new HashSet<string>(w.Score.Friends(s)));
        if (friends.Values.All(f => f.Count == 0)) return;
        object detection = simDetection.GetValue(w.Sim);
        foreach (object t in Groups(w, state))
        {
            string side = CampaignScore.Other(moverSide.GetValue(t) as string);
            string by = Near(w, moverPosition.GetValue(t), CampaignScore.ReportNm).FirstOrDefault(friends[side].Contains);
            if (by != null) datum.Invoke(detection, new[] { side, t, WorldSidesRules.Name(by) + "'s coast watch" });
        }
    }

    // Credits go the way DCM's own daily income goes. A Career commander's
    // points are those of the post, so a country's credits pass him by.
    private static void Pay(World w, object state)
    {
        var purse = (Dictionary<string, int>)points.GetValue(state);
        foreach (string side in w.Score.Sides.Keys)
        {
            int pay = w.Score.Pay(side);
            if (pay == 0 || !(bool)pays.Invoke(null, new[] { state, side }) || (bool)ownPoints.Invoke(null, new[] { state, side })) continue;
            purse[side] = (purse.TryGetValue(side, out int p) ? p : 0) + pay;
            if (side == playerSide.GetValue(state) as string)
                Tell(state, "Credits from friendly countries: +" + pay + " (" + CampaignScore.Listed(w.Score.Friends(side)) + ").", routine);
        }
    }

    // Who is about to join the war, who thinks better of it, and who joins now:
    // WorldNeutrals.cs brings those in at the next quiet moment.
    private static void Muster(World w, object state, DateTime day)
    {
        if (!WorldNeutrals.Joining) return;
        string player = playerSide.GetValue(state) as string;
        var was = w.Score.Ready.ToDictionary(p => p.Key, p => p.Value.Key);
        var due = w.Score.Muster(day, WorldNeutrals.May(state), out var ready, out var cooled);
        foreach (var g in ready.GroupBy(n => w.Score.Ready[n].Key))
        {
            string when = day.AddDays(CampaignScore.JoinDays).ToString("d MMMM", System.Globalization.CultureInfo.InvariantCulture), names = CampaignScore.Listed(g), verb = g.Count() == 1 ? " is" : " are";
            Tell(state, g.Key == player
                ? names + verb + " ready to join the war on our side, from " + when + " on, as long as we keep the goodwill."
                : names + verb + " ready to join the war on the enemy's side, from " + when + " on. Our warships off the coast, with none of the enemy's there, win goodwill back.", notice);
        }
        foreach (var g in cooled.GroupBy(n => was[n]))
            Tell(state, CampaignScore.Listed(g) + (g.Count() == 1 ? " stays" : " stay") + " out of the war after all" + (g.Key == player ? ", and will not join us for now." : ", and will not join the enemy for now."), notice);
        WorldNeutrals.Due(state, due);
    }

    // Tells the player of every country whose standing a change moved.
    private static void Watched(World w, object state, Action change)
    {
        string side = playerSide.GetValue(state) as string;
        if (side == null || !w.Score.Sides.ContainsKey(side)) { change(); return; }
        var before = w.Score.Opinions.Keys.ToDictionary(n => n, n => CampaignScore.Standing(w.Score.Opinion(n, side)));
        change();
        foreach (var g in before.Where(p => CampaignScore.Standing(w.Score.Opinion(p.Key, side)) != p.Value).GroupBy(p => CampaignScore.Standing(w.Score.Opinion(p.Key, side))))
        {
            var names = g.Select(p => p.Key).ToList();
            string now = g.Key == "neutral" ? "neutral" : g.Key == "friendly" || g.Key == "partner" ? g.Key == "partner" ? "our partner" : "friendly to us" : g.Key;
            Tell(state, CampaignScore.Listed(names) + (names.Count == 1 ? " is now " : " are now ") + now + "." + (g.Key == "friendly" ? " Expect credits and reports of enemy ships off the coast." : ""), notice);
        }
    }

    internal static DateTime Now(object state) => (DateTime)now.GetValue(state);
    internal static void Say(object state, string words) => Tell(state, words, notice);
    private static void Tell(object state, string words, object level) =>
        tell.Invoke(state, new[] { playerSide.GetValue(state), words, otherKind, level, null, 0 });

    // ---- Saved games -----------------------------------------------------------

    internal static void AfterWrite(object __0, ref string __result)
    {
        if (stopped || __result == null) return;
        try
        {
            if (!(Of(__0) is World w)) return;
            int end = __result.LastIndexOf('}');
            if (end < 0) return;
            string kept;
            lock (w) kept = WorldSidesRules.Json(w.Score.Save());
            __result = __result.Substring(0, end) + Key + kept + "}";
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterRead(string __0, object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            // To the brace that closes it: another mod's member may stand behind it (the Construction Extension writes its own).
            string kept = WorldFixedFleet.Member(__0, Key);
            if (kept == null) return; // begun without this feature: counted from here on
            CampaignScore score;
            try { score = CampaignScore.Load((Dictionary<string, object>)StormSidecar.ParseJson(kept)); }
            catch (Exception ex) { Api.LogFailure("GCO score of this save cannot be read; a new count begins", ex); return; }
            lock (worlds)
            {
                worlds.Remove(__result);
                worlds.Add(__result, new World { Score = score });
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- F11 ---------------------------------------------------------------------

    // Lines for World Operations' overview; "#" starts a heading.
    internal static List<string> Report(object state, string side)
    {
        var lines = new List<string>();
        if (!(Of(state) is World w) || side == null || !w.Score.Sides.ContainsKey(side)) return lines;
        lock (w)
        {
            var s = w.Score;
            string enemy = CampaignScore.Other(side);
            lines.Add("#CAMPAIGN SCORE  |  " + CampaignScore.Label(side).ToUpperInvariant() + " " + s.Points(side).ToString("N0") + "  |  " + CampaignScore.Label(enemy).ToUpperInvariant() + " " + s.Points(enemy).ToString("N0"));
            foreach (var p in s.Parts(side))
                if (Math.Round(p.Value) != 0) lines.Add(p.Key + "  |  " + CampaignScore.Signed(p.Value));
            lines.Add("Enemy supply ships are worth more afloat. Bring a warship within 2 nm of her, with none of hers within 20 nm, and she is taken over when you leave the battle: 40 more points. Crippled and left alone, she is abandoned: 20 more.");
            lines.Add("Counted since " + s.Since.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + ".");
            lines.AddRange(WorldNuclear.Report(state, side));
            lines.AddRange(WorldFixedFleet.Report(state, side));
            lines.AddRange(WorldBaseAccess.Report(state));
            if (s.Recent.Count > 0) { lines.Add("#WHAT COUNTED LATELY"); lines.AddRange(s.Recent); }
            lines.AddRange(WorldNeutrals.Report(state, side));
            if (s.Opinions.Count == 0) return lines;
            lines.Add("#NEUTRAL COUNTRIES  |  WHAT THEY THINK OF US, -100 TO +100");
            int pay = s.Pay(side);
            foreach (var g in s.Opinions.Keys.OrderByDescending(n => s.Opinion(n, side)).GroupBy(n => CampaignScore.Standing(s.Opinion(n, side))))
                lines.Add(char.ToUpperInvariant(g.Key[0]) + g.Key.Substring(1) + ": " + string.Join(", ", g.Select(n => WorldSidesRules.Name(n) + " " + CampaignScore.Signed(s.Opinion(n, side)))));
            lines.Add("From +40 a country reports enemy ships off its coast and sends credits (" + pay + " a day now; not in a Career). Sinking neutral ships costs its goodwill; warships off its ports, with no enemy there, win it.");
            if (WorldNeutrals.Joining)
            {
                foreach (var p in s.Ready)
                    lines.Add(WorldSidesRules.Name(p.Key) + " is ready to join " + (p.Value.Key == side ? "us" : "the enemy") + " from " + p.Value.Value.ToString("d MMMM", System.Globalization.CultureInfo.InvariantCulture) + " on.");
                lines.Add("A country at " + CampaignScore.Signed(CampaignScore.JoinAt) + " or more for " + CampaignScore.JoinDays + " days joins the war on our side, with its bases, ships and aircraft; at " + CampaignScore.Signed(-CampaignScore.JoinAt) + " it joins the enemy.");
            }
        }
        return lines;
    }
}
