using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SeaPower;

namespace Sest.RuntimeFixes;

// A3 (compatibility review, 20 Dec 2026): a read-only check of each battle
// Dynamic Campaign Mod writes for Global Command Operations. DCM 1.0.6 writes
// every unit of an Air force into a fixed-wing [Taskforce<N>Aircraft<M>]
// section; a helicopter there is spawned as a fixed-wing aircraft and the
// load may stop in SpeedState.UpdateMachLimit. The
// campaigns no longer place helicopters in Air forces
// (tools/check_campaign_helicopters.py); this names any that still reach a
// battle, for instance one bought for an air base during play.
//
// Called from WorldBattleBriefing.AfterWrite in its own try/catch, after the
// briefing work. It reads the written battle file and each unit's definition
// from the game's own ini cache (IniHandler.findByName("aircraft/<id>")),
// and writes nothing: the battle loads exactly as DCM wrote it. A unit whose
// definition is not in the cache is counted, never guessed. On any fault it
// stops for the session with one log line.
internal static class BattleAirSections
{
	private const int MaxLines = 12;

	private static bool stopped;

	private static bool cleanSaid;

	internal static List<string> Check(string ini)
	{
		var lines = new List<string>();
		if (stopped || string.IsNullOrEmpty(ini) || !File.Exists(ini))
		{
			return lines;
		}
		try
		{
			List<BattleAirSectionRules.Entry> bad = BattleAirSectionRules.Mismatches(File.ReadAllLines(ini), UnitType, out int checkedUnits, out int unresolved);
			string battle = Path.GetFileName(ini);
			if (bad.Count == 0)
			{
				if (!cleanSaid)
				{
					cleanSaid = true;
					lines.Add("battle air sections: " + battle + ": " + checkedUnits + " aircraft and helicopters each in the section of their kind" + (unresolved > 0 ? ("; " + unresolved + " not in the game's ini cache, not checked") : string.Empty) + " (said once; a mismatch is always said)");
				}
				return lines;
			}
			lines.Add("battle air sections: " + battle + ": " + bad.Count + " unit(s) written in the section of the other kind; Dynamic Campaign Mod has no helicopter battle unit, and a helicopter in an Aircraft section stops the load in SpeedState.UpdateMachLimit. The file is left as written");
			foreach (BattleAirSectionRules.Entry e in bad.Take(MaxLines))
			{
				lines.Add("battle air sections: " + battle + ": " + e);
			}
			if (bad.Count > MaxLines)
			{
				lines.Add("battle air sections: " + battle + ": ... and " + (bad.Count - MaxLines) + " more");
			}
		}
		catch (Exception error)
		{
			stopped = true;
			while (error is System.Reflection.TargetInvocationException && error.InnerException != null)
			{
				error = error.InnerException;
			}
			lines.Add("battle air sections: check off for this session: " + error.GetType().Name + ": " + error.Message);
		}
		return lines;
	}

	// [General] UnitType of the definition the game has cached for an
	// aircraft or helicopter id, or null.
	private static string UnitType(string unit)
	{
		IniHandler handler = IniHandler.findByName("aircraft/" + unit);
		Dictionary<string, Dictionary<string, string>> data = handler?.Data;
		if (data == null)
		{
			return null;
		}
		foreach (KeyValuePair<string, Dictionary<string, string>> section in data)
		{
			if (!string.Equals(section.Key?.Trim(), "General", StringComparison.OrdinalIgnoreCase) || section.Value == null)
			{
				continue;
			}
			foreach (KeyValuePair<string, string> key in section.Value)
			{
				if (string.Equals(key.Key?.Trim(), "UnitType", StringComparison.OrdinalIgnoreCase))
				{
					return BattleAirSectionRules.StripComment(key.Value);
				}
			}
		}
		return null;
	}
}
