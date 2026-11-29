# MNO R16 — release consistency handoff

**Date:** 30 November 2026 (AEST)  
**Baseline inspected:** `d5bc2795b51fc73e129ce681722f29da2d4297c6`  
**Proposed branch:** `sest-dev/release-consistency`  
**Status:** new standalone tool and isolated fixtures; not committed or pushed; exact checkout run pending.

## Scope and ownership

Only three new source/documentation files are supplied:

- `tools/check_release_consistency.py`
- `tools/tests/test_release_consistency.py`
- `docs/mno/gpt/RELEASE-CONSISTENCY.md`

No generated manifests, core sources, Workshop captures, candidate files, installers, release branches or author materials are modified. Claude remains the sole writer of the existing release generators and records. The new checker has no dependencies beyond Python 3, uses no network, makes no Git or game calls, and writes no files. It does not change an acceptance or publication decision.

## Confirmed baseline evidence

The values below were inspected through the GitHub connector at the exact commit. They are not the output of a full local checkout execution.

| Evidence | Current baseline | Stale or different statement |
|---|---|---|
| Candidate beta runtime | `2c97fc876e9345b7c7f7abd61ca903b127bb0c21b32d8e95b435c18d5e91793f` | Embedded release validation: `d5eb4c5e41fc9276a80e3eab766a0445029906baad391207d32854cdab8b2728` |
| Original distribution runtime | `7ba6d6d9c58b6c3db31d731e951ed7ea3979925bdff054c9b92482dbe69c9986` | This is correct in `upload.runtime_sha256`; **do not substitute the beta hash**. It matches the canonical `plugins/SEST.RuntimeFixes.dll` manifest entry and candidate `original_runtime_sha256`. |
| Original distribution UI | `6db6de221336fc46a7e85d1aec37e1ff202b1f6872ff2af29b2ec76e530baaff` | Correct in `upload.ui_sha256`; it is not the beta UI. |
| Beta UI | `a695cb116dc97076522cbdb1649d83eafd68307841dfa641c8340c2aef8933e0` | Embedded release validation: `997cecea5cc4249af19d62fe72966fca1f4d3400da437b053291a7675316c558` |
| Beta archive | `e4fa2f041ad5d2e68d7d30a23aa9da6f69c8676b9e6a6e596e0f231c6cbb9478` | Release `beta_package_sha256` and active R16 `package`: `e9240e7eeb99eb6171c96a52516f1d0a6f56353b9da461325f03337f5e7c7951` |
| Managed/fixture result groups | 28, all exit 0 | Embedded and active R16 summary: 24 |
| Canonical upload | 4,897 entries; no case-insensitive duplicates or invalid hash/size records found | `validation.canonical_upload.file_count`: 4,623; README and active R16 count already updated to 4,897 |
| Generated GCO catalogue | 1,675 | `validation.world.catalogue`: 1,668 |
| DCM current documented version and pin | 1.0.4, `b816459dba7fb76b56460006aeabd4e5cce0fe930f8025a72b040af039d07c25`; WorldStorms pin agrees | `upload.code_follow_up_capture` and active validation: 1.0.2 |
| Workshop data capture claim | README-FIRST and latest imported-capture commit identify 29 Nov 14:43 Brisbane | Upload metadata names `SEST-Workshop-Capture-20261124-235336.zip`; exact latest ZIP filename and hash require the owner's capture receipt. |

All three beta-support archive copies share the same Git blob ID `842d0049b9a3beee338a8a80b3867668737b3502` (1,525,248 bytes); all three support manifests share `83eb30d4d24846e4f5d4889ef74bac716730ffb9`. The canonical upload entry and support manifest agree on archive SHA-256. The support manifest's 23 listed members include the five candidate DLLs and candidate validation/build records. The connector does not provide binary contents to this session; this is metadata verification, not an independent archive extraction or hash of the actual bytes.

The candidate validation's `assembly-preload-policy-and-identify-geometry` group includes a Mono class-library/native Unity call warning, although the group exits zero. The checker reports groups containing these warning strings as facts, not as proof of failure or proof of gameplay success. Classification belongs in the existing QA process.

## Run on the actual checkout

After owner approval, cut a neutral branch from the current agreed R16 head, and copy the three new files to their corresponding repository paths. No push unless the owner explicitly authorises it. If Arctic changes have been integrated, rebase the work on the new agreed head, not an unreviewed thread.

From the root of that checkout:

```powershell
python tools/check_release_consistency.py
python -m unittest discover -s tools/tests -p 'test_release_consistency.py' -v
```

Default mode reports metadata drift without failing the existing automatic checker chain. Missing/corrupt payload evidence still fails. This was fixture-tested; run it on d5bc2795b before merging or wiring into an automatic gate. If a real checkout exposes a false positive, correct or narrowly document it rather than hiding integrity failures.

Final release mode, after Claude regenerates the release records:

