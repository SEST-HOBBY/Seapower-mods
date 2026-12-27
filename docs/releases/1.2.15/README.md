# Modern Naval Operations 1.2.15

An update of Workshop item 3849057685, over the published 1.2.14: 448 files are written, 321 of them new, and 44 are removed; the item then has 7,378 files. MNO Loader stays 1.2.4, so Keel asks no question. One Required Item joins: [CT] UNREP Beta (3864104394; owner, 27 Dec: "It is standard. Should be included as standard."). The item asks for 214 (213 mods and MNO Loader) and the collection holds 215. In the load order it stands above Controls & Settings and the regular [CT] UNREP: on the default version Keel leaves its plugins out and the regular one runs, on the stable Public Beta MNO Loader runs the higher one.

@PUBLISHED@

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.14 item with the changed files laid over it.

## What is in it

The owner's list of 27 December 2026, 15:13 UTC, 18 points:

| Point | Source |
|---|---|
| 1 Destroyed bases are told in every campaign, single mission and GCO battle | PR 138, `BaseAlerts.cs`, `BaseAlertRules.cs` |
| 2 The world moves on while you fight | PR 136, `WorldMovesOn.cs` |
| 3 Neutral countries can join the war | PR 142, `WorldNeutrals.cs`, `WorldSidesJoin.cs` |
| 4 Land-based nuclear missiles in GCO | PR 141, `LandMissiles.cs`, `LandMissilesRules.cs` |
| 5 Partner loadouts left out before, Algeria's Su-30MKA and Su-57E | PR 146, `integration/world-sandbox/own_*.py`, `integration/modern-aircraft/review_*.py` |
| 6 Hidden aircraft leave the editor's hangar list | PR 140, `EditorHangarList.cs` |
| 7 A tutorial for GCO | PR 148, `WorldTutorial.cs`, `integration/world-sandbox/sest-tutorial.json` |
| 8 Fairer ship prices | PR 143, `WorldHullPrices.cs`, `integration/world-sandbox/hull_prices.py` |
| 9 Patrol aircraft for the Bandar Abbas start | PR 139, `integration/world-sandbox/own_aircraft.py` |
| 10 Turns through canals set in battles; canals, bases and places on every map | PR 144, `CanalWaypoints*.cs`, `WorldPlaces*.cs`, `integration/editor-places` |
| 11 [CT] UNREP Beta is standard | `integration/edition/overrides/LOAD-ORDER.txt`, `data/mod-list.tsv` |
| 12 Decoys do no damage in settled battles | PR 136, `DecoyRounds.cs` |
| 13 A strike's message opens its report | PR 138, `BaseDamage.cs` |
| 14 Gallery button on the first main menu; Continue and Load for every choice of nations | PR 137, `GalleryLink.cs`, `WorldSavedGames.cs` |
| 15 World weather map | PR 149, `WorldWeatherMap.cs`, `WeatherPictureRules.cs`, `EditorSatellite.cs` |
| 16 Modern missiles follow what their side sees | PR 145, `MissileNetwork*.cs` |
| 17 Storms that cross a mission | PR 149, `MissionStormRules.cs` |
| 18 Figures and photos of Russian, Chinese and Iranian units | PR 147, `integration/stat-fixes/extra-fixes.tsv`, `integration/gallery/commons` |

The Runtime is 1.27.0. No author's file, model or texture is copied: the new aircraft and rounds are aliases of the authors' own units. The 36 new photos are Wikimedia Commons pictures with their credits in `Gallery/PHOTO_CREDITS.txt`. The 44 files that leave are 39 briefing pictures whose place a new photo takes, and five value patches for older Soviet missiles, which use the game's own current files again.

A check new in this release found 39 briefing pictures that eighteen missions name and that never went up: photos of the Liaoning, the Il-78, the Song, a Vishnya and others, all reviewed Wikimedia Commons pictures. They are in this update, so those places in the briefings are filled.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the plugin list and the campaign read-me, worked out on the published ones.

    python3 docs/releases/1.2.15/rebuild.py --check
    python3 docs/releases/1.2.15/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.15/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, MNO Loader 1.2.4).

@SCRATCH@

## Play test

@PLAYTEST@
