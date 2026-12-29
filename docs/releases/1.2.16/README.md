# Modern Naval Operations 1.2.16

A small update of Workshop item 3849057685, over the published 1.2.15: 20 files are written, 0 of them new, and 0 are removed; the item then has 7,378 files. MNO Loader stays 1.2.5, so Keel asks no question. Required Items (214), the collection (215) and the load order stay as they are.

Published on Steam on 28 December 2026, 02:07 UTC, through the game's own uploader; the page texts followed (`STEAM-PAGES.md`). Hotfix 1 followed the same day at 08:27 UTC. Hotfix 2 followed on 29 December at 11:47 UTC. This folder holds the item with hotfix 2.

## Hotfix 2

The owner's word of 28 December 2026: "games seemed to freeze loading into the encyclodedia", "hot fix asap". The PC's logs show the tactical map, left popped out with R.A.T.S. Pop-Out Windows 2.2.0, at 14445 x 14420 in a picture of 16384 x 16384, about 8.5 GB on an 8 GB graphics card; in a session that loaded normally the map had 2181 x 1162. A full-screen map takes the size of the picture Pop-Out draws it in, and Pop-Out makes the picture 960 larger than its windows, so each made the other larger.

`PopOutSizeLimit.cs` gives every popped-out window a largest size before Pop-Out lays it out: its monitor's work area while it fills the picture, the whole desktop while it has a size of its own. `PopOutSizeLimit=0` in `sest_runtime.ini` turns it off. The Runtime is 1.28.2.

The owner, 28 December 2026: "Playtesting doesn't appear the updated formation manager is in". `SEST.ContactsFix.dll` started only with Contact Log loaded, which left the Required Items in 1.2.14; the PC's log of that morning says "inactive ... MissingMemberException: ContactLog.ContactLogBehaviour". The plugin (1.6.1, from pull request 154) now starts without it: MNO's Formation Manager layout, the camera compass, the preparation checklist of GCO battles, terrain cleanup and the price cache. Without Contact Log, F9 stays the game's quick load. The owner's word for the publication, 29 December 2026: "Just implement push, please."

Reviewed on 29 December against both game versions (0.9.3-261216 and 261116): every game, interface and loader member the UI plugin names is in both. Put right in the review:

- With Group Manager loaded, no Contact Log and the Formation Manager popped out, switching its layout failed: the pop-out panel was prepared only by the Contact Log part.
- The preparation checklist of GCO battles held the clock for as long as it counted as open. If it went away without its button, the battle could not start. It now holds four times, then lets the clock run.
- The checklist named Group Manager, which is optional; it names the Formation Manager.
- The log says how large Pop-Out's picture is. The `[SEST Pictures]` lines, which showed the freeze, stop once the UI plugin runs.

Six files of the item differ from hotfix 1, all in `plugins/`: the three SEST plugins, `README.txt`, `SEST_RUNTIME_README.txt` and `sest_runtime.ini`.

Checked: the review tests (89 passed, 0 failed), and outside the game Pop-Out's arithmetic round a window drawn by the interface engine (NoesisGUI 4.0.1): 16384 x 16384 without the limit, 4096 x 3072 with it on a 2560 x 1440 monitor. Then one start on the public beta 261216b with Keel 0.10.0 and the two monitors of the freeze, 29 December 2026 (112 code mods run, none failed):

| Step | Seen |
|---|---|
| Encyclopedia, map docked | loads in under 35 seconds |
| Map popped out at full size | "SceneMapViewModel fills its picture; held to its monitor, 2560 x 1392"; Pop-Out's picture stops at 5120 x 3072 (it reached 16384 x 16384 in the freeze) |
| Encyclopedia opened again with the map popped out, the case that froze | loads in under 30 seconds, same picture size |
| Northern Watch 01 | the preparation checklist shows and closes; MNO's Formation Manager layout, "Stock UI" and back; popped out and docked again |
| Camera compass | shows over the 3D view in the Encyclopedia. In the battle the log says it moved to the 3D monitor, but it could not be made out against a white sky |

Not played: a GCO battle, more than a few seconds of any battle, and the default version 261116.

The uploader could not measure `ger_ffg_f126_ffbnw` and `rnn_ddg_zeven`, as before. The upload left the publishing copy unchanged. Fifty unit files of the published item carry other measured values (`BakeVersion`, areas, gyration) than this repository's: the game wrote them at earlier uploads.

## Hotfix 1

R.A.T.S. Pop-Out Windows 2.2.0 came out on 28 December. MNO accepts Pop-Out by the SHA-256 of its DLL, so with the new version MNO's pop-out support stayed off: the F11 cost window and MNO's other windows could not be popped out. The hotfix adds the reviewed DLLs of Pop-Out Windows 2.2.0 and Rigging 1.1.1 to `data/author-images.json`. Sensor Views 0.7.0 needs no change. The Runtime is 1.28.1.

