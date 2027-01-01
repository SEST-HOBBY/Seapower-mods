using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Sest.MenuBackground;

// CatalogGuard (SestMenuBackground.cs) against a provider that numbers units
// the way the game's SeaPower.UnitMetadataProvider does (read in 0.9.3-261216
// and 261116). Compiled as it is, a stand-in Harmony records the two patches
// and the provider runs them; with REAL_HARMONY it runs on HarmonyX itself.
#if !REAL_HARMONY
namespace HarmonyLib
{
    public class HarmonyMethod { public MethodInfo Method; public HarmonyMethod(MethodInfo m) { Method = m; } }
    public class Harmony
    {
        public static readonly Dictionary<string, MethodInfo> Prefix = new Dictionary<string, MethodInfo>(), Postfix = new Dictionary<string, MethodInfo>();
        public Harmony(string id) { }
        public MethodInfo Patch(MethodBase original, HarmonyMethod prefix = null, HarmonyMethod postfix = null, HarmonyMethod transpiler = null, HarmonyMethod finalizer = null)
        {
            if (prefix != null) Prefix[original.Name] = prefix.Method;
            if (postfix != null) Postfix[original.Name] = postfix.Method;
            return null;
        }
    }
}
#endif

namespace SeaPower
{
    public static class ClassInfoUtils { public static int BitCapacity => 4032; }

    public class SimpleObjectParameters
    {
        public Dictionary<string, object> _loadouts;
        public string Name;
    }

    public class UnitMetadataProvider
    {
        public static List<KeyValuePair<string, SimpleObjectParameters>> Disk;
        public Dictionary<string, int> UnitData;
        public int Total;

        IEnumerable<string> GetIniNames(string folder, string localization)
        {
            foreach (var u in Disk) if (u.Key == folder) yield return u.Value.Name;
        }

        int AppendLoadoutUnits(string folder, string objectIni, SimpleObjectParameters simpleParams, int unitId)
        {
            if (folder != "vessels" || simpleParams._loadouts == null || simpleParams._loadouts.Count <= 1) return unitId;
            foreach (string name in simpleParams._loadouts.Keys)
                if (name != "Default") UnitData[objectIni + "@" + name] = unitId++;
            return unitId;
        }

        public void Load()
        {
            UnitData = new Dictionary<string, int>();
            var work = new List<KeyValuePair<string, string>>();
            foreach (string folder in new[] { "aircraft", "land_units", "vessels", "biologic" })
                foreach (string name in List(folder)) work.Add(new KeyValuePair<string, string>(folder, name));
            int id = 0;
            foreach (var w in work)
            {
                UnitData[w.Value] = id++;
                id = Append(w.Key, w.Value, Disk.First(u => u.Value.Name == w.Value).Value, id);
            }
            Total = id;
        }

#if REAL_HARMONY
        IEnumerable<string> List(string folder) { return GetIniNames(folder, folder + "_names"); }
        int Append(string folder, string ini, SimpleObjectParameters p, int id) { return AppendLoadoutUnits(folder, ini, p, id); }
#else
        IEnumerable<string> List(string folder)
        {
            MethodInfo after;
            object[] a = { GetIniNames(folder, folder + "_names") };
            if (HarmonyLib.Harmony.Postfix.TryGetValue("GetIniNames", out after)) after.Invoke(null, a);
            return (IEnumerable<string>)a[0];
        }
        int Append(string folder, string ini, SimpleObjectParameters p, int id)
        {
            MethodInfo before;
            if (HarmonyLib.Harmony.Prefix.TryGetValue("AppendLoadoutUnits", out before))
            {
                object[] a = { folder, p, id, 0 };
                if (!(bool)before.Invoke(null, a)) return (int)a[3];
            }
            return AppendLoadoutUnits(folder, ini, p, id);
        }
#endif
    }
}

static class CatalogGuardTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void Disk(int aircraft, int land, int ships, int fitsPerShip, int biologic)
    {
        var d = new List<KeyValuePair<string, SeaPower.SimpleObjectParameters>>();
        Action<string, int, int> add = (folder, count, fits) =>
        {
            for (int i = 0; i < count; i++)
            {
                var p = new SeaPower.SimpleObjectParameters { Name = folder + i, _loadouts = new Dictionary<string, object> { { "Default", null } } };
                for (int f = 0; f < fits; f++) p._loadouts["Fit" + f] = null;
                d.Add(new KeyValuePair<string, SeaPower.SimpleObjectParameters>(folder, p));
            }
        };
        add("aircraft", aircraft, 2); add("land_units", land, 0); add("vessels", ships, fitsPerShip); add("biologic", biologic, 0);
        SeaPower.UnitMetadataProvider.Disk = d;
    }

    static SeaPower.UnitMetadataProvider Load()
    {
        var p = new SeaPower.UnitMetadataProvider();
        p.Load();
        Check(p.UnitData.Count == p.Total && p.UnitData.Values.OrderBy(v => v).SequenceEqual(Enumerable.Range(0, p.Total)), "numbers without a gap");
        Check(SeaPower.UnitMetadataProvider.Disk.All(u => p.UnitData.ContainsKey(u.Value.Name)), "every unit file is there");
        return p;
    }

    static int Main()
    {
        Check(CatalogRules.Fits(4000, 18, 10, 4032) && !CatalogRules.Fits(4000, 19, 10, 4032), "the spare numbers");

        Disk(1139, 798, 1484, 1, 42);
        Check(Load().Total == 4947, "the stand-in numbers as the game does, over the limit without the guard");

#if REAL_HARMONY
        Check(typeof(HarmonyLib.Harmony) != null, "HarmonyX is loaded");
        new HarmonyLib.Harmony("test");
#endif
        CatalogGuard.Install();
        Check(UnityEngine.Debug.Lines.Any(l => l.Contains("ready: the game numbers at most 4032")), "installed: " + string.Join(" | ", UnityEngine.Debug.Lines.ToArray()));

        var full = Load();
        Check(full.Total <= 4028 && full.Total >= 4012, "kept under the limit, and no more left out than it takes: " + full.Total);
        Check(full.UnitData.ContainsKey("vessels0@Fit0") && !full.UnitData.ContainsKey("vessels1483@Fit0"), "the last ships give way, not the first");
        Check(UnityEngine.Debug.Lines.Any(l => l.Contains("3463 unit files")), "the log says so");

        Check(Load().Total == full.Total, "a second load counts from the start");

        Disk(10, 10, 100, 3, 5);
        int lines = UnityEngine.Debug.Lines.Count;
        var small = Load();
        Check(small.Total == 125 + 300 && UnityEngine.Debug.Lines.Count == lines, "a small mod list is left alone, without a line");

        Disk(1139, 798, 2050, 2, 42);
        Check(Load().Total == 4029, "within the limit on unit files alone: no rows, and it loads");
        Console.WriteLine("catalog guard: " + checks + " checks passed");
        return 0;
    }
}
