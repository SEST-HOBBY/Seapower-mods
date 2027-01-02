# MNO Loader

MNO Loader moves MNO's pre-load safety work onto R.A.T.S. Keel. It is a mod folder ("MNO Loader") with an `_info.ini` (its `Name=MNO Loader` is the label Keel uses for the preparer in its report and notes) and two DLLs:

- **MNO.Preparer.dll** plugs into Keel's pre-load hook (the design in `mno/keel/KEEL-PRELOAD-HOOK-DESIGN.md`). Before Keel loads any mod, it looks at every DLL Keel offers and answers Unchanged, Use (load this adapted copy instead), KeepOut or Skip.
- **MNO.Compat.dll** holds the bridge methods that adapted images call, and `MNO.Compat.Paths.OriginalLocation`.

There is no `AnchorChain.dll` in the folder. Under Keel, Anchor Chain mods run against the first `AnchorChain.dll` in an enabled folder (the Workshop Anchor Chain 1.3.0, c92dd936) or against Keel's bundled copy. MNO Loader never sees that file (Keel does not offer it to preparers), so only the SETUP hash lock checks it.

MNO Loader contains no Keel code and has no compile-time reference to SeaPowerKeel.dll. Keel finds the preparer through assembly metadata and calls it by reflection with BCL types only. MNO Compat finds Keel's `SeaPowerKeel.Keel.SourceOf` by reflection.

Published as item 3857664985; version 1.2.5 went up on 27 December 2026, 23:15 UTC (`docs/releases/1.2.15`) with 57 claims, among them Dynamic Campaign Mod 1.0.6 and 1.0.7. The counts and the status below describe the first build.

Built as 1.2.6 for MNO 1.2.22 (`docs/releases/1.2.22/loader-build-receipt.json`), published 31 December 2026: nine plugins of Republic of China Armed Forces (Workshop 3836580322, the upload of 11 December 2026) on the beta 0.9.3-261216. The mod's plugins compare the game's method bodies with hashes taken on the default branch and switch themselves off where they differ; MNO rewrites only the rows it has read against both builds (`src/Preparer/KeelReview.Rocaf.cs`, which also says which four plugins stay off and why). `tests/KeelReviewTests.cs` runs the author's own check on each rewritten contract. 66 claims. Not run in the game.

Published as 1.2.7 on 1 January 2027 with MNO 1.2.23 (`docs/releases/1.2.23/loader-build-receipt.json`): four plugins of the PLA & PLAN & PLAAF AC expansion pack (Workshop 3789188689, the upload of 30 December 2026) on the beta 0.9.3-261216. The pack is built for the default branch, and its author said on 31 December 2026 that it does not follow the beta. There one call, four lookups by parameter list and one field read meet game members that have since been re-signed; MNO completes them as a build against the beta would have them (`src/Preparer/KeelReview.PlanAc.cs`, table below). 70 claims. Not run in the game.

