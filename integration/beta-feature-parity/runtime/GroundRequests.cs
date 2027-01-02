using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Noesis;

namespace Sest.RuntimeFixes;

// A division asked for in a Career, on Dynamic Campaign Mod 1.0.7's Shipyard.
//
// Expanded Ground Forces (Workshop 3847479552) offers divisions through DCM's
// requests, which are made for ships. The superior then promises the division at
// the fleet's nearest port "in eight hours", may hand over another nation's
// division in place of the one asked for, and no ship can be asked for while a
// division musters. The Requests tab shows the flag of whichever division uses
// the same cargo ship, an empty nationality and a port the division never sees.
//
// Here the answer says where the division goes, a division is given as asked or
// not at all, ships and divisions are counted apart, and the tab shows the
// division's own nation. Everything is set on DCM's own methods, after whatever
// the add-on has done; an add-on that has put it right itself finds its words
// unchanged. Any failure leaves DCM's and the add-on's texts.
internal static class GroundRequests
{
    private const string HarmonyId = "io.github.sest-hobby.ground-requests";
    private static bool stopped;
    private static Type model;
    private static FieldInfo state, orders, career, records, shown, pictures, side, request, yards;
    private static MethodInfo describe, sentences;

    internal static void Start(Assembly native) => DcmAttach.When(native, "the Shipyard's division requests", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("requests for divisions left as Dynamic Campaign Mod and Expanded Ground Forces show them", ex);
    }

    internal static void Install(Assembly a)
    {
        FieldInfo F(Type t, string name) => t.GetField(name, Api.All) ?? throw new MissingFieldException(t.FullName, name);
        MethodInfo M(Type t, string name, int count) => t.GetMethods(Api.All).Single(m => m.Name == name && m.DeclaringType == t && m.GetParameters().Length == count);
        Type admiralty = a.GetType("DynamicCampaignMod.Core.Sim.Admiralty", true), campaign = a.GetType("DynamicCampaignMod.Core.State.CampaignState", true);
        Type order = a.GetType("DynamicCampaignMod.Core.State.BuildOrder", true), record = a.GetType("DynamicCampaignMod.Core.State.RequestRecord", true);
        model = a.GetType("DynamicCampaignMod.UI.Strategy.ProcurementViewModel", true);
        state = F(admiralty, "_state"); orders = F(campaign, "BuildOrders"); career = F(campaign, "CareerProgress"); records = F(career.FieldType, "Requests");
        shown = F(model, "_shownRequest"); pictures = F(model, "_pictures"); side = F(model, "_sideId"); request = F(model, "_request");
        yards = F(admiralty, "Yards");
        describe = yards.FieldType.GetMethod("Describe", Api.All, null, new[] { order }, null) ?? throw new MissingMethodException("Shipyards.Describe");
        sentences = a.GetType("DynamicCampaignMod.UI.Strategy.AdmiraltyViewModel", true).GetMethod("Sentences", Api.All, null, new[] { typeof(string) }, null) ?? throw new MissingMethodException("AdmiraltyViewModel.Sentences");
        foreach (string f in new[] { "Id", "Requested", "SideId", "Aircraft", "Count" }) F(order, f);
        foreach (string f in new[] { "OrderId", "Name", "Nation", "OfferName", "OfferNation", "Accepted", "Reply", "Aircraft", "Count", "Answer" }) F(record, f);
        foreach (string p in new[] { "DetailFlag", "DetailType", "JoinText", "TopLines", "DetailLines", "OrdersNote" }) if (model.GetProperty(p, Api.All) == null) throw new MissingMemberException(model.FullName, p);

        Api.Postfix(M(admiralty, "Said", 5), typeof(GroundRequests), nameof(AfterSaid), HarmonyId);
        Api.Postfix(M(admiralty, "Cheaper", 1), typeof(GroundRequests), nameof(AfterCheaper), HarmonyId);
        Api.Postfix(M(admiralty, "RequestRefused", 0), typeof(GroundRequests), nameof(AfterRefused), HarmonyId);
        Api.Postfix(M(model, "ReadRecord", 1), typeof(GroundRequests), nameof(AfterReadRecord), HarmonyId);
        Api.Postfix(M(model, "BuildAskRequests", 1), typeof(GroundRequests), nameof(AfterRequests), HarmonyId);
        Api.Postfix(M(model, "FillRequest", 2), typeof(GroundRequests), nameof(AfterRow), HarmonyId);
        Api.Postfix(M(model, "RequestRowOf", 1), typeof(GroundRequests), nameof(AfterNewRow), HarmonyId);
        Api.Postfix(M(model, "FillPaper", 3), typeof(GroundRequests), nameof(AfterPaper), HarmonyId);
        Api.Postfix(M(model, "BuildAskDetail", 1), typeof(GroundRequests), nameof(AfterDetail), HarmonyId);
        Api.Postfix(M(model, "BuildDetail", 1), typeof(GroundRequests), nameof(AfterDetail), HarmonyId);
        Api.Log("requests for divisions: answers name the front, divisions come as asked and are counted apart from ships");
    }

