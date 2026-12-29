using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

// Campaign routes through the Bosporus and the Dardanelles (StraitsRoutes.cs)
// on Dynamic Campaign Mod's real NavGrid, with the hooks really installed.
// The heights are a stand-in in the shape of the game's coarse map there: the
// game's own file is not ours to keep. Checked against the traced water.
static class StraitsRoutesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static string dir;
    static Assembly mod, rt;
    static Type pointType;
    static object grid;
    static readonly HashSet<long> water = new HashSet<long>();

    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }
    static Type T(string name) => mod.GetType("DynamicCampaignMod.Core." + name, true);

    static int Main(string[] args)
    {
        dir = args[0];
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string file = Path.Combine(dir, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Run(args);
        Console.WriteLine("Straits routes: " + checks + " checks passed on Dynamic Campaign Mod's route grid; coarse heights are a stand-in, no Unity, no PC gameplay claim.");
        return 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(string[] args)
    {
        rt = Assembly.LoadFrom(args[1]);
        Assembly.LoadFrom(Path.Combine(dir, "0Harmony.dll"));
        mod = Assembly.LoadFrom(args[2]);
        Type data = rt.GetType("Sest.RuntimeFixes.StraitsData", true);
        var points = (int[])data.GetField("Water", All).GetValue(null);
        for (int i = 0; i < points.Length; i += 3) water.Add(((long)points[i + 1] << 32) | (uint)points[i]);
        foreach (double[] way in (double[][])data.GetField("Fairways", All).GetValue(null))
            Check(OnLand(Enumerable.Range(0, way.Length / 2).Select(i => new[] { way[2 * i], way[2 * i + 1] }).ToList(), true) == 0, "the fairway keeps to the traced water");

        pointType = T("Geo.GeoPoint");
        Make();
        List<double[]> before = Way(43, 34, 38, 25.05), neck = Way(40.75, 28, 40.45, 25.95);
        Check(Crosses(neck), "the grid alone sends a ship over the neck of the peninsula");

        Type feature = rt.GetType("Sest.RuntimeFixes.StraitsRoutes", true);
        feature.GetMethod("Bind", All).Invoke(null, new object[] { mod });
        Make();
        foreach (bool back in new[] { false, true })
        {
            List<double[]> way = back ? Way(38, 25.05, 43, 34) : Way(43, 34, 38, 25.05);
            Check(way.Count > before.Count, "the route follows the bends");
            Check(OnLand(way, false) == 0, "Black Sea and Aegean, " + (back ? "in" : "out") + ": over water in both straits");
            Check(way[0][0] == (back ? 38 : 43) && way[way.Count - 1][0] == (back ? 43 : 38), "it starts and ends where it did");
            Check(way.Zip(way.Skip(1), (a, b) => Math.Abs(a[0] - b[0]) + Math.Abs(a[1] - b[1])).All(d => d > 1e-4), "no point twice");
        }
        neck = Way(40.75, 28, 40.45, 25.95);
        Check(!Crosses(neck) && OnLand(neck, false) == 0, "to the northern Aegean by the strait, not over the neck");
        neck = Way(43, 34, 40.6, 25.9);
        Check(!Crosses(neck) && OnLand(neck, false) == 0, "and round the cape, not over it");
        // A group that is ordered on from inside the strait.
        List<double[]> inside = Way(40.2042, 26.3958, 38, 25.05);
        Check(inside[0][0] == 40.2042 && OnLand(inside, false) == 0 && inside.All(p => p[0] < 40.21), "from the narrows straight on out");
        // Elsewhere, and asked twice: nothing changes.
        Check(Way(43, 34, 43.5, 38).Count == 2, "a route in the Black Sea is left alone");
        Check(Way(43, 34, 38, 25.05).Count == Way(43, 34, 38, 25.05).Count, "the grid's remembered route stays its own");
        // A passing ship: along the coast outside the mouth.
        Check(Way(39.0, 25.6, 40.3, 25.6).Count == 2, "a ship that passes the mouth is left alone");
    }

    // Water where the coarse map has it (0.05 degree), the straits carved by
    // the campaign's own points through Dynamic Campaign Mod's Carve.
    static double HeightAt(double lat, double lon)
    {
        string[] rows = {   // from 40.70 N, 25.80 E southward
            ".....#########################", ".....########################.", ".....###########....#######...", "....................####......",
            "..................####........", "...............####...........", ".............#####.......#####", "...........######.############",
            "........########.#############", ".........#####################", ".##......#####################", "###......#####################",
            "####....######################", "........######################", "..........####################", ".......#######################",
            ".......#######################", ".......#######################", "...###.#######################" };
        string[] north = {  // from 41.40 N, 28.70 E southward
            "...................", "##.................", "#####..............", "##############.....", "###################", "###################",
            "###################", "###################", "##.##...###########", ".........##########", "........##.########", "............#######", "..............#####" };
        int r = (int)Math.Floor((40.75 - lat) / 0.05 + 1e-6), c = (int)Math.Floor((lon - 25.8) / 0.05 + 1e-6);
        if (r >= 0 && r < rows.Length && c >= 0 && c < 30) return rows[r][c] == '.' ? -80 : 60;
        r = (int)Math.Floor((41.4 - lat) / 0.05 + 1e-6); c = (int)Math.Floor((lon - 28.7) / 0.05 + 1e-6);
        if (r >= 0 && r < north.Length && c >= 0 && c < 19) return north[r][c] == '.' ? -80 : 60;
        if (lon > 29.6 && lat < 41.2 || lon >= 27.3 && lat < 40.4) return 60;   // Anatolia
        if (lon < 27.3) return lat > 40.75 || lon > 26.9 && lat < 40.4 || lon > 26.2 && lat < 39.8 ? 60 : -80;
        return lon < 28.7 && lat > 41.0 && lat < 41.9 ? 60 : -80;
    }

    static void Make()
    {
        Type bounds = T("Data.GeoBounds"), heights = T("Geo.Heightmap"), strait = T("Data.StraitDefinition");
        object box = Activator.CreateInstance(bounds, true);
        foreach (var side in new Dictionary<string, double> { { "latMin", 37 }, { "latMax", 45 }, { "lonMin", 23 }, { "lonMax", 40 } }) bounds.GetField(side.Key, All).SetValue(box, side.Value);
        MethodInfo from = heights.GetMethod("Made", All, null, new[] { bounds, typeof(Func<double, double, short>) }, null);
        object map = from.Invoke(null, new[] { box, new Func<double, double, short>((lat, lon) => (short)HeightAt(lat, lon)) });
        IList straits = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(strait));
        foreach (double[][] line in new[] {
            new[] { new[] { 41.24, 29.15 }, new[] { 41.2, 29.115 }, new[] { 41.1, 29.06 }, new[] { 41.05, 29.04 }, new[] { 41.01, 29.01 }, new[] { 40.97, 28.99 }, new[] { 40.92, 28.98 } },
            new[] { new[] { 40.01, 26.2 }, new[] { 40.07, 26.28 }, new[] { 40.12, 26.36 }, new[] { 40.16, 26.4 }, new[] { 40.22, 26.44 }, new[] { 40.3, 26.54 }, new[] { 40.37, 26.66 }, new[] { 40.44, 26.76 } } })
        {
            object one = Activator.CreateInstance(strait);
            strait.GetField("points", All).SetValue(one, line.ToList());
            straits.Add(one);
        }
        map = heights.GetMethod("Carve", All).Invoke(map, new object[] { straits });
        grid = Activator.CreateInstance(T("Geo.NavGrid"), All, null, new[] { map, box }, null);
    }

    static List<double[]> Way(double lat, double lon, double lat2, double lon2)
    {
        Func<double, double, object> at = (a, b) => Activator.CreateInstance(pointType, a, b);
        var path = (IEnumerable)grid.GetType().GetMethod("FindPath", All).Invoke(grid, new[] { at(lat, lon), at(lat2, lon2) });
        Check(path != null, "a route from " + lat + ", " + lon + " to " + lat2 + ", " + lon2);
        return path.Cast<object>().Select(p => new[] { (double)pointType.GetField("Lat").GetValue(p), (double)pointType.GetField("Lon").GetValue(p) }).ToList();
    }

    static bool Crosses(List<double[]> way) => Walk(way).Any(p => p[0] > 40.46 && p[0] < 40.6 && p[1] > 26.55 && p[1] < 26.85);

    static IEnumerable<double[]> Walk(List<double[]> way)
    {
        for (int i = 1; i < way.Count; i++)
            for (int j = 0; j <= 400; j++) yield return new[] { way[i - 1][0] + (way[i][0] - way[i - 1][0]) * j / 400, way[i - 1][1] + (way[i][1] - way[i - 1][1]) * j / 400 };
    }

    // Steps off the traced water, between the mouths of each strait.
    static int OnLand(List<double[]> way, bool whole) => Walk(way).Count(p =>
        (whole || p[0] > 40.03 && p[0] < 40.42 && p[1] > 26.2 && p[1] < 26.76 || p[0] > 40.98 && p[0] < 41.24 && p[1] > 28.9 && p[1] < 29.3)
        && !water.Contains(((long)Math.Floor((90 - p[0]) * 120) << 32) | (uint)(int)Math.Floor((p[1] + 180) * 120)));
}
