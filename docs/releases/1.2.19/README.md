# Modern Naval Operations 1.2.19

State on 30 December 2026: **published, 17:54 UTC** (owner, 16:56 UTC: "Push .19 then", "Publish mow"). Played by the owner: not yet.

An update of Workshop item 3849057685, over the published 1.2.18: 12 files are written, none is new and none is removed; the item keeps 7,395 files. The three SEST plugins are built anew (Runtime 1.30.0), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items, the collection and the load order stay as they are.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.18 item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| Strike planner (Ctrl+F8) made anew (owner, 30 December: "I didn't see a clear way to add my ship or aircraft from my list"; choice on the card: "Also fly aircraft into range"). Own ships and aircraft from a list or by right-click, several targets in one plan with a timeline, aircraft in the air that are out of range fly to a launch point and fire on time. Aircraft on deck are listed; the player launches them. Added units leave the list for the plan, and a plan starts at once or at a set time for its first order or its hit (owner, 30 December: "can you remove it from the menu so that you can just quickly add them", "timed attacks for future times"). `StrikePlanner=0` turns it off | PR 167, `integration/beta-feature-parity/runtime/StrikePlanner.cs`, `StrikePlannerView.cs`, `StrikePanel.cs`, `StrikeMenu.cs`, `StrikeRules.cs` |
| A slow battle's clock keeps closer to real time at normal speed (owner, 30 December: "each second is about 2 real seconds"): below 30 frames a second a frame may make two steps. On by the coordinator's choice; the owner has not decided on it. `ClockCatchUp=0` turns it off | `integration/beta-feature-parity/runtime/ClockCatchUp.cs`, `docs/playtests/clock-catch-up-20261230.md` |
| Formation Manager can be stretched sideways (owner, 30 December: "It'll only stretch down or up"): the game stops the window at a width of 400; MNO's layout and the stock one may now be as wide as the game's picture | `integration/beta-feature-parity/ui/FormationBoard.cs`, `FormationBoardRules.cs`, `FormationUiMode.cs` |
| See-through button on every window with a title bar (owner, 30 December: "implement the same transparency to solid percentage feature on the formation manager to all other windows") | `integration/beta-feature-parity/ui/WindowFade.cs`, `WindowFadePainter.cs`, `WindowFadeRules.cs` |
| Several missiles in flight retargeted at once from the tactical map (owner, 30 December: "is there a way to group select or highlight an area"). `SalvoSelect=0` turns it off | `integration/beta-feature-parity/runtime/SalvoSelect.cs`, `SalvoSelectRules.cs` |
| Map and Formation Manager select together, in MNO's layout (owner, 30 December: "when selecting target on the map or a formation on the map, the formation manager should update and highlight", "and vice versa") | `integration/beta-feature-parity/ui/FormationBoard.cs`, `FormationBoardRules.cs`, `FormationBoardView.cs` |
| F11's Compact and Details views in a mission are clearly different (owner, 30 December: "not different at all, really") | PR 168, `integration/beta-feature-parity/runtime/CostBoard.cs`, `CostBoardRules.cs`, `CostWindowState.cs`, `NativeCombatSurface.cs` |
| F11 on the GCO map has the look of the mission's cost window on all six pages (asked for by the owner on 30 December, handed in by the combat costs thread) | PR 168, `integration/beta-feature-parity/runtime/PageBoard.cs`, `PageBoardRules.cs`, `WorldOperations.cs` |
| BASES list in the campaign's bottom bar, a second click opens a chosen base, tutorial texts to match (owner, 30 December: "Going to sudo bay in lesson 2 of the guide should be an easier experience"). `BaseList=0` turns it off | `integration/beta-feature-parity/runtime/BaseList.cs`, `BaseListRules.cs`, `integration/world-sandbox/sest-tutorial.json` |