```powershell
python tools/check_release_consistency.py --strict --full-dist
```

Optional exact capture name from the owner's capture receipt (do not invent seconds):

```powershell
python tools/check_release_consistency.py --strict --full-dist --expected-capture $captureName
```

Optional toolkit receipt match, after extracting the toolkit built from the release commit:

```powershell
python tools/check_release_consistency.py --strict --full-dist --toolkit $toolkitFolder --expected-commit $releaseCommit
```

`--toolkit` checks SOURCE-RECEIPT.json only; it does not authenticate the toolkit's files, verify the Git bundle, or run SETUP. Keep existing toolkit-integrity, Git bundle, package, source-pairing, and owner PC gates. The tool's `--full-dist` checks the complete canonical file set and hashes every file. Default mode hashes the two original plugins, support manifest/archive and generated main GCO campaign, the candidate DLLs and all archive members/mirrors. It does not duplicate the compile-time source hash and companion metadata checks already in `package.py`.

`--json` emits a deterministic machine-readable report to stdout. For a saved report, redirect stdout outside the working tree. `--root` selects a different checkout. This version recognises R16 only; other revisions are reported as skipped by default and fail strict mode, not silently certified.

Exit codes: 0 = no integrity errors (advisories allowed by default); 1 = strict mode unresolved advisory or unsupported release; 2 = missing, malformed or conflicting integrity evidence. Strict mode is **not** gameplay/permission acceptance.

## Integration specification for Claude

The first fix is to refresh the *active* metadata from authoritative artifacts, not simply edit hashes in a JSON document.

| Record | Generator input and intended handling |
|---|---|
| Upload `files` and `file_count` | Existing `refresh_upload_manifest.py` from `integration/dist/SEST_Integration` (retain current behaviour). |
| Upload `runtime_sha256`, `ui_sha256` | Original distribution plugins in `plugins/`, not beta replacements. Preserve these semantics for the Windows installer. Document them, and if adding a new structured beta payload object, do so additively and check all existing consumers. |
| Beta payload | Candidate receipt `files`, candidate validation `tested_files`, support manifest `files` and actual package bytes must agree. Do not copy data from an earlier release summary. Keep Keel build receipts separate. |
| Active release `revision`, `target_game_sha256`, `beta_package_sha256`, `managed_and_installer` | Current candidate and packaged support receipts; replace the embedded candidate test report as a whole. |
| Active R16 sub-record | Derive the revision, test-group status map, archive hash and canonical count from current records. Update DCM version and code-pin description from the reviewed DCM capture; preserve limitations and distinguish older snapshots. |
| Canonical summary | Derive count from current upload manifest; distinguish a successful on-disk hash check from a planned PC step, and do not invent a new `VerifyOnly` success. |
| World counts | Derive directly from generated main GCO campaign JSON (bases, forces, patrols, catalogue, ranks). Avoid hard-coded 1,675 or 4,897 so future changes can be verified. Do not merge counts from Northern Flank and GCO. |
| Capture provenance | Record the exact imported Workshop capture ZIP, SHA-256 (where actually captured), local timestamp and capture/import commit separately from the native-reference capture. Current README title is a claim, not a substitute for archive evidence. If the latest source is a series of by-path deltas, record the base and ordered imports rather than pretending one archive covers everything. Keep `mods-source` byte-exact. |
| Validation evidence | Retain historical R12–R15 sections as history. Current R16-only statements should identify the actual current runtime, reference capture and limitations. Do not infer `steam_published`, owner acceptance or source-push status from test output. |

Recommended build sequence: rebuild packs and managed candidate; run existing fixture/API and pairing checks; package; refresh canonical manifest; regenerate current release metadata; run strict consistency; build toolkit from the approved clean commit; validate toolkit receipt against that commit; conduct owner PC acceptance; record separate acceptance evidence. Never embed a final Git commit hash into a tracked self-referential manifest. Use the external toolkit receipt to identify that commit.

Keep the existing candidate package (R16 fork) and Keel build as distinct profiles. No Keel source, hook, or author licence issue is resolved by this checker.

## Verification completed in this handoff

- Inspected the actual current GitHub metadata and compared source/manifest records at the pinned commit.
- Ran 23 isolated standard-library fixture tests locally; all passed. Fixtures are synthetic files, including synthetic capture seconds, deliberately not actual game files or a full checkout.
- Verified read-only operation by hashing fixture files before and after the audit.
- Tested stale summaries, original-versus-beta separation, corrupted archive, mismatched candidate bytes/validation, unsafe archive paths, duplicate manifest/JSON entries, mirror mismatch, complete-dist checks, optional toolkit receipt, and exit status behaviour.
- Full checkout execution, actual ZIP byte verification, Windows execution and integration with Claude's existing gate runner remain pending. Do not claim any of those passed until they actually run.

No branch was created, committed, pushed or merged. No generated or existing core file was edited. The owner controls the next integration decision.
