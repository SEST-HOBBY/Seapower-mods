# Modern Naval Operations 1.2.20

State on 31 December 2026: **published**, live on Steam since 01:54 UTC (owner, 30 December 23:52 UTC, on the four pull requests and the smoke fix: "push now and then advise what to merge on Git"; "Super Hornet smoke fix: yes or no? - yes"; 31 December 01:12 UTC, on the card: "Upload now, skip the test"). Started in the game once for the upload; no battle was played.

An update of Workshop item 3849057685, over the published 1.2.19 with hotfix 1: 79 files are written, seven of them new, and two are removed; the item goes from 7,395 to 7,400 files. The three SEST plugins are built anew (Runtime 1.31.0), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items, the collection and the load order stay as they are.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.19 item with these files laid over it and `ui/profiles/usn_sh-60b_y2k.png` and `ui/profiles/usn_mh-60r_p2.png` taken out.

## What is in it

| What | Source |
|---|---|
| Aircraft can release five guided bombs of other mods (owner, 30 December: the F-15 "has problems" with the GBU-31; it flew over the target and turned away). Key-level patches for `dts_gbu-31`, `dts_gbu-32`, `f16_gbu-32`, `us_gbu-31v3`, `usn_gbu-31` | PR 173, `integration/stat-fixes/extra-fixes.tsv`, `tools/tests/test_guided_bomb_release.py` |
| Formation Manager, MNO layout: drag edges for column width, tile width and one to three lines; a third and fourth tile line (order, fuel, hull, weapons, EMCON, weapons left by kind); bearing and distance from the unit selected on the map; Sort and Find (owner, 30 December: a low-visibility way to change widths and heights, and more to read) | PR 169, `integration/beta-feature-parity/ui/FormationBoard.cs`, `FormationBoardView.cs`, `FormationBoardRules.cs` |
| The see-through step also applies in windows moved out with R.A.T.S. Pop-Out Windows (owner, 30 December: "Transparency doesn't work in Pop out window"). `WindowSeeThrough=0` takes the button away | PR 170, `integration/beta-feature-parity/ui/WindowFade.cs`, `WindowFadeRules.cs` |
| Commander faces in the game's Task Force campaigns (owner, 30 December: "Maybe add the custom portraits to the task force campaigns"). `TaskForcePortraits=0` turns it off | PR 172, `integration/beta-feature-parity/runtime/TaskForcePortrait.cs`, `TaskForcePortraitRules.cs` |
| Super Hornets, Growlers, the RAAF F/A-18F and the F-35C use the game's Hornet smoke emitter in place of the F-4J's and the Mirage F1's (owner, 30 December: why are the trails black; "yes" to the fix) | `integration/common/exhaust.py`, the builders of `growler-ngj-malice`, `allied-fixes`, `f-35c-jatm` |
| Modern US Navy v.703 (31 December 01:02 UTC) renamed its MH-60R from `usn_mh-60r_p2` to `usn_mh-60r_musn`; found by the Workshop watch on the owner's PC twelve minutes later. GCO names the helicopter, so Dynamic Campaign Mod would not load GCO. MNO follows the name in both campaign files, the battle briefing list, 45 cross-deck lists, the cost lists, the Gallery and the profile picture | `mods-source/3390330875` (81 text files of v.703), `integration/cross-deck/build_pack.py`, `integration/gallery/profiles.tsv`, all packs rebuilt |
| The renamed `usn_sh-60b_musn` has its year in GCO's unit lists, and its Gallery page and profile picture | `integration/world-sandbox/service-dates.tsv`, `UnitYearsTable.cs`, PR 171 |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins; the same tools rebuilt 1.2.19's published plugins byte for byte.

    python3 docs/releases/1.2.20/rebuild.py --check
    python3 docs/releases/1.2.20/rebuild.py --item-list FILE

## Checks

Outside the game: the review tests, 99 of 99 passed (Dynamic Campaign Mod 1.0.7, both [CT] UNREP files, game 261216b, members also checked on the default version 261116); the plugins did not change with the MH-60R rename. The Python tests after the rename: all pass but `test_release_consistency_strict_passes`, which fails as before this release on the old R16 records; `test_battle_briefings` was left out (its pictures render differently in the cloud).

The Workshop folder of the owner's PC: 30 December 23:58 UTC, every unit MNO names is still defined; 31 December 01:14 UTC, `aircraft/usn_mh-60r_p2` is gone (Modern US Navy v.703); 01:41 UTC, with the rebuilt files laid over, every unit MNO names is defined again. The Mi-6 and Mi-26 update of 30 December 23:30 UTC brought a new `Mi24aTroopLanding.dll` (73b7f4df): no missing game reference on either game version.

In the game (stable Public Beta 261216b, the owner chose to upload without a play test): it starts, Keel reports 116 mods running and no problem, MNO's profile reads 1.2.20, Player.log holds no exception. No scenario, campaign or battle was started, so none of the new features and neither rename fix was seen in the game. The default version 261116 was not started.

## Published

Uploaded through the game's Mod Manager on the owner's PC, 31 December 2026 01:54 UTC, from a copy of the installed item (7,400 files, hashes in `_mno-staging\1220-uploaded.sha256` there; 38 files differ from `rebuild.py --item-list` only by the `[Measured]` sections the game writes). Change note: `STEAM-CHANGE-NOTE.txt`. Page texts: `STEAM-PAGES.md`.