Published as 1.2.8 on 1 January 2027 with MNO 1.2.23 hotfix 1 (`docs/releases/1.2.23/loader-1.2.8-build-receipt.json`): the Ghost Shark editor's adapter now runs on every game build (`AnyGameBuild`, the second one after the Construction Extension's). The default branch 0.9.3-261116 has the same method shape as 261216 (read in the game's own file), so the published plugin fails there too; and a transpiler that throws stays registered with Harmony, so every later mod that patches `WeaponSystemLauncher.OnUpdate` fails with it: the SCX ships of French Navy, what if ? (3822142534) and JMSDF Akizuki. The adapter still checks the installed game's method first and leaves the image as published where the shape differs. Same 70 claims. Not run in the game on 261116.

New in 1.2.5: the same four parts of the pack of 27 December 2026 (21:40 UTC) on the beta. Their shared start guard now also looks for `CombatCosts.dll` beside the image, one more place that reads the file's own location; every site MNO rewrites is as before. Without it Enhanced Decoy, Missile Control and Test Range report an error at the start and Multi-Stage Missiles' chaff rounds have two members missing. The earlier hashes stay claimed.

New in 1.2.4: Enhanced Decoy, Missile Control, Multi-Stage Missiles and Test Range of the Euromod Anchorchain Expansion Pack of 26 December 2026 on the beta. The earlier hashes stay claimed.

New in 1.2.3: [CT] UNREP, [CT] Controls & Settings and six Alpine parts on the beta (below), and the Dynamic Campaign Construction Extension 0.9.2 (Workshop 3849094699) on Dynamic Campaign Mod 1.0.7 (`src/Preparer/KeelReview.Construction.cs`, bridges in `src/Compat/CampaignAddOns.cs`, `tests/ConstructionTests.cs`). It is the first adapter that runs on every game build (`AnyGameBuild`), because the fault is between two mods: it asks for a fitting `DynamicCampaignMod.dll` in the same mods folder at every start and leaves the add-on as published without one.

Status: compiled and tested offline against the captured 0.9.3-261123 references. Keel's side of the hook is not released, so nothing here has run inside the game.

## What it keeps from R16

The checks and adapters are the R16 ones. The build links these files unchanged from `integration/beta-anchorchain/source`:

- the policy: `AssemblyPolicy.cs`, `AssemblyPolicy.Companions.cs`, `AssemblyPolicy.Duplicates.cs`, `StartupPolicy.cs`, `WorkshopBepInPolicy.cs`
- the 12 adapter files `AssemblyAdapters*.cs` (13 ImageAdapters, plus the Identify 9f0ec630 and Coordinated Strike 093b8ad6 paths inside `AdaptCapturedImage`: 15 adapted hashes)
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
| `Keel.Claim` (48 lines) | `<source SHA-256>\|native=ea653e49632dbaaad16d33b9c51d79b3eec420e7c41954dbcd09d19157beb65a\|fallback=hold` |

The claims are generated at build time from the same tables the checks use (`src/Preparer/LoaderClaims.cs`, written out by `tools/ClaimGen.cs` into `generated/Claims.g.cs`). They are:

- the 15 adapted hashes (one of them, 230f38f6 JiutianReferenceUnits, is also the adapted 965e6049 companion)
- the 8 startup holds (the 3 R.A.T.S. Keel holds are dropped by design); 5 of them now have an adapter and are held no longer (26 Dec 2026, below)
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

**Room for an answer in time.** Keel runs each `Prepare` as a thread-pool task and gives it 30 seconds; one late answer and it drops the whole pack for that start (three starts on 25 Dec 2026, every mod loaded as published). `mno-timing.txt` of the third shows why: MNO's work on that DLL took 0.7 s, but the call was let in some 39 s after the one before it. The game's load steps "Loading Unit Metadata" and "Caching Data Files" are Parallel loops over every unit and ini file, and such a loop takes every place the pool has or gets until all of it is done. `src/Preparer/WorkerRoom.cs` therefore holds four places of its own for the length of a pass, which Keel's calls go through; raising the pool's minimum alone gave the places to the loops. If the pool is already full, `BeginPass`, which has no time limit, waits for the places, 45 s at most. Everything is put back after the last DLL, or after 60 s without a call. A gap of 5 s or more between two calls goes to the game's log (`MNO Loader] Pass: ...`) with how full the pool was. MNO's Runtime Fixes says on the main menu when a pass did not finish (`LoaderCheck`).

It throws when it cannot check the pass (no game file, MNO.Compat is not the copy this build made, an unknown contract version). Keel then stops the pass, because the preparer is FailClosed.

**Prepare** reads `OriginalPath` (required), `Sha256OfOriginal` (when given, MNO's own hash must match it) and `Claimed` (bool, or the string "true"). `FolderPath`, `FolderLabel`, `AssemblyName`, `IsLibrary` and `Plugins` are accepted and not needed: MNO reads the image itself with Cecil. Calls are serialised, so Keel may call from a worker thread. Calls must come in the pass's offered order, because the duplicate gate admits the first copy it is asked about.

It always returns these six keys:

| Key | Type | Value |
|---|---|---|
| `Decision` | string | `Unchanged`, `Use`, `KeepOut` or `Skip` |
| `Path` | string | the cache image, for `Use` only, else null |
| `Audit` | string | the rewrite audit, for `Use` only, else null |
| `Reason` | string | why, for `KeepOut` and `Skip` (and some `Unchanged`), else null |
| `LoadFirst` | string[] | cache images to load before this DLL (the adapted companions of 965e6049 and of Custom Loadout Editor's LoadoutSelector e2ea6a7f); empty otherwise |
| `Warn` | string[] | warnings (library findings); empty otherwise |

An exception inside one DLL's check becomes `KeepOut` with the reason, never a thrown call.

### The steps for one DLL

1. A claimed hash on any build but ea653e49: `KeepOut` (Keel applies the fallback itself and should not ask; this is the same rule).
2. One of the 3 holds that have no adapter: `KeepOut`, with the author's verdict.
3. A file Keel never starts as a plugin (`SeaPowerKeel*`, `AnchorChain.dll`, `AnchorChain.Preloader.dll`): `Unchanged`. Keel's scanner leaves these files out and never offers them to a preparer, so this step runs only on a direct call. MNO Loader does not check which `AnchorChain.dll` Keel binds; only the SETUP hash lock pins Anchor Chain 1.3.0 (c92dd936).
4. MNO Loader's own two files: `Unchanged`.
5. A native PE library: `Unchanged`.
6. Unreadable image: `KeepOut`.
7. ExtendedGuidance and SensorView.ExtendedGuidance (the SEST profile): `Skip`.
8. A companion of a nested loader with a plugin attribute, beside its entry: `Skip`, "runs through <entry>, which loads it from this folder itself". Keel files `Skip` under SKIPPED, not NOT STARTED: the entry runs its code (19 Dec 2026 Keel log: "[UAV Workshop] Started ..." for all five 965e6049 companions). If the entry itself does not run, its own row says why. A companion of MNO's own nested loader (`KeelNestedLoaderCompanions`, Custom Loadout Editor) counts only as the image MNO reviewed with its entry.
9. A held library beside it in the same folder: `KeepOut`.
10. A library (no `[ACPlugin]` and no `[BepInPlugin]` type): `Unchanged`; native-field and missing-member findings become warnings.
11. A DLL from which Keel would start a BepInEx entry: `KeepOut` unless its hash is a reviewed pin, and the pin's own metadata check (file name, Workshop folder, GUID, name, version, type, dependencies) passes. Keel starts a BepInEx entry (a non-abstract `[BepInPlugin]` class that derives from `BaseUnityPlugin`) unless the DLL also has an exported Anchor Chain entry: a public, non-abstract `[ACPlugin]` class that implements `IAnchorChainMod` and is not itself the BepInEx entry. So an Anchor Chain plugin with a BepInEx backup entry is not affected, but a DLL whose `[ACPlugin]` class is internal, does not implement `IAnchorChainMod`, or is the same class as the `[BepInPlugin]` one, goes through the allow-list.
12. The native-field check (less any fields the adapter re-encodes): `KeepOut` on a finding.
13. Adapted hashes: `KeepOut` when Keel did not grant the claim; otherwise the rewrite, or the cached image when its record still matches.
14. The missing-member check on the image that would load: `KeepOut` on a finding. A `DynamicCampaignMod` version MNO Loader does not name is no adapted image: it starts as published, and its warnings add that task groups may be missing from its campaign map until MNO Loader is updated.
15. For entry 965e6049: every companion checked by hash and by the same rules; adapted ones become `LoadFirst` cache images. For MNO's own nested loader (LoadoutSelector e2ea6a7f), the same check runs only when the entry is adapted; if the companion is not the reviewed image or fails a check, the entry is `Unchanged` and says why, so the author's own files load as published. A companion of MNO's own nested loader is never adapted on its own.
16. The duplicate gate, then names already loaded: `Skip` for a later copy of a name that loads ("another copy runs: ..."; bundled libraries such as R.A.T.S. Rigging come in every item that uses them, and the copy that loads serves all of them, so both items stay ticked). A copy whose name cannot be read stays `KeepOut`.
17. `Use` with the cache path, or `Unchanged`.

### The cache

```
<CacheRoot>/<source SHA-256>/<AssemblyName>.dll
<CacheRoot>/<source SHA-256>/<Workshop folder>/SeaPowerTopo.dll   (Topographic Map keeps its folder name)
<CacheRoot>/<source SHA-256>/mno-cache.txt
```

The first folder under `CacheRoot` is always the claimed source hash, so Keel can tell which claim a `Use` or `LoadFirst` path belongs to. Each written image is read back and checked again (native fields, game members, references) before it replaces the old one. `mno-cache.txt` is written last and names the source hash, the game build, the SHA-256 of MNO.Preparer.dll and MNO.Compat.dll, the image's SHA-256 and the audit. A later pass or session reuses the image without rewriting it only when all of those still match.

From 1.2 each pass also rewrites `<CacheRoot>/mno-timing.txt` (PassTiming.cs): `begin-pass-ms`, the game build, then one line per Prepare in Keel's order with its milliseconds, the decision, the folder and the file, and from format 2 when the call came in (ms since the pass began) and how long after the end of the call before it. It is diagnostics for load-time work only: no decision, report line or cached image depends on it, and a failed write is ignored.

### MNO.Compat

- `AnchorChain.BetaCompatibilityCalls`: the bridges, unchanged.
- `MNO.Compat.Paths.OriginalLocation(Assembly)`: Keel's `SeaPowerKeel.Keel.SourceOf(Assembly)` when Keel is loaded and returns a path, else `assembly.Location`. A null assembly throws as `Location` did.
- `MNO.Compat.Paths.LoadPreparedOrFile(string)`: for an adapted entry that loads a companion by path with `Assembly.LoadFile` (Custom Loadout Editor's LoadoutSelector). Keel loads MNO's checked companion first (`LoadFirst`, with `Assembly.LoadFrom`) from `<CacheRoot>/<SHA-256 of the original>/<name>.dll`; this returns that already loaded copy when its folder is the SHA-256 of exactly the file asked for and its assembly name matches, and otherwise loads the file with `Assembly.LoadFile`, with the same exceptions.
- `MNO.Compat.CompatPlugin`: `[BepInPlugin("io.github.sest-hobby.mno-compat", "MNO Compat", "1.0.0")]`, which does nothing, so the SEST mods can depend on it.

## Changes in behaviour from R16

- Only the claimed DLLs are held outright on another game build. Every other DLL is still checked against the build that is installed.
- The 3 R.A.T.S. Keel holds and the "Anchor Chain 3380210757 must be ticked" rule are gone.
- Duplicate decisions are made before anything loads. If the admitted copy then fails to load, a later copy does not get a turn that session.
- Plugins whose code runs anyway (nested-loader companions, later copies of a bundled library) are `Skip`, not `KeepOut`, so Keel lists them as skipped instead of not started; R16's advice to untick one of two items with the same library is gone (it would remove that item's units and data).
- `LoadFirst` lists only the adapted companions. R16 also preloaded the unadapted companions that came before the last adapted one; now UAVWorkshopEntry loads those itself, by name, as it always did for the ones after.
- Pins start in Keel's plan order, not after the Anchor Chain plugins.

## MNO's own review under Keel

Images first seen after R16 are reviewed for Keel only, in `src/Preparer/KeelReview.cs`, so the R16 fork's tables and tests stay as they were. That file holds `KeelReviewedBepInPlugins` (reviewed BepInEx images, the same shape and metadata check as the fork's pins; the preparer looks in the fork's pins first, then here) and MNO's Keel-only adapters, which `Adapters` finds as it finds the fork's. Both feed the claims.

16 Dec 2026, on 0.9.3-261204b, from the 15 Dec PC capture (the hashes Keel reported that night):

| Image | Decision |
|---|---|
| MQ-28A/N Ghost Bat 2.0.3 (3855033344, 8e521cb7) | Adapted (`launch-chaff-band=1, locations=1`). Its Guardian break turn calls `ObjectBase.LaunchChaff(bool)`, which 0.9.3 does not have (it has `LaunchChaff(bool, DecoyBand = Both)`), so the intercept method cannot compile and its `Aircraft.OnFixedUpdate` postfix throws into the game's unguarded unit loop. The call gets the game's default band, as the game's own chaff key does. |
| ADM-160-N MALD-N decoy 2.4.5 (3855256787, 73198a9f) | Reviewed, runs as published. Its `SensorUtils.CheckVisualIdentification` lookup is null-checked; on 0.9.3 its `CheckClassificationOrIdentification` prefix handles the visual reveal. |
| Echidna Data Eggs 0.2.26 and ECM mast power 0.2.26 (3843495110, 144c9b58, f23da8a0) | Reviewed, run as published. The opt-in free-purchase experiment is gated to another game build and stays off. |

19 Dec 2026, on 0.9.3-261216 / 261216b (adc9a567), from the PC's Workshop files and Keel log of that day (`src/Preparer/KeelReview.Clm.cs`):

| Image | Decision |
|---|---|
| Custom Loadout Editor u8.25 (3606134711): LoadoutSelector e2ea6a7f and LoadoutManagerBeta 694e86cf | Adapted together (an MNO Required Item; Keel showed it with errors and none of its patches applied). LoadoutSelector picks LoadoutManagerBeta on beta builds and loads it by path; its `PatchAll` throws because the `FlightDeck.LoadStateFromFile` transpiler takes local 10 (an int on 261216) as the save key and copies the instruction three after the `PendingLaunchTask` constructor (an `ldfld` on 261216) as the task. Mono rejects the method (`InvalidProgramException ... IL_08fb: ldfld`) and the editor removes all its own patches. LoadoutManagerBeta (`launch-task-arity=1, locations=1, pending-task-key=1, pending-task-load=1`): the key prefix becomes `"ldloc.s <K> ("`, with K read from the installed game build's own IL (the string local passed to `doesKeyExist`, 16 on 261216), the task becomes `new CodeInstruction(OpCodes.Ldloc_S, list[i + 1].operand)` (the local the game stores the new task in), and `LoadoutUI.LaunchAircraft` gets the game's default for 261216's new `missionPreparation` argument. LoadoutSelector (`companion-load=1, locations=2`) loads it through `MNO.Compat.Paths.LoadPreparedOrFile`. LoadoutManagerBeta is `Skip` (it runs through LoadoutSelector); LoadoutManager and LoadoutManager0_8_7 (other game versions) load as published. If either reviewed file changes, both load as published. |

22 Dec 2026, on 0.9.3-261216 / 261216b (adc9a567), from the captured Workshop library and the game's IL (`src/Preparer/KeelReview.GhostShark.cs`; not yet run in the game):

| Image | Decision |
|---|---|
| RAN Ghost Shark XL-AUV editor 0.6.12 (3843501029, GhostSharkEditor be708ae1, one of the fork's pins) | Adapted (`launch-depth-guard=1`). Its `KeepLaunchDepth` transpiler on `WeaponSystemLauncher.OnUpdate` looks for `isinst Submarine` directly followed by `brfalse` and the block that reads `_minDepthUnity` and `_maxDepthUnity`. 261216 keeps the cast in a local first (`isinst Submarine; stloc.2; ldloc.2; brfalse`), so the transpiler throws "Native submarine launch depth check has changed.", the plugin logs "Ghost Shark depth handling could not attach to WeaponSystemLauncher.OnUpdate" and its shallow-launch handling for the tube rounds is off (the rest of the plugin runs). The transpiler's look-ahead becomes `list[i + 3]`; its own swap of the cast for `DepthCheckedHost(host, launcher)` then lands in the same local, which the game reads only inside that block. The adapter first checks the installed game's method for exactly that one shape (one kept-cast site with both depth fields, no direct one, no read of the local outside the block) and otherwise leaves the image as published. Since 1.2.8 it runs on every game build, because the default 0.9.3-261116 has the same shape. |

26 Dec 2026, on 0.9.3-261216 / 261216b (adc9a567), from the PC's Workshop files and Keel report of that day and the game's IL (`src/Preparer/KeelReview.Jmsdf.cs`; not yet run in the game). JMSDF Fleet v1.4.3 (3814016483), five plugins, all FAILED until now:

| Image | Result |
| --- | --- |
| js_soryu_sonar_variant (d60ceb59) | Adapted (`museum-lookup=1`). Its lookup of `EncyclopedicDataManager.GetIndividualVesselFromMetadata` gets the third parameter 261216 added, `Action<MuseumObjectEntry>`. |
| js_soryu_tcm (fe16f359), js_taigei_bow (88355f3c), js_taigei_fittings (ceeef709) | Adapted (`launch-lookup=1, launch-state-names=2`). Their lookup of `WeaponContainer.launch` gets the sixth parameter, `bool failedLaunch`, and the two torpedo launch-state conditions they find by compiler-made name (`<initStates>b__72_0`, `b__72_2`) get the names the installed game gives them, read from `Torpedo.initStates`. js_soryu_tcm also needs the Ghost Shark fix above. |
| jmsdf_akizuki_faj (0625e871) | Not changed and not claimed: it failed only because the Ghost Shark editor's broken transpiler sits on the same method, `WeaponSystemLauncher.OnUpdate`. |

26 Dec 2026, same build, second set (`src/Preparer/KeelReview.Unrep.cs`, `src/Preparer/KeelReview.Alpine.cs`; checked against the game's code with `tests/HookProbe.cs`, not yet run in the game):

| Image | Result |
| --- | --- |
| Controls & Settings (3839698527, Controls 3d24a34a) | Adapted (`options-screen-lookup=2`). Two of its patch targets are bound by the game file's module ID and a token, so on another game build it throws as soon as any mod registers a settings page through it. They are found by name instead. |
| [CT] UNREP (3817593145, UNREP a839a1c4) | Adapted. It needs the image above. 261216 keeps a chaff launcher's rounds per band (`_rounds`), not in `_chaff` and `_ammoInUse`; the counts, names and refills go through `MNO.Compat`. Limit: where an author gave a launcher a separate flare round beside its chaff round, only the chaff round is refilled. |
| Exterior Cameras b34a7a1a, MV-75 Crew Escape c229173e, Drone Control ec430b67 | Adapted (`game-hash=1`). Each starts only on game files in its own list, which ends before 261216; the last entry becomes this build's hash. |
| K5 Kraken 10d4e9fd, AlpineSeaPower 01b7d62b, MV-75 systems ec57f1dc | Adapted. Each reads the game files it was built for from an embedded list; this build's entry is added in memory. MV-75 systems also needs the airspeed lapse factor 261216 uses (`speed-lapse=2`, 0.9 to 0.7). |

The last two rows are AlpineStatic's guarded parts. Five of the six were held until now. The adapters change them in the player's own memory and cache only, no Alpine file or code is in this item, and they apply to this one game file. SEST-DEV decided to ship them alongside asking (26 Dec 2026). To take one out, remove its hash from `KeelReview.Alpine.cs`: it is then held again (or, if it was not one of the holds, loads as published).

31 Dec 2026, same build, from the PC's Workshop files of 30 Dec 2026 and the code of both game builds (`src/Preparer/KeelReview.PlanAc.cs`; checked against the game's code with `tests/HookProbe.cs`, not yet run in the game). PLA & PLAN & PLAAF AC expansion pack (3789188689), eight plugins built for the default branch 0.9.3-261116, where each finds every game member it names:

| Image | Result |
| --- | --- |
| Mod Bomb Physics (ModBombPhysicsMod db8067c6) | Adapted (`engagement-ranges=1, engagement-ranges-lookup=1, locations=2, salvo-menu-lookup=1`). On 261216 `ObjectBase.GetMaxEngagementRanges` has a seventh parameter, `bool rangeOnly = false`, and `WeaponEntry.GetSalvoCommands` a fifth, `launchSpeedLabels = null`. The plugin's launch range prefix on `WeaponSystemHardpoint.CheckMaxRange` calls the first with six arguments, so Mono cannot compile it and it throws at every range check of a hardpoint weapon (MNO's Runtime takes that prefix off since 1.2.19, `BrokenPatches`). It looks both methods up by the old parameter lists and gets nothing, so the postfix that gives its glide bombs their range and the prefix that gives them a salvo menu are not installed. The call gets the game's default, each lookup the added type. As published 17 of its 19 hooks attach, afterwards 19. |
| Sub Ammunition (SubAmmunitionMod 11db359c) | Adapted (`locations=2, salvo-menu-lookup=1`). The same `GetSalvoCommands` lookup, for the postfix that adds a carrier weapon's own entries to the weapon menu. |
| Modern Sensors (ModernSensorsMod fb54c93e) | Adapted (`chaff-launch-lookup=1, locations=2`). Its lookup of `ChaffCloud.launchChaffEffect` gets the fourth parameter 261216 added, `int cartridges = 1`. Without it the postfix that switches on a decoy round's own model and sensors is not installed and the plugin logs that part as off. |
| Ground Module Target (GroundModuleTargetMod b4fc72ba) | Adapted (`attack-property=1, locations=2`). `AI._objectToDestroy` is a field on 261116 and a property on 261216. The one read of it, which asks whether the player's unit still attacks a picked module, becomes the property call; as published that method cannot compile, and by the code a module pick is given up again at the plugin's next check. |
| PlanAcManagerMod 4404722a, KinematicRangeUncap 1ca0efd1, SecondThrustMod dc16f90f, WobbleStageControl 50660075 | Not changed and not claimed. Every game member they name, and every game method they look up by name, has the same signature on both builds. |

Every string and attribute name in the eight images was compared with the game members whose signature differs between the two builds; the four rows above are all that meet one. On the default branch, and on any build that is not in `data/game-builds.json`, MNO changes none of them.

A later upload of any of them has a new hash and loads as published, with MNO's "not reviewed" note, until it is reviewed again. `tests/KeelReviewTests.cs` checks all of them against the authors' images when the references folder has `workshop/keel-review/<Workshop id>/<file>` (taken from a PC capture; the repository never holds author DLLs).

## Build

```
integration/mno-loader/build.sh <output folder> <references folder>
```

The references folder is an extracted capture's `references/` (with `capture.json` one level up). The script checks every reference against `capture.json` and the key ones against the hashes `build-roslyn.ps1` pins, compiles with Roslyn from the .NET 8 SDK using the `build-roslyn.ps1` switches (no standard library, deterministic, optimised, C# 12, against the game's Mono profile), runs the claim generator on mono, and writes `MNO.Compat.dll`, `MNO.Preparer.dll`, `_info.ini`, the two licence notices, `generated/` and `build-receipt.json`. Two builds from the same inputs are byte-identical. The output folder must be outside the repository.

## The SEST beta mods under Keel (Keel flavour)

R16 builds SEST.RuntimeFixes.dll, SEST.ContactsFix.dll and SEST.IdentifyDataPaths.dll (the pack's `plugins` folder) against the fork's `AnchorChain.dll`. Under Keel, `AnchorChain.dll` is Anchor Chain's own (Workshop 1.3.0, or Keel's bundled 1.1.0), which has none of the fork's types. The only fork-only member these three mods use is `AnchorChain.BetaAssemblyPolicy.OriginalLocation` (6 call sites in the runtime, 2 in the UI follow-up, 1 in Identify Data Paths). They use no `BetaCompatibilityCalls` bridge and no other fork type, and name none by string. The other SEST Anchor Chain plugin R16 installs, `SEST.MenuBackground.dll`, was built against a stand-in for Anchor Chain 1.1.0 and names only `ACPlugin` and `IAnchorChainMod`, so it runs under Keel as it is. `SEST.BetaSafeBootstrap.dll` is the fork loader's own BepInEx entry and has no Keel flavour.

```
integration/mno-loader/build-keel-mods.sh <output folder> <MNO Loader build folder> <references folder>
```

builds the Keel flavour of the three mods from the same sources:

- they compile against the captured Workshop Anchor Chain 1.3.0 (c92dd936) and the `MNO.Compat.dll` of the given MNO Loader build, with the fork flavour's other references and `build.sh`'s compiler switches
- `src/KeelMods/BetaAssemblyPolicyShim.cs` is added to each mod: an internal `AnchorChain.BetaAssemblyPolicy` whose `OriginalLocation` calls `MNO.Compat.Paths.OriginalLocation` (Keel's `SourceOf`, else `Location`), so the unchanged call sites compile to a call inside the mod itself
- the sources are copied to a staging folder, where each mod's plugin file gets one line above its `[ACPlugin]`: `[ACDependency("io.github.sest-hobby.mno-compat", "1.0.0", null)]`. Keel's planner reads `[ACDependency]` on an Anchor Chain plugin as a hard dependency, and MNO Compat's `[BepInPlugin]` entry in the MNO Loader folder meets it, so with that folder off Keel keeps the mods out with a reason instead of letting them fail on a missing `MNO.Compat`. The script stops unless the staged file is the original plus exactly that line.
- the UI follow-up and Identify Data Paths pin the Keel flavour's own SEST.RuntimeFixes.dll hash, as the fork flavour pins its own, so the three are installed together

The plugin GUIDs, names, versions, before/after lists and assembly versions stay R16's. No file in the repository is written, so the fork flavour (`build-roslyn.ps1`, `build.py`, the R16 candidate and its receipts) is untouched. Two builds from the same inputs are byte-identical. Installing the Keel flavour into the pack's `plugins` folder is SETUP's job and is not done here.

## Tests

```
integration/mno-loader/tests/run-tests.sh <build folder> <scratch folder> <references folder> [Keel source folder]
```

`tests/PreparerTests.cs` plays Keel's part through reflection only. It reads the metadata as data, calls `BeginPass` and then `Prepare` for every DLL in the captured Workshop set in a stable order, applies Keel's rules to each answer and compares the outcome with the R16 fork, which it builds from the unchanged sources and loads by reflection. It also runs a second pass on the same cache, a pass with a wrong `NativeModuleSha256`, a re-uploaded pin, a seeded loaded name, four probe DLLs built from `tests/probes` (entry shapes no captured image has: an internal `[ACPlugin]` class, an `[ACPlugin]` class without `IAnchorChainMod`, one class with both attributes, and a public Anchor Chain entry with a BepInEx backup), the Keel flavour of the three SEST mods (each must be `Unchanged` with no warnings) and `OriginalLocation` with and without a stand-in for Keel.

The script builds the Keel flavour twice (the two must be byte-identical) and the fork flavour of the same three mods with the same compiler. `tests/KeelModTests.cs` then reads each Keel-flavour image with Cecil and checks that it:

- references R16's assemblies plus MNO.Compat, with `AnchorChain` 1.3.0.0, and never AnchorChain.Preloader, MNO.Preparer or Keel
- has no type or member reference to a type that is in the fork's `AnchorChain.dll` but in no Anchor Chain release given, and no such name in a string
- resolves every type and member against the game, BepInEx core, MNO.Compat and Workshop Anchor Chain 1.3.0, and again against Keel's bundled 1.1.0 (`lib/AnchorChain.keel.bin` of the Keel source folder, read as data; without it those checks are reported as not run)
- has the fork flavour's types, fields, attributes and IL in every method body, plus the shim, which calls only `MNO.Compat.Paths.OriginalLocation`, at every site where R16 calls the fork
- is one public Anchor Chain entry that Keel finds, with R16's `[ACPlugin]` and the one `[ACDependency]` on MNO Compat, which MNO Compat 1.0.0 meets

The R16 images serve as a control: they must fail the resolve check. KeelModTests also checks that MNO.Compat and MNO.Preparer name no Anchor Chain assembly, that `SEST.MenuBackground.dll` resolves against both Anchor Chain releases, and, for the 14 images the preparer pass adapted, that every Anchor Chain type and member they name is in both releases and every bridge resolves in MNO.Compat. `tests/KeelReviewTests.cs` checks MNO's Keel-only review (above) when the author images are in the references folder, and is reported as not run otherwise. With Custom Loadout Editor's images there, `tests/ClmTranspilerProbe.cs` runs the editor's own transpiler on the instructions HarmonyX reads from the captured `FlightDeck.LoadStateFromFile`: the published image must produce the patch the PC rejected (key local 10, an int; task a copied `ldfld`), MNO's image the intended one (key local 16, the string `doesKeyExist` checks; task the local just stored), with nothing else changed. Compiling the patched method needs Unity's runtime, so that last step is checked by shape. `tests/GhostSharkTranspilerProbe.cs` does the same for the Ghost Shark editor's `KeepLaunchDepth` on the captured `WeaponSystemLauncher.OnUpdate`: the published image must throw as the game log shows, MNO's image must add one instruction (the cast becomes `ldarg.0; call DepthCheckedHost`), leave the result in the Submarine local the depth block reads, with no read of that local outside the block and nothing else changed. `tests/JmsdfLookupProbe.cs` runs each JMSDF plugin's own start against the captured game with `Harmony.Patch` recorded instead of applied: the published image stops where the game log shows, MNO's image reaches every hook, and every hook's parameters fit the game method it lands on. `tests/WorkerRoomTests.cs` hands Prepare calls over beside a 12 s Parallel loop like the game's: without a pass a new job waits for the loop's end, during a pass each call comes in at once. The script then runs the fork's own `assembly-preload-policy`, `beta-api-regressions` and `loader-source-contracts` groups.

## Licence

MNO Loader is Copyright (c) 2026-2027 SocRefleX27 / SEST-DEV, all rights reserved; see `LICENSE.md`. Version 1.2.8 and earlier were published under MIT. The Anchor Chain code that the build links from `integration/beta-anchorchain/source` keeps its own MIT notice, Copyright (c) 2025 SeaPower-Modders, in `integration/beta-anchorchain/LICENSE.md`. Both DLLs contain code under both notices, so `build.sh` copies both into the mod folder, as `LICENSE.md` and `LICENSE-beta-anchorchain.md`, and lists them in `build-receipt.json`.

## PC test pack

`pc-test/` holds the owner's test of MNO Loader on a local build of Keel with the hook patch: the walkthrough, the four step scripts, the play test checklist and `build-pack.sh`. See `pc-test/README.md`.

## Still open

- Keel's side of the hook exists only as a proposed patch (keel-preparer-hook.patch, not merged upstream). An offline run of that patch's own scanner and preparer pass against the build before the MV-22 Deck Operations adapter and the captured Workshop set (on mono) agreed on every key and value: 26 claims read, 11 images accepted, none rejected, the adapted companion loaded first, `SourceOf` and `OriginalLocation` giving the Workshop paths. That run is not part of this repository, because it uses Keel's code. It has not been repeated for the current build (27 claims, 12 images adapted in the preparer tests).
- The adapted images import `MNO.Compat.Paths.OriginalLocation` through runtime reflection, so their base-library reference is the running runtime's. Under the game's Mono this is mscorlib, as intended. Under .NET 8 it would be System.Private.CoreLib, and MNO's own reference check then keeps the image out, so the preparer must run on Mono.
- Whether Mono hands UAVWorkshopEntry the preloaded adapted JiutianReferenceUnits instead of loading the Workshop copy has not been tested in the game.
- SETUP (trust line, load order, hash lock, installing the Keel flavour of the SEST mods, and taking the R16 fork loader out: `BepInEx/plugins/SEST.BetaSafeBootstrap.dll` and the `BepInEx/config/SEST-BetaAnchorChain` payload with its `enable.flag`) is not part of this folder.
- The Keel flavour has not run in the game. Identify Data Paths still checks that BepInEx's `0Harmony.dll` is 1a21cc03, the copy R16 was reviewed with; whether the BepInEx that KeelSetup installs carries the same file has not been checked.
