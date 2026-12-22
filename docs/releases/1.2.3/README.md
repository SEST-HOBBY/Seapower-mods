# Modern Naval Operations 1.2.3 (candidate, not published)

An update of nine files over the published 1.2.2 Workshop item 3849057685. Nothing here has been uploaded to Steam. The plugins are compiled and pass the automated review suite, the campaigns and texts are checked by script, and the nine files were installed and played on the owner's PC on 22 and 23 December 2026 on both game versions ([Play test results](#play-test-results-22-and-23-december-2026)).

Never publish this folder, the nine-file update or the development tree as a whole Workshop item. `3-Stage.cmd` builds the publishing copy from the installed 1.2.2 item.

## What changes for players

- **GCO starts on the default game version again.** See below.
- **Fewer weather posts.** With `MetocIntel=1` (the default) the Intel screen gets at most one short METOC brief per game hour, and only when a significant change was forecast since the last one: an hour of steady weather brings none. New fog, thunderstorms and sea state 6 still warn at once. A significant change forecast inside the hour is held and goes out with the next brief. `MetocIntel=all` brings back every post, `0` none.
- **Contacts** goes away with the mission and no longer runs over the menus. Its start-up no longer depends on the F11 costs window. Contact Log remembers whether its window was open: when it was open as the last mission ended, it opens by itself in the next one.
- **F11 with a newer Combat Cost Tracker.** Only when the installed tracker is a version MNO has not reviewed, F11 keeps the tracker's own compact panel and Shift+F11 opens MNO's detailed costs. With the reviewed tracker nothing changes. That window reads the price lists once each time it opens. In the first play test (22 December, tracker 0.8.1, 231 mods) the earlier build read them twice a second and the game fell from about 39 to about 11 frames a second while the window was open.
- The tracker scan after start-up is lighter.

MNO Runtime is 1.14.3. Required Items, the load order, the profile name "MNO 1.2.2", `sest_runtime.ini` and the Gallery are unchanged, so the Gallery still shows 1,733 GCO prices.

## GCO campaigns start on the default game version again

All three GCO campaigns of 1.2.2 list `usaf_e-3c` in their purchase list. Sea Power added the E-3C in Build 261204, on the public beta. The default public build (0.9.3 Build 261116) does not have it, and Dynamic Campaign Mod checks every non-ground purchase-list unit when a campaign starts, so on that build every GCO start stops with "this game has no usaf_e-3c". A player reported it on 22 December 2026.

1.2.3 leaves the E-3C out of the three campaigns: one purchase-list entry and one price each (1,732 buy entries, was 1,733). No force, wing, yard or mission used it. The E-3A and E-3G stay on sale at the same tier and price. Players on the beta lose nothing else.

The E-3C is the only unit file the game gained between the 0.9.2 export and the Build 261216 export in `mods-source/_vanilla`, so it is the only base-game unit the default build lacks.

[campaigns.py](campaigns.py) edits the frozen 1.2.2 copies in [../1.2.2/update](../1.2.2/update), not the world builder's output: the builders on the default branch still write the 1.2 world, and a plain build would undo the 1.2.1 and 1.2.2 campaign work. [campaigns.json](campaigns.json) records the SHA-256 of each published 1.2.2 file and of its 1.2.3 result, and the units left out with the reason. A changed base stops the edit, and so does a unit that a force or yard still names.

## The nine files

[update.json](update.json) lists them with their SHA-256, the 1.2.2 bytes they replace (`baseline`) and every path of the 1.2.2 item (`known`, 5,893 paths).

| File | Source |
| --- | --- |
| `plugins/SEST.RuntimeFixes.dll`, `SEST.ContactsFix.dll`, `SEST.IdentifyDataPaths.dll` | `integration/mno-loader/build-keel-mods.sh`, recorded in [build-receipt.json](build-receipt.json) |
| three `dynamic_campaigns/*/campaign.json` | [campaigns.py](campaigns.py) |
| `_info.ini`, `WORLD-CAMPAIGN-READ-ME.txt`, `plugins/SEST_RUNTIME_README.txt` | [update](update) |

