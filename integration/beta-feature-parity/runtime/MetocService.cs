using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// MNO METOC in a battle (Metoc.cs has the rules; this file binds the game).
//
// Every 2 s real time (a GameMain.Update postfix, main thread) while a mission
// is loaded it builds one forecast for the battle area from the first source
// that has one:
//   1. a Dynamic Campaign Mod battle whose local weather is running
//      (LocalWeatherView): DCM's model at the battle centre, +0 to +24 h;
//   2. a cached real-world file (MetocLive.cs) whose area covers the
//      mission's map centre, when [Runtime] LiveWeather=1 (default);
//   3. the mission's own time triggers that set weather (Trigger.Conditions
//      of type Time, or the legacy Trigger._type Time, with _conditionTime);
//   4. persistence.
// A forecast that differs in substance from the last one issued (Metoc.Significant)
// becomes an entry in the game's Intel screen (EventLog.InsertIntelligence,
// as a mission's Intel action makes one), once the clock has run 5 s, and at
// most one per 10 real seconds; the same text goes to the log and to Tacview.
// A mission timetable's changes are given as forecast windows on the clock
// (Metoc.Window), and each gets a "within 15 min" warning 8 to 14 minutes
// before it (Metoc.DueWarning), unless the forecast that gave it was issued
// inside that time already.
// Weather changes go to Tacview as bookmarks (TacviewBridge.cs).
//
// Live weather in the mission: with a cached file for the area and
// LiveWeather=1, a mission without timed weather of its own gets the file's
// weather at the start and at each following hour, through the setters a
// trigger's Set Weather uses. A mission that sets weather on time triggers
// keeps its own (the file then only feeds the forecast), and so does every
// DCM battle (its local weather already follows DCM's model).
// LiveWeather=force applies it there too; LiveWeather=0 ignores the files.
//
// Weather data sets: with a gridded file for the area (WeatherGrids.cs,
// [Runtime] WeatherGrids=1, default) and moving mission weather running, the
// same missions get the data set instead: the weather where the player looks
// and where each sensor looks, changing through the hours (MissionWeather.cs
// plays it; the forecast here is the data set's at the view). A data set
// wins over a single-point live file; WeatherGrids=0 ignores the files.
//
// Other mods read the same forecast through MnoMetoc (public, below).
// Never throws into the game: any fault stops METOC for the session with one
// log line and leaves the game's weather as it is.
internal static class MetocService
{
    private const string HarmonyId = "io.github.sest-hobby.metoc";
    private static bool installed, stopped, liveEnabled, liveForce;
    private static string intelMode = "1";
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // Sea Power 0.9.3-261216.
    private static Type envType, cloudsType, windType;
    private static MethodInfo envExists, envInstance, cloudsExists, cloudsInstance, sceneExists, sceneInstance, missionExists, missionInstance, logExists, logInstance, skyExists, skyInstance;
    private static MethodInfo getSea, getRain, getSnow, getThunder, getFog, getCloudsCover, getDate, getWind, loadingDone, missionIni, readValue, elapsed, insertIntel;
    private static MethodInfo setSea, setRain, setSnow, setThunder, setFog, changeClouds, setWind, skyUpdate;
    private static ConstructorInfo intelCtor;
    private static FieldInfo triggers, tType, tTime, tCompleted, tSea, tWind, tRain, tThunder, tSnow, tFog, tClouds, cType, cTime;
    private static PropertyInfo tDisabled, tConditions, tName;
    private static object timeType;

