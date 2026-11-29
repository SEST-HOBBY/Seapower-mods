# MNO Keel PC test pack

The owner's step-by-step test of MNO Loader on R.A.T.S. Keel, on his own PC, before Keel ships the preparer hook. It builds Keel from Keel's public source with the hook patch (`mno/keel/keel-preparer-hook.patch`), switches the PC from the R16 SEST loader to that build with MNO Loader and the Keel build of the SEST beta mods, collects the logs after a play session, and puts R16 back.

Status: the scripts are tested offline on a made-up game folder (see Tests). Nothing here has run on Windows, in Windows PowerShell 5.1, or in the game.

## Licence boundary

Keel's licence (R.A.T.S. Source License 1.0) lets anyone build Keel and run that build on their own computer, and forbids sharing builds or using Keel's code elsewhere. So:

- this folder holds no Keel code, and the pack holds no Keel binary and no Keel source file;
- the pack carries the patch file (patches are what the licence asks contributors to send) and scripts that clone `https://github.com/struckl/SeaPowerKeel` at `9bcb35e4c8e0f1aa4f36c39e48de816bbdf371b0` on the owner's PC and build it there;
- `build-pack.sh` stops if a pack file is named like a Keel file or has the bytes of any file in Keel's tree or of a captured Keel Workshop file;
- the patch itself is not copied into this repository; `build-pack.sh` reads it from `/mnt/project-files/mno/keel/` when it builds the pack.

The local build's `_info.ini` is renamed in the Mods menu to "Keel 0.8.900 local test build (MNO preparer hook)", and its version text is `0.8.900-local-mno-test`, so it never looks like an official release.

## Files

| File | What |
|---|---|
| `README-FIRST-KEEL.txt` | The owner's walkthrough: ten steps, one PowerShell block each, with what success looks like |
| `PLAYTEST-CHECKLIST-KEEL.txt` | Checks K1 to K20 (do, see, write) |
| `PLAYTEST-NOTES-TEMPLATE.txt` | Copied to the Desktop as `MNO-Keel-Notes.txt` by step 2 |
| `1-Build-Keel.cmd/.ps1` | Clone Keel at 9bcb35e, `git am` the patch, check the tree id, build loader (as 0.8.900), stub, patcher and KeelWatcher, deploy to `StreamingAssets\SeaPowerKeel-MNO-Test` |
| `2-Install-MNO-on-Keel.cmd/.ps1` | Backup, KeelSetup Install, R16 loader off, MNO Loader and the Keel-build SEST mods in, mod list, trust line, receipt |
| `3-Collect-Keel-Results.cmd/.ps1` | Logs, receipts, cache and file listings and the notes into `Desktop\MNO-Keel-Results-<time>.zip` |
| `4-Restore-R16.cmd/.ps1` | KeelSetup Restore, remove what steps 1 and 2 added (by receipt and hash), mod list rows and trust pair out, `enable.flag` back; then the owner runs R16 `Repair-PC.cmd` |
| `MNO-Keel-Common.ps1` | Shared helpers (paths, hashes, the mod list and trust-line edits) |
| `sest-keel-info.ini` | `_info.ini` of the `MNO-SEST-Keel` folder |
| `build-pack.sh` | Builds the pack |
| `tests/Lint-Scripts.ps1` | Parse and Windows PowerShell 5.1 checks |
| `tests/SelfTest.ps1`, `tests/Fake-KeelSetup.ps1` | Offline run of the four steps on a fake game |

The `.cmd` launchers call `powershell.exe -NoProfile -ExecutionPolicy Bypass -File`, which is Windows PowerShell 5.1, like the R16 toolkit's `Prepare-PC.cmd` and `Repair-PC.cmd`. The `.ps1` files are CRLF in the working tree (the repository's `*.ps1 eol=crlf` rule); `build-pack.sh` writes every `.ps1`, `.cmd` and `.txt` in the pack as CRLF.

## Decisions

