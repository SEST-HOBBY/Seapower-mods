using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using SeaPower;
using UnityEngine;
using Environment = SeaPower.Environment;

namespace Sest.RuntimeFixes;

// Moving, zoned weather in missions that are not Dynamic Campaign Mod battles
// (MNO's own campaigns, the game's and other mods' missions and scenarios):
// the game binding of MissionWeatherRules.cs (the field) and the provider
// ZoneSensors.cs reads (each sensor check sees the weather where it happens).
// Owner choice 19 Dec 2026 ("Moving zoned weather"; in 1.2 at the owner's word, 07:30 UTC), with the
// focus "different weather on different portions of the map ... hiding
// behind a storm or flying through thicker cloud / rain".
//
// One mission at a time, from GameMain.Update every 2 s real time:
// - Starts once the mission runs (its clock past 0, not a tool mission, a
//   tutorial or a Dynamic Campaign Mod battle) and METOC has made its live
//   weather choice: when a cached live file plays in the mission
//   (MetocService.Decided), the mission keeps that hour-by-hour weather.
// - The field: the baseline is the mission's own [Environment]; every
//   enabled time-only Set Weather trigger becomes a front (its weather
//   switches are turned off, so the trigger's other actions and its Set
//   Clouds still run, and the front brings its weather to each place in
//   turn); the day's weather comes from Dynamic Campaign Mod's weather model
//   with MNO's world climate (GCO's sest-climate.json) around the map centre,
//   computed off the main thread (fronts only until it is there, and with no
//   DCM or world climate). A new seed each play.
// - The view: the weather where the player looks (the unit the camera
//   follows, else the free camera) reaches the game's one weather through
//   LocalWeatherController, as in GCO battles (LocalWeatherView.cs): rain,
//   thunder, snow and fog from fronts and cells, wind and sea state from the
//   fronts only (a cell's extra sea state is for sensors: on the one global
//   sea it would slow every ship and close every deck in the mission).
//   Clouds stay the game's (a trigger's Set Clouds still changes the sky).
// - Sensors: ZoneSensors.Provider while the field runs.
// - Story events: a Set Weather trigger that is not time-only (or a timed
//   one enabled later than the start, which becomes a front) still changes
//   the weather over the whole map at once (MissionWeatherField.AddInstant).
// - Saves: the file gets the weather the game would hold without zones (the
//   mission's own, every front that crossed the centre, every story event),
//   the triggers' own weather switches, and, in a saved game, a
//   [SEST_MissionWeather] section (MissionWeatherSave) that a load continues
//   on the same timeline and seed. A "save as mission" writes no section.
// - Ends with the mission, a DCM battle, or a stop: the triggers get their
//   switches back and the game the mission's own weather.
// - Weather data sets: when a gridded file covers the mission (WeatherGrids.cs;
//   METOC chooses it, in the missions a live file would play in), the field
//   reads the data set in place of the mission's one written weather: the
//   weather where the player looks and where each sensor looks comes from
//   the lattice, interpolated in place and time, and changes through the
//   data's hours. The field then makes no fronts, showers or fog banks of its
//   own (the data carries its own); the sky's cover follows the data at the
//   view, at most one change in 120 s; a save names the file and where on
//   its steps the mission stands, and a load continues there.
// - Dynamic Campaign Mod battles: the view stays LocalWeatherView's; the
//   sensors read DCM's weather where each check happens (BattleZones.cs).
// MissionWeather=0 under [Runtime] leaves all of it out;
// MissionWeatherDiagnostics=1 logs the view and the sensors every 30 s.
internal static class MissionWeather
{
    private const string HarmonyId = "io.github.sest-hobby.mission-weather";
    private const string Off = "missions keep the game's one weather";
    internal const double TickSeconds = 2;

    private static bool installed, stopped, diagnostics;
    // [Runtime] PlacedWeather: the mission editor's WX map symbols count (PlacedWeatherRules.cs).
    private static bool placedWeather = true;
    // [Runtime] MissionStorms: a day with a cyclone or a deep low about may send one across the map (MissionStormRules.cs).
    internal static bool StormsWanted = true;
    private static bool stormWanted;               // this mission may get one: not a save's
    private static string ownClouds, stormClouds;  // the mission's sky, and the one a storm put over the view
    internal static bool PlacedWeatherOn => placedWeather;
    private static string pack;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    private static FieldInfo saveTypeField;
    private static MethodInfo longLatToLocal;

    // One mission.
    private static object mission;                 // its IniHandler
    private static bool quiet;                     // this mission stays off (logged once)
    private static MissionWeatherField field;
    private static double offset;                  // field time = mission elapsed + offset
    private static LocalWeatherController controller;
    private static GameWeather weather;
    private static readonly Dictionary<object, bool[]> handed = new Dictionary<object, bool[]>(new SameObject());
    private static double nextTick, nextScan, nextReport, nextClouds;
    // Installed and running: a data set can play through it.
    internal static bool Active => installed && !stopped;
    // It will (or does) run in this mission: not stopped, and the mission was not found to be one it leaves alone.
    internal static bool WillPlay(object ini) => Active && !(ReferenceEquals(ini, mission) && quiet);
    private static Task<MissionWeatherRegime> regime;
    private static Zones zones;
    private static double centreLat, centreLon;

    private sealed class SameObject : IEqualityComparer<object>
    {
        public new bool Equals(object a, object b) => ReferenceEquals(a, b);
        public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
    }

    internal static void Start(Assembly game, bool diag, string packFolder, bool mapLayer = true, bool battleZones = true, bool placed = true)
    {
        if (installed || stopped) return;
        diagnostics = diag;
        placedWeather = placed;
        BattleZones.Configure(battleZones, diag);
        pack = packFolder;
        try
        {
            foreach (var h in Plan(game)) h.Apply(HarmonyId);
            installed = true;
            ZoneSensors.Install();
            if (mapLayer) MissionWeatherMap.Install(game, diagnostics);
            Api.Log("mission weather installed: in missions that are not Dynamic Campaign Mod battles, timed weather moves across the map as fronts, " +
                    "showers, thunderstorms and fog banks drift with the wind, the weather follows the view, and " +
                    (ZoneSensors.Live ? "sensors see the weather where they look" + (battleZones ? ", in Dynamic Campaign Mod battles too" : " (not in Dynamic Campaign Mod battles: BattleZoneSensors=0)")
                                      : "sensors read the one weather (zoned sensors not installed)") +
                    (placedWeather ? "; weather drawn in the mission editor (map symbols labelled WX) plays" : "; WX map symbols ignored (PlacedWeather=0)") +
                    (diagnostics ? "; diagnostics on" : ""));
        }
        catch (Exception ex)
        {
            try { new HarmonyLib.Harmony(HarmonyId).UnpatchSelf(); } catch { }
            Stop("mission weather not installed; " + Off, ex);
        }
    }

