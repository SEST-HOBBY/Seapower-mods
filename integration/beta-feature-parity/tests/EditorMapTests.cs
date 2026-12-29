using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Sest.RuntimeFixes;

// Sea ice and weather on the mission editor's map: the rules
// (runtime/EditorMapRules.cs, compiled in): land under the ice, the ice of a
// date for a whole globe and a close view, the labels the panel writes, the
// mission's own weather as a play starts it. Then, on the assemblies given,
// every game member the feature binds (EditorWeatherMap.Bind), and the world's
// weather from Dynamic Campaign Mod's own model with MNO's world climate. No
// Unity and no Noesis: how the map and panel look is the PC test's.
//   mono EditorMapTests.exe <flat references> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <sest-climate.json> [dump folder]
static class EditorMapTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static DateTime D(int y, int m, int d) => new DateTime(y, m, d, 10, 0, 0, DateTimeKind.Utc);

    static void Land()
    {
        foreach (var (name, lat, lon, land) in new[]
        {
            ("Greenland", 72.0, -40.0, true), ("Siberia", 65.0, 110.0, true), ("Svalbard", 78.8, 16.0, true), ("Antarctica", -80.0, 60.0, true), ("the south pole", -89.9, 0.0, true),
            ("the north pole", 89.9, 10.0, false), ("the Barents Sea", 74.0, 36.0, false), ("the Bering Sea", 58.0, -178.0, false), ("the date line, west side", 58.0, 178.0, false),
            ("Hudson Bay", 60.0, -85.0, false), ("the Weddell Sea", -68.0, -40.0, false), ("the Baltic", 58.5, 20.0, false), ("the equator", 0.0, 20.0, false),
        }) Check(EditorLand.At(lat, lon) == land, name + (land ? " is land" : " is sea"));
        Check(EditorLand.At(65, 110) == EditorLand.At(65, 470) && EditorLand.At(72, 320), "longitudes wrap");
    }

    static IEnumerable<List<double[]>> Cells(EditorIcePicture p) => p.Bands.SelectMany(b => b).SelectMany(b => b.Cells);
    static double Signed(List<double[]> r)   // million km2, holes turn the other way
    {
        double a = 0;
        for (int i = 0; i + 1 < r.Count; i++) a += (r[i + 1][1] - r[i][1]) * (Math.Sin(r[i][0] * Math.PI / 180) + Math.Sin(r[i + 1][0] * Math.PI / 180));
        return a / 2 * Math.PI / 180 * 6371 * 6371 / 1e6;
    }
    static double Area(EditorIcePicture p, bool north) => Cells(p).Where(r => r[0][0] > 0 == north).Sum(r => Math.Abs(Signed(r)));

    // Each patch's outline holds the same ice as its cells, closed and without a side drawn twice.
    static void Outlines(EditorIcePicture p, string what)
    {
        string K(double[] q) => q[0].ToString("0.#####", CultureInfo.InvariantCulture) + "," + q[1].ToString("0.#####", CultureInfo.InvariantCulture);
        foreach (var block in p.Bands.SelectMany(b => b))
        {
            double cells = block.Cells.Sum(r => Math.Abs(Signed(r))), outline = Math.Abs(block.Outline.Sum(Signed));
            Check(Math.Abs(cells - outline) < 1e-6 + 1e-3 * cells, what + ": an outline holds its cells, " + outline + " for " + cells);
            var sides = new HashSet<string>();
            foreach (var ring in block.Outline)
            {
                Check(ring.Count >= 4 && K(ring[0]) == K(ring[ring.Count - 1]), what + ": an outline is closed");
                for (int i = 0; i + 1 < ring.Count; i++) sides.Add(K(ring[i]) + " " + K(ring[i + 1]));
            }
            Check(!sides.Any(s => { var h = s.Split(' '); return sides.Contains(h[1] + " " + h[0]); }), what + ": no side is drawn both ways");
        }
    }

    // The battle's tactical map (SeaIceMap) draws the same patches. A globe seen from above lat0/lon0.
    static StormMapGeometry.Project Globe(double lat0, double lon0, double pxPerKm, double w, double h)
    {
        double rad = Math.PI / 180, R = 6371 * pxPerKm, s0 = Math.Sin(lat0 * rad), c0 = Math.Cos(lat0 * rad);
        return (double lat, double lon, out double x, out double y) =>
        {
            double sl = Math.Sin(lat * rad), cl = Math.Cos(lat * rad), cd = Math.Cos((lon - lon0) * rad);
            x = w / 2 + R * cl * Math.Sin((lon - lon0) * rad); y = h / 2 - R * (c0 * sl - s0 * cl * cd);
            return s0 * sl + c0 * cl * cd > 0;
        };
    }

    static double PathArea(IEnumerable<string> paths)   // signed: a hole takes its cells away again
    {
        double area = 0;
        foreach (var path in paths)
            foreach (var part in path.Split(new[] { 'M' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var q = part.Replace("Z", "").Split('L').Select(t => t.Trim()).Where(t => t.Length > 0).Select(t => t.Split(',').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray()).ToList();
                for (int i = 0; i < q.Count; i++) { var n = q[(i + 1) % q.Count]; area += (q[i][0] * n[1] - n[0] * q[i][1]) / 2; }
            }
        return Math.Abs(area);
    }

    static void BattleMap()
    {
        const double W = 2560, H = 1440, Scale = 2.03;   // about the view of the PC test of 24 December 2026: 1,260 km wide
        foreach (var (lat, lon, what) in new[] { (81.5, 38.0, "heavy pack"), (78.3, 38.0, "drift ice"), (86.0, 170.0, "near the pole, over the date line") })
        {
            var project = Globe(lat, lon, Scale, W, H);
            double half = W / 2 / Scale / 111.0, up = half * H / W, wide = Math.Min(180, half / Math.Max(0.02, Math.Cos(Math.Min(89.5, lat + up) * Math.PI / 180)));
            var g = IceMapGrid.For(lat - up, Math.Min(90, lat + up), lon - wide, lon + wide, D(2029, 3, 10));
            g.Land = new bool[g.Rows * g.Cols];
            for (int k = 0; k < 40; k++) g.Land[(k * 7919) % g.Land.Length] = true;   // holes
            var old = IceMapGeometry.Fill(g, 10);
            int oldIce = g.IceCells;
            var bands = EditorIce.Fill(g, 10);
            Check(g.IceCells == oldIce && oldIce > 100, what + ": the same ice cells as before, " + g.IceCells + " for " + oldIce);
            string sizes = "";
            for (int i = 0; i < bands.Length; i++)
            {
                var before = new StringBuilder();
                foreach (var ring in old[i]) IceMapGeometry.AppendRing(before, ring, project, W / 2);
                var paths = EditorIce.Paths(bands[i], project, W / 2, out int drawn);
                double was = PathArea(new[] { before.ToString() }), now = PathArea(paths);
                Check(Math.Abs(was - now) <= 5e-3 * was + 50, what + ": band " + i + " covers what it did, " + now + " for " + was);
                Check(paths.All(t => t.StartsWith("M ") && t.EndsWith(" Z") && !t.Contains("N") && !t.Contains("I")), what + ": whole path text");
                Check(paths.All(t => t.Length <= 2 * EditorIce.PathChars), what + ": no long path, " + (paths.Count == 0 ? 0 : paths.Max(t => t.Length)));
                Check((drawn > 0) == (paths.Count > 0), what + ": patches drawn are counted");
                sizes += "  " + before.Length + " > " + paths.Sum(t => t.Length) + "/" + paths.Count;
            }
            Console.WriteLine("battle map, " + what + " (" + g.Rows + " x " + g.Cols + " at " + g.CellLat + "): characters by band, before > now/paths:" + sizes);
        }
        var none = EditorIce.Paths(EditorIce.Fill(IceMapGrid.For(80, 84, 20, 50, D(2029, 3, 10)), 10)[4], (double a, double b, out double x, out double y) => { x = y = 0; return false; }, 500, out int zero);
        Check(none.Count == 0 && zero == 0, "nothing in view, nothing drawn");
    }

    static string ice;
    static void Ice()
    {
        const double S = -90, N = 90, W = -180, E = 180;
        EditorIcePicture At(DateTime d) => EditorIce.Picture(S, N, W, E, d, 10, 60);
        var clock = Stopwatch.StartNew();
        var march = At(D(2028, 3, 10)); var september = At(D(2028, 9, 15)); var today = At(D(2026, 12, 27));
        double ms = clock.Elapsed.TotalMilliseconds / 3;
        double nm = Area(march, true), ns = Area(september, true), sm = Area(march, false), ss = Area(september, false);
        ice = "Arctic " + nm.ToString("0.0") + " / " + ns.ToString("0.0") + ", Antarctic " + sm.ToString("0.0") + " / " + ss.ToString("0.0") + " million km2 in March / September, " + today.Vertices + " points, " + ms.ToString("0") + " ms";
        Check(nm > 1.8 * ns && ss > 2.5 * sm, "the ice follows the date: " + ice);
        Check(nm > 10 && nm < 18 && ns > 2 && ns < 8 && ss > 12 && ss < 23 && sm < 6, "the ice covers about what it does on Earth: " + ice);
        Check(march.Grid == null && march.Edge.Count > 0 && march.Heavy.Count > 0, "the whole world at once, with its edge and heavy pack");
        Check(today.Vertices < 30000, "few enough points to follow a turning globe: " + today.Vertices);
        foreach (var ring in Cells(march)) Check(ring.All(q => Math.Abs(q[0]) >= 40 && Math.Abs(q[0]) <= 90), "ice only in polar water");
        int onLand = 0, all = 0;
        foreach (var ring in Cells(march))
            for (double w = Math.Floor(ring.Min(q => q[1]) + 1e-9); w < ring.Max(q => q[1]) - 1e-9; w += EditorIce.WorldCellLon)   // each cell of a run, by its middle
            {
                all++;
                if (EditorLand.At(Math.Floor((ring.Min(q => q[0]) + 1e-9) * 2) / 2 + 0.25, w + 0.5)) onLand++;
            }
        Check(all > 2000 && onLand == 0, onLand + " of " + all + " cells filled lie on land");
        Outlines(march, "March"); Outlines(today, "December");

        Check(EditorIce.Serves(march, S, N, W, E, D(2028, 3, 10).AddHours(5)), "the same day keeps its picture");
        Check(!EditorIce.Serves(march, S, N, W, E, D(2028, 3, 11)), "another day needs its own");
        Check(!EditorIce.Serves(null, S, N, W, E, D(2028, 3, 11)), "nothing drawn yet");
        var near = EditorIce.Picture(74, 80, 20, 40, D(2028, 3, 10), 10, 60);
        Check(near.Grid != null && near.Grid.CellLat < EditorIce.WorldFrom && near.Grid.Land != null, "close in, the view's own finer grid with land left out");
        Outlines(near, "close in");
        Check(EditorIce.Serves(near, 74.2, 80.2, 20.5, 40.5, D(2028, 3, 10)), "a small pan keeps it");
        Check(!EditorIce.Serves(near, 60, 66, 20, 40, D(2028, 3, 10)) && !EditorIce.Serves(near, S, N, W, E, D(2028, 3, 10)) && !EditorIce.Serves(march, 74, 80, 20, 40, D(2028, 3, 10)), "a far pan or a zoom does not");
        var tropics = EditorIce.Picture(5, 25, 100, 130, D(2028, 3, 10), 10, 60);
        Check(EditorIce.Serves(tropics, 5, 25, 100, 130, D(2028, 3, 10)), "a tropical view does not rebuild for ever");
    }

    static void Labels()
    {
        string[] labels =
        {
            "WX rain", "WX heavy rain 20 mm, sea 6, wind NW, moving 090 at 15 kn, from 0:30 to 3:00", "WX fog, stays", "WX squall line, 8 nm wide, moving SE at 25 kn", "WX thunderstorms, numerous",
            "WX isolated showers at 20 kn", "WX showers and thunderstorms, until 2:15", "WX fog patches, radius 40 nm", "WX light snow, for 90 min", "WX sea 5, wind SW", "WX rain, moving 000 at 12.5 kn", "WX thunderstorm, from 12:00",
        };
        foreach (string label in labels)
        {
            var a = PlacedWeatherText.Parse(label);
            string written = EditorLabel.Write(a);
            var notes = new List<string>();
            var b = PlacedWeatherText.Parse(written, notes);
            string Of(PlacedSettings s) => string.Join(";", s.Kind, s.Mode, s.RainMmH, s.Intensity, s.SeaState, s.Wind, s.TowardDeg, s.SpeedKn, s.Stays, s.FromSeconds, s.ToSeconds, s.Density, s.DensityWritten, s.WidthNm, s.RadiusNm);
            Check(notes.Count == 0 && Of(a) == Of(b), "\"" + label + "\" written as \"" + written + "\" reads the same: " + Of(a) + " / " + Of(b));
        }
        foreach (var kind in EditorLabel.Kinds) Check(PlacedWeatherText.Parse("WX " + EditorLabel.Word(kind)).Kind == kind, kind + " has its word");
        var seen = new HashSet<PlacedKind>();
        for (var (k, i) = (PlacedKind.Rain, 0); i < EditorLabel.Kinds.Length; k = EditorLabel.Next(k), i++) seen.Add(k);
        Check(seen.Count == EditorLabel.Kinds.Length && EditorLabel.Next(PlacedKind.None) == PlacedKind.Rain, "the kind button goes round all of them");
        foreach (PlacedMode mode in new[] { PlacedMode.Detailed, PlacedMode.Historical, PlacedMode.Single }) Check(PlacedWeatherText.Parse(EditorLabel.Mode(mode)).Mode == mode, mode + " has its label");
        Check(EditorLabel.Mode(PlacedMode.None) == null, "automatic has no label");

        var s = PlacedWeatherText.Parse("WX rain, sea 6");
        EditorLabel.Turn(s, 45, 97, 17.4);
        Check(EditorLabel.Write(s) == "WX rain, sea 6, moving 135 at 17 kn", "the first press takes the wind's course and speed: " + EditorLabel.Write(s));
        EditorLabel.Faster(s, 5, 97, 17.4);
        Check(EditorLabel.Write(s) == "WX rain, sea 6, moving 135 at 20 kn", "faster: " + EditorLabel.Write(s));
        for (int i = 0; i < 6; i++) EditorLabel.Faster(s, -5, 97, 17.4);
        Check(s.Stays && EditorLabel.Write(s) == "WX rain, sea 6, stays", "down to a standstill: " + EditorLabel.Write(s));
        EditorLabel.Turn(s, -45, 97, 17.4);
        Check(!s.Stays && s.SpeedKn == 5, "turning a still zone sets it off: " + EditorLabel.Write(s));
        var fog = PlacedWeatherText.Parse("WX fog, stays");
        EditorLabel.Faster(fog, 5, 97, 17.4);
        Check(EditorLabel.Write(fog) == "WX fog, moving 090 at 5 kn", "fog that stayed drifts: " + EditorLabel.Write(fog));
        double nm = 40; for (int i = 0; i < 5; i++) nm = EditorLabel.Resize(nm, true);
        Check(nm > 110 && nm < 130, "five sizes up: " + nm);
        nm = 3; for (int i = 0; i < 9; i++) nm = EditorLabel.Resize(nm, false);
        Check(nm == 2 && EditorLabel.Resize(double.NaN, true) == 12 && EditorLabel.Resize(400, true) == 400, "sizes stay in bounds");
    }

    static PlacedSymbol Circle(string label, double lat, double lon, double nm) => new PlacedSymbol { Id = label, Kind = "Circle", Label = label, Lat = lat, Lon = lon, RadiusNm = nm };

    static void Preview()
    {
        var calm = new ViewWeather { SeaState = 3, Wind = "W", Clouds = "Broken" };
        var day = new MissionWeatherRegime { Rain = 0.4, Thunder = 0.2, Fog = 0.1, Source = "test" };
        foreach (var (lat, lon) in new[] { (20.0, 120.0), (70.0, 179.5), (-55.0, -179.8), (0.0, 0.0) })
        {
            var p = EditorPreview.Make(new List<PlacedSymbol> { Circle("WX rain, moving 090 at 30 kn", lat + 1, lon + 0.8, 30) }, lat, lon, calm, day, 5, null);
            foreach (var q in new[] { new[] { lat, lon }, new[] { lat + 1.5, lon - 2 }, new[] { lat - 3, lon + 4 } })
            {
                var f = p.ToField(q[0], q[1]); var g = p.ToGeo(f[0], f[1]);
                Check(Math.Abs(g[0] - q[0]) < 1e-9 && Math.Abs(SeaIceModel.LonDelta(g[1], q[1])) < 1e-9, "there and back at " + q[0] + ", " + q[1]);
            }
            var now = p.Picture(0); var later = p.Picture(2 * 3600);
            Check(now.Shapes.Count == 1 && now.Showers == 1, "a drawn zone alone: only it is shown (" + now.Shapes.Count + ")");
            double[] Mid(MissionWeatherPicture w) => p.ToGeo(w.Shapes[0].Points.Average(q => q[0]), w.Shapes[0].Points.Average(q => q[1]));
            var a = Mid(now); var b = Mid(later);
            Check(StormMapGeometry.DistanceNm(a[0], a[1], lat + 1, StormMapGeometry.NormalLon(lon + 0.8)) < 3, "it stands where it was drawn, at " + lat + ", " + lon + " (" + StormMapGeometry.DistanceNm(a[0], a[1], lat + 1, lon + 0.8) + " nm off)");
            double moved = StormMapGeometry.DistanceNm(a[0], a[1], b[0], b[1]), bearing = StormMapGeometry.BearingDeg(a[0], a[1], b[0], b[1]);
            Check(Math.Abs(moved - 60) < 6 && Math.Abs(bearing - 90) < 4, "and goes east at its speed: " + moved.ToString("0.0") + " nm on " + bearing.ToString("0"));
            Check(p.Hover(0, lat + 1, lon + 0.8) != null && p.Hover(0, lat - 1, lon) == null, "the cursor reads it there and nothing beside it");
        }
        EditorPreview Make(params string[] labels) => EditorPreview.Make(labels.Select((l, i) => Circle(l, 20 + i, 121, 30)).ToList(), 20, 120, calm, day, 5, null);
        Check(Make().Picture(0).Shapes.Count > 0, "a mission without WX symbols shows the day's example");
        Check(Make("WX rain", "WX detailed").Picture(0).Shapes.Count > Make("WX rain").Picture(0).Shapes.Count, "WX detailed keeps the day beside the zones");
        Check(Make("WX single").Field == null && Make("WX single").Picture(0).Shapes.Count == 0 && Make("WX single").Hover(0, 20, 120) == null, "WX single shows no zones");
        var other = EditorPreview.Make(new List<PlacedSymbol>(), 20, 120, calm, day, 6, null);
        Check(string.Join(",", other.Picture(0).Shapes.Select(q => q.Points[0][0])) != string.Join(",", Make().Picture(0).Shapes.Select(q => q.Points[0][0])), "another example draws another day");
        Check(Make().Picture(24 * 3600).Shapes.Count > 0, "a day later there is still weather");
    }

    // A model that breaks at the date line (40 kn west of it, 20 kn east) is led together there.
    static void Seam()
    {
        var w = new EditorWorldWeather((lat, lon) => new WorldPoint { WindKn = lon >= 0 ? 40 : 20 });
        double Wind(double lon) => w.Nearest(50, lon).WindKn;
        Check(Math.Abs(Wind(180) - 30) < 1e-9 && Math.Abs(Wind(-180) - 30) < 1e-9, "one wind on the date line");
        Check(Math.Abs(Wind(177) - Wind(-177)) < 4 && Wind(150) == 40 && Wind(-150) == 20, "led together near it, untouched further off: " + Wind(177) + " / " + Wind(-177));
    }

    static string world;
    static void Game(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        var feature = rt.GetType("Sest.RuntimeFixes.EditorWeatherMap", true);
        try { feature.GetMethod("Bind", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw new Exception("FAILED: every member of the editor binds: " + e.InnerException.Message); }
        int bound = feature.GetFields(All).Where(f => typeof(MemberInfo).IsAssignableFrom(f.FieldType)).Select(f => f.GetValue(null)).Count(v => v != null);
        Check(bound == feature.GetFields(All).Count(f => typeof(MemberInfo).IsAssignableFrom(f.FieldType)), "all " + bound + " members set");
        Check(game.GetType("SeapowerUI.ViewModels.MissionEditorMapViewModel+PlaceMapLayerPoint") != null, "the state the game waits for a place in keeps its name");
        foreach (string kind in new[] { "Circle", "Oval", "Rectangle" }) Check(Enum.IsDefined(game.GetType("SeapowerUI.ViewModels.MissionEditorMapSymbolKind", true), kind), kind + " is a kind of map symbol");

        // The world's weather, from the runtime's own sampling.
        var climate = rt.GetType("Sest.RuntimeFixes.WorldClimate", true);
        Check((bool)climate.GetMethod("Bind", All).Invoke(null, new object[] { dcm }), "WorldClimate binds this Dynamic Campaign Mod");
        var parse = rt.GetType("Sest.RuntimeFixes.ClimateSidecar", true).GetMethod("Parse", All);
        var given = new object[] { File.ReadAllText(args[3]), null };
        object spec = parse.Invoke(null, given);
        Check(spec != null, "the world climate reads: " + given[1]);
        object theatre = climate.GetMethod("Build", All).Invoke(null, new object[] { spec, 0.0, null });
        var sample = rt.GetType("Sest.RuntimeFixes.MissionWeather", true).GetMethod("SampleWorld", All);
        var said = new List<string>();
        foreach (var date in new[] { D(2026, 12, 27), D(2028, 7, 10) })
        {
            var clock = Stopwatch.StartNew();
            object w = sample.Invoke(null, new object[] { dcm, theatre, date, 20281227 });
            double ms = clock.Elapsed.TotalMilliseconds;
            List<List<double[]>> Of(string name) => (List<List<double[]>>)w.GetType().GetField(name, All).GetValue(w);
            var points = ((Array)w.GetType().GetField("Points", All).GetValue(w)).Cast<object>().ToList();
            double Share(string f) => 100.0 * points.Count(q => (bool)q.GetType().GetField(f, All).GetValue(q)) / points.Count;
            double gale = 100.0 * points.Count(q => (double)q.GetType().GetField("WindKn", All).GetValue(q) >= 34) / points.Count;
            string line = date.ToString("d MMM", CultureInfo.InvariantCulture) + ": rain " + Share("Rain").ToString("0") + " %, snow " + Share("Snow").ToString("0") + " %, thunder " + Share("Thunder").ToString("0.0") + " %, fog " + Share("Fog").ToString("0") + " %, gale " + gale.ToString("0.0") + " %, "
                + new[] { "Rain", "Thunder", "Fog", "Gale" }.Sum(n => Of(n).Sum(l => l.Count)) + " points, " + ms.ToString("0") + " ms";
            said.Add(line);
            Check(Share("Rain") + Share("Snow") > 2 && Share("Rain") + Share("Snow") < 60, "some of the world is wet, not all: " + line);
            Check(Of("Rain").Count > 10, "rain has areas: " + line);
            if (args.Length > 4) Dump(Path.Combine(args[4], date.ToString("yyyyMMdd") + ".txt"), date, Of);
        }
        world = string.Join("; ", said);
    }

    static void Dump(string file, DateTime date, Func<string, List<List<double[]>>> of)
    {
        var text = new StringBuilder();
        void Put(string name, List<List<double[]>> lines) { foreach (var l in lines) text.AppendLine(name + " " + string.Join(" ", l.Select(q => q[0].ToString("0.###", CultureInfo.InvariantCulture) + "," + q[1].ToString("0.###", CultureInfo.InvariantCulture)))); }
        var p = EditorIce.Picture(-90, 90, -180, 180, date, 10, 60);
        for (int i = 0; i < p.Bands.Length; i++) Put("band" + i, p.Bands[i].SelectMany(b => b.Outline).ToList());
        Put("edge", p.Edge); Put("heavy", p.Heavy);
        foreach (string n in new[] { "Rain", "Thunder", "Fog", "Gale" }) Put(n, of(n));
        File.WriteAllText(file, text.ToString());
    }

    static void Main(string[] args)
    {
        Land(); Ice(); BattleMap(); Labels(); Preview(); Seam(); Game(args);
        Console.WriteLine("Mission editor sea ice and weather: " + checks + " checks passed (" + ice + "; world " + world + "); no Unity, no PC gameplay claim.");
    }
}
