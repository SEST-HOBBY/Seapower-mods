using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// Loadout merge (LoadoutMerge.cs): the rules (LoadoutMergeRules), on the
// cases found on 19 Dec 2026 with the owner's kept mods (FAMM and MACE
// 3849836588, Pacific 2027 Extras 3855294021, Pacific 2027 3820272150 below
// MNO), then the game: SeaPower.IniHandler.open(string, bool x5) with
// applyModifiers last, get_Data, getFilePath, the static
// GetModifierFilePaths(string, out, out), the _filePath field the postfix
// takes and invalidateModifierRegistry exist on the assembly given with the
// shapes LoadoutMerge binds, the alias-target lookup is gone (an #!alias
// file offers its own list only), and the postfix's parameters match open's. Args: flat references, candidate
// SEST.RuntimeFixes.dll. No Unity: what the Mod Manager shows with the merge
// on is the PC test's.
static class LoadoutMergeTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static Dictionary<string, Dictionary<string, string>> Aircraft(string list, params string[] loadouts)
    {
        var data = new Dictionary<string, Dictionary<string, string>>
        {
            ["General"] = new Dictionary<string, string> { ["Type"] = "Fighter" },
            ["WeaponSystems"] = new Dictionary<string, string> { ["NumberOfWeaponSystems"] = "2", ["AvailableLoadouts"] = list },
            ["WeaponSystem1"] = new Dictionary<string, string>(),
        };
        foreach (string l in loadouts) data["WeaponSystem1" + l] = new Dictionary<string, string>();
        return data;
    }

    static void Rules()
    {
        // Reading one file's own list, as the game reads a line.
        string[] patch =
        {
            "#!extend aircraft/usaf_f-16cm-bl52d.ini",
            "# AvailableLoadouts repeats the vanilla list",
            "[WeaponSystems]",
            "AvailableLoadouts=AirToAir, StrikeERAM ,StrikeBarracuda   // FAMM",
            "AvailableLoadouts=Ignored",
            "[WeaponSystem1StrikeERAM]",
            "AvailableLoadouts=NotThisSection",
        };
        Check(LoadoutMergeRules.OwnList(patch) == "AirToAir, StrikeERAM ,StrikeBarracuda", "the [WeaponSystems] line, comment cut, first occurrence");
        Check(LoadoutMergeRules.OwnList(new[] { "[General]", "AvailableLoadouts=X" }) == null, "a list outside [WeaponSystems] is not a loadout list");
        Check(LoadoutMergeRules.OwnList(new[] { "[weaponsystems]", "availableloadouts = A,B" }) == "A,B", "section and key ignore case");
        Check(LoadoutMergeRules.OwnList(null) == null, "no file");
        // dk_mh-60r, 19 Dec 2026 PC run: an #!alias stand-in that sets its own
        // narrower list. The game uses that list; the parent's (usn_mh-60r,
        // with MNO's SEST_REDBACK etc.) must not be added to it.
        string[] dk = { "#!alias aircraft/usn_mh-60r.ini", "[General]", "Name=MH-60R Seahawk", "[WeaponSystems]", "AvailableLoadouts=ASW,ASWLongRange,ASWPatrol,Anti-shipEarly" };
        var dkLists = LoadoutMergeRules.ListsFor(Array.Empty<string[]>(), dk, Array.Empty<string[]>());
        Check(dkLists.SequenceEqual(new[] { "ASW,ASWLongRange,ASWPatrol,Anti-shipEarly" }), "an alias file offers its own list only, not its target's");
        var dkData = Aircraft("ASW,ASWLongRange,ASWPatrol,Anti-shipEarly", "ASW", "ASWLongRange", "ASWPatrol", "Anti-shipEarly", "SEST_REDBACK", "AntiShip");
        Check(LoadoutMergeRules.Apply(dkData, dkLists, out var dkAdded, out var dkRefused) == null && dkAdded.Count == 0 && dkRefused == 0
            && dkData["WeaponSystems"]["AvailableLoadouts"] == "ASW,ASWLongRange,ASWPatrol,Anti-shipEarly", "the alias keeps its own list though the parent's sections (SEST_REDBACK) are there");
        var order = LoadoutMergeRules.ListsFor(new[] { new[] { "[WeaponSystems]", "AvailableLoadouts=P1" }, new[] { "[General]" }, new[] { "[WeaponSystems]", "AvailableLoadouts=P2" } },
            new[] { "[WeaponSystems]", "AvailableLoadouts=Base" }, new[] { new[] { "[WeaponSystems]", "AvailableLoadouts=Pre" }, null });
        Check(order.SequenceEqual(new[] { "P1", "P2", "Base", "Pre" }), "patches top first, then the file, then prepends; files without a list skipped: " + string.Join("|", order));
        Check(LoadoutMergeRules.ListsFor(null, null, null).Count == 0, "nothing read, nothing offered");
        Check(LoadoutMergeRules.Names("A, b ,,B,C // D").SequenceEqual(new[] { "A", "b", "C" }), "names: trimmed, empties and case duplicates out, comment cut");
        var sections = LoadoutMergeRules.LoadoutsWithSections(new[] { "General", "WeaponSystems", "WeaponSystem1", "WeaponSystem1Strike", "WeaponSystem12StrikeERAM", "weaponsystem2aam" });
        Check(sections.SetEquals(new[] { "Strike", "StrikeERAM", "aam" }) && sections.Contains("AAM"), "loads with [WeaponSystem<N><name>] sections, ignoring case; the bare [WeaponSystem1] and [WeaponSystems] are not loads");

        // F-16CM, 19 Dec 2026: FAMM's patch (above Extras') wins the key with
        // the stock list plus its loads; MNO's whole file (SEST F16CM JATM)
        // lists MNO's; Extras adds the X-68A.
        string famm = "AirToAir,AirToAirLongRange,Strike,StrikeERAM,StrikeERAMHeavy,StrikeBarracuda,StrikeBarracudaHeavy";
        string extras = "AirToAir,AirToAirLongRange,Strike,AirToAirStandoff";
        string mno = "AirToAir,AirToAirLongRange,Strike,SEST_F16_Intercept260,SEST_F16_MALICE,SEST_REDBACK";
        var f16 = Aircraft(famm, "AirToAir", "AirToAirLongRange", "Strike", "StrikeERAM", "StrikeERAMHeavy", "StrikeBarracuda", "StrikeBarracudaHeavy",
            "AirToAirStandoff", "SEST_F16_Intercept260", "SEST_F16_MALICE", "SEST_REDBACK");
        string merged = LoadoutMergeRules.Apply(f16, new[] { famm, extras, mno }, out var added, out var refused);
        Check(merged == famm + ",AirToAirStandoff,SEST_F16_Intercept260,SEST_F16_MALICE,SEST_REDBACK", "game's list first in its order, then the others' new loads in list order: " + merged);
        Check(f16["WeaponSystems"]["AvailableLoadouts"] == merged, "written back into the game's data");
        Check(added.SequenceEqual(new[] { "AirToAirStandoff", "SEST_F16_Intercept260", "SEST_F16_MALICE", "SEST_REDBACK" }) && refused == 0, "added names reported, no list refused");
        Check(LoadoutMergeRules.Apply(f16, new[] { famm, extras, mno }, out added, out _) == null && added.Count == 0, "a second pass adds nothing (a cache hit or a reload is harmless)");

        // Super Hornet: MNO's patch wins; Extras' list names loads whose
        // sections only exist while Extras is ticked.
        string mnoHornet = "AirToAir,MH_Strike,SEST_MaliceBlockIII";
        string extrasHornet = "AirToAir,StrikeBarracuda,StrikeERAM";
        var withExtras = Aircraft(mnoHornet, "AirToAir", "MH_Strike", "SEST_MaliceBlockIII", "StrikeBarracuda", "StrikeERAM");
        Check(LoadoutMergeRules.Apply(withExtras, new[] { mnoHornet, extrasHornet }, out _, out _) == mnoHornet + ",StrikeBarracuda,StrikeERAM", "Extras ticked: its loads join MNO's");
        var withoutExtras = Aircraft(mnoHornet, "AirToAir", "MH_Strike", "SEST_MaliceBlockIII");
        Check(LoadoutMergeRules.Apply(withoutExtras, new[] { mnoHornet, extrasHornet }, out added, out refused) == null && added.Count == 0
            && refused == 1 && withoutExtras["WeaponSystems"]["AvailableLoadouts"] == mnoHornet,
            "a list naming loads with no section (its mod is not ticked) is left out and the list stays the game's, untouched");

        // ADM-160-N MALD-N, 19 Dec 2026 (MNO alone): its patch repeats US Naval
        // Aviation's Super Hornet list (Default, AirToAir, ...) plus its two
        // decoy loads, whose sections name that jet's stations 3/4/19-22. MNO
        // flies U.S. Navy 2027's airframe, which has none of those names, so
        // the whole list stays out, decoy loads included (MNO's own
        // MNO_*_MALDN fits carry the MALD-N on this airframe).
        string mnoBlock3 = "MurderHornetCAP,MH_SEAD2,MNO_FA18F3C_MALDN,Tanker,Empty";
        string maldn = "Default,Empty,AirToAir,Strike,SEAD,Tanker,DecoyMALDN,SEADMALDN";
        var block3 = Aircraft(mnoBlock3, "MurderHornetCAP", "MH_SEAD2", "MNO_FA18F3C_MALDN", "Tanker", "Empty", "DecoyMALDN", "SEADMALDN");
        Check(LoadoutMergeRules.Apply(block3, new[] { mnoBlock3, maldn }, out added, out refused) == null && added.Count == 0 && refused == 1
            && block3["WeaponSystems"]["AvailableLoadouts"] == mnoBlock3,
            "a list written for another version of the jet adds nothing, even its loads that have sections here");

        // One fitting list still adds when another is refused, and a refused
        // list adds none of its names (not even the fitting ones).
        var mixed = Aircraft("A", "A", "B", "C");
        Check(LoadoutMergeRules.Apply(mixed, new[] { "A,B,Z", "A,C" }, out added, out refused) == "A,C" && refused == 1 && added.SequenceEqual(new[] { "C" }),
            "list A,B,Z refused whole (Z has no section), list A,C taken");

        // Tu-95MS under Pacific 2027: the game's list already offers ASW,
        // which has no section; the base list repeating ASW is not counted
        // against it, so its CAS and StrikePrecision come back.
        var tu95 = Aircraft("ASW,LandAttack", "LandAttack", "StrikePrecision", "CAS");
        Check(LoadoutMergeRules.Apply(tu95, new[] { "ASW,LandAttack", "ASW,StrikePrecision,CAS" }, out _, out refused) == "ASW,LandAttack,StrikePrecision,CAS" && refused == 0,
            "a name already on the game's list does not make a list unfit");

        // Growler 2020: Pacific 2027's fix patch replaced MNO's list with EW.
        string p2027 = "EW";
        string mnoGrowler = "SEST_MaliceNGJ,SEST_NGJLongRange,SEST_SEAD88C";
        var growler = Aircraft(p2027, "EW", "SEST_MaliceNGJ", "SEST_NGJLongRange", "SEST_SEAD88C");
        Check(LoadoutMergeRules.Apply(growler, new[] { p2027, mnoGrowler }, out _, out _) == "EW,SEST_MaliceNGJ,SEST_NGJLongRange,SEST_SEAD88C", "MNO's Growler loads come back beside Pacific 2027's");

        Check(LoadoutMergeRules.Apply(Aircraft("A,B", "A", "B"), new[] { "a, B" }, out _, out _) == null, "same names in other case: nothing to add");
        var noList = new Dictionary<string, Dictionary<string, string>> { ["WeaponSystems"] = new Dictionary<string, string> { ["NumberOfWeaponSystems"] = "1" } };
        Check(LoadoutMergeRules.Apply(noList, new[] { "A" }, out _, out _) == null && !noList["WeaponSystems"].ContainsKey("AvailableLoadouts"), "an aircraft with no list gets none");
        Check(LoadoutMergeRules.Apply(new Dictionary<string, Dictionary<string, string>>(), new[] { "A" }, out _, out _) == null, "no [WeaponSystems]: nothing");
        var oddCase = new Dictionary<string, Dictionary<string, string>>
        {
            ["weaponsystems"] = new Dictionary<string, string> { ["availableloadouts"] = "A" },
            ["WeaponSystem1B"] = new Dictionary<string, string>(),
        };
        Check(LoadoutMergeRules.Apply(oddCase, new[] { "B" }, out _, out _) == "A,B" && oddCase["weaponsystems"]["availableloadouts"] == "A,B", "section and key found ignoring case, written under the game's own spelling");
        Check(LoadoutMergeRules.Merge("X", null, null, out _, out _) == "X", "no other lists");

        Check(LoadoutMergeRules.IsAircraftFile("C:\\Steam\\workshop\\content\\1286220\\3849057685\\aircraft\\usn_fa-18e.ini"), "a Workshop aircraft file");
        Check(LoadoutMergeRules.IsAircraftFile("D:/Sea Power/Sea Power_Data/StreamingAssets/original/aircraft/usn_f-14a.ini"), "the game's own aircraft");
        Check(!LoadoutMergeRules.IsAircraftFile("C:/m/3849057685/aircraft_overwrite/usn_fa-18e_SEST_review.ini"), "a patch folder is not the aircraft folder");
        Check(!LoadoutMergeRules.IsAircraftFile("C:/m/x/vessels/usn_cvn.ini") && !LoadoutMergeRules.IsAircraftFile("C:/m/x/aircraft/readme.txt")
            && !LoadoutMergeRules.IsAircraftFile(null) && !LoadoutMergeRules.IsAircraftFile("aircraft.ini"), "anything else is not");
    }

    static void Native(Assembly rt, Assembly game)
    {
        var merge = rt.GetType("Sest.RuntimeFixes.LoadoutMerge", true);
        var open = (MethodInfo)merge.GetMethod("Target", All).Invoke(null, new object[] { game });
        Check(open.DeclaringType.FullName == "SeaPower.IniHandler" && open.Name == "open" && !open.IsStatic, "target is the instance method SeaPower.IniHandler.open");
        var ps = open.GetParameters();
        Check(ps.Length == 6 && ps[0].ParameterType == typeof(string) && ps.Skip(1).All(p => p.ParameterType == typeof(bool)) && ps[5].Name == "applyModifiers",
            "open(string path, bool useCaching, bool usePersistentPath, bool errorOnMissingFile, bool forceDisk, bool applyModifiers)");
        merge.GetMethod("Bind", All).Invoke(null, new object[] { game });
        foreach (string name in new[] { "getData", "getFilePath", "modifierFilePaths", "handlerCache" })
            Check(merge.GetField(name, All).GetValue(null) != null, "bound: " + name);
        var ini = game.GetType("SeaPower.IniHandler", true);
        var field = ini.GetField("_filePath", All);
        Check(field != null && !field.IsStatic && field.FieldType == typeof(string), "IniHandler._filePath, the field the postfix's ____filePath takes");
        var cache = ini.GetField("_cacheWithoutExtension", All);
        Check(cache != null && cache.IsStatic && typeof(System.Collections.IDictionary).IsAssignableFrom(cache.FieldType), "IniHandler._cacheWithoutExtension, the handlers swept at start");
        var mfp = (MethodInfo)merge.GetField("modifierFilePaths", All).GetValue(null);
        Check(mfp.IsStatic && mfp.GetParameters().Length == 3 && mfp.GetParameters()[1].IsOut && mfp.GetParameters()[2].IsOut, "GetModifierFilePaths(string, out extend, out prepend), static");
        var reset = ini.GetMethod("invalidateModifierRegistry", All);
        Check(reset != null && reset.IsStatic && reset.GetParameters().Length == 0, "IniHandler.invalidateModifierRegistry(): the merge's results are dropped with the registry");
        foreach (string gone in new[] { "aliasFiles", "fileManager", "getFile" })
            Check(merge.GetField(gone, All) == null, "no alias-target lookup any more: " + gone);
        // The postfix's parameters are ones Harmony can fill from open.
        var opened = merge.GetMethod("Opened", All);
        var names = opened.GetParameters().Select(p => p.Name).ToArray();
        Check(names.SequenceEqual(new[] { "__instance", "applyModifiers", "____filePath" }), "postfix (object __instance, bool applyModifiers, string ____filePath)");
        Check(opened.GetParameters()[1].ParameterType == typeof(bool) && ps.Any(p => p.Name == "applyModifiers"), "applyModifiers matches open's parameter by name");
        var resetHook = merge.GetMethod("Reset", All);
        Check(resetHook != null && resetHook.IsStatic && resetHook.GetParameters().Length == 0, "Reset postfix takes nothing");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        Native(rt, game);
        string sha;
        using (var h = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(game.Location))).Replace("-", "").ToLowerInvariant();
        Console.WriteLine("Loadout merge: " + checks + " checks passed (rules on the 19 Dec 2026 F-16CM, Super Hornet and Growler cases; the game's IniHandler.open, "
            + "GetModifierFilePaths and caches on Seapower-Scripts " + sha.Substring(0, 8) + "); no Unity, no PC gameplay claim.");
    }
}
