# Battle flag fits off the Arleigh Burkes: what changes, and the test

The game numbers 4,032 unit classes at most, and each named loadout of a warship is one. With MNO's full
list and hotfix 1 of 1.2.24 about 4,022 were used. U.S. Navy 2027 Capabilities (3606774881) offers each of the
three weapon fits of 25 Arleigh Burkes twice: plain (AA, MST, ASW) and "Battle Flag" (AABF, MSTBF, ASWBF).
MNO takes the 75 battle flag names off the lists, which frees 75 classes: about 3,947 used, 85 left. The
Turkish Navy Mod's update of 1 January can move both numbers; count again on the PC.

**What players lose:** "Anti-Air / MST / ASW Battle Flag" can no longer be chosen on these 25 ships, in the
mission editor, in Task Force campaigns or in GCO, and their own rows leave the encyclopedia. Weapons,
sensors, prices, ships and the three plain fits stay.

## Checked in the files and the game's code, not in the game

- All 75 pairs compared setting by setting, for weapon systems, magazines and sensors: only the hidden flag parts differ.
- No ship variant and nothing MNO ships names one: missions, campaigns, GCO, Generated Forces.
- A count over the captured mods with the game's own rule falls by exactly 75.
- Each fit's price comes from its own weapons and the cheapest fit, so no price moves.
- A mission that already names one still loads the ship with that fit and its flag: the game reads the name
  without asking the list, and the ship's own file keeps every setting. Four of the owner's own missions do
  (`≥119_MSTBF` in Northern Front II and III and Boomer Hunt).
- GCO is different: Dynamic Campaign Mod counts a ship's full load by the list, and would have taken the Default fit,
  which leaves the aft launchers out. MNO Runtime reads such a ship in an old save with the plain fit
  (`SaveUnitRenameRules.PlainFits`). **This needs the Runtime built again**; ship it with the lists, not after them.

Left alone: the Ticonderoga's AABF and MSTBF, whose magazines are not the same as the plain fits'.

## On the PC

| # | Do this | You should see |
|---|---|---|
| 1 | Start with MNO's full list | Main menu, no `[SEST Catalog]` line about ships without rows; in the log "Loaded unit metadata for N units", N 75 lower than before |
| 2 | Mission editor, one Burke each of Flight I, II, IIA and III | Default, AA, MST and ASW; no Battle Flag |
| 3 | Start a battle with an MST Burke | Full magazines fore and aft, the ordinary flag |
| 4 | Load SEST NF3 - Boomer Hunt | DDG-119's ship has the MST weapons and the battle flag |
| 5 | Load a GCO career with a battle flag Burke, if there is one | The log says the fits "are now the plain ones"; the ship has its MST, AA or ASW load |

Undo: remove the 25 `vessels_overwrite/usn_ddg_arleigh_*_2027_Catalog_SEST.ini`, or empty `BATTLE_FLAG_SHIPS` in
`integration/collection-fixes/build_patch.py` and build.
