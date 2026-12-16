# Target distance and loft

This option adds preferences to the game’s automatic ammunition selection. Native eligibility checks still apply.

## Steps

1. Enable **Target distance and loft** and restart.
2. For custom content, review the existing ammunition `[Guidance]` section and unit `[WeaponSystemN]` sections.
3. Check a new mission after edits. Restore the original entries to undo the overrides.

## INI reference

- `OptimalTargetDist` accepts one distance or a minimum and maximum in nautical miles. Invalid entries are ignored. A preference needs comparable configured candidates.
- `AutoAttackBelowMinAltitude` and `AutoAttackAboveMaxAltitude` fall back independently to `AutoAttackOutsideAltitudes`.
- `OptimizeLoftAlt` uses the game’s existing setting.
- `SystemGroup` and `SharedLaunchInterval` belong to the unit. Groups are local to one ship. Check for reused names when copying a unit definition.
