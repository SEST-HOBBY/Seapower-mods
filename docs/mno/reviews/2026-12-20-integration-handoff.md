# MNO 1.2 → next maintenance update: integration handoff

20 December 2026. Current Steam release is 1.2 (19 December), not 1.2.1. The owner wants a focused compatibility update, not a second independent toolkit. Continue the existing development and release process, reconciling any private Claude changes first.

## 1. Source and publication state

- Repository: SEST-HOBBY/Seapower-mods. Live default/release branch `feature/mno-r16` at `8f4bbde9f4512559476cf40144d2950d989f112c` when checked.
- Live documentation commits: `59796e0a5` (1.2 README, feature list, manual, playtest guide), `8f4bbde9f` (Pacific portrait versus full-campaign distinction and generated load-order instructions). Already published to GitHub; do not repeat. Standard profile's 229 entries are unchanged (227 Workshop dependencies + MNO Loader + MNO).
- Pending development branch: local `maintenance/release-followup` through `412e9514e` before this handoff. It merges the above live docs and includes PR 81's three commits plus targeted maintenance:
  - `c0293c5f`: validate retired/current Workshop IDs and corrected history-rewritten CI baseline (`fab5dff0`).
  - `55b57065`, `6f31f6ea`, `0638bf40`, `dda62b55`: manual, runtime/profile instructions, briefing manifest and profile generation. Later merge reconciled the docs.
  - `a53fd961f`: hash-specific AAR 0.8.6 adapter, exact nested native-type lookup and duplicate notices differentiating identical and differing images. No changes to the duplicate selection algorithm.
  - `c147e34e2`: opt-in test profiles, capture hash preflight, offline Keel Prepare checks.
  - `9bb279e42`: edition builder includes optional profile/readme files, explicitly no author DLLs or Required Item changes.
- PR 81 still open at `e5281adc8`; its CI run 50481090819 failed. README changes superseded on default. Reconcile the release-gate and manifest fixes with the candidate; don't merge PR 81 blindly or assume failed checks are green. Older clean-build checks passed several gates, but inventory drift remained and the all-tools test run was incomplete; redo full CI on accepted source/input capture. Do not disable genuine gates.
- Steam IDs: MNO **3849057685**, MNO Loader **3857664985**, Keel **3835527459**, collection **3812390790**. Retain both existing items. No new Steam publication was made. Do not repeat the old publishing transaction. No version bump beyond 1.2 has been approved.
- Networked sensing, CEC/ExtendedGuidance remain Claude's existing separate work. GSCO separate. The conditional unit-rule branch remains isolated pending runtime/game acceptance (see older independent review).

## 2. P0: USA GCO first battle fails to load

Owner's 20 Dec 02:42 capture: `MNO-GCO-Error-20261220-024213.zip`, same-session Player.log, Keel report/log and saved load order. Build 0.9.3-261216b, MNO 1.2 published Loader, DCM 1.0.6, USA new GCO world career. First generated battle 1506 failed during scene loading; MNO sea ice waited 60 s and reported IsLoadingDone false. Owner removed experimental Ghost Shark XXL afterwards.

