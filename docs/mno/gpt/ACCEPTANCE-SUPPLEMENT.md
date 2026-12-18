# MNO R16 — independent acceptance supplement (GPT-05)

30 November 2026, Brisbane. Proposed documentation-only addition: `docs/mno/gpt/ACCEPTANCE-SUPPLEMENT.md` on `sest-dev/acceptance-matrix`. No existing files are to be edited by this package.

## Scope and provenance

- Repository: `SEST-HOBBY/Seapower-mods`; source baseline `0aefbad21f3f2211a18ff94d6eda8cd91daaf41d`.
- Toolkit L was built at `d5bc2795b51fc73e129ce681722f29da2d4297c6`. Claude reports the subsequent commit changes release records and tooling only, and does not require a new gameplay toolkit. The extracted toolkit must identify its own actual build commit, not be relabelled as 0aefbad21.
- Game: 0.9.3 Build 261123 public beta; game DLL SHA-256 begins `ea653e49`; DCM 1.0.4; canonical manifest 4,897 files; beta archive SHA-256 begins `e4fa2f04`; beta runtime begins `2c97fc87`.
- Workshop capture: `SEST-Workshop-Capture-20261129-144345.zip`; reference capture: `SEST-Beta-References-20261129-144456-6c6d22.zip` (Brisbane time).
- Claude reports 574 tools tests, all gates passing and strict release consistency at zero errors/advisories. This supplement has not rerun those tests or launched Sea Power.
- The owner's separate like-for-like test card is the controlling gameplay checklist. It was not available to this review, so its S1–S6, P1–P3, H1 and M10–M17 are preserved as references, not reconstructed from guesses. The repository's README-FIRST has a different numbering scheme (P/G/I/W/M), which must not be conflated with the owner card. The rows below supplement, not replace, either existing checklist. Claude should map or deduplicate them before issue.

## Order of work

1. Run Toolkit L using Claude's existing instructions, with the ordinary R16 fork loader. Stop at a Prepare-PC dependency/hash failure; capture updated Workshop data and DLLs if requested. Do not bypass gates.
2. Record the actual toolkit receipt, installed game DLL hash, active loader path, Workshop set, runtime and logs. Run the owner card. Use the supplemental rows below for recent changes and ambiguities not already covered.
3. Run the VSync comparison on the same save/scenario and capture both results. Do not mix loader changes with performance settings changes.
4. Quit and collect the existing R16 repair-results ZIP plus completed notes. Retest fixes against the exact replacement build; unchanged prior results are reference only unless Claude establishes a justified equivalence.
5. Only run the separate Keel pack when instructed, following its own K1–K20 and restore procedure. No ordinary R16 SETUP/Repair during the Keel installation. Keep logs and notes separate. A locally patched Keel result is not acceptance of an upstream released Keel hook.
6. Public posting remains held for owner approval, permissions and a supported default-branch profile, and the released Keel hook/PC path as agreed. No automatic upload.

## Supplemental rows (QA IDs deliberately independent)

All rows are initially NOT TRIED. Record PASS, FAIL, NOT TRIED, BLOCKED, or N/A with reason. Use ACCEPTED EXCEPTION only if the owner explicitly accepts an identified limitation and the scope/build is recorded. Do not use it for unexplained errors.

| ID | Check | Action and observable result | Evidence / disposition |
|---|---|---|---|
| QA-01 | Build identity and exclusive loader | Complete Prepare-PC and SETUP; record full manifest verification, enable status, exact toolkit commit and game DLL hash. Main-menu startup uses one intended loader, no unexpected duplicate runtime or companion plugins. | Receipt, SETUP transcript, BepInEx log. Stop on mismatch. |
| QA-02 | GCO commission screen | Start fresh Blue and Red sessions; inspect portraits, traits, navy choices, awards and selected commander. Navigate back/reopen; confirm choice and corresponding UI are coherent, no duplicate campaign entry. | Two screenshots and notes, no assumption that each navy has unique portrait or complete coverage. |
| QA-03 | GCO northern bounds | Exercise the existing G6 probe on a disposable world. Pan/zoom above 81N towards 89N, test a polar route and ice overlay, save/reopen. Confirm no map seam, invalid positions, or unexpected freeze. Record campaign and battle rules separately; do not assume the two ice behaviours are identical. | Coordinates, before/after screenshots, save/reload outcome and log. |
| QA-04 | Generated GCO briefing | Open two successive generated GCO battles; verify card, creator/licence, chart, own-group markers, locator and scale; no previous battle's image/chart persists. A missing eligible photo may legitimately fall back to a credited navy photo or the DCM order only. | Both screenshots and log. Do not apply GCO-specific expectations to Northern Flank or another campaign unless explicitly supported. |
| QA-05 | MV-22 hover/deck behaviour | Use Claude's designated MV-22 probe on 261123; compare hover/transition and deck behaviour to the expected game/mod controls. Record unusual movement, UI, animation or failure to return. | Short recording or observations; relevant adapter log. |
| QA-06 | F6 dispatch | In the same battle, with the map available, press F6 once and repeat to close/toggle if applicable. Observe all UI actions and log output. Topographic Map should respond according to its active binding; no unintended Contact Log window or second action. | Actual installed binding, observed panels, whether Contact Log settings existed before SETUP. |
| QA-07 | F8 dispatch and Radio | In a paused test battle, open and close the Coordinated Strike planner using F8 if configured. Check whether Radio opens or receives input as well; do not commit a strike. Repeat using each panel's own UI control, then with a focused text input. Confirm one intended action per binding and no accidental probe/stall. | Actual installed bindings, panel names and logs. Radio/F8 conflict is a hypothesis, not confirmed. If Radio is absent record N/A. |
| QA-08 | Other UI keys and pop-outs | F11 in campaign and battle; Ctrl+F9 only if the existing Quick Load remap applies (use a disposable save); Sensor View toggle once; open Contacts via button; repeat relevant hotkeys on main and pop-out displays where available. | Record monitor/focus, custom bindings and unexpected panel opens. Do not override user-defined keys automatically. |
| QA-09 | Stutter / VSync comparison | Same save, camera position/path, time acceleration, weather/ice layers, resolution, graphics settings, loader, mod set and display. Run matched intervals with VSync on and off; repeat in reverse order if practical. Let initial loading settle. No other intentional changes. | Record VSync, refresh rate, duration, FPS/frame-time data if available, visible hitches and log bursts. No invented performance thresholds; owner/Claude decide acceptability. |
| QA-10 | Persistence and return | Use a copied R15 save for G2; retain date, force state and service ribbons, then complete a disposable R16 battle and return/reload. Check no unrelated save changes and no duplicate awards. | Save identifier, before/after observations, log. Never overwrite the only copy. |
| QA-11 | Startup and error triage | Inspect the whole log after normal quit. Differentiate loader holds, expected upstream skips, exceptions and fixture-only warnings. Check that normal game and companion activation match the selected profile. | Full log, not only error-line extracts. Unexplained SEST/adapted-plugin errors fail; known skips require explicit disposition. |
| QA-12 | Keel parity (separate session) | Run K1–K20 against the separate Keel test pack when authorised; compare QA-02–09 against ordinary R16 using like-for-like settings. Restore R16 via the documented script and check startup. | Separate Keel report, results ZIP, restoration evidence. Blocked pending upstream/owner instructions; never claim shipped Keel acceptance from the patched test. |

