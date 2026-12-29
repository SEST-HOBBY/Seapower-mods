using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// The Mod Manager's "MNO recommended order" (LoadOrderOffer.cs): the list as
// read from the pack's own LOAD-ORDER.txt, what is refused, the names shown,
// and the game's members found on the assembly given. Args: flat references,
// candidate SEST.RuntimeFixes.dll, LOAD-ORDER.txt. No Unity: the click on Load
// and what the game then writes are the PC test's.
static class LoadOrderOfferTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static void Refused(string why, params string[] lines)
    {
        bool refused = false;
        try { LoadOrderOfferRules.Read(lines); } catch (Exception e) when (e is FormatException || e is ArgumentException) { refused = true; }
        Check(refused, "refused: " + why);
    }

    static int Rules(string path)
    {
        string[] file = File.ReadAllLines(path);
        List<string> ids = LoadOrderOfferRules.Read(file);
        Check(ids.Count == int.Parse(file.Single(l => l.StartsWith("NumberOfModFiles=")).Split('=')[1]), "every row of the shipped list");
        Check(ids[0] == "3857664985" && ids[1] == "3849057685", "MNO Loader, then Modern Naval Operations, on top");
        Check(ids.Contains("3835527459"), "Keel is in the list");
        var section = LoadOrderOfferRules.Section(ids);
        Check(section.Count == ids.Count + 1 && section.Last().Key == "NumberOfModFiles" && section.Last().Value == ids.Count.ToString(), "the count comes last, as the game writes it");
        Check(section[0].Key == "Mod1Directory" && section[0].Value == "3857664985,True,3857664985", "folder, ticked, Workshop id");
        for (int i = 0; i < ids.Count; i++) Check(section[i].Key == "Mod" + (i + 1) + "Directory", "row " + (i + 1));

        Check(LoadOrderOfferRules.Read(new[] { "text", "[LoadOrderProfile_X]", "NumberOfModFiles=2", "Mod2Directory=8,True,8", " Mod1Directory = 7 ", "[Other]", "Mod3Directory=9" }).SequenceEqual(new[] { "7", "8" }), "ordered by number, other sections ignored");
        Refused("no profile section", "[LoadOrder]", "NumberOfModFiles=1", "Mod1Directory=7");
        Refused("two sections", "[LoadOrderProfile_A]", "NumberOfModFiles=2", "Mod1Directory=7", "[LoadOrderProfile_B]", "Mod2Directory=8");
        Refused("count too high (cut file)", "[LoadOrderProfile_A]", "NumberOfModFiles=2", "Mod1Directory=7");
        Refused("a gap", "[LoadOrderProfile_A]", "NumberOfModFiles=2", "Mod1Directory=7", "Mod3Directory=8");
        Refused("a doubled id", "[LoadOrderProfile_A]", "NumberOfModFiles=2", "Mod1Directory=7", "Mod2Directory=7");
        Refused("not a Workshop id", "[LoadOrderProfile_A]", "NumberOfModFiles=1", "Mod1Directory=SEST");
        Refused("an empty list", "[LoadOrderProfile_A]", "NumberOfModFiles=0");

        string name = LoadOrderOfferRules.Name;
        var names = new Dictionary<string, string>();
        Func<string, int> none = n => 0;
        Check(LoadOrderOfferRules.Offered(new List<string> { "Mine", "MNO 1.2.4" }, "9.8.7", none, names).SequenceEqual(new[] { name + " (9.8.7)", "Mine", "MNO 1.2.4" }), "MNO's entry first with its version, the player's kept in their order");
        Check(LoadOrderOfferRules.Real(name + " (9.8.7)", names) == name && LoadOrderOfferRules.Real("Mine", names) == "Mine", "Load and Delete get the real names back");
        Check(LoadOrderOfferRules.Offered(new List<string> { "A", name.ToLowerInvariant() }, "", none, names).SequenceEqual(new[] { name, "A" }), "listed once when its section is in the file already; no version, no brackets");
        Check(LoadOrderOfferRules.Offered(null, "", none, names).SequenceEqual(new[] { name }), "no settings file yet");
        Check(LoadOrderOfferRules.IsOffer(" " + name + " ") && !LoadOrderOfferRules.IsOffer("MNO 1.2.4") && !LoadOrderOfferRules.IsOffer(null), "only its own entry is written, never a pasted or saved profile");
        Check(LoadOrderOfferRules.Offered(new List<string> { "B", "MNO 1.2" }, "9", n => n == "B" ? 1 : 12, names).SequenceEqual(new[] { name + " (9)", "B (outdated: switches off 1 mod)", "MNO 1.2 (outdated: switches off 12 mods)" }), "an outdated profile says what Load would do");
        Check(LoadOrderOfferRules.Real("MNO 1.2 (outdated: switches off 12 mods)", names) == "MNO 1.2" && LoadOrderOfferRules.Real(" B (outdated: switches off 1 mod) ", names) == "B", "and is still loaded, saved and deleted by its own name");
        Check(LoadOrderOfferRules.SaveAs(name + " (9)", names) == LoadOrderOfferRules.OwnName && LoadOrderOfferRules.SaveAs(name, names) == LoadOrderOfferRules.OwnName, "Save never writes into MNO's own entry, which the next Load would write over");
        Check(LoadOrderOfferRules.SaveAs("MNO 1.2 (outdated: switches off 12 mods)", names) == "MNO 1.2" && LoadOrderOfferRules.SaveAs("New one", names) == "New one" && LoadOrderOfferRules.SaveAs(null, names) == null, "every other name is saved as it is");
        Check(!LoadOrderOfferRules.IsOffer(LoadOrderOfferRules.OwnName), "the player's copy is not MNO's entry");
        var twins = LoadOrderOfferRules.Offered(new List<string> { "X (outdated: switches off 2 mods)", "X" }, "", n => n == "X" ? 2 : 0, names);
        Check(twins.Count == 3 && twins.Distinct().Count() == 3 && twins.Skip(1).Select(t => LoadOrderOfferRules.Real(t, names)).SequenceEqual(new[] { "X (outdated: switches off 2 mods)", "X" }), "two profiles never share a line");
        Check(name.IndexOfAny("[]=,;/".ToCharArray()) < 0, "a name the ini format can hold");
        Check(LoadOrderOfferRules.Version(File.ReadAllLines(Path.Combine(Path.GetDirectoryName(path), "_info.ini"))).Split('.').Length >= 3, "the version is read from the shipped _info.ini");
        Check(LoadOrderOfferRules.Version(new[] { "Name=MNO 3.0", " Description = MNO 1.2.14. Text 2.0" }) == "1.2.14" && LoadOrderOfferRules.Version(new[] { "Description=Text MNO 1.2" }) == "" && LoadOrderOfferRules.Version(null) == "", "only from its description, else none");
        Saved(ids);
        return ids.Count;
    }

    // Profiles as they stand in a usersettings.ini, against the shipped list.
    static void Saved(List<string> ids)
    {
        Predicate<string> all = id => true;
        Func<string, IEnumerable<string>, string[]> section = (n, rows) => new[] { "[LoadOrderProfile_" + n + "]" }
            .Concat(rows.Select((r, i) => "Mod" + (i + 1) + "Directory=" + r)).Concat(new[] { "NumberOfModFiles=" + rows.Count() }).ToArray();
        var file = new[] { "[LoadOrder]", "Mod1Directory=1,True,1", "NumberOfModFiles=1", "[Options]", "A=1" }
            .Concat(section("Whole", ids.Select(i => i + ",True," + i)))
            .Concat(section("Pasted", ids.Take(ids.Count - 12)))
            .Concat(section("Choice", ids.Select((id, i) => id + (i == 6 ? ",False," : ",True,") + id)))
            .Concat(section("Vanilla", new[] { "1,True,1" }))
            .Concat(section("MnoOff", new[] { LoadOrderOfferRules.MnoId + ",False," + LoadOrderOfferRules.MnoId }))
            .Concat(section("Copy", ids.Take(5).Select(i => i == LoadOrderOfferRules.MnoId ? "MNO_122_Publish,True," + i : i + ",True," + i)))
            .Concat(section("Pasted", ids))
            .Concat(new[] { "[LoadOrderProfile_Short]", "NumberOfModFiles = 2 // two", "Mod1Directory=" + ids[0], "Mod2Directory=" + ids[1], "Mod3Directory=" + ids[2], "[LoadOrderProfile_Empty]" }).ToArray();
        var saved = LoadOrderOfferRules.Profiles(file);
        Check(saved.Keys.OrderBy(k => k).SequenceEqual(new[] { "Choice", "Copy", "Empty", "MnoOff", "Pasted", "Short", "Vanilla", "Whole" }), "the profile sections and nothing else");
        Check(LoadOrderOfferRules.Left(saved["Whole"], ids, all) == 0, "the current list is not outdated");
        Check(LoadOrderOfferRules.Left(saved["Pasted"], ids, all) == 12, "a pasted older list lacks what joined later; the first section of a name counts");
        Check(LoadOrderOfferRules.Left(saved["Pasted"], ids, id => id != ids[ids.Count - 1]) == 11, "a mod that is not downloaded is not switched off");
        Check(LoadOrderOfferRules.Left(saved["Choice"], ids, all) == 0, "a mod the player unticked is a choice");
        Check(LoadOrderOfferRules.Left(saved["Vanilla"], ids, all) == 0 && LoadOrderOfferRules.Left(saved["MnoOff"], ids, all) == 0 && LoadOrderOfferRules.Left(saved["Empty"], ids, all) == 0, "a profile without MNO is not judged");
        Check(LoadOrderOfferRules.Left(saved["Copy"], ids, all) == ids.Count - 5, "MNO is known by its Workshop id too");
        Check(LoadOrderOfferRules.Left(saved["Short"], ids, all) == ids.Count - 2, "rows past the count are not read");
        Check(LoadOrderOfferRules.Left(null, ids, all) == 0 && LoadOrderOfferRules.Profiles(null).Count == 0, "no file, nothing to say");
    }

    static void Native(Assembly rt, Assembly game)
    {
        var offer = rt.GetType("Sest.RuntimeFixes.LoadOrderOffer", true);
        offer.GetMethod("Bind", All).Invoke(null, new object[] { game });
        foreach (string name in new[] { "Names", "Apply", "Keep", "Delete", "Open", "RemoveSection", "Write", "Save" })
            Check(offer.GetField(name, All).GetValue(null) is MethodInfo, "the game's member for " + name);
        var apply = (MethodInfo)offer.GetField("Apply", All).GetValue(null);
        Check(apply.DeclaringType.FullName == "SeaPower.FileManager" && !apply.IsStatic, "Load is SeaPower.FileManager's own");
        Check(offer.GetMethod("AfterNames", All).GetParameters().Single().ParameterType == typeof(List<string>).MakeByRefType(), "the names postfix takes the game's list");
        foreach (string hook in new[] { "BeforeApply", "BeforeSave", "BeforeDelete" })
        {
            var before = offer.GetMethod(hook, All);
            Check(before.ReturnType == typeof(void) && before.GetParameters().Single().ParameterType == typeof(string).MakeByRefType(), hook + ": the game's own method always runs, with the real name");
        }
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        int mods = Rules(args[2]);
        Native(rt, game);
        Console.WriteLine("Load order entry: " + checks + " checks passed (" + mods + " mods from LOAD-ORDER.txt, the game's profile members); no Unity, no PC gameplay claim.");
    }
}
