using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Sest.RuntimeFixes;

// The mission editor's places by zoom (EditorPlacesByZoom in [Runtime],
// default on). The editor draws every place of its city lists at every zoom,
// each with a marker and its name (MissionEditorMapView.xaml, the MapCities
// items). The game's own two lists hold 175 places, most of them in Europe
// and around the Gulf, and EditorWorldPlaces adds the rest of the world:
// 1,262 places in all. The editor opens with the whole globe in view, where
// their names lie over each other in a heap (the owner's screenshot of
// 23 Dec 2026; the 1.2.3 test noted the same over Europe and the USA).
//
// What this does: a place is shown from the zoom at which its marker and
// name have room beside the places already shown, and the rest join as the
// map is zoomed in, until every place is there at zoom 9
// (EditorPlaceZoomRules.ShownFrom). Who shows first: the lists the mission
// records, then a list of the player's own, MNO's naval and air bases and
// strategic points, the game's other lists, and the lists that fill the map
// in. Zooming in only adds places and zooming out only takes them away, so
// nothing flickers, and it depends on the zoom alone, not on where the map
// is turned.
//
// How: the editor's map draws the places in MissionEditorModel.Cities, a
// list nothing else in the game reads (the lists a mission records are
// BackgroundCityItems, untouched here). After the game has loaded its lists
// (postfix on MissionEditorViewModel.LoadCityData) the places of that load
// are noted with their order, and those that have no room at the map's zoom
// are taken out of the list; the map's zoom is then watched
// (MissionEditorViewModel.Instance.Map.Map.Zoom) and places go back in, each
// in its old position, or out again. Before the game loads again, all go back
// first (prefix), so the game always finds its list as it left it; when
// the game empties the list, the places held back are let go. A place
// another mod adds to the list, or takes out of it, is left alone.
//
// Nothing of the game is replaced: the same objects, markers and template.
// Every game member is found by name and shape; one missing, or anything
// going wrong later, puts every place back and leaves the editor as the game
// draws it, with one log line.
public sealed class EditorPlaceZoomDriver : MonoBehaviour
{
    private void Update() { EditorPlaceZoom.Tick(); }
}

internal static class EditorPlaceZoom
{
    internal const string HarmonyId = "io.github.sest-hobby.editor-place-zoom";
    // The zoom the editor's map opens at (MissionEditorMapViewModel.GenerateMap),
    // used until the map itself can be asked.
    internal const float OpeningZoom = 4f;
    private const float CheckEvery = 0.1f;
    private const int LoggedLoads = 4;

    internal static MethodInfo LoadCityData;
    private static FieldInfo cities, editorInstance;
    private static PropertyInfo editorMap, mapModel, mapZoom, placeName, placeLatitude, placeLongitude;

    private static EditorPlaceZoomRules.Mode mode;
    private static EditorPlaceSet set;
    private static INotifyCollectionChanged watched;
    private static string[] lastLists;
    private static bool installed, stopped, loading;
    private static float nextCheck, zoom = OpeningZoom;
    private static int loadsLogged;

    internal static void Start(Assembly gameAssembly, string option)
    {
        string note;
        mode = EditorPlaceZoomRules.Read(option, out note);
        if (mode == EditorPlaceZoomRules.Mode.Off)
        {
            Api.Log("mission editor places by zoom off (EditorPlacesByZoom=0): the editor's map shows every place at every zoom, as the game does");
            return;
        }
        try
        {
            Bind(gameAssembly);
            Api.Hooks(LoadCityData, typeof(EditorPlaceZoom), "PlacesLoading", "PlacesLoaded", HarmonyId);
            var host = new GameObject("SEST EditorPlaceZoom");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<EditorPlaceZoomDriver>();
            installed = true;
            Api.Log("mission editor places by zoom installed: the editor's map shows the places whose names have room, and more as you zoom in, all of them from zoom "
                + EditorPlaceZoomRules.EveryZoom.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                + (mode == EditorPlaceZoomRules.Mode.Added ? " (EditorPlacesByZoom=added: the mission's own lists are shown whole at every zoom)" : string.Empty)
                + (note != null ? "; " + note : string.Empty));
        }
        catch (Exception error)
        {
            Api.LogFailure("mission editor places by zoom not installed; the editor's map shows every place at every zoom, as the game does", error);
        }
    }

