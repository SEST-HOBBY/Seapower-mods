using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

// The canals in the campaign's ship routes (CanalRoutes.cs) on Dynamic Campaign
// Mod's real NavGrid, with the hooks really installed: over the map's edge and
// through Panama; a ship too big for the locks goes round; the supply lines stay
// on their side of the edge. The world is a stand-in: an ocean from edge to edge,
// one wall of land from north to south with the canal and one opening far north.
static class CanalRoutesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static string dir;
    static Assembly mod, rt;
    static Type pointType, feature;
    static object grid;
    static bool opening;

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
        Console.WriteLine("Canal routes: " + checks + " checks passed on Dynamic Campaign Mod's route grid; the world is a stand-in, no Unity, no PC gameplay claim.");
        return 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(string[] args)
    {
        rt = Assembly.LoadFrom(args[1]);
        Assembly.LoadFrom(Path.Combine(dir, "0Harmony.dll"));
        mod = Assembly.LoadFrom(args[2]);
        pointType = T("Geo.GeoPoint");
        feature = rt.GetType("Sest.RuntimeFixes.CanalRoutes", true);

        opening = true;
        Make(0, 30, -100, 258);
        double before = Length(Way(25, 240, 9.8, -78.5));
        Check(before > 14000, "the mod alone sends a ship round the world: " + before);

        rt.GetType("Sest.RuntimeFixes.StraitsRoutes", true).GetMethod("Bind", All).Invoke(null, new object[] { mod });
        feature.GetMethod("Bind", All).Invoke(null, new object[] { mod, true, true });
        Check((bool)Get("edge") && (bool)Get("locks"), "both parts are installed");
        Make(0, 30, -100, 258);

        // Over the edge, both ways, through the canal.
        foreach (bool back in new[] { false, true })
        {
            List<double[]> way = back ? Way(9.8, -78.5, 25, 240) : Way(25, 240, 9.8, -78.5);
            Check(Length(way) < 2700, "San Diego and the Caribbean by the edge and the canal: " + Length(way));
            Check(Over(way) == 1, "the edge is crossed once, between two points in the same place");
            Check(ThroughPanama(way) && OnLand(way) == 0, "through the canal and never over land");
            Check(way[0][0] == (back ? 9.8 : 25) && way[way.Count - 1][0] == (back ? 25 : 9.8), "it starts and ends where it did");
        }
        // From the gap between the two edges itself, where a group can be when it is ordered on.
        Check(Length(Way(14, 258.6, 9.8, -78.5)) < 1700 && Length(Way(14, -100.7, 25, 240)) < 1500, "on from the middle of the crossing");
        List<double[]> near = Way(25, 240, 20, 200);
        Check(Over(near) == 0 && near.Count == 2, "a route that has no need of the edge is left alone");

        // The size of the locks.
        var size = new Dictionary<string, double[]> { { "carrier", new[] { 333, 76.8 } }, { "destroyer", new[] { 155, 20.0 } }, { "liner", new[] { 290, 32.0 } }, { "corvette", new[] { 90, 13.0 } }, { "unknown", new double[2] } };
        feature.GetField("Size", All).SetValue(null, (Func<string, double[]>)(unit => size[unit]));
        MethodInfo fits = feature.GetMethod("TooBigFor", All);
        // Kiel, Corinth and Kanmon: of their holders' enemies' business in GCO only, and by the sides played.
        foreach (var hostile in new[] { Tuple.Create("red", "Japan", 8), Tuple.Create("red", "Germany,Greece,Japan", 14), Tuple.Create("blue", "Japan", 0), Tuple.Create("red", "Italy", 0) })
            Check((int)feature.GetMethod("Hostile", All).Invoke(null, new[] { State("sest.world_sandbox_2028.regional", hostile.Item2), hostile.Item1 }) == hostile.Item3, hostile.Item1 + " with " + hostile.Item2 + " on blue");
        Check((int)feature.GetMethod("Hostile", All).Invoke(null, new[] { State("another.campaign", "Japan"), "red" }) == 0, "another author's campaign is left as it is");
        foreach (var unit in new Dictionary<string, int> { { "carrier", 7 }, { "destroyer", 4 }, { "liner", 6 }, { "corvette", 0 }, { "unknown", 0 } })
            Check((int)fits.Invoke(null, new object[] { unit.Key }) == unit.Value, unit.Key + ": Panama 1, Kiel 2, Corinth 4, added up " + unit.Value);
        double small = Length(Way(8.2, -81.5, 9.8, -78.5));
        Order("destroyer", "carrier");
        List<double[]> round = Way(8.2, -81.5, 9.8, -78.5);
        Check(!ThroughPanama(round) && OnLand(round) == 0 && round.Any(p => p[0] > 27.5), "a group with a carrier goes round by the north");
        Check((int)Get("round") == 1, "and the reason to tell the player is Panama");
        round = Way(25, 240, 9.8, -78.5);
        Check(Over(round) == 1 && !ThroughPanama(round) && round.Any(p => p[0] > 27.5), "over the edge and round");
        string why = (string)feature.GetMethod("Reason", All).Invoke(null, new object[] { "Strike Group 9", 0, "carrier" });
        Check(why == "Strike Group 9 goes round: one of its ships is 76.8 m wide, and the Panama Canal takes 51.25 m at most.", why);
        why = (string)feature.GetMethod("Reason", All).Invoke(null, new object[] { "Baltic Group", 1, null });
        Check(why == "Baltic Group goes round: the Kiel Canal is in the hands of Germany, an enemy.", why);
        Order("destroyer", "corvette");
        Check(Math.Abs(Length(Way(8.2, -81.5, 9.8, -78.5)) - small) < 0.01 && (int)Get("round") == 0, "destroyers still pass, the canal is open again after the search");

        // Supply lines are drawn on one side of the edge, so they are laid there.
        Set("laying", true);
        Check(Over(Way(24, 240, 9.8, -78.5)) == 0, "a supply line does not cross the edge");
        Set("laying", false);
        Check(Over(Way(24, 240, 9.8, -78.5)) == 1, "a ship on the same way does");

        // No other way: the group keeps the one it was given.
        opening = false;
        Make(0, 30, -95, -65);
        Order("carrier");
        Check(ThroughPanama(Way(8.2, -81.5, 9.8, -78.5)) && (int)Get("round") == 0, "without another way the canal is used");
    }

    static object Get(string field) => feature.GetField(field, All).GetValue(null);
    static void Set(string field, object to) => feature.GetField(field, All).SetValue(null, to);

    // As the mod's own order does, for a real task force of its own.
    static void Order(params string[] units)
    {
        object group = Activator.CreateInstance(T("State.TaskForce"), true);
        var ships = (IList)group.GetType().GetField("Ships", All).GetValue(group);
        foreach (string unit in units)
        {
            object ship = Activator.CreateInstance(T("State.Hull"), true);
            ship.GetType().GetField("UnitIni", All).SetValue(ship, unit);
            ships.Add(ship);
        }
        group.GetType().GetField("SideId", All).SetValue(group, "red");
        object orders = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("Sim.Orders"));
        orders.GetType().GetField("_state", All).SetValue(orders, State("sest.world_sandbox_2028.regional", "Italy"));
        feature.GetMethod("Ordered", All).Invoke(null, new[] { orders, group });
    }

    // A campaign state with nothing but its id and its two sides.
    static object State(string campaign, string blue)
    {
        object state = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("State.CampaignState")), definition = Activator.CreateInstance(T("Data.CampaignDefinition"), true);
        definition.GetType().GetField("id", All).SetValue(definition, campaign);
        var sides = (IList)definition.GetType().GetField("sides", All).GetValue(definition);
        foreach (var side in new Dictionary<string, string> { { "blue", blue }, { "red", "Russia" } })
        {
            object one = Activator.CreateInstance(T("Data.SideDefinition"), true);
            one.GetType().GetField("id", All).SetValue(one, side.Key);
            one.GetType().GetField("nations", All).SetValue(one, side.Value.Split(',').ToList());
            sides.Add(one);
        }
        state.GetType().GetField("Definition", All).SetValue(state, definition);
        return state;
    }

    // Sea, but for a wall from 80.2 to 79.2 west with a bay at each end of the
    // canal, open from 28 to 29 north, and the Old World north of 5 north.
    static bool Land(double lat, double lon)
    {
        if (lon > -10 && lon < 100) return lat > 5;
        if (lon < -80.2 || lon > -79.2 || opening && lat > 28 && lat < 29) return false;
        return !(lat > 9.4 && lat < 10 && lon > -80 || lat > 8.3 && lat < 8.9 && lon < -79.4);
    }

    static void Make(double south, double north, double west, double east)
    {
        Type bounds = T("Data.GeoBounds"), heights = T("Geo.Heightmap"), strait = T("Data.StraitDefinition");
        object box = Activator.CreateInstance(bounds, true);
        foreach (var side in new Dictionary<string, double> { { "latMin", south }, { "latMax", north }, { "lonMin", west }, { "lonMax", east } }) bounds.GetField(side.Key, All).SetValue(box, side.Value);
        MethodInfo from = heights.GetMethod("Made", All, null, new[] { bounds, typeof(Func<double, double, short>) }, null);
        object map = from.Invoke(null, new[] { box, new Func<double, double, short>((lat, lon) => (short)(Land(lat, lon) ? 60 : -80)) });
        IList straits = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(strait));
        object one = Activator.CreateInstance(strait);
        strait.GetField("points", All).SetValue(one, Canal());
        straits.Add(one);
        map = heights.GetMethod("Carve", All).Invoke(map, new object[] { straits });
        grid = Activator.CreateInstance(T("Geo.NavGrid"), All, null, new[] { map, box }, null);
    }

    // The Runtime's own line of the Panama Canal.
    static List<double[]> Canal()
    {
        double[] way = ((double[][])rt.GetType("Sest.RuntimeFixes.StraitsData", true).GetField("CanalWays", All).GetValue(null)).Single(w => w[1] < -79 && w[1] > -80.5);
        return Enumerable.Range(0, way.Length / 2).Select(i => new[] { way[2 * i], way[2 * i + 1] }).ToList();
    }

    static List<double[]> Way(double lat, double lon, double lat2, double lon2)
    {
        Func<double, double, object> at = (a, b) => Activator.CreateInstance(pointType, a, b);
        var path = (IEnumerable)grid.GetType().GetMethod("FindPath", All).Invoke(grid, new[] { at(lat, lon), at(lat2, lon2) });
        Check(path != null, "a route from " + lat + ", " + lon + " to " + lat2 + ", " + lon2);
        return path.Cast<object>().Select(p => new[] { (double)pointType.GetField("Lat").GetValue(p), (double)pointType.GetField("Lon").GetValue(p) }).ToList();
    }

    static double Length(List<double[]> way) => (double)feature.GetMethod("Length", All).Invoke(null, new object[] { way });

    static int Over(List<double[]> way) => way.Zip(way.Skip(1), (a, b) => a[0] == b[0] && Math.Abs(Math.Abs(a[1] - b[1]) - 360) < 1e-6).Count(over => over);

    static bool ThroughPanama(List<double[]> way) => Walk(way).Any(p => Math.Abs(p[0] - 9.15) < 0.1 && Math.Abs(p[1] + 79.82) < 0.1);

    static IEnumerable<double[]> Walk(List<double[]> way)
    {
        for (int i = 1; i < way.Count; i++)
            for (int j = 0; j <= 200 && Math.Abs(way[i][1] - way[i - 1][1]) < 300; j++) yield return new[] { way[i - 1][0] + (way[i][0] - way[i - 1][0]) * j / 200, way[i - 1][1] + (way[i][1] - way[i - 1][1]) * j / 200 };
    }

    // Steps over land that are more than a cell of the grid from the canal's line.
    static int OnLand(List<double[]> way)
    {
        List<double[]> canal = Walk(Canal()).ToList();
        return Walk(way).Count(p => Land(p[0], p[1]) && !canal.Any(c => Math.Abs(c[0] - p[0]) < 0.11 && Math.Abs(c[1] - p[1]) < 0.11));
    }
}