    private static object Get(object of, string name) =>
        of == null ? null : of.GetType().GetField(name, Api.All) is FieldInfo f ? f.GetValue(of) : of.GetType().GetProperty(name, Api.All)?.GetValue(of, null);
    private static string Text(object of, string name) => Get(of, name) as string;
    private static void Put(object of, string name, object value) => (of.GetType().GetProperty(name, Api.All) ?? throw new MissingMemberException(of.GetType().FullName, name)).SetValue(of, value, null);

    // What was given for a request: the offer, where one was taken.
    private static string Given(object record) => Get(record, "Accepted") is true ? Text(record, "OfferName") : Text(record, "Name");

    private static bool Division(object campaign, object order)
    {
        int id = (int)Get(order, "Id");
        object progress = career.GetValue(campaign);
        object record = progress == null ? null : ((IEnumerable)records.GetValue(progress))?.Cast<object>().LastOrDefault(r => (int)Get(r, "OrderId") == id);
        return record != null && GroundRequestRules.Division(Given(record));
    }

    // The ship or aircraft under way, the one that bars another request.
    private static object Under(object campaign, Func<object, bool> ours) =>
        ((IEnumerable)orders.GetValue(campaign)).Cast<object>().FirstOrDefault(o => (bool)Get(o, "Requested") && ours(o) && !Division(campaign, o));

