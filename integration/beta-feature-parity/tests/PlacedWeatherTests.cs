using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Sest.RuntimeFixes;

// Weather placed in the mission editor (runtime/PlacedWeatherRules.cs and its
// part of MissionWeatherRules.cs and MissionWeatherMapRules.cs, compiled in),
// under Mono, no Unity: what a WX label says; the map symbols of both mission
// formats; each shape's depth, drift and hours; the field's weather inside and
// outside a placed area; areas of scattered cells; the switches; the tactical
// map's picture and readout; the cost.
//   mono PlacedWeatherTests.exe
static class PlacedWeatherTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static bool Near(double a, double b, double tol = 1e-6) => Math.Abs(a - b) <= tol;

    const double Lat0 = 20.0, Lon0 = 120.0;
    static readonly double Cos0 = Math.Cos(Lat0 * Math.PI / 180);
    static double[] ToField(double lat, double lon) => new[] { (lon - Lon0) * 60 * Cos0, (lat - Lat0) * 60 };
    static string Geo(double eastNm, double northNm) =>
        (Lat0 + northNm / 60).ToString("R", CultureInfo.InvariantCulture) + "," + (Lon0 + eastNm / (60 * Cos0)).ToString("R", CultureInfo.InvariantCulture);
    static string GeoJson(double eastNm, double northNm) => "[" + Geo(eastNm, northNm) + "]";

    static ViewWeather W(int ss, string wind, string clouds, bool rain = false, bool snow = false) =>
        new ViewWeather { SeaState = ss, Wind = wind, Clouds = clouds, Rain = rain, Snow = snow };

    sealed class Ini
    {
        readonly Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal Ini Set(string section, string key, string value) { d[section + "\n" + key] = value; return this; }
        internal string Get(string section, string key) => d.TryGetValue(section + "\n" + key, out var v) ? v : "";
        int symbols;
        // A legacy [MapSymbols] entry.
        internal Ini Symbol(string kind, string label, params (string, string)[] keys)
        {
            string name = "MapSymbol_New" + (++symbols).ToString(CultureInfo.InvariantCulture);
            Set("MapSymbols", "NumberOfSymbols", symbols.ToString(CultureInfo.InvariantCulture));
            Set("MapSymbols", "Symbol" + symbols.ToString(CultureInfo.InvariantCulture), name);
            Set(name, "Kind", kind); Set(name, "LabelKey", name + "Label");
            Set("Language_en", name + "Label_en", label);
            foreach (var (k, v) in keys) Set(name, k, v);
            return this;
        }
    }

    static MissionWeatherSpec Spec(int seed, MissionWeatherRegime regime = default) => new MissionWeatherSpec
    {
        CentreLat = Lat0, CentreLon = Lon0, Baseline = W(3, "W", "Broken"), Seed = seed, Regime = regime.Source == null ? MissionWeatherRegime.None : regime,
    };

    static MissionWeatherField Field(Ini ini, int seed = 11, MissionWeatherRegime regime = default)
    {
        var plan = PlacedWeatherReader.Read(ini.Get, ToField);
        var spec = Spec(seed, regime);
        plan.ApplyTo(spec);
        return new MissionWeatherField(spec);
    }

    static void Main()
    {
        Labels();
        Formats();
        Shapes();
        InTheField();
        Scattered();
        Switches();
        Map();
        Cost();
        Console.WriteLine("Placed weather: " + checks + " checks passed (WX labels: kinds, course and speed, hours, sea, wind, rain rate, amounts and the three switches; " +
                          "map symbols from [MapContent] JSON and from [MapSymbols] sections give the same areas; circle, oval, rectangle, polygon and line bands with depth, " +
                          "drift and growth; rain, storm, snow and fog areas in the field for the view, lines of sight and radar; areas of scattered cells and the day's kept share; " +
                          "detailed, historical and single; the tactical map's outlines, labels and readout; cost); no Unity, no PC gameplay claim.");
    }

    // 1. What a label says.
    static void Labels()
    {
        Check(PlacedWeatherText.Parse("Defend") == null && PlacedWeatherText.Parse("Wxyz storm") == null && PlacedWeatherText.Parse("") == null && PlacedWeatherText.Parse(null) == null,
              "only a label that starts with WX is weather");
        Check(PlacedWeatherText.IsWeather("wx: fog") && PlacedWeatherText.IsWeather("  WX-thunderstorm") && PlacedWeatherText.IsWeather("Weather: rain") && PlacedWeatherText.IsWeather("WX\\nrain"), "WX in any case, with a colon, dash or line break");

        var s = PlacedWeatherText.Parse("WX thunderstorm");
        Check(s.Kind == PlacedKind.Thunderstorm && double.IsNaN(s.TowardDeg) && double.IsNaN(s.SpeedKn) && !s.Stays && s.FromSeconds == 0 && double.IsInfinity(s.ToSeconds), "a bare storm: with the flow, for the whole mission");
        s = PlacedWeatherText.Parse("WX rain, moving 090 at 15 kn");
        Check(s.Kind == PlacedKind.Rain && s.TowardDeg == 90 && s.SpeedKn == 15, "moving 090 at 15 kn");
        s = PlacedWeatherText.Parse("WX heavy rain 20 mm, sea 6");
        Check(s.Kind == PlacedKind.Rain && s.Intensity == 1 && s.RainMmH == 20 && s.SeaState == 6, "heavy rain 20 mm, sea 6");
        s = PlacedWeatherText.Parse("WX fog, stays");
        Check(s.Kind == PlacedKind.Fog && s.Stays && s.SpeedKn == 0, "fog that stays");
        s = PlacedWeatherText.Parse("WX squall line, 8 nm wide, moving SE at 25 kn");
        Check(s.Kind == PlacedKind.Thunderstorm && s.WidthNm == 8 && s.TowardDeg == 135 && s.SpeedKn == 25, "a squall line 8 nm wide moving SE at 25 kn");
        s = PlacedWeatherText.Parse("WX thunderstorms, numerous, from 0:30 to 3:00");
        Check(s.Kind == PlacedKind.Thunderstorms && s.Density == PlacedWeatherText.Numerous && s.FromSeconds == 1800 && s.ToSeconds == 10800, "numerous thunderstorms from 0:30 to 3:00");
        s = PlacedWeatherText.Parse("WX snow, wind NW");
        Check(s.Kind == PlacedKind.Snow && s.Wind == "NW" && double.IsNaN(s.TowardDeg), "snow with the wind from the NW (a wind is not a course)");
        s = PlacedWeatherText.Parse("WX showers and thunderstorms, isolated, 270/12");
        Check(s.Kind == PlacedKind.Mixed && s.Density == PlacedWeatherText.Isolated && s.TowardDeg == 270 && s.SpeedKn == 12, "showers and thunderstorms, isolated, 270/12");
        s = PlacedWeatherText.Parse("WX light rain from 45 min for 2 h, heading north-east");
        Check(s.Kind == PlacedKind.Rain && s.Intensity == -1 && s.FromSeconds == 2700 && s.ToSeconds == 2700 + 7200 && s.TowardDeg == 45 && double.IsNaN(s.SpeedKn), "light rain from 45 min for 2 h heading north-east");
        s = PlacedWeatherText.Parse("WX fog patches at 10 kt");
        Check(s.Kind == PlacedKind.FogPatches && s.SpeedKn == 10 && double.IsNaN(s.TowardDeg) && s.FromSeconds == 0, "a speed alone: the flow's direction at that speed");
        s = PlacedWeatherText.Parse("WX sea state 7, wind from the south");
        Check(s.Kind == PlacedKind.None && s.SeaState == 7 && s.Wind == "S" && s.Any, "an area of sea and wind only");
        s = PlacedWeatherText.Parse("WX storm radius 12");
        Check(s.Kind == PlacedKind.Thunderstorm && s.RadiusNm == 12, "a radius in the words (for a label symbol)");
        s = PlacedWeatherText.Parse("WX storm moving 045 at 200 kn");
        Check(s.SpeedKn == PlacedWeatherText.MaxSpeedKn, "a speed above 60 kn is held at 60");
        var notes = new List<string>();
        s = PlacedWeatherText.Parse("WX here be dragons", notes);
        Check(s != null && !s.Any && notes.Count == 1, "a WX label without a weather word says so and places nothing");
        notes.Clear();
        s = PlacedWeatherText.Parse("WX rain from 3:00 to 1:00", notes);
        Check(s.FromSeconds == 0 && double.IsInfinity(s.ToSeconds) && notes.Count == 1, "hours that end before they begin: the whole mission, with a note");

        Check(PlacedWeatherText.Parse("WX detailed").Mode == PlacedMode.Detailed && PlacedWeatherText.Parse("WX auto, numerous").Density == PlacedWeatherText.Numerous, "the detailed switch and its amount");
        Check(PlacedWeatherText.Parse("WX historical").Mode == PlacedMode.Historical && PlacedWeatherText.Parse("wx: data set").Mode == PlacedMode.Historical, "the historical switch");
        Check(PlacedWeatherText.Parse("WX single").Mode == PlacedMode.Single && PlacedWeatherText.Parse("WX off").Mode == PlacedMode.Single, "the single switch");
        s = PlacedWeatherText.Parse("WX thunderstorm, single cell, random gusts");
        Check(s.Mode == PlacedMode.None && s.Kind == PlacedKind.Thunderstorm, "a switch word later in a zone's label switches nothing");
        Check(PlacedWeatherText.Degrees("ssw") == 202.5 && PlacedWeatherText.Degrees("North West") == 315 && PlacedWeatherText.Degrees("360") == 0 && double.IsNaN(PlacedWeatherText.Degrees("up")), "compass words and numbers");
    }

    static Ini Legacy() => new Ini()
        .Symbol("Circle", "WX thunderstorm, moving 090 at 20 kn", ("GeoPoint", Geo(30, 0)), ("RadiusNm", "10"))
        .Symbol("Oval", "WX rain", ("GeoPoint", Geo(-40, 20)), ("RadiusXNm", "30"), ("RadiusZNm", "15"), ("Bearing", "0"))
        .Symbol("Rectangle", "WX fog, stays", ("GeoPoint", Geo(0, -50)), ("WidthNm", "20"), ("HeightNm", "40"), ("Bearing", "90"))
        .Symbol("Polygon", "WX snow", ("NumberOfGeoPoints", "4"), ("GeoPoint1", Geo(60, 60)), ("GeoPoint2", Geo(80, 60)), ("GeoPoint3", Geo(80, 80)), ("GeoPoint4", Geo(60, 80)))
        .Symbol("Line", "WX squall line, 10 nm wide, moving 180 at 30 kn", ("NumberOfGeoPoints", "2"), ("GeoPoint1", Geo(-60, 70)), ("GeoPoint2", Geo(-20, 70)))
        .Symbol("UnitIcon", "PLAN Surface Strike Force", ("GeoPoint", Geo(5, 5)))
        .Symbol("Label", "WX heavy rain radius 6", ("GeoPoint", Geo(100, -100)));

    static string Json() =>
        "{\"symbols\":[" +
        "{\"id\":\"a\",\"kind\":\"Circle\",\"labelKey\":\"aLabel\",\"geometry\":{\"shape\":\"Circle\",\"centre\":" + GeoJson(30, 0) + ",\"radiusNm\":10},\"views\":\"Briefing\",\"locked\":false}," +
        "{\"id\":\"b\",\"kind\":\"Oval\",\"labelKey\":\"bLabel\",\"geometry\":{\"shape\":\"Oval\",\"centre\":" + GeoJson(-40, 20) + ",\"radiusXNm\":30,\"radiusYNm\":15,\"bearingDeg\":0}}," +
        "{\"id\":\"c\",\"kind\":\"Rectangle\",\"labelKey\":\"cLabel\",\"geometry\":{\"shape\":\"Rectangle\",\"centre\":" + GeoJson(0, -50) + ",\"widthNm\":20,\"heightNm\":40,\"bearingDeg\":90}}," +
        "{\"id\":\"d\",\"kind\":\"Polygon\",\"labelKey\":\"dLabel\",\"geometry\":{\"shape\":\"Polygon\",\"points\":[" + GeoJson(60, 60) + "," + GeoJson(80, 60) + "," + GeoJson(80, 80) + "," + GeoJson(60, 80) + "," + GeoJson(60, 60) + "]}}," +
        "{\"id\":\"e\",\"kind\":\"Line\",\"labelKey\":\"eLabel\",\"geometry\":{\"shape\":\"Polyline\",\"points\":[" + GeoJson(-60, 70) + "," + GeoJson(-20, 70) + "]}}," +
        "{\"id\":\"f\",\"kind\":\"UnitIcon\",\"labelKey\":\"fLabel\",\"geometry\":{\"shape\":\"Point\",\"centre\":" + GeoJson(5, 5) + "},\"unitSide\":\"Hostile\"}," +
        "{\"id\":\"g\",\"kind\":\"Label\",\"labelKey\":\"gLabel\",\"geometry\":{\"shape\":\"Point\",\"centre\":" + GeoJson(100, -100) + "}}" +
        "],\"zones\":[],\"annotations\":[]}";

    static Ini Modern()
    {
        var ini = new Ini().Set("MapContent", "Data", PlacedWeatherReader.Encode(Json()));
        string[] labels = { "WX thunderstorm, moving 090 at 20 kn", "WX rain", "WX fog, stays", "WX snow", "WX squall line, 10 nm wide, moving 180 at 30 kn", "PLAN Surface Strike Force", "WX heavy rain radius 6" };
        for (int i = 0; i < labels.Length; i++) ini.Set("Language_en", (char)('a' + i) + "Label_en", labels[i]);
        return ini;
    }

    // 2. Both mission formats.
    static void Formats()
    {
        Check(PlacedWeatherReader.Decode(PlacedWeatherReader.Encode(Json())) == Json(), "the game's base64url round trip");
        var old = PlacedWeatherReader.Read(Legacy().Get, ToField);
        var now = PlacedWeatherReader.Read(Modern().Get, ToField);
        Check(old.Symbols == 7 && old.WeatherSymbols == 6 && old.Areas.Count == 6 && old.Mode == PlacedMode.None, "legacy: six WX symbols of seven, six areas: " + old.Summary());
        Check(now.Symbols == 7 && now.WeatherSymbols == 6 && now.Areas.Count == 6, "format 2: the same count: " + now.Summary());
        for (int i = 0; i < 6; i++)
        {
            var a = old.Areas[i]; var b = now.Areas[i];
            Check(a.Kind == b.Kind && a.Shape == b.Shape && Near(a.East, b.East, 1e-6) && Near(a.North, b.North, 1e-6) && Near(a.Rx, b.Rx, 1e-6) && Near(a.Ry, b.Ry, 1e-6) &&
                  Near(a.BearingDeg, b.BearingDeg, 1e-6) && Near(a.Reach, b.Reach, 1e-6), "area " + i + " reads the same from both formats (" + a.Words() + ")");
        }
        var storm = now.Areas[0];
        Check(storm.Shape == PlacedShape.Circle && Near(storm.East, 30, 1e-6) && Near(storm.North, 0, 1e-6) && Near(storm.Rx, 10, 0.05) && storm.TowardDeg == 90 && storm.SpeedKn == 20, "the circle storm where it was drawn");
        var rain = now.Areas[1];
        Check(rain.Shape == PlacedShape.Oval && Near(rain.Rx, 30, 0.2) && Near(rain.Ry, 15, 0.2) && Near(rain.BearingDeg, 0, 0.01), "the oval: 30 nm across, 15 along north");
        var fog = now.Areas[2];
        Check(fog.Shape == PlacedShape.Box && Near(fog.Rx, 10, 0.2) && Near(fog.Ry, 20, 0.2) && Near(fog.BearingDeg, 90, 0.01), "the rectangle: 20 wide, 40 long, turned to 090");
        var snow = now.Areas[3];
        Check(snow.Shape == PlacedShape.Polygon && snow.Px.Length == 4 && Near(snow.East, 70, 1e-6) && Near(snow.North, 70, 1e-6) && Near(snow.Inner, 10, 1e-6), "the polygon: four corners (the closing point dropped), centred");
        var line = now.Areas[4];
        Check(line.Shape == PlacedShape.Band && line.Kind == PlacedKind.Thunderstorm && Near(line.Rx, 5) && line.Words() == "Squall line", "the line: a band 10 nm wide, a squall line");
        var label = now.Areas[5];
        Check(label.Shape == PlacedShape.Circle && Near(label.Rx, 6, 0.05) && label.Intensity == 1, "a label symbol with a radius in its words is a circle");

        // Labels in another language, a label key without its text, a broken blob.
        var de = new Ini().Symbol("Circle", "Verteidigen", ("GeoPoint", Geo(0, 0)), ("RadiusNm", "5"));
        de.Set("Language_de", "MapSymbol_New1Label_de", "WX fog");
        Check(PlacedWeatherReader.Read(de.Get, ToField).Areas.Count == 1, "a WX label in any language's text counts");
        var broken = new Ini().Set("MapContent", "Data", "not-json!");
        var plan = PlacedWeatherReader.Read(broken.Get, ToField);
        Check(plan.Areas.Count == 0 && plan.Notes.Count == 1, "map content that does not read places nothing and says so");
        Check(PlacedWeatherReader.Read(new Ini().Get, ToField).Any == false, "a mission without symbols");
        var tiny = new Ini().Symbol("Polygon", "WX rain", ("GeoPoint1", Geo(0, 0)), ("GeoPoint2", Geo(1, 0))).Symbol("ThreatArrow", "WX rain", ("Bearing", "90"));
        plan = PlacedWeatherReader.Read(tiny.Get, ToField);
        Check(plan.Areas.Count == 0 && plan.Notes.Count == 2, "a polygon of two points and a symbol without a place are left out with a note each");
        var wide = new Ini().Symbol("Circle", "WX thunderstorm", ("GeoPoint", Geo(0, 0)), ("RadiusNm", "60"));
        plan = PlacedWeatherReader.Read(wide.Get, ToField);
        Check(plan.Areas[0].Kind == PlacedKind.Thunderstorms && plan.Areas[0].Density == PlacedWeatherText.Numerous && plan.Notes.Count == 1, "one storm 120 nm wide reads as an area of thunderstorms");
        // A map that stretches east-west (an equirectangular frame at 60 N): the axes follow it.
        double[] Stretch(double lat, double lon) => new[] { (lon - Lon0) * 60, (lat - 60.0) * 60 };
        var north = new Ini().Symbol("Oval", "WX rain", ("GeoPoint", "60,120"), ("RadiusXNm", "10"), ("RadiusZNm", "10"), ("Bearing", "0"));
        var st = PlacedWeatherReader.Read(north.Get, Stretch).Areas[0];
        Check(Near(st.Rx, 20, 0.05) && Near(st.Ry, 10, 0.05), "sizes go through the map's own conversion (" + st.Rx.ToString("0.00") + " x " + st.Ry.ToString("0.00") + ")");
    }

    // 3. Shapes: depth, drift, hours.
    static void Shapes()
    {
        var f = Field(Legacy());
        var storm = f.Solids[0];
        Check(Near(storm.Depth(30, 0, 0), 1) && Near(storm.Depth(35, 0, 0), 0.5, 1e-3) && storm.Depth(41, 0, 0) < 0, "a circle: 1 at its centre, 0.5 half way, outside past its radius");
        Check(Near(storm.Depth(50, 0, 3600), 1, 1e-9) && storm.Depth(30, 0, 3600) < 0, "after an hour at 20 kn toward 090 it is 20 nm east");
        var rain = f.Solids[1];
        Check(rain.Depth(-40 + 29, 20, 0) > 0 && rain.Depth(-40, 20 + 16, 0) < 0 && rain.Depth(-40, 20 + 14, 0) > 0, "an oval: 30 nm east-west, 15 north-south");
        Check(Near(Math.Sqrt(rain.Vx * rain.Vx + rain.Vy * rain.Vy) * 3600, f.SpeedKn, 1e-9), "no course written: it drifts with the mission's flow");
        var fog = f.Solids[2];
        Check(fog.Vx == 0 && fog.Vy == 0 && fog.Depth(19, -50, 7200) > 0 && fog.Depth(0, -50 + 11, 0) < 0 && fog.Depth(0, -50 + 9, 0) > 0, "a rectangle turned to 090 lies 40 nm east-west and stays");
        var snow = f.Solids[3];
        Check(Near(snow.Depth(70, 70, 0), 1) && snow.Depth(61, 70, 0) > 0 && snow.Depth(61, 70, 0) < 0.2 && snow.Depth(59, 70, 0) < 0, "a polygon: deep in its middle, shallow at its edge");
        var line = f.Solids[4];
        Check(Near(line.Depth(-40, 70, 0), 1) && line.Depth(-40, 74, 0) > 0 && line.Depth(-40, 76, 0) < 0 && line.Depth(-63, 70, 0) > 0 && line.Depth(-66, 70, 0) < 0, "a line: a band of its half width, round at its ends");
        Check(line.Depth(-40, 40, 3600) > 0.99, "the squall line 30 nm south after an hour");

        // Hours: grows in over 15 minutes, dies out the same.
        var timed = Field(new Ini().Symbol("Circle", "WX rain, stays, from 1:00 to 3:00", ("GeoPoint", Geo(0, 0)), ("RadiusNm", "10"))).Solids[0];
        Check(timed.Depth(0, 0, 3500) < 0 && timed.Depth(0, 0, 3600 + 450) > 0 && timed.Depth(7.5, 0, 3600 + 225) < 0 && timed.Depth(7.5, 0, 3600 + 900) > 0, "before its hour nothing; then it grows to its size in 15 minutes");
        Check(timed.Depth(0, 0, 10800 - 10) > 0 && timed.Depth(0, 0, 10801) < 0 && Near(timed.Life(7200), 1), "full in between, gone after its last hour");
        var moved = Field(new Ini().Symbol("Circle", "WX rain, from 1:00, moving 000 at 10 kn", ("GeoPoint", Geo(0, 0)), ("RadiusNm", "10"))).Solids[0];
        Check(Near(moved.Depth(0, 10, 3600 + 3600), 1, 1e-9), "a shape is where its weather is when it begins: an hour later 10 nm on");
        Check(timed.Outline(0).Count == 0 && timed.Outline(7200).Count == 24 && line.Outline(0).Count == 4 && fog.Outline(0).Count == 4 && snow.Outline(0, 0.6).Count == 4, "outlines for the map");
        foreach (var a in f.Solids)
            foreach (var q in a.Outline(0, 0.98))
                Check(a.Depth(q[0], q[1], 0) >= 0, "a point just inside " + a.Words() + "'s outline is inside it");
    }

    // 4. In the field: the view, lines of sight, radar.
    static void InTheField()
    {
        var regime = new MissionWeatherRegime { Rain = 0.3, Thunder = 0.1, Fog = 0, Source = "test" };
        var f = Field(Legacy(), 5, regime);
        var b = f.Spec.Baseline;
        Check(f.Solids.Length == 6 && f.Scatters.Length == 0 && f.ShowerCover == 0 && f.Cells.Count == 0, "with placed weather and no switch, no random cells: the author's picture is the weather");
        var z = f.Probe(30, 0, 0, b);
        Check(z.Weather.Rain && z.Weather.Lightning && Near(z.RainMmH, 55) && z.InCell && z.Cell == MissionCellKind.Thunder && z.CellTopM == MissionWeatherField.ThunderTopM && z.Weather.SeaState == 4,
              "the storm's core: rain 55 mm/h, lightning, storm cloud, one sea state more");
        z = f.Probe(30 + 8, 0, 0, b);
        Check(z.Weather.Rain && !z.Weather.Lightning && Near(z.RainMmH, 8 + 47 * 0.2, 1e-6) && z.Weather.SeaState == 3, "the storm's edge: rain, no lightning");
        z = f.Probe(0, 0, 0, b);
        Check(!z.Weather.Rain && !z.Weather.Fog && !z.Weather.Snow && !z.InCell && z.RainMmH == 0, "between the areas the mission's own weather");
        z = f.Probe(-40, 20, 0, b);
        Check(z.Weather.Rain && !z.Weather.Lightning && Near(z.RainMmH, 6) && z.Cell == MissionCellKind.Shower && z.CellTopM == MissionWeatherField.ShowerTopM, "the rain area's middle: 6 mm/h under shower cloud");
        z = f.Probe(0, -50, 0, b);
        Check(z.Weather.Fog && !z.Weather.Rain && z.InCell && z.Cell == MissionCellKind.Fog, "the fog area");
        z = f.Probe(70, 70, 0, b);
        Check(z.Weather.Snow && !z.Weather.Rain && z.RainMmH == 0, "the snow area: snow, no rain rate for radar");
        z = f.Probe(100, -100, 0, b);
        Check(Near(z.RainMmH, 30) && z.RainMmH >= MissionWeatherField.HeavyRainMmH, "heavy rain: 30 mm/h in its middle");
        Check(!f.Probe(30, 0, 0, b, false).Weather.Rain, "the weather the game would hold without zones leaves placed areas out (saves, the view's sea)");
        var view = f.At(30, 0, 0, b, out string why);
        Check(view.Lightning && why.Contains("placed thunderstorm"), "the view's reason names the placed storm: " + why);

        // A line of sight and a radar path through the storm, and clear of it.
        var through = f.Optical(10, 0, 20, 50, 0, 20, 0, b);
        var clear = f.Optical(10, 30, 20, 50, 30, 20, 0, b);
        Check(through.Rain && through.HeavyRain && !clear.Rain && clear.CloudFactor == 1, "a sea-level line of sight through the storm meets heavy rain; one beside it none");
        var high = f.Optical(10, 0, 8000, 50, 0, 8000, 0, b);
        Check(!high.Rain && high.CloudFactor == 0.001, "at 8,000 m the same line runs through the storm's cloud");
        double loss = f.RadarLossDb(10, 0, 20, 50, 0, 20, 0, b, 10, out _), none = f.RadarLossDb(10, 30, 20, 50, 30, 20, 0, b, 10, out _);
        Check(loss > 5 && none == 0, "X band through the storm fades (" + loss.ToString("0.0", CultureInfo.InvariantCulture) + " dB two-way), beside it not");

        // Written sea and wind inside an area; a written rate; a snowy mission.
        var g = Field(new Ini().Symbol("Circle", "WX thunderstorm 80 mm, sea 7, wind N", ("GeoPoint", Geo(0, 20)), ("RadiusNm", "10"))
                               .Symbol("Circle", "WX sea 6", ("GeoPoint", Geo(0, -30)), ("RadiusNm", "10")));
        z = g.Probe(0, 20, 0, b);
        Check(Near(z.RainMmH, 80) && z.Weather.SeaState == 7 && z.Weather.Wind == "N", "a written rate at the core, the written sea state and wind inside");
        z = g.Probe(0, -30, 0, b);
        Check(z.Weather.SeaState == 6 && !z.Weather.Rain && !z.InCell, "an area of sea state only");
        var spec = Spec(3); spec.Baseline = W(3, "N", "Overcast", snow: true);
        PlacedWeatherReader.Read(new Ini().Symbol("Circle", "WX rain", ("GeoPoint", Geo(0, 0)), ("RadiusNm", "10")).Get, ToField).ApplyTo(spec);
        z = new MissionWeatherField(spec).Probe(0, 0, 0, spec.Baseline);
        Check(z.Weather.Snow && !z.Weather.Rain && z.RainMmH == 0, "a rain area in a snowing mission falls as snow");
        Check(g.Outlook().Contains("Thunderstorm in the area") && g.Summary().Contains("2 placed areas"), "the forecaster's outlook and the log name them: " + g.Outlook());
    }

    // 5. Areas of scattered cells, and the day's own cells kept.
    static void Scattered()
    {
        var ini = new Ini().Symbol("Circle", "WX showers, stays", ("GeoPoint", Geo(150, 0)), ("RadiusNm", "50"));
        var f = Field(ini, 21);
        f.Prepare(6 * 3600);
        Check(f.Scatters.Length == 1 && f.ShowerCover == MissionWeatherField.ScatterCover && f.ThunderShare == 0 && f.Spec.RadiusNm >= 209.9, "an area of showers 150 nm out: cells are sown that far, showers only: " + f.Scatters.Length + " " + f.ShowerCover + " " + f.ThunderShare + " " + f.Spec.RadiusNm);
        int inside = 0, outside = 0, wetIn = 0, wetOut = 0;
        foreach (var c in f.Cells)
        {
            double t = c.BornSeconds + c.LifeSeconds / 2;
            if (t < 0) continue;
            f.CellAt(c, t, out double e, out double n);
            bool within = Math.Sqrt((e - 150) * (e - 150) + n * n) < 50;
            if (f.Allowed(c, t)) { if (within) inside++; else outside++; }
        }
        Check(inside > 20 && outside == 0, "cells count only while their centre is in the area (" + inside + " inside, " + outside + " outside)");
        var b = f.Spec.Baseline;
        for (int i = 0; i < 4000; i++)
        {
            double a = i * 2.399963, r = 200 * Math.Sqrt((i + 0.5) / 4000), e = 150 + r * Math.Sin(a), n = r * Math.Cos(a), t = 3600 + i % 7 * 1800;
            bool wet = f.Probe(e, n, t, b).Weather.Rain;
            if (r < 45) { if (wet) wetIn++; } else if (r > 70 && wet) wetOut++;
        }
        Check(wetIn > 5 && wetOut == 0, "rain falls inside the area (" + wetIn + " wet samples) and nowhere well outside it");

        var isolated = Field(new Ini().Symbol("Circle", "WX showers, isolated, stays", ("GeoPoint", Geo(150, 0)), ("RadiusNm", "50")), 21);
        isolated.Prepare(6 * 3600);
        int few = isolated.Cells.Count(c => c.BornSeconds > 0 && isolated.Allowed(c, c.BornSeconds + c.LifeSeconds / 2));
        var numerous = Field(new Ini().Symbol("Circle", "WX showers, numerous, stays", ("GeoPoint", Geo(150, 0)), ("RadiusNm", "50")), 21);
        numerous.Prepare(6 * 3600);
        int many = numerous.Cells.Count(c => c.BornSeconds > 0 && numerous.Allowed(c, c.BornSeconds + c.LifeSeconds / 2));
        Check(few > 0 && many > few * 2, "isolated to numerous: " + few + " to " + many + " cells");

        var storms = Field(new Ini().Symbol("Circle", "WX thunderstorms", ("GeoPoint", Geo(0, 0)), ("RadiusNm", "40")), 4);
        Check(storms.ThunderShare == 1 && storms.Cells.All(c => c.Kind == MissionCellKind.Thunder), "an area of thunderstorms: thunder cells only");
        var mixed = Field(new Ini().Symbol("Circle", "WX showers and thunderstorms", ("GeoPoint", Geo(0, 0)), ("RadiusNm", "40")).Symbol("Circle", "WX fog patches", ("GeoPoint", Geo(0, 80)), ("RadiusNm", "30")), 4);
        Check(mixed.ThunderShare == 0.5 && mixed.FogCover == MissionWeatherField.ScatterFogCover && mixed.Cells.Any(c => c.Kind == MissionCellKind.Fog), "showers with thunderstorms, and fog patches");

        // The detailed switch: the day's own cells stay, beside the drawn storm.
        var regime = new MissionWeatherRegime { Rain = 0.2, Thunder = 0.05, Fog = 0, Source = "test" };
        var only = Field(new Ini().Symbol("Circle", "WX thunderstorm", ("GeoPoint", Geo(30, 0)), ("RadiusNm", "10")), 9, regime);
        var kept = Field(new Ini().Symbol("Circle", "WX thunderstorm", ("GeoPoint", Geo(30, 0)), ("RadiusNm", "10")).Symbol("Label", "WX detailed", ("GeoPoint", Geo(0, 0))), 9, regime);
        var plain = new MissionWeatherField(Spec(9, regime));
        Check(only.Cells.Count == 0 && kept.Cells.Count == plain.Cells.Count && kept.Cells.Count > 0 && kept.Cells.All(c => kept.Allowed(c, c.BornSeconds + 1)), "WX detailed keeps the day's cells as a mission without symbols has them");
        Check(kept.Probe(30, 0, 0, kept.Spec.Baseline).Weather.Lightning, "and the drawn storm is still there");
        // Detailed with an area of showers: the day's share of what is sown, everywhere; all of it in the area.
        var both = Field(new Ini().Symbol("Circle", "WX showers, numerous, stays", ("GeoPoint", Geo(60, 0)), ("RadiusNm", "25")).Symbol("Label", "WX detailed", ("GeoPoint", Geo(0, 0))), 9, regime);
        both.Prepare(6 * 3600);
        int all = both.Cells.Count, allowed = both.Cells.Count(c => both.Allowed(c, Math.Max(0, c.BornSeconds) + 1));
        Check(both.ShowerCover == MissionWeatherField.ScatterCover && allowed > all / 8 && allowed < all, "detailed beside an area of showers: a share of the sown cells count (" + allowed + " of " + all + ")");
        var thin = Field(new Ini().Symbol("Label", "WX detailed, isolated", ("GeoPoint", Geo(0, 0))), 9, regime);
        var thick = Field(new Ini().Symbol("Label", "WX detailed, numerous", ("GeoPoint", Geo(0, 0))), 9, regime);
        Check(Near(thin.ShowerCover, plain.ShowerCover * 0.5) && Near(thick.ShowerCover, plain.ShowerCover * 1.6) && thin.Cells.Count < plain.Cells.Count && thick.Cells.Count > plain.Cells.Count,
              "detailed, isolated or numerous: half or 1.6 times the day's cells");
    }

    // 6. Switches.
    static void Switches()
    {
        Check(PlacedWeatherReader.Mode(Legacy().Get) == PlacedMode.None, "zones alone switch nothing");
        var ini = new Ini().Symbol("Label", "WX historical", ("GeoPoint", Geo(0, 0))).Symbol("Circle", "WX fog", ("GeoPoint", Geo(0, 0)), ("RadiusNm", "5"));
        var plan = PlacedWeatherReader.Read(ini.Get, ToField);
        var spec = Spec(1); plan.ApplyTo(spec);
        Check(PlacedWeatherReader.Mode(ini.Get) == PlacedMode.Historical && plan.Mode == PlacedMode.Historical && plan.Areas.Count == 1 && spec.KeepDay, "historical: METOC's switch, and the day's weather kept when no data set plays");
        ini.Symbol("Label", "WX detailed", ("GeoPoint", Geo(0, 0)));
        Check(PlacedWeatherReader.Mode(ini.Get) == PlacedMode.Historical && PlacedWeatherReader.Read(ini.Get, ToField).Mode == PlacedMode.Historical, "historical wins over detailed");
        ini.Symbol("Label", "WX single", ("GeoPoint", Geo(0, 0)));
        Check(PlacedWeatherReader.Mode(ini.Get) == PlacedMode.Single && PlacedWeatherReader.Read(ini.Get, ToField).Mode == PlacedMode.Single, "single wins over both");
        var modern = new Ini().Set("MapContent", "Data", PlacedWeatherReader.Encode("{\"symbols\":[{\"id\":\"s\",\"kind\":\"Label\",\"labelKey\":\"sLabel\",\"geometry\":{\"shape\":\"Point\",\"centre\":[20,120]}}]}"))
                              .Set("Language_en", "sLabel_en", "WX detailed, numerous");
        plan = PlacedWeatherReader.Read(modern.Get, ToField);
        spec = Spec(1); plan.ApplyTo(spec);
        Check(plan.Mode == PlacedMode.Detailed && plan.Areas.Count == 0 && spec.KeepDay && spec.DayAmount == 1.6, "the detailed switch from a format 2 mission");
    }

    // 7. The tactical map's picture and readout.
    static void Map()
    {
        var f = Field(Legacy());
        var p = MissionWeatherMapRules.Picture(f, 0, -150, -150, 150, 150);
        Check(p.Thunderstorms == 2 && p.Showers == 3 && p.Fog == 1, "six areas drawn: the storm and the squall line, rain, snow and heavy rain, fog (" + p.Thunderstorms + ", " + p.Showers + ", " + p.Fog + ")");
        Check(p.Shapes.Count(s => s.Kind == MapShapeKind.ThunderCore) == 2 && p.Shapes.All(s => s.Closed && s.Points.Count >= 4), "each storm with its core; closed outlines");
        Check(p.Labels.Any(l => l.Text == "Thunderstorm\nmoving E at 20 kn" && Near(l.EastNm, 30)) && p.Labels.Any(l => l.Text == "Fog\nstationary") && p.Labels.Any(l => l.Text.StartsWith("Squall line\nmoving S at 30 kn")),
              "labels say what it is and where it goes");
        var later = MissionWeatherMapRules.Picture(f, 3600, -150, -150, 150, 150);
        Check(later.Labels.Any(l => l.Text.StartsWith("Thunderstorm") && Near(l.EastNm, 50)), "an hour on the storm is drawn 20 nm east");
        Check(MissionWeatherMapRules.Picture(f, 0, 200, 200, 300, 300).Shapes.Count == 0, "nothing in a view box away from them");
        Check(MissionWeatherMapRules.Picture(f, 0, -150, -150, 150, 150, frontsOnly: true).Shapes.Count == 0, "the fronts-only picture leaves them out");
        string hover = MissionWeatherMapRules.Hover(f, 0, 30, 0, f.Spec.Baseline);
        Check(hover != null && hover.StartsWith("Thunderstorm core (placed by the mission)") && hover.Contains("rain 55 mm/h") && hover.Contains("lightning"), "the readout in the storm: " + hover);
        Check(MissionWeatherMapRules.Hover(f, 0, 0, 0, f.Spec.Baseline) == null, "no readout between the areas");
        Check(MissionWeatherMapRules.Hover(f, 0, 0, -50, f.Spec.Baseline).StartsWith("Fog (placed by the mission)"), "the readout in the fog");
    }

    // 8. Cost: sixty-four areas, the most a mission may hold.
    static void Cost()
    {
        var ini = new Ini();
        for (int i = 0; i < 70; i++)
            ini.Symbol(i % 3 == 0 ? "Oval" : "Circle", i % 4 == 0 ? "WX thunderstorm" : "WX rain", ("GeoPoint", Geo(-140 + i % 10 * 30, -90 + i / 10 * 30)), ("RadiusNm", "8"), ("RadiusXNm", "8"), ("RadiusZNm", "5"));
        var sw = Stopwatch.StartNew();
        var plan = PlacedWeatherReader.Read(ini.Get, ToField);
        double read = sw.Elapsed.TotalMilliseconds;
        Check(plan.Areas.Count == PlacedWeatherReader.MaxAreas && plan.Notes.Count == 6, "sixty-four areas at most; the rest left out with a note each");
        var spec = Spec(2); plan.ApplyTo(spec);
        var f = new MissionWeatherField(spec);
        var b = spec.Baseline;
        sw.Restart();
        int wet = 0;
        const int N = 20000;
        for (int i = 0; i < N; i++) if (f.Probe(-150 + i % 200 * 1.5, -100 + i / 200 * 2.0, 600, b).Weather.Rain) wet++;
        double point = sw.Elapsed.TotalMilliseconds * 1000 / N;
        sw.Restart();
        for (int i = 0; i < 2000; i++) f.RadarLossDb(-150, -100 + i % 100 * 2, 20, -100, -100 + i % 100 * 2, 20, 600, b, 10, out _);
        double path = sw.Elapsed.TotalMilliseconds * 1000 / 2000;
        Console.WriteLine("cost: 70 symbols read in " + read.ToString("0.0", CultureInfo.InvariantCulture) + " ms; a point " + point.ToString("0.00", CultureInfo.InvariantCulture) +
                          " us and a 50 nm radar path " + path.ToString("0.0", CultureInfo.InvariantCulture) + " us with 64 areas (" + wet + " of " + N + " points wet)");
        Check(wet > 0 && point < 50 && path < 1500, "a point under 50 us and a radar path under 1.5 ms with the most areas a mission may hold");
    }
}
