# MNO separate-distribution edition (Workshop item 3849057685)

GPT's 30 Nov 2026 edition, rebuilt from this checkout.

* `gpt-20261130/`: GPT's audit, local-content plan and portable manifest (the published decisions).
* `overrides/`: GPT's edited portable files, merged onto the current canonical files.
  `overrides/BASIS.json` records the canonical bytes each was reconciled against;
  a canonical change stops `build_edition.py` until the override is merged again.
* `build_edition.py`: writes the portable `content/`, `portable-distribution.json`,
  `local-content-plan.json` (recipes from `tools/mno_local_recipes.py`) and `edition-audit.json`.
* `pc-tools/`: GPT's Recovery Kit PC tools, moved from Build 261123 to Build 261130.
  Migration now writes the Build 261130 activation token and accepts the Build 261123
  profile (token and prior receipt) it migrates from.
* `pc/CONTINUE-MNO-3849057685.ps1`: owner continuation (Stage/Finish an update, then
  assembly, manifest and read-only Plan).
* `tests/Test-EditionMigration.ps1`: installed-byte fixture: the old installer's enabled
  Build 261123 profile, a game update to 261130, then assembly, Plan, Migrate, Restore and
  Migrate again. No game runs.

    python3 integration/edition/build_edition.py --candidate <R16 candidate> \
        --game <StreamingAssets/original of Build 261130> \
        --receipt <candidate>/build-receipt.json --output <new folder>
