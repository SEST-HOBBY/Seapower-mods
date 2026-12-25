# Modern Naval Operations 1.2.6

An update of Workshop item 3849057685 for Dynamic Campaign Mod 1.0.7, which its author released on 24 December 2026. It goes with MNO Loader 1.2.1 (item 3857664985). Eight files of the published 1.2.5 item change, none is added or removed: 6,574 files. The load order and the Required Items do not change.

For a later update: never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with the changed files laid over it.

## What is in it

| Files | Why |
|---|---|
| `plugins/SEST.RuntimeFixes.dll`, `SEST.ContactsFix.dll`, `SEST.IdentifyDataPaths.dll` | Runtime 1.17.1 knows Dynamic Campaign Mod 1.0.7 (`a2c4bec8...`). 1.2.5 did not, so every addition to Global Command Operations stood down. Withheld on 1.0.7, which has new start pages: the Blue or Red side choice and the labels on the start chart (`withheld` in `dcm-images.json`). |
| `gco_briefing/banners.bin`, `gco_briefing/GCO-BRIEFING-CREDITS.txt` | The photos and credits that `gco_briefing/manifest.json` lists. 1.2.4 and 1.2.5 went up with the new manifest beside the old photos, and the Runtime then shows no briefing card at all. |
| `_info.ini`, `plugins/README.txt`, `plugins/SEST_RUNTIME_README.txt` | Version texts. |

Also on this branch but not in 1.2.6: Africa and Antarctica, the ship names in the game's spelling and the new land map of Global Command Operations. They wait for the next larger update.

## MNO Loader 1.2.1

`AssemblyAdapters.cs` adapts Dynamic Campaign Mod 1.0.7 to the stable Public Beta with the same audit as 1.0.6. Without it the campaign map shows no task groups, sectors or terrain there. `MNO.Preparer.dll` `bd7b02a829b6c1b4a994d24c58a316412a171d238348a6fd7ac57dbcb9430e2e`; `MNO.Compat.dll` is unchanged (`9420649d...`).

Keel asks to trust a changed preparer. Keel 0.9.1 opens that question about two seconds after loading; when the main menu is not up by then, the question stays on the hidden loading screen while every code mod waits (four of five starts on the test PC). Starting any scenario brings the loading screen back with the question. The player texts say so; the cause is in Keel.

## Files

`update.json` (format 3) names the eight files with their SHA-256 and the bytes they replace, and reads the rest from the 1.2.5 record.

    python3 docs/releases/1.2.6/rebuild.py --check
    python3 docs/releases/1.2.6/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.6/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built.

## Publication

Uploaded through the game's own uploader on the test PC on 25 December 2026: MNO Loader 1.2.1 at 06:19 UTC, MNO 1.2.6 at 06:21 UTC. The publishing copy equalled `rebuild.py --item-list` except for the 53 unit files (46 vessels, six aircraft, one drop tank) that carry the measurements the uploader wrote at earlier uploads. It again could not measure De Zeven Provinciën's hull. `Gallery/horizon-1920.jpg` stays out.

Texts: `STEAM-PAGES.md`. Checked right before the upload: since the capture of 24 December 15:42 UTC only an encyclopedia photo mod (3796706214) and Dynamic Campaign Mod had updated.

## Play test

25 December 2026, the changed files laid over the installed 1.2.5 item, both items as uploaded.

| Check | Stable Public Beta 0.9.3-261216b | Default Public Version 0.9.3-261116 |
|---|---|---|
| Start | MNO Loader trusted, all code mods start. | 108 mods run and 5 report problems, as in earlier passes. MNO Loader adapts nothing. |
| New GCO career, Gulf of Oman | Task groups and sectors on the map, fast-forward, memorandum, contact report. | The same, with storms and terrain. |
| First battle | Loads; the briefing card shows a photo and a chart. Ended at once; the campaign wrote its battle report. | Loads and runs; report "Victory" and a medal. Played before the two briefing files were added, so the card was missing here. |

Not done: the briefing card on the Default Public Version with the new files, a career saved under 1.2.5, and a requested ship joining the player's group.
