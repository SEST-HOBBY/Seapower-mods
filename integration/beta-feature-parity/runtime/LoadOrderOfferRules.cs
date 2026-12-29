using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// The rules of LoadOrderOffer.cs, without the game: MNO's list is the
// [LoadOrderProfile_...] section at the end of the pack's LOAD-ORDER.txt, the
// same lines players could paste, so there is one list to keep.
internal static class LoadOrderOfferRules
{
	// The name of the section in usersettings.ini. No version in it: Load writes
	// the section fresh, so it can never be an older MNO's list. The version is
	// shown beside it instead (Label).
	internal const string Name = "MNO recommended order";

	// Where Save puts the player's own changes to that order. Under MNO's name
	// the next Load would write over them.
	internal const string OwnName = "My MNO order";

	internal const string MnoId = "3849057685";

	internal const string SectionPrefix = "LoadOrderProfile_";

	internal static bool IsOffer(string profile)
	{
		return profile != null && string.Equals(profile.Trim(), Name, StringComparison.OrdinalIgnoreCase);
	}

	// The Workshop ids of the profile section, in order. Anything that is not
	// a whole list (no section or two, a gap, a doubled id, a count that does
	// not fit) throws: a short list would switch mods off.
	internal static List<string> Read(string[] lines)
	{
		SortedDictionary<int, string> rows = new SortedDictionary<int, string>();
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		int sections = 0;
		int count = -1;
		bool inside = false;
		foreach (string raw in lines)
		{
			string line = raw.Trim();
			if (line.StartsWith("[", StringComparison.Ordinal))
			{
				inside = line.StartsWith("[" + SectionPrefix, StringComparison.OrdinalIgnoreCase) && line.EndsWith("]", StringComparison.Ordinal);
				sections += inside ? 1 : 0;
				continue;
			}
			int at = line.IndexOf('=');
			if (!inside || at < 0)
			{
				continue;
			}
			string key = line.Substring(0, at).Trim();
			string value = line.Substring(at + 1).Trim();
			if (key == "NumberOfModFiles")
			{
				count = int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);
				continue;
			}
			if (!key.StartsWith("Mod", StringComparison.Ordinal) || !key.EndsWith("Directory", StringComparison.Ordinal))
			{
				continue;
			}
			int number = int.Parse(key.Substring(3, key.Length - 12), NumberStyles.None, CultureInfo.InvariantCulture);
			string id = value.Split(',')[0].Trim();
			ulong.Parse(id, NumberStyles.None, CultureInfo.InvariantCulture);
			if (!seen.Add(id))
			{
				throw new FormatException("LOAD-ORDER.txt lists " + id + " twice");
			}
			rows.Add(number, id);
		}
		if (sections != 1 || rows.Count == 0 || rows.Count != count)
		{
			throw new FormatException("LOAD-ORDER.txt has " + sections + " profile sections and " + rows.Count + " mods for a count of " + count);
		}
		int next = 1;
		foreach (int number in rows.Keys)
		{
			if (number != next++)
			{
				throw new FormatException("LOAD-ORDER.txt has no Mod" + (next - 1) + "Directory");
			}
		}
		return new List<string>(rows.Values);
	}

	// The section as the game writes a profile: "folder,ticked,Workshop id".
	internal static List<KeyValuePair<string, string>> Section(List<string> ids)
	{
		List<KeyValuePair<string, string>> section = new List<KeyValuePair<string, string>>();
		for (int i = 0; i < ids.Count; i++)
		{
			section.Add(new KeyValuePair<string, string>("Mod" + (i + 1).ToString(CultureInfo.InvariantCulture) + "Directory", ids[i] + ",True," + ids[i]));
		}
		section.Add(new KeyValuePair<string, string>("NumberOfModFiles", ids.Count.ToString(CultureInfo.InvariantCulture)));
		return section;
	}

	// "MNO 1.2.14" out of the pack's _info.ini, where the Mod Manager's text
	// about MNO starts with it; empty when it is not there.
	internal static string Version(string[] info)
	{
		foreach (string line in info ?? new string[0])
		{
			Match match = Regex.Match(line, @"^\s*Description\s*=\s*MNO (\d+(?:\.\d+)+)");
			if (match.Success)
			{
				return match.Groups[1].Value;
			}
		}
		return "";
	}

	// The saved profiles of usersettings.ini as the game reads them: the first
	// section of a name counts, and so do its first NumberOfModFiles rows. Each
	// is the mods it names (folder and Workshop id) and whether it ticks MNO.
	internal sealed class Saved
	{
		internal readonly HashSet<string> Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		internal bool Mno;
	}

	internal static Dictionary<string, Saved> Profiles(string[] settings)
	{
		Dictionary<string, Dictionary<string, string>> sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
		Dictionary<string, string> section = null;
		foreach (string raw in settings ?? new string[0])
		{
			string line = Regex.Split(raw, "//|#")[0].Trim();
			if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
			{
				string name = line.Substring(1, line.Length - 2);
				section = null;
				if (name.StartsWith(SectionPrefix, StringComparison.Ordinal) && !sections.ContainsKey(name))
				{
					sections[name] = section = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
				}
				continue;
			}
			int at = line.IndexOf('=');
			if (section != null && at > 0)
			{
				string key = line.Substring(0, at).Trim();
				if (!section.ContainsKey(key))
				{
					section[key] = line.Substring(at + 1).Trim();
				}
			}
		}
		Dictionary<string, Saved> profiles = new Dictionary<string, Saved>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, Dictionary<string, string>> entry in sections)
		{
			Saved saved = new Saved();
			string value;
			int count = 0;
			if (entry.Value.TryGetValue("NumberOfModFiles", out value))
			{
				int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count);
			}
			for (int i = 1; i <= count && i <= 10000; i++)
			{
				if (!entry.Value.TryGetValue("Mod" + i.ToString(CultureInfo.InvariantCulture) + "Directory", out value))
				{
					continue;
				}
				string[] parts = value.Split(',');
				string folder = parts[0].Trim();
				string id = parts.Length > 2 ? parts[2].Trim() : "";
				bool ticked;
				if (parts.Length < 2 || !bool.TryParse(parts[1].Trim(), out ticked))
				{
					ticked = parts.Length < 2;
				}
				saved.Names.Add(folder);
				saved.Names.Add(id);
				saved.Mno |= ticked && (folder == MnoId || id == MnoId);
			}
			profiles[entry.Key.Substring(SectionPrefix.Length)] = saved;
		}
		return profiles;
	}

	// How many mods of the installed MNO's list Load would switch off because
	// the profile does not name them: they joined after it was saved or pasted.
	// A mod it names unticked is the player's choice, a mod that is not
	// downloaded cannot be switched off, and a profile that does not tick MNO is
	// not one for MNO: none of them counts.
	internal static int Left(Saved profile, List<string> current, Predicate<string> installed)
	{
		int left = 0;
		if (profile != null && profile.Mno)
		{
			foreach (string id in current)
			{
				if (!profile.Names.Contains(id) && installed(id))
				{
					left++;
				}
			}
		}
		return left;
	}

	// The game's own list as shown, with MNO's entry and its version first, once.
	// "names" gets the real name behind each line, for Load, Save and Delete:
	// nothing in usersettings.ini is renamed.
	internal static List<string> Offered(List<string> profiles, string version, Func<string, int> left, Dictionary<string, string> names)
	{
		names.Clear();
		List<string> all = new List<string>();
		Add(all, names, Name, version.Length > 0 ? " (" + version + ")" : "");
		foreach (string profile in profiles ?? new List<string>())
		{
			if (!IsOffer(profile))
			{
				int count = left(profile);
				Add(all, names, profile, count == 0 ? "" : " (outdated: switches off " + count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " mod)" : " mods)"));
			}
		}
		return all;
	}

	private static void Add(List<string> all, Dictionary<string, string> names, string name, string note)
	{
		// A player's profile may have the very name a line would get.
		string shown = names.ContainsKey(name + note) ? name : name + note;
		names[shown] = name;
		all.Add(shown);
	}

	// The real name behind a line of the list. A name typed by hand is itself.
	internal static string Real(string shown, Dictionary<string, string> names)
	{
		string name;
		return shown != null && names.TryGetValue(shown.Trim(), out name) ? name : shown;
	}

	internal static string SaveAs(string shown, Dictionary<string, string> names)
	{
		string name = Real(shown, names);
		return IsOffer(name) ? OwnName : name;
	}
}
