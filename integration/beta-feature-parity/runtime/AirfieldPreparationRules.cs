using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// The decisions behind AirfieldPreparation (AirfieldPreparation.cs), kept free
// of game types so AirfieldPreparationTests can check them, and every campaign
// mission MNO ships, without the game.
//
// A mission file gives an airfield its aircraft in one of three ways:
// CustomAirGroup=True in the airfield's own section, with a line per type
// (usaf_f-16cm-bl52d=Squadron1,8|Squadron2,4); otherwise the group in the
// airfield's unit files; and AddAircraft (type|squadron,count|.../type|...) on
// top of either.
internal static class AirfieldPreparationRules
{
	// Marks a preparation plan as one MNO's window made. The game writes it to
	// the campaign state as TaskForceMode_Mission<N>_CampaignAirbasePrep_<id>.
	internal const string IdPrefix = "mno_";

	// Where the campaign gives the mission no slots of its own: what MNO's
	// campaigns give every mission that has them.
	internal const int ReadySlots = 4, HalfReadySlots = 2;

	private static readonly Regex Squadron = new Regex("^(Squadron\\d+|Default|Random)$");

	internal static string BaseId(string host) => IdPrefix + host;

	internal static bool IsOurs(string id) => id != null && id.StartsWith(IdPrefix, StringComparison.OrdinalIgnoreCase);

	internal static string PlanPrefix(int mission) => "TaskForceMode_Mission" + mission.ToString(CultureInfo.InvariantCulture) + "_CampaignAirbasePrep_";

	// The host sections with a plan of ours for this mission in the campaign state.
	internal static List<string> PlannedHosts(IEnumerable<string> stateSections, int mission)
	{
		string prefix = PlanPrefix(mission) + IdPrefix;
		return stateSections.Where(s => s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && s.Length > prefix.Length).Select(s => s.Substring(prefix.Length)).ToList();
	}

	// The player's land units, in the mission's order. Aircraft can only be
	// readied on an airfield that is certain to be there with a working flight
	// deck when the mission starts.
	internal static List<string> PlayerLandUnits(Dictionary<string, Dictionary<string, string>> mission)
	{
		string player = Value(mission.TryGetValue("Mission", out var head) ? head : null, "PlayerTaskforce", "Taskforce1");
		if (player.Length == 0) player = "Taskforce1";
		int.TryParse(Value(head, "NumberOf" + player + "LandUnits", "0"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count);
		var found = new List<string>();
		for (int i = 1; i <= count; i++)
		{
			string section = player + "LandUnit" + i.ToString(CultureInfo.InvariantCulture);
			if (mission.TryGetValue(section, out var unit) && Value(unit, "Type", "").Length > 0 && !True(unit, "Disabled") && !True(unit, "FlightDeckDisabled")
				&& !(float.TryParse(Value(unit, "SpawnChance", "1"), NumberStyles.Float, CultureInfo.InvariantCulture, out float chance) && chance < 1f))
				found.Add(section);
		}
		return found;
	}

	internal static bool HasOwnGroup(Dictionary<string, string> unit) => True(unit, "CustomAirGroup");

	// "type|squadron" with the number of aircraft, in the order found.
	internal static List<KeyValuePair<string, int>> Aircraft(Dictionary<string, string> unit, IEnumerable<KeyValuePair<string, int>> unitFile, Func<string, bool> isAircraft)
	{
		var list = new List<KeyValuePair<string, int>>();
		if (HasOwnGroup(unit))
		{
			foreach (var line in unit)
			{
				var rows = Rows(line.Value);
				if (rows != null && isAircraft(line.Key)) foreach (var row in rows) Add(list, line.Key + "|" + row.Key, row.Value);
			}
		}
		else if (unitFile != null) foreach (var row in unitFile) Add(list, row.Key, row.Value);
		foreach (string more in Value(unit, "AddAircraft", "").Split('/'))
		{
			int bar = more.IndexOf('|');
			if (bar <= 0) continue;
			string type = more.Substring(0, bar).Trim();
			var rows = Rows(more.Substring(bar + 1));
			if (rows != null && isAircraft(type)) foreach (var row in rows) Add(list, type + "|" + row.Key, row.Value);
		}
		return list;
	}

	// Squadron1,8,Veteran|Default,4; null when the value is something else. The
	// game loads a Random squadron's aircraft into Default.
	internal static List<KeyValuePair<string, int>> Rows(string value)
	{
		if (string.IsNullOrWhiteSpace(value)) return null;
		var rows = new List<KeyValuePair<string, int>>();
		foreach (string entry in value.Split('|'))
		{
			string[] parts = entry.Split(',');
			string squadron = parts[0].Trim();
			if (parts.Length < 2 || !Squadron.IsMatch(squadron) || !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)) return null;
			if (count > 0) rows.Add(new KeyValuePair<string, int>(squadron == "Random" ? "Default" : squadron, count));
		}
		return rows;
	}

