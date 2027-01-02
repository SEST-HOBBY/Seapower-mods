using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// Global Command Operations' airlift, and the ships of the computer's landings.
//
// 1. Airfields. Dynamic Campaign Mod gives a depot transports only when an air
//    base names the depot as its "port"; that also makes the air base draw its
//    supply from the port, fall with it and share its place on the map. GCO's
//    air stations are bases of their own, so 51 of its 53 depots had no
//    airlift. Where DCM finds no airfield, an air station that is a depot now
//    keeps its transports itself, and a harbour's stand at the nearest airfield
//    of its side (Order). What they load comes from that field and the depot.
// 2. Campaigns begun before this get the transports once, as a new campaign
//    does at its start; DCM forms them on the first day only. An entry in
//    DCM's own list of bought airlifts (0 bought) marks a depot as served.
// 3. DCM removes every squadron of a transport type that belongs to no depot,
//    also one the player has just bought. The player's join the airlift of the
//    nearest depot of theirs instead. On the first day DCM replaces those the
//    campaign file places with the depots' own, and that is left as it is.
// 4. The computer's landings take the class of all it could buy that wastes
//    least room; they are kept to classes GCO's navies have in service
//    (integration/world-sandbox/landings_airlift.py has the troops of each).
// 5. A Career's commander of a single task force is not shown landing ships at
//    all: DCM keeps them for a task group and up. In GCO he can ask for them,
//    so that a port across the water can be taken from any start. Their place
//    on the ladder is the campaign's (landings_airlift.py, STAGES).
//
// Only in GCO. Any fault leaves DCM's own rule.
internal static class WorldLift
{
    private const string HarmonyId = "io.github.sest-hobby.world-lift";
    private const double Beside = 60, Overland = 750, Allied = 350;   // nm

    private static bool stopped, forming;
    private static FieldInfo state, definition, definitionId, bases, forces, forceUnits, formed, bought, squadrons;
    private static FieldInfo baseId, baseName, baseNation, baseKind, basePort, baseLat, baseLon;
    private static FieldInfo squadronName, squadronSide, squadronBase, squadronDepot, squadronNation, airframes, unitIni;
    private static MethodInfo ownerOf, isDepot, isPlayer, fieldOf, wanted, form, flying, isTransport;
    // FoldOld runs at every step of the campaign clock and looks at every squadron.
    private static Func<object, object> depotOf, planesOf, unitOf;
    private static HashSet<string> afloat;

    internal static void Start(Assembly native) =>
        DcmAttach.When(native, "the GCO airlift", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO airlift stopped; Dynamic Campaign Mod's own airlift rules apply", ex);
    }

    private static FieldInfo F(Type t, string name, Type type = null)
    {
        var f = t.GetField(name, Api.All);
        if (f == null || type != null && f.FieldType != type) throw new MissingFieldException(t.FullName, name);
        return f;
    }

    private static Func<object, object> Getter(FieldInfo f)
    {
        var x = Expression.Parameter(typeof(object));
        return Expression.Lambda<Func<object, object>>(Expression.Convert(Expression.Field(Expression.Convert(x, f.DeclaringType), f), typeof(object)), x).Compile();
    }

