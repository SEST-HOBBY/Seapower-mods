using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// A commander's face in the game's Task Force campaigns, the pure part
// (TaskForcePortrait.cs does the game side). The faces are the painted ones
// MNO ships for Global Command Operations (gco_commanders/manifest.json): this
// says which of them a commander of a nation can have, which one a commander
// has before the player chooses, and what is kept in the campaign's save. No
// game types, so tests/TaskForcePortraitTests.cs compiles this file in.
internal static class TaskForcePortraitRules
{
    // The campaign's saved value (LinearCampaign.PersistentData), beside the
    // game's own TaskForceCommander* keys: a picture's file name.
    internal const string Key = "SestTaskForceCommanderPortrait";

    // The game's nation of a commander (commander_settings.ini CommanderNations)
    // to the navy the manifest files a face under. Dynamic Campaign Mod's ids
    // for its own navies, MNO's for the ones it adds (commanders.json
    // addNavies); tools/tests/test_task_force_portraits.py holds this table to
    // both and to every nation an MNO campaign offers.
    private static readonly Dictionary<string, string> Navies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "US", "usn" }, { "USA", "usn" }, { "Japan", "jmsdf" }, { "Australia", "ran" }, { "UK", "rn" }, { "Canada", "rcn" },
        { "Germany", "bundesmarine" }, { "Norway", "rnon" }, { "Netherlands", "rnln" }, { "Denmark", "rdn" },
        { "France", "marine_nationale" }, { "Italy", "marina_militare" }, { "Greece", "hellenic" }, { "Turkey", "turkish" },
        { "South_Korea", "rokn" }, { "RoC", "rocn" }, { "Taiwan", "rocn" }, { "Philippines", "philippine" },
        { "Indonesia", "indonesian" }, { "Singapore", "rsn" }, { "Belgium", "belgian" }, { "Soviet", "soviet" },
        { "USSR", "soviet" }, { "Russia", "soviet" }, { "China", "plan" }, { "Poland", "polish" }, { "Egypt", "egyptian" },
        { "Spain", "spanish" }, { "Sweden", "swedish" }, { "Thailand", "rtn" }, { "NewZealand", "rnzn" },
        { "New_Zealand", "rnzn" }, { "Israel", "israeli" }, { "UAE", "uae" }, { "Qatar", "qatari" }, { "Kuwait", "kuwaiti" },
        { "Saudi", "saudi" }, { "Saudi_Arabia", "saudi" }, { "Brazil", "brazilian" }, { "India", "indian" },
        { "Chile", "chilean" }, { "Morocco", "moroccan" }, { "Nigeria", "nigerian" }, { "Kenya", "kenyan" },
        { "Iran", "iranian" }, { "North_Korea", "kpan" }, { "Vietnam", "vpn" }, { "Pakistan", "pakistani" },
        { "Algeria", "algerian" }, { "South_Africa", "south_african" },
    };

    private static readonly Regex Name = new Regex("^mno_[a-z0-9_]+\\.(png|jpg)$", RegexOptions.CultureInvariant);

    internal sealed class Face
    {
        internal readonly string File;
        internal readonly bool Woman;
        internal Face(string file, bool woman) { File = file; Woman = woman; }
    }

    internal static IEnumerable<string> Nations => Navies.Keys;

    // The navy id for a nation, or null: such a commander has no picture and
    // the game's page stays as it is.
    internal static string NavyOf(string nation) =>
        nation != null && Navies.TryGetValue(nation.Trim(), out string navy) ? navy : null;

    // The faces of one nation, in the manifest's order (file name order within
    // a navy), each once. `all` gives navy, file and whether it is a woman's.
    internal static List<Face> Pool(IEnumerable<Tuple<string, string, bool>> all, string nation)
    {
        var pool = new List<Face>();
        string navy = NavyOf(nation);
        if (navy == null || all == null) return pool;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var one in all)
            if (one != null && one.Item1 == navy && one.Item2 != null && Name.IsMatch(one.Item2) && seen.Add(one.Item2))
                pool.Add(new Face(one.Item2, one.Item3));
        return pool;
    }

    // The face shown before the player has chosen: always the same one for a
    // name, and a man's while the pool has one, since the game draws its names
    // from men's lists. -1 for an empty pool.
    internal static int First(IList<Face> pool, string commander)
    {
        if (pool == null || pool.Count == 0) return -1;
        var men = Enumerable.Range(0, pool.Count).Where(i => !pool[i].Woman).ToList();
        if (men.Count == 0) men = Enumerable.Range(0, pool.Count).ToList();
        uint hash = 2166136261;
        foreach (char c in (commander ?? "").Trim().ToLowerInvariant()) { hash ^= c; hash *= 16777619; }
        return men[(int)(hash % (uint)men.Count)];
    }

    // The saved face's place in the pool, or the first one's when nothing is
    // saved, the name is not one of MNO's or the picture is no longer shipped.
    internal static int Saved(IList<Face> pool, string saved, string commander)
    {
        if (pool == null || pool.Count == 0) return -1;
        if (!string.IsNullOrWhiteSpace(saved) && Name.IsMatch(saved.Trim()))
            for (int i = 0; i < pool.Count; i++)
                if (pool[i].File == saved.Trim()) return i;
        return First(pool, commander);
    }

    // One face on (step 1) or back (step -1), round the pool.
    internal static int Step(int at, int count, int step)
    {
        if (count <= 0) return -1;
        return (((at < 0 ? 0 : at) + step) % count + count) % count;
    }

    internal static string Count(int at, int count) => count <= 0 || at < 0 ? "" : (at + 1) + " / " + count;

    // A first name for the face, while the name is still one the game or this
    // code gave (`edited` false). A woman's face takes a woman's name from the
    // navy's list, always the same one for a face; going back to a man's face
    // gives back the name that was there (`before`). Null: leave the name.
    internal static string FirstName(Face face, IList<string> women, string now, string given, string before, bool edited)
    {
        if (face == null || edited) return null;
        if (face.Woman) return women == null || women.Count == 0 ? null : Of(face, women);
        return given != null && now == given && !string.IsNullOrWhiteSpace(before) ? before : null;
    }

    private static string Of(Face face, IList<string> women)
    {
        uint hash = 2166136261;
        foreach (char c in face.File) { hash ^= c; hash *= 16777619; }
        return women[(int)(hash % (uint)women.Count)];
    }

    // A whole name in one box (the campaign's start page): its first word,
    // and the name with another first word.
    internal static string FirstOf(string whole)
    {
        string name = (whole ?? "").Trim();
        int gap = name.IndexOf(' ');
        return gap < 0 ? name : name.Substring(0, gap);
    }

    internal static string WithFirst(string whole, string first)
    {
        string name = (whole ?? "").Trim();
        int gap = name.IndexOf(' ');
        return gap < 0 ? first : first + name.Substring(gap);
    }

    // Two spellings of one campaign file: the game normalises the one it keeps.
    internal static bool SamePath(string a, string b)
    {
        string N(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return null;
            string full;
            try { full = System.IO.Path.GetFullPath(p.Trim()); } catch { full = p.Trim(); }
            return full.Replace('\\', '/').TrimEnd('/');
        }
        string x = N(a), y = N(b);
        return x != null && y != null && string.Equals(x, y, StringComparison.OrdinalIgnoreCase);
    }
}
