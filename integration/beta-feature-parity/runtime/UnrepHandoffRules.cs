using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// The pure half of UnrepHandoff (no game types, so the review tests run every
// case without Unity). See UnrepHandoff.cs for what the player gets.
internal static class UnrepHandoffRules
{
	// AGM-114's [CT] UNREP on the Steam Workshop: the regular item, and since
	// 27 Dec 2026 [CT] UNREP Beta (0.2.24, for 0.9.3-261216b), which players
	// use in place of it. Both carry the same fittings and format.
	internal const string UnrepWorkshopId = "3817593145";

	internal const string UnrepBetaWorkshopId = "3864104394";

	internal static readonly string[] UnrepWorkshopIds = { UnrepWorkshopId, UnrepBetaWorkshopId };

	internal enum Mode
	{
		Off,
		WhenUnrep
	}

	internal readonly struct Decision
	{
		internal readonly bool Active;

		internal readonly string Reason;

		internal Decision(bool active, string reason)
		{
			Active = active;
			Reason = reason;
		}
	}

	// One planned change to a ship's merged unit file: a key of MNO's taken out
	// of a supply section, or a whole supply section of MNO's that [CT] UNREP
	// does not use.
	internal readonly struct Removal
	{
		internal readonly string Section;

		// Null: the whole section.
		internal readonly string Key;

		internal Removal(string section, string key)
		{
			Section = section;
			Key = key;
		}

		public override string ToString()
		{
			return Key == null ? "[" + Section + "]" : Section + "." + Key;
		}
	}

