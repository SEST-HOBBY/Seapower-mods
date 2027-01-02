using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Sest.RuntimeFixes;

// The player's saved ship loadouts: what one holds, which ships it is for and
// how it goes aboard. No game types here; SavedLoadouts.cs has the why.
internal static class SavedLoadoutsRules
{
    // A group of cells that share their missiles, as every editor shows it.
    internal sealed class Pool
    {
        internal string Key;                          // launcher name, and which of that name
        internal readonly Dictionary<string, int> Rounds = new Dictionary<string, int>(StringComparer.Ordinal);
    }

    internal sealed class Saved
    {
        internal string Unit, Loadout, Name;
        internal readonly List<Pool> Pools = new List<Pool>();
    }

    // MK41_RSA, MK41_TLAM, MK41_RSA#2: the same on every ship built alike.
    internal static List<string> Keys(IEnumerable<string> systems)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var keys = new List<string>();
        foreach (string raw in systems)
        {
            string system = string.IsNullOrEmpty(raw) ? "launcher" : raw;
            seen.TryGetValue(system, out int n);
            seen[system] = ++n;
            keys.Add(n == 1 ? system : system + "#" + n.ToString(CultureInfo.InvariantCulture));
        }
        return keys;
    }

    private static string Base(string loadout) => string.IsNullOrEmpty(loadout) ? "Default" : loadout;

    // For this ship: made on it, or on one with the same launchers.
    internal static bool Fits(Saved saved, string unit, string loadout, ICollection<string> keys)
    {
        if (saved.Pools.Count == 0 || keys.Count == 0) return false;
        if (saved.Unit == unit && Base(saved.Loadout) == Base(loadout)) return saved.Pools.Any(p => keys.Contains(p.Key));
        return saved.Pools.Count == keys.Count && saved.Pools.All(p => keys.Contains(p.Key));
    }

    internal static List<Saved> For(IEnumerable<Saved> all, string unit, string loadout, ICollection<string> keys) =>
        all.Where(s => Fits(s, unit, loadout, keys)).OrderBy(s => s.Unit == unit ? 0 : 1).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();

    // Same ship and name: the new one takes the old one's place.
    internal static void Put(List<Saved> all, Saved saved)
    {
        all.RemoveAll(s => s.Unit == saved.Unit && Base(s.Loadout) == Base(saved.Loadout) && string.Equals(s.Name, saved.Name, StringComparison.OrdinalIgnoreCase));
        all.Add(saved);
    }

    // "Loadout 3": the first free number.
    internal static string FreeName(IEnumerable<Saved> here)
    {
        var used = new HashSet<string>(here.Select(s => s.Name), StringComparer.OrdinalIgnoreCase);
        int i = 1;
        while (used.Contains("Loadout " + i.ToString(CultureInfo.InvariantCulture))) i++;
        return "Loadout " + i.ToString(CultureInfo.InvariantCulture);
    }

    // What to say when a loadout went aboard: null when all of it did.
    internal static string Short(Saved saved, IDictionary<string, IDictionary<string, int>> aboard, Func<string, string> name)
    {
        var missing = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var pool in saved.Pools)
            foreach (var round in pool.Rounds)
            {
                int now = aboard.TryGetValue(pool.Key, out var p) && p.TryGetValue(round.Key, out int n) ? n : 0;
                if (now < round.Value) { missing.TryGetValue(round.Key, out int m); missing[round.Key] = m + round.Value - now; }
            }
        return missing.Count == 0 ? null : "Left out: " + string.Join(", ", missing.Select(m => m.Value.ToString(CultureInfo.InvariantCulture) + " " + name(m.Key)));
    }

    // ---- the file

    internal static string Encode(IEnumerable<Saved> all)
    {
        var text = new StringBuilder("# MNO: your saved ship loadouts. One [ship] each; made in the game's stores editors.\n");
        foreach (var s in all)
        {
            text.Append("\n[ship]\nunit=").Append(s.Unit).Append("\nloadout=").Append(Base(s.Loadout)).Append("\nname=").Append(Line(s.Name)).Append('\n');
            foreach (var p in s.Pools) text.Append("in ").Append(p.Key).Append('=').Append(string.Join("|", p.Rounds.Where(r => r.Value > 0).Select(r => r.Key + "," + r.Value.ToString(CultureInfo.InvariantCulture)))).Append('\n');
        }
        return text.ToString();
    }

    private static string Line(string s) => (s ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();

    internal static List<Saved> Parse(string text)
    {
        var all = new List<Saved>();
        Saved now = null;
        foreach (string raw in (text ?? "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line == "[ship]") { all.Add(now = new Saved()); continue; }
            int eq = line.IndexOf('=');
            if (now == null || eq <= 0) continue;
            string key = line.Substring(0, eq), value = line.Substring(eq + 1).Trim();
            if (key == "unit") now.Unit = value;
            else if (key == "loadout") now.Loadout = value;
            else if (key == "name") now.Name = value;
            else if (key.StartsWith("in ", StringComparison.Ordinal))
            {
                var pool = new Pool { Key = key.Substring(3) };
                foreach (string part in value.Split('|'))
                {
                    int comma = part.LastIndexOf(',');
                    if (comma > 0 && int.TryParse(part.Substring(comma + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0) pool.Rounds[part.Substring(0, comma)] = n;
                }
                now.Pools.Add(pool);
            }
        }
        all.RemoveAll(s => string.IsNullOrEmpty(s.Unit) || string.IsNullOrEmpty(s.Name) || s.Pools.Count == 0);
        return all;
    }
}
