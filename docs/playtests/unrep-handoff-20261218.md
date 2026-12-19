# UNREP handoff, PC test, 18 Dec 2026

Commit 02ae502b (SEST Runtime Fixes on top of MNO 1.1.1, 4451c60c), Keel
flavour built by `integration/mno-loader/build-keel-mods.sh`:
`SEST.RuntimeFixes.dll` a029113d, `SEST.ContactsFix.dll` 04fa0930,
`SEST.IdentifyDataPaths.dll` db24bd19. The 1.1.1 base rebuilds byte-exact
(717edb9c, 1bcd6529, e26d76d4), so only the handoff differs from the
published files.

Game: Sea Power 0.9.3 build 261216b (Steam beta "stable"), Keel, the MNO
1.1.1 profile (221 entries ticked). [CT] UNREP (Workshop 3817593145) was not
subscribed, so the test ran with `UnrepHandoff=force` in `plugins/sest_runtime.ini`.

## What was run

1. Start to the main menu. Player.log:
   `[SEST Runtime] UNREP handoff on: forced (UnrepHandoff=force): MNO's supply block is skipped on the listed ships although [CT] UNREP is not enabled (usn_aoe_sacramento, usn_ae_kilauea, usn_ao_t2, wp_vt_boris_chilikin, wp_vt_kazbek, ir_aor_delvar)`.
   The Harmony prefix bound on the beta's `ObjectBaseLoader.LoadSupplySystems`
   (the "not installed" line would have been written otherwise).
2. Encyclopedia, Sacramento-class (`usn_aoe_sacramento`):
   `[SEST Runtime] UNREP handoff: usn_aoe_sacramento loads without MNO's supply block`.
   The ship spawned normally (bow wave and hull damage mods attached), no
   exception.
3. Encyclopedia, Replace with Supply-class T-AOE (stand-in) (`usn_taoe_supply`,
   one of MNO's own 8 supply ships): no handoff line, so it kept MNO's supply
   block; spawned normally.
4. Exit to the main menu and out of the game: no exception from the runtime.

Other errors in the log (LoadoutManager Harmony IL compile error, XQ58Shadow
"Unsupported game assembly") are in the previous session's log too and come
from other mods.

## Not covered

- `UnrepHandoff=1` with [CT] UNREP really ticked (needs the owner to
  subscribe to [CT] UNREP and Controls & Settings). The detection of a ticked
  item in `usersettings.ini` [LoadOrder] is covered by `UnrepHandoffTests`.
- A save made with a handed-over ship (the game rebuilds supply from
  `SupplySystem1_SystemName`; not loaded here).
- Default branch 261116.

## PC state after

Workshop 3849057685 `plugins/` restored from backup 49 (hashes 717edb9c,
1bcd6529, e26d76d4, de46dadb); the whole item checked against
`edition-1.1.1-postbake-PC.sha256`: 5,601 files OK, no extra files. The two
EncyclopediaMission records the session added to
`SEST/combat-history-v1.txt` were dropped; the file is back to 52d29546.

## Superseded design (19 Dec)

This test ran the first design, which skipped `LoadSupplySystems` for a
listed ship. Reading [CT] UNREP 0.2.20's own files (owner subscribed 19 Dec)
showed that [CT] UNREP writes native `[SupplySystemN]` cargo holds on
Sacramento, Kilauea and Boris Chilikin through `#!extend` files, so skipping
the call would have removed [CT] UNREP's holds as well. The reworked switch
keeps every key [CT] UNREP writes and removes only the supply keys MNO's own
unit file adds (`AmmoLoadSpeed`, `SupplyRange` and the other automatic
transfer keys; the whole `[SupplySystem1]` on T2, Kazbek and Delvar, where
[CT] UNREP writes none). A dry run of the plan against [CT] UNREP's files
and MNO's dist left all six with exactly [CT] UNREP's supply sections. The
reworked code still needs its own PC run with [CT] UNREP really ticked; this
note's binding and "no errors" results do not carry over to it.

## PC test of the reworked switch (19 Dec, 02:17-02:35 UTC)

Branch `claude/project-thread-gn6l2m` fd783da6 (MNO 1.2 runtime d9ed8bfd +
the rework), Keel flavour: `SEST.RuntimeFixes.dll` 2889c20a,
`SEST.ContactsFix.dll` 76ad798a, `SEST.IdentifyDataPaths.dll` 03bf11e4; MNO
Loader rebuilt byte-exact (1d2065ca, 8e66b1f0), unchanged on the PC.
`sest_runtime.ini` = the branch's copy with `UnrepHandoff=1`. Game 261216b,
MNO 1.1.1 data from Workshop, the 1.1.1 profile plus Controls & Settings
0.4.0 (3839698527) and [CT] UNREP 0.2.20 (3817593145) ticked
(`Mod223`/`Mod224` in `[LoadOrder]`). Backup 50 taken first.

1. Start: `UNREP handoff on: [CT] UNREP (3817593145) is enabled ...`.
   Controls & Settings started. **[CT] UNREP did not**: Keel "UNREP
   (crimean-tom.unrep) failed to start: InvalidOperationException: Assembly
   'Seapower-Scripts' has module ID 7da4c45c-..., expected f8b0a944-...
   Rebuild SP.Internals against this install." (in
   `UNREP.SupplyTuning.Register` from `Plugin.TriggerEntryPoint`). 0.2.20 is
   built for 261116 (`ExactVersion=0.9.3-261116`); the game still merged its
   `#!extend` files.