**Where Keel's build goes.** Keel's `DeployMod` target (`-p:Deploy=true`) copies `SeaPowerKeel.dll`, `mod\_info.ini` and the method-history snapshots (`external\binaries\keel\method-history-v1`, a Git submodule) into `StreamingAssets\SeaPowerKeel`. Keel also looks next to its own DLL for `SeaPowerKeel.Patcher.dll` (it copies it into `BepInEx\patchers` at every start), `KeelWatcher.exe` (the crash window) and `lib\AnchorChain.keel.bin` (its bundled Anchor Chain 1.1.0). So step 1 builds without `Deploy` and lays out `StreamingAssets\SeaPowerKeel-MNO-Test` like Keel's Workshop folder (`tools/package.ps1`): the patched loader, the locally built KeelWatcher (the patch changes it; the Workshop copy is used if it does not build), the Workshop's own patcher (the patch does not change the patcher, and with the Workshop bytes Keel leaves the copy KeelSetup installed alone), `lib\AnchorChain.keel.bin` and `lib\THIRD-PARTY.txt`, `LICENSE.txt` and `CHANGELOG.md`. Step 1 clones without submodules, so it copies `lib\method-history-v1` from Keel's Workshop folder on the PC (as Keel's `tools/package.ps1` puts it there); without it Keel's `HistoryPreflight` has no baselines and the report names no changed game methods. If the Workshop folder has none, step 1 says so. `GameDir`, `ManagedDir` and `BepInExCore` are passed explicitly, with the values `src/Directory.Build.props` would derive from `GameDir`. `dotnet` runs from the source folder so Keel's `global.json` (SDK 8.0.423, `latestPatch`) applies; step 1 checks for an 8.0.4xx SDK at or above 8.0.423 first and prints the `winget` command if there is none.

**Version.** `-p:Version=0.8.900 -p:AssemblyVersion=0.8.900.0 -p:FileVersion=0.8.900.0 -p:InformationalVersion=0.8.900-local-mno-test`. Keel's stub starts the newest `SeaPowerKeel.dll` in an enabled mod folder (by assembly version), so the test build wins over the Workshop's 0.8.0 whether the Workshop Keel folder is on or off. A Workshop update to 0.8.900 or later would win instead; K1 shows which one started.

**Tree check.** The pack's `pack-manifest.json` carries the base commit and tree (`723450a9...`), the tree after `git am` (`f492304f4e7ba50859f57b5617990d33341c504c`), the patch's SHA-256 and its 3 commits. `build-pack.sh` computes them in a throw-away clone of the given Keel source folder and checks the patched tree against that folder's `mno-preparer-hook` branch. Tree ids are index content, so `core.autocrlf` and Keel's `eol=crlf` do not change them. `git am` runs with a fixed author name and email (`-c user.name=... -c user.email=...`) because the owner's Git may have none.

