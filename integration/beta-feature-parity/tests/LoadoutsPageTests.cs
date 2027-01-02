using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// The Loadouts page of the main menu (LoadoutsPage.cs): its list and search,
// the option as shipped, every game member it uses on both builds, the units
// it lists from the game's own, and a ship in the game's stores editor without
// a mission. Args: flat references, candidate SEST.RuntimeFixes.dll,
// sest_runtime.ini, mods-source, [another build's Seapower-Scripts.dll].
// Drawing the page needs the engine's native library and is not run here.
static class LoadoutsPageTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void List()
    {
        LoadoutsPageRules.Unit U(string ini, string name, string nation, bool air = true) => new LoadoutsPageRules.Unit { Ini = ini, Name = name, Nation = nation, Aircraft = air };
        var all = LoadoutsPageRules.Order(new[] { U("wp_su-57", "Su-57 Felon", "USSR"), U("usn_fa-18f", "F/A-18F Super Hornet", "USA"), U("raaf_fa-18f", "F/A-18F Super Hornet", "Australia"), U("x_noname", " ", "USA"), U("usn_ddg", "Arleigh Burke", "USA", false) });
        string Lines(IEnumerable<LoadoutsPageRules.Unit> u) => string.Join("|", u.Select(x => x.Line));
        Check(Lines(all) == "Arleigh Burke|F/A-18F Super Hornet  (raaf_fa-18f)|F/A-18F Super Hornet  (usn_fa-18f)|Su-57 Felon|x_noname", "by name, two of one name told apart: " + Lines(all));
        Check(LoadoutsPageRules.Find(all, true, null, "fa18", null).Count == 2 && LoadoutsPageRules.Find(all, true, null, "su57", null).Single().Ini == "wp_su-57", "a search without the marks");
        Check(LoadoutsPageRules.Find(all, true, null, "hornet raaf", null).Single().Ini == "raaf_fa-18f", "every word counts, the file's name too");
        Check(LoadoutsPageRules.Find(all, true, "usa", "", null).Count == 2 && LoadoutsPageRules.Find(all, false, null, null, null).Single().Ini == "usn_ddg", "by nation and kind");
        Check(LoadoutsPageRules.Find(all, true, null, " - / ", null).Count == 4, "marks alone search for nothing");
        Check(LoadoutsPageRules.Find(all, true, null, "", u => u.Ini == "wp_su-57").Count == 1, "only those with something saved");
        Check(string.Join("|", LoadoutsPageRules.Nations(all, true)) == "Australia|USA|USSR" && string.Join("|", LoadoutsPageRules.Nations(all, false)) == "USA", "the nations of what is listed");
        Check(LoadoutsPageRules.Count(0, true) == "Nothing found." && LoadoutsPageRules.Count(1, false) == "1 ship or submarine." && LoadoutsPageRules.Count(7, true) == "7 aircraft.", "the count in words");
    }

    // An aircraft opens on a loadout that carries something wherever it has one.
    static void First(string mods)
    {
        int armed = 0, files = 0;
        foreach (string file in Directory.GetDirectories(mods).Select(d => Path.Combine(d, "aircraft")).Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.ini")))
        {
            var data = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal); Dictionary<string, string> now = null;
            foreach (string raw in File.ReadLines(file))
            {
                string line = raw.Split(new[] { "//" }, StringSplitOptions.None)[0].Trim();
                if (line.StartsWith("[") && line.IndexOf(']') > 0) { string n = line.Substring(1, line.IndexOf(']') - 1); if (!data.TryGetValue(n, out now)) data[n] = now = new Dictionary<string, string>(StringComparer.Ordinal); }
                else if (now != null && line.IndexOf('=') > 0) now[line.Substring(0, line.IndexOf('=')).Trim()] = line.Substring(line.IndexOf('=') + 1).Trim();
            }
            var loadouts = OwnAirLoadsRules.Loadouts(data);
            string first = OwnAirLoadsRules.FirstArmed(data);
            if (loadouts.Count == 0) { Check(first == null, "nothing to open on in " + file); continue; }
            files++;
            Check(loadouts.Contains(first), "opens on one of the aircraft's in " + file);
            if (loadouts.Any(l => l != "Empty" && l != "Ferry")) { Check(first != "Empty" && first != "Ferry", "not on an empty one in " + file); armed++; }
        }
        Check(files > 500 && armed > 400, files + " aircraft read, " + armed + " with something to open on");
    }

    static void Members(string flat, string runtime, string otherGame)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(flat);
        using (var mod = AssemblyDefinition.ReadAssembly(runtime, new ReaderParameters { AssemblyResolver = resolver }))
        using (var other = otherGame == null ? null : ModuleDefinition.ReadModule(otherGame, new ReaderParameters { AssemblyResolver = resolver }))
        {
            var types = new[] { "LoadoutsPage", "LoadoutsPageDriver", "LoadoutsPageShip", "OwnAirLoadsView", "SavedLoadouts" }.Select(n => mod.MainModule.GetType("Sest.RuntimeFixes." + n)).ToList();
            var bodies = types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
            foreach (var member in bodies.SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MethodReference>())
            {
                string from = (member.DeclaringType.GetElementType().Scope as AssemblyNameReference)?.Name ?? "";
                if (!from.StartsWith("Noesis") && !from.StartsWith("Unity") && from != "Seapower-Scripts") continue;
                Check(member.Resolve() != null, "there is a " + member.FullName);
                if (from == "Seapower-Scripts" && other != null && !member.DeclaringType.IsGenericInstance)
                    Check(other.GetType(member.DeclaringType.FullName)?.Methods.Any(m => m.Name == member.Name && m.Parameters.Count == member.Parameters.Count) == true, member.FullName + " in the other build");
            }
            // The page's 3D button asks first.
            foreach (string call in new[] { "Takes", "OpenFor" })
                Check(bodies.Any(m => m.DeclaringType.Name == "Page" && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.DeclaringType.Name == "EncyclopediaLoads" && r.Name == call)), "the page's 3D button uses " + call);
            // What is typed in the three boxes is not taken for the game's keys.
            var typing = mod.MainModule.GetType("Sest.RuntimeFixes.ToolUi").Methods.Where(m => m.Name == "Typing").ToList();
            foreach (string field in new[] { "typingActive", "typingElement" })
            {
                Check(typing.Any(m => m.Body.Instructions.Any(i => i.OpCode == OpCodes.Stfld && ((FieldReference)i.Operand).Name == field && ((FieldReference)i.Operand).Resolve() != null)), "typing sets " + field);
                if (other != null) Check(other.GetType("SeaPower.InputHandler").Fields.Any(f => f.Name == field && f.IsPublic), field + " in the other build");
            }
            foreach (string type in new[] { "LoadoutsPage", "OwnAirLoadsView", "SavedLoadouts" })
                Check(types.Single(t => t.Name == type).NestedTypes.SelectMany(t => t.Methods).Where(m => m.IsConstructor && m.HasBody).SelectMany(m => m.Body.Instructions).Count(i => i.Operand is MethodReference r && r.Name == "Typing") == 1, "the text box of " + type + " tells the game");
            // Only from the main menu, and not twice by a double click.
            Check(types[0].Methods.Single(m => m.Name == "Open").Body.Instructions.Count(i => i.OpCode == OpCodes.Isinst && ((TypeReference)i.Operand).Name == "MainMenuView") == 1, "a second click opens nothing");
        }
    }

    static object Bare(Type t) => FormatterServices.GetUninitializedObject(t);
    static FieldInfo Field(Type t, string name) { for (; t != null; t = t.BaseType) if (t.GetField(name, All | BindingFlags.DeclaredOnly) is FieldInfo f) return f; throw new MissingFieldException(name); }

    // The game's own stores editor with a ship and no mission, and MNO's line on it.
    static void Ship(Assembly rt, Assembly game)
    {
        Type parameters = game.GetType("SeaPower.SimpleObjectParameters", true);
        object sop = Bare(parameters);
        Field(parameters, "_objectIniName").SetValue(sop, "ddg");
        Field(parameters, "_objectType").SetValue(sop, Enum.Parse(Field(parameters, "_objectType").FieldType, "Vessel"));
        var rounds = Field(parameters, "<OnboardAmmunition>k__BackingField");
        rounds.SetValue(sop, Activator.CreateInstance(rounds.FieldType));
        object ship = Activator.CreateInstance(rt.GetType("Sest.RuntimeFixes.LoadoutsPageShip", true), sop, "Default");
        Check(ship.GetType().BaseType.FullName == "SeapowerUI.ViewModels.MissionEditorStoresViewModel" && ship.GetType().IsPublic, "the page's ship is the game's editor");
        Check(((ICollection)ship.GetType().GetProperty("Groups").GetValue(ship)).Count == 0, "a ship without weapons has no groups");
        object line = rt.GetType("Sest.RuntimeFixes.SavedLoadouts", true).GetMethod("Of", All).Invoke(null, new[] { ship });
        Check(line != null && (string)Field(line.GetType(), "Unit").GetValue(line) == "ddg" && (string)Field(line.GetType(), "Loadout").GetValue(line) == "Default", "MNO's saved loadouts know the ship and how it is fitted");
    }

    static int Main(string[] a)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(a[0], new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        try
        {
            List(); First(a[3]);
            Check(File.ReadAllLines(a[2]).Count(l => l.Trim() == "LoadoutsMenuButton=1") == 1, "the switch is in the settings, on");
            Members(a[0], a[1], a.Length > 4 ? a[4] : null);
            Assembly.LoadFrom(Path.Combine(a[0], "0Harmony.dll"));
            Assembly game = Assembly.LoadFrom(Path.Combine(a[0], "Seapower-Scripts.dll")), rt = Assembly.LoadFrom(Path.GetFullPath(a[1]));
            Ship(rt, game);
            Console.WriteLine("Loadouts page: " + checks + " checks passed" + (a.Length > 4 ? " on both game builds" : "") + "; the page itself is drawn on the PC only.");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }
}
