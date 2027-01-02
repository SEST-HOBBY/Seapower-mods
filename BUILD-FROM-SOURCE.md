# Building MNO's code from source

Modern Naval Operations and MNO Loader ship seven compiled plugins on the Steam Workshop (six before
1.2.26, which brought ground missions). This page says which source each one is built from, how to
build it, and which SHA-256 the build must give, so that anyone can check the Workshop files against
this repository.

State of 2 January 2027: Modern Naval Operations 1.2.28 (published)
([Workshop 3849057685](https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685)) and
MNO Loader 1.2.8 (published, [Workshop 3857664985](https://steamcommunity.com/sharedfiles/filedetails/?id=3857664985)).
Each release adds a block under "Expected results".

## What ships

| File | Workshop item | Built from | Script |
|---|---|---|---|
| `MNO.Compat.dll` | MNO Loader | `integration/mno-loader/src/Compat`, `integration/beta-anchorchain/source/BetaCompatibilityCalls*.cs` | `integration/mno-loader/build.sh` |
| `MNO.Preparer.dll` | MNO Loader | `integration/mno-loader/src/Preparer`, and the policy and 12 adapter files of `integration/beta-anchorchain/source` that `build.sh` lists | `integration/mno-loader/build.sh` |
| `plugins/SEST.RuntimeFixes.dll` | MNO | `integration/beta-feature-parity/runtime` | `integration/mno-loader/build-keel-mods.sh` |
| `plugins/SEST.ContactsFix.dll` | MNO | `integration/beta-feature-parity/ui` | `integration/mno-loader/build-keel-mods.sh` |
| `plugins/SEST.IdentifyDataPaths.dll` | MNO | `integration/beta-feature-parity/identify` | `integration/mno-loader/build-keel-mods.sh` |
| `plugins/MNO.GroundWar.dll` (from 1.2.26) | MNO | `integration/ground-war/core`, `integration/ground-war/dcm`; its data in `plugins/ground/` is `integration/ground-war/pack` | `integration/mno-loader/build-keel-mods.sh` |
| `plugins/SEST.MenuBackground.dll` | MNO | `integration/menu-background/SestMenuBackground.cs`, `stubs/AnchorChain.cs` | `integration/menu-background/build_plugin.py` |

Each of the three SEST Keel plugins also compiles `integration/mno-loader/src/KeelMods/BetaAssemblyPolicyShim.cs`;
`MNO.GroundWar.dll` uses the Runtime's copy of it.
`build-keel-mods.sh` copies the sources to a staging folder, adds one line above each plugin's
`[ACPlugin]` (`[ACDependency("io.github.sest-hobby.mno-compat", "1.0.0", null)]`) and generates a
one-line file that pins the Runtime's SHA-256 into the others. It checks that the staged copy is
the original plus exactly that line. Nothing else is generated.

## What you need

- Linux or Windows with Bash, and the .NET 8 SDK. The compiler version decides the bytes:
  - MNO Loader 1.2 and 1.2.4 were built with SDK 8.0.134 (Roslyn 4.8.0-7.25569.25).
  - The three Keel plugins of MNO 1.2.2 to 1.2.22 were built with SDK 8.0.428, as are those of 1.2.23 to 1.2.28, with the ground missions plugin from 1.2.26 (Roslyn 4.11.0-3.25569.22).
- The game's own assemblies, which are not in this repository and may not be redistributed: a
  `references` folder with `managed/` (from `Sea Power_Data\Managed`), `bepinex/core/` and the
  captured Anchor Chain, and its `capture.json` one folder up. The scripts check every reference
  against the capture and the key ones against pinned hashes, and stop on any other file. The
  build is for Sea Power 0.9.3-261216, `Seapower-Scripts.dll` SHA-256
  `adc9a5677d2b3cda087e66e38050e65daed14445d2b37b533f5f9937e90f8a74` (`data/game-builds.json`).
- Nothing from the game, BepInEx or another mod is compiled into the DLLs.

## Commands

```bash
# MNO Loader (two DLLs)
integration/mno-loader/build.sh  <out>/loader  <references>

# The Keel plugins; the second argument is the Loader build they call
integration/mno-loader/build-keel-mods.sh  <out>/plugins  <out>/loader  <references>

sha256sum <out>/loader/*.dll <out>/plugins/*.dll
```

The output folder must be outside the repository. Compiler switches, the same in both scripts:
`-nostdlib -noconfig -deterministic -optimize+ -debug- -langversion:12 -platform:anycpu`. Two
builds from the same inputs give the same bytes.

## Expected results

### MNO 1.2.28 (published 2 January 2027)

SDK 8.0.428. With MNO Loader 1.2.8. Record: `docs/releases/1.2.28/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `00677c74b2c6842859b65e8ebffe2c67d754980afa29584d605190d0643d1ae4`; with hotfix 1 `18b6e513c1208869a126812e2b7102b39285c19a4dcf3a0886e18d377e12a29e` |
| `plugins/SEST.ContactsFix.dll` | `08b802f5825a5d1dce07210ed4bf98c778272854fbffd678264b45807d7f03a5`; with hotfix 1 `33a928403436d542ae5a6d5af5c2d1c89398769a779612f059448c3eb48b8fee` |
| `plugins/SEST.IdentifyDataPaths.dll` | `4f438bd84f98bcca452f26d488a8c3bc82ac9cd22f55655dd237befe8c55fc69`; with hotfix 1 `6ac07b8be198ebd0dc512625b71588bb6df82c7f6329a35e20d3b8b3b1e2f1ec` |
| `plugins/MNO.GroundWar.dll` | `5e5f7773d5bc6560d2b5ca5746e2c0d44f5f1cf61530eb15a2eed7546d9aa1c7`; with hotfix 1 `ccadfba09345b8c483f89e7bec253f1bda89723b796d6fd88a4e3c639778f452` |

### MNO 1.2.27 (published 2 January 2027)

SDK 8.0.428. With MNO Loader 1.2.8. Record: `docs/releases/1.2.27/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `931e4f62295be826ba33ab6dd82556975bfed8e81f2ac2787cda5a07f1e3b7be` |
| `plugins/SEST.ContactsFix.dll` | `8f4b529536a289a52ea526258ec14c9b24d0e7433713c85e295ab333a9f48cff` |
| `plugins/SEST.IdentifyDataPaths.dll` | `3a898744639a41d6da3da5e538096a4ed8805eb2b6a58bbd6b9b78df5cf93fa7` |
| `plugins/MNO.GroundWar.dll` | `6cba038dbd14629c20ae5cc59a8a77a1efa58b694e88fca276c2ced3bd076e92` |

### MNO 1.2.26 (published 2 January 2027)

SDK 8.0.428. With MNO Loader 1.2.8. Record: `docs/releases/1.2.26/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `34ac0a5e30b183c12efdb6cf6682b2710d9c4f4d6aee982327f802ed7a013f81` |
| `plugins/SEST.ContactsFix.dll` | `c7b35a4d82cb63f853231f785d97ca4c18e4e1189032d44d3c37ccec73d89ca6` |
| `plugins/SEST.IdentifyDataPaths.dll` | `4c3e026e7c765134873b696c9424a45d51b7562117915e1eb4ec21f0488688cb` |
| `plugins/MNO.GroundWar.dll` | `659ef800cea5e7e5cad2bd6399738713b052eb8dfee8dc829d3ea5a05583f30e` |

### MNO 1.2.25 (published 1 January 2027)

SDK 8.0.428. Record: `docs/releases/1.2.25/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `c64efecb02afd69eb73decaab3c81b8acd2a0489fb9edd210456febb3a631f31` |
| `plugins/SEST.ContactsFix.dll` | `f7c069da6871ee41f5f2fe96656e6532ddfb4bc92ab6518d55f87f6fc53c4829` |
| `plugins/SEST.IdentifyDataPaths.dll` | `31766f094acc0678c3ec608be8a69bf54bb399d140e963f7a3e0099c8dbf1064` |

### MNO Loader 1.2.5 (published 27 December 2026)

SDK 8.0.134. Record: `docs/releases/1.2.15/loader-build-receipt.json`.

| File | SHA-256 |
|---|---|
| `MNO.Compat.dll` | `8e16fef2ed3161ed2f3d453fd62f58727c4130d267673e5a0f6bbaa219b344fd` |
| `MNO.Preparer.dll` | `690a0b1de8c8179dc736d1d5978ce64caedaa4e4482bbe282ad326c5f4f1e9d6` |

### MNO 1.2.24 (published 1 January 2027)

SDK 8.0.428. With MNO Loader 1.2.8. Record: `docs/releases/1.2.24/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `f6cb825e9502fe5dda11b975b67be0e9832e2729c83ff31c8540e86605772f3f` |
| `plugins/SEST.ContactsFix.dll` | `c7bf5e273947db42af4c9a2fb65e3e86f52b6a7fe9b368209d08779b29cc8759`; with hotfix 1 `6435ed88b8d51122980e1ce278dad2f48809ff900f59804613878dea8f3f269e` |
| `plugins/SEST.IdentifyDataPaths.dll` | `f9c6d78fc32e5d7cecfa45e7831078e134abc8ded957bbc82918b6f29013f36f` |

### MNO Loader 1.2.8 (published 1 January 2027)

SDK 8.0.428. For MNO 1.2.23 hotfix 1, whose three plugins are 1.2.23's. Record: `docs/releases/1.2.23/loader-1.2.8-build-receipt.json`.

| File | SHA-256 |
|---|---|
| `MNO.Compat.dll` | `8e16fef2ed3161ed2f3d453fd62f58727c4130d267673e5a0f6bbaa219b344fd` |
| `MNO.Preparer.dll` | `6cabdb8a1933007ad5a8db962be60cf4bfdea538c8465e01783e78cf4df09713` |

### MNO 1.2.23 (published 1 January 2027)

SDK 8.0.428. With MNO Loader 1.2.7. Record: `docs/releases/1.2.23/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `075308d3217b57637b95f62b9c45372f3d4a204d89cb87735a03860c9e54a92f` |
| `plugins/SEST.ContactsFix.dll` | `ac7c5b2ecf9474877e8786d9e50a7b934abc8b3e83e73370770822ea49ab94c8` |
| `plugins/SEST.IdentifyDataPaths.dll` | `a5cecebe7b26fe0022329cd3fc998f268c805fe2c47a965f85e43d90cf8bd388` |

### MNO Loader 1.2.7 (published 1 January 2027)

SDK 8.0.134, as 1.2.6. Record: `docs/releases/1.2.23/loader-build-receipt.json`.

| File | SHA-256 |
|---|---|
| `MNO.Compat.dll` | `8e16fef2ed3161ed2f3d453fd62f58727c4130d267673e5a0f6bbaa219b344fd` |
| `MNO.Preparer.dll` | `13c3cbf857d338cca3bcc3a6ad0dc712fae171ae3eb9b8628a4c4215f37d5f94` |

### MNO 1.2.22 (built 31 December 2026)

SDK 8.0.428. With MNO Loader 1.2.6. Record: `docs/releases/1.2.22/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `93d60f614132e956c83cb4f48cdb622c06f0504137e6c375695c19a96b159469` |
| `plugins/SEST.ContactsFix.dll` | `e5de6dce52114f55b41cda0f46e92cf1b0823b03e41c1bf4682f1fc36a837a40` |
| `plugins/SEST.IdentifyDataPaths.dll` | `703ddd9a8a96ec9ff50bc712b7f2a89cda4d5a36e388103e4f47ffbe72325150` |

### MNO Loader 1.2.6 (built 31 December 2026)

SDK 8.0.134, as 1.2.5. Record: `docs/releases/1.2.22/loader-build-receipt.json`. This is the build that was started on the owner's PC on 31 December (beta 0.9.3-261216b).

| File | SHA-256 |
|---|---|
| `MNO.Compat.dll` | `8e16fef2ed3161ed2f3d453fd62f58727c4130d267673e5a0f6bbaa219b344fd` |
| `MNO.Preparer.dll` | `7c9ba0195b0f4408971d845da9c54494bdb6a71d096627e3298372ab42a5d526` |

### MNO 1.2.21 (built 31 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.5. Record: `docs/releases/1.2.21/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `840a4b717a535c75b8a37e8b3b7ddc9907fed254df0a50ec37a497d56c2a9aee` |
| `plugins/SEST.ContactsFix.dll` | `69c0f561a5f90a97a980623fe7e1edc3c87581e44fd453bc3fa7053258e0b028` |
| `plugins/SEST.IdentifyDataPaths.dll` | `08051a207597732a32b328e4417d99b65cd27210be766524a2a2d68545db7ec8` |

### MNO 1.2.20 (built 31 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.5. Record: `docs/releases/1.2.20/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `7a41f86cf636e263d08f1ec5db25820e710c4ee9d2bac8d10c604bee4de01320` |
| `plugins/SEST.ContactsFix.dll` | `25118a54cb0562b9acf442d6c7dc05f9e822efa6fea5667e4c2d866c82b8aefc` |
| `plugins/SEST.IdentifyDataPaths.dll` | `866e4983579b57d3c598d29fafdaa45b8bdeaef71ab531f828a8cf9c629617ff` |

### MNO 1.2.19 (published 30 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.5. Record: `docs/releases/1.2.19/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `3effbe79481a7db776000c2f1116b0385891c68dde56bf7551493055eab142fb` |
| `plugins/SEST.ContactsFix.dll` | `868dde3bbd30dfccce8e9ec97ae4551e47f7d6ee091af7893b4aee6520d625bf` |
| `plugins/SEST.IdentifyDataPaths.dll` | `5183767ecf27e4d80827d887f54a4bd40d53dba63af7f46af1c3faab29aa48b6` |

### MNO 1.2.18 (published 30 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.5. Record: `docs/releases/1.2.18/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `a61dde9f0f1f89b037c5c9f218ace66286e1600c81a37a753d397a498cbe4997` |
| `plugins/SEST.ContactsFix.dll` | `60c4b3108fa9c662965f3cb740091157483812203c0bcba779449a7bf11a435d` |
| `plugins/SEST.IdentifyDataPaths.dll` | `4544d381d748602fc94b2e5cc2306bf7beca7bb1555815e6ab91fc2ab22116d1` |

### MNO 1.2.17 (published 29 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.5. Record: `docs/releases/1.2.17/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `841b19270bb994bfffcf7946675a9f98de4e2dc97fe090b66d33a5407e68bc1e` |
| `plugins/SEST.ContactsFix.dll` | `2224c13df57e2857091281cf0b27c6b4933ed75e2e354a74232f6e84dcfd2388` |
| `plugins/SEST.IdentifyDataPaths.dll` | `667a24fdafe6db58fde87b8e1db8e114d7be4afdaf32a1e0d7c9416d7ae2a66f` |

### MNO 1.2.16 with hotfix 2 (published 29 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.5. Record: `docs/releases/1.2.16/build-receipt.json`.
The first 1.2.16 upload was built from commit `4f8b3fe00`, hotfix 1 from `95ed04e9f`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `92b3644308ec2bd781c41004f9659575e4145ffc851b07a6621de6febccdc197` |
| `plugins/SEST.ContactsFix.dll` | `d52b235cffb0b7a4ac247f9399f8c740d052ad1fa5778486238083eea821c97f` |
| `plugins/SEST.IdentifyDataPaths.dll` | `83e5a4fd7b85eaa9258a32172de115814b475809905cafadcbbe81b62b2260cc` |

### MNO 1.2.15 (published 27 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.4. Record: `docs/releases/1.2.15/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `9317025620ebd8c3a67d4203eaf99e883856c1eb54d16ed4bd74f3793bf6d087` |
| `plugins/SEST.ContactsFix.dll` | `7fea44bc7ce0a524343fdfc3ad48fca5c2868e03268a26d47cee50f9b1f7e337` |
| `plugins/SEST.IdentifyDataPaths.dll` | `a488d112a2da01b293c814662c66f1645f872ff80480542556238cd5cf1a9d20` |

### MNO 1.2.14 (published 27 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.4. Record: `docs/releases/1.2.14/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `642683209ad9251cc8c95a2d90cdb3930c250d5d265c6d864adf3b98bf35c955` |
| `plugins/SEST.ContactsFix.dll` | `30c4d526989d42094b03b2ec60563e8dff069cbde02c488c0b014ff2854739c9` |
| `plugins/SEST.IdentifyDataPaths.dll` | `5ae1c23d1f054a5e7d14dbfdae2232fe3a1d73888ec10512edac6f498def57e7` |

### MNO 1.2.13 (published 27 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.4. Record: `docs/releases/1.2.13/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `c2291532e24c5e16ce7f15ced1f0405e9d62f97c9fb5a3e0dad0011743df3473` |
| `plugins/SEST.ContactsFix.dll` | `8021c25e5d4de9a4d3e173172fd73c293039f54aec19872bb298301a29e7514a` |
| `plugins/SEST.IdentifyDataPaths.dll` | `2573de4544fd40605480e2da5521c9d2148bd3365bbea451615f0663d023f4b3` |

### MNO 1.2.12 (published 27 December 2026)

SDK 8.0.428. MNO Loader stays 1.2.4. Record: `docs/releases/1.2.12/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `2f59a55369eef72b7876235163ca7a650e69a1a8c9ce37fee0e397b9f2a7ace1` |
| `plugins/SEST.ContactsFix.dll` | `8205b01bec07801b5e4aecf6cff180c4f115a80273394ad8f77385171ab839f9` |
| `plugins/SEST.IdentifyDataPaths.dll` | `e8ada63433c5b131ff0e43679ec68c34bcc6fa683f5fed377036632df2961025` |

### MNO 1.2.11 and MNO Loader 1.2.4 (published 26 December 2026)

SDK 8.0.428 for the three plugins, SDK 8.0.134 for the Loader. Record:
`docs/releases/1.2.11/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `MNO.Compat.dll` | `8e16fef2ed3161ed2f3d453fd62f58727c4130d267673e5a0f6bbaa219b344fd` |
| `MNO.Preparer.dll` | `64c2ff219e6e84f1124d81c479befad97151e82e96d80b8ed9a5964ec0939b0b` |
| `plugins/SEST.RuntimeFixes.dll` | `0df5e3b29a5b03c4a3caa7340a7d725593a153b448e50f01b2aa035376cdfe49` |
| `plugins/SEST.ContactsFix.dll` | `55e0d05a860bb159940f0543f2227a731387234e39cc630e0c646538e58ec8f8` |
| `plugins/SEST.IdentifyDataPaths.dll` | `d486eb0995cfe4a0ae0da5f9c0fddc2e9c83bbf06e020781fdb7070419d7b51c` |

### MNO Loader 1.2 (published 19 December 2026)

Commit `8f4bbde9f4512559476cf40144d2950d989f112c`, SDK 8.0.134.

| File | SHA-256 |
|---|---|
| `MNO.Compat.dll` | `9420649d8170453092d8fa8031f4779fa57e6f60cd86f364e0e129630682e4b7` |
| `MNO.Preparer.dll` | `f6feaf494cca282787e2fd79427b5c3c907b720d37fe797db3c6bbaa27f21635` |

Checked on 22 December 2026 in a clean machine: identical. The default branch after commit
`b0d911f9` carries later changes, so it gives the files of Loader 1.2.5 above.

### MNO 1.2.2 (published 20 December 2026, replaced by 1.2.3)

Commit `df53acd60783e42957d6d9019642d4347e931987`, SDK 8.0.428, with the Loader 1.2 build above
as the second argument. Record: `docs/releases/1.2.2/build-receipt.json`.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `aae611b02d02d708794c7182271ba04135aeda3deae347a68224dd4f9d9ddff2` |
| `plugins/SEST.ContactsFix.dll` | `16da1b45e9e0841f460306b936eed9eb4a0024592f3953e799395676312f8417` |
| `plugins/SEST.IdentifyDataPaths.dll` | `03f57db6469c6b83a118c8dd6114b8e9cbee1d9d5139264f5527df794bd8607f` |

Checked on 22 December 2026 in a clean machine: identical.

### MNO 1.2.3 (published 22 December 2026)

Commit `155f23bbe1fb17f69aa9e679ab01809c06d1a032`, SDK 8.0.428, with the Loader 1.2 build above
as the second argument. Record: `docs/releases/1.2.3/build-receipt.json`. MNO Runtime 1.15.0.
MNO Loader was not updated and stays 1.2.

| File | SHA-256 |
|---|---|
| `plugins/SEST.RuntimeFixes.dll` | `56cc4b714f16d4a63501bec7ccba96b6f5c9a0c5b5346b9c9a4c5829997fa358` |
| `plugins/SEST.ContactsFix.dll` | `07db591d70a3adab0db83b2be0123b32f6d4e683b8111db91527e5c3748d3267` |
| `plugins/SEST.IdentifyDataPaths.dll` | `ccc70469711b903b50124d911bbc9e6470b0d536a24470c80ae1bacdef17b57d` |

Checked on 22 December 2026 in a clean checkout of that commit: identical. The release's own check
found the same three files in the item as Steam delivers it (`docs/releases/1.2.3/README.md`,
"Publication").

The item was updated three more times on 23 December 2026: commit
`98e07de891e1e6e372087b8027bfc13cd70e6f0f` (four mission files of Northern Watch), commit
`387a09a64306c3cb85d8381fe35702df514c609c` (two files of Northern Watch mission 3) and commit
`e09b7d06090f1fa0a7a03a67dbe6d8d3413a95c2` (the Global Command Operations campaign definition). No plugin
source changed between the published commit and the last of them, and the build receipt is the same, so
the three files above are still the ones in the item.

### SEST.MenuBackground.dll (1.4.1, last changed 1 January 2027 for MNO 1.2.24 hotfix 1)

Shipped file: SHA-256 `568c6f028b47247cf26d2f75eb26604fbe431e84ebe6dfcd61259245f07d10c1`,
committed in the repository as a binary. It was built with Mono's `mcs`, which writes a new module
id into every build, so a rebuild has the same code and different bytes.

MNO 1.2.24 hotfix 1 ships that file; 1.2.23 and 1.2.24 shipped 1.4.0 (`f9dad783`, commit 714b1b9d). A coming update may build it with Roslyn instead, which is
deterministic:

```bash
# Unity reference assemblies: nuget.org UnityEngine.Modules 2021.3.33, lib/net45,
# package SHA-256 d32d34526d89958c63220d3a5ce26c5c44c11bfd411a2e1fbc3200088ef160c4
SW="-nostdlib -noconfig -deterministic -optimize+ -debug- -langversion:7 -platform:anycpu -nologo -warn:4 \
    -r:<base>/mscorlib.dll -r:<base>/System.dll -r:<base>/System.Core.dll"
csc $SW -target:library -out:<out>/AnchorChain.dll integration/menu-background/stubs/AnchorChain.cs
csc $SW -target:library -out:<out>/SEST.MenuBackground.dll \
    -r:<unity>/UnityEngine.CoreModule.dll -r:<unity>/UnityEngine.VideoModule.dll \
    -r:<unity>/UnityEngine.ImageConversionModule.dll -r:<out>/AnchorChain.dll \
    integration/menu-background/SestMenuBackground.cs
```

`csc` is `dotnet <sdk>/Roslyn/bincore/csc.dll`; `<base>` is Mono's 4.5 profile or the game's
`managed` folder. With SDK 8.0.428 this gave SHA-256
`b4ed9929080efce2935c4414980e2404696f77d995c73388f62b11550c72656a` (36,352 bytes) in three builds on
22 December 2026 from the 1.3.2 source, with either base library. That file has not been run in the game yet and is not
the one on Steam.

### Known differences between this repository and the Workshop files

- `SEST.MenuBackground.dll` on the Workshop is the committed `mcs` build described above. It is
  replaced by the deterministic build in a coming update.

## Licence

MNO's own code is © SocRefleX27 / SEST-DEV, all rights reserved. Versions
published with an MIT notice (for example MNO 1.2.24 and MNO Loader 1.2.8) stay under MIT. Anyone may
build the code privately to check the Workshop files against it. Terms: [`LICENSE.md`](LICENSE.md),
section 1. The Anchor Chain code MNO Loader builds on keeps its own MIT notice
(`integration/beta-anchorchain/LICENSE.md`, shipped with MNO Loader as `LICENSE-beta-anchorchain.md`).
