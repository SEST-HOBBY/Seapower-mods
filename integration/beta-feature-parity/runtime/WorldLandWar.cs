using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Sest.RuntimeFixes;

// Global Command Operations' land war on Dynamic Campaign Mod's own
// (LandWarRules.cs has the rules and the texts). DCM fights it; four things
// are added, each through DCM's own means:
//
// 1. Named reinforcements arrive on the days the campaign gives them. DCM
//    counts a group's days from the moment its front opens and sends the first
//    division at that moment, so all thirteen of GCO's came within the first
//    hour. The start of the count is set before DCM looks at it. Kept in DCM's
//    own save record; a group that has begun to arrive is left as it is.
// 2. The next free division from the nation, of the kind and for the front the
//    player wishes. DCM raises it as it would its own next one, by its own
//    pace and rules; only the choice is the player's. Without a wish, in a
//    Career, for the computer's side or where the wish cannot be met, DCM
//    chooses. Expanded Ground Forces buys divisions besides and leaves these
//    alone; a mod that takes them over itself is left to do so.
// 3. American divisions embark in the United States. DCM takes a nation's
//    first main base by name, which for the US is Bahrain. An army with a front
//    of its own is raised for that front only (LandWarRules.Serves).
// 4. What the Land war page of F11 shows. It only reads, and only what the
//    player may know: DCM's own Fronts report, with its fog of war.
//
// 1 to 3 act in GCO only. WorldLandWar=0 turns all four off.
internal static class WorldLandWar
{
    private const string HarmonyId = "io.github.sest-hobby.world-land-war";
    private const string Core = "DynamicCampaignMod.Core.";

    private static bool stopped, pageTold;
    private static FieldInfo state, fronts, hour, theatres, theatreKey, theatreCells, needTheatre, definition, definitionId, frontRecords, reinforcements, production, playerSide, mode;
    private static FieldInfo groupName, groupSide, groupNation, groupFrom, groupCount, groupDays, regionId, waveFrom, arrived, openedAt, keyId, keyHeld, progress, made, map, cells, centre, lon, baseId, baseKind, baseNation, basesOf;
    private static MethodInfo keyOf, frontOf, held, rankedNeeds, produced, produceFor, capFactor, productionDays, ownerOf, baseOf;
    private static Type groupState;
    private static double aim = double.NaN; // longitude of the front a division is being raised for

    internal static void Start(Assembly native) => DcmAttach.When(native, "the GCO land war", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO land war stopped; Dynamic Campaign Mod's own rules apply", ex);
    }

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO land war") is string refused)
        {
            Api.Log("GCO land war not installed: " + refused);
            return;
        }
        Type D(string name) => Api.Type(a, Core + name);
        Type battle = D("Sim.LandBattle"), land = D("Sim.LandFronts"), campaign = D("State.CampaignState"), plan = D("Data.CampaignDefinition"), record = D("State.FrontState"),
            region = D("Data.LandRegionDefinition"), group = D("Data.FrontReinforcementDefinition"), place = D("Data.BaseDefinition"), text = typeof(string), date = typeof(DateTime), none = typeof(void);
        groupState = D("State.FrontReinforcementState");
        Type Nested(Type t, string name) => t.GetNestedType(name, Api.All) ?? throw new MissingMemberException(t.FullName, name);
        Type theatre = Nested(battle, "Theatre"), need = Nested(battle, "FrontNeed"), key = Nested(land, "FrontKey");
        FieldInfo F(Type t, string name, Type type = null) => WorldScore.F(t, name, type);

