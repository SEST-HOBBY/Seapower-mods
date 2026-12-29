using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using SeaPower;

// Terrain lookup (TerrainLookup.cs) against the game's own
// FileLayerSnapshot.GetTerrainFile, on real folders: the same answer for every
// layout, before and after the patch; layers that can change while the game
// runs are always checked; and how long each search takes with a long mod list.
// TerrainLookupTests.exe <flat references> <SEST.RuntimeFixes.dll> <scratch folder>
static class TerrainLookupTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Run(Assembly.LoadFrom(Path.GetFullPath(args[1])), Path.GetFullPath(args[2]));
    }

    static FileLayer Layer(string root, LayerKind kind, string mount, string[] replaced, bool writable)
    {
        return new FileLayer(root, kind, mount, replaced, null, writable);
    }

    static void Put(string root, string relative)
    {
        string p = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllText(p, "x");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(Assembly rt, string scratch)
    {
        if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        var type = rt.GetType("Sest.RuntimeFixes.TerrainLookup", true);
        var find = (Func<FileLayerSnapshot, string, string>)Delegate.CreateDelegate(typeof(Func<FileLayerSnapshot, string, string>), type.GetMethod("Find", All));
        var random = new Random(20261225);
        string[] names = { "lowres.raw", "n10e020.lz4", "n10e020-splat.lz4", "missing.raw" };
        LayerKind[] kinds = { LayerKind.Mod, LayerKind.Mod, LayerKind.Mod, LayerKind.User, LayerKind.Overlay, LayerKind.Mission };
        var cases = new List<Tuple<FileLayerSnapshot, string, string>>();
        int found = 0, replacedCases = 0;
        for (int c = 0; c < 300; c++)
        {
            var layers = new List<FileLayer>();
            int count = random.Next(1, 8);
            for (int i = 0; i <= count; i++)
            {
                bool last = i == count;
                string root = Path.Combine(scratch, "case" + c, "mod" + i);
                Directory.CreateDirectory(root);
                string mount = !last && random.Next(6) == 0 ? "terrain" : null;
                string folder = mount == null ? "terrain/data" : "data";
                if (last || random.Next(3) == 0) Directory.CreateDirectory(Path.Combine(root, folder));
                if (Directory.Exists(Path.Combine(root, folder)))
                    foreach (string n in names.Take(3)) if (random.Next(last ? 4 : 3) != 0 == last) Put(root, folder + "/" + n);
                string[] replaced = random.Next(5) == 0 ? new[] { new[] { "terrain/data", "terrain", "ships", "terrain/data/lowres.raw" }[random.Next(4)] } : null;
                if (replaced != null) replacedCases++;
                layers.Add(Layer(root, last ? LayerKind.Base : kinds[random.Next(kinds.Length)], mount, replaced, !last && random.Next(5) == 0));
            }
            var snapshot = new FileLayerSnapshot(layers);
            foreach (string n in names)
            {
                string game = snapshot.GetTerrainFile(n);
                if (game != null) found++;
                cases.Add(Tuple.Create(snapshot, n, game));
                Check(find(snapshot, n) == game, "case " + c + " " + n + ": same answer as the game");
            }
        }
        Check(found > 300 && replacedCases > 100, "the layouts cover found files and replaced folders");

        // Folders that can change while the game runs are looked at each time.
        string live = Path.Combine(scratch, "live");
        foreach (string d in new[] { "user", "local", "steam", "base" }) Directory.CreateDirectory(Path.Combine(live, d));
        Put(Path.Combine(live, "base"), "terrain/data/lowres.raw");
        var now = new FileLayerSnapshot(new[] {
            Layer(Path.Combine(live, "user"), LayerKind.User, null, null, true),
            Layer(Path.Combine(live, "local"), LayerKind.Mod, null, null, true),
            Layer(Path.Combine(live, "steam"), LayerKind.Mod, null, null, false),
            Layer(Path.Combine(live, "base"), LayerKind.Base, null, null, false) });
        Check(find(now, "lowres.raw").Contains("base"), "found in the game's folder");
        Put(Path.Combine(live, "local"), "terrain/data/lowres.raw");
        Check(find(now, "lowres.raw").Contains("local"), "terrain written to a local mod is seen at once");
        Put(Path.Combine(live, "user"), "terrain/data/lowres.raw");
        Check(find(now, "lowres.raw").Contains("user"), "terrain written to the user folder is seen at once");

        // A list like MNO's: 214 Workshop mods without terrain, then the game.
        var many = new List<FileLayer>();
        for (int i = 0; i < 214; i++) { string r = Path.Combine(scratch, "many", "m" + i); Directory.CreateDirectory(r); many.Add(Layer(r, LayerKind.Mod, null, null, false)); }
        string original = Path.Combine(scratch, "many", "original");
        Put(original, "terrain/data/lowres.raw");
        many.Add(Layer(original, LayerKind.Base, null, null, false));
        var list = new FileLayerSnapshot(many);
        double before = Time(() => list.GetTerrainFile("lowres.raw"));

        type.GetMethod("Start", All).Invoke(null, new object[] { typeof(FileLayerSnapshot).Assembly, true });
        var info = HarmonyLib.Harmony.GetPatchInfo(typeof(FileLayerSnapshot).GetMethod("GetTerrainFile"));
        Check(info != null && info.Prefixes.Count == 1, "the patch is on the game's method");
        foreach (var c in cases) Check(c.Item1.GetTerrainFile(c.Item2) == c.Item3, "same answer through the patched method");
        double after = Time(() => list.GetTerrainFile("lowres.raw"));
        Check(list.GetTerrainFile("lowres.raw").StartsWith(original), "found in the game's folder behind 214 mods");
        Check(after * 10 < before, "at least ten times quicker with 214 mods: " + before.ToString("F3") + " ms, then " + after.ToString("F3") + " ms");
        Console.WriteLine("Terrain lookup: " + checks + " checks passed (300 random mod lists, folders written while running, the patched game method); 215 folders: "
            + before.ToString("F3") + " ms a search before, " + after.ToString("F3") + " ms after on this machine; no Unity, no PC gameplay claim.");
    }

    static double Time(Func<string> search)
    {
        for (int i = 0; i < 20; i++) search();
        var w = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++) search();
        return w.Elapsed.TotalMilliseconds / 200;
    }
}
