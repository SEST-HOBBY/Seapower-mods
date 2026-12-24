# Modern Naval Operations 1.2.4

An update over the published 1.2.3 Workshop item 3849057685 and its four small fixes of 23 December 2026: 36 files added, 238 replaced and 6 removed, which makes an item of 6,570 files. **Published on 24 December 2026** in three uploads (1.2.4, hotfix 1, hotfix 2); this folder records the item after hotfix 2. See Publication below.

For a later update: never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.3 item with the update files laid over it and the six `delete` files taken out.

## What is in it

| Part | Source |
|---|---|
| Generated Forces: 22 scenarios and the editor line `DynamicGenerationMnoForce` | `integration/generated-forces`, Runtime feature `GeneratedForces` |
| Sea ice as one level sheet with plates, cracks and snow drift, the sea cut away under it, floe edges sloping into the sea | Runtime, switches `SeaIceLevelSheet`, `SeaIceClipTexels`, `SeaIceClipErode`, `SeaIceSurface`, `SeaIceSmoothField`, `SeaIceFarSmooth`, `SeaIceEdgeSlope`, `SeaIceFacets`, `SeaIceCalm` (off by default) |
| Hold and Tight opening orders that hold until the mission's own events release them, in every campaign mission (158 mission files) | `integration/campaign/build_pack.py`, `tools/check_campaign_coverage.py` |
| Generated Forces leave out alternate-history and never-built units unless a slot asks | `integration/generated-forces`, `force-rules.json` format `mno-force-rules/2` |
| Relief on the mission editor's globe, place names by zoom, cursor readouts apart | Runtime, `EditorPlacesByZoom`, `MapReadoutsApart` |
| Southern Watch 7, Long Way Home, with starting fuel and a tanker to meet; F-15EX fits | `integration/campaign`, `integration/f-15ex-revamp` |
| Required Items 228 to 214, load order of 215 entries | `data/mod-catalog.json`, `integration/edition/overrides/LOAD-ORDER.txt` and `REQUIRED-MODS.txt` |
| Authors' updates to 24 December 2026 (19 mods, Modern US Navy v696 and the Swedish combined pack on the 23rd; on the 24th Modern US Navy again, US Naval Aviation, Euromod Main Pack, Royal Australian Defence Forces 0.8.5 and Spanish Navy (Cold War)) | `mods-source`, every pack rebuilt from scratch |
| Hotfix 1: Modern US Navy's SH-60B under its new name `usn_sh-60b_y2k` in GCO, the encyclopedia and the price lists | `mods-source`, `integration/gallery/profiles.tsv` |
| Hotfix 2: the sector map Dynamic Campaign Mod reads, `dynamic_campaigns/sest-world-regions-2028/sectors.bin`, so a requested ship gets her order to sail | `integration/world-sandbox/sector_map.py` |
| Combat costs after Combat Cost Tracker's 23 December price list | `integration/combat-costs`, `superseded-by-author.json` |
| The US Navy MH-60R built from United States Naval Aviation's file | `integration/allied-fixes/build_patch.py` |

