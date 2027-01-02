using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// Which launchers are the same launcher under several names, and what each may
// therefore take as well. No game types here: LauncherShare.cs hands in the
// game's list (launcher name -> missile -> missiles a cell) and the tests do.
//
// The game lets a cell take any missile that some unit carries in a launcher
// of the SAME SystemName. Mod authors give one launcher several names, by what
// is in it: the Mk 41 of U.S. Navy 2027's destroyers is MK41_RSA with SM-2,
// MK41_H with SM-6 and ASROC and MK41_TLAM with Tomahawk, so no Tomahawk cell
// could be given an SM-2. 198 of the 380 ships with vertical launchers have
// two or more such names (review of 1 January 2027).
internal static class LauncherShareRules
{
    internal sealed class Share
    {
        internal string To;
        internal string[] From;
    }

    // Each launcher of a set takes what the others take.
    private static readonly string[][] Sets =
    {
        // Strike-length Mk 41 (U.S. Navy 2027 and the ships built on it).
        new[] { "MK41_RSA", "MK41_H", "MK41_TLAM" },
        // China's universal launcher (Type 052D, 055): cold, hot and ballistic cells.
        new[] { "H_HT-1", "H_HT-1_Hot", "H_HT-1_ASBM" },
    };

    // One way only: the other launcher is shorter, or carries the same missiles
    // under another author's name, and both lists together would show each twice.
    private static readonly Share[] OneWay =
    {
        To("MK41_VLS", "eu_mk41"), To("MRS_MK41", "eu_mk41"), To("NFFM_Mk41", "eu_mk41"), To("MGM_Mk41", "eu_mk41"),
        To("TK_MK41", "eu_mk41"), To("jmsdf_akizuki_mk41", "eu_mk41"), To("tdk_MK41_16", "eu_mk41"),
        To("TK_MK41_ESSM_Quad", "eu_mk41_quad"), To("jmsdf_akizuki_mk41_quad", "eu_mk41_quad"),
        // A70 cells are the long ones: Aster fits them, the cruise missile does not fit A50.
        To("Sylver_A70", "Sylver_A50"), To("XL_Sylver_A50", "Sylver_A50"), To("Sylver_A50", "Sylver_A43"),
        To("MFW_VLS_A50", "eu_sylver_A50"), To("MIA_SYLVER_A43", "Sylver_A43"),
        To("UKSK", "rfn_3s14"), To("REDUT", "rfn_Redut"),
    };

    // Missiles that stand four to a cell. In a launcher fed from a magazine the
    // game counts cells, so one cell given to them holds four (its own rule).
    private static readonly string[] QuadFrom = { "usn_rim-162a", "usn_rim-162b", "usn_rim-162e", "usn_rim-162h", "usn_rim-162j", "mbda_camm" };
    private static readonly (string Single, string Quad)[] QuadPacks = { ("eu_mk41", "eu_mk41_quad") };

    private static Share To(string to, params string[] from) => new Share { To = to, From = from };

    internal static IEnumerable<Share> Shares()
    {
        foreach (var share in OneWay) yield return share;
        foreach (var set in Sets)
            foreach (string to in set) yield return new Share { To = to, From = set.Where(s => s != to).ToArray() };
    }

    // Adds to the game's list in place. Returns what was added: launcher ->
    // missiles. cells: missiles a cell of the launcher holds (launchers with
    // different cells never share); name: the missile's name on the screen, so
    // that one missile in two mods' files is not offered twice.
    internal static Dictionary<string, HashSet<string>> Widen(Dictionary<string, Dictionary<string, int>> map, Func<string, int> cells, Func<string, string> name)
    {
        var added = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var (single, quad) in QuadPacks)
        {
            if (!map.TryGetValue(single, out var into) || !map.TryGetValue(quad, out var from)) continue;
            int pack = cells(quad);
            if (cells(single) != 1 || pack < 2) continue;
            foreach (string missile in QuadFrom)
                if (from.ContainsKey(missile) && (!into.TryGetValue(missile, out int now) || now < pack)) { into[missile] = pack; Note(added, single, missile); }
        }
        // From a copy, so that the order of the table decides nothing.
        var before = map.ToDictionary(m => m.Key, m => new Dictionary<string, int>(m.Value));
        foreach (var share in Shares())
        {
            if (!map.TryGetValue(share.To, out var into)) continue;
            var names = new HashSet<string>(into.Keys.Select(name).Where(n => !string.IsNullOrEmpty(n)), StringComparer.OrdinalIgnoreCase);
            foreach (string giver in share.From)
            {
                if (!before.TryGetValue(giver, out var from) || cells(giver) != cells(share.To)) continue;
                foreach (var missile in from)
                {
                    if (into.ContainsKey(missile.Key)) continue;
                    string shown = name(missile.Key);
                    // No name: no such file (an author's slip), or nothing the player could tell apart.
                    if (string.IsNullOrEmpty(shown) || !names.Add(shown)) continue;
                    into[missile.Key] = missile.Value;
                    Note(added, share.To, missile.Key);
                }
            }
        }
        return added;
    }

    private static void Note(Dictionary<string, HashSet<string>> added, string launcher, string missile)
    {
        if (!added.TryGetValue(launcher, out var list)) added[launcher] = list = new HashSet<string>(StringComparer.Ordinal);
        list.Add(missile);
    }

    // value(section, key) of a ship's file. True when one of its launchers
    // already carries a missile against the same kind of target and has sensors
    // for it: then that fire control can serve the swapped cell too.
    internal static bool HasFireControl(IEnumerable<string> sections, Func<string, string, string> value, Func<string, string> targetOf, string target)
    {
        foreach (string section in sections)
        {
            if (!section.StartsWith("WeaponSystem", StringComparison.Ordinal) || section.Length <= 12 || !char.IsDigit(section[12])) continue;
            if (string.IsNullOrEmpty(value(section, "AssociatedSensors")) && string.IsNullOrEmpty(value(section, "ExternalGuidingSystems"))) continue;
            if (Matches(value(section, "Ammunition"))) return true;
            string magazine = value(section, "AssociatedMagazine");
            if (string.IsNullOrEmpty(magazine) || !int.TryParse(value(magazine, "NumberOfAmmunitionTypes"), out int types)) continue;
            for (int i = 1; i <= types; i++) if (Matches(value(magazine, "Ammunition" + i))) return true;
        }
        return false;
        bool Matches(string missile) => !string.IsNullOrEmpty(missile) && targetOf(missile) == target;
    }
}
