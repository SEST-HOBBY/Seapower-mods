namespace Sest.RuntimeFixes;

internal enum CostLineKind
{
	Body,
	Basis,
	PlayerTotal,
	EnemyTotal,
	Breakdown,
	Section,
	Mission,
	Amount,
	Time,
	Category,
	Spacer,
	Item,
    Ribbon,
	// A side's heading in the mission report, set like that side's total.
	PlayerSection,
	EnemySection,
	// A label with something to choose or to press (PageChoice).
	Choice,
	// A section of explanations: closed until it is clicked.
	Help
}
