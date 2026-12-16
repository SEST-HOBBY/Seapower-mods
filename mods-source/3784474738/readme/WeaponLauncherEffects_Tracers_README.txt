Tracer visuals

Launcher effects can replace projectile visuals for selected ammunition. The supplied overrides cover calibres up to 35 mm.

Steps

1. Enable Launcher effects. Open the projectile INI or its active override.
2. Add the section below and choose a colour. Restart to see changes.
3. Set Enabled=False to restore native tracers. Check overrides if the change is missing.

[CustomTracers]
Enabled=True
Color=Red
EveryNthRound=5
SizeMultiplier=1
LengthMultiplier=1
Brightness=1
WaterRicochet=True
BurnTime=0

Use Red, Yellow, Green, White, Orange or #RRGGBB. Size and length are multipliers. BurnTime uses seconds and 0 removes the extra time limit. WaterRicochet affects visuals only.

Extended Guidance supplies projectile positions when enabled. Without it, timed airbursts are visual only and use the native air-hit effect. A visible burst does not establish a damage event.
