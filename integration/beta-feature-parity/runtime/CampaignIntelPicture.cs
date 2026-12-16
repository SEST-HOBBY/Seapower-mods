using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// The campaign intelligence picture, the pure part (CampaignIntel.cs does the
// game side). A campaign that ships sest_intel.ini beside its campaign.ini
// (written by integration/campaign/campaign_intel.py) says, per Situation
// roster entry, what is known on the first day and which campaign variables
// raise it. No game types, so tests/CampaignIntelTests.cs compiles this file
// in and runs all of it.
//
//   Hidden  the game's "Unknown combatant / Assessed; identity unknown" row
//   Class   class and hull number, no name (the roster's ShowOnlyClassName)
//   Known   the entry as the roster has it
//
// An entry rises, never falls: to the highest level any of its true variables
// names; to Known once a unit of it is destroyed or a loss is confirmed; to at
// least Class once it has been fielded.
internal enum IntelLevel { Hidden = 0, Class = 1, Known = 2 }

internal sealed class IntelRule
{
    internal readonly IntelLevel Start;
    internal readonly List<KeyValuePair<IntelLevel, string>> Raises;

    internal IntelRule(IntelLevel start, List<KeyValuePair<IntelLevel, string>> raises)
    {
        Start = start;
        Raises = raises;
    }
}

internal sealed class IntelPicture
{
    internal const int Format = 1;

    readonly Dictionary<string, IntelRule> rules = new Dictionary<string, IntelRule>(StringComparer.OrdinalIgnoreCase);

    internal IntelLevel Default { get; private set; } = IntelLevel.Known;

    internal int Count => rules.Count;

    static string Key(string nation, string type) => (nation ?? "").Trim() + "|" + (type ?? "").Trim();

    static bool TryLevel(string text, out IntelLevel level) =>
        Enum.TryParse(text?.Trim() ?? "", ignoreCase: true, out level) && Enum.IsDefined(typeof(IntelLevel), level);

    // sest_intel.ini as text. Null when the file is not one this code reads
    // (no [Intel] Format=1): an unknown format is ignored, not guessed at.
    // A malformed entry line is skipped and reported through `problems`.
    internal static IntelPicture Parse(IEnumerable<string> lines, List<string> problems = null)
    {
        var picture = new IntelPicture();
        string section = "";
        bool format = false;
        int n = 0;
        foreach (string raw in lines)
        {
            n++;
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
            if (line[0] == '[' && line[line.Length - 1] == ']')
            {
                section = line.Substring(1, line.Length - 2).Trim();
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) { problems?.Add("line " + n + ": no key"); continue; }
            string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
            if (section.Equals("Intel", StringComparison.OrdinalIgnoreCase))
            {
                if (key.Equals("Format", StringComparison.OrdinalIgnoreCase)) format = value == Format.ToString();
                else if (key.Equals("Default", StringComparison.OrdinalIgnoreCase) && TryLevel(value, out var d)) picture.Default = d;
                continue;
            }
            if (!section.Equals("Entries", StringComparison.OrdinalIgnoreCase)) continue;
            int bar = key.IndexOf('|');
            string[] halves = value.Split(new[] { ';' }, 2);
            if (bar <= 0 || bar == key.Length - 1 || !TryLevel(halves[0], out var start))
            {
                problems?.Add("line " + n + ": " + key + " is not Nation|Type=Start;Level:Variable,...");
                continue;
            }
            var raises = new List<KeyValuePair<IntelLevel, string>>();
            bool ok = true;
            if (halves.Length > 1)
            {
                foreach (string part in halves[1].Split(','))
                {
                    if (part.Trim().Length == 0) continue;
                    string[] lv = part.Split(new[] { ':' }, 2);
                    if (lv.Length != 2 || !TryLevel(lv[0], out var level) || lv[1].Trim().Length == 0) { ok = false; break; }
                    raises.Add(new KeyValuePair<IntelLevel, string>(level, lv[1].Trim()));
                }
            }
            if (!ok) { problems?.Add("line " + n + ": " + key + " has a raise that is not Level:Variable"); continue; }
            picture.rules[Key(key.Substring(0, bar), key.Substring(bar + 1))] = new IntelRule(start, raises);
        }
        return format ? picture : null;
    }

    // "True,0," (LinearCampaign.SerializeCampaignVariable) -> true.
    internal static bool VariableIsTrue(string serialized)
    {
        if (string.IsNullOrEmpty(serialized)) return false;
        int comma = serialized.IndexOf(',');
        string head = (comma < 0 ? serialized : serialized.Substring(0, comma)).Trim();
        return head.Equals("True", StringComparison.OrdinalIgnoreCase) || head == "1";
    }

    internal bool Lists(string nation, string type) => rules.ContainsKey(Key(nation, type));

    // The level one Situation row shows. `isTrue` answers a campaign variable.
    internal IntelLevel Decide(string nation, string type, string status, int recordedKills, Func<string, bool> isTrue)
    {
        if (!rules.TryGetValue(Key(nation, type), out var rule)) return Default;
        IntelLevel level = rule.Start;
        foreach (var raise in rule.Raises)
            if (raise.Key > level && isTrue != null && isTrue(raise.Value)) level = raise.Key;
        if (string.Equals(status, "Destroyed", StringComparison.OrdinalIgnoreCase) || recordedKills > 0) level = IntelLevel.Known;
        else if (string.Equals(status, "Fielded", StringComparison.OrdinalIgnoreCase) && level < IntelLevel.Class) level = IntelLevel.Class;
        return level;
    }
}
