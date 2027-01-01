using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// Units that an author renamed, for saves made before the rename
// (SaveUnitRenames.cs). Each old name goes straight to the name of today, also
// where the unit was renamed twice. A new rename is one more row here, or until
// the next build a pair in SaveUnitRenames= of [Runtime] (old>new, commas
// between).
internal static class SaveUnitRenameRules
{
    internal static readonly KeyValuePair<string, string>[] Known =
    {
        // Euromod - Modern US Navy (3390330875): 24 Dec, 30 Dec (v.702) and 31 Dec 2026 (v.703).
        new KeyValuePair<string, string>("usn_sh-60b_late", "usn_sh-60b_musn"),
        new KeyValuePair<string, string>("usn_sh-60b_y2k", "usn_sh-60b_musn"),
        new KeyValuePair<string, string>("usn_mh-60r_p2", "usn_mh-60r_musn"),
        // Kirov-class (Pyotr Velikiy Upgrade) (3406985435), 31 Dec 2026: one improved Kirov became three ships.
        new KeyValuePair<string, string>("wp_rkr_kirov_improved", "wp_rkr_pyotr_veliky"),
        // Turkish Navy Mod (3865216392), 1 Jan 2027: the Gearings by refit became a file for each ship,
        // the refits of the others loadouts of one file. An old Gearing gets a ship that had that refit.
        new KeyValuePair<string, string>("tdk_dd_gearing", "tdk_dd_savastepe"),
        new KeyValuePair<string, string>("tdk_dd_gearing_75", "tdk_dd_adatepe"),
        new KeyValuePair<string, string>("tdk_dd_gearing_84", "tdk_dd_yucetepe"),
        new KeyValuePair<string, string>("tdk_dd_gearing_85", "tdk_dd_cakmak"),
        new KeyValuePair<string, string>("tdk_dd_gearing_harpoon", "tdk_dd_gayret"),
        new KeyValuePair<string, string>("tdk_dd_gearing_fram2", "tdk_dd_kocatepe1"),
        new KeyValuePair<string, string>("tdk_dd_gearing_fram2_74", "tdk_dd_tinaztepe"),
        new KeyValuePair<string, string>("tdk_dd_gearing_fram2_77", "tdk_dd_kocatepe2"),
        new KeyValuePair<string, string>("tdk_dd_gearing_fram2_80", "tdk_dd_kocatepe2"),
        new KeyValuePair<string, string>("tdk_dd_zafer_77", "tdk_dd_zafer"),
        new KeyValuePair<string, string>("tdk_dd_zafer_79", "tdk_dd_zafer"),
        new KeyValuePair<string, string>("tdk_dm_muavenet_83", "tdk_dm_muavenet"),
        new KeyValuePair<string, string>("tdk_ffg_barbaros_2013", "tdk_ffg_barbaros"),
        new KeyValuePair<string, string>("tdk_ffg_salihreis_2015", "tdk_ffg_salihreis"),
    };

    // "old>new,old>new"; what is no such pair is left out.
    internal static List<KeyValuePair<string, string>> Parse(string option)
    {
        var pairs = new List<KeyValuePair<string, string>>();
        foreach (string part in (option ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] names = part.Split('>');
            if (names.Length != 2) continue;
            string old = names[0].Trim(), now = names[1].Trim();
            if (IsName(old) && IsName(now) && old != now) pairs.Add(new KeyValuePair<string, string>(old, now));
        }
        return pairs;
    }

    private static bool IsName(string name) => name.Length > 0 && Regex.IsMatch(name, "^[A-Za-z0-9_.-]+$");

    // The save with every old name the game no longer has replaced by its new
    // name, where the game has that. A name is replaced only as a whole name:
    // "usn_mh-60r_p2" and usn_mh-60r_p2|US, not usn_mh-60r_p2_late. done gets a
    // line for each name replaced. The same text comes back when nothing was.
    internal static string Apply(string save, IEnumerable<KeyValuePair<string, string>> renames, Func<string, bool> has, List<string> done)
    {
        if (string.IsNullOrEmpty(save)) return save;
        foreach (var rename in renames)
        {
            if (save.IndexOf(rename.Key, StringComparison.Ordinal) < 0 || has(rename.Key) || !has(rename.Value)) continue;
            int count = 0;
            string now = rename.Value;
            save = Regex.Replace(save, "(?<![A-Za-z0-9_-])" + Regex.Escape(rename.Key) + "(?![A-Za-z0-9_-])", m => { count++; return now; });
            if (count > 0) done?.Add(rename.Key + " is now " + now + " (" + count + " places)");
        }
        return save;
    }

