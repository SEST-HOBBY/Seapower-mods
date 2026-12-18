# Compatibility scan of the code mods MNO requires

Two halves, one before anyone plays and one on the player's PC.

**Before play (this folder).** `run-compat-scan.sh` reads every DLL of every Required Item that carries code
(the release's `REQUIRED-ITEMS-*.txt`, plus MNO and MNO Loader themselves) against the game assembly of a
capture, with Mono.Cecil. Nothing is loaded or run.

```
integration/compat-scan/run-compat-scan.sh /tmp/cs <capture>/references <REQUIRED-ITEMS-1.0.txt> [DynamicCampaignMod.dll]
```

`CompatScan.cs` writes, in `<scratch>/out`:

| File | What it lists |
|---|---|
| `modules.tsv` | each DLL: assembly, SHA-256, Keel/Anchor Chain entry, Harmony id, counts |
| `patches.tsv` | every attribute Harmony patch: target, kind, priority, whether a prefix returns bool |
| `lookups.tsv` | by-name reflection into the game (`AccessTools.*`, `Type.Get*`, `ldtoken` + name) and whether the name still exists |
| `missing-refs.tsv` | compiled type/method/field references that no longer resolve, with the methods that use them; `(try)` marks a use inside a try/catch of that method (on Mono a missing member throws where it is used, so that use is guarded) |
| `COMPAT-SCAN.md` | the same as a readable report |

`audit.py` joins that with what MNO already does for each exact image: MNO Loader adapters and built-in rewrites
(`integration/beta-anchorchain/source`, `integration/mno-loader/src`), the reviewed pins
(`data/reviewed-workshop-code.json`, `data/author-images.json`, `data/dcm-images.json`) and the item names, and
writes `COMPAT-AUDIT.md`: a status per DLL, the **open** list (unresolved references no adapter answers: author-report
candidates) and the game methods two or more Required Items patch, with the risk of each overlap.

The 1.1 run on the 16 Dec capture (game 0.9.3-261216, DCM 1.0.5) is `docs/compat/COMPAT-AUDIT-1.1.md`.

Limits: a capture can be older than the items a player has (the scan says what *that* image does); patches made
with `Harmony.Patch(...)` calls or `TargetMethod()` are listed by item but not matched across items; a by-name lookup
that fails usually returns null and many mods check for that.

**On the PC.** SEST Runtime 1.9's patch census (`runtime/PatchCensus.cs`, `[Runtime] PatchCensus=1`) writes
`LocalLow\Triassic Games\Sea Power\SEST\patch-census.txt` 20 s into the first mission: every patch Harmony actually
applied, manual and deferred ones included, by owner, kind, priority and assembly, with shared and risky methods
marked. That is the ground truth for the player's own set of mods and versions.
