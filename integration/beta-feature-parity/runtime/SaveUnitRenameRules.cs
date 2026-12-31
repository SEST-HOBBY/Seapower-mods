using System;
using System.Collections.Generic;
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
}
