using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// Ship prices in Global Command Operations (owner, 27 Dec 2026: "Fairer ship
// prices. Many modern hulls cost only 1 point without weapons.").
//
// Dynamic Campaign Mod charges a ship's campaign value less her standard
// weapons for the bare hull, at least 1 point, and the weapons on top. The
// value follows displacement alone, the weapons the game's own prices, so a
// modern ship's weapons are worth more than the whole ship and her hull is
// left at 1 point. Here a hull costs at least a quarter of the standard
// weapons of the ship's usual fit, one figure per ship whatever fit she is
// ordered in, and at most three times her campaign value, so that nuclear or
// hypersonic rounds do not make a hull dear. Where DCM asks more, its price
// stands. integration/world-sandbox/hull_prices.py shows what that makes of
// real ships, and why a quarter; it holds the same three figures.
//
// A ship at 1 point so far costs a quarter more in all. The points a Career
// gives for ships at its start grow by the same quarter: they buy as many of
// those ships as before.
//
// Worked out from the ship's own weapons in the game, so new figures need no
// new table. New prices only: ships at sea or in refit, orders already placed
// and points in hand stay, a ship taken out of service pays what DCM pays, and
// the campaign value behind losses, score and the AI is not touched. The AI
// does not buy with points. GCO campaigns only.
internal static class WorldHullPrices
{
    private const string HarmonyId = "io.github.sest-hobby.world-hull-prices";
    private const string Core = "DynamicCampaignMod.Core.";
    private const string Retained = "Dynamic Campaign Mod's own ship prices retained";
    // The rule: weapons / HullShare, at most ValueLimit x the campaign value; the ship points of a start x StartNumerator / HullShare.
    internal const int HullShare = 4, ValueLimit = 3, StartNumerator = HullShare + 1;

    private sealed class Least { internal int Points; }

    // The campaign values DCM read for a GCO campaign, and the ships it made from them.
    private static readonly ConditionalWeakTable<object, object> values = new ConditionalWeakTable<object, object>();
    private static readonly ConditionalWeakTable<object, Least> ships = new ConditionalWeakTable<object, Least>();
    private static bool stopped;
    private static int raised, seen;
    [ThreadStatic] private static int asSheIs;

