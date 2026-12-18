# GPT-04 | Compatibility and redundancy review

**Review date:** 30 November 2026 (Brisbane). **Baseline:** `0aefbad21f3f2211a18ff94d6eda8cd91daaf41d`, `feature/mno-r16`. Toolkit L was built at `d5bc2795b`; the metadata-only successor is not a new gameplay build. This is a read-only remote source review, not a PC compatibility certification. Proposed branch: `sest-dev/compatibility-review`. No existing source or generated files need to change to accept this report.

## 1. Collection and owner decisions

The current distribution's `LOAD-ORDER.txt` and `REQUIRED-MODS.txt` each contain 219 distinct ten-digit Workshop IDs, with identical sets. The catalogue has 231 records; no active catalogue record is absent from the canonical order. The four deprecated records still in that order are intentionally retained. Do not remove an item on the grounds that its title says OLD, its plugin is held, or another plugin provides similar functionality. Subscription, installed files, enabled folder, admitted assembly, active hooks and data winners are separate states.

The owner has chosen to keep every Required Item, including Keel, both Sensor View items and the ExtendedGuidance support add-on. Current R16 uses the bounded Anchor Chain fork. Keel is an experimental alternative and is not a second simultaneous loader. Await kanalratte's response; do not send another message. The public migration requires the released hook, permissions and PC acceptance. The default game branch 261116 remains a separate capture and support target.

## 2. Overlap register and disposition

| Component / IDs | Classification | Evidence at baseline | Disposition and acceptance |
|---|---|---|---|
| Sensor View 3822119548 / 3838468198 | Duplicate executable, different item contents | Catalogue records identical captured SensorView.dll (dc3976dc), same local.sensorview GUID. Second item also carries presets/QA material. R16 duplicate gate handles byte-identical and same-name assemblies. | Keep both required items. M2/S7: one running plugin, one overlay; record actual loaded source, hash and skip reason. Verify the three add-ons still bind once. Recheck after a DLL update. |
| Rigging 3843688859 and copies in R.A.T.S. clients | Shared dependency | Catalogue records Rigging 1.0.1 (478fcaa8) bundled with Topographic Map and Pop-Out Windows; Sensor Views also carries a copy. | One admitted implementation; keep clients and standalone required item. Test client startup, layers, options and reload. Do not delete author files. |
| Sensor View 3822119548 / R.A.T.S. Sensor Views 3833019654 | Complementary overlapping UI | Manual describes Sensor View 3D beam/seeker/datalink display (]) and R.A.T.S. sensor board, scope, sonar and coverage windows (Ctrl+Insert/PageUp/PageDown and modifiers). | Keep both. Compare on same scenario; check distinct controls, track visibility rules, frame-time, and close/open behavior. Similar subject matter does not imply same feature. |
| Sensor View ExtendedGuidance support 3838469336 / Euromod ExtendedGuidance | Intentionally inactive integration | `AssemblyPolicy.cs` rejects both assembly names before CLR load; the owner's ExtendedGuidance-off profile remains. Older catalogue prose describes an inert add-on. | Keep subscriptions and underlying data. Verify neither assembly starts, including on Keel. Do not re-enable implicitly. The Euromod and accessibility add-ons are distinct and should remain. |
| Keel 3835527459 / Anchor Chain fork / MNO Loader | Mutually exclusive loader paths | Current R16 holds Keel loader/patcher/stub; MNO Loader delegates loading to Keel, links existing policy/adapters, retains compatibility bridges. | Keep R16 until approved Keel route is proven. S7 and separate Keel checklist. After parity, retire only the superseded loader execution path, with rollback retained. Do not remove game API adapters merely because the loader changes. |
| Better TacMap 3768036424 / Contact Log 3819427362 / Group Manager 3818251045 / Topographic Map 3826122523 | Complementary map, contact and grouping tools | Manual/catalogue distinguish contact detail, tactical map features, formation management and terrain/depth display. | Keep. Test shared map/UI state, focus and layer changes; exercise simultaneous use and close/reopen. |
| Contact Log F6/F8 / Topographic Map F6 / Strike Tool F8 | Confirmed default-key collision, mitigated | Manual and SETUP implement conditional disabling of exact Contact Log defaults, preserving user custom settings. Probe can stall the game. | K1-K3: inspect actual settings and confirm intended window only. Retain current fix until replacement upstream is verified. Radio conflict remains hypothetical; no Radio-titled entry is present in this baseline catalogue. Test actual installed config if present. |
| Pop-Out Windows 3826396311 / MNO pop-out bridges | Provider plus integration | Manual describes bridges and F8 optional pop-out; StrikePopOut is default off after earlier second-monitor failure. | Keep provider. Do not enable optional F8 pop-out by default. Compare native/provider capability before retiring each MNO bridge. |
| Combat Cost Tracker 3807187341 / MNO cost reporting | Provider plus extension | MNO adds cost catalog coverage, campaign totals and service context; F11 differs by scene. | Keep both. Verify per-mission and cumulative totals, unknown-price handling and no double accounting. Do not equate USD estimates with campaign credits. |
| Identify Expanded 3790594162 / retired local duplicate | Existing cleanup path | Manual records moving the local copy out of the game folder; MNO redirects settings/audio. | Keep Workshop item. Verify one loaded assembly, persistence and no accidental removal of user settings. |
| Coordinated Strike Tool 3806686336 / Auto Time-on-Target 3789793270 | Already resolved functional duplication | Auto Time-on-Target is unsubscribed in catalogue and absent from both generated lists. | No action. Retain current strike provider and MNO integration. Do not re-add retired item through sync. |
| Flight Deck Ops 3373960386 / Air Deck Operations Upgrade - Nimitz 3461091581 / related carrier packs | Data and deck geometry overlap | Required list marks both as supplying a mission unit. Catalogue warns that Nimitz upgrade may be an application of FDO, not a competitor. | Keep. Use current provider/asset graph, per-variant deck checks and carrier mission tests before considering substitution. |
| Four deprecated items: 3499239964, 3403661005, 3373356293, 3378409795 | Still load-bearing | Required-list reasons: mission unit, model, mission unit, in-use hull variant respectively. Catalogue records specific legacy dependencies. | Keep; no replacement solely on title or perceived age. |

