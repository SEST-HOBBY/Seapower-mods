# Modern Naval Operations 1.2.18

An update of Workshop item 3849057685, over the published 1.2.17: 45 files are written, 9 of them new, and 124 are removed; the item then has 7,395 files. The three SEST plugins are built anew (Runtime 1.29.0), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items (214), the collection (215) and the load order stay as they are.

Published on Steam on 30 December 2026, 09:22 UTC, through the game's own uploader, on the owner's word; the page texts followed (`STEAM-PAGES.md`). This folder holds the changed files' list, not the item.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.17 item with these files laid over it and the removed ones taken out.

## What is in it

| What | Source |
|---|---|
| F11 and the debrief price every unit and weapon with neither Combat Cost Tracker nor Euromod's Anchorchain Expansion Pack. 149 table lines are public figures with their article, 411 are MNO's own rough estimates and marked so. A tracker's prices still come first | PR 163, `integration/combat-costs/own_prices.py`, `own-prices.txt` |
| "Resupply at sea" in the right-click menu of a ship that needs fuel or ammunition (owner, 29 December: "It's a bit difficult to just kind of rearm in game with the resupply ships"). MNO gives the order, [CT] UNREP does the rest | PR 165, `integration/beta-feature-parity/runtime/ResupplyMenu.cs`, `docs/playtests/resupply-menu-20261229.md` |
| A ship without a waypoint that has dodged another ship or a torpedo sails straight on. In the game it keeps its rudder over and sails in circles, which also kept every supply ship from a transfer | found in the play test of 30 December, `integration/beta-feature-parity/runtime/SteadyHelm.cs` |
| Large battles run smoother (owner, 30 December: "the battle I'm partaking in lags"). Missiles, bombs and torpedoes still on their launchers are called once in 32 steps instead of every step, and repeated work of five aircraft and carrier mods is left out. `IdleWeapons=0`, `ModRepeats=0` | `integration/beta-feature-parity/runtime/IdleWeapons.cs`, `ModRepeats.cs`, `docs/playtests/idle-weapons-20261230.md`, `mod-repeats-20261230.md` |
| Silos and launchers built with the Construction Extension follow GCO's nuclear lock, costs and answer. On by the coordinator's choice; the owner has not decided on it | PR 164, `integration/beta-feature-parity/runtime/BuilderNuclear.cs`, `docs/playtests/gco-built-silos-20261230.md` |
| Show ranges on a unit with a very long-range weapon no longer nearly freezes the game (owner, 30 December, a Type 094A in GCO on 1.2.17). The dashed ring of 3,900 nm was drawn whole at any zoom, 28 to 42 seconds a frame; rings are now cut to the map's view | 5ed82c05f, `integration/beta-feature-parity/runtime/MapTools.cs`, `StormMapGeometry.cs` |
| Nine mod updates of 29 December, first of all U.S. Navy 2027's rebuilt Super Hornets and Growlers (owner, 29 December: "Review mod updates from Steam."); SR-71, A-12 and Absalon get prices, reloads and places in GCO's buy list; six Spanish size files leave because the author ships sizes | PR 164's branch (84f2f2d7e), `tools/tests/test_us_navy_2027_1229.py` |
| 118 whole ship files of other authors leave the item. MNO had kept them for the hull sizes, which small files hold since 1.2.17 (seen in the game on 29 December) | `integration/replenishment/README.md`, `measured-sizes.json` |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the campaign read-me and the plugin list, worked out on the published ones.

    python3 docs/releases/1.2.18/rebuild.py --check
    python3 docs/releases/1.2.18/rebuild.py --item-list FILE

`build-receipt.json` names the sources and references of the three plugins.

## Checks

Outside the game: the review tests (95 passed, among them the resupply menu against four versions of [CT] UNREP and the silo rules against a stand-in for the Construction Extension; the same test against the add-on itself passed in PR 164; the 95 were run on the sources of these plugins), this release's own test, and the repository checks on the packs. Two of the repository tests fail for reasons that are older than 1.2.18: `test_powershell_scripts` in the build machine's own setup, and the strict release-consistency check, which also fails on `feature/mno-r16`.

Run in the game on 30 December 2026, game beta 261216b, on the owner's order:

- Show ranges on a Type 094A in GCO: the whole ring, also over the pole, no stop at any zoom.
- F11 prices, the Block III F/A-18E fits, MNO's air bases and S-500: as they should be.
- Silos in GCO: locked, released, one strike with three warheads counted once, one answer (`docs/playtests/gco-built-silos-20261230.md`).
- Resupply at sea: the first build never reached a transfer. The game leaves the rudder over on a ship without a waypoint that has dodged another one, and both ships dodge each other for ever. Mended in `SteadyHelm.cs` and `ResupplyMenu.cs`. Then the ships lay alongside, but [CT] UNREP pumps fuel first, for hours at its own rate, before the first round; the order now puts ammunition first, and few rounds ahead of many: the close-in gun's 2,000 rounds, hours of work, had stood ahead of two Harpoons. Run again with that order (`docs/playtests/resupply-menu-20261229.md`).
- A large GCO battle (the owner's save, 2,288 unfired weapons), a fresh game each time, same view: at normal speed 15.2 steps a second without the fix and 16.0 with it; at ten times speed 1.32 and 1.53 mission seconds a second (three windows of 30 seconds each, no overlap).
- With that fix on, two test missions: missiles from ships, aircraft and land sites, a submarine's torpedoes, guided bombs of both sides and a helicopter's torpedo were launched and hit (`docs/playtests/idle-weapons-20261230.md`).

Not run: the default game version 261116.

## Publishing

The publishing copy was byte for byte the item tested in the game: 7,395 files. While uploading, the game measured five Super Hornet and Growler files anew (`usn_ea-18g`, `usn_fa-18e`, `usn_fa-18e_blk3`, `usn_fa-18f`, `usn_fa-18f_blk3`) and wrote its own values into their `[Measured]` sections; nothing else in the copy changed. The uploader could not measure `rnn_ddg_zeven`, as in earlier releases.

Steam held the item back for its automated content check for some minutes and then showed it to everybody again.

Read back from the public pages, signed out, 30 December 2026: the change note, the item's description, Known issues, READ FIRST, the mod list and the collection's description, all equal to `STEAM-CHANGE-NOTE.txt` and `STEAM-PAGES.md`. The Required Items show 213 and the collection 214, each one short of the lists: the Anchorchain Expansion Pack (3784474738), which is still gone from Steam.