```bash
python3 docs/releases/1.2.3/rebuild.py --check
bash integration/mno-loader/build-keel-mods.sh BUILT MNO_LOADER_1.2 REFERENCES
python3 docs/releases/1.2.3/rebuild.py --plugins BUILT --out NEW_FOLDER
python3 -m pytest tools/tests/test_workshop_123.py
```

The plugins compile with .NET SDK 8.0.428, the 1.2.2 reference set (game Build 261216) and MNO Loader 1.2, the toolchain that rebuilds the 1.2.2 plugins byte for byte. `--check` fails when a compiled source differs from the recorded build. Do not replace a hash to accept a mismatch: rebuild, and find out why it differs.

## On the PC

The kit is this folder's scripts and `update.json` beside an `update` folder written by `rebuild.py --out`. Close Sea Power first. Each step stops with a message instead of guessing.

1. `0-Status.cmd` shows whether the installed item holds 1.2.2 or 1.2.3 files.
2. `1-Test-Install.cmd` copies the nine 1.2.2 files to `%LOCALAPPDATA%\SEST\MNO-Test\123-backup-of-122`, checks the copy, then puts the 1.2.3 files in the installed item. It refuses an item that is not the published 1.2.2.
3. Play test (below).
4. `2-Test-Restore.cmd` puts the 1.2.2 files back. Staging refuses to run while the test files are installed, so that the last step checks Steam's own download.
5. `3-Stage.cmd` builds the publishing copy in `StreamingAssets\MNO_123_Publish` from the installed 1.2.2 item plus the nine files. In the game: Mods, Workshop Upload, **Update Existing** for item 3849057685, choose that folder, keep the Local copy disabled.
6. `4-Finish.cmd` moves the publishing copy out of the game folder.
7. After Steam has downloaded the update, `5-Verify.cmd` checks the nine files in the item.

Steps 5 to 7 publish. They are the owner's decision each time.

## Play test list

1. Default public build (0.9.3 Build 261116): start a new Global Command Operations career, and one of the two regional campaigns. Both must reach the campaign map. The purchase list offers the E-3A and E-3G and no E-3C.
2. Public beta: the same start, then one battle. Open Contacts docked and detached, use Next, leave the mission and enter another: the window does not show over the menus, and its button opens and closes it in the next mission.
3. F11 and Shift+F11 in a battle with the installed Combat Cost Tracker. `BepInEx\Keel-report.txt` names the installed tracker version.
4. A mission with timed weather (Southern Watch 05): at most one METOC brief per game hour in Intel, and a warning at once for fog, thunderstorms or sea state 6.
5. Keel's mod list: the same mods running as with 1.2.2.
6. Public beta: load a GCO career saved under 1.2.2, if there is one that owns an E-3C. It loads and keeps the aircraft (Dynamic Campaign Mod checks saved units against the game, not the purchase list).

## Play test results, 22 and 23 December 2026

Played on the owner's PC by remote control, with 231 Workshop mods, Keel 0.9.0 and Combat Cost Tracker 0.8.1, a version MNO has not reviewed. The nine files went in with `1-Test-Install.cmd`; `0-Status.cmd`, `1-Test-Install.cmd` and `2-Test-Restore.cmd` ran on Windows PowerShell 5.1 against the real item. The logs of each session are kept on that PC, not in this repository.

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

## Left out of this candidate

- From the play test: the purchase list and the Intel screen opened in the game, a saved career that owns an E-3C, and the other regional campaign (Northern Sea Route) on the default build.
- The Gallery's GCO price for the E-3C (staging hold on the Gallery).
- The comment on `MetocIntel` in `sest_runtime.ini` (the file is unchanged; the read-me carries the new behaviour).
- The ten Required Items their authors updated on 20 and 21 December, and the JMSDF, UNREP, Ghost Shark and DCM salvo-hold compatibility work.
- A Runtime guard that drops unknown purchase-list units before DCM's check. It needs the live DCM 1.0.6 to review against.
- The world builders still write the 1.2 world. When they are brought up to the 1.2.2 campaigns, take `drop_units` into the builder so the purchase list never names a unit the default public build lacks.