| A patch of another mod that was made for another game version and cannot run is taken out (found in this release's own test on the public beta, 30 December: after its update of that day, PLA & PLAN & PLAAF AEP's Mod Bomb Physics threw an error in every frame of a battle). `BrokenPatches=0` leaves them in | `integration/beta-feature-parity/runtime/BrokenPatches.cs`, `BrokenPatchRules.cs` |
| Strike planner: a unit whose weapon has left is no longer called "not fired" when the game drops its order before the planner has counted the shot (seen in this release's own test) | `integration/beta-feature-parity/runtime/StrikePlanner.cs`, `StrikeRules.cs` (`FireGrace`) |

## Hotfix 1

State: **published 30 December 2026, 23:44 UTC**, through the game's uploader to item 3849057685, on the owner's word. GCO was opened to its start screen with these files on the public beta before the upload; the change note and a reply in the Bug reports topic were posted and read back from the public pages.

Left for the next update: the published item still carries the profile picture as `ui/profiles/usn_sh-60b_y2k.png` (the pack now builds `usn_sh-60b_musn.png`), and its `Gallery/specs.js` holds the old model's figures; the published bytes of that file are kept in `update/Gallery/specs.js`. The helicopter has no service year until a row in `service-dates.tsv` goes in with the next Runtime build, so `test_unit_dates` fails until then.

A player's report on the item's page, 30 December 2026, 22:40 UTC (MattS, Bug reports): "I updated, and still having the same sh-60 y2k bug. Currently running public beta, all mods up to date including this one". Euromod - Modern US Navy (3390330875) published v.702 on 30 December at about 19:47 UTC, two hours after 1.2.19: its SH-60B of the year 2000 is a new model with a new name, `usn_sh-60b_musn`, and `usn_sh-60b_y2k` is gone (on 24 December the same helicopter went from `usn_sh-60b_late` to `usn_sh-60b_y2k`). Global Command Operations sells the helicopter by its name, so Dynamic Campaign Mod stopped loading the campaign for every player whose Steam had delivered v.702.

Six files of the item are written, each the published 1.2.19 file with the new name in place of the old and nothing else changed: `dynamic_campaigns/sest-world-regions-2028/campaign.json`, `legacy_campaigns/sest-world-sandbox/campaign.json`, `gco_briefing/manifest.json`, `systems/sest_aircraft_costs.ini`, `Gallery/encyclopedia.js` and `Gallery/specs.js`. The plugins, the load order and the Required Items stay as they are. `update.json` lists the six with the twelve of 1.2.19.

Checked outside the game: before the change the six published files on the owner's PC were byte for byte the repository's; after it, every unit the campaign names that a mod supplies has a unit file in the PC's Workshop folder (v.702 renamed or removed no other unit); the campaign builder gives the same file from the new capture. Not run in the game: the owner was playing.

Left as it is: the Gallery's figures for this helicopter are those of the old model until the Gallery is built anew, and the helicopter has no year in GCO's unit lists, because the new squadrons file gives no `ServiceDate` and a row in `service-dates.tsv` needs a new Runtime (`test_unit_dates` says so until then). Modern US Navy's own `vessels/usn_ddg_burke_f2a_099_early_variants.ini` still names `usn_sh-60b_y2k` for seven hulls. Only the files of Modern US Navy that name the helicopter were taken into `mods-source`; the other 96 changed files of v.702 (the new America class among them) wait for the next full capture.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins; two builds gave the same bytes, and the same tools rebuilt 1.2.18's published plugins byte for byte.

    python3 docs/releases/1.2.19/rebuild.py --check
    python3 docs/releases/1.2.19/rebuild.py --item-list FILE

## Checks

Outside the game, on the sources of these plugins: the review tests, 97 of 98 passed (Dynamic Campaign Mod 1.0.7, game 261216b). The one left, `resupply-menu`, could not run because [CT] UNREP's file was not at hand; its code is the same as in 1.2.18, where it passed. The strike planner's own tests also checked the game's members on the default version 261116. This release's own test passes.

In the game, 30 December 2026, public beta 261216b, on the owner's PC (kept short at the owner's wish; the owner does the play testing):

- The first build started and loaded Southern Watch 05; the planner listed the units, took a target by right-click and a set time, and F11's Compact and Details opened. The battle threw 4,446 errors in under three minutes, all `MissingMethodException` out of `ModBombPhysicsMod.Patch_HardpointCheckMaxRange.Prefix`: Steam had delivered a new PLA & PLAN & PLAAF AEP (3789188689) at 16:49 UTC, whose patch calls `ObjectBase.GetMaxEngagementRanges` with the six arguments of the default version 261116, and the beta has seven. The owner's own session, which ended at 16:48 UTC on 1.2.18, had none. The errors left the game's update half done in every frame, so the planner's countdown stood still.
- With the guard: one line in the log at the mission's load ("patch taken out ... ModBombPhysicsMod Patch_HardpointCheckMaxRange.Prefix on WeaponSystemHardpoint.CheckMaxRange"), then no error of that kind and no exception at all in a battle with enemy missiles in flight. The guard reads a patch itself, not what the patch calls: the same mod's `GroundModuleTargetMod.GmtForcedTargets.IsTrackedByPlayerAttack` reads a field the beta does not have (`SeaPower.AI._objectToDestroy`), stays in and threw nothing in these runs.
- A planned strike on a Type 071 fired HMAS Warramunga's NSM. The planner then said "not fired"; with the mend, in the final build, it says "NSM, away" and "All orders carried out."
- The final build is the one published: started, Southern Watch 05 loaded, the strike above, no exception in the log.

- The clock of slow battles, on the owner's saved battle "GCO battle 30 Dec 0214Z (lag)", a fresh game each time, normal speed, nothing touched, two windows of 48 seconds each after a warm-up of about 50 seconds, read from the mission clock: with `ClockCatchUp=0` 27 and 26 mission seconds (0.55 a second), with `ClockCatchUp=2` 37 and 38 (0.78). Worked out beforehand: 0.87. Frames a second were not measured. One `NullReferenceException` in `GameMain.FixedUpdate` in the run with 0, the rare one known since before 1.2.18.

Not seen in the game: the see-through steps (the button shows, and is off on a popped-out window as meant), the Formation Manager's changes, the box over missiles, F11 on the GCO map, the BASES list, aircraft flying to a launch point, the default version 261116.

## Publishing

Through the game's own uploader, 30 December 2026, 17:54 UTC, submitted once. The publishing copy was byte for byte the item tested in the game: 7,395 files. While uploading, the game wrote a new `InputHash` into the `[Measured]` section of 29 files (23 in `ammunition`, 6 in `vessels`: `ran_ddg_hobart`, `ran_ffh_anzac`, `ran_lhd_canberra`, `ran_lsd_choules`, `ran_opv_arafura`, `rn_lph_ocean`), one line each; nothing else in the copy changed. The uploader could not measure `rnn_ddg_zeven`, as in earlier releases.

Read back from the public pages, signed out, 30 December 2026: the change note, the item's description, Known issues, READ FIRST, the mod list and the collection's description, all equal to `STEAM-CHANGE-NOTE.txt` and `STEAM-PAGES.md` (Steam shows the video link of READ FIRST as its full address).

On the owner's PC the installed item is the tested one; it differs from the uploaded copy only in those 29 lines until Steam delivers the update. The uploaded copy is kept in `_mno-staging\MNO_1219_Publish-uploaded`, its hashes in `_mno-staging\1219-uploaded.sha256`.
