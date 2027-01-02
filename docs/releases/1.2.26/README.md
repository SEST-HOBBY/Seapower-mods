# Modern Naval Operations 1.2.26

State on 2 January 2027: **built for the owner's play test, not published.** Nothing goes to Steam without the owner's yes.

An update of Workshop item 3849057685 over 1.2.25. Six Required Items join (253 besides MNO Loader), so the load order has 255 entries. MNO Loader stays 1.2.8. The numbers of files are in `update.json` and in `tools/tests/test_workshop_1226.py`.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| Action zones on F11, Situation; Forward a day and Forward a week; China's 24 radar and 24 camera satellites | PR 203 |
| Satellites as orbits round the globe | PR 206 |
| All 211 commander portraits redrawn in one painted style, sixteen more navies after photographs of real officers, 39 in all | PR 207 |
| MNO's own code: all rights reserved instead of MIT | PR 208 |
| Launchers that share missiles, saved ship loadouts, own aircraft loadouts | PR 209 |
| Ground missions all over the world: a fourth plugin, `MNO.GroundWar.dll`, with its maps in `plugins/ground/` | PR 210 |
| C-17As, civil freighters and roll-on ships for GCO's airlift and sealift; landing ships a captain can ask for; 13 more places in Libya; ordered divisions can go to another port | PR 210 |
| 51 more forces in GCO; more ships in four Task Force shops | PR 214 |
| Radio Net and its two voice packs, intelligence ships, ICBM silos, Sea Lance and SUBROC | branch sest-dev/project-thread-k39a8a |
| The Space page drops its answer about pictures once it is an hour old; the Situation page writes names with capitals | this branch |
| Runtime 1.37.0; the other three plugins are built with it because they pin its hash | this branch |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the four plugins (.NET SDK 8.0.428).

    python3 docs/releases/1.2.26/rebuild.py --check
    python3 docs/releases/1.2.26/rebuild.py --item-list FILE

## To see in the game

`docs/playtests/gco-ground-war-20270101.md`, `gco-satellites-3d-20270101.md`, `gco-forward-a-day-20270101.md`, `gco-forward-a-week-20270102.md` and `loadouts-20270101.md`.
