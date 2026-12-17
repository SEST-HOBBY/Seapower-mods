using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// MNO 1.9 METOC, Tacview additions and patch census (runtime/Metoc*.cs,
// runtime/TacviewBridge.cs, runtime/PatchCensus.cs) under Mono, no Unity:
// 1. the forecast rules (Metoc.cs, compiled in): the mission timetable,
//    samplers, when a new Intel entry is due, the words and the JSON;
// 2. the live-weather cache reader (MetocLive.cs, compiled in), on the sample
//    tools/fetch_live_weather.py wrote (tools/tests/live_weather_sample.json)
//    and on files it must reject;
// 3. in the built SEST.RuntimeFixes.dll: TacviewBridge's ACMI text, the
//    public MnoMetoc surface, and MetocService/TacviewBridge bound to the
//    game (every member they use, on the capture's Seapower-Scripts.dll);
// 4. the game contracts they rest on, read with Cecil: SceneCreator calls
//    TacView.Init, TacView.Write/Serve feed the file and the stream, the
//    Intel screen's constructor, the game's knots per sea state;
// 5. PatchCensus against real Harmony patches.
//   mono MetocTests.exe <flat refs> SEST.RuntimeFixes.dll live_weather_sample.json
static class MetocTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        string sample = Path.GetFullPath(args[2]);
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var console = Console.Out;
        var log = new StringWriter();
        Console.SetOut(log);
        try
        {
            Timetable();
            Significance();
            Words();
            JsonOut();
            Live(sample);
            Acmi(rt);
            PublicSurface(rt);
            Bindings(rt, game);
            Contracts(refs);
            Census(rt);
        }
        catch
        {
            Console.SetOut(console);
            Console.WriteLine(log.ToString());
            throw;
        }
        finally { Console.SetOut(console); }
        Console.WriteLine("METOC and Tacview: " + checks + " checks passed (timetable, samplers, issue rules, words, JSON, live cache reader on the tool's sample, ACMI escaping, " +
                          "MnoMetoc surface, every game member bound on Seapower-Scripts " + Sha(game.Location).Substring(0, 8) + ", Cecil contracts, patch census on real Harmony patches); no Unity, no PC gameplay claim.");
    }

    static string Sha(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static MetocState S(int ss, string wind = "NE", bool rain = false, bool thunder = false, bool fog = false, bool snow = false, string clouds = "Scattered") =>
        new MetocState { SeaState = ss, Wind = wind, Rain = rain, Thunder = thunder, Fog = fog, Snow = snow, Clouds = clouds,
                         WindKnots = double.NaN, GustKnots = double.NaN, WaveMetres = double.NaN, VisibilityKm = double.NaN };

    static readonly DateTime Clock = new DateTime(2028, 1, 15, 6, 0, 0, DateTimeKind.Utc);

    // 1. The mission's own timetable.
    static void Timetable()
    {
        var changes = new List<ScriptedWeather>
        {
            new ScriptedWeather { AtSeconds = 100, Rain = true, Name = "already fired" },
            new ScriptedWeather { AtSeconds = 900, Rain = true, Clouds = "Broken" },
            new ScriptedWeather { AtSeconds = 7500, SeaState = 6, Wind = "NW", Thunder = true },
            new ScriptedWeather { AtSeconds = 20000 },  // sets nothing
            new ScriptedWeather { AtSeconds = 50000, SeaState = 2, Thunder = false, Rain = false, Fog = true },
        };
        var f = Metoc.FromScript(S(3), Clock, 300, changes);
        Check(f.Kind == MetocKind.MissionScript && f.Steps.Count == Metoc.Leads.Length, "timetable kind and six leads");
        Check(f.Now.Equals(S(3)), "+0 is the present: a change already due is not folded in twice");
        Check(f.Steps[1].State.Rain && f.Steps[1].State.Clouds == "Broken" && f.Steps[1].State.SeaState == 3, "+1 h: the rain at 900 s");
        Check(f.Steps[2].State.SeaState == 6 && f.Steps[2].State.Wind == "NW" && f.Steps[2].State.Thunder && f.Steps[2].State.Rain, "+3 h: the squall at 7500 s, rain kept");
        Check(f.Steps[4].State.SeaState == 6 && f.Steps[5].State.Fog && !f.Steps[5].State.Thunder && f.Steps[5].State.SeaState == 2, "+12 h holds, +24 h the fog at 50000 s");
        var p = Metoc.FromScript(S(3), Clock, 60000, changes);
        Check(p.Kind == MetocKind.Persistence && p.Steps.All(s => s.State.Equals(S(3))), "nothing pending: persistence");
        var sea = new ScriptedWeather { SeaState = 5 }.ApplyTo(new MetocState { SeaState = 2, WindKnots = 6 });
        Check(sea.SeaState == 5 && double.IsNaN(sea.WindKnots), "a scripted sea state drops a measured wind figure");

        var sampled = Metoc.FromSampler(MetocKind.LiveCached, "x", Clock, lead => lead <= 6 ? (true, S((int)lead)) : (false, default));
        Check(sampled.Steps.Count == 4 && sampled.Steps[3].LeadHours == 6, "a sampler stops at its first missing lead");
    }

    static MetocForecast F(MetocKind kind, DateTime issued, params MetocState[] states)
    {
        var f = new MetocForecast { Kind = kind, Issued = issued };
        for (int i = 0; i < states.Length; i++) f.Steps.Add(new MetocStep { LeadHours = Metoc.Leads[i], State = states[i] });
        return f;
    }

    // 1. When a new Intel entry is due.
    static void Significance()
    {
        var k = MetocKind.DcmModel;
        var a = F(k, Clock, S(3), S(3), S(4), S(5), S(5), S(5));
        Check(Metoc.Significant(null, a), "the first forecast is issued");
        Check(!Metoc.Significant(a, F(k, Clock.AddMinutes(30), S(3), S(4), S(4), S(5), S(5), S(5))), "the same picture half an hour on: no new entry (a one-step drift)");
        Check(!Metoc.Significant(a, F(k, Clock.AddHours(1), S(3), S(4), S(5), S(5), S(5), S(5))), "an hour on, the old +3 h now at +2: compared at the same moment");
        Check(Metoc.Significant(a, F(k, Clock.AddMinutes(30), S(3), S(5), S(5), S(5), S(5), S(5))), "two sea states sooner than said");
        Check(Metoc.Significant(a, F(k, Clock.AddMinutes(30), S(3), S(3, rain: true), S(4), S(5), S(5), S(5))), "rain that was not forecast");
        Check(Metoc.Significant(a, F(k, Clock.AddMinutes(30), S(3, "SE"), S(3), S(4), S(5), S(5), S(5))), "the wind veers two points");
        Check(!Metoc.Significant(a, F(k, Clock.AddMinutes(30), S(3, "N"), S(3), S(4), S(5), S(5), S(5))), "one point is not worth an entry");
        Check(Metoc.Significant(a, F(MetocKind.MissionScript, Clock.AddMinutes(1), S(3), S(3), S(4), S(5), S(5), S(5))), "another source");
        Check(Metoc.Significant(a, F(k, Clock.AddHours(6), S(5), S(5), S(5), S(5), S(5), S(5))), "a routine entry every six hours");
        Check(!Metoc.Significant(a, F(k, Clock.AddMinutes(30))), "an empty forecast is never issued");
        Check(!Metoc.Significant(a, F(k, Clock.AddMinutes(30), S(3), S(3), S(4), S(5), S(5), S(9))), "changes past +12 h wait for the routine entry");
        Check(Metoc.PointsApart("N", "NW") == 1 && Metoc.PointsApart("NE", "SW") == 4 && Metoc.PointsApart("W", "?") == 0, "points apart");
    }

    // 1. Words.
    static void Words()
    {
        var s = S(4, "NE", rain: true, clouds: "Broken_2");
        s.WaveMetres = 1.24; s.WindKnots = 14.4; s.GustKnots = 24;
        Check(Metoc.Describe(s) == "sea state 4, wind NE 14 kt gusting 24, waves 1.2 m, rain, broken cloud", "describe: " + Metoc.Describe(s));
        var fog = S(2, "S", fog: true, clouds: "overcast"); fog.VisibilityKm = 0.6;
        Check(Metoc.Describe(fog) == "sea state 2, wind S 5 kt, fog (visibility 0.6 km), overcast", "the game's knots when the source has none; lower-case cover: " + Metoc.Describe(fog));
        Check(Metoc.Describe(S(0, clouds: null)) == "sea state 0, wind NE 0 kt, dry", "calm: " + Metoc.Describe(S(0, clouds: null)));
        Check(Metoc.Change(S(3), S(6, "N", rain: true, thunder: true, clouds: "Overcast")) == "sea state rising 3 to 6, wind NE to N, thunder begins, rain begins, overcast",
              "change: " + Metoc.Change(S(3), S(6, "N", rain: true, thunder: true, clouds: "Overcast")));
        var f = F(MetocKind.MissionScript, Clock.AddMinutes(37), S(3), S(3, rain: true, clouds: "Broken"), S(6, "NW", rain: true, thunder: true, clouds: "Broken"), S(6, "NW", rain: true, thunder: true, clouds: "Broken"), S(6, "NW", rain: true, thunder: true, clouds: "Broken"), S(2, "NW", fog: true, clouds: "Broken"));
        string text = Metoc.IntelText(f, "Strait of Hormuz");
        Check(text == "METOC FORECAST 0637 Strait of Hormuz (mission timetable): now sea state 3, wind NE 8 kt, dry, scattered cloud. By +1 h: rain begins, broken cloud. " +
                      "By +3 h: sea state rising 3 to 6, wind NE to NW, thunder begins. By +24 h: sea state easing 6 to 2, thunder ends, rain ends, fog begins.", "intel text: " + text);
        string still = Metoc.IntelText(F(MetocKind.Persistence, Clock, S(3), S(3), S(3), S(3), S(3), S(3)));
        Check(still.EndsWith("No significant change through +24 h. No forecast source for this mission: present conditions held.", StringComparison.Ordinal), "persistence says so: " + still);
        var live = F(MetocKind.LiveCached, Clock, S(3), S(3));
        live.Source = "Open-Meteo forecast retrieved 2026-12-17 22:00Z";
        Check(Metoc.IntelText(live).Contains("(real-world data)") && Metoc.IntelText(live).EndsWith("Source: Open-Meteo forecast retrieved 2026-12-17 22:00Z.", StringComparison.Ordinal), "live data names its source");
        Check(Metoc.Lead(0.5) == "30 min" && Metoc.Lead(24) == "24 h", "leads");
        Check(Metoc.KindId(MetocKind.DcmModel) == "dcm-model" && Metoc.KindId(MetocKind.LiveCached) == "live-cached" && Metoc.KindId(MetocKind.MissionScript) == "mission-script" && Metoc.KindId(MetocKind.Persistence) == "persistence", "kind ids");
        var v = new ViewWeather { SeaState = 5, Wind = "SW", Rain = true, Lightning = true, Fog = false, Snow = false, Clouds = "Broken" };
        Check(MetocState.Of(v).ToView().Equals(v) && MetocState.Of(v).Thunder && double.IsNaN(MetocState.Of(v).WindKnots), "the local weather's view round-trips");
        Check(MetocState.GameKnots.Length == 13, "13 sea states");
    }

    // 1. JSON for other mods: valid, read back by the runtime's own strict reader.
    static void JsonOut()
    {
        var s = S(4, "NE", rain: true); s.WaveMetres = 1.25; s.WindKnots = 14.44;
        var f = F(MetocKind.LiveCached, Clock, s, S(5, "N"));
        f.Source = "Open-Meteo \"forecast\"\\ \n"; f.Lat = 26.5; f.Lon = 56.25;
        string json = Metoc.Json(f);
        var root = StormSidecar.ParseJson(json) as Dictionary<string, object>;
        Check(root != null && (string)root["format"] == "mno-metoc/1" && (string)root["kind"] == "live-cached" && (string)root["source"] == f.Source, "JSON reads back, escapes included");
        Check((string)root["issued"] == "2028-01-15T06:00:00" && (double)root["lat"] == 26.5 && (double)root["lon"] == 56.25, "issued and position");
        var steps = (List<object>)root["steps"];
        var s0 = (Dictionary<string, object>)steps[0];
        var s1 = (Dictionary<string, object>)steps[1];
        Check(steps.Count == 2 && (double)s0["sea_state"] == 4 && (string)s0["wind_from"] == "NE" && (double)s0["wind_kt"] == 14.4 && (double)s0["wave_m"] == 1.25 && (bool)s0["rain"], "step 0");
        Check((double)s1["lead_h"] == 1 && (double)s1["wind_kt"] == 19 && !s1.ContainsKey("wave_m") && (string)s1["clouds"] == "Scattered", "step 1 uses the game's knots; unknown numbers are left out");
        Check(Metoc.Json(F(MetocKind.Persistence, Clock, S(0, clouds: null))).Contains("\"clouds\":null") && !Metoc.Json(F(MetocKind.Persistence, Clock, S(0))).Contains("\"lat\""), "null cover; no position when unknown");
    }

    // 2. The live-weather cache.
    static void Live(string sample)
    {
        string text = File.ReadAllText(sample);
        var f = MetocLive.Parse(text, out string error);
        Check(f != null, "the tool's sample parses: " + error);
        Check(f.Kind == "forecast" && f.Name == "Strait of Hormuz" && f.RadiusNm == 150 && f.Hours.Count == 30 && f.Utc[0] == new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc), "sample header");
        Check(f.Hours[18].SeaState == 6 && f.Hours[18].Wind == "NW" && f.Hours[18].Thunder && f.Hours[18].Rain && f.Hours[18].WaveMetres == 3.1, "the squall hour");
        Check(f.Hours[24].Fog && f.Hours[24].VisibilityKm == 0.6 && f.Hours[24].Clouds == "Overcast", "the fog hour");
        Check(f.SourceLine == "Open-Meteo forecast + marine waves (test sample), retrieved 2026-12-17 22:00Z", "source line: " + f.SourceLine);

        string Bad(string from, string to) => MetocLive.Parse(text.Replace(from, to), out string e) == null ? e : null;
        Check(Bad("mno-live-weather/1", "mno-live-weather/2") != null, "another format");
        Check(Bad("\"kind\": \"forecast\"", "\"kind\": \"guess\"") != null, "an unknown kind");
        Check(Bad("\"wind_from\": \"SE\"", "\"wind_from\": \"SSE\"") != null, "sixteen-point wind");
        Check(Bad("\"clouds\": \"Scattered\"", "\"clouds\": \"Cumulus\"") != null, "an unknown cover");
        Check(Bad("\"sea_state\": 2,", "\"sea_state\": 13,") != null, "sea state 13");
        Check(Bad("\"utc\": \"2026-12-18T05:00:00Z\"", "\"utc\": \"2026-12-18T05:30:00Z\"") != null, "hours one apart");
        Check(Bad("\"radius_nm\": 150.0", "\"radius_nm\": 0") != null, "radius");
        Check(Bad("\"rain\": false", "\"rain\": 0") != null, "flags are true or false");
        Check(MetocLive.Parse("not json", out string e1) == null && e1 != null && MetocLive.Parse("[]", out _) == null && MetocLive.Parse("", out _) == null, "not JSON, not an object, empty: rejected, nothing thrown");

        // Choosing a file.
        var near = MetocLive.Parse(text, out _); near.Path = "near";
        var far = MetocLive.Parse(text.Replace("\"lat\": 26.5", "\"lat\": 24.0"), out _); far.Path = "far";
        Check(MetocLive.Choose(new[] { far, near }, 26.6, 56.4)?.Path == "near", "the nearest covering file");
        Check(MetocLive.Choose(new[] { far, near }, 12.6, 43.3) == null, "none covers the Bab-el-Mandeb");
        Check(Math.Abs(MetocLive.DistanceNm(0, 0, 1, 0) - 60.04) < 0.1, "a degree of latitude is 60 nm");

        // Exact hours: the mission clock is inside the file.
        var start = new DateTime(2026, 12, 18, 5, 30, 0, DateTimeKind.Utc);
        int a = MetocLive.Anchor(f, start, out bool exact);
        Check(exact && a == 5, "exact: the hour at or before 05:30");
        Check(MetocLive.At(f, a, start, start, out var h0, out int i0) && i0 == 5 && h0.Equals(f.Hours[5]), "05:30 is hour 5");
        Check(MetocLive.At(f, a, start, start.AddMinutes(30), out _, out int i1) && i1 == 6, "06:00 is hour 6");
        Check(MetocLive.At(f, a, start, start.AddHours(13).AddMinutes(29), out var h2, out int i2) && i2 == 18 && h2.Thunder, "18:59 is the squall hour");
        Check(!MetocLive.At(f, a, start, start.AddHours(25), out _, out _), "past the file's end: nothing");
        // A 2028 mission with today's weather: played from the start's time of day.
        var scenario = new DateTime(2028, 1, 15, 3, 10, 0, DateTimeKind.Utc);
        int b = MetocLive.Anchor(f, scenario, out bool exact2);
        Check(!exact2 && b == 3 && f.Utc[b].Hour == 3, "anchored: the first 03:00 in the file");
        Check(MetocLive.At(f, b, scenario, scenario.AddHours(2), out _, out int i3) && i3 == 5, "two hours later, hour 5");
        Check(MetocLive.Anchor(f, new DateTime(2028, 1, 15, 3, 0, 0), out _) == 3, "an unspecified kind is taken as UTC");

        // The folder: good files in, bad ones reported and skipped.
        string dir = Path.Combine(Path.GetTempPath(), "mno-live-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.json"), text);
            File.WriteAllText(Path.Combine(dir, "b.json"), "{\"format\":\"mno-live-weather/1\"}");
            File.WriteAllText(Path.Combine(dir, "c.txt"), "ignored");
            var reports = new List<string>();
            var files = MetocLive.Load(dir, reports.Add);
            Check(files.Count == 1 && files[0].Path.EndsWith("a.json", StringComparison.Ordinal) && reports.Count == 1 && reports[0].StartsWith("b.json: ", StringComparison.Ordinal), "folder scan: " + string.Join(" | ", reports));
            Check(MetocLive.Load(Path.Combine(dir, "missing"), reports.Add).Count == 0, "no folder, no files");
        }
        finally { Directory.Delete(dir, true); }
    }

    static object Call(Type t, string name, params object[] args)
    {
        var m = t.GetMethods(All).Single(x => x.Name == name && x.GetParameters().Length == args.Length);
        try { return m.Invoke(null, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }

    // 3. ACMI text, from the built plugin.
    static void Acmi(Assembly rt)
    {
        var tb = rt.GetType("Sest.RuntimeFixes.TacviewBridge", true);
        string Esc(string s) => (string)Call(tb, "Escape", s);
        Check(Esc("Op, Kestrel|2\r\nline two") == "Op\\, Kestrel/2\\\nline two", "comma and end of line escaped, '|' replaced: " + Esc("Op, Kestrel|2\r\nline two"));
        Check(Esc(null) == "" && Esc("plain") == "plain", "empty and plain text");
        Check((string)Call(tb, "Plain", "<b>SW05</b> <color=#fff>Contacts</color>") == "SW05 Contacts", "rich text stripped");
        var lines = (List<string>)Call(tb, "Globals", "<b>SW05</b> Contacts", "Escort the convoy, then hold.", "Weather at the start: sea state 3.", "1.9.0");
        Check(lines.SequenceEqual(new[]
        {
            "0,Title=SW05 Contacts",
            "0,Category=Sea Power naval operations",
            "0,Briefing=Escort the convoy\\, then hold.",
            "0,DataRecorder=Modern Naval Operations (SEST Runtime 1.9.0)",
            "0,Comments=Weather at the start: sea state 3.",
        }), "global lines: " + string.Join(" / ", lines));
        var bare = (List<string>)Call(tb, "Globals", "", null, null, "1.9.0");
        Check(bare.Count == 2 && bare[0].StartsWith("0,Category=", StringComparison.Ordinal), "no title, briefing or comments: only category and recorder");
        var longBrief = (List<string>)Call(tb, "Globals", "T", new string('x', 5000), null, "1.9.0");
        Check(longBrief[2].Length == "0,Briefing=".Length + 4003, "a long briefing is cut at 4000 characters");
        Check((string)Call(tb, "EventLine", "Bookmark", "Weather: sea state 5, rain") == "0,Event=Bookmark|Weather: sea state 5\\, rain", "a bookmark event");

        // Comments: the start weather until METOC has issued for this mission.
        var stateType = rt.GetType("Sest.RuntimeFixes.MetocState", true);
        object st = Activator.CreateInstance(stateType);
        foreach (var (n, v) in new (string, object)[] { ("SeaState", 3), ("Wind", "NE"), ("Clouds", "Broken"), ("WindKnots", double.NaN), ("GustKnots", double.NaN), ("WaveMetres", double.NaN), ("VisibilityKm", double.NaN) })
            stateType.GetField(n, All).SetValue(st, v);
        Check((string)Call(tb, "Comments", st, null) == "Weather at the start: sea state 3, wind NE 8 kt, dry, broken cloud.", "comments from the present weather");
        Check(Call(tb, "Comments", null, null) == null, "no weather known: no comments");
    }

    // 3. MnoMetoc, the public surface other mods use by name.
    static void PublicSurface(Assembly rt)
    {
        var api = Type.GetType("Sest.RuntimeFixes.MnoMetoc, " + rt.FullName);
        Check(api != null && api.IsPublic && api.IsAbstract && api.IsSealed, "MnoMetoc is a public static class reached by name");
        Check((int)api.GetField("ApiVersion").GetRawConstantValue() == 1, "API version 1");
        Check(api.GetMethod("ForecastJson", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null)?.ReturnType == typeof(string), "ForecastJson()");
        var ev = api.GetEvent("ForecastIssued", BindingFlags.Public | BindingFlags.Static);
        Check(ev != null && ev.EventHandlerType == typeof(Action<string>), "ForecastIssued is an Action<string> event");
        Check(api.GetMembers(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(m => m.Name).Where(n => !n.StartsWith("add_") && !n.StartsWith("remove_")).OrderBy(n => n)
                 .SequenceEqual(new[] { "ApiVersion", "ForecastIssued", "ForecastJson" }), "nothing else is public");

        // A forecast built in the plugin's own types, published to two handlers, one of which throws.
        var fType = rt.GetType("Sest.RuntimeFixes.MetocForecast", true);
        var stepType = rt.GetType("Sest.RuntimeFixes.MetocStep", true);
        var stateType = rt.GetType("Sest.RuntimeFixes.MetocState", true);
        var kindType = rt.GetType("Sest.RuntimeFixes.MetocKind", true);
        object forecast = Activator.CreateInstance(fType, true);
        fType.GetField("Kind", All).SetValue(forecast, Enum.Parse(kindType, "DcmModel"));
        fType.GetField("Issued", All).SetValue(forecast, Clock);
        object state = Activator.CreateInstance(stateType);
        foreach (var (n, v) in new (string, object)[] { ("SeaState", 5), ("Wind", "SW"), ("Clouds", "Overcast"), ("WindKnots", double.NaN), ("GustKnots", double.NaN), ("WaveMetres", double.NaN), ("VisibilityKm", double.NaN) })
            stateType.GetField(n, All).SetValue(state, v);
        object step = Activator.CreateInstance(stepType);
        stepType.GetField("State", All).SetValue(step, state);
        ((IList)fType.GetField("Steps", All).GetValue(forecast)).Add(step);
        var got = new List<string>();
        Action<string> good = got.Add;
        Action<string> bad = s => throw new InvalidOperationException("a broken listener");
        ev.AddEventHandler(null, bad);
        ev.AddEventHandler(null, good);
        var publish = api.GetMethod("Publish", All);
        publish.Invoke(null, new[] { forecast });
        Check(got.Count == 1 && got[0].Contains("\"kind\":\"dcm-model\"") && got[0].Contains("\"sea_state\":5"), "the good handler gets the JSON although the other threw");
        Check((string)api.GetMethod("ForecastJson").Invoke(null, null) == got[0], "ForecastJson holds the last forecast");
        publish.Invoke(null, new[] { forecast });
        Check(got.Count == 2, "the throwing handler was removed, the good one stays");
        api.GetMethod("Reset", All).Invoke(null, null);
        Check(api.GetMethod("ForecastJson").Invoke(null, null) == null, "a new mission clears it");
        ev.RemoveEventHandler(null, good);

        var service = rt.GetType("Sest.RuntimeFixes.MetocService", true);
        var to = service.GetMethod("ToIntel", All);
        bool ToIntel(string mode, string kind) => (bool)to.Invoke(null, new object[] { mode, Enum.Parse(kindType, kind) });
        Check(ToIntel("1", "DcmModel") && ToIntel("1", "MissionScript") && ToIntel("1", "LiveCached") && !ToIntel("1", "Persistence") && ToIntel("all", "Persistence") && !ToIntel("0", "LiveCached"),
              "MetocIntel: 1 shows forecasts with a source, all adds persistence, 0 none");
    }

    // 3. Every game member METOC and the Tacview additions bind, on this game build.
    static void Bindings(Assembly rt, Assembly game)
    {
        var service = rt.GetType("Sest.RuntimeFixes.MetocService", true);
        object ok;
        try { ok = service.GetMethod("Bind", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw new Exception("FAILED: MetocService.Bind: " + e.InnerException.Message, e.InnerException); }
        Check((bool)ok, "MetocService binds Environment, CloudsManager, SceneCreator, MissionManager triggers, EventLog.InsertIntelligence, DynamicSky");
        var tb = rt.GetType("Sest.RuntimeFixes.TacviewBridge", true);
        MethodInfo init;
        try { init = (MethodInfo)tb.GetMethod("Bind", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw new Exception("FAILED: TacviewBridge.Bind: " + e.InnerException.Message, e.InnerException); }
        Check(init != null && init.Name == "Init" && init.DeclaringType.FullName == "SeaPower.TacView" && init.GetParameters().Length == 0, "TacviewBridge binds TacView and patches TacView.Init()");
        var census = rt.GetType("Sest.RuntimeFixes.PatchCensus", true);
        Check(census.GetMethod("Collect", All) != null && census.GetMethod("Report", All) != null, "PatchCensus present");
    }

    static string Sig(MethodReference m) => m.ReturnType.FullName + "(" + string.Join(",", m.Parameters.Select(x => x.ParameterType.FullName)) + ")";

    // 4. The game contracts, read with Cecil.
    static void Contracts(string refs)
    {
        var module = ModuleDefinition.ReadModule(Path.Combine(refs, "Seapower-Scripts.dll"));
        var tv = module.GetType("SeaPower.TacView");
        Check(tv != null, "SeaPower.TacView");
        bool Calls(MethodDefinition m, string type, string name) => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.DeclaringType.Name == type && r.Name == name);
        var scene = module.GetType("SeaPower.SceneCreator");
        var callers = scene.Methods.Concat(scene.NestedTypes.SelectMany(n => n.Methods)).Where(m => Calls(m, "TacView", "Init")).ToList();
        Check(callers.Count >= 1, "SceneCreator (a mission load) calls TacView.Init, so the postfix runs once per recording");
        var write = tv.Methods.Single(m => m.Name == "Write" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.Name == "StringBuilder");
        var serve = tv.Methods.Single(m => m.Name == "Serve" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.Name == "StringBuilder");
        Check(write.Body.Instructions.Any(i => i.Operand is FieldReference f && f.Name == "linesQueue") && serve.Body.Instructions.Any(i => i.Operand is FieldReference f && f.Name == "streamQueue"),
              "Write feeds the file queue and Serve the stream queue");
        var update = tv.Methods.Single(m => m.Name == "UpdateEvent");
        Check(Calls(update, "TacView", "Write") && Calls(update, "TacView", "Serve") && Calls(update, "GameTime", "get_missionElapsedTime"), "UpdateEvent stamps the mission time and feeds both");
        // Neither queue wants an end of line from its caller: the writer writes
        // each entry with WriteLine, the server's broadcast adds "\n".
        var writer = module.GetType("SeaPower.TacviewWriter");
        Check(writer != null && writer.Methods.Single(m => m.Name == "WriteLoop").Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "WriteLine"),
              "TacviewWriter.WriteLoop writes each queued entry as a line");
        var server = module.GetType("SeaPower.TacviewServer");
        var broadcast = server.NestedTypes.Where(n => n.Name.Contains("BroadcastLoopAsync")).SelectMany(n => n.Methods).Where(m => m.Name == "MoveNext").ToList();
        Check(broadcast.Count == 1 && broadcast[0].Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "\n") && Calls(broadcast[0], "String", "Concat"),
              "TacviewServer's broadcast appends the end of line to each streamed message");
        var init = tv.Methods.Single(m => m.Name == "Init" && m.Parameters.Count == 0);
        Check(init.Body.Instructions.Count(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference f && f.Name == "linesQueue") == 1, "Init makes a new lines queue per recording (the duplicate guard)");
        var header = tv.Methods.Single(m => m.Name == "WriteHeader");
        var headerText = header.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToList();
        Check(headerText.Contains("FileVersion=2.2") && !headerText.Any(s => s.Contains("Title=") || s.Contains("Briefing=") || s.Contains("Comments=")),
              "the game's header is ACMI 2.2 and still has no title, briefing or comments");

        var clouds = module.GetType("SeaPower.CloudsManager");
        var knots = clouds.Methods.Single(m => m.Name == "GetWindSpeedInKnots").Body.Instructions.Where(i => i.OpCode == OpCodes.Ldc_R4).Select(i => (double)(float)i.Operand).Distinct().ToList();
        Check(MetocState.GameKnots.All(k => knots.Contains(k)), "the game's knots per sea state are MetocState.GameKnots: " + string.Join(",", knots));
        var intel = module.GetType("SeapowerUI.ViewModels.Intelligence");
        Check(intel.Methods.Any(m => m.IsConstructor && Sig(m) == "System.Void(System.DateTime,System.String)"), "Intelligence(DateTime, string)");
        var log = module.GetType("SeaPower.EventLog");
        Check(log.Methods.Any(m => m.Name == "InsertIntelligence" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "SeapowerUI.ViewModels.Intelligence"), "EventLog.InsertIntelligence(Intelligence)");
        var trigger = module.GetType("SeaPower.Trigger");
        var tryAction = trigger.Methods.SingleOrDefault(m => m.Name == "TryActionTrigger" && m.Parameters.Count == 0);
        Check(tryAction != null && new[] { ("Environment", "setSeaState"), ("Environment", "changeCloudsCoverage"), ("CloudsManager", "set_CurrentWindDirection"), ("Environment", "set_IsRaining"),
                  ("Environment", "set_IsLightning"), ("Environment", "set_IsSnowing"), ("Environment", "set_IsFog"), ("DynamicSky", "ForceUpdate") }.All(c => Calls(tryAction, c.Item1, c.Item2)),
              "a trigger's Set Weather goes through the same setters METOC's live hours use");
    }

    // 5. The census against real Harmony patches.
    public static void Target() { }
    public static bool OtherPrefix() => true;

    static void Census(Assembly rt)
    {
        var census = rt.GetType("Sest.RuntimeFixes.PatchCensus", true);
        var target = typeof(MetocTests).GetMethod(nameof(Target));
        new Harmony("test.other-mod").Patch(target, prefix: new HarmonyMethod(typeof(MetocTests).GetMethod(nameof(OtherPrefix))) { priority = 800 });
        new Harmony("io.github.sest-hobby.test").Patch(target, postfix: new HarmonyMethod(census.GetMethod("Tick", All)));
        Target();
        var entries = (IList)census.GetMethod("Collect", All).Invoke(null, null);
        var eType = census.GetNestedType("Entry", All);
        string G(object e, string f) => eType.GetField(f, All).GetValue(e)?.ToString();
        var mine = entries.Cast<object>().Where(e => G(e, "Method").StartsWith("MetocTests::Target(", StringComparison.Ordinal)).ToList();
        Check(mine.Count == 2, "both patches on the test method are collected: " + mine.Count);
        var pre = mine.Single(e => G(e, "Kind") == "prefix");
        var post = mine.Single(e => G(e, "Kind") == "postfix");
        Check(G(pre, "Owner") == "test.other-mod" && G(pre, "Priority") == "800" && G(pre, "Skips") == "True" && G(pre, "Assembly") == "MetocTests", "prefix: owner, priority, bool, assembly");
        Check(G(post, "Owner") == "io.github.sest-hobby.test" && G(post, "Assembly") == "SEST.RuntimeFixes" && G(post, "Skips") == "False", "postfix: MNO's");
        var args = new object[] { entries, null };
        string report = (string)census.GetMethod("Report", All).Invoke(null, args);
        string summary = (string)args[1];
        Check(report.Contains("! MetocTests::Target()") && report.Contains("prefix (bool) priority 800  MetocTests  [test.other-mod]"), "the shared method is marked risky (a bool prefix)");
        Check(summary.Contains("1 shared by two or more mods") && summary.Contains("MNO shares 1: MetocTests::Target"), "summary: " + summary);
    }
}
