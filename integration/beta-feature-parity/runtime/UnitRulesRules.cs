using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// MNO unit rules (owner, 19 Dec 2026: MNO's upgrades should reach every unit
// and add-on in any scenario, "but not in a way that creates this consistent
// need for updates from my end", and not by overriding authors' updates:
// "I would appreciate the added functionality of an update"). The rules only;
// UnitRules.cs reads the game.
//
// A rule says what a unit should be able to do in terms of the unit's own
// data, never a file name: "a launcher with ammunition, no magazine and no
// reload setting of its own can be reloaded alongside a supply ship". The
// rules themselves are data, integration/unit-rules/rules.json (format
// mno-unit-rules/1), compiled into UnitRulesData.g.cs by
// integration/unit-rules/unit_rules.py csharp; the same file drives the
// build-time #!extend patches, so the two can never say different things.
//
// A rule works on the game's merged view of a unit (every patch, the winning
// file, an alias file's target as shipped, the prepends: what IniHandler.open
// leaves in get_Data) and only ADDS keys the unit does not have. A key the
// author set, even to False, stays the author's; so does every key a rule
// does not name, so an author's update reaches the game unchanged. The
// game's own units are left alone unless a rule says otherwise (base-game
// figures are the developers' calibration), and a rule can leave out units
// whose service ended before a year (from the unit's _variants file).
internal sealed class UnitRule
{
	internal readonly string Id;

	internal readonly string Summary;

	// The unit folder ("vessels"); the rule reads <folder>/<id>.ini only.
	internal readonly string Folder;

	// File names ending so (before .ini) are left out ("_variants").
	internal readonly string SkipSuffix;

	// 0: any service date. Otherwise a unit whose every variant left service
	// before this year is left out; an undated unit is taken as current.
	internal readonly int InServiceFrom;

	internal readonly bool GameUnits;

	internal readonly Regex[] Sections;

	internal readonly Regex[] SkipSections;

	internal readonly Regex[] Has;

	internal readonly Regex[] Lacks;

	internal readonly KeyValuePair<string, string>[] Set;

	// A list rule ("merge_list"): the [ListSection] ListKey value is every
	// name any list on the unit names (UnitRulesRules.MergeList); Set is empty.
	internal readonly string ListSection;

	internal readonly string ListKey;

	internal bool IsList => ListKey != null;

	internal static UnitRule MergeList(string id, string summary, string folder, string skipSuffix, int inServiceFrom, bool gameUnits, string section, string key)
	{
		return new UnitRule(id, summary, folder, skipSuffix, inServiceFrom, gameUnits, section, key);
	}

	private UnitRule(string id, string summary, string folder, string skipSuffix, int inServiceFrom, bool gameUnits, string section, string key)
	{
		if (string.IsNullOrEmpty(section) || string.IsNullOrEmpty(key))
		{
			throw new ArgumentException("a list rule names its section and key");
		}
		Id = id;
		Summary = summary;
		Folder = folder;
		SkipSuffix = skipSuffix ?? string.Empty;
		InServiceFrom = inServiceFrom;
		GameUnits = gameUnits;
		Sections = Array.Empty<Regex>();
		SkipSections = Array.Empty<Regex>();
		Has = Array.Empty<Regex>();
		Lacks = Array.Empty<Regex>();
		Set = Array.Empty<KeyValuePair<string, string>>();
		ListSection = section;
		ListKey = key;
	}

	internal UnitRule(string id, string summary, string folder, string skipSuffix, int inServiceFrom, bool gameUnits,
		string[] sections, string[] skipSections, string[] has, string[] lacks, string[] set)
	{
		if (set == null || set.Length == 0 || set.Length % 2 != 0)
		{
			throw new ArgumentException("a rule sets key/value pairs", "set");
		}
		Id = id;
		Summary = summary;
		Folder = folder;
		SkipSuffix = skipSuffix ?? string.Empty;
		InServiceFrom = inServiceFrom;
		GameUnits = gameUnits;
		Sections = Patterns(sections);
		SkipSections = Patterns(skipSections);
		Has = Patterns(has);
		Lacks = Patterns(lacks);
		var pairs = new List<KeyValuePair<string, string>>();
		for (int i = 0; i < set.Length; i += 2)
		{
			pairs.Add(new KeyValuePair<string, string>(set[i], set[i + 1]));
		}
		Set = pairs.ToArray();
	}

