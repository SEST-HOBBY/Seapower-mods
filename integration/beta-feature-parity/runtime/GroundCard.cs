using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Noesis;

namespace Sest.RuntimeFixes;

// The Shipyard's card of a division from Expanded Ground Forces 2.7.1 on Dynamic
// Campaign Mod 1.0.7. The add-on hooks sixteen of DCM's methods one after the
// other for this card. Version 1.0.7 no longer has four of them (TypeLine,
// ShipLines, RequestName, RequestRow); the second hook fails and none of the
// rest is placed. The card then shows the transport ship that stands in for the
// division, says she joins at a port, and offers no choice of front or nation.
//
// Here the add-on's own hooks go where 1.0.7 still has the method, and the card
// is filled with the add-on's own words and choices. An add-on that has placed
// its hooks itself is left alone. Any failure leaves the card as it was.
internal static class GroundCard
{
    private const string HarmonyId = "io.github.sest-hobby.ground-card";
    private static bool tried, stopped;
    private static Type model, row;
    private static MethodInfo kindOf, frontRow, shipLines, simState, command, nations, entryFor, pick, adjective, available, days, line, picked;
    private static Func<object, bool> isOurs;
    private static FieldInfo requestEntry, requestNation;
    private static string shown;
    private static readonly List<KeyValuePair<object, object>> lent = new List<KeyValuePair<object, object>>();

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("the Shipyard's card of a division left as Expanded Ground Forces has it", ex);
    }

    // Called once every mod has loaded, with the add-on's and DCM's assemblies.
    internal static void Attach(Assembly addOn, Assembly dcm)
    {
        if (tried) return;
        tried = true;
        try { Install(addOn, dcm); }
        catch (Exception ex) { Stop(ex); }
    }

    private static MethodInfo M(Type t, string name, int count)
    {
        var found = t.GetMethods(Api.All).Where(m => m.Name == name && m.GetParameters().Length == count && m.DeclaringType == t).ToList();
        return found.Count == 1 ? found[0] : throw new MissingMethodException(t.FullName, name);
    }

    private static FieldInfo Field(Type t, string name) => t.GetField(name, Api.All) ?? throw new MissingFieldException(t.FullName, name);
    private static FieldInfo F(string name) => model.GetField(name, Api.All) ?? throw new MissingFieldException(model.FullName, name);
    private static PropertyInfo P(string name) => model.GetProperty(name, Api.All) ?? throw new MissingMemberException(model.FullName, name);

    private static void Install(Assembly addOn, Assembly dcm)
    {
        model = Api.Type(dcm, "DynamicCampaignMod.UI.Strategy.ProcurementViewModel");
        row = Api.Type(dcm, "DynamicCampaignMod.UI.Strategy.CountRow");
        var detail = M(model, "BuildDetail", 1);
        var ui = addOn.GetType("DCMGroundForces.GroundUi", true);
        var forces = addOn.GetType("DCMGroundForces.GroundForces", true);
        if (Placed(detail, ui) || model.GetMethod("ShipLines", Api.All) != null) return;

        kindOf = M(forces, "KindOf", 1); nations = M(forces, "NationsFor", 3); entryFor = M(forces, "EntryFor", 4); pick = M(forces, "Pick", 3);
        adjective = M(forces, "AdjL", 1); days = M(forces, "DaysFor", 1);
        available = M(addOn.GetType("DCMGroundForces.Manpower", true), "Available", 3);
        frontRow = M(ui, "FrontRow", 2); shipLines = M(ui, "ShipLinesPre", 3); simState = M(ui, "SimState", 1);
        command = (MethodInfo)ui.GetField("CommandOf", Api.All)?.GetValue(null) ?? throw new MissingFieldException("GroundUi.CommandOf");
        line = M(model, "Line", 4); picked = M(model, "Picked", 0);
        isOurs = entry => entry != null && kindOf.Invoke(null, new[] { entry }) != null;
        foreach (string f in new[] { "_selected", "_offer", "_onOrders", "_side", "_tabs", "_types", "_arrivalDays", "_yardChoicesKey", "_yardChoiceIds", "_nations", "_nation" }.Concat(Signatures)) F(f);
        foreach (string p in Lists.Concat(Panels).Concat(new[] { "YardChoices", "JoinTip", "DetailProfile", "DetailPlaceholder", "DetailType" })) P(p);

        var yards = Api.Type(dcm, "DynamicCampaignMod.Core.Sim.Shipyards");
        var admiralty = Api.Type(dcm, "DynamicCampaignMod.Core.Sim.Admiralty");
        var state = Api.Type(dcm, "DynamicCampaignMod.Core.State.CampaignState");
        var order = Api.Type(dcm, "DynamicCampaignMod.Core.State.BuildOrder");
        var asked = Api.Type(dcm, "DynamicCampaignMod.Core.Sim.RequestClass");
        var tell = state.GetMethods(Api.All).Single(m => m.Name == "Tell");
        var ask = admiralty.GetMethods(Api.All).Single(m => m.Name == "Ask");
        var describe = yards.GetMethod("Describe", Api.All, null, new[] { order }, null) ?? throw new MissingMethodException("Shipyards.Describe");
        if (tell.GetParameters().All(p => p.Name != "text") || ask.GetParameters().All(p => p.Name != "asked")) throw new MissingMethodException("captured CampaignState.Tell and Admiralty.Ask");

        // The add-on's own hooks, on the methods that are still there.
        Api.Hooks(M(model, "FillAskRow", 3), ui, null, "RowPost", HarmonyId);
        Api.Hooks(M(model, "FillRow", 2), ui, null, "RowPost", HarmonyId);
        Api.Hooks(M(model, "RefreshOrder", 1), ui, null, "OrderPost", HarmonyId);
        Api.Hooks(M(model, "RefreshJoinAt", 3), ui, "JoinAtPre", null, HarmonyId);
        Api.Hooks(describe, ui, null, "DescribePost", HarmonyId);
        Api.Hooks(ask, ui, "AskPre", "AskPost", HarmonyId, "AskFinal");
        Api.Hooks(tell, ui, "TellPre", null, HarmonyId);
        // A commander whose post sees only the own nation's classes.
        requestEntry = Field(asked, "Entry"); requestNation = Field(asked, "Nation");
        Api.Hooks(M(model, "BuildAskCatalogue", 1), typeof(GroundCard), nameof(BeforeAskList), null, HarmonyId, nameof(AfterAskList));
        Api.Postfix(M(admiralty, "RequestList", 2), typeof(GroundCard), nameof(AfterRequestList), HarmonyId);
        // The card itself.
        Api.Postfix(detail, typeof(GroundCard), nameof(AfterDetail), HarmonyId);
        Api.Postfix(M(model, "BuildAskDetail", 1), typeof(GroundCard), nameof(AfterDetail), HarmonyId);
        Api.Postfix(M(model, "WhatOrdered", 1), typeof(GroundCard), nameof(AfterWhatOrdered), HarmonyId);
        Api.Log("Expanded Ground Forces: the Shipyard's card of a division shows its strength, front and nation");
    }

    private static bool Placed(MethodBase target, Type owner) =>
        Harmony.GetPatchInfo(target)?.Postfixes.Any(p => p.PatchMethod.DeclaringType == owner) == true;

    // What DCM drew last; reset, it draws again.
    private static readonly string[] Signatures = { "_askCatalogueSignature", "_catalogueSignature", "_askDetailSignature", "_detailSignature" };

    // What belongs to the ship that stands in for the division.
    private static readonly string[] Lists = { "DetailLines", "GoodAgainst", "HelicopterRows", "Runs", "Loadouts", "FitChoices" };
    private static readonly string[] Panels = { "GoodVisibility", "CardVisibility", "HelicoptersVisibility", "LoadoutsVisibility", "FitVisibility", "ReferenceVisibility", "JoinTextVisibility" };

    internal static void AfterDetail(object __instance)
    {
        if (stopped) return;
        try
        {
            // An offer of the superior is answered as it stands; its choices are made.
            object offer = F("_offer").GetValue(__instance);
            object offered = offer == null ? null : Get(offer, "Offer");
            object entry = offered == null ? F("_selected").GetValue(__instance) : Get(offered, "Entry");
            if ((bool)F("_onOrders").GetValue(__instance) || !isOurs(entry)) return;
            Fill(__instance, entry, offered == null);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static object Get(object of, string name) =>
        of.GetType().GetField(name, Api.All)?.GetValue(of) ?? of.GetType().GetProperty(name, Api.All)?.GetValue(of);

    private static void Fill(object vm, object entry, bool choices)
    {
        object kind = kindOf.Invoke(null, new[] { entry }), state = simState.Invoke(null, new[] { vm });
        foreach (string list in Lists) ((IList)P(list).GetValue(vm)).Clear();
        foreach (string panel in Panels) P(panel).SetValue(vm, Visibility.Collapsed);
        P("DetailProfile").SetValue(vm, null);
        P("DetailPlaceholder").SetValue(vm, "XX");
        P("DetailType").SetValue(vm, "Division");
        F("_arrivalDays").SetValue(vm, days.Invoke(null, new[] { kind }));

        Action<string, string, bool> write = (label, value, warn) => line.Invoke(vm, new object[] { Label(label), value, "", warn });
        shipLines.Invoke(null, new object[] { vm, entry, write });
        if (!choices) return;

        frontRow.Invoke(null, new[] { vm, entry });
        Nations(vm, entry, kind, state);
        P("JoinTip").SetValue(vm, "The front it goes to. If more than one nation can send it, they stand below the fronts.");
    }

    // The add-on writes its labels in capitals, as DCM did before 1.0.7.
    internal static string Label(string label)
    {
        if (string.IsNullOrEmpty(label)) return "";
        if (label.StartsWith("VS ", StringComparison.Ordinal)) return "Against them";
        return label.Substring(0, 1) + label.Substring(1).ToLowerInvariant();
    }

    // 1.0.7 has no row of buttons under the class any more, where the add-on put
    // the nations. They follow the fronts in the same list.
    private static void Nations(object vm, object entry, object kind, object state)
    {
        object definition = Get(state, "Definition");
        string side = (string)Get(entry, "side"), type = (string)Get(kind, "Type"), now = (string)Get(kind, "Nation");
        var kinds = ((IEnumerable)nations.Invoke(null, new[] { definition, side, type })).Cast<object>().ToList();
        if (kinds.Count < 2) return;
        var rows = (IList)P("YardChoices").GetValue(vm);
        foreach (object one in kinds)
        {
            string nation = (string)Get(one, "Nation");
            object add = Activator.CreateInstance(row, true);
            int ready = (int)available.Invoke(null, new[] { state, side, nation });
            row.GetProperty("Label", Api.All).SetValue(add, "Nation: " + adjective.Invoke(null, new object[] { nation }) + ", " + ready + " ready" + (nation == now ? " (chosen)" : ""));
            Action press = () => Choose(vm, definition, side, type, nation);
            row.GetProperty("Command", Api.All).SetValue(add, command.Invoke(null, new object[] { "Ground forces nation", press }));
            rows.Add(add);
        }
    }

    // The shop keeps one entry for each kind of division. The one of the chosen
    // nation takes its place in the shop's lists, and the shop is drawn again.
    private static void Choose(object vm, object definition, string side, string type, string nation)
    {
        try
        {
            pick.Invoke(null, new object[] { side, type, nation });
            object next = entryFor.Invoke(null, new[] { definition, side, type, nation });
            if (next == null) return;
            Func<object, bool> same = e => e != null && isOurs(e) && (string)Get(kindOf.Invoke(null, new[] { e }), "Type") == type;
            var lists = new List<IList> { (IList)F("_side").GetValue(vm) };
            lists.AddRange(((Array)F("_tabs").GetValue(vm)).Cast<IList>().Where(l => l != null));
            foreach (var list in lists)
                for (int i = 0; i < list.Count; i++)
                    if (same(list[i])) list[i] = next;
            ((IDictionary)F("_types").GetValue(vm))[next] = "Ground forces";
            if (same(F("_selected").GetValue(vm))) F("_selected").SetValue(vm, next);
            foreach (string name in Signatures)
            {
                object drawn = F(name).GetValue(vm);
                drawn.GetType().GetMethod("Reset", Api.All).Invoke(drawn, null);
            }
            picked.Invoke(vm, null);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // DCM lists the classes of one nation, always so for a commander below fleet
    // level. A division whose nation is chosen on its card would drop out of the
    // list at that choice, so while the list is made it counts as one of those.
    internal static void BeforeAskList(object __instance)
    {
        if (stopped) return;
        try { shown = ((IList)F("_nations").GetValue(__instance))[(int)F("_nation").GetValue(__instance)] as string; }
        catch (Exception ex) { shown = null; Stop(ex); }
    }

    // After the add-on's own change to the same list.
    [HarmonyPriority(Priority.Last)]
    internal static void AfterRequestList(IList __result)
    {
        if (stopped || shown == null || __result == null) return;
        try
        {
            foreach (object one in __result)
            {
                if (!isOurs(requestEntry.GetValue(one))) continue;
                lent.Add(new KeyValuePair<object, object>(one, requestNation.GetValue(one)));
                requestNation.SetValue(one, shown);
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterAskList()
    {
        shown = null;
        foreach (var one in lent) requestNation.SetValue(one.Key, one.Value);
        lent.Clear();
    }

    // DCM counts the battalions the stand-in ship would bring.
    internal static void AfterWhatOrdered(object __0, ref string __result)
    {
        if (stopped) return;
        try { if (isOurs(__0)) __result = ""; }
        catch (Exception ex) { Stop(ex); }
    }
}
