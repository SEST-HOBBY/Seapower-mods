using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Sest.RuntimeFixes;

// Moving zoned weather for missions that are not Dynamic Campaign Mod
// battles (runtime/MissionWeatherRules.cs, compiled in), under Mono, no Unity:
// fronts made from a mission's timed weather cross the map centre at the
// trigger's minute and move on with the flow; showers, thunder cells and fog
// banks cover the share of the map the day's weather gives; the same seed
// gives the same weather, a save rebuilds it on its original timeline; the
// forecast timetable for any point; the forecaster's outlook; the cost.
//   mono MissionWeatherTests.exe
static class MissionWeatherTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static ViewWeather W(int ss, string wind, string clouds, bool rain = false, bool thunder = false, bool snow = false, bool fog = false) =>
        new ViewWeather { SeaState = ss, Wind = wind, Clouds = clouds, Rain = rain, Lightning = thunder, Snow = snow, Fog = fog };

    static MissionWeatherSpec SW01(int seed, MissionWeatherRegime regime = default)
    {
        var s = new MissionWeatherSpec { CentreLat = -10.0, CentreLon = 132.4, Baseline = W(2, "SE", "Scattered_1"), Seed = seed, Regime = regime.Source == null ? MissionWeatherRegime.None : regime };
        s.Changes.Add(new ScriptedWeather { AtSeconds = 1080, Name = "Event Squall", Rain = true, Clouds = "Broken_2", SeaState = 3 });
        s.Changes.Add(new ScriptedWeather { AtSeconds = 2040, Name = "Event SquallClears", Rain = false, Clouds = "Scattered_1", SeaState = 2 });
        return s;
    }

    static void Main()
    {
        Fronts();
        Seeds();
        Cells();
        Outlook();
        Saves();
        SouthernWatch05();
        Index();
        StoryEvents();
        Sight();
        Radar();
        FrameAndIni();
        Map();
        Cost();
        Console.WriteLine("Mission weather: " + checks + " checks passed (fronts cross the centre at the trigger's minute and move with the flow, bands, " +
                          "per-point timetables, seeds, shower/thunder/fog cover against the day's weather, the opening weather kept, outlook words, " +
                          "save round trip on the original timeline, Southern Watch 01 and 05, the cell index against every cell, story events " +
                          "and later fronts, lines of sight through rain, fog and storm cloud, radar rain fade and clutter by band (ITU-R P.838-3), " +
                          "the game's tile frame and [Environment] weather, the tactical map's picture and readout, cost); no Unity, no PC gameplay claim.");
    }

    // 1. Fronts and bands.
    static void Fronts()
    {
        var f = new MissionWeatherField(SW01(7));
        Check(f.Fronts.Count == 2, "two fronts from two timed changes");
        Check(Math.Abs(MissionWeatherField.Norm(f.TowardDeg - 315 + 180) - 180) <= 20.001, "the flow carries weather from the SE wind toward the NW, within 20 degrees: " + f.TowardDeg);
        Check(f.SpeedKn >= 12 * 0.85 - 1e-9 && f.SpeedKn <= 12 * 1.15 + 1e-9, "sea state 2's 5 kn: the 12 kn floor, varied 15 %: " + f.SpeedKn);
        var b = f.Spec.Baseline;
        Check(!f.At(0, 0, 1079, b, out _).Rain && f.At(0, 0, 1081, b, out _).Rain && f.At(0, 0, 1081, b, out _).SeaState == 3, "the squall reaches the centre at minute 18");
        Check(!f.At(0, 0, 2041, b, out string why).Rain && f.At(0, 0, 2041, b, out _).SeaState == 2, "and clears it at minute 34: " + why);
        // 20 nm downwind it comes later, 20 nm upwind earlier.
        double rad = f.TowardDeg * Math.PI / 180, de = 20 * Math.Sin(rad), dn = 20 * Math.Cos(rad);
        double lag = 20 / f.SpeedKn * 3600;
        Check(!f.At(de, dn, 1080 + lag - 5, b, out _).Rain && f.At(de, dn, 1080 + lag + 5, b, out _).Rain, "20 nm downwind the squall arrives " + (lag / 60).ToString("0") + " min later");
        Check(f.At(-de, -dn, 1080 - lag + 5, b, out _).Rain && !f.At(-de, -dn, 1080 - lag - 5, b, out _).Rain, "20 nm upwind it arrives as much earlier");
        // Across the flow, the same time as the centre.
        Check(f.At(dn, -de, 1081, b, out _).Rain && !f.At(dn, -de, 1079, b, out _).Rain, "along the front line, the same minute as the centre");
        // The band's width is the time between the changes times the speed.
        double width = (2040 - 1080) / 3600.0 * f.SpeedKn;
        int wet = 0;
        for (double x = -60; x <= 60; x += 1) if (f.At(x * Math.Sin(rad), x * Math.Cos(rad), 3000, b, out _).Rain) wet++;
        Check(Math.Abs(wet - width) <= 2, "at minute 50 the rain band is " + wet + " nm wide (" + width.ToString("0.0") + " nm expected)");
        // The forecast timetable for a point.
        var arr = f.ArrivalsAt(de, dn);
        Check(arr.Count == 2 && Math.Abs(arr[0].AtSeconds - (1080 + lag)) < 1e-6 && arr[0].Rain == true && arr[1].Rain == false && arr[0].Name == "Event Squall", "arrivals 20 nm downwind");
        // A baseline changed by an untimed trigger (fog) holds where no front sets it.
        var fogged = b; fogged.Fog = true;
        Check(f.At(0, 0, 100, fogged, out _).Fog, "the baseline as it stands");
        // Clouds pass through: the view keeps the mission's own sky.
        Check(f.At(0, 0, 1500, b, out _).Clouds == "Scattered_1", "clouds pass through");
        // A change that sets only clouds is no front.
        var s2 = SW01(7); s2.Changes.Add(new ScriptedWeather { AtSeconds = 500, Clouds = "Overcast", Name = "sky" });
        Check(new MissionWeatherField(s2).Fronts.Count == 2, "a clouds-only change is left to the trigger");
    }

    // 2. The seed decides everything, and only it.
    static void Seeds()
    {
        var reg = new MissionWeatherRegime { Rain = 0.3, Thunder = 0.1, Fog = 0, Source = "test" };
        var a = new MissionWeatherField(SW01(11, reg));
        var a2 = new MissionWeatherField(SW01(11, reg));
        var c = new MissionWeatherField(SW01(12, reg));
        Check(a.TowardDeg == a2.TowardDeg && a.SpeedKn == a2.SpeedKn && a.Cells.Count == a2.Cells.Count, "same seed, same flow and cells");
        bool same = true, differs = false;
        for (int i = 0; i < 400; i++)
        {
            double x = (i % 20 - 10) * 8, y = (i / 20 - 10) * 8, t = i * 13;
            var w1 = a.At(x, y, t, a.Spec.Baseline, out _); var w2 = a2.At(x, y, t, a2.Spec.Baseline, out _); var w3 = c.At(x, y, t, c.Spec.Baseline, out _);
            same &= w1.Equals(w2);
            differs |= !w1.Equals(w3);
        }
        Check(same, "same seed, same weather at 400 points and times");
        Check(differs && a.TowardDeg != c.TowardDeg, "another seed, other weather");
    }

    // 3. Cells: cover matches the day's weather and the cloud, the opening holds.
    static void Cells()
    {
        var reg = new MissionWeatherRegime { Rain = 0.3, Thunder = 0.1, Fog = 0.05, Source = "test" };
        var s = SW01(21, reg);
        s.Baseline = W(3, "SE", "Overcast");
        s.Changes.Clear();
        var f = new MissionWeatherField(s);
        Check(Math.Abs(f.ShowerCover - 0.3) < 1e-9 && Math.Abs(f.ThunderShare - 1 / 3.0) < 1e-9 && Math.Abs(f.FogCover - 0.05) < 1e-9, "overcast: cover = the day's rain; thunder a third; fog in full under 12 kn (SS3 8.5 kn): " + f.FogCover);
        var windy = SW01(21, reg); windy.Baseline = W(5, "SE", "Overcast"); windy.Changes.Clear();
        Check(Math.Abs(new MissionWeatherField(windy).FogCover - 0.05 * (24 - 19) / 12.0) < 1e-9, "fog fades from 12 to 24 kn (SS5 19 kn)");
        int n = 0, rain = 0, thunder = 0;
        foreach (double t in new[] { 600.0, 1800, 3600, 5400, 9000, 14000, 20000, 30000 })
            for (double x = -60; x <= 60; x += 6)
                for (double y = -60; y <= 60; y += 6)
                {
                    var w = f.At(x, y, t, s.Baseline, out _);
                    n++;
                    if (w.Rain) rain++;
                    if (w.Lightning) thunder++;
                }
        double share = rain / (double)n;
        Check(share > 0.18 && share < 0.42, "rain at " + (share * 100).ToString("0") + " % of " + n + " samples (30 % cover)");
        Check(thunder > 0 && thunder < rain * 0.5, "thunder at " + thunder + " of the " + rain + " wet samples (cores of a third of the cells)");
        Check(!f.At(0, 0, 0, s.Baseline, out _).Rain, "the map centre opens with the mission's own weather");
        var th = f.At(0, 0, 0, s.Baseline, out _);
        // A thunder core raises the sea one state.
        bool raised = false;
        for (double t = 0; t < 20000 && !raised; t += 120)
            for (double x = -40; x <= 40 && !raised; x += 4)
            {
                var w = f.At(x, 0, t, s.Baseline, out _);
                if (w.Lightning) raised = w.SeaState == 4 && w.Rain;
            }
        Check(raised, "a thunder core: rain, lightning and sea state 3 to 4");
        // Cloud scales cover; clear sky has none.
        s.Baseline = W(3, "SE", "Clear");
        Check(new MissionWeatherField(s).ShowerCover == 0 && new MissionWeatherField(s).Cells.All(c => c.Kind == MissionCellKind.Fog), "no showers under a clear sky (fog banks may form)");
        s.Baseline = W(3, "SE", "Scattered_1");
        Check(Math.Abs(new MissionWeatherField(s).ShowerCover - 0.075) < 1e-9, "scattered: a quarter of the day's rain");
        // A wet mission gets thunder cells only.
        s.Baseline = W(4, "SE", "Overcast", rain: true);
        var wet = new MissionWeatherField(s);
        Check(Math.Abs(wet.ShowerCover - 0.1) < 1e-9 && wet.ThunderShare == 1 && wet.Cells.All(c => c.Kind == MissionCellKind.Thunder), "a mission that starts in rain: thunder cells at the day's thunder share");
        // Fog banks in light wind.
        s.Baseline = W(1, "E", "Broken");
        var foggy = new MissionWeatherField(s);
        Check(Math.Abs(foggy.FogCover - 0.05) < 1e-9 && foggy.Cells.Any(c => c.Kind == MissionCellKind.Fog), "fog banks at the day's fog share in light wind");
        // No day's weather: fronts only.
        var none = SW01(3);
        none.Baseline = W(3, "SE", "Overcast");
        Check(new MissionWeatherField(none).Cells.Count == 0, "without the day's weather, fronts only");
        // Cells for later hours are made as the clock reaches them.
        var later = new MissionWeatherField(SW01(5, reg));
        int before = later.Cells.Count;
        later.At(0, 0, 7 * 3600, later.Spec.Baseline, out _);
        Check(later.Cells.Count > before, "cells for hour 7 made when the clock gets there (" + before + " to " + later.Cells.Count + ")");
    }

    // 4. The forecaster's words.
    static void Outlook()
    {
        var s = SW01(9, new MissionWeatherRegime { Rain = 0.3, Thunder = 0.1, Fog = 0, Source = "test" });
        s.Baseline = W(3, "SE", "Overcast");
        var f = new MissionWeatherField(s);
        string o = f.Outlook();
        Check(o.StartsWith("Showers about, moving N", StringComparison.Ordinal) && o.Contains(" kt: rain about 1 hour in 3 at any spot, some with thunder."), "outlook: " + o);
        s.Baseline = W(3, "SE", "Clear");
        Check(new MissionWeatherField(s).Outlook() == "", "no cells, no outlook");
        s.Baseline = W(1, "E", "Scattered_2");
        s.Regime = new MissionWeatherRegime { Rain = 0.05, Thunder = 0, Fog = 0.1, Source = "test" };
        string o2 = new MissionWeatherField(s).Outlook();
        Check(o2 == "Fog banks drifting in the light winds." || o2.EndsWith("Fog banks drifting in the light winds.", StringComparison.Ordinal), "fog outlook: " + o2);
        Check(new MissionWeatherField(SW01(1)).Summary().Contains("2 fronts") && new MissionWeatherField(SW01(1)).Summary().Contains("no day's weather"), "summary");
    }

    // 5. A save: the field written as the game's ini section, read back, on the original timeline.
    static void Saves()
    {
        var reg = new MissionWeatherRegime { Rain = 0.25, Thunder = 0.08, Fog = 0.02, Source = "Dynamic Campaign Mod weather (GCO world climate)" };
        var s = SW01(77, reg);
        s.Baseline = W(3, "SE", "Broken");
        var f = new MissionWeatherField(s);
        var kv = MissionWeatherSave.Write(f, 1500);
        var d = kv.ToDictionary(p => p.Key, p => p.Value);
        Check(d["Format"] == "1" && d["Fronts"] == "2" && d["Front1"].StartsWith("Event Squall|1080|sea=3;wind=;rain=1;", StringComparison.Ordinal), "the section: " + d["Front1"]);
        var back = MissionWeatherSave.Read(k => d.TryGetValue(k, out var v) ? v : "", out double offset, out string error);
        Check(back != null && error == null && offset == 1500, "read back: " + error);
        // The baseline by then may differ (an untimed trigger): the field must not.
        var g = new MissionWeatherField(back);
        Check(g.TowardDeg == f.TowardDeg && g.SpeedKn == f.SpeedKn && g.ShowerCover == f.ShowerCover && g.ThunderShare == f.ThunderShare && g.FogCover == f.FogCover, "the flow and covers as saved");
        bool same = true;
        for (int i = 0; i < 300; i++)
        {
            double x = (i % 15 - 7) * 9, y = (i / 15 - 10) * 7, t = 1500 + i * 21;
            same &= f.At(x, y, t, s.Baseline, out _).Equals(g.At(x, y, (t - 1500) + offset, back.Baseline, out _));
        }
        Check(same, "the same weather at 300 points after the reload (new clock + Offset)");
        Check(MissionWeatherSave.Read(k => "", out _, out error) == null && error.StartsWith("no ", StringComparison.Ordinal), "no section: " + error);
        var d2 = new Dictionary<string, string>(d) { ["Format"] = "2" };
        Check(MissionWeatherSave.Read(k => d2.TryGetValue(k, out var v) ? v : "", out _, out error) == null && error.Contains("format 2"), "another format: " + error);
        var d3 = new Dictionary<string, string>(d) { ["Front2"] = "x|y|z" };
        Check(MissionWeatherSave.Read(k => d3.TryGetValue(k, out var v) ? v : "", out _, out error) == null && error.StartsWith("Front2", StringComparison.Ordinal), "a broken front: " + error);
        var d4 = new Dictionary<string, string>(d) { ["Baseline"] = "sea=x" };
        Check(MissionWeatherSave.Read(k => d4.TryGetValue(k, out var v) ? v : "", out _, out error) == null, "a broken baseline");
    }

    // 6. Southern Watch 05 (2 Nov, 14:10, SS4 SE overcast dry; storm at 1800 s).
    static void SouthernWatch05()
    {
        var s = new MissionWeatherSpec { CentreLat = -9, CentreLon = 131, Baseline = W(4, "SE", "Overcast"), Seed = 5,
                                         Regime = new MissionWeatherRegime { Rain = 0.3, Thunder = 0.08, Fog = 0.01, Source = "test" } };
        s.Changes.Add(new ScriptedWeather { AtSeconds = 1800, Name = "Event Thunderstorm", Rain = true, Thunder = true });
        var f = new MissionWeatherField(s);
        Check(f.SpeedKn >= 12 * 0.85 - 1e-9 && f.SpeedKn <= 12 * 1.15 + 1e-9, "SS4 (13.5 kn, 0.8 of it under the 12 kn floor): flow " + f.SpeedKn.ToString("0.0") + " kn");
        var c = f.At(0, 0, 1801, s.Baseline, out _);
        Check(c.Rain && c.Lightning, "the storm over the centre at minute 30");
        double rad = f.TowardDeg * Math.PI / 180;
        var ahead = f.At(30 * Math.Sin(rad), 30 * Math.Cos(rad), 1801, s.Baseline, out string why);
        Check(!ahead.Lightning || why.Contains("thunderstorm cell"), "30 nm downwind the storm line has not arrived: " + why);
        Check(f.ArrivalsAt(30 * Math.Sin(rad), 30 * Math.Cos(rad))[0].AtSeconds > 1800 + 3600, "it arrives there more than an hour later");
    }


    // 7. The cell index finds exactly what a look at every cell finds.
    static void Index()
    {
        var s = SW01(31, new MissionWeatherRegime { Rain = 0.45, Thunder = 0.2, Fog = 0.1, Source = "test" });
        s.Baseline = W(1, "SE", "Overcast");
        var f = new MissionWeatherField(s);
        f.Prepare(7 * 3600);
        int covered = 0, mismatched = 0;
        for (int i = 0; i < 4000; i++)
        {
            double e = (i % 80 - 40) * 2.7, n = (i / 80 - 25) * 2.9, t = i * 6.1;
            var p = f.Probe(e, n, t, s.Baseline);
            bool any = f.Cells.Any(c => f.Covers(c, e, n, t, out _));
            if (any) covered++;
            if (any != p.InCell) mismatched++;
        }
        Check(mismatched == 0 && covered > 200, "the index finds a cell exactly where one covers the point (" + covered + " of 4000 covered, " + mismatched + " differ)");
        Check(f.PreparedUntil >= 7 * 3600, "cells prepared to hour 7");
    }

    // 8. Story events (a Set Weather trigger that is not time-only) hold
    // everywhere at once and win over fronts that crossed the centre before
    // them; a timed trigger enabled later becomes a front.
    static void StoryEvents()
    {
        var f = new MissionWeatherField(SW01(7));
        var b = f.Spec.Baseline;
        double rad = f.TowardDeg * Math.PI / 180, de = 40 * Math.Sin(rad), dn = 40 * Math.Cos(rad), lag = 40 / f.SpeedKn * 3600;
        // The squall (minute 18) has crossed the centre but not reached 40 nm downwind when a story event ends the rain at minute 25.
        Check(f.AddInstant(new ScriptedWeather { AtSeconds = 1500, Name = "Story Clear", Rain = false, SeaState = 1 }), "a story event taken in");
        Check(!f.At(0, 0, 1501, b, out _).Rain && f.At(0, 0, 1501, b, out _).SeaState == 1, "the story event clears the centre at once");
        Check(!f.At(de, dn, 1080 + lag + 60, b, out _).Rain && f.At(de, dn, 1080 + lag + 60, b, out _).SeaState == 1, "the squall that crossed the centre before it no longer brings rain downwind");
        Check(f.At(0, 0, 1499, b, out _).Rain, "before the event the squall still rains on the centre");
        var left = f.ArrivalsAt(de, dn);
        Check(left.Count == 1 && left[0].Name == "Event SquallClears" && left[0].Id == "Event SquallClears@2040", "the timetable downwind drops the overruled squall and keeps the later clearing, under its own key");
        Check(!f.AddInstant(new ScriptedWeather { AtSeconds = 1600, Clouds = "Overcast" }), "a story event that only sets clouds stays the game's (whole map)");
        Check(f.AddFront(new ScriptedWeather { AtSeconds = 3000, Name = "Late Front", Fog = true }) && f.Fronts.Count == 3 && f.Fronts[2].AtSeconds == 3000, "a timed trigger enabled later becomes a front in time order");
        Check(f.At(0, 0, 3001, b, out _).Fog && !f.At(de, dn, 3001, b, out _).Fog, "it crosses the centre at its minute and moves on");
        var save = MissionWeatherSave.Write(f, 1700);
        var d = save.ToDictionary(k => k.Key, k => k.Value);
        var back = MissionWeatherSave.Read(k => d.TryGetValue(k, out var v) ? v : "", out double offset, out string error);
        Check(back != null && back.Instants.Count == 1 && back.Changes.Count == 3 && offset == 1700, "story events and the late front saved: " + error);
        var g = new MissionWeatherField(back);
        Check(!g.At(de, dn, 1080 + lag + 60, b, out _).Rain && g.At(0, 0, 3001, b, out _).Fog, "and rebuilt the same after a load");
        d.Remove("Instants");
        Check(MissionWeatherSave.Read(k => d.TryGetValue(k, out var v) ? v : "", out _, out _)?.Instants.Count == 0, "a section without story events reads with none");
    }

    // 9. Lines of sight: rain, fog and storm cloud between two points.
    static void Sight()
    {
        var s = SW01(5);
        s.Changes.Clear();
        s.Baseline = W(3, "W", "Broken");
        var f = new MissionWeatherField(s);
        var b = s.Baseline;
        var clear = f.Optical(-20, 0, 15, 20, 0, 15, 600, b);
        Check(!clear.Rain && !clear.Fog && clear.CloudFactor == 1 && clear.Samples == 21, "no cells, no fronts: a clear line (21 samples over 40 nm)");
        // A thunderstorm cell placed by hand across the middle of the line.
        var g = new MissionWeatherField(new MissionWeatherSpec { CentreLat = 0, CentreLon = 0, Baseline = b, Seed = 5, ShowerCover = 0, FogCover = 0, TowardDeg = 90, SpeedKn = 12 });
        g.Cells.Add(new MissionCell { Kind = MissionCellKind.Thunder, BornSeconds = 0, LifeSeconds = 7200, EastNm = 0, NorthNm = 10, RadiusNm = 6, SpeedFactor = 1 });
        g.Rebuild();
        var through = g.Optical(-30, 10, 15, 30, 10, 15, 1800, b);
        Check(through.Rain && through.HeavyRain && through.CloudFactor == 1, "a ship behind the storm from another ship: rain and heavy rain on the line, no cloud at sea level");
        var beside = g.Optical(-30, -10, 15, 30, -10, 15, 1800, b);
        Check(!beside.Rain, "20 nm to the side the line is clear");
        var air = g.Optical(-30, 10, 6000, 30, 10, 6000, 1800, b);
        Check(!air.Rain && air.CloudFactor == 0.001, "two aircraft at 6,000 m with the storm between them: thunderstorm cloud (x0.001)");
        var over = g.Optical(-30, 10, 13000, 30, 10, 13000, 1800, b);
        Check(over.CloudFactor == 1, "above its 12,000 m top the line is clear");
        var inside = g.Optical(6, 10, 3000, 30, 10, 3000, 1800, b);
        Check(inside.CloudFactor == 0.001, "an aircraft inside the storm's cloud is in it");
        g.Cells[0] = new MissionCell { Kind = MissionCellKind.Shower, BornSeconds = 0, LifeSeconds = 7200, EastNm = 0, NorthNm = 10, RadiusNm = 6, SpeedFactor = 1 };
        g.Rebuild();
        Check(g.Optical(-30, 10, 3000, 30, 10, 3000, 1800, b).CloudFactor == 0.25 && !g.Optical(-30, 10, 15, 30, 10, 15, 1800, b).HeavyRain, "a shower: x0.25 cloud, rain but not heavy");
    }

    // 10. Radar: ITU-R P.838-3 rain fade by band, clutter, sea clutter.
    static void Radar()
    {
        Check(Math.Abs(ZoneSensorRules.RainDbPerKm(10, 10) - 0.01217 * Math.Pow(10, 1.2571)) < 1e-9, "10 GHz, 10 mm/h: k R^alpha from the table (" + ZoneSensorRules.RainDbPerKm(10, 10).ToString("0.000") + " dB/km)");
        Check(ZoneSensorRules.RainDbPerKm(3, 10) < 0.003 && ZoneSensorRules.RainDbPerKm(35, 10) > 2.5, "S band hardly fades in 10 mm/h, Ka band loses over 2.5 dB/km");
        Check(ZoneSensorRules.RainDbPerKm(0.4, 50) == 0 && ZoneSensorRules.RainDbPerKm(double.NaN, 50) == 0 && ZoneSensorRules.RainDbPerKm(10, 0) == 0, "UHF, unknown and dry: no fade");
        double prev = 0; bool rising = true;
        foreach (double fq in new[] { 1.0, 2, 3, 5, 8, 9.4, 10, 15, 20, 35, 40 }) { double y = ZoneSensorRules.RainDbPerKm(fq, 20); rising &= y >= prev * 0.99; prev = y; }
        Check(rising, "fade grows with frequency across the table (20 mm/h)");
        Check(Math.Abs(ZoneSensorRules.GHz(0.0319) - 9.40) < 0.01, "a 3.19 cm wavelength is 9.4 GHz");
        Check(ZoneSensorRules.FadeFactor(40) == 0.1 && ZoneSensorRules.FadeFactor(0) == 1, "40 dB two-way: a tenth of the range");
        Check(ZoneSensorRules.ClutterFactor(3, 40) > 0.9 && ZoneSensorRules.ClutterFactor(10, 40) < 0.7 && ZoneSensorRules.ClutterFactor(35, 1000) == ZoneSensorRules.ClutterFloor, "rain clutter: S band hardly, X band a third, never under 0.3");
        Check(Math.Abs(ZoneSensorRules.SeaClutterCorrection(5, 2) - 0.9 / 0.75) < 1e-9 && Math.Abs(ZoneSensorRules.SeaClutterCorrection(5, 1) - 1 / 0.75) < 1e-9 && ZoneSensorRules.SeaClutterCorrection(12, 12) == 1, "sea clutter from the target sea state (5 on the map: x1.2 at 2, x1.33 at 1)");
        // Through a thunderstorm cell at X band vs S band.
        var b = W(3, "W", "Broken");
        var g = new MissionWeatherField(new MissionWeatherSpec { CentreLat = 0, CentreLon = 0, Baseline = b, Seed = 5, ShowerCover = 0, FogCover = 0, TowardDeg = 90, SpeedKn = 12 });
        g.Cells.Add(new MissionCell { Kind = MissionCellKind.Thunder, BornSeconds = 0, LifeSeconds = 7200, EastNm = -6, NorthNm = 0, RadiusNm = 7, SpeedFactor = 1 });
        g.Rebuild();
        double x = g.RadarLossDb(-30, 0, 20, 30, 0, 20, 1800, b, 9.4, out double rainAtTarget);
        double sb = g.RadarLossDb(-30, 0, 20, 30, 0, 20, 1800, b, 3.0, out _);
        Check(x > 15 && sb < 1.5 && rainAtTarget == 0, "through the storm: X band " + x.ToString("0.0") + " dB two-way, S band " + sb.ToString("0.00") + " dB; the target beyond is dry");
        double xf = ZoneSensorRules.RadarFactor(9.4, x, 0);
        Check(xf < 0.4, "an X band radar sees a ship behind the storm at under 40 % of its range (" + (xf * 100).ToString("0") + " %)");
        g.RadarLossDb(-30, 0, 20, 0, 0, 20, 1800, b, 9.4, out double inRain);
        Check(inRain > 25, "a ship inside the storm's core sits in heavy rain (" + inRain.ToString("0") + " mm/h)");
        Check(g.RadarLossDb(-30, 0, 9000, 30, 0, 9000, 1800, b, 9.4, out _) == 0, "two aircraft above the liquid rain (5,000 m): no fade");
    }

    // 11. The game's tile frame (equirectangular 0.2-degree tiles of 330.71396
    // Unity units) and a mission's [Environment] weather as the game reads it.
    static void FrameAndIni()
    {
        // Map centre at 10S 132.4E: tile x = (132.4 + 180 - 0.00833) / 0.2, y = (89.99167 + 10) / 0.2.
        double tx = (132.4 + 180 - 0.008333333767950535) / 0.2, ty = (89.99166666623205 + 10.0) / 0.2;
        // The floating origin on the tile the centre is in: its local position.
        double tileX = tx, tileY = ty;
        double localX = 330.71396 * (tx - Math.Floor(tileX) - 0.5), localZ = -330.71396 * (ty - Math.Floor(tileY) - 0.5);
        MissionWeatherFrame.Centre(localX, localZ, tileX, tileY, out double cx, out double cy);
        Check(Math.Abs(cx - tx) < 1e-9 && Math.Abs(cy - ty) < 1e-9, "the centre's global tile from its local position");
        MissionWeatherFrame.Offset(localX + 330.71396, 10, localZ + 2 * 330.71396, tileX, tileY, cx, cy, out double e, out double n, out double h);
        Check(Math.Abs(e - 12) < 1e-6 && Math.Abs(n - 24) < 1e-6 && Math.Abs(h - 672.000656) < 1e-6, "one tile east, two north (+z): 12 nm E, 24 nm N; 10 units up is 672 m");
        // The origin moves three tiles east: the same place has new local coordinates, the same offset.
        MissionWeatherFrame.Offset(localX + 330.71396 - 3 * 330.71396, 10, localZ + 2 * 330.71396, tileX + 3, tileY, cx, cy, out double e2, out double n2, out _);
        Check(Math.Abs(e2 - e) < 1e-6 && Math.Abs(n2 - n) < 1e-6, "the frame survives a floating-origin shift");
        Check(Math.Abs(12 * 0.036285132 * 330.71396 / 12 - 12) < 0.001, "12 nm a tile is the game's own 0.036285132 nm a unit");
        MissionWeatherFrame.Offset(0, 0, 0, 0.5, 400, 1799.5, 400, out double across, out _, out _);
        Check(Math.Abs(across - 12) < 1e-6, "across 180 degrees the shorter way (12 nm, not 21,588)");
        // Local is Offset's inverse (the map layer draws field points through it).
        bool round = true;
        foreach (var (pe, pn, ox) in new[] { (0.0, 0.0, 0.0), (37.5, -120.25, 0.0), (-250.0, 80.0, 3.0), (12.0, 24.0, -7.0) })
        {
            MissionWeatherFrame.Local(pe, pn, tileX + ox, tileY - ox, cx, cy, out double lx, out double lz);
            MissionWeatherFrame.Offset(lx, 0, lz, tileX + ox, tileY - ox, cx, cy, out double re, out double rn, out _);
            round &= Math.Abs(re - pe) < 1e-6 && Math.Abs(rn - pn) < 1e-6;
        }
        MissionWeatherFrame.Local(12, 0, 0.5, 400, 1799.5, 400, out double wrapX, out _);
        Check(round && Math.Abs(wrapX) < 1e-6, "field points back to local positions (and across 180 degrees the shorter way)");

        string Ini(Dictionary<string, string> d, string k) => d.TryGetValue(k, out var v) ? v : "";
        var sw05 = new Dictionary<string, string> { ["SeaState"] = "4", ["WindDirection"] = "se", ["Clouds"] = "overcast", ["Weather"] = "Rain, Thunderstorm" };
        var b = MissionWeatherSave.Baseline(k => Ini(sw05, k));
        Check(b.SeaState == 4 && b.Wind == "SE" && b.Clouds == "Overcast" && b.Rain && b.Lightning && !b.Fog && !b.Snow, "[Environment] read as the game reads it: " + b);
        var none = MissionWeatherSave.Baseline(k => "");
        Check(none.SeaState == 4 && none.Wind == "N" && none.Clouds == "Clear" && !none.Rain, "missing keys: the game's defaults (sea state 4, N, clear)");
        var fogless = MissionWeatherSave.Baseline(k => Ini(new Dictionary<string, string> { ["Weather"] = "Fog", ["FogAmount"] = "0" }, k));
        Check(!fogless.Fog, "Fog with FogAmount 0 is no fog");
        Check(!MissionWeatherSave.Baseline(k => Ini(new Dictionary<string, string> { ["Weather"] = "rain" }, k)).Rain, "Weather tokens are case-sensitive in the game (rain is not Rain)");
    }

    // 13. The tactical map's picture and readout (MissionWeatherMapRules).
    static void Map()
    {
        var b = W(3, "W", "Broken");
        MissionWeatherField Field()
        {
            var spec = new MissionWeatherSpec { CentreLat = 0, CentreLon = 0, Baseline = b, Seed = 5, ShowerCover = 0, FogCover = 0, TowardDeg = 90, SpeedKn = 12 };
            spec.Changes.Add(new ScriptedWeather { AtSeconds = 1800, Name = "Event Squall", Rain = true, Thunder = true, SeaState = 5 });
            var f = new MissionWeatherField(spec);
            f.Cells.Add(new MissionCell { Kind = MissionCellKind.Thunder, BornSeconds = 0, LifeSeconds = 7200, EastNm = 0, NorthNm = 10, RadiusNm = 6, SpeedFactor = 1 });
            f.Cells.Add(new MissionCell { Kind = MissionCellKind.Shower, BornSeconds = 0, LifeSeconds = 7200, EastNm = 20, NorthNm = -10, RadiusNm = 4, SpeedFactor = 1 });
            f.Cells.Add(new MissionCell { Kind = MissionCellKind.Fog, BornSeconds = 0, LifeSeconds = 7200, EastNm = -20, NorthNm = -10, RadiusNm = 8, SpeedFactor = 0.3 });
            f.Cells.Add(new MissionCell { Kind = MissionCellKind.Shower, BornSeconds = 0, LifeSeconds = 7200, EastNm = 300, NorthNm = 0, RadiusNm = 5, SpeedFactor = 1 });
            f.Rebuild();
            return f;
        }
        var g = Field();
        var p = MissionWeatherMapRules.Picture(g, 1800, -40, -40, 40, 40);
        Check(p.Thunderstorms == 1 && p.Showers == 1 && p.Fog == 1 && p.Fronts == 1 && p.LeftOut == 0, "in view: a thunderstorm, a shower, a fog bank and the squall line; the shower 300 nm off is not drawn");
        var storm = p.Shapes.First(s => s.Kind == MapShapeKind.Thunder);
        var core = p.Shapes.First(s => s.Kind == MapShapeKind.ThunderCore);
        double Dist(double[] q, double e, double n) => Math.Sqrt((q[0] - e) * (q[0] - e) + (q[1] - n) * (q[1] - n));
        Check(storm.Closed && storm.Points.Count == MissionWeatherMapRules.RingSegments && storm.Points.All(q => Math.Abs(Dist(q, 6, 10) - 6) < 1e-9), "the storm drawn where it has drifted (6 nm east in 30 min at 12 kn), at its 6 nm radius");
        Check(core.Points.All(q => Math.Abs(Dist(q, 6, 10) - 3.6) < 1e-9), "its core (depth 0.4 and more) at 3.6 nm");
        int Ix(MapShapeKind k) => p.Shapes.FindIndex(s => s.Kind == k);
        Check(Ix(MapShapeKind.Fog) < Ix(MapShapeKind.Shower) && Ix(MapShapeKind.Shower) < Ix(MapShapeKind.Thunder) && Ix(MapShapeKind.Thunder) < Ix(MapShapeKind.ThunderCore), "fog under showers under thunderstorms, the core on top");
        var front = p.Shapes.First(s => s.Kind == MapShapeKind.Front);
        Check(front.Points.All(q => Math.Abs(q[0]) < 1e-9) && front.Points.Min(q => q[1]) <= -40 && front.Points.Max(q => q[1]) >= 40, "the squall line at the centre at minute 30, across the flow, through the whole view");
        var pips = p.Shapes.Where(s => s.Kind == MapShapeKind.FrontPips).ToList();
        Check(pips.Count == MissionWeatherMapRules.LineSamples / 2 && pips.All(q => q.Closed && q.Points.Count == 3 && q.Points[1][0] > 1 && Math.Abs(q.Points[0][0]) < 1e-9), "pips on its leading side, pointing east where it goes");
        var ahead = p.Shapes.First(s => s.Kind == MapShapeKind.FrontAhead);
        Check(ahead.Points.All(q => Math.Abs(q[0] - 12) < 1e-9), "where it will be in an hour: 12 nm on");
        var label = p.Labels.First(l => l.Kind == MapShapeKind.Front);
        Check(label.Text == "Front: thunderstorms, rain, sea state 5\nmoving E at 12 kn" && Math.Abs(label.EastNm) < 1e-9 && Math.Abs(label.NorthNm) < 1e-9, "its label where it crosses the view's middle: " + label.Text.Replace("\n", " / "));
        Check(p.Labels.Any(l => l.Kind == MapShapeKind.FrontAhead && l.Text == "+1 h"), "the hour-ahead line says so");
        var early = MissionWeatherMapRules.Picture(g, 1800 - 5 * 3600, -40, -40, 40, 40);
        Check(early.Fronts == 0 && early.Shapes.Count(s => s.Kind == MapShapeKind.FrontAhead) == 1 && early.Thunderstorms == 0, "five hours before, the line is 60 nm off; its hour-ahead line (48 nm) shows; no cell is alive yet");
        // A later whole-map change that undoes all the front sets: nothing left to draw.
        g.AddInstant(new ScriptedWeather { AtSeconds = 2000, Name = "Event Calm", Rain = false, Thunder = false, SeaState = 3 });
        Check(MissionWeatherMapRules.Picture(g, 2100, -40, -40, 40, 40).Fronts == 0, "a front a later trigger fully overrules is not drawn");

        // The cap: thunderstorms first, nearest first.
        var many = Field();
        for (int i = 0; i < 500; i++)
            many.Cells.Add(new MissionCell { Kind = MissionCellKind.Shower, BornSeconds = 0, LifeSeconds = 7200, EastNm = -30 + (i % 25) * 2.5, NorthNm = -30 + (i / 25) * 3, RadiusNm = 2, SpeedFactor = 1 });
        many.Rebuild();
        var capped = MissionWeatherMapRules.Picture(many, 1800, -40, -40, 40, 40);
        Check(capped.Thunderstorms == 1 && capped.Showers + capped.Fog + capped.Thunderstorms == MissionWeatherMapRules.MaxRings && capped.LeftOut == 503 - MissionWeatherMapRules.MaxRings && capped.Fog == 0,
              "at most " + MissionWeatherMapRules.MaxRings + " rings, the thunderstorm kept (" + capped.LeftOut + " left out)");

        // The readout.
        var h = Field();
        string core1 = MissionWeatherMapRules.Hover(h, 1800, 6, 10, b);
        Check(core1 != null && core1.StartsWith("Thunderstorm core\n", StringComparison.Ordinal) && core1.Contains("rain 55 mm/h, lightning, cloud to 12,000 m, sea state 4") &&
              core1.Contains("Radar fade here, two-way: X band 6.9 dB a nm, S band 0.07 dB a nm") && core1.Contains("Visual and IR below 1,067 m: x0.3") && core1.Contains("Through its cloud (1,067 to 12,000 m): x0.001") &&
              core1.Contains("Next front here in 30 min: thunderstorms, rain, sea state 5"), "under the storm's centre:\n" + core1);
        Check(MissionWeatherMapRules.Hover(h, 1000, 30, -30, b) == null, "clear water ahead of the front: no readout");
        string near = MissionWeatherMapRules.Hover(h, 1800, 2, -30, b);
        Check(near != null && near.StartsWith("Front 2 nm away\n", StringComparison.Ordinal), "2 nm ahead of the squall line: " + near?.Replace("\n", " / "));
        string behind = MissionWeatherMapRules.Hover(h, 1800 + 600, -30, -30, b);
        Check(behind != null && behind.StartsWith("Rain\n", StringComparison.Ordinal) && behind.Contains("rain 12 mm/h, lightning") && behind.Contains("sea state 5"), "behind the line: its rain, thunder and sea: " + behind?.Replace("\n", " / "));
        Console.WriteLine("map readout under a storm's core:\n  " + core1.Replace("\n", "\n  "));
        Check(MissionWeatherMapRules.Brings(new ScriptedWeather { Rain = false, Fog = true, Wind = "SW" }) == "rain ends, fog, wind SW" && MissionWeatherMapRules.Brings(new ScriptedWeather { Clouds = "Overcast" }) == "",
              "what a change brings in words; clouds alone draw nothing");
    }

    // 12. Cost: a sample is cheap enough for every 2 s, with hundreds of cells.
    static void Cost()
    {
        var s = SW01(31, new MissionWeatherRegime { Rain = 0.45, Thunder = 0.2, Fog = 0.1, Source = "test" });
        s.Baseline = W(1, "SE", "Overcast");
        var sw = Stopwatch.StartNew();
        var f = new MissionWeatherField(s);
        double build = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        for (int i = 0; i < 2000; i++) f.At((i % 40 - 20) * 3, (i / 40 - 25) * 3, i * 9, s.Baseline, out _);
        double per = sw.Elapsed.TotalMilliseconds / 2000;
        Console.WriteLine("cost: " + f.Cells.Count + " cells; field built in " + build.ToString("0.0", CultureInfo.InvariantCulture) + " ms; " + (per * 1000).ToString("0", CultureInfo.InvariantCulture) + " us a sample");
        Check(f.Cells.Count < 4100 && per < 2.0, "a sample under 2 ms (" + per.ToString("0.000") + " ms with " + f.Cells.Count + " cells)");
        f.Prepare(6 * 3600);
        sw.Restart();
        int lines = 20000;
        for (int i = 0; i < lines; i++) f.Optical((i % 40 - 20) * 3, (i / 400 - 25) * 3, 15, (i % 40 - 20) * 3 + 25, (i / 400 - 25) * 3 + 10, 3000, (i % 600) * 30, s.Baseline);
        double sight = sw.Elapsed.TotalMilliseconds * 1000 / lines;
        Console.WriteLine("cost: a 27 nm line of sight (15 samples) " + sight.ToString("0.0", CultureInfo.InvariantCulture) + " us");
        Check(sight < 50, "a line of sight under 50 us (" + sight.ToString("0.0") + " us)");
        // The map's picture for a 200 nm view, every cell and both fronts.
        sw.Restart();
        MissionWeatherPicture pic = null;
        for (int i = 0; i < 50; i++) pic = MissionWeatherMapRules.Picture(f, 1800 + i * 60, -100, -100, 100, 100);
        double picture = sw.Elapsed.TotalMilliseconds / 50;
        Console.WriteLine("cost: the map's picture for a 200 nm view (" + pic.Showers + " showers, " + pic.Thunderstorms + " thunderstorms, " + pic.Fog + " fog banks, " + pic.Points + " points) " +
                          picture.ToString("0.00", CultureInfo.InvariantCulture) + " ms");
        Check(picture < 20 && pic.Points < 20000, "a picture under 20 ms and 20,000 points (" + picture.ToString("0.00") + " ms, " + pic.Points + " points)");
    }
}
