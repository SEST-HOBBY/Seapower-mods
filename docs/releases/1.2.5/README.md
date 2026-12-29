# Modern Naval Operations 1.2.5

An update of Workshop item 3849057685 after a first Global Command Operations career battle on 24 December 2026. Against MNO 1.2.4 as published (with its two hotfixes) 22 files change, four of them new, which makes an item of 6,574 files. Like 1.2.4, the folder records the item as an update over the published 1.2.3 item: 40 files added, 238 replaced and 6 removed. The load order and the Required Items do not change.

For a later update: never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with the changed files laid over it.

## What is in it

| Part | Source |
|---|---|
| GCO aircraft points by type: F-22A 240, F-35A/B/C 185, F/A-18E/F Block III and F-15EX 145, F/A-18E/F 125, F-16C 110, F/A-18C 95, E-2D 340, KC-46A 89, MQ-9 47. Ship points are unchanged. | `integration/world-sandbox/aircraft_values.py` |
| Combat costs (F11): the Player and Enemy headings set like the totals; every lost ship, submarine, aircraft and land unit listed by type with number, unit price and line total | Runtime 1.17.0, `CampaignCosts.Losses`, `NativeCostTypography` |
| AGM-158C LRASM with the infrared seeker, four rounds of other mods: seeker on 25 nm from the aim point, sees 25 nm, looks 45 degrees wide. The figures are estimates. | `integration/stat-fixes/extra-fixes.tsv` |
| GCO: no "The pilots are worn out" memorandum for a squadron of uncrewed aircraft | Runtime, `PilotRestCrewedOnly` (1), `UncrewedAircraft`, `CrewedAircraft` |
| Authors' updates to 24 December 2026 15:42 UTC: the Japanese ground forces pack 3470643173 | `mods-source`, every pack rebuilt from scratch |

The 22 files: `COST-COMPATIBILITY.txt`, `Gallery/encyclopedia.js`, `Gallery/specs.js`, `_info.ini`, four new `ammunition_overwrite/*agm-158c*_SEST_stat.ini`, both `campaign.json` of Global Command Operations, `language_en/land_units_names.ini`, `plugins/README.txt`, the three plugins, `plugins/SEST_RUNTIME_README.txt`, `plugins/sest_runtime.ini`, `systems/sest_land_costs.ini`, `systems/sest_weapon_costs.ini` and the three `plugins/editor-places` lists.

A from-scratch build (`build_all.py --from-scratch`) deletes `dynamic_campaigns/sest-world-regions-2028/sectors.bin`, which needs Dynamic Campaign Mod's code to bake: restore it from git after such a build.

## Files

`update.json` (format 2) lists every file the update adds or replaces with its SHA-256, the files it removes, the 1.2.3 bytes of both, and every path of the 1.2.5 item. `published-1.2.3.sha256` lists the published 1.2.3 item. The game's uploader measured 46 vessel files again when 1.2.3 went up; for the files this update replaces the list carries the bytes read from the installed item on 23 December 2026, for the others the bytes of the 1.2.3 record.

`update/` holds the 20 files the builders do not reproduce, each worked out on the published bytes:

| File | How |
|---|---|
| `CREDITS.txt`, `CROSS-DECK.txt`, `WORLD-CAMPAIGN-READ-ME.txt`, six campaign `REQUIRED-MODS.txt` | Three-way merge of the published file, the build 1.2.3 was made from and this build. |
| Six unit and round files, `legacy_campaigns/sest-world-sandbox/campaign.json` | The same merge: they keep an edit made on the published item and take this build's change. |
| `plugins/README.txt` | The published text with the Runtime version changed. |
| The briefing of Tasman Shield 4 (two copies) | The published text, which names a photo the item holds, with this build's one changed distance. |

Every other file is the builders' output (`integration/dist/SEST_Integration`), a Generated Forces scenario (`integration/generated-forces`) or one of the edition's own texts (`integration/edition/overrides`): the Runtime's readme, `_info.ini`, and `LOAD-ORDER.txt` and `REQUIRED-MODS.txt`, which are the published texts with the list changes applied (14 entries out, the Swedish combined pack in the old Tridon slot).

    python3 docs/releases/1.2.5/rebuild.py --check
    python3 docs/releases/1.2.5/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.5/rebuild.py --item-list FILE

