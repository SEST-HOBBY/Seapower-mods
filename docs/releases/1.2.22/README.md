# Modern Naval Operations 1.2.22

State on 31 December 2026: **published.** The owner, 31 December 14:04 UTC: "Put together next update."; 15:51 UTC, on the card: "Upload now, the PC is free". MNO Loader 1.2.6 went to item 3857664985 at about 16:04 UTC and MNO 1.2.22 to item 3849057685 at about 16:09 UTC, both through the game's uploader on the owner's PC. Then the five Required Items and the five collection entries were added, and the item descriptions, the collection text, "Known issues in 1.2.22", "READ FIRST ... (1.2.22)" and the mod list topic were posted (`STEAM-PAGES.md`), done by 16:25 UTC. Read back from the public pages at 16:26 UTC: 218 Required Items shown (217 mods and MNO Loader; Euromod - Anchorchain Expansion Pack 3784474738 is on the list but Steam does not show it, as before), the collection shows the same plus MNO, both descriptions are the new ones. Steam showed its "awaiting analysis by our automated content check" banner on both items right after the upload; it was gone when the pages were read back. The Workshop watch on the PC at 15:53 UTC, before the upload: 20 Required Items updated since the fingerprints, two rounds moved between mods (usa_agm-114m_bf, usa_agm-114r_mp), no unit gone. In the game this release was started once, before the face counter fix (see "In the game"); the uploaded build itself has not run in the game.

An update of Workshop item 3849057685, over the published 1.2.21: 93 files are written, 54 of them new, and none is removed; the item goes from 7,375 to 7,429 files. The three SEST plugins are built anew (Runtime 1.33.0). **MNO Loader goes to 1.2.6 with this update** (owner's card, 31 December 14:03 UTC: "With the next MNO update"), so Keel asks every player to Trust MNO Loader once. **Five Required Items join** (218 in all), and the load order has 220 entries.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.21 item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| Republic of China Armed Forces (3836580322) with the two mods it requires, General Dynamics F-16D Block 40 Barak II (3505388387) and Euromod - Cold War Dutch Navy Mod (3786522899). Owner's card of 31 December 06:42 UTC: "Keep both, GCO moves to ROCAF". GCO's Taiwan: Zuoying naval base, Hualien, Ching Chuan Kang and Pingtung on the mod's own airfields, Hai Kun and the 2026 Kang Ding kept from Modern ROC Navy; prices, years, reload files, a land map baked again for the four bases (279 bases) | PR 183, `mods-source/3836580322`, `integration/world-sandbox/home_bases.py`, `submarines.py`, `coastal_batteries.py`, `integration/combat-costs/mappings.json` |
| Turkish Navy Mod (3865216392): prices, years, reload files; Golcuk has 2 Barbaros, 2 Salihreis, 4 Gabya, 4 Kilic II and the mod's Preveze class boats | PR 183, `mods-source/3865216392` |
| RORO, Coaster and Dredgers (3866843292): 12 merchant ships with prices; the car carriers and ferries sail in China's convoys and the world's traffic | PR 183, `mods-source/3866843292`, `integration/world-sandbox/build_dynamic_campaign.py` |
| Load order: Republic of China Armed Forces directly above Modern ROC Navy (its three Hsiung Feng rounds are the ones read), RORO above it, Turkish Navy Mod below Euromod - Turkiye Navy, the two mods ROCAF needs last (the Barak's copies of 15 shared US rounds lose to every mod above). Every other mod keeps its place | `data/load-order.tokens.txt`, `integration/edition/overrides/LOAD-ORDER.txt`, `REQUIRED-MODS.txt`, `MOD-LIST.txt` |
| MNO Loader 1.2.6: on the public beta nine of Republic of China Armed Forces' plugins start (their own check of the game's code is brought to the beta's, row by reviewed row). MD500 Hangar, GPS Glide Guidance, Air HF3 Flame and Land Visuals stay off there. 66 claims | PR 183 at 9548b888, `integration/mno-loader/src/Preparer/KeelReview.Rocaf.cs`, `loader-build-receipt.json` |
| Task Force campaigns: the commander's face is chosen on the campaign's start page, in the Commander Setup box; the Service Record says "Choose a face" and keeps its arrows for a confirmed commander (owner, 31 December: "There doesn't appear to be a way to choose your commander") | PR 184, `runtime/TaskForcePortraitStart.cs`, `TaskForcePortrait.cs` |
| MNO's add-ons to Pop-Out Windows, Group Manager, Contact Log, Combat Cost Tracker, Coordinated Strike Tool, USS Lexington, Identify Expanded and Topographic Map keep running on a new version of that mod when the methods they touch are unchanged. `AuthorNewVersions=0` brings back the old rule | PR 185 at 0d224233 (its first commit only), `runtime/AuthorFit.cs`, `AuthorContracts.cs`, `data/author-contracts.json` |

Not in it: the second part of PR 185 (MNO's whole copies of other authors' unit files giving way to a changed original; it hooks every ini read and has not run in the game), the Kirov mod's Admiral Nakhimov and Frunze as ships of a starting fleet (both are in GCO's price list and shipyard), Zubr LCAC, a Taiwan theatre for the land war.

Looked at and left as it is: the F11 window that was hard to read over the globe in the PC check of 1.2.21 stands on the owner's own see-through setting of 25 % (`SEST\window-see-through-v1.txt`: `CumulativeCombatCostsViewModel#SestCostWindow=25`); the button left of its X sets it back to Solid. The order message that opened on top of it is Dynamic Campaign Mod's own notice, which has to be acknowledged.

## Hotfix 1

State on 1 January 2027: **published** at 01:06 UTC through the game's uploader on the owner's word (7,440 files; the upload copy matched the 30 files of this hotfix by SHA-256). The change note is on the item's Change Notes page and the player who reported it was answered in the Bug reports topic. Not yet seen in the game. One difference from this record: the published `gco_briefing/manifest.json` (SHA-256 a0108536...) carries the two builder-only `inputs` hashes of the machine that built the upload; the file recorded here (93e22949...) holds the hashes the release build gives. The game does not read those two lines, and the next update writes the file again.

A player's report on the item's page (Justin, 31 December 2026): "it seems the Sea Lynx is broken. When trying to start a new campaign or loading an existing one it alway complains that the german, french, dutch an british Sea Lynx are missing even though the mod is active". Euromod-Sea Lynx (3455931957) published "Update 1.3: Complete rework of the mod!" on 31 December about 16:59 UTC, 50 minutes after MNO 1.2.22. Its six helicopters `de_sea_lynx_mk88`, `fr_sea_lynx`, `fr_sea_lynx_4`, `nl_sea_lynx`, `nl_sea_lynx_D` and `rn_sea_lynx` are gone; it now ships `fr_lynx_mk2`, `fr_lynx_mk4`, `rn_lynx_has`, `rn_lynx_has3`, `rn_wildcat_hma2`, `rnn_sh-14a/b/c`, `rok_mk99` and `rok_mk99_a`. Global Command Operations names the old ones, so Dynamic Campaign Mod refuses new campaigns and saves. Euromod - Modern German Navy's `ger_sea_lynx_mk88` is an alias of `de_sea_lynx_mk88` and broke with it.

MNO keeps the six old names as its own `#!alias` units with their squadrons (`integration/world-sandbox/legacy_units.py`, `LEGACY_AIRCRAFT_ALIASES`): the French and British ones and the two Dutch ones stand on the reworked mod's helicopters, the German Mk 88A on Euromod - Modern British Navy's `rn_sea_lynx_mk8` with squadrons under Germany, because the rework has no German Lynx. So saves, other mods' flight decks and the German mod's own helicopter resolve again. New campaigns sell the new helicopters. 30 files are written (12 new) and one is deleted, `aircraft_overwrite/de_sea_lynx_mk88_navy_SEST.ini`, a sonobuoy patch of the old German file. `gco_briefing/banners.bin` keeps its published bytes: battles keep the photo of a type a running career may still hold under its old name (`build_battle_briefings.py`).

Checked outside the game: `tools/build_all.py --from-scratch`, the repository's tests, `rebuild.py --check`; every alias target has a unit file in the owner's Workshop folder. Not run in the game.

Left as it is: the German Sea Lynx is no longer on GCO's purchase list; `test_unit_dates` is red, because the six rows of `service-dates.tsv` and rows for the new helicopters regenerate `UnitYearsTable.cs`, which needs a Runtime build; the new helicopters have no own Gallery photo; the stat patches for the six old names now lie on the aliases.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins (.NET SDK 8.0.428; the same tools rebuilt 1.2.21's published plugins byte for byte before this build). `loader-build-receipt.json` is MNO Loader 1.2.6 (.NET SDK 8.0.134, as 1.2.5): MNO.Compat 8e16fef2 unchanged, MNO.Preparer 7c9ba019, the build that was started on the owner's PC on 31 December.

    python3 docs/releases/1.2.22/rebuild.py --check
    python3 docs/releases/1.2.22/rebuild.py --item-list FILE

