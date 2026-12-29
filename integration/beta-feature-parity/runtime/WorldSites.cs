using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Global Command Operations with the Construction Extension for Dynamic Campaign
// Mod (Workshop 3849094699, DCMBuildings.dll). It opens a campaign with the real
// power plants, dams, bases and works of the nations on each side.
//
// 1. Countries of the land war. The add-on reads the nations of each side, and
//    Finland, Belarus and the Baltic states have none in GCO: they fight on land
//    with their neighbours' side ("landNations"). They get their sites too, and
//    Saudi Arabia, which the game calls "Saudi", is found by its full name.
// 2. Sites outside the land grid. The add-on hands a site to the holder of the
//    nearest base when no base of its own side is in reach. GCO has few bases in
//    some countries, so a Turkish dam became Russian on the first day. A site the
//    campaign opened with now falls only when a base that served it has fallen.
//
// 3. The first look. The add-on sends a message for every enemy site one side
//    sees, and in its first look, at the start of a campaign, that is each one
//    beside a border or a base: 38 at once. Those go on the map without a message.
//
// The add-on is optional and may change: without it, or when it no longer has
// these parts, nothing is patched and it runs as its author made it.
internal static class WorldSites
{
    private const string HarmonyId = "io.github.sest-hobby.world-sites";
    internal static bool On = true;
    private static bool tried, stopped;
    private static FieldInfo owners, stateDefinition, definitionId, landNations, bases, sides, sideId, sideNations, baseSide, baseLat, baseLon;
    private static FieldInfo siteSeeded, siteSide, siteLat, siteLon, portReach, baseReach;

    private static void Stop(string what, Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure(what, ex);
    }

    private static FieldInfo F(Type t, string name) => t.GetField(name, Api.All) ?? throw new MissingFieldException(t.FullName, name);