## 3. Priority data finding: deprecated E-7A sensor definitions

The catalogue already warned on 13 November that the deprecated E-7A item supplies a broad, older `systems/sensors.ini`. It also supplies `E7A_Wedgetail`, which multiple campaigns require. This is a data-section overlap problem, not a reason to remove the aircraft.

I fetched and compared these three exact text paths at the pinned commit:

- `mods-source/3499239964/systems/sensors.ini`
- `mods-source/_vanilla/original/systems/sensors.ini`
- `integration/dist/SEST_Integration/systems/sensors.ini`

Method: group by case-folded section names; collect nonblank non-comment assignment lines; normalise whitespace around the first equals sign; compare sorted line multisets. Count missing keys separately by case-folded name. Section counts are 351, 573 and 17 respectively; 288 sections are shared by the E-7A and vanilla files. 242 shared sections have different assignment-line multisets; 121 shared sections lack at least one key present in the vanilla export. Of the 242 differing shared sections, 240 are not defined in MNO's consolidated sensor file.

These figures are *candidate differences*, not the number of effective wrong sensor definitions. Inline comments and formatting can affect the comparison, and other Workshop items can win the same sections. The vanilla export may differ from the live beta. The result does not supersede the older catalogue's effective-winner count of 220 or establish gameplay defects.

**Suggested work for Claude:** extend the existing section-aware `tools/check_mod_conflicts.py` analysis (or use a separate report-only invocation) to enumerate current winners across every enabled provider for these candidate sections. Separate exact copies, intended changes, stale inherited sections, unknown provenance and genuinely missing fields. Compare against the appropriate captured game branch. Do not overwrite distinct mod-specific definitions, restore all vanilla blindly, or remove the E-7A. If a repair is justified, request permission as appropriate, implement in the existing collection-fixes builder, add regression fixtures and test the aircraft and representative affected game sensors. Core-file implementation is Claude's responsibility; no changes are proposed for Toolkit L before its test.