## Checks

Outside the game, 31 December, in the cloud:

- `tools/build_all.py --from-scratch` gives the committed pack (all 30 packs).
- The published 1.2.21 plugins rebuild byte for byte with the same tools, so the three new plugins differ only by their sources.
- Review tests of the plugins against beta 0.9.3-261216b, Dynamic Campaign Mod 1.0.7 and both UNREP plugins: 103 of 103.
- MNO Loader 1.2.6 against the stored reference set: Preparer 2,153 of 2,153, Keel flavour of the plugins 161 of 161. The Keel review group did not run to its end here (four of the stored author images are older than the reviewed ones), so the checks of the nine Republic of China Armed Forces plugins were not repeated for this record; pull request 183 ran them 206 of 206.
- `tools/tests`: 1,241 pass, 59 skipped, 2 fail. Both failures are also there on the published 1.2.21 commit in the cloud: the briefing rebuild (picture library version) and the strict release consistency test (advisory lines about the archived 1.0 support files).

In the game, 31 December 15:17 to 15:30 UTC, one start on the owner's PC (beta 0.9.3-261216b, the 220 entry load order with the five mods on): Keel asked to Trust MNO Loader 1.2.6, then 125 mods ran. Errors only for the three Republic of China Armed Forces plugins left off (MD500 Hangar, GPS Glide Guidance, Air HF3 Flame). The Task Force start page shows "Choose a face" with the photo and the arrows, and the arrows change the face and the first name. Global Command Operations opens and so does its new game form. The count under the face was cut off by the right arrow; the arrows were narrowed after that start (start page and Service Record) and the plugins rebuilt, and that fix has not been seen in the game. Not seen: the Service Record, a battle, Taiwan's and Turkey's forces on a map, the default version 0.9.3-261116.

## To publish (each step on the owner's yes)

1. Workshop watch on the PC right before the upload.
2. MNO Loader 1.2.6 to item 3857664985, then MNO 1.2.22 to item 3849057685 with `STEAM-CHANGE-NOTE.txt`.
3. Required Items of MNO: add 3836580322, 3505388387, 3786522899, 3865216392, 3866843292 (218). The collection 3812390790: the same five (220 with MNO Loader and MNO).
4. Item description, the pinned topics "Known issues" and "READ FIRST", the mod list topic and the collection description.
