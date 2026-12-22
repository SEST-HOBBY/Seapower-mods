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
//    samplers, when a new Intel entry is due, the words, the timetable's
//    forecast windows and warnings (MNO 1.13) and the JSON;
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
            Windows();
            Warnings();
            SouthernWatch05();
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
        Console.WriteLine("METOC and Tacview: " + checks + " checks passed (timetable, samplers, issue rules, words, forecast windows and warnings, Southern Watch 05's storm, JSON, live cache reader on the tool's sample, ACMI escaping, " +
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
        Check(Metoc.Leads.SequenceEqual(new[] { 0, 0.25, 0.5, 0.75, 1, 2, 3, 6, 12, 24 }), "quarter-hour leads through the first hour, then 2, 3, 6, 12, 24 h");
        Check(f.Kind == MetocKind.MissionScript && f.Steps.Count == Metoc.Leads.Length, "timetable kind and ten leads");
        Check(f.Now.Equals(S(3)), "+0 is the present: a change already due is not folded in twice");
        Check(At(f, 0.25).Rain && At(f, 0.25).Clouds == "Broken" && At(f, 0.25).SeaState == 3, "+15 min: the rain at 900 s (10 min on)");
        Check(At(f, 2).SeaState == 6 && At(f, 2).Wind == "NW" && At(f, 2).Thunder && At(f, 2).Rain, "+2 h: the squall at 7500 s (exactly 2 h on), rain kept");
        Check(!At(f, 1).Thunder && At(f, 1).SeaState == 3, "+1 h: before the squall");
        Check(At(f, 12).SeaState == 6 && At(f, 24).Fog && !At(f, 24).Thunder && At(f, 24).SeaState == 2, "+12 h holds, +24 h the fog at 50000 s");
        Check(f.Windows.Count == 3, "three windows: the change that sets nothing has none, the one already due neither");
        var p = Metoc.FromScript(S(3), Clock, 60000, changes);
        Check(p.Kind == MetocKind.Persistence && p.Steps.All(s => s.State.Equals(S(3))), "nothing pending: persistence");
        var sea = new ScriptedWeather { SeaState = 5 }.ApplyTo(new MetocState { SeaState = 2, WindKnots = 6 });
        Check(sea.SeaState == 5 && double.IsNaN(sea.WindKnots), "a scripted sea state drops a measured wind figure");

        var sampled = Metoc.FromSampler(MetocKind.LiveCached, "x", Clock, lead => lead <= 6 ? (true, S((int)lead)) : (false, default));
        Check(sampled.Steps.Count == 8 && sampled.Steps[7].LeadHours == 6, "a sampler stops at its first missing lead");
    }

    static MetocState At(MetocForecast f, double lead) => f.Steps.Single(x => Math.Abs(x.LeadHours - lead) < 1e-9).State;

    // A forecast on the six leads of METOC 1.9 (0, 1, 3, 6, 12, 24 h): the
    // issue rules do not depend on which leads a forecast has.
    static readonly double[] L6 = { 0, 1, 3, 6, 12, 24 };
    static MetocForecast F(MetocKind kind, DateTime issued, params MetocState[] states)
    {
        var f = new MetocForecast { Kind = kind, Issued = issued };
        for (int i = 0; i < states.Length; i++) f.Steps.Add(new MetocStep { LeadHours = L6[i], State = states[i] });
        return f;
    }

    // 1. When a new Intel entry is due.
    static void Significance()
    {
        var k = MetocKind.DcmModel;
        var a = F(k, Clock, S(3), S(3), S(4), S(5), S(5), S(5));
        Check(Metoc.BriefDue(null, Clock) && !Metoc.BriefDue(Clock, Clock.AddMinutes(15)) &&
              !Metoc.BriefDue(Clock, Clock.AddMinutes(59)) && Metoc.BriefDue(Clock, Clock.AddMinutes(60)) &&
              Metoc.BriefDue(Clock, Clock.AddMinutes(-1)), "brief Intel uses game time, resets on rewind");
        bool held = false;
        DateTime? last = null;
        bool first = Metoc.BriefNow(true, ref held, last, Clock);
        last = Clock;
        bool inside = Metoc.BriefNow(true, ref held, last, Clock.AddMinutes(20));
        bool stillHeld = held && !Metoc.BriefNow(false, ref held, last, Clock.AddMinutes(59));
        bool noLog = !Metoc.BriefNow(false, ref held, last, Clock.AddMinutes(61), ready: false) && held;
        bool onTheHour = Metoc.BriefNow(false, ref held, last, Clock.AddMinutes(62)) && !held;
        bool quiet = !Metoc.BriefNow(false, ref held, Clock.AddMinutes(62), Clock.AddMinutes(130));
        Check(first && !inside && stillHeld && noLog && onTheHour && quiet,
              "a significant forecast inside the hour is held and goes out when the hour is up (and the log exists), not dropped; a quiet hour posts nothing");
        Check(!Metoc.NewHazard(S(4), S(5, rain: true)) && Metoc.NewHazard(S(5), S(6)) &&
              Metoc.NewHazard(S(4), S(4, fog: true)) && Metoc.NewHazard(S(4), S(4, thunder: true)),
              "ordinary squalls do not repeat warnings, new hazards do");
        Check(Metoc.Brief(a, "Hobart").Contains("Hobart") && !Metoc.Brief(a, "Hobart").Contains("Expected"),
              "brief format omits the full timetable");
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
        var f = F(MetocKind.DcmModel, Clock.AddMinutes(37), S(3), S(3, rain: true, clouds: "Broken"), S(6, "NW", rain: true, thunder: true, clouds: "Broken"), S(6, "NW", rain: true, thunder: true, clouds: "Broken"), S(6, "NW", rain: true, thunder: true, clouds: "Broken"), S(2, "NW", fog: true, clouds: "Broken"));
        string text = Metoc.IntelText(f, "Strait of Hormuz").Replace("(campaign weather model)", "(mission timetable)");
        Check(text == "METOC FORECAST 0637 Strait of Hormuz (mission timetable): now sea state 3, wind NE 8 kt, dry, scattered cloud. By +1 h: rain begins, broken cloud. " +
                      "By +3 h: sea state rising 3 to 6, wind NE to NW, thunder begins. By +24 h: sea state easing 6 to 2, thunder ends, rain ends, fog begins.", "intel text: " + text);
        string still = Metoc.IntelText(F(MetocKind.Persistence, Clock, S(3), S(3), S(3), S(3), S(3), S(3)));
        Check(still.EndsWith("No significant change through +24 h. No forecast source for this mission: present conditions held.", StringComparison.Ordinal), "persistence says so: " + still);
        var live = F(MetocKind.LiveCached, Clock, S(3), S(3));
        live.Source = "Open-Meteo forecast retrieved 2026-12-17 22:00Z";
        Check(Metoc.IntelText(live).Contains("(real-world data)") && Metoc.IntelText(live).EndsWith("Source: Open-Meteo forecast retrieved 2026-12-17 22:00Z.", StringComparison.Ordinal), "live data names its source");
        Check(Metoc.Lead(0.5) == "30 min" && Metoc.Lead(0.25) == "15 min" && Metoc.Lead(0.75) == "45 min" && Metoc.Lead(1) == "1 h" && Metoc.Lead(24) == "24 h", "leads");
        Check(Metoc.Minutes(45) == "45 min" && Metoc.Minutes(60) == "1 h" && Metoc.Minutes(80) == "1 h 20 min", "minutes: " + Metoc.Minutes(80));
        Check(Metoc.Span(0, 15) == "within 15 min" && Metoc.Span(25, 40) == "in 25 to 40 min" && Metoc.Span(50, 80) == "in 50 min to 1 h 20 min", "spans: " + Metoc.Span(50, 80));
        Check(Metoc.KindId(MetocKind.DcmModel) == "dcm-model" && Metoc.KindId(MetocKind.LiveCached) == "live-cached" && Metoc.KindId(MetocKind.MissionScript) == "mission-script" && Metoc.KindId(MetocKind.Persistence) == "persistence", "kind ids");
        var v = new ViewWeather { SeaState = 5, Wind = "SW", Rain = true, Lightning = true, Fog = false, Snow = false, Clouds = "Broken" };
        Check(MetocState.Of(v).ToView().Equals(v) && MetocState.Of(v).Thunder && double.IsNaN(MetocState.Of(v).WindKnots), "the local weather's view round-trips");
        Check(MetocState.GameKnots.Length == 13, "13 sea states");
    }

    // 1. A timetable as forecast windows (MNO 1.13): every window holds the
    // change's real time, starts and ends on five-minute marks, never before
    // the present, is half the lead wide (10 to 60 min), and does not centre
    // on the real time; the same change gets the same window every play.
    static void Windows()
    {
        Check(Metoc.WindowMinutes(0.1) == 10 && Metoc.WindowMinutes(0.5) == 15 && Metoc.WindowMinutes(1) == 30 && Metoc.WindowMinutes(5) == 60, "window widths 10..60");
        Check(Metoc.Seed("Event Thunderstorm@1800") == Metoc.Seed("Event Thunderstorm@1800") && Metoc.Seed("a@1") != Metoc.Seed("b@1"), "a change's seed is stable and differs between changes");
        int centred = 0, n = 0;
        var issued = new DateTime(2028, 11, 2, 14, 10, 7);
        foreach (string name in new[] { "Event Squall", "Event SquallClears", "Event RainBand", "Event Trough", "Event Showers", "Event Thunderstorm", "Event TradeWind", "x" })
            foreach (double minutes in new[] { 3.0, 12, 18, 29.5, 30, 34, 45, 58, 85, 150, 600 })
            {
                double seed = Metoc.Seed(name + "@" + minutes);
                Check(seed >= 0.25 && seed <= 0.75, "seed in 0.25..0.75");
                var w = Metoc.Window(issued, minutes / 60, S(3), S(3, rain: true), seed);
                var at = issued.AddMinutes(minutes);
                n++;
                Check(w.From <= at && at < w.To, name + " +" + minutes + " min: the window " + w.From.ToString("HHmm") + "-" + w.To.ToString("HHmm") + " holds the real time " + at.ToString("HHmm:ss"));
                Check(w.From.Minute % 5 == 0 && w.To.Minute % 5 == 0 && w.From.Second == 0 && w.To.Second == 0, "five-minute marks");
                Check(w.From >= new DateTime(2028, 11, 2, 14, 10, 0), "never before the present's five-minute mark");
                Check((w.To - w.From).TotalMinutes <= Metoc.WindowMinutes(minutes / 60) + 10, "no wider than its width and the rounding");
                if (Math.Abs(((w.From - issued).TotalMinutes + (w.To - issued).TotalMinutes) / 2 - minutes) < 0.5) centred++;
            }
        Check(centred < n / 4, "windows rarely centre on the real time (" + centred + " of " + n + ")");

        // The text: windows on the clock, "expected", never the exact minute.
        var changes = new List<ScriptedWeather>
        {
            new ScriptedWeather { AtSeconds = 1080, Name = "Event Squall", Rain = true, Clouds = "Broken_2", SeaState = 3 },
            new ScriptedWeather { AtSeconds = 2040, Name = "Event SquallClears", Rain = false, Clouds = "Scattered_1", SeaState = 2 },
            new ScriptedWeather { AtSeconds = 2500, Name = "same again", Rain = false },
        };
        var f = Metoc.FromScript(S(2, "SE", clouds: "Scattered_1"), new DateTime(2028, 10, 18, 9, 0, 6), 6, changes);
        Check(f.Windows.Count == 2, "two windows; the change that sets what already holds has none");
        string text = Metoc.IntelText(f);
        Check(text.StartsWith("METOC FORECAST 0900 (mission timetable): now sea state 2, wind SE 5 kt, dry, scattered cloud. Expected ", StringComparison.Ordinal), "headline: " + text);
        Check(text.Contains(": sea state rising 2 to 3, rain begins, broken cloud.") && text.Contains(": sea state easing 3 to 2, rain ends, scattered cloud."), "both changes in words: " + text);
        Check(!text.Contains("By +") && !text.Contains("0918") && !text.Contains("0934") && !text.Contains("18 min") && !text.Contains("34 min"), "no exact minute: " + text);
        Check(Regex(text, @"Expected (\d{4})-(\d{4}) \(in \d+ to \d+ min\)") == 2, "two windows as clock times and minutes: " + text);
        string soon = Metoc.IntelText(Metoc.FromScript(S(2), Clock, 6, new[] { new ScriptedWeather { AtSeconds = 60, Rain = true } }));
        Check(Regex(soon, @"Expected 0600-06(05|10) \(within (5|10) min\): rain begins\.$") == 1, "a change a minute off: from the present, within 5 or 10 min: " + soon);

        // When a new timetable entry is due.
        var g = Metoc.FromScript(S(2, "SE", clouds: "Scattered_1"), new DateTime(2028, 10, 18, 9, 18, 30), 1110, changes);
        var asForecast = new MetocForecast { Kind = MetocKind.MissionScript, Issued = g.Issued };
        asForecast.Steps.Add(new MetocStep { State = S(3, "SE", rain: true, clouds: "Broken_2") });
        asForecast.Windows.AddRange(g.Windows.Where(w => w.Key.StartsWith("Event SquallClears", StringComparison.Ordinal)));
        Check(!Metoc.Significant(f, asForecast), "the squall arriving as forecast is not a new entry");
        var other = new MetocForecast { Kind = MetocKind.MissionScript, Issued = g.Issued };
        other.Steps.Add(new MetocStep { State = S(2, "SE", fog: true, clouds: "Scattered_1") });
        other.Windows.AddRange(asForecast.Windows);
        Check(Metoc.Significant(f, other), "weather the timetable did not give (fog from another trigger) is");
        var added = new MetocForecast { Kind = MetocKind.MissionScript, Issued = f.Issued.AddMinutes(2) };
        added.Steps.Add(new MetocStep { State = f.Now });
        added.Windows.AddRange(f.Windows);
        added.Windows.Add(new MetocWindow { Key = "Event Fog@3000", After = S(1, fog: true) });
        Check(Metoc.Significant(f, added), "a change the last entry did not give (a trigger enabled since) is");
        var same = new MetocForecast { Kind = MetocKind.MissionScript, Issued = f.Issued.AddMinutes(5) };
        same.Steps.Add(new MetocStep { State = f.Now });
        same.Windows.AddRange(f.Windows);
        Check(!Metoc.Significant(f, same), "the same timetable five minutes on (windows narrower) is not");
    }

    static int Regex(string text, string pattern) => System.Text.RegularExpressions.Regex.Matches(text, pattern).Count;

    // 1. Warnings: 8 to 14 minutes before each change, once, "within 15 min",
    // none for a change the forecast already gave inside that time.
    static void Warnings()
    {
        foreach (string k in new[] { "a@1", "Event Thunderstorm@1800", "Event Squall@1080", "zz@99999" })
            Check(Metoc.WarningMinutes(k) >= 8 && Metoc.WarningMinutes(k) <= 14, "warning lead 8..14 min for " + k);
        var changes = new List<ScriptedWeather>
        {
            new ScriptedWeather { AtSeconds = 1080, Name = "Event Squall", Rain = true, SeaState = 3 },
            new ScriptedWeather { AtSeconds = 2040, Name = "Event SquallClears", Rain = false, SeaState = 2 },
        };
        var warned = new HashSet<string>();
        double w1 = 1080 - Metoc.WarningMinutes(changes[0].Key) * 60, w2 = 2040 - Metoc.WarningMinutes(changes[1].Key) * 60;
        Check(Metoc.DueWarning(S(2), w1 - 3, changes, warned, out _, out _) == null, "not yet: three seconds before the warning time");
        var due = Metoc.DueWarning(S(2), w1 + 1, changes, warned, out var before, out var after);
        Check(due == changes[0] && !before.Rain && after.Rain && after.SeaState == 3, "the squall's warning is due");
        warned.Add(due.Key);
        Check(Metoc.DueWarning(S(2), w1 + 30, changes, warned, out _, out _) == null, "once only");
        Check(Metoc.DueWarning(S(3, rain: true), 1100, changes, warned, out _, out _) == null, "after the squall, nothing until the next warning time");
        due = Metoc.DueWarning(S(3, rain: true), w2 + 1, changes, warned, out before, out after);
        Check(due == changes[1] && before.Rain && !after.Rain, "the clearing's warning, from the weather in play");
        string text = Metoc.WarningText(new DateTime(2028, 10, 18, 9, 23, 40), before, after, "Arafura Sea");
        Check(text == "METOC WARNING 0923 Arafura Sea (mission timetable): expected within 15 min: sea state easing 3 to 2, rain ends.", "warning text: " + text);

        var compact = new MetocForecast();
        var briefKeys = new HashSet<string>();
        compact.Windows.Add(new MetocWindow { Key = "rain", LeadHours = 0.05 });
        compact.Windows.Add(new MetocWindow { Key = "storm", LeadHours = 0.08 });
        Metoc.MarkBriefCovered(compact, briefKeys);
        Check(briefKeys.SetEquals(new[] { "rain" }), "second imminent hazard remains eligible");
        compact.Windows.Clear();
        compact.Windows.Add(new MetocWindow { Key = "later", LeadHours = 1 });
        Metoc.MarkBriefCovered(compact, briefKeys);
        Check(!briefKeys.Contains("later"), "later hazards retain their lead-time warnings");

        var covered = new HashSet<string>();
        Metoc.MarkCovered(1080 - 300, changes, covered);
        Check(covered.Contains(changes[0].Key) && !covered.Contains(changes[1].Key), "a forecast issued five minutes before the squall covers it, not the clearing");
        Check(Metoc.DueWarning(S(2), 1080 - 290, changes, covered, out _, out _) == null, "so no warning straight after that forecast");

        var noop = new List<ScriptedWeather> { new ScriptedWeather { AtSeconds = 600, Name = "dry again", Rain = false }, new ScriptedWeather { AtSeconds = 700, Name = "rain", Rain = true } };
        var nw = new HashSet<string>();
        due = Metoc.DueWarning(S(2), 590, noop, nw, out _, out after);
        Check(due == noop[1] && after.Rain, "a change that sets what already holds is passed over, the next one warned");
        Check(nw.Contains(noop[0].Key) && !nw.Contains(noop[1].Key), "the no-op is marked, the warned one left to the caller");
    }

    // 1. Southern Watch 05 as published (thunderstorm trigger at 1800 s, start
    // 14:10, SS4 SE overcast dry): the 18 Dec PC log read "By +1 h: thunder
    // begins, rain begins". Now a window that holds minute 30, and a warning
    // 8 to 14 minutes before it.
    static void SouthernWatch05()
    {
        var storm = new List<ScriptedWeather> { new ScriptedWeather { AtSeconds = 1800, Name = "Event Thunderstorm", Rain = true, Thunder = true } };
        var start = new DateTime(2028, 11, 2, 14, 10, 6);
        var now = S(4, "SE", clouds: "Overcast");
        var f = Metoc.FromScript(now, start, 6, storm);
        string text = Metoc.IntelText(f);
        Check(Regex(text, @"^METOC FORECAST 1410 \(mission timetable\): now sea state 4, wind SE 14 kt, dry, overcast\. Expected 14[2-4]\d-14[3-5]\d \(in \d+ to \d+ min\): thunder begins, rain begins\.$") == 1, "SW05 at the start: " + text);
        var w = f.Windows.Single();
        Check(w.From <= start.AddSeconds(1794) && start.AddSeconds(1794) < w.To && (w.To - w.From).TotalMinutes <= 25, "SW05's window holds 14:40 and is at most 25 min wide: " + w.From.ToString("HHmm") + "-" + w.To.ToString("HHmm"));
        Check(At(f, 0.5).Thunder && !At(f, 0.25).Thunder, "the steps (MnoMetoc JSON) put the storm at +30 min, not +1 h");
        var warned = new HashSet<string>();
        Metoc.MarkCovered(6, storm, warned);
        Check(warned.Count == 0, "the start forecast does not cover a storm 30 minutes off");
        double at = 1800 - Metoc.WarningMinutes(storm[0].Key) * 60;
        Check(Metoc.DueWarning(now, at + 2, storm, warned, out var b, out var a) == storm[0] && a.Thunder, "SW05's warning at minute " + (at / 60).ToString("0.0"));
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