    // Every game member, by name and shape; throws on the first one missing.
    internal static void Bind(Assembly gameAssembly)
    {
        Type editor = Api.Type(gameAssembly, "SeapowerUI.ViewModels.MissionEditorViewModel");
        Type editorMapType = Api.Type(gameAssembly, "SeapowerUI.ViewModels.MissionEditorMapViewModel");
        Type mapModelType = Api.Type(gameAssembly, "SeapowerUI.MapViewModel");
        Type model = Api.Type(gameAssembly, "SeaPower.MissionEditorModel");
        Type city = Api.Type(gameAssembly, "SeaPower.CampaignCity");
        LoadCityData = Api.Method(editor, "LoadCityData", typeof(void), typeof(string[]));
        if (LoadCityData.IsStatic) throw new MissingMethodException(editor.FullName, "LoadCityData (instance)");
        editorInstance = editor.GetField("Instance", Api.All);
        if (editorInstance == null || !editorInstance.IsStatic || editorInstance.FieldType != editor) throw new MissingFieldException(editor.FullName, "Instance");
        editorMap = Property(editor, "Map", editorMapType);
        mapModel = Property(editorMapType, "Map", mapModelType);
        mapZoom = Property(mapModelType, "Zoom", typeof(float));
        cities = model.GetField("Cities", Api.All);
        if (cities == null || !cities.IsStatic || !typeof(IList).IsAssignableFrom(cities.FieldType) || !typeof(INotifyCollectionChanged).IsAssignableFrom(cities.FieldType)
            || !cities.FieldType.IsGenericType || cities.FieldType.GetGenericArguments()[0] != city)
            throw new MissingFieldException(model.FullName, "Cities (a list of CampaignCity that tells of its changes)");
        placeName = Property(city, "Name", typeof(string));
        placeLatitude = Property(city, "Latitude", typeof(double));
        placeLongitude = Property(city, "Longitude", typeof(double));
        // The map must draw that same list, or taking places out of it does nothing.
        PropertyInfo drawn = editorMapType.GetProperty("MapCities", Api.All);
        if (drawn == null || drawn.PropertyType != cities.FieldType) throw new MissingMemberException(editorMapType.FullName, "MapCities (the list the map draws)");
    }

    private static PropertyInfo Property(Type type, string name, Type shape)
    {
        PropertyInfo property = type.GetProperty(name, Api.All);
        MethodInfo getter = property?.GetGetMethod(true);
        if (getter == null || getter.IsStatic || property.PropertyType != shape) throw new MissingMemberException(type.FullName, name);
        return property;
    }

    // Prefix on MissionEditorViewModel.LoadCityData(string[]).
    public static void PlacesLoading()
    {
        if (!installed || stopped) return;
        try
        {
            Watch();
            loading = true;
            if (set != null) set.RestoreAll();
        }
        catch (Exception error)
        {
            Stop(error);
        }
    }

    // Postfix on MissionEditorViewModel.LoadCityData(string[]): __0 is the
    // lists it has just read, the mission's own and those EditorWorldPlaces
    // added after them.
    public static void PlacesLoaded(string[] __0)
    {
        if (!installed || stopped) return;
        try
        {
            loading = false;
            lastLists = __0;
            Take(__0);
        }
        catch (Exception error)
        {
            Stop(error);
        }
    }

    internal static void Tick()
    {
        if (!installed || stopped) return;
        float now = Time.unscaledTime;
        if (now < nextCheck) return;
        nextCheck = now + CheckEvery;
        try
        {
            if (loading)
            {
                // The game's loader ended without its postfix (it threw): the
                // list is whatever it got to.
                loading = false;
                Take(lastLists);
            }
            if (set == null || set.Count == 0) return;
            float? current = MapZoom();
            if (!current.HasValue) return;
            zoom = current.Value;
            set.Zoomed(zoom);
        }
        catch (Exception error)
        {
            Stop(error);
        }
    }

    // The editor's list, and its changes by anyone else.
    private static IList Watch()
    {
        IList list = cities.GetValue(null) as IList;
        if (list == null) throw new InvalidOperationException("MissionEditorModel.Cities is empty of a list");
        if (set != null && ReferenceEquals(set.List, list)) return list;
        if (watched != null) watched.CollectionChanged -= ListChanged;
        watched = (INotifyCollectionChanged)list;
        watched.CollectionChanged += ListChanged;
        set = new EditorPlaceSet(list);
        return list;
    }

