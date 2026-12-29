namespace Sest.RuntimeFixes;

internal sealed class CostReportLine
{
	internal readonly CostLineKind Kind;

	internal readonly string Text;
    internal readonly string[] Colours;
    internal readonly System.Action<int> Step; // Choice: what its arrows do, -1 or 1

	internal CostReportLine(CostLineKind kind, string text)
	    : this(kind, text, null) { }

    internal CostReportLine(CostLineKind kind, string text, string[] colours)
    {
        Kind = kind; Text = text; Colours = colours;
    }

    internal CostReportLine(string choice, System.Action<int> step) : this(CostLineKind.Choice, choice, null) { Step = step; }
}
