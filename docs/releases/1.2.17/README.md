# Modern Naval Operations 1.2.17

An update of Workshop item 3849057685, over the published 1.2.16 with hotfix 2: 92 files are written, 14 of them new, and 7 are removed; the item then has 7,385 files. The three SEST plugins keep the bytes of hotfix 2 (Runtime 1.28.2), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items (214), the collection (215) and the load order stay as they are.

Candidate of 29 December 2026. NOT published: publishing waits for the owner's word.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.16 item (hotfix 2) with these files laid over it and the removed ones taken out.

## What is in it

| What | Source |
|---|---|
| Seven partner F-35As (Germany, Norway, Netherlands, Poland, Denmark, Italy, Japan) stand on `raaf_f-35a_blk4` of Euromod's Royal Australian Navy mod (3820759806), with every loadout rewritten for its places. Loadout keys are unchanged, so saved careers keep theirs. A player's report of 28 December | PR 157, `integration/world-sandbox/own_aircraft_europe.py`, `own_pacific.py` |
| Names of MNO's own rounds, derived from the packs instead of a copy of 30 November | PR 157, `integration/edition/refresh_names.py` |
| MNO's own modern US, Chinese and Russian air bases and S-500, aliases of the game's units with the same ids | PR 152, `integration/own-units` |
| Modern Hellenic Air Force R0.44: C-130H, C-27J, EMB-145H Erieye and AS 332C1 in GCO, with F11 prices | PR 156 |
| 27 nuclear rounds name one of the game's own explosion classes. The game reads it only when the Expansion Pack's picture is missing | `integration/nuclear-weapons/build_pack.py` |

Removed: the seven `aircraft_overwrite/<nation>_f-35a_SEST_stat.ini`. They corrected the aircraft the partners stood on before.

Euromod's Anchorchain Expansion Pack (3784474738) was gone from Steam on 29 December 2026. It stays in the lists; no mission, base or GCO unit of MNO needs a unit from it.

The four Workshop items the own units stand in for (3592460366, 3631042692, 3629269283, 3496055699) stay Required Items until the units have been played.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the campaign read-me, worked out on the published one.

    python3 docs/releases/1.2.17/rebuild.py --check
    python3 docs/releases/1.2.17/rebuild.py --item-list FILE

`build-receipt.json` is that of 1.2.16 hotfix 2: no plugin source changed.

## Checks

See below.
