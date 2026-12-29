using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// The other mods' boxes beside the map cursor (MapReadoutsApart=1 in
// [Runtime], default on; owner, 23 Dec 2026: "ui overlapping").
//
// R.A.T.S. Topographic Map (1.8.1) shows its cursor height box 18 px right
// of and 20 px below the cursor on every map it decorates, above the cursor
// near the map's lower edge (MapDecoration.OnMouseMove; a Border on a Canvas
// in the map's parent Panel). Two other boxes stand at that spot:
// - on the tactical map, MNO's own cursor notes, until they got one box that
//   asks here where Topographic Map's is (MapCursorNotes, Topo below);
// - on the campaign map, Dynamic Campaign Mod's weather readout (a Border at
//   the cursor's place on the map, 18 px right and 16 px below, above the
//   cursor within 170 px of the lower edge; WeatherMapLayer.ShowHover).
//   Topographic Map is on that map because MNO carries it there
//   (TopoCampaignMap), so the two meeting is MNO's to settle: after DCM has
//   placed its readout (a postfix on ShowHover, and once more when the mouse
//   moves over the map, by which time Topographic Map has placed its own),
//   the readout is put on the cursor's other side, or beyond Topographic
//   Map's box, by DCM's own means: its alignment and margin about the
//   cursor's place (MapCursorRules.Vertical). DCM sets both again on every
//   move, so with Topographic Map's box gone its readout is where DCM puts
//   it; nothing is left changed.
//
// Topographic Map's box is read where it is, per map, each time: its host
// (the static TopoHost.Instance), the host's fields that hold a decoration
// (one, or a list of them; found by what a decoration is: a field `readout`
// that is a Noesis element and a field that is the map), the box's place on
// its Canvas and its last drawn height. Nothing of Topographic Map or Dynamic
// Campaign Mod is replaced or measured; a member that is not there leaves
// that part off with one log line, and MNO's own notes then stand above the
// cursor, which Topographic Map's box leaves free except at the map's lower
// edge.
//
// Not covered: Dynamic Campaign Mod's four other readouts on the campaign
// map (supply lanes, land fronts, land plans, other commands' forces). They
// show only over those things, at the same spot below the cursor. The lane
// readout follows the weather readout to its side by DCM's own rule
// (LaneLayer reads WeatherMapLayer.Readout); the others can still lie on
// Topographic Map's box.
internal static class MapReadouts
{
    internal const string HarmonyId = "io.github.sest-hobby.map-readouts";
    internal const string TopoHostType = "SeaPowerTopo.TopoHost";
    internal const string TopoReadoutField = "readout";
    internal const string CampaignLayerType = "DynamicCampaignMod.UI.Map.WeatherMapLayer";
    // Dynamic Campaign Mod's own distances from the cursor (ShowHover's margins).
    internal const double CampaignAbove = 12, CampaignBelow = 16;
    // The height DCM itself assumes for a readout not drawn yet (LaneLayer).
    internal const double CampaignUnknownHeight = 120;
    private const double RetryEvery = 10;
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static bool on, topoBound, topoOff, campaignOff, campaignLogged;
    private static double nextTopoTry, topoQuietUntil;
    private static PropertyInfo topoInstance;
    private static FieldInfo[] topoHolders;
    private static FieldInfo decorationMap, decorationReadout;
    private static FieldInfo layerHover, layerHoverAt;
    private static WeakReference campaignLayer;
    private static readonly ConditionalWeakTable<object, object> watched = new ConditionalWeakTable<object, object>();
    private static Noesis.MouseEventHandler campaignMoved;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal static void Start(Assembly native, bool enabled)
    {
        on = enabled;
        if (!enabled)
        {
            Api.Log("map readouts apart off (MapReadoutsApart=0): MNO's cursor notes stand above the cursor whatever else shows there, "
                + "and Dynamic Campaign Mod's weather readout stays where it puts it");
            return;
        }
        try
        {
            DcmAttach.When(native, "map readouts apart", BindCampaign,
                error => Api.LogFailure("map readouts: Dynamic Campaign Mod's weather readout is left where it puts it", error));
        }
        catch (Exception error)
        {
            Api.LogFailure("map readouts: Dynamic Campaign Mod's weather readout is left where it puts it", error);
        }
    }

    // ---- R.A.T.S. Topographic Map's cursor height box ----

