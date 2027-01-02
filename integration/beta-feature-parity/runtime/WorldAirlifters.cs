using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Sest.RuntimeFixes;

// Global Command Operations' airlift with the aircraft that would fly it
// (owner, 2 January 2027: "none of our transport seems to feature commercial
// craft or upgraded C-17 type vehicle").
//
// 1. Types. A depot's transports, at the start or bought, come in pairs, each of
//    the next type on its nation's list (AirliftTypes.cs). The squadron carries
//    its nation's flag; a KC-130T of Norway's was shown under the US one. Of the
//    aircraft ready at one field, those that take most fly first.
// 2. Loads. What an aircraft carries is its own figure, not 15 t for all. DCM
//    sends nobody for less than half a transport's load, which a C-17A would put
//    at 29 t; a flight still goes for the 7.5 t it always went for.
// 3. Running campaigns. Depots keep the number of transports they have, and get
//    the types of the list once, while none of the squadron is in the air. A
//    squadron without a flag of its own has not been through this yet.
//
// Only in GCO, and apart from WorldLift.cs, which finds the airfields: a fault
// here leaves DCM's one type per nation and its loads. WorldTransports=0 too.
internal static class WorldAirlifters
{
    private const string HarmonyId = "io.github.sest-hobby.world-airlifters";
    private const double Least = 7.5;   // t, half of DCM's 15
    private const int Pair = 2;

    private static bool stopped, here;
    private static string next;         // the type of the pair being formed
    private static FieldInfo state, catalog, definition, definitionId, baseNation, baseId, squadrons, targets, jet, stocks;
    private static FieldInfo squadronSide, squadronBase, squadronDepot, squadronNation, airframes, unitIni, displayName, range, liftUnit, liftReady;
    private static MethodInfo nationOf, ownerOf, baseOf, fleetOf, fieldOf, flying, form, aircraft, drop, stockOf, payloadOf;

    internal static void Start(Assembly native) => DcmAttach.When(native, "the GCO airlift's aircraft", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        next = null;
        Api.LogFailure("GCO's airlift aircraft stopped; Dynamic Campaign Mod's one type per nation applies", ex);
    }

    private static FieldInfo F(Type t, string name) => t.GetField(name, Api.All) ?? throw new MissingFieldException(t.FullName, name);

    internal static void Install(Assembly a)
    {
        Type T(string name) => a.GetType("DynamicCampaignMod." + name, true);
        Type airlift = T("Core.Sim.Airlift"), campaign = T("Core.State.CampaignState"), squadron = T("Core.State.Squadron"), airframe = T("Core.State.Airframe");
        Type plan = T("Core.Data.CampaignDefinition"), place = T("Core.Data.BaseDefinition"), units = T("Core.Data.IUnitCatalog"), spec = T("Core.Data.AircraftSpec"), stock = T("Core.State.BaseStock");

        state = F(airlift, "_state"); catalog = F(airlift, "_catalog");
        definition = F(campaign, "Definition"); squadrons = F(campaign, "Squadrons"); targets = F(campaign, "Targets");
        definitionId = F(plan, "id"); baseId = F(place, "id"); baseNation = F(place, "nation");
        squadronSide = F(squadron, "SideId"); squadronBase = F(squadron, "BaseId"); squadronDepot = F(squadron, "AirliftOf"); squadronNation = F(squadron, "Nation");
        airframes = F(squadron, "Airframes"); unitIni = F(airframe, "UnitIni"); displayName = F(spec, "DisplayName"); range = F(spec, "CruiseRangeNm"); jet = F(stock, "JetFuelT");

        nationOf = Api.Method(campaign, "NationOf", typeof(string), typeof(string), typeof(string));
        ownerOf = Api.Method(campaign, "OwnerOf", typeof(string), typeof(string));
        baseOf = Api.Method(campaign, "Base", place, typeof(string));
        stockOf = Api.Method(campaign, "StockOf", stock, typeof(string));
        aircraft = Api.Method(units, "Aircraft", spec, typeof(string));
        drop = Api.Method(T("Core.Sim.Logistics"), "DropAircraftStores", typeof(void), campaign, units, spec, typeof(int), typeof(string));
        fleetOf = Api.Method(airlift, "FleetOf", squadron, place);
        fieldOf = Api.Method(airlift, "FieldOfDepot", place, place);
        flying = Api.Method(airlift, "Flying", typeof(bool), squadron);
        form = Api.Method(airlift, "FormFleet", squadron, place, typeof(string), typeof(int), typeof(bool));
        var formAll = Api.Method(airlift, "FormFleets", typeof(void));
        var transportFor = Api.Method(airlift, "TransportFor", typeof(string), typeof(string), typeof(string));
        var payload = Api.Method(airlift, "PayloadT", typeof(double), typeof(string));
        var isTransport = Api.Method(airlift, "IsTransport", typeof(bool), plan, typeof(string));
        var lifts = Api.Method(airlift, "Lifts", typeof(IEnumerable<>).MakeGenericType(airlift.GetNestedType("Lift", Api.All)), typeof(string));
        liftUnit = F(airlift.GetNestedType("Lift", Api.All), "UnitIni"); liftReady = F(airlift.GetNestedType("Lift", Api.All), "Ready");
        payloadOf = payload;
        var send = airlift.GetMethods(Api.All).Single(m => m.Name == "Send");
        var destinations = airlift.GetMethods(Api.All).Single(m => m.Name == "Destinations");

        // Both or neither: with the loads alone a C-17A would refuse what a C-130 took.
        Api.Hooks(send, typeof(WorldAirlifters), null, null, HarmonyId, null, nameof(HalfALoad));
        Api.Hooks(destinations, typeof(WorldAirlifters), null, null, HarmonyId, null, nameof(HalfALoad));
        Api.Postfix(payload, typeof(WorldAirlifters), nameof(AfterPayload), HarmonyId);
        Api.Postfix(isTransport, typeof(WorldAirlifters), nameof(AfterIsTransport), HarmonyId);
        Api.Postfix(transportFor, typeof(WorldAirlifters), nameof(AfterTransportFor), HarmonyId);
        Api.Postfix(lifts, typeof(WorldAirlifters), nameof(AfterLifts), HarmonyId);
        Api.Hooks(form, typeof(WorldAirlifters), nameof(BeforeFormFleet), null, HarmonyId);
        Api.Hooks(formAll, typeof(WorldAirlifters), nameof(BeforeFormFleets), nameof(AfterFormFleets), HarmonyId);
        Api.Log("GCO airlift aircraft installed: C-17As, civil freighters and each nation's own transports, with their own loads");
    }

