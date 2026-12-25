# Airfields' own aircraft in mission planning: hand-over and play test

For the update after 1.2.7, on top of Runtime 1.19.0. Tested against the game's
own code on both game versions; **not run in the game yet**.

**The fault.** On a standard campaign mission's planning screen the game lists
only the aircraft the player bought and gave to no ship, for one airfield. The
aircraft a mission gives an airfield are never listed, although the player flies
them once in the mission. 13 of MNO's campaign missions offered no preparation
at all; the others showed bought aircraft only.

**The fix.** The mission card's Air Ops button opens the game's own window for
several airfields, with every player airfield that has aircraft. What the player
readies there is kept by the campaign save and is written into the mission when
it starts.

| Where | Off switch in `sest_runtime.ini` |
| --- | --- |
| `runtime/AirfieldPreparation.cs`, `runtime/AirfieldPreparationRules.cs` | `AirfieldPreparation=0` |

- Each airfield has four flights ready at the start and two half way, or the mission's own numbers where the campaign sets them.
- The window offers only the loadouts the airfield can still arm, with the stock it will have in the mission: from the mission, the airfield's variant or its unit file, or the one the game makes up from its aircraft. Flights already readied count. Ready is off for a flight the stock can't arm, and the window says so.
- The first choice is the first armed loadout, not Empty or Ferry.
- With nothing readied the mission that starts is unchanged.
- Aircraft the player bought and gave to no ship replace the staging airfield's own, as before. That airfield stays in the game's own Prepare Airbase window.
- The window's overview counts flights five and six as "Prepared"; its list says that they are half way. That wording is the game's.

## For the integrator

- The Runtime sources and the three `sest_runtime.ini` copies changed. The version is still 1.19.0; the receipt, the texts and the DLL are yours.
- `run-review-tests.sh` has a new line, `airfield-preparation`: the rules, the eleven hooks, all 79 standard campaign missions and the whole way from the window to the starting mission with the game's own code. It also passes on the default version's `Seapower-Scripts.dll` (261116).

## First run on the PC, 25 Dec, public beta (456c4ba4, before the stock check)

Window, saving, the mission's flight deck and aircraft numbers were right. Four
F-16CM with SEAD were silently dropped by the game: the strip can't arm them.
Fixed as above. The F-35A flight's squadron reads "N/A" in the mission because
MNO's names give No. 75 Squadron no short name; the squadron is the right one.

## Play test, public beta

1. Southern Watch, mission O7 "Second Ring": before this fix its card offers no preparation. The card now has Air Ops, and the window lists RAAF Base Tindal, Langgur forward strip and the forward UAV team.
2. Langgur: Air to Air comes up first for the F-16CM, and SEAD, SEAD + ECM and DEAD are not in the list (the strip has no such missiles). Ready four F-16CM and two F-35A with armed loadouts. Close the window and open it again: both flights are still there.
3. Start the mission, open Langgur's flight deck: the flights are ready with those loadouts, and the airfield has no more aircraft than before.
4. Restart the campaign mission without readying anything: it starts as it did in 1.2.7.
5. In a mission with Prepare Airbase and bought aircraft on no ship: the staging airfield still shows the bought ones.
6. Save, leave to the main menu, load: the readied flights are still in the window.
7. Repeat 1 to 3 on the default game version.
