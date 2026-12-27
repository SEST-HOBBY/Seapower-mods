# Modern Naval Operations 1.2.12

An update of Workshop item 3849057685, over the published 1.2.11: 65 files are written, fourteen of them new, and none is removed; the item then has 6,931 files. MNO Loader stays 1.2.4, so Keel asks no question. The Required Items (222), the collection (223) and the load order stay as they are; the profile in LOAD-ORDER.txt keeps the name "MNO 1.2.11".

Published on Steam 27 December 2026, 02:32 UTC, through the game's own uploader. The uploader could not measure ger_ffg_f126_ffbnw and rnn_ddg_zeven, because their authors' files name a model part that is not there; both keep their earlier sizes.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.11 item with the changed files laid over it.

## What is in it

| Part | Source |
|---|---|
| Mission editor: sea ice of the mission's date and the weather on the map, and a panel that adds and changes weather zones (stable Public Beta) | Runtime 1.23.0, `EditorWeatherMap.cs`, `EditorMapRules.cs`; guide `docs/mno/WEATHER-IN-THE-EDITOR.md` |
| Pop-Out Windows 2.1.1 and Topographic Map 1.8.2 recognised: MNO's pop-outs and map style work again | `data/author-images.json` |
| GCO: 308 painted commanders, seven for each of 44 navies; Singapore is new and 28 others are redone | `integration/world-sandbox/gco_commanders` |
| Cold War Spanish Navy of 26 December: HA-200, HA-220 and their machine-gun round have prices, and the two aircraft are for sale in GCO | `integration/combat-costs/mappings.json` |
| Authors' texts taken in: Cold War Spanish Navy, Modern Hellenic Navy, Topographic Map, Pop-Out Windows | `mods-source` |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds two texts worked out on the published ones.

    python3 docs/releases/1.2.12/rebuild.py --check
    python3 docs/releases/1.2.12/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.12/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, MNO Loader 1.2.4). The same tool chain rebuilt 1.2.11's three plugins byte for byte first.

## Checks

The review suite against the authors' plugins of 27 December: 62 passed, 0 failed. The remaining old hull copies were compared with the installed authors' files: none is out of date.

## Play test

27 December 2026, 223 mods in the recommended order, both game versions, with the files listed here.

On the stable Public Beta (261216b):

| Checked | Result |
|---|---|
| Start | 116 code mods run, none fails |
| Mission editor, sea ice | 27 December and 27 March show different ice, the edge and the heavy pack follow the date, and it turns with the globe. The first build left white streaks and coarse coasts; the fill is now drawn as outlines on a half-degree grid, and both are gone |
| Mission editor, weather | World weather from far out, the day's showers close in; "+ 1 h" and "Another example" work; rain and storm zones placed by click, then kind, size, course, speed and the mission weather switch changed from the panel |
| Playing that mission | The storm zone stands where it was drawn, the editor comes back with one panel and the same zone |
| Pop-outs | F11, Strike F8 and Contacts float on the second monitor |
| GCO, new Career | Singapore's seven officers in the picker; the campaign starts and runs, F11 opens |

On the default version (261116):

| Checked | Result |
|---|---|
| Start | 112 code mods run; the same five authors' parts fail as with 1.2.11 (four of JMSDF Fleet, MV-22 Deck Operations) |
| Northern Watch 02 | Starts and runs; F11 shows the costs with its pop-out button; the pop-out bridges attach |
| Mission editor | Opens and closes; the map stays the game's own, with one line in the log that says so |
| GCO, new Career | The start pages and the officer picker work, with SEST's 308 portraits in the log |

Known: Escape and right click do not cancel placing a zone, as with the game's own map symbols: click once and delete it. ROKS Lee Sunsin shows Chile's flag in the loss list.