`docs/releases/1.2.3/rebuild.py --check` and `docs/releases/1.2.4/rebuild.py --check` no longer pass on this checkout, by design: each receipt names the sources that release was compiled from.

The three plugins, compiled with .NET SDK 8.0.428 (`build-receipt.json`), the reference set of game Build 261216 and MNO Loader 1.2:

| Plugin | SHA-256 |
|---|---|
| `SEST.RuntimeFixes.dll` | `1df02203863b63d6e7cf367b6ea05c74988340d02c13199e67859f09f4413e16` |
| `SEST.ContactsFix.dll` | `5b832e65a987e0a3e90982bde3be15de216f1b619af84fc7bac77a823f75dee9` |
| `SEST.IdentifyDataPaths.dll` | `059e34ac59037a988a64bd78e2e3cb7785e1e98ce1fe32ecaacb7746f6f771ff` |

## Publication

Uploaded through the game's own uploader on the test PC on 24 December 2026 at 21:35 UTC (25 December, 7:35 am, for the owner), from a copy of the installed 1.2.4 item with the 22 files laid over it and `Gallery/horizon-1920.jpg` left out: 6,574 files. The copy equalled `rebuild.py --item-list` except for 53 unit files (46 vessels, six aircraft, one drop tank) that carry the measurements the game's uploader wrote at earlier uploads. The uploader again reported that De Zeven Provinciën's hull could not be measured. Steam shows 17 change notes.

With it, on Steam: the item description (set in the uploader) and the pinned topic "Known issues in 1.2.5" (edited in place, formerly "Known issues in 1.2.4"); texts in `STEAM-PAGES.md`. Unchanged: Required Items (214), the collection (215), the pinned load-order topic and "READ FIRST".

Checked right before the upload: no mod of the Workshop folder had updated since the capture of 15:42 UTC, and each of the 1,758 units the GCO `campaign.json` prices or sells has a unit file among the installed mods.

## Play test

24 and 25 December 2026 (UTC 21:00 to 22:00 on the 24th), the 22 files laid over the installed 1.2.4 item on the test PC.

| Check | Stable Public Beta 0.9.3-261216b | Default Public Version 0.9.3-261116 |
|---|---|---|
| Start | Runtime 1.17.0 runs; the log shows the pilot rest rule installed; the only error is the known one of XQ-58 Shadow. | Starts; Keel shows 108 running and 5 with problems, as in earlier passes. |
| GCO opens | No missing-unit message. A new Career at Kadena reaches the Task Force Builder. | No missing-unit message. A new Career at Kadena reaches the Task Force Builder. This is also the first run of the two 1.2.4 hotfixes on this build. |
| Aircraft points | Squadrons of four at the builder's half price: F-5A 60, F-16A 150, F/A-18A to D 190, F-16C and F-15C 220, F/A-18E/F 250, F/A-18E Block III and F-15EX 290, F-35B/C 370, F-22A 480. Command taken with two F-15EX squadrons; the career ran and strike reports came. | F-35C 370, F-22A 480, F-47A 600 at the builder. |
| Combat costs (F11) | Southern Watch 5 to its own end: both headings at the totals' size; under the enemy side Type 071 x1 at $300,000,000, Sovremenny x1 at $205,000,000, Peykaap III x1, JH-7A x2 at $75,000,000, Ka-27 x1. Rows show unit ids. | Southern Watch 5 to its own end. This build shows Combat Cost Tracker's own panel; the F11 window is for the Public Beta. |

Not done in the game: an AGM-158C shot from long range at a group that turns (the change is four data files and has a file test), and a career in which an uncrewed squadron reaches the rest limit (the rule has 39 review tests and its hook shows as installed).

Automated: `pytest tools/tests` 987 passed, 2 failed before the release records were finished (the editor place lists of the campaign pack, fixed, and `test_release_consistency_strict`, which also fails on 1.2.4); the Runtime review suite passed 39 of 39 on the branch that brought the pilot rest rule.
