namespace Sest.RuntimeFixes;

internal sealed class CostReportLine
{
	internal readonly CostLineKind Kind;

	internal readonly string Text;
    internal readonly string[] Colours;
    internal readonly System.Action<int> Step; // Choice: what its arrows do, -1 or 1

    // Set at the right of its row, and what the window's last line says of it.
    internal string Value, Hint;
    internal string Whole => Value == null ? Text : Text + " | " + Value;

	internal CostReportLine(CostLineKind kind, string text)
	    : this(kind, text, null) { }

    internal CostReportLine(CostLineKind kind, string text, string[] colours)
    {
        Kind = kind; Text = text; Colours = colours;
    }

    internal CostReportLine(string choice, System.Action<int> step) : this(CostLineKind.Choice, choice, null) { Step = step; }
}