**Keel Setup.** `KeelSetup.exe` has no command line (it is a WinForms window). Steps 2 and 4 open it with `Start-Process -Wait` and say which button to press; they then check the result (`keel-setup.txt`, the stub's hash against the Workshop copy, the patcher, the preloader renamed to `.keel-off`). If `keel-setup.txt` is missing after Install, nothing was changed and step 2 can run again. If Keel Setup had been run before step 2, neither step runs it.

**Switching the R16 loader off.** `BepInEx\config\SEST-BetaAnchorChain\enable.flag` is renamed to `enable.flag.disabled`, exactly what `Repair-SEST-Beta-Startup.ps1` does first; the payload, the journal (`%LOCALAPPDATA%\SEST\BetaCompatibility`), `SEST.BetaSafeBootstrap.dll` and the R16 copies of the SEST mods in the pack's `plugins` folder stay as they are, so R16's Repair (which re-checks the installed candidate and writes `enable.flag` again) can put R16 back. No `features-off.json` opt-out is written. With Keel Setup's preloader set aside, the bootstrap also logs "Beta safe loader INACTIVE" by itself.

**Where the Keel-build SEST mods go.** The pack's `plugins` folder is a Workshop item, so it is not touched. The three Keel-build DLLs go into `StreamingAssets\MNO-SEST-Keel\plugins`, with a copy of the pack's `plugins\sest_runtime.ini` beside them. The `plugins` level matters: each of the three takes `Directory.GetParent(Assembly.Location).Parent` as its pack, checks that folder's name against an enabled `[LoadOrder]` row (`Policy.PackEnabled`) and RuntimeFixes reads `<pack>\plugins\sest_runtime.ini`. Keel loads the file where it sits (`Assembly.LoadFrom`) and scans mod folders recursively, so the pack is `MNO-SEST-Keel`, an enabled row. A flat layout would make the pack `StreamingAssets`, and all three would switch themselves off. One difference stays: RuntimeFixes' modifier-file check counts only files under its own pack folder, so in this test it finds none, rescans as R16 does when the registry lacks the pack's files, and its log line says none are from "this pack". `MNO-SEST-Keel` goes to the top of the mod list with `MNO-Loader` and `SeaPowerKeel-MNO-Test`, above the pack. Both copies of each mod have the same plugin ids, versions and assembly names, so only one loads: Keel's planner keeps the newest version and, on a tie, the one higher in the mod list; MNO Loader, which runs earlier, offers DLLs in mod-list order and keeps out a second assembly of the same name ("SKIPPED duplicate"). Either way the `MNO-SEST-Keel` copies run and the R16 copies do not.

**Trust line.** Keel binds `[Loading] TrustedPreparers` in `BepInEx\config\dev.sewerlabs.seapowerkeel.cfg` (a BepInEx config: `key = value`, split at the first `=`), and reads it as comma-separated `PreparerId=SHA-256` pairs, ids compared without case, the hash compared with the file's lowercase SHA-256. Step 2 sets `io.github.sest-hobby.mno-loader=<SHA-256 of the installed MNO.Preparer.dll>` and keeps any other pair; step 4 takes out only that pair.

**Mod list.** `usersettings.ini` `[LoadOrder]` is rewritten as R16's `New-IdentifyOrder` does it (same regular expressions, same count check), with the three rows on top, switched on, with `,0` as the Steam id when the list uses the three-field form. Step 4 removes those rows, then compares every other row with the list recorded before step 2: a row whose on/off state changed during the test (Keel's crash window "keep this pack off" writes `usersettings.ini` through `ModList.ApplyPackOff`, and K18 toggles a mod) gets its old state back and is named; rows and `StreamingAssets` folders that came or went are named and left alone (a new local `IdentifyExpanded` folder gets its own line). The whole file is in the step 2 backup.

**Interrupted step 2.** Step 2 records Keel Setup as `pending` (phase `keel-setup-open`) before it opens the window. Step 4 runs Keel Setup's Restore whenever `keel-setup.txt` is there and was not there before step 2, so a step 2 cut off after Install (console closed, Ctrl+C, restart) is still undone. Keel Setup writes `keel-setup.txt` after each of its own steps.

