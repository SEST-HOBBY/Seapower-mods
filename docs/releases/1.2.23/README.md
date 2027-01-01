# Modern Naval Operations 1.2.23

State on 1 January 2027: **built, not yet published.** The owner, 1 January 02:14 UTC: "Push new hotfix."; 02:16 UTC: "new mods to be included."; 02:40 UTC: "continue updating. push when complete." Nothing of this release has run in the game yet.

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

## To publish

1. Workshop watch on the PC right before the upload.
2. MNO Loader 1.2.7 to item 3857664985, then MNO 1.2.23 to item 3849057685 with `STEAM-CHANGE-NOTE.txt`.
3. Required Items and the collection 3812390790: the thirty new ones in, 3784474738 out.
4. Item description, the pinned topics, the mod list topic and the collection description (`STEAM-PAGES.md`).
