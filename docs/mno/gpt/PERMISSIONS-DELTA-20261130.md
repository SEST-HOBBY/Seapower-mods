# MNO R16 - GPT-06 permissions and redistribution review

Date: 30 November 2026 (Brisbane). Proposed branch: `sest-dev/permissions-review`.
Reviewed GitHub HEAD: `0aefbad21f3f2211a18ff94d6eda8cd91daaf41d`.
Inventory anchor: `fc6e618c8ef48edd0c6b8641c1249a3e6983a0af` (commit adding the permission records dated 25 November).

**Disposition:** private test may continue under the owner's existing decision. Public release is held. This is an evidence-based delta review, not a legal opinion, a finding of infringement, or permission to distribute. Do not contact any author from this package. In particular, wait for kanalratte's promised reply; do not follow up. Preserve all existing responses and the owner's decisions. The repository's `TRACKER.csv` is not evidence of what has happened in private messages.

## 1. Manifest and file inventory delta

Both manifest JSON documents and baseline FILE-LIST.csv were retrieved directly from the pinned repository revisions. Compared the path and SHA-256 fields. This did not involve a local byte scan of every shipped file.

| Metric | Result |
|---|---:|
| Previous canonical distribution | 4,930 |
| Current canonical distribution | 4,897 |
| Added paths | 58 |
| Removed paths | 91 |
| Changed paths | 137 |
| Unchanged paths | 4,702 |
| Baseline author-derived/restricted override rows | 564 |
| Existing rows unchanged | 508 |
| Existing rows changed | 55 |
| Existing rows removed | 1 |

The 58 added paths consist of campaigns 23, missions 25, dynamic_campaigns 1, gco_briefing 4, vessels 3, vessels_overwrite 2. The 91 removed paths consist of aircraft 1, campaigns 43, missions 47. The 137 changed paths include 38 vessel files, 6 aircraft, 6 ammunition, 4 systems, 5 language files, 33 campaign files, 35 mission files, 2 dynamic campaign files, 1 legacy campaign, 2 beta-support files, 1 setup script and 4 root texts.

### Confirmed new close adaptations

| Shipped file | Source Workshop | Existing draft | Matched non-comment content lines |
|---|---|---|---:|
| `vessels/ger_ffg_f126.ini` | 3575847216 (Chevron 9, German Navy) | 08 | 3,253 / 3,257 |
| `vessels/ger_ffg_f126_ffbnw.ini` | 3575847216 | 08 | 3,506 / 3,510 |
| `vessels/usn_lha_tarawa_y2k.ini` | 3390330875 (Modern US Navy/Euromod) | 02 | 4,869 / 4,871 |

Compared the source files at `mods-source/<Workshop ID>/<shipped path>` directly with the current distribution text. None are identical after CRLF normalization. Count excludes blank lines, comment lines starting `#` or `;`, and section headers; overlap counts each shipped content line if present in the upstream set. This is provenance evidence, not a measure of copyright or a legal threshold. The generated CREDITS lists all three under those exact items (rounded 100%). The two new F126 CrossDeck overrides consist of `#!extend` and an aircraft support list; review as reference/override files separately, not as full-file copies. Current sea_regions_world.json and new briefing files are also additions requiring provenance review.

The removed file is `aircraft/usn_p8_2027.ini` (3606774881, Prof_CH4OS). Confirm any remaining references and retain history of earlier copies.

| Existing author group | Changed | Removed | New close adaptations | Draft |
|---|---:|---:|---:|---|
| Mitchell600 / Euromod | 44 | 0 | 1 | 02 |
| Chevron 9 | 3 | 0 | 2 | 08 |
| misaka | 3 | 0 | 0 | 03 |
| Prof_CH4OS | 5 | 1 | 0 | 07 |

Provisional total: 564 - 1 + 3 = 566. Do not use it as a final permissions count: modified files outside the original inventory, newly generated binaries, changes to upstream source and the remaining new paths have not been fully classified. The original 48-request/47-draft numbering remains intact; preserve sent messages, add a dated scope supplement only after checking what the owner has already obtained. Do not assume changed bytes require a fresh request if an existing documented grant covers future variants.

