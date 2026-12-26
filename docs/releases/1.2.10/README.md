# Modern Naval Operations 1.2.10 and MNO Loader 1.2.3

An update of Workshop item 3849057685, over the published 1.2.9: 406 files are written, 362 of them new, and two are removed; the item then has 6,937 files. It goes with MNO Loader 1.2.3 (item 3857664985), so Keel asks its Trust question once. Nine mods join the Required Items and three leave: 219 mods and MNO Loader, 221 entries in the load order.

Published on Steam on 26 December 2026 through the game's own uploader: MNO Loader 1.2.3 at 14:27 UTC, MNO 1.2.10 at 14:30 UTC. The publishing copy equalled `rebuild.py --item-list` except for the unit files that carry the uploader's own measurements (55 after the upload: the 53 of 1.2.9 and the two Buk-M3 vehicles), and Steam delivered the same files back. Required Items (220) and collection (221) were read back from the public pages and equal the load order.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.9 item with the changed files laid over it and the two "delete" files taken out.

## What is in it

| Part | Source |
|---|---|
| Nine mods: Euromod Turkiye Navy and Singapore Navy, Modern Hellenic Navy and Air Force, US Army Long Range Fires, South Korean Land Unit Pack, F-47, Whales & Dolphins, RS-28 Sarmat. Their ships, aircraft and garrisons in Global Command Operations, base defences for sale, Singapore as the 44th nation | `integration/world-sandbox`, `docs/playtests/eight-mods-20261226.md` |
| S-300PMU2, Modern Radars and BUK-M3 leave the lists: THE REDFOR MOD has their units | `data/mod-catalog.json`, `data/load-order.tokens.txt` |
| Nuclear blasts weaken with distance, one rule for 37 rounds | `integration/nuclear-weapons`, Runtime 1.22.0 `NuclearBlast` (1) |
| GCO: nuclear missiles locked, released when a side is losing badly or is hit first, with costs and an answer | Runtime, `WorldNuclear` (1) |
| 294 painted commander portraits for 43 nations, women's names, officers of a group's own navy | `gco_commanders`, Runtime |
| The two optional land add-ons on Dynamic Campaign Mod 1.0.7 | Runtime `GroundForcesWindows` (1), MNO Loader |
| B-21 with its lights off, as an option | Runtime, `B21LightsOff` (0) |
| Credits, scope and list texts, Gallery lists | `integration/edition/overrides` |

## MNO Loader 1.2.3

[CT] UNREP, [CT] Controls & Settings and six of AlpineStatic's parts run on the stable Public Beta, and the Construction Extension 0.9.2 opens its windows on Dynamic Campaign Mod 1.0.7 on both game versions. Each adapter applies to one exact author file; a new author version loads as published. `MNO.Compat.dll` `8e16fef2ed3161ed2f3d453fd62f58727c4130d267673e5a0f6bbaa219b344fd`, `MNO.Preparer.dll` `084ca9c3c2ccb59a09855f4a175e30c78323cadab07f7cbc70fdf676624ea419`.

## Files

`update.json` (format 4) names the files with their SHA-256, the bytes they replace and the two it removes. `update/` holds the plugin list, worked out on the published one.

    python3 docs/releases/1.2.10/rebuild.py --check
    python3 docs/releases/1.2.10/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.10/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, game Build 261216, the reference set with Dynamic Campaign Mod 1.0.7). The published bytes of earlier updates that this checkout no longer builds are kept in their `update` folders.

## Play test

26 December 2026, 221 mods in the recommended order, both game versions. The three plugins and the two Loader files are the ones listed here; on the default version the Runtime was the build before the last change to the orders menu (`WorldNuclear.cs`).

On the stable Public Beta (261216b):

| Checked | Result |
|---|---|
| Start | 115 code mods run, none fails |
| Battle with the eight unit mods | All units and names right. Typhon fired at a land target 91 nm away; IFPC shot down a JH-7A with three rounds |
| Dark Eagle | Refused every target as built. With a test change it hit a Type 054A at 130 nm and a depot at 91 nm. The final correction (land targets only) has not been run |
| Nuclear blast | DF-41: damage falls with distance. Sarmat hit at 5,274 nm; the after action report names the silo |
| GCO, nuclear | Locked entry under Strike. In a copy of a save with low war will: release, two M51 on an air base, two missiles in answer four hours later, score, neutral goodwill and F11 as written |
| UNREP, MV-75, FQ-44, B-21 lights off | Work |
| GCO: a saved campaign loads, commander faces and nations, both land add-ons | Work |

On the default game version (261116):

| Checked | Result |
|---|---|
| Start | 111 code mods run and 5 fail, the same five as with 1.2.9 |
| Nuclear blast, Sarmat, the eight mods' battle | Work; a mission was played to its end |
| GCO with both land add-ons | 16 campaign hours, Singapore on the list, commanders of the right nations |

Known: the Shipyard's Ground card keeps a plain look with Expanded Ground Forces (buying works); ROKS Lee Sunsin shows Chile's flag in the loss list; Singapore's officers share one portrait.

Not tried: the final Dark Eagle correction, Topol-M and Trident in a battle, a GCO save made after a nuclear release, a week of campaign without a launch, bomber loadouts in the strike window, a release on the default version.
