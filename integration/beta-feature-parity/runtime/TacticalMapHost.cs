using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using SeaPower;

namespace Sest.RuntimeFixes;

// The in-battle tactical map for a SEST layer drawn without Dynamic Campaign
// Mod: the game API that SeaIceMap.cs and WorldStormsMap.cs use (R.A.T.S.
// Topographic Map's, on Sea Power 0.9.3), bound once and shared. Those two
// keep their own copies for now (shipped in 1.2); MissionWeatherMap is the
// first layer on this one.
// - the Layers menu entry: a SeapowerUI.MapLayer made with its internal
//   .ctor(MapDisplayState, in GizmoLayerManager.Entry, bool), added to
//   MapDisplayState.Tactical's Layers, LayersByName and LayersById, its menu
//   text in the language dictionary under "maplayers<name>";
// - the map: a postfix on MapControl.RenderedLayer.OnRender gives the
//   rendering MapBase (MapPanel.ParentMap); the tactical one is the map whose
//   DataContext is Globals._mainGameViewModel.Map.DisplayMap;
// - drawing: a Noesis Canvas in the map right after its first RenderedLayer
//   (the globe texture: unit symbols stay on top), else in the map's parent
//   Panel after the map; geo to view through MapBase.TryLocationToView, view
//   to geo through TryViewToGeoPosition.
// Bind checks every member by reflection before a layer patches anything;
// the projection members are then called typed.
internal static class TacticalMapHost
{
    private static bool bound;
    private static MethodInfo tactical, layersByName, layersById, layersList, layerVisible, layerSetVisible, languageInstance, languageDictionary, dictionarySet;
    private static MethodInfo parentMap, sceneMap, displayMap;
    private static ConstructorInfo layerCtor, entryCtor;
    private static FieldInfo mainGameViewModel;
    internal static Type RenderedLayerType;
    internal static MethodInfo RenderMethod, GameUpdate;

    private static MethodInfo M(Type t, string name, Type returns, bool isStatic, params Type[] args)
    {
        var m = t.GetMethod(name, Api.All, null, args, null);
        Member(t.Name + "." + name, m != null && m.ReturnType == returns && m.IsStatic == isStatic);
        return m;
    }

    private static void Member(string name, bool ok)
    {
        if (!ok) throw new MissingMemberException("Sea Power 0.9.3 " + name);
    }

