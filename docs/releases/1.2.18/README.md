# Modern Naval Operations 1.2.18

An update of Workshop item 3849057685, over the published 1.2.17: 15 files are written, 3 of them new, and 118 are removed; the item then has 7,395 files. The three SEST plugins are built anew (Runtime 1.29.0), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items (214), the collection (215) and the load order stay as they are.

Candidate of 30 December 2026. NOT published: publishing waits for the owner's word.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.17 item with these files laid over it and the removed ones taken out.

## What is in it

| What | Source |
|---|---|
| F11 and the debrief price every unit and weapon with neither Combat Cost Tracker nor Euromod's Anchorchain Expansion Pack. 149 table lines are public figures with their article, 411 are MNO's own rough estimates and marked so. A tracker's prices still come first | PR 163, `integration/combat-costs/own_prices.py`, `own-prices.txt` |
| "Resupply at sea" in the right-click menu of a ship that needs fuel or ammunition (owner, 29 December: "It's a bit difficult to just kind of rearm in game with the resupply ships"). MNO gives the order, [CT] UNREP does the rest | PR 165, `integration/beta-feature-parity/runtime/ResupplyMenu.cs`, `docs/playtests/resupply-menu-20261229.md` |
| Silos and launchers built with the Construction Extension follow GCO's nuclear lock, costs and answer. On by the coordinator's choice; the owner has not decided on it | PR 164, `integration/beta-feature-parity/runtime/BuilderNuclear.cs`, `docs/playtests/gco-built-silos-20261230.md` |
| 118 whole ship files of other authors leave the item. MNO had kept them for the hull sizes, which small files hold since 1.2.17 (seen in the game on 29 December) | `integration/replenishment/README.md`, `measured-sizes.json` |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the campaign read-me and the plugin list, worked out on the published ones.

    python3 docs/releases/1.2.18/rebuild.py --check
    python3 docs/releases/1.2.18/rebuild.py --item-list FILE

`build-receipt.json` names the sources and references of the three plugins.

## Checks

Outside the game: the review tests (92 passed, among them the resupply menu against four versions of [CT] UNREP and the silo rules against a stand-in for the Construction Extension; the same test against the add-on itself passed in PR 164 and was not repeated for this build), this release's own test, and the repository checks on the packs. Two of the repository tests fail for reasons that are older than 1.2.18: `test_powershell_scripts` in the build machine's own setup, and the strict release-consistency check, which also fails on `feature/mno-r16`.

Not run in the game.

