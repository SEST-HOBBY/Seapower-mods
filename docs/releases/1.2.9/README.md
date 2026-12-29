# Modern Naval Operations 1.2.9

An update of Workshop item 3849057685, over the published 1.2.8. Eighteen files of the item are written, none of them new, and none is removed: 6,577 files. MNO Loader stays at 1.2.2, so Keel asks no Trust question. The load order and the Required Items do not change.

Published on Steam on 26 December 2026 at 07:23 UTC through the game's own uploader. The publishing copy equalled `rebuild.py --item-list` except for the 53 unit files that carry the uploader's own measurements, and Steam delivered the same files back. The play test is under "Play test" below; its steps are `docs/playtests/gco-player-sides-20261226.md`, `gco-score-neutrals-20261226.md` and `gco-land-war-20261226.md`.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.8 item with the changed files laid over it.

## What is in it

| Part | Source |
|---|---|
| Land war of Global Command Operations: four fronts from the first day (Korea, High North, Karelia, Baltic), 158 divisions of 17 armies, and more fronts when troops land in Taiwan, Hokkaido or the Nansei Islands. It takes the sides of the line-up | `integration/land-warfare/theatres.json`, the campaign's `land_*.bin`, Runtime 1.20.0 `WorldLand` (1) |
| Building sites and musters for the two optional land add-ons | Runtime, `WorldSites` (1) |
| "Choose nations": 43 nations on Blue, Red or neutral, with their own navies | Runtime, `WorldNationSides` (1) |
| Campaign score on F11, the opinion of neutral countries, supply ships taken over or abandoned | Runtime, `WorldScore` (1) |
| Friendly forces outside the player's command take orders in GCO battles | Runtime, `WorldBattleCommand` (1) |
| Battles with many units: the reach of a missile is worked out once and used again for a moment. Public Beta only | Runtime, `RangeMemo` (1) |
| Bosporus and Dardanelles open, ships follow the channel, Black Sea and Caspian names | `TurkishStraits` (1), `SeaLaneMemo` (1), `sectors.bin` |
| F11 and the whole UI Follow-up plugin on the default game version, where a missing file hash had kept them off | `NativeCombatSurface.cs`, `ContactsFix.cs` |
| Start map no longer sticks after a quick drag; F11 before the first battle of a session | Runtime |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace.

    python3 docs/releases/1.2.9/rebuild.py --check
    python3 docs/releases/1.2.9/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.9/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, game Build 261216, the reference set with Dynamic Campaign Mod 1.0.7). The published bytes of 1.2.8 that this checkout no longer builds are kept in the `update` folders of 1.2.5, 1.2.7 and 1.2.8.

## Play test

26 December 2026, 215 mods in the recommended order, both game versions.

On the stable Public Beta (261216b):

| Checked | Result |
|---|---|
| Start | 103 code mods run and 1 fails (UNREP), as with 1.2.8 |
| New Theatre Commander campaign, Blue | 158 divisions on four fronts, 235 cells in contact; six campaign hours in 3.6 s of fast-forward |
| "Choose nations", Poland neutral and Norway Red | The land takes the new sides: no Baltic front, new ones in Norway and Sweden |
| Campaigns saved with 1.2.8 | Load and run on. Four fronts, 6 divisions at first, 18 after half an hour as reinforcements arrive |
| Score, saving and loading, side choice | Work |
| Battle with 43 to 130 contacts | 16-20 frames a second before, 26-29 now; freezes of 0.2-0.3 s remain |
| Two supply ships taken over at the end of a battle | +80 score, with the message (the save was edited so that they lay 1.7 nm from a friendly warship) |
| Both land add-ons on (Expanded Ground Forces 2.7.1, Construction Extension) | 105 run, 1 fails. Sites, musters and divisions are there; Red took Kirkenes on the first day; 8 campaign hours took 11 to 13 s. The Construction Extension cannot place its start options or open its Builder page, and the campaign's left strip shows a magenta square: both are built for an earlier Dynamic Campaign Mod |

On the default game version (261116):

| Checked | Result |
|---|---|
| Start | 105 code mods run and 5 fail, the same five as with 1.2.8 |
| Score, side choice, friendly command, straits, takeover, a whole battle, F11 with Details | Work; 24-28 frames a second with F11 open |
| New Theatre Commander campaign, Red | 158 divisions on four fronts; 24 campaign hours run. High North, Karelia, Korea and Baltic all fight, Red took Kirkenes, no front collapsed. 8 campaign hours take 5 s of fast-forward; the very first step takes 17 s, once. No new errors in the log |

The two land add-ons stay optional: they pass only in part on Dynamic Campaign Mod 1.0.7.

Not tried: a crippled supply ship counted as abandoned, a neutral ship sunk, friendly aircraft landing at another command's base, friendly forces going back to their own commanders after a battle, a battle inside the straits, the S-400's launch timing with `RangeMemo`, a division bought or a work built with the add-ons, the add-ons on the default version.
