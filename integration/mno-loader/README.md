# MNO Loader

MNO Loader moves MNO's pre-load safety work onto R.A.T.S. Keel. It is a mod folder ("MNO Loader") with an `_info.ini` (its `Name=MNO Loader` is the label Keel uses for the preparer in its report and notes) and two DLLs:

- **MNO.Preparer.dll** plugs into Keel's pre-load hook (the design in `mno/keel/KEEL-PRELOAD-HOOK-DESIGN.md`). Before Keel loads any mod, it looks at every DLL Keel offers and answers Unchanged, Use (load this adapted copy instead), KeepOut or Skip.
- **MNO.Compat.dll** holds the bridge methods that adapted images call, and `MNO.Compat.Paths.OriginalLocation`.

There is no `AnchorChain.dll` in the folder. Under Keel, Anchor Chain mods run against the first `AnchorChain.dll` in an enabled folder (the Workshop Anchor Chain 1.3.0, c92dd936) or against Keel's bundled copy. MNO Loader never sees that file (Keel does not offer it to preparers), so only the SETUP hash lock checks it.

MNO Loader contains no Keel code and has no compile-time reference to SeaPowerKeel.dll. Keel finds the preparer through assembly metadata and calls it by reflection with BCL types only. MNO Compat finds Keel's `SeaPowerKeel.Keel.SourceOf` by reflection.

Status: compiled and tested offline against the captured 0.9.3-261123 references. Keel's side of the hook is not released, so nothing here has run inside the game.

## What it keeps from R16

The checks and adapters are the R16 ones. The build links these files unchanged from `integration/beta-anchorchain/source`:

- the policy: `AssemblyPolicy.cs`, `AssemblyPolicy.Companions.cs`, `AssemblyPolicy.Duplicates.cs`, `StartupPolicy.cs`, `WorkshopBepInPolicy.cs`
- the 11 adapter files `AssemblyAdapters*.cs` (12 ImageAdapters, plus the Identify 9f0ec630 and Coordinated Strike 093b8ad6 paths inside `AdaptCapturedImage`: 14 adapted hashes)
- the 5 bridge files `BetaCompatibilityCalls*.cs`, into MNO.Compat

`Main.cs` (the loader loop) and `WorkshopBepInRunner.cs` are not used: Keel loads and starts the plugins. The R16 fork build, its tests and its receipts are untouched.

Because the linked files are unchanged, their classes keep namespace `AnchorChain`, but they live in the assemblies `MNO.Preparer` and `MNO.Compat`, so nothing collides with Anchor Chain's own assembly. The bridges are `AnchorChain.BetaCompatibilityCalls` in assembly `MNO.Compat`.

### Bridge references in adapted images

In the R16 fork the bridges lived in the fork's own `AnchorChain` assembly, so adapted images gained a reference to `AnchorChain 1.1.0.0` (BetterTacMap and JiutianReferenceUnits had none before; Osprey Mechanics and Dynamic Campaign Mod got a second one beside 1.2.0.0). Anchor Chain's own `AnchorChain.dll` has none of those types. In the MNO Loader build:

- the adapters compile against MNO.Compat, so every bridge call names `[MNO.Compat]AnchorChain.BetaCompatibilityCalls`
- the one `OriginalLocation` import (the "locations" rule in `AssemblyAdapters.cs`) is pointed at `MNO.Compat.Paths.OriginalLocation` after the rewrite; the audit counts do not change
- before an image is cached, MNO checks that it adds no reference except MNO.Compat, the game's Managed folder or BepInEx core, never references MNO.Preparer, and names no Anchor Chain type the original did not name

## The contract, as implemented

### Assembly metadata on MNO.Preparer.dll

| Key | Value |
|---|---|
| `Keel.Preparer` | `MNO.Loader.Preparer` |
| `Keel.PreparerId` | `io.github.sest-hobby.mno-loader` |
| `Keel.PreparerFailClosed` | `true` |
| `Keel.Claim` (26 lines) | `<source SHA-256>\|native=ea653e49632dbaaad16d33b9c51d79b3eec420e7c41954dbcd09d19157beb65a\|fallback=hold` |

The claims are generated at build time from the same tables the checks use (`src/Preparer/LoaderClaims.cs`, written out by `tools/ClaimGen.cs` into `generated/Claims.g.cs`). They are:

- the 14 adapted hashes (one of them, 230f38f6 JiutianReferenceUnits, is also the adapted 965e6049 companion)
- the 8 startup holds (the 3 R.A.T.S. Keel holds are dropped by design)
- the 4 BepInEx-only pins (BetterTacMap bdc41864 is also an adapter)
- the nested loader entry 965e6049 (UAVWorkshopEntry)

Every claim uses `fallback=hold`. For holds and the entry the design asks for it. For adapters it is MNO's choice: the R16 loader never loads an adapted image unadapted (a changed audit or another game build refuses it), and the unadapted image names game members 0.9.3-261123 does not have. For pins it keeps the rule that they were reviewed on ea653e49 only.

