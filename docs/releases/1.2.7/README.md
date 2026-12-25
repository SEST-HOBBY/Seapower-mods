# Modern Naval Operations 1.2.7

An update of Workshop item 3849057685, over the published 1.2.6. It carries the features that waited while 1.2.4 to 1.2.6 went out as fixes. 32 files of the item change and six are added, none is removed: 6,580 files. The load order and the Required Items do not change, and MNO Loader stays at 1.2.1.

Published on Steam on 25 December 2026, 18:08 UTC. The play test list is `docs/playtests/mno-1.2.7-play-test-list.md`; what has been played is under "Play test" below.

For a later update: never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with the changed files laid over it.

## What is in it

| Part | Source |
|---|---|
| Global Command Operations: Africa and Antarctica (268 bases, 378 forces, 66 patrols), ship names in the game's spelling, new land map, flags of Kenya and Nigeria | `integration/world-sandbox` (pull request 93 and later) |
| "MNO recommended order" under Mod Profiles in the Mod Manager, read from `LOAD-ORDER.txt` | Runtime 1.18.0, `LoadOrderOffer` (1) |
| GCO features run on a Dynamic Campaign Mod version MNO does not know, each only where the code it relies on is unchanged | Runtime, `DcmNewVersions` (1), `data/dcm-contracts.json` |
| Weather drawn in the mission editor with map symbols whose label starts with WX | Runtime, `PlacedWeather` (1) |
| Weather on infrared missile seekers (stable Public Beta) and on sonar | Runtime, `InfraredSeekerWeather` (1), `SonarWeatherNoise` (1) |
| Southern Watch 7: the tanker flies a straight track, the Navy jets refuel first; the B-21's subsonic figures | `integration/campaign`, `aircraft_overwrite/usaf_b-21_raider_SEST_review.ini` |
| Southern Watch 5: the frigate starts on Weapons Tight and keeps her anti-ship missiles until ordered | `integration/campaign/campaign_data.py` |
| R.A.T.S. Topographic Map's height file is looked for only in the folders that hold terrain files | Runtime, `TerrainLookup` (1) |
| Map menus taller than the window (Map Layers) are drawn smaller to fit; placed weather starts shown on the map | Runtime, `MenuFit.cs`, `MissionWeatherMap.cs` |
| `LOAD-ORDER.txt`: KeelSetup.exe, the Mod Manager entry, the line that opens `usersettings.ini` | `integration/edition/overrides`, `tools/make_load_order_profile.py` |

On the stable Public Beta a new Dynamic Campaign Mod version still needs an MNO Loader that names it, or its campaign map shows no task groups. The checkout's loader sources hold one more report line about that (`integration/mno-loader`); it waits for the next loader that is released for another reason, because every new loader makes Keel ask its Trust question again.

## Files

`update.json` (format 3) names the 38 files with their SHA-256 and the bytes they replace, and reads the rest from the 1.2.6 record. `update/` holds three texts worked out on the published ones: the plugin list, the Gallery's image credits (the two flags added) and the readme of Global Command Operations.

    python3 docs/releases/1.2.7/rebuild.py --check
    python3 docs/releases/1.2.7/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.7/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, game Build 261216, the reference set with Dynamic Campaign Mod 1.0.7). The published bytes this checkout no longer builds are kept in `docs/releases/1.2.5/update` and `docs/releases/1.2.6/update`.

## Publication

Uploaded through the game's own uploader on the test PC on 25 December 2026 at 18:08 UTC; Steam answered `k_EResultOK`. The publishing copy equalled `rebuild.py --item-list` except for the 53 unit files (46 vessels, six aircraft, one drop tank) that carry the measurements the uploader wrote at earlier uploads. It again could not measure De Zeven Provinciën's hull. `Gallery/horizon-1920.jpg` stays out.

Texts: `STEAM-PAGES.md`, posted the same evening and read back from the public pages. Checked right before the upload: since the capture of 24 December 15:42 UTC three mods had updated. An encyclopedia photo mod (3796706214) and Dynamic Campaign Mod were already covered; the PLA missile pack (3789188689, four `ammunition_overwrite` files) does not touch anything MNO changes.

## Play test

On the stable Public Beta (261216b), 25 December 2026, 215 mods in the recommended order:

| Checked | Result |
|---|---|
| "MNO recommended order" in the Mod Manager after two mods were unticked and one moved | Load puts everything back; `usersettings.ini` gains only its own section; the owner's profile stays |
| Global Command Operations: new careers, African bases, first battle, report | Works; the log no longer calls the land map out of date (Kadena's longitude, `integration/world-sandbox/land-bake/README.md`) |
| Terrain lookup | The three R.A.T.S. map mods cost about 2 ms a frame, 8 to 11 before |
| Weather placed in the editor | All five areas play and show on the map, with the readout under the cursor |
| Southern Watch 7 | Left without a single order it ends by itself at 36:54, mission complete, both MiG-31s down, nobody lost; all three Navy jets and the B-21 take fuel |
| Southern Watch 5 | Left without orders: Decisive Victory in under six minutes, but the frigate fired all eight NSM in the first 20 seconds and "anti-ship rounds left" failed (595 points). On Weapons Tight she keeps them, shoots down what comes at her, and the F-35As sink the Sovremenny (735 points). She now starts that way; seen in the game with the changed file |
| Map Layers menu (both versions) | All 37 entries fit: drawn at 91 % in a window 1440 high |

On the default version (261116) the game starts with 105 code mods running; the five that fail are other authors' (MV-22 Deck Operations and four of the JMSDF pack). Southern Watch 7 ends by itself there too, Decisive Victory, score 665, nobody lost. A new Gulf of Oman career, its orders and memo, the briefing with its picture and map, the first battle and the battle report work. MNO's frame rate counter does not run on that version.

A Gulf of Oman career battle with Weapons Free, at normal speed on two 2560 x 1440 screens (map and 3D view), ran at 27 to 31 frames a second in its first four minutes, 23 to 25 at minute 5 and 16 to 20 after minute 8. Hiding R.A.T.S. Sensor Views' "Sensor lines" layer brought it from about 18 to 21 to 25. In a second battle past minute 8, its "Units shown" setting made a small difference: 23.5 frames with "All, selected bright" (five windows of 30 seconds) and 25.1 with "Selected only" (six).
