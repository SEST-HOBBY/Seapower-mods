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
        Cost();
        Console.WriteLine("Mission weather: " + checks + " checks passed (fronts cross the centre at the trigger's minute and move with the flow, bands, " +
                          "per-point timetables, seeds, shower/thunder/fog cover against the day's weather, the opening weather kept, outlook words, " +
                          "save round trip on the original timeline, Southern Watch 01 and 05, cost); no Unity, no PC gameplay claim.");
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

    // 7. Cost: a sample is cheap enough for every 2 s, with hundreds of cells.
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
    }
}
