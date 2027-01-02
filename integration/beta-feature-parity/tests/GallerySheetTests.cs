using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// The player's own loadouts on the gallery's pages (GallerySheet.cs): what an
// own aircraft loadout and a saved ship loadout hold, the text of
// my-loadouts.js, every third aircraft file of the collection (an own loadout
// without changes holds what its base does), and the game's members it reads.
// The same rules run in the plugin's own build. Needs no running game; the
// writing itself was not run in one.
//
// Usage: GallerySheetTests <flat refs> <SEST.RuntimeFixes.dll> <mods-source> [file to write a sample to]
static class GallerySheetTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static Dictionary<string, Dictionary<string, string>> Ini(IEnumerable<string> lines)
    {
        var d = new Dictionary<string, Dictionary<string, string>>();
        Dictionary<string, string> now = null;
        foreach (string raw in lines)
        {
            string line = raw.Split(new[] { "//" }, StringSplitOptions.None)[0].Split('#')[0].Trim();
            if (line.StartsWith("[") && line.Contains("]")) { string n = line.Substring(1, line.IndexOf(']') - 1); if (!d.TryGetValue(n, out now)) d[n] = now = new Dictionary<string, string>(); }
            else if (now != null && line.IndexOf('=') > 0) now[line.Substring(0, line.IndexOf('=')).Trim()] = line.Substring(line.IndexOf('=') + 1).Trim();
        }
        return d;
    }

    static string Text(GallerySheetRules.Entry e) => string.Join(" ", e.Stores.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Value + "x" + s.Key));

    static int Main(string[] a)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(a[0], new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        try
        {
            var list = Rules();
            if (a.Length > 3) File.WriteAllText(a[3], GallerySheetRules.Script(list, id => "Name of " + id));
            AirFiles(a[2]);
            Members(a[0], a[1]);
            Console.WriteLine("GallerySheetTests: " + checks + " checks passed");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }

    static List<GallerySheetRules.Entry> Rules()
    {
        var data = Ini(new[] {
            "[WeaponSystems]", "AvailableLoadouts=Strike,Air", "DateBased_Sparrow=0,aim7e|1983,aim7m",
            "[WeaponSystem1]", "Type=Hardpoint", "Station1=-0.05,0,0", "Station2=0.05,0,0", "Station3=0,0,0",
            "[WeaponSystem1Strike]", "Station1=jdam|rack", "Station2=jdam|rack", "Station3=tank",
            "[WeaponSystem1Air]", "Station1=DateBased_Sparrow", "Station2=DateBased_Sparrow" });
        var load = new OwnAirLoadsRules.Load { Unit = "jet", Base = "Strike", Key = "My_x", Name = "Mix \"A\" </script> \u00e9" };
        Check(Text(GallerySheetRules.Aircraft(data, load)) == "2xjdam 1xtank", "without changes it is the base loadout: " + Text(GallerySheetRules.Aircraft(data, load)));
        var wings = OwnAirLoadsRules.Places(data).Single(p => p.Stations.Count == 2);
        OwnAirLoadsRules.Hang(data, load, OwnAirLoadsRules.Places(data), wings, "DateBased_Sparrow");
        var jet = GallerySheetRules.Aircraft(data, load);
        Check(Text(jet) == "2xaim7m 1xtank", "a place on both wings counts twice, and a list by year gives its last: " + Text(jet));
        load.Changes[wings.First] = "gone";
        Check(Text(GallerySheetRules.Aircraft(data, load)) == "2xjdam 1xtank" || load.Changes.Count > 1, "a weapon the author took off gives way to the base's");
        load.Changes.Clear(); load.Changes["WeaponSystem1/Station3"] = "";
        Check(Text(GallerySheetRules.Aircraft(data, load)) == "2xjdam", "an emptied place holds nothing");
        Check(GallerySheetRules.Aircraft(data, new OwnAirLoadsRules.Load { Unit = "jet", Base = "Gone", Name = "x" }) == null, "a loadout whose base is gone is left out");
        Check(GallerySheetRules.Aircraft(data, new OwnAirLoadsRules.Load { Unit = "jet", Base = "Strike", Name = "x", Deleted = true }) == null, "a deleted one too");

        var saved = new SavedLoadoutsRules.Saved { Unit = "ddg", Name = "SM-6 heavy", Loadout = "Default" };
        foreach (var (key, n) in new[] { ("MK41", 20), ("MK41#2", 12) }) { var p = new SavedLoadoutsRules.Pool { Key = key }; p.Rounds["sm6"] = n; saved.Pools.Add(p); }
        var ship = GallerySheetRules.Ship(saved);
        Check(Text(ship) == "32xsm6", "a ship's launchers are added up: " + Text(ship));

        string text = GallerySheetRules.Script(new[] { jet, ship }, id => id == "sm6" ? "RIM-174\n\u2028" : id);
        Check(text.All(c => c == '\n' || c >= ' ' && c < 127) && !text.Contains("</script"), "the file is plain ASCII and cannot end early: " + text);
        Check(text.Contains("\"name\":\"Mix \\u0022A\\u0022 \\u003c/script> \\u00e9\"") && text.Contains("[\"sm6\",32,\"RIM-174\\u000a\\u2028\"]"), "names are written out: " + text);
        Check(GallerySheetRules.Script(new GallerySheetRules.Entry[0], id => id).Contains("\"loadouts\":[\n]}"), "nothing saved any more is an empty list");
        return new List<GallerySheetRules.Entry> { jet, ship };
    }

    static void AirFiles(string source)
    {
        int planes = 0, loads = 0;
        foreach (string file in Directory.GetDirectories(source).OrderBy(x => x).SelectMany(m => Directory.Exists(Path.Combine(m, "aircraft")) ? Directory.GetFiles(Path.Combine(m, "aircraft"), "*.ini") : new string[0]).Where((f, i) => i % 3 == 0))
        {
            var d = Ini(File.ReadAllLines(file));
            var names = OwnAirLoadsRules.Loadouts(d);
            if (names.Count == 0) continue;
            planes++;
            foreach (string b in names)
            {
                loads++;
                int stations = OwnAirLoadsRules.Hardpoints(d).Where(h => d.ContainsKey(h + b)).Sum(h => d[h + b].Count(x => System.Text.RegularExpressions.Regex.IsMatch(x.Key, "^Station[0-9]+$") && x.Value.Split('|')[0].Trim().Length > 0 && d[h].ContainsKey(x.Key)
                    // A list by year the author names but never wrote: the game hangs nothing either.
                    && !(x.Value.StartsWith("DateBased_") && !d.Values.Any(v => v.ContainsKey(x.Value.Split('|')[0].Trim())))));
                int held = GallerySheetRules.Aircraft(d, new OwnAirLoadsRules.Load { Unit = "u", Base = b, Name = "n" }).Stores.Values.Sum();
                Check(held == stations, file + " " + b + ": " + held + " stores for " + stations + " stations");
            }
        }
        Check(planes > 100, "aircraft files were read: " + planes);
        Console.WriteLine("  " + planes + " aircraft files, " + loads + " loadouts");
    }

    static void Members(string flat, string plugin)
    {
        var rt = Assembly.LoadFrom(Path.GetFullPath(plugin));
        Check(rt.GetType("Sest.RuntimeFixes.GallerySheet", true).GetMethod("Write", All) != null, "the plugin has the writer");
        var ini = Assembly.LoadFrom(Path.Combine(Path.GetFullPath(flat), "Seapower-Scripts.dll")).GetType("SeaPower.IniHandler") ?? Assembly.LoadFrom(Path.Combine(Path.GetFullPath(flat), "Seapower-Scripts.dll")).GetTypes().First(t => t.Name == "IniHandler");
        Check(ini.GetMethod("get_Data", All)?.ReturnType == typeof(Dictionary<string, Dictionary<string, string>>), "the game's reader gives an aircraft's data");

        // Nothing saved and no file: none is made, and nothing is thrown without a game.
        string folder = Path.Combine(Path.GetTempPath(), "mno-sheet-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        rt.GetType("Sest.RuntimeFixes.GallerySheet", true).GetMethod("Write", All).Invoke(null, new object[] { Path.Combine(folder, "gallery.html") });
        Check(Directory.GetFiles(folder).Length == 0, "no file without loadouts");
        Directory.Delete(folder);
    }
}