        state = F(battle, "_state", campaign); fronts = F(battle, "_f", land); hour = F(battle, "_hour", date); theatres = F(battle, "Theatres");
        theatreKey = F(theatre, "Key", key); theatreCells = F(theatre, "Cells", typeof(List<int>)); needTheatre = F(need, "Theatre", theatre);
        definition = F(campaign, "Definition", plan); definitionId = F(plan, "id", text); basesOf = F(plan, "bases"); playerSide = F(campaign, "PlayerSideId", text); mode = F(campaign, "Mode");
        frontRecords = F(campaign, "Fronts", record); reinforcements = F(record, "Reinforcements"); production = F(record, "Production");
        groupName = F(group, "name", text); groupSide = F(group, "side", text); groupNation = F(group, "nation", text); groupFrom = F(group, "from", text); groupCount = F(group, "count", typeof(int)); groupDays = F(group, "days", typeof(double));
        regionId = F(region, "id", text); waveFrom = F(groupState, "WaveFrom", date); arrived = F(groupState, "Arrived", typeof(int)); openedAt = F(D("State.LandFrontState"), "OpenedAt", date);
        keyId = F(key, "Id", text); keyHeld = F(key, "Held", typeof(int[])); progress = F(D("State.ProductionState"), "Progress", typeof(double)); made = F(D("State.ProductionState"), "Made", typeof(int));
        map = land.GetField("Map", Api.All); cells = map == null ? null : F(map.FieldType, "Cells"); centre = F(D("Sim.LandCell"), "Centre"); lon = F(centre.FieldType, "Lon", typeof(double));
        baseId = F(place, "id", text); baseKind = F(place, "kind"); baseNation = F(place, "nation", text);
        if (cells == null || !typeof(IDictionary).IsAssignableFrom(reinforcements.FieldType) || !typeof(IDictionary).IsAssignableFrom(production.FieldType) || !typeof(IList).IsAssignableFrom(cells.FieldType))
            throw new MissingMemberException("captured land map, reinforcement and production records");

        keyOf = Api.Method(land, "Key", key, text); frontOf = Api.Method(record, "Front", openedAt.DeclaringType, text);
        held = Api.Method(battle, "Held", typeof(bool), theatre);
        rankedNeeds = Api.Method(battle, "RankedNeeds", typeof(List<>).MakeGenericType(need), text);
        produced = Api.Method(battle, "Produced", typeof(bool), text, text, text, theatre, typeof(int));
        produceFor = Api.Method(battle, "ProduceFor", none, text, typeof(int), typeof(int));
        capFactor = Api.Method(battle, "CapFactor", typeof(double), typeof(int), typeof(int)); productionDays = Api.Method(battle, "ProductionDays", typeof(double), text);
        ownerOf = Api.Method(campaign, "OwnerOf", text, text); baseOf = Api.Method(campaign, "Base", place, text);
        var wave = Api.Method(battle, "Wave", none, region, group);
        var homePort = Api.Method(battle, "HomePort", place, group);

