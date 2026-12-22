using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// The compact F11 panel of a mission. Combat Cost Tracker's own panel shows one
// small block per side; MNO's compact panel shows the same in MNO's wording:
// each side's total, its heading and its five one-line amounts. The category
// and per-item rows stay in the full window, one click away (Details), and the
// choice is kept in SEST\combat-window-mission-mode.txt.
internal static class CostCompactRules
{
	internal const string DetailsLabel = "Details";

	internal const string CompactLabel = "Compact";

	internal const string DetailsTip = "Open the full MNO cost window: every category and item";

	internal const string CompactTip = "Back to the compact cost panel";

	internal const string Subtitle = "Current mission | F11 closes";

	internal static bool Keeps(CostLineKind kind)
	{
		return kind != CostLineKind.Category && kind != CostLineKind.Item && kind != CostLineKind.Breakdown;
	}

	internal static CostReportLine[] Rows(IEnumerable<CostReportLine> rows)
	{
		List<CostReportLine> list = new List<CostReportLine>();
		foreach (CostReportLine row in rows)
		{
			if (Keeps(row.Kind))
			{
				list.Add(row);
			}
		}
		while (list.Count > 0 && list[list.Count - 1].Kind == CostLineKind.Spacer)
		{
			list.RemoveAt(list.Count - 1);
		}
		return list.ToArray();
	}

	// Compact unless the player chose the full window.
	internal static bool ParseMode(string text)
	{
		return text == null || text.Trim() != "full";
	}

	internal static string EncodeMode(bool compact)
	{
		return compact ? "compact" : "full";
	}
}
