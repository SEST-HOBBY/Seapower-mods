using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sest.RuntimeFixes;

// The rules of LoadOrderOffer.cs, without the game: MNO's list is the
// [LoadOrderProfile_...] section at the end of the pack's LOAD-ORDER.txt, the
// same lines players could paste, so there is one list to keep.
internal static class LoadOrderOfferRules
{
	// The name in the Mod Manager. No version in it: the entry always holds
	// the list of the MNO that is installed.
	internal const string Name = "MNO recommended order";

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

	// The game's own list with MNO's entry first, once.
	internal static List<string> Offered(List<string> names)
	{
		List<string> all = new List<string> { Name };
		if (names != null)
		{
			foreach (string name in names)
			{
				if (!IsOffer(name))
				{
					all.Add(name);
				}
			}
		}
		return all;
	}
}