    // Binds what the feature reads and every game method it hooks; nothing is
    // patched here. The review test reads the same plan.
    internal static HookPlan[] Plan(Assembly game)
    {
        if (!MetocService.Bind(game)) throw new MissingMemberException("METOC members");
        saveTypeField = typeof(SaveLoadManager).GetField("_saveType", Api.All);
        if (saveTypeField == null || !saveTypeField.FieldType.IsEnum) throw new MissingFieldException("SaveLoadManager._saveType");
        longLatToLocal = Api.Method(typeof(Utils), "longLatToLocal", typeof(Vector2), typeof(GeoPosition), typeof(Vector2));
        var writeMission = typeof(SaveLoadManager).GetMethod("WriteMissionToFile", Api.All, null,
            new[] { typeof(SaveLoadManager.SaveType), typeof(string), typeof(bool), typeof(string) }, null) ?? throw new MissingMethodException("SaveLoadManager.WriteMissionToFile");
        var writeTriggers = Api.Method(typeof(SaveLoadManager), "WriteTriggers", typeof(void), typeof(IniHandler));
        var tryAction = Api.Method(typeof(Trigger), "TryActionTrigger", typeof(bool));
        Api.Method(typeof(IniHandler), "writeValue", typeof(void), typeof(string), typeof(string), typeof(string));
        Api.Method(typeof(Utils), "worldPositionFromUnityToLongLat", typeof(GeoPosition), typeof(Vector3), typeof(Vector2));
        var update = Api.Method(typeof(GameMain), "Update", typeof(void));
        var w = typeof(MissionWeather);
        return new[]
        {
            new HookPlan(update, w, null, nameof(Tick), null, null),
            new HookPlan(writeMission, w, nameof(BeforeSave), null, nameof(AfterSave), null),
            new HookPlan(writeTriggers, w, nameof(BeforeTriggers), nameof(AfterTriggers), null, null),
            new HookPlan(tryAction, w, null, nameof(AfterTrigger), null, null),
        };
    }

    private static void Stop(string label, Exception ex)
    {
        bool first = !stopped;
        stopped = true;
        try { End("the feature stopped"); } catch { }
        try { BattleZones.End("mission weather stopped"); } catch { }
        if (first) Api.LogFailure(label, ex);
    }

    private static string N(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);

    // ---- the game's weather (the setters a trigger uses) ----------------------

    private sealed class GameWeather : IViewWeatherTarget
    {
        internal readonly Environment Env;
        internal readonly CloudsManager Clouds;
        internal GameWeather(Environment env, CloudsManager clouds) { Env = env; Clouds = clouds; }

        public ViewWeather Read() => new ViewWeather
        {
            SeaState = Env.SeaState, Rain = Env.IsRaining, Lightning = Env.IsLightning, Snow = Env.IsSnowing, Fog = Env.IsFog,
            Wind = Clouds.CurrentWindDirection.ToString(),
        };

        private static CloudsManager.WindDirection Wind(string name) => (CloudsManager.WindDirection)Enum.Parse(typeof(CloudsManager.WindDirection), name);

        public void Apply(ViewWeather w, IList<ViewChannel> changed)
        {
            if (changed.Contains(ViewChannel.Sea)) Env.setSeaState(w.SeaState);
            if (changed.Contains(ViewChannel.Wind)) Clouds.CurrentWindDirection = Wind(w.Wind);
            if (changed.Contains(ViewChannel.Rain)) Env.IsRaining = w.Rain;
            if (changed.Contains(ViewChannel.Lightning)) Env.IsLightning = w.Lightning;
            if (changed.Contains(ViewChannel.Snow)) Env.IsSnowing = w.Snow;
            if (changed.Contains(ViewChannel.Fog)) Env.IsFog = w.Fog;
            if (changed.Contains(ViewChannel.Wind) && Singleton<DynamicSky>.InstanceExists()) Singleton<DynamicSky>.Instance.ForceUpdate();
        }

        public void WriteFields(ViewWeather w)
        {
            Env.SeaState = w.SeaState;
            Env.IsRaining = w.Rain;
            Env.IsLightning = w.Lightning;
            Env.IsSnowing = w.Snow;
            Env.IsFog = w.Fog;
            Clouds.CurrentWindDirection = Wind(w.Wind);
        }
    }

    // ---- where things are: Unity world positions in the field's frame ---------

    // MissionWeatherFrame does the arithmetic. The map centre's global tile
    // coordinate comes from the game's own geo -> local conversion
    // (Utils.longLatToLocal, equirectangular or Lambert), refreshed each tick;
    // each position is converted with the centre tile at that moment, so the
    // frame survives the floating origin's shifts.
    private static volatile double[] centreTile;   // x, y

    // The frame for a mission centred there (BattleZones: a battle's own centre).
    internal static void Frame(double lat, double lon)
    {
        centreLat = lat; centreLon = lon;
        RefreshFrame();
    }

    internal static void DropFrame() => centreTile = null;

    private static void RefreshFrame()
    {
        var tile = Globals._currentCenterTile;
        var geo = new GeoPosition { _latitude = centreLat, _longitude = centreLon };
        var local = (Vector2)longLatToLocal.Invoke(null, new object[] { geo, tile });
        MissionWeatherFrame.Centre(local.x, local.y, tile.x, tile.y, out double cx, out double cy);
        centreTile = new[] { cx, cy };
    }

    // nm east and north of the map centre, metres above the sea.
    internal static bool ToField(Vector3 pos, out double eastNm, out double northNm, out double heightM)
    {
        eastNm = northNm = heightM = 0;
        var c = centreTile;
        if (c == null) return false;
        var tile = Globals._currentCenterTile;
        MissionWeatherFrame.Offset(pos.x, pos.y, pos.z, tile.x, tile.y, c[0], c[1], out eastNm, out northNm, out heightM);
        return true;
    }