## 4. Compatibility adapter retirement criteria

Keel replaces the execution/scheduling layer, not the gameplay or compatibility layer. `integration/mno-loader/README.md` reports 15 adapted hashes, 8 startup holds, 4 BepInEx-only pins and a nested entry, with overlap producing 27 claims. These are build-specific counts, not an immutable requirement. The current R16 fork has three Keel-specific holds that are deliberately excluded from the Keel preparer claims. Its duplicate gate keys on assembly name and checks source digest, not merely file name. The first accepted copy can prevent a second from loading even if the first later fails: treat this as a testable policy, not a justification for automatic fallback.

For each upstream adapter, require all of the following before retirement:

1. Fresh source and native-game SHA-256 capture, including all companions and actual Workshop metadata.
2. Evidence that the upstream author repaired the exact old target or that native behavior is now equivalent. A version change alone is not proof.
3. Existing managed/fixture checks, changed-audit tests, no duplicate/hook registrations and full dependency/alias/pack gates.
4. PC comparison on identical scenario/save and supported game build; check visible behavior and error log, not merely successful load. Keep an explicit safe disposition for the old hash, new reviewed hash and unknown hashes.
5. Permission/credits reconciliation and documented rollback. Keep old receipts for repair support.

Priority: DCM map bridge when Bungalow ships a compatible build; Osprey mechanics/Deck Ops and Euromod adapters as upstream updates arrive; Topography correction only after author-approved fix or native equivalent; Identify data path and pop-out bridges only if upstream features preserve MNO's persistence and UI behavior. No adapter can be marked redundant at this baseline based solely on the review.

## 5. Policy and documentation drift

The catalogue is partly chronological. Its Keel, second Sensor View and ExtendedGuidance add-on entries still recommend unsubscribing, which conflicts with the owner's later keep-all decision. The manual compatibility table still says DCM 1.0.2 and Group Manager 0.2.22, while the R16 beta README records DCM 1.0.4 and Group Manager 0.2.23. It describes DCM as adapted in memory; the actual loader caches a private adapted copy. GPT-06 already flagged this wording and the Topography licence statement. The permission and manual edits should be coordinated with Claude's next approved build, not applied to generated files by hand.

Keep historical notes but mark current decisions distinctly. Suggested current-state vocabulary: required subscription; enabled folder; admitted unchanged; admitted adapted; duplicate skipped; held by policy; incompatible; unverified; retired. Include exact capture date and loader profile for any admission claim.

## 6. Acceptance / next actions

- Toolkit L: keep existing owner card as authority; use S7, M2, K1-K3, V1 and L1 for loader and UI checks. Check current runtime bridge behavior, not stale R15 results. Do not mix captures or loader paths.
- Keel pack: keep its separate checklist. Verify ExtendedGuidance and its add-on remain held, one Rigging/Sensor View copy loads, MNO adapters retain their audit, and original loaders do not run. Test unknown-hash and same-name collision cases, and capture reports after reload. No follow-up to kanalratte pending reply.
- Data: investigate the E-7A section candidates using existing tools and current capture. Retain all four deprecated items unless a complete dependency substitution is proven and approved.
- Existing tools already cover load order, dependencies, aliases, conflict reports, fidelity and combat costs. A second general-purpose checker would duplicate useful existing coverage; this package intentionally contains a review and implementation spec rather than another automated gate. If a missing test emerges, make it targeted and advisory until validated.
- Before public posting: reconcile permissions, default-branch support and Keel approval separately from this review. Never use Upload-PC.cmd from a session.

## Scope and limitations

No GitHub branch was created, nothing was pushed, no repository files were modified, and no mod was removed. The review used source and manifest records fetched at the pinned commit; it did not run a complete checkout, inspect the latest PC binary files or execute gameplay. Captured duplicate hashes are catalogue evidence, not a fresh measurement of the user's installation. Local GPT-06 and GPT-02 commits are not included in the GitHub baseline. The E-7A analysis is a limited three-file comparison, not a full resolver. Exact user hotkeys and current performance remain PC questions. All retirement and migration proposals require owner approval and Claude's integration/testing.