Five files of the item differed from the first 1.2.16 upload, all in `plugins/`: the three SEST plugins, `README.txt` and `SEST_RUNTIME_README.txt`. The owner's word of 28 December 2026, 07:04 UTC: "For all of these updates and required work, please push a hotfix if necessary."

Checked: the review tests with the new DLLs (86 passed, 0 failed); one start on the public beta 261216b with Keel 0.10.0 (112 code mods run, none failed, no Trust question). In Northern Watch 01 the log says "native window bridge attached to the inspected Pop-Out Windows image", and F11 opens, closes and opens again. The hotfix was not started on the default version 261116, and the step that moves F11 into a window of its own was not completed: a message of the mission lay over it.

Seen in that start, not caused by the hotfix:

- `SEST.ContactsFix.dll` logs "inactive; original behavior retained: MissingMemberException: ContactLog.ContactLogBehaviour". The plugin starts only when Contact Log is loaded, and Contact Log left the Required Items in 1.2.14. Without it the camera compass and the plugin's Formation Manager layout stay off. The logs of 1.2.15 and the first 1.2.16 have the same line.
- With the game's World View on another monitor and the map popped out, the monitor with the controls kept old pictures: closed windows stayed visible. Not looked into further.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.15 item with the changed files laid over it.

## What is in it

The owner's word of 28 December 2026, 00:52 UTC: "Do all updates and push hot fixes, etc".

| What | Source |
|---|---|
| Missiles on a link of their author's own, such as Euromod's satellite link, are left to it from launch to hit; MNO's network stands down for a session in which another mod guides every missile | PR 145, `MissileNetwork.cs`, `MissileNetworkRules.cs` |
| The first nuclear use, by the admiral who commands the whole theatre (`NuclearFirstUseRank=4`) | PR 141, `NuclearAuthority.cs` |
| Strikes on missile silos and launchers, by both sides (`WorldMissileSiteStrikes=1`) | PR 141, `MissileSiteStrikes.cs` |
| Two lines of the tutorial's first page that were cut off at the edge | `integration/world-sandbox/sest-tutorial.json` |
| The Hellenic Navy's 0.50 inch rounds cost $5, not $4,000: their files give the calibre in hundredths of an inch | `integration/common/cost_completion.py` |
| Fires on six tankers and supply ships (Teide, T2, Kaiser, Pashin, Kazbek, HMAS Supply): the game's T2 tanker has `0,0.0.064` for a fire's place, which is no number, and the other five took it over | `integration/replenishment/build_patch.py`, `integration/ran-fleet/build_fleet.py` |

The Runtime of the first upload is 1.28.0. No author's file, model or texture is copied anew.

The mods their authors updated on 27 December (Modern US Navy, Russian Submarines, German Navy, Spanish Navy 3.87, REDFOR, Republic of Korea, MQ-25A, Modern Hellenic Air Force, the Euromod Expansion Pack and others) were compared with the files MNO builds on. No unit file MNO names was removed or renamed, and MNO's patches still find their sections. New units in Modern Hellenic Air Force and REDFOR are not yet in MNO's lists.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the plugin list and the campaign read-me, worked out on the published ones.

    python3 docs/releases/1.2.16/rebuild.py --check
    python3 docs/releases/1.2.16/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.16/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428). They call MNO Loader's `MNO.Compat.dll`, which is the same in 1.2.4 and 1.2.5. Two builds gave the same bytes.

## Play test

The first 1.2.16 upload, 28 December 2026, 215 mods in MNO's recommended order, both game versions. This was a short start check: the owner does the longer play test after publication.

| | Stable Public Beta 261216b | Default 261116 |
|---|---|---|
| Code mods run | 112 | 108 |
| Reported a failed start | none | the five known author parts: MV-22 Deck Operations and four of JMSDF Fleet |
| Keel's question about MNO Loader | not asked | none open: the code mods ran |
| GCO career opens | yes | yes |
| F11, Nuclear page | names the rank of Force Commander and the nine missile sites | opens |
| Tutorial, first page | both lines whole | not looked at |

The log names "GCO missile site strikes installed" and "network guidance installed" (23 weapon families) on the beta.

Not played: a strike on a missile site, the first nuclear use itself, and a satellite-guided missile in its last approach. The rules behind them are covered by the review tests on the game's own code (87 of 87).

The uploader could not measure `ger_ffg_f126_ffbnw` and `rnn_ddg_zeven`, as in earlier releases. The upload left the publishing copy unchanged.
