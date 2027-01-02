using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Air = Sest.RuntimeFixes.OwnAirLoadsRules;
using Rules = Sest.RuntimeFixes.EncyclopediaLoadsRules;
using Data = System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>;

// Loadouts on the model in the Encyclopedia: the pylons and their fits on two of
// the pack's aircraft, and what the game side (EncyclopediaLoads.cs) calls, in the
// build given and in another. Drawing it needs the engine and is not run here.
// Args: usn_fa-18f.ini raaf_fa-18f.ini [flat references, candidate
// SEST.RuntimeFixes.dll, sest_runtime.ini, [another build's Seapower-Scripts.dll]].
static class EncyclopediaLoadsTests
{
    static int checks;
    static void Check(bool ok, string why)
    {
        checks++;
        if (!ok) throw new Exception("FAILED: " + why);
    }

    static int Main(string[] args)
    {
        try
        {
            Synthetic();
            if (args.Length != 2 && args.Length < 5) throw new ArgumentException("Expected paths to usn_fa-18f.ini and raaf_fa-18f.ini");
            Aircraft(args[0], 42, new[] { 1, 2, 21, 23, 6, 1 }, new[] { 3, 5, 24, 25, 12, 2 });
            Aircraft(args[1], 13, new[] { 1, 2, 5, 7, 1, 1 }, new[] { 2, 2, 9, 12, 8, 1 });
            if (args.Length > 2)
            {
                Check(File.ReadAllLines(args[4]).Count(l => l.Trim() == "EncyclopediaLoadouts=1") == 1, "on as shipped, since it was seen in the game on 2 January 2027");
                Members(args[2], args[3], args.Length > 5 ? args[5] : null);
                Binding(args[2], args[3]);
            }
            Console.WriteLine("EncyclopediaLoadsTests: " + checks + " checks passed");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }

    // Every member of the game, the engine and Noesis that the builder uses is there,
    // and the parts found by name have the same shape in both builds.
    static void Members(string flat, string runtime, string otherGame)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(flat);
        var read = new ReaderParameters { AssemblyResolver = resolver };
        using (var mod = AssemblyDefinition.ReadAssembly(runtime, read))
        using (var game = ModuleDefinition.ReadModule(Path.Combine(flat, "Seapower-Scripts.dll"), read))
        using (var other = otherGame == null ? null : ModuleDefinition.ReadModule(otherGame, read))
        {
            IEnumerable<TypeDefinition> Inside(TypeDefinition t) => new[] { t }.Concat(t.NestedTypes.SelectMany(Inside));
            // The menu's words change after every part that finds the entry by its binding.
            var calls = Inside(mod.MainModule.GetType("Sest.RuntimeFixes.RuntimeFixesMod")).SelectMany(t => t.Methods).Where(m => m.HasBody)
                .Select(m => m.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>().Select(c => c.DeclaringType.Name + "." + c.Name).ToList()).Single(c => c.Contains("EncyclopediaLoads.Label"));
            foreach (string first in new[] { "EncyclopediaLoads.Start", "GalleryLink.Start", "GcoMenu.Start", "LoadoutsPage.Start" })
                Check(calls.IndexOf(first) >= 0 && calls.IndexOf(first) < calls.IndexOf("EncyclopediaLoads.Label"), first + " before the menu's new words");
            var bodies = new[] { "EncyclopediaLoads", "EncyclopediaLoadsDriver" }.SelectMany(n => Inside(mod.MainModule.GetType("Sest.RuntimeFixes." + n))).SelectMany(t => t.Methods).Where(m => m.HasBody);
            int seen = 0;
            foreach (var member in bodies.SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MemberReference>().Where(m => m.DeclaringType != null))
            {
                string from = (member.DeclaringType.GetElementType().Scope as AssemblyNameReference)?.Name ?? "";
                if (!from.StartsWith("Noesis") && !from.StartsWith("Unity") && from != "Seapower-Scripts") continue;
                if (member is TypeReference) continue;
                seen++;
                Check(member is MethodReference m ? m.Resolve() != null : ((FieldReference)member).Resolve() != null, "there is a " + member.FullName);
                if (from != "Seapower-Scripts" || other == null || member.DeclaringType.IsGenericInstance) continue;
                var type = other.GetType(member.DeclaringType.FullName);
                Check(member is MethodReference call ? type?.Methods.Any(x => x.Name == call.Name && x.Parameters.Count == call.Parameters.Count) == true
                    : type?.Fields.Any(x => x.Name == member.Name) == true, member.FullName + " in the other build");
            }
            Check(seen > 50, "the builder's calls were read");
            foreach (var build in new[] { game, other }.Where(b => b != null))
            {
                MethodDefinition One(string type, string name, string shape) => build.GetType(type)?.Methods.SingleOrDefault(m => m.Name == name && string.Join(",", m.Parameters.Select(p => p.ParameterType.Name)) == shape);
                Check(One("SeaPower.AircraftEditor.StoreGhosts", "Rebuild", "Aircraft,RawIniDocument,String") != null && One("SeaPower.AircraftEditor.StoreGhosts", "Clear", "") != null, "StoreGhosts in " + build.FileName);
                Check(One("SeaPower.AircraftEditor.RawIniDocument", "Parse", "String")?.IsStatic == true, "RawIniDocument.Parse in " + build.FileName);
                Check(One("SeaPower.ObjectBase", "swapObject", "ObjectType,String,Boolean,Boolean,Boolean") != null, "swapObject in " + build.FileName);
                Check(One("SeapowerUI.MainMenuView", "ButtonEncyclopedia_Click", "Object,RoutedEventArgs") != null, "the menu's Encyclopedia button in " + build.FileName);
                // A save under the same name counts on this: the Test button makes the aircraft again unless the loadout's name is on it.
                Check(build.GetType("SeapowerUI.ViewModels.ObjectInformationViewModel").NestedTypes.SelectMany(t => t.Methods).Where(m => m.HasBody).Any(m =>
                    m.Body.Instructions.Any(i => (i.Operand as MethodReference)?.Name == "swapObject") && m.Body.Instructions.Any(i => (i.Operand as FieldReference)?.Name == "_loadoutVariant")), "the Test button in " + build.FileName);
            }
        }
    }

