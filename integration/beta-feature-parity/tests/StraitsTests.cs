using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

// The Turkish Straits (Straits.cs) on made-up terrain that is land everywhere:
// each strait is one channel, connected edge to edge from sea to sea, between
// banks that stay land; what is already right is left alone; and the two
// methods of the game it follows exist in the shape it needs.
// The shipping canals: opened in their own tiles, each switch on its own.
// StraitsTests.exe <flat references> <SEST.RuntimeFixes.dll> [other game DLL]
static class StraitsTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Tile = "y3x11";
    const int Size = 2400, Column0 = 10 * Size, Row0 = 2 * Size;
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Run(Assembly.LoadFrom(Path.GetFullPath(args[1])), Path.Combine(refs, "Seapower-Scripts.dll"));
        Console.WriteLine("Straits and canals: " + checks + " checks passed");
    }

    static byte[] Ground(short metres)
    {
        var data = new byte[Size * Size * 2];
        for (int i = 0; i < data.Length; i += 2) { data[i] = (byte)metres; data[i + 1] = (byte)(metres >> 8); }
        return data;
    }

    static int At(byte[] data, int column, int row)
    {
        int i = 2 * ((row - Row0) * Size + column - Column0);
        return (short)(data[i] | (data[i + 1] << 8));
    }

    static int Column(double lon) { return (int)Math.Floor((lon + 180) * 120); }
    static int Row(double lat) { return (int)Math.Floor((90 - lat) * 120); }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(Assembly rt, string game)
    {
        Type type = rt.GetType("Sest.RuntimeFixes.Straits", true);
        MethodInfo applyTo = type.GetMethod("Apply", All);
        Func<string, byte[], int> apply = (key, data) => (int)applyTo.Invoke(null, new object[] { key, (Func<int, byte>)(i => data[i]), (Action<int, byte>)((i, v) => data[i] = v) });

        var tiles = ((IEnumerable<string>)type.GetProperty("Tiles", All).GetValue(null)).ToList();
        Check(string.Join(" ", tiles.OrderBy(t => t, StringComparer.Ordinal)) == "y2x10 y3x09 y3x11 y3x16 y5x06", "the tiles of the straits and the canals: " + string.Join(" ", tiles));

        byte[] land = Ground(80);
        int changed = apply(Tile, land);
        Check(changed > 900, "water points set: " + changed);
        Check(apply(Tile, land) == 0, "a second pass changes nothing");
        Check(apply("y3x10", Ground(80)) == 0, "another tile is left alone");

        // Sea to sea, by steps to the next point north, south, east or west.
        Channel(land, "Dardanelles", 40.03, 26.15, 40.42, 26.74);
        Channel(land, "Bosporus", 40.97, 28.97, 41.24, 29.16);
        // The narrows by name, and the towns on both sides of them.
        Check(At(land, Column(26.377), Row(40.14)) <= -40, "water off Canakkale");
        Check(At(land, Column(29.058), Row(41.083)) <= -40, "water off Rumeli Hisari");
        Check(At(land, Column(26.45), Row(40.12)) == 80, "land east of Canakkale");
        Check(At(land, Column(26.30), Row(40.20)) == 80, "the Gallipoli peninsula");
        Check(At(land, Column(28.95), Row(41.10)) == 80 && At(land, Column(29.15), Row(41.05)) == 80, "both sides of Istanbul");

        byte[] deep = Ground(-300);
        apply(Tile, deep);
        Check(At(deep, Column(26.377), Row(40.14)) == -300, "deeper water keeps its depth");
        Check(deep.Where((b, i) => i % 2 == 1 && (sbyte)b >= 0).Count() > 300, "banks are land again where the game had sea");
        for (int i = 0; i < land.Length; i += 2)
        {
            int metres = (short)(land[i] | (land[i + 1] << 8));
            if (metres != 80 && (metres > -15 || metres < -60)) Check(false, "depth out of range: " + metres);
        }

        // The canals, by places on them and beside them, in the tile each lies in.
        byte[] panama = Ground(80), kiel = Ground(80);
        Check(apply("y5x06", panama) > 300 && apply("y2x10", kiel) > 150, "Panama and Kiel are dug");
        Func<byte[], int, int, double, double, int> height = (data, y, x, lat, lon) => { int i = 2 * ((Row(lat) - (y - 1) * Size) * Size + Column(lon) - (x - 1) * Size); return (short)(data[i] | (data[i + 1] << 8)); };
        Check(height(panama, 5, 6, 9.2, -79.9) < 0 && height(panama, 5, 6, 9.0, -79.5) == 80, "Gatun Lake is water, Panama City is not");
        Check(Enumerable.Range(0, 9).Any(i => height(kiel, 2, 10, 54.27 + i / 120.0, 9.66) == -15) && height(kiel, 2, 10, 54.2, 9.9) == 80, "the canal at Rendsburg is water, the land south of it is not");
        Check(height(land, 3, 11, 37.93, 22.985) < 0, "the Isthmus of Corinth is cut");

        // Each switch opens its own.
        FieldInfo open = type.GetField("tiles", All);
        object both = open.GetValue(null);
        MethodInfo build = type.GetMethod("Build", All);
        open.SetValue(null, build.Invoke(null, new object[] { true, false }));
        Check(((IEnumerable<string>)type.GetProperty("Tiles", All).GetValue(null)).Single() == Tile, "ShippingCanals=0: one tile holds both Turkish straits");
        open.SetValue(null, build.Invoke(null, new object[] { false, true }));
        byte[] closed = Ground(80);
        Check(apply(Tile, closed) == 18 && At(closed, Column(26.377), Row(40.14)) == 80, "TurkishStraits=0: Suez and Corinth only");
        open.SetValue(null, both);

        Assembly scripts = Assembly.LoadFrom(game);
        Type loader = scripts.GetType("SeaPower.TerrainLoader", true), layers = scripts.GetType("SeaPower.FileLayerSnapshot", true);
        Check(((MethodInfo)type.GetMethod("Battle", All).Invoke(null, new object[] { loader, layers })).GetParameters()[0].Name == "key", "the battle's tile reader");
        ParameterInfo[] map = ((MethodInfo)type.GetMethod("Map", All).Invoke(null, new object[] { loader, layers })).GetParameters();
        Check(map[0].Name == "key" && map[2].Name == "heights", "the map's tile reader");
        Check(((MethodInfo)type.GetMethod("Edits", All).Invoke(null, new object[] { scripts, layers })).IsStatic, "the game's reader of its terrain edits");
        Battle(rt, type, scripts);
    }

    // The canals as a battle has them, asked of the game's own terrain edits.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Battle(Assembly rt, Type straits, Assembly scripts)
    {
        Type layerType = scripts.GetType("SeaPower.TerrainEditLayer", true), grid = scripts.GetType("SeaPower.EquirectGrid", true);
        Type height = scripts.GetType("SeaPower.EditHeight", true), edit = scripts.GetType("SeaPower.TerrainEdit`1", true);
        Type data = rt.GetType("Sest.RuntimeFixes.StraitsData", true);
        var channels = (int[])data.GetField("CanalChannels", All).GetValue(null);
        object lattice = layerType.GetField("HeightLattice", All).GetValue(null);
        Func<int, int, long> node = (x, y) => (long)grid.GetMethod("Node", All).Invoke(lattice, new object[] { x, y });
        Func<double, object> metres = m => height.GetMethod("FromMetres", All).Invoke(null, new object[] { m });

        // Edits of the game: one in a canal and deeper, one in a canal and less deep, one elsewhere, and one of its colours.
        object builder = Activator.CreateInstance(layerType.GetNestedType("Builder"));
        Action<string, long, object> set = (channel, at, value) =>
        {
            object target = builder.GetType().GetField(channel, All).GetValue(builder);
            object made = Activator.CreateInstance(edit.MakeGenericType(value.GetType()), 1.0, 2.0, value);
            target.GetType().GetMethod("Set", new[] { typeof(long), made.GetType() }).Invoke(target, new[] { (object)at, made });
        };
        set("Heights", node(channels[0], channels[1]), metres(-900));
        set("Heights", node(channels[3], channels[4]), metres(-6));
        set("Heights", node(100, 200), metres(12));
        set("Splat", 7, (byte)9);
        set("VegetationMask", 8, true);
        object layer = straits.GetMethod("Widened", All).Invoke(null, new[] { builder.GetType().GetMethod("Build", All).Invoke(builder, null), channels });
        object heights = layerType.GetProperty("Heights").GetValue(layer);
        MethodInfo tryGet = heights.GetType().GetMethod("TryGet");
        Func<int, int, double> at2 = (x, y) =>
        {
            object[] ask = { node(x, y), null };
            return (bool)tryGet.Invoke(heights, ask) ? (double)height.GetProperty("Metres").GetValue(edit.MakeGenericType(height).GetField("Value").GetValue(ask[1])) : double.NaN;
        };
        Func<string, int> count = name => { object part = layerType.GetProperty(name).GetValue(layer); return (int)part.GetType().GetProperty("Count").GetValue(part); };
        Check(count("Heights") == channels.Length / 3 + 1 && count("Splat") == 1 && count("VegetationMask") == 1, "the game's edits stay, and no point is there twice");
        Check(at2(channels[0], channels[1]) == -900 && at2(channels[3], channels[4]) == channels[5] && channels[5] <= -15 && at2(100, 200) == 12, "the deeper of two counts");

        // Every 100 m on the way through, and 1.5 km to the side.
        object edits = Activator.CreateInstance(scripts.GetType("SeaPower.TerrainEdits", true), new object[] { ToArray(layerType, layer) });
        MethodInfo sample = edits.GetType().GetMethod("TrySampleHeight"), tile = grid.GetMethod("TileCoord", All);
        var dug = (int[])data.GetField("CanalWater", All).GetValue(null);
        var water = new HashSet<Tuple<int, int>>(Enumerable.Range(0, dug.Length / 3).Select(i => Tuple.Create(dug[3 * i], dug[3 * i + 1])));
        Func<double, double, double> ground = (lat, lon) =>
        {
            // In metres of a battle: a land of 80 m, with the water that the height grid has (Gatun Lake).
            float below = water.Contains(Tuple.Create(Column(lon), Row(lat))) ? -60 : 80;
            object[] ask = { tile.Invoke(null, new object[] { lat, lon }), below * 0.0148809375f, null };
            return (bool)sample.Invoke(edits, ask) ? (float)ask[2] / 0.0148809375 : below;
        };
        var ways = (double[][])data.GetField("CanalWays", All).GetValue(null);
        Through(ways[0], "Suez", ground, p => p[0] < 31.2 && p[0] > 30.62);    // north of the lakes, which are open water
        Through(ways[1], "Panama", ground, p => p[0] < 9.33 && p[0] > 8.97);
        Through(ways[2], "Kiel", ground, p => p[0] > 53.92 && p[1] < 10.14);
        Through(ways[3], "Corinth", ground, p => p[1] > 22.96 && p[1] < 23.0);
        Check(ground(30.7, 32.30) == 80 && ground(54.2, 9.9) == 80 && ground(37.95, 23.02) == 80, "the land beside them stays");
    }

    static Array ToArray(Type type, object one) { Array made = Array.CreateInstance(type, 1); made.SetValue(one, 0); return made; }

    static void Through(double[] way, string name, Func<double, double, double> ground, Func<double[], bool> within)
    {
        int seen = 0;
        for (int i = 0; i + 3 < way.Length; i += 2)
        {
            double east = 111317 * Math.Cos(way[i] * Math.PI / 180), dy = (way[i + 2] - way[i]) * 111317, dx = (way[i + 3] - way[i + 1]) * east, length = Math.Sqrt(dx * dx + dy * dy);
            for (double at = 0; at <= length; at += 100)
            {
                // The middle, and 200 m to each side: 12 m, a carrier's draught.
                foreach (double side in new[] { 0.0, -200, 200 })
                {
                    var p = new[] { way[i] + (dy * at - dx * side) / length / 111317, way[i + 1] + (dx * at + dy * side) / length / east };
                    if (!within(p)) continue;
                    seen++;
                    if (ground(p[0], p[1]) > -12) Check(false, name + ": no way for a ship at " + p[0] + ", " + p[1] + ": " + ground(p[0], p[1]));
                }
            }
        }
        Check(seen > 100, name + ": deep from sea to sea in a battle, " + seen + " places");
    }

    static void Channel(byte[] data, string name, double fromLat, double fromLon, double toLat, double toLon)
    {
        var start = Tuple.Create(Column(fromLon), Row(fromLat));
        var end = Tuple.Create(Column(toLon), Row(toLat));
        Check(At(data, start.Item1, start.Item2) < 0 && At(data, end.Item1, end.Item2) < 0, name + ": both mouths are water");
        var seen = new HashSet<Tuple<int, int>> { start };
        var queue = new Queue<Tuple<int, int>>(seen);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            foreach (var step in new[] { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } })
            {
                var to = Tuple.Create(at.Item1 + step[0], at.Item2 + step[1]);
                if (At(data, to.Item1, to.Item2) < 0 && seen.Add(to)) queue.Enqueue(to);
            }
        }
        Check(seen.Contains(end), name + ": open from sea to sea");
    }
}