    private static double FieldTime() => GameTime.missionElapsedTime + offset;

    // ---- the provider ZoneSensors reads ---------------------------------------

    internal sealed class Zones : IZoneWeather
    {
        internal MissionWeatherField Field;
        internal ViewWeather Baseline;

        // Null: the mission clock on the field's timeline. A Dynamic Campaign
        // Mod battle's lattice is one fixed step (BattleZones).
        internal Func<double> Time;

        private bool Ready(out double t)
        {
            t = Time != null ? Time() : FieldTime();
            return t >= 0 && (Field.NoCells || t <= Field.PreparedUntil);
        }

        public bool Line(Vector3 a, Vector3 b, out OpticalPath path)
        {
            path = default;
            if (!Ready(out double t) || !ToField(a, out double e1, out double n1, out double h1) || !ToField(b, out double e2, out double n2, out double h2)) return false;
            path = Field.Optical(e1, n1, h1, e2, n2, h2, t, Baseline);
            return true;
        }

        public bool Point(Vector3 a, out ZonePoint point)
        {
            point = default;
            if (!Ready(out double t) || !ToField(a, out double e, out double n, out _)) return false;
            point = Field.Probe(e, n, t, Baseline);
            return true;
        }

        public bool Radar(Vector3 a, Vector3 b, double freqGHz, out double lossDb, out double targetRainMmH, out int targetSeaState)
        {
            lossDb = targetRainMmH = 0; targetSeaState = 0;
            if (!Ready(out double t) || !ToField(a, out double e1, out double n1, out double h1) || !ToField(b, out double e2, out double n2, out double h2)) return false;
            lossDb = Field.RadarLossDb(e1, n1, h1, e2, n2, h2, t, Baseline, freqGHz, out targetRainMmH);
            targetSeaState = Field.Probe(e2, n2, t, Baseline).Weather.SeaState;
            return true;
        }

        public bool Infrared(Vector3 a, Vector3 b, double micron, out double lossDb, out double cloudFactor)
        {
            lossDb = 0; cloudFactor = 1;
            if (!Ready(out double t) || !ToField(a, out double e1, out double n1, out double h1) || !ToField(b, out double e2, out double n2, out double h2)) return false;
            lossDb = Field.InfraredLossDb(e1, n1, h1, e2, n2, h2, t, Baseline, micron, out cloudFactor);
            return true;
        }

        public bool Map(out ViewWeather weather)
        {
            weather = default;
            if (!Ready(out double t)) return false;
            weather = Field.Probe(0, 0, t, Baseline, false).Weather;
            return true;
        }
    }

    // ---- the tick ---------------------------------------------------------------

    internal static void Tick()
    {
        if (!installed || stopped) return;
        BattleZones.Work();
        double now = Now;
        if (now < nextTick) return;
        nextTick = now + TickSeconds;
        try { Step(now); }
        catch (Exception ex) { Stop("mission weather stopped; " + Off, ex); }
    }

    private static bool DcmBattle()
    {
        try { return WorldStorms.BattleEngagement() != null; }
        catch { return false; }
    }

    private static void Step(double now)
    {
        if (!MetocService.Mission(out object ini, out DateTime clock, out double t)) { End("no mission"); BattleZones.End("no mission"); mission = null; return; }
        if (!ReferenceEquals(ini, mission))
        {
            End("another mission started");
            BattleZones.End("another mission started");
            mission = ini;
            quiet = false;
        }
        if (quiet) return;
        if (Globals._toolMission != Globals.ToolMissionKind.None || Globals._inTutorial) { Quiet("a tool mission or a tutorial"); return; }
        if (DcmBattle())
        {
            if (field != null) End("a Dynamic Campaign Mod battle started");
            BattleZones.Step(ini, now);
            return;
        }
        BattleZones.End("no Dynamic Campaign Mod battle");
        if (!Singleton<Environment>.InstanceExists() || !Singleton<CloudsManager>.InstanceExists()) return;
        var env = Singleton<Environment>.Instance;
        var clouds = Singleton<CloudsManager>.Instance;
        if (field == null)
        {
            if (t <= 0) return;   // the clock has not started (an editor's scene, a briefing)
            if (!MetocService.Decided(ini, out bool live)) return;
            if (live) { Quiet("cached live weather plays in it (METOC), hour by hour over the whole map"); return; }
            Begin(ini, clock, t, env, clouds);
            if (field == null) return;
        }
        else if (!ReferenceEquals(env, weather.Env) || !ReferenceEquals(clouds, weather.Clouds)) { End("the mission's scene was replaced"); return; }

        double ft = t + offset;
        field.Prepare(ft + 3600);
        RefreshFrame();
        AdoptRegime(ft);
        if (now >= nextScan) { nextScan = now + 10; ScanLateFronts(); }

        // The view.
        var rp = Singleton<RenderPosition>.InstanceExists() ? Singleton<RenderPosition>.Instance : null;
        if (rp == null) return;
        Vector3 pos;
        string from;
        ViewKind kind = ViewKind.Surface;
        double height = double.NaN;
        var unit = rp.getSelectedObject();
        if (rp.IsCameraAttachedToTarget && unit != null)
        {
            pos = unit.transform.position;
            string name = null;
            try { name = unit.getUIDAndName(); } catch { }
            from = "unit " + (string.IsNullOrEmpty(name) ? "(unnamed)" : name);
            double h = unit.getHeightInMeters();
            kind = LocalWeatherPolicy.KindOf(unit.IsAirUnit, h);
            if (kind == ViewKind.Air) { height = h; from += " at " + N(h, "0") + " m"; }
        }
        else { pos = rp.getUnityPosition(); from = "camera"; }
        if (!ToField(pos, out double e, out double n, out _)) return;
        var target = field.At(e, n, ft, zones.Baseline, out string why);
        var fronts = field.At(e, n, ft, zones.Baseline, false, out _);
        var storm = field.StormAt(e, n, ft);
        // A cell's extra sea state stays with the sensors; a storm raises the sea the player looks at.
        target.SeaState = storm.Inside ? MissionWeatherField.ViewSea(fronts.SeaState, storm.SeaState) : fronts.SeaState;
        target.Clouds = null;
        var held = new List<string>();
        var options = LocalWeatherView.Options;
        if (options.Aircraft && kind == ViewKind.Air)
            target = LocalWeatherPolicy.ForView(target, controller.Applied, kind, height, FogTop(env, clouds), options.AirSeaMaxM, held);
        var before = controller.Applied;
        var d = controller.Tick(now, target);
        d.Held.AddRange(held);
        if (controller.External != null && diagnostics) Api.Log("mission weather: " + controller.External);
        if (field.Spec.Backdrop != null && now >= nextClouds) FollowClouds(now, e, n, ft, d.Applied);
        else if (field.Storms.Count > 0 && now >= nextClouds) StormClouds(now, env, storm);
        string where = from + " " + N(e, "+0.0;-0.0") + " nm E, " + N(n, "+0.0;-0.0") + " nm N of the map centre (" + why + ")";
        if (d.Changed.Count > 0)
            Api.Log("mission weather: applied " + string.Join(", ", d.Changed.Select(c => LocalWeatherView.Change(c, before, d.Applied))) + " at view " + where);
        double report = diagnostics ? 30 : 300;
        if (now >= nextReport)
        {
            if (nextReport > 0 && (diagnostics || ZoneSensors.Live))
                Api.Log("mission weather: view " + where + ", now " + d.Applied + "; sensors: " + ZoneSensors.Report() + "; " + SensorWeather.Report() + (diagnostics ? "; " + field.Summary() : ""));
            nextReport = now + report;
        }
    }

