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
