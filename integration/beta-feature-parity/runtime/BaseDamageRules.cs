using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// What a battle did to an air base, in words: the report's stamp and RESULT
// lines, and the line and tooltip of a struck base on the campaign map. Plain
// values only; BaseDamage.cs reads Dynamic Campaign Mod.
internal static class BaseDamageRules
{
    // One runway put out in a battle, as Dynamic Campaign Mod's own line says it.
    internal sealed class Hit
    {
        internal string Field;
        internal bool Ours, Destroyed;
        internal int Hours, Aboard;
    }

    // One unit a side lost, as the report keeps it. Group is null for a unit
    // the player did not identify.
    internal struct Loss
    {
        internal string Name, Group;
        internal char Kind;
        internal bool Ours;
    }

    // Dynamic Campaign Mod's BattleFields.RunwayText: with "(ours)" or "(the
    // enemy's)" in the report, without in a message.
    internal const string Mark = " in the battle: its runway out for ";
    private const string Defences = " defences", Parked = " (parked at ";
    private static readonly Regex Line = new Regex(@"^(?<field>.+?)(?: \((?<whose>ours|the enemy's)\))? was (?<how>destroyed|hit) in the battle: its runway out for (?<hours>\d+) h(?:, (?<aboard>\d+) aircraft aboard lost with it)?\.$", RegexOptions.CultureInvariant);

    internal static Hit Read(string line)
    {
        if (line == null || line.IndexOf(Mark, StringComparison.Ordinal) < 0) return null;
        var m = Line.Match(line);
        if (!m.Success) return null;
        return new Hit
        {
            Field = m.Groups["field"].Value,
            Ours = m.Groups["whose"].Value == "ours",
            Destroyed = m.Groups["how"].Value == "destroyed",
            Hours = int.Parse(m.Groups["hours"].Value, CultureInfo.InvariantCulture),
            Aboard = m.Groups["aboard"].Success ? int.Parse(m.Groups["aboard"].Value, CultureInfo.InvariantCulture) : 0,
        };
    }

    // A message about a strike: "Falcon 4: Air strike on <base>: <result>." to
    // its own side, the same without the flight to the other. The report keeps
    // that sentence, but for a place the Admiralty named, where it has its own.
    internal const string StrikeMark = " strike on ";
    internal static bool TellsOf(string message, string told, string target, bool site) =>
        site ? !string.IsNullOrEmpty(target) && message.IndexOf(StrikeMark + target + ": ", StringComparison.Ordinal) >= 0
            : told.Length > 0 && message.EndsWith(told, StringComparison.Ordinal);

    internal static bool Same(Hit a, Hit b) => a != null && b != null && a.Field == b.Field && a.Destroyed == b.Destroyed && a.Hours == b.Hours && a.Aboard == b.Aboard;

    // The second line of the report's stamp, as a strike's own paper says it
    // ("RUNWAY OUT 48 H"); null when no runway is out.
    internal static string Stamp(IReadOnlyList<Hit> hits)
    {
        var ours = hits.Where(h => h.Ours).ToList();
        var theirs = hits.Where(h => !h.Ours).ToList();
        if (ours.Count > 0 && theirs.Count > 0) return "RUNWAYS OUT ON BOTH SIDES";
        if (theirs.Count == 1) return "RUNWAY OUT " + Hours(theirs[0].Hours);
        if (theirs.Count > 1) return theirs.Count + " RUNWAYS OUT";
        if (ours.Count == 1) return "OUR RUNWAY OUT " + Hours(ours[0].Hours);
        return ours.Count > 1 ? ours.Count + " OF OUR RUNWAYS OUT" : null;
    }

    // The report's RESULT lines: each runway put out, with what else its base
    // lost, then every other base whose defences or parked aircraft were hit.
    // until: when that runway is repaired, or null.
    internal static List<string> Results(IReadOnlyList<Hit> hits, IReadOnlyList<Loss> losses, Func<Hit, string> until)
    {
        var lines = new List<string>();
        var told = new HashSet<string>(StringComparer.Ordinal);
        foreach (var hit in hits)
        {
            told.Add(Key(hit.Ours, hit.Field));
            string repaired = until(hit);
            lines.Add((hit.Ours ? "Our " : "") + hit.Field + " was " + (hit.Destroyed ? "destroyed" : "hit") + ": runway out for "
                + (hit.Hours < 1 ? "under an hour" : hit.Hours + " h") + (repaired == null ? "" : ", until " + repaired) + ".");
            string lost = Lost(losses, hit.Ours, hit.Field, hit.Aboard);
            if (lost != null) lines.Add("Lost there: " + lost + ".");
        }
        foreach (var loss in losses)
        {
            string at = BaseOf(loss);
            if (at == null || !told.Add(Key(loss.Ours, at))) continue;
            lines.Add((loss.Ours ? "We lost" : "Destroyed") + " at " + at + ": " + Lost(losses, loss.Ours, at, 0) + ".");
        }
        return lines;
    }

    private static string Key(bool ours, string field) => (ours ? "ours|" : "theirs|") + field;

    // The base a lost unit stood at; null for anything else. Dynamic Campaign
    // Mod names the group of a base's land units "<base> defences", and that
    // of an aircraft caught on the ground is the base itself.
    private static string BaseOf(Loss loss)
    {
        if (string.IsNullOrEmpty(loss.Group)) return null;
        if (loss.Kind == 'L') return loss.Group.EndsWith(Defences, StringComparison.Ordinal) ? loss.Group.Substring(0, loss.Group.Length - Defences.Length) : null;
        return loss.Kind == 'A' && loss.Name != null && loss.Name.EndsWith(Parked + loss.Group + ")", StringComparison.Ordinal) ? loss.Group : null;
    }

    // aboard: Dynamic Campaign Mod's own count of the aircraft lost with a
    // destroyed field, those parked there included.
    private static string Lost(IReadOnlyList<Loss> losses, bool ours, string field, int aboard)
    {
        var there = losses.Where(l => l.Ours == ours && BaseOf(l) == field).ToList();
        var words = there.Where(l => l.Kind == 'L').GroupBy(l => l.Name).Select(g => g.Count() == 1 ? g.Key : g.Count() + " × " + g.Key).ToList();
        int aircraft = Math.Max(aboard, there.Count(l => l.Kind == 'A'));
        if (aircraft > 0) words.Add(aircraft + " aircraft on the ground");
        return words.Count == 0 ? null : string.Join(", ", words);
    }

    // As Dynamic Campaign Mod's StrikePaper.Hours.
    internal static string Hours(double hours) => hours < 0.5 ? "<1 H" : Math.Round(hours).ToString("0", CultureInfo.InvariantCulture) + " H";

    // The line under a struck base's name on the map; null when it is whole.
    // cut: the share of a depot's output that is lost.
    internal static string MapLine(double runwayHours, double cut)
    {
        var words = new List<string>();
        if (runwayHours > 0) words.Add("RUNWAY OUT " + Hours(runwayHours));
        if (cut > 0) words.Add("DEPOT −" + Percent(cut));
        return words.Count == 0 ? null : string.Join(" · ", words);
    }

    // The same in the base's tooltip, with the times.
    internal static string Tip(string runwayUntil, double cut, string depotUntil)
    {
        var lines = new List<string>();
        if (runwayUntil != null) lines.Add("Runway out until " + runwayUntil + ": no aircraft take off there.");
        if (cut > 0) lines.Add("Depot output −" + Percent(cut) + " until " + depotUntil + ".");
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    private static string Percent(double share) => Math.Round(share * 100).ToString("0", CultureInfo.InvariantCulture) + " %";
}
