namespace Sest.RuntimeFixes;

internal sealed class CostReportLine
{
	internal readonly CostLineKind Kind;

	internal readonly string Text;
    internal readonly string[] Colours;
    internal readonly PageChoice Choice;
    internal bool Closed; // a heading that starts closed

    // Set at the right of its row, and what the window's last line says of it.
    internal string Value, Hint;
    internal string Whole => Value == null ? Text : Text + " | " + Value;

	internal CostReportLine(CostLineKind kind, string text)
	    : this(kind, text, null) { }

    internal CostReportLine(CostLineKind kind, string text, string[] colours)
    {
        Kind = kind; Text = text; Colours = colours;
    }

    internal CostReportLine(PageChoice choice) : this(CostLineKind.Choice, choice.Label + (string.IsNullOrEmpty(choice.Value) ? "" : ": " + choice.Value), null) { Choice = choice; Hint = null; }
}