    // What a decoration is: a type with an element named `readout` and the
    // map it is on. Out: the host's static Instance, its fields that hold
    // one (or a list of them), and the decoration's two fields.
    internal static bool BindTopo(Type host, Type mapType, out PropertyInfo instance, out FieldInfo[] holders, out FieldInfo map, out FieldInfo readout, out string why)
    {
        instance = null; holders = null; map = null; readout = null; why = null;
        PropertyInfo found = host.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (found == null || found.GetGetMethod(true) == null || !found.PropertyType.IsAssignableFrom(host))
        {
            why = host.FullName + " has no static Instance";
            return false;
        }
        Type decoration = null;
        var held = new List<FieldInfo>();
        for (Type type = host; type != null && type != typeof(object); type = type.BaseType)
            foreach (FieldInfo field in type.GetFields(Fields | BindingFlags.DeclaredOnly))
            {
                Type kind = Element(field.FieldType) ?? field.FieldType;
                if (decoration == null)
                {
                    FieldInfo box = kind.GetField(TopoReadoutField, Fields);
                    if (box == null || !typeof(Noesis.FrameworkElement).IsAssignableFrom(box.FieldType)) continue;
                    FieldInfo where = null;
                    foreach (FieldInfo candidate in kind.GetFields(Fields))
                        if (mapType.IsAssignableFrom(candidate.FieldType)) { where = candidate; break; }
                    if (where == null) continue;
                    decoration = kind; map = where; readout = box;
                }
                if (kind == decoration) held.Add(field);
            }
        if (decoration == null)
        {
            why = host.FullName + " keeps no map decoration with a `" + TopoReadoutField + "` element";
            return false;
        }
        instance = found;
        holders = held.ToArray();
        return true;
    }

    // T of a List<T> (or any one-argument generic collection).
    private static Type Element(Type type)
    {
        if (!type.IsGenericType || !typeof(IEnumerable).IsAssignableFrom(type)) return null;
        Type[] arguments = type.GetGenericArguments();
        return arguments.Length == 1 ? arguments[0] : null;
    }

