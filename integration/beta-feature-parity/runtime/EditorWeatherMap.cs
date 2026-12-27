using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Sea ice and weather on the mission editor's map (EditorWeatherMap in
// [Runtime], default on). Owner, 27 Dec 2026: "In the mission/scenario editor,
// you cannot seem to turn the weather overlay on or customize it. Especially
// can't see the world's ice state, which I imagine would dynamically change
// based on what date you put in."
//
// Drawn on the editor's globe, under its units and symbols:
// - Sea ice: the ice of the mission's date (SeaIceModel, as battles and the
//   campaign map use it): the edge, the heavy pack and a fill by
//   concentration. The date boxes are read four times a second, so another
//   date draws its own ice. The whole world from far out, a finer grid close in.
// - Weather, far out: the world on an example day for that date, as a weather
//   satellite and a rain radar would show it (EditorSatellite.cs), or as plain
//   areas of rain, thunder, fog and gales where that picture cannot be drawn
//   (MNO's world climate through Dynamic Campaign Mod's model; without either,
//   this part is left out).
// - Weather, close in: the mission's own, as a play starts it: the author's WX
//   zones where they are at the hour chosen, and an example of the day's
//   showers and fog banks (a play draws its own), or the weather data set that
//   would play.
//
// A panel at the map's lower left switches both, steps the hours, asks for
// another example day, sets the mission's WX switch, places a zone of rain,
// storms, fog or snow (the game's own "add map symbol", then a click on the
// map), and changes the kind, size, course and speed of the zone selected.
// All of it is written as ordinary map symbols (PlacedWeatherRules.cs), so
// the game saves it and the mission opens without MNO. Nothing is written
// unless a button that says so is pressed.
//
// Nothing of the game is patched: a driver finds the editor's map
// (MissionEditorMapView.Instance) and adds a canvas and the panel to it. Every
// game member is found by name and shape; one missing leaves this off with
// one log line, and any failure later takes the canvas and panel away again.
public sealed class EditorWeatherMapDriver : MonoBehaviour
{
    private void Update() { EditorWeatherMap.Tick(); }
}

internal static class EditorWeatherMap
{
    private const string PrefIce = "SEST.EditorMap.Ice", PrefWeather = "SEST.EditorMap.Weather", PrefOpen = "SEST.EditorMap.Open";
    private const double CheckEvery = 0.25, MinRedraw = 0.033, WorldFromNm = 1200;
    private const int MaxHours = 24, WorldKept = 6;
    internal const string CanvasName = "SestEditorWeather", PanelName = "SestEditorWeatherPanel";

    // The game.
    private static FieldInfo viewInstance, editorInstance;
    private static PropertyInfo startTime, seaState, windDirection, clouds, rain, snow, fog, symbols, selected, kindToAdd, addCommand, central, centralPosition, readOnly, states, language;
    private static PropertyInfo currentState, currentValue;
    private static MethodInfo createDefault, placeAt, setLanguage;
    private static PropertyInfo itemSection, itemKind, itemLabel, itemPoint, itemPoints, itemRadius, itemRadiusX, itemRadiusZ, itemWidth, itemHeight, itemBearing, itemColour;

    private static bool installed, stopped, attachLogged;
    private static double nextCheck, nextRedraw;
    private static object view;                // the MissionEditorMapView drawn on
    private static Overlay overlay;
    private static Panel panel;

    // What is chosen (kept between sessions by Unity's PlayerPrefs).
    private static bool iceOn = true, weatherOn = true, open = true;
    private static int hours, example;

    // What is drawn.
    private static DateTime start;
    private static EditorIcePicture ice;
    private static EditorPreview preview;
    private static MissionWeatherPicture picture;
    private static string previewKey;
    private static int previewHours;
    private static MissionWeatherRegime regime = MissionWeatherRegime.None;
    private static string regimeKey;
    private static Task<MissionWeatherRegime> regimeTask;
    private static EditorWorldWeather world;
    private static readonly List<KeyValuePair<string, EditorWorldWeather>> worlds = new List<KeyValuePair<string, EditorWorldWeather>>();
    private static Task<EditorWorldWeather> worldTask;
    private static string worldKey, worldAsked;
    private static bool worldFailed, regimeFailed, far = true;

    // The world's weather as a picture on the globe.
    private static GlobePicture globe;
    private static EditorSatellite satellite;
    private static System.Threading.Tasks.Task<EditorSatellite> satelliteTask;
    private static string satelliteKey, satelliteAsked;
    private static bool pictureOff, satelliteLogged;
    private static double globeSince;
    private const double GlobeWait = 4;

    // A zone asked for, until the author has clicked its place.
    private static PlacedKind placing;
    private static List<object> before;

    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    private static DateTime Hour => start.AddHours(hours);
    private static int Seed => unchecked(20281227 + example * 7919);

    internal static void Start(Assembly game, bool on)
    {
        if (!on) { Api.Log("mission editor weather and sea ice off (EditorWeatherMap=0): the editor's map is the game's own"); return; }
        try
        {
            Bind(game);
            try { GlobePicture.Bind(game); }
            catch (Exception error) { pictureOff = true; Api.LogFailure("mission editor weather: the satellite picture is not shown on this version of the game; the plain areas are", error); }
            iceOn = PlayerPrefs.GetInt(PrefIce, 1) == 1;
            weatherOn = PlayerPrefs.GetInt(PrefWeather, 1) == 1;
            open = PlayerPrefs.GetInt(PrefOpen, 1) == 1;
            var host = new GameObject("SEST EditorWeatherMap");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<EditorWeatherMapDriver>();
            installed = true;
            Api.Log("mission editor weather and sea ice installed: the editor's map shows the sea ice of the mission's date and its weather, with a panel at the lower left");
        }
        catch (Exception error) { Api.LogFailure("mission editor weather and sea ice not installed; the editor's map is the game's own", error); }
    }