	private static readonly Regex SupplySection = new Regex("^SupplySystem[0-9]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	// UnrepHandoff in [Runtime]: 1 (default) = hand over while [CT] UNREP is
	// enabled; 0 = MNO keeps its own supply sections always. Anything else
	// (the 1.10.2 test value "force" included) reads as 1: the handoff only
	// has [CT] UNREP's own files to go by, so it cannot act without them.
	internal static Mode ParseMode(string option)
	{
		string text = (option ?? string.Empty).Trim();
		if (text == "0" || text.Equals("off", StringComparison.OrdinalIgnoreCase) || text.Equals("false", StringComparison.OrdinalIgnoreCase))
		{
			return Mode.Off;
		}
		return Mode.WhenUnrep;
	}

	internal static Decision Decide(Mode mode, bool unrepEnabled)
	{
		if (mode == Mode.Off)
		{
			return new Decision(active: false, "off (UnrepHandoff=0): MNO's supply ships keep their own supply system");
		}
		return unrepEnabled
			? new Decision(active: true, "[CT] UNREP is enabled: on the ships it fits out as suppliers, its supply sections replace MNO's while its code runs")
			: new Decision(active: false, "[CT] UNREP is not enabled: MNO's supply ships keep their own supply system");
	}

	// The folder names under which usersettings.ini's [LoadOrder] has the
	// Workshop item enabled. A line is "ModNDirectory=<folder>,<True|False>
	// [,<steam id>]"; a Workshop folder is named by its id, 0.9.2+ also writes
	// the id third, and a local copy keeps its own folder name with the id.
	internal static List<string> EnabledFolders(IEnumerable<string> usersettings, string workshopId)
	{
		List<string> folders = new List<string>();
		if (usersettings == null || string.IsNullOrEmpty(workshopId))
		{
			return folders;
		}
		string section = string.Empty;
		foreach (string raw in usersettings)
		{
			string line = (raw ?? string.Empty).Trim();
			if (line.StartsWith("[", StringComparison.Ordinal))
			{
				section = line;
				continue;
			}
			if (!string.Equals(section, "[LoadOrder]", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			int equals = line.IndexOf('=');
			if (equals < 0 || !line.Substring(0, equals).Trim().EndsWith("Directory", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string[] parts = line.Substring(equals + 1).Split(',');
			if (parts.Length < 2 || !bool.TryParse(parts[1].Trim(), out bool enabled) || !enabled)
			{
				continue;
			}
			string folder = LastSegment(parts[0]);
			if (folder.Length > 0 && (folder == workshopId || (parts.Length >= 3 && parts[2].Trim() == workshopId)) && !folders.Contains(folder))
			{
				folders.Add(folder);
			}
		}
		return folders;
	}

	// The same for either [CT] UNREP item.
	internal static List<string> UnrepFolders(IReadOnlyCollection<string> usersettings)
	{
		List<string> folders = new List<string>();
		foreach (string id in UnrepWorkshopIds)
		{
			foreach (string folder in EnabledFolders(usersettings, id))
			{
				if (!folders.Contains(folder))
				{
					folders.Add(folder);
				}
			}
		}
		return folders;
	}

	internal static bool WorkshopItemEnabled(IEnumerable<string> usersettings, string workshopId)
	{
		return EnabledFolders(usersettings, workshopId).Count > 0;
	}

	// UnrepHandoffShips in [Runtime]: unit ids, comma separated, case
	// insensitive (the game runs on NTFS). Blank or absent = no limit: every
	// ship [CT] UNREP fits out as a supplier.
	internal static HashSet<string> ParseShips(string option)
	{
		HashSet<string> ships = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string part in (option ?? string.Empty).Split(','))
		{
			string id = part.Trim();
			if (id.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
			{
				id = id.Substring(0, id.Length - 4);
			}
			if (id.Length > 0)
			{
				ships.Add(id);
			}
		}
		return ships;
	}

	internal static bool Listed(string unit, HashSet<string> ships)
	{
		return !string.IsNullOrEmpty(unit) && (ships == null || ships.Count == 0 || ships.Contains(unit));
	}

	// Whether a file lies in a mod folder of one of these names (the Workshop
	// or local folder the game mounts), anywhere in its path.
	internal static bool InFolderNamed(string path, IEnumerable<string> folders)
	{
		if (string.IsNullOrEmpty(path) || folders == null)
		{
			return false;
		}
		string[] segments = path.Replace('\\', '/').Split('/');
		foreach (string folder in folders)
		{
			for (int i = 0; i < segments.Length - 1; i++)
			{
				if (string.Equals(segments[i], folder, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		return false;
	}

	// MNO's own [CT] UNREP fittings for its eight modern supply ships, which
	// [CT] UNREP does not fit out itself: integration/common/unrep_fittings.py
	// writes vessels_overwrite/<unit>_UNREP_SEST.ini (keep the two in step).
	// They are written in [CT] UNREP's format, so they count as its side.
	internal const string MnoFittingSuffix = "_UNREP_SEST.ini";

	// Whether an #!extend file merged into a unit is [CT] UNREP's side: one of
	// its own files (in a folder it is enabled from), or one of MNO's fittings
	// in its format (by name, under MNO's own folder only).
	internal static bool UnrepSide(string path, IEnumerable<string> unrepFolders, string mnoRoot)
	{
		if (InFolderNamed(path, unrepFolders))
		{
			return true;
		}
		if (string.IsNullOrEmpty(path) || !UnderRoot(path, mnoRoot))
		{
			return false;
		}
		string name = LastSegment(path);
		return name.Length > MnoFittingSuffix.Length && name.EndsWith(MnoFittingSuffix, StringComparison.OrdinalIgnoreCase);
	}

	// Whether a file lies under a folder (both full paths; any separator and
	// case, as on Windows).
	internal static bool UnderRoot(string path, string root)
	{
		if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root))
		{
			return false;
		}
		string p = path.Replace('\\', '/');
		string r = root.Replace('\\', '/').TrimEnd('/') + "/";
		return p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
	}

	internal static bool IsSupplySection(string section)
	{
		return section != null && (section.Equals("SupplySystems", StringComparison.OrdinalIgnoreCase) || SupplySection.IsMatch(section));
	}

	// The marks that end a line early: 0.9.3-261130 uses ;, // and #; 261216
	// only // and # (IniHandler.commentsSeparators; the runtime passes the
	// game's own).
	internal static readonly string[] DefaultSeparators = { ";", "//", "#" };

	// The keys a unit file writes itself, per section, read as the game's
	// IniHandler reads one file (0.9.3: comment lines start with //, # or ;,
	// the separators end a line early, "[name]" opens a section, a name
	// starting with a space, =, - or * opens none, a section named twice in
	// one file keeps only its first block, a key needs an =). Null when the
	// file uses #!repeat, #!copy or #!alias, whose keys only the game's own
	// reader resolves: the caller then changes nothing.
	internal static Dictionary<string, HashSet<string>> OwnKeys(IEnumerable<string> lines, IList<string> separators = null)
	{
		if (lines == null)
		{
			return null;
		}
		Dictionary<string, HashSet<string>> sections = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> current = null;
		foreach (string raw in lines)
		{
			string text = (raw ?? string.Empty).Trim();
			if (text.StartsWith("#!repeat", StringComparison.Ordinal) || text.StartsWith("#!copy", StringComparison.OrdinalIgnoreCase) || text.StartsWith("#!alias", StringComparison.Ordinal))
			{
				return null;
			}
			if (text.StartsWith("//", StringComparison.Ordinal) || text.StartsWith("#", StringComparison.Ordinal) || text.StartsWith(";", StringComparison.Ordinal))
			{
				continue;
			}
			text = StripComment(text, separators ?? DefaultSeparators).Trim();
			if (text.StartsWith("[", StringComparison.Ordinal) && text.IndexOf(']', 1) > 1)
			{
				string name = text.Substring(1, text.LastIndexOf(']') - 1);
				if (name.Length == 0 || " =-*".IndexOf(name[0]) >= 0 || sections.ContainsKey(name))
				{
					current = null;
					continue;
				}
				current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				sections.Add(name, current);
				continue;
			}
			int equals = text.IndexOf('=');
			if (current != null && equals >= 0)
			{
				current.Add(text.Substring(0, equals).Trim());
			}
		}
		return sections;
	}

	private static string StripComment(string text, IList<string> separators)
	{
		int cut = text.Length;
		foreach (string mark in separators)
		{
			int at = text.IndexOf(mark, StringComparison.Ordinal);
			if (at >= 0 && at < cut)
			{
				cut = at;
			}
		}
		return text.Substring(0, cut);
	}

	// [CT] UNREP makes a ship a supplier with an ammunition point pool, a
	// supply system of its own ([SupplySystemN] with its cargo) or cargo fuel
	// in [UNREP] (0.2.20: CargoFuelCapacityKg, CargoFuelKg). Receiving ships
	// only carry [UNREP] rigging, aviation fuel or tuning keys.
	internal static bool IsSupplier(Dictionary<string, HashSet<string>> unrep)
	{
		if (unrep == null)
		{
			return false;
		}
		foreach (KeyValuePair<string, HashSet<string>> section in unrep)
		{
			if (section.Key.Equals("UNREPAmmoPools", StringComparison.OrdinalIgnoreCase) || IsSupplySection(section.Key))
			{
				return true;
			}
			if (section.Key.Equals("UNREP", StringComparison.OrdinalIgnoreCase)
				&& (section.Value.Contains("CargoFuelCapacityKg") || section.Value.Contains("CargoFuelKg")))
			{
				return true;
			}
		}
		return false;
	}

	// What leaves the ship's merged unit file so that its supply sections are
	// [CT] UNREP's: in every supply section, the keys MNO's own file writes and
	// [CT] UNREP's files do not; a section of MNO's that [CT] UNREP leaves
	// without a key goes whole. Keys from any other file stay. The game reads
	// [CT] UNREP's #!extend files before the unit file and keeps the first
	// value of a key, so where both write a key [CT] UNREP's value is already
	// the one in force; MNO's other keys (load speed, range, receivers, speed
	// limits) would otherwise turn [CT] UNREP's cargo hold into a second,
	// automatic supply system.
	internal static List<Removal> Plan(Dictionary<string, HashSet<string>> mno, Dictionary<string, HashSet<string>> unrep, IDictionary<string, List<string>> merged)
	{
		List<Removal> removals = new List<Removal>();
		if (mno == null || unrep == null || merged == null)
		{
			return removals;
		}
		// A numbered cargo hold may inherit the count from the unit file.
		bool hasHold = false;
		foreach (string name in unrep.Keys)
		{
			if (SupplySection.IsMatch(name)) { hasHold = true; break; }
		}
		foreach (KeyValuePair<string, List<string>> section in merged)
		{
			if (!IsSupplySection(section.Key) || !mno.TryGetValue(section.Key, out HashSet<string> own))
			{
				continue;
			}
			unrep.TryGetValue(section.Key, out HashSet<string> theirs);
			List<string> drop = new List<string>();
			foreach (string key in section.Value)
			{
				if (hasHold && section.Key.Equals("SupplySystems", StringComparison.OrdinalIgnoreCase)
					&& key.Equals("NumberOfSupplySystems", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (own.Contains(key) && (theirs == null || !theirs.Contains(key)))
				{
					drop.Add(key);
				}
			}
			if (drop.Count == 0)
			{
				continue;
			}
			if (drop.Count == section.Value.Count && theirs == null)
			{
				removals.Add(new Removal(section.Key, null));
				continue;
			}
			foreach (string key in drop)
			{
				removals.Add(new Removal(section.Key, key));
			}
		}
		return removals;
	}

	// The plan against a section/key map (the review tests' stand-in for the
	// game's ini cache; the runtime calls IniHandler.RemoveKey/RemoveSection).
	internal static void Apply(IList<Removal> removals, Action<string, string> removeKey, Action<string> removeSection)
	{
		foreach (Removal removal in removals)
		{
			if (removal.Key == null)
			{
				removeSection(removal.Section);
			}
			else
			{
				removeKey(removal.Section, removal.Key);
			}
		}
	}

	private static string LastSegment(string path)
	{
		string folder = (path ?? string.Empty).Trim().TrimEnd('/', '\\');
		int slash = Math.Max(folder.LastIndexOf('/'), folder.LastIndexOf('\\'));
		return slash >= 0 ? folder.Substring(slash + 1) : folder;
	}
}
