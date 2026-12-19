using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Sest.RuntimeFixes;

// 1.12 loadout merge (owner card, 19 Dec 2026: "Merge every mod's
// loadouts"). The rules only; LoadoutMerge.cs reads the game.
//
// How the game builds an aircraft (Seapower-Scripts 261216, IniHandler.open
// and ReadFileToIni): every mod's "#!extend aircraft/<id>.ini" patch is read
// first, top of the Mod Manager list first, then the winning whole file, then
// its "#!prepend" files, and each key keeps the FIRST value it meets. Loadout
// sections ([WeaponSystem<N><Loadout>]) therefore add up across mods, but
// [WeaponSystems] AvailableLoadouts is one key: the highest patch's list is the
// whole list, and every load another mod adds below it is never offered (or
// MNO's own are dropped when a patch below MNO's file restates the list).
//
// The merge keeps the game's list exactly as it is, in its order, and appends
// every name another list on the same aircraft offers (patches top first, then
// the whole file, then prepends) that the game's list lacks, once, ignoring
// case. An #!alias file offers its own list, never its target's (ListsFor). Removals are not kept: a load a lower list leaves out stays when
// another list offers it.
//
// A list is taken only when it was written for this airframe: every name in it
// is already on the game's list or has a section here ([WeaponSystem<N><name>]).
// A list that names loads this aircraft does not have was written for another
// mod's version of the jet (ADM-160-N MALD-N, FAMM and P2027 repeat US Naval
// Aviation's Super Hornet list; MNO flies U.S. Navy 2027's airframe), so its
// own loads name that jet's station numbers and would hang stores in the wrong
// places: the whole list is left out. So is everything on a list from a mod
// that is not ticked (its sections are missing).
internal static class LoadoutMergeRules
{
	internal const string Section = "WeaponSystems";

	internal const string Key = "AvailableLoadouts";