    private static FieldInfo campaignId, campaignValues, catalogValues, shipValue, startKind;
    private static MethodInfo fromText, addPools, storesLine, emptyCost, valueAsSheIs, hasPools, standardValue, costOver, budget, startBudget, youGet;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, "GCO ship prices", Install, Stop, onMainThread: true); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO ship prices unavailable; " + Retained, ex);
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "GCO ship prices") is string refused) throw new InvalidOperationException(refused);
        Bind(a);
        Hook();
        Api.Log("GCO ship prices installed: a hull costs at least 1/" + HullShare + " of the ship's standard weapons, and a Career's points for ships at the start are x" + StartNumerator + "/" + HullShare + "; other campaigns unchanged");
    }

    // Every member is checked before anything is patched.
    internal static void Bind(Assembly a)
    {
        Type D(string name) => Api.Type(a, Core + name);
        FieldInfo F(Type t, string name, Type type) => WorldScore.F(t, name, type);
        MethodInfo M(Type t, string name, Type returns, params Type[] parameters) => WorldScore.M(t, name, returns, parameters);
        Type text = typeof(string), whole = typeof(int), definition = D("Data.CampaignDefinition"), spec = D("Data.ShipSpec"), start = D("Data.CareerStartDefinition"),
            catalog = Api.Type(a, "DynamicCampaignMod.Game.Units.UnitCatalog"), yards = D("Sim.Shipyards"), fits = D("Sim.Fits"), starts = D("Sim.CareerStarts"), table = typeof(Dictionary<string, double>);

        campaignId = F(definition, "id", text); campaignValues = F(definition, "values", table); catalogValues = F(catalog, "_values", table); shipValue = F(spec, "Value", typeof(double));
        startKind = F(start, "kind", typeof(Nullable<>).MakeGenericType(D("Data.CareerStartKind")));
        fromText = M(definition, "FromText", definition, text, text, text, text);
        addPools = M(catalog, "AddPools", typeof(void), spec, text); storesLine = M(catalog, "StoresLine", text);
        emptyCost = M(yards, "EmptyCost", whole, spec, text, whole); valueAsSheIs = M(yards, "ValueAsSheIs", whole, D("Data.CatalogueEntry"), D("State.Hull"));
        hasPools = M(fits, "HasPools", typeof(bool), spec, text); standardValue = M(fits, "StandardValue", whole, spec, text); costOver = M(spec, "CostOver", whole, text);
        budget = M(starts, "Budget", whole, definition); startBudget = M(starts, "Budget", whole, definition, start); youGet = M(D("Sim.StartWords"), "YouGet", text, definition, start);
        foreach (var m in new[] { fromText, emptyCost, hasPools, standardValue, budget, startBudget, youGet })
            if (!m.IsStatic) throw new MissingMethodException(m.DeclaringType.FullName, "static " + m.Name);
    }

    internal static void Hook()
    {
        Api.Postfix(fromText, typeof(WorldHullPrices), nameof(AfterFromText), HarmonyId);
        Api.Postfix(addPools, typeof(WorldHullPrices), nameof(AfterAddPools), HarmonyId);
        Api.Postfix(storesLine, typeof(WorldHullPrices), nameof(AfterStoresLine), HarmonyId);
        Api.Hooks(valueAsSheIs, typeof(WorldHullPrices), nameof(BeforeValueAsSheIs), null, HarmonyId, nameof(FinishValueAsSheIs));
        Api.Postfix(emptyCost, typeof(WorldHullPrices), nameof(AfterEmptyCost), HarmonyId);
        Api.Postfix(startBudget, typeof(WorldHullPrices), nameof(AfterStartBudget), HarmonyId);
        Api.Postfix(youGet, typeof(WorldHullPrices), nameof(AfterYouGet), HarmonyId);
    }

    // ------------------------------------------------ the rule

    internal static int HullPrice(int standardWeapons, double value) =>
        (int)Math.Round(Math.Min(standardWeapons / (double)HullShare, ValueLimit * Math.Max(0, value)), MidpointRounding.AwayFromZero);

    internal static int StartPoints(int points) => (int)Math.Round(points * (double)StartNumerator / HullShare, MidpointRounding.AwayFromZero);

    // ------------------------------------------------ which ships are GCO's

    // A campaign read from its file, or a line-up of the player's own (WorldSideChoice.cs). Each
    // list of units DCM makes for a campaign keeps the same table of values.
    internal static void AfterFromText(object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            if (GcoCampaigns.Is(campaignId.GetValue(__result) as string) && campaignValues.GetValue(__result) is object table) values.GetOrCreateValue(table);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // DCM has just worked out what this ship's weapons cost.
    internal static void AfterAddPools(object __instance, object __0)
    {
        if (stopped || __0 == null) return;
        try
        {
            if (!(catalogValues.GetValue(__instance) is object table) || !values.TryGetValue(table, out _)) return;
            if (!(bool)hasPools.Invoke(null, new[] { __0, null })) return;
            int weapons = (int)standardValue.Invoke(null, new[] { __0, null });
            double value = (double)shipValue.GetValue(__0);
            var least = new Least { Points = HullPrice(weapons, value) };
            ships.Remove(__0);
            ships.Add(__0, least);
            seen++;
            if (Math.Max(1, (int)Math.Round(value + (int)costOver.Invoke(__0, new object[] { null })) - weapons) < least.Points) raised++;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // DCM writes this line when a campaign begins or a save is opened.
    internal static void AfterStoresLine()
    {
        if (stopped || seen == 0) return;
        Api.Log("GCO ship prices: " + raised + " of " + seen + " ships read so far have a dearer hull than in Dynamic Campaign Mod");
    }

    // ------------------------------------------------ the prices

    internal static void BeforeValueAsSheIs() => asSheIs++;
    internal static void FinishValueAsSheIs() { if (asSheIs > 0) asSheIs--; }

    internal static void AfterEmptyCost(object __0, string __1, ref int __result)
    {
        if (stopped || asSheIs > 0 || __0 == null || !ships.TryGetValue(__0, out var least) || __result >= least.Points) return;
        try
        {
            // A fit whose weapons cannot be changed is sold at one price for all, not as a hull.
            if ((bool)hasPools.Invoke(null, new[] { __0, __1 })) __result = least.Points;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ------------------------------------------------ the points at the start of a Career

    private static bool ForShips(object definition, object start) =>
        definition != null && start != null && GcoCampaigns.Is(campaignId.GetValue(definition) as string) && startKind.GetValue(start)?.ToString() == "Tf";

    internal static void AfterStartBudget(object __0, object __1, ref int __result)
    {
        if (stopped) return;
        try { if (ForShips(__0, __1)) __result = StartPoints(__result); }
        catch (Exception ex) { Stop(ex); }
    }

    // DCM's sentence on the start page names the points without asking for this start's.
    internal static void AfterYouGet(object __0, object __1, ref string __result)
    {
        if (stopped || __result == null) return;
        try
        {
            if (!ForShips(__0, __1)) return;
            string plain = budget.Invoke(null, new[] { __0 }).ToString();
            if (__result.StartsWith(plain + " ", StringComparison.Ordinal)) __result = startBudget.Invoke(null, new[] { __0, __1 }) + __result.Substring(plain.Length);
        }
        catch (Exception ex) { Stop(ex); }
    }
}