Left out on purpose: the price scale for Global Command Operations (the owner's choice is open; a career still starts with 3,500 points), and the hull size files.

## Files

`update.json` (format 2) lists every file the update adds or replaces with its SHA-256, the files it removes, the 1.2.3 bytes of both, and every path of the 1.2.4 item. `published-1.2.3.sha256` lists the published 1.2.3 item. The game's uploader measured 46 vessel files again when 1.2.3 went up; for the files this update replaces the list carries the bytes read from the installed item on 23 December 2026, for the others the bytes of the 1.2.3 record.

`update/` holds the 20 files the builders do not reproduce, each worked out on the published bytes:

| File | How |
|---|---|
| `CREDITS.txt`, `CROSS-DECK.txt`, `WORLD-CAMPAIGN-READ-ME.txt`, six campaign `REQUIRED-MODS.txt` | Three-way merge of the published file, the build 1.2.3 was made from and this build. |
| Six unit and round files, `legacy_campaigns/sest-world-sandbox/campaign.json` | The same merge: they keep an edit made on the published item and take this build's change. |
| `plugins/README.txt` | The published text with the Runtime version changed. |
| The briefing of Tasman Shield 4 (two copies) | The published text, which names a photo the item holds, with this build's one changed distance. |

Every other file is the builders' output (`integration/dist/SEST_Integration`), a Generated Forces scenario (`integration/generated-forces`) or one of the edition's own texts (`integration/edition/overrides`): the Runtime's readme, `_info.ini`, and `LOAD-ORDER.txt` and `REQUIRED-MODS.txt`, which are the published texts with the list changes applied (14 entries out, the Swedish combined pack in the old Tridon slot).

    python3 docs/releases/1.2.4/rebuild.py --check
    python3 docs/releases/1.2.4/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.4/rebuild.py --item-list FILE

`docs/releases/1.2.3/rebuild.py --check` no longer passes on this checkout, by design: its receipt names the sources 1.2.3 was compiled from.

The three plugins, compiled with .NET SDK 8.0.428 (`build-receipt.json`), the reference set of game Build 261216 and MNO Loader 1.2:

| Plugin | SHA-256 |
|---|---|
| `SEST.RuntimeFixes.dll` | `1604c653d55b44cb5bda1bb543cbf8759c8f6dd50674345a544647fb0d36b17d` |
| `SEST.ContactsFix.dll` | `e297a10f71d227934bf03a1f18d8426d77a205be22311c71bc53e34f8980e617` |
| `SEST.IdentifyDataPaths.dll` | `f7bee6830b2031ae5d8914c23f6f418600210a3028358369604cb7ba6ade760a` |

## Publication

Uploaded through the game's own uploader on the test PC, 24 December 2026 (UTC), each time from a copy of the installed item with the update files laid over it:

| Upload | Time | What |
|---|---|---|
| 1.2.4 | 06:56 | The update as first built: 270 files changed, 4 removed. Plugins `730e019d…`, `53e69ca4…`, `032867eb…`. |
| Hotfix 1 | 07:39 | 16 files after Modern US Navy renamed `usn_sh-60b_late` to `usn_sh-60b_y2k` at 04:47 that day, which stopped Global Command Operations from loading (reports by Spectre and brm). Two files leave: `aircraft_overwrite/usn_es-3a_SEST_aar.ini`, `ui/profiles/usn_sh-60b_late.png`. The plugins change because the generated shipyard table gained one hull. |
| Hotfix 2 | 08:04 | One file, `sectors.bin`: a ship requested in a GCO Career was commissioned but stayed in harbour (report by Spectre). |

Steam shows 16 change notes and 872.934 MB. Steam delivered hotfix 2 back to the test PC at 08:11: 6,570 files, `sectors.bin` and the plugins with the hashes of `update.json`.

With it, on Steam: Required Items 228 to 214, collection 3812390790 229 to 215, the pinned topics "Paste-in load order for MNO 1.2.4" (its 215 lines read back from the public page equal `LOAD-ORDER.txt`), "Known issues in 1.2.4" and "READ FIRST", the item description and the collection description (`STEAM-PAGES.md`), and a reply to both players in Bug reports.

Checked before the uploads, stable Public Beta 0.9.3-261216b: every unit id of the GCO `campaign.json` (1,838) has a unit file among the installed mods; GCO opens to the Task Force Builder with no missing-unit message; with `sectors.bin` a new Career gets its opening order from a sector commander, the command list shows fleets and sectors, and a requested Pegasus-class boat is commissioned at Subic Bay and shown as following the player's task group. Not checked: the boat joining on arrival, a career saved before hotfix 2, either hotfix on the Default Public Version.

Known and left for a later update: `DCM-ADDONS.txt` and `DCM-LAND-PROFILES.ini` in the item still describe the 1.2.2 order; a renamed or removed unit of another mod still stops GCO until MNO is rebuilt.

## Play test

24 December 2026, 04:10 to 04:55 UTC, the 1.2.4 files as first uploaded: on the stable Public Beta a clean start, both sea ice test missions in the 3D view, a Generated Forces scenario, Northern Watch 1 for 30 game minutes with no side firing; on the Default Public Version a start, a Generated Forces scenario and Northern Watch 1 for 12 game minutes. The notes below are older and from earlier builds.

**24 December 2026: the files of this folder as they stand (the natural sea ice look with sloping floe edges, the Hold and Tight orders, the Generated Forces rule for alternate-history units) have not been run in the game as one build.** Seen on the test PC that day with earlier builds: the checkerboard on heavy pack is gone and the plates-and-cracks surface shows in heavy pack and in drift ice; the pack fill on the tactical map is still missing over the deep basin north of Svalbard, as in 1.2.3. The results below are from the earlier builds named with them.

On the test PC, stable Public Beta 0.9.3-261216b with R.A.T.S. Keel 0.9.1, 23 December 2026, with an earlier build of these files (the plugins compiled with SDK 8.0.134, the cost lists and the MH-60R as in 1.2.3, no Generated Forces scenarios in the item):

| Check | Result |
|---|---|
| Start | Clean. The log shows Runtime 1.16.0 with every feature of the table above installed. The only errors are the known ones of other mods. |
| Mission editor | The globe shows relief; place names thin out with zoom. A handful still touch at the widest view. |
| Long Way Home, 13 minutes | The new brief and chart show. The package calls "Joker fuel, diverting to Texaco 41" in the first minute, TEXACO holds its orbit at 18,000 ft and 370 kt, an aircraft waits in line to refuel. Two MiG-31BM are shot down by minute 13 with no loss. The game draws the recovery circle red, in its one colour for trigger areas, so the brief now says "the circle labelled RECOVERY LINE". Not played to the end. |
| Cursor readouts | Topographic Map's box shows only with its Topography map layer on. MNO's readout was not seen beside it yet. |

Still not done: the new units on the GCO purchase screen, an F-15EX flight, Long Way Home to its end, storm and mission weather text at the cursor.