    internal static void Install(Assembly a)
    {
        var airlift = a.GetType("DynamicCampaignMod.Core.Sim.Airlift", true);
        var campaign = a.GetType("DynamicCampaignMod.Core.State.CampaignState", true);
        var squadron = a.GetType("DynamicCampaignMod.Core.State.Squadron", true);
        var airframe = a.GetType("DynamicCampaignMod.Core.State.Airframe", true);
        var plan = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        var place = a.GetType("DynamicCampaignMod.Core.Data.BaseDefinition", true);
        var force = a.GetType("DynamicCampaignMod.Core.Data.ForceDefinition", true);
        var landings = a.GetType("DynamicCampaignMod.Core.AI.EnemyLandings", true);

        state = F(airlift, "_state", campaign);
        definition = campaign.GetField("Definition", Api.All) ?? throw new MissingFieldException(campaign.FullName, "Definition");
        formed = F(campaign, "AirliftFleets", typeof(bool));
        bought = F(campaign, "AirliftsBought", typeof(Dictionary<string, int>));
        squadrons = F(campaign, "Squadrons");
        definitionId = F(plan, "id", typeof(string));
        bases = F(plan, "bases");
        forces = F(plan, "forces");
        forceUnits = F(force, "units", typeof(List<string>));
        baseId = F(place, "id", typeof(string)); baseName = F(place, "name", typeof(string)); baseNation = F(place, "nation", typeof(string));
        baseKind = F(place, "kind"); basePort = F(place, "port", typeof(string));
        baseLat = F(place, "lat", typeof(double)); baseLon = F(place, "lon", typeof(double));
        squadronName = F(squadron, "Name", typeof(string)); squadronSide = F(squadron, "SideId", typeof(string));
        squadronBase = F(squadron, "BaseId", typeof(string)); squadronDepot = F(squadron, "AirliftOf", typeof(string)); squadronNation = F(squadron, "Nation", typeof(string));
        airframes = F(squadron, "Airframes"); unitIni = F(airframe, "UnitIni", typeof(string));
        if (!typeof(IList).IsAssignableFrom(squadrons.FieldType) || !typeof(IList).IsAssignableFrom(airframes.FieldType) ||
            !typeof(IEnumerable).IsAssignableFrom(bases.FieldType) || !typeof(IEnumerable).IsAssignableFrom(forces.FieldType))
            throw new MissingMemberException("captured squadrons, airframes, bases and forces as lists");

        depotOf = Getter(squadronDepot); planesOf = Getter(airframes); unitOf = Getter(unitIni);

        ownerOf = Api.Method(campaign, "OwnerOf", typeof(string), typeof(string));
        isDepot = Api.Method(campaign, "IsDepot", typeof(bool), place);
        isPlayer = Api.Method(campaign, "IsPlayerSide", typeof(bool), typeof(string));
        fieldOf = Api.Method(airlift, "FieldOfDepot", place, place);
        wanted = Api.Method(airlift, "Wanted", typeof(int), place);
        form = Api.Method(airlift, "FormFleet", squadron, place, typeof(string), typeof(int), typeof(bool));
        flying = Api.Method(airlift, "Flying", typeof(bool), squadron);
        isTransport = Api.Method(airlift, "IsTransport", typeof(bool), plan, typeof(string));
        var sources = Api.Method(airlift, "Sources", typeof(IEnumerable<string>), squadron);
        var formAll = Api.Method(airlift, "FormFleets", typeof(void));
        var fold = Api.Method(airlift, "FoldOld", typeof(void));
        var liftClass = Api.Method(landings, "LiftClass", typeof(string), typeof(IEnumerable<string>), typeof(int), typeof(Func<string, int>));

        // The depot's own stock first: without it a fleet would have nothing to load.
        Api.Postfix(sources, typeof(WorldLift), nameof(AfterSources), HarmonyId);
        Api.Hooks(formAll, typeof(WorldLift), nameof(BeforeFormFleets), nameof(AfterFormFleets), HarmonyId);
        Api.Hooks(fold, typeof(WorldLift), nameof(BeforeFoldOld), null, HarmonyId);
        Api.Postfix(fieldOf, typeof(WorldLift), nameof(AfterFieldOfDepot), HarmonyId);
        Api.Hooks(liftClass, typeof(WorldLift), nameof(BeforeLiftClass), null, HarmonyId);
        var admiralty = a.GetType("DynamicCampaignMod.Core.Sim.Admiralty", true);
        var groundType = a.GetType("DynamicCampaignMod.Core.Data.GroundDefinition", true);
        asker = F(admiralty, "_state", campaign); ground = F(plan, "ground", groundType); lift = F(groundType, "lift", typeof(Dictionary<string, int>));
        Api.Postfix(Api.Method(admiralty, "Barred", typeof(bool), typeof(string)), typeof(WorldLift), nameof(AfterBarred), HarmonyId);
        Api.Log("GCO airlift installed: every depot with an airfield of its side in reach keeps transports; computer landings use classes in service; a captain can ask for landing ships");
    }

    // ---- Airfields --------------------------------------------------------

    private sealed class Known
    {
        internal readonly Dictionary<string, object[]> Fields = new Dictionary<string, object[]>(StringComparer.Ordinal);
        internal readonly Dictionary<string, bool> Transports = new Dictionary<string, bool>(StringComparer.Ordinal);
    }

    private static readonly ConditionalWeakTable<object, Known> known = new ConditionalWeakTable<object, Known>();