    // Every game member, by name and shape; throws on the first one missing.
    internal static void Bind(Assembly game)
    {
        TacticalMapHost.Bind(game);
        Type T(string n) => Api.Type(game, n);
        Type viewType = T("SeapowerUI.MissionEditorMapView"), editor = T("SeapowerUI.ViewModels.MissionEditorViewModel"), item = T("SeapowerUI.ViewModels.MissionEditorMapSymbolItem");
        Type position = T("SeaPower.GeoPosition"), manager = null;
        FieldInfo Instance(Type t)
        {
            var f = t.GetField("Instance", Api.All);
            if (f == null || !f.IsStatic || f.FieldType != t) throw new MissingFieldException(t.FullName, "Instance");
            return f;
        }
        PropertyInfo P(Type t, string name, Type shape, bool write = false)
        {
            var p = t.GetProperty(name, Api.All);
            if (p?.GetGetMethod(true) == null || p.GetGetMethod(true).IsStatic || (shape != null && !shape.IsAssignableFrom(p.PropertyType)) || (write && p.GetSetMethod(true) == null))
                throw new MissingMemberException(t.FullName, name);
            return p;
        }
        PropertyInfo First(string name)          // a Tuple whose first part is an enum
        {
            var p = P(editor, name, null);
            if (p.PropertyType.GetProperty("Item1")?.PropertyType.IsEnum != true) throw new MissingMemberException(editor.FullName, name + " (a pair led by an enum)");
            return p;
        }
        viewInstance = Instance(viewType);
        if (!typeof(Noesis.FrameworkElement).IsAssignableFrom(viewType)) throw new MissingMemberException(viewType.FullName + " is no FrameworkElement");
        editorInstance = Instance(editor);
        startTime = P(editor, "MissionStartTime", typeof(DateTime));
        seaState = P(editor, "SelectedSeaState", typeof(int));
        windDirection = First("SelectedWindDirection");
        clouds = First("SelectedWeatherState");
        rain = P(editor, "Rain", typeof(bool)); snow = P(editor, "Snow", typeof(bool)); fog = P(editor, "FogAmount", typeof(int));
        symbols = P(editor, "MapLayerSymbols", typeof(IList));
        selected = P(editor, "SelectedMapLayerSymbol", item, true);
        kindToAdd = P(editor, "MapLayerSymbolKindToAdd", null, true);
        if (!kindToAdd.PropertyType.IsEnum) throw new MissingMemberException(editor.FullName, "MapLayerSymbolKindToAdd (an enum)");
        addCommand = P(editor, "AddMapLayerSymbolCommand", typeof(System.Windows.Input.ICommand));
        readOnly = P(editor, "MapContentReadOnly", typeof(bool));
        language = P(editor, "SelectedLanguage", null);
        P(language.PropertyType, "InternalName", typeof(string));
        // Where the mission is centred (MissionEditorModel.CentralPosition, as the map shows it).
        central = P(T("SeapowerUI.ViewModels.MissionEditorMapViewModel"), "CentralPosition", null);
        centralPosition = P(central.PropertyType, "Position", position);
        P(editor, "Map", central.DeclaringType);
        states = P(editor, "StateManager", null);
        manager = states.PropertyType;
        currentState = P(manager, "CurrentState", null);      // a reactive property: what it holds is its Value
        currentValue = P(currentState.PropertyType, "Value", null);
        createDefault = item.GetMethod("CreateDefault", Api.All, null, new[] { typeof(int) }, null);
        if (createDefault == null || !createDefault.IsStatic || createDefault.ReturnType != item) throw new MissingMethodException(item.FullName, "CreateDefault(int)");
        placeAt = Api.Method(item, "PlaceAt", typeof(void), position);
        setLanguage = Api.Method(item, "SetEditingLanguage", typeof(void), typeof(string));
        itemSection = P(item, "SectionName", typeof(string), true); itemKind = P(item, "Kind", kindToAdd.PropertyType, true); itemLabel = P(item, "Label", typeof(string), true);
        itemPoint = P(item, "GeoPoint", typeof(string)); itemPoints = P(item, "GeoPointsText", typeof(string));
        itemRadius = P(item, "RadiusNm", typeof(string), true); itemRadiusX = P(item, "RadiusXNm", typeof(string), true); itemRadiusZ = P(item, "RadiusZNm", typeof(string), true);
        itemWidth = P(item, "WidthNm", typeof(string), true); itemHeight = P(item, "HeightNm", typeof(string), true); itemBearing = P(item, "Bearing", typeof(string));
        itemColour = P(item, "ColorPreset", null, true);
    }

    private static void Stop(Exception error)
    {
        bool first = !stopped;
        stopped = true;
        Detach();
        if (first) Api.LogFailure("mission editor weather and sea ice stopped; the editor's map is the game's own", error);
    }

    private static void Detach()
    {
        try { overlay?.Detach(); } catch { }
        try { panel?.Detach(); } catch { }
        try { globe?.Dispose(); } catch { }
        globe = null; globeSince = 0; satellite = null; satelliteKey = null;
        overlay = null; panel = null; view = null;
        ice = null; preview = null; picture = null; previewKey = null; placing = PlacedKind.None; before = null;
    }

    // ---- reading the editor ---------------------------------------------------

    private static object Editor => editorInstance.GetValue(null);
    private static string First(PropertyInfo pair, object editor)
    {
        object v = pair.GetValue(editor, null);
        return v?.GetType().GetProperty("Item1").GetValue(v, null).ToString();
    }

    private static ViewWeather Baseline(object editor)
    {
        string sky = First(clouds, editor);
        bool stormy = sky == "Stormy";
        int cover = LocalWeatherPolicy.CloudIndex(stormy ? "Overcast" : sky);
        return new ViewWeather
        {
            SeaState = (int)seaState.GetValue(editor, null), Wind = First(windDirection, editor) ?? "N", Clouds = cover < 0 ? "Clear" : LocalWeatherPolicy.CloudCovers[cover], Lightning = stormy,
            Rain = (bool)rain.GetValue(editor, null), Snow = (bool)snow.GetValue(editor, null), Fog = (int)fog.GetValue(editor, null) > 0,
        };
    }

