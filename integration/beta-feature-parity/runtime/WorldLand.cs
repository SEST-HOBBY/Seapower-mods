using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Global Command Operations' land war on Dynamic Campaign Mod's land grid.
//
// 1. Sides. The grid is baked with GCO's own sides, and DCM reads each cell's
//    side from the file, so in a war with the player's own Red and Blue half of
//    a country would count as taken before the first shot. After LandMap.For the
//    cells get the side the campaign gives their country. A neutral country's
//    cells are cut off from their neighbours: nobody marches through them.
//    DCM keeps the last map it read, so every call starts from the baked links.
// 2. Speed. Lanes.StateOf looks a sea lane segment up by walking the whole list,
//    several thousand times an hour of campaign time. The place in the list is
//    remembered and checked at each use; DCM's own search runs when it is not
//    there any more. Nothing it returns changes.
internal static class WorldLand
{
    private const string HarmonyId = "io.github.sest-hobby.world-land";
    internal const string Neutral = "neutral";
    internal static bool Memo = true;
    private static bool stopped, laneStopped;
    private static FieldInfo cells, countries, countryName, countrySide, cellCountry, cellSide, neighbours, mapHash, definitionId, landNations;
    private static MethodInfo inputsHash;
    private static Type cellType;
    private static object lastMap;
    private static Array[] baked;
    private static string applied, bakedHash;
    private static WeakReference hashed;

    internal static void Start(Assembly native) =>
        DcmAttach.When(native, "the GCO land war", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO land war sides stopped; the land grid keeps GCO's own sides", ex);
    }

    private static FieldInfo F(Type t, string name) => t.GetField(name, Api.All) ?? throw new MissingFieldException(t.FullName, name);

    internal static void Install(Assembly a)
    {
        var definition = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        var map = a.GetType("DynamicCampaignMod.Core.Sim.LandMap", true);
        cellType = a.GetType("DynamicCampaignMod.Core.Sim.LandCell", true);
        var country = a.GetType("DynamicCampaignMod.Core.Sim.LandCountry", true);
        cells = F(map, "Cells"); countries = F(map, "Countries"); mapHash = F(map, "CampaignHash");
        countryName = F(country, "Name"); countrySide = F(country, "Side");
        cellCountry = F(cellType, "Country"); cellSide = F(cellType, "StartSide"); neighbours = F(cellType, "Neighbours");
        definitionId = F(definition, "id"); landNations = F(definition, "landNations");
        inputsHash = map.GetMethod("CampaignInputsHash", Api.All, null, new[] { definition }, null);
        var read = map.GetMethod("For", Api.All, null, new[] { definition }, null);
        if (read?.IsStatic != true || read.ReturnType != map || inputsHash?.ReturnType != typeof(string) || landNations.FieldType != typeof(Dictionary<string, string>) ||
            !typeof(IList).IsAssignableFrom(cells.FieldType) || !typeof(IEnumerable).IsAssignableFrom(countries.FieldType) || neighbours.FieldType != cellType.MakeArrayType())
            throw new MissingMemberException("captured LandMap.For, Cells, Countries and CampaignInputsHash");
        Api.Postfix(read, typeof(WorldLand), nameof(AfterFor), HarmonyId);
        Api.Log("GCO land war installed: the land grid takes the sides of the war that is played");
        if (Memo) try { InstallLanes(a); } catch (Exception ex) { Api.LogFailure("Sea lane look-up left as Dynamic Campaign Mod has it", ex); }
    }

