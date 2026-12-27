using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Presentation only, and only in the World campaign. Dynamic Campaign Mod's
// shipyard (ProcurementViewModel) puts a unit on the Amphibious tab when it
// has ground.lift and nowhere else; its catalogue entry carries no date. Here
// lift ships are also listed under Ships (they stay under Amphibious, and a
// hull bought from either tab is the same entry with the same lift), and each
// row names the class's service years after its name: a ship's from
// WorldShipyardYears.cs (generated from the collection's ServiceDate keys), an
// aircraft's, and that of a ship without the key, from WorldUnitLists.YearOf.
// The list of what a commander may ask a superior for has them too. An entry
// another mod adds to the list gets none: Expanded Ground Forces' divisions each
// stand on a cargo ship, and that ship's years are not the division's.
// Row order is the author's: since 1.0.0 the player sorts the list by column,
// and SEST's former in-service-first order is not applied.
// Catalogue, unlock ranks, costs, class limits, purchases and saves are unchanged.
internal static class WorldShipyard
{
    private const string HarmonyId = "io.github.sest-hobby.world-shipyard";
    private const int Year = 2028;
    private static MethodInfo inTab, fillRow, fillAsked;
    private static FieldInfo rowEntry, unit, aircraft, ground, askedUnit, askedEntry, sim, state, definition, catalogue;
    private static object listed;
    private static int listedCount;
    private static HashSet<object> own;
    private static PropertyInfo name;
    private static int shipsTab;
    private static bool installed, failed;

    // Never throws: a throw here would reach WorldOperations.Poll's catch and
    // stop all of World Operations. On any mismatch DCM's shipyard is kept.
    internal static void Bind(Assembly campaign)
    {
        try
        {
            var view = campaign.GetType("DynamicCampaignMod.UI.Strategy.ProcurementViewModel", true);
            var entry = campaign.GetType("DynamicCampaignMod.Core.Data.CatalogueEntry", true);
            var row = campaign.GetType("DynamicCampaignMod.UI.Strategy.ShipyardRow", true);
            var tally = campaign.GetType("DynamicCampaignMod.Core.Sim.ClassLimits+Tally", true);
            var tab = view.GetNestedType("Tab", Api.All);
            if (tab == null || !tab.IsEnum || !Enum.IsDefined(tab, "Ships"))
                throw new MissingMemberException("captured ProcurementViewModel.Tab.Ships");
            shipsTab = Convert.ToInt32(Enum.Parse(tab, "Ships"));
            inTab = view.GetMethod("InTab", Api.All, null, new[] { entry, tab }, null);
            if (inTab == null || inTab.IsStatic || inTab.ReturnType != typeof(bool) || inTab.GetParameters()[0].Name != "e" || inTab.GetParameters()[1].Name != "tab")
                throw new MissingMemberException("captured shipyard tab filter InTab(CatalogueEntry e, Tab tab)");
            fillRow = view.GetMethod("FillRow", Api.All, null, new[] { row, tally }, null);
            rowEntry = row.GetField("Entry", Api.All);
            name = row.GetProperty("Name", Api.All);
            if (fillRow == null || fillRow.IsStatic || fillRow.ReturnType != typeof(void) || fillRow.GetParameters()[0].Name != "row" ||
                rowEntry == null || rowEntry.IsStatic || rowEntry.FieldType != entry ||
                name?.PropertyType != typeof(string) || name.GetSetMethod(true) == null || name.GetGetMethod(true) == null)
                throw new MissingMemberException("captured shipyard FillRow(ShipyardRow row, Tally limits), ShipyardRow.Entry and ShipyardRow.Name");
            unit = entry.GetField("unit", Api.All);
            aircraft = entry.GetField("aircraft", Api.All);
            ground = entry.GetField("ground", Api.All);
            if (unit?.FieldType != typeof(string) || aircraft?.FieldType != typeof(bool) || ground?.FieldType != typeof(bool))
                throw new MissingMemberException("captured CatalogueEntry unit/aircraft/ground");
            // Its own part: without it only that list stays without years.
            var asked = campaign.GetType("DynamicCampaignMod.Core.Sim.RequestClass", false);
            askedUnit = asked?.GetField("Unit", Api.All);
            askedEntry = asked?.GetField("Entry", Api.All);
            fillAsked = asked == null ? null : view.GetMethod("FillAskRow", Api.All, null, new[] { row, asked, tally }, null);
            if (askedUnit?.FieldType != typeof(string) || askedEntry?.FieldType != entry || fillAsked?.ReturnType != typeof(void)) fillAsked = null;
            sim = view.GetField("_sim", Api.All);
            state = sim?.FieldType.GetField("State", Api.All);
            definition = state?.FieldType.GetField("Definition", Api.All);
            catalogue = definition?.FieldType.GetField("catalogue", Api.All);
            if (catalogue == null || !typeof(IList).IsAssignableFrom(catalogue.FieldType)) throw new MissingMemberException("captured ProcurementViewModel._sim.State.Definition.catalogue");
        }
        catch (Exception ex)
        {
            inTab = fillRow = fillAsked = null;
            rowEntry = unit = aircraft = ground = askedUnit = askedEntry = sim = state = definition = catalogue = null;
            name = null;
            Api.LogFailure("World shipyard presentation unavailable; Dynamic Campaign Mod's own shipyard retained", ex);
        }
    }

