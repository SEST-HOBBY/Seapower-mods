using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// The pure half of UnrepHandoff (no game types, so the review tests run every
// case without Unity). See UnrepHandoff.cs for what the player gets.
internal static class UnrepHandoffRules
{
	// AGM-114's [CT] UNREP on the Steam Workshop.
	internal const string UnrepWorkshopId = "3817593145";

	// The stock replenishment ships that MNO's SEST Replenishment At Sea gives
	// a supply block and that [CT] UNREP fits out itself ("All seven stock
	// replenishment ships", its 0.2.19 notes; vanilla Role=RAS plus the Leaf,
	// which MNO leaves as the game ships it). Vanilla has their supply blocks
	// commented out, so skipping MNO's block gives back the hull [CT] UNREP was
	// built against. MNO's own eight modern supply ships join this list only
	// once [CT] UNREP has fittings for them (and AGM-114 has agreed).
	internal const string DefaultShips = "usn_aoe_sacramento,usn_ae_kilauea,usn_ao_t2,wp_vt_boris_chilikin,wp_vt_kazbek,ir_aor_delvar";

	internal enum Mode
	{
		Off,
		WhenUnrep,
		Always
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

	// UnrepHandoff in [Runtime]: 1 (default) = hand over while [CT] UNREP is
	// enabled; 0 = MNO keeps its own supply ships always; force = stand down
	// even without [CT] UNREP (for testing what the hulls do without MNO's block).
	internal static Mode ParseMode(string option)
	{
		string text = (option ?? string.Empty).Trim();
		if (text == "0" || text.Equals("off", StringComparison.OrdinalIgnoreCase) || text.Equals("false", StringComparison.OrdinalIgnoreCase))
		{
			return Mode.Off;
		}
		if (text.Equals("force", StringComparison.OrdinalIgnoreCase) || text.Equals("always", StringComparison.OrdinalIgnoreCase))
		{
			return Mode.Always;
		}
		return Mode.WhenUnrep;
	}

	internal static Decision Decide(Mode mode, bool unrepEnabled)
	{
		switch (mode)
		{
		case Mode.Off:
			return new Decision(active: false, "off (UnrepHandoff=0): MNO's supply ships keep their own supply system");
		case Mode.Always:
			return new Decision(active: true, "forced (UnrepHandoff=force): MNO's supply block is skipped on the listed ships"
				+ (unrepEnabled ? "; [CT] UNREP is enabled" : " although [CT] UNREP is not enabled"));
		default:
			return unrepEnabled
				? new Decision(active: true, "[CT] UNREP (" + UnrepWorkshopId + ") is enabled: MNO's supply block is skipped on the ships it fits out")
				: new Decision(active: false, "[CT] UNREP is not enabled: MNO's supply ships keep their own supply system");
		}
	}

	// Whether usersettings.ini's [LoadOrder] has the Workshop item enabled. A
	// line is "ModNDirectory=<folder>,<True|False>[,<steam id>]"; a Workshop
	// folder is named by its id, and 0.9.2+ also writes the id third.
	internal static bool WorkshopItemEnabled(IEnumerable<string> usersettings, string workshopId)
	{
		if (usersettings == null || string.IsNullOrEmpty(workshopId))
		{
			return false;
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
			string folder = parts[0].Trim().TrimEnd('/', '\\');
			int slash = Math.Max(folder.LastIndexOf('/'), folder.LastIndexOf('\\'));
			if (slash >= 0)
			{
				folder = folder.Substring(slash + 1);
			}
			if (folder == workshopId || (parts.Length >= 3 && parts[2].Trim() == workshopId))
			{
				return true;
			}
		}
		return false;
	}

	// UnrepHandoffShips in [Runtime]: unit ids, comma separated, case
	// insensitive (the game runs on NTFS). Blank or absent = DefaultShips.
	internal static HashSet<string> ParseShips(string option)
	{
		HashSet<string> ships = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string text = string.IsNullOrWhiteSpace(option) ? DefaultShips : option;
		foreach (string part in text.Split(','))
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

	internal static bool StandsDown(string objectIniName, HashSet<string> ships)
	{
		return !string.IsNullOrEmpty(objectIniName) && ships != null && ships.Contains(objectIniName.Trim());
	}
}
