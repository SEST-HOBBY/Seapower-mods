# Modern Naval Operations 1.2.13

An update of Workshop item 3849057685, over the published 1.2.12: 437 files are written, 150 of them new, and none is removed; the item then has 7,081 files. MNO Loader stays 1.2.4, so Keel asks no question. The Required Items (222), the collection (223) and the load order stay as they are; the profile in LOAD-ORDER.txt keeps the name "MNO 1.2.11".

Published on Steam 27 December 2026, 10:09 UTC, through the game's own uploader. The uploader could not measure ger_ffg_f126_ffbnw and rnn_ddg_zeven, because their authors' files name a model part that is not there; both keep their earlier sizes. It measured four new files, so in the live item these carry sizes the repository's copies do not: `aircraft/idn_su-30mk2.ini`, `aircraft/plaaf_su-30mkk_blue.ini`, `aircraft/vn_su-30mk2.ini` and `ammunition/mno_brahmos_a.ini`.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.12 item with the changed files laid over it.

## What is in it

| Part | Source |
|---|---|
| Missile carriers for seven nations, mixed pallets, special squadrons, AC-130J glide bombs | PRs 117 and 120; `integration/world-sandbox/pallet_carriers.py` |
| European partners: Taurus, Storm Shadow, Meteor, JSM, JASSM-ER and AARGM fits, ten new types | PR 121; `own_aircraft_europe.py`, `integration/modern-aircraft/review_europe.py` |
| India, Vietnam, Indonesia, Algeria, Iran and China: eight types, BrahMos-A, Astra and Qader, MiG-29SMT and F-4E fits | PR 122; `own_aircraft.py`, `review_data.py` |
| Australia, Japan and South Korea: LRASM, JASSM-ER, AIM-260, JSM, Taurus, Meteor and IRIS-T fits, five new types | PR 123; `own_pacific.py`, `review_pacific.py` |
| GCO: Career start at Nordholz; German P-8A, F-35A, Tornado IDS and ECR | PRs 112 and 114 |
| Contacts window (Ctrl+F6), strike planner (Ctrl+F8), map layers | Runtime 1.25.0, PR 118 |
| Mouse wheel in menus | `MenuWheel.cs`, PR 125 |
| Formation Manager: MNO UI layout | `integration/beta-feature-parity/ui/FormationBoard*.cs`, PR 115 |
| Northern Watch and P-8A fixes from the 1.2.12 play test | PR 113 |
| [CT] UNREP Beta (3864104394) recognised | `UnrepHandoff.cs`, PR 116 |

No author's file, model or texture is copied: the new aircraft and rounds are aliases of the authors' own units. Each fit is labelled in service, ordered or what-if, with its source, in the files named above.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the plugin list, worked out on the published one.

    python3 docs/releases/1.2.13/rebuild.py --check
    python3 docs/releases/1.2.13/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.13/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, MNO Loader 1.2.4). The same tool chain rebuilt 1.2.12's three plugins byte for byte first.

## Play test

27 December 2026, 223 mods in the recommended order, both game versions, with the files listed here. This was a short check: the owner chose to do the longer play test after publication.

On the stable Public Beta (261216b):

| Checked | Result |
|---|---|
| Start | 116 code mods run, none fails |
| Northern Watch 03 | Loads and runs; no error from MNO in the log |
| P-8A Poseidon | Ordered from 15,000 ft to 300 ft: levels off at about 310 ft and holds it for a minute while it circles and slows to 238 kn. In 1.2.12 it sank to 24 ft |
| Formation Manager | The button switches to MNO UI; cards, tiles and filters draw, and the see-through step works |
| Mouse wheel | One notch moves the Scenarios list about four rows |
| Contacts window, strike planner, map layers | Stay off beside Contact Log, Coordinated Strike Tool and Better TacMap, as meant |

On the default version (261116):

| Checked | Result |
|---|---|
| Start | 112 code mods run; the same five authors' parts fail as with 1.2.12 (four of JMSDF Fleet, MV-22 Deck Operations) |

Not played before publication: the new loadouts and aircraft, the pallet drops, the Career start at Nordholz, MNO's contacts window, strike planner and map layers in use, a torpedo attack by the P-8A, and [CT] UNREP Beta beside MNO.
