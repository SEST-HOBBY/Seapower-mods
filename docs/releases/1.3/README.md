# Modern Naval Operations 1.3

An update over the published 1.2.3 Workshop item 3849057685 and its four small fixes of 23 December 2026: 34 files added, 78 replaced and 4 removed, which makes an item of 6,570 files. **It is a candidate. It has not been published**, and the play test below is not complete.

For a later update: never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.3 item with the update files laid over it and the four `delete` files taken out.

## What is in it

| Part | Source |
|---|---|
| Generated Forces: 22 scenarios and the editor line `DynamicGenerationMnoForce` | `integration/generated-forces`, Runtime feature `GeneratedForces` |
| Sea ice as one level sheet with the sea cut away and calm beside it | Runtime, switches `SeaIceLevelSheet`, `SeaIceClipTexels`, `SeaIceClipErode`, `SeaIceCalm` |
| Relief on the mission editor's globe, place names by zoom, cursor readouts apart | Runtime, `EditorPlacesByZoom`, `MapReadoutsApart` |
| Southern Watch 7, Long Way Home, with starting fuel and a tanker to meet; F-15EX fits | `integration/campaign`, `integration/f-15ex-revamp` |
| Required Items 228 to 214, load order of 215 entries | `data/mod-catalog.json`, `integration/edition/overrides/LOAD-ORDER.txt` and `REQUIRED-MODS.txt` |
| Authors' updates to 23 December 2026 (19 mods, then Modern US Navy v696 and the Swedish combined pack) | `mods-source`, every pack rebuilt from scratch |
| Combat costs after Combat Cost Tracker's 23 December price list | `integration/combat-costs`, `superseded-by-author.json` |
| The US Navy MH-60R built from United States Naval Aviation's file | `integration/allied-fixes/build_patch.py` |

Left out on purpose: the price scale for Global Command Operations (the owner's choice is open; a career still starts with 3,500 points), the hull size files and the hold-fire change in the mission builder.

## Files

`update.json` (format 2) lists every file the update adds or replaces with its SHA-256, the files it removes, the 1.2.3 bytes of both, and every path of the 1.3 item. `published-1.2.3.sha256` lists the published 1.2.3 item. The game's uploader measured 46 vessel files again when 1.2.3 went up; for the files this update replaces the list carries the bytes read from the installed item on 23 December 2026, for the others the bytes of the 1.2.3 record.

`update/` holds the 18 files the builders do not reproduce, each worked out on the published bytes:

| File | How |
|---|---|
| `CREDITS.txt`, `CROSS-DECK.txt`, `WORLD-CAMPAIGN-READ-ME.txt`, six campaign `REQUIRED-MODS.txt` | Three-way merge of the published file, the build 1.2.3 was made from and this build. |
| Six unit and round files, `legacy_campaigns/sest-world-sandbox/campaign.json` | The same merge: they keep an edit made on the published item and take this build's change. |
| `plugins/README.txt` | The published text with the Runtime version changed. |

Every other file is the builders' output (`integration/dist/SEST_Integration`), a Generated Forces scenario (`integration/generated-forces`) or one of the edition's own texts (`integration/edition/overrides`): the Runtime's readme, `_info.ini`, and `LOAD-ORDER.txt` and `REQUIRED-MODS.txt`, which are the published texts with the list changes applied (14 entries out, the Swedish combined pack in the old Tridon slot).

    python3 docs/releases/1.3/rebuild.py --check
    python3 docs/releases/1.3/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.3/rebuild.py --item-list FILE

`docs/releases/1.2.3/rebuild.py --check` no longer passes on this checkout, by design: its receipt names the sources 1.2.3 was compiled from.

The three plugins, compiled with .NET SDK 8.0.428 (`build-receipt.json`), the reference set of game Build 261216 and MNO Loader 1.2:

| Plugin | SHA-256 |
|---|---|
| `SEST.RuntimeFixes.dll` | `34e5b88bcb16b466725099065495bf1821d6e8fe956d58ac65032d19e5944d1e` |
| `SEST.ContactsFix.dll` | `fd61d22ca302514b506b89fa8695585f29f910aeaec3fc7daab1b003879a0ee6` |
| `SEST.IdentifyDataPaths.dll` | `f374959632e34a63980572e59adc4e00df58a61d975540fb6a25a581f15afd8c` |

## Play test

On the test PC, stable Public Beta 0.9.3-261216b with R.A.T.S. Keel 0.9.1, 23 December 2026, with an earlier build of these files (the plugins compiled with SDK 8.0.134, the cost lists and the MH-60R as in 1.2.3, no Generated Forces scenarios in the item):

| Check | Result |
|---|---|
| Start | Clean. The log shows Runtime 1.16.0 with every feature of the table above installed. The only errors are the known ones of other mods. |
| Mission editor | The globe shows relief; place names thin out with zoom. A handful still touch at the widest view. |
| Long Way Home, 13 minutes | The new brief and chart show. The package calls "Joker fuel, diverting to Texaco 41" in the first minute, TEXACO holds its orbit at 18,000 ft and 370 kt, an aircraft waits in line to refuel. Two MiG-31BM are shot down by minute 13 with no loss. The game draws the recovery circle red, in its one colour for trigger areas, so the brief now says "the circle labelled RECOVERY LINE". Not played to the end. |
| Cursor readouts | Topographic Map's box shows only with its Topography map layer on. MNO's readout was not seen beside it yet. |

Not done yet: this build's files on the PC, the Default Public Version (0.9.3-261116), sea ice in the 3D view, the cursor readouts side by side, the new units on the GCO purchase screen, a Generated Forces scenario, an F-35C and an F-15EX flight.