Evidence in Player.log lines 822–840:
- Last named aircraft: `usn_hh-60h`; cruise range implies anomalous SFC; range, drag and thrust disagree (warning, not by itself a demonstrated cause).
- Exception `NullReferenceException` at `SeaPower.SpeedState.UpdateMachLimit(ObjectBase)` **[0x0001c]**, then `Update → Apply → SetSpeedCommand → Aircraft.setTelegraph → SceneCreator.initAircraft.MoveNext`.
- Inspected matching beta native image (module ID 7da4c45c275744ce89cf877006fe8545; SHA-256 adc9a5677d2b3cda087e66e38050e65daed14445d2b37b533f5f9937e90f8a74): IL_0011 loads `AircraftParameters._machLimitCurve`; IL_001c calls `AnimationCurve.Evaluate`. This strongly implicates a null curve rather than a generic missing parameter. The previous named HH-60H is leading suspect, not proven to be the actual object of the call. Its checked-in definition from US Naval Aviation is `UnitType=Helicopter`; like stock SH-3H it does not define a fixed-wing MachLimit. Native `SimpleAircraftParameters.LoadTypeSpecific` populates the Mach curve; the inspected helicopter-specific override does not. Check exact runtime type and full initialization path before proposing a fix. Do not invent aircraft physics data or silence arbitrary NREs.
- No AAR, True Squadron, Reefwatch or XXL plugin ran in this failed session. The prior suggestion that AAR could be responsible was superseded by logs. DCM Ground 2.7.1 and DCM Buildings 0.9.2 ran, as did Pacific 2027 fork. Saved list has Extras ticked, but Keel says Extras GONE and no Extras DLL ran; data activation is not established. MALD-N standalone ran once. The actual Construction DLL hash equals the previous reviewed 0f0664e2… (even though Steam displayed a newer update timestamp). Re-capture text/data and DLL if Steam changes before test.
- Pacific fork reported 12 missing direct native members and forcibly placed its own balance files first for 290 overlapping files, including MNO and other mods. This is a separate precedence risk, not proof of crash cause.
- Construction auto-generated 2,412 installations (including power-grid elements) in the new save, and saved a large building/installation payload. Different from a baseline; do not assume startup success implies campaign acceptance.

**Next PC test:** Keep failed save and, if available, generated battle file (copy only). Load ordinary MNO profile; turn off both DCM extensions and Pacific main/Extras, ensure AAR/KC-10/Reefwatch/XXL off. Use a fresh USA disposable save and try first battle; if a new procedure produces a different battle, absence of error is only a weak negative. Test a minimal airborne HH-60H and stock helicopter scenario separately on the same beta and on default if relevant, verify generated unit/type and parameters, and collect logs from same completed session. If reproducible in clean native game with stock helicopter, report upstream with minimal test and precise version. If only MNO/mod profile, identify actual winning files and runtime patches. A narrowly scoped diagnostic or guard requires clear proof, no fixed-wing regression and PC acceptance. Restore the user's normal profile only after recording results; no changes to existing saves.

## 3. Pacific portraits: success and caveat

**Confirmed:** Player.log 716–718 imports 58/133 eligible Pacific portraits in GCO world, northern flank and northern sea route (US +7, PLA +19, JMSDF +8, Soviet +5, RAN +3, ROK +6, ROC +6, Philippines +4). 18 of DCM's 86 excluded per existing filter. The successful import proves the assembled portrait reader works when fork loaded, not that the combined campaign profile is accepted.

The main Workshop item 3820272150 contains the portraits. Extras 3855294021 is an upstream Required Item for playing the full Pacific campaign, not a portrait-file dependency. Steam may download it. Existing permission covers read-in-place while the main assembly is loaded; no redistribution. For a portrait-only experiment in GCO, leave Extras disabled, but verify fork actually loads. The failed battle's saved tick and actual plugin report are inconsistent; do not use it to certify Extras-disabled gameplay. Prefer author-approved portrait-only asset access or an author-maintained portrait package independent of campaign DLL, after clarification. Do not bypass permission or global balance precedence. Keep it optional; no change to baseline.

## 4. Optional integration progress (not gameplay accepted)

