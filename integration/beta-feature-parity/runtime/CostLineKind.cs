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
	// A label and a value with an arrow on each side (Land war page).
	Choice,
	// A section of explanations: closed until it is clicked.
	Help
}
