using System;
using System.Collections.Generic;
using System.Linq;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using UniRx;

namespace Sest.RuntimeFixes;

// "Show ranges" in the right-click menu of the player's own unit and of a
// contact whose class is reported (owner, 29 Dec 2026: the entries Better TacMap
// had went with it in 1.2.14). Original code. Ticked ranges stay on the tactical
// map for that unit, whichever unit is selected, until they are unticked, the
// unit is lost or the mission ends. MapTools.cs draws them.
internal static class RangeMenu
{
    private const string HarmonyId = "io.github.sest-hobby.range-menu";
    private const string AllWeapons = "all-weapons", RadarReach = "radar-reach";
    private static readonly Dictionary<ObjectBase, HashSet<string>> shown = new Dictionary<ObjectBase, HashSet<string>>();
    private static bool stopped;

    // Set while the map tools run: never beside Better TacMap, which has its own entries.
    internal static bool Ready;
    internal static bool Any => shown.Count > 0;

    internal static HookPlan[] Plan(System.Reflection.Assembly game)
    {
        var menu = typeof(TrulyObservableCollection<ContextMenuItem>);
        return new[]
        {
            new HookPlan(Api.Method(Api.Type(game, "SeapowerUI.ViewModels.ObjectBaseViewModel"), "GetContextMenuItems", menu), typeof(RangeMenu), null, nameof(AfterOwnMenu), null, null),
            new HookPlan(Api.Method(Api.Type(game, "SeapowerUI.MapUnitViewModel"), "GetContextMenuItems", menu), typeof(RangeMenu), null, nameof(AfterMapMenu), null, null)
        };
    }

    // On its own: without the menu the map layers still work.
    internal static void Install(System.Reflection.Assembly game)
    {
        try { foreach (var h in Plan(game)) h.Apply(HarmonyId); }
        catch (Exception ex) { Stop("right-click ranges not installed", ex); }
    }

    private static void Stop(string what, Exception ex)
    {
        stopped = true;
        shown.Clear();
        Api.LogFailure(what + "; the game's own menu is unchanged", ex);
    }

    internal static void Reset() { shown.Clear(); Ready = false; }

    internal static void AfterOwnMenu(ObjectBaseViewModel __instance, TrulyObservableCollection<ContextMenuItem> __result) => Add(__instance?._objectBase, __result);
    internal static void AfterMapMenu(MapUnitViewModel __instance, TrulyObservableCollection<ContextMenuItem> __result) => Add(__instance?.Unit?.BaseObject, __result);

    // Yours, or a contact in view whose reported class is its real one.
    private static bool Known(ObjectBase o, out bool contact, out GeoPosition at)
    {
        contact = false; at = default;
        if (!TacticalPicture.Alive(o) || !o.isUnit() || o._obp == null) return false;
        if (TacticalPicture.Ours(o)) { at = o._geoPosition; return true; }
        var v = TacticalPicture.Contact(o);
        if (v == null || !TacticalPicture.ClassKnown(v)) return false;
        contact = true; at = v.Position.Value;
        return true;
    }

    private static void Add(ObjectBase unit, TrulyObservableCollection<ContextMenuItem> menu)
    {
        if (stopped || !Ready || menu == null) return;
        try
        {
            if (!TacticalPicture.Playing || !Known(unit, out bool contact, out _)) return;
            var weapons = MapToolsRules.Entries(MapTools.Weapons(unit, contact));
            var sensors = MapToolsRules.Entries(MapTools.Sensors(unit, contact));
            var items = new TrulyObservableCollection<ContextMenuItem>();
            if (weapons.Count > 0) items.Add(Tick(unit, AllWeapons, "Farthest weapons"));
            if (!contact && sensors.Any(s => s.Target == 3)) items.Add(Tick(unit, RadarReach, "Radar reach: ships and high aircraft"));
            if (weapons.Count > 0) items.Add(new ContextMenuItem("Each weapon", List(unit, "w:", weapons)));
            if (sensors.Count > 0) items.Add(new ContextMenuItem("Each sensor", List(unit, "s:", sensors)));
            if (shown.ContainsKey(unit)) items.Add(new ContextMenuItem("Hide this unit's ranges", null, new DelegateCommand((Action<object>)(_ => { shown.Remove(unit); MapTools.Refresh(); }))));
            if (shown.Keys.Any(k => !ReferenceEquals(k, unit))) items.Add(new ContextMenuItem("Hide all ranges", null, new DelegateCommand((Action<object>)(_ => { shown.Clear(); MapTools.Refresh(); }))));
            if (items.Count > 0) menu.Add(new ContextMenuItem("Show ranges", items));
        }
        catch (Exception ex) { Stop("right-click ranges stopped", ex); }
    }

    private static TrulyObservableCollection<ContextMenuItem> List(ObjectBase unit, string kind, List<MapToolsRules.Weapon> entries)
    {
        var o = new TrulyObservableCollection<ContextMenuItem>();
        foreach (var e in entries) o.Add(Tick(unit, kind + e.Name, MapToolsRules.Text(e)));
        return o;
    }

    private static ContextMenuItem Tick(ObjectBase unit, string key, string text)
    {
        bool on = shown.TryGetValue(unit, out var keys) && keys.Contains(key);
        return new ContextMenuItem(text, null, new DelegateCommand((Action<object>)(_ => Toggle(unit, key))), null, new ReactiveProperty<bool>(on).ToReadOnlyReactiveProperty());
    }

    private static void Toggle(ObjectBase unit, string key)
    {
        if (!shown.TryGetValue(unit, out var keys)) shown[unit] = keys = new HashSet<string>();
        if (!keys.Remove(key)) keys.Add(key);
        if (keys.Count == 0) shown.Remove(unit);
        MapTools.Refresh();
    }

    // Once a second, with the map tools' picture. What a layer already draws for
    // the selected unit is left out. A contact out of view keeps its ticks.
    internal static void Draw(Action<ObjectBase, GeoPosition, IEnumerable<MapToolsRules.Ring>> draw, ObjectBase selected, bool weaponLayer, bool radarLayer)
    {
        if (shown.Count == 0) return;
        foreach (var gone in shown.Keys.Where(k => !TacticalPicture.Alive(k)).ToList()) shown.Remove(gone);
        foreach (var p in shown)
        {
            var o = p.Key;
            if (!Known(o, out bool contact, out var at)) continue;
            bool layered = ReferenceEquals(o, selected);
            var weapons = MapTools.Weapons(o, contact);
            double heading = contact ? 0 : o.Heading.Value;
            if (p.Value.Contains(AllWeapons) && !(layered && weaponLayer)) draw(o, at, MapToolsRules.Rings(weapons, heading, contact));
            if (p.Value.Contains(RadarReach) && !contact && !(layered && radarLayer)) draw(o, at, MapTools.Radars(o));
            var rings = new List<MapToolsRules.Ring>();
            foreach (var w in MapToolsRules.Entries(weapons)) if (p.Value.Contains("w:" + w.Name)) rings.Add(MapToolsRules.One(w, heading, contact, 60 + 25 * rings.Count));
            // A sensor's arcs are true bearings already.
            foreach (var s in MapToolsRules.Entries(MapTools.Sensors(o, contact))) if (p.Value.Contains("s:" + s.Name)) rings.Add(MapToolsRules.One(s, 0, contact, 60 + 25 * rings.Count));
            if (rings.Count > 0) draw(o, at, rings);
        }
    }
}
