using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// Generated forces (GeneratedForces.cs): the rules (GeneratedForcesRules:
// force groups, years in service, sides, what a slot's keys ask for, the
// bounded draw, and a whole mission's sections), then the game. Premises read
// from its code: DynamicUnitGeneration.ApplyStandalone takes the mission file
// first and is called on the mission-load path; the generator reads the keys
// MNO writes and matches "type,variant"; the editor's Campaign Values keep
// keys that start with DynamicGeneration. Then the bindings on the assembly
// given and a unit read from a SimpleObjectParameters built here. With a
// census file and the built missions (optional args 3 to 5), the lists in
// every mission MNO ships are worked out again here and must match what the
// Python builder wrote: the two implementations are kept in step on the real
// units. Alternate history: a unit of a mod the rules name, told by its name
// or by the folder of the file the game read, is drawn only where a slot
// asks; the game keeps that file's path (SimpleObjectParameters._ini,
// IniHandler._filePath) on both builds. Args: flat references, candidate SEST.RuntimeFixes.dll, [census
// from forces.py census --dump, build-report.json, missions folder].
// No Unity: what a start draws and how it plays is the PC test's.
static class GeneratedForcesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static ForceUnit Unit(string name, string kind = "Vessel", string roles = "AAW", string variants = "Variant1~US~2000~0",
        bool civilian = false, bool hidden = false, double displacement = 0, string loadouts = "")
    {
        var u = new ForceUnit { Name = name, Kind = kind, Civilian = civilian, Hidden = hidden, Displacement = displacement };
        foreach (string r in roles.Split(',').Where(r => r.Length > 0)) u.Roles.Add(r);
        foreach (string l in loadouts.Split(',').Where(l => l.Length > 0)) u.Loadouts.Add(l);
        foreach (string v in variants.Split('|').Where(v => v.Length > 0))
        {
            string[] p = v.Split('~');
            u.Variants.Add(new ForceVariant(p[0], p[1], int.Parse(p[2]), int.Parse(p[3])));
        }
        return u;
    }

    static string Sha1Order(string salt, string name)
    {
        using (var sha = SHA1.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(salt + "|" + name.ToLowerInvariant()))).Replace("-", "").ToLowerInvariant();
    }

    static void Rules()
    {
        ForceRules R = GeneratedForcesData.Rules();
        Check(GeneratedForcesData.Format == "mno-force-rules/2" && R.Groups.Length >= 20 && R.Sides.Length >= 20 && R.Hints.Length >= 100, "the rules are there");
        Check(R.Groups.Select(g => g.Name.ToLowerInvariant()).Distinct().Count() == R.Groups.Length && R.Group("same") == null, "group names are unique and none is Same");

        Check(ForceRules.Fits("civ_ms_roro_b_armed", "*_armed") && !ForceRules.Fits("civ_ms_roro_b", "*_armed") && ForceRules.Fits("USN_CVN_68", "usn_cv?_6*")
            && ForceRules.Fits("abc", "abc") && !ForceRules.Fits("abcd", "abc") && ForceRules.Fits("Project 2498 Zyetseth Class Assault Vessel", "*assault*") && ForceRules.Fits("", "*"),
            "file-name patterns, case ignored");

        Check(R.GroupsOf(Unit("ddg", roles: "AAW,ASuW"))[0] == "AirDefenceShip" && R.GroupsOf(Unit("ff", roles: "ASW")).Contains("Escort")
            && R.GroupsOf(Unit("cvn", roles: "Carrier,AAW"))[0] == "Carrier" && R.GroupsOf(Unit("ssn", "Submarine", "SSN")).Contains("AttackSubmarine"),
            "a role puts a unit in its group, the most particular first");
        foreach (string never in R.Never) Check(R.GroupsOf(Unit("x", roles: never + ",AAW")).Count == 0, "scenery and targets are in no group: " + never);
        Check(R.GroupsOf(Unit("ddg", hidden: true)).Count == 0, "a unit hidden in the editor is never drawn");
        Check(R.GroupsOf(Unit("civ_ms_bulk", roles: "Merchant", civilian: true, displacement: 30000)).Contains("Merchant")
            && !R.GroupsOf(Unit("civ_fv_dhow", roles: "SmallCivilian", civilian: true, displacement: 80)).Contains("Merchant")
            && !R.GroupsOf(Unit("civ_ms_roro_b_armed", roles: "Merchant", civilian: true, displacement: 6000)).Contains("Merchant"),
            "merchants by size, and never the armed ones");
        Check(R.GroupsOf(Unit("odd", roles: "StrategicBomber")).Count == 0, "a role the game does not know counts for nothing");

        var a = Unit("a", variants: "Variant1~US~1991~2020");
        Check(!R.InService(a, a.Variants[0], 1990) && R.InService(a, a.Variants[0], 2020) && !R.InService(a, a.Variants[0], 2021), "in service between its years");
        int life = R.LifeYears["Vessel"];
        var old = Unit("a", variants: "Variant1~US~1960~0");
        Check(R.InService(old, old.Variants[0], 1960 + life) && !R.InService(old, old.Variants[0], 1961 + life), "no last year: an assumed service life");
        var fresh = Unit("mod_new_ship", variants: "Variant1~US~0~0");
        Check(R.InService(fresh, fresh.Variants[0], R.UndatedFrom) && !R.InService(fresh, fresh.Variants[0], R.UndatedFrom - 1), "no years at all: a present-day unit");
        ForceHint hint = R.Hints.First(h => h.First != 0 && h.Last != 0 && !h.Pattern.Contains("*") && !h.Pattern.Contains("?"));
        var bare = Unit(hint.Pattern, variants: "Variant1~US~0~0");
        R.YearsOf(bare, bare.Variants[0], out int e1, out int x1);
        var dated = Unit(hint.Pattern, variants: "Variant1~US~" + (hint.First + 3) + "~" + (hint.Last - 3));
        R.YearsOf(dated, dated.Variants[0], out int e2, out int x2);
        Check(e1 == hint.First && x1 == hint.Last && e2 == hint.First + 3 && x2 == hint.Last - 3, "a hint fills only what the author left out");
        var cruiser = Unit("old_cruiser", variants: "Variant1~Soviet~1952~1989|Variant2~Soviet~1954~1991|Variant3~Soviet~0~0");
        R.YearsOf(cruiser, cruiser.Variants[2], out int e3, out int x3);
        var serving = Unit("serving", variants: "Variant1~US~2012~0|Variant2~US~0~0");
        R.YearsOf(serving, serving.Variants[1], out int e4, out int x4);
        Check(e3 == 1952 && x3 == 1991 && !R.InService(cruiser, cruiser.Variants[2], 2028) && e4 == 2012 && x4 == 0, "an undated name in a dated class takes the class's years");

        Check(R.Side(new[] { "Russia" }).Contains("Soviet") && R.Side(new[] { "Soviet" }).Contains("Russia"), "Russia takes in units still registered as Soviet");
        Check(R.Side(new[] { "Atlantis" }).SequenceEqual(new[] { "Atlantis" }), "a nation in no list is its own side");
        var joined = R.Side(new[] { "Taiwan", " United States" });
        Check(joined.Contains("US") && joined.Contains("RoC"), "several names join");

        var units = new List<ForceUnit>
        {
            Unit("us_ddg_new", variants: "Variant1~US~2010~0|Variant2~US~2015~0"),
            Unit("us_ddg_old", variants: "Variant1~US~1960~1990"),
            Unit("ru_ddg", variants: "Variant1~Soviet~1985~0|Variant2~Russia~2012~0"),
            Unit("roc_ffg", roles: "ASW", variants: "Variant1~RoC~1996~0"),
            Unit("us_f18", "Aircraft", "Fighter,Bomber", "Squadron1~US~1999~0", loadouts: "AirToAir,AntiShip"),
            Unit("us_f22", "Aircraft", "Fighter", "Squadron1~US~2005~0", loadouts: "AirToAir"),
            Unit("big", displacement: 9000), Unit("small", displacement: 500),
        };
        ForceRequest Ask(string kind, string groups, string side, int year, string loadout = "")
        {
            return new ForceRequest { Kind = kind, Groups = groups.Split('|').ToList(), Nations = side.Length > 0 ? R.Side(side.Split(',')) : new List<string>(), Year = year, Loadout = loadout };
        }
        string us = ForceRules.Selectors(R.Eligible(units, Ask("Vessel", "Escort", "United States", 2028)));
        Check(us == "big,Variant1|small,Variant1|us_ddg_new,Variant1|us_ddg_new,Variant2", "group, side and year: " + us);
        Check(ForceRules.Selectors(R.Eligible(units, Ask("Vessel", "Escort", "Russia", 2028))) == "ru_ddg,Variant2"
            && ForceRules.Selectors(R.Eligible(units, Ask("Vessel", "Escort", "Russia", 2020))) == "ru_ddg,Variant1|ru_ddg,Variant2",
            "the 1985 Soviet name is past its service life in 2028, not in 2020");
        Check(ForceRules.Selectors(R.Eligible(units, Ask("Aircraft", "Fighter", "", 2028, "AntiShip"))) == "us_f18,Squadron1", "an aircraft needs the slot's loadout");

        string why;
        ForceRequest same = R.Request(units, "Taskforce2Vessel3", new Dictionary<string, string> { { "Type", "big" }, { "VariantReference", "Variant1" }, { "DynamicGenerationMnoForce", "Same" } }, 2028, out why);
        var like = new HashSet<string>(R.Eligible(units, same).Select(p => p.Unit.Name));
        Check(why == null && like.Contains("big") && like.Contains("us_ddg_new") && !like.Contains("small") && !like.Contains("ru_ddg"), "Same keeps to the placed unit's side and to ships of like size");
        ForceRequest typed = R.Request(units, "Taskforce1Aircraft1", new Dictionary<string, string> { { "type", "us_f22" }, { "LoadoutVariant", "AirToAir" },
            { "dynamicgenerationmnoforce", "Fighter | StrikeAircraft" }, { "DynamicGenerationMnoNations", "Any" }, { "DynamicGenerationMnoYear", "2010" } }, 2028, out why);
        Check(why == null && typed.Kind == "Aircraft" && typed.Groups.SequenceEqual(new[] { "Fighter", "StrikeAircraft" }) && typed.Nations.Count == 0 && typed.Year == 2010 && typed.Loadout == "AirToAir",
            "a request reads the keys typed in the editor, whatever their case");
        foreach (var bad in new[]
        {
            new[] { "Taskforce1Vessel1", "Type=big", "no DynamicGenerationMnoForce" },
            new[] { "Taskforce1LandUnit1", "DynamicGenerationMnoForce=Escort", "not a ship" },
            new[] { "Taskforce1Vessel1", "Type=big|DynamicGenerationMnoForce=Battleship", "unknown force group" },
            new[] { "Taskforce1Vessel1", "Type=gone|DynamicGenerationMnoForce=Same", "not installed" },
        })
        {
            var keys = bad[1].Split('|').ToDictionary(p => p.Split('=')[0], p => p.Split('=')[1]);
            Check(R.Request(units, bad[0], keys, 2028, out why) == null && why.Contains(bad[2]), "a request says why it cannot be met: " + bad[2]);
        }
        Check(ForceRules.KindOfSection("NeutralVessel12") == "Vessel" && ForceRules.KindOfSection("taskforce3helicopter2") == "Helicopter" && ForceRules.KindOfSection("Taskforce1Vessel") == null
            && ForceRules.KindOfSection("Trigger4") == null && ForceRules.KindOfSection("TaskforceXAircraft1") == null, "which sections are units of a side");
        Check(ForceRules.MissionYear("2028,5,14", 1999) == 2028 && ForceRules.MissionYear("", 1999) == 1999 && ForceRules.MissionYear("soon", 1999) == 1999, "the mission's year");

        var many = Enumerable.Range(0, 40).Select(i => Unit("ship" + i.ToString("00"), variants: string.Join("|", Enumerable.Range(1, 5).Select(j => "Variant" + j + "~US~" + (2000 + j) + "~0")))).ToList();
        var pairs = R.Eligible(many, Ask("Vessel", "Escort", "", 2028));
        var capped = ForceRules.Capped(pairs, 10, 2, n => Sha1Order("a", n));
        Check(capped.Select(p => p.Unit.Name).Distinct().Count() == 10 && capped.Count == 20 && capped.All(p => p.Variant.Key == "Variant4" || p.Variant.Key == "Variant5"), "a capped list is bounded and keeps the newest names");
        Check(ForceRules.Selectors(capped) == ForceRules.Selectors(ForceRules.Capped(pairs, 10, 2, n => Sha1Order("a", n)))
            && ForceRules.Selectors(capped) != ForceRules.Selectors(ForceRules.Capped(pairs, 10, 2, n => Sha1Order("b", n))) && ForceRules.Capped(pairs, 0, 0, n => n).Count == pairs.Count,
            "the same order gives the same list, another order another, and no cap keeps all");
        var fleet = Enumerable.Range(0, 30).Select(i => Unit("us" + i.ToString("00"))).Concat(Enumerable.Range(0, 3).Select(i => Unit("roc" + i, variants: "Variant1~RoC~2000~0"))).ToList();
        var both = R.Eligible(fleet, Ask("Vessel", "Escort", "Taiwan,United States", 2028));
        var share = new HashSet<string>(R.Shared(both, new[] { "Taiwan", "United States" }, 8, 1, n => Sha1Order("s", n)).Select(p => p.Unit.Name));
        Check(share.Count == 8 && share.Count(n => n.StartsWith("roc")) == 3, "a small navy keeps its share beside a large ally");

        // A mission: three slots ask, one has a roster of its own, one names a
        // unit that is not installed and keeps the list its file gave it.
        Dictionary<string, Dictionary<string, string>> Mission() => new Dictionary<string, Dictionary<string, string>>
        {
            { "Environment", new Dictionary<string, string> { { "Date", "2028,5,14" } } },
            { "Taskforce1Vessel1", new Dictionary<string, string> { { "Type", "us00" }, { "VariantReference", "Variant1" }, { "dynamicgenerationmnoforce", "Same" }, { "DynamicGenerationMinUnits", "2" } } },
            { "Taskforce2Vessel1", new Dictionary<string, string> { { "Type", "roc0" }, { "DynamicGenerationMnoForce", "Escort" }, { "DynamicGenerationMnoNations", "Taiwan,United States" },
                { "DynamicGenerationSlot", "False" }, { "DynamicGenerationAllowedTypes", "stale,Variant9" } } },
            { "Taskforce2Vessel2", new Dictionary<string, string> { { "Type", "roc0" }, { "DynamicGenerationMnoForce", "Escort" }, { "DynamicGenerationRoster", "Taskforce2" } } },
            { "Taskforce2Vessel3", new Dictionary<string, string> { { "Type", "missing" }, { "DynamicGenerationMnoForce", "Same" }, { "DynamicGenerationAllowedTypes", "kept,Variant1" } } },
            { "Taskforce2Vessel4", new Dictionary<string, string> { { "Type", "us01" } } },
            { "Trigger1", new Dictionary<string, string> { { "Name", "Mission exit" } } },
        };
        int reads = 0;
        var mission = Mission();
        List<string> log = ForceRules.Apply(R, mission, () => { reads++; return fleet; }, new Random(7));
        var first = mission["Taskforce1Vessel1"];
        Check(reads == 1 && first["DynamicGenerationSlot"] == "True" && first["DynamicGenerationAllowedTypes"].Split('|').Length == ForceRules.MaxTypes
            && first["DynamicGenerationAllowedTypes"].Split('|').All(s => s.StartsWith("us") && s.EndsWith(",Variant1")) && first["DynamicGenerationMinUnits"] == "2" && first["Type"] == "us00",
            "a slot that asks is given the game's own keys and keeps the rest");
        var second = mission["Taskforce2Vessel1"];
        Check(second["DynamicGenerationSlot"] == "True" && second.Count == 5 && second["DynamicGenerationAllowedTypes"].Split('|').Count(s => s.StartsWith("roc")) == 3
            && second["DynamicGenerationAllowedTypes"].Split('|').Length == ForceRules.MaxTypes, "the keys are replaced, not doubled, and the small navy is in the draw");
        Check(!mission["Taskforce2Vessel2"].ContainsKey("DynamicGenerationSlot") && mission["Taskforce2Vessel3"]["DynamicGenerationAllowedTypes"] == "kept,Variant1"
            && !mission["Taskforce2Vessel3"].ContainsKey("DynamicGenerationSlot") && mission["Taskforce2Vessel4"].Count == 1 && mission["Trigger1"].Count == 1,
            "a slot with its own roster, one nothing fits, and everything that did not ask are left as read");
        Check(log.Count == 5 && log[0].StartsWith("2 of 4 slot(s) set from 33 unit(s) loaded, year 2028") && log.Any(l => l.Contains("roster of its own")) && log.Any(l => l.Contains("not installed")),
            "the log says what was done: " + string.Join(" / ", log));
        var again = Mission();
        ForceRules.Apply(R, again, () => fleet, new Random(7));
        var other = Mission();
        ForceRules.Apply(R, other, () => fleet, new Random(8));
        Check(again["Taskforce1Vessel1"]["DynamicGenerationAllowedTypes"] == first["DynamicGenerationAllowedTypes"]
            && other["Taskforce1Vessel1"]["DynamicGenerationAllowedTypes"] != first["DynamicGenerationAllowedTypes"], "another start draws another list from a long one");
        reads = 0;
        var plain = new Dictionary<string, Dictionary<string, string>> { { "Taskforce1Vessel1", new Dictionary<string, string> { { "Type", "us00" } } } };
        Check(ForceRules.Apply(R, plain, () => { reads++; return fleet; }, new Random(1)).Count == 0 && reads == 0, "a mission that asks for nothing costs nothing");
        Check(log[0].EndsWith("; 0 alternate-history or never-built unit(s) drawn only where a slot asks"), "the log's first line counts the units kept for slots that ask: " + log[0]);
    }

    // Alternate history and never-built units: left out of a draw unless the
    // slot asks. A unit is of a named mod by its name (the build's list, which
    // also covers MNO's own copies of that mod's files) or by where the file
    // the game read lies.
    static void StandIns()
    {
        ForceRules R = GeneratedForcesData.Rules();
        ForceUnit old96 = Unit("roc_ffg_kangding_1996", displacement: 3800, variants: "Variant6~RoC~1996~0");
        ForceUnit old26 = Unit("roc_ffg_kangding_2026", displacement: 3800, variants: "Variant6~RoC~2026~0");
        ForceUnit better = Unit("ROC_ffg_kangding_2016", displacement: 4100, variants: "Variant6~RoC~2015~2016");
        string Draw(int year, ForceUnit like, params ForceUnit[] units) => string.Join(" ", R.Eligible(units,
            new ForceRequest { Kind = "Vessel", Groups = new List<string> { "AirDefenceShip" }, Nations = R.Side(new[] { "Taiwan" }), Year = year, Like = like }).Select(p => p.Unit.Name));
        Check(Draw(2028, null, old96, old26, better) == better.Name && Draw(2005, null, old96, old26, better) == better.Name, "the better Kang Ding model is drawn instead of the two built on another ship's hull, over the class's years");
        Check(Draw(2028, old96, old96, old26, better) == better.Name, "a Same slot placed as the poorer model draws the better one");
        Check(Draw(2028, null, old96, old26) == old96.Name + " " + old26.Name, "without the better model's mod they are drawn as before");
    }

    static void WhatIf()
    {
        ForceRules R = GeneratedForcesData.Rules();
        ForceWhatIfMod mod = R.WhatIfMods.Single(m => m.Id == "3413868677");
        Check(mod.Name == "Red Storm Arsenal" && mod.Units.Count > 100 && mod.Real.Length >= 1 && R.WhatIfUnits.Length >= 5, "the rules name the alternate-history mod, its real units and single never-built units");
        foreach (string seen in new[] { "usn_cgn_virginia_vls_refit", "usn_cgn_alaska_vls", "usn_cg_ticonderogaVLS_early" })
            Check(R.WhatIf(Unit(seen)), "a ship the PC test drew for 2028 is set aside: " + seen);
        string realOne = mod.Units.First(n => mod.Real.Any(p => ForceRules.Fits(n, p)));
        Check(!R.WhatIf(Unit(realOne)) && !R.WhatIf(Unit("usn_ffg_constellation")) && !R.WhatIf(Unit("usn_ddg_arleigh_burke_iia")),
            "a real unit of that mod and units of other mods stay in the draw");
        Check(R.WhatIf(Unit("wp_cv_orel_1991")) && R.WhatIf(Unit("WP_MiG-28")) && !R.WhatIf(Unit("wp_mig-29")), "a never-built or fictional unit is told by its name, case ignored");

        // by the file the game read: the Workshop folder is the mod's id
        ForceUnit At(string name, string path) { ForceUnit u = Unit(name); u.Path = path; return u; }
        int asked = 0;
        R.ModName = root => { asked++; return root.EndsWith("/Red Storm copy") ? " red storm arsenal " : "Another mod"; };
        Check(R.WhatIf(At("rsa_new_cruiser", "D:\\SteamLibrary\\steamapps\\workshop\\content\\1286220\\3413868677\\vessels\\rsa_new_cruiser.ini"))
            && R.WhatIf(At("rsa_new_jet", "/home/deck/.steam/steamapps/workshop/content/1286220/3413868677/aircraft/rsa_new_jet.ini")),
            "a unit the mod adds after MNO's build is told by the folder its file lies in, either slash");
        Check(!R.WhatIf(At("other_new_cruiser", "D:/SteamLibrary/steamapps/workshop/content/1286220/3400000001/vessels/other_new_cruiser.ini")) && asked == 0,
            "another Workshop item's unit is not, and a numbered folder is not opened to ask its name");
        Check(!R.WhatIf(At("ir_ptg_peykaap_9", "D:/SteamLibrary/steamapps/workshop/content/1286220/3413868677/vessels/ir_ptg_peykaap_9.ini")), "the mod's real units stay real there too");
        Check(R.WhatIf(At("rsa_local_a", "D:/Sea Power/Mods/Red Storm copy/vessels/rsa_local_a.ini")) && R.WhatIf(At("rsa_local_b", "D:/Sea Power/Mods/Red Storm copy/aircraft/rsa_local_b.ini"))
            && !R.WhatIf(At("local_c", "D:/Sea Power/Mods/My pack/vessels/local_c.ini")) && asked == 2,
            "a copy kept under another folder name is told by the name in its _info.ini, read once a folder: asked " + asked);
        Check(!R.WhatIf(At("stray", "D:/Sea Power/original/stray.ini")) && !R.WhatIf(At("nowhere", "")) && R.ModOfFile(null) == null, "a path outside a unit folder, or none, says nothing");

        // the name really is the first Name= line of the folder's _info.ini
        string temp = Path.Combine(Path.GetTempPath(), "mno-whatif-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(temp, "RSA local", "vessels"));
            File.WriteAllLines(Path.Combine(temp, "RSA local", "_info.ini"), new[] { "[Language_en]", ";Name=not this", "LongName=nor this", " Name = Red Storm Arsenal ", "Description=Name=x", "[Language_de]", "Name=Anders" });
            Directory.CreateDirectory(Path.Combine(temp, "Empty", "vessels"));
            ForceRules disk = GeneratedForcesData.Rules();
            Check(ForceRules.InfoName(Path.Combine(temp, "RSA local")) == "Red Storm Arsenal" && ForceRules.InfoName(Path.Combine(temp, "Empty")) == "" && ForceRules.InfoName(Path.Combine(temp, "gone")) == "",
                "a mod folder's name is read from its _info.ini, and a folder without one has none");
            Check(disk.WhatIf(At("rsa_disk", Path.Combine(temp, "RSA local", "vessels", "rsa_disk.ini"))) && !disk.WhatIf(At("plain_disk", Path.Combine(temp, "Empty", "vessels", "plain_disk.ini"))),
                "and the rules use it as they are set up in the game");
        }
        finally
        {
            Directory.Delete(temp, true);
        }

        // the draw
        ForceRules D = GeneratedForcesData.Rules();
        var units = new List<ForceUnit>
        {
            Unit("usn_ddg_real", displacement: 9000), Unit("usn_cgn_virginia_vls_refit", displacement: 11000), Unit("usn_cgn_alaska_vls", displacement: 12000),
            Unit("wp_cv_orel", roles: "Carrier", variants: "Variant1~Soviet~1990~0"),
        };
        ForceRequest ask = new ForceRequest { Kind = "Vessel", Groups = new List<string> { "AirDefenceShip" }, Nations = D.Side(new[] { "United States" }), Year = 2028 };
        Check(ForceRules.Selectors(D.Eligible(units, ask)) == "usn_ddg_real,Variant1", "a draw leaves the alternate-history ships out");
        ask.WhatIf = true;
        Check(D.Eligible(units, ask).Select(p => p.Unit.Name).Distinct().Count() == 3, "a slot that asks draws them too");
        string why;
        ForceRequest keyed = D.Request(units, "Taskforce1Vessel1", new Dictionary<string, string> { { "Type", "usn_ddg_real" }, { "DynamicGenerationMnoForce", "AirDefenceShip" },
            { "dynamicgenerationmnowhatif", "yes" } }, 2028, out why);
        ForceRequest plain = D.Request(units, "Taskforce1Vessel1", new Dictionary<string, string> { { "Type", "usn_ddg_real" }, { "DynamicGenerationMnoForce", "AirDefenceShip" },
            { "DynamicGenerationMnoWhatIf", "No" } }, 2028, out why);
        Check(keyed != null && keyed.WhatIf && plain != null && !plain.WhatIf && ForceRules.KeyWhatIf == "DynamicGenerationMnoWhatIf" && ForceRules.Describe(keyed).EndsWith("; what-if units too"),
            "the editor key asks for them, whatever its case");
        ForceRequest like = D.Request(units, "Taskforce1Vessel2", new Dictionary<string, string> { { "Type", "usn_cgn_virginia_vls_refit" }, { "DynamicGenerationMnoForce", "Same" } }, 2028, out why);
        ForceRequest likeReal = D.Request(units, "Taskforce1Vessel3", new Dictionary<string, string> { { "Type", "usn_ddg_real" }, { "DynamicGenerationMnoForce", "Same" } }, 2028, out why);
        Check(like != null && like.WhatIf && D.Eligible(units, like).Any(p => p.Unit.Name == "usn_cgn_alaska_vls") && likeReal != null && !likeReal.WhatIf
            && D.Eligible(units, likeReal).All(p => p.Unit.Name == "usn_ddg_real"), "a Same slot placed as such a ship draws its like; one placed as a real ship does not");

        var mission = new Dictionary<string, Dictionary<string, string>>
        {
            { "Environment", new Dictionary<string, string> { { "Date", "2028,5,14" } } },
            { "Taskforce1Vessel1", new Dictionary<string, string> { { "Type", "usn_ddg_real" }, { "DynamicGenerationMnoForce", "AirDefenceShip" } } },
            { "Taskforce1Vessel2", new Dictionary<string, string> { { "Type", "usn_ddg_real" }, { "DynamicGenerationMnoForce", "AirDefenceShip" }, { "DynamicGenerationMnoWhatIf", "True" } } },
        };
        List<string> log = ForceRules.Apply(D, mission, () => units, new Random(3));
        Check(mission["Taskforce1Vessel1"]["DynamicGenerationAllowedTypes"] == "usn_ddg_real,Variant1" && mission["Taskforce1Vessel2"]["DynamicGenerationAllowedTypes"].Split('|').Length == 3
            && log[0] == "2 of 2 slot(s) set from 4 unit(s) loaded, year 2028; 3 alternate-history or never-built unit(s) drawn only where a slot asks",
            "a whole mission: one slot without them, one with, and the log counts them: " + log[0]);
    }

    static IEnumerable<string> Literals(TypeDefinition type)
    {
        foreach (var m in type.Methods.Where(m => m.HasBody))
            foreach (var i in m.Body.Instructions)
                if (i.OpCode == OpCodes.Ldstr) yield return (string)i.Operand;
        foreach (var nested in type.NestedTypes)
            foreach (string s in Literals(nested)) yield return s;
    }

    static void GamePremises(string path)
    {
        using (var module = ModuleDefinition.ReadModule(path))
        {
            var all = module.Types.ToList();
            var generation = all.Single(t => t.Name == "DynamicUnitGeneration");
            var apply = generation.Methods.Single(m => m.Name == "ApplyStandalone");
            Check(apply.IsStatic && apply.Parameters[0].Name == "missionIni" && apply.Parameters[0].ParameterType.FullName == "SeaPower.IniHandler" && apply.ReturnType.FullName == "System.Boolean",
                "ApplyStandalone(IniHandler missionIni, ...) is the generator's way in");
            var read = new HashSet<string>(Literals(generation));
            foreach (string key in new[] { "DynamicGenerationSlot", "DynamicGenerationAllowedTypes", "DynamicGenerationMinUnits", "DynamicGenerationMaxUnits", "DynamicGenerationSpawnZone",
                "DynamicGenerationGroupIdentifier", "DynamicGenerationGroupIdentifiers", "DynamicGenerationDisallowDuplicateType", "DynamicGenerationRoster", "LoadoutVariant" })
                Check(read.Contains(key), "the generator reads " + key);
            Check(generation.Methods.Any(m => m.Name == "MatchesTypeSelector") && generation.Methods.Any(m => m.Name == "LoadCatalogRoster") && generation.Methods.Any(m => m.Name == "ApplyFreeformUnits"),
                "type,variant selectors, the catalogue of every loaded unit, and groups of units");
            int callers = 0;
            foreach (var t in all.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).Where(t => t != generation))
                foreach (var m in t.Methods.Where(m => m.HasBody))
                    callers += m.Body.Instructions.Count(i => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference r && r.Name == "ApplyStandalone" && r.DeclaringType.Name == "DynamicUnitGeneration");
            Check(callers >= 1, "the mission-load path calls it");
            var editor = all.Single(t => t.Name == "MissionEditorCampaignValues");
            Check(Literals(editor).Any(s => s == "DynamicGeneration"), "the editor's Campaign Values keep keys that start with DynamicGeneration");
            // where a unit's file came from: the unit keeps its file, the file its path
            var unitFile = all.Single(t => t.Name == "SimpleObjectParameters").Fields.Single(f => f.Name == "_ini");
            var handler = all.Single(t => t.Name == "IniHandler" && t.Namespace == "SeaPower");
            var pathField = handler.Fields.Single(f => f.Name == "_filePath");
            Check(unitFile.FieldType.FullName == "SeaPower.IniHandler" && !unitFile.IsStatic && pathField.FieldType.FullName == "System.String" && !pathField.IsStatic,
                "a unit keeps the file it was read from (_ini) and that file its path (_filePath)");
            var opener = handler.Methods.Where(m => m.HasBody && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference f && f.Name == "_filePath")).ToList();
            Check(opener.Any(m => m.Body.Instructions.Any(i => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference r && r.DeclaringType.Name == "FileManager")),
                "the path is the one the game's file search gave when the file was opened");
        }
    }

    static object Get(object o, string field) { return o.GetType().GetField(field, All).GetValue(o); }

    static void Native(Assembly rt, Assembly game)
    {
        var feature = rt.GetType("Sest.RuntimeFixes.GeneratedForces", true);
        var target = (MethodInfo)feature.GetMethod("Target", All).Invoke(null, new object[] { game });
        Check(target.Name == "ApplyStandalone" && target.GetParameters()[0].Name == "missionIni", "the hook's target binds");
        Check(feature.GetMethod("Before", All).GetParameters().Single().Name == "missionIni", "the prefix takes the mission file by the game's own parameter name");
        feature.GetMethod("Bind", All).Invoke(null, new object[] { game });

        Type sopType = game.GetTypes().Single(t => t.Name == "SimpleObjectParameters" && !t.IsNested);
        object sop = FormatterServices.GetUninitializedObject(sopType);
        void Put(string field, object value) { sopType.GetField(field, All).SetValue(sop, value); }
        FieldInfo F(string field) { return sopType.GetField(field, All); }
        Put("_objectType", Enum.Parse(F("_objectType").FieldType, "Vessel"));
        Put("_isCivilian", false);
        Put("_displacement", 8200f);
        Put("_defaultNation", "US");
        var roles = (IList)Activator.CreateInstance(F("_unitRoles").FieldType);
        Type roleType = F("_unitRoles").FieldType.GetGenericArguments()[0];
        roles.Add(Enum.Parse(roleType, "AAW"));
        roles.Add(Enum.Parse(roleType, "ASuW"));
        Put("_unitRoles", roles);
        object hidden = Activator.CreateInstance(F("_hiddenIn").FieldType);
        Put("_hiddenIn", hidden);
        var loadouts = (IDictionary)Activator.CreateInstance(F("_loadouts").FieldType);
        loadouts.Add("AntiShip", null);
        Put("_loadouts", loadouts);
        var rows = (IDictionary)Activator.CreateInstance(F("_variants").FieldType);
        Type variantType = F("_variants").FieldType.GetGenericArguments()[1];
        object Row(string nation, int entry, int exit)
        {
            object v = FormatterServices.GetUninitializedObject(variantType);
            variantType.GetField("<Nation>k__BackingField", All).SetValue(v, nation);
            variantType.GetField("<ServiceEntryYear>k__BackingField", All).SetValue(v, entry);
            variantType.GetField("<ServiceExitYear>k__BackingField", All).SetValue(v, exit);
            return v;
        }
        rows.Add("Default", Row("", 0, 0));
        rows.Add("Variant1", Row("", 1991, 2020));
        rows.Add("Variant2", Row("Japan", 2015, 0));
        Put("_variants", rows);

        MethodInfo readUnit = feature.GetMethod("Read", All);
        object unit = readUnit.Invoke(null, new object[] { "test_ddg", sop });
        var variants = ((IEnumerable)Get(unit, "Variants")).Cast<object>().ToList();
        Check((string)Get(unit, "Name") == "test_ddg" && (string)Get(unit, "Kind") == "Vessel" && !(bool)Get(unit, "Civilian") && !(bool)Get(unit, "Hidden")
            && Math.Abs((double)Get(unit, "Displacement") - 8200) < 0.01 && ((HashSet<string>)Get(unit, "Roles")).SetEquals(new[] { "AAW", "ASuW" })
            && ((HashSet<string>)Get(unit, "Loadouts")).Contains("antiship"), "a unit of the game's table is read: kind, roles, size, loadouts");
        Check(variants.Count == 2 && (string)Get(variants[0], "Key") == "Variant1" && (string)Get(variants[0], "Nation") == "US" && (int)Get(variants[0], "Entry") == 1991
            && (int)Get(variants[0], "Exit") == 2020 && (string)Get(variants[1], "Nation") == "Japan" && (int)Get(variants[1], "Entry") == 2015,
            "its variants with their nation (the unit's own where a variant gives none) and years; the game's Default row is left out beside named ones");

        hidden.GetType().GetMethod("Add").Invoke(hidden, new object[] { Enum.Parse(F("_hiddenIn").FieldType.GetGenericArguments()[0], "MissionEditor") });
        Check((bool)Get(readUnit.Invoke(null, new object[] { "test_ddg", sop }), "Hidden"), "hidden in the editor is read");
        // the path of the file the game read comes with the unit
        Check((bool)feature.GetProperty("ReadsPaths", All).GetValue(null) && (string)Get(unit, "Path") == "", "the unit file's path binds on this build; a unit without a file has none");
        Type handlerType = F("_ini").FieldType;
        object handler = FormatterServices.GetUninitializedObject(handlerType);
        string where = "D:/SteamLibrary/steamapps/workshop/content/1286220/3413868677/vessels/test_ddg.ini";
        handlerType.GetField("_filePath", All).SetValue(handler, where);
        Put("_ini", handler);
        object placed = readUnit.Invoke(null, new object[] { "test_ddg", sop });
        ForceRules R = GeneratedForcesData.Rules();
        Check((string)Get(placed, "Path") == where && R.ModOfFile((string)Get(placed, "Path")) != null && R.ModOfFile((string)Get(placed, "Path")).Name == "Red Storm Arsenal",
            "a unit read from the game's own type carries its file's path, and the rules know the mod by it");
        Put("_ini", null);

        Put("_objectType", Enum.Parse(F("_objectType").FieldType, "LandUnit"));
        Check(readUnit.Invoke(null, new object[] { "test_site", sop }) == null, "a land unit is no unit of a force");
        Put("_objectType", Enum.Parse(F("_objectType").FieldType, "Aircraft"));
        sopType.GetField("_fixedLoadout", All).SetValue(sop, "Strike");
        Check(readUnit.Invoke(null, new object[] { "test_loadout_unit", sop }) == null, "a loadout unit is skipped, as the game's catalogue skips it");
    }

    // The lists in every built mission, worked out again here from the same
    // census, must be the ones the Python builder wrote.
    static int Parity(string censusPath, string reportPath, string missions)
    {
        ForceRules R = GeneratedForcesData.Rules();
        var units = new List<ForceUnit>();
        foreach (string line in File.ReadAllLines(censusPath, Encoding.UTF8).Where(l => l.Length > 0))
        {
            string[] p = line.Split('\t');
            units.Add(Unit(p[0], p[1], p[2], p[7], p[3] == "1", p[4] == "1", double.Parse(p[5], System.Globalization.CultureInfo.InvariantCulture), p[6]));
        }
        Check(units.Count > 1500, "the census is read: " + units.Count + " units");
        // seeds: "seed": "..." lines of the report, in file order, one a slot
        var seeds = new Dictionary<string, string>();
        string mission = null;
        string section = null;
        foreach (string raw in File.ReadAllLines(reportPath, Encoding.UTF8))
        {
            string line = raw.Trim();
            if (line.StartsWith("\"") && line.EndsWith("{"))
            {
                string name = line.Substring(1, line.IndexOf('"', 1) - 1);
                if (name.Contains(" - ")) mission = name; else if (ForceRules.KindOfSection(name) != null) section = name;
            }
            else if (line.StartsWith("\"seed\":") && mission != null && section != null)
            {
                string value = line.Substring(line.IndexOf(':') + 1).Trim().TrimEnd(',').Trim('"');
                seeds[mission + "/" + section] = value;
            }
        }
        int slots = 0;
        foreach (string file in Directory.GetFiles(missions, "*.ini", SearchOption.AllDirectories).Where(f => Path.GetFileName(f) != "_info.ini").OrderBy(f => f, StringComparer.Ordinal))
        {
            var ini = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> keys = null;
            foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
            {
                if (line.StartsWith("[")) { keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); ini[line.Substring(1, line.IndexOf(']') - 1)] = keys; }
                else if (keys != null && line.Contains("=") && !line.StartsWith("#")) keys[line.Substring(0, line.IndexOf('='))] = line.Substring(line.IndexOf('=') + 1);
            }
            int year = ForceRules.MissionYear(ini["Environment"]["Date"], 0);
            string title = Path.GetFileNameWithoutExtension(file);
            foreach (var pair in ini.Where(s => s.Value.ContainsKey(ForceRules.KeyForce)))
            {
                ForceRequest request = R.Request(units, pair.Key, pair.Value, year, out string why);
                Check(request != null, title + " " + pair.Key + ": " + why);
                string seed = seeds[title + "/" + pair.Key];
                string mine = ForceRules.Selectors(R.Shared(R.Eligible(units, request), request.Sides, ForceRules.MaxTypes, ForceRules.MaxVariants, n => Sha1Order(seed, n)));
                Check(mine == pair.Value["DynamicGenerationAllowedTypes"], title + " " + pair.Key + ": the list worked out here is the one in the mission file");
                slots++;
            }
        }
        Check(slots >= 80, "every slot of every built mission was compared: " + slots);
        return slots;
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        WhatIf();
        StandIns();
        GamePremises(Path.Combine(refs, "Seapower-Scripts.dll"));
        Native(rt, game);
        int slots = (args.Length >= 5) ? Parity(args[2], args[3], args[4]) : 0;
        string sha;
        using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(game.Location))).Replace("-", "").ToLowerInvariant();
        Console.WriteLine("Generated forces: " + checks + " checks passed (force groups, years in service, sides, requests, the bounded draw, a whole mission, alternate-history units by name and by folder; "
            + "the generator's entry, keys and selectors and the editor's kept keys on Seapower-Scripts " + sha.Substring(0, 8) + "; the binding, a unit and its file's path read from the game's own type"
            + (slots > 0 ? "; " + slots + " slots of the built missions worked out again and equal to the builder's lists" : "; built missions not compared")
            + "); no Unity, no PC gameplay claim.");
    }
}