    // The real binding, run on the game given.
    static void Binding(string flat, string runtime)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string file = Path.Combine(Path.GetFullPath(flat), new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Assembly.LoadFrom(Path.Combine(Path.GetFullPath(flat), "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(Path.GetFullPath(flat), "Seapower-Scripts.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(runtime));
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var loads = rt.GetType("Sest.RuntimeFixes.EncyclopediaLoads", true);
        loads.GetMethod("Bind", all).Invoke(null, new object[] { game });
        var swap = (MethodInfo)loads.GetField("swap", all).GetValue(null);
        // ObjectBase cannot be started outside the engine, so the hook itself is not placed
        // here. Harmony takes a method only from the type that declares it.
        Check(swap.DeclaringType == swap.ReflectedType && swap.DeclaringType.Name == "ObjectBase", "the aircraft's change can be hooked");
        Check(loads.GetMethod("BeforeSwap", all)?.ReturnType == typeof(void), "the hook never holds the game's own change back");
    }

    // Same comment and repeated-section conventions as LoadoutFlexTests.
    static Data Ini(string text)
    {
        var data = new Data();
        Dictionary<string, string> section = null;
        foreach (string raw in text.Split('\n'))
        {
            int comment = raw.IndexOf("//", StringComparison.Ordinal);
            string line = (comment < 0 ? raw : raw.Substring(0, comment)).Trim();
            if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
            int end = line.IndexOf(']'), eq = line.IndexOf('=');
            if (line[0] == '[' && end > 0)
            {
                string name = line.Substring(1, end - 1);
                if (!data.TryGetValue(name, out section)) section = data[name] = new();
            }
            else if (section != null && eq > 0) section[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
        }
        return data;
    }

    static void Aircraft(string path, int count, int[] sizes, int[] expected)
    {
        string id = Path.GetFileNameWithoutExtension(path);
        string source = File.ReadAllText(path);
        var data = Ini(source);
        var original = Ini(source);
        var authors = Air.Loadouts(data);
        var places = Air.Places(data);
        var pylons = Rules.Pylons(data);
        var fits = pylons.Select(p => Rules.Fits(data, p)).ToArray();
        var actual = fits.Select(fs => fs.Count(f => f.Author != null)).ToArray();
        Console.WriteLine($"{id}: {authors.Count} authors' loadouts, {places.Count} places, {pylons.Sum(p => p.Markers.Count)} markers");
        Console.WriteLine("  places: " + string.Join(", ", pylons.Select(p => p.Places.Count)));
        Console.WriteLine("  author fits: " + string.Join(", ", actual));
        Console.WriteLine("  including Empty: " + string.Join(", ", fits.Select(fs => fs.Count)));
        Check(authors.Count == count && places.Count == sizes.Sum(), id + " totals");
        Check(pylons.Select(p => p.Places.Count).SequenceEqual(sizes), id + " pylon sizes");
        Check(actual.SequenceEqual(expected), id + " distinct author fits");
        Check(pylons.Select(p => p.Markers.Count).SequenceEqual(new[] { 1, 2, 2, 2, 2, 2 }), id + " marker counts");
        Check(pylons.Skip(1).All(p => p.Markers.Min(m => m.Side) < 0 && p.Markers.Max(m => m.Side) > 0), id + " marker sides");
        Check(fits.All(fs => fs.Count(f => f.Empty) == 1), id + " exactly one Empty per pylon");
        if (count == 13) Check(Rules.Drawn(data, "DateBased_JDAM|GBU24A") == "usn_gbu-31v4|GBU24A", "RAAF newest JDAM and rack");

        // Start from a different loadout, clear everything, then reconstruct
        // all stations, including empty slots, through the serialized preview.
        foreach (string author in authors)
        {
            var load = new Air.Load { Unit = id, Base = authors.First(a => a != author), Key = "My_existing", Name = "Keep" };
            for (int i = 0; i < pylons.Count; i++)
                Rules.Choose(data, load, places, pylons[i], fits[i].Single(f => f.Empty));
            for (int i = 0; i < pylons.Count; i++)
            {
                var p = pylons[i];
                var fit = fits[i].Single(f => f.Stores.SequenceEqual(p.Places.Select(place => Air.Hung(data, author, place.First))));
                Rules.Choose(data, load, places, p, fit);
                Check(fit.Matches(data, load), id + " current fit " + author);
            }
            string before = Air.Encode(new[] { load });
            var preview = Rules.PreviewText(data, load);
            Check(preview.Key != load.Key && before == Air.Encode(new[] { load }), "preview left draft alone");
            var after = Ini(preview.Text);
            foreach (string system in Air.Hardpoints(data))
            {
                // Compare complete station maps independently of Places(),
                // so a station omitted by grouping cannot escape the test.
                IEnumerable<KeyValuePair<string, string>> Stations(Data map, string key) =>
                    (map.TryGetValue(system + key, out var section) ? section : new Dictionary<string, string>())
                    .Where(s => s.Key.StartsWith("Station", StringComparison.Ordinal) && s.Key.Length > 7 &&
                        s.Key.Substring(7).All(char.IsDigit) && s.Value.Length != 0).OrderBy(s => s.Key, StringComparer.Ordinal);
                Check(Stations(original, author).SequenceEqual(Stations(after, preview.Key)), id + " " + author + " all stations");
            }
            foreach (var place in places)
            foreach (string station in place.Stations)
            {
                string key = place.System + "/" + station;
                string got = Air.Hung(after, preview.Key, key);
                Check(got == Air.Hung(data, author, key), id + " " + author + " " + key);
                if (station != place.Stations[0]) Check(got == Air.Hung(after, preview.Key, place.First), "mirror " + key);
            }
            Check(data.Count == original.Count && original.All(s =>
                data.TryGetValue(s.Key, out var now) && now.SequenceEqual(s.Value)), "preview left all source sections alone");
            // With the author's own base, the fit choices must be a no-op,
            // preserving even loadout-specific sections outside the hardpoints.
            var own = new Air.Load { Base = author };
            for (int i = 0; i < pylons.Count; i++)
                Rules.Choose(data, own, places, pylons[i], fits[i].Single(f => f.Matches(data, load)));
            Check(own.Changes.Count == 0, id + " " + author + " exact author draft");
        }
        for (int i = 0; i < pylons.Count; i++)
        {
            var load = new Air.Load { Base = fits[i].First(f => !f.Empty).Author };
            Rules.Choose(data, load, places, pylons[i], fits[i].Single(f => f.Empty));
            for (int j = 0; j < pylons.Count; j++)
                if (j != i) Rules.Choose(data, load, places, pylons[j], fits[j].Last());
            var preview = Rules.PreviewText(data, load);
            var after = Ini(preview.Text);
            foreach (var p in pylons[i].Places)
            foreach (string s in p.Stations)
                Check(Air.Hung(after, preview.Key, p.System + "/" + s) == "", id + " emptied pylon " + i);
        }
        Console.WriteLine("  rebuilt " + authors.Count + " loadouts and checked all six empty pylons");
    }

    static void Synthetic()
    {
        var data = Ini(@"[WeaponSystems]
AvailableLoadouts=A,B,My_Preview
DateBased_Test=0,old|2025,new
DateBased_Gone=0,old|2025,None
[WeaponSystem1]
Type=Hardpoint
Station1=0.02,0,0.02
Station2=-0.02,0,0.02
Station3=0.02,0,-0.02
Station4=0.0255,0,0.02
Station5=0.0311,0,0.02
[WeaponSystem1A]
Station1=a|twin
Station2=a|twin
Station3=c
Station5=e
[WeaponSystem1B]
Station3=d
Station4=b
[WeaponSystem1My_Preview]
Station1=unoffered");
        var pylons = Rules.Pylons(data);
        var places = Air.Places(data);
        Check(pylons.Count == 3 && pylons[0].Places.Count == 2, "tandem and side gap boundary");
        var fits = Rules.Fits(data, pylons[0]);
        Check(fits.Count == 3 && fits.Single(f => f.Empty).Author == null, "author fits only and extra Empty");
        var load = new Air.Load { Base = "A", Key = "My_Preview_2" };
        Rules.Choose(data, load, places, pylons[0], fits.Single(f => f.Author == "B"));
        var preview = Rules.PreviewText(data, load);
        var after = Ini(preview.Text);
        Check(preview.Key == "My_Preview_3" && after["WeaponSystem1My_Preview"]["Station1"] == "unoffered", "key collision");
        var now = after["WeaponSystem1" + preview.Key];
        Check(!now.ContainsKey("Station1") && !now.ContainsKey("Station2") && now["Station4"] == "b", "both old rails cleared");
        Check(now["Station3"] == "c" && now["Station5"] == "e", "tandem and neighbouring pylon untouched");
        Check(Rules.Drawn(data, "DateBased_Test|rack") == "new|rack", "the last of the list, as the game draws it");
        Check(Rules.Drawn(data, "DateBased_Gone|rack") == "", "none any more");
        Check(Rules.Label(fits.Single(f => f.Author == "A"), (system, token) => token) == "a|twin each side", "both wings labelled");
        Check(Rules.Label(fits.Single(f => f.Author == "B"), (system, token) => token) == "R b", "one side labelled");
        Check(Rules.Project(480, 810, 1, 1920, 1080, 1280, 720, out float x, out float y)
            && x == 320 && y == 180, "scaled and inverted projection");
        Check(!Rules.Project(480, 810, -1, 1920, 1080, 1280, 720, out _, out _), "behind camera hidden");
        Check(!Rules.Project(-1, 810, 1, 1920, 1080, 1280, 720, out _, out _), "outside view hidden");
        Console.WriteLine("Synthetic: tandem, gap, fit isolation, key collision and dates passed");
    }
}