    internal static void AfterFor(object __0, object __result)
    {
        if (__0 == null) return;
        bool gco = GcoCampaigns.Is(definitionId.GetValue(__0) as string);
        GroundNames.Campaign(gco);
        if (__result == null || !gco) return;
        WorldSites.Attach(__0.GetType());
        if (stopped) return;
        try { Take(__result, (Dictionary<string, string>)landNations.GetValue(__0), __0); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Take(object map, Dictionary<string, string> sides, object definition)
    {
        Sides(map, sides);
        if (hashed != null && ReferenceEquals(hashed.Target, definition)) return;
        // GCO itself keeps DCM's own check that the bake is not out of date. For a
        // line-up of the player's the bake fits when it fits GCO: only the sides
        // and the bases of neutrals differ, and those are given here.
        mapHash.SetValue(map, GcoCampaigns.IsLineup(definitionId.GetValue(definition) as string) ? inputsHash.Invoke(null, new[] { definition }) : bakedHash);
        hashed = new WeakReference(definition);
    }

    private static void Sides(object map, Dictionary<string, string> sides)
    {
        string wanted = string.Join(";", sides.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value));
        if (ReferenceEquals(map, lastMap) && wanted == applied) return;
        var all = (IList)cells.GetValue(map);
        if (!ReferenceEquals(map, lastMap))
        {
            baked = all.Cast<object>().Select(c => (Array)neighbours.GetValue(c)).ToArray();
            bakedHash = (string)mapHash.GetValue(map);
            lastMap = map; applied = null; hashed = null;
        }
        bool changed = false;
        foreach (object c in (IEnumerable)countries.GetValue(map))
        {
            string side = sides.TryGetValue((string)countryName.GetValue(c), out var s) ? s : Neutral;
            if (side == (string)countrySide.GetValue(c)) continue;
            countrySide.SetValue(c, side);
            changed = true;
        }
        if (changed || applied != null)
        {
            string Side(object cell) => sides.TryGetValue((string)cellCountry.GetValue(cell), out var s) ? s : Neutral;
            var none = Array.CreateInstance(cellType, 0);
            for (int i = 0; i < all.Count; i++)
            {
                string side = Side(all[i]);
                cellSide.SetValue(all[i], side);
                var open = side == Neutral ? new object[0] : baked[i].Cast<object>().Where(n => Side(n) != Neutral).ToArray();
                Array links = open.Length == 0 ? none : open.Length == baked[i].Length ? baked[i] : Array.CreateInstance(cellType, open.Length);
                if (!ReferenceEquals(links, none) && !ReferenceEquals(links, baked[i])) Array.Copy(open, links, open.Length);
                neighbours.SetValue(all[i], links);
            }
            Api.Log("GCO land war: " + all.Count + " land cells take the sides of this war");
        }
        applied = wanted;
    }

    // ---- Sea lane segments ----------------------------------------------

    private static Func<object, object> segmentsOf;
    private static Func<object, string> idOf;
    private static readonly Dictionary<string, int> places = new Dictionary<string, int>(StringComparer.Ordinal);

    private static void InstallLanes(Assembly a)
    {
        var lanes = a.GetType("DynamicCampaignMod.Core.Sim.Lanes", true);
        var segment = a.GetType("DynamicCampaignMod.Core.State.LaneSegmentState", true);
        var find = lanes.GetMethod("StateOf", Api.All, null, new[] { typeof(string) }, null);
        var state = F(lanes, "_state");
        var seaLanes = F(state.FieldType, "SeaLanes");
        var segments = F(seaLanes.FieldType, "Segments");
        var id = F(segment, "Id");
        if (find?.ReturnType != segment || id.FieldType != typeof(string) || !typeof(IList).IsAssignableFrom(segments.FieldType))
            throw new MissingMemberException("captured Lanes.StateOf(string) and LaneState.Segments");
        var x = Expression.Parameter(typeof(object));
        segmentsOf = Expression.Lambda<Func<object, object>>(Expression.Convert(Expression.Field(Expression.Field(Expression.Field(Expression.Convert(x, lanes), state), seaLanes), segments), typeof(object)), x).Compile();
        idOf = Expression.Lambda<Func<object, string>>(Expression.Field(Expression.Convert(x, segment), id), x).Compile();
        Api.Hooks(find, typeof(WorldLand), nameof(BeforeStateOf), null, HarmonyId + ".lanes");
    }

    internal static bool BeforeStateOf(object __instance, string __0, ref object __result)
    {
        if (laneStopped || __0 == null) return true;
        try
        {
            var list = (IList)segmentsOf(__instance);
            lock (places)
            {
                if (places.TryGetValue(__0, out int at) && at < list.Count && idOf(list[at]) == __0) { __result = list[at]; return false; }
                if (places.Count > 20000) places.Clear();
                for (int i = 0; i < list.Count; i++)
                    if (idOf(list[i]) == __0) { places[__0] = i; __result = list[i]; return false; }
            }
            __result = null;
            return false;
        }
        catch (Exception ex) { laneStopped = true; Api.LogFailure("Sea lane look-up left as Dynamic Campaign Mod has it", ex); return true; }
    }
}