	// Python's re.fullmatch with re.I, as unit_rules.py reads the same patterns.
	private static Regex[] Patterns(string[] patterns)
	{
		return (patterns ?? Array.Empty<string>())
			.Select(p => new Regex("^(?:" + p + ")$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
			.ToArray();
	}
}

internal static class UnitRulesRules
{
	private static readonly Regex ServiceDate = new Regex("^\\s*(\\d{4})\\s*\\|\\s*(\\d{4})", RegexOptions.CultureInvariant);

	// "<anything>/<folder>/<name>.ini", either slash, any case; never the
	// <folder>_overwrite patch folders and never a skipped name.
	internal static bool IsUnitFile(UnitRule rule, string path)
	{
		if (rule == null || string.IsNullOrEmpty(path))
		{
			return false;
		}
		string p = path.Replace('\\', '/');
		if (!p.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		int slash = p.LastIndexOf('/');
		if (slash <= 0)
		{
			return false;
		}
		int parent = p.LastIndexOf('/', slash - 1);
		string folder = p.Substring(parent + 1, slash - parent - 1);
		if (!string.Equals(folder, rule.Folder, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		string stem = p.Substring(slash + 1, p.Length - slash - 1 - 4);
		return stem.Length > 0 && (rule.SkipSuffix.Length == 0 || !stem.EndsWith(rule.SkipSuffix, StringComparison.OrdinalIgnoreCase));
	}

	// The game's own files live under StreamingAssets/original.
	internal static bool IsGameFile(string path)
	{
		return !string.IsNullOrEmpty(path)
			&& path.Replace('\\', '/').IndexOf("/StreamingAssets/original/", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	// The last year any variant is in service (ServiceDate=from|to), or null
	// when the file has none.
	internal static int? ServiceEnd(IEnumerable<string> variantsLines)
	{
		int? end = null;
		if (variantsLines == null)
		{
			return null;
		}
		foreach (string raw in variantsLines)
		{
			string line = LoadoutMergeRules.StripComment(raw);
			if (string.IsNullOrEmpty(line) || line.StartsWith(";", StringComparison.Ordinal))
			{
				continue;
			}
			int eq = line.IndexOf('=');
			if (eq <= 0 || !string.Equals(line.Substring(0, eq).Trim(), "ServiceDate", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			Match m = ServiceDate.Match(line.Substring(eq + 1));
			if (m.Success)
			{
				int year = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
				end = end.HasValue ? Math.Max(end.Value, year) : year;
			}
		}
		return end;
	}

	// Null when the unit is in the rule's scope, else why not.
	internal static string OutOfScope(UnitRule rule, string path, int? serviceEnd)
	{
		if (!IsUnitFile(rule, path))
		{
			return "not a " + rule.Folder + " file";
		}
		if (!rule.GameUnits && IsGameFile(path))
		{
			return "the game's own unit";
		}
		if (rule.InServiceFrom > 0 && serviceEnd.HasValue && serviceEnd.Value < rule.InServiceFrom)
		{
			return "out of service by " + serviceEnd.Value;
		}
		return null;
	}

	// Sets the rule's keys on every matching section of the merged data that
	// lacks them; returns the sections changed (empty when none). Keys are
	// written in the rule's spelling; a key the section has in any case stays.
	internal static List<string> Apply(Dictionary<string, Dictionary<string, string>> data, UnitRule rule)
	{
		var changed = new List<string>();
		if (data == null || rule == null || rule.IsList)
		{
			return changed;
		}
		foreach (KeyValuePair<string, Dictionary<string, string>> section in data.ToList())
		{
			Dictionary<string, string> kv = section.Value;
			if (kv == null || !rule.Sections.Any(r => r.IsMatch(section.Key)) || rule.SkipSections.Any(r => r.IsMatch(section.Key)))
			{
				continue;
			}
			if (!rule.Has.All(r => kv.Any(e => r.IsMatch(e.Key) && !string.IsNullOrWhiteSpace(e.Value))))
			{
				continue;
			}
			if (rule.Lacks.Any(r => kv.Keys.Any(k => r.IsMatch(k))))
			{
				continue;
			}
			bool any = false;
			foreach (KeyValuePair<string, string> set in rule.Set)
			{
				if (!kv.Keys.Any(k => string.Equals(k, set.Key, StringComparison.OrdinalIgnoreCase)))
				{
					kv[set.Key] = set.Value;
					any = true;
				}
			}
			if (any)
			{
				changed.Add(section.Key);
			}
		}
		return changed;
	}

	// The value one file itself sets for [section] key, first occurrence, as
	// the game reads a line; null when the file sets none. "#!" lines are the
	// game's directives, not keys.
	internal static string OwnValue(IEnumerable<string> lines, string section, string key)
	{
		if (lines == null)
		{
			return null;
		}
		bool inSection = false;
		foreach (string raw in lines)
		{
			if (raw == null || raw.TrimStart().StartsWith("#!", StringComparison.Ordinal))
			{
				continue;
			}
			string line = LoadoutMergeRules.StripComment(raw);
			if (string.IsNullOrEmpty(line) || line.StartsWith(";", StringComparison.Ordinal))
			{
				continue;
			}
			if (line.StartsWith("[", StringComparison.Ordinal))
			{
				int close = line.IndexOf(']');
				inSection = close > 0 && string.Equals(line.Substring(1, close - 1).Trim(), section, StringComparison.OrdinalIgnoreCase);
				continue;
			}
			int eq = line.IndexOf('=');
			if (inSection && eq > 0 && string.Equals(line.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase))
			{
				return line.Substring(eq + 1).Trim();
			}
		}
		return null;
	}

	// Every list on the unit in the game's order: its #!extend files (top of
	// the Mod Manager first), the winning file's own (an #!alias file's own,
	// never its target's, as the game reads it), then its #!prepend files.
	internal static List<string> ListsFor(IEnumerable<IEnumerable<string>> extend, IEnumerable<string> baseLines, IEnumerable<IEnumerable<string>> prepend, string section, string key)
	{
		var lists = new List<string>();
		foreach (IEnumerable<string> file in (extend ?? Enumerable.Empty<IEnumerable<string>>()).Concat(new IEnumerable<string>[1] { baseLines }).Concat(prepend ?? Enumerable.Empty<IEnumerable<string>>()))
		{
			string value = OwnValue(file, section, key);
			if (value != null)
			{
				lists.Add(value);
			}
		}
		return lists;
	}

	// The game keeps the first list it meets (the highest patch). This keeps
	// that list as it is, in its order, and appends every name another list on
	// the same unit names that it lacks, once, ignoring case: so an author's
	// later additions come through beside a patch written before them. A unit
	// with no list (a deck that takes anything) is left alone, and removals are
	// not kept: a name a lower list drops stays when another list names it.
	// Returns the new value, or null when nothing changes.
	internal static string MergeList(IDictionary<string, Dictionary<string, string>> data, UnitRule rule, IEnumerable<string> lists, out List<string> added)
	{
		added = new List<string>();
		if (data == null || rule == null || !rule.IsList)
		{
			return null;
		}
		string sectionName = data.Keys.FirstOrDefault(k => string.Equals(k, rule.ListSection, StringComparison.OrdinalIgnoreCase));
		if (sectionName == null || !(data[sectionName] is Dictionary<string, string> kv))
		{
			return null;
		}
		string keyName = kv.Keys.FirstOrDefault(k => string.Equals(k, rule.ListKey, StringComparison.OrdinalIgnoreCase));
		if (keyName == null || string.IsNullOrWhiteSpace(kv[keyName]))
		{
			return null;
		}
		List<string> names = LoadoutMergeRules.Names(kv[keyName]);
		foreach (string other in lists ?? Enumerable.Empty<string>())
		{
			foreach (string name in LoadoutMergeRules.Names(other))
			{
				if (!names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
				{
					names.Add(name);
					added.Add(name);
				}
			}
		}
		if (added.Count == 0)
		{
			return null;
		}
		kv[keyName] = string.Join(",", names);
		return kv[keyName];
	}
}
