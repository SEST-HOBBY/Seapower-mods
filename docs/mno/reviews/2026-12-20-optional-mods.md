# Optional mod compatibility — 20 December 2026

Reviewed the owner's private capture from 00:07 AEST on 20 December. It proves installation of the optional items, but the newest log stops at the compatibility prompt. The older completed Keel report does not include the newly enabled options. No standard-profile or upstream Workshop item changes are included here.

## Implemented on the maintenance branch

- AAR 0.8.6 (Workshop 3852242240, SHA-256 8fc8bde20aff162b090968872e27aca3028bb0df0d3f3614ee41f2584d82e9ea): the one obsolete tanker-warning call gets the native optional string default on the 261216 beta. The three Assembly.Location reads are routed back to the original Workshop directory by the existing shared rule. The adapter is limited to the captured hash and precise call site. It does not alter refuelling fuel transfer or override aircraft data.
- The native-member inspector now uses an exact nested native type lookup when Cecil's resolver fails. AAR revealed false positives for native nested types that are present in the game, including ObjectCodeAnimationSequence/Data. Field and method fallbacks still require matching full signatures; nonexistent members remain errors.
- Duplicate notices now distinguish byte-identical copies from differing images. Required mods can stay ticked for their data, but a different DLL is not declared interchangeable simply because it shares the assembly name.
- Five new study items are retained in the owner's subscription watch. They are not in the standard MNO load order or Required Items.

Offline checks used the exact captured 261216 game and AAR DLL plus the previously captured, pinned November 30 Unity/BepInEx dependencies. The required reference hashes for the loader build match the existing build script. The set is a combined local test input, not a complete contemporary PC capture. No author DLLs or game DLLs are tracked.

The new optional test checks the old missing warning, adapted audit, complete direct native member resolution, persisted adapted image, a negative nested-field fixture, the actual Keel Prepare contract and unchanged author source, and both duplicate outcomes. Run it through the loader tests with the captured AAR DLL at `references/workshop/keel-review/3852242240/AARMod.dll` and 261216 native; otherwise its explicit standalone arguments are the built MNO folder, native DLL within its managed reference folder, and captured AAR DLL. In-game behaviour, full current capture and default 261116 remain to be verified.

## AAR profile overlap

Compared the 99 matching aircraft files using their captured [AerialRefueling] sections. Four aircraft disagree on a shared tanker/receiver system key; this is a data difference requiring reconciliation before activation.

| Unit ID | MNO native refuelling data | AAR profile |
|---|---|---|
| br_a330_mrtt | Probe and drogue | Boom and probe/drogue |
| sp_a330_mrtt | Probe and drogue | Boom and probe/drogue |
| uk_a330_mrtt | Probe and drogue | Boom and probe/drogue |
| ch_e3d | Boom and probe/drogue receiver | Probe/drogue receiver only |

There are further controller-specific settings with different field names and units. For example the A330 profile has per-station rates and local station coordinates, while MNO specifies native transfer rates, speed bands and model-relative points. The AAR DLL also reads its own profile files. A match in one INI key does not prove the two controllers share the same configuration. Retain MNO's existing generated data and test both controller modes separately before reconciling.

## Remaining optional work

| Item | Evidence and next step |
|---|---|
| Pacific 2027 | Actual fork DLL assembly 1.0.5.0 SHA d70748b0eab591f4c86bf49a0bed704ffff1eb867fe3ffcce86be68775a80bb4 contains namespace DynamicCampaignModFork. Full Cecil inspection now finds 12 unresolved native references (10 methods/fields plus MapTileLayer and Scheduler types). Ordinary DCM adapters cannot be automatically applied: their checked methods and globe identity refer to ordinary DCM. Write and review a separate fork port, including rendering, draw layer, map scheduler, fuel refresh, deck launch, engagement ranges, night sensors and changed ECM. Do not guess equivalence of _jamEffectiveness and _jamEffectivenessDb. |
| Pacific 2027 Extras | The two plugins resolve all direct native references on 261216. MALD-N standalone versus Extras shares plugin ID local.adm160n.decoy, same aircraft, squadron, ammunition and material INIs (byte-identical in this capture versus the repository's standalone data). DLL hashes differ (standalone 73198a9f from earlier report, Extras 19dd8f4b). The existing assembly-name duplicate gate and data load order should retain the first copy. Verify one plugin runs in the new log and launch-to-drone conversion happens once. No subscription removal. |
| True Squadron KC-10A | Direct native member and field-layout checks pass. Requires AAR. Test the dependency and stock aircraft identities after AAR controller test; compare the 99 MNO/AAR overlapping aircraft configuration IDs for precedence. |
| Reefwatch | Both DLLs pass full direct native member and field layout checks. Its alpha metadata describes fixed stowed variants, sensor selection and depth handling. Check editor placement, motion, deployment and persistence in standalone test before any GCO economy integration. |
| Ghost Shark XXL | Author's packaged README explicitly requires an experimental shared Echidna bridge and matching XL package and states the model has not been started in Sea Power. Standard XL 0.6.13 is not sufficient evidence. No compatible bridge is in the optional capture. Keep disabled until a matching author build is available; no attempt to generate or distribute an unverified third-party bridge. |
| DCM Ground Forces and Construction | Full native reference and layout checks pass on the beta; separate game acceptance for economy, map, persistence and performance remains necessary. |

The portrait manifest contains seven additional US faces and 58 total eligible files across eight navies. The prior 13 retained US portraits should become 20 when Pacific actually loads. The source is read in place, subject to the existing author-agreed loaded-assembly gate.

Continue 1.2 playtesting on the installed build. When ready, test one isolated optional change at a time with a fresh save. Leave AAR/KC-10/XXL/Reefwatch off in the baseline. Capture the same completed session's Keel report and Player.log; check for the actual fork start and per-navy import lines, then the MALD-N duplicate decision. The compatibility changes above are source changes only; do not promote them to a shared branch or Steam until reviewed.