## Hotkey finding: avoid duplicate fixes

`docs/mno/manual/MNO-MANUAL.md` section 5.11 and `integration/campaign/setup/sest-setup.ps1` already document and implement the Contact Log default conflict: F6 opens its window and F8 runs its diagnostic probe. SETUP clears only exact default `ToggleWindow` and `RunProbe` bindings if the config exists, keeps custom values, and preserves a `.sest-ui-keys.bak` backup. If the settings file has not been created, the documented procedure is to start and quit Sea Power then repeat SETUP. Topographic Map F6 and Coordinated Strike F8 are documented; the exact Radio binding and any additional SEST F6 handler were not verified. Test actual configuration first. Do not add another blanket F6/F8 rewrite or change core SETUP here.

Optional read-only diagnostic after quitting the game (Windows PowerShell, adjust `$g` for a custom installation):

```powershell
$g = "${env:ProgramFiles(x86)}\Steam\steamapps\common\Sea Power"
Get-ChildItem -LiteralPath "$g\BepInEx\config" -File -Filter '*.cfg' |
  Select-String -Pattern '^\s*(?!#)[^=]+\s*=\s*(?:.*\bF6\b|.*\bF8\b)' |
  Select-Object Path, LineNumber, Line
```

This only finds matching text in BepInEx configs, including potentially unrelated values. It does not discover compiled defaults, bindings stored in other files, chords/focus semantics or active listeners. Inspect only relevant lines and redact personal values before sharing. The actual gameplay checks remain necessary.

## Evidence ledger template (copy per run)

```text
Run date/time (timezone):
Toolkit filename and receipt release_commit:
Release records source commit:
Game build / full Seapower-Scripts.dll SHA-256:
Workshop/reference capture IDs:
Loader: R16 fork / local Keel test / released Keel (one only)
Runtime/Contacts/Identify identities or receipt:
Setup verification count and enable result:
Scenario/save (copy):
Graphics, resolution, display, refresh rate, VSync:
Owner card S1-S6, P1-P3, H1, M10-M17: attach completed original
QA-01...QA-12: ID | status | observation | evidence filename | exception/next action
Known upstream skips actually observed:
Capture ZIP name and SHA-256:
```

## Release gates and acceptance rule

| Gate | Required evidence | Current state |
|---|---|---|
| Source/build record | Strict release consistency and full-dist verification on current candidate checkout; historical Toolkit L receipt remains d5bc2795b | Claude reports strict clean and all gates passing; independent execution pending |
| Ordinary beta gameplay | Original owner card, mapped supplemental rows, same toolkit/game/dependency identities, no unexplained SEST errors | Pending owner PC run |
| Migration/rollback | Successful relevant recovery test and restore, with actual Windows logs | Pending |
| Default public release support | Separate main-branch capture and validated compatible profile | Blocked on capture |
| Keel released path | Upstream released preparer hook, reviewed permissions, fresh released-path acceptance; local test is separate evidence | Blocked |
| Rights and publication | Required permissions or removal, credits, owner approval and owner-operated posting | Pending |

Source references at the pinned commit: `docs/releases/20261107/README-FIRST.txt`, `release-sources.json`, `upload-manifest.json`, `validation.json`; `docs/mno/manual/MNO-MANUAL.md` section 5.11; `integration/campaign/setup/sest-setup.ps1`; `integration/mno-loader/pc-test/PLAYTEST-CHECKLIST-KEEL.txt`; `tools/check_release_consistency.py`. User-supplied Claude status provides the separate owner-card identifiers and current Keel/PC blockers. No author contact, branch creation, push, merge, PC changes or publication performed.
