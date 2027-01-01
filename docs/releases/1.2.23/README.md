# Modern Naval Operations 1.2.23

State on 1 January 2027: **published.** MNO Loader 1.2.7 went to item 3857664985 at about 03:52 UTC and MNO 1.2.23 to item 3849057685 at about 03:55 UTC, through the game's own uploader on the owner's PC; the page texts followed by 04:12 UTC. The owner, 1 January 02:14 UTC: "Push new hotfix."; 02:16 UTC: "new mods to be included."; 02:40 UTC: "continue updating. push when complete."; card of 03:24 UTC: "Upload without the test start"; 03:38 UTC: "seapower was closed. I want everything in line and pushed." Nothing of this release had run in the game when it went up.

An update of Workshop item 3849057685, over the published 1.2.22 hotfix 1. The counts are in `update.json` and `tools/tests/test_workshop_1223.py`. The three SEST plugins are built anew (Runtime 1.34.0) and SEST Menu Background goes to 1.4.0. Thirty Required Items join and one leaves (247 mods, and MNO Loader), and the load order has 249 entries.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.22 hotfix 1 item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| Aster Merchant Shipping (3867242907): 27 merchant ships, prices, GCO convoys and traffic | PR 188 |
| 29 more mods: the Royal, French, Italian and Turkish navies, US landing ships, South Africa, Angola, the Gulf states, Iran, North Korea, Mi-28, Boat Deck, gas-powered, refrigerated and fishing ships. Prices, years, reload files; South Africa's own forces in GCO | PR 192 |
| Euromod - Anchorchain Expansion Pack (3784474738) leaves: gone from the Workshop since 29 December 2026 and not on the owner's PC | `data/workshop-retired.json` |
| GBU-31 and GBU-32 release at every height | PR 189 |
| MALD-N decoy: one-way range of 500 nmi | PR 193 |
| Taiwan's Kang Ding class on Republic of China Armed Forces' model | PR 194 |
| Strike planner: what is wrong, with whom, what would mend it; a missile pallet timed by its missiles | PR 191 |
| Missile pallets let out their own missiles in a battle and share their targets. Without the Anchorchain pack nothing released them, in every release since 29 December | PR 191 |
| A citation opened from the Service Record comes up in front of it | PR 197 |
| MNO Gallery's browser started outside the game's process tree. `Environment` was ambiguous with the game's own class and did not compile in the release build; written out as `System.Environment` | PR 195 |
| Menu Background 1.4.0: starts before the first loading screen, with a Trust notice | PR 180 |
| MNO's whole copies of other authors' unit files give way to the author's newer file (189 copies) | PR 185, second part |
| Sea Lynx year rows moved to the reworked mod's names | `integration/world-sandbox/service-dates.tsv` |

Not in it: GCO strikes flying through battles (PR 196), San Giorgio and Grado (3867188592, its item holds no ships yet).

MNO Loader 1.2.7 with the fix for four plugins of the PLA aircraft expansion pack on the public beta (PR 187) goes up with it, on the owner's choice of 1 January 02:52 UTC ("Yes, both"). Its change note is `STEAM-CHANGE-NOTE-LOADER.txt`, its receipt `loader-build-receipt.json`.

## Hotfix 1

