# Modern Naval Operations 1.2.7

An update of Workshop item 3849057685, over the published 1.2.6. It carries the features that waited while 1.2.4 to 1.2.6 went out as fixes. 26 files of the item change and six are added, none is removed: 6,580 files. The load order and the Required Items do not change, and MNO Loader stays at 1.2.1.

**Not published. Not run in the game yet.** The play test list is `docs/playtests/mno-1.2.7-play-test-list.md`.

For a later update: never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with the changed files laid over it.

## What is in it

| Part | Source |
|---|---|
| Global Command Operations: Africa and Antarctica (268 bases, 378 forces, 66 patrols), ship names in the game's spelling, new land map, flags of Kenya and Nigeria | `integration/world-sandbox` (pull request 93 and later) |
| "MNO recommended order" under Mod Profiles in the Mod Manager, read from `LOAD-ORDER.txt` | Runtime 1.18.0, `LoadOrderOffer` (1) |
| GCO features run on a Dynamic Campaign Mod version MNO does not know, each only where the code it relies on is unchanged | Runtime, `DcmNewVersions` (1), `data/dcm-contracts.json` |
| Weather drawn in the mission editor with map symbols whose label starts with WX | Runtime, `PlacedWeather` (1) |
| Weather on infrared missile seekers (stable Public Beta) and on sonar | Runtime, `InfraredSeekerWeather` (1), `SonarWeatherNoise` (1) |
| Southern Watch 7 and the B-21's subsonic figures: it slows for the tanker and takes the boom | `integration/campaign`, `aircraft_overwrite/usaf_b-21_raider_SEST_review.ini` |
| `LOAD-ORDER.txt`: KeelSetup.exe, the Mod Manager entry, the line that opens `usersettings.ini` | `integration/edition/overrides`, `tools/make_load_order_profile.py` |

On the stable Public Beta a new Dynamic Campaign Mod version still needs an MNO Loader that names it, or its campaign map shows no task groups. The checkout's loader sources hold one more report line about that (`integration/mno-loader`); it waits for the next loader that is released for another reason, because every new loader makes Keel ask its Trust question again.

## Files

`update.json` (format 3) names the 32 files with their SHA-256 and the bytes they replace, and reads the rest from the 1.2.6 record. `update/` holds three texts worked out on the published ones: the plugin list, the Gallery's image credits (the two flags added) and the readme of Global Command Operations.

    python3 docs/releases/1.2.7/rebuild.py --check
    python3 docs/releases/1.2.7/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.7/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, game Build 261216, the reference set with Dynamic Campaign Mod 1.0.7). The published bytes this checkout no longer builds are kept in `docs/releases/1.2.5/update` and `docs/releases/1.2.6/update`.

Before publishing: the 53 unit files that carry the uploader's measurements stay as installed, `Gallery/horizon-1920.jpg` stays out, and the authors' mods are checked for updates since the capture of 24 December 2026 15:42 UTC.