    // Under a data set the sky's cover follows the data at the view (rain,
    // snow or thunder need at least broken cloud: the game draws none under
    // a clear sky), one change in 120 s at most.
    private static void FollowClouds(double now, double e, double n, double ft, ViewWeather applied)
    {
        var g = field.Spec.Backdrop.At(e, n, ft);
        string cover = g.Weather.Clouds;
        bool wet = applied.Rain || applied.Snow || applied.Lightning;
        if (cover == null)
        {
            // Data without a cloud cover: only make sure rain has a sky to fall from.
            if (!wet || !Singleton<Environment>.InstanceExists()) return;
            int now0 = LocalWeatherPolicy.CloudIndex(Singleton<Environment>.Instance.CloudsCoverage);
            if (now0 >= LocalWeatherPolicy.CloudIndex("Broken")) return;
            cover = "Broken";
        }
        if (wet && LocalWeatherPolicy.CloudIndex(cover) < LocalWeatherPolicy.CloudIndex("Broken")) cover = "Broken";
        if (!MetocService.SetClouds(cover)) return;
        nextClouds = now + 120;
        Api.Log("mission weather: sky to " + cover + " (the data set at the view" + (double.IsNaN(g.CloudPct) ? "" : ", " + N(g.CloudPct, "0") + " % cover") + ")");
    }

    // The sky under a storm, and the mission's own again outside it (what a
    // trigger sets meanwhile is the mission's own from then on).
    private static void StormClouds(double now, Environment env, MissionStormPoint storm)
    {
        string shown = env.CloudsCoverage;
        bool ours = stormClouds != null && LocalWeatherPolicy.CloudIndex(shown) == LocalWeatherPolicy.CloudIndex(stormClouds);
        if (!ours) { ownClouds = shown; stormClouds = null; }
        int own = LocalWeatherPolicy.CloudIndex(ownClouds), want = storm.Clouds == null ? own : LocalWeatherPolicy.CloudIndex(storm.Clouds);
        if (own < 0 || want < 0) return;
        if (storm.Part != MissionStormPart.Eye) want = Math.Max(want, own);   // it never clears the sky
        if (want == LocalWeatherPolicy.CloudIndex(shown)) return;
        if (!MetocService.SetClouds(LocalWeatherPolicy.CloudCovers[want])) return;
        stormClouds = want == own ? null : LocalWeatherPolicy.CloudCovers[want];
        nextClouds = now + 90;
        Api.Log("mission weather: sky to " + LocalWeatherPolicy.CloudCovers[want] + (stormClouds == null ? " (the mission's own again)" : " (" + storm.Storm.Title() + ")"));
    }

    private static double FogTop(Environment env, CloudsManager clouds)
    {
        try
        {
            if (string.Equals((env.CloudsCoverage ?? "").Trim(), "clear", StringComparison.OrdinalIgnoreCase)) return double.NaN;
            var p = clouds.getCloudParameters();
            return p == null ? double.NaN : p._cloudLayerBlendEndHeight * LocalWeatherView.CloudUnitToMetres;
        }
        catch { return double.NaN; }
    }

    private static void Quiet(string why)
    {
        End(why);
        quiet = true;
        Api.Log("mission weather: this mission keeps the game's one weather: " + why);
    }

    private static string Iv(object ini, string section, string key) => MetocService.IniValue(ini, section, key);