    private static void ListChanged(object sender, NotifyCollectionChangedEventArgs change)
    {
        if (stopped || loading || set == null || set.Changing) return;
        try
        {
            if (change.Action == NotifyCollectionChangedAction.Reset) set.Cleared();
            else if (change.OldItems != null && (change.Action == NotifyCollectionChangedAction.Remove || change.Action == NotifyCollectionChangedAction.Replace))
                foreach (object place in change.OldItems) set.Removed(place);
        }
        catch (Exception error)
        {
            Stop(error);
        }
    }

    // The list as the game has just filled it becomes the set, each place
    // with the zoom it is shown from, and is brought to the map's zoom.
    private static void Take(string[] lists)
    {
        IList list = Watch();
        float? current = MapZoom();
        if (current.HasValue) zoom = current.Value;
        Dictionary<string, int> ranks = Ranks(lists, EditorDefaults.MissionLists, Path.Combine(Application.streamingAssetsPath, "original"));
        object[] places = new object[list.Count];
        list.CopyTo(places, 0);
        var described = new EditorPlaceZoomRules.Place[places.Length];
        for (int i = 0; i < places.Length; i++)
            described[i] = Describe(places[i], ranks);
        int[] from = EditorPlaceZoomRules.ShownFrom(described, mode == EditorPlaceZoomRules.Mode.Added);
        set.Loaded(places, from, zoom);
        if (loadsLogged++ >= LoggedLoads) return;
        Api.Log("mission editor map: " + places.Length + " places, " + set.Shown + " shown at zoom "
            + zoom.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ", the rest as you zoom in");
    }

    private static EditorPlaceZoomRules.Place Describe(object place, Dictionary<string, int> ranks)
    {
        var described = new EditorPlaceZoomRules.Place { Rank = EditorPlaceZoomRules.OwnRank };
        if (place == null || !placeName.DeclaringType.IsInstanceOfType(place)) return described;
        described.Name = placeName.GetValue(place, null) as string;
        described.Latitude = (double)placeLatitude.GetValue(place, null);
        described.Longitude = (double)placeLongitude.GetValue(place, null);
        int rank;
        if (described.Name != null && ranks.TryGetValue(described.Name, out rank)) described.Rank = rank;
        return described;
    }

    // Each place's rank by its name: that of the first-ranked list naming
    // it. The game names a place by its section, so the lists are read for
    // their section names only; a place found in none counts as the
    // mission's own. missionLists: the lists the mission itself named
    // (EditorDefaults.MissionLists), null when nothing was added to them.
    internal static Dictionary<string, int> Ranks(string[] lists, HashSet<string> missionLists, string original)
    {
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        if (lists == null) return ranks;
        foreach (string reference in lists)
        {
            if (string.IsNullOrEmpty(reference)) continue;
            bool own = missionLists == null || missionLists.Contains(EditorDefaultsRules.Key(reference));
            int rank = EditorPlaceZoomRules.ListRank(reference, own);
            string[] lines;
            try
            {
                // As the game's loader joins the two (Path.Join: a name that
                // starts with a slash stays under the folder), with the
                // system's own separator for either slash.
                string name = reference.TrimStart('\\', '/').Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
                lines = File.ReadAllLines(original + Path.DirectorySeparatorChar + name);
            }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            catch (ArgumentException) { continue; }
            catch (NotSupportedException) { continue; }
            foreach (string place in EditorPlaceZoomRules.Sections(lines))
            {
                int known;
                if (!ranks.TryGetValue(place, out known) || rank < known) ranks[place] = rank;
            }
        }
        return ranks;
    }

    // The zoom of the editor's map; nothing while the editor has no map.
    private static float? MapZoom()
    {
        object editor = editorInstance.GetValue(null);
        object map = editor == null ? null : editorMap.GetValue(editor, null);
        object model = map == null ? null : mapModel.GetValue(map, null);
        if (model == null) return null;
        return (float)mapZoom.GetValue(model, null);
    }

    private static void Stop(Exception error)
    {
        stopped = true;
        loading = false;
        Api.LogFailure("mission editor places by zoom stopped; the editor's map shows every place at every zoom, as the game does", error);
        try
        {
            if (watched != null) watched.CollectionChanged -= ListChanged;
            if (set != null) set.RestoreAll();
        }
        catch { }
    }
}