    private static bool TryBindTopo()
    {
        if (Now < nextTopoTry) return false;
        nextTopoTry = Now + RetryEvery;
        Type host = null;
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            try { host = assembly.GetType(TopoHostType, false); }
            catch { host = null; }
            if (host != null) break;
        }
        if (host == null) return false;   // not installed, or not loaded yet
        if (!BindTopo(host, typeof(MapControl.MapBase), out topoInstance, out topoHolders, out decorationMap, out decorationReadout, out string why))
        {
            topoOff = true;
            Api.Log("map readouts: R.A.T.S. Topographic Map's cursor height box is not where it was (" + why + "); MNO's cursor notes stand above the cursor, "
                + "Dynamic Campaign Mod's weather readout where it puts it");
            return false;
        }
        topoBound = true;
        return true;
    }

    // The decoration's box on this map, null when Topographic Map is not
    // running or has not decorated this map.
    internal static object ReadoutOf(object host, FieldInfo[] holders, FieldInfo mapField, FieldInfo readoutField, object map)
    {
        if (host == null) return null;
        foreach (FieldInfo holder in holders)
        {
            object held = holder.GetValue(host);
            if (held == null) continue;
            if (held is IList list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    object decoration = list[i];
                    if (decoration != null && ReferenceEquals(mapField.GetValue(decoration), map)) return readoutField.GetValue(decoration);
                }
            }
            else if (held is IEnumerable many)
            {
                foreach (object decoration in many)
                    if (decoration != null && ReferenceEquals(mapField.GetValue(decoration), map)) return readoutField.GetValue(decoration);
            }
            else if (ReferenceEquals(mapField.GetValue(held), map)) return readoutField.GetValue(held);
        }
        return null;
    }

    // Topographic Map's cursor height box on this map, as it shows now: its
    // top and bottom edge in the map's own view coordinates. False when it
    // shows none there (not installed, switched off, readout off, the mouse
    // over land it has no height for), or MapReadoutsApart=0.
    internal static bool Topo(Noesis.FrameworkElement map, out double top, out double bottom)
    {
        top = bottom = 0;
        if (!on || topoOff || map == null) return false;
        try
        {
            if (!topoBound && !TryBindTopo()) return false;
            if (topoQuietUntil > 0 && Now < topoQuietUntil) return false;
            object host;
            try { host = topoInstance.GetValue(null, null); }
            catch { topoQuietUntil = Now + RetryEvery; return false; }   // its plugin is loaded but not running
            if (host == null) return false;
            var readout = ReadoutOf(host, topoHolders, decorationMap, decorationReadout, map) as Noesis.FrameworkElement;
            if (readout == null || readout.Visibility != Noesis.Visibility.Visible) return false;
            double height = Height(readout, MapCursorRules.UnknownHeight);
            var parent = Noesis.VisualTreeHelper.GetParent(readout) as Noesis.UIElement;
            float onCanvas = parent is Noesis.Canvas ? Noesis.Canvas.GetTop(readout) : float.NaN;
            if (parent != null && !float.IsNaN(onCanvas))
                top = parent.TranslatePoint(new Noesis.Point(0, 0), map).Y + onCanvas;   // where it was just put, before the next layout
            else
                top = readout.TranslatePoint(new Noesis.Point(0, 0), map).Y;            // placed another way: where it was last drawn
            bottom = top + height;
            return true;
        }
        catch (Exception error)
        {
            topoOff = true;
            Api.LogFailure("map readouts: R.A.T.S. Topographic Map's cursor height box could not be read; MNO's cursor notes stand above the cursor, "
                + "Dynamic Campaign Mod's weather readout where it puts it", error);
            return false;
        }
    }

    // Another mod's box is never measured here, only read: its last drawn
    // height, as Topographic Map itself uses for its own box. Before its
    // first drawing that is 0; `unknown` then stands in for it.
    internal static double Height(Noesis.FrameworkElement element, double unknown)
    {
        double height = element.ActualHeight;
        return height > 0 && !double.IsInfinity(height) ? height : unknown;
    }

    // ---- Dynamic Campaign Mod's weather readout on the campaign map ----

    internal static void BindCampaignMembers(Assembly dcm, out FieldInfo hover, out FieldInfo hoverAt, out MethodInfo showHover)
    {
        Type layer = Api.Type(dcm, CampaignLayerType);
        hover = layer.GetField("_hover", Fields);
        if (hover == null || !typeof(Noesis.FrameworkElement).IsAssignableFrom(hover.FieldType)) throw new MissingFieldException(layer.FullName, "_hover");
        hoverAt = layer.GetField("_hoverAt", Fields);
        if (hoverAt == null || hoverAt.FieldType != typeof(Noesis.Point?)) throw new MissingFieldException(layer.FullName, "_hoverAt");
        showHover = Api.Method(layer, "ShowHover", typeof(void), typeof(MapControl.MapBase));
        if (showHover.IsStatic) throw new MissingMethodException(layer.FullName, "ShowHover (instance)");
    }

    private static void BindCampaign(Assembly dcm)
    {
        BindCampaignMembers(dcm, out layerHover, out layerHoverAt, out MethodInfo showHover);
        campaignMoved = CampaignMouseMoved;
        Api.Postfix(showHover, typeof(MapReadouts), nameof(AfterCampaignHover), HarmonyId + ".campaign");
        Api.Log("map readouts apart installed: on the campaign map Dynamic Campaign Mod's weather readout stands clear of R.A.T.S. Topographic Map's cursor height box");
    }

    // Postfix on WeatherMapLayer.ShowHover(MapBase map): DCM has just placed
    // its readout (every mouse move over the map, and every 0.2 s after).
    internal static void AfterCampaignHover(object __instance, object __0)
    {
        if (campaignOff || __instance == null) return;
        try
        {
            if (!(__0 is Noesis.FrameworkElement map)) return;
            if (campaignLayer == null || !ReferenceEquals(campaignLayer.Target, __instance)) campaignLayer = new WeakReference(__instance);
            if (!watched.TryGetValue(map, out _))
            {
                watched.Add(map, map);
                map.PreviewMouseMove += campaignMoved;
            }
            PlaceCampaign(__instance, map);
        }
        catch (Exception error) { StopCampaign(error); }
    }

    // On the campaign map itself, after its parent's handlers: Topographic
    // Map has placed its box for this move.
    private static void CampaignMouseMoved(object sender, Noesis.MouseEventArgs e)
    {
        if (campaignOff) return;
        try
        {
            object layer = campaignLayer?.Target;
            if (layer != null && sender is Noesis.FrameworkElement map) PlaceCampaign(layer, map);
        }
        catch (Exception error) { StopCampaign(error); }
    }

    private static void StopCampaign(Exception error)
    {
        campaignOff = true;
        Api.LogFailure("map readouts: stopped placing Dynamic Campaign Mod's weather readout; it stays where DCM puts it", error);
    }

    private static void PlaceCampaign(object layer, Noesis.FrameworkElement map)
    {
        var hover = layerHover.GetValue(layer) as Noesis.FrameworkElement;
        var at = (Noesis.Point?)layerHoverAt.GetValue(layer);
        if (hover == null || !at.HasValue || hover.Visibility != Noesis.Visibility.Visible) return;
        if (!Topo(map, out double otherTop, out double otherBottom)) return;   // nothing to stand clear of: DCM's own place
        double height = Height(hover, CampaignUnknownHeight);
        double y = at.Value.Y;
        double top = MapCursorRules.Vertical(y, height, map.ActualHeight, CampaignAbove, CampaignBelow, false, true, otherTop, otherBottom);
        bool above = MapCursorRules.AboveCursor(y, top, height, out double distance);
        Noesis.VerticalAlignment align = above ? Noesis.VerticalAlignment.Bottom : Noesis.VerticalAlignment.Top;
        Noesis.Thickness was = hover.Margin;
        var margin = new Noesis.Thickness(was.Left, above ? 0f : (float)distance, was.Right, above ? (float)distance : 0f);
        if (hover.VerticalAlignment != align) hover.VerticalAlignment = align;
        if (hover.Margin != margin) hover.Margin = margin;
        if (!campaignLogged)
        {
            campaignLogged = true;
            Api.Log("map readouts: R.A.T.S. Topographic Map's cursor height box and Dynamic Campaign Mod's weather readout both show on the campaign map; "
                + "the weather readout stands " + (above ? "above" : "below") + " the cursor, clear of it");
        }
    }
}