    // Approved or delayed, a division never comes to the port DCM names.
    internal static void AfterSaid(object __0, object __1, object __2, object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            string asked = Text(__1, "Name"), offer = Text(__2, "Name");
            FieldInfo reply = __result.GetType().GetField("Reply", Api.All);
            if (GroundRequestRules.Division(asked) && __0.ToString() is "Approved" or "Delayed") reply.SetValue(__result, GroundRequestRules.Granted(asked));
            else reply.SetValue(__result, GroundRequestRules.Said((string)reply.GetValue(__result), asked, offer));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // DCM looks for a cheaper class of the same kind, which for a division is
    // another nation's or another type, and for a cargo ship may be a division.
    internal static void AfterCheaper(object __0, ref object __result)
    {
        if (stopped || __result == null) return;
        try { if (GroundRequestRules.Division(Text(__0, "Name")) || GroundRequestRules.Division(Text(__result, "Name"))) __result = null; }
        catch (Exception ex) { Stop(ex); }
    }

    [HarmonyPriority(Priority.Last)]
    internal static void AfterRefused(object __instance, ref string __result)
    {
        if (stopped || __result == null || !__result.StartsWith("One request at a time", StringComparison.Ordinal)) return;
        try
        {
            object campaign = state.GetValue(__instance), player = Get(campaign, "PlayerSideId");
            object order = Under(campaign, o => Equals(Get(o, "SideId"), player));
            __result = order == null ? null : "One request at a time: " + describe.Invoke(yards.GetValue(__instance), new[] { order }) + " " + ((bool)Get(order, "Aircraft") && (int)Get(order, "Count") > 1 ? "are on their way" : "is on its way") + ".";
        }
        catch (Exception ex) { Stop(ex); }
    }

    [HarmonyPriority(Priority.Last)]
    internal static void AfterReadRecord(object __instance, object __0)
    {
        if (stopped || request.GetValue(__instance) == null) return;
        try { object ours = side.GetValue(__instance); request.SetValue(__instance, Under(__0, o => Equals(Get(o, "SideId"), ours))); }
        catch (Exception ex) { Stop(ex); }
    }

    [HarmonyPriority(Priority.Last)]
    internal static void AfterRequests(object __instance, object __0)
    {
        if (stopped) return;
        try
        {
            object progress = career.GetValue(__0);
            if (progress != null && ((IEnumerable)records.GetValue(progress)).Cast<object>().Any(r => GroundRequestRules.Division(Text(r, "Name"))))
                Put(__instance, "OrdersNote", GroundRequestRules.Note(Text(__instance, "OrdersNote")));
        }
        catch (Exception ex) { Stop(ex); }
    }

    [HarmonyPriority(Priority.Last)]
    internal static void AfterRow(object __0, object __1)
    {
        if (stopped) return;
        try
        {
            object record = Get(__1, "Record");
            if (Get(record, "Accepted") is true && GroundRequestRules.Division(Text(record, "OfferName")) && GroundRequestRules.Division(Text(record, "Name")))
                Put(__0, "Name", GroundRequestRules.Taken(Text(record, "OfferName"), Text(record, "Name")));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // A row's flag is drawn once, with the row.
    [HarmonyPriority(Priority.Last)]
    internal static void AfterNewRow(object __instance, object __0, object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            object record = Get(__0, "Record");
            if (Get(record, "Accepted") is true && GroundRequestRules.Division(Text(record, "OfferName"))) Put(__result, "Flag", Flag(__instance, Text(record, "OfferNation")));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static object Flag(object view, string nation)
    {
        object all = pictures.GetValue(view);
        return all.GetType().GetInterfaces().Concat(new[] { all.GetType(), pictures.FieldType }).Select(t => t.GetMethod("Flag", Api.All, null, new[] { typeof(string) }, null)).First(m => m != null).Invoke(all, new object[] { nation });
    }

    // The superior's answer on paper, also those a save keeps from before.
    [HarmonyPriority(Priority.Last)]
    internal static void AfterPaper(object __0, object __1)
    {
        if (stopped || __1 == null) return;
        try
        {
            string name = Text(__1, "Name"), offer = Text(__1, "OfferName"), reply = Text(__1, "Reply"), answer = Get(__1, "Answer").ToString();
            bool division = GroundRequestRules.Division(name);
            if (!((bool)Get(__1, "Aircraft") && (int)Get(__1, "Count") > 1)) Put(__0, "Subject", GroundRequestRules.Subject((name ?? "").Replace("-class", "").Replace(" class", "")));
            if (!division && !GroundRequestRules.Division(offer)) return;
            if (division && GroundRequestRules.Front(name) == null) return; // where most needed: Expanded Ground Forces' own words say how it comes
            string now = division && (answer == "Approved" || answer == "Delayed") ? GroundRequestRules.Granted(name) : GroundRequestRules.Said(reply, name, offer);
            if (now != reply) Put(__0, "Lines", sentences.Invoke(null, new object[] { now }));
        }
        catch (Exception ex) { Stop(ex); }
    }

    [HarmonyPriority(Priority.Last)]
    internal static void AfterDetail(object __instance)
    {
        if (stopped) return;
        try
        {
            var lines = new[] { "TopLines", "DetailLines" }.Select(n => (IList)Get(__instance, n)).ToList();
            foreach (object line in lines.SelectMany(l => l.Cast<object>()).ToList())
                if (GroundRequestRules.Label(Text(line, "Label")) is string label && label != Text(line, "Label")) Put(line, "Label", label);
            object item = Get(__instance, "_onOrders") is true ? shown.GetValue(__instance) : null, record = Get(item, "Record");
            string name = record == null ? null : Given(record), nation = record == null ? null : Text(record, Get(record, "Accepted") is true ? "OfferNation" : "Nation");
            if (!GroundRequestRules.Division(name)) return;
            Put(__instance, "DetailFlag", Flag(__instance, nation));
            Put(__instance, "DetailType", GroundRequestRules.Kind(Text(__instance, "DetailType"), name));
            if (!string.IsNullOrEmpty(Text(__instance, "JoinText")) && GroundRequestRules.Front(name) != null) Put(__instance, "JoinText", GroundRequestRules.Front(name));
            foreach (object line in lines.SelectMany(l => l.Cast<object>()).ToList())
                if (Text(line, "Label") == "Nationality" && string.IsNullOrEmpty(Text(line, "Value")) && string.IsNullOrEmpty(Text(line, "More"))) Put(line, "Value", nation);
        }
        catch (Exception ex) { Stop(ex); }
    }
}