### The preparer type

`public sealed class MNO.Loader.Preparer`, with a public parameterless constructor:

```
void BeginPass(IReadOnlyDictionary<string, object> pass)
IReadOnlyDictionary<string, object> Prepare(IReadOnlyDictionary<string, object> dll)
```

**BeginPass** reads:

| Key | Type | Use |
|---|---|---|
| `GameManagedPath` | string | required; `Seapower-Scripts.dll` there is read for the checks |
| `NativeModuleSha256` | string | Keel's hash of that file; adapters and pins run only when it and the file's own hash are both ea653e49 |
| `CacheRoot` | string | required; MNO writes adapted images here (created if missing) |
| `LoadedAssemblyNames` | string[] or any IEnumerable | seeds the duplicate gate |
| `ContractVersion` | int, long or string | must be 1 when present |
| `GameVersion`, `Dlls`, `Reload` | | accepted and not needed |

It throws when it cannot check the pass (no game file, MNO.Compat is not the copy this build made, an unknown contract version). Keel then stops the pass, because the preparer is FailClosed.

**Prepare** reads `OriginalPath` (required), `Sha256OfOriginal` (when given, MNO's own hash must match it) and `Claimed` (bool, or the string "true"). `FolderPath`, `FolderLabel`, `AssemblyName`, `IsLibrary` and `Plugins` are accepted and not needed: MNO reads the image itself with Cecil. Calls are serialised, so Keel may call from a worker thread. Calls must come in the pass's offered order, because the duplicate gate admits the first copy it is asked about.

It always returns these six keys:

| Key | Type | Value |
|---|---|---|
| `Decision` | string | `Unchanged`, `Use`, `KeepOut` or `Skip` |
| `Path` | string | the cache image, for `Use` only, else null |
| `Audit` | string | the rewrite audit, for `Use` only, else null |
| `Reason` | string | why, for `KeepOut` and `Skip` (and some `Unchanged`), else null |
| `LoadFirst` | string[] | cache images to load before this DLL (the adapted 965e6049 companions); empty otherwise |
| `Warn` | string[] | warnings (library findings); empty otherwise |

An exception inside one DLL's check becomes `KeepOut` with the reason, never a thrown call.

### The steps for one DLL

1. A claimed hash on any build but ea653e49: `KeepOut` (Keel applies the fallback itself and should not ask; this is the same rule).
2. One of the 8 holds: `KeepOut`, with the author's verdict.
3. A file Keel never starts as a plugin (`SeaPowerKeel*`, `AnchorChain.dll`, `AnchorChain.Preloader.dll`): `Unchanged`. Keel's scanner leaves these files out and never offers them to a preparer, so this step runs only on a direct call. MNO Loader does not check which `AnchorChain.dll` Keel binds; only the SETUP hash lock pins Anchor Chain 1.3.0 (c92dd936).
4. MNO Loader's own two files: `Unchanged`.
5. A native PE library: `Unchanged`.
6. Unreadable image: `KeepOut`.
7. ExtendedGuidance and SensorView.ExtendedGuidance (the SEST profile): `Skip`.
8. One of the five 965e6049 companions with a plugin entry, beside its entry: `KeepOut`, "started by UAVWorkshopEntry.dll". All five carry `[BepInPlugin]` in the capture.
9. A held library beside it in the same folder: `KeepOut`.
10. A library (no `[ACPlugin]` and no `[BepInPlugin]` type): `Unchanged`; native-field and missing-member findings become warnings.
11. A DLL from which Keel would start a BepInEx entry: `KeepOut` unless its hash is a reviewed pin, and the pin's own metadata check (file name, Workshop folder, GUID, name, version, type, dependencies) passes. Keel starts a BepInEx entry (a non-abstract `[BepInPlugin]` class that derives from `BaseUnityPlugin`) unless the DLL also has an exported Anchor Chain entry: a public, non-abstract `[ACPlugin]` class that implements `IAnchorChainMod` and is not itself the BepInEx entry. So an Anchor Chain plugin with a BepInEx backup entry is not affected, but a DLL whose `[ACPlugin]` class is internal, does not implement `IAnchorChainMod`, or is the same class as the `[BepInPlugin]` one, goes through the allow-list.
12. The native-field check (less any fields the adapter re-encodes): `KeepOut` on a finding.
13. Adapted hashes: `KeepOut` when Keel did not grant the claim; otherwise the rewrite, or the cached image when its record still matches.
14. The missing-member check on the image that would load: `KeepOut` on a finding.
15. For entry 965e6049: every companion checked by hash and by the same rules; adapted ones become `LoadFirst` cache images.
16. The duplicate gate, then names already loaded: `KeepOut` for a later copy.
17. `Use` with the cache path, or `Unchanged`.

### The cache

```
<CacheRoot>/<source SHA-256>/<AssemblyName>.dll
<CacheRoot>/<source SHA-256>/<Workshop folder>/SeaPowerTopo.dll   (Topographic Map keeps its folder name)
<CacheRoot>/<source SHA-256>/mno-cache.txt
```

The first folder under `CacheRoot` is always the claimed source hash, so Keel can tell which claim a `Use` or `LoadFirst` path belongs to. Each written image is read back and checked again (native fields, game members, references) before it replaces the old one. `mno-cache.txt` is written last and names the source hash, the game build, the SHA-256 of MNO.Preparer.dll and MNO.Compat.dll, the image's SHA-256 and the audit. A later pass or session reuses the image without rewriting it only when all of those still match.

### MNO.Compat

- `AnchorChain.BetaCompatibilityCalls`: the bridges, unchanged.
- `MNO.Compat.Paths.OriginalLocation(Assembly)`: Keel's `SeaPowerKeel.Keel.SourceOf(Assembly)` when Keel is loaded and returns a path, else `assembly.Location`. A null assembly throws as `Location` did.
- `MNO.Compat.CompatPlugin`: `[BepInPlugin("io.github.sest-hobby.mno-compat", "MNO Compat", "1.0.0")]`, which does nothing, so the SEST mods can depend on it.

## Changes in behaviour from R16

- Only the claimed DLLs are held outright on another game build. Every other DLL is still checked against the build that is installed.
- The 3 R.A.T.S. Keel holds and the "Anchor Chain 3380210757 must be ticked" rule are gone.
- Duplicate decisions are made before anything loads. If the admitted copy then fails to load, a later copy does not get a turn that session.
- `LoadFirst` lists only the adapted companions. R16 also preloaded the unadapted companions that came before the last adapted one; now UAVWorkshopEntry loads those itself, by name, as it always did for the ones after.
- Pins start in Keel's plan order, not after the Anchor Chain plugins.

## Build

```
integration/mno-loader/build.sh <output folder> <references folder>
```

The references folder is an extracted capture's `references/` (with `capture.json` one level up). The script checks every reference against `capture.json` and the key ones against the hashes `build-roslyn.ps1` pins, compiles with Roslyn from the .NET 8 SDK using the `build-roslyn.ps1` switches (no standard library, deterministic, optimised, C# 12, against the game's Mono profile), runs the claim generator on mono, and writes `MNO.Compat.dll`, `MNO.Preparer.dll`, `_info.ini`, the two licence notices, `generated/` and `build-receipt.json`. Two builds from the same inputs are byte-identical. The output folder must be outside the repository.

