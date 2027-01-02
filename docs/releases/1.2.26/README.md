# Modern Naval Operations 1.2.26

State on 2 January 2027: **published** to Workshop item 3849057685 at 04:39 UTC through the game's uploader, on the owner's word of 02:47 UTC ("Put it on Steam as well.") and choice of 02:56 UTC ("Yes, upload, pages and six mods"). It was tested in the game before that. See *Published* at the end.

An update of Workshop item 3849057685 over 1.2.25. Six Required Items join (253 besides MNO Loader), so the load order has 255 entries. MNO Loader stays 1.2.8. The numbers of files are in `update.json` and in `tools/tests/test_workshop_1226.py`.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| Action zones on F11, Situation; Forward a day and Forward a week; China's 24 radar and 24 camera satellites | PR 203 |
| Satellites as orbits round the globe | PR 206 |
| All 211 commander portraits redrawn in one painted style, sixteen more navies after photographs of real officers, 39 in all | PR 207 |
| MNO's own code: all rights reserved instead of MIT | PR 208 |
| Launchers that share missiles, saved ship loadouts, own aircraft loadouts | PR 209 |
| Ground missions all over the world: a fourth plugin, `MNO.GroundWar.dll`, with its maps in `plugins/ground/` | PR 210 |
| C-17As, civil freighters and roll-on ships for GCO's airlift and sealift; landing ships a captain can ask for; 13 more places in Libya; ordered divisions can go to another port | PR 210 |
| 51 more forces in GCO; more ships in four Task Force shops | PR 214 |
| Radio Net and its two voice packs, intelligence ships, ICBM silos, Sea Lance and SUBROC | branch sest-dev/project-thread-k39a8a |
| The Space page drops its answer about pictures once it is an hour old; the Situation page writes names with capitals | this branch |
| Runtime 1.37.0; the other three plugins are built with it because they pin its hash | this branch |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the four plugins (.NET SDK 8.0.428).

    python3 docs/releases/1.2.26/rebuild.py --check
    python3 docs/releases/1.2.26/rebuild.py --item-list FILE

## To see in the game

`docs/playtests/gco-ground-war-20270101.md`, `gco-satellites-3d-20270101.md`, `gco-forward-a-day-20270101.md`, `gco-forward-a-week-20270102.md` and `loadouts-20270101.md`.

## Published, 2 January 2027

**Tested in the game first**, on the public beta (0.9.3-261216b) with all 255 entries loaded. The four plugins run, Radio Net loads both voice packs, and there is no warning about the unit-class limit. A new GCO career at Souda Bay starts. Satellites fly round the globe with their passes along the group's route, and the clock holds x100 with all of them shown. F11, Ground sent a battalion to Al Abraq in Libya. A landing ship and a US airborne division were asked for and approved. Forward a day and Forward a week stop for battles. A battle off Crete ran at 38 to 42 frames a second. Two faults were found and repaired: a division asked for "where most needed" was missing from "Your divisions", and long names were cut off. The repaired build was started again: the division was listed and took an order to Salamis, and a career saved with 1.2.25 loads. Three Republic of China plugins report errors, as before. Not tried: the public default version (261116), a battle with a ground mission, the loadout windows.

**Before the upload.** 26 Required Items had been updated since 31 December, the last of them Gulf Navies and IRGC Navy an hour before. Every ship, aircraft and land unit MNO names is still defined. Russian Submarines renamed its round `wp_ss-n-27a_mw` to `wp_ss-n-27a_sub_mw`, so MNO's range and warhead correction and its resupply entry for that round do nothing until the next update. The game loads without an error about it.

**The upload.** The copy was put together from files checked against the item list (7,549). The game answered `k_EResultOK`.

**Required Items, collection and page texts.** Six Required Items joined, and the same six are in the collection (255 items). Posted from `STEAM-PAGES.md`: the description, Known issues, READ FIRST, the mod list and the collection text. They and the change note were read back from the public pages without a login and match word for word. The load order topic names no number and did not change.