        Api.Hooks(wave, typeof(WorldLandWar), nameof(BeforeWave), null, HarmonyId);
        Api.Hooks(produceFor, typeof(WorldLandWar), nameof(BeforeProduceFor), null, HarmonyId);
        Api.Hooks(produced, typeof(WorldLandWar), nameof(BeforeProduced), null, HarmonyId, nameof(AfterProduced));
        Api.Postfix(homePort, typeof(WorldLandWar), nameof(AfterHomePort), HarmonyId);
        Api.Log("GCO land war installed: named reinforcements arrive on their days, the player chooses the next free division (F11, Land war), American divisions embark at home");
    }

    private static bool Gco(object campaign) => !stopped && campaign != null && GcoCampaigns.Is(definitionId.GetValue(definition.GetValue(campaign)) as string);

    // ---- Named reinforcements ----------------------------------------------

    internal static void BeforeWave(object __instance, object __0, object __1)
    {
        try
        {
            object campaign = state.GetValue(__instance);
            if (!Gco(campaign)) return;
            object records = frontRecords.GetValue(campaign), key = keyOf.Invoke(fronts.GetValue(__instance), new[] { regionId.GetValue(__0) });
            var all = (IDictionary)reinforcements.GetValue(records);
            string name = (string)groupName.GetValue(__1);
            object mine = all.Contains(name) ? all[name] : null;
            if (mine != null && ((int)arrived.GetValue(mine) > 0 || (DateTime)waveFrom.GetValue(mine) != default)) return;
            // DCM's own conditions for a group to begin: both sides on the front, and the front not held back.
            if (key == null || ((int[])keyHeld.GetValue(key)).Count(h => h > 0) < 2) return;
            object at = ((IEnumerable)theatres.GetValue(__instance)).Cast<object>().FirstOrDefault(t => ReferenceEquals(theatreKey.GetValue(t), key));
            if (at == null || (bool)held.Invoke(__instance, new[] { at })) return;
            if (mine == null) all[name] = mine = Activator.CreateInstance(groupState, true);
            waveFrom.SetValue(mine, LandWarRules.CountFrom(Opening(records, (string)regionId.GetValue(__0), (DateTime)hour.GetValue(__instance)), (double)groupDays.GetValue(__1), (int)groupCount.GetValue(__1)));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static DateTime Opening(object records, string region, DateTime now)
    {
        object front = frontOf.Invoke(records, new object[] { region });
        var opened = front == null ? default : (DateTime)openedAt.GetValue(front);
        return opened == default || opened > now ? now : opened;
    }

    // ---- The next free division --------------------------------------------

    // Why the player's wish does not count in this campaign, or null.
    private static string Closed(object campaign)
    {
        if (mode.GetValue(campaign).ToString() != "TheatreCommander") return "In a Career the army decides which divisions it raises.";
        var others = Harmony.GetPatchInfo(produceFor)?.Owners.Concat(Harmony.GetPatchInfo(produced)?.Owners ?? Enumerable.Empty<string>()).Any(o => o != HarmonyId);
        return others == true ? "Another mod decides which divisions are raised." : null;
    }

    internal static bool BeforeProduceFor(object __instance, string __0, int __1, int __2)
    {
        try
        {
            object campaign = state.GetValue(__instance);
            if (!Gco(campaign) || __0 != (string)playerSide.GetValue(campaign)) return true;
            var wish = WorldScore.ScoreOf(campaign)?.Land;
            if (wish == null || !wish.Set) return true;
            var records = (IDictionary)production.GetValue(frontRecords.GetValue(campaign));
            if (!records.Contains(__0)) return true;
            object mine = records[__0];
            double ready = (double)progress.GetValue(mine) + Step(__0, __1, __2);
            if (ready < 1 || Closed(campaign) != null) return true;
            string seen = null;
            foreach (object at in ((IEnumerable)rankedNeeds.Invoke(__instance, new object[] { __0 })).Cast<object>().Select(n => needTheatre.GetValue(n)).Distinct())
            {
                string id = (string)keyId.GetValue(theatreKey.GetValue(at));
                if (wish.Front != null && wish.Front != id || (bool)held.Invoke(__instance, new[] { at })) continue;
                seen = id;
                if (!(bool)produced.Invoke(__instance, new[] { __0, wish.Nation, wish.Type, at, 1 })) continue;
                progress.SetValue(mine, Math.Min(ready, 1) - LandWish.Cost(wish.Type));
                wish.Unsent = null;
                return false;
            }
            wish.Unsent = seen == null ? "That front needs no division now, so the last one was raised in turn."
                : "No way there for a division from " + WorldSidesRules.Name(wish.Nation) + " now, so the last one was raised in turn.";
        }
        catch (Exception ex) { Stop(ex); }
        return true;
    }

    private static double Step(string side, int living, int ceiling) =>
        (double)capFactor.Invoke(null, new object[] { living, ceiling }) / (24 * (double)productionDays.Invoke(null, new object[] { side }));

    // ---- Ports of embarkation -----------------------------------------------

    // False: this nation's army does not serve on that front; DCM asks the next nation.
    internal static bool BeforeProduced(object __instance, string __1, object __3, ref bool __result)
    {
        aim = double.NaN;
        try
        {
            if (!Gco(state.GetValue(__instance))) return true;
            if (!LandWarRules.Serves(__1, (string)keyId.GetValue(theatreKey.GetValue(__3)))) return __result = false;
            var line = (List<int>)theatreCells.GetValue(__3);
            if (line.Count > 0) aim = (double)lon.GetValue(centre.GetValue(((IList)cells.GetValue(map.GetValue(fronts.GetValue(__instance))))[line[line.Count / 2]]));
        }
        catch (Exception ex) { Stop(ex); }
        return true;
    }

    // A finalizer, so that a fault in DCM's own code cannot leave the front behind.
    internal static void AfterProduced() => aim = double.NaN;

    internal static void AfterHomePort(object __instance, object __0, ref object __result)
    {
        if (double.IsNaN(aim) || __result == null) return;
        try
        {
            if (!string.IsNullOrEmpty(groupFrom.GetValue(__0) as string) || !(LandWarRules.Embark(groupNation.GetValue(__0) as string, aim) is string[] ports)) return;
            object campaign = state.GetValue(__instance);
            foreach (string id in ports)
                if (baseOf.Invoke(campaign, new object[] { id }) is object port && (string)ownerOf.Invoke(campaign, new object[] { id }) == (string)groupSide.GetValue(__0)) { __result = port; return; }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- The page -------------------------------------------------------------

    // Changes once a campaign hour, with the wish and with the divisions.
    internal static string Signature(object campaign)
    {
        if (campaign == null || frontRecords == null || !(frontRecords.GetValue(campaign) is object records)) return "";
        var wish = WorldScore.ScoreOf(campaign)?.Land;
        return ((DateTime)Get(records, "SteppedThrough")).Ticks + "|" + Count(records, "Divisions") + "|" + Count(records, "Voyages") + "|" + Count(records, "Threats") + "|" + Count(campaign, "FrontSupports") +
            "|" + wish?.Nation + "|" + wish?.Type + "|" + wish?.Front + "|" + wish?.Unsent;
    }

    // The page's data for the player's side, or null with the reason.
    internal static LandWarRules.Picture Read(object sim, out string reason)
    {
        reason = "The land war page is off (WorldLandWar=0) or Dynamic Campaign Mod's version is not one it was made for.";
        if (stopped || state == null) return null;
        try
        {
            object land = Get(sim, "Fronts"), campaign = Get(sim, "State");
            if (land == null || !(bool)Get(land, "On")) { reason = "No land war in this campaign."; return null; }
            return Read(sim, campaign, land, Get(land, "Battle"), (string)playerSide.GetValue(campaign));
        }
        catch (Exception ex)
        {
            if (!pageTold) { pageTold = true; Api.LogFailure("Land war page not read", ex); }
            reason = "The land war could not be read; the reason is in the log.";
            return null;
        }
    }

    private static LandWarRules.Picture Read(object sim, object campaign, object land, object battle, string side)
    {
        object records = frontRecords.GetValue(campaign), plan = definition.GetValue(campaign), supports = Get(sim, "Supports");
        string enemy = Each(plan, "sides").Select(s => (string)Get(s, "id")).First(s => s != side);
        var now = (DateTime)Get(campaign, "Now");
        string Base(string id) => baseOf.Invoke(campaign, new object[] { id ?? "" }) is object b ? (string)Get(b, "name") : id;
        string Supplier(string id) => baseOf.Invoke(campaign, new object[] { id }) is object b && Get(b, "supplyFrom") is string from && from != "" ? Base(from) : null;
        var p = new LandWarRules.Picture { Now = now, Called = WorldSidesRules.Name, Divisions = Each(records, "Divisions").Count(d => (string)Get(d, "SideId") == side) };

        object recce = Call(Get(sim, "Detection"), "RecceOf", side);
        object view = Static(sim, "Sim.FrontReadout", "Fronts", sim, side, recce);
        var keys = Each(land, "Keys").ToList();
        var keyAt = (IList)Get(land, "KeyOf");
        // A mod that gives the air support orders sets how many aircraft count, too.
        int airCounts = Harmony.GetPatchInfo(Named(supports.GetType(), "OrderOn", 2))?.Owners.Any() == true ? 0 : LandWarRules.AirFull;
        var contact = ((List<int>)Call(land, "ContactCells")).GroupBy(i => Convert.ToInt32(keyAt[i])).ToDictionary(g => (string)Get(keys[g.Key], "Id"), g => g.ToList());
        foreach (object k in keys) p.Names[(string)Get(k, "Id")] = (string)Get(k, "Name");
        foreach (object row in Each(view, "Fighting"))
        {
            string id = (string)Get(row, "Id");
            object region = Get(keyOf.Invoke(land, new object[] { id }), "Region");
            object ours = Call(land, "SupplySources", contact[id], side), theirs = Call(land, "SupplySources", contact[id], enemy), order = Call(supports, "OrderOn", side, id);
            p.Fronts.Add(new LandWarRules.Front
            {
                Id = id, Name = (string)Get(row, "Name"), OursToAttack = region != null && (string)Get(region, "attacker") == side, Posture = Call(battle, "PostureOf", id, side).ToString(),
                Ground = (double)Get(row, "Share"), Supply = (double)Call(battle, "SupplyOf", id, side), Overland = Math.Max(0, (double)Get(ours, "Item1")),
                Taken = (int)Call(records, "CellsTaken", id, side, now.AddHours(-24)), Lost = (int)Call(records, "CellsTaken", id, enemy, now.AddHours(-24)),
                Ours = (string)Get(row, "OurDivisions"), Theirs = (string)Get(row, "TheirDivisions"), Threats = Each(row, "Threats").Cast<string>().ToList(),
                Ports = Each(ours, "Item3").Select(x => new LandWarRules.Port { Name = Base((string)Get(x, "Item1")), Brings = (double)Get(x, "Item2"), From = Supplier((string)Get(x, "Item1")) }).ToList(),
                // By name, as DCM names them in the fog of war: what each brings is not known to us.
                TheirPorts = Each(theirs, "Item3").Select(x => Base((string)Get(x, "Item1"))).OrderBy(n => n, StringComparer.Ordinal).ToList(),
                AirOrder = order != null, AirUntil = order == null ? default : LandWarRules.AirEnd(now, (DateTime)Get(order, "Deadline")), Aircraft = (int)Call(supports, "OnIt", id, null), AirCounts = airCounts,
                AirReach = (bool)Call(supports, "CouldReach", id, side, All(supports, 2), All(supports, 3))
            });
        }
        p.Quiet = Each(view, "Quiet").Cast<string>().ToList();

        foreach (object region in Each(plan, "Regions"))
            foreach (object g in Each(region, "reinforcements").Where(g => (string)groupSide.GetValue(g) == side && (bool)Get(g, "wave")))
            {
                var all = (IDictionary)reinforcements.GetValue(records);
                string name = (string)groupName.GetValue(g), at = (string)regionId.GetValue(region);
                object mine = all.Contains(name) ? all[name] : null;
                int count = (int)groupCount.GetValue(g), there = mine == null ? 0 : (int)arrived.GetValue(mine);
                double days = (double)groupDays.GetValue(g);
                var from = mine == null ? default : (DateTime)waveFrom.GetValue(mine);
                bool open = from != default || contact.ContainsKey(at);
                if (from == default) from = LandWarRules.CountFrom(Opening(records, at, now), days, count);
                var next = LandWarRules.Arrives(from, days, count, there + 1);
                p.Groups.Add(new LandWarRules.Group { Name = name, Front = (string)Get(region, "name"), Arrived = there, Count = count, Next = next, Open = open, After = days / Math.Max(1, count), Waiting = open && next < now.AddHours(-1) });
            }

        var forces = Each(campaign, "TaskForces").ToList();
        foreach (object v in Each(records, "Voyages").Where(v => (string)Get(Get(v, "Division"), "SideId") == side))
        {
            int ship = (int)Get(v, "GroupId");
            object group = ship == 0 ? null : forces.FirstOrDefault(f => (int)Get(f, "Id") == ship), to = baseOf.Invoke(campaign, new[] { Get(v, "ToBaseId") ?? "" });
            double nm = -1;
            if (group != null && to != null) { object at = Get(group, "Position"); nm = WorldScore.Miles((double)Get(at, "Lat"), (double)Get(at, "Lon"), (double)Get(to, "lat"), (double)Get(to, "lon")); }
            p.AtSea.Add(new LandWarRules.Voyage { Division = (string)Get(Get(v, "Division"), "Name"), From = Base((string)Get(v, "FromBaseId")), To = Get(v, "BeachCellId") != null ? "a beach near " + Base((string)Get(v, "ToBaseId")) : Base((string)Get(v, "ToBaseId")), Convoy = group == null ? null : (string)Get(group, "Name"), Nm = nm, Loading = ship == 0 });
        }

        p.Every = (double)productionDays.Invoke(null, new object[] { side });
        var mix = Each(battle, "ProductionMix", side).Select(x => new KeyValuePair<string, string>((string)Get(x, "Item1"), (string)Get(x, "Item2"))).ToList();
        var raised = (IDictionary)production.GetValue(records);
        if (mix.Count > 0 && raised.Contains(side))
        {
            p.HoursToNext = Math.Max(0, 1 - (double)progress.GetValue(raised[side])) * 24 * p.Every;
            var turn = mix[(int)made.GetValue(raised[side]) % mix.Count];
            p.InTurn = WorldSidesRules.Name(turn.Key) + ", " + turn.Value;
        }
        if (!Gco(campaign) || mix.Count == 0) return p;
        p.Wish = WorldScore.ScoreOf(campaign)?.Land;
        p.WishClosed = Closed(campaign);
        var kinds = Each(plan, "divisionTemplates").GroupBy(t => (string)Get(t, "nation")).ToDictionary(g => g.Key, g => (IList<string>)LandWish.Kinds.Select(k => k.Key).Where(k => g.Any(t => (string)Get(t, "type") == k)).ToList());
        var harbours = new HashSet<string>(Each(plan, "bases").Where(b => baseKind.GetValue(b).ToString() == "NavalBase" && (string)ownerOf.Invoke(campaign, new[] { baseId.GetValue(b) }) == side).Select(b => (string)baseNation.GetValue(b)));
        object own = Each(plan, "sides").First(s => (string)Get(s, "id") == side);
        p.Nations = ((List<string>)Get(own, "nations")).Where(n => kinds.TryGetValue(n, out var k) && k.Count > 0 && (harbours.Contains(n) || ((int[])Call(battle, "HomeCells", n)).Length > 0)).OrderBy(WorldSidesRules.Name, StringComparer.Ordinal).ToList();
        p.Kinds = n => kinds[n];
        p.OpenFronts = p.Fronts.Select(f => f.Id).ToList();
        return p;
    }

    // ---- Reading DCM's members by name ----------------------------------------

    private static readonly Dictionary<string, Func<object, object>> getters = new Dictionary<string, Func<object, object>>();
    private static readonly Dictionary<string, MethodInfo> methods = new Dictionary<string, MethodInfo>();

    private static object Get(object of, string name)
    {
        string key = of.GetType().FullName + ":" + name;
        if (!getters.TryGetValue(key, out var get))
        {
            for (Type t = of.GetType(); t != null && get == null; t = t.BaseType)
                if (t.GetField(name, Api.All | BindingFlags.DeclaredOnly) is FieldInfo f) get = f.GetValue;
                else if (t.GetProperty(name, Api.All | BindingFlags.DeclaredOnly) is PropertyInfo q) get = x => q.GetValue(x, null);
            getters[key] = get ?? throw new MissingMemberException(of.GetType().FullName, name);
        }
        return get(of);
    }

    private static MethodInfo Named(Type t, string name, int parameters)
    {
        string key = t.FullName + ":" + name + ":" + parameters;
        if (!methods.TryGetValue(key, out var m))
            methods[key] = m = t.GetMethods(Api.All).Where(x => x.Name == name && x.GetParameters().Length == parameters).OrderBy(x => x.GetParameters().Length > 0 && x.GetParameters()[0].ParameterType != typeof(string)).FirstOrDefault() ?? throw new MissingMethodException(t.FullName, name);
        return m;
    }

    private static object Call(object on, string method, params object[] args) => Named(on.GetType(), method, args.Length).Invoke(on, args);
    private static object Static(object near, string type, string method, params object[] args) => Named(Api.Type(near.GetType().Assembly, Core + type), method, args.Length).Invoke(null, args);
    private static IEnumerable<object> Each(object of, string name) => ((IEnumerable)Get(of, name))?.Cast<object>() ?? Enumerable.Empty<object>();
    private static IEnumerable<object> Each(object on, string method, string side) => ((IEnumerable)Call(on, method, side)).Cast<object>();
    private static int Count(object of, string name) => (Get(of, name) as ICollection)?.Count ?? 0;

    // A test that everything passes, for the nth parameter of CouldReach.
    private static object All(object supports, int nth)
    {
        Type test = Named(supports.GetType(), "CouldReach", 4).GetParameters()[nth].ParameterType;
        return Delegate.CreateDelegate(test, typeof(WorldLandWar).GetMethod(nameof(Any), Api.All).MakeGenericMethod(test.GetGenericArguments()[0]));
    }
    private static bool Any<T>(T one) => true;
}