**Other restore details.** When there was no Keel settings file before step 2 (a plain R16 PC), step 4 deletes it, with a copy in `restore-<time>`. R16 Repair leaves both `enable.flag` and `enable.flag.disabled`; step 2 has to replace the older `.disabled` file, so step 4 copies it back from the backup and checks its hash. Every step also refuses while `KeelWatcher` (Keel's crash window, run from the Keel folder) is open, and a file step 4 cannot delete is named and the rest of the restore goes on. Receipts are read as UTF-8, as they are written (Windows PowerShell 5.1 would otherwise read them as ANSI).

**Untrust test (K20).** MNO Loader is FailClosed. Keel's patched pass stops when a FailClosed preparer does not run, so with the trust taken out no plugin from the mod folders starts that session, the claimed DLLs included, with Keel's note naming the pair to add. That is stronger than holding only the claimed DLLs, and the checklist says what to expect.

## Build

```
integration/mno-loader/pc-test/build-pack.sh [output folder] [references folder] [Keel source folder] [patch file]
```

Defaults: `/tmp/claude-0/work/keel-test-pack`, `$SEST_REFERENCES` or `/tmp/claude-0/refs/references`, `$KEEL_SOURCE` or `/tmp/claude-0/keel-src/SeaPowerKeel`, `/mnt/project-files/mno/keel/keel-preparer-hook.patch`. It runs `../build.sh` and `../build-keel-mods.sh` into `<output>/build/`, assembles `<output>/MNO-Keel-PC-Test/` with `pack-manifest.json` and `SHA256SUMS.txt`, and writes `<output>/MNO-Keel-PC-Test.zip` (entries sorted, dated at the repository's HEAD commit) and `<output>/MNO-Keel-PC-Test.zip.sha256.txt`. It runs `tests/Lint-Scripts.ps1` on the pack when `pwsh` is there. Every script checks the pack's files against `pack-manifest.json` before it does anything.

## Tests

```
pwsh -NoProfile -File integration/mno-loader/pc-test/tests/Lint-Scripts.ps1 [folder]
pwsh -NoProfile -File integration/mno-loader/pc-test/tests/SelfTest.ps1 -Pack <output>/MNO-Keel-PC-Test
```

`Lint-Scripts.ps1` parses every `.ps1` with PowerShell's parser and fails on syntax and parameters Windows PowerShell 5.1 does not have (ternary, `??`, `&&`/`||`, `ConvertFrom-Json -AsHashtable`/`-Depth`, `Join-Path` with more than two parts, `-AsByteStream`, `utf8NoBOM` and others), on non-ASCII bytes, and on LF line endings where CRLF is required.

`SelfTest.ps1` builds a fake install under `/tmp/claude-0/work/fakegame` from the captured references: the real `Seapower-Scripts.dll` (ea653e49), BepInEx core, Anchor Chain 1.3.0, the captured Keel Workshop files, the pack's captured `plugins` plus a stand-in `sest_runtime.ini`, a stand-in R16 payload with `enable.flag` and `enable.flag.disabled` as R16 Repair leaves them, BepInEx cache files, no Keel settings file, a Desktop path with a non-ASCII letter, and a `usersettings.ini`. A second fake PC has a Keel settings file with another trusted pair; there step 2 is cut off while Keel Setup is open, and Identify makes a local `IdentifyExpanded` folder and row during the test. It runs the four steps as separate `pwsh` processes, as the owner would, with a stand-in for the KeelSetup window (`Fake-KeelSetup.ps1`, written for this test: it makes the same file changes as Keel Setup's Install and Restore, and contains no Keel code), Keel cloned from the local checkout instead of GitHub, and Keel's `global.json` left out because this machine's SDK is 8.0.1xx. It checks the edits on their own, the refusals (another game build, the game running, step 2 before step 1, Keel Setup closed without Install, a second step 2, a changed pack file), what each step leaves behind, that each Keel-build SEST DLL finds an enabled pack folder and `sest_runtime.ini` the way its own code does (with a flat layout as the negative control), the refusal while KeelWatcher runs, and that after step 4 the game, Workshop and LocalLow folders are byte for byte as before step 1 apart from a named list: the game's own `usersettings.ini` change (checked byte for byte, with the SEST pack row Keel switched off back on), `BepInEx\cache\chainloader_typeloader.dat` (Keel Setup's Restore deletes it; `Fake-KeelSetup.ps1` does the same), `BepInEx\Keel-*.txt` and `BepInEx\cache\Keel-prepared`.

## What is not tested

- Windows and Windows PowerShell 5.1 (the scripts ran on PowerShell 7.7 on Linux; 5.1 compatibility rests on the lint).
- The real `KeelSetup.exe`, a clone from GitHub, Keel's `global.json` SDK pin, the Windows build of Keel (here the build used SDK 8.0.134 on Linux, so the hashes differ from a PC build), and NuGet access for KeelWatcher's .NET Framework reference assemblies.
- Whether the game keeps the three `StreamingAssets` rows where step 2 puts them, and everything in the play test.