    // Installed from the first Poll after DCM's assembly is found, which is
    // before a campaign is loaded. That matters for the tab filter: DCM
    // builds its per-tab lists once, in ProcurementViewModel's constructor.
    // Patching a method of that class runs its static constructor (three
    // Noesis brushes), as patching Card did on 0.25.0.1.
    internal static void Install()
    {
        if (installed || failed || inTab == null || fillRow == null) return;
        installed = true;
        try
        {
            Api.Postfix(inTab, typeof(WorldShipyard), nameof(AfterTab), HarmonyId);
            Api.Postfix(fillRow, typeof(WorldShipyard), nameof(AfterFillRow), HarmonyId);
            if (fillAsked != null) Api.Postfix(fillAsked, typeof(WorldShipyard), nameof(AfterFillAsked), HarmonyId);
            Api.Log("world shipyard installed: lift ships also listed under Ships, service years after each name; row order, catalogue, costs and saves unchanged");
        }
        catch (Exception ex)
        {
            failed = true;
            Api.LogFailure("World shipyard presentation unavailable; Dynamic Campaign Mod's own shipyard retained", ex);
        }
    }

    private static void Fail(Exception ex)
    {
        failed = true;
        Api.LogFailure("World shipyard presentation stopped; Dynamic Campaign Mod's own shipyard retained", ex);
    }

    private static bool InWorld() => WorldOpeningBriefing.IsWorldCampaign();

    private static bool Ship(object entry, out string id)
    {
        id = null;
        if (failed || entry == null || unit == null || (bool)aircraft.GetValue(entry) || (bool)ground.GetValue(entry)) return false;
        id = unit.GetValue(entry) as string;
        return id != null && InWorld();
    }

    // Postfix on InTab(CatalogueEntry e, Tab tab): a lift ship is listed on
    // Ships too. Its Amphibious listing (Tab.Ground) is left as DCM decides
    // it, and so is the Ground-tab question OrderSelected asks of an entry.
    internal static void AfterTab(object __0, object __1, ref bool __result)
    {
        if (__result) return;
        try
        {
            if (__1 == null || Convert.ToInt32(__1) != shipsTab) return;
            if (Ship(__0, out var id) && WorldShipyardYears.ShipsTabToo.Contains(id)) __result = true;
        }
        catch (Exception ex) { Fail(ex); }
    }

    // Postfix on FillRow(ShipyardRow row, Tally limits): the row's display
    // name gains the service years. FillRow sets Name afresh from
    // Shipyards.NameOf each time it runs, so the years are added once per
    // fill. Name is only read by the row's XAML binding; DCM sorts and
    // groups by the entry, not by this text.
    internal static void AfterFillRow(object __instance, object __0)
    {
        try
        {
            object entry = failed || __0 == null ? null : rowEntry?.GetValue(__0);
            if (entry != null && !(bool)ground.GetValue(entry) && Own(__instance, entry)) Name(__0, unit.GetValue(entry) as string);
        }
        catch (Exception ex) { Fail(ex); }
    }

    // The same on FillAskRow(ShipyardRow row, RequestClass c, Tally limits).
    internal static void AfterFillAsked(object __instance, object __0, object __1)
    {
        try { if (!failed && __0 != null && __1 != null && Own(__instance, askedEntry.GetValue(__1))) Name(__0, askedUnit.GetValue(__1) as string); }
        catch (Exception ex) { Fail(ex); }
    }

    // Whether the campaign itself sells this entry. DCM's own stand-ins for a
    // class that may be asked for have none (null) and count as its own.
    internal static bool Own(object model, object entry)
    {
        if (entry == null || catalogue == null || model == null) return true;
        var list = (IList)catalogue.GetValue(definition.GetValue(state.GetValue(sim.GetValue(model))));
        if (!ReferenceEquals(list, listed) || list.Count != listedCount) { own = new HashSet<object>(list.Cast<object>()); listed = list; listedCount = list.Count; }
        return own.Contains(entry);
    }

    private static void Name(object row, string id)
    {
        if (id == null || !InWorld()) return;
        string label = Years(id), shown = name.GetValue(row, null) as string ?? "";
        if (label.Length > 0 && !shown.EndsWith(label, StringComparison.Ordinal)) name.SetValue(row, shown + label, null);
    }

    // The year a unit entered service, 0 when nobody says.
    internal static int FirstYear(string id) =>
        id != null && WorldShipyardYears.Ships.TryGetValue(id, out var years) && years.First != 0 ? years.First : WorldUnitLists.YearOf(id);

    // A single known year says nothing about the end of service, so it stands alone: no "since".
    internal static string Years(string id)
    {
        int first = FirstYear(id);
        if (WorldShipyardYears.Ships.TryGetValue(id, out var years)) return Label(first, years.Last);
        return first == 0 ? "" : first > Year ? Label(first, 0) : " \u00b7 " + first;
    }

    // Calendar years only. DCM's own IN SERVICE column on the same row is a
    // count of hulls against the class limit ("2 / 4"), so the words
    // "in service" are not used here.
    internal static string Label(int first, int last) =>
        last != 0 ? (first != 0 && first <= last ? " \u00b7 " + first + "-" + last : " \u00b7 until " + last) :
        first == 0 ? "" :
        first > Year ? " \u00b7 from " + first :
        " \u00b7 since " + first;
}
