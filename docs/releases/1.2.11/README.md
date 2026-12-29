# Modern Naval Operations 1.2.11 and MNO Loader 1.2.4

An update of Workshop item 3849057685, over the published 1.2.10: 40 files are written, five of them new, and 25 are removed; the item then has 6,917 files. It goes with MNO Loader 1.2.4 (item 3857664985), so Keel asks its Trust question once. DCM: Expanded Ground Forces (3847479552) and the DCM Construction Extension (3849094699) join the Required Items: 221 mods and MNO Loader, 223 entries in the load order.

Published on Steam on 26 December 2026 through the game's own uploader: MNO Loader 1.2.4 at 22:28 UTC, MNO 1.2.11 at 22:31 UTC. The publishing copy equalled `rebuild.py --item-list` except for the unit files that carry the uploader's own measurements (45 after the upload), and Steam delivered the same files back. Required Items (222) and the collection (223) were read back from the public pages and equal the load order. The uploader said it could not measure `ger_ffg_f126_ffbnw.ini`: its author's file names a model folder that the author has since changed.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.10 item with the changed files laid over it and the "delete" files taken out.

## What is in it

| Part | Source |
|---|---|
| Both land add-ons as Required Items; the separate add-on lists and test profiles leave the item | `integration/land-warfare/REQUIRED-ITEMS.md` |
| Shipyard: the Ground card shows front and nation, names of 2028 | Runtime 1.22.1, `GroundCard.cs`, `GroundNames.cs`, `WorldSites.cs` |
| F11 costs with the cost tracker inside the Euromod Anchorchain Expansion Pack (0.8.2) and the separate item (0.8.1), one window for both | Runtime, `F11CombatCosts` |
| German F127 rebuilt by its author: reload rules on the right systems. MEKO A-400 AMD, F-16D Block 52+ Advanced and HYDEF: prices, and the two units in the GCO lists | `integration/unit-rules`, `integration/world-sandbox` |
| Twenty old whole hull copies leave `vessels/`, so the authors' present ships load | `delete` in `update.json` |
| Credits, scope, list texts, Gallery lists | `integration/edition/overrides` |

## MNO Loader 1.2.4

Enhanced Decoy, Missile Control, Multi-Stage Missiles and Test Range of the Anchorchain pack of 26 December run on the stable Public Beta: 53 claims. `MNO.Compat.dll` `8e16fef2ed3161ed2f3d453fd62f58727c4130d267673e5a0f6bbaa219b344fd` (unchanged since 1.2.3), `MNO.Preparer.dll` `64c2ff219e6e84f1124d81c479befad97151e82e96d80b8ed9a5964ec0939b0b`.

## The old hull copies

Since 1.2.3 the item carries whole ship files whose only change was the uploader's own `[Measured]` block. They were copies of the authors' files of that day, so an author's later change stayed hidden. The rebuilt F127 did not appear in a battle for that reason. Twenty copies differed from the authors' present files in more than the measurements and are gone. 119 copies that still equal their author's file, apart from the measurements, remain.

At each release, compare those copies with the installed author files (leaving out `[Measured]` and `ReloadableWithoutMagazine`) and take out every one that differs.

## Files

`update.json` (format 4) names the files with their SHA-256, the bytes they replace and the 25 it removes. `update/` holds the plugin list, worked out on the published one.

    python3 docs/releases/1.2.11/rebuild.py --check
    python3 docs/releases/1.2.11/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.11/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, MNO Loader with SDK 8.0.134).

## Play test

27 December 2026 (owner's time), 223 mods in the recommended order, both game versions, with the files listed here.

On the stable Public Beta (261216b):

| Checked | Result |
|---|---|
| Start | 116 code mods run, none fails. The four Anchorchain parts are among them |
| First start after Trust | MNO Loader ran out of time (200 s) and 28 mods ran without their adapters; the main menu said so. The second start took 36 s and was complete |
| Battle | MEKO A-400 fights; F11 counts weapons, losses and stores of both sides in one window |
| Corrected ships | All ten appear and fight in one battle: both F127, MEKO A-400, F124, F125 MLU, F123, Bonifaz, Galicia, Wasp and the 2027 Ticonderoga |
| GCO, new campaign as Theatre Commander with both land add-ons | Ground card with attack, defence, front list and landing base; a division ordered to the Baltic; the campaign ran on with battles, offers and intel |

On the default game version (261116):

| Checked | Result |
|---|---|
| Start | 112 code mods run and 5 fail, the same five as with 1.2.9 and 1.2.10 |
| Battle with ten corrected ships | Both F127, MEKO A-400, F124, F125 MLU, F123, Bonifaz, Galicia, Wasp and the 2027 Ticonderoga appear and fight; F11 works |
| GCO with both land add-ons | Ground card, an order and fast forward work |

Known: the modern Russian airbase lists the Il-20M and A-40, but no mod in the collection contains these two aircraft, so the game leaves them out. ROKS Lee Sunsin shows Chile's flag in the loss list. Singapore's officers share one portrait.