    // U.S. Navy 2027's battle flag fits, which MNO takes off the Arleigh Burkes'
    // lists (BATTLE_FLAG_SHIPS in integration/collection-fixes/build_patch.py).
    // DCM counts a ship's full load by the fit's name on that list. For a name it
    // does not find it takes the ship's Default fit, which leaves the aft
    // launchers out. So a career's ship with "≥119_MSTBF" is read with "≥119_MST":
    // the same weapons.
    internal static string PlainFits(string save, List<string> done)
    {
        if (string.IsNullOrEmpty(save) || save.IndexOf("BF\"", StringComparison.Ordinal) < 0) return save;
        int count = 0;
        save = Regex.Replace(save, "\"((?:\u2265|\\\\u2265)[0-9]{3}(?:sR)?_(?:AA|MST|ASW))BF\"", m => { count++; return "\"" + m.Groups[1].Value + "\""; });
        if (count > 0) done?.Add("the battle flag fits of U.S. Navy 2027's Arleigh Burkes are now the plain ones (" + count + " places)");
        return save;
    }

    // --- A rename nobody has listed yet (UnitRenameGuard) -------------------
    //
    // Modern US Navy renamed a helicopter three times in one week of December
    // 2026, and each time Dynamic Campaign Mod refused to open GCO for every
    // player until MNO was updated. So a unit a campaign or a save names and
    // the game no longer has is looked for under its new name:
    //   1. the one unit of the game that has the same name with one more part
    //      (rnn_ddg_zeven > rnn_ddg_zeven_2024) and that the text does not name
    //      already: a new name is new to the campaign;
    //   2. else, for an aircraft, the one such unit with another last part
    //      (usn_mh-60r_p2 > usn_mh-60r_musn); a ship's last part is her class,
    //      and she is never replaced by another class;
    //   3. else the plain type, where the game has it (usn_mh-60r).
    // Where neither is found the name stays, and DCM says what is missing as
    // before. With many units missing a mod is off, not renamed: nothing is
    // replaced then.

    // The names a text gives after a member: "unit": "x" in a campaign,
    // "UnitIni": "x" in a save.
    internal static List<string> Named(string text, string member)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(text ?? "", "\"" + Regex.Escape(member) + "\"\\s*:\\s*\"([A-Za-z0-9_.-]+)\""))
            if (seen.Add(m.Groups[1].Value)) names.Add(m.Groups[1].Value);
        return names;
    }

    internal static bool Mentions(string text, string name) =>
        text.IndexOf(name, StringComparison.Ordinal) >= 0 && Regex.IsMatch(text, "(?<![A-Za-z0-9_-])" + Regex.Escape(name) + "(?![A-Za-z0-9_-])");

    // Most missing names that still count as renames: 3, or one in two hundred of the names.
    internal static int Most(int named) => Math.Max(3, named / 200);

    internal static List<KeyValuePair<string, string>> Derive(IReadOnlyCollection<string> named, Func<string, bool> has, IEnumerable<string> all, Func<string, bool> mentioned, Func<string, bool> aircraft)
    {
        var pairs = new List<KeyValuePair<string, string>>();
        var missing = named.Where(n => IsName(n) && !has(n)).Distinct().ToList();
        if (missing.Count == 0 || missing.Count > Most(named.Count)) return pairs;
        var units = all.Where(u => !string.IsNullOrEmpty(u)).Distinct().OrderBy(u => u, StringComparer.Ordinal).ToList();
        foreach (string old in missing)
        {
            int cut = old.LastIndexOf('_');
            // nation_type_variant at least: "usn_f-35c" has no plain type to go back to.
            string stem = cut > 0 && old.IndexOf('_') < cut ? old.Substring(0, cut) : null;
            var longer = units.Where(u => OnePartMore(u, old) && !mentioned(u)).ToList();
            // Another last part is another variant of an aircraft, but another class of ship.
            var other = stem == null ? new List<string>() : units.Where(u => u != old && OnePartMore(u, stem) && aircraft(u) && !mentioned(u)).ToList();
            if (longer.Count == 1) pairs.Add(new KeyValuePair<string, string>(old, longer[0]));
            else if (longer.Count == 0 && other.Count == 1) pairs.Add(new KeyValuePair<string, string>(old, other[0]));
            else if (stem != null && has(stem)) pairs.Add(new KeyValuePair<string, string>(old, stem));
        }
        return pairs;
    }

    // name = start + "_" + one part
    private static bool OnePartMore(string name, string start) =>
        name.Length > start.Length + 1 && name.StartsWith(start + "_", StringComparison.Ordinal) && name.IndexOf('_', start.Length + 1) < 0;
}
