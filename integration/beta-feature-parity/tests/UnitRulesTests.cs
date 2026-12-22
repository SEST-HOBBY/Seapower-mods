using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// MNO unit rules (UnitRules.cs): the rules (UnitRulesRules) on the shipped
// rule file (UnitRulesData.g.cs, from integration/unit-rules/rules.json) and
// on the cases the build-time tool pins (tools/tests/test_unit_rules.py): an
// author's own key stays, a magazine-fed launcher and a gun are left alone,
// the game's own units are left alone, and so is a hull out of service before
// the year a rule names (the reload rule names none: hulls of every era);
// then the game: the IniHandler.open postfix shares the loadout merge's target,
// get_Data, getFilePath, _filePath, _cacheWithoutExtension and
// invalidateModifierRegistry bind on the assembly given. Args: flat
// references, candidate SEST.RuntimeFixes.dll. No Unity: whether a supply ship
// reloads a hull MNO never shipped a file for is the PC test's.
static class UnitRulesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static Dictionary<string, Dictionary<string, string>> Hull()
    {
        return new Dictionary<string, Dictionary<string, string>>
        {
            ["General"] = new Dictionary<string, string> { ["Type"] = "Frigate" },
            ["WeaponSystems"] = new Dictionary<string, string> { ["NumberOfWeaponSystems"] = "5", ["Ammunition1"] = "x" },
            ["WeaponSystem1"] = new Dictionary<string, string> { ["Type"] = "Missile", ["Ammunition"] = "usn_rim-162" },
            ["WeaponSystem2"] = new Dictionary<string, string> { ["Ammunition"] = "usn_rgm-84", ["ReloadableWithoutMagazine"] = "False" },
            ["WeaponSystem3"] = new Dictionary<string, string> { ["Ammunition"] = "usn_mk46", ["AssociatedMagazine"] = "TorpedoMagazine" },
            ["WeaponSystem4"] = new Dictionary<string, string> { ["Type"] = "Gun" },
            ["WeaponSystem5AntiShip"] = new Dictionary<string, string> { ["Ammunition2"] = "nsm" },
            ["WeaponSystem6"] = new Dictionary<string, string> { ["Ammunition"] = "  " },
        };
    }

    static void Rules()
    {
        UnitRule[] shipped = UnitRulesData.Rules();
        Check(UnitRulesData.Format == "mno-unit-rules/1" && UnitRulesData.RulesSha256.Length == 64, "generated from a mno-unit-rules/1 file");
        UnitRule reload = shipped.Single(r => r.Id == "reload-at-sea");
        Check(reload.Folder == "vessels" && reload.SkipSuffix == "_variants" && reload.InServiceFrom == 0 && !reload.GameUnits, "reload rule: vessels of every era, not the game's own");

        var hull = Hull();
        List<string> changed = UnitRulesRules.Apply(hull, reload);
        Check(changed.SequenceEqual(new[] { "WeaponSystem1", "WeaponSystem5AntiShip" }), "bare launchers only: " + string.Join(",", changed));
        Check(hull["WeaponSystem1"]["ReloadableWithoutMagazine"] == "True", "the flag is set");
        Check(hull["WeaponSystem2"]["ReloadableWithoutMagazine"] == "False", "an author's False stays");
        Check(!hull["WeaponSystem3"].ContainsKey("ReloadableWithoutMagazine"), "a magazine-fed launcher is left alone");
        Check(!hull["WeaponSystem4"].ContainsKey("ReloadableWithoutMagazine") && !hull["WeaponSystem6"].ContainsKey("ReloadableWithoutMagazine"), "no ammunition, no flag");
        Check(!hull["WeaponSystems"].ContainsKey("ReloadableWithoutMagazine"), "[WeaponSystems] is not a launcher");
        Check(UnitRulesRules.Apply(hull, reload).Count == 0, "applying twice changes nothing (a cached or reread file)");
        var oddCase = new Dictionary<string, Dictionary<string, string>> { ["weaponsystem1"] = new Dictionary<string, string> { ["ammunition"] = "a", ["reloadablewithoutmagazine"] = "false" } };
        Check(UnitRulesRules.Apply(oddCase, reload).Count == 0 && oddCase["weaponsystem1"].Count == 2, "an author's key in other case stays");

        Check(UnitRulesRules.IsUnitFile(reload, "C:\\Steam\\steamapps\\workshop\\content\\1286220\\3567256221\\vessels\\fr_ffg_floréal.ini"), "a Workshop hull");
        Check(!UnitRulesRules.IsUnitFile(reload, "C:/m/3567256221/vessels/fr_ffg_floréal_variants.ini"), "a variants table is not a hull");
        Check(!UnitRulesRules.IsUnitFile(reload, "C:/m/x/vessels_overwrite/fr_ffg_x_SEST.ini") && !UnitRulesRules.IsUnitFile(reload, "C:/m/x/aircraft/usn_fa-18e.ini")
            && !UnitRulesRules.IsUnitFile(reload, "C:/m/x/vessels/readme.txt") && !UnitRulesRules.IsUnitFile(reload, null) && !UnitRulesRules.IsUnitFile(reload, "vessels.ini"), "anything else is not");

        string game = "D:/Steam/steamapps/common/Sea Power/Sea Power_Data/StreamingAssets/original/vessels/usn_ffg_7.ini";
        string mod = "C:/Steam/steamapps/workshop/content/1286220/3567256221/vessels/fr_ffg_lafayette.ini";
        Check(UnitRulesRules.OutOfScope(reload, game, null) == "the game's own unit", "the game's own hulls keep the developers' calibration");
        Check(UnitRulesRules.OutOfScope(reload, mod, null) == null, "an undated mod hull is taken as current");
        Check(UnitRulesRules.OutOfScope(reload, mod, 2040) == null && UnitRulesRules.OutOfScope(reload, mod, 1985) == null && UnitRulesRules.OutOfScope(reload, mod, 1961) == null,
            "the reload rule has no era line: a hull retired in 1985 or 1961 is reached");
        // A rule that does name a year (none shipped today) still stops there.
        var dated = new UnitRule("dated", "a rule with an era line", "vessels", "_variants", 1990, false,
            new[] { "WeaponSystem\\d+" }, new string[0], new[] { "Ammunition\\d*" }, new[] { "AssociatedMagazine" }, new[] { "ReloadableWithoutMagazine", "True" });
        Check(UnitRulesRules.OutOfScope(dated, mod, null) == null && UnitRulesRules.OutOfScope(dated, mod, 2040) == null && UnitRulesRules.OutOfScope(dated, mod, 1990) == null,
            "a dated rule: undated hulls and hulls in service in that year or later are in");
        Check(UnitRulesRules.OutOfScope(dated, mod, 1985) == "out of service by 1985", "a dated rule: retired before its year, left alone");
        Check(UnitRulesRules.OutOfScope(dated, game, null) == "the game's own unit", "a dated rule: the game's own hulls first");

        // Deck lists: SEST Cross-Deck's patch sits on top with the list it was
        // built from; the author's v2 adds a type the patch never saw.
        UnitRule decks = shipped.Single(r => r.Id == "deck-lists-add-up");
        Check(decks.IsList && decks.ListSection == "FlightDeck" && decks.ListKey == "AircraftSupported" && decks.GameUnits && decks.InServiceFrom == 0, "deck rule: [FlightDeck] AircraftSupported on every hull");
        Check(UnitRulesRules.Apply(Hull(), decks).Count == 0, "a list rule sets no keys");
        string[] stub = { "#!extend vessels/jmsdf_dd_maya.ini", "# AircraftSupported=commented", "[FlightDeck]", "AircraftSupported=jmsdf_sh-60k, usn_mh-60r ,ran_S-70B-2_Seahawk // Cross-Deck", "AircraftSupported=ignored" };
        string[] author = { "[General]", "AircraftSupported=not this section", "[flightdeck]", "aircraftsupported=jmsdf_sh-60k,usn_mh-60r,jmsdf_sh-60l" };
        Check(UnitRulesRules.OwnValue(stub, "FlightDeck", "AircraftSupported") == "jmsdf_sh-60k, usn_mh-60r ,ran_S-70B-2_Seahawk", "first value in the section, comment cut, directive skipped");
        Check(UnitRulesRules.OwnValue(author, "FlightDeck", "AircraftSupported") == "jmsdf_sh-60k,usn_mh-60r,jmsdf_sh-60l", "section and key ignore case");
        Check(UnitRulesRules.OwnValue(new[] { "[FlightDeck]", "NumberOfElevators=1" }, "FlightDeck", "AircraftSupported") == null && UnitRulesRules.OwnValue(null, "a", "b") == null, "no list");
        List<string> lists = UnitRulesRules.ListsFor(new[] { stub }, author, null, "FlightDeck", "AircraftSupported");
        Check(lists.Count == 2, "patch, then the winning file");
        var maya = new Dictionary<string, Dictionary<string, string>> { ["FlightDeck"] = new Dictionary<string, string> { ["AircraftSupported"] = "jmsdf_sh-60k, usn_mh-60r ,ran_S-70B-2_Seahawk" } };
        string merged = UnitRulesRules.MergeList(maya, decks, lists, out List<string> added);
        Check(merged == "jmsdf_sh-60k,usn_mh-60r,ran_S-70B-2_Seahawk,jmsdf_sh-60l" && added.SequenceEqual(new[] { "jmsdf_sh-60l" }), "the game's list kept in order, the author's new type added: " + merged);
        Check(UnitRulesRules.MergeList(maya, decks, lists, out _) == null, "merging again changes nothing");
        var open = new Dictionary<string, Dictionary<string, string>> { ["FlightDeck"] = new Dictionary<string, string> { ["NumberOfElevators"] = "1" } };
        Check(UnitRulesRules.MergeList(open, decks, new[] { "usn_mh-60r" }, out _) == null && !open["FlightDeck"].ContainsKey("AircraftSupported"), "a deck that takes anything stays open");
        Check(UnitRulesRules.MergeList(maya, reload, lists, out _) == null, "a key rule merges no list");

        string[] variants = { "[Default]", "ServiceDate=1972|1989 // first fit", "[Late]", "ServiceDate = 1990 | 2004", "; ServiceDate=1900|2099", "[Bad]", "ServiceDate=soon" };
        Check(UnitRulesRules.ServiceEnd(variants) == 2004, "the last year any variant serves; comments and junk ignored");
        Check(UnitRulesRules.ServiceEnd(new[] { "[Default]", "Nation=France" }) == null && UnitRulesRules.ServiceEnd(null) == null, "undated");
    }

    static void Native(Assembly rt, Assembly game)
    {
        var unitRules = rt.GetType("Sest.RuntimeFixes.UnitRules", true);
        var merge = rt.GetType("Sest.RuntimeFixes.LoadoutMerge", true);
        var open = (MethodInfo)merge.GetMethod("Target", All).Invoke(null, new object[] { game });
        Check(open.DeclaringType.FullName == "SeaPower.IniHandler" && open.Name == "open", "same target as the loadout merge: SeaPower.IniHandler.open");
        unitRules.GetMethod("Bind", All).Invoke(null, new object[] { game });
        foreach (string name in new[] { "getData", "getFilePath", "handlerCache", "modifierFilePaths" })
            Check(unitRules.GetField(name, All).GetValue(null) != null, "bound: " + name);
        var ini = game.GetType("SeaPower.IniHandler", true);
        var field = ini.GetField("_filePath", All);
        Check(field != null && !field.IsStatic && field.FieldType == typeof(string), "IniHandler._filePath, the field the postfix's ____filePath takes");
        var reset = ini.GetMethod("invalidateModifierRegistry", All);
        Check(reset != null && reset.IsStatic && reset.GetParameters().Length == 0, "invalidateModifierRegistry(): scope answers are dropped with the registry");
        var opened = unitRules.GetMethod("Opened", All);
        Check(opened.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "__instance", "applyModifiers", "____filePath" }), "postfix (object __instance, bool applyModifiers, string ____filePath)");
        Check(open.GetParameters().Any(p => p.Name == "applyModifiers" && p.ParameterType == typeof(bool)), "applyModifiers matches open's parameter by name");
        Check(unitRules.GetField("HarmonyId", All).GetValue(null) as string != merge.GetField("HarmonyId", All).GetValue(null) as string, "its own Harmony id: unpatching one leaves the other");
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
        Console.WriteLine("Unit rules: " + checks + " checks passed (reload-at-sea on bare, author-set, magazine-fed and out-of-scope launchers; deck lists after an author's update; "
            + "the game's IniHandler.open, get_Data, getFilePath, GetModifierFilePaths and caches on Seapower-Scripts " + sha.Substring(0, 8) + "); no Unity, no PC gameplay claim.");
    }
}
