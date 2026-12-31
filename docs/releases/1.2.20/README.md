# Modern Naval Operations 1.2.20

State on 31 December 2026: **built and checked outside the game, not published** (owner, 30 December 23:52 UTC, on the four pull requests and the smoke fix: "push now and then advise what to merge on Git"; "Super Hornet smoke fix: yes or no? - yes"). Not run in the game yet.

An update of Workshop item 3849057685, over the published 1.2.19 with hotfix 1: 26 files are written, six of them new, and one is removed; the item goes from 7,395 to 7,400 files. The three SEST plugins are built anew (Runtime 1.31.0), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items, the collection and the load order stay as they are.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.19 item with these files laid over it and `ui/profiles/usn_sh-60b_y2k.png` taken out.

## What is in it

| What | Source |
|---|---|
| Aircraft can release five guided bombs of other mods (owner, 30 December: the F-15 "has problems" with the GBU-31; it flew over the target and turned away). Key-level patches for `dts_gbu-31`, `dts_gbu-32`, `f16_gbu-32`, `us_gbu-31v3`, `usn_gbu-31` | PR 173, `integration/stat-fixes/extra-fixes.tsv`, `tools/tests/test_guided_bomb_release.py` |
| Formation Manager, MNO layout: drag edges for column width, tile width and one to three lines; a third and fourth tile line (order, fuel, hull, weapons, EMCON, weapons left by kind); bearing and distance from the unit selected on the map; Sort and Find (owner, 30 December: a low-visibility way to change widths and heights, and more to read) | PR 169, `integration/beta-feature-parity/ui/FormationBoard.cs`, `FormationBoardView.cs`, `FormationBoardRules.cs` |
| The see-through step also applies in windows moved out with R.A.T.S. Pop-Out Windows (owner, 30 December: "Transparency doesn't work in Pop out window"). `WindowSeeThrough=0` takes the button away | PR 170, `integration/beta-feature-parity/ui/WindowFade.cs`, `WindowFadeRules.cs` |
| Commander faces in the game's Task Force campaigns (owner, 30 December: "Maybe add the custom portraits to the task force campaigns"). `TaskForcePortraits=0` turns it off | PR 172, `integration/beta-feature-parity/runtime/TaskForcePortrait.cs`, `TaskForcePortraitRules.cs` |
| Super Hornets, Growlers, the RAAF F/A-18F and the F-35C use the game's Hornet smoke emitter in place of the F-4J's and the Mirage F1's (owner, 30 December: why are the trails black; "yes" to the fix) | `integration/common/exhaust.py`, the builders of `growler-ngj-malice`, `allied-fixes`, `f-35c-jatm` |
| The renamed `usn_sh-60b_musn` has its year in GCO's unit lists, and its Gallery page and profile picture | `integration/world-sandbox/service-dates.tsv`, `UnitYearsTable.cs`, PR 171 |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins; the same tools rebuilt 1.2.19's published plugins byte for byte.

    python3 docs/releases/1.2.20/rebuild.py --check
    python3 docs/releases/1.2.20/rebuild.py --item-list FILE

## Checks

Outside the game: the review tests, 99 of 99 passed (Dynamic Campaign Mod 1.0.7, both [CT] UNREP files, game 261216b, members also checked on the default version 261116). The Python tests: 1,803 passed; `test_battle_briefings` was left out (its pictures render differently in the cloud) and `test_release_consistency_strict_passes` fails as before this release on the old R16 records.

The Workshop folder of the owner's PC, 30 December 23:58 UTC: every unit MNO names is still defined. The Mi-6 and Mi-26 update of 23:30 UTC brought a new `Mi24aTroopLanding.dll` (73b7f4df): no missing game reference on either game version.

In the game: nothing yet.
