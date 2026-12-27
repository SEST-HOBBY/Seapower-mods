using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// MNO's world weather picture (runtime/WeatherPictureRules.cs, WorldWeatherSource.cs,
// WorldWeatherMap.cs), under Mono without Unity or Noesis:
// 1 the rules on made-up weather: the sun; the rate and its colours; cloud
//   only where there is cover, rain only near rain and never on dry land far
//   from it, snow in snow's colour; the picture closes at the date line, is the
//   same twice, moves on without a jump and not at all between two paints of
//   one hour; a cyclone's eye; night; sea ice under the cloud; the readout's
//   words never against the weather; the colour bar;
// 2 against the reviewed Dynamic Campaign Mod image: every member bound, the
//   layer's number free in DCM's enum, kept as text and read back, and DCM's
//   own storm scale for it without MNO;
// 3 DCM's own WeatherFrame.Build with the prefix on: the picture for our layer
//   and DCM's bytes for its six; ice under the picture and not over it;
// 4 the mission editor's globe: the patch lies on the unit sphere the right way
//   out, the picture's seam is closed, one hour of the world is painted with the
//   date's ice, and its readout says what DCM has there;
// 5 the lattice read from DCM's grid sample by sample; the readout's line
//   against DCM's own sample for hundreds of places.
// 6 the tactical map's Layers menu: the campaign's storms and the mission's
//   weather never both.
//   mono WorldWeatherMapTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <GCO campaign.json>
static class WorldWeatherMapTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static TextWriter console;
    static StringWriter log;
    static void Check(bool ok, string why)
    {
        checks++;
        if (!ok) throw new Exception("FAILED: " + why);
    }
    static object Get(object value, string field)
    {
        Type t = value as Type ?? value.GetType();
        var f = t.GetField(field, All) ?? throw new MissingFieldException(t.FullName, field);
        return f.GetValue(value is Type ? null : value);
    }
    static void Set(object value, string field, object data)
    {
        Type t = value as Type ?? value.GetType();
        (t.GetField(field, All) ?? throw new MissingFieldException(t.FullName, field)).SetValue(value is Type ? null : value, data);
    }
    static object Call(object target, string name, params object[] args)
    {
        Type t = target as Type ?? target.GetType();
        var m = t.GetMethods(All).Where(x => x.Name == name && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null || p.ParameterType.IsInstanceOfType(a) || p.ParameterType.IsByRef).All(x => x)).FirstOrDefault() ?? throw new MissingMethodException(t.FullName, name);
        try { return m.Invoke(target is Type ? null : target, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }
    static string N(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);
    static DateTime Utc(int y, int m, int d, int h = 12, int min = 0) => new DateTime(y, m, d, h, min, 0, DateTimeKind.Utc);

    static int Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        console = Console.Out; log = new StringWriter();
        Console.SetOut(log);
        try
        {
            Sun(); Rates(); Cloud(); Rain(); Continuity(); Cyclone(); Ground(); Words(); Legend(); Globe(); Seam();
            Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
            var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
            var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
            var dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
            var map = rt.GetType("Sest.RuntimeFixes.WorldWeatherMap", true);
            Bindings(map, dcm, game);
            Frames(rt, map, dcm, Path.GetFullPath(args[3]));
            Editor(rt, dcm, game, Path.GetFullPath(args[3]));
            Menu(rt);
        }
        catch (Exception e)
        {
            Console.SetOut(console);
            Console.WriteLine(log.ToString());
            Console.WriteLine(e);
            return 1;
        }
        Console.SetOut(console);
        Console.WriteLine("world weather map: " + checks + " checks passed" + timing);
        return 0;
    }
    static string timing = "";

    // ---- 6 ----

    // One weather entry in the Layers menu at a time (TacticalMapHost.Listed).
    static void Menu(Assembly rt)
    {
        var listed = rt.GetType("Sest.RuntimeFixes.TacticalMapHost", true).GetMethod("Listed", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(IList), typeof(object), typeof(bool) }, null);
        Check(listed != null, "the menu's helper is there");
        object storms = new object(), mission = new object(), depth = new object();
        var menu = new System.Collections.ObjectModel.ObservableCollection<object> { depth, storms };
        int changes = 0;
        menu.CollectionChanged += (s, e) => changes++;
        void List(object layer, bool on) => listed.Invoke(null, new[] { menu, layer, (object)on });
        List(storms, true); Check(changes == 0 && menu.Count == 2, "an entry that stands there is left alone");
        List(storms, false); List(mission, true); Check(menu.SequenceEqual(new[] { depth, mission }), "the campaign's storms give way to the mission's weather");
        List(storms, false); Check(changes == 2, "once each");
        List(mission, false); List(storms, true); Check(menu.SequenceEqual(new[] { depth, storms }), "and back in a campaign battle");
    }

    // ---- 1 ----

    static WeatherLattice Lattice(double step, DateTime utc, Action<WeatherLattice, int, double, double> fill, double south = -80, double north = 80, double west = -180, double east = 180)
    {
        var g = new WeatherLattice(south, west, step, (int)Math.Round((north - south) / step) + 1, (int)Math.Round((east - west) / step) + 1, utc, 7);
        for (int r = 0; r < g.Rows; r++) for (int c = 0; c < g.Cols; c++) fill(g, r * g.Cols + c, south + r * step, west + c * step);
        return g;
    }
    static byte[] At(byte[] px, PictureFrame f, double lat, double lon)
    {
        int y = (int)((lat - f.South) / f.Cell), x = (int)((lon - f.West) / f.Cell), o = (y * f.Width + x) * 4;
        return new[] { px[o], px[o + 1], px[o + 2], px[o + 3] };
    }

    static void Sun()
    {
        WeatherPictureRules.SubSolar(Utc(2028, 6, 21), out double lat, out double lon);
        Check(Math.Abs(lat - 23.44) < 0.3 && Math.Abs(lon) < 1.5, "midsummer noon UTC: the sun over 23.4N near Greenwich (" + N(lat) + ", " + N(lon) + ")");
        WeatherPictureRules.SubSolar(Utc(2028, 12, 21, 0), out lat, out lon);
        Check(Math.Abs(lat + 23.44) < 0.3 && Math.Abs(Math.Abs(lon) - 180) < 1.5, "midwinter midnight UTC: over 23.4S near the date line");
        WeatherPictureRules.SubSolar(Utc(2028, 11, 3, 12), out _, out lon);
        Check(Math.Abs(lon + 4.1) < 0.4, "the equation of time: 16 minutes ahead in early November (" + N(lon) + ")");
        Check(WeatherPictureRules.NightOf(1) == 0 && WeatherPictureRules.NightOf(-0.5) == 1 && WeatherPictureRules.NightOf(-0.09) > 0.2 && WeatherPictureRules.NightOf(-0.09) < 0.8, "day, night and the soft edge between them");
    }

    static void Rates()
    {
        Check(WeatherPictureRules.RateOf(0.49) == 0 && WeatherPictureRules.RateOf(double.NaN) == 0, "no rain under half a class");
        double last = 0;
        for (double w = 0.5; w < 5; w += 0.01) { double r = WeatherPictureRules.RateOf(w); Check(r >= last && r <= 60, "the rate rises with the class"); last = r; }
        Check(Math.Abs(WeatherPictureRules.RateOf(1) - 1) < 1e-6 && Math.Abs(WeatherPictureRules.RateOf(2) - 4) < 1e-6 && Math.Abs(WeatherPictureRules.RateOf(3) - 12) < 1e-6, "rain 1, heavy 4, thunder 12 mm/h, the battles' own thunder");
        void Colour(double rate, out double r, out double g, out double b) => WeatherPictureRules.ColourOf(WeatherPictureRules.RainStops, rate, out r, out g, out b, out _);
        Colour(0.2, out double r1, out double g1, out double b1); Check(b1 == 255 && g1 > r1 && r1 > 120, "light rain is light blue");
        Colour(4, out r1, out g1, out b1); Check(b1 > 200 && r1 < 100, "steady rain is blue");
        Colour(11, out r1, out g1, out b1); Check(r1 > 120 && b1 > 150 && g1 < 80, "heavy rain is purple");
        Colour(17, out r1, out g1, out b1); Check(r1 > 220 && g1 < 80, "thunder is red");
        Colour(50, out r1, out g1, out b1); Check(r1 == 255 && g1 == 230, "and yellow at the worst");
        for (int i = 1; i < WeatherPictureRules.RainStops.Length; i++) Check(WeatherPictureRules.RainStops[i][0] > WeatherPictureRules.RainStops[i - 1][0] && WeatherPictureRules.RainStops[i][4] >= WeatherPictureRules.RainStops[i - 1][4], "stops in order, never fainter for more rain");
    }

    static void Cloud()
    {
        // Cover by thirds of the globe: clear, half, overcast.
        var g = Lattice(1, Utc(2028, 6, 1), (l, i, lat, lon) => { l.U[i] = 15; l.Cloud[i] = lon < -60 ? 0.02f : lon < 60 ? 0.5f : 0.98f; });
        var p = new WeatherPictureRules.Prepared(g);
        double[] mean = new double[3];
        int[] n = new int[3];
        for (double lat = -50; lat < 50; lat += 1.3) for (double lon = -175; lon < 175; lon += 1.7)
            {
                int k = lon < -64 ? 0 : lon > -56 && lon < 56 ? 1 : lon > 64 ? 2 : -1;
                if (k >= 0) { mean[k] += p.At(lat, lon).Cover; n[k]++; }
            }
        for (int k = 0; k < 3; k++) mean[k] /= n[k];
        Check(mean[0] < 0.06 && mean[1] > 0.35 && mean[1] < 0.65 && mean[2] > 0.93, "clear, half and overcast skies look it: " + string.Join(", ", mean.Select(m => N(m, "0.00"))));
        double spread = 0; int m2 = 0;
        for (double lon = -50; lon < 50; lon += 0.7) { spread += Math.Abs(p.At(20, lon).Cover - mean[1]); m2++; }
        Check(spread / m2 > 0.25, "half cover is patches of cloud and clear sky, not a grey sheet (" + N(spread / m2, "0.00") + ")");
        var f = PictureFrame.Of(-60, 60, -180, 180, 0.5, false);
        var px = WeatherPictureRules.Paint(p, f);
        Check(Enumerable.Range(0, px.Length / 4).All(i => px[i * 4 + 3] <= 255 * WeatherPictureRules.CloudOpacity + 1), "cloud never hides the map under it entirely");
        Check(Enumerable.Range(0, 200).All(k => { var c = At(px, f, -40 + k * 0.4, 120); return c[3] < 120 || c[0] > 180 && Math.Abs(c[0] - c[2]) < 24; }), "and is grey to white");
        Check(WeatherPictureRules.Paint(p, f).SequenceEqual(px), "one hour painted twice is the same picture");
        Check(WeatherPictureRules.Paint(p, f, px) == px, "a picture of the same size is painted into the same bytes");
    }

    static void Rain()
    {
        // One patch of each class, 10 degrees across, in broken cloud; the last one snow.
        var spots = new[] { (30.0, -100.0, 1f, 0f), (30.0, -50.0, 2f, 0f), (30.0, 0.0, 3f, 0f), (55.0, 60.0, 1f, 1f) };
        double Gap(double lat, double lon, (double, double, float, float) s) => Math.Max(Math.Abs(lat - s.Item1), Math.Abs(lon - s.Item2) * Math.Cos(lat * Math.PI / 180)) - 5;
        var g = Lattice(0.5, Utc(2028, 6, 1), (l, i, lat, lon) =>
        {
            l.U[i] = 20; l.V[i] = 5; l.Cloud[i] = 0.4f;
            foreach (var s in spots) if (Gap(lat, lon, s) <= 0) { l.Wet[i] = s.Item3; l.Snow[i] = s.Item4; }
        });
        var p = new WeatherPictureRules.Prepared(g);
        int far = 0, stray = 0, inside = 0, wet = 0; double reach = 0;
        for (double lat = -60; lat < 78; lat += 0.4) for (double lon = -179; lon < 179; lon += 0.6)
            {
                double gap = spots.Min(s => Gap(lat, lon, s));
                double rate = p.At(lat, lon).Rate;
                if (gap > 3) { far++; if (rate > 0) stray++; }
                if (rate > 0) reach = Math.Max(reach, gap);
                if (gap < -2) { inside++; if (rate > 0) wet++; }
            }
        Check(stray == 0 && far > 50000, "no rain more than three degrees from the weather's own (" + stray + " of " + far + "; the farthest " + N(reach, "0.00") + " degrees out)");
        Check(wet > 0.93 * inside, "and rain nearly everywhere inside it (" + wet + " of " + inside + ")");
        double Mean(double la, double lo) { double t = 0; int k = 0; for (double a = -2.5; a <= 2.5; a += 0.25) for (double b = -2.5; b <= 2.5; b += 0.25) { t += p.At(la + a, lo + b).Rate; k++; } return t / k; }
        double rain = Mean(30, -100), heavy = Mean(30, -50), thunder = Mean(30, 0);
        Check(rain > 0.5 && rain < 2.5 && heavy > 2.5 && heavy < 8 && thunder > 8 && thunder < 25, "rain, heavy rain and thunder in mm/h: " + N(rain) + ", " + N(heavy) + ", " + N(thunder));
        Check(p.At(30, 0).Cover > 0.6 && p.At(30, 0).Snow == 0 && p.At(55, 60).Snow > 0.95, "rain falls from cloud; snow is snow");
        var f = PictureFrame.Of(20, 65, -120, 80, 0.25, false);
        var px = WeatherPictureRules.Paint(p, f);
        var c1 = At(px, f, 30, -100); var c3 = At(px, f, 30, 0); var c4 = At(px, f, 55, 60);
        Check(c1[2] > 240 && c1[2] > c1[0] + 40, "rain blue: " + string.Join(",", c1));
        Check(Enumerable.Range(0, 400).Count(k => { var c = At(px, f, 27.5 + k % 20 * 0.25, -2.5 + k / 20 * 0.25); return c[0] > 125 && c[1] < 110; }) > 250, "thunder purple to red");
        Check(c4[1] > 220 && c4[2] > 235 && c4[1] > c4[0], "snow pale cyan: " + string.Join(",", c4));
    }

    static void Continuity()
    {
        void Fill(WeatherLattice l, int i, double lat, double lon)
        {
            double a = lon * Math.PI / 180;
            l.U[i] = (float)(20 + 15 * Math.Sin(lat * 0.1)); l.V[i] = (float)(10 * Math.Sin(3 * a)); l.Cloud[i] = (float)(0.5 + 0.3 * Math.Sin(2 * a)); l.Wet[i] = Math.Sin(4 * a + lat * 0.2) > 0.8 ? 1 : 0;
        }
        WeatherPictureRules.Prepared P(DateTime utc) => new WeatherPictureRules.Prepared(Lattice(1, utc, Fill));
        var p = P(Utc(2028, 9, 3, 7));
        double worst = 0;
        for (double lat = -70; lat <= 70; lat += 0.5) worst = Math.Max(worst, Math.Abs(p.At(lat, -180).Cover - p.At(lat, 180 - 1e-7).Cover));
        Check(worst < 1e-3, "the picture closes at the date line (" + N(worst, "0.0000") + ")");
        double Change(DateTime a, DateTime b) { var x = P(a); var y = P(b); double t = 0; int k = 0; for (double lat = -60; lat < 60; lat += 1.1) for (double lon = -180; lon < 180; lon += 1.9) { t += Math.Abs(x.At(lat, lon).Cover - y.At(lat, lon).Cover); k++; } return t / k; }
        // Through a whole carry period, half an hour at a time: no step stands out.
        var steps = Enumerable.Range(0, 24).Select(k => Change(Utc(2028, 9, 3, 0).AddMinutes(75 * k), Utc(2028, 9, 3, 0).AddMinutes(75 * k + 10))).ToArray();
        Check(steps.Max() < 0.05 && steps.Max() < 3 * steps.Average(), "ten minutes on, the cloud has moved a little and nowhere jumped (mean " + N(steps.Average(), "0.000") + ", most " + N(steps.Max(), "0.000") + ")");
        double day = Change(Utc(2028, 9, 3), Utc(2028, 9, 4));
        Check(day > 0.15, "a day on it is other cloud (" + N(day, "0.00") + ")");
        WeatherPictureRules.Sets(Utc(2028, 9, 3, 5), out double a0, out int n0, out double s0, out double a1, out int n1, out double s1);
        Check(a0 >= 0 && a0 < WeatherPictureRules.CarryHours && a1 >= 0 && a1 < WeatherPictureRules.CarryHours && n0 != n1 && Math.Abs(s0 * s0 + s1 * s1 - 1) < 1e-9, "two sets of shapes, sharing the sky");
    }

    static void Cyclone()
    {
        foreach (double at in new[] { 18.0, -18.0 })
        {
            var g = Lattice(0.5, Utc(2028, 9, 1), (l, i, lat, lon) =>
            {
                double dn = (lat - at) * 60, de = (lon - 140) * 60 * Math.Cos(at * Math.PI / 180), d = Math.Sqrt(dn * dn + de * de), v = d < 1 ? 0 : 100 * Math.Min(d / 25, Math.Sqrt(25 / Math.Max(25, d))), turn = at > 0 ? 1 : -1;
                l.U[i] = (float)(d < 1 ? 0 : -turn * v * dn / d); l.V[i] = (float)(d < 1 ? 0 : turn * v * de / d); l.Cloud[i] = d < 150 ? 0.9f : 0.3f; l.Wet[i] = d < 70 ? 3 : d < 140 ? 2 : 0;
            }, -40, 40, 100, 180);
            g.Storms.Add(new PictureStorm { Lat = at, Lon = 140, WindKn = 100, CoreNm = 25, OuterNm = 300, Tropical = true });
            var p = new WeatherPictureRules.Prepared(g);
            double Ring(double nm) => Enumerable.Range(0, 24).Average(k => { double a = k * Math.PI / 12; return p.At(at + nm / 60 * Math.Sin(a), 140 + nm / 60 * Math.Cos(a) / Math.Cos(at * Math.PI / 180)).Cover; });
            Check(p.At(at, 140).Cover < 0.05 && p.At(at, 140).Rate == 0, "the eye is clear and dry");
            Check(Ring(60) > 0.85 && Ring(240) < Ring(60) - 0.15, "the shield round it is closed and thins outward (" + N(Ring(60), "0.00") + ", " + N(Ring(240), "0.00") + ")");
            Check(p.At(at + 1, 140).Rate > 4, "the eye wall rains hard");
        }
        var weak = Lattice(0.5, Utc(2028, 9, 1), (l, i, lat, lon) => l.Cloud[i] = 0.1f, 0, 40, 120, 160);
        weak.Storms.Add(new PictureStorm { Lat = 20, Lon = 140, WindKn = 50, CoreNm = 40, OuterNm = 300, Tropical = true });
        Check(new WeatherPictureRules.Prepared(weak).At(20, 140).Cover > 0.5, "a tropical storm has a shield and no eye yet");
    }

    static void Ground()
    {
        // Ice under half the box, overcast over all of it, night over none.
        var g = Lattice(1, Utc(2028, 3, 10), (l, i, lat, lon) => l.Cloud[i] = lon < 20 ? 0.0f : 1f, 60, 80, 0, 40);
        var p = new WeatherPictureRules.Prepared(g);
        var f = PictureFrame.Of(60, 80, 0, 40, 0.25, false);
        var ice = new byte[f.Width * f.Height * 4];
        for (int y = f.Height / 2; y < f.Height; y++) for (int x = 0; x < f.Width; x++) { int o = (y * f.Width + x) * 4; ice[o] = 150; ice[o + 1] = 200; ice[o + 2] = 255; ice[o + 3] = 128; }
        byte[] bare = WeatherPictureRules.Paint(p, f);
        p.Ground = new PictureGround(ice, f);
        byte[] with = WeatherPictureRules.Paint(p, f);
        Check(At(with, f, 75, 5)[3] >= 127 && At(with, f, 75, 5)[2] > 240 && At(bare, f, 75, 5)[3] < 40, "clear sky shows the ice");
        var over = At(with, f, 75, 35); var cloud = At(bare, f, 75, 35);
        Check(over[3] >= cloud[3] && Enumerable.Range(0, 3).All(k => Math.Abs(over[k] - cloud[k]) < 30), "cloud covers it: " + string.Join(",", over) + " for " + string.Join(",", cloud));
        Check(At(with, f, 65, 5).SequenceEqual(At(bare, f, 65, 5)), "and nothing changes where there is none");
        // Twice as fine, the ice is read between its pixels.
        var fine = PictureFrame.Of(60, 80, 0, 40, 0.125, false);
        byte[] twice = WeatherPictureRules.Paint(p, fine);
        Check(fine.Width == 2 * f.Width && At(twice, fine, 75, 5)[3] >= 127 && Math.Abs(At(twice, fine, 75, 5)[0] - 150) < 12 && At(twice, fine, 65, 5)[3] < 40, "a finer picture carries the same ice");
        bool threw = false;
        try { new PictureGround(new byte[4], f); } catch (ArgumentException) { threw = true; }
        Check(threw, "a ground picture of another size is refused");
        var night = PictureFrame.Of(60, 80, 0, 40, 0.25, true);
        var dark = new WeatherPictureRules.Prepared(Lattice(1, Utc(2028, 1, 1, 0), (l, i, lat, lon) => { }, 60, 80, 0, 40));
        var px = At(WeatherPictureRules.Paint(dark, night), night, 65, 5);
        Check(px[0] < 20 && px[3] > 80 && px[3] < 130, "a clear night is a dark veil the map shows through: " + string.Join(",", px));
    }

    static void Words()
    {
        string W(int cloud, int wet, bool snow = false, bool fog = false, bool day = true, double rate = 0) => WeatherPictureRules.Words(cloud, wet, snow, fog, day, rate);
        Check(W(2, 1, rate: 0.2) == "Sunshine and showers · 0.2 mm/h", "the owner's own example: " + W(2, 1, rate: 0.2));
        Check(W(0, 0) == "Sunshine" && W(0, 0, day: false) == "Clear night" && W(8, 0) == "Overcast" && W(3, 0, fog: true) == "Fog", "dry skies");
        Check(W(8, 1, rate: 0) == "Light rain · 0.2 mm/h" && W(8, 1, rate: 30) == "Rain · 2.4 mm/h", "rain is held to what rain means, whatever the picture has at that place");
        Check(W(8, 2, rate: 0) == "Heavy rain · 2.5 mm/h" && W(8, 3, rate: 1) == "Thunderstorms · 8.0 mm/h" && W(8, 3, rate: 14.4) == "Thunderstorms · 14 mm/h", "so are heavy rain and thunder");
        Check(W(4, 1, snow: true, rate: 0.5) == "Snow showers · 0.5 mm/h" && W(8, 1, fog: true, rate: 1) == "Rain and fog · 1.0 mm/h", "snow, and fog with rain");
        for (int c = 0; c <= 8; c++) Check(!W(c, 0, rate: 9).Contains("mm/h"), "no rate where the weather is dry, even at a shower's painted edge");
    }

    static void Legend()
    {
        var stops = WeatherPictureRules.LegendStops();
        Check(stops[0][0] == 0 && stops[stops.Length - 1][0] == 1 && stops.Zip(stops.Skip(1), (a, b) => b[0] > a[0]).All(x => x), "the colour bar runs from end to end in order");
        var ticks = WeatherPictureRules.LegendTicks();
        Check(ticks.First().Text == "0.1" && ticks.Last().Text == "Snow" && ticks.Zip(ticks.Skip(1), (a, b) => (b.Offset - a.Offset) * 300 >= 25).All(x => x), "its figures do not run into each other");
        Check(WeatherPictureRules.PreviewStops().All(s => s.Length == 4 && s.Skip(1).All(v => v >= 0 && v <= 255)), "the tile's preview is colours");
        Check(WeatherPictureRules.Names.Count(n => !n.Sea) == 7 && WeatherPictureRules.Names.Count(n => n.Sea) == 7, "seven continents and seven oceans");
    }

    static void Globe()
    {
        WeatherPictureRules.GlobePatch(-85, 85, -180, 180, 2, out float[] at, out float[] uv, out int[] tri);
        int n = at.Length / 3;
        Check(n == 86 * 181 && uv.Length == n * 2 && tri.Length == 85 * 180 * 6 && tri.Max() == n - 1, "a point every two degrees");
        Check(Enumerable.Range(0, n).All(i => Math.Abs(at[i * 3] * at[i * 3] + at[i * 3 + 1] * at[i * 3 + 1] + at[i * 3 + 2] * at[i * 3 + 2] - 1) < 1e-5), "on the unit sphere");
        // The game's own MapUtils.SpherePoint: longitude 0 on x, east toward z, north up.
        int P(double lat, double lon) => (int)Math.Round((lat + 85) / 2) * 181 + (int)Math.Round((lon + 180) / 2);
        void Near(int i, double x, double y, double z, string what) => Check(Math.Abs(at[i * 3] - x) < 1e-5 && Math.Abs(at[i * 3 + 1] - y) < 1e-5 && Math.Abs(at[i * 3 + 2] - z) < 1e-5, what);
        double c1 = Math.Cos(1 * Math.PI / 180), s1 = Math.Sin(1 * Math.PI / 180);
        Near(P(1, 0), c1, s1, 0, "Greenwich on x"); Near(P(1, 90), 0, s1, c1, "90 east on z");
        int half = P(1, 90); Check(Math.Abs(uv[half * 2] - 0.75) < 1e-6 && Math.Abs(uv[half * 2 + 1] - 86 / 170.0) < 1e-6, "the picture's west edge at 180 and its south edge at 85S");
        // Every triangle turns the way the game's terrain does: Unity's front face is clockwise seen from outside.
        for (int t = 0; t < tri.Length; t += 3)
        {
            double[] V(int k) => new double[] { at[tri[t + k] * 3], at[tri[t + k] * 3 + 1], at[tri[t + k] * 3 + 2] };
            var a = V(0); var b = V(1); var c = V(2);
            double ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2], vx = c[0] - a[0], vy = c[1] - a[1], vz = c[2] - a[2];
            double outward = (uy * vz - uz * vy) * (a[0] + b[0] + c[0]) + (uz * vx - ux * vz) * (a[1] + b[1] + c[1]) + (ux * vy - uy * vx) * (a[2] + b[2] + c[2]);
            if (outward <= 0) Check(false, "triangle " + t / 3 + " faces inward");
        }
        checks++;
    }

    static void Seam()
    {
        var g = Lattice(1, Utc(2028, 6, 1), (l, i, lat, lon) => { l.U[i] = (float)(lon / 6); l.V[i] = -5; l.Cloud[i] = lon < 0 ? 0.2f : 0.8f; });
        var before = (float[])g.U.Clone();
        WeatherPictureRules.JoinSeam(g);
        for (int r = 0; r < g.Rows; r++)
        {
            int a = r * g.Cols, b = a + g.Cols - 1;
            if (Math.Abs(g.U[a] - g.U[b]) > 1e-4 || Math.Abs(g.Cloud[a] - g.Cloud[b]) > 1e-5) Check(false, "both sides of the seam agree");
            for (int c = 10; c < g.Cols - 10; c++) if (g.U[a + c] != before[a + c]) Check(false, "nothing changes away from it");
        }
        checks++;
        var part = Lattice(1, Utc(2028, 6, 1), (l, i, lat, lon) => l.U[i] = (float)lon, -10, 10, 0, 100);
        before = (float[])part.U.Clone();
        WeatherPictureRules.JoinSeam(part);
        Check(part.U.SequenceEqual(before), "a map that does not go round the world has no seam");
    }

    // ---- 2 ----

    static Type T(Assembly dcm, string n) => dcm.GetType("DynamicCampaignMod." + n, true);

    static void Bindings(Type map, Assembly dcm, Assembly game)
    {
        Call(map, "Bind", dcm, game);
        foreach (var f in map.GetFields(All).Where(f => !f.IsLiteral && (typeof(MemberInfo).IsAssignableFrom(f.FieldType) || f.FieldType == typeof(Type))))
            Check(f.GetValue(null) != null, "bound: " + f.Name);
        var layer = T(dcm, "Core.Sim.WeatherLayer");
        int mine = (int)Get(map, "Picture");
        object value = Enum.ToObject(layer, mine);
        Check(value.ToString() == "71" && Enum.Parse(layer, "71").Equals(value) && !Enum.IsDefined(layer, mine), "DCM keeps the chosen layer as text and reads \"71\" back; its own enum does not use it");
        Check((string)Get(Call(T(dcm, "Core.Sim.WeatherRamps"), "Of", value), "ShortName") == "Storms", "without MNO, DCM shows its storm picture for it");
        var options = Get(T(dcm, "Game.Session.ModOptions").GetConstructor(All, null, Type.EmptyTypes, null).Invoke(null), "WeatherLayer");
        Check((string)options == "Wind", "DCM keeps the choice in ModOptions.WeatherLayer");
    }

    // ---- 3 and 4 ----

    static void Frames(Assembly rt, Type map, Assembly dcm, string gco)
    {
        var climate = rt.GetType("Sest.RuntimeFixes.WorldClimate", true);
        Check((bool)Call(climate, "Bind", dcm), "world climate binds");
        var given = new object[] { File.ReadAllText(Path.Combine(Path.GetDirectoryName(gco), "sest-climate.json")), null };
        object spec = rt.GetType("Sest.RuntimeFixes.ClimateSidecar", true).GetMethod("Parse", All).Invoke(null, given);
        object theatre = climate.GetMethod("Build", All).Invoke(null, new[] { spec, 0.0, null });
        var boundsType = T(dcm, "Core.Data.GeoBounds");
        object box = Activator.CreateInstance(boundsType);
        Set(box, "latMin", 40.0); Set(box, "latMax", 85.0); Set(box, "lonMin", -101.0); Set(box, "lonMax", 259.0);
        object model = Activator.CreateInstance(T(dcm, "Core.Sim.WeatherModel"), All, null, new[] { theatre, 20281227, box }, null);
        Type frameType = T(dcm, "Core.Sim.WeatherFrame"), requestType = T(dcm, "Core.Sim.WeatherFrame+Request"), layerType = T(dcm, "Core.Sim.WeatherLayer");
        const int w = 1440, h = 180;
        object Request(int layer, DateTime utc)
        {
            object q = Activator.CreateInstance(requestType);
            Set(q, "Model", model); Set(q, "Area", box); Set(q, "StepDeg", 0.5); Set(q, "CellDeg", 0.25); Set(q, "Utc", utc);
            Set(q, "Layer", Enum.ToObject(layerType, layer)); Set(q, "Zones", false); Set(q, "Water", Enumerable.Repeat(true, w * h).ToArray());
            Set(q, "Width", w); Set(q, "Height", h); Set(q, "Pixels", null); Set(q, "NoImage", false);
            return q;
        }
        object Build(object q) => Call(frameType, "Build", q);
        var utc = Utc(2028, 2, 20, 6);
        var native = Enumerable.Range(0, 6).Select(k => (byte[])Get(Build(Request(k, utc)), "Pixels")).ToArray();

        // The runtime's own hooks on the painter and the panel. The map layer's
        // cannot be patched here: its class makes Noesis brushes as it loads.
        // CampaignIce patches the same three methods in the game.
        var api = rt.GetType("Sest.RuntimeFixes.Api", true);
        void Hook(string target, string before, string after) =>
            api.GetMethod("Hooks", All).Invoke(null, new object[] { Get(map, target), map, before, after, "sest.test.world-weather", null, null });
        Hook("image", "BeforeImage", null); Hook("refreshScale", null, "AfterRefreshScale"); Hook("vmCtor", null, "AfterViewModel");
        foreach (var (hook, names) in new[] { ("AfterLayerFrame", "__instance"), ("AfterLayerDetach", "__instance"), ("AfterShowHover", "__instance,__0"), ("AfterViewModel", "__instance"), ("BeforeImage", "__0,__1,__result") })
            Check(string.Join(",", map.GetMethod(hook, All).GetParameters().Select(x => x.Name)) == names, hook + " takes " + names);
        for (int k = 0; k < 6; k++) Check(((byte[])Get(Build(Request(k, utc)), "Pixels")).SequenceEqual(native[k]), "DCM's own picture " + k + " is byte for byte as before");
        var clock = Stopwatch.StartNew();
        object frame = Build(Request(71, utc));
        timing = "; one hour of the northern half painted in " + clock.ElapsedMilliseconds + " ms here";
        var pixels = (byte[])Get(frame, "Pixels");
        Check(!(bool)Get(map, "stopped") && pixels.Length == w * h * 4 && (bool)Call(map, "Painted", frame), "layer 71 is painted by MNO");
        Check(!(bool)Call(map, "Painted", Build(Request(0, utc))), "a frame of DCM's is not taken for ours");
        Check(((IList)Get(frame, "Isobars")).Count > 0 && Get(frame, "Storms") != null, "isobars, storms and symbols come with it as with DCM's own");
        object again = Build(Request(71, utc));
        Check(((byte[])Get(again, "Pixels")).SequenceEqual(pixels), "the same hour is the same picture");

        // Ice: CampaignIce's own postfix after ours leaves the picture; the ice lies under the cloud.
        var ice = rt.GetType("Sest.RuntimeFixes.CampaignIce", true);
        Check((bool)Call(ice, "Bind", dcm, null), "campaign ice binds");
        Set(ice, "installed", true);
        api.GetMethod("Postfix", All, null, new[] { typeof(MethodBase), typeof(Type), typeof(string), typeof(string) }, null)
            .Invoke(null, new object[] { frameType.GetMethod("Build", All), ice, "AfterFrameBuild", "sest.test.world-weather" });
        Check((bool)Call(Get(map, "painted"), "Remove", Get(frame, "Grid")), "an hour is made ready once and kept with DCM's grid of it");
        var iced = (byte[])Get(Build(Request(71, utc)), "Pixels");
        var raster = Call(Get(ice, "FrameRasters"), "Get", 40.0, -101.0, 0.25, w, h, utc);
        var percent = (float[])Get(raster, "Percent");
        int changed = 0, wrong = 0, hidden = 0, pack = 0;
        var top = (byte[])pixels.Clone();
        raster.GetType().GetMethod("Composite", All).Invoke(raster, new object[] { top, null });
        for (int i = 0; i < w * h; i++)
        {
            bool same = Enumerable.Range(0, 4).All(k => iced[i * 4 + k] == pixels[i * 4 + k]);
            if (percent[i] < 1) { if (!same) wrong++; continue; }
            if (percent[i] < 90) continue;
            pack++;
            if (!same) changed++;
            if (pixels[i * 4 + 3] > 190 && Math.Abs(iced[i * 4] - pixels[i * 4]) < Math.Abs(top[i * 4] - pixels[i * 4]) + 1) hidden++;
        }
        Check(pack > 20000 && changed > pack / 3 && wrong == 0 && hidden > 1000, "sea ice is in the picture, under its cloud: " + changed + " of " + pack + " pack pixels changed, " + wrong + " elsewhere");
        Check((int)Get(ice, "FramesComposited") == 0, "and is not drawn a second time over it");
        Build(Request(0, utc));
        Check((int)Get(ice, "FramesComposited") == 1, "DCM's own pictures still get theirs");

        // The lattice is DCM's grid, sample by sample.
        var source = rt.GetType("Sest.RuntimeFixes.WorldWeatherSource", true);
        object grid = Get(frame, "Grid"), lattice = Call(source, "Read", grid, model);
        var samples = (Array)Get(grid, "Samples");
        float[] u = (float[])Get(lattice, "U"), wet = (float[])Get(lattice, "Wet"), cloud = (float[])Get(lattice, "Cloud"), snow = (float[])Get(lattice, "Snow");
        for (int i = 0; i < samples.Length; i += 37)
        {
            object s = samples.GetValue(i);
            bool rain = (bool)Get(s, "Rain"), snows = (bool)Get(s, "Snow");
            int expect = !rain && !snows ? 0 : (bool)Get(s, "Thunderstorm") ? 3 : (bool)Get(s, "HeavyRain") ? 2 : 1;
            // Wind and cloud are led to one value where DCM's map begins and ends.
            bool seam = i % 721 < 18 || i % 721 > 702;
            if (!seam && (Math.Abs(u[i] - (double)Get(s, "WindU")) > 1e-3 || cloud[i] < (float)(double)Get(s, "Cloud") - 1e-4) || wet[i] != expect || (snow[i] > 0) != snows) Check(false, "sample " + i + " read as DCM has it");
        }
        checks++;

        // The readout against DCM's own answer for the place.
        var pointType = T(dcm, "Core.Geo.GeoPoint");
        int rainy = 0, dry = 0;
        for (double lat = 42; lat < 80; lat += 2.7) for (double lon = -98; lon < 255; lon += 7.3)
            {
                object s = Call(model, "At", Activator.CreateInstance(pointType, lat, lon), utc);
                string line = (string)Call(map, "SkyLine", model, frame, lat, lon, utc);
                bool rain = (bool)Get(s, "Rain") || (bool)Get(s, "Snow");
                if (rain != line.Contains("mm/h") || (bool)Get(s, "Fog") != line.ToLowerInvariant().Contains("fog") || rain && (bool)Get(s, "Snow") != line.ToLowerInvariant().Contains("snow")) Check(false, "the readout says what DCM has there: " + line);
                if (rain) rainy++; else dry++;
            }
        Check(rainy > 60 && dry > 300, "the readout agreed with DCM's weather at " + (rainy + dry) + " places, " + rainy + " of them wet");
    }

    static void Editor(Assembly rt, Assembly dcm, Assembly game, string gco)
    {
        // The game's map members, where this version of the game has them (the default version's editor is flat).
        var globe = rt.GetType("Sest.RuntimeFixes.GlobePicture", true);
        if (game.GetType("MapControl.MapStep")?.GetProperty("AttachedInstances", All) != null)
        {
            Call(globe, "Bind", game);
            foreach (var f in globe.GetFields(All).Where(f => f.IsStatic && typeof(MemberInfo).IsAssignableFrom(f.FieldType))) Check(f.GetValue(null) != null, "bound: " + f.Name);
        }
        else
        {
            bool threw = false;
            try { Call(globe, "Bind", game); } catch (Exception) { threw = true; }
            Check(threw && Call(globe, "On", "Editor") == null, "a game without such a globe is refused by name, and the plain areas stay");
        }
        var climate = rt.GetType("Sest.RuntimeFixes.WorldClimate", true);
        var given = new object[] { File.ReadAllText(Path.Combine(Path.GetDirectoryName(gco), "sest-climate.json")), null };
        object theatre = climate.GetMethod("Build", All).Invoke(null, new[] { rt.GetType("Sest.RuntimeFixes.ClimateSidecar", true).GetMethod("Parse", All).Invoke(null, given), 0.0, null });
        var source = rt.GetType("Sest.RuntimeFixes.WorldWeatherSource", true);
        var editor = rt.GetType("Sest.RuntimeFixes.EditorSatellite", true);
        var utc = Utc(2028, 2, 20, 12);
        var clock = Stopwatch.StartNew();
        object model = Call(source, "WorldModel", theatre, 20281227);
        object lattice = Call(source, "Sample", model, -85.0, 85.0, -180.0, 180.0, 0.5, utc);
        long read = clock.ElapsedMilliseconds;
        object bare = Call(editor, "Make", lattice, false, 0.25), iced = Call(editor, "Make", lattice, true, 0.25);
        byte[] a = (byte[])Get(bare, "Pixels"), b = (byte[])Get(iced, "Pixels");
        object frame = Get(bare, "Frame");
        int w = (int)Get(frame, "Width"), h = (int)Get(frame, "Height");
        Check(w == 1440 && h == 680 && a.Length == w * h * 4, "the whole world from 85S to 85N");
        int polar = 0, elsewhere = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4;
                if (a[o] == b[o] && a[o + 1] == b[o + 1] && a[o + 2] == b[o + 2] && a[o + 3] == b[o + 3]) continue;
                double lat = -85 + (y + 0.5) * 0.25;
                if (Math.Abs(lat) > 40) polar++; else elsewhere++;
            }
        Check(polar > 10000 && elsewhere == 0, "the date's sea ice is in it when the ice is on (" + polar + " pixels), and only at the poles' side");
        double edge = 0, within = 0;
        for (int y = 40; y < h - 40; y++) { edge += Math.Abs(a[(y * w) * 4 + 3] - a[(y * w + w - 1) * 4 + 3]); within += Math.Abs(a[(y * w + 700) * 4 + 3] - a[(y * w + 701) * 4 + 3]); }
        Check(edge < 3 * within + h, "no line down the date line (" + N(edge / h) + " a pixel there, " + N(within / h) + " elsewhere)");
        var pointType = T(dcm, "Core.Geo.GeoPoint");
        int wet = 0, places = 0;
        for (double lat = -80; lat <= 80; lat += 4) for (double lon = -160; lon <= 160; lon += 8)
            {
                object s = Call(model, "At", Activator.CreateInstance(pointType, lat, lon), utc);
                string line = (string)Call(iced, "Words", lat, lon);
                bool falls = (bool)Get(s, "Rain") || (bool)Get(s, "Snow");
                places++; if (falls) wet++;
                if (falls != line.Contains("mm/h") || (bool)Get(s, "Fog") != line.ToLowerInvariant().Contains("fog") || !line.Contains("wind " ) || !line.Contains("sea state " + Get(s, "SeaState")) || !line.EndsWith("example day for this date")) Check(false, "the editor's readout says what DCM has at " + lat + ", " + lon + ": " + line);
            }
        Check(wet > 40, "the editor's readout agreed at " + places + " places, " + wet + " of them wet");
        object finer = Call(bare, "Finer");
        Check((bool)Get(Get(finer, "Frame"), "Night") && (int)Get(Get(finer, "Frame"), "Width") == 2880 && (bool)Call(finer, "get_Fine") && !(bool)Call(bare, "get_Fine"), "the same hour in finer detail");
        timing += "; the editor's world read in " + read + " ms, painted in " + N((double)Get(bare, "Ms"), "0") + " ms at a quarter degree";
    }
}