    // One mission.
    private static object mission;          // the loaded MissionIni (identity marks a new mission)
    private static double lat = double.NaN, lon = double.NaN;
    private static string place;
    private static DateTime start;
    private static LiveWeatherFile live;
    private static int liveAnchor = -1, liveIndex = -1;
    private static bool liveExact, liveApplies, scripted;
    private static MetocForecast issued;
    private static MetocState? marked;
    private static double nextTick, nextIntel;
    private static DateTime? lastBrief;
    private static bool briefHeld;
    private static List<LiveWeatherFile> files;
    private static readonly HashSet<string> reported = new HashSet<string>();
    // This mission's timetable changes whose warning has gone out (ScriptedWeather.Key).
    private static readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);
    private static string folder, gridFolder;
    private static bool gridsEnabled;
    private static WeatherGrid grid;        // the data set that plays in this mission (null: none)

    internal static MetocForecast Last => issued;

    // The forecast issued for this loaded mission (null for another one or none yet).
    internal static MetocForecast LastFor(object missionIni) => missionIni != null && ReferenceEquals(missionIni, mission) ? issued : null;

    // The weather the game holds now, when a mission is loaded.
    internal static bool Present(out MetocState state)
    {
        state = default;
        if (!installed || stopped || !Exists(envExists) || !Exists(cloudsExists)) return false;
        state = Read(envInstance.Invoke(null, null), cloudsInstance.Invoke(null, null));
        return true;
    }

    // Which forecasts go to the Intel screen: "1" (default) compact bulletins
    // with a source (DCM model, mission timetable, live data); "all" also the
    // persistence one a mission without any source gets at its start; "0" none.
    internal static bool ToIntel(string mode, MetocKind kind) => mode == "all" || (mode == "1" && kind != MetocKind.Persistence);

    private static void Member(string name, bool ok)
    {
        if (!ok) throw new MissingMemberException("METOC needs " + name);
    }

    private static MethodInfo M(Type t, string name, Type returns, bool isStatic, params Type[] args)
    {
        var m = t.GetMethod(name, Api.All, null, args, null);
        Member(t.Name + "." + name, m != null && (returns == null || m.ReturnType == returns) && m.IsStatic == isStatic);
        return m;
    }

    private static FieldInfo F(Type t, string name, Type expected = null)
    {
        var f = t.GetField(name, Api.All);
        Member(t.Name + "." + name, f != null && (expected == null || f.FieldType == expected));
        return f;
    }

    private static void Singleton(Assembly game, Type t, out MethodInfo exists, out MethodInfo instance)
    {
        var s = Api.Type(game, "SeaPower.Singleton`1").MakeGenericType(t);
        exists = M(s, "InstanceExists", typeof(bool), true, typeof(bool));
        instance = M(s, "get_Instance", t, true);
    }

    // Every member bound (by Start, or by MissionWeather when Metoc=0).
    private static bool installedOrBound;

    internal static bool Bind(Assembly game)
    {
        if (installedOrBound) return true;
        Type T(string n) => Api.Type(game, n);
        envType = T("SeaPower.Environment");
        cloudsType = T("SeaPower.CloudsManager");
        windType = T("SeaPower.CloudsManager+WindDirection");
        Member("CloudsManager.WindDirection N..NW", windType.IsEnum && Metoc.Points.Select((n, i) => Enum.IsDefined(windType, n) && Convert.ToInt32(Enum.Parse(windType, n)) == i).All(x => x));
        var scene = T("SeaPower.SceneCreator");
        var missionManager = T("SeaPower.MissionManager");
        var eventLog = T("SeaPower.EventLog");
        var sky = T("SeaPower.DynamicSky");
        Singleton(game, envType, out envExists, out envInstance);
        Singleton(game, cloudsType, out cloudsExists, out cloudsInstance);
        Singleton(game, scene, out sceneExists, out sceneInstance);
        Singleton(game, missionManager, out missionExists, out missionInstance);
        Singleton(game, eventLog, out logExists, out logInstance);
        Singleton(game, sky, out skyExists, out skyInstance);
        getSea = M(envType, "get_SeaState", typeof(int), false);
        getRain = M(envType, "get_IsRaining", typeof(bool), false);
        getSnow = M(envType, "get_IsSnowing", typeof(bool), false);
        getThunder = M(envType, "get_IsLightning", typeof(bool), false);
        getFog = M(envType, "get_IsFog", typeof(bool), false);
        getCloudsCover = M(envType, "get_CloudsCoverage", typeof(string), false);
        getDate = M(envType, "get_DateTime", typeof(DateTime), false);
        setSea = M(envType, "setSeaState", typeof(void), false, typeof(int));
        setRain = M(envType, "set_IsRaining", typeof(void), false, typeof(bool));
        setSnow = M(envType, "set_IsSnowing", typeof(void), false, typeof(bool));
        setThunder = M(envType, "set_IsLightning", typeof(void), false, typeof(bool));
        setFog = M(envType, "set_IsFog", typeof(void), false, typeof(bool));
        changeClouds = M(envType, "changeCloudsCoverage", typeof(void), false, typeof(string));
        getWind = M(cloudsType, "get_CurrentWindDirection", windType, false);
        setWind = M(cloudsType, "set_CurrentWindDirection", typeof(void), false, windType);
        skyUpdate = M(sky, "ForceUpdate", typeof(void), false);
        loadingDone = M(scene, "get_IsLoadingDone", typeof(bool), false);
        var ini = T("SeaPower.IniHandler");
        missionIni = M(scene, "get_MissionIni", ini, false);
        readValue = M(ini, "readValue", typeof(string), false, typeof(string), typeof(string), typeof(string), typeof(bool));
        elapsed = M(T("SeaPower.GameTime"), "get_missionElapsedTime", typeof(double), true);
        var intel = T("SeapowerUI.ViewModels.Intelligence");
        intelCtor = intel.GetConstructor(Api.All, null, new[] { typeof(DateTime), typeof(string) }, null);
        Member("Intelligence(DateTime, string)", intelCtor != null);
        insertIntel = M(eventLog, "InsertIntelligence", typeof(void), false, intel);
        var trigger = T("SeaPower.Trigger");
        var triggerType = T("SeaPower.Trigger+TriggerType");
        timeType = Enum.Parse(triggerType, "Time");
        triggers = F(missionManager, "_triggers", typeof(List<>).MakeGenericType(trigger));
        tType = F(trigger, "_type", triggerType);
        tTime = F(trigger, "_conditionTime", typeof(float));
        tCompleted = F(trigger, "_completed", typeof(bool));
        tDisabled = trigger.GetProperty("Disabled", Api.All);
        Member("Trigger.Disabled", tDisabled != null && tDisabled.PropertyType == typeof(bool));
        tName = trigger.GetProperty("Name", Api.All);
        tConditions = trigger.GetProperty("Conditions", Api.All);
        Member("Trigger.Conditions", tConditions != null && typeof(IEnumerable).IsAssignableFrom(tConditions.PropertyType));
        var condition = T("SeaPower.Condition");
        cType = F(condition, "_type", triggerType);
        cTime = F(condition, "_conditionTime", typeof(double));
        FieldInfo Tuple(string name, Type value) => F(trigger, name, typeof(ValueTuple<,>).MakeGenericType(typeof(bool), value));
        tSea = Tuple("_setSeaState", typeof(int));
        tWind = Tuple("_setWindDirection", windType);
        tRain = Tuple("_setRain", typeof(bool));
        tThunder = Tuple("_setThunderstorm", typeof(bool));
        tSnow = Tuple("_setSnow", typeof(bool));
        tFog = Tuple("_setFog", typeof(bool));
        tClouds = Tuple("_setClouds", typeof(string));
        installedOrBound = true;
        return true;
    }

    internal static void Start(Assembly game, string liveOption, string intel, string pack, string gridOption = "1")
    {
        if (installed || stopped) return;
        try
        {
            Bind(game);
            liveEnabled = liveOption != "0";
            liveForce = liveOption == "force";
            intelMode = intel == "0" || intel == "all" ? intel : "1";
            string sest = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST");
            folder = Path.Combine(sest, MetocLive.FolderName);
            gridFolder = Path.Combine(sest, WeatherGrids.FolderName);
            gridsEnabled = gridOption != "0";
            Api.Postfix(M(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void), false), typeof(MetocService), nameof(Tick), HarmonyId);
            installed = true;
            Api.Log("METOC installed: forecasts in the Intel screen " + (intelMode == "0" ? "off (MetocIntel=0; log, Tacview and MnoMetoc only)" : intelMode == "all" ? "(all, persistence too)" : "(brief, at most hourly plus hazard warnings)") +
                    "; live weather " + (liveEnabled ? (liveForce ? "forced in every mission" : "from " + folder + " in missions without timed weather") : "off (LiveWeather=0)") +
                    "; weather data sets " + (gridsEnabled ? "from " + gridFolder : "off (WeatherGrids=0)"));
        }
        catch (Exception e) { Stop("METOC not installed; the game's weather and Intel screen are unchanged", e); }
    }

    private static void Stop(string label, Exception e)
    {
        bool first = !stopped;
        stopped = true;
        if (first) Api.LogFailure(label, e);
    }

    private static bool Exists(MethodInfo exists) => (bool)exists.Invoke(null, new object[] { false });

    // A Dynamic Campaign Mod battle is running (false when DCM is not bound).
    private static bool DcmBattle()
    {
        try { return WorldStorms.BattleEngagement() != null; }
        catch { return false; }
    }

    // Postfix on GameMain.Update.
    internal static void Tick()
    {
        if (!installed || stopped) return;
        double now = Now;
        if (now < nextTick) return;
        nextTick = now + 2;
        try { Step(now); }
        catch (Exception e) { Stop("METOC stopped for this session; the game's weather is unchanged", e); }
    }

    private static void Step(double now)
    {
        if (!Exists(sceneExists) || !Exists(envExists) || !Exists(cloudsExists)) { mission = null; return; }
        object scene = sceneInstance.Invoke(null, null);
        if (!(bool)loadingDone.Invoke(scene, null)) return;
        object ini = missionIni.Invoke(scene, null);
        if (ini == null) { mission = null; return; }
        object env = envInstance.Invoke(null, null), clouds = cloudsInstance.Invoke(null, null);
        DateTime clock = (DateTime)getDate.Invoke(env, null);
        double t = (double)elapsed.Invoke(null, null);
        if (!ReferenceEquals(ini, mission)) Begin(ini, clock, t);

        var present = Read(env, clouds);
        // The timetable is read only when a forecast or a warning needs it
        // (not in a DCM battle or under live weather).
        List<ScriptedWeather> script = null;
        List<ScriptedWeather> Script() => script ??= Scripted().ToList();
        var forecast = Build(present, clock, t, Script);
        if (forecast == null) return;
        forecast.Lat = lat; forecast.Lon = lon;

        // Live weather into the mission, hour by hour.
        if (liveApplies && forecast.Kind == MetocKind.LiveCached && MetocLive.At(live, liveAnchor, start, clock, out var hour, out int index) && index != liveIndex)
        {
            liveIndex = index;
            Apply(env, clouds, present, hour);
            present = Read(env, clouds);
            forecast.Steps[0] = new MetocStep { LeadHours = 0, State = Merge(hour, present) };
            Api.Log("METOC live weather: hour " + (index - liveAnchor) + " of " + Path.GetFileName(live.Path) + " applied: " + Metoc.Describe(hour));
        }

        // Tacview: a bookmark whenever the weather in play changes.
        if (marked == null || !marked.Value.Equals(present))
        {
            if (marked != null) TacviewBridge.Bookmark(Metoc.BookmarkText(Merge(forecast.Now, present)));
            marked = present;
        }

        if (t < 5 || now < nextIntel) return;

        // A timetable change drawing near: its warning, once a forecast has gone out.
        // (Moving mission weather: the fronts as they reach the view, from the
        // weather the fronts give there, not a passing shower's.)
        bool model = forecast.Kind == MetocKind.MissionModel;
        if (issued != null && Metoc.Timetabled(forecast.Kind))
        {
            var due = Metoc.DueWarning(model ? modelFronts : present, t, model ? modelChanges : Script(), warned, out var before, out var after);
            if (due != null)
            {
                warned.Add(due.Key);
                nextIntel = now + 10;
                string warning = Metoc.WarningText(clock, before, after, place, forecast.Kind);
                Api.Log("METOC warning (" + (due.Name ?? "timed trigger") + " in " + Metoc.Minutes((due.AtSeconds - t) / 60) + "): " + warning);
                if (intelMode == "all" || Metoc.NewHazard(before, after))
                    Intel(clock, warning, forecast.Kind);
                TacviewBridge.Message(warning);
                return;
            }
        }

        bool significant = Metoc.Significant(issued, forecast);
        if (significant)
        {
            issued = forecast;
            nextIntel = now + 10;
            if (intelMode != "1" && Metoc.Timetabled(forecast.Kind)) Metoc.MarkCovered(t, model ? modelChanges : Script(), warned);
            string text = Metoc.IntelText(forecast, place);
            Api.Log("METOC " + Metoc.KindId(forecast.Kind) + ": " + text);
            if (intelMode == "all") Intel(clock, text, forecast.Kind);
            TacviewBridge.Message(text);
            MnoMetoc.Publish(forecast);
        }
        // MetocIntel=1: at most one brief bulletin per game hour. A significant
        // forecast inside the hour is held and the picture as it stands goes
        // out when the hour is up (Metoc.BriefNow), never dropped.
        if (intelMode == "1" && ToIntel(intelMode, forecast.Kind) &&
            Metoc.BriefNow(significant, ref briefHeld, lastBrief, clock, Exists(logExists)))
        {
            Intel(clock, Metoc.Brief(forecast, place), forecast.Kind);
            Metoc.MarkBriefCovered(forecast, warned);
            lastBrief = clock;
            nextIntel = now + 10;
        }
    }

    private static void Intel(DateTime clock, string text, MetocKind kind)
    {
        if (ToIntel(intelMode, kind) && Exists(logExists))
            insertIntel.Invoke(logInstance.Invoke(null, null), new[] { intelCtor.Invoke(new object[] { clock, text }) });
    }

    // The measured numbers of a source, on the weather the game holds.
    private static MetocState Merge(MetocState source, MetocState game)
    {
        var s = game;
        if (source.SeaState == game.SeaState) { s.WindKnots = source.WindKnots; s.WaveMetres = source.WaveMetres; s.GustKnots = source.GustKnots; }
        if (source.Fog == game.Fog) s.VisibilityKm = source.VisibilityKm;
        if (s.Clouds == null) s.Clouds = source.Clouds;
        return s;
    }

    private static string Text(object ini, string section, string key) =>
        readValue.Invoke(ini, new object[] { section, key, "", false }) as string ?? "";

    private static void Begin(object ini, DateTime clock, double t)
    {
        mission = ini;
        lastBrief = null; briefHeld = false;
        issued = null; marked = null; liveIndex = -1; nextIntel = 0;
        warned.Clear();
        MnoMetoc.Reset();
        start = clock.AddSeconds(-t);
        lat = double.TryParse(Text(ini, "Environment", "MapCenterLatitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) ? a : double.NaN;
        lon = double.TryParse(Text(ini, "Environment", "MapCenterLongitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var o) ? o : double.NaN;
        place = null;
        scripted = Scripted().Any();
        live = null; liveAnchor = -1; liveApplies = false;
        if (liveEnabled && !double.IsNaN(lat) && !double.IsNaN(lon))
        {
            // Read again for each mission, so a file fetched during the session counts.
            files = MetocLive.Load(folder, line => { if (reported.Add(line)) Api.Log("METOC live weather: " + line); });
            live = MetocLive.Choose(files, lat, lon);
            if (live != null)
            {
                liveAnchor = MetocLive.Anchor(live, start, out liveExact);
                if (liveAnchor < 0) live = null;
            }
        }
        bool dcm = DcmBattle();
        // A gridded data set for the area plays through MissionWeather, in
        // the missions a live file would play in, and in its place.
        // The author's switch (a map symbol labelled "WX historical" or "WX
        // single", PlacedWeatherRules.cs): historical plays a data set even
        // over the mission's own timed weather; single plays none.
        var wx = PlacedMode.None;
        if (MissionWeather.PlacedWeatherOn)
            try { wx = PlacedWeatherReader.Mode((s, k) => Text(ini, s, k)); } catch { }
        grid = null;
        if (gridsEnabled && !dcm && wx != PlacedMode.Single && (!scripted || liveForce || wx == PlacedMode.Historical) && !double.IsNaN(lat) && !double.IsNaN(lon) && MissionWeather.Active)
            grid = WeatherGrids.For(gridFolder, lat, lon, ReportGrid);
        liveApplies = live != null && !dcm && wx != PlacedMode.Single && (!scripted || liveForce) && grid == null;
        if (wx == PlacedMode.Historical && grid == null && !dcm)
            Api.Log("METOC: the mission asks for historical weather (WX historical) and no data set in " + (gridsEnabled ? gridFolder : "the weather-grids folder (WeatherGrids=0)") +
                    " covers it: the day's weather comes from the world climate for its region and date");
        if (grid != null) Api.Log("METOC weather data set: " + Path.GetFileName(grid.Path) + " covers the mission (" + grid.SourceLine + "; " + grid.Rows + " x " + grid.Cols + " points every " +
                                  grid.DLat.ToString("0.###", CultureInfo.InvariantCulture) + " x " + grid.DLon.ToString("0.###", CultureInfo.InvariantCulture) + " deg, " + grid.Steps + " steps of " +
                                  grid.StepMinutes.ToString("0", CultureInfo.InvariantCulture) + " min from " + grid.Start.ToString("yyyy-MM-dd HH:mm'Z'", CultureInfo.InvariantCulture) + "); it plays through the mission's moving weather");
        if (live != null) place = string.IsNullOrEmpty(live.Name) ? null : live.Name;
        if (grid != null) place = string.IsNullOrEmpty(grid.Name) ? null : grid.Name;
        Api.Log("METOC mission at " + (double.IsNaN(lat) ? "unknown centre" : lat.ToString("0.00", CultureInfo.InvariantCulture) + ", " + lon.ToString("0.00", CultureInfo.InvariantCulture)) +
                ": " + (scripted ? "timed weather in the mission" : "no timed weather in the mission") +
                (live == null ? (liveEnabled ? "; no cached live weather covers it" : "") :
                    "; live weather " + Path.GetFileName(live.Path) + " (" + live.SourceLine + ", " + (liveExact ? "exact hours" : "played from the start's time of day") + ")" +
                    (liveApplies ? ", applied to the mission" : dcm ? ", forecast only (Dynamic Campaign Mod battle)" : ", forecast only (the mission's own timed weather stays)")));
    }

    // The last moving-weather forecast's arrivals and front weather at the view.
    private static List<ScriptedWeather> modelChanges = new List<ScriptedWeather>();
    private static MetocState modelFronts;

    private static MetocForecast Build(MetocState present, DateTime clock, double t, Func<List<ScriptedWeather>> script)
    {
        if (LocalWeatherView.ForecastSampler(out var sampler, out double bLat, out double bLon, out string source))
        {
            lat = bLat; lon = bLon;
            var f = Metoc.FromSampler(MetocKind.DcmModel, "Dynamic Campaign Mod weather" + (source == null ? "" : " (" + source + ")"), clock, sampler);
            if (f.Steps.Count > 0) { f.Steps[0] = new MetocStep { LeadHours = 0, State = Merge(f.Steps[0].State, present) }; return f; }
        }
        // A weather data set playing in the mission: its own hours ahead, where the player looks.
        if (MissionWeather.GridForecast(out var gridSampler, out string gridSource, out string gridWhere))
        {
            var f = Metoc.FromSampler(MetocKind.DataSet, gridSource, clock, gridSampler);
            if (f.Steps.Count > 0)
            {
                f.Steps[0] = new MetocStep { LeadHours = 0, State = Merge(f.Steps[0].State, present) };
                return f;
            }
        }
        // The data set is chosen but the mission's moving weather has not begun it yet: no forecast from another source meanwhile.
        else if (grid != null && MissionWeather.WillPlay(mission)) return null;
        // Moving mission weather (MissionWeather.cs): its fronts where the player looks.
        if (MissionWeather.Forecast(out var arrivals, out var fronts, out string outlook, out string where))
        {
            modelChanges = arrivals;
            modelFronts = MetocState.Of(fronts);
            modelFronts.Clouds = present.Clouds;
            return Metoc.FromModel(present, modelFronts, clock, t, arrivals, outlook, where);
        }
        if (live != null)
        {
            var f = Metoc.FromSampler(MetocKind.LiveCached, live.SourceLine, clock, lead =>
                MetocLive.At(live, liveAnchor, start, clock.AddHours(lead), out var s, out _) ? (true, s) : (false, default));
            if (f.Steps.Count > 1)
            {
                if (!liveApplies) f.Steps[0] = new MetocStep { LeadHours = 0, State = present };
                return f;
            }
        }
        return Metoc.FromScript(present, clock, t, script());
    }

    private static MetocState Read(object env, object clouds) => new MetocState
    {
        SeaState = (int)getSea.Invoke(env, null), Wind = getWind.Invoke(clouds, null).ToString(),
        Rain = (bool)getRain.Invoke(env, null), Snow = (bool)getSnow.Invoke(env, null), Thunder = (bool)getThunder.Invoke(env, null), Fog = (bool)getFog.Invoke(env, null),
        Clouds = Canon(getCloudsCover.Invoke(env, null) as string),
        WindKnots = double.NaN, GustKnots = double.NaN, WaveMetres = double.NaN, VisibilityKm = double.NaN,
    };

    // Environment.CloudsCoverage holds the cover lower-cased; the canonical name.
    private static string Canon(string c)
    {
        int i = LocalWeatherPolicy.CloudIndex(c);
        return i >= 0 ? LocalWeatherPolicy.CloudCovers[i] : c;
    }

    // As a trigger's Set Weather does it (Trigger.TryActionTrigger,
    // 0.9.3-261216): sea state, clouds, wind, rain, lightning, snow, fog; the
    // sky is redrawn when the clouds or the wind changed.
    private static void Apply(object env, object clouds, MetocState was, MetocState to)
    {
        if (to.SeaState != was.SeaState) setSea.Invoke(env, new object[] { to.SeaState });
        bool sky = false;
        if (to.Clouds != null && LocalWeatherPolicy.CloudIndex(to.Clouds) >= 0 && !string.Equals(to.Clouds, was.Clouds, StringComparison.OrdinalIgnoreCase))
        {
            changeClouds.Invoke(env, new object[] { LocalWeatherPolicy.CloudCovers[LocalWeatherPolicy.CloudIndex(to.Clouds)] });
            sky = true;
        }
        if (!string.Equals(to.Wind, was.Wind, StringComparison.Ordinal))
        {
            setWind.Invoke(clouds, new[] { Enum.Parse(windType, to.Wind) });
            sky = true;
        }
        if (to.Rain != was.Rain) setRain.Invoke(env, new object[] { to.Rain });
        if (to.Thunder != was.Thunder) setThunder.Invoke(env, new object[] { to.Thunder });
        if (to.Snow != was.Snow) setSnow.Invoke(env, new object[] { to.Snow });
        if (to.Fog != was.Fog) setFog.Invoke(env, new object[] { to.Fog });
        if (sky && Exists(skyExists)) skyUpdate.Invoke(skyInstance.Invoke(null, null), null);
    }

    // The mission's pending timed weather: enabled, not completed triggers
    // whose only condition is a time (Condition list or the legacy type).
    // In a mission whose weather MissionWeather moves over the map, its
    // fronts at the view instead (the triggers' own weather is handed over).
    private static IEnumerable<ScriptedWeather> Scripted() => TimedWeather(false).Select(p => p.Value);

    // Every enabled time-only trigger with Set Weather, with what it sets;
    // fired ones too when asked (their time is still the original one until
    // a save rebases it). Empty when no mission is loaded.
    internal static IEnumerable<KeyValuePair<object, ScriptedWeather>> TimedWeather(bool completedToo)
    {
        if (!installedOrBound || !Exists(missionExists)) yield break;
        var list = triggers.GetValue(missionInstance.Invoke(null, null)) as IList;
        if (list == null) yield break;
        foreach (object tr in list)
        {
            if (tr == null || (bool)tDisabled.GetValue(tr) || (!completedToo && (bool)tCompleted.GetValue(tr))) continue;
            double at = double.NaN;
            var conditions = (tConditions.GetValue(tr) as IEnumerable)?.Cast<object>().ToList() ?? new List<object>();
            if (conditions.Count == 1 && Equals(cType.GetValue(conditions[0]), timeType)) at = (double)cTime.GetValue(conditions[0]);
            else if (conditions.Count == 0 && Equals(tType.GetValue(tr), timeType)) at = (float)tTime.GetValue(tr);
            if (double.IsNaN(at) || at < 0) continue;
            var w = WeatherOf(tr);
            w.AtSeconds = at;
            if (w.Any) yield return new KeyValuePair<object, ScriptedWeather>(tr, w);
        }
    }

    // What a trigger's Set Weather actions set (switched on), with its name;
    // AtSeconds 0. Needs Bind.
    internal static ScriptedWeather WeatherOf(object tr)
    {
        var w = new ScriptedWeather { Name = tName?.GetValue(tr) as string };
        (bool, T) Get<T>(FieldInfo f) { var v = f.GetValue(tr); return ((bool)v.GetType().GetField("Item1").GetValue(v), (T)v.GetType().GetField("Item2").GetValue(v)); }
        var sea = Get<int>(tSea); if (sea.Item1) w.SeaState = sea.Item2;
        var wind = Get<object>(tWind); if (wind.Item1) w.Wind = wind.Item2.ToString();
        var rain = Get<bool>(tRain); if (rain.Item1) w.Rain = rain.Item2;
        var thunder = Get<bool>(tThunder); if (thunder.Item1) w.Thunder = thunder.Item2;
        var snow = Get<bool>(tSnow); if (snow.Item1) w.Snow = snow.Item2;
        var fog = Get<bool>(tFog); if (fog.Item1) w.Fog = fog.Item2;
        var cl = Get<string>(tClouds); if (cl.Item1) w.Clouds = cl.Item2;
        return w;
    }

    // A trigger's Set Weather switches for sea state, wind, rain, thunder,
    // snow and fog (each tuple's Item1; Set Clouds is never touched), read
    // and written (MissionWeather hands a timed trigger's weather to its
    // fronts and gives it back for saves).
    private static FieldInfo[] WeatherTuples => new[] { tSea, tWind, tRain, tThunder, tSnow, tFog };
    internal static bool[] WeatherSwitches(object trigger) =>
        WeatherTuples.Select(f => { var v = f.GetValue(trigger); return (bool)v.GetType().GetField("Item1").GetValue(v); }).ToArray();
    internal static void SetWeatherSwitches(object trigger, bool[] on)
    {
        var tuples = WeatherTuples;
        for (int i = 0; i < tuples.Length && i < on.Length; i++)
        {
            object box = tuples[i].GetValue(trigger);
            box.GetType().GetField("Item1").SetValue(box, on[i]);
            tuples[i].SetValue(trigger, box);
        }
    }

    // The loaded mission's ini and clock, for MissionWeather (false when none).
    internal static bool Mission(out object ini, out DateTime clock, out double elapsedSeconds)
    {
        ini = null; clock = default; elapsedSeconds = 0;
        if (!installedOrBound || !Exists(sceneExists) || !Exists(envExists)) return false;
        object scene = sceneInstance.Invoke(null, null);
        if (!(bool)loadingDone.Invoke(scene, null)) return false;
        ini = missionIni.Invoke(scene, null);
        if (ini == null) return false;
        clock = (DateTime)getDate.Invoke(envInstance.Invoke(null, null), null);
        elapsedSeconds = (double)elapsed.Invoke(null, null);
        return true;
    }

    internal static string IniValue(object ini, string section, string key) => Text(ini, section, key);

    private static void ReportGrid(string line) { if (reported.Add("grid: " + line)) Api.Log("METOC weather data set: " + line); }

    // The data set chosen for this mission (null: none plays in it).
    internal static WeatherGrid MissionGrid(object ini) => installed && !stopped && ReferenceEquals(ini, mission) ? grid : null;

    // A data set by its file name (a save's); null when it is gone or WeatherGrids=0.
    internal static WeatherGrid GridNamed(string fileName) => gridsEnabled && installed && !stopped ? WeatherGrids.Named(gridFolder, fileName, ReportGrid) : null;

    // The data set a mission centred there would play; null when none covers it.
    internal static WeatherGrid GridAt(double lat, double lon) => gridsEnabled && installed && !stopped ? WeatherGrids.For(gridFolder, lat, lon, ReportGrid) : null;

    // The sky to a cover name, as a trigger's Set Clouds does; false when it is not one or already holds.
    internal static bool SetClouds(string cover)
    {
        if (!installedOrBound || !Exists(envExists)) return false;
        int i = LocalWeatherPolicy.CloudIndex(cover);
        if (i < 0) return false;
        object env = envInstance.Invoke(null, null);
        if (string.Equals(Canon(getCloudsCover.Invoke(env, null) as string), LocalWeatherPolicy.CloudCovers[i], StringComparison.OrdinalIgnoreCase)) return false;
        changeClouds.Invoke(env, new object[] { LocalWeatherPolicy.CloudCovers[i] });
        if (Exists(skyExists)) skyUpdate.Invoke(skyInstance.Invoke(null, null), null);
        return true;
    }

    // METOC has begun this mission (its live-weather choice is made), and
    // whether a cached live file plays in it. True with no METOC running.
    internal static bool Decided(object ini, out bool liveInMission)
    {
        liveInMission = false;
        if (!installed || stopped) return true;
        if (!ReferenceEquals(ini, mission)) return false;
        liveInMission = liveApplies;
        return true;
    }
}

// MNO's weather for other mods: a stable, versioned surface reached by name
// (Type.GetType("Sest.RuntimeFixes.MnoMetoc, SEST.RuntimeFixes")), so a mod
// needs no reference to MNO and keeps working without it. JSON format
// mno-metoc/1 (Metoc.Json): kind, source, issued (game clock), lat/lon, and
// steps with lead_h, sea_state, wind_from, wind_kt, rain, snow, thunder, fog,
// clouds and, when the source has them, wave_m, gust_kt, vis_km.
public static class MnoMetoc
{
    public const int ApiVersion = 1;

    private static string json;

    // The last forecast issued in this battle, or null.
    public static string ForecastJson() => json;

    internal static void Reset() => json = null;

    // Raised on the main thread with the JSON each time a new forecast is
    // issued. A handler that throws is removed, with one log line.
    public static event Action<string> ForecastIssued;

    internal static void Publish(MetocForecast f)
    {
        json = Metoc.Json(f);
        var handlers = ForecastIssued;
        if (handlers == null) return;
        foreach (Action<string> h in handlers.GetInvocationList())
        {
            try { h(json); }
            catch (Exception e)
            {
                ForecastIssued -= h;
                Api.LogFailure("METOC: a ForecastIssued handler from " + (h.Method.DeclaringType?.Assembly.GetName().Name ?? "?") + " threw and was removed", e);
            }
        }
    }
}