## Tests

```
integration/mno-loader/tests/run-tests.sh <build folder> <scratch folder> <references folder>
```

`tests/PreparerTests.cs` plays Keel's part through reflection only. It reads the metadata as data, calls `BeginPass` and then `Prepare` for every DLL in the captured Workshop set in a stable order, applies Keel's rules to each answer and compares the outcome with the R16 fork, which it builds from the unchanged sources and loads by reflection. It also runs a second pass on the same cache, a pass with a wrong `NativeModuleSha256`, a re-uploaded pin, a seeded loaded name, four probe DLLs built from `tests/probes` (entry shapes no captured image has: an internal `[ACPlugin]` class, an `[ACPlugin]` class without `IAnchorChainMod`, one class with both attributes, and a public Anchor Chain entry with a BepInEx backup) and `OriginalLocation` with and without a stand-in for Keel. The script then runs the fork's own `assembly-preload-policy`, `beta-api-regressions` and `loader-source-contracts` groups.

## Licence

MNO Loader is under the MIT licence, Copyright (c) 2026 SocRefleX27 / SEST-DEV; see `LICENSE.md`. The files that the build links from `integration/beta-anchorchain/source` (the policy, adapter and bridge files listed above) keep their own MIT notice, Copyright (c) 2025 SeaPower-Modders, in `integration/beta-anchorchain/LICENSE.md`. Both DLLs contain code under both notices, so `build.sh` copies both into the mod folder, as `LICENSE.md` and `LICENSE-beta-anchorchain.md`, and lists them in `build-receipt.json`.

## Still open

- Keel's side of the hook exists only as a proposed patch (keel-preparer-hook.patch, not merged upstream). An offline run of that patch's own scanner and preparer pass against this build and the captured Workshop set (on mono) agreed on every key and value: 26 claims read, 11 images accepted, none rejected, the adapted companion loaded first, `SourceOf` and `OriginalLocation` giving the Workshop paths. That run is not part of this repository, because it uses Keel's code.
- The adapted images import `MNO.Compat.Paths.OriginalLocation` through runtime reflection, so their base-library reference is the running runtime's. Under the game's Mono this is mscorlib, as intended. Under .NET 8 it would be System.Private.CoreLib, and MNO's own reference check then keeps the image out, so the preparer must run on Mono.
- Whether Mono hands UAVWorkshopEntry the preloaded adapted JiutianReferenceUnits instead of loading the Workshop copy has not been tested in the game.
- SETUP (trust line, load order, hash lock) and the SEST mods' move to MNO.Compat are not part of this folder.
