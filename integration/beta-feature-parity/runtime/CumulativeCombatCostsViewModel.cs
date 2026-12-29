using System.ComponentModel;

namespace Sest.RuntimeFixes;

public sealed class CumulativeCombatCostsViewModel : INotifyPropertyChanged
{
	private string subtitle = string.Empty;

	private string summary = string.Empty;

	private string details = string.Empty;

	private string notes = string.Empty;

	// A mission's window is that mission's; only the campaign's adds missions up.
	internal const string MissionTitle = "COMBAT COSTS: THIS MISSION";

	internal const string CampaignTitle = "CUMULATIVE COMBAT COSTS";

	private string title = CampaignTitle;

    public string Title => title;
    internal bool World { get; private set; }

    // The compact mission panel (CostCompactRules) and the button that switches
    // between it and the full window. Both are off outside a mission.
    internal bool ModeAvailable { get; private set; }
    internal bool Compact { get; private set; }
    public string ModeLabel => Compact ? CostCompactRules.DetailsLabel : CostCompactRules.CompactLabel;
    public string ModeTip => Compact ? CostCompactRules.DetailsTip : CostCompactRules.CompactTip;
    private bool modeChanged;

    internal void SetMode(bool available, bool compact)
    {
        compact &= available;
        if (ModeAvailable == available && Compact == compact) return;
        ModeAvailable = available;
        Compact = compact;
        modeChanged = true;
        shownReport = null; // The next Set rebuilds the rows and the subtitle for this mode.
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("ModeLabel"));
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("ModeTip"));
    }

    private string DefaultSubtitle(bool live) =>
        Compact ? CostCompactRules.Subtitle : (((!live) ? "Campaign" : "Current mission") + " | F11 closes | Drag the title bar to move");

	public string Subtitle => subtitle;

	public string Summary => summary;

	public string Details => details;

	public string Notes => notes;

	internal int Revision { get; private set; }

	internal CostReportLine[] SummaryRows { get; private set; } = new CostReportLine[0];


	internal CostReportLine[] DetailRows { get; private set; } = new CostReportLine[0];


	public event PropertyChangedEventHandler PropertyChanged;

	private CampaignCosts.CostView shownReport;

	private bool shownLive;

	private string shownSubtitle;

	// Called every frame with the current report. A report is built once and
	// never changed afterwards, except that the world map may replace its
	// Subtitle (the campaign clock). The bound subtitle is not part of the
	// rendered panels, so it never bumps Revision or rebuilds the rows.
	internal void Set(CampaignCosts.CostView report, bool live)
	{
		if (ReferenceEquals(report, shownReport) && live == shownLive)
		{
			if (!ReferenceEquals(report.Subtitle, shownSubtitle))
			{
				shownSubtitle = report.Subtitle;
				Change(ref subtitle, report.Subtitle ?? DefaultSubtitle(live), "Subtitle");
			}
			return;
		}
		shownReport = report;
		shownLive = live;
		shownSubtitle = report.Subtitle;
		Change(ref subtitle, report.Subtitle ?? DefaultSubtitle(live), "Subtitle");
		bool flag = Change(ref title, report.Title ?? (live ? MissionTitle : CampaignTitle), "Title");
		flag |= modeChanged;
		modeChanged = false;
        flag |= World != report.World;
        World = report.World;
		flag |= Change(ref summary, string.Join("\n", report.Summary), "Summary");
		flag |= Change(ref details, string.Join("\n", report.Details), "Details");
		if (flag | Change(ref notes, string.Join("\n", report.Notes), "Notes"))
		{
			SummaryRows = report.SummaryRows.ToArray();
			DetailRows = Compact ? CostCompactRules.Rows(report.DetailRows) : report.DetailRows.ToArray();
			Revision++;
		}
	}

	private bool Change(ref string field, string text, string name)
	{
		if (field == text)
		{
			return false;
		}
		field = text;
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
		return true;
	}
}
