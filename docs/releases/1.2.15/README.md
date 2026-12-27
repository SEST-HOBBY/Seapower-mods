# Modern Naval Operations 1.2.15

An update of Workshop item 3849057685, over the published 1.2.14: 448 files are written, 321 of them new, and 44 are removed; the item then has 7,378 files. MNO Loader stayed 1.2.4 with this update; 1.2.5 followed an hour later (below). One Required Item joins: [CT] UNREP Beta (3864104394; owner, 27 Dec: "It is standard. Should be included as standard."). The item asks for 214 (213 mods and MNO Loader) and the collection holds 215. In the load order it stands above Controls & Settings and the regular [CT] UNREP: on the default version Keel leaves its plugins out and the regular one runs, on the stable Public Beta MNO Loader runs the higher one.

Published on Steam 27 December 2026, 22:07 UTC, through the game's own uploader. The uploader could not measure ger_ffg_f126_ffbnw and rnn_ddg_zeven, because their authors' files name a model part that is not there; both keep their earlier sizes. The publishing copy after the upload has the 7,378 files of the list. 50 unit files differ from the repository's: they carry the sizes the uploader measured, and nothing else. Required Items (214) and the collection (215) were compared with `data/mod-list.tsv` on the public pages afterwards: the same.

**Known fault in this release (point 16).** Thirteen missiles in the required mods have a satellite link of Euromod's own (among them Tomahawk Block IV and V, LRASM C-3, `usn_agm-84n` and the JSM of the F-35C mod) and fly to a fixed point that the player can change. After their seeker has switched on and before it locks, MNO can turn them towards the target's real place. Nothing is written to saves. The sentence about LRASM, Harpoon and Tomahawk in `STEAM-CHANGE-NOTE.txt` was too broad for that reason; it was corrected on Steam on 27 December, 23:18 UTC, and the file here is the corrected text. The code correction (commit 250e5fffa, PR 145) leaves those missiles to Euromod and goes into the next update.

**MNO Loader 1.2.5, 27 December 2026, 23:15 UTC.** Euromod's Anchorchain Expansion Pack was updated at 21:40 UTC, shortly before this release. On the stable Public Beta MNO Loader 1.2.4 no longer adapted four of its parts: Enhanced Decoys, Missile Control and Test Range reported an error at the start, and Multi-Stage Missiles could when chaff is used. 1.2.5 adapts the new files (`STEAM-CHANGE-NOTE-LOADER.txt`, `integration/mno-loader/README.md`). MNO.Preparer.dll is 690a0b1de8c8179dc736d1d5978ce64caedaa4e4482bbe282ad326c5f4f1e9d6, MNO.Compat.dll is unchanged. Keel asks for Trust once, because the file changed. Checked before the upload with one start on 261216b: Keel trusted the pack, 24 author files adapted, the four Euromod parts among them, 112 code mods run and none reported a failed start. Not started again on the default version, where MNO Loader does not touch these files.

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

The from-scratch build in a second checkout, on the state of commit 2ca1d0e67, gave the committed output byte for byte. It was interrupted three times and resumed pack by pack: the first 20 packs come from the first run, the rest from the resumed one.

## Play test

27 December 2026, 215 mods in MNO's recommended order, both game versions, with the files listed here. This was a short start check: the owner does the longer play test after publication.

On the stable Public Beta (261216b), with Keel 0.10.0:

| Checked | Result |
|---|---|
| Start | 112 code mods run, none fails; every new part of 1.2.15 reports itself installed; the regular [CT] UNREP is skipped and [CT] UNREP Beta 0.2.24 runs |
| Main menu | MNO GALLERY is there at once |
| Global Command Operations, first page | Five rows, with Continue, Load ("3 saved games") and Tutorial |
| Tutorial | Its set-up pages and the map with the first of 14 lessons. Two lines of the set-up page are cut at the right edge |
| A GCO career saved before | Opens; the Satellite picture and the F11 window draw |
| Mission editor | The map shows places |

On the default version (261116):

| Checked | Result |
|---|---|
| Start | 108 code mods run; the same five authors' parts fail as with 1.2.14. [CT] UNREP 0.2.20 runs, Keel leaves UNREP Beta's plugins out |
| A GCO career saved before | Opens, with the Satellite picture |

The authors of the Euromod Expansion Pack (3784474738) published an update at 21:40 UTC, shortly before the publication. A third start on the beta with it: 112 code mods run, three of the pack's parts report errors (Enhanced Decoys 0.5.4, Missile Control 0.1.18, Test Range 0.2.4), because MNO Loader 1.2.4 knows only the pack's earlier files and no longer adapts them. Multi-Stage Missiles 1.7.18 runs, with two members missing that chaff uses. The default version is not affected. MNO Loader 1.2.5 answers it (above).

Not played before publication: everything else in the table above, among it a destroyed base, a battle's time passing for the rest of the world, a country that joins, the land-based missiles, the canals in a battle, a storm that crosses, and the lessons after the first.