	private static void Add(List<KeyValuePair<string, int>> list, string key, int count)
	{
		if (count <= 0) return;
		int at = list.FindIndex(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
		if (at < 0) list.Add(new KeyValuePair<string, int>(key, count));
		else list[at] = new KeyValuePair<string, int>(list[at].Key, list[at].Value + count);
	}

	// The aircraft the player bought and gave to no ship, less those sent up in
	// flights. When any are left the game itself hands them to the mission's
	// staging airfield, in place of that airfield's own.
	internal static bool GameFillsStagingAirfield(int unassigned, IEnumerable<KeyValuePair<string, int>> reservations)
		=> unassigned - reservations.Where(r => r.Key.EndsWith("|", StringComparison.Ordinal)).Sum(r => Math.Max(0, r.Value)) > 0;

	// The first flights are ready when the mission starts, the rest half way.
	internal static int Delay(int index, int readySlots, bool missionDefined, int written, Func<int> halfWay)
		=> missionDefined ? written : index < readySlots ? 0 : Math.Max(1, halfWay());

	private static string Value(Dictionary<string, string> section, string key, string fallback)
		=> section != null && section.TryGetValue(key, out string value) && value != null ? value.Trim() : fallback;

	private static bool True(Dictionary<string, string> section, string key) => Value(section, key, "").Equals("True", StringComparison.OrdinalIgnoreCase);

	// ----- what an airfield can arm -----

	// The game's own test (FlightDeck.CanLaunchVehicle): a kind of ammunition
	// that the airfield does not stock at all counts as none.
	internal static bool CanArm(IEnumerable<KeyValuePair<string, double>> cost, IDictionary<string, double> stock)
		=> cost.All(c => stock.TryGetValue(c.Key, out double left) ? left + 1e-9 >= c.Value : c.Value <= 0);

	internal static bool IsArmed(string loadout, IEnumerable<KeyValuePair<string, double>> cost)
		=> loadout != "Empty" && loadout != "Ferry" && cost.Any(c => c.Value > 0);

	// The stock the game makes for a flight deck whose files name none
	// (FlightDeck.CheckForEmptyHangars), with its odd turns: per type the
	// dearest loadout, and counted ammunition by its last larger row.
	internal static (float points, Dictionary<string, int> counted) StockFor(IEnumerable<(int number, IEnumerable<(string name, float points, IDictionary<string, int> counted)> loadouts)> aircraft)
	{
		float total = 0f;
		var counted = new Dictionary<string, int>();
		foreach (var type in aircraft)
		{
			if (type.number < 1) continue;
			float most = 0f;
			var rows = new Dictionary<string, int>();
			foreach (var loadout in type.loadouts)
			{
				int rounds = 1;
				float points = loadout.points;
				switch (loadout.name)
				{
					case "Default": case "Ferry": case "Empty": case "AirToAir": case "AirToAirLongRange": case "CAS": case "AntiArmor": points *= 4f; break;
					case "AirToAirIntercept": case "Strike": case "StrikeLongRange": case "StrikePrecision": points *= 2f; break;
					case "ASW": case "ASWHunter": case "ASWKiller": points *= 8f; rounds = 10; break;
				}
				most = Math.Max(most, points);
				foreach (var row in loadout.counted)
					if (!rows.TryGetValue(row.Key, out int had) || row.Value > had) rows[row.Key] = row.Value * rounds;
			}
			total += most * type.number;
			foreach (var row in rows)
				if (!counted.TryGetValue(row.Key, out int had) || row.Value * type.number > had) counted[row.Key] = row.Value * type.number;
		}
		return (total, counted);
	}
}