| Item | Current state | Next step |
|---|---|---|
| AAR Keel 3852242240 0.8.6 | Adapted exact image 8fc8bde2… to beta's optional string warning signature; verified audit aar-warning=1, locations=3; adapted direct native references resolve. | Validate one controller at a time, UI, fuel changes, cancellation, reload. Reconcile MNO's 168 existing native AAR aircraft, not reimplement. 99 common aircraft; four tanker/receiver system disagreements identified in review. |
| True Squadron KC-10A 3855851148 0.2.12 | Exact direct native and layout checks pass, Prepare Unchanged. Requires Keel AAR 0.8.6+. | Only after AAR, verify stock KC-10 roster, independent extender, visuals, reload. |
| Reefwatch 3854802645 alpha | Both DLLs pass direct native/layout and Prepare Unchanged. | Author sample scenarios, editor and persistence first; GCO economy/catalogue integration only after accepted. |
| DCM Ground 3847479552 | Pass static, Prepare Unchanged; plugin ran in failed combined test. | Independent fresh GCO and economy/map/reload/battle. |
| DCM Construction 3849094699 | Pass static, Prepare Unchanged; plugin ran, same exact DLL as review during failure. | Baseline, extension with no generation, then pre-generated fresh copy. Capture new non-DLL data, measure FPS/load time/save size and budget/queues. Combine only after isolated passes. |
| Extras | Static direct refs pass. Standalone MALD-N and Extras DLL differ, same plugin identity; portions of aircraft loadouts already supplied by MNO. | Author instructs disabling overlapping standalone items and alternate F-35C loadouts. Don't remove dependencies silently; verify data precedence, exactly one plugin, campaign compatibility. |
| RAN Ghost Shark XL + Echidna | Confirmed existing XL 0.6.13, Echidna 0.2.26 running. | Preserve, no reimplementation. |
| XXL 3854800081 | Owner removed. Requires matching experimental XL based on 0.6.14, modified shared bridge; current normal XL is not proof. | Defer until author supplies matching tested bridge. |
| Flotilla | External app, not a game mod. | Isolated PC test installation only. |

Six opt-in profiles (AAR, AAR KC10, Reefwatch, DCM Ground, Construction, Both) preserve the standard order, dependencies and no new required items. Actual patch modifies the edition builder, adds profile generator and manifest, and retains separate private local-loader test route. MNO Loader binary package uses combined November 30 pinned Unity/BepInEx and Dec 20 native references; not a complete same-session set. No author binaries or game DLLs tracked. Beta only verified offline; default 261116 remains open.

## 5. Release acceptance and carry-forward

1. P0 scene-loading diagnosis first; baseline first battle, return to GCO, save/reload. Optional flags don't justify an unverified global fix.
2. Reconcile the user's current PC Workshop state and any Claude work not pushed (especially networked sensing). Inspect latest author changes and dependency/permission tracker, retain original attribution.
3. Verify source and package tests; previous focused reports are evidence, not a full CI pass. New profile tests (8), original load-order tests (6), edition preview test (1) passed; earlier optional AAR/other plugin tests and loader source-contract checks passed. The deployed current Steam Loader has 40 claims; candidate has 41, requiring normal Keel trust after update.
4. Rebuild full portable edition and companion Loader from approved source with current verified capture, refresh proper manifests, run strict CI and PC acceptance on supported builds. Keep current existing item IDs and preserve user saves. The earlier green-update ZIP is a **delta/companion candidate**, not a complete MNO upload folder. Do not upload its two-file MNO overlay as an entire Workshop item. No assumed new Required Items.
5. Owner decides Steam publication and version. Suggested 1.2.1 is provisional. Keep current 1.2 public until acceptance.

## 6. Further reviews to carry forward without duplication

- F11 cost audit: see separate 19 Dec review and research handoff (52 flagged rows, model/source gaps, no unjustified estimates). Reconcile PR79 and existing Claude work before changing costs.
- Gallery reference shortlist and outstanding candidate research: separate review; no generated images or unlicensed copying.
- Conditional unit rules: stale offline patches can override subsequent explicit false/new magazine; runtime conditional evaluation proposal and fixtures exist, game acceptance outstanding. Do not merge experimental branch by accident.
- Original Claude work list remains authoritative for other P1/P2 tasks: editor default date/map, save/mission regression, startup cache, UI clipping, weather, permission recount, cost/stat fixes. Networked sensing and GSCO remain separate. Avoid reimplementing completed refuelling, current portrait import, loadout merge, MALD integration, per-DLL timing or duplicate gate.

Private evidence can be supplied by owner if needed: the original GCO log ZIP and 00:07 optional capture. Do not commit raw Player/Keel logs, personal installation paths, game or author binaries.
