using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// Storms that cross a mission's map (runtime/MissionStormRules.cs and its part
// of MissionWeatherRules.cs, PlacedWeatherRules.cs and MissionWeatherMapRules.cs,
// compiled in), under Mono, no Unity:
// 1 a storm's shape: winds, seas, rain, eye, front and hand of its turning;
// 2 the one a play draws from the day's weather: the mission opens as written,
//   the storm comes, passes and goes, and other missions get none;
// 3 what the field, the sensors, the map, the readout and METOC make of it;
// 4 saves: a reload goes on with the same storm, an old save has none;
// 5 the author's own ("WX typhoon"), and what the editor's panel writes;
// 6 with Dynamic Campaign Mod's model (its DLL given): the storms it has near
//   real mission areas in their seasons.
//   mono MissionStormTests.exe [<flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll sest-climate.json]
static class MissionStormTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static string N(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);

    static ViewWeather W(int ss, string wind, string clouds, bool rain = false, bool snow = false, bool fog = false) =>
        new ViewWeather { SeaState = ss, Wind = wind, Clouds = clouds, Rain = rain, Snow = snow, Fog = fog };
    static MissionStorm.Found Typhoon => new MissionStorm.Found { Name = "Typhoon Mina", Tropical = true, WindKn = 95, GaleNm = 170, TowardDeg = 310, SpeedKn = 12, DistanceNm = 500 };
    static MissionStorm.Found Gale => new MissionStorm.Found { Name = "Gale", WindKn = 46, GaleNm = 240, TowardDeg = 60, SpeedKn = 27, DistanceNm = 400 };
    static MissionWeatherSpec Spec(int seed, int sea = 3, string clouds = "Broken") => new MissionWeatherSpec { CentreLat = 18, CentreLon = 125, Baseline = W(sea, "E", clouds), Seed = seed };

    static int Main(string[] args)
    {
        try
        {
            Shape(); Draws(); Field(); Forecast(); Map(); Saves(); Authors(); Panel(); Cost();
            string model = args.Length >= 4 ? Model(args) : "; Dynamic Campaign Mod's model not run";
            Console.WriteLine("Mission storms: " + checks + " checks passed" + timing + model + "; no Unity, no PC gameplay claim.");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }
    static string timing = "";

    static void Shape()
    {
        var s = MissionStorm.Shape("Typhoon Mina", true, false, 95, 120, false);
        s.TowardDeg = 0; s.SpeedKn = 0;
        Check(s.HasEye && Math.Abs(s.WindAt(s.CoreNm) - 95) < 1e-9 && Math.Abs(s.WindAt(s.GaleNm) - 34) < 1e-9 && s.WindAt(0) == 0 && s.WindAt(s.ReachNm) == 0, "strongest at its core, 34 kn at its gale radius, calm in the eye, nothing beyond its reach");
        double last = 1e9;
        for (double r = s.CoreNm; r < s.ReachNm; r += 1) { double v = s.WindAt(r); Check(v <= last + 1e-9, "the wind falls outward"); last = v; }
        var eye = s.At(0, 0, 0); var wall = s.At(s.CoreNm, 0, 0); var shield = s.At(0, s.ShieldNm - 3, 0);
        Check(eye.Part == MissionStormPart.Eye && eye.RainMmH == 0 && eye.Clouds == "Scattered_1", "the eye is dry and half clear");
        Check(wall.Part == MissionStormPart.EyeWall && wall.RainMmH > 50 && wall.Thunder && wall.SeaState == 12, "the eye wall pours: " + N(wall.RainMmH) + " mm/h");
        Check(shield.Part == MissionStormPart.Shield && shield.RainMmH >= 8 && shield.RainMmH < 12 && shield.Clouds == "Overcast", "steady rain round it");
        int band = 0, dry = 0;
        for (int a = 0; a < 360; a += 3) { double r = s.GaleNm * 0.75; var p = s.At(r * Math.Sin(a * Math.PI / 180), r * Math.Cos(a * Math.PI / 180), 0); if (p.Part == MissionStormPart.Band) band++; else { dry++; Check(p.Part == MissionStormPart.Edge && p.RainMmH == 0, "between the bands it is dry"); } }
        Check(band > 25 && dry > 40, "rain in bands further out, with dry lanes: " + band + " of 120 wet");
        // Anticlockwise and inward north of the equator: east of the centre the wind comes from the south-south-east.
        Check(Math.Abs(s.At(50, 0, 0).FromDeg - 160) < 1e-6 && s.At(50, 0, 0).Wind == "S" && Math.Abs(s.At(0, 50, 0).FromDeg - 70) < 1e-6, "it turns anticlockwise: " + N(s.At(50, 0, 0).FromDeg));
        var south = MissionStorm.Shape("Cyclone", true, true, 95, 120, false);
        Check(Math.Abs(south.At(50, 0, 0).FromDeg - 20) < 1e-6, "and clockwise south of the equator");

        var low = MissionStorm.Shape("Gale", false, false, 50, 150, false);
        low.TowardDeg = 60;
        double front = low.FrontBearing(80) * Math.PI / 180;
        var cold = low.At(80 * Math.Sin(front), 80 * Math.Cos(front), 0);
        Check(cold.Part == MissionStormPart.Front && cold.Thunder && cold.RainMmH > 25 && cold.DistanceNm > 79.9, "a cold front trails from the low");
        Check(Math.Cos(front) < 0 && Math.Sin(front) < 0, "toward the equator and behind it");
        Check(low.At(80 * Math.Sin(1), 80 * Math.Cos(1), 0).Part == MissionStormPart.Shield && low.At(80, -80, 0).Part == MissionStormPart.Edge, "rain ahead of it, none on its warm side");
        var mirror = MissionStorm.Shape("Gale", false, true, 50, 150, false);
        Check(Math.Cos(mirror.FrontBearing(80) * Math.PI / 180) > 0, "south of the equator the front lies north of it");
        for (double kn = 0; kn < 200; kn += 1.7) Check(MissionStorm.SeaOf(kn) >= 0 && MissionStorm.SeaOf(kn) <= 12, "a sea state the game has");
        Check(MissionStorm.SeaOf(34.1) == 8 && MissionStorm.SeaOf(13) == 4 && MissionStorm.SeaOf(64) == 12, "the game's own table of wind and sea");
        foreach (var storm in new[] { s, south, low, mirror })
            for (double e = -260; e <= 260; e += 7) for (double n = -260; n <= 260; n += 7)
                {
                    var p = storm.At(e, n, 3000);
                    if (p.WindKn < 0 || p.WindKn > storm.WindKn + 1e-9 || p.RainMmH < 0 || p.RainMmH > 60 || (p.Clouds != null && LocalWeatherPolicy.CloudIndex(p.Clouds) < 0) || (p.RainMmH > 0 && p.Clouds != "Overcast") || !p.Inside && p.WindKn > 0) Check(false, "nothing out of bounds at " + e + ", " + n);
                }
        checks++;
    }

    static void Draws()
    {
        int got = 0;
        foreach (var found in new[] { Typhoon, Gale })
            for (int seed = 1; seed <= 400; seed++)
            {
                var s = MissionStorm.Draw(found, seed);
                if (s == null) continue;
                got++;
                Check(!s.At(0, 0, 0).Inside, "the mission opens as written at its centre");
                double pass = s.At(0, 0, s.ClosestSeconds(0, 0)).DistanceNm, hours = s.ClosestSeconds(0, 0) / 3600;
                if (pass > MissionStorm.PassNm + 1e-6 || hours < 2 || hours > 18) Check(false, "it passes near, in the hours of a long mission: " + N(pass) + " nm, " + N(hours) + " h");
                double first = Enumerable.Range(0, 24 * 60).First(m => s.At(0, 0, m * 60.0).Inside) / 60.0;
                if (first > 4) Check(false, "its first winds come within four hours: " + N(first));
                if (s.At(0, 0, 40 * 3600).Inside) Check(false, "and it is gone in the end");
                Check(s.SpeedKn >= MissionStorm.MinSpeedKn && s.GaleNm <= (s.Tropical ? 130 : 170) && s.TowardDeg == found.TowardDeg && s.Name == found.Name, "its own name and course, in a size the map shows");
                var again = MissionStorm.Draw(found, seed);
                Check(again.Write() == s.Write(), "one seed, one storm");
            }
        Check(got > 600 && got < 680, "four plays in five get it: " + got + " of 800");
        Check(Enumerable.Range(1, 50).All(k => MissionStorm.Draw(null, k) == null), "no storm that day, none in the mission");
        var far = Typhoon; far.DistanceNm = 950;
        Check(Enumerable.Range(1, 50).All(k => MissionStorm.Draw(far, k) == null), "nor for one an ocean away");

        Check(Spec(1).TakesStorm, "a mission without weather of its own takes one");
        Check(!Spec(1, clouds: "Clear").TakesStorm, "a clear sky stays clear");
        var timed = Spec(1); timed.Changes.Add(new ScriptedWeather { AtSeconds = 1800, Rain = true });
        Check(!timed.TakesStorm, "the author's timed weather is left alone");
        var placed = Spec(1); placed.Placed.Add(new PlacedWeather { Kind = PlacedKind.Rain, Rx = 5, Ry = 5, Reach = 5 });
        Check(!placed.TakesStorm, "so is weather placed in the editor");
        placed.KeepDay = true;
        Check(placed.TakesStorm, "unless the author asked for the day's own beside it");
        var second = Spec(1); second.Storms.Add(new MissionStorm());
        Check(!second.TakesStorm, "one storm at a time");
    }

    static MissionWeatherField Field(MissionStorm s, int sea = 3, bool snow = false, bool fog = false)
    {
        var spec = Spec(7, sea);
        spec.Baseline = W(sea, "E", "Broken", snow: snow, fog: fog);
        if (s != null) spec.Storms.Add(s);
        return new MissionWeatherField(spec);
    }
    static MissionStorm Mine(MissionStorm.Found found) => Enumerable.Range(1, 60).Select(k => MissionStorm.Draw(found, k)).First(s => s != null && s.At(0, 0, s.ClosestSeconds(0, 0)).DistanceNm < 25);

    static void Field()
    {
        var s = Mine(Typhoon);
        var f = Field(s);
        var none = Field(null);
        for (double e = -90; e <= 90; e += 15) for (double n = -90; n <= 90; n += 15)
                if (!s.At(e, n, 0).Inside && !f.Probe(e, n, 0, f.Spec.Baseline).Weather.Equals(none.Probe(e, n, 0, f.Spec.Baseline).Weather)) Check(false, "away from the storm nothing changes");
        checks++;
        double close = s.ClosestSeconds(0, 0);
        s.CentreAt(close, out double ce, out double cn);
        double we = ce + s.CoreNm, wn = cn;
        var wall = f.Probe(we, wn, close, f.Spec.Baseline);
        Check(wall.Weather.Rain && wall.Weather.Lightning && wall.Weather.SeaState == 12 && wall.RainMmH > 45 && wall.InCell && wall.CellTopM == MissionWeatherField.ThunderTopM, "the sensors see the eye wall");
        var eye = f.Probe(ce, cn, close, f.Spec.Baseline);
        Check(!eye.Weather.Rain && eye.RainMmH == 0, "and nothing falling in the eye");
        double clear = f.RadarLossDb(-90, 0, 20, -60, 0, 20, 0, f.Spec.Baseline, 10, out _), through = f.RadarLossDb(ce - 40, cn, 20, ce + 40, cn, 20, close, f.Spec.Baseline, 10, out _);
        Check(through > clear + 20, "an X band radar fades through it: " + N(through) + " dB");
        var look = f.Optical(ce - 40, cn, 20, ce + 40, cn, 20, close, f.Spec.Baseline);
        Check(look.Rain && look.HeavyRain, "eyes too");
        Check(f.Optical(ce - 40, cn, 6000, ce + 40, cn, 6000, close, f.Spec.Baseline).CloudFactor < 0.01, "its cloud hides an aircraft at 6,000 m");
        Check(f.Probe(we, wn, close, f.Spec.Baseline, false).Weather.Equals(f.Spec.Baseline), "the mission's own weather, as a save writes it, has no storm in it");
        f.At(we, wn, close, f.Spec.Baseline, out string why);
        Check(why.Contains("the eye wall of Typhoon Mina"), "the log says where: " + why);
        Check(MissionWeatherField.ViewSea(3, 12) == 8 && MissionWeatherField.ViewSea(3, 5) == 5 && MissionWeatherField.ViewSea(9, 6) == 9, "on the game's one sea a storm counts to 8");
        var foggy = Field(s, 3, fog: true);
        Check(!foggy.Probe(we, wn, close, foggy.Spec.Baseline).Weather.Fog && foggy.Probe(0, 0, 0, foggy.Spec.Baseline).Weather.Fog, "its wind clears fog");
        var rough = Field(s, 10);
        s.CentreAt(close, out ce, out cn);
        Check(rough.Probe(ce + s.GaleNm, cn, close, rough.Spec.Baseline).Weather.SeaState == 10, "it never calms a rougher sea");

        // A winter low brings snow, a cyclone never does.
        var low = Mine(Gale); low.Snow = true;
        var cold = Field(low);
        double at = low.ClosestSeconds(0, 0);
        low.CentreAt(at, out ce, out cn);
        var snow = cold.Probe(ce + 5, cn + 20, at, cold.Spec.Baseline);
        Check(snow.Weather.Snow && !snow.Weather.Rain && snow.RainMmH == 0, "a winter low brings snow");
        // Two storms: the stronger wind counts.
        var two = Spec(3); two.Storms.Add(MissionStorm.Shape("A", true, false, 60, 100, false)); two.Storms.Add(MissionStorm.Shape("B", true, false, 110, 100, false));
        two.Storms[0].SpeedKn = two.Storms[1].SpeedKn = 10; two.Storms[1].East = 60;
        Check(new MissionWeatherField(two).StormAt(60 + two.Storms[1].CoreNm, 0, 0).Storm.Name == "B", "between two storms the stronger counts");
    }

    static void Forecast()
    {
        foreach (var found in new[] { Typhoon, Gale })
        {
            var s = Mine(found);
            var f = Field(s);
            double close = s.ClosestSeconds(0, 0);
            var list = f.StormArrivals(0, 0, 0);
            Check(list.Count >= 3 && list.Count <= 14 && list.Zip(list.Skip(1), (a, b) => b.AtSeconds > a.AtSeconds).All(x => x), found.Name + ": METOC gets its coming and going, " + list.Count + " changes");
            Check(list.First().AtSeconds > 0 && list.First().SeaState > 3 && list.Any(c => c.Rain == true && c.AtSeconds < close), "winds first, then its rain");
            Check(list.Max(c => c.SeaState) == 8 && list.All(c => c.SeaState <= 8), "seas as the player will meet them");
            var end = f.StormArrivals(0, 0, close).Last();
            Check(end.AtSeconds > close && end.SeaState == 3 && end.Rain == false && end.Wind == "E", "and the mission's own weather after it");
            foreach (var c in list.Where(c => c.Rain == true))
                if (!f.StormAt(0, 0, c.AtSeconds).Inside) Check(false, "rain is forecast where the storm is");
            // An hour later the same changes keep their times and keys.
            var later = f.StormArrivals(0, 0, 3700);
            foreach (var c in later.Where(c => c.AtSeconds <= 24 * 3600))
                if (!list.Any(x => x.AtSeconds == c.AtSeconds && x.Id == c.Id && x.SeaState == c.SeaState)) Check(false, "the forecast holds: " + c.Id + " at " + N(c.AtSeconds / 3600));
            checks++;
            var forecast = Metoc.FromModel(MetocState.Of(f.Spec.Baseline), MetocState.Of(f.Spec.Baseline), new DateTime(2028, 9, 3, 6, 0, 0, DateTimeKind.Utc), 0, list, f.StormOutlook(0, 0, 0) + " " + f.Outlook(), "the unit in view");
            Check(forecast.Windows.Count >= 3 && forecast.Steps.Max(x => x.State.SeaState) == 8, "windows and hours for the Intel screen");
            string outlook = f.StormOutlook(0, 0, 0);
            Check(outlook.StartsWith(found.Name + ", winds to ") && outlook.Contains(" of here, moving " + (found.Tropical ? "NW" : "NE") + " at ") && outlook.Contains("Closest here in about "), outlook);
            Check(f.StormOutlook(0, 0, close + 7200).EndsWith("Moving away."), "after it has passed: " + f.StormOutlook(0, 0, close + 7200));
            if (found.Tropical) timing += "; \"" + outlook + "\"";
        }
        Check(Field(null).StormArrivals(0, 0, 0).Count == 0 && Field(null).StormOutlook(0, 0, 0) == "", "no storm, no word of one");
    }

    static void Map()
    {
        var s = Mine(Typhoon);
        var f = Field(s);
        var p = MissionWeatherMapRules.Picture(f, 0, -400, -400, 400, 400, true);
        int Count(MapShapeKind k) => p.Shapes.Count(x => x.Kind == k);
        Check(p.Storms == 1 && Count(MapShapeKind.StormGale) == 1 && Count(MapShapeKind.StormRain) == 1 && Count(MapShapeKind.StormCore) == 1 && Count(MapShapeKind.StormTrack) == 1 && Count(MapShapeKind.StormMarks) == 3, "gales, rain, core, track and three marks");
        Check(Count(MapShapeKind.Shower) + Count(MapShapeKind.Fog) + Count(MapShapeKind.Thunder) == 0, "and none of the day's showers: the map stays clear");
        Check(p.Labels.Count == 4 && p.Labels[0].Text.StartsWith("Typhoon Mina\n95 kn, moving NW at ") && p.Labels.Skip(1).Select(l => l.Text).SequenceEqual(new[] { "+3 h", "+6 h", "+12 h" }), "named, with its hours: " + string.Join(" / ", p.Labels.Select(l => l.Text.Replace("\n", ", "))));
        s.CentreAt(6 * 3600, out double e6, out double n6);
        Check(Math.Abs(p.Labels[2].EastNm - e6) < 1e-9 && Math.Abs(p.Labels[2].NorthNm - n6) < 1e-9, "the marks lie where it will be");
        Check(MissionWeatherMapRules.Picture(f, 60 * 3600, -100, -100, 100, 100, true).Shapes.Count == 0, "nothing once it is far away");
        double close = s.ClosestSeconds(0, 0);
        string hover = MissionWeatherMapRules.Hover(f, close - 3 * 3600, 0, 0, f.Spec.Baseline);
        Check(hover != null && hover.StartsWith("Typhoon Mina: ") && hover.Contains(" kn, sea state ") && hover.Contains("Its centre is nearest here in 3 h"), "the readout: " + hover?.Replace("\n", " / "));
        var low = Field(Mine(Gale));
        var q = MissionWeatherMapRules.Picture(low, 0, -500, -500, 500, 500, true);
        Check(q.Shapes.Count(x => x.Kind == MapShapeKind.StormFront) == 1 && q.Shapes.All(x => x.Kind != MapShapeKind.StormCore), "a low has its cold front in place of a core");
        // The outline drawn is where it rains.
        var storm = Mine(Gale);
        storm.CentreAt(0, out double ce, out double cn);
        foreach (var o in storm.RainOutline())
            if (storm.At(ce + o[0] * 0.95, cn + o[1] * 0.95, 0).RainMmH <= 0) Check(false, "rain inside the outline");
        checks++;
    }

    static void Saves()
    {
        var f = Field(Mine(Typhoon));
        var kv = MissionWeatherSave.Write(f, 5400);
        var d = kv.ToDictionary(x => x.Key, x => x.Value);
        Check(d["Storms"] == "1" && d["Storm1"].StartsWith("Typhoon Mina|100|"), "the save holds it: " + d["Storm1"]);
        var spec = MissionWeatherSave.Read(k => d.TryGetValue(k, out var v) ? v : "", out double offset, out string error);
        Check(spec != null && error == null && offset == 5400 && spec.Storms.Count == 1, "and reads");
        var g = new MissionWeatherField(spec);
        for (double t = 0; t < 20 * 3600; t += 1700) for (double e = -80; e <= 80; e += 32)
            {
                var a = f.StormAt(e, 11, t); var b = g.StormAt(e, 11, t);
                if (a.Part != b.Part || a.WindKn != b.WindKn || a.RainMmH != b.RainMmH || a.FromDeg != b.FromDeg) Check(false, "a reload goes on with the same storm");
            }
        checks++;
        d.Remove("Storms");
        Check(MissionWeatherSave.Read(k => d.TryGetValue(k, out var v) ? v : "", out _, out _).Storms.Count == 0, "a save from before has none");
        d["Storms"] = "3"; d["Storm2"] = "rubbish"; d["Storm3"] = "X|100|1|2|3|4|5|6|7|NaN";
        Check(MissionWeatherSave.Read(k => d.TryGetValue(k, out var v) ? v : "", out _, out _).Storms.Count == 1, "what does not read is left out");
        Check(!MissionWeatherSave.Write(Field(null), 0).Any(x => x.Key.StartsWith("Storm")), "a mission without one writes nothing new");
        var authored = Spec(5); var mine = Mine(Typhoon); mine.Placed = true; authored.Storms.Add(mine);
        Check(!MissionWeatherSave.Write(new MissionWeatherField(authored), 0).Any(x => x.Key.StartsWith("Storm")), "an author's is read from the mission's symbols again");
        string odd = MissionStorm.Shape("A|B", true, false, 90, 100, false).Write();
        Check(MissionStorm.Read(odd).Name == "A/B", "a name with a bar in it");
    }

    static void Authors()
    {
        PlacedSettings P(string label, List<string> notes = null) => PlacedWeatherText.Parse(label, notes);
        var t = P("WX typhoon, 95 kn, moving 320 at 14 kn");
        Check(t.Kind == PlacedKind.Cyclone && t.WindKn == 95 && t.TowardDeg == 320 && t.SpeedKn == 14 && t.Title == "Typhoon", "WX typhoon");
        t = P("WX hurricane named iris, winds to 120 kn, moving NW at 10 kn, from 2:00");
        Check(t.Kind == PlacedKind.Cyclone && t.Title == "Hurricane Iris" && t.WindKn == 120 && t.SpeedKn == 10 && t.FromSeconds == 7200, "a name, a wind and an hour: " + t.Title);
        t = P("WX tropical storm, category 3, stays");
        Check(t.Kind == PlacedKind.Cyclone && t.Title == "Tropical storm" && t.WindKn == 105 && t.Stays, "a category");
        t = P("WX deep low, moving NE at 25 kn");
        Check(t.Kind == PlacedKind.DeepLow && double.IsNaN(t.WindKn) && t.SpeedKn == 25 && t.Title == "Deep low", "WX deep low");
        var notes = new List<string>();
        Check(P("WX cyclone, wind 25 kn", notes).WindKn == 40 && notes.Count == 1, "a storm blows at least 40 kn");
        foreach (var (label, kind) in new[] { ("WX storm", PlacedKind.Thunderstorm), ("WX thunderstorm", PlacedKind.Thunderstorm), ("WX low fog", PlacedKind.Fog), ("WX storms", PlacedKind.Thunderstorms), ("WX rain, wind NW", PlacedKind.Rain), ("WX squall line, 8 nm wide, moving SE at 25 kn", PlacedKind.Thunderstorm), ("WX sea 6, wind SW", PlacedKind.None) })
            Check(P(label).Kind == kind, label + " reads as before");

        double[] ToField(double lat, double lon) => new[] { (lon - 125) * 60 * Math.Cos(18 * Math.PI / 180), (lat - 18) * 60 };
        var circle = new PlacedSymbol { Id = "a", Kind = "Circle", Label = "WX typhoon named mina, 110 kn, moving 320 at 14 kn", Lat = 16, Lon = 127, RadiusNm = 150 };
        var plan = PlacedWeatherReader.Plan(new List<PlacedSymbol> { circle }, ToField);
        var spec = Spec(9); plan.ApplyTo(spec); plan.ApplyTo(spec);
        Check(plan.Areas.Count == 1 && spec.Placed.Count == 0 && spec.Storms.Count == 1, "one storm of the mission's, however often the symbols are read");
        var s = spec.Storms[0];
        Check(s.Placed && s.Title() == "Typhoon Mina" && s.WindKn == 110 && Math.Abs(s.GaleNm - 150) < 1 && s.TowardDeg == 320 && Math.Abs(s.North + 120) < 1e-6 && !s.South, "with the author's size, wind, place and course");
        spec.Regime = new MissionWeatherRegime { Rain = 0.4, Thunder = 0.1, Fog = 0.1, Source = "test" };
        var f = new MissionWeatherField(spec);
        Check(f.StormAt(s.East, s.North, 0).Part == MissionStormPart.Eye && f.Outlook() == "" && f.StormOutlook(0, 0, 0).StartsWith("Typhoon Mina, winds to 110 kn"), "it plays, and the day's own showers stay away");
        Check(!f.Cells.Any(c => f.Allowed(c, c.BornSeconds + c.LifeSeconds / 2)), "as with any weather an author places");
        // With the mission's wind when no course is written; an hour's growth at a start in the mission.
        var drift = Spec(9); PlacedWeatherReader.Plan(new List<PlacedSymbol> { new PlacedSymbol { Id = "b", Kind = "Label", Label = "WX gale, from 3:00", Lat = -18, Lon = 125 } }, ToField).ApplyTo(drift);
        var g = new MissionWeatherField(drift);
        Check(g.Storms[0].SpeedKn == g.SpeedKn && g.Storms[0].TowardDeg == g.TowardDeg && g.Storms[0].South && Math.Abs(g.Storms[0].GaleNm - PlacedWeatherReader.DefaultStormRadiusNm) < 0.1, "with the mission's flow");
        double E(double at) { g.Storms[0].CentreAt(at, out double e, out double n); return g.StormAt(e + 60, n, at).WindKn; }
        Check(E(10000) == 0 && E(3 * 3600 + 1800) > 0 && E(4.5 * 3600) > 1.5 * E(3 * 3600 + 1800), "it grows from its hour on");
    }

    static void Panel()
    {
        foreach (var kind in new[] { PlacedKind.Cyclone, PlacedKind.DeepLow })
        {
            string label = EditorLabel.Fresh(kind);
            var s = PlacedWeatherText.Parse(label);
            Check(s.Kind == kind && s.WindKn >= 50 && s.SpeedKn >= 15 && EditorLabel.FreshRadius(kind) >= 100, label);
            string written = EditorLabel.Write(s);
            var again = PlacedWeatherText.Parse(written);
            Check(again.Kind == kind && again.WindKn == s.WindKn && again.SpeedKn == s.SpeedKn && again.TowardDeg == s.TowardDeg && EditorLabel.Write(again) == written, "the panel writes what it reads: " + written);
        }
        foreach (string label in new[] { "WX typhoon named mina, winds 95 kn, moving 320 at 14 kn", "WX tropical storm, winds 60 kn, stays", "WX gale, moving 045 at 25 kn", "WX super typhoon named haiyan, winds 160 kn, moving 290 at 20 kn, from 1:30" })
            Check(EditorLabel.Write(PlacedWeatherText.Parse(label)) == label, label + " comes back as it was: " + EditorLabel.Write(PlacedWeatherText.Parse(label)));
        var turned = PlacedWeatherText.Parse("WX typhoon named mina, winds 95 kn, moving 320 at 14 kn");
        turned.Kind = PlacedKind.DeepLow;
        Check(EditorLabel.Write(turned).StartsWith("WX deep low, winds 95 kn"), "another kind drops the old name: " + EditorLabel.Write(turned));
        turned.Kind = PlacedKind.Rain;
        Check(PlacedWeatherText.Parse(EditorLabel.Write(turned)).Kind == PlacedKind.Rain, "and plain rain is plain rain: " + EditorLabel.Write(turned));
    }

    static void Cost()
    {
        var f = Field(Mine(Typhoon));
        double t = f.Storms[0].ClosestSeconds(0, 0), sum = 0;
        var clock = Stopwatch.StartNew();
        const int n = 200000;
        for (int i = 0; i < n; i++) sum += f.Probe(i % 180 - 90, i / 180 % 180 - 90, t, f.Spec.Baseline).RainMmH;
        double us = clock.Elapsed.TotalMilliseconds * 1000 / n;
        Check(us < 5 && sum > 0, "a sensor's look at one place takes " + N(us, "0.00") + " us");
        timing += "; a place in a storm takes " + N(us, "0.00") + " us";
    }

    static string Model(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Type R(string n) => rt.GetType("Sest.RuntimeFixes." + n, true);
        object Go(Type t, string name, params object[] a) => t.GetMethods(All).First(m => m.Name == name && m.GetParameters().Length == a.Length).Invoke(null, a);
        Check((bool)Go(R("WorldClimate"), "Bind", dcm), "world climate binds");
        object spec = Go(R("ClimateSidecar"), "Parse", File.ReadAllText(args[3]), null);
        Go(R("WorldWeatherSource"), "Bind", dcm);
        var found = R("MissionStorm").GetNestedType("Found", All);
        object Get(object o, string f) => found.GetField(f, All).GetValue(o);
        var modelType = dcm.GetType("DynamicCampaignMod.Core.Sim.WeatherModel", true);
        var boundsType = dcm.GetType("DynamicCampaignMod.Core.Data.GeoBounds", true);
        var said = new List<string>();
        double Near(string where, double lat, double lon, int month, out double tropical, out double snow)
        {
            object theatre = Go(R("WorldClimate"), "Build", spec, lon, null);
            int hit = 0, warm = 0, cold = 0; const int plays = 24;
            for (int k = 0; k < plays; k++)
            {
                object b = Activator.CreateInstance(boundsType);
                boundsType.GetField("latMin").SetValue(b, Math.Max(-89, lat - 20)); boundsType.GetField("latMax").SetValue(b, Math.Min(89, lat + 20));
                boundsType.GetField("lonMin").SetValue(b, lon - 30); boundsType.GetField("lonMax").SetValue(b, lon + 30);
                object model = modelType.GetConstructor(new[] { theatre.GetType(), typeof(int), boundsType }).Invoke(new[] { theatre, (object)(1000 + k * 77), b });
                object f = Go(R("WorldWeatherSource"), "SeasonStorm", model, lat, lon, new DateTime(2028, month, 3 + k, 6, 0, 0, DateTimeKind.Utc));
                if (f == null) continue;
                hit++;
                if ((bool)Get(f, "Tropical")) warm++;
                if ((bool)Get(f, "Snow")) cold++;
                double kn = (double)Get(f, "WindKn"), v = (double)Get(f, "SpeedKn"), far = (double)Get(f, "DistanceNm");
                string name = (string)Get(f, "Name");
                if (!(kn >= 34 && kn <= 190 && v >= 0 && v < 80 && far <= 900) || (bool)Get(f, "South") != lat < 0 && Math.Abs(lat) > 16 || name != null && name.Contains("hPa")) Check(false, "a storm as DCM has it: " + name + " " + kn + " kn, " + v + " kn, " + far);
                // The same numbers through the rules compiled in here.
                var mine = MissionStorm.Draw(new MissionStorm.Found { Name = name, Tropical = (bool)Get(f, "Tropical"), South = (bool)Get(f, "South"), Snow = (bool)Get(f, "Snow"), WindKn = kn, GaleNm = (double)Get(f, "GaleNm"), TowardDeg = (double)Get(f, "TowardDeg"), SpeedKn = v, DistanceNm = far }, k + 1);
                if (mine != null && (mine.At(0, 0, 0).Inside || string.IsNullOrEmpty(mine.Title()))) Check(false, "and it makes a mission's storm");
            }
            checks++;
            tropical = (double)warm / plays; snow = (double)cold / plays;
            said.Add(where + " " + N(100.0 * hit / plays, "0") + " %" + (warm > 0 ? " (" + N(100 * tropical, "0") + " cyclones)" : cold > 0 ? " (" + N(100 * snow, "0") + " with snow)" : ""));
            return (double)hit / plays;
        }
        double norway = Near("Norwegian Sea in January", 68, 8, 1, out _, out double arctic);
        double summer = Near("in July", 68, 8, 7, out _, out _);
        double luzon = Near("Luzon Strait in September", 20.5, 121, 9, out double typhoons, out _);
        double redSea = Near("Red Sea in May", 18, 40, 5, out _, out _);
        double south = Near("Southern Ocean in July", -52, 60, 7, out _, out _);
        double gulf = Near("Gulf in June", 26, 53, 6, out _, out _);
        Check(norway > 0.2 && norway > 2 * summer && arctic > 0, "gales in the Norwegian winter: " + string.Join(", ", said));
        Check(typhoons > 0.15 && luzon >= typhoons, "typhoons off Luzon in September: " + string.Join(", ", said));
        Check(redSea < 0.15 && gulf < 0.15 && south > 0.4, "and quiet seas where they are quiet: " + string.Join(", ", said));
        return "; days with a storm within 900 nm in the ten about them: " + string.Join(", ", said);
    }
}