2. Encyclopedia, Sacramento-class: `UNREP handoff: usn_aoe_sacramento takes
   [CT] UNREP's supply sections; MNO's left out: SupplySystem1.AmmoLoadSpeed,
   SupplySystem1.SupplyRange, SupplySystem1.MaxTargets,
   SupplySystem1.MaxOwnVelocity, SupplySystem1.MaxTargetVelocity,
   SupplySystem1.TargetTypes, SupplySystem1.UpdateDelay` (= the dry run).
3. Kazbek-class: `... wp_vt_kazbek takes [CT] UNREP's supply sections; MNO's
   left out: [SupplySystem1]` (`RemoveSection` path).
4. Project 23130 Akademik Pashin (MNO clone on the Kazbek hull): no handoff
   line, as designed. No exception from the runtime; exit to the main menu
   and out of the game.

Finding: with [CT] UNREP ticked but not running, the switch left those ships
with [CT] UNREP's cargo holds and no code to move them. Fixed after this test:
the prefix now hands a ship over only once a Harmony patch from an assembly
loaded out of [CT] UNREP's Workshop folder exists (`UnrepCodeRunning`, checked
at most every 30 s until found); otherwise it logs `UNREP handoff waiting`
once and MNO keeps its keys. Not yet run in game; a run with [CT] UNREP
really running needs game 261116 (default branch).

PC state after: game closed; backup 50 restored (four plugin files,
`usersettings.ini`, `SEST/combat-history-v1.txt`, `SEST/patch-census.txt`),
all 23 backed-up files match; Workshop 3849057685 = 5,601 files OK against
`edition-1.1.1-postbake-PC.sha256`, nothing extra. Player.log, Keel-log and
Keel-report kept in `backup/50-before-unrep-rework-test/after-test/`.

## Fittings for the eight modern ships (19 Dec, not run in game)

After the test, the pack gained MNO's own [CT] UNREP fittings for its eight
modern supply ships (`vessels_overwrite/<unit>_UNREP_SEST.ini`, written by
`integration/common/unrep_fittings.py` from published capacities and MNO's own
ammunition allowances; see `integration/replenishment/README.md`). The handoff
counts them as [CT] UNREP's side (`UnrepHandoffRules.UnrepSide`), so with
[CT] UNREP's code running each clone loses MNO's whole supply section. Checked
in the review tests on 261216 and 261130 against the built files; not run in
game. What a game run on 261116 with [CT] UNREP running should show: one
`UNREP handoff:` line per clone naming `[SupplySystem1]`, and [CT] UNREP's
transfer menu offering each clone's fuel and pools.