	private static readonly Regex LoadoutSection = new Regex("^WeaponSystem(\\d+)(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	// The game cuts a line at "//" or "#" (IniHandler commentRegex).
	internal static string StripComment(string line)
	{
		if (line == null)
		{
			return null;
		}
		int cut = line.Length;
		int slash = line.IndexOf("//", StringComparison.Ordinal);
		if (slash >= 0)
		{
			cut = slash;
		}
		int hash = line.IndexOf('#');
		if (hash >= 0 && hash < cut)
		{
			cut = hash;
		}
		return line.Substring(0, cut).Trim();
	}

	internal static List<string> Names(string value)
	{
		List<string> list = new List<string>();
		if (string.IsNullOrEmpty(value))
		{
			return list;
		}
		foreach (string part in StripComment(value).Split(','))
		{
			string name = part.Trim();
			if (name.Length > 0 && !list.Any((string n) => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
			{
				list.Add(name);
			}
		}
		return list;
	}

	// The list one file itself sets: [WeaponSystems] AvailableLoadouts, first
	// occurrence, as the game reads it. Null when the file sets none.
	internal static string OwnList(IEnumerable<string> lines)
	{
		if (lines == null)
		{
			return null;
		}
		bool inSection = false;
		foreach (string raw in lines)
		{
			string line = raw?.Trim() ?? string.Empty;
			if (line.StartsWith("[", StringComparison.Ordinal))
			{
				int end = line.IndexOf(']');
				string name = (end > 0) ? line.Substring(1, end - 1).Trim() : string.Empty;
				inSection = string.Equals(name, Section, StringComparison.OrdinalIgnoreCase);
				continue;
			}
			if (!inSection)
			{
				continue;
			}
			string text = StripComment(line);
			int eq = text.IndexOf('=');
			if (eq > 0 && string.Equals(text.Substring(0, eq).Trim(), Key, StringComparison.OrdinalIgnoreCase))
			{
				return text.Substring(eq + 1).Trim();
			}
		}
		return null;
	}

	// The lists on one aircraft besides the game's result, in the game's
	// order: each #!extend file's own list (top of the Mod Manager first), the
	// file's own list, then each #!prepend file's. An "#!alias" file counts
	// with its OWN list only: the game reads the alias file's keys over its
	// target's, so a list the alias file sets is the list the game uses (the
	// Spanish, Danish and German stand-ins narrow their parent's loads that
	// way), and with none set the target's list is already the game's result.
	// The target's list is never added (19 Dec 2026 PC run: reading it gave
	// 12 aliased aircraft their parent aircraft's loads).
	internal static List<string> ListsFor(IEnumerable<IEnumerable<string>> extend, IEnumerable<string> baseLines, IEnumerable<IEnumerable<string>> prepend)
	{
		List<string> lists = new List<string>();
		void Take(IEnumerable<string> lines)
		{
			string own = OwnList(lines);
			if (!string.IsNullOrWhiteSpace(own))
			{
				lists.Add(own);
			}
		}
		foreach (IEnumerable<string> file in extend ?? Enumerable.Empty<IEnumerable<string>>())
		{
			Take(file);
		}
		Take(baseLines);
		foreach (IEnumerable<string> file in prepend ?? Enumerable.Empty<IEnumerable<string>>())
		{
			Take(file);
		}
		return lists;
	}

	// Loads the aircraft has a section for, from its merged section names.
	internal static HashSet<string> LoadoutsWithSections(IEnumerable<string> sectionNames)
	{
		HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string name in sectionNames ?? Enumerable.Empty<string>())
		{
			Match match = LoadoutSection.Match(name?.Trim() ?? string.Empty);
			if (match.Success)
			{
				set.Add(match.Groups[2].Value.Trim());
			}
		}
		return set;
	}

	// The game's list with the fitting lists' loads appended. Returns current
	// itself (the same string) when nothing is added. refused counts the lists
	// left out because they name loads this aircraft lacks.
	internal static string Merge(string current, IEnumerable<string> others, ISet<string> withSections, out List<string> added, out int refused)
	{
		added = new List<string>();
		refused = 0;
		List<string> names = Names(current);
		foreach (string other in others ?? Enumerable.Empty<string>())
		{
			List<string> list = Names(other);
			List<string> fresh = list.Where((string name) => !names.Any((string n) => string.Equals(n, name, StringComparison.OrdinalIgnoreCase))).ToList();
			if (fresh.Count == 0)
			{
				continue;
			}
			if (withSections == null || fresh.Any((string name) => !withSections.Contains(name)))
			{
				refused++;
				continue;
			}
			names.AddRange(fresh);
			added.AddRange(fresh);
		}
		if (added.Count == 0)
		{
			return current;
		}
		return string.Join(",", names);
	}

	// On the game's merged data: finds [WeaponSystems] AvailableLoadouts
	// (ignoring case, as the game's own lookups do), merges, writes the result
	// back. Returns the new value, or null when the aircraft has no list or
	// nothing was added.
	internal static string Apply(IDictionary<string, Dictionary<string, string>> data, IEnumerable<string> others, out List<string> added, out int refused)
	{
		added = new List<string>();
		refused = 0;
		if (data == null)
		{
			return null;
		}
		Dictionary<string, string> section = null;
		foreach (KeyValuePair<string, Dictionary<string, string>> pair in data)
		{
			if (string.Equals(pair.Key?.Trim(), Section, StringComparison.OrdinalIgnoreCase))
			{
				section = pair.Value;
				break;
			}
		}
		if (section == null)
		{
			return null;
		}
		string key = null;
		foreach (string k in section.Keys)
		{
			if (string.Equals(k?.Trim(), Key, StringComparison.OrdinalIgnoreCase))
			{
				key = k;
				break;
			}
		}
		if (key == null)
		{
			return null;
		}
		string current = section[key];
		string merged = Merge(current, others, LoadoutsWithSections(data.Keys), out added, out refused);
		if (ReferenceEquals(merged, current))
		{
			return null;
		}
		section[key] = merged;
		return merged;
	}

	// The aircraft folder only: <root>/aircraft/<id>.ini.
	internal static bool IsAircraftFile(string fullPath)
	{
		if (string.IsNullOrEmpty(fullPath) || !fullPath.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		string path = fullPath.Replace('\\', '/');
		int slash = path.LastIndexOf('/');
		if (slash <= 0)
		{
			return false;
		}
		int before = path.LastIndexOf('/', slash - 1);
		string folder = path.Substring(before + 1, slash - before - 1);
		return string.Equals(folder, "aircraft", StringComparison.OrdinalIgnoreCase);
	}

	// The start sweep (LoadoutMerge.Sweep) works each aircraft file once, on
	// several threads, the way the game's own IniPreloader reads its inis
	// (Parallel.ForEach over IniHandler.open). Both helpers are pure so the
	// tests can hold them; neither returns before every item is done.

	// Threads for the sweep: one fewer than the machine has (the game's own
	// threads keep running), at least 1, at most 8.
	internal static int Workers(int processors)
	{
		return Math.Max(1, Math.Min(8, processors - 1));
	}

	// Index of the first item for each key, in item order; null keys are left
	// out. A key seen again is a second handler for the same file: the sweep
	// gives it the first one's result afterwards, on its own thread.
	internal static List<int> FirstOfEach(IReadOnlyList<string> keys)
	{
		var seen = new HashSet<string>(StringComparer.Ordinal);
		var firsts = new List<int>();
		for (int i = 0; i < keys.Count; i++)
		{
			if (keys[i] != null && seen.Add(keys[i]))
			{
				firsts.Add(i);
			}
		}
		return firsts;
	}

	// work(item) for every item on up to `workers` threads; results and errors
	// come back in item order (one item failing does not stop the others), so
	// the log reads the same whatever thread finished first. Returns after
	// the last item.
	internal static string[] RunInOrder<T>(IReadOnlyList<T> items, Func<T, string> work, int workers, out Exception[] errors)
	{
		var results = new string[items.Count];
		var failed = new Exception[items.Count];
		if (items.Count > 0)
		{
			Parallel.For(0, items.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, workers) }, i =>
			{
				try
				{
					results[i] = work(items[i]);
				}
				catch (Exception error)
				{
					failed[i] = error;
				}
			});
		}
		errors = failed;
		return results;
	}
}
