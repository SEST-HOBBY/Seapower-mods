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
        Check(LoadOrderOfferRules.Offered(new List<string> { "Mine", "MNO 1.2.4" }).SequenceEqual(new[] { name, "Mine", "MNO 1.2.4" }), "MNO's entry first, the player's kept in their order");
        Check(LoadOrderOfferRules.Offered(new List<string> { "A", name.ToLowerInvariant() }).SequenceEqual(new[] { name, "A" }), "listed once when its section is in the file already");
        Check(LoadOrderOfferRules.Offered(null).SequenceEqual(new[] { name }), "no settings file yet");
        Check(LoadOrderOfferRules.IsOffer(" " + name + " ") && !LoadOrderOfferRules.IsOffer("MNO 1.2.4") && !LoadOrderOfferRules.IsOffer(null), "only its own entry is written, never a pasted or saved profile");
        Check(name.IndexOfAny("[]=,;/".ToCharArray()) < 0, "a name the ini format can hold");
        return ids.Count;
    }

    static void Native(Assembly rt, Assembly game)
    {
        var offer = rt.GetType("Sest.RuntimeFixes.LoadOrderOffer", true);
        offer.GetMethod("Bind", All).Invoke(null, new object[] { game });
        foreach (string name in new[] { "Names", "Apply", "Open", "RemoveSection", "Write", "Save" })
            Check(offer.GetField(name, All).GetValue(null) is MethodInfo, "the game's member for " + name);
        var apply = (MethodInfo)offer.GetField("Apply", All).GetValue(null);
        Check(apply.DeclaringType.FullName == "SeaPower.FileManager" && !apply.IsStatic, "Load is SeaPower.FileManager's own");
        Check(offer.GetMethod("AfterNames", All).GetParameters().Single().ParameterType == typeof(List<string>).MakeByRefType(), "the names postfix takes the game's list");
        Check(offer.GetMethod("BeforeApply", All).ReturnType == typeof(void), "the game's Load always runs");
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
