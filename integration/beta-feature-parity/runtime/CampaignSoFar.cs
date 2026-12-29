using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// F11 in a mission shows that mission; this adds what the campaign has cost so
// far to it (the player's 28 Dec 2026 report: the mission window looked like a
// running total that did not run). The completed missions are read and priced
// once for each battle, and the battle's own amounts are added at each refresh.
internal static class CampaignSoFar
{
	// The battle this was read for, and the prices it was worked out with.
	private static object battle;
	private static string basis;
	private static int index;
	private static List<CombatGameRecord> games;
	private static Dictionary<string, CombatAmount> sums;
	private static string dcmState;
	private static bool failed;

	// Nothing here may cost the player the mission's own costs.
	internal static CampaignCosts.CostView Added(CampaignCosts.CostView view, CombatGameRecord live, CombatPrices prices)
	{
		if (failed || prices == null || live?.Context == null) return view;
		try
		{
			// DCM's reports are read a moment after its battle has loaded.
			string state = WorldOperations.BattleState();
			if (!ReferenceEquals(battle, live.Context) || state != dcmState)
			{
				games = state != null ? WorldOperations.EarlierBattles(live) : Linear(out index);
				battle = live.Context;
				dcmState = state;
				sums = null;
			}
			if (games == null) return view;
			if (sums == null || basis != prices.Basis + prices.Current)
			{
				sums = CampaignCosts.Totals(games, prices);
				basis = prices.Basis + prices.Current;
			}
			Put(view, sums, games.Count, state == null && games.Any(g => g.MissionIndex == index));
		}
		catch (Exception error)
		{
			failed = true;
			Api.LogFailure("campaign costs left out of the mission's cost window; the mission's own costs are unaffected", error);
		}
		return view;
	}

	// Null outside a Task Force campaign mission. The game keeps the last
	// campaign's files open, so its played mission is asked, not the files.
	private static List<CombatGameRecord> Linear(out int index)
	{
		index = CampaignCosts.PlayedMission();
		return index < 1 || !CampaignCosts.TaskForceMenuAvailable() ? null : CampaignCosts.SavedGames();
	}

	// counted: the save already holds this mission. The campaign keeps a
	// mission's first completed result, so a replay adds nothing.
	internal static void Put(CampaignCosts.CostView view, Dictionary<string, CombatAmount> earlier, int missions, bool counted)
	{
		if (view.Sheets == null || view.Sheets.Count != 1) return;
		string what = counted ? Count(missions) + "; this one counts as it was first completed" : missions == 0 ? "no earlier mission with recorded costs" : "this mission and " + Count(missions);
		var parts = new List<string>();
		foreach (CostSideSheet side in view.Sheets[0].Sides)
		{
			CombatAmount all = earlier.TryGetValue(side.Side, out CombatAmount before) ? CombatAmount.Sum(before) : new CombatAmount();
			if (!counted) all.Merge(side.Total);
			side.Campaign = "Campaign  " + all.Text;
			side.CampaignHint = "Campaign so far: " + all.Text + " (" + what + ")";
			parts.Add(side.Side + " " + all.Text);
		}
		if (parts.Count > 0) view.AddSummary(CostLineKind.Body, "Campaign so far  " + string.Join("  |  ", parts) + "  (" + what + ")");
	}

	private static string Count(int n) => n + " completed mission" + (n == 1 ? "" : "s");
}
