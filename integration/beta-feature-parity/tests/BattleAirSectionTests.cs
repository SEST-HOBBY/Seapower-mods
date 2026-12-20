using System;
using System.Collections.Generic;
using System.Linq;
using Sest.RuntimeFixes;

// A3 (runtime/BattleAirSectionRules.cs): a helicopter definition written into
// a Dynamic Campaign Mod battle's Aircraft section is named; nothing else is.
// Pure text, no game: the definitions come from a table.
//   mono BattleAirSectionTests.exe
static class BattleAirSectionTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static readonly Dictionary<string, string> Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["usn_hh-60h"] = "Helicopter", ["usn_mh-60r"] = "Helicopter", ["usn_fa-18f"] = "Aircraft",
        ["usn_mv-22b"] = "VTOL", ["usn_p-8a"] = "Aircraft", ["spa_md500"] = "Helicopter",
    };
    static string Type(string unit) => Types.TryGetValue(unit, out string t) ? t : null;

    static void Main()
    {
        // battle_1506 as Dynamic Campaign Mod 1.0.6 wrote it (shape only).
        string[] battle = {
            "[Mission]", "PlayerTaskforce=Taskforce1",
            "[Taskforce1Aircraft1]", "Type=usn_p-8a", "Telegraph=3",
            "[Taskforce1Aircraft2]", "Type=usn_hh-60h // Camp Lemonnier HH-60H", "Telegraph=3",
            "[Taskforce1Aircraft3]", "Type=usn_mv-22b", "Telegraph=3",
            "[Taskforce1Helicopter1]", "Type=usn_mh-60r",
            "[Taskforce2Helicopter1]", "Type=usn_fa-18f",
            "[NeutralAircraft1]", "Type=civ_dc-10",
            "[Taskforce1Vessel1]", "Type=usn_hh-60h",
            "[Taskforce1Aircraft4]", "SquadronReference=Squadron1", "Type=usn_mh-60r", "Type=usn_fa-18f",
        };
        var units = BattleAirSectionRules.Units(battle);
        Check(units.Count == 7, "seven aircraft and helicopter sections with a Type (vessels are not looked at)");
        Check(units[1].Unit == "usn_hh-60h" && units[1].Line == 7, "comment cut from the value; the line is the Type= line");
        Check(units.Last().Unit == "usn_mh-60r", "the first Type= of a section counts, as the game reads keys");

        var bad = BattleAirSectionRules.Mismatches(battle, Type, out int ok, out int unresolved);
        Check(ok == 6 && unresolved == 1, "civ_dc-10 is not in the table: counted, not guessed");
        Check(bad.Select(e => e.Section).SequenceEqual(new[] { "Taskforce1Aircraft2", "Taskforce2Helicopter1", "Taskforce1Aircraft4" }),
            "the HH-60H and MH-60R in Aircraft sections and the Hornet in a Helicopter section; the MV-22 (VTOL) is fine");
        Check(bad[0].ToString() == "[Taskforce1Aircraft2] Type=usn_hh-60h (line 7) is UnitType=Helicopter in an Aircraft section", "the log text");
        Check(bad[1].ToString().EndsWith("is UnitType=Aircraft in a Helicopter section"), "the reverse case");

        // The resolver may fail: never a mismatch, never an exception.
        var none = BattleAirSectionRules.Mismatches(battle, u => throw new InvalidOperationException("cache"), out ok, out unresolved);
        Check(none.Count == 0 && ok == 0 && unresolved == 7, "a failing lookup is unresolved");
        Check(BattleAirSectionRules.Mismatches(null, Type, out ok, out unresolved).Count == 0 && ok == 0, "no file");
        Check(BattleAirSectionRules.Units(new[] { "[Taskforce1Aircraft1]", "Type=" }).Count == 0, "an empty Type is no unit");
        Check(BattleAirSectionRules.Units(new[] { "  [Taskforce12Aircraft10]  ", " type = usn_fa-18f " })[0].Unit == "usn_fa-18f", "spaces and key case");

        Console.WriteLine("battle air sections: " + checks + " checks passed");
    }
}
