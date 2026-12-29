# Fixes for functionality lost since 1.2.6: hand-over and play test

For the update after 1.2.7. Runtime 1.19.0 and a new MNO Loader build. Tested
against the game's and the mods' own DLLs only; **nothing here has been run in
the game yet**.

| What | Where | Off switch in `sest_runtime.ini` |
| --- | --- | --- |
| Blue or Red on GCO's start window again, on Dynamic Campaign Mod 1.0.7. Without it a 1.0.7 start offers Blue only, in both modes | `runtime/WorldSideChoice.cs` | `WorldSideChoice=0` |
| Start window section 1: the map moves (drag), zooms (wheel) and resets (right-click) | `runtime/WorldStartPages.cs` | `WorldStartPages=0` |
| Start window section 2: a line on what each strength and flaw says about the officer. They are role-play only in Dynamic Campaign Mod | the same | the same |
| Main menu warning when MNO Loader did not finish its pass | `runtime/LoaderCheck.cs` | `LoaderCheck=0` |
| MNO Loader: Ghost Shark editor and four JMSDF Fleet plugins start on the beta (a fifth with them); a pass holds its own thread-pool places, so Keel's 30 s limit is not missed while the game loads its files | `integration/mno-loader` | none |
| Release check of two game starts | `tools/compare_starts.py` | none |

The start chart labels are not carried over: 1.0.7 keeps base names apart itself.

## For the integrator

- Rebuild the Runtime and the UI plugin (`DcmImages.cs`, `DcmContracts.cs` and the ini changed), and MNO Loader. A new Loader makes Keel ask its Trust question once more, so ship every Loader change together.
- `tools/tests/test_workshop_127.py` fails in three tests on this branch, as on any branch with changes after 1.2.7: they pin that release's ini, receipt and version.
- MNO Loader and Keel's 30 s limit: the first PC start with the first version (minimum raised by 32) missed it again; `src/Preparer/WorkerRoom.cs` was rewritten after that and has not run in the game yet. Do two or three starts, since the old version also passed some. Good: no "did not finish the pass" in `Keel-log.txt`. For the figures see "MNO Loader] Pass:" there and `BepInEx/cache/Keel-compat/io.github.sest-hobby.mno-loader/mno-timing.txt` (last two columns: when a call came in, and the gap before it, in ms).
- `beta-api-regressions` in the Loader's tests fails at "held set is exactly the reviewed 18 images", and fails the same way on the 1.2.7 base.
- Release gate: play the published MNO and the candidate once each on both game versions, the same way, then `python3 tools/compare_starts.py <old Keel-log.txt> <new Keel-log.txt>`. Anything it lists as LOST is fixed or named in the known issues.

## Play test, public beta

1. Main menu: no MNO warning box after a normal start. `Keel-log.txt` ends its start with five fewer failed plugins than 1.2.7 (the JMSDF Fleet rows run).
2. GCO, New game, section 1: Blue and Red stand under the two modes. Pick Red: the window returns to section 1 with Red's nations; Career offers Red's navies.
3. Section 1's map: drag, let go, the names settle on the moved map; wheel in and out; right-click puts it back; Briefing still opens and closes.
4. Section 2: open Strength and Flaw, move over the list, choose one: the line beside it follows. Check that no line runs into the next row at 1920 x 1080.
5. Start a Red Career and a Red Theatre Commander, first battle, save, load.
6. JMSDF: a Taigei launches a torpedo and an Akizuki fires; no red lines in the log from `js_` or `jmsdf_` plugins.
7. Repeat 1 to 3 on the default game version.