## 2. Current adapter permission scope

- Draft 42 (Bungalow): still says DCM 1.0.2 / 18a2416e. Current candidate uses 1.0.4 / b816459d. Include current GCO commander book, polar map and generated battle briefing features, and the distinction between DCM file adaptation in the player's private cache and runtime Harmony additions. The unpushed Russian navy patch/Northern Flank thread is outside this audit; include only once approved. The existing owner request is pending; do not assume consent.
- Draft 46 (V-22 Osprey, 3806466625): explicitly says Deck Ops needs no change. Commit `a8b6458e` added the OspreyDeckOps.dll adapter for hash fcbe4762 (one GetLoadouts signature lookup) and updated OspreyMechanics. Include the additional deck adapter and refreshed exact hashes before relying on this draft. Do not send anything automatically.
- Draft 41 (R.A.T.S.): still describes Topographic Map 1.8.1 and old MIT notice. Current beta support still lists Topography-MIT-LICENSE.txt. The inventory reports the newer source licence; preserve any MIT notice applicable to old incorporated MIT code and explain the separate licence for the current Workshop DLL. The Keel thread and upstream correspondence are owner-controlled; no follow-up until kanalratte replies. Record permission scope for both current R16 cached adaptation and future released Keel preparer path, including local cache and redistribution terms; experimental test pack is not a public deliverable.
- Coordinated Strike Tool 3806686336: commit a8b6458e adds SETUP's exact-version compatibility metadata edit to the author's _info.ini, with rollback. This is a local modification, not shipping the author's DLL. Record the author, licence and scope of the local edit; inspect any existing request/permission before deciding whether a new one is needed. Also review earlier runtime pop-out integration separately.
- Euromod Anchorchain Expansion: latest 29 Nov capture updated code. Reconcile adapter source pins against the current capture and draft 02. Do not infer a grant from the adapter passing its managed checks.
- The current beta support manifest lists five payload DLLs (AnchorChain fork plus four SEST DLLs), not the adapted DCM or other Workshop DLLs. The candidate and archive member manifest are text evidence only; inspect the actual ZIP before clearance. R16 creates cached adapted images locally. Keel's preparer also writes cache images; neither should be described as exclusively in-memory adaptation.

## 3. Imagery, data and licensing text

### New GCO battle briefings

Retrieved `integration/dist/SEST_Integration/gco_briefing/manifest.json` and `GCO-BRIEFING-CREDITS.txt`. All 375 banner IDs have corresponding credit entries, all 375 have creator/licence/credit fields and each credits entry has a source URL. The credits record the crop, resize and JPEG re-encoding. This checks record coverage only, not original file identity, URL correctness, licence validity, or visual content.

| Recorded category | Banners |
|---|---:|
| Public domain | 181 |
| CC0 | 10 |
| CC BY (2.0, 2.1 es, 3.0, 4.0) | 72 |
| CC BY-SA (1.0, 2.0, 3.0, 4.0) | 105 |
| OGL (v1.0, 3) | 7 |
| Total | 375 |

- Keep each third-party photograph under its own recorded licence. Where a crop is an adaptation subject to ShareAlike, distribute the adapted photograph under an appropriate compatible ShareAlike licence; do not apply the original-MNO NC-ND terms to that image. The blanket campaign/artwork licence should clearly exclude third-party photos and charts, including media packed into `banners.bin`. Seek legal advice if uncertain. This does not assert that the entire mod must be ShareAlike.
- Prefer an explicit media notice accompanying the binary container; retain per-ID source, licence URL, creator and change record. Current credit file is a good foundation. Check whether the delivered rendering and package make credits accessible. Verify Japanese government publisher names and OGL conditions at the actual image source pages; do not substitute agency names without evidence.
- Natural Earth 1:10m chart inputs are credited as public domain in the credits file. Confirm source version and dataset provenance, and keep attribution in the delivered file.
- The owner-supplied gallery credits CSV still has 22 rows; 21 are recorded as missing provenance in PHOTOS-SOURCE-SEARCH.md. No approval evidence for those images was retrieved. Trace originals, derived profiles and both briefing copies. Resolve each or remove/replace before public release; no AI imagery. Do not assume the new GCO photo selector automatically resolves older gallery images.
- Arctic and Antarctic generated tables document NSIDC Sea Ice Index G02135 v4 monthly extent polylines. For the eventual environmental package, record dataset version, DOI/citation, download and processing date, source file hashes and applicable redistribution terms. Distinguish observations from derived climatology. Existing provenance statements are not proof of redistribution permission; no live dataset licence verification was performed in this audit.