    // Called when a campaign's land grid is read, which is before the add-on
    // places its first site and after every mod has loaded.
    internal static void Attach(Type definition)
    {
        if (tried || !On) return;
        tried = true;
        var addOn = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "DCMBuildings");
        if (addOn == null) return;
        try { Install(addOn, definition); }
        catch (Exception ex) { Stop("Construction sites of GCO left as the Construction Extension places them", ex); }
    }

    private static void Install(Assembly a, Type definition)
    {
        var state = definition.Assembly.GetType("DynamicCampaignMod.Core.State.CampaignState", true);
        var baseRow = definition.Assembly.GetType("DynamicCampaignMod.Core.Data.BaseDefinition", true);
        stateDefinition = F(state, "Definition"); definitionId = F(definition, "id"); landNations = F(definition, "landNations"); bases = F(definition, "bases");
        var sideRow = definition.Assembly.GetType("DynamicCampaignMod.Core.Data.SideDefinition", true);
        sides = F(definition, "sides"); sideId = F(sideRow, "id"); sideNations = F(sideRow, "nations");
        baseSide = F(baseRow, "side"); baseLat = F(baseRow, "lat"); baseLon = F(baseRow, "lon");

        var run = a.GetType("DCMBuildings.Seeding", true).GetMethods(Api.All).Single(m => m.Name == "Run" && m.IsStatic && m.GetParameters().Length == 2);
        var start = a.GetType("DCMBuildings.Seeding+StartSites", true);
        var make = start.GetConstructors(Api.All).Single(c => !c.IsStatic && c.GetParameters().Length == 2);
        owners = F(start, "owners");

        var sites = a.GetType("DCMBuildings.Installations", true);
        var site = a.GetType("DCMBuildings.Installation", true);
        var kind = a.GetType("DCMBuildings.InstallationDef", true);
        var cutOff = sites.GetMethods(Api.All).Single(m => m.Name == "CutOff" && m.GetParameters().Length == 3 && m.GetParameters()[1].ParameterType == site && m.GetParameters()[2].ParameterType == kind);
        siteSeeded = F(site, "Seeded"); siteSide = F(site, "Side"); siteLat = F(site, "Lat"); siteLon = F(site, "Lon");
        portReach = F(kind, "nearPortNm"); baseReach = F(kind, "maxFromBaseNm");
        if (owners.FieldType != typeof(Dictionary<string, string>) || landNations.FieldType != typeof(Dictionary<string, string>) || sideNations.FieldType != typeof(List<string>) || cutOff.ReturnType != typeof(string) ||
            siteSeeded.FieldType != typeof(bool) || siteLat.FieldType != typeof(double) || portReach.FieldType != typeof(double) || baseReach.FieldType != typeof(double))
            throw new MissingMemberException("captured StartSites.owners and Installations.CutOff");
        Api.Hooks(run, typeof(WorldSites), nameof(BeforeRun), null, HarmonyId, nameof(AfterRun));
        Api.Postfix(make, typeof(WorldSites), nameof(AfterStartSites), HarmonyId);
        Api.Postfix(cutOff, typeof(WorldSites), nameof(AfterCutOff), HarmonyId);
        FirstLook(a, sites);
        Api.Log("GCO construction sites installed: the land war's countries have theirs");
    }

    private static FieldInfo nextLook, quiet;

    private static void FirstLook(Assembly a, Type sites)
    {
        try
        {
            var mod = a.GetType("DCMBuildings.ModState", true);
            nextLook = F(mod, "NextScout"); quiet = F(sites, "Quiet");
            var scout = sites.GetMethods(Api.All).Single(m => m.Name == "Scout" && m.IsStatic && m.GetParameters().Length == 2 && m.GetParameters()[1].ParameterType == mod);
            if (nextLook.FieldType != typeof(DateTime) || !quiet.IsStatic || quiet.FieldType != typeof(bool)) throw new MissingFieldException("captured ModState.NextScout and Installations.Quiet");
            Api.Hooks(scout, typeof(WorldSites), nameof(BeforeScout), null, HarmonyId, nameof(AfterScout));
        }
        catch (Exception ex) { Api.LogFailure("Construction Extension: every site of the first look keeps its message", ex); }
    }

    internal static void BeforeScout(object __0, object __1, ref bool __state)
    {
        __state = false;
        if (stopped || __1 == null || Gco(__0) == null || (DateTime)nextLook.GetValue(__1) != default(DateTime) || (bool)quiet.GetValue(null)) return;
        __state = true;
        quiet.SetValue(null, true);
    }

    internal static void AfterScout(bool __state)
    {
        if (__state) quiet.SetValue(null, false);
    }

    private static object Gco(object state)
    {
        object definition = state == null ? null : stateDefinition.GetValue(state);
        return definition != null && GcoCampaigns.Is(definitionId.GetValue(definition) as string) ? definition : null;
    }

    // The add-on compares names without case, spaces, hyphens and underscores.
    internal static string Plain(string name) => name.Replace("_", "").Replace(" ", "").Replace("-", "").ToLowerInvariant();

    // Placing the sites, the add-on reads the nations of each side several times.
    // The countries stand among them for that one call only: everywhere else a
    // side's nations are those that have a navy to command.
    private static readonly List<KeyValuePair<List<string>, string>> lent = new List<KeyValuePair<List<string>, string>>();

    internal static void BeforeRun(object __0)
    {
        if (stopped) return;
        try
        {
            object definition = Gco(__0);
            if (definition == null) return;
            var known = new Dictionary<string, string>();
            var of = new Dictionary<string, List<string>>();
            foreach (object side in (IEnumerable)sides.GetValue(definition))
            {
                var nations = (List<string>)sideNations.GetValue(side);
                string id = (string)sideId.GetValue(side);
                if (nations == null || id == null) continue;
                of[id] = nations;
                foreach (string nation in nations) known[Plain(nation)] = id;
            }
            var before = new HashSet<string>(known.Keys);
            Extend(known, (Dictionary<string, string>)landNations.GetValue(definition));
            foreach (var more in known)
                if (!before.Contains(more.Key) && of.TryGetValue(more.Value, out var nations))
                {
                    nations.Add(more.Key);
                    lent.Add(new KeyValuePair<List<string>, string>(nations, more.Key));
                }
        }
        catch (Exception ex) { TakeBack(); Stop("Construction sites of the land war's countries left out", ex); }
    }

    internal static void AfterRun() => TakeBack();

    private static void TakeBack()
    {
        foreach (var one in lent) one.Key.Remove(one.Value);
        lent.Clear();
    }

    internal static void AfterStartSites(object __instance, object __0)
    {
        if (stopped) return;
        try
        {
            object definition = Gco(__0);
            if (definition == null) return;
            var known = (Dictionary<string, string>)owners.GetValue(__instance);
            Extend(known, (Dictionary<string, string>)landNations.GetValue(definition));
        }
        catch (Exception ex) { Stop("Construction sites of the land war's countries left out", ex); }
    }

    internal static void Extend(Dictionary<string, string> known, Dictionary<string, string> lands)
    {
        foreach (var land in lands ?? new Dictionary<string, string>())
            if (land.Value != null && land.Value != WorldLand.Neutral && !known.ContainsKey(Plain(land.Key))) known[Plain(land.Key)] = land.Value;
        if (known.TryGetValue("saudi", out var side) && !known.ContainsKey("saudiarabia")) known["saudiarabia"] = side;
    }

    internal static void AfterCutOff(object __0, object __1, object __2, ref string __result)
    {
        if (stopped || __result == null) return;
        try
        {
            object definition = Gco(__0);
            if (definition == null || !(bool)siteSeeded.GetValue(__1)) return;
            double reach = (double)portReach.GetValue(__2);
            if (reach <= 0) reach = (double)baseReach.GetValue(__2);
            if (reach <= 0) reach = 100;
            string side = (string)siteSide.GetValue(__1);
            double lat = (double)siteLat.GetValue(__1), lon = (double)siteLon.GetValue(__1);
            foreach (object b in (IEnumerable)bases.GetValue(definition))
                if (b != null && (string)baseSide.GetValue(b) == side && Miles(lat, lon, (double)baseLat.GetValue(b), (double)baseLon.GetValue(b)) <= reach) return;
            __result = null;
        }
        catch (Exception ex) { Stop("Construction sites far from a base left to the Construction Extension", ex); }
    }

    private static double Miles(double lat1, double lon1, double lat2, double lon2)
    {
        const double rad = Math.PI / 180;
        double a = lat1 * rad, b = lat2 * rad, d = (lon2 - lon1) * rad;
        return Math.Acos(Math.Max(-1, Math.Min(1, Math.Sin(a) * Math.Sin(b) + Math.Cos(a) * Math.Cos(b) * Math.Cos(d)))) * 3440.065;
    }
}