    private static bool Gco(object airlift, out object campaign, out object plan)
    {
        campaign = plan = null;
        if (stopped) return false;
        campaign = state.GetValue(airlift);
        plan = campaign == null ? null : definition.GetValue(campaign);
        return plan != null && GcoCampaigns.Is(definitionId.GetValue(plan) as string);
    }

    private static bool AirBase(object b) => baseKind.GetValue(b).ToString() == "AirBase";
    private static string Owner(object campaign, string id) => ownerOf.Invoke(campaign, new object[] { id }) as string;

    // Great circle, as DCM's GeoPoint.DistanceNm.
    private static double Nm(object a, object b)
    {
        double Rad(FieldInfo f, object x) => (double)f.GetValue(x) * Math.PI / 180;
        double la = Rad(baseLat, a), lb = Rad(baseLat, b), dLat = lb - la, dLon = Rad(baseLon, b) - Rad(baseLon, a);
        double h = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(la) * Math.Cos(lb) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * 3440.065 * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    // Which airfield would keep a harbour's transports: one beside it, the own
    // nation's before an ally's; else the nation's nearest, by road and rail;
    // else an ally's nearest. Who holds it is asked at each use.
    private static object[] Order(object plan, object depot)
    {
        if (AirBase(depot)) return new[] { depot };
        string nation = baseNation.GetValue(depot) as string;
        return ((IEnumerable)bases.GetValue(plan)).Cast<object>().Where(b => b != null && AirBase(b))
            .Select(b => new { Base = b, Nm = Nm(depot, b), Own = baseNation.GetValue(b) as string == nation })
            .Select(x => new { x.Base, x.Nm, Rank = x.Nm <= Beside ? (x.Own ? 0 : 1) : x.Own && x.Nm <= Overland ? 2 : !x.Own && x.Nm <= Allied ? 3 : 4 })
            .Where(x => x.Rank < 4).OrderBy(x => x.Rank).ThenBy(x => x.Nm).Select(x => x.Base).ToArray();
    }

    internal static void AfterFieldOfDepot(object __instance, object __0, ref object __result)
    {
        if (__result != null || __0 == null) return;
        try
        {
            if (!Gco(__instance, out var campaign, out var plan)) return;
            string id = (string)baseId.GetValue(__0), side = Owner(campaign, id);
            if (side == null) return;
            var fields = known.GetOrCreateValue(plan).Fields;
            if (!fields.TryGetValue(id, out var order)) fields[id] = order = Order(plan, __0);
            __result = order.FirstOrDefault(b => Owner(campaign, (string)baseId.GetValue(b)) == side);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterSources(object __instance, object __0, ref IEnumerable<string> __result)
    {
        if (__0 == null || __result == null) return;
        try
        {
            if (!(squadronDepot.GetValue(__0) is string depot) || !Gco(__instance, out var campaign, out _)) return;
            if (Owner(campaign, depot) != (string)squadronSide.GetValue(__0)) return;
            var own = __result.ToList();
            if (!own.Contains(depot)) own.Add(depot);
            __result = own;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Transports -------------------------------------------------------

    internal static void BeforeFormFleets(object __instance, ref bool __state)
    {
        try
        {
            __state = forming = false;
            if (!Gco(__instance, out var campaign, out var plan)) { afloat = null; return; }
            afloat = new HashSet<string>(((IEnumerable)forces.GetValue(plan)).Cast<object>()
                .SelectMany(f => (List<string>)forceUnits.GetValue(f) ?? new List<string>()).Select(u => u.Trim().Split(' ')[0]), StringComparer.Ordinal);
            __state = (bool)formed.GetValue(campaign);
            forming = !__state;
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterFormFleets(object __instance, bool __state)
    {
        try
        {
            forming = false;
            if (!Gco(__instance, out var campaign, out var plan)) return;
            var all = ((IEnumerable)bases.GetValue(plan)).Cast<object>().Where(b => b != null).ToList();
            var tied = new HashSet<string>(all.Where(AirBase).Select(b => basePort.GetValue(b) as string).Where(p => p != null), StringComparer.Ordinal);
            var served = (Dictionary<string, int>)bought.GetValue(campaign);
            var withFleet = new HashSet<string>(((IList)squadrons.GetValue(campaign)).Cast<object>().Select(s => squadronDepot.GetValue(s) as string).Where(d => d != null), StringComparer.Ordinal);
            int late = 0;
            foreach (object depot in all)
            {
                string id = (string)baseId.GetValue(depot);
                if (tied.Contains(id) || served.ContainsKey(id) || !(bool)isDepot.Invoke(campaign, new[] { depot })) continue;
                string side = Owner(campaign, id);
                if (!(bool)isPlayer.Invoke(campaign, new object[] { side })) continue;
                if (__state && !withFleet.Contains(id) &&
                    form.Invoke(__instance, new[] { depot, side, wanted.Invoke(__instance, new[] { depot }), true }) != null) late++;
                served[id] = 0;
            }
            if (late > 0) Api.Log("GCO airlift: " + late + " depots of a campaign begun earlier now keep transports");
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void BeforeFoldOld(object __instance)
    {
        try
        {
            if (forming || !Gco(__instance, out var campaign, out var plan)) return;
            var list = (IList)squadrons.GetValue(campaign);
            var types = known.GetOrCreateValue(plan).Transports;
            bool Transport(object plane)
            {
                string type = unitOf(plane) as string ?? "";
                return types.TryGetValue(type, out bool kept) ? kept : types[type] = (bool)isTransport.Invoke(null, new object[] { plan, type });
            }
            List<object> loose = null, depots = null;
            foreach (object s in list)
                if (depotOf(s) == null && planesOf(s) is IList p && p.Count > 0 && p.Cast<object>().All(Transport)) (loose ??= new List<object>()).Add(s);
            if (loose == null) return;
            foreach (object s in loose)
            {
                var planes = (IList)planesOf(s);
                string side = (string)squadronSide.GetValue(s), at = (string)squadronBase.GetValue(s);
                if (!(bool)isPlayer.Invoke(campaign, new object[] { side }) || at == null || Owner(campaign, at) != side || (bool)flying.Invoke(__instance, new[] { s })) continue;
                depots ??= ((IEnumerable)bases.GetValue(plan)).Cast<object>().Where(b => (bool)isDepot.Invoke(campaign, new[] { b }) &&
                    Owner(campaign, (string)baseId.GetValue(b)) == side && fieldOf.Invoke(__instance, new[] { b }) is object f && Owner(campaign, (string)baseId.GetValue(f)) == side).ToList();
                object from = ((IEnumerable)bases.GetValue(plan)).Cast<object>().FirstOrDefault(b => (string)baseId.GetValue(b) == at);
                object depot = from == null ? null : depots.OrderBy(d => Nm(d, from)).FirstOrDefault();
                if (depot == null) continue;
                string id = (string)baseId.GetValue(depot);
                object there = list.Cast<object>().FirstOrDefault(o => !ReferenceEquals(o, s) && squadronDepot.GetValue(o) as string == id &&
                    (string)squadronSide.GetValue(o) == side && (string)squadronBase.GetValue(o) == at);
                if (there == null)
                {
                    squadronDepot.SetValue(s, id);
                    squadronName.SetValue(s, baseName.GetValue(depot) + " Airlift");
                    // With a flag it stays what the player bought (WorldAirlifters.cs).
                    if (squadronNation.GetValue(s) == null) squadronNation.SetValue(s, baseNation.GetValue(depot));
                }
                else
                {
                    var home = (IList)airframes.GetValue(there);
                    foreach (object p in planes) home.Add(p);
                    list.Remove(s);
                }
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Landing ships for a captain --------------------------------------

    private static FieldInfo asker, ground, lift;

    internal static void AfterBarred(object __instance, string __0, ref bool __result)
    {
        if (!__result || stopped || __0 == null) return;
        try
        {
            object campaign = asker.GetValue(__instance), plan = campaign == null ? null : definition.GetValue(campaign);
            if (plan == null || !GcoCampaigns.Is(definitionId.GetValue(plan) as string)) return;
            if (lift.GetValue(ground.GetValue(plan)) is Dictionary<string, int> troops && troops.TryGetValue(__0, out int battalions) && battalions > 0) __result = false;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- The computer's landings ------------------------------------------

    internal static void BeforeLiftClass(ref IEnumerable<string> __0)
    {
        if (stopped || afloat == null || __0 == null) return;
        var here = __0.Where(afloat.Contains).ToList();
        if (here.Count > 0) __0 = here;
    }
}
