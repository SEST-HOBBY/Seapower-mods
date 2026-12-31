using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// Loading screens that follow the player's nation, the pure part
// (NationLoading.cs does the game side): the list of photographs by nation
// (Gallery/loading_nations.tsv), which kind of load a loading screen is for,
// whose mission a mission file is, and which photograph comes next. No game
// types, so tests/NationLoadingTests.cs compiles this file in.
internal static class NationLoadingRules
{
    internal const string List = "loading_nations.tsv";
    // A nation with fewer photographs than this takes turns with the game's
    // own draw, so one picture is not all a player of that nation ever sees.
    internal const int Enough = 3;

    internal enum Kind { Other, Mission, Campaign }

    // Other names missions and other mods give a nation, to the game's own
    // (a unit file's Nation=), which the list is written in.
    private static readonly Dictionary<string, string> Alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "USA", "US" }, { "United_States", "US" }, { "America", "US" }, { "Russia", "Soviet" }, { "USSR", "Soviet" },
        { "RU", "Soviet" }, { "Soviet_Union", "Soviet" }, { "Russian_Federation", "Soviet" }, { "Taiwan", "RoC" },
        { "GER", "Germany" }, { "West_Germany", "Germany" }, { "FRG", "Germany" }, { "New_Zealand", "NewZealand" },
        { "NZ", "NewZealand" }, { "Britain", "UK" }, { "United_Kingdom", "UK" }, { "GB", "UK" }, { "PRC", "China" },
        { "Korea", "South_Korea" }, { "ROK", "South_Korea" }, { "SouthKorea", "South_Korea" }, { "DPRK", "North_Korea" },
        { "NorthKorea", "North_Korea" }, { "Saudi_Arabia", "Saudi" }, { "Holland", "Netherlands" },
        { "SouthAfrica", "South_Africa" },
    };

    private static readonly Regex Picture = new Regex("^images/[A-Za-z0-9_./-]+\\.(jpg|jpeg|png)$", RegexOptions.CultureInvariant);
    private static readonly Regex Unit = new Regex("^(Vessel|Submarine|Aircraft|Helicopter)[0-9]+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    // A nation as the list writes it: trimmed, spaces as underscores, the
    // other names brought to the game's. Null for nothing.
    internal static string Canon(string nation)
    {
        if (string.IsNullOrWhiteSpace(nation)) return null;
        string n = Regex.Replace(nation.Trim(), "\\s+", "_");
        return Alias.TryGetValue(n, out string game) ? game : n;
    }

    // The list file's text: nation, tab, a picture under Gallery/images. A
    // line that is anything else is left out, and so is a picture named twice
    // for a nation. Nations are found whatever their case.
    internal static Dictionary<string, List<string>> Parse(string text)
    {
        var pools = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in (text ?? "").Split('\n'))
        {
            string line = raw.Trim('\r', ' ');
            if (line.Length == 0 || line[0] == '#') continue;
            string[] cells = line.Split('\t');
            if (cells.Length != 2) continue;
            string nation = Canon(cells[0]), file = cells[1].Trim();
            if (nation == null || !Picture.IsMatch(file) || file.Contains("..") || file.Contains("//")) continue;
            if (!pools.TryGetValue(nation, out List<string> pool)) pools[nation] = pool = new List<string>();
            if (!pool.Contains(file, StringComparer.OrdinalIgnoreCase)) pool.Add(file);
        }
        return pools;
    }

    // What a loading screen is for, from the names of its steps. A mission (a
    // scenario, a campaign's mission, a GCO battle, a saved game) loads the
    // mission scene; going back to a campaign, or opening one, names the
    // campaign; anything else (the start of the game, the menu, the mission
    // editor, the encyclopedia) is the game's own.
    internal static Kind KindOf(IEnumerable<string> steps)
    {
        bool campaign = false;
        foreach (string step in steps ?? Enumerable.Empty<string>())
        {
            if (step == null) continue;
            if (step == "LoadMission") return Kind.Mission;
            if (step.StartsWith("LoadCampaign", StringComparison.Ordinal) || step.IndexOf("campaign return", StringComparison.OrdinalIgnoreCase) >= 0
                || step.IndexOf("campaign mission result", StringComparison.OrdinalIgnoreCase) >= 0) campaign = true;
        }
        return campaign ? Kind.Campaign : Kind.Other;
    }

    internal sealed class UnitRef
    {
        internal readonly string Folder, Type, Nation;
        internal UnitRef(string folder, string type, string nation) { Folder = folder; Type = type; Nation = nation; }
    }

    // Reads a mission or saved game line by line and stops as soon as it knows
    // whose it is: [Mission] names the player's side (PlayerTaskforce, the
    // first side when it does not) and may name each side's nation
    // (Taskforce1_Nation). When it names none, or one the list has no
    // photographs for ("Blue"), the player's ships and aircraft are collected
    // instead, up to MaxUnits, for NationLoading to ask the game about.
    internal sealed class MissionReader
    {
        internal const int MaxLines = 40000, MaxUnits = 24;
        private readonly Func<string, bool> known;
        private readonly Dictionary<string, string> nations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<UnitRef> units = new List<UnitRef>();
        private string section = "", player, kind, type, nation;
        private bool inMission, missionSeen, unitOpen;
        private int lines;

        internal MissionReader(Func<string, bool> known) { this.known = known ?? (n => false); }

        internal string Player => string.IsNullOrWhiteSpace(player) ? "Taskforce1" : player.Trim();

        // The nation the file names for the player's side, as the list writes it.
        internal string Declared => nations.TryGetValue(Player, out string n) ? Canon(n) : null;

        internal IReadOnlyList<UnitRef> Units => units;

        // True when no more lines are needed.
        internal bool Feed(string line)
        {
            if (++lines > MaxLines) { Close(); return true; }
            line = (line ?? "").Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '#') return false;
            if (line[0] == '[' && line[line.Length - 1] == ']')
            {
                Close();
                if (inMission && Settled) return true;
                section = line.Substring(1, line.Length - 2).Trim();
                inMission = section.Equals("Mission", StringComparison.OrdinalIgnoreCase);
                missionSeen |= inMission;
                Open();
                return units.Count >= MaxUnits;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) return false;
            string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
            if (inMission)
            {
                if (key.Equals("PlayerTaskforce", StringComparison.OrdinalIgnoreCase)) player = value;
                else if (key.EndsWith("_Nation", StringComparison.OrdinalIgnoreCase)) nations[key.Substring(0, key.Length - 7)] = value;
            }
            else if (unitOpen)
            {
                if (key.Equals("Type", StringComparison.OrdinalIgnoreCase)) type = value;
                else if (key.Equals("Nation", StringComparison.OrdinalIgnoreCase)) nation = value;
            }
            return false;
        }

        // The file has ended.
        internal void End() { Close(); }

        private bool Settled { get { string d = Declared; return d != null && known(d); } }

        private void Open()
        {
            unitOpen = false; kind = type = nation = null;
            if (!missionSeen || inMission || Settled) return;
            string p = Player;
            if (section.Length <= p.Length || !section.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return;
            Match m = Unit.Match(section.Substring(p.Length));
            if (!m.Success) return;
            unitOpen = true;
            kind = m.Groups[1].Value.ToLowerInvariant();
        }

        private void Close()
        {
            if (unitOpen && !string.IsNullOrWhiteSpace(type) && units.Count < MaxUnits)
            {
                string id = type.Split(',')[0].Trim();
                if (Regex.IsMatch(id, "^[A-Za-z0-9_.+-]+$"))
                    units.Add(new UnitRef(kind == "vessel" || kind == "submarine" ? "vessels" : "aircraft", id, string.IsNullOrWhiteSpace(nation) ? null : nation));
            }
            unitOpen = false;
        }
    }

    // The nation most of a force belongs to, of the nations the list has
    // photographs for; the first named wins a tie. Null when none has any.
    internal static string Majority(IEnumerable<string> nations, Func<string, bool> known)
    {
        var count = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        foreach (string raw in nations ?? Enumerable.Empty<string>())
        {
            string n = Canon(raw);
            if (n == null || known == null || !known(n)) continue;
            if (!count.ContainsKey(n)) { count[n] = 0; order.Add(n); }
            count[n]++;
        }
        string best = null;
        foreach (string n in order) if (best == null || count[n] > count[best]) best = n;
        return best;
    }

    // Whether this load shows the nation's photograph: always with Enough of
    // them, every other time with fewer. `shown` counts that nation's loads.
    internal static bool Shows(int photographs, int shown) => photographs >= Enough || (photographs > 0 && shown % 2 == 0);

    // The next photograph of `count`: the one `roll` draws (any number), moved
    // on by one when it is the one shown last. -1 without photographs.
    internal static int Next(int count, int last, int roll)
    {
        if (count <= 0) return -1;
        int at = (int)((uint)roll % (uint)count);
        return count > 1 && at == last ? (at + 1) % count : at;
    }

    // The game's key for a picture it has cached (LoadScreen.NormalizeCacheKey).
    internal static string CacheKey(string path) => (path ?? "").Replace('\\', '/').TrimStart('/').ToLowerInvariant();
}