    private static void Begin(object ini, DateTime clock, double t, Environment env, CloudsManager clouds)
    {
        centreLat = double.TryParse(Iv(ini, "Environment", "MapCenterLatitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) ? a : double.NaN;
        centreLon = double.TryParse(Iv(ini, "Environment", "MapCenterLongitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var o) ? o : double.NaN;
        if (double.IsNaN(centreLat) || double.IsNaN(centreLon)) { Quiet("no map centre in its [Environment]"); return; }

        // Weather the author placed in the editor (WX map symbols, PlacedWeatherRules.cs).
        PlacedWeatherPlan plan = null;
        if (placedWeather)
        {
            try
            {
                RefreshFrame();
                plan = PlacedWeatherReader.Read((s, k) => Iv(ini, s, k), (la, lo) => GeoToField(la, lo, out double fe, out double fn) ? new[] { fe, fn } : null);
                if (plan.WeatherSymbols > 0) Api.Log("mission weather: placed weather: " + plan.Summary());
                foreach (string note in plan.Notes.Take(12)) Api.Log("mission weather: placed weather: " + note);
            }
            catch (Exception ex) { plan = null; Api.LogFailure("mission weather: the mission's WX map symbols do not read; the mission plays without them", ex); }
            if (plan != null && plan.Mode == PlacedMode.Single) { Quiet("its author's \"WX single\" map symbol asks for one weather over the whole map"); return; }
        }

        MissionWeatherSpec spec = null;
        string resumed = null;
        bool saved = string.Equals(Iv(ini, "File", "SaveFile").Trim(), "true", StringComparison.OrdinalIgnoreCase);
        offset = 0;
        if (saved)
        {
            spec = MissionWeatherSave.Read(k => Iv(ini, MissionWeatherSave.Section, k), out double off, out string error);
            if (spec != null) { offset = off; resumed = "continued from the save (seed " + spec.Seed.ToString(CultureInfo.InvariantCulture) + ", " + N(off / 60, "0") + " min in)"; }
            else if (!string.IsNullOrEmpty(Iv(ini, MissionWeatherSave.Section, "Format"))) Api.Log("mission weather: the save's " + MissionWeatherSave.Section + " does not read (" + error + "); a new weather from the save's own");
        }
        var timed = MetocService.TimedWeather(true).ToList();
        string data = null;
        if (spec != null && spec.GridFile != null)
        {
            // A save made under a data set: the same file, from where it stood.
            var g = MetocService.GridNamed(spec.GridFile);
            if (g != null) { spec.Backdrop = new GridBackdrop(g, spec.CentreLat, spec.CentreLon, spec.GridStepAtZero, 1.0 / (g.StepMinutes * 60)); data = "the save's data set " + spec.GridFile; }
            else Api.Log("mission weather: the save's data set " + spec.GridFile + " is not in the weather-grids folder any more; the mission continues with its own weather");
        }
        else if (spec == null && MetocService.MissionGrid(ini) is WeatherGrid grid)
        {
            spec = new MissionWeatherSpec
            {
                CentreLat = centreLat, CentreLon = centreLon,
                Baseline = MissionWeatherSave.Baseline(k => Iv(ini, "Environment", k)),
                Seed = unchecked(System.Environment.TickCount * 31 + Guid.NewGuid().GetHashCode()),
            };
            spec.Backdrop = GridBackdrop.ForMission(grid, centreLat, centreLon, clock.AddSeconds(-t), out bool exact);
            data = "data set " + Path.GetFileName(grid.Path) + (exact ? ", its own hours for the mission's clock" : ", played from the mission start's time of day");
        }
        if (spec == null)
        {
            spec = new MissionWeatherSpec
            {
                CentreLat = centreLat, CentreLon = centreLon,
                Baseline = MissionWeatherSave.Baseline(k => Iv(ini, "Environment", k)),
                Seed = unchecked(System.Environment.TickCount * 31 + Guid.NewGuid().GetHashCode()),
            };
            // A saved game's timed triggers are rebased on its restarted
            // clock; fired ones keep no time (TimedWeather skips them).
            foreach (var p in timed) if (p.Value.Any && !(saved && p.Value.AtSeconds <= 0)) spec.Changes.Add(p.Value);
        }
        foreach (var p in timed) Hand(p.Key);
        if (plan != null && plan.Any)
        {
            // A save's cover numbers were worked out from the same symbols and day: again from those.
            if (plan.Areas.Count > 0 || plan.DetailedDensityWritten) spec.ShowerCover = spec.ThunderShare = spec.FogCover = double.NaN;
            plan.ApplyTo(spec);
        }

        stormWanted = StormsWanted && resumed == null;
        ownClouds = stormClouds = null;
        field = new MissionWeatherField(spec);
        zones = new Zones { Field = field, Baseline = spec.Baseline };
        weather = new GameWeather(env, clouds);
        controller = new LocalWeatherController(weather);
        nextScan = nextReport = nextClouds = 0;
        RefreshFrame();
        regime = null;
        // (A data set carries its own rain and fog: no day's weather is worked out for it.)
        if (spec.Backdrop == null && !spec.Regime.Known && double.IsNaN(spec.ShowerCover) && (spec.Placed.Count == 0 || spec.KeepDay)) regime = DayRegime(centreLat, centreLon, clock.AddSeconds(-t), spec.Seed);
        ZoneSensors.Provider = ZoneSensors.Live ? zones : null;
        Api.Log("mission weather: mission at " + N(centreLat, "0.00") + ", " + N(centreLon, "0.00") + " " + (resumed ?? "started") + ": baseline " + spec.Baseline + "; " +
                field.Fronts.Count + " timed weather change" + (field.Fronts.Count == 1 ? "" : "s") + " moving as fronts (" + handed.Count + " trigger" + (handed.Count == 1 ? "" : "s") +
                " handed over); " + (data == null ? "" : data + "; ") + field.Summary() + (regime != null ? "; the day's weather from Dynamic Campaign Mod's model is being worked out" : ""));
    }

    // A timed trigger's weather switches off (its front carries the weather); remembered to give back.
    private static void Hand(object trigger)
    {
        if (handed.ContainsKey(trigger)) return;
        var on = MetocService.WeatherSwitches(trigger);
        if (!on.Any(x => x)) return;
        handed[trigger] = on;
        MetocService.SetWeatherSwitches(trigger, new bool[on.Length]);
    }

    private static void GiveBack()
    {
        foreach (var p in handed)
            try { MetocService.SetWeatherSwitches(p.Key, p.Value); } catch { }
    }

    private static void TakeAgain()
    {
        foreach (var p in handed)
            MetocService.SetWeatherSwitches(p.Key, new bool[p.Value.Length]);
    }

    // A timed trigger enabled since the start: a front from its own time.
    private static void ScanLateFronts()
    {
        foreach (var p in MetocService.TimedWeather(false))
        {
            if (handed.ContainsKey(p.Key)) continue;
            var c = p.Value;
            c.AtSeconds += offset;
            if (field.Spec.Backdrop != null)
            {
                // The data set is the weather: the trigger's own stays off.
                Hand(p.Key);
                Api.Log("mission weather: timed trigger " + (c.Name ?? "(unnamed)") + " enabled after the start: its weather stays off under the data set");
                continue;
            }
            bool front = field.AddFront(c);
            Hand(p.Key);
            Api.Log("mission weather: timed trigger " + (c.Name ?? "(unnamed)") + " enabled after the start: " + (front ? "a front crossing the centre at " + N(c.AtSeconds / 60, "0") + " min" : "it sets clouds only (the whole sky, as the game does)"));
        }
    }

    // ---- the day's weather (off the main thread) -------------------------------

    internal static Task<MissionWeatherRegime> DayRegime(double lat, double lon, DateTime start, int seed)
    {
        if (!WorldClimate.Ready || string.IsNullOrEmpty(pack)) return null;
        string file = Path.Combine(pack, "dynamic_campaigns", "sest-world-regions-2028", ClimateSidecar.FileName);
        if (!File.Exists(file)) return null;
        var dcm = DcmAttach.Find("DynamicCampaignMod.Game.Session.CampaignSession");
        if (dcm == null) return null;
        return System.Threading.Tasks.Task.Run(() =>
        {
            var spec = ClimateSidecar.Parse(File.ReadAllText(file), out string error) ?? throw new InvalidDataException(ClimateSidecar.FileName + ": " + error);
            object theatre = WorldClimate.Build(spec, lon, out _);
            var modelType = dcm.GetType("DynamicCampaignMod.Core.Sim.WeatherModel", true);
            var boundsType = dcm.GetType("DynamicCampaignMod.Core.Data.GeoBounds", true);
            var pointType = dcm.GetType("DynamicCampaignMod.Core.Geo.GeoPoint", true);
            var bounds = Activator.CreateInstance(boundsType);
            boundsType.GetField("latMin").SetValue(bounds, Math.Max(-89, lat - 20));
            boundsType.GetField("latMax").SetValue(bounds, Math.Min(89, lat + 20));
            boundsType.GetField("lonMin").SetValue(bounds, lon - 30);
            boundsType.GetField("lonMax").SetValue(bounds, lon + 30);
            var ctor = modelType.GetConstructor(new[] { theatre.GetType(), typeof(int), boundsType }) ?? throw new MissingMethodException("WeatherModel(WeatherTheatre, int, GeoBounds)");
            object model = ctor.Invoke(new[] { theatre, (object)seed, bounds });
            var at = modelType.GetMethod("At", new[] { pointType, typeof(DateTime) }) ?? throw new MissingMethodException("WeatherModel.At(GeoPoint, DateTime)");
            var point = pointType.GetConstructor(new[] { typeof(double), typeof(double) }) ?? throw new MissingMethodException("GeoPoint(double, double)");
            var sampleType = at.ReturnType;
            FieldInfo F(string name) => sampleType.GetField(name) ?? throw new MissingFieldException("WeatherSample." + name);
            var rainChance = F("RainChance"); var fogChance = F("FogChance"); var thunder = F("Thunderstorm");
            double rain = 0, fog = 0; int storms = 0, n = 0;
            for (int h = 0; h <= 3; h++)
                for (double dLat = -2; dLat <= 2.001; dLat += 0.5)
                    for (double dLon = -2; dLon <= 2.001; dLon += 0.5)
                    {
                        object s = at.Invoke(model, new[] { point.Invoke(new object[] { lat + dLat, lon + dLon }), (object)DateTime.SpecifyKind(start.AddHours(h), DateTimeKind.Utc) });
                        rain += (double)rainChance.GetValue(s); fog += (double)fogChance.GetValue(s);
                        if ((bool)thunder.GetValue(s)) storms++;
                        n++;
                    }
            MissionStorm.Found near = null;
            if (StormsWanted)
            {
                // Without it the day has its showers and fog as before.
                try { WorldWeatherSource.Bind(dcm); near = WorldWeatherSource.SeasonStorm(model, lat, lon, start); }
                catch (Exception ex) { Api.LogFailure("mission weather: the day's storms do not read; no storm crosses this mission", ex); }
            }
            return new MissionWeatherRegime { Rain = rain / n, Fog = fog / n, Thunder = (double)storms / n, Storm = near, Source = "Dynamic Campaign Mod weather with MNO's world climate" };
        });
    }

    // The world's weather at one hour, on EditorWorldWeather's lattice, from
    // the same model and climate (EditorWeatherMap.cs draws it on the mission
    // editor's globe). Null when Dynamic Campaign Mod or the climate is not there.
    internal static Task<EditorWorldWeather> WorldWeather(DateTime utc, int seed) => World((dcm, theatre) => SampleWorld(dcm, theatre, utc, seed));

    // The same hour as a satellite and a rain radar would show it (EditorSatellite.cs), with the date's sea ice when asked for.
    internal static Task<EditorSatellite> WorldPicture(DateTime utc, int seed, bool ice) => World((dcm, theatre) =>
    {
        WorldWeatherSource.Bind(dcm);
        return EditorSatellite.Make(WorldWeatherSource.Sample(WorldWeatherSource.WorldModel(theatre, seed), EditorSatellite.South, EditorSatellite.North, EditorSatellite.West, EditorSatellite.East, EditorSatellite.LatticeDeg, utc), ice);
    });

    private static Task<T> World<T>(Func<Assembly, object, T> work) where T : class
    {
        if (!WorldClimate.Ready || string.IsNullOrEmpty(pack)) return null;
        string file = Path.Combine(pack, "dynamic_campaigns", "sest-world-regions-2028", ClimateSidecar.FileName);
        var dcm = File.Exists(file) ? DcmAttach.Find("DynamicCampaignMod.Game.Session.CampaignSession") : null;
        if (dcm == null) return null;
        return System.Threading.Tasks.Task.Run(() =>
        {
            var spec = ClimateSidecar.Parse(File.ReadAllText(file), out string error) ?? throw new InvalidDataException(ClimateSidecar.FileName + ": " + error);
            return work(dcm, WorldClimate.Build(spec, 0, out _));
        });
    }

    internal static EditorWorldWeather SampleWorld(Assembly dcm, object theatre, DateTime utc, int seed)
    {
        var modelType = dcm.GetType("DynamicCampaignMod.Core.Sim.WeatherModel", true);
        var boundsType = dcm.GetType("DynamicCampaignMod.Core.Data.GeoBounds", true);
        var pointType = dcm.GetType("DynamicCampaignMod.Core.Geo.GeoPoint", true);
        var bounds = Activator.CreateInstance(boundsType);
        boundsType.GetField("latMin").SetValue(bounds, -85.0);
        boundsType.GetField("latMax").SetValue(bounds, 85.0);
        boundsType.GetField("lonMin").SetValue(bounds, -180.0);
        boundsType.GetField("lonMax").SetValue(bounds, 180.0);
        var ctor = modelType.GetConstructor(new[] { theatre.GetType(), typeof(int), boundsType }) ?? throw new MissingMethodException("WeatherModel(WeatherTheatre, int, GeoBounds)");
        object model = ctor.Invoke(new[] { theatre, (object)seed, bounds });
        var at = modelType.GetMethod("At", new[] { pointType, typeof(DateTime) }) ?? throw new MissingMethodException("WeatherModel.At(GeoPoint, DateTime)");
        var point = pointType.GetConstructor(new[] { typeof(double), typeof(double) }) ?? throw new MissingMethodException("GeoPoint(double, double)");
        FieldInfo F(string name) => at.ReturnType.GetField(name) ?? throw new MissingFieldException("WeatherSample." + name);
        FieldInfo rain = F("Rain"), snow = F("Snow"), storm = F("Thunderstorm"), fog = F("Fog"), wind = F("WindKnots"), from = F("WindFromDeg"), sea = F("SeaState");
        object when = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return new EditorWorldWeather((lat, lon) =>
        {
            object s = at.Invoke(model, new[] { point.Invoke(new object[] { lat, lon }), when });
            return new WorldPoint
            {
                Rain = (bool)rain.GetValue(s), Snow = (bool)snow.GetValue(s), Thunder = (bool)storm.GetValue(s), Fog = (bool)fog.GetValue(s),
                WindKn = (double)wind.GetValue(s), WindFromDeg = (double)from.GetValue(s), SeaState = (int)sea.GetValue(s),
            };
        });
    }

    // The day's weather arrived: the same field, now with its cells.
    private static void AdoptRegime(double ft)
    {
        var r = regime;
        if (r == null || !r.IsCompleted) return;
        regime = null;
        if (r.IsFaulted || r.IsCanceled)
        {
            Api.LogFailure("mission weather: the day's weather from Dynamic Campaign Mod's model failed; fronts only", (Exception)r.Exception?.InnerException ?? new TaskCanceledException());
            return;
        }
        var spec = field.Spec;
        spec.Regime = r.Result;
        if (stormWanted && spec.TakesStorm && !field.Fronts.Any() && MissionStorm.Draw(r.Result.Storm, spec.Seed) is MissionStorm storm)
        {
            spec.Storms.Add(storm);
            Api.Log("mission weather: " + storm.Title() + " crosses the map in this play (Dynamic Campaign Mod's model has it " + N(r.Result.Storm.DistanceNm, "0") + " nm off" +
                    (r.Result.Storm.DaysOff == 0 ? " that day" : ", " + N(Math.Abs(r.Result.Storm.DaysOff), "0") + " day(s) " + (r.Result.Storm.DaysOff > 0 ? "later" : "earlier")) + ")");
        }
        stormWanted = false;
        var rebuilt = new MissionWeatherField(spec);
        foreach (var f in field.Fronts)
            if (!rebuilt.Fronts.Any(x => ReferenceEquals(x.Change, f.Change))) rebuilt.AddFront(f.Change);
        foreach (var i in field.Instants)
            if (!rebuilt.Instants.Contains(i)) rebuilt.AddInstant(i);
        rebuilt.Prepare(ft + 3600);
        field = rebuilt;
        zones.Field = rebuilt;
        Api.Log("mission weather: the day's weather around the map centre: rain " + N(r.Result.Rain * 100, "0") + " %, thunder " + N(r.Result.Thunder * 100, "0") + " %, fog " + N(r.Result.Fog * 100, "0") + " % (" + r.Result.Source + "); " + rebuilt.Summary());
    }

    // ---- end -------------------------------------------------------------------

    private static void End(string why)
    {
        ZoneSensors.Provider = null;
        regime = null;
        if (handed.Count > 0) GiveBack();
        handed.Clear();
        var c = controller;
        var f = field;
        var w = weather;
        controller = null; field = null; weather = null; zones = null; centreTile = null;
        if (c == null || f == null || w == null) return;
        bool live = Singleton<Environment>.InstanceExists() && ReferenceEquals(Singleton<Environment>.Instance, w.Env) &&
                    Singleton<CloudsManager>.InstanceExists() && ReferenceEquals(Singleton<CloudsManager>.Instance, w.Clouds);
        if (!live) { Api.Log("mission weather: closed (" + why + "); its scene is gone"); return; }
        var own = f.At(0, 0, FieldTime(), f.Spec.Baseline, false, out _);
        own.Clouds = null;
        c.Baseline = own;
        var put = c.Restore();
        if (stormClouds != null && MetocService.SetClouds(ownClouds)) put.Add(ViewChannel.Clouds);
        stormClouds = null;
        Api.Log("mission weather: closed (" + why + "): the mission's own weather back (" + own + ")" + (put.Count == 0 ? "" : ", " + string.Join(", ", put) + " put back"));
    }

    // ---- saves -----------------------------------------------------------------

    // Prefix and finalizer on SaveLoadManager.WriteMissionToFile: the file
    // gets the weather the game would hold without zones; the screen keeps the view's.
    internal static void BeforeSave(ref bool __state)
    {
        __state = false;
        try
        {
            if (controller == null || field == null || !Singleton<Environment>.InstanceExists() || !ReferenceEquals(Singleton<Environment>.Instance, weather.Env)) return;
            controller.Reconcile();
            var own = field.At(0, 0, FieldTime(), field.Spec.Baseline, false, out _);
            own.Clouds = null;
            __state = true;
            weather.WriteFields(own);
            if (stormClouds != null) weather.Env.setCloudsCoverage(ownClouds);
        }
        catch (Exception ex) { Api.LogFailure("mission weather: save", ex); }
    }

    internal static Exception AfterSave(bool __state, Exception __exception)
    {
        if (__state)
        {
            try
            {
                weather?.WriteFields(controller.Applied);
                if (stormClouds != null) weather?.Env.setCloudsCoverage(stormClouds);
            }
            catch (Exception ex) { Api.LogFailure("mission weather: view weather after the save", ex); }
        }
        return __exception;
    }

    // Prefix and postfix on SaveLoadManager.WriteTriggers(IniHandler): the
    // triggers' own weather switches go into the file; a saved game gets the section.
    internal static void BeforeTriggers()
    {
        try { if (handed.Count > 0) GiveBack(); }
        catch (Exception ex) { Api.LogFailure("mission weather: triggers' weather for the save", ex); }
    }

    internal static void AfterTriggers(IniHandler ini)
    {
        try
        {
            if (handed.Count > 0) TakeAgain();
            if (field == null || ini == null) return;
            if (!Equals(saveTypeField.GetValue(null), SaveLoadManager.SaveType.InGame)) return;
            double ft = FieldTime();
            foreach (var kv in MissionWeatherSave.Write(field, ft)) ini.writeValue(MissionWeatherSave.Section, kv.Key, kv.Value);
            Api.Log("mission weather: save: " + MissionWeatherSave.Section + " written (seed " + field.Spec.Seed.ToString(CultureInfo.InvariantCulture) + ", " + N(ft / 60, "0") + " min on its timeline)");
        }
        catch (Exception ex) { Api.LogFailure("mission weather: save section", ex); }
    }

    // ---- story events ------------------------------------------------------------

    // Postfix on Trigger.TryActionTrigger: a trigger that is not handed over
    // and set weather changed the whole map, as the game does; the field takes
    // it as a whole-map change from now.
    internal static void AfterTrigger(Trigger __instance, bool __result)
    {
        try
        {
            if (!__result || __instance == null || field == null || handed.ContainsKey(__instance)) return;
            var c = MetocService.WeatherOf(__instance);
            if (!c.Any) return;
            c.AtSeconds = FieldTime();
            if (field.AddInstant(c))
                Api.Log("mission weather: trigger " + (c.Name ?? "(unnamed)") + " set weather over the whole map (" + MissionWeatherSave.Sets(c) + "), as the mission's author wrote it");
        }
        catch (Exception ex) { Stop("mission weather stopped; " + Off, ex); }
    }

    // ---- the map layer (MissionWeatherMap.cs; main thread) --------------------------

    // The field as it stands; false when none runs.
    internal static bool MapState(out MissionWeatherField f, out double t, out ViewWeather baseline)
    {
        f = field; t = FieldTime(); baseline = zones?.Baseline ?? default;
        return f != null && zones != null && centreTile != null && t >= 0;
    }

    // A field point (nm east and north of the map centre) as geo, through the
    // game's own conversion (equirectangular or Lambert, as the battle runs).
    internal static bool FieldToGeo(double eastNm, double northNm, out double lat, out double lon)
    {
        lat = lon = double.NaN;
        var c = centreTile;
        if (c == null) return false;
        var tile = Globals._currentCenterTile;
        MissionWeatherFrame.Local(eastNm, northNm, tile.x, tile.y, c[0], c[1], out double x, out double z);
        var g = Utils.worldPositionFromUnityToLongLat(new Vector3((float)x, 0f, (float)z), tile);
        lat = g._latitude; lon = g._longitude;
        return !double.IsNaN(lat) && !double.IsNaN(lon);
    }

    internal static bool GeoToField(double lat, double lon, out double eastNm, out double northNm)
    {
        eastNm = northNm = 0;
        if (centreTile == null) return false;
        var tile = Globals._currentCenterTile;
        var local = (Vector2)longLatToLocal.Invoke(null, new object[] { new GeoPosition { _latitude = lat, _longitude = lon }, tile });
        return ToField(new Vector3(local.x, 0f, local.y), out eastNm, out northNm, out _);
    }

    // ---- METOC ---------------------------------------------------------------------

    // A data set playing in the mission: its weather at the view at each lead
    // (hours), up to the end of its data; false when none plays.
    internal static bool GridForecast(out Func<double, (bool, MetocState)> sampler, out string source, out string where)
    {
        sampler = null; source = null; where = null;
        var f = field;
        if (f == null || f.Spec.Backdrop == null || zones == null) return false;
        if (!ViewField(out double e, out double n, out where)) return false;
        var backdrop = f.Spec.Backdrop;
        double ft = FieldTime();
        source = backdrop.Grid.SourceLine;
        sampler = lead => lead > 0 && backdrop.HoursLeft(ft) < lead ? (false, default(MetocState)) : (true, backdrop.At(e, n, ft + lead * 3600).ToMetoc());
        return true;
    }

    // Where the player looks, in the field's frame.
    private static bool ViewField(out double e, out double n, out string where)
    {
        e = n = 0; where = null;
        if (!Singleton<RenderPosition>.InstanceExists()) return false;
        var rp = Singleton<RenderPosition>.Instance;
        var unit = rp.getSelectedObject();
        Vector3 pos;
        if (rp.IsCameraAttachedToTarget && unit != null)
        {
            pos = unit.transform.position;
            string name = null;
            try { name = unit.getUIDAndName(); } catch { }
            where = string.IsNullOrEmpty(name) ? "the unit in view" : name;
        }
        else { pos = rp.getUnityPosition(); where = "the camera's position"; }
        return ToField(pos, out e, out n, out _);
    }

    // The fronts as they will reach the view, for METOC's forecast; false when
    // no field runs. arrivals are on the mission clock (elapsed seconds).
    internal static bool Forecast(out List<ScriptedWeather> arrivals, out ViewWeather fronts, out string outlook, out string where)
    {
        arrivals = null; fronts = default; outlook = null; where = null;
        if (field == null || zones == null || field.Spec.Backdrop != null || !Singleton<RenderPosition>.InstanceExists()) return false;
        var rp = Singleton<RenderPosition>.Instance;
        var unit = rp.getSelectedObject();
        Vector3 pos;
        if (rp.IsCameraAttachedToTarget && unit != null)
        {
            pos = unit.transform.position;
            string name = null;
            try { name = unit.getUIDAndName(); } catch { }
            where = string.IsNullOrEmpty(name) ? "the unit in view" : name;
        }
        else { pos = rp.getUnityPosition(); where = "the camera's position"; }
        if (!ToField(pos, out double e, out double n, out _)) return false;
        double ft = FieldTime();
        arrivals = field.ArrivalsAt(e, n);
        foreach (var a in arrivals) a.AtSeconds -= offset;
        fronts = field.At(e, n, ft, zones.Baseline, false, out _);
        outlook = field.Outlook();
        if (field.Storms.Count > 0)
        {
            foreach (var a in field.StormArrivals(e, n, ft)) { a.AtSeconds -= offset; arrivals.Add(a); }
            fronts.SeaState = field.StormAt(e, n, ft) is var here && here.Inside ? MissionWeatherField.ViewSea(fronts.SeaState, here.SeaState) : fronts.SeaState;
            if (here.Inside && here.WindKn > MetocState.GameKnots[Math.Max(0, Math.Min(12, field.Spec.Baseline.SeaState))]) fronts.Wind = here.Wind;
            outlook = (field.StormOutlook(e, n, ft) + " " + outlook).Trim();
        }
        return true;
    }
}
