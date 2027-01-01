# Modern Naval Operations 1.2.24

State on 1 January 2027: **published** to Workshop item 3849057685 at 09:44 UTC through the game's uploader, on the owner's choice of 09:29 UTC ("Yes, upload it and post the texts"). Its three new parts were seen working in the game before that. See *In the game* below.

An update of Workshop item 3849057685 over the published 1.2.23 hotfix 1. The counts are in `update.json` and `tools/tests/test_workshop_1224.py`. The three SEST plugins are built anew (Runtime 1.35.0). Required Items, load order (249 entries) and MNO Loader (1.2.8, from 1.2.23 hotfix 1) stay as they are.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.23 hotfix 1 item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| Campaign strikes fly through battles fought on their way | PR 196 |
| Aircraft that have fired come into a battle with what they have left | PR 198 |
| Base access as a goal of air base, naval base and submarine Careers; eight naval base starts (71 starts) | PR 200 |
| The Luzon Strait missions of MNO Generated Forces draw Republic of China Armed Forces' Kang Ding class | commit 4be403b5 (PR 194's branch) |
| All 22 Generated Forces missions as the builder writes them today. The published ones were still those of 1.2.5: they are not in `integration/dist`, so no later update noticed they had changed | this branch |
| Missiles still in their pallet or box stay on the campaign map (196 and the pallet handling together) | this branch |
| The GCO score is read from a save in which the Construction Extension's own part follows it | this branch |
| `animations/eu_nulka_hatches.ini`: lids of the Nulka launchers, made from Euromod - Main Pack's file. It was only in the Anchorchain pack that left in 1.2.23. Without it the game logs an error for each such ship and launches through closed lids; nothing else depends on it (read in the game's code) | this branch |
| No freeze at the first altitude order: the AC-130 mod's search for Realistic Combat is made only with that mod there | PR 202 |
| US P-8A patrols in GCO fly with ASW first in their loadout list. Dynamic Campaign Mod gives a patrol aircraft without a `Recon` loadout the first one listed, and both files listed `Empty` first | `FIRST_LOADOUT` in `integration/modern-aircraft/review_data.py` |

Choices that are not the owner's and can be changed: the 120 nautical miles and 36 missiles of PR 196 (`BattleSalvosNm`, `BattleSalvosMax`), and the reach, number of bases and length of the jobs of PR 200.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins (.NET SDK 8.0.428; the same tools rebuilt 1.2.23's published plugins byte for byte before this build).

    python3 docs/releases/1.2.24/rebuild.py --check
    python3 docs/releases/1.2.24/rebuild.py --item-list FILE

## Checks

Outside the game:

- `tools/build_all.py --from-scratch`: all 30 packs, equal to the committed output. The lid file came after that run; its pack and the combined pack were built again.
- Review tests on the plugins (Dynamic Campaign Mod 1.0.7, Pop-Out Windows, both UNREP plugins, game 261216b, members of 261116): 110 groups passed, 0 failed.
- A new test, `gco-together` (73 checks), runs all nine GCO additions at once on Dynamic Campaign Mod's own code: a strike, a battle, leaving it, saving, loading. It also loads a career of the owner's from 31 December (177 groups, 137 flights, one strike): every base stays open, nothing is added to the save, and it is the same after being written again.
- `tools/tests`: all 119 test files pass except `test_battle_briefings` (the builder's picture libraries differ in the cloud) and `test_update_release_records`' strict check (five old advisories), as in 1.2.23. The checks of the release gates pass. They were run again with 1.2.23 hotfix 1 taken in; the plugins' sources did not change with it.

## In the game

1 January 2027, 07:49 to 08:25 UTC, on the owner's PC while it was free, with separate saves (beta 261216b, Keel 0.10.0, Dynamic Campaign Mod 1.0.7), before PR 202 and the P-8 change were taken in:

- Strikes: 24 JASSM-ER for a base outside the battle and 12 CJ-20 for Camp Lemonnier flew in at their times. Patriots shot down 9 CJ-20, 3 reached the base. Both closing messages had the right numbers, and the 24 were settled by the campaign afterwards.
- Aircraft that have fired: a Rafale pair and a P-8A came in with exactly what was left.
- Base access: Souda Bay start, allied bases closed, a course to Salamis refused with its message, Greece's job first, the F11 block right. Carrying the job out was not played.
- Speed: while the 24 missiles were over the crowded coast of Djibouti, the game's fixed step rose from 3 to 17 ms (8 frames a second at x5) for about a minute.

09:04 to 09:14 UTC, with the final plugins (Runtime f6cb825e):

- Altitude: in *Luzon Strait - Submarine barrier* a P-8A got two altitude orders. No freeze of seconds (longest frame in that half minute 0.6 s, cause not looked at), and no "Could not find type named" line in the log.
- The mission drew a US group with a Cheng Kung class frigate and ran; it was left after half a minute.

Not seen in the game: the P-8A patrol loadouts in GCO, the other Generated Forces missions, the lids, the score fix. Play test steps: `docs/playtests/battle-salvos-play-test.md`, `docs/playtests/flight-stores-play-test.md`, `docs/playtests/gco-base-access-20270101.md`.

## Published, 1 January 2027

1. Workshop watch on the PC, 09:30 UTC: no Required Item is missing and every unit MNO names is still defined. AGM-114M and AGM-114R now come from 3567228449 instead of 3820759806, as seen since 31 December. Two Required Items had updated on 1 January and were installed: Euromod-South Korea Navy and Modern US Navy.
2. The upload copy was the installed item: 7,556 files. 56 of them differ from the repository's list, as before: 55 carry the game's own `[Measured]` block, the other is `gco_briefing/manifest.json`. Its hashes were the same before and after the upload.
3. Posted by 09:53 UTC: item description, change note, "Known issues in 1.2.24", "READ FIRST (1.2.24)", the mod list topic and the collection description. The public pages were read back and match `STEAM-PAGES.md`. MNO Loader, Required Items, the collection's list and the load order topic did not change.
4. "Known issues" was shortened before posting: a Steam topic holds 8,000 characters. The 1.2.21 part went, and a few lines that say nothing new.

## Hotfix 1

State: **published 1 January 2027, 11:38 UTC**, uploaded by the owner through the game from the checked copy (7,574 files); Steam lists 938.668 MB. The owner posted the change note (`STEAM-CHANGE-NOTE-HOTFIX-1.txt`) and the Known issues text; both read back from the public pages at 11:48 UTC and are word for word right.

At 10:01 UTC on 1 January Steam brought an update of Turkish Navy Mod (3865216392) with new destroyers, and the game stopped on its loading screen: "The unit catalog contains 4040 classes, but classification supports at most 4032". The load order on the PC was the standard 249 entries without extras, so everyone with the full list is affected. Both game builds have the limit (`UnitMetadataProvider`, `ClassInfoUtils.BitCapacity`). It counts every unit file (3,459 that day) and one class per named loadout of a warship with several.

Two parts, 20 files (18 new), item 7,574 files:

| What | Why both are needed |
|---|---|
| `vessels_overwrite/*_Catalog_SEST.ini`: 18 names off the loadout lists of 18 ships (`CATALOG_ROOM` in `integration/collection-fixes/build_patch.py`) | After a start that did not finish, Keel 0.10.0 starts no mod early, and a start over the limit never finishes. A player already stuck can only be helped by data. |
| SEST Menu Background 1.4.1, `CatalogGuard`: over the limit, the last warships get no classes of their own for their loadouts | Keeps later mod updates from doing it again. It is silent under the limit. SEST.ContactsFix pins the menu plugin's hash and is built again. |

About 4,022 of 4,032 are used with the 18 names off. That is little room for a start the guard cannot help; the next update should free more.

Nothing in MNO's missions, campaigns or GCO's force list names one of the 18, nor did a save on the PC. The ship's own file keeps the loadout's keys, and the game reads the name a mission gives without checking the list (read in its code, not tried). HMAS Choules' Galicia and Castilla stay: Southern Watch 03 uses Galicia.

Seen in the game, 10:24 to 10:55 UTC (beta 261216b, Keel 0.10.0, 249 entries):

- The plugin alone after a start that did not finish: not started, same message.
- The data files after a start that did not finish, Ignore pressed: main menu, all mods on.
- The plugin alone after a good start, 4,040 classes: "3459 unit files, limit 4032: the last 2 warships ...", main menu.
- The 20 final files together, after a good start: main menu, and no line from the guard, so the list fits by itself.
- MNO Gallery opened from the main menu, then EXIT with the browser open (it had been open before): Steam went back to Play.

Fixes of 1.2.23 and 1.2.24 seen in the game the same day, 10:52 to 11:13 UTC, with the hotfix in:

- **Pallets:** a C-17A let 18 AGM-158C-3 out of two boxes. With four hostile ships identified near the one aimed at, both boxes shared over the four, and all four sank. With the other three not identified yet, all 18 went for the ship aimed at, as designed.
- **GBU-31:** an F-15EX (Quicksink) dropped its four at a ship from 20,000 ft and sank it.
- **P-8A patrols:** ten GCO hours from a save of before the fix: 27 P-8A flights prepared since carry ASW, none is empty. Two flights from before the fix still are.
- **Citation:** "Open the citation" opens in front of the Service Record.

## Hotfix 2

State: **published 1 January 2027, 13:27 UTC**, on the owner's choice of 12:42 UTC ("Yes, upload it and post the texts"), through the game's uploader from the checked copy (7,574 files). The change note (`STEAM-CHANGE-NOTE-HOTFIX-2.txt`) and the "Known issues in 1.2.24" topic were read back on the Steam pages.

The same update of Turkish Navy Mod (3865216392, 10:01 UTC) replaced 14 ship files that GCO named. Dynamic Campaign Mod then refuses every new campaign: "The campaign can't start: this game has no tdk_dd_gearing ...".

Seven files, none new, item stays 7,574 files: the two campaign files, `sest_operations.json`, the ship prices, two text files, and `SaveUnitRenames` in `plugins/sest_runtime.ini`, which gives saved games with the old ships a ship of the same class. The plugins are those of hotfix 1. The 14 `*_Reload_SEST.ini` patches for the old ships stay in the item; 1.2.25 takes them out.

Seen in the game before the upload (beta 261216b): a new GCO campaign starts, and a test save with the old ship names loads and logs the new names.
