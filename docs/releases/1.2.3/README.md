# Modern Naval Operations 1.2.3 (candidate, not published)

An update over the published 1.2.2 Workshop item 3849057685: 847 files added, 29 replaced and 200 removed, which makes an item of 6,540 files. Nothing here has been uploaded to Steam. The plugins are compiled and pass the automated review suite, every other file is checked by script against this checkout, and the PC scripts were run against a full copy of the 1.2.2 item. Play test results are recorded [below](#play-test-of-the-full-build).

Never publish this folder, the update files or the development tree as a whole Workshop item. `3-Stage.cmd` builds the publishing copy from the installed 1.2.2 item.

## What changes for players

- **GCO starts on the default game version again.** Its purchase list named the E-3C, which only the public beta has ([detail](#gco-starts-on-the-default-game-version-again)).
- **GCO is the one dynamic campaign, and it has the Arctic.** GCO: Northern Flank 2028 and GCO: Northern Sea Route 2028 are removed. Their 14 Arctic bases, 17 forces and 5 patrols are in GCO (232 bases, 345 forces, 64 patrols). A career saved in either regional campaign no longer opens; a GCO career continues.
- **Northern Watch**, a new standard campaign under Campaigns, tells the Arctic war in missions (172 files).
- **Each nation's own land forces in GCO.** Base garrisons, air defence and troops ashore use the nation's own equipment where the mod list has it: 33 of 38 nations change at least one list.
- **Formation Manager** (public beta): two buttons beside Group Manager's four filters, Ground units and Bases and installations. The land rows shortcut is now Ctrl + Alt + G, because Pop-Out Windows 2.1 uses Ctrl + Shift + G.
- **F11 in a mission** (public beta) opens MNO's costs as a compact panel in MNO's wording, with a Details button to the full window and Compact back. Combat Cost Tracker 0.8.1 is accepted.
- **Weather data sets.** Files in `LocalLow\Triassic Games\Sea Power\SEST\weather-grids` play weather that differs by place and changes by the hour, in missions that set no weather on a timer of their own. In GCO battles on the public beta, sensors read the weather where each check happens.
- **Fewer weather posts.** The Intel screen gets at most one short METOC brief per game hour; fog, thunderstorms and sea state 6 still warn at once.
- **Mission editor.** A new mission starts on today's date, the year list runs to 2040, and the map shows 910 more places worldwide.
- **Supply ships.** 174 more ships can reload at sea. MNO no longer replaces 187 hull files of other mods, so their authors' updates show again. 139 copies stay, because the game reads hull sizes from them that the author's file does not carry.
- **Red force.** 54 corrected figures for Russian, Chinese and Iranian units from published sources, 49 more photographs in the Gallery and 76 encyclopedia pictures (69 new).
- **F/A-18E and F/A-18F loads work again.** U.S. Navy 2027 Capabilities renamed its wing-mounted AIM-120D-3 on 20 December 2026; MNO's loads named the old one.
- **Contacts** goes away with the mission and no longer runs over the menus.

MNO Runtime is 1.15.0. Required Items, the load order and the profile name "MNO 1.2.2" are unchanged. `Gallery/horizon-1920.jpg`, an unused photo with no recorded source, is not in 1.2.3: `known` never listed it and staging leaves it out.

## Where each part comes from

| Part | Files | Source |
| --- | --- | --- |
| Plugins | 3 | `integration/mno-loader/build-keel-mods.sh`, recorded in [build-receipt.json](build-receipt.json) |
| GCO definition and its operations manifest | 2 | composed by [rebuild.py](rebuild.py): the published 1.2.2 file, [campaigns.py](campaigns.py) (E-3C), `integration/world-sandbox/arctic_theatre.py`, `integration/land-warfare/land_warfare.py` |
| Northern Watch | 172 | `integration/dist/SEST_Integration` |
| Reload patches, editor place lists, `sest_runtime.ini` | 514 | `integration/dist/SEST_Integration` |
| Red force figures | 46 | `integration/stat-fixes/SEST_Stat_Fixes` |
| Red force photographs and `Gallery/encyclopedia.js` | 126 | `integration/gallery/SEST_Gallery` |
| Texts, the Gallery's other data files, the F/A-18 files, the cost table | 13 | [update](update) |

The 13 files in `update` were worked out on the bytes of the installed 1.2.2 item, which the builders do not reproduce: the builders on the default branch still write the 1.2 world and edition, and the game measures unit files when a mod is uploaded. [published-1.2.2.sha256](published-1.2.2.sha256) lists the whole 1.2.2 item as Steam delivers it (5,893 files, read on the owner's PC on 22 December 2026). It equals the 1.2.2 release record except for `vessels/usn_lhd_wasp.ini`, which the game measured at that upload.

[update.json](update.json) lists every file 1.2.3 writes (`files`), every 1.2.2 file it removes (`delete`), the 1.2.2 bytes of both (`baseline`) and every path of the 1.2.3 item (`known`).

```bash
python3 docs/releases/1.2.3/rebuild.py --check
bash integration/mno-loader/build-keel-mods.sh BUILT MNO_LOADER_1.2 REFERENCES
python3 docs/releases/1.2.3/rebuild.py --plugins BUILT --out NEW_FOLDER
python3 docs/releases/1.2.3/rebuild.py --item-list ITEM.sha256
python3 -m pytest tools/tests/test_workshop_123.py
```

The plugins compile with .NET SDK 8.0.428, the 1.2.2 reference set (game Build 261216) and MNO Loader 1.2, the toolchain that rebuilds the 1.2.2 plugins byte for byte. `--check` fails when a compiled source differs from the recorded build. Do not replace a hash to accept a mismatch: rebuild, and find out why it differs.

## GCO starts on the default game version again

The GCO campaigns of 1.2.2 list `usaf_e-3c` in their purchase list. Sea Power added the E-3C in Build 261204, on the public beta. The default public build (0.9.3 Build 261116) does not have it, and Dynamic Campaign Mod checks every non-ground purchase-list unit when a campaign starts, so on that build every GCO start stops with "this game has no usaf_e-3c". A player reported it on 22 December 2026.

1.2.3 leaves the E-3C out: one purchase-list entry and one price (1,732 buy entries, was 1,733). No force, wing, yard or mission used it. The E-3A and E-3G stay on sale at the same tier and price.

[campaigns.py](campaigns.py) edits the frozen 1.2.2 copy in [../1.2.2/update](../1.2.2/update), not the world builder's output. [campaigns.json](campaigns.json) records the SHA-256 of each published 1.2.2 file and of its result, and still lists the two regional campaigns of the first 1.2.3 build; 1.2.3 as published removes both.

## Mods that updated while 1.2.3 was built

On 22 December 2026 the current text files of the 21 Workshop items that had updated since 19 December were read from the owner's PC and 1.2.3 was checked against them with `tools/workshop_watch.py check`.

- One unit MNO names was gone: `ammunition/usn_aim-120d-3_w`, renamed `usn_aim-120d3_w`. Fixed as above.
- Every unit the new GCO definition names (60 land unit types, 1,732 purchase list entries, 296 fleet unit types) is defined on that PC.
- All 519 reload patches equal the ones worked out again from the PC's files, and all 46 red force figure files still apply.
- MNO still ships whole copies of some files their authors changed. Hidden by those copies and not taken in: the new F/A-18E and F/A-18F loads of U.S. Navy 2027 Capabilities, the Hypersonic Waverider 1.0.7 flight profile, and small figures on `usn_rgm-109j`, `usn_rim-174a`, `usn_rim-174c`, `usn_rim-66p` and `usn_gbu-53`.

## On the PC

The kit is this folder's scripts, `update.json` and `published-1.2.2.sha256` beside an `update` folder written by `rebuild.py --out`. Close Sea Power first. Each step stops with a message instead of guessing. No step erases a file: what leaves the item is moved to a holding folder under `%LOCALAPPDATA%\SEST\MNO-Test`.

1. `0-Status.cmd` shows whether the installed item holds 1.2.2 or 1.2.3.
2. `1-Test-Install.cmd` copies the 229 files 1.2.3 replaces or removes to `%LOCALAPPDATA%\SEST\MNO-Test\123-backup-of-122-full`, checks the copy, writes the 876 files of 1.2.3 into the installed item and moves the 200 removed files out. It refuses an item that is not the published 1.2.2.
3. Play test (below).
4. `2-Test-Restore.cmd` puts the 1.2.2 files back and moves the added files out. Staging refuses to run while the test files are installed, so that the last step checks Steam's own download.
5. `3-Stage.cmd` checks every file 1.2.3 keeps against `published-1.2.2.sha256`, then builds the publishing copy in `StreamingAssets\MNO_123_Publish`. In the game: Mods, Workshop Upload, **Update Existing** for item 3849057685, choose that folder, keep the Local copy disabled.
6. `4-Finish.cmd` moves the publishing copy out of the game folder.
7. After Steam has downloaded the update, `5-Verify.cmd` checks the 876 files in the item and that the 200 removed files are gone. The game measures unit files during an upload; a unit file that differs only in its `[Measured]` section passes and is counted.

Steps 5 to 7 publish. They are the owner's decision each time.

## Play test list

1. Both game versions: the game starts, Keel's list shows the same mods running as with 1.2.2, and `Player.log` has `unit rules installed`, `mission editor date installed` and `mission editor world places installed`.
2. Default public build (0.9.3 Build 261116): a new Global Command Operations career reaches the campaign map, with no "this game has no usaf_e-3c". The campaign list has one [Dynamic] MNO entry.
3. Both: Campaigns lists Northern Watch; its first mission starts.
4. Public beta: Formation Manager's two new buttons, Ctrl + Alt + G, F11's compact panel with Details and Compact, also with the window popped out.
5. Public beta: a new GCO game shows the Arctic bases; `Player.log` is read for "Land map:" lines; one battle.
6. Public beta: a GCO career saved under 1.2.2 loads.
7. Mission Editor: a new mission opens on today's date, the year list ends at 2040, the map shows places outside Europe.
8. A ship whose copy was removed reloads alongside a supply ship.
9. Encyclopedia pictures for Kirov, Shandong, Lada, Osa, Su-30SM and WZ-7; a Type 052D tops out at 30 knots.
10. An F/A-18E with an AIM-120D-3 load carries the missiles.

## Play test of the full build

To be recorded here after the test on the owner's PC.

## Play test of the first, nine-file build, 22 and 23 December 2026

This is the record of the first 1.2.3 build (Runtime 1.14.3, nine files), kept because the larger build carries the same fixes. Played on the owner's PC by remote control, with 231 Workshop mods, Keel 0.9.0 and Combat Cost Tracker 0.8.1, a version MNO has not reviewed. The nine files went in with `1-Test-Install.cmd`; `0-Status.cmd`, `1-Test-Install.cmd` and `2-Test-Restore.cmd` ran on Windows PowerShell 5.1 against the real item. The logs of each session are kept on that PC, not in this repository.

The first session ran the previous candidate (Runtime 1.14.2). It showed the cost details window reading the price lists twice a second, which is what Runtime 1.14.3 fixes. Its other results carry over, because nothing else changed between the two builds.

| List item | Result |
| --- | --- |
| 1. Default public build 0.9.3 Build 261116 | Runtime 1.14.3 runs (Keel: 108 running, 5 failed, none of them MNO's). GCO starts as Theatre Commander and as a Career (a cruiser group from the Luzon Strait); Northern Flank starts as Theatre Commander. Each reached its map with the opening naval message, and no "this game has no usaf_e-3c". The purchase list was checked in the files, not opened in the game. |
| 2. Public beta 0.9.3 Build 261216b | A new GCO career, one battle played to its end, the debrief, an award and the next order (1.14.2). Contacts docked, detached to the second monitor and returned (1.14.2). With 1.14.3: no Contact Log activity in 4 h 47 min at the menus; on entering the next mission Contact Log opened its window by itself because it was open when the last mission ended, and its button closed and opened it. |
| 3. F11 and Shift+F11 | F11 toggles the tracker's own panel. Shift+F11 opens MNO's details, whose totals matched the tracker's (1.14.2). With 1.14.3 and the window open: 32 to 34 frames a second with the simulation running, the same as with it closed; 1.14.2 gave 10 to 14. |
| 4. Southern Watch 05 | 70 mission minutes at up to 30 times speed: one forecast at 1410, no second brief and no warning, because nothing significant changed. "Operation complete" offered Continue playing; End Mission gave the After Action Report. The Intel screen itself was not opened; the count comes from the Runtime's log. |
| 5. Keel's mod list | Beta: 101 running, 1 with errors, 6 failed, 7 not started, the same as with 1.2.2. |
| 6. Saved career | The owner's GCO career saved under 1.2.2 on 21 December loads. No save on that PC owns an E-3C, so that case is still untested. |

Found in the test and not changed in 1.2.3:

- The Runtime's own reset of Contact Log on leaving a mission never logged in either session. Contact Log stops at the menus all the same, and it reopens in the next mission as described above. On the GCO campaign map, a scene the Runtime does not treat as "left the mission", Contact Log 1.0.1 still scans its bar for about 100 ms every 3 seconds.
- MNO's cost details window and a detached Contacts window open on the monitor that shows the 3D view.
- On the default build the Runtime reports weather along sensor sight lines, topography on planning maps and F11 campaign totals as not installed, as the read-me says, and SEST UI Follow-up stays inactive there.

## Left out of 1.2.3

- The Ghost Shark launch-depth adapter (MNO Loader 1.2.1): built, not run in the game. It needs its own Workshop item update.
- The High North land front: its land grid cannot be rebuilt for GCO with the tools at hand. GCO keeps the Korea front.
- The two Dynamic Campaign Mod land add-ons as Required Items: only after they pass a play test on both game versions.
- Author changes hidden by MNO's remaining whole-file copies, listed above.
- The Gallery's GCO price for the E-3C and its provider name for the 187 hulls (Gallery `specs.js` is unchanged).
- A saved career that owns an E-3C: none exists on the test PC.
- The world builders still write the 1.2 world. When they are brought up to the published campaigns, take `drop_units`, the Arctic and the land forces into the builder.
