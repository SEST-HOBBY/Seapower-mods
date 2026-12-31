# Modern Naval Operations 1.2.21

State on 31 December 2026: **published**, live on Steam since 07:38 UTC (the owner, 07:24 UTC, on the card: "Upload now, the PC is free"). The owner, 31 December 04:07 and 04:08 UTC, on the loading screens and the saves fix: "Just add to next update.", "Just compile to next update"; 04:24 UTC, on the review's planner fixes and tutorial wording: "bring in to update and push."; 06:05 UTC, on the commander photographs: "I want to just go forth with as much as possible." Started in the game once for the upload; nothing of this release was played.

An update of Workshop item 3849057685, over the published 1.2.20: 187 files are written, 139 of them new, and 164 are removed; the item goes from 7,400 to 7,375 files. The three SEST plugins are built anew (Runtime 1.32.0), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items, the collection and the load order stay as they are.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.20 item with these files laid over it and the 164 files of `delete` in `update.json` taken out (the painted faces of 23 navies in `gco_commanders`, and the profile picture and two small files of `wp_rkr_kirov_improved`).

## What is in it

| What | Source |
|---|---|
| A GCO save from before a mod renamed one of its units loads again (owner, 31 December: Load showed the loading screen, then GCO's menu). The save is read with the new names. `SaveUnitRenames=0` turns it off, or it takes `old>new` pairs | PR 175, `integration/beta-feature-parity/runtime/SaveUnitRenames.cs`, `SaveUnitRenameRules.cs` |
| A unit that its author renames no longer stops GCO from opening (owner's standing wish: not to have to report renames). The campaign and its saves are read with the new name where it can be told by the name: one more part, or for an aircraft the one new sibling. A ship is never replaced by another class; with many names missing nothing is replaced. `UnitRenameGuard=0` turns it off | `SaveUnitRenames.cs` (hook on Dynamic Campaign Mod's `CampaignDefinition.FromText`), `SaveUnitRenameRules.Derive` |
| Loading screens by the player's nation: 411 Gallery photographs for 33 nations. `NationLoadingScreens=0` turns it off | PR 176, `runtime/NationLoading.cs`, `NationLoadingRules.cs`, `integration/gallery/loading_nations.tsv`, carried into the pack by `integration/gallery/build_patch.py` |
| GCO, a FLEET choice on the start page, off unless taken: no warship of 1,000 t or more is built during the war, and the enemy sends out only ships he began with. `WorldFixedFleet=0` takes the choice away | PR 178, `runtime/WorldFixedFleet.cs`, `FleetLedgerRules.cs` |
| Strike planner, from the review of 31 December: one launch counted for two orders of the same weapon from one ship; an aircraft still guiding its weapon turned home when the plan was changed; a closed plan that was not started asked the game for ranges in every pass | `runtime/StrikePlanner.cs`, `tests/StrikePlanTests.cs` (97 checks; the review's three probes showed the faults before the change) |
| GCO commanders: 23 navies have 122 photographs of real officers in place of their 161 painted faces (owner: "use existing"; "go forth with as much as possible"). Each is credited in `gco_commanders/GCO-COMMANDERS-READ-ME.txt` | PR 179 at 6b3209a01, `integration/world-sandbox/gco_commanders`, `runtime/WorldCommanders.cs` |
| Task Force campaigns: the commander's name on the Service Record no longer breaks into single letters beside the portrait (owner's play test of 1.2.20) | 3d086b91, `runtime/TaskForcePortrait.cs` |
| Kirov-class (Pyotr Velikiy Upgrade) was rewritten by its author on 31 December 04:04 UTC: `wp_rkr_kirov_improved`, which GCO and Southern Watch's Return Passage name, is gone, so GCO did not open with 1.2.20. Found by the Workshop watch on the owner's PC. The mod is taken in (81 text files) and the ship followed to `wp_rkr_pyotr_veliky`, in old saves too; the new Admiral Nakhimov and Frunze get reload files but are not yet in GCO | `mods-source/3406985435`, `SaveUnitRenameRules.Known`, `integration/collection-fixes/build_patch.py` (old Kortik tune retired), `integration/common/unrep_rounds.py` |
| GCO's tutorial: 16 wordings from the review; no condition changed | `integration/world-sandbox/sest-tutorial.json` |
| Euromod Modern Dutch Navy's update of 30 December taken in (227 text files): the De Zeven Provincien copy is the author's new file with MNO's lines, the Karel Doorman frigates' deck lists follow the author's `nl_sea_lynx_D`, the two landing ships carry troops in GCO, six new units have sourced years | `mods-source/3444379330`, `integration/world-sandbox/landings_airlift.py`, `service-dates.tsv` |

Three files of the published item were older than the pack in git and are brought level: `WORLD-CAMPAIGN-READ-ME.txt` and the two Karel Doorman cross-deck lists.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins; the same tools rebuilt 1.2.20's published plugins byte for byte.

    python3 docs/releases/1.2.21/rebuild.py --check
    python3 docs/releases/1.2.21/rebuild.py --item-list FILE

## Checks

Outside the game: `tools/build_all.py --from-scratch` gives the committed pack (after the last source change, one supply list, only that list changed); the review tests, 102 of 102 passed (Dynamic Campaign Mod 1.0.7, both [CT] UNREP files, game 261216b; the rename guard also against Dynamic Campaign Mod's own reader with GCO's campaign and a renamed unit); the Python tests all pass (1,273, 59 skipped); the release gate checks pass, but `check_vanilla_drift --since fab5dff0` was not run (the commit is not in the shallow clone used).

In the game: started once for the upload, nothing played. Not seen there: the saves fix, the guard, the loading screens, the fixed fleet, the planner fixes, the new commander photographs, the Service Record fix, the Dutch ships, the new Kirov mod.

## Published

Uploaded through the game's Mod Manager on the owner's PC, 31 December 2026 07:38 UTC, from a copy of the installed 1.2.20 item with the update laid over it (7,375 files, hashes in `_mno-staging\1221\copy.sha256` there, the copy kept as `_mno-staging\MNO_1221_Publish-uploaded`; 46 files differ from `rebuild.py --item-list` only by the `[Measured]` sections the game writes). The change note and the item description were read back from the public pages at 07:42 UTC. Change note: `STEAM-CHANGE-NOTE.txt`. Page texts: `STEAM-PAGES.md`. The pinned topics "Known issues" and "READ FIRST", the mod list topic and the collection description followed at 08:54 to 08:59 UTC.