State on 1 January 2027: **published** through the game's uploader on the owner's card of 05:21 UTC ("Yes, the game is closed now"): MNO Loader 1.2.8 at 05:31 UTC, MNO at 05:32 UTC (7,553 files; the upload copy matched the item list except for the 53 files with the game's own measurements and `gco_briefing/manifest.json`, as in 1.2.23). READ FIRST, Known issues, the MNO Loader description and the collection text followed; `STEAM-PAGES.md` holds them as posted. Both change notes and the Known issues topic were read back from the public pages. Not yet run in the game. Two messages at the start of 1.2.23 on the owner's PC (beta 0.9.3-261216b, 1 January 04:20 UTC):

- "Malformed view arcs 360.0 in file virtual_sensors.ini in system Litening". SAAF Gripen (3838821266) defines the sensor `Litening` as a laser designator, six other Required Items as a camera. The game merges the records key by key: the camera stays and the designator's `ViewArcs=360.0` is left in it. The cameras work as before (the game falls back to its all-round default); the Gripen's designator is not found and falls back to 10 nm by day. MNO gives the camera view arcs it can read and the Gripen's designator a name of its own with its author's values, and a display name for it (`build_litening` in `integration/collection-fixes/build_patch.py`).
- `HarmonyException ... WeaponSystemLauncher::OnUpdate` named for ScxSystems.dll. The cause is the Ghost Shark editor's transpiler, which fails on the game's current method and then takes every later mod on that method down with it. On the beta MNO Loader repairs it, but not in the session in which the player presses Trust and only reloads through the Mods menu: after a full restart SCX, Ghost Shark and Dynamic Campaign Mod all ran (Keel report of 04:34 UTC). On the default 0.9.3-261116 MNO Loader 1.2.7 did not repair it at all, so there it fails at every start. MNO Loader 1.2.8 repairs it on both (`loader-1.2.8-build-receipt.json`).

Four files over the published 1.2.23: `systems/sensors.ini`, `Gallery/specs.js` (the sheet's sensor list), and the new `aircraft_overwrite/saaf_gripen_c_litening_SEST.ini` and `language_en/systemgroups.ini`; the item goes from 7,551 to 7,553 files. `update.json` holds them; the published bytes before this hotfix are in commit cc97bc11f.

Checked outside the game: all packs rebuilt; MNO Loader's preparer and Keel review tests; the repaired transpiler against the game files of both builds (17 of 17 each; the published one fails on both). Not run in the game. Texts: `STEAM-CHANGE-NOTE-HOTFIX-1.txt`, `STEAM-CHANGE-NOTE-LOADER-1.2.8.txt`, `STEAM-PAGES-HOTFIX-1.md`.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins (.NET SDK 8.0.428; the same tools rebuilt 1.2.22's published plugins and MNO Loader 1.2.6 byte for byte before this build).

    python3 docs/releases/1.2.23/rebuild.py --check
    python3 docs/releases/1.2.23/rebuild.py --item-list FILE

## Checks

Outside the game:

- `tools/build_all.py`: all 30 packs, twice; the second time without 3784474738.
- Review tests on the shipped plugins (Dynamic Campaign Mod 1.0.7, Pop-Out Windows, both UNREP plugins): 106 groups passed, 0 failed.
- `tools/tests`, file by file: all 118 files pass except `test_battle_briefings` (the builder's picture libraries differ in the cloud) and `test_update_release_records`' strict check (five old advisories); both fail the same way on 1.2.22. After the last changes the affected files were run again and pass.
- MNO Loader 1.2.7: 2,161 preparer checks and 104 Keel review checks passed in PR 187's own run, on the same binaries.
- Workshop watch on the owner's PC, 1 January about 03:15 UTC: every unit MNO names is still defined; 26 Required Items differ from their captured text files (2 rounds moved from 3820759806 to 3567228449, as before 1.2.22). Modern US Navy's update of 1 January (three amphibious ships and two helicopters new, nothing removed) was compared with the capture; the others were not read line by line.

Not seen in the game before packaging: everything above.

## As published

1. The upload copy was checked by SHA-256 before the upload: 160 files of this update, 7,551 in all.
2. The game's uploader added the thirty new Required Items from its "Required Workshop IDs" field (Player.log names each). The entry of 3784474738, which Steam showed only to the owner as "This item cannot be found", was taken out by hand.
3. Collection 3812390790: the thirty added, 3784474738 taken out, 249 items.
4. Posted: both item descriptions, the collection text, "Known issues in 1.2.23", "READ FIRST (1.2.23)", the mod list topic and "Load order: use "MNO recommended order"". The last one still held a list of 215 mods from 1.2.7 to paste; it now sends players to the LOAD-ORDER.txt of their own version (`STEAM-PAGES.md`).

## Known after the upload

- `animations/eu_nulka_hatches.ini` came only with 3784474738. MNO's `ran_ddg_hobart`, `ran_ffh_anzac` and `ran_lhd_canberra` still name it, as do many of Modern US Navy's Burkes. So it has been since 29 December 2026; what the game does without the file has not been looked at.
