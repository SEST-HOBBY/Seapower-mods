# Modern Naval Operations 1.2.16

A small update of Workshop item 3849057685, over the published 1.2.15: 20 files are written, 0 of them new, and 0 are removed; the item then has 7,378 files. MNO Loader stays 1.2.5, so Keel asks no question. Required Items (214), the collection (215) and the load order stay as they are.

Published on Steam on 28 December 2026, 02:07 UTC, through the game's own uploader; the page texts followed (`STEAM-PAGES.md`).

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.15 item with the changed files laid over it.

## What is in it

The owner's word of 28 December 2026, 00:52 UTC: "Do all updates and push hot fixes, etc".

| What | Source |
|---|---|
| Missiles on a link of their author's own, such as Euromod's satellite link, are left to it from launch to hit; MNO's network stands down for a session in which another mod guides every missile | PR 145, `MissileNetwork.cs`, `MissileNetworkRules.cs` |
| The first nuclear use, by the admiral who commands the whole theatre (`NuclearFirstUseRank=4`) | PR 141, `NuclearAuthority.cs` |
| Strikes on missile silos and launchers, by both sides (`WorldMissileSiteStrikes=1`) | PR 141, `MissileSiteStrikes.cs` |
| Two lines of the tutorial's first page that were cut off at the edge | `integration/world-sandbox/sest-tutorial.json` |
| The Hellenic Navy's 0.50 inch rounds cost $5, not $4,000: their files give the calibre in hundredths of an inch | `integration/common/cost_completion.py` |
| Fires on six tankers and supply ships (Teide, T2, Kaiser, Pashin, Kazbek, HMAS Supply): the game's T2 tanker has `0,0.0.064` for a fire's place, which is no number, and the other five took it over | `integration/replenishment/build_patch.py`, `integration/ran-fleet/build_fleet.py` |

The Runtime is 1.28.0. No author's file, model or texture is copied anew.

The mods their authors updated on 27 December (Modern US Navy, Russian Submarines, German Navy, Spanish Navy 3.87, REDFOR, Republic of Korea, MQ-25A, Modern Hellenic Air Force, the Euromod Expansion Pack and others) were compared with the files MNO builds on. No unit file MNO names was removed or renamed, and MNO's patches still find their sections. New units in Modern Hellenic Air Force and REDFOR are not yet in MNO's lists.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the plugin list and the campaign read-me, worked out on the published ones.

    python3 docs/releases/1.2.16/rebuild.py --check
    python3 docs/releases/1.2.16/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.16/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428). They call MNO Loader's `MNO.Compat.dll`, which is the same in 1.2.4 and 1.2.5. Two builds gave the same bytes.

## Play test

28 December 2026, 215 mods in MNO's recommended order, both game versions, with the files listed here. This was a short start check: the owner does the longer play test after publication.

| | Stable Public Beta 261216b | Default 261116 |
|---|---|---|
| Code mods run | 112 | 108 |
| Reported a failed start | none | the five known author parts: MV-22 Deck Operations and four of JMSDF Fleet |
| Keel's question about MNO Loader | not asked | none open: the code mods ran |
| GCO career opens | yes | yes |
| F11, Nuclear page | names the rank of Force Commander and the nine missile sites | opens |
| Tutorial, first page | both lines whole | not looked at |

The log names "GCO missile site strikes installed" and "network guidance installed" (23 weapon families) on the beta.

Not played: a strike on a missile site, the first nuclear use itself, and a satellite-guided missile in its last approach. The rules behind them are covered by the review tests on the game's own code (87 of 87).

The uploader could not measure `ger_ffg_f126_ffbnw` and `rnn_ddg_zeven`, as in earlier releases. The upload left the publishing copy unchanged.
