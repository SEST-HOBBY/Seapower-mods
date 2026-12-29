using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// Is this aircraft type flown without anyone aboard? The rule only;
// PilotRest.cs reads the game and Dynamic Campaign Mod.
//
// Owner, 24 Dec 2026: "pilots being tired flying drones doesn't make as much
// sense ... planes and jets yes", and 19 Dec 2026: MNO's fixes should reach
// every unit and add-on without a list he has to keep. So the answer comes
// from what the unit's author says it is, never from a list of unit files:
// the unit id, the name the game shows for it and its type line (language
// files: Default= and Type=). Unit files carry no crew count: EjectChance=0
// is on drones and on crewed transports alike, and pilot figures sit in
// crewed and uncrewed models alike (captures of 24 Dec 2026), so neither is
// read.
//
// Three signs, any one is enough:
// 1. a word for it: UAV, UCAV, UAS, UCAS, RPA, RPAS, CCA, drone, unmanned,
//    uncrewed, unpiloted, pilotless, loyal wingman;
// 2. a designation that says so: the US series with Q as the mission letter
//    (MQ-25, RQ-180, XQ-58, YFQ-44, FQ-44, BQM-74, QF-16) and the Chinese
//    WZ-, GJ-, BZK- and WJ- series. Not KQ- (KQ-200 is a crewed patrol
//    aircraft) and not squadron numbers (VAQ-130, VQ-1, VUQ-10);
// 3. a name only uncrewed aircraft carry (Reaper, Global Hawk, Bayraktar...).
// A description is not read: crewed aircraft's descriptions speak of the
// drones they control (H-6N, J-36, F-47).
//
// Checked on the 896 aircraft of the 24 Dec 2026 captures: 28 found, each an
// uncrewed type, none crewed. sest_runtime.ini can add or take out a unit id
// for the case the three signs get wrong.
internal static class UncrewedRules
{
    private const RegexOptions Opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex Word = new Regex(
        @"(?<![A-Za-z])(UAVs?|UCAVs?|UAS|UCAS|RPAS?|CCA|drones?|unmanned|uncrewed|unpiloted|pilotless|loyal\s+wingm[ae]n)(?![A-Za-z])", Opt);

    // Up to two letters, Q, at most one more letter, then the number. A
    // leading V or S is a squadron (VAQ-130, VQ-1, SQN-1), KQ is Chinese.
    private static readonly Regex UsSeries = new Regex(@"(?<![A-Za-z])(?!KQ|V|S)[A-Z]{0,2}Q[A-Z]?-?\d", Opt);

    private static readonly Regex ChineseSeries = new Regex(@"(?<![A-Za-z])(WZ|GJ|BZK|WJ)-?\d", Opt);

    private static readonly Regex Name = new Regex(
        @"(?<![A-Za-z])(Reaper|Global\s+Hawk|Triton|Fire\s*Scout|Scan\s*Eagle|Ghost\s+Bat|Gr[ae]y\s+Eagle|Sky\s*Guardian|Sea\s*Guardian|Bayraktar|Ak[ıi]nc[ıi]|K[ıi]z[ıi]lelma|Shahed|Mohajer|Okhotnik|Orlan|Forpost|Wing\s+Loong|Camcopter)(?![A-Za-z])", Opt);

    // The sign found ("word UAV", "designation MQ-25", "name Reaper"), or
    // null for an aircraft with none: taken as crewed.
    internal static string Sign(string unitId, string displayName, string typeLine)
    {
        foreach (string raw in new[] { unitId, displayName, typeLine })
        {
            if (string.IsNullOrEmpty(raw)) continue;
            string text = raw.Replace('_', ' ');
            Match m = Word.Match(text);
            if (m.Success) return "word " + m.Value;
            m = UsSeries.Match(text);
            if (m.Success) return "designation " + Whole(text, m);
            m = ChineseSeries.Match(text);
            if (m.Success) return "designation " + Whole(text, m);
            m = Name.Match(text);
            if (m.Success) return "name " + m.Value;
        }
        return null;
    }

    // The match with the rest of its number ("MQ-2" of "MQ-25A" -> "MQ-25A").
    private static string Whole(string text, Match m)
    {
        int end = m.Index + m.Length;
        while (end < text.Length && char.IsLetterOrDigit(text[end])) end++;
        return text.Substring(m.Index, end - m.Index);
    }

    // crewedIds wins over uncrewedIds, both win over the signs.
    internal static string Why(string unitId, string displayName, string typeLine, ICollection<string> uncrewedIds, ICollection<string> crewedIds)
    {
        if (string.IsNullOrEmpty(unitId)) return null;
        if (crewedIds != null && crewedIds.Contains(unitId)) return null;
        if (uncrewedIds != null && uncrewedIds.Contains(unitId)) return "listed in sest_runtime.ini";
        return Sign(unitId, displayName, typeLine);
    }

    // "a, b ,c" -> the ids, any letter case.
    internal static HashSet<string> Ids(string list)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string part in (list ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string id = part.Trim();
            if (id.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)) id = id.Substring(0, id.Length - 4);
            if (id.Length > 0) ids.Add(id);
        }
        return ids;
    }
}
