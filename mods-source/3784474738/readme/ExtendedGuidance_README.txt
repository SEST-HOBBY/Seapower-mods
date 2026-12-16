Extended Guidance

Extended Guidance changes how Sea Power simulates observations, tracking and engagement decisions. The supplied profiles are game presets.

Steps

1. Enable Extended Guidance in AC Pack Settings and restart Sea Power.
2. Start a new mission. Use the F10 Radar panel to check the active profile.
3. To compare with the original simulation, turn the option off and restart.

For mod makers

Settings are resolved per key, in this order.

1. The effective ammunition INI, [ExtendedGuidance] after [Guidance].
2. systems/ExtendedGuidance_OVWR.ini under the filename without .ini.
3. The selected profile in systems/ExtendedGuidance_Profiles.ini.

Use the supplied files as the key reference. Check for an existing override before editing a shared profile. Restart after changes.

Related guides
ExtendedGuidance_CIWS_README.txt covers existing game definitions.
ExtendedGuidance_Remote_README.txt explains shared information in the UI.
TestRange_README.txt explains scenario results and logging.