    private static string Text(PropertyInfo p, object item) => p.GetValue(item, null) as string ?? "";
    private static double Number(PropertyInfo p, object item) =>
        double.TryParse(Text(p, item).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : double.NaN;

    private static double[] Point(string text)
    {
        var parts = text.Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) &&
               double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double lon) && Math.Abs(lat) <= 90 ? new[] { lat, lon } : null;
    }

    // The WX symbols as they stand in the editor, and a key that changes when any of them does.
    private static List<PlacedSymbol> Symbols(object editor, StringBuilder key)
    {
        var list = new List<PlacedSymbol>();
        foreach (object item in (IList)symbols.GetValue(editor, null))
        {
            string label = Text(itemLabel, item);
            if (!PlacedWeatherText.IsWeather(label)) continue;
            var s = new PlacedSymbol
            {
                Id = Text(itemSection, item), Kind = itemKind.GetValue(item, null).ToString(), Label = label,
                RadiusNm = Number(itemRadius, item), RadiusXNm = Number(itemRadiusX, item), RadiusYNm = Number(itemRadiusZ, item),
                WidthNm = Number(itemWidth, item), HeightNm = Number(itemHeight, item),
            };
            double bearing = Number(itemBearing, item);
            s.BearingDeg = double.IsNaN(bearing) ? 0 : bearing;
            string at = Text(itemPoint, item), points = Text(itemPoints, item);
            var p = Point(at);
            if (p != null) { s.Lat = p[0]; s.Lon = p[1]; }
            foreach (string line in points.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                if (Point(line) is double[] q) s.Points.Add(q);
            key.Append('|').Append(s.Kind).Append(label).Append(at).Append(points).Append(s.RadiusNm).Append(' ').Append(s.RadiusXNm).Append(' ').Append(s.RadiusYNm).Append(' ')
               .Append(s.WidthNm).Append(' ').Append(s.HeightNm).Append(' ').Append(s.BearingDeg);
            list.Add(s);
        }
        return list;
    }

    private static bool Centre(object editor, out double lat, out double lon)
    {
        lat = lon = double.NaN;
        object map = editor.GetType().GetProperty("Map", Api.All).GetValue(editor, null);
        object point = map == null ? null : central.GetValue(map, null);
        if (point == null) return false;
        var g = (SeaPower.GeoPosition)centralPosition.GetValue(point, null);
        lat = g._latitude; lon = g._longitude;
        return !double.IsNaN(lat) && !double.IsNaN(lon) && Math.Abs(lat) <= 90;
    }

    // ---- each frame -------------------------------------------------------------

    internal static void Tick()
    {
        if (!installed || stopped) return;
        try
        {
            double now = Now;
            if (now >= nextCheck) { nextCheck = now + CheckEvery; Check(); }
            if (overlay != null && now >= nextRedraw && overlay.Draw(out double ms)) nextRedraw = now + Math.Max(MinRedraw, Math.Min(0.5, 2 * ms / 1000));
        }
        catch (Exception error) { Stop(error); }
    }

    private static void Check()
    {
        var shown = viewInstance.GetValue(null) as Noesis.FrameworkElement;
        object editor = Editor;
        if (shown == null || editor == null || !shown.IsLoaded) { if (view != null) Detach(); return; }
        if (!ReferenceEquals(shown, view) || overlay == null || !overlay.Map.IsLoaded)
        {
            if (view != null) Detach();
            var map = Find(shown);
            if (map == null) return;                      // its template is not there yet
            overlay = Overlay.Attach(map, out string where);
            if (overlay == null) return;
            panel = new Panel(shown, map);
            view = shown;
            if (!attachLogged) { attachLogged = true; Api.Log("mission editor weather and sea ice: drawing on the editor's map (" + where + ")"); }
        }
        start = (DateTime)startTime.GetValue(editor, null);
        Claim(editor);
        View(overlay.Map, out bool seen, out double s, out double n, out double w, out double e, out double wide);
        if (seen) far = wide >= WorldFromNm;

        if (iceOn && seen && !EditorIce.Serves(ice, s, n, w, e, Hour))
        {
            ice = EditorIce.Picture(s, n, w, e, Hour, SeaIceBattle.EdgePercent, SeaIceBattle.HeavyPercent);
            overlay.Ice(ice);
        }
        if (weatherOn) { World(); Mission(editor); }
        bool pictured = satellite != null && globe != null && weatherOn && far;
        globe?.Show(pictured);
        overlay.Show(iceOn, weatherOn && far, weatherOn, pictured);
        panel.Refresh(editor);
    }

    private static MapControl.MapBase Find(Noesis.DependencyObject from)
    {
        int count = Noesis.VisualTreeHelper.GetChildrenCount(from);
        for (int i = 0; i < count; i++)
        {
            var child = Noesis.VisualTreeHelper.GetChild(from, i);
            if (child is MapControl.MapBase map) return map;
            if (child is Noesis.DependencyObject deeper && Find(deeper) is MapControl.MapBase found) return found;
        }
        return null;
    }

    private static void View(MapControl.MapBase map, out bool seen, out double s, out double n, out double w, out double e, out double wideNm)
    {
        var probes = IceMapGeometry.Probes(map.ActualWidth, map.ActualHeight);
        var geo = new double[probes.Length][];
        for (int i = 0; i < probes.Length; i++)
            geo[i] = TacticalMapHost.ToGeo(map, probes[i][0], probes[i][1], out double la, out double lo) ? new[] { la, lo } : null;
        seen = map.ActualWidth > 0 & IceMapGeometry.BoxOfProbes(geo, out s, out n, out w, out e);
        wideNm = geo[6] == null || geo[8] == null ? double.PositiveInfinity : StormMapGeometry.DistanceNm(geo[6][0], geo[6][1], geo[8][0], geo[8][1]);
    }

    // The world's weather for the hour shown: worked out off the main thread, one hour at a time.
    private static void World()
    {
        if (worldFailed || Pictured()) return;
        string key = Hour.ToString("yyyyMMddHH", CultureInfo.InvariantCulture) + "/" + example;
        if (worldTask != null && worldTask.IsCompleted)
        {
            var done = worldTask; worldTask = null;
            if (done.IsFaulted || done.IsCanceled)
            {
                worldFailed = true;
                Api.LogFailure("mission editor weather: the world's weather for the date is not shown; sea ice and the mission's own weather are", (Exception)done.Exception?.InnerException ?? new TaskCanceledException());
                return;
            }
            worlds.Add(new KeyValuePair<string, EditorWorldWeather>(worldAsked, done.Result));
            if (worlds.Count > WorldKept) worlds.RemoveAt(0);
        }
        if (key == worldKey) return;
        int at = worlds.FindIndex(k => k.Key == key);
        if (at >= 0) { worldKey = key; world = worlds[at].Value; overlay.World(world); return; }
        if (worldTask != null) return;
        worldAsked = key;
        worldTask = MissionWeather.WorldWeather(new DateTime(Hour.Year, Hour.Month, Hour.Day, Hour.Hour, 0, 0, DateTimeKind.Utc), Seed);
        if (worldTask == null && world != null) { world = null; worldKey = null; overlay.World(null); }
    }

    // The same hour as a picture on the globe. False: the plain areas are drawn instead.
    private static bool Pictured()
    {
        if (pictureOff || !WorldWeatherMap.Wanted) return false;
        try
        {
            if (globe != null && !globe.Alive) { globe.Dispose(); globe = null; satellite = null; satelliteKey = null; }
            if (globe == null)
            {
                if (globeSince == 0) globeSince = Now;
                globe = GlobePicture.On(TopoCampaignRules.EditorMap);
                if (globe == null)
                {
                    if (Now - globeSince < GlobeWait) return true;      // the map's globe is still being made
                    pictureOff = true;
                    Api.Log("mission editor weather: the editor's map has no globe to lay the satellite picture on; the plain areas are shown");
                    return false;
                }
                globeSince = 0;
            }
            if (satelliteTask != null && satelliteTask.IsCompleted)
            {
                var done = satelliteTask; satelliteTask = null;
                if (done.IsFaulted || done.IsCanceled) throw (Exception)done.Exception?.GetBaseException() ?? new TaskCanceledException();
                double ms = globe.Put(done.Result.Frame, done.Result.Pixels);
                if (satellite == null || !satelliteLogged && done.Result.Fine || WorldWeatherMap.Diagnostics)
                    Api.Log("mission editor weather: the world on " + done.Result.Lattice.Utc.ToString("yyyy-MM-dd HH'Z'", CultureInfo.InvariantCulture) + ", " + done.Result.Frame.Width + " x " + done.Result.Frame.Height
                        + ", painted in " + done.Result.Ms.ToString("0", CultureInfo.InvariantCulture) + " ms off the main thread, laid on the globe in " + ms.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
                satelliteLogged |= done.Result.Fine;
                satellite = done.Result; satellite.Pixels = null; satelliteKey = satelliteAsked;
            }
            string key = Hour.ToString("yyyyMMddHH", CultureInfo.InvariantCulture) + "/" + example + (iceOn ? "/ice" : "");
            if (satelliteTask != null) return true;
            if (key == satelliteKey)
            {
                var first = satellite;
                if (first != null && !first.Fine) satelliteTask = System.Threading.Tasks.Task.Run(() => first.Finer());
                return true;
            }
            satelliteAsked = key;
            satelliteTask = MissionWeather.WorldPicture(new DateTime(Hour.Year, Hour.Month, Hour.Day, Hour.Hour, 0, 0, DateTimeKind.Utc), Seed, iceOn);
            return true;
        }
        catch (Exception error)
        {
            pictureOff = true;
            try { globe?.Dispose(); } catch { }
            globe = null; satellite = null; satelliteTask = null;
            Api.LogFailure("mission editor weather: the satellite picture is not shown; the plain areas are", error);
            return false;
        }
    }

    // The mission's own weather: made again when the author changes anything it depends on.
    private static void Mission(object editor)
    {
        if (!MissionWeather.Active || !Centre(editor, out double lat, out double lon))
        {
            if (preview != null) { preview = null; picture = null; previewKey = null; overlay.Mission(null, null); }
            return;
        }
        var baseline = Baseline(editor);
        var key = new StringBuilder();
        var list = MissionWeather.PlacedWeatherOn ? Symbols(editor, key) : new List<PlacedSymbol>();
        string day = lat.ToString("0.0", CultureInfo.InvariantCulture) + " " + lon.ToString("0.0", CultureInfo.InvariantCulture) + " " + start.ToString("yyyyMMddHH", CultureInfo.InvariantCulture) + "/" + example;
        if (regimeTask != null && regimeTask.IsCompleted)
        {
            if (regimeTask.IsFaulted || regimeTask.IsCanceled)
            {
                if (!regimeFailed) Api.LogFailure("mission editor weather: the day's example showers are not shown; the author's zones are", (Exception)regimeTask.Exception?.InnerException ?? new TaskCanceledException());
                regimeFailed = true;
            }
            else regime = regimeTask.Result;
            regimeTask = null; previewKey = null;
        }
        if (day != regimeKey && regimeTask == null && !regimeFailed) { regimeKey = day; regimeTask = MissionWeather.DayRegime(lat, lon, start, Seed); }
        key.Append('#').Append(day).Append(lat).Append(' ').Append(lon).Append(baseline).Append(baseline.Clouds).Append(start.Ticks);
        string full = key.ToString();
        if (full != previewKey)
        {
            previewKey = full;
            var grid = MetocService.GridAt(lat, lon);
            preview = EditorPreview.Make(list, lat, lon, baseline, regime, Seed, grid == null ? null : GridBackdrop.ForMission(grid, lat, lon, start, out _));
            picture = null;
        }
        if (picture != null && previewHours == hours) return;
        previewHours = hours;
        picture = preview.Picture(hours * 3600.0);
        overlay.Mission(preview, picture);
    }

    // ---- the panel's work ---------------------------------------------------------

    private static bool ReadOnly(object editor) => (bool)readOnly.GetValue(editor, null);
    private static void Set(string pref, bool on) { PlayerPrefs.SetInt(pref, on ? 1 : 0); PlayerPrefs.Save(); }
    private static bool AskingForPlace(object editor)
    {
        object manager = states.GetValue(editor, null);
        object state = manager == null ? null : currentState.GetValue(manager, null);
        return state != null && currentValue.GetValue(state, null)?.GetType().Name == "PlaceMapLayerPoint";
    }

    // The game's own "add map symbol" for a circle: the author's next click on the map places it.
    private static void Place(object editor, PlacedKind kind)
    {
        if (ReadOnly(editor)) return;
        if (placing != PlacedKind.None && AskingForPlace(editor)) { placing = kind; return; }
        var command = (System.Windows.Input.ICommand)addCommand.GetValue(editor, null);
        object was = kindToAdd.GetValue(editor, null);
        kindToAdd.SetValue(editor, Enum.Parse(kindToAdd.PropertyType, "Circle"), null);
        try
        {
            before = ((IList)symbols.GetValue(editor, null)).Cast<object>().ToList();
            command.Execute(null);
            placing = kind;
        }
        finally { kindToAdd.SetValue(editor, was, null); }
    }

    private static void Claim(object editor)
    {
        if (placing == PlacedKind.None) return;
        object made = ((IList)symbols.GetValue(editor, null)).Cast<object>().FirstOrDefault(x => !before.Any(b => ReferenceEquals(b, x)) && itemKind.GetValue(x, null).ToString() == "Circle");
        if (made == null) { if (!AskingForPlace(editor)) placing = PlacedKind.None; return; }
        itemLabel.SetValue(made, EditorLabel.Fresh(placing), null);
        itemRadius.SetValue(made, EditorLabel.FreshRadius(placing).ToString("0", CultureInfo.InvariantCulture), null);
        Colour(made, placing);
        placing = PlacedKind.None; before = null;
    }

    private static void Colour(object item, PlacedKind kind)
    {
        string name = kind == PlacedKind.Cyclone ? "Red" : kind == PlacedKind.Thunderstorm || kind == PlacedKind.Thunderstorms || kind == PlacedKind.Mixed ? "Orange" : kind == PlacedKind.Fog || kind == PlacedKind.FogPatches ? "White" : kind == PlacedKind.Snow ? "Cyan" : "Blue";
        if (Enum.IsDefined(itemColour.PropertyType, name)) itemColour.SetValue(item, Enum.Parse(itemColour.PropertyType, name), null);
    }

    private static PlacedMode ModeNow(object editor)
    {
        var mode = PlacedMode.None;
        foreach (object item in (IList)symbols.GetValue(editor, null))
            if (PlacedWeatherText.Parse(Text(itemLabel, item))?.Mode is PlacedMode m && m != PlacedMode.None) mode = m;
        return mode;
    }

    // The mission's WX switch: one label at the map centre, taken away again for the plain choice.
    private static void NextMode(object editor)
    {
        if (ReadOnly(editor)) return;
        var next = (PlacedMode)(((int)ModeNow(editor) + 1) % 4);
        var list = (IList)symbols.GetValue(editor, null);
        var held = list.Cast<object>().Where(x => PlacedWeatherText.Parse(Text(itemLabel, x)) is PlacedSettings p && p.Mode != PlacedMode.None).ToList();
        string label = EditorLabel.Mode(next);
        if (label != null && held.Count > 0) { itemLabel.SetValue(held[0], label, null); held.RemoveAt(0); }
        else if (label != null && Centre(editor, out double lat, out double lon))
        {
            object made = createDefault.Invoke(null, new object[] { 0 });
            int n = 1;
            while (list.Cast<object>().Any(x => string.Equals(Text(itemSection, x), "MapSymbol_Weather" + n, StringComparison.OrdinalIgnoreCase))) n++;
            itemSection.SetValue(made, "MapSymbol_Weather" + n.ToString(CultureInfo.InvariantCulture), null);
            object lang = language.GetValue(editor, null);
            setLanguage.Invoke(made, new object[] { lang == null ? "en" : lang.GetType().GetProperty("InternalName", Api.All).GetValue(lang, null) });
            itemLabel.SetValue(made, label, null);
            placeAt.Invoke(made, new object[] { new SeaPower.GeoPosition { _latitude = lat, _longitude = lon } });
            list.Add(made);
        }
        foreach (object item in held)
        {
            if (ReferenceEquals(selected.GetValue(editor, null), item)) selected.SetValue(editor, null, null);
            list.Remove(item);
        }
    }

    // The zone selected in the editor, when it is weather.
    private static object Zone(object editor, out PlacedSettings settings)
    {
        object item = selected.GetValue(editor, null);
        settings = item == null ? null : PlacedWeatherText.Parse(Text(itemLabel, item));
        return settings != null && settings.Mode == PlacedMode.None && settings.Any ? item : null;
    }

    private static void Change(object editor, Action<PlacedSettings> how)
    {
        if (ReadOnly(editor) || !(Zone(editor, out var s) is object item)) return;
        how(s);
        itemLabel.SetValue(item, EditorLabel.Write(s), null);
        Colour(item, s.Kind);
    }

    private static readonly Dictionary<string, Func<PropertyInfo[]>> Sizes = new Dictionary<string, Func<PropertyInfo[]>>
    {
        { "Circle", () => new[] { itemRadius } }, { "Oval", () => new[] { itemRadiusX, itemRadiusZ } }, { "Rectangle", () => new[] { itemWidth, itemHeight } },
    };

    private static void Resize(object editor, bool up)
    {
        if (ReadOnly(editor) || !(Zone(editor, out _) is object item) || !Sizes.TryGetValue(itemKind.GetValue(item, null).ToString(), out var sizes)) return;
        foreach (var p in sizes()) p.SetValue(item, EditorLabel.Resize(Number(p, item), up).ToString("0", CultureInfo.InvariantCulture), null);
    }

    private static string SizeText(object item) =>
        !Sizes.TryGetValue(itemKind.GetValue(item, null).ToString(), out var sizes) ? null
            : string.Join(" x ", sizes().Select(p => double.IsNaN(Number(p, item)) ? "10" : Number(p, item).ToString("0.#", CultureInfo.InvariantCulture))) + " nm";

    // ---- the drawing (Noesis; only ever made in the game) ---------------------------

    private sealed class Overlay
    {
        internal MapControl.MapBase Map;
        private Noesis.Panel host;
        private readonly Noesis.Canvas canvas = new Noesis.Canvas { IsHitTestVisible = false, Name = CanvasName };
        private readonly Noesis.Path[] band = new Noesis.Path[IceMapStyle.BandFloors.Length];
        private Noesis.Path heavy, edge, worldRain, worldThunder, worldFog, worldGale;
        private readonly Dictionary<MapShapeKind, Noesis.Path> shapes = new Dictionary<MapShapeKind, Noesis.Path>();
        private EditorIcePicture ice;
        private EditorWorldWeather world;
        private EditorPreview preview;
        private MissionWeatherPicture picture;
        private bool showIce, showWorld, showMission, pictured, dirty = true;
        private double x1, y1, x2, y2, width, height;
        private MapCursorNotes iceNote, weatherNote;

        private static Noesis.Color C(int r, int g, int b, double a) => Noesis.Color.FromArgb((byte)Math.Round(a * 255), (byte)r, (byte)g, (byte)b);
        private static Noesis.Color C(byte[] rgb, double a) => C(rgb[0], rgb[1], rgb[2], Math.Max(0, Math.Min(1, a)));

        private Noesis.Path Add(Noesis.Color fill, Noesis.Color stroke = default, float thickness = 0)
        {
            var p = new Noesis.Path { IsHitTestVisible = false };
            if (fill.A > 0) p.Fill = new Noesis.SolidColorBrush(fill);
            if (thickness > 0) { p.Stroke = new Noesis.SolidColorBrush(stroke); p.StrokeThickness = thickness; }
            canvas.Children.Add(p);
            return p;
        }

        internal static Overlay Attach(MapControl.MapBase map, out string where)
        {
            var o = new Overlay { Map = map };
            for (int i = 0; i < o.band.Length; i++) o.band[i] = o.Add(C(CampaignIceStyle.Fill, IceMapStyle.BandAlpha(i, SeaIceBattle.EdgePercent, SeaIceMap.Opacity)));
            o.heavy = o.Add(default, C(CampaignIceStyle.HeavyLine, 0.9), (float)IceMapStyle.LineHeavyPx);
            o.edge = o.Add(default, C(CampaignIceStyle.EdgeLine, 0.9), (float)IceMapStyle.LineEdgePx);
            o.worldFog = o.Add(C(190, 195, 205, 0.28));
            o.worldRain = o.Add(C(70, 160, 255, 0.24));
            o.worldThunder = o.Add(C(255, 150, 40, 0.34));
            o.worldGale = o.Add(default, C(200, 110, 255, 0.85), 1.6f);
            // A whole storm on its track (MissionStormRules.cs), as the battle's map draws it.
            o.shapes[MapShapeKind.StormRain] = o.Add(C(70, 160, 255, 0.14), C(90, 175, 255, 0.4), 0.8f);
            o.shapes[MapShapeKind.StormGale] = o.Add(default, C(255, 200, 90, 0.8), 1.3f);
            o.shapes[MapShapeKind.Fog] = o.Add(C(190, 195, 205, 0.24), C(205, 210, 220, 0.6), 1f);
            o.shapes[MapShapeKind.Shower] = o.Add(C(70, 160, 255, 0.22), C(90, 175, 255, 0.8), 1.2f);
            o.shapes[MapShapeKind.Thunder] = o.Add(C(255, 150, 40, 0.22), C(255, 160, 50, 0.9), 1.6f);
            o.shapes[MapShapeKind.ThunderCore] = o.Add(C(255, 80, 40, 0.32));
            o.shapes[MapShapeKind.StormFront] = o.Add(default, C(80, 150, 255, 0.9), 1.6f);
            o.shapes[MapShapeKind.StormTrack] = o.Add(default, C(255, 255, 255, 0.8), 1.4f);
            o.shapes[MapShapeKind.StormTrack].StrokeDashArray = "4 3";
            o.shapes[MapShapeKind.StormCore] = o.Add(C(255, 80, 40, 0.22), C(255, 80, 60, 0.95), 1.6f);
            o.shapes[MapShapeKind.StormMarks] = o.Add(C(10, 14, 20, 0.8), C(255, 255, 255, 0.95), 1.4f);
            // The editor's map holds its globe in its first child (the ItemsControl of its background layers):
            // right after it is over the globe and under the graticule, the places, the units and the symbols.
            where = null;
            if (map.Children.Count > 0 && map.Children[0] is Noesis.ItemsControl)
            {
                try { map.Children.Insert(1, o.canvas); o.host = map; where = "over its globe, under the units and symbols"; }
                catch (Exception error) { Api.LogFailure("mission editor weather and sea ice: not drawn inside the map; drawn over it instead", error); }
            }
            if (o.host == null)
            {
                if (!(Noesis.VisualTreeHelper.GetParent(map) is Noesis.Panel parent)) return null;
                parent.Children.Insert(parent.Children.IndexOf(map) + 1, o.canvas);
                o.host = parent; where = "over the map";
            }
            o.iceNote = MapCursorNotes.Offer(map, MapCursorRules.Ice, o.IceNote);
            o.weatherNote = MapCursorNotes.Offer(map, MapCursorRules.Weather, o.WeatherNote);
            return o;
        }

        internal void Detach()
        {
            iceNote?.Withdraw(MapCursorRules.Ice);
            weatherNote?.Withdraw(MapCursorRules.Weather);
            host.Children.Remove(canvas);
        }

        internal void Ice(EditorIcePicture p) { ice = p; dirty = true; }
        internal void World(EditorWorldWeather w) { world = w; dirty = true; }
        internal void Mission(EditorPreview v, MissionWeatherPicture p) { preview = v; picture = p; dirty = true; }
        // inPicture: the satellite picture is on the globe, with the ice in it under its cloud.
        internal void Show(bool iceShown, bool worldShown, bool missionShown, bool inPicture)
        {
            if (iceShown == showIce && worldShown == showWorld && missionShown == showMission && inPicture == pictured) return;
            showIce = iceShown; showWorld = worldShown; showMission = missionShown; pictured = inPicture; dirty = true;
            iceNote?.Refresh();
        }

        private string IceNote(double x, double y)
        {
            if (!showIce || !TacticalMapHost.ToGeo(Map, x, y, out double lat, out double lon) || EditorLand.At(lat, lon)) return null;
            return IceMapStyle.Hover(IceMapStyle.BattlePercent(lat, lon, Hour), SeaIceBattle.HeavyPercent, SeaIceBattle.KeelMeters, SeaIceBattle.ShipsOn, SeaIceBattle.SubsOn);
        }

        private string WeatherNote(double x, double y)
        {
            if (!showMission || !TacticalMapHost.ToGeo(Map, x, y, out double lat, out double lon)) return null;
            string own = preview?.Hover(hours * 3600.0, lat, lon);
            return own ?? (pictured ? satellite?.Words(lat, lon) : showWorld && world != null ? EditorWorldWeather.Words(world.Nearest(lat, lon)) : null);
        }

        // Projects everything again when something changed or the globe moved.
        internal bool Draw(out double ms)
        {
            ms = 0;
            double vw = Map.ActualWidth, vh = Map.ActualHeight;
            if (!(vw > 0) || !(vh > 0)) return false;
            TacticalMapHost.ToGeo(Map, vw / 2, vh / 2, out double a1, out double b1);
            TacticalMapHost.ToGeo(Map, vw / 2 + 60, vh / 2, out double a2, out double b2);
            const double Deg = 1e-7;
            bool same = Math.Abs(a1 - x1) < Deg && Math.Abs(b1 - y1) < Deg && Math.Abs(a2 - x2) < Deg && Math.Abs(b2 - y2) < Deg && Math.Abs(vw - width) < 0.5 && Math.Abs(vh - height) < 0.5;
            if (same && !dirty) return false;
            dirty = false; x1 = a1; y1 = b1; x2 = a2; y2 = b2; width = vw; height = vh;
            var cost = Stopwatch.StartNew();
            var origin = Map.TranslatePoint(new Noesis.Point(0, 0), canvas);
            double jump = Math.Max(vw, vh) / 2;
            StormMapGeometry.Project project = (double lat, double lon, out double x, out double y) =>
            {
                x = y = double.NaN;
                if (double.IsNaN(lat) || !TacticalMapHost.ToView(Map, lat, lon, out x, out y)) return false;
                x += origin.X; y += origin.Y;
                return true;
            };
            void Rings(Noesis.Path path, IEnumerable<List<double[]>> rings)
            {
                var data = new StringBuilder();
                if (rings != null) foreach (var ring in rings) IceMapGeometry.AppendRing(data, ring, project, jump);
                path.Data = data.Length == 0 ? null : new Noesis.StreamGeometry(data.ToString()) { FillRule = Noesis.FillRule.Nonzero };
            }
            // The fill of a band: each patch as one outline, or cell by cell where the globe's limb cuts it.
            void Fill(Noesis.Path path, List<EditorIceBlock> blocks)
            {
                var data = new StringBuilder();
                if (blocks != null)
                    foreach (var block in blocks)
                    {
                        int before = data.Length;
                        if (block.Outline.All(ring => IceMapGeometry.AppendRing(data, ring, project, jump))) continue;
                        data.Length = before;
                        foreach (var ring in block.Cells) IceMapGeometry.AppendRing(data, ring, project, jump);
                    }
                path.Data = data.Length == 0 ? null : new Noesis.StreamGeometry(data.ToString()) { FillRule = Noesis.FillRule.Nonzero };
            }
            void Lines(Noesis.Path path, IEnumerable<List<double[]>> lines)
            {
                var data = new StringBuilder();
                if (lines != null) foreach (var line in lines) StormMapGeometry.AppendPolyline(data, line, project, jump);
                path.Data = data.Length == 0 ? null : new Noesis.StreamGeometry(data.ToString());
            }
            bool iceHere = showIce && !pictured, areas = showWorld && !pictured;
            for (int i = 0; i < band.Length; i++) Fill(band[i], iceHere ? ice?.Bands[i] : null);
            Lines(heavy, iceHere ? ice?.Heavy : null);
            Lines(edge, iceHere ? ice?.Edge : null);
            Rings(worldRain, areas ? world?.Rain : null);
            Rings(worldThunder, areas ? world?.Thunder : null);
            Rings(worldFog, areas ? world?.Fog : null);
            Lines(worldGale, areas ? world?.Gale : null);
            foreach (var kind in shapes)
                if (kind.Key == MapShapeKind.StormTrack || kind.Key == MapShapeKind.StormFront)
                    Lines(kind.Value, showMission && picture != null ? picture.Shapes.Where(s => s.Kind == kind.Key).Select(s => s.Points.Select(p => preview.ToGeo(p[0], p[1])).ToList()) : null);
                else Rings(kind.Value, showMission && picture != null
                    ? picture.Shapes.Where(s => s.Kind == kind.Key && s.Closed).Select(s => { var r = s.Points.Select(p => preview.ToGeo(p[0], p[1])).ToList(); if (r.Count > 0) r.Add(r[0]); return r; })
                    : null);
            ms = cost.Elapsed.TotalMilliseconds;
            return true;
        }
    }

    // ---- the panel --------------------------------------------------------------------

    private sealed class Panel
    {
        private readonly Noesis.Panel host;
        private readonly Noesis.Border box;
        private readonly Noesis.StackPanel body = new Noesis.StackPanel { Orientation = Noesis.Orientation.Vertical }, weather = new Noesis.StackPanel { Orientation = Noesis.Orientation.Vertical }, zone = new Noesis.StackPanel { Orientation = Noesis.Orientation.Vertical };
        private readonly Noesis.StackPanel size;
        private readonly Noesis.Border iceMark, weatherMark;
        private readonly Noesis.TextBlock fold, time, date, mode, status, zoneText, zoneKind, zoneSize, zoneCourse, zoneSpeed;

        private static Noesis.SolidColorBrush Brush(int r, int g, int b, int a = 255) => new Noesis.SolidColorBrush(Noesis.Color.FromArgb((byte)a, (byte)r, (byte)g, (byte)b));

        internal Panel(Noesis.FrameworkElement shown, MapControl.MapBase map)
        {
            var title = Row(4);
            fold = Label("", 12); fold.FontWeight = Noesis.FontWeights.Bold;
            title.Children.Add(Press(fold, () => { open = !open; Set(PrefOpen, open); }));
            iceMark = Mark(); weatherMark = Mark();
            var layers = Row(4);
            layers.Children.Add(Press(Pair(iceMark, "Sea ice"), () => { iceOn = !iceOn; Set(PrefIce, iceOn); }));
            layers.Children.Add(Press(Pair(weatherMark, "Weather"), () => { weatherOn = !weatherOn; Set(PrefWeather, weatherOn); }));
            var clock = Row(4);
            time = Label("", 12); time.Width = 92; time.TextAlignment = Noesis.TextAlignment.Center;
            clock.Children.Add(Press(Label("- 1 h", 12), () => hours = Math.Max(0, hours - 1)));
            clock.Children.Add(time);
            clock.Children.Add(Press(Label("+ 1 h", 12), () => hours = Math.Min(MaxHours, hours + 1)));
            clock.Children.Add(Press(Label("+ 6 h", 12), () => hours = Math.Min(MaxHours, hours + 6)));
            date = Label("", 11, 190);
            mode = Label("", 12);
            var play = Row(4);
            play.Children.Add(Press(mode, () => NextMode(Editor)));
            play.Children.Add(Press(Label("Another example", 12), () => example++));
            var add = Row(4);
            add.Children.Add(Side("Add"));
            foreach (var (text, kind) in new[] { ("Rain", PlacedKind.Rain), ("Storms", PlacedKind.Thunderstorms), ("Fog", PlacedKind.Fog), ("Snow", PlacedKind.Snow) })
                add.Children.Add(Press(Label(text, 12), () => Place(Editor, kind)));
            var whole = Row(4);
            whole.Children.Add(Side(""));
            foreach (var (text, kind) in new[] { ("Cyclone", PlacedKind.Cyclone), ("Deep low", PlacedKind.DeepLow) })
                whole.Children.Add(Press(Label(text, 12), () => Place(Editor, kind)));
            zoneText = Label("", 11, 190); zoneText.TextWrapping = Noesis.TextWrapping.Wrap;
            zoneKind = Label("", 12); zoneSize = Label("", 12); zoneCourse = Label("", 12); zoneSpeed = Label("", 12);
            var kinds = Row(4);
            kinds.Children.Add(Side("Kind"));
            kinds.Children.Add(Press(zoneKind, () => Change(Editor, s => s.Kind = EditorLabel.Next(s.Kind))));
            size = Steps("Size", zoneSize, () => Resize(Editor, false), () => Resize(Editor, true));
            zone.Children.Add(zoneText); zone.Children.Add(kinds); zone.Children.Add(size);
            zone.Children.Add(Steps("Moving", zoneCourse, () => Turn(-EditorLabel.CourseStep), () => Turn(EditorLabel.CourseStep)));
            zone.Children.Add(Steps("Speed", zoneSpeed, () => Speed(-EditorLabel.SpeedStep), () => Speed(EditorLabel.SpeedStep)));
            status = Label("", 11, 190); status.TextWrapping = Noesis.TextWrapping.Wrap;
            weather.Children.Add(play); weather.Children.Add(add); weather.Children.Add(whole); weather.Children.Add(zone); weather.Children.Add(status);
            body.Children.Add(layers); body.Children.Add(clock); body.Children.Add(date); body.Children.Add(weather);
            var all = new Noesis.StackPanel { Orientation = Noesis.Orientation.Vertical };
            all.Children.Add(title); all.Children.Add(body);
            box = new Noesis.Border
            {
                Name = PanelName, Background = Brush(16, 20, 24, 225), BorderBrush = Brush(90, 100, 112), BorderThickness = new Noesis.Thickness(1f), CornerRadius = new Noesis.CornerRadius(3f),
                Padding = new Noesis.Thickness(8f, 4f, 8f, 6f), Margin = new Noesis.Thickness(12f), HorizontalAlignment = Noesis.HorizontalAlignment.Left, VerticalAlignment = Noesis.VerticalAlignment.Bottom, Child = all,
            };
            // Presses on the panel stay on the panel.
            box.MouseDown += (s, e) => e.Handled = true;
            box.MouseUp += (s, e) => e.Handled = true;
            box.MouseWheel += (s, e) => e.Handled = true;
            host = shown.FindName("ContentGrid") as Noesis.Panel ?? Noesis.VisualTreeHelper.GetParent(map) as Noesis.Panel ?? throw new InvalidOperationException("no panel over the editor's map to draw in");
            Noesis.Panel.SetZIndex(box, 70);
            host.Children.Add(box);
        }

        internal void Detach() => host.Children.Remove(box);

        private static Noesis.TextBlock Label(string text, float size, int grey = 230) => new Noesis.TextBlock
            { Text = text, FontSize = size, Foreground = Brush(grey, grey, Math.Min(255, grey + 8)), IsHitTestVisible = false, VerticalAlignment = Noesis.VerticalAlignment.Center, MaxWidth = 290 };
        private static Noesis.TextBlock Side(string text) { var t = Label(text, 12, 190); t.Width = 52; return t; }
        private static Noesis.StackPanel Row(float top) => new Noesis.StackPanel { Orientation = Noesis.Orientation.Horizontal, Margin = new Noesis.Thickness(0f, top, 0f, 0f) };
        private static Noesis.Border Mark() => new Noesis.Border
            { Width = 11, Height = 11, BorderBrush = Brush(200, 208, 216), BorderThickness = new Noesis.Thickness(1f), Margin = new Noesis.Thickness(0f, 0f, 6f, 0f), VerticalAlignment = Noesis.VerticalAlignment.Center, IsHitTestVisible = false };

        private static Noesis.StackPanel Pair(Noesis.UIElement a, string text)
        {
            var row = new Noesis.StackPanel { Orientation = Noesis.Orientation.Horizontal, IsHitTestVisible = false };
            row.Children.Add(a); row.Children.Add(Label(text, 12));
            return row;
        }

        // A button: the game's own button style belongs to its windows; this one needs no theme.
        private static Noesis.Border Press(Noesis.UIElement child, Action act)
        {
            Noesis.SolidColorBrush plain = Brush(44, 52, 60), lit = Brush(66, 80, 94);
            var b = new Noesis.Border { Background = plain, CornerRadius = new Noesis.CornerRadius(2f), Padding = new Noesis.Thickness(7f, 3f, 7f, 3f), Margin = new Noesis.Thickness(0f, 0f, 5f, 0f), Child = child };
            b.MouseEnter += (s, e) => b.Background = lit;
            b.MouseLeave += (s, e) => b.Background = plain;
            b.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                try { act(); nextCheck = 0; }
                catch (Exception error) { Api.LogFailure("mission editor weather: that button did nothing", error); }
            };
            return b;
        }

        private static Noesis.StackPanel Steps(string name, Noesis.TextBlock value, Action less, Action more)
        {
            var row = Row(4);
            value.Width = 92; value.TextAlignment = Noesis.TextAlignment.Center;
            row.Children.Add(Side(name));
            row.Children.Add(Press(Label("-", 12), less)); row.Children.Add(value); row.Children.Add(Press(Label("+", 12), more));
            return row;
        }

        private static void Flow(out double toward, out double kn)
        {
            toward = preview?.Field?.TowardDeg ?? 90; kn = preview?.Field?.SpeedKn ?? 15;
        }
        private static void Turn(double by) { Flow(out double t, out double k); Change(Editor, s => EditorLabel.Turn(s, by, t, k)); }
        private static void Speed(double by) { Flow(out double t, out double k); Change(Editor, s => EditorLabel.Faster(s, by, t, k)); }

        private static void Put(Noesis.TextBlock t, string text) { if (t.Text != text) t.Text = text; }
        private static void See(Noesis.UIElement e, bool on)
        {
            var v = on ? Noesis.Visibility.Visible : Noesis.Visibility.Collapsed;
            if (e.Visibility != v) e.Visibility = v;
        }

        internal void Refresh(object editor)
        {
            Put(fold, (open ? "-  " : "+  ") + "Weather and sea ice");
            See(body, open);
            if (!open) return;
            iceMark.Background = iceOn ? Brush(120, 215, 245) : null;
            weatherMark.Background = weatherOn ? Brush(90, 175, 255) : null;
            Put(time, hours == 0 ? "at the start" : "start + " + hours.ToString(CultureInfo.InvariantCulture) + " h");
            Put(date, Hour.ToString("d MMMM yyyy HH:mm", CultureInfo.InvariantCulture) + " Z");
            See(weather, weatherOn);
            if (!weatherOn) return;
            var m = ModeNow(editor);
            Put(mode, "Mission weather: " + (m == PlacedMode.None ? "automatic" : m.ToString().ToLowerInvariant()));
            object item = Zone(editor, out var s);
            See(zone, item != null);
            if (item != null)
            {
                Flow(out double toward, out double kn);
                Put(zoneText, "Selected: " + Text(itemLabel, item).Replace("\\n", " ").Replace("\n", " "));
                Put(zoneKind, s.Kind == PlacedKind.None ? "sea and wind only" : EditorLabel.Word(s.Kind));
                string nm = SizeText(item);
                See(size, nm != null);
                Put(zoneSize, nm ?? "");
                Put(zoneCourse, s.Stays ? "stays" : MissionWeatherField.Compass(double.IsNaN(s.TowardDeg) ? toward : s.TowardDeg) + (double.IsNaN(s.TowardDeg) ? " (wind)" : ""));
                Put(zoneSpeed, s.Stays ? "0 kn" : (double.IsNaN(s.SpeedKn) ? kn : s.SpeedKn).ToString("0", CultureInfo.InvariantCulture) + " kn");
            }
            Put(status, Status(editor, m));
        }

        private static string Status(object editor, PlacedMode m)
        {
            if (ReadOnly(editor)) return "This mission's map symbols cannot be changed here.";
            if (placing != PlacedKind.None) return "Click the map to place the " + EditorLabel.Word(placing) + ".";
            if (far && satellite != null) return "World weather on an example day for this date, as a satellite and a rain radar would show it: rain light blue to purple and red, snow pale cyan, the night side darker. Zoom in for the mission's own.";
            if (far) return world != null ? "World weather on an example day for this date: blue rain, orange storms, grey fog, purple gales. Zoom in for the mission's own."
                : worldTask != null || satelliteTask != null ? "Working out the world's weather for this date..." : "Zoom in to the mission's area for its weather.";
            if (m == PlacedMode.Single) return "One weather over the whole map, as set in the mission's settings.";
            if (preview?.Field == null) return "";
            if (preview.Field.Spec.Backdrop != null) return "From the weather data set that covers this mission.";
            int zones = preview.Plan.Areas.Count;
            return zones > 0 && !preview.Field.Spec.KeepDay ? "Your " + zones + (zones == 1 ? " zone plays" : " zones play") + ". Choose detailed to add the day's random weather."
                : "An example of the day's random weather" + (zones > 0 ? " beside your zones" : "") + ". Each play draws its own.";
        }
    }
}