    internal static void Bind(Assembly game)
    {
        if (bound) return;
        Type T(string n) => Api.Type(game, n);
        var displayState = T("SeapowerUI.MapDisplayState");
        var mapLayer = T("SeapowerUI.MapLayer");
        var entry = T("SeapowerUI.GizmoLayerManager+Entry");
        var mapPanel = T("MapControl.MapPanel");
        var mapBase = T("MapControl.MapBase");
        var rendered = T("MapControl.RenderedLayer");
        var language = T("SeaPower.LanguageResourceHandler");
        var point = typeof(Noesis.Point);
        tactical = M(displayState, "get_Tactical", displayState, true);
        layersByName = M(displayState, "get_LayersByName", typeof(IReadOnlyDictionary<,>).MakeGenericType(typeof(string), mapLayer), false);
        layersById = M(displayState, "get_LayersById", typeof(IReadOnlyDictionary<,>).MakeGenericType(typeof(int), mapLayer), false);
        layersList = M(displayState, "get_Layers", typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(mapLayer), false);
        layerVisible = M(mapLayer, "get_Visible", typeof(bool), false);
        // Not required: without it a layer only starts as it was made.
        layerSetVisible = mapLayer.GetMethod("set_Visible", Api.All, null, new[] { typeof(bool) }, null);
        layerCtor = mapLayer.GetConstructor(Api.All, null, new[] { displayState, entry.MakeByRefType(), typeof(bool) }, null);
        Member("MapLayer.ctor(MapDisplayState, in GizmoLayerManager.Entry, Boolean)", layerCtor != null);
        entryCtor = entry.GetConstructor(Api.All, null, new[] { typeof(int), typeof(string), typeof(bool) }, null);
        Member("GizmoLayerManager.Entry.ctor(Int32, String, Boolean)", entry.IsValueType && entryCtor != null);
        languageInstance = M(T("SeaPower.Singleton`1").MakeGenericType(language), "get_Instance", language, true);
        var dictionary = T("SeaPower.DictionaryWithFallbacks`2").MakeGenericType(typeof(string), typeof(string));
        languageDictionary = M(language, "get_LanguageDictionary", dictionary, false);
        dictionarySet = M(dictionary, "set_Item", typeof(void), false, typeof(string), typeof(string));
        parentMap = M(mapPanel, "get_ParentMap", mapBase, false);
        Member("MapBase extends MapPanel, a Noesis.Panel", mapPanel.IsAssignableFrom(mapBase) && typeof(Noesis.Panel).IsAssignableFrom(mapPanel));
        Member("RenderedLayer extends MapPanel", mapPanel.IsAssignableFrom(rendered));
        M(mapBase, "TryLocationToView", typeof(bool), false, typeof(GeoPosition), point.MakeByRefType());
        M(mapBase, "TryViewToGeoPosition", typeof(bool), false, point, typeof(GeoPosition).MakeByRefType());
        RenderMethod = M(rendered, "OnRender", typeof(void), false, typeof(Noesis.DrawingContext));
        mainGameViewModel = typeof(Globals).GetField("_mainGameViewModel", Api.All);
        var mainGame = T("SeapowerUI.ViewModels.MainGameViewModel");
        Member("Globals._mainGameViewModel : MainGameViewModel (static)", mainGameViewModel != null && mainGameViewModel.IsStatic && mainGameViewModel.FieldType == mainGame);
        sceneMap = M(mainGame, "get_Map", T("SeapowerUI.ViewModels.SceneMapViewModel"), false);
        displayMap = M(T("SeapowerUI.ViewModels.SceneMapViewModel"), "get_DisplayMap", T("SeapowerUI.MapViewModel"), false);
        GameUpdate = M(typeof(GameMain), "Update", typeof(void), false);
        RenderedLayerType = rendered;
        bound = true;
    }

    // The map a RenderedLayer draws for (from the OnRender postfix's __instance).
    internal static object ParentMap(object renderedLayer) => parentMap.Invoke(renderedLayer, null);

    internal static bool IsTactical(object map)
    {
        object main = mainGameViewModel.GetValue(null);
        object scene = main == null ? null : sceneMap.Invoke(main, null);
        object vm = scene == null ? null : displayMap.Invoke(scene, null);
        return vm != null && ReferenceEquals(((Noesis.FrameworkElement)map).DataContext, vm);
    }

    // The Layers menu entry named `name` (adopted when it is already there,
    // else added under the first free number from `number`, on).
    internal static object EnsureLayer(string name, string text, int number, out int added, bool? shown = null)
    {
        added = 0;
        object state = tactical.Invoke(null, null);
        var byName = (IDictionary)layersByName.Invoke(state, null);
        var byId = (IDictionary)layersById.Invoke(state, null);
        if (byName.Contains(name)) return byName[name];
        while (byId.Contains(number)) number++;
        object words = languageDictionary.Invoke(languageInstance.Invoke(null, null), null);
        dictionarySet.Invoke(words, new object[] { ("MapLayers" + name).ToLowerInvariant(), text });
        object e = entryCtor.Invoke(new object[] { number, name, true });
        object created = layerCtor.Invoke(new[] { state, e, shown ?? name != MissionWeatherMap.LayerName });
        ((IList)layersList.Invoke(state, null)).Add(created);
        byName[name] = created;
        byId[number] = created;
        added = number;
        return created;
    }

    internal static bool Visible(object layer) => layer != null && (bool)layerVisible.Invoke(layer, null);