    private static bool Gco(object plan) => plan != null && GcoCampaigns.Is(definitionId.GetValue(plan) as string);

    // ---- Loads ------------------------------------------------------------

    internal static void AfterPayload(string __0, ref double __result)
    {
        if (here && !stopped && AirliftTypes.Load(__0) is double own) __result = own;
    }

    internal static double Smallest(double half) => here && !stopped ? Math.Min(Least, half) : half;

    // DCM takes the nearest field's, and at one field the first in this order.
    internal static void AfterLifts(ref object __result)
    {
        if (!here || stopped || __result == null) return;
        try
        {
            double Most(object lift) => Math.Min(4, (int)liftReady.GetValue(lift)) * (double)payloadOf.Invoke(null, new[] { liftUnit.GetValue(lift) });
            var sorted = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(liftUnit.DeclaringType));
            foreach (object lift in ((IEnumerable)__result).Cast<object>().ToList().OrderByDescending(Most)) sorted.Add(lift);
            __result = sorted;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // "less than 0.5 * load" in both, and nothing else there multiplies by 0.5.
    internal static IEnumerable<CodeInstruction> HalfALoad(IEnumerable<CodeInstruction> input)
    {
        var list = input.ToList();
        var at = Enumerable.Range(0, Math.Max(0, list.Count - 2)).Where(i => list[i].opcode == OpCodes.Ldc_R8 && (double)list[i].operand == 0.5 &&
            list[i + 1].IsLdloc() && list[i + 2].opcode == OpCodes.Mul).ToList();
        if (at.Count != 1) throw new InvalidOperationException("the airlift weighs half a load " + at.Count + " times, not once");
        list.Insert(at[0] + 3, new CodeInstruction(OpCodes.Call, typeof(WorldAirlifters).GetMethod(nameof(Smallest), BindingFlags.Static | BindingFlags.NonPublic)));
        return list;
    }

    // ---- Types ------------------------------------------------------------

    internal static void AfterIsTransport(object __0, string __1, ref bool __result)
    {
        if (!__result && !stopped && AirliftTypes.Flies(__1) && Gco(__0)) __result = true;
    }

    internal static void AfterTransportFor(ref string __result)
    {
        if (next != null) __result = next;
    }

    private static IEnumerable<object> Planes(object squadron) => squadron == null ? Enumerable.Empty<object>() : ((IEnumerable)airframes.GetValue(squadron)).Cast<object>();

    // An aircraft whose mod is missing has no range in DCM's catalogue.
    private static string Next(object units, string nation, object fleet) =>
        AirliftTypes.Next(nation, Planes(fleet).Select(p => unitIni.GetValue(p) as string),
            u => aircraft.Invoke(units, new object[] { u }) is object spec && (double)range.GetValue(spec) > 0);

    // DCM's own method once per pair, so that its stores are those of the type.
    internal static bool BeforeFormFleet(object __instance, object __0, string __1, int __2, bool __3, ref object __result)
    {
        if (stopped || next != null || __0 == null || __2 <= 0) return true;
        try
        {
            object campaign = state.GetValue(__instance);
            if (!Gco(definition.GetValue(campaign))) return true;
            string nation = nationOf.Invoke(campaign, new[] { __1, baseNation.GetValue(__0) }) as string;
            object field = fieldOf.Invoke(__instance, new[] { __0 }), fleet = fleetOf.Invoke(__instance, new[] { __0 });
            // Where DCM would begin a new squadron, count that one's aircraft only.
            if (fleet != null && (field == null || (string)squadronBase.GetValue(fleet) != (string)baseId.GetValue(field))) fleet = null;
            object units = catalog.GetValue(__instance), made = null;
            for (int left = __2; left > 0; left -= Pair)
            {
                next = Next(units, nation, made ?? fleet);
                if (next == null) return true;   // no list, or none of its aircraft installed
                made = form.Invoke(__instance, new object[] { __0, __1, Math.Min(Pair, left), __3 });
                next = null;
                if (made == null) break;
                if (squadronNation.GetValue(made) == null) squadronNation.SetValue(made, nation);
            }
            if (made != null) Name(units, made);
            __result = made;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
        finally { next = null; }
    }

    // ---- Running campaigns ------------------------------------------------

    internal static void BeforeFormFleets(object __instance)
    {
        try { here = !stopped && Gco(definition.GetValue(state.GetValue(__instance))); }
        catch (Exception ex) { here = false; Stop(ex); }
    }

    internal static void AfterFormFleets(object __instance)
    {
        if (!here || stopped) return;
        try
        {
            object campaign = state.GetValue(__instance), units = catalog.GetValue(__instance);
            int changed = 0;
            foreach (object fleet in ((IEnumerable)squadrons.GetValue(campaign)).Cast<object>().Where(s => squadronDepot.GetValue(s) != null).ToList())
            {
                if (squadronNation.GetValue(fleet) == null && Equip(__instance, campaign, units, fleet)) changed++;
                Name(units, fleet);
            }
            if (changed > 0) Api.Log("GCO airlift: " + changed + " depots of a campaign begun earlier now fly their nation's own transports");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool Equip(object airlift, object campaign, object units, object fleet)
    {
        string side = (string)squadronSide.GetValue(fleet), at = (string)squadronBase.GetValue(fleet), id = (string)squadronDepot.GetValue(fleet);
        object depot = baseOf.Invoke(campaign, new object[] { id });
        if (depot == null || (string)ownerOf.Invoke(campaign, new object[] { id }) != side || (bool)flying.Invoke(airlift, new[] { fleet }) ||
            !ReferenceEquals(fleetOf.Invoke(airlift, new[] { depot }), fleet) || !(fieldOf.Invoke(airlift, new[] { depot }) is object field) || (string)baseId.GetValue(field) != at) return false;
        string nation = nationOf.Invoke(campaign, new[] { side, baseNation.GetValue(depot) }) as string;
        var planes = (IList)airframes.GetValue(fleet);
        int count = planes.Count;
        if (count == 0 || Next(units, nation, null) == null) return false;
        var target = ((IDictionary)targets.GetValue(campaign))[at];
        double before = target == null ? 0 : (double)jet.GetValue(target);
        foreach (var type in planes.Cast<object>().GroupBy(p => (string)unitIni.GetValue(p)).ToList())
            drop.Invoke(null, new[] { campaign, units, aircraft.Invoke(units, new object[] { type.Key }), type.Count(), at });
        planes.Clear();
        form.Invoke(airlift, new object[] { depot, side, count, false });
        // The fuel the larger aircraft need is there, as in a new campaign.
        double more = target == null ? 0 : (double)jet.GetValue(target) - before;
        object stock = stockOf.Invoke(campaign, new object[] { at });
        if (more > 0 && stock != null) jet.SetValue(stock, (double)jet.GetValue(stock) + more);
        return true;
    }

    private static void Name(object units, object fleet)
    {
        foreach (string type in Planes(fleet).Select(p => unitIni.GetValue(p) as string).Distinct().ToList())
            if (type != null && AirliftTypes.Names.TryGetValue(type, out string name) && aircraft.Invoke(units, new object[] { type }) is object spec) displayName.SetValue(spec, name);
    }
}
