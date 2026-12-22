using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Sest.RuntimeFixes;

// Gridded weather data sets (runtime/WeatherGridRules.cs, compiled in) and
// the mission weather field reading one as its backdrop, under Mono, no
// Unity: the weather differs from place to place and changes through the
// data's hours, for the view, the sensors, the forecast and the map; the
// file format as the fetch tool writes it; the lattice Dynamic Campaign
// Mod's weather is sampled onto in a battle; and what all of it costs.
//   mono WeatherGridTests.exe [tools/tests/weather_grid_sample.json]
static class WeatherGridTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static string N(double v, string f = "0.###") => v.ToString(f, CultureInfo.InvariantCulture);
    static readonly DateTime T0 = new DateTime(2028, 3, 10, 6, 0, 0, DateTimeKind.Utc);

    // A 9 x 9 lattice every 0.5 degree around 10S 132E, 13 hourly steps: a
    // rain band two columns wide moves one column east each hour, with a
    // thunderstorm in its middle rows; fog sits in the north-east corner for
    // the first three hours; the wind backs from NW to NE over the day and
    // the sea builds from 2 to 6 from west to east.
    static WeatherGrid Band()
    {
        var g = WeatherGrid.Make("synthetic", "test band", -12, 130, 0.5, 0.5, 9, 9, T0, 60, 13);
        g.Vis = new float[g.Count]; g.Cloud = new float[g.Count]; g.Wave = new float[g.Count];
        for (int s = 0; s < g.Steps; s++)
            for (int r = 0; r < g.Rows; r++)
                for (int c = 0; c < g.Cols; c++)
                {
                    int i = g.Index(s, r, c);
                    bool rain = c == s - 2 || c == s - 1;
                    g.Rain[i] = rain ? (r >= 3 && r <= 5 ? 30 : 4) : 0;
                    g.Thunder[i] = rain && r >= 3 && r <= 5 ? 1 : 0;
                    g.Sea[i] = 2 + c * 0.5f;
                    g.SetWind(i, 10 + c, 315 + 90.0 * s / (g.Steps - 1));
                    g.Vis[i] = r >= 7 && c >= 7 && s <= 2 ? 0.4f : 25;
                    g.Cloud[i] = rain ? 95 : 30;
                    g.Wave[i] = 0.5f + c * 0.25f;
                }
        return g;
    }

    static string Json(WeatherGrid g, string kind = null, string extra = "", Func<string, float[], float[]> change = null, bool withFields = true)
    {
        var sb = new StringBuilder();
        sb.Append("{\"format\":\"").Append(WeatherGrid.Format).Append("\",\"kind\":\"").Append(kind ?? g.Kind).Append("\",\"source\":\"").Append(g.Source)
          .Append("\",\"licence\":\"test\",\"name\":\"Arafura\",\"retrieved_utc\":\"2026-12-22T09:00:00Z\",\"lat0\":").Append(N(g.Lat0)).Append(",\"lon0\":").Append(N(g.Lon0))
          .Append(",\"dlat\":").Append(N(g.DLat)).Append(",\"dlon\":").Append(N(g.DLon)).Append(",\"rows\":").Append(g.Rows).Append(",\"cols\":").Append(g.Cols)
          .Append(",\"start_utc\":\"").Append(g.Start.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)).Append("\",\"step_minutes\":").Append(N(g.StepMinutes))
          .Append(",\"steps\":").Append(g.Steps).Append(extra);
        if (!withFields) return sb.Append("}").ToString();
        sb.Append(",\n\"fields\":{");
        int n = g.Count;
        var knots = new float[n]; var from = new float[n];
        for (int i = 0; i < n; i++)
        {
            knots[i] = (float)Math.Round(Math.Sqrt(g.WindE[i] * g.WindE[i] + g.WindN[i] * g.WindN[i]), 2);
            double d = Math.Atan2(g.WindE[i], g.WindN[i]) * 180 / Math.PI;
            from[i] = (float)Math.Round(d < 0 ? d + 360 : d, 2);
        }
        bool first = true;
        void Field(string name, float[] f)
        {
            if (f == null) return;
            if (change != null) f = change(name, f);
            if (f == null) return;
            if (!first) sb.Append(",\n");
            first = false;
            sb.Append('"').Append(name).Append("\":[");
            for (int i = 0; i < f.Length; i++) { if (i > 0) sb.Append(','); sb.Append(float.IsNaN(f[i]) ? "null" : N(f[i], "0.##")); }
            sb.Append(']');
        }
        Field("sea_state", g.Sea); Field("wind_kt", knots); Field("wind_from_deg", from); Field("rain_mmh", g.Rain); Field("snow", g.Snow); Field("thunder", g.Thunder);
        Field("vis_km", g.Vis); Field("cloud_pct", g.Cloud); Field("wave_m", g.Wave); Field("gust_kt", g.Gust);
        return sb.Append("}}").ToString();
    }

    static void Main(string[] args)
    {
        Sampling();
        Files();
        Anchors();
        Choosing();
        Field();
        Saves();
        MapPicture();
        Forecast();
        Battle();
        if (args.Length > 0) ToolSample(args[0]); else Check(true, "the fetch tool's sample was not given");
        Cost();
        Console.WriteLine("Weather data sets: " + checks + " checks passed (interpolation in place and time, wind as a vector, edges and the date line, the file format and its refusals, " +
                          "the fetch tool's sample, time anchors, choosing a file, a mission field on a data set: different weather at two places at one time and at one place over time, " +
                          "lines of sight and radar through the data's rain and storms, story events on top, saves, the map's picture, the forecast to the end of the data, " +
                          "the battle lattice, cost); no Unity, no PC gameplay claim.");
    }

    // 1. The weather at a place and time.
    static void Sampling()
    {
        var g = Band();
        var a = g.Sample(-10, 132, 0);   // row 4, col 4, step 0: dry
        Check(!a.Weather.Rain && a.Weather.SeaState == 4 && a.Weather.Wind == "NW" && Math.Abs(a.WindKt - 14) < 1e-3 && a.Weather.Clouds == "Scattered_1", "a lattice point reads its own values: " + a.Weather + " " + N(a.WindKt));
        var b = g.Sample(-10, 132, 5);   // step 5: the band is on columns 3 and 4
        Check(b.Weather.Rain && b.Weather.Lightning && Math.Abs(b.RainMmH - 30) < 1e-3 && b.Weather.Clouds == "Overcast", "five hours on the thunderstorm band is over it: " + b.Weather + " " + N(b.RainMmH) + " mm/h");
        Check(!g.Sample(-10, 134, 5).Weather.Rain && !g.Sample(-10, 130.5, 5).Weather.Rain, "while 120 nm east and 90 nm west of it are dry at the same hour");
        // Between points and steps.
        var m = g.Sample(-10.25, 132.25, 0);
        Check(Math.Abs(m.WindKt - 14.5) < 0.01 && Math.Abs(m.WaveM - 1.625) < 1e-4, "between four points the numbers are their weighted mean: " + N(m.WindKt) + " kt, " + N(m.WaveM, "0.####") + " m");
        Check(g.Sample(-10, 132.26, 0).Weather.SeaState == 4 && g.Sample(-10, 132.74, 0).Weather.SeaState == 5 && g.Sample(-10, 132.24, 0).Weather.SeaState == 4, "the sea state is the nearest whole one of the interpolated value (4.26 -> 4, 4.74 -> 5; x.5 rounds up)");
        var half = g.Sample(-10, 132, 6);   // half-way through the day: 315 + 45 = north
        Check(half.Weather.Wind == "N" && Math.Abs(MissionWeatherField.Norm(half.WindFromDeg + 180) - 180) < 0.5, "NW backing to NE passes through north, never south: " + half.Weather.Wind + " " + N(half.WindFromDeg));
        var between = g.Sample(-10, 132, 6.5);
        Check(between.Weather.Rain && between.RainMmH > 10 && between.RainMmH < 30, "between two hours the rain is between their rates: " + N(between.RainMmH));
        // The edge of the rain: 0.2 mm/h on the interpolated rate.
        Check(g.Sample(-11.5, 131.5, 4).Weather.Rain && !g.Sample(-11.5, 131.99, 4).Weather.Rain && g.Sample(-11.5, 131.9, 4).Weather.Rain, "rain ends where the interpolated rate falls under 0.2 mm/h");
        // Fog from visibility.
        Check(g.Sample(-8, 134, 0).Weather.Fog && !g.Sample(-8, 134, 3).Weather.Fog && !g.Sample(-10, 132, 0).Weather.Fog, "fog where visibility is under 1 km, gone when it lifts");
        // Outside the lattice and the hours.
        Check(g.Sample(-20, 100, 0).Weather.Equals(g.Sample(-12, 130, 0).Weather) && g.Sample(5, 150, 0).Weather.Equals(g.Sample(-8, 134, 0).Weather), "a place outside reads the nearest edge");
        Check(g.Sample(-10, 132, -3).Weather.Equals(a.Weather) && g.Sample(-10, 132, 99).Weather.Equals(g.Sample(-10, 132, 12).Weather), "a time outside reads the first or last step");
        Check(g.Covers(-10, 132) && g.Covers(-12, 130) && g.Covers(-8, 134) && !g.Covers(-12.1, 132) && !g.Covers(-10, 134.1) && !g.Covers(-10, 129.9), "Covers is the lattice's own box");
        Check(Math.Abs(g.Inside(-10, 132) - 2) < 1e-9 && g.Inside(-10, 129) < 0, "Inside is the distance to the nearest edge in degrees");
        Check(Math.Abs(g.StepAt(T0.AddMinutes(90)) - 1.5) < 1e-9 && g.StepAt(T0.AddDays(-1)) == 0 && g.StepAt(T0.AddDays(9)) == 12, "StepAt turns a time into a step position, held at both ends");
        // Across the date line.
        var d = WeatherGrid.Make("synthetic", "date line", 50, 178, 0.5, 0.5, 3, 9, T0, 60, 1);
        for (int c = 0; c < 9; c++) for (int r = 0; r < 3; r++) { d.Sea[d.Index(0, r, c)] = c; d.SetWind(d.Index(0, r, c), 10, 270); }
        Check(d.Covers(51, -179) && d.Covers(51, 181) && d.Covers(51, 179.9) && !d.Covers(51, -177.5) && !d.Covers(51, 177.5), "a lattice across the date line covers 179E to 178W");
        Check(d.Sample(51, -179, 0).Weather.SeaState == 6 && d.Sample(51, 178, 0).Weather.SeaState == 0 && d.Sample(51, 177, 0).Weather.SeaState == 0 && d.Sample(51, -170, 0).Weather.SeaState == 8,
              "and reads through it: 179W is column 6; west of it reads the west edge, east of it the east edge");
        Check(WeatherGrid.CloudName(5) == "Clear" && WeatherGrid.CloudName(60) == "Broken" && WeatherGrid.CloudName(100) == "Overcast" && WeatherGrid.CloudName(double.NaN) == null, "cover names in the fetch tool's eight steps");
    }

    // 2. The file.
    static void Files()
    {
        var g = Band();
        string text = Json(g);
        var p = WeatherGrid.Parse(text, false, out string error);
        Check(p != null, "the format reads: " + error);
        Check(p.Rows == 9 && p.Cols == 9 && p.Steps == 13 && p.Kind == "synthetic" && p.Name == "Arafura" && p.Start == T0 && p.Retrieved.Year == 2026 && p.Wave != null && p.Gust == null,
              "header and optional fields as written");
        int differ = 0;
        for (double lat = -12; lat <= -8; lat += 0.37) for (double lon = 130; lon <= 134; lon += 0.41) for (double s = 0; s <= 12; s += 1.7)
            if (!p.Sample(lat, lon, s).Weather.Equals(g.Sample(lat, lon, s).Weather)) differ++;
        Check(differ == 0, "a file read back gives the same weather everywhere (" + differ + " differ)");
        Check(p.SourceLine == "test band (synthetic), retrieved 2026-12-22 09:00Z", "the source line names the source, the kind of data and when it was retrieved: " + p.SourceLine);
        var h = WeatherGrid.Parse(text, true, out error);
        Check(h != null && h.Sea == null && h.Rows == 9 && h.Covers(-10, 132), "a header-only read gives the lattice without the numbers");

        void Refused(string what, string json, string expect)
        {
            var r = WeatherGrid.Parse(json, false, out string e);
            Check(r == null && e != null && e.IndexOf(expect, StringComparison.OrdinalIgnoreCase) >= 0, what + " is refused with a reason (" + (e ?? "read") + ")");
        }
        Refused("another format", text.Replace("mno-weather-grid/1", "mno-weather-grid/9"), "format");
        Refused("a file claiming to be a model", Json(g, "model"), "kind must be one of");
        Refused("a kind not in the list", Json(g, "live"), "kind must be one of");
        Refused("an empty source", text.Replace("\"source\":\"test band\"", "\"source\":\" \""), "source");
        Refused("a short array", Json(g, change: (n, f) => n == "rain_mmh" ? f.Take(10).ToArray() : f), "rain_mmh holds 10 values");
        Refused("no wind", Json(g, change: (n, f) => n == "wind_kt" ? null : f), "wind_kt missing");
        Refused("no sea state", Json(g, change: (n, f) => n == "sea_state" ? null : f), "sea_state missing");
        Refused("a null in a required field", Json(g, change: (n, f) => n == "sea_state" ? f.Select((v, i) => i == 5 ? float.NaN : v).ToArray() : f), "sea_state value 6");
        Refused("a sea state of 13", Json(g, change: (n, f) => n == "sea_state" ? f.Select((v, i) => i == 0 ? 13f : v).ToArray() : f), "sea_state value 1");
        Refused("no fields", Json(g, withFields: false), "fields missing");
        Refused("a key twice", text.Replace("\"name\":\"Arafura\"", "\"name\":\"a\",\"name\":\"b\""), "twice");
        Refused("text after the document", text + " x", "after the document");
        Refused("not JSON", "weather", "expected");
        var big = WeatherGrid.Make("synthetic", "big", 0, 0, 0.1, 0.1, 400, 400, T0, 60, 2);
        Refused("more values than the limit", Json(big, withFields: false).Replace("}", ",\"fields\":{}}"), "more than " + WeatherGrid.MaxValues);
        Refused("rows past the pole", Json(WeatherGrid.Make("synthetic", "pole", 89, 0, 0.5, 0.5, 9, 9, T0, 60, 1)), "90 north");
        // Optional fields left out, a later format's extra field, an exponent.
        var lean = WeatherGrid.Parse(Json(g, change: (n, f) => n == "sea_state" || n == "wind_kt" || n == "wind_from_deg" ? f : null).Replace("\"fields\":{", "\"fields\":{\"later\":{\"x\":[1,2,{\"y\":\"]}\"}]},"), false, out error);
        Check(lean != null && !lean.Sample(-10, 132, 5).Weather.Rain && lean.Sample(-10, 132, 5).Weather.Clouds == null && double.IsNaN(lean.Sample(-10, 132, 5).VisKm),
              "a file with only sea state and wind reads as dry, with no cover and no visibility; an unknown field is passed over: " + error);
        var small = WeatherGrid.Make("observed", "buoys", 0, 0, 1, 1, 2, 2, T0, 30, 1);
        for (int i = 0; i < 4; i++) { small.Sea[i] = 3; small.SetWind(i, 12, 90); }
        var exp = WeatherGrid.Parse(Json(small).Replace("\"sea_state\":[3,3,3,3]", "\"sea_state\":[3e0, 0.3E1,\n 3 ,3.0]"), false, out error);
        Check(exp != null && exp.Sample(0.5, 0.5, 0).Weather.SeaState == 3 && exp.Sample(0.5, 0.5, 0).Weather.Wind == "E" && exp.Kind == "observed", "exponents and white space read; measured data keeps its kind: " + error);
        var holes = WeatherGrid.Parse(Json(g, change: (n, f) => n == "wave_m" ? f.Select((v, i) => i % 81 == 40 ? float.NaN : v).ToArray() : f), false, out error);
        Check(holes != null && double.IsNaN(holes.Sample(-10, 132, 0).WaveM) && !double.IsNaN(holes.Sample(-11.5, 130.5, 0).WaveM) && holes.Sample(-10, 132, 0).Weather.SeaState == 4,
              "an optional field may hold null where its source has no value (waves over land): the weather there has no wave height, and is otherwise whole: " + error);
        Check(WeatherGrid.Kinds.SequenceEqual(new[] { "forecast", "reanalysis", "climatological", "observed", "synthetic" }), "the five kinds a file may hold");
    }

    // 3. Where a mission starts in the data.
    static void Anchors()
    {
        var g = Band();   // 06:00 to 18:00 on 10 Mar 2028
        Check(g.Anchor(T0.AddHours(2), out bool exact) == TimeSpan.Zero && exact, "a mission inside the data's hours plays them as they are");
        var shift = g.Anchor(new DateTime(2030, 7, 1, 9, 30, 0, DateTimeKind.Utc), out exact);
        Check(!exact && new DateTime(2030, 7, 1, 9, 30, 0, DateTimeKind.Utc) + shift == T0.AddHours(3.5), "another date plays from the data's first 09:30");
        shift = g.Anchor(new DateTime(2030, 7, 1, 2, 0, 0, DateTimeKind.Utc), out exact);
        Check(!exact && new DateTime(2030, 7, 1, 2, 0, 0, DateTimeKind.Utc) + shift == T0, "a time of day the data does not hold plays from its first step");
        var b = GridBackdrop.ForMission(g, -10, 132, new DateTime(2030, 7, 1, 9, 30, 0, DateTimeKind.Utc), out exact);
        Check(Math.Abs(b.StepAtZero - 3.5) < 1e-9 && Math.Abs(b.Step(1800) - 4) < 1e-9 && Math.Abs(b.HoursLeft(0) - 8.5) < 1e-9 && b.HoursLeft(40000) == 0, "the backdrop's clock: step 3.5 at the start, 4 half an hour on, 8.5 h of data left");
        b.Geo(30, 60, out double lat, out double lon);
        Check(Math.Abs(lat + 9) < 1e-9 && Math.Abs(lon - (132 + 0.5 / Math.Cos(10 * Math.PI / 180))) < 1e-9, "60 nm north is one degree; 30 nm east is half a degree of longitude at the equator, more at 10S");
    }

    // 4. Which file.
    static void Choosing()
    {
        var wide = Band(); wide.Path = "wide";
        var tight = WeatherGrid.Make("forecast", "tight", -10.5, 131.5, 0.25, 0.25, 5, 5, T0, 60, 1); tight.Path = "tight";
        var far = WeatherGrid.Make("forecast", "far", 40, 10, 0.5, 0.5, 9, 9, T0, 60, 1); far.Path = "far";
        Check(WeatherGrid.Choose(new[] { far, tight, wide }, -10, 132).Path == "wide", "the lattice with the most data around the mission centre (2 degrees to its nearest edge against 0.5)");
        Check(WeatherGrid.Choose(new[] { far, tight }, -10, 132).Path == "tight" && WeatherGrid.Choose(new[] { far }, -10, 132) == null, "else any that covers it; none when none does");
        var newer = Band(); newer.Path = "newer"; newer.Retrieved = new DateTime(2026, 12, 22); wide.Retrieved = new DateTime(2026, 12, 20);
        Check(WeatherGrid.Choose(new[] { wide, newer }, -10, 132).Path == "newer", "the newer of two alike");
    }

    static ViewWeather Dry => new ViewWeather { SeaState = 1, Wind = "S", Clouds = "Scattered_1" };

    static MissionWeatherField OnBand(out GridBackdrop b)
    {
        var spec = new MissionWeatherSpec { CentreLat = -10, CentreLon = 132, Baseline = Dry, Seed = 5 };
        // A regime that would sow showers and fog without a data set.
        spec.Regime = new MissionWeatherRegime { Rain = 0.4, Thunder = 0.2, Fog = 0.2, Source = "test" };
        spec.Baseline = new ViewWeather { SeaState = 1, Wind = "S", Clouds = "Overcast" };
        b = spec.Backdrop = GridBackdrop.ForMission(Band(), -10, 132, T0, out _);
        return new MissionWeatherField(spec);
    }

    // 5. A mission on a data set.
    static void Field()
    {
        var f = OnBand(out var b);
        var bl = f.Spec.Baseline;
        Check(f.Cells.Count == 0 && f.NoCells && f.Fronts.Count == 0 && f.Outlook() == "", "the field makes no showers, fog banks or fronts of its own: the data carries its weather");
        // The same hour, two places.
        double east = 60 * Math.Cos(10 * Math.PI / 180);   // one degree of longitude in nm
        var here = f.At(0, 0, 5 * 3600, bl, out string why);
        var there = f.At(east * 1.5, 0, 5 * 3600, bl, out _);
        Check(here.Rain && here.Lightning && !there.Rain && there.SeaState > here.SeaState && why.Contains("data set"), "at 11:00 the centre is under the storm band while 90 nm east is dry with a higher sea: " + here + " / " + there + " (" + why + ")");
        // The same place, through the hours.
        var states = Enumerable.Range(0, 13).Select(h => f.At(0, 0, h * 3600, bl, out _)).ToList();
        Check(!states[0].Rain && !states[4].Rain && states[5].Rain && states[6].Rain && !states[8].Rain && states[0].Wind == "NW" && states[6].Wind == "N" && states[12].Wind == "NE",
              "at the centre the day goes dry, storm (hours 5 and 6), dry again, the wind backing NW, N, NE");
        Check(f.At(0, 0, 40 * 3600, bl, out _).Equals(states[12]), "past the end of the data the last weather holds");
        Check(here.Clouds == "Overcast", "the sky's cover stays the mission's own in the field (the view follows the data's cover separately)");
        // Sensors.
        var p = f.Probe(0, 0, 5 * 3600, bl);
        Check(Math.Abs(p.RainMmH - 30) < 1e-3 && p.InCell && p.Cell == MissionCellKind.Thunder && p.CellTopM == MissionWeatherField.ThunderTopM, "the data's own rain rate reaches the sensors, and its thunderstorm stands as a storm cloud");
        var light = f.Probe(0, -90, 5 * 3600, bl);   // row 1: rain 4 mm/h, no thunder
        Check(Math.Abs(light.RainMmH - 4) < 1e-3 && !light.InCell && light.Weather.Rain, "south of the storm rows the band is plain rain at its own 4 mm/h");
        var through = f.Optical(-east * 1.5, 0, 20, east * 1.5, 0, 20, 5 * 3600, bl);
        var clear = f.Optical(east * 0.8, 0, 20, east * 1.9, 0, 20, 5 * 3600, bl);
        Check(through.Rain && through.HeavyRain && !clear.Rain && !clear.HeavyRain, "a line of sight across the band passes through heavy rain; one east of it is clear");
        var over = f.Optical(-east * 1.5, 0, 6000, east * 1.5, 0, 6000, 5 * 3600, bl);
        Check(!over.Rain && over.CloudFactor <= 0.001 + 1e-12, "at 6,000 m the same line runs through the storm's cloud, above its rain");
        var top = f.Optical(-east * 1.5, 0, 13000, east * 1.5, 0, 13000, 5 * 3600, bl);
        Check(top.CloudFactor == 1 && !top.Rain, "and above 12,000 m over all of it");
        double loss = f.RadarLossDb(-east * 1.5, 0, 20, east * 1.5, 0, 20, 5 * 3600, bl, 9.4, out double atTarget);
        double none = f.RadarLossDb(east * 0.8, 0, 20, east * 1.9, 0, 20, 5 * 3600, bl, 9.4, out _);
        double sBand = f.RadarLossDb(-east * 1.5, 0, 20, east * 1.5, 0, 20, 5 * 3600, bl, 3.0, out _);
        Check(loss > 20 && none == 0 && sBand < loss / 10 && atTarget == 0, "an X band radar loses " + N(loss, "0.0") + " dB two-way through the storm band, an S band radar " + N(sBand, "0.00") + " dB; nothing east of it");
        double later = f.RadarLossDb(-east * 1.5, 0, 20, east * 1.5, 0, 20, 10 * 3600, bl, 9.4, out _);
        Check(later == 0, "five hours on the band has moved off that line");
        // A story event still wins.
        Check(f.AddInstant(new ScriptedWeather { AtSeconds = 2 * 3600, Name = "Event Fogbank", Fog = true }), "a story trigger's whole-map change is taken");
        Check(f.At(east * 1.5, 0, 3 * 3600, bl, out _).Fog && !f.At(east * 1.5, 0, 1 * 3600, bl, out _).Fog && f.At(east * 1.5, 0, 3 * 3600, bl, out _).SeaState == there.SeaState,
              "from then on it holds everywhere over the data, on the channel it set only");
        Check(f.Summary().Contains("weather from the data set test band (synthetic)") && f.Summary().Contains("12 h from the start"), "the log's summary names the data set and its kind: " + f.Summary());
    }

    // 6. Saves.
    static void Saves()
    {
        var f = OnBand(out var b);
        b.Grid.Path = Path.Combine("x", "arafura-synthetic.json");
        var kv = MissionWeatherSave.Write(f, 1234).ToDictionary(p => p.Key, p => p.Value);
        Check(kv.TryGetValue("Grid", out string grid) && grid == "arafura-synthetic.json|0", "a save names the data set's file and where field time 0 lies on its steps: " + grid);
        var spec = MissionWeatherSave.Read(k => kv.TryGetValue(k, out var v) ? v : "", out double offset, out string error);
        Check(spec != null && offset == 1234 && spec.GridFile == "arafura-synthetic.json" && spec.GridStepAtZero == 0 && spec.Backdrop == null, "and reads back (the file itself is attached by the game binding): " + error);
        spec.Backdrop = new GridBackdrop(b.Grid, spec.CentreLat, spec.CentreLon, spec.GridStepAtZero, 1.0 / (b.Grid.StepMinutes * 60));
        var again = new MissionWeatherField(spec);
        int differ = 0;
        for (int h = 0; h <= 12; h++) for (double e = -100; e <= 100; e += 25)
            if (!again.At(e, 10, h * 3600, spec.Baseline, out _).Equals(f.At(e, 10, h * 3600, f.Spec.Baseline, out _))) differ++;
        Check(differ == 0, "the reloaded field gives the same weather at every place and hour");
        var plain = new MissionWeatherField(new MissionWeatherSpec { CentreLat = 1, CentreLon = 2, Baseline = Dry, Seed = 3 });
        Check(!MissionWeatherSave.Write(plain, 0).Any(p => p.Key == "Grid"), "a mission without a data set writes no Grid key");
    }

    // 7. The tactical map's layer.
    static void MapPicture()
    {
        var f = OnBand(out _);
        var pic = MissionWeatherMapRules.Picture(f, 5 * 3600, -120, -120, 120, 120, frontsOnly: true);
        Check(pic.Thunderstorms > 0 && pic.Showers > 0 && pic.Fog == 0 && pic.Fronts == 0, "at 11:00 the map shows the band: " + pic.Showers + " rain marks, " + pic.Thunderstorms + " storm marks");
        Check(pic.Shapes.Count <= 13 * 13 * 2 && pic.Points <= 13 * 13 * 2 * MissionWeatherMapRules.RingSegments, "never more than a 13 x 13 lattice of marks (" + pic.Shapes.Count + " shapes, " + pic.Points + " points)");
        var storm = pic.Shapes.Where(s => s.Kind == MapShapeKind.Thunder).ToList();
        Check(storm.All(s => s.Points.Average(q => q[1]) > -50 && s.Points.Average(q => q[1]) < 50), "the storm marks lie on the band's middle rows");
        var early = MissionWeatherMapRules.Picture(f, 0, -120, -120, 120, 120, frontsOnly: true);
        Check(early.Showers == 0 && early.Thunderstorms == 0 && early.Fog > 0, "at 06:00 only the fog in the north-east corner: " + early.Fog + " marks");
        var zoom = MissionWeatherMapRules.Picture(f, 5 * 3600, -5, -5, 5, 5, frontsOnly: true);
        Check(zoom.Shapes.Count > 0 && zoom.Shapes.Count <= 13 * 13 * 2, "zoomed in, the marks are no finer than a nautical mile apart (" + zoom.Shapes.Count + " shapes)");
        string hover = MissionWeatherMapRules.Hover(f, 5 * 3600, 0, 0, f.Spec.Baseline);
        Check(!string.IsNullOrEmpty(hover), "the cursor readout works over a data set: " + (hover ?? "").Replace("\n", " / "));
    }

    // 8. The forecast.
    static void Forecast()
    {
        var f = OnBand(out var b);
        double ft = 3 * 3600;
        var clock = T0.AddSeconds(ft);
        var fc = Metoc.FromSampler(MetocKind.DataSet, b.Grid.SourceLine, clock, lead => lead > 0 && b.HoursLeft(ft) < lead ? (false, default(MetocState)) : (true, b.At(0, 0, ft + lead * 3600).ToMetoc()));
        Check(fc.Steps.Count > 3 && fc.Steps.Last().LeadHours <= 9 && fc.Steps.Any(s => s.State.Rain && s.State.Thunder), "the forecast runs to the end of the data (9 h left) and sees the storm coming: last lead +" + N(fc.Steps.Last().LeadHours) + " h");
        Check(!double.IsNaN(fc.Steps[0].State.WindKnots) && !double.IsNaN(fc.Steps[0].State.WaveMetres), "with the data's own wind speed and wave height");
        string text = Metoc.IntelText(fc, "Arafura");
        Check(Metoc.KindId(MetocKind.DataSet) == "data-set" && Metoc.KindWord(MetocKind.DataSet) == "weather data set" && text.Contains("Source: test band (synthetic)"),
              "the Intel text names the source and the kind of data: " + text);
        Check(!Metoc.Timetabled(MetocKind.DataSet), "a data set's forecast is given by lead, not as a timetable");
    }

    // 9. The lattice for a Dynamic Campaign Mod battle.
    static void Battle()
    {
        var at = new DateTime(2028, 1, 15, 8, 0, 0, DateTimeKind.Utc);
        var g = BattleLattice.Make(25, 58, at);
        Check(g.Rows == 51 && g.Cols == 51 && g.Steps == 1 && g.Kind == "model" && Math.Abs(g.DLat - 0.1) < 1e-12, "51 x 51 points every 6 nm");
        double eastNm = (g.LonSpan / 2) * 60 * Math.Cos(25 * Math.PI / 180), northNm = (g.LatMax - g.Lat0) / 2 * 60;
        Check(Math.Abs(eastNm - 150) < 0.5 && Math.Abs(northNm - 150) < 1e-6 && g.Covers(25, 58) && Math.Abs(g.Inside(25, 58) - 2.5) < 1e-6, "150 nm each way from the map centre (" + N(eastNm, "0.0") + " nm east)");
        // A storm's rain over the eastern third.
        for (int i = 0; i < g.Count; i++)
        {
            bool storm = i % g.Cols >= 34;
            BattleLattice.Put(g, i, new ViewWeather { SeaState = storm ? 8 : 3, Wind = storm ? "SE" : "N", Rain = storm, Lightning = storm && i % g.Cols >= 44, Fog = !storm && i / g.Cols < 5 });
        }
        var spec = new MissionWeatherSpec { CentreLat = 25, CentreLon = 58, Baseline = Dry, Seed = 1, RadiusNm = BattleLattice.RadiusNm };
        spec.Backdrop = new GridBackdrop(g, 25, 58, 0, 0);
        var f = new MissionWeatherField(spec);
        var west = f.Probe(-60, 0, 0, Dry); var eastP = f.Probe(90, 0, 0, Dry); var far = f.Probe(140, 0, 0, Dry); var south = f.Probe(-60, -140, 0, Dry);
        Check(!west.Weather.Rain && west.Weather.SeaState == 3 && west.Weather.Wind == "N" && eastP.Weather.Rain && eastP.Weather.SeaState == 8 && eastP.RainMmH == 3 && far.Weather.Lightning && far.RainMmH == 12 && south.Weather.Fog,
              "a ship 60 nm west is in the clear, one 90 nm east in the storm's rain, one 140 nm east in its thunder, one in the south in fog: " + west.Weather + " / " + eastP.Weather + " / " + far.Weather + " / " + south.Weather);
        Check(f.Probe(90, 0, 7200, Dry).Weather.Equals(eastP.Weather), "one fixed step: the lattice holds until the next one replaces it");
        double loss = f.RadarLossDb(-60, 0, 20, 140, 0, 20, 0, Dry, 9.4, out double rain);
        Check(loss > 3 && rain == 12 && f.RadarLossDb(-140, 0, 20, -20, 0, 20, 0, Dry, 9.4, out _) == 0, "radar from the clear into the storm loses " + N(loss, "0.0") + " dB two-way at X band, with rain clutter at the target");
        var polar = BattleLattice.Make(88, 10, at);
        Check(polar.LatMax <= 89.5 + 1e-9 && polar.DLon <= 2.0 + 1e-12, "near the pole the lattice stays south of 89.5N with columns at most 2 degrees apart");
        var line = BattleLattice.Make(0, 179.9, at);
        Check(line.Covers(0, -179.5) && line.Covers(0, 178), "and it spans the date line");
    }

    // 10. The fetch tool's sample, as the runtime reads it.
    static void ToolSample(string path)
    {
        var g = WeatherGrid.Parse(File.ReadAllText(path), false, out string error);
        Check(g != null, "tools/tests/weather_grid_sample.json reads: " + error);
        Check(Array.IndexOf(WeatherGrid.Kinds, g.Kind) >= 0 && g.Source.Length > 0 && g.Licence.Length > 0 && g.Count > 0, "with its kind (" + g.Kind + "), source and licence");
        var states = new HashSet<string>();
        for (int r = 0; r < g.Rows; r++) for (int c = 0; c < g.Cols; c++) for (int s = 0; s < g.Steps; s += Math.Max(1, g.Steps / 6))
            states.Add(g.Sample(g.Lat0 + r * g.DLat, g.Lon0 + c * g.DLon, s).Weather.ToString());
        Check(states.Count >= 2, "and its weather differs over place and time (" + states.Count + " different states: " + string.Join("; ", states.Take(4)) + ")");
    }

    // 11. Cost.
    static void Cost()
    {
        // The largest file the format allows: 250,000 values a field.
        var big = WeatherGrid.Make("synthetic", "big", -10, 120, 0.25, 0.25, 50, 50, T0, 60, 100);
        big.Vis = new float[big.Count]; big.Cloud = new float[big.Count]; big.Wave = new float[big.Count]; big.Gust = new float[big.Count];
        var rng = new MissionWeatherField.Rng(9);
        for (int i = 0; i < big.Count; i++)
        {
            big.Sea[i] = (float)Math.Round(rng.Range(0, 9)); big.SetWind(i, rng.Range(0, 40), rng.Range(0, 360)); big.Rain[i] = (float)(rng.Next() < 0.2 ? rng.Range(0, 30) : 0);
            big.Thunder[i] = rng.Next() < 0.03 ? 1 : 0; big.Vis[i] = (float)rng.Range(0.2, 30); big.Cloud[i] = (float)rng.Range(0, 100); big.Wave[i] = (float)rng.Range(0, 6); big.Gust[i] = (float)rng.Range(0, 60);
        }
        string text = Json(big);
        var sw = Stopwatch.StartNew();
        var head = WeatherGrid.Parse(text, true, out string error);
        double headMs = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        var full = WeatherGrid.Parse(text, false, out error);
        double fullMs = sw.Elapsed.TotalMilliseconds;
        Check(head != null && full != null, "the largest file reads: " + error);
        Console.WriteLine("cost: a " + N(text.Length / 1048576.0, "0.0") + " MB data set (50 x 50 points, 100 steps, 10 fields: 2.5 million numbers): header " + N(headMs, "0") + " ms, in full " + N(fullMs, "0") + " ms, once at the mission's start");
        Check(fullMs < 4000 && headMs < 1500, "the largest file in under 4 s in full, under 1.5 s for its header (" + N(fullMs, "0") + " ms, " + N(headMs, "0") + " ms)");

        var spec = new MissionWeatherSpec { CentreLat = -4, CentreLon = 126, Baseline = Dry, Seed = 1 };
        spec.Backdrop = GridBackdrop.ForMission(full, -4, 126, T0, out _);
        var f = new MissionWeatherField(spec);
        int n = 200000;
        bool any = false;
        for (int i = 0; i < 20000; i++) any |= f.Probe(i % 200 - 100, i / 200 - 50, i, Dry).Weather.Rain;   // warm up
        sw.Restart();
        for (int i = 0; i < n; i++) any |= f.Probe(i % 200 - 100, (i / 200) % 200 - 100, i * 1.7, Dry).Weather.Rain;
        double probe = sw.Elapsed.TotalMilliseconds * 1000 / n;
        sw.Restart();
        int lines = 50000;
        for (int i = 0; i < lines; i++) any |= f.Optical(i % 200 - 100, (i / 200) % 200 - 100, 15, i % 200 - 75, (i / 200) % 200 - 90, 3000, i * 3, Dry).Rain;
        double sight = sw.Elapsed.TotalMilliseconds * 1000 / lines;
        sw.Restart();
        double db = 0;
        for (int i = 0; i < lines; i++) db += f.RadarLossDb(i % 200 - 100, (i / 200) % 200 - 100, 15, i % 200 - 60, (i / 200) % 200 - 70, 3000, i * 3, Dry, 9.4, out _);
        double radar = sw.Elapsed.TotalMilliseconds * 1000 / lines;
        sw.Restart();
        MissionWeatherPicture pic = null;
        for (int i = 0; i < 50; i++) pic = MissionWeatherMapRules.Picture(f, i * 600, -100, -100, 100, 100, frontsOnly: true);
        double picture = sw.Elapsed.TotalMilliseconds / 50;
        Console.WriteLine("cost: on a data set, the weather at a point " + N(probe, "0.00") + " us; a 27 nm line of sight (15 samples) " + N(sight, "0.0") + " us; a 50 nm radar path (26 samples) " +
                          N(radar, "0.0") + " us; the map's picture for a 200 nm view " + N(picture, "0.00") + " ms (" + pic.Points + " points)");
        Check(any && db > 0, "the timed reads saw weather");
        Check(probe < 5 && sight < 50 && radar < 100 && picture < 20, "a point under 5 us, a line of sight under 50 us (the limit the moving weather's own test holds), a radar path under 100 us, a picture under 20 ms");
        // The battle lattice: one fixed step, 51 x 51.
        var g = BattleLattice.Make(25, 58, T0);
        for (int i = 0; i < g.Count; i++) BattleLattice.Put(g, i, new ViewWeather { SeaState = i % 9, Wind = "SE", Rain = i % 7 == 0 });
        var bs = new MissionWeatherSpec { CentreLat = 25, CentreLon = 58, Baseline = Dry, Seed = 1 };
        bs.Backdrop = new GridBackdrop(g, 25, 58, 0, 0);
        var bf = new MissionWeatherField(bs);
        sw.Restart();
        for (int i = 0; i < lines; i++) any |= bf.Optical(i % 200 - 100, (i / 200) % 200 - 100, 15, i % 200 - 75, (i / 200) % 200 - 90, 3000, 0, Dry).Rain;
        double battle = sw.Elapsed.TotalMilliseconds * 1000 / lines;
        Console.WriteLine("cost: in a Dynamic Campaign Mod battle's lattice, a 27 nm line of sight " + N(battle, "0.0") + " us");
        Check(battle < 50, "a battle line of sight under 50 us (" + N(battle, "0.0") + " us)");
    }
}