    // Switches a Layers entry as a click on it does; false when this build has no setter.
    internal static bool SetVisible(object layer, bool on)
    {
        if (layer == null || layerSetVisible == null) return false;
        layerSetVisible.Invoke(layer, new object[] { on });
        return true;
    }

    internal static bool ToView(MapControl.MapBase map, double lat, double lon, out double x, out double y)
    {
        var g = new GeoPosition { _latitude = lat, _longitude = StormMapGeometry.NormalLon(lon), _height = 0 };
        bool ok = map.TryLocationToView(g, out Noesis.Point p);
        x = p.X; y = p.Y;
        return ok;
    }

    internal static bool ToGeo(MapControl.MapBase map, double x, double y, out double lat, out double lon)
    {
        bool ok = map.TryViewToGeoPosition(new Noesis.Point((float)x, (float)y), out GeoPosition g);
        lat = g._latitude; lon = g._longitude;
        return ok && !double.IsNaN(lat) && !double.IsNaN(lon);
    }

    // Puts a canvas on the map: under the unit symbols (right after the
    // map's globe layer) when asked and possible, else over the map in its
    // parent Panel. Null when the map is in no Panel yet.
    internal static Noesis.Panel Attach(MapControl.MapBase map, Noesis.Canvas canvas, bool underUnits, string who, out string placement)
    {
        placement = null;
        if (underUnits)
        {
            int at = -1;
            for (int i = 0; i < map.Children.Count; i++)
                if (RenderedLayerType.IsInstanceOfType(map.Children[i])) { at = i + 1; break; }
            if (at >= 0)
            {
                try
                {
                    map.Children.Insert(Math.Min(at, map.Children.Count), canvas);
                    placement = "in the map, after its globe layer, under the unit symbols";
                    return map;
                }
                catch (Exception ex) { Api.LogFailure(who + ": could not draw inside the tactical map; drawn over the map instead", ex); }
            }
        }
        var parent = Noesis.VisualTreeHelper.GetParent(map) as Noesis.Panel;
        if (parent == null) return null;
        int m = parent.Children.IndexOf(map);
        parent.Children.Insert(m < 0 ? parent.Children.Count : m + 1, canvas);
        placement = "over the map in " + parent.GetType().Name;
        return parent;
    }

    // Keeps the map of the battle being played for a layer: Seen runs in a
    // postfix on RenderMethod. An earlier battle's map can stay alive and
    // "visible" after its battle, so the held map counts as shown only while it
    // has rendered in the last 2 s (as in SeaIceMap and MissionWeatherMap).
    internal sealed class MapWatch
    {
        private WeakReference held, rejected;
        private volatile int rendered;

        internal MapControl.MapBase Map => held?.Target as MapControl.MapBase;

        internal void Seen(object renderedLayer)
        {
            object map = renderedLayer == null ? null : ParentMap(renderedLayer);
            if (map == null) return;
            if (ReferenceEquals(map, held?.Target)) { rendered = System.Environment.TickCount; return; }
            if (ReferenceEquals(map, rejected?.Target)) return;
            bool tactical = IsTactical(map);
            var current = held?.Target as Noesis.UIElement;
            bool shown = current != null && current.IsVisible && unchecked(System.Environment.TickCount - rendered) < 2000;
            if (IceMapStyle.Adopt(tactical, current != null, shown)) { held = new WeakReference(map); rendered = System.Environment.TickCount; }
            else if (!tactical) rejected = new WeakReference(map);
        }
    }

    // Takes a weather entry out of the Layers menu while it has nothing to
    // show, and puts it back: the campaign's storms are for campaign battles,
    // the mission weather for every other mission, never both in one menu.
    // The entry itself (its number, its on or off) stays.
    internal static void Listed(object layer, bool on)
    {
        if (layer != null) Listed((IList)layersList.Invoke(tactical.Invoke(null, null), null), layer, on);
    }

    internal static void Listed(IList menu, object layer, bool on)
    {
        if (menu.Contains(layer) == on) return;
        if (on) menu.Add(layer); else menu.Remove(layer);
    }
}
