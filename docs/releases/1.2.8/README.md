# Modern Naval Operations 1.2.8

An update of Workshop item 3849057685, over the published 1.2.7. It goes with MNO Loader 1.2.2 (item 3857664985). Fifteen files of the item are written, one of them new, and four are removed: 6,577 files. The load order and the Required Items do not change.

Published on Steam on 26 December 2026 through the game's own uploader: MNO Loader 1.2.2 at 00:49 UTC, MNO 1.2.8 at 00:51 UTC. The publishing copy equalled `rebuild.py --item-list` except for the 53 unit files that carry the uploader's own measurements. The play test is under "Play test" below; the hand-overs with their test steps are `docs/playtests/next-update-loss-fixes-20261226.md`, `airfield-preparation-20261226.md` and `stingray-wheels-20261226.md`.

For a later update: never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with the changed files laid over it and the four removed files taken out.

## What is in it

| Part | Source |
|---|---|
| Blue or Red for a new Global Command Operations campaign on Dynamic Campaign Mod 1.0.7, which offered Blue only | Runtime 1.19.0, `WorldSideChoice` (1) |
| Start window: the map moves, zooms and resets; a line for each strength and flaw | Runtime, `WorldStartPages` (1) |
| Campaign missions: Air Ops on the mission's card prepares the aircraft the mission gives the player's airfields, with loadouts the airfield can arm | Runtime, `AirfieldPreparation` (1) |
| The MQ-25 Stingray mod's wheel script on the Stingray only. It also took hold of the F-15EX, F-15E, F-104, JAS 39 and others with parts of the same names, whose wheels then circled the leg's hinge | Runtime, `StingrayWheelsOnly` (1) |
| Main menu box when MNO Loader did not finish its pass | Runtime, `LoaderCheck` (1) |
| Four stat fixes taken out: AV-8A wing span (two files), Torped 45 and Korean HARM II warheads. Their source describes another type | `integration/stat-fixes/not-applied.tsv` |
| THE REDFOR MOD and Spanish Navy Mod Cold War as of 25 December: prices for the new units, rounds and drop tanks, the F-104G's altitude steps | `integration/combat-costs`, `integration/modern-aircraft` |

## MNO Loader 1.2.2

Ghost Shark's editor and four JMSDF Fleet plugins start on the stable Public Beta again, a fifth with them. A pass holds its own thread-pool places (`src/Preparer/WorkerRoom.cs`): the game's Parallel loops over units and ini files could keep Keel's calls waiting past its 30 second limit, and Keel then dropped the whole pass. `MNO.Preparer.dll` `210a2f1676b666be63d2279b0c4abc94ea55ae2ccaf69600725603216fb7e723`; `MNO.Compat.dll` is unchanged (`9420649d...`). Keel asks its Trust question once.

## Files

`update.json` (format 4: 1.2.7's with a "delete" list) names the files with their SHA-256 and the bytes they replace or remove, and reads the rest from the 1.2.7 record. `update/` holds the plugin list, worked out on the published one.

    python3 docs/releases/1.2.8/rebuild.py --check
    python3 docs/releases/1.2.8/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.8/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, game Build 261216, the reference set with Dynamic Campaign Mod 1.0.7). The published bytes this checkout no longer builds are kept in `docs/releases/1.2.5/update` and `docs/releases/1.2.7/update`.

## Play test

On the stable Public Beta (261216b), 25 and 26 December 2026, 215 mods in the recommended order:

| Checked | Result |
|---|---|
| Start | 103 code mods run and 1 fails; with 1.2.7 it was 98 and 6. `tools/compare_starts.py`: nothing lost. The first Loader build missed Keel's limit once and was replaced; three starts with this one finished |
| Start window | Red and Blue in both modes, map drag, zoom and reset, a line for every strength and flaw |
| Red career (Chinese navy, Taiwan Strait) | First order, first battle won, report; saved and loaded with the same points and war will |
| Red Theatre Commander | Orders and letters written for Red; first battle off Tobruk played, left unfinished, report and losses back on the campaign map |
| Southern Watch O7, airfields | Three flights at two airfields readied in planning; in the mission all "Ready to Launch" with those loadouts |
| F-15EX, Air To Air Long Range, from an airfield | With 1.2.7 both main wheels circled their legs while taxiing. Now they stay on the legs and fold away; nothing stands out from below |
| MQ-25 | Taxis and takes off, wheels on their legs. Whether they turn cannot be told from the pictures; its refuelling hose was not tried |
| JMSDF Fleet | Taigei fired two Type 18 torpedoes, Akizuki guns and missiles; no errors in the log |


On the default game version (261116), 26 December 2026, same mods:

| Checked | Result |
|---|---|
| Start | 105 code mods run and 5 fail, the same five as with 1.2.7: MV-22 Deck Operations and four JMSDF Fleet plugins need the beta |
| Start window | Red and Blue, Red's nations, map drag, zoom and reset, trait lines |
| Southern Watch O7, airfields | A B-2 and an F-15EX at Tindal and an F-16CM at Langgur readied in planning; both flight decks hold them in the mission with those loadouts, ready to launch within half a minute |
| F-15EX, Air To Air Long Range, from Tindal | Took off from its readied slot; in the air nothing stands out from below. Its taxi run was not seen up close |

Not tried: the MQ-25's refuelling hose, and a take-off under time compression.