### Existing licence contradictions

- Root LICENSE.md section 3 says no third-party models or DLLs. The original inventory documents Greene's 5 model/texture files, 5 verbatim INIs and 6 other adapted files. Add the explicit exception to the release-facing statements (or remove the material if not permitted). The AnchorChain fork is separately MIT-licensed; identify it as such. Do not claim no third-party DLL at all if the statement includes this fork.
- Current distribution CREDITS still describes DCM as adapted "in memory". Update the generated text at its source to describe hash-locked private cached copies and runtime hooks, without implying the original Workshop file is replaced. Keel integration should have separate current/future wording.
- The old inventory also identifies 58 vanilla-derived game files. The current manifest delta has not reclassified those. The game EULA/modding permissions need their own review; non-affiliation is not a licence. Do not assume the owner's original-code licence can cover third-party or vanilla-derived data.
- The private repository includes exported third-party Workshop configuration references in `mods-source/` and candidate artifacts; do not publish the full repository as a shortcut to open-source release. The public distribution boundary and any source release must be inventoried separately.

## 4. Release review process and evidence

1. Re-run original provenance scripts against current complete checkout in a separate working copy. Preserve original inventory and any sent/answered records. Compare regenerated FILE-LIST and source hashes to this delta; review all changed/additional paths, not merely the three confirmed hulls.
2. Maintain a private permission ledger per owner/team and per scope (redistributed files, local adaptations, local config edits, runtime hooks, image rights). Record date, evidence location, applicable versions, conditions, required credits, whether future releases are covered, and scope of any refusal. "Drafted", "sent", "acknowledged", "approved with conditions", "declined", "replaced/removed" are distinct. Acknowledgement is not approval.
3. Review all permission requests and downstream credits against the exact final canonical manifest and archive inventory. Where required evidence is missing, preserve the owner-approved public hold. Avoid sending a repeat request unless the owner confirms it is necessary.
4. Keep public post blocked for other owner gates too (default-branch capture, released Keel hook, PC acceptance, owner publication approval). This audit does not replace gameplay validation or the GPT-01 integrity gate.

## 5. Advisory delta tool

New safe files only: `tools/permissions_delta.py`, `tools/tests/test_permissions_delta.py` and this document. No core or generated files, existing permission drafts, tracker, release metadata or binaries changed. Nothing committed or pushed by GPT.

```sh
python tools/permissions_delta.py --root . > permissions-delta.json
python -m unittest discover -s tools/tests -p 'test_permissions_delta.py' -v
```

The tool reads both baseline manifest and baseline inventory from the same Git commit, and the current manifest from disk. It emits every added, removed or changed path, old/new hashes and previously recorded owner scope; the report is advisory. It intentionally is not named check_*.py and does not silently turn unresolved rights into an automatic pass/fail decision. The default baseline is pinned to the inventory anchor; to compare another reviewed anchor, specify its full SHA with --baseline. It requires the anchor to exist in the checkout. A new or unchanged path is never declared cleared. Exit 0 means the report was produced, 2 means the input could not be read/validated.

Validation: 10 synthetic fixture tests passed locally. Actual manifest comparison and targeted upstream source comparisons were independently performed through GitHub; the Python tool has not yet run against the complete repository. A full inventory regeneration, binary scan, external licence/source checks and owner correspondence reconciliation remain pending. No request has been sent.
