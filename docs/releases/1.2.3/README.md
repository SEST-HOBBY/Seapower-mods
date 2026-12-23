# Modern Naval Operations 1.2.3

An update over the published 1.2.2 Workshop item 3849057685: 847 files added, 29 replaced and 200 removed, which makes an item of 6,540 files. It was published on Steam on 22 December 2026 at 23:07 UTC ([record](#publication)). A small fix to two Northern Watch missions followed on 23 December 2026 at 00:26 UTC ([record](#small-fix-of-23-december-2026)). The plugins are compiled and pass the automated review suite, every other file is checked by script against this checkout, and the PC scripts were run against a full copy of the 1.2.2 item. Play test results are recorded [below](#play-test-of-the-full-build).

For a later update: never publish this folder, the update files or the development tree as a whole Workshop item. `3-Stage.cmd` builds the publishing copy from the installed 1.2.2 item.

## Publication

MNO 1.2.3 went to Workshop item 3849057685 on 22 December 2026 at 23:07 UTC, through the game's own uploader on the stable Public Beta, after both play tests [below](#play-test-of-the-full-build) had passed. The page texts as posted are in [STEAM-PAGES.md](STEAM-PAGES.md) and the change note in [STEAM-CHANGE-NOTE.txt](STEAM-CHANGE-NOTE.txt). MNO Loader was not updated and stays 1.2. The Required Items (228), the collection (229 entries) and the load order did not change.

| Step | Result |
|---|---|
| `2-Test-Restore.cmd` | Put the published 1.2.2 back after the play test. A separate hash check found all 5,893 files of the 1.2.2 list, none different. |
| `3-Stage.cmd` | Built the publishing copy `MNO_123_Publish` from the installed 1.2.2 item and the update files: 6,540 files. A separate hash check against the tested 1.2.3 list found none missing, none extra and none different. |
| Upload | Mod Manager, Create Mod, Update Existing on Modern Naval Operations, the staged folder, visibility Public, Submit pressed once. Required Workshop IDs and Tags were left empty. |
| The game's measuring pass | The uploader measures unit files again before it sends them. It rewrote the `[Measured]` section of 46 files under `vessels` and changed nothing else in them (checked file by file). It also showed its known note that `rnn_ddg_zeven.ini` names a part model it cannot find. |
| `4-Finish.cmd` | Moved the staged copy out of the game folder into the local archive. |
| Steam | The item is 872,890,307 bytes, which is exactly the sum of the 6,540 staged files, so `Gallery/horizon-1920.jpg` is no longer in it. Steam delivered the update to the test PC within three minutes. |
| `5-Verify.cmd` | "Steam item 3849057685 contains all 1.2.3 changes." A separate hash check of the delivered item found all 6,540 files; the only differences from the tested list are the 46 measured files. |

On the test PC an old local copy of `Gallery/horizon-1920.jpg` stayed in the item's folder after the update. Steam did not send it, as the size above shows, and nothing reads it.

The three plugins in the item are the ones this checkout builds with .NET SDK 8.0.428:

| Plugin | SHA-256 |
|---|---|
| `SEST.RuntimeFixes.dll` | `56cc4b714f16d4a63501bec7ccba96b6f5c9a0c5b5346b9c9a4c5829997fa358` |
| `SEST.ContactsFix.dll` | `07db591d70a3adab0db83b2be0123b32f6d4e683b8111db91527e5c3748d3267` |
| `SEST.IdentifyDataPaths.dll` | `ccc70469711b903b50124d911bbc9e6470b0d536a24470c80ae1bacdef17b57d` |

### Small fix of 23 December 2026

The [play test of the Steam version](#play-test-of-the-steam-version) found that Northern Watch's missions 1 and 2 were lost within minutes if the player gave no order. Both briefs free weapons on named targets only and make the loss of a Russian state ship a defeat, but the player's escorts, the Merlin and the Poseidon started on Weapons Free.

| Mission as first published, left alone | Result |
|---|---|
| 1, The Bear Gap | "Operation failed" after 13 minutes of mission time: HMS Sutherland hit the intelligence ship with NSM. |
| 2, Cable Ground | "Operation failed" after 11 minutes: HMS Diamond hit RV Akademik Lazarev with NSM. |

The fix starts those units on Weapons Tight, as MNO's other missions with a "do not fire" objective do. `nw01_the_bear_gap.py` and `nw02_cable_ground.py` set it. The four mission files, the campaign and the Scenarios copy of each mission, differ from the first upload in the `WeaponStatus` line of those units and in nothing else. They were played from test copies on the stable Public Beta before the upload.

| Corrected mission, left alone | Result |
|---|---|
| 1, The Bear Gap | 72 minutes of mission time: the intelligence ship is found and classified, nobody fires, no losses. Ended by hand, "Objective Incomplete", since nobody hunted the submarine. |
| 2, Cable Ground | "Operation complete" after 45 minutes and a Victory in the report. The escorts shot down the submarine's missiles and held fire on the research vessel. The trawlers closed the repair ship and hit her with gunfire: the brief leaves that fight to the player. |

The fix went to the same Workshop item on 23 December 2026 at 00:26 UTC, on the owner's answer to a decision card ("Publish the fix once it passes"). `update.json` lists the four corrected files, so `rebuild.py` and the PC scripts describe the item as it is on Steam now. The first upload's four hashes are in the history of that file.

| Step | Result |
|---|---|
| Publishing copy | Built by hand from the item as Steam had delivered it, 6,540 files without the old local `Gallery/horizon-1920.jpg`, plus the four corrected files. `3-Stage.cmd` could not be used: it builds from an installed 1.2.2. Hash check: identical to the delivered item except those four files, and identical to the list `rebuild.py --item-list` writes except the 46 files the game measured at the first upload. |
| Upload | Update Existing on Modern Naval Operations, the same description, a short change note, Submit pressed once. The game showed its note on `rnn_ddg_zeven.ini` again and changed no file in the publishing copy. |
| `4-Finish.cmd` | Checked the copy against the new `update.json` and moved it out of the game folder into the local archive. |
| Steam | Change note and page showed the update within nine minutes (signed out: updated 23 December 00:26 UTC, ten change notes, the description and preview image as before). Delivered to the PC at 00:38 UTC, twelve minutes after the upload: 872,890,323 bytes (16 more than the first upload, one letter on each of sixteen lines), manifest 8722001730839634184. All 6,540 files hashed on the PC: the four corrected files match, and the only differences from the list are the 46 measured files. |
| `5-Verify.cmd` | "Steam item 3849057685 contains all 1.2.3 changes." |

### Second small fix of 23 December 2026

The play test of the Steam version went on to mission 3, The Coast Road. Left alone it was lost after 16 minutes of mission time, with two of the three convoy ships torpedoed. A slower second run showed why: the Lada-class submarine's first torpedo was in the water in the first minute, fired from about 14 miles, although her section of the mission file reads `WeaponStatus=Hold` and her release to Free sat on a waypoint she had not reached.

The cause is in the game, read from `Seapower-Scripts.dll` of the default public build. A computer-run unit that notices an enemy goes on alert, and on alert the game switches its active sensors on and sets its weapon status to Free. `OverrideWeaponStatus=<status>` in the unit's section sets the status and turns that step off. The mission builder wrote that key only for a unit with a scripted attack, so `weapons="Hold"` or `"Tight"` on any other opposing unit lasts until its first contact.

Test copies of the Scenarios copy, each left alone on the stable Public Beta:

| Copy | Change from the published file | Result |
|---|---|---|
| A | Her waypoint order removed, plain Hold | Torpedo track by minute 9. Hold alone does not hold her. |
| B | `OverrideWeaponStatus=Hold`, no waypoint order | No torpedo and no loss in 26 minutes. The key holds her. |
| C | `OverrideWeaponStatus=Hold`, the published waypoint order | No attack at all: "Operation complete" after 96 minutes, when the convoy arrived. |
| D | As C, with the release waypoint half a mile from her start | No torpedo in 35 minutes. A `SetWeaponStatus` waypoint was not seen to release a pinned unit. |
| E | As D, with `[Debug]` `AllowControlOfEnemyUnits=True` | The red units are not shown on the map. Ended at minute 15. |
| F | The published file with two more triggers: her weapon systems disabled at mission start and enabled at 2,400 seconds | Quiet for 40 minutes. At minute 45 three torpedoes beside the convoy, fired from about five miles, and "Operation failed" at minute 47 with two ships lost. |
| G | The file the builder writes with `arm=40`, below | As F: all three ships afloat at minute 40, "Operation failed" at minute 47. |

The fix is F's pair of triggers, which is how the game's own 08 Defense of North Borneo starts a unit late (its Trigger4 and Trigger5). `build_pack.py` has a new key for it, `arm=<minute>` on an opposing unit, with tests, and `nw03_the_coast_road.py` sets `arm=40` on the submarine. She closes the convoy's track from the first second and can be found and hunted from the first second, and her weapons come on at minute 40. The two mission files, the campaign and the Scenarios copy, differ from the upload before in `NumberOfTriggers`, the two new triggers and the numbers of the triggers after them, and in nothing else. Left alone the mission is still lost, 47 minutes in instead of 16: the brief gives the player the helicopter and the Poseidon to find her first. No run with a player giving orders has been made.

The fix went to the same Workshop item on 23 December 2026 at 02:39 UTC, on the owner's answer to a decision card ("Publish the fix once it passes"). `update.json` lists the two corrected files. The change note is block 11 of [STEAM-PAGES.md](STEAM-PAGES.md).

| Step | Result |
|---|---|
| Publishing copy | Built by hand as for the first small fix, from the item as Steam had delivered it and the two corrected files. Hash check: 6,540 files, identical to the list `rebuild.py --item-list` writes except the 46 measured files. |
| Upload | Update Existing on Modern Naval Operations, the description as the form filled it in from Steam, a short change note, Submit pressed once. The game showed its note on `rnn_ddg_zeven.ini` and changed no file in the publishing copy, which was hashed again after the upload. |
| `4-Finish.cmd` | Checked the copy against the new `update.json` and moved it out of the game folder into the local archive. |
| Steam | Read signed out seven minutes after the upload: updated 23 December 02:39 UTC, eleven change notes with the new one on top, the description word for word as before. Steam held the download back while the game was running on the test PC and delivered it within a minute of the game closing, at 03:04 UTC: 872,891,223 bytes (900 more than before, the two triggers in each of the two files), manifest 518044731279329310. All 6,540 files hashed on the PC: the two corrected files match, and the only differences from the list are the 46 measured files. |
| `5-Verify.cmd` | Run at 03:06 UTC: "Steam item 3849057685 contains all 1.2.3 changes." |

Not fixed here, for the next update. Counting the campaign and the Scenarios copy of a mission separately, the built missions hold 292 opposing units on Hold or Tight without `OverrideWeaponStatus` (229 on Hold, 63 on Tight) and 40 neutral units on Hold. By the code read above an opposing unit among them goes Free at its first contact; in play that was seen on mission 3's submarine only. Three other missions rely on a waypoint to release such a unit: Sulu Line 03A, The Okean; Southern Watch O6, The Second Convoy; and Tasman Shield 12, Southern Cross. The builder's opening gate reads `WeaponStatus` from the file, so it passes all of them, and it measures distance as the file writes it, where one minute of longitude counts as a mile: at 71 degrees north the played distance east to west is about a third of that. A builder-wide rule, the key wherever a mission says Hold or Tight and the release by the clock, changes how most missions open and needs its own play test.

### Third small fix of 23 December 2026

A player wrote on the Workshop page that a Global Command Operations Career starts with 500 points, that this buys a US cruiser of the 1980s or a Burke of the 1990s, and that his first battle was lost to hypersonic missiles. He is right.

`careerStarts.budget` in the GCO definition is what a new Career has to buy its first force with. It was 500 in 1.2.2 and in 1.2.3 as first published. The world builder's comment beside that number calls it "about two Arleigh Burkes", which is what the `values` table of the same file says: 233 to 245 for a Burke. That is not what the player pays. Dynamic Campaign Mod's Task Force Builder charges a ship as her hull plus her weapons, and for a modern hull the weapons are nearly all of it. Read on the test PC, from the US Navy's list:

| Ship | Hull, empty | With her standard weapons |
|---|---|---|
| Ticonderoga, 1983 | 123 | 484 |
| Burke Flight I, 1991 and 1994 | 1 | 498 |
| Burke Flight IIA, 2000 to 2005 | 1 | 832 |
| Burke Flight IIA, 2011 | 1 | 885 |
| Burke Flight III (USS Jack H. Lucas), 2023 | 1 | 1,281 |
| Burke Flight IIA, 2022 fit | 1 | 1,773 |
| Ticonderoga, 2024 | 1 | 1,879 |
| Virginia Block V, 2030 | 1 | 1,144 |

So 500 was one ship of the 1980s or 1990s, against a side that has its whole catalogue from the first day (`ai.startTier`).

The first reading of the report was made from `values` alone and was wrong: it took 500 for two escorts and 1,000 for four, and the owner first chose 1,000 on it. The start screen showed the real prices before anything was uploaded. The corrected figures went back to the owner, who chose 3,500: four Flight IIA Burkes with their standard weapons.

The fix is one number. `rebuild.py` composes the published GCO definition and now sets `careerStarts.budget` from `CAREER_START_POINTS`; the file differs from the one published before in that line only, and `update.json` carries its new hash. The change note is block 12 of [STEAM-PAGES.md](STEAM-PAGES.md) and the reply to the player block 13.

| Step | Result |
|---|---|
| Cloud | `rebuild.py --check` passes. `tools/tests/test_workshop_123.py` now holds the start at 3,500 with the rest of `careerStarts` as 1.2.2 had it; with the four other GCO test files, 58 tests pass. |
| Test PC, the new file in place of the delivered one | Dynamic Campaign Mod reads the file when the campaign is opened, so the game was not restarted. The Orders page says "a task force within 3500 pts" and the Task Force Builder "3500 pts left". Four Flight IIA Burkes of 2000 to 2002 with standard weapons: force value 3,328, 172 left, rated "a balanced group". Take Command started the Career, and the 172 points came along as yard points. Left without saving. |
| The same with a 1,000-point file, before the owner's second choice | A Flight III Burke added empty for 1 point and given 32 SM-2MR for 208 could take command, and the 791 unspent points came along. A player can therefore take a modern hull with a part load. |
| Publishing copy | Built by hand as for the first two small fixes. Hash check before and after the upload: 6,540 files, identical to the list `rebuild.py --item-list` writes except the 46 measured files. 872,891,224 bytes, one more than before. |
| Upload | 23 December 2026 at 03:39 UTC, on the owner's answer to a decision card. Update Existing on Modern Naval Operations, the description as the form filled it in from Steam, a short change note, Submit pressed once. The game showed its note on `rnn_ddg_zeven.ini` and changed no file. |
| `4-Finish.cmd` | Checked the copy against the new `update.json` and moved it out of the game folder into the local archive. |
| Steam page | Read signed out two minutes after the upload: updated 23 December 03:39 UTC, twelve change notes with the new one on top. |
| Delivery to the test PC | Slower than the first three uploads (3 to 25 minutes): for 44 minutes the Steam client on the test PC still listed the second small fix as the newest version, the game closed, and a start to the main menu and exit at 04:04 to 04:09 UTC changed nothing. The file arrived at 04:23 UTC, manifest 7085307333130293300. After the test the item's campaign file had been put back to the delivered 500-point bytes, so the hash shows the delivery itself: all 6,540 listed files present, none missing, the only extra the old local `Gallery/horizon-1920.jpg`, the 46 measured `vessels/` files different as they must be, `campaign.json` the 3,500-point file (`a10f353e…`, 637,887 bytes), 872,891,224 bytes in all. The game's log of the upload session holds the Steam result `k_EResultOK` for the item. |
| `5-Verify.cmd` | 04:24 UTC: "Steam item 3849057685 contains all 1.2.3 changes. Start a fresh GCO campaign." |

Seen on the start screen and not changed here, for the next update:

- Most modern hulls cost 1 point empty, so nearly the whole price of a modern ship is her weapons, and `values` (233 to 245 for a Burke) no longer says what she costs. The two need one scale. Until then the Career start is set against the Task Force Builder's prices.
- Only the US Navy's list was read, and only a task force start was begun. The same 3,500 applies to every navy and to the submarine and air base starts, which were not opened.
- The world builder (`integration/world-sandbox/command_structure.py`) still writes the 1.2 world and keeps `CAREER_BUDGET = 500`, with a note pointing here.
- The default post of a new US Navy Captain, Luzon Strait west of Batanes, puts a group of three or four destroyers in front of a Chinese carrier group within the first six hours, and the first order there, "Find the Fujian carrier group", cannot be declined. [Two first battles](#play-test-of-the-steam-version) fought after this fix show what that means: 3,500 points buy a group that holds or a group that is sunk in four minutes, depending on the weapon fits. A quiet post as the default, or a first order sized to the rank, is a design change with its own play test.
- The YJ-20 that sank the first of those groups is `ammunition/plan_yj-20.ini` of the Required Item Modern PLAN Systems (3775128499): 6,600 knots, launched from 60 to 995 miles. MNO's copy adds one line, `SupplyCategory=SEST_LandAttack`, and changes nothing in its flight.
- Small things seen in those battles: the contact report lists CV-16 Liaoning where the battle report calls the group "PLANS Shandong CV17 group", and the Task Force Builder gives the Burkes of the 2019 and 2023 fits two SH-2G Super Seasprite each, a helicopter the US Navy retired in 2001.
- A candidate for the first two points is prepared and not played: [`integration/world-sandbox/career_first_hour.py`](../../../integration/world-sandbox/career_first_hour.py) raises 640 of the 950 ships to the game's own price where that is higher (a 1991 Burke from 233 to 992, a 2027 Flight IIA from 241 to 3,282), gives 5,300 start points, which buy the destroyers that 3,500 buy today, and puts each navy's quietest task force post first (seven navies change; the US Navy opens off Cape Hatteras). Its text says what it leaves open: aircraft, the classes whose weapons still cost more than the ship, and the lists of the other navies on the screen. No published file uses it.

### Fourth small fix of 23 December 2026

F-35C Lightning II Alt. Loadouts (3607989779) renamed its AIM-9X Block II+ from `usn_aim-9xb2+` to `usn_aim-9x3` on 20 December 2026 and no longer ships a file of the old name. MNO's `aircraft/usn_f-35c.ini`, built on the capture of 19 December, still named the old one on stations 1 and 2 of 23 loadouts, 46 lines. No installed mod and no game file defines that name any more, so those loadouts carried no Sidewinder.

It was found on 23 December, when the owner reported that mods had updated. A fresh capture of the test PC's 230 mods showed 19 changed since 19 December. Every `Station` and `Ammunition` name in MNO's aircraft, vessel and land unit files on Steam was then checked on the PC against every ammunition file of the installed mods and of the game. `usn_aim-9xb2+` is the only name these updates took away. Three older names have no file either and are not part of this fix: `wp_sa_n_28b` and `wp_sa-21` in `vessels/wp_skr_admiral_gorshkov_m_rsa.ini`, and `wp_deploy_mine` in `vessels/rnn_ffg_Van_Galen.ini`.

The fix is the published file with the 46 names changed and nothing else: 43,022 bytes, held in [update/aircraft/usn_f-35c.ini](update/aircraft/usn_f-35c.ini) because the builders still work from the capture of 19 December. `update.json` carries its hash and the 1.2.2 hash it replaces. The change note is block 15 of [STEAM-PAGES.md](STEAM-PAGES.md).

| Step | Result |
|---|---|
| Cloud | `rebuild.py --check` passes with 874 of 877 update files. `tools/tests/test_workshop_123.py` holds the file to 46 lines of `usn_aim-9x3` and none of the old name. |
| Test PC, the file as on Steam (beta 261216b) | Encyclopedia, F-35C (source Modern Naval Operations), loadout "AA 120D3": six AIM-120D-3 and no Sidewinder. |
| Test PC, the fixed file, after a restart of the game | The same loadout: six AIM-120D-3 and two AIM-9X-3 (34 nm, heat seeking). The list of all the aircraft's rounds gains the row AIM-9X-3. Replacing the file while the game ran did not show; the game reads the unit at its start. |
| Publishing copy | Built by hand from the delivered item as for the first three small fixes: 6,540 files, identical to the item list with the new hash except the 46 measured files. |
| Upload | 23 December 2026 at 11:24 UTC, on the owner's answer to a decision card. Update Existing on Modern Naval Operations, the description as the form filled it in from Steam, a short change note, Submit pressed once. Steam answered `k_EResultOK`. The game showed its note on `rnn_ddg_zeven.ini` and changed no file. |
| Steam page | Read signed out two minutes later: the new change note is on top. Signed in, the item page showed Steam's notice that the item awaits its automated content check. |
| Delivery to the test PC | Not there 25 minutes after the upload; there at 11:55 UTC, manifest 8144479454471034417. The delivered file had been put back in the item folder after the test, so the hash shows the delivery itself: all 6,540 listed files present, identical to the list except the 46 measured files. |

Not done: no F-35C was flown or armed in a mission with the fixed file, on either game build; the check is the Encyclopedia's reading of the loadout. `4-Finish.cmd` and `5-Verify.cmd` were not run for this fix. The Gallery's data files still list the old name.

## What changes for players

- **GCO starts on the default game version again.** Its purchase list named the E-3C, which only the public beta has ([detail](#gco-starts-on-the-default-game-version-again)).
- **GCO is the one dynamic campaign, and it has the Arctic.** GCO: Northern Flank 2028 and GCO: Northern Sea Route 2028 are removed. Their 14 Arctic bases, 17 forces and 5 patrols are in GCO (232 bases, 345 forces, 64 patrols). A career saved in either regional campaign no longer opens; a GCO career continues.
- **Northern Watch**, a new standard campaign under Campaigns, tells the Arctic war in missions (172 files).
- **Each nation's own land forces in GCO.** Base garrisons, air defence and troops ashore use the nation's own equipment where the mod list has it: 33 of 38 nations change at least one list.
- **Formation Manager** (public beta): two buttons beside Group Manager's four filters, Ground units and Bases and installations. The land rows shortcut is now Ctrl + Alt + G, because Pop-Out Windows 2.1 uses Ctrl + Shift + G.
- **F11 in a mission** (public beta) opens MNO's costs as a compact panel in MNO's wording, with a Details button to the full window and Compact back. Combat Cost Tracker 0.8.1 is accepted.
- **Weather data sets.** Files in `LocalLow\Triassic Games\Sea Power\SEST\weather-grids` play weather that differs by place and changes by the hour, in missions that set no weather on a timer of their own. In GCO battles on the public beta, sensors read the weather where each check happens.
- **Fewer weather posts.** The Intel screen gets at most one short METOC brief per game hour; fog, thunderstorms and sea state 6 still warn at once.
- **Mission editor.** A new mission starts on today's date, the year list runs to 2040, and the map shows 910 more places worldwide.
- **Supply ships.** 174 more ships can reload at sea. MNO no longer replaces 187 hull files of other mods, so their authors' updates show again. 139 copies stay, because the game reads hull sizes from them that the author's file does not carry.
- **Red force.** 54 corrected figures for Russian, Chinese and Iranian units from published sources, 49 more photographs in the Gallery and 76 encyclopedia pictures (69 new).
- **F/A-18E and F/A-18F loads work again.** U.S. Navy 2027 Capabilities renamed its wing-mounted AIM-120D-3 on 20 December 2026; MNO's loads named the old one.
- **Contacts** goes away with the mission and no longer runs over the menus.

MNO Runtime is 1.15.0. Required Items, the load order and the profile name "MNO 1.2.2" are unchanged. `Gallery/horizon-1920.jpg`, an unused photo with no recorded source, is not in 1.2.3: `known` never listed it and staging leaves it out.

## Where each part comes from

| Part | Files | Source |
| --- | --- | --- |
| Plugins | 3 | `integration/mno-loader/build-keel-mods.sh`, recorded in [build-receipt.json](build-receipt.json) |
| GCO definition and its operations manifest | 2 | composed by [rebuild.py](rebuild.py): the published 1.2.2 file, [campaigns.py](campaigns.py) (E-3C), `integration/world-sandbox/arctic_theatre.py`, `integration/land-warfare/land_warfare.py` |
| Northern Watch | 172 | `integration/dist/SEST_Integration` |
| Reload patches, editor place lists, `sest_runtime.ini` | 514 | `integration/dist/SEST_Integration` |
| Red force figures | 46 | `integration/stat-fixes/SEST_Stat_Fixes` |
| Red force photographs and `Gallery/encyclopedia.js` | 126 | `integration/gallery/SEST_Gallery` |
| Texts, the Gallery's other data files, the F/A-18 files, the cost table | 13 | [update](update) |

The 13 files in `update` were worked out on the bytes of the installed 1.2.2 item, which the builders do not reproduce: the builders on the default branch still write the 1.2 world and edition, and the game measures unit files when a mod is uploaded. [published-1.2.2.sha256](published-1.2.2.sha256) lists the whole 1.2.2 item as Steam delivers it (5,893 files, read on the owner's PC on 22 December 2026). It equals the 1.2.2 release record except for `vessels/usn_lhd_wasp.ini`, which the game measured at that upload.

[update.json](update.json) lists every file 1.2.3 writes (`files`), every 1.2.2 file it removes (`delete`), the 1.2.2 bytes of both (`baseline`) and every path of the 1.2.3 item (`known`).

```bash
python3 docs/releases/1.2.3/rebuild.py --check
bash integration/mno-loader/build-keel-mods.sh BUILT MNO_LOADER_1.2 REFERENCES
python3 docs/releases/1.2.3/rebuild.py --plugins BUILT --out NEW_FOLDER
python3 docs/releases/1.2.3/rebuild.py --item-list ITEM.sha256
python3 -m pytest tools/tests/test_workshop_123.py
```

The plugins compile with .NET SDK 8.0.428, the 1.2.2 reference set (game Build 261216) and MNO Loader 1.2, the toolchain that rebuilds the 1.2.2 plugins byte for byte. `--check` fails when a compiled source differs from the recorded build. Do not replace a hash to accept a mismatch: rebuild, and find out why it differs.

## GCO starts on the default game version again

The GCO campaigns of 1.2.2 list `usaf_e-3c` in their purchase list. Sea Power added the E-3C in Build 261204, on the public beta. The default public build (0.9.3 Build 261116) does not have it, and Dynamic Campaign Mod checks every non-ground purchase-list unit when a campaign starts, so on that build every GCO start stops with "this game has no usaf_e-3c". A player reported it on 22 December 2026.

1.2.3 leaves the E-3C out: one purchase-list entry and one price (1,732 buy entries, was 1,733). No force, wing, yard or mission used it. The E-3A and E-3G stay on sale at the same tier and price.

[campaigns.py](campaigns.py) edits the frozen 1.2.2 copy in [../1.2.2/update](../1.2.2/update), not the world builder's output. [campaigns.json](campaigns.json) records the SHA-256 of each published 1.2.2 file and of its result, and still lists the two regional campaigns of the first 1.2.3 build; 1.2.3 as published removes both.

## Mods that updated while 1.2.3 was built

On 22 December 2026 the current text files of the 21 Workshop items that had updated since 19 December were read from the owner's PC and 1.2.3 was checked against them with `tools/workshop_watch.py check`.

- One unit MNO names was gone: `ammunition/usn_aim-120d-3_w`, renamed `usn_aim-120d3_w`. Fixed as above.
- Every unit the new GCO definition names (60 land unit types, 1,732 purchase list entries, 296 fleet unit types) is defined on that PC.
- All 519 reload patches equal the ones worked out again from the PC's files, and all 46 red force figure files still apply.
- MNO still ships whole copies of some files their authors changed. Hidden by those copies and not taken in: the new F/A-18E and F/A-18F loads of U.S. Navy 2027 Capabilities, the Hypersonic Waverider 1.0.7 flight profile, and small figures on `usn_rgm-109j`, `usn_rim-174a`, `usn_rim-174c`, `usn_rim-66p` and `usn_gbu-53`.
- Modern US Navy updated once more at 22:35 UTC, 32 minutes before the upload and after the last check: v.694 adds a ship, `usn_ffg_constellation`, with eight named variants. Steam delivered it to the test PC at 23:09 UTC, so neither play test before the upload had it. Red Storm Arsenal already has a unit of that name, which GCO's purchase lists and the Gallery name, and in MNO's load order Modern US Navy's file now wins. MNO ships no copy of the hull, only the reload patch `vessels_overwrite/usn_ffg_constellation_Reload_SEST.ini`, written for Red Storm Arsenal's weapon layout. On the new layout it sets the key on launchers that have magazines, where it does nothing, and misses one NSM launcher, which the Runtime's reload rule adds at load (`unit rules usn_ffg_constellation: reload-at-sea on 1 section(s) the unit leaves unset` in `Player.log`). Nothing fails to load, and the ship shows in the Encyclopedia with its model, figures and weapons. The patch should be worked out again from the new file in the next update.

## On the PC

The kit is this folder's scripts, `update.json` and `published-1.2.2.sha256` beside an `update` folder written by `rebuild.py --out`. Close Sea Power first. Each step stops with a message instead of guessing. No step erases a file: what leaves the item is moved to a holding folder under `%LOCALAPPDATA%\SEST\MNO-Test`.

1. `0-Status.cmd` shows whether the installed item holds 1.2.2 or 1.2.3.
2. `1-Test-Install.cmd` copies the 229 files 1.2.3 replaces or removes to `%LOCALAPPDATA%\SEST\MNO-Test\123-backup-of-122-full`, checks the copy, writes the 876 files of 1.2.3 into the installed item and moves the 200 removed files out. It refuses an item that is not the published 1.2.2.
3. Play test (below).
4. `2-Test-Restore.cmd` puts the 1.2.2 files back and moves the added files out. Staging refuses to run while the test files are installed, so that the last step checks Steam's own download.
5. `3-Stage.cmd` checks every file 1.2.3 keeps against `published-1.2.2.sha256`, then builds the publishing copy in `StreamingAssets\MNO_123_Publish`. In the game: Mods, Workshop Upload, **Update Existing** for item 3849057685, choose that folder, keep the Local copy disabled.
6. `4-Finish.cmd` moves the publishing copy out of the game folder.
7. After Steam has downloaded the update, `5-Verify.cmd` checks the 876 files in the item and that the 200 removed files are gone. The game measures unit files during an upload; a unit file that differs only in its `[Measured]` section passes and is counted.

Steps 5 to 7 publish. They are the owner's decision each time.

## Play test list

1. Both game versions: the game starts, Keel's list shows the same mods running as with 1.2.2, and `Player.log` has `unit rules installed`, `mission editor date installed` and `mission editor world places installed`.
2. Default public build (0.9.3 Build 261116): a new Global Command Operations career reaches the campaign map, with no "this game has no usaf_e-3c". The campaign list has one [Dynamic] MNO entry.
3. Both: Campaigns lists Northern Watch; its first mission starts.
4. Public beta: Formation Manager's two new buttons, Ctrl + Alt + G, F11's compact panel with Details and Compact, also with the window popped out.
5. Public beta: a new GCO game shows the Arctic bases; `Player.log` is read for "Land map:" lines; one battle.
6. Public beta: a GCO career saved under 1.2.2 loads.
7. Mission Editor: a new mission opens on today's date, the year list ends at 2040, the map shows places outside Europe.
8. A ship whose copy was removed reloads alongside a supply ship.
9. Encyclopedia pictures for Kirov, Shandong, Lada, Osa, Su-30SM and WZ-7; a Type 052D tops out at 30 knots.
10. An F/A-18E with an AIM-120D-3 load carries the missiles.

## Play test of the full build

Played on the owner's PC by remote control on 22 December 2026 (UTC), with 231 Workshop mods, Keel 0.9.0 and Combat Cost Tracker 0.8.1. `0-Status.cmd` and `1-Test-Install.cmd` ran on Windows PowerShell 5.1 against the real item: 876 files written, 200 moved out. Afterwards every file of the installed item was hashed against the list `rebuild.py --item-list` writes: 6,540 expected, none missing, none different, and one extra, `Gallery/horizon-1920.jpg`, which staging leaves out. The logs are kept on that PC, not in this repository.

The public beta was played in two sessions, the default public build in one. The first ended at 21:26 UTC, when the PC's screens were lost three minutes into Northern Watch's first mission (Direct3D error 0x887A0005 in `Player.log`, after ordinary frame-rate lines; cause not known). The PC was restarted and the test went on.

| List item | Result on the public beta 0.9.3 Build 261216b |
| --- | --- |
| 1. Start | Both sessions. Keel: 101 running, 1 with errors, 6 failed, 7 not started, the same as with 1.2.2. Runtime 1.15.0 runs; its start took 10.3 and 10.6 s. `Player.log` has `unit rules installed (mno-unit-rules/1, 08da0722)`, `mission editor date installed` and `mission editor world places installed`. No line names a `_SEST_stat` or `_Reload_SEST` file as an error, and the only exception is another mod's. |
| 3. Northern Watch | Listed under Campaigns and, with its six missions, under Scenarios. From the campaign: the intro signal, the campaign map, the Task Force Builder (a Type 45, a Type 23 and a Tide-class tanker bought) and mission 1 with its briefing, at about 38 frames a second, with its METOC forecast and warning. Mission 6, North Cape, from Scenarios: the briefing with its photo card and chart, then the fight north of the Cape for some minutes with the cost panel counting both sides' missiles. No mission was played to its end. |
| 4. Formation Manager and F11 | In mission 1 the bases button hid the "Banak air station" row and showed it again, and Ctrl + Alt + G did the same with both buttons following. In every mission and in the GCO battle the cost window opened as the compact panel with Details beside "Current mission". Details, Compact and the popped-out window were played with the first build of these changes (Runtime 1.14.4), not again with 1.15.0. |
| 5. GCO | One [Dynamic] MNO entry, Global Command Operations; Northern Flank and Northern Sea Route are gone. The new-campaign page counts 10 fleets (345 ships), 143 bases and 1 front. A new game as Theatre Commander shows the Arctic bases, the patrols in the Barents and Chukchi Seas and the sea ice. The career page offers ten US Navy posts, among them a submarine in the Barents Sea north of the Kola Inlet, whose first order names Zaozersk, Severomorsk, Gadzhiyevo and Olenya. A career in the Gulf of Oman with two cruisers got its order to hold the Strait of Hormuz and a contact report 22 nm from Jask at once; the battle loaded with its photo card and chart, ran in the strait and was left through End battle; the campaign printed a victory report with its track chart and two awards. |
| 6. Saved career | The owner's GCO career saved under 1.2.2 on 21 December loads. |
| 7. Mission Editor | A new mission opens on 23 December 2026 at 10:00. The year list ends at 2040. At world zoom the map shows places across the Americas, Africa and the Arctic; over Europe and the United States their names overlap at that zoom. `Player.log`: the game's own lists of places 10, MNO's 7; "2 city lists from the mission, 15 more shown". |
| 8. Reload beside a supply ship | A test mission ([playtest](playtest), copied into the game's `user/missions` folder) put six stopped ships within a mile of USNS Supply, three of them with one missile in each anti-ship launcher. `usn_ddg_burke_f1_051` and `fr_ddg_horizon`, both read from their authors' files now that MNO's copies are gone, went from 2 to 8 missiles within three minutes. `usn_lcs_freedom_suw_early` and `ae_cvl_dedalo` loaded. The game's own Long Beach went from 2 to 8 as well: [CT] TRAM, a Required Item, ships its own extension for that hull with the same key. MNO's rule left it alone (the Runtime logs no line for it). |
| 9. Encyclopedia | Pictures show for the Type 052D, Shandong, the Kirov class, the Lada class and the WZ-7, each with its credit line. The Type 052D reads 30 knots. The Osa and the Su-30SM were not looked up. |
| 10. AIM-120D-3 | In the same test mission an F/A-18E with the `MH_CAP_120` load carries 4 AIM-9X, 4 AIM-120D3 on the wing stations and 2 AIM-120D-3. |

In that mission the Su-25 shows its corrected ceiling of 22,966 ft and the altitude steps of the stub. The beta marks an efficient altitude of its own in the height menu (22,000 ft for the Su-25 at that load, 33,500 ft for the F/A-18E), so the corrected cruise altitude cannot be read off that menu.

### The default public build

Played after the beta, in one session on 0.9.3 Build 261116 (22 December 2026, 22:15 to 22:35 UTC).

| List item | Result on the default public build 0.9.3 Build 261116 |
| --- | --- |
| 1. Start | Keel: 108 running, 5 failed, the same as with 1.2.2's world on this build. Runtime 1.15.0 runs; its start took 10.2 s. `Player.log` has the unit rules, the editor date and the editor's world places. The zoned weather sensors, the topographic layer on planning maps, the F11 totals and the UI follow-up log "not installed" or "inactive", as they did before: those parts need the beta. |
| 3. Northern Watch | Listed under Campaigns and Scenarios. Mission 3, The Coast Road, from Scenarios: the briefing with its photo card and chart, the start message, and the convoy, its escorts and the aircraft under way. Left after two minutes of mission time. |
| 5. GCO | One entry, with 10 fleets (345 ships), 143 bases and 1 front. A new career in the Luzon Strait bought two cruisers from the purchase list and reached the map with its opening message, its first order (find the Fujian carrier group) and a decision memo with its photograph. No "this game has no usaf_e-3c". No battle was fought on this build. |
| 7. Mission Editor | A new mission opens on 23 December 2026 at 10:00, with the world's places on the map. |
| 8. Reload beside a supply ship | The test mission's nine units load. Nothing refills beside the parked supply ship here, the game's own Long Beach included. [CT] UNREP's code runs on this build, and since 1.2 MNO hands the supply section of its supply ships to UNREP while that code runs; the Runtime logs `UNREP handoff: usn_taoe_supply takes [CT] UNREP's supply sections`. Replenishment by UNREP's own procedure was not played. |
| 9. Encyclopedia | The Su-30SM shows its picture and credit. |
| 10. AIM-120D-3 | The F/A-18E carries 4 AIM-9X, 4 AIM-120D3 and 2 AIM-120D-3. |
| Su-25 | The height menu lists 22966, 16400, 10000, 6000, 3000, 1000 and 200 ft: the corrected ceiling and cruise altitude with the stub's steps. |

Not played on either build: a Northern Watch mission to its end, the missions between the first and the last except the third, the campaign's carried-over losses, a GCO land front, a weather data set with this build of the Runtime (one played with 1.14.4), opening and saving an older mission in the editor, and the Osa in the encyclopedia. The Formation Manager buttons and the F11 panel exist on the beta only.

Seen in the test and not changed:

- The Runtime's log lines for the GCO side choice and commander name still name the two removed campaigns.
- Dynamic Campaign Mod's warnings on GCO are the ones it gave with 1.2.2's world: the land cells "baked from an older campaign.json" (the grid still loads, 450 cells), 83 named ships "the game has no hull of", `usn_mh-60r_26` without a unit file, and no paper for the story `war_breaks_out`.

### Play test of the Steam version

Played after the upload, on 22 and 23 December 2026 (UTC), on the stable Public Beta from the item as Steam delivered it, with the same mods.

- Start: Keel shows 101 running, 1 with errors, 6 failed and 7 not started, as before the upload, and Runtime 1.15.0 runs. Keel's "What's new" names two updates since the last start, Modern Naval Operations and Euromod - Modern US Navy. The only exception in `Player.log` is another mod's.
- Northern Watch mission 2, Cable Ground, not opened in the earlier tests: the briefing with its photo card and chart, then HMS Richmond, HMS Sutherland and HMS Diamond under way. All three hulls are among the 46 files the game measured at the upload. The six Formation Manager filter buttons and the compact F11 panel are there.
- Missions 1 and 2 left alone, as published and corrected: see [Small fix of 23 December 2026](#small-fix-of-23-december-2026).
- Mission 3, The Coast Road, left alone as published: lost after 16 minutes. See [Second small fix of 23 December 2026](#second-small-fix-of-23-december-2026).
- Mission 3 again after the second small fix had been delivered, left alone: all three convoy ships afloat through minute 40, the first torpedo hit and "Operation failed" at minute 47, as in the test copies. Two convoy ships lost, the escorts undamaged, four Su-24M shot down.
- Mission 4, Under the Gap, left alone: nothing happens in the opening. "Operation failed" after 76 minutes, when a Russian unit classified HMS Anson, which had not moved. That is the mission's own rule ("no Russian unit may classify her"), not an opening fault. HMS Anson was undamaged.
- Mission 5, The Bastion's Edge, left alone for 82 minutes and then ended by hand: the Russian group fires in the first minute, as the brief says it will, and the escorts shoot down what comes (HMS Diamond's Aster 30 on Moskit and Kalibr). At the end HMS Diamond and HMS Sutherland were undamaged and HMS Richmond damaged, one Typhoon and one Merlin were lost, and the Sovremenny, both Su-30SM and four Ka-27 were destroyed. "Objective Incomplete": nobody had gone after the other three ships.
- Mission 6, North Cape, left alone for 29 minutes and then ended by hand: the fight starts in the first minutes, as the brief says ("Weapons are free on everything that sails or flies with her"). At the end HMS Diamond and HMS Sutherland were undamaged, HMS Richmond and all four Typhoons were lost, one Steregushchiy-class corvette, both Su-30SM and four Ka-27 were destroyed, and Admiral Nakhimov and the Sovremenny were damaged. "Objective Incomplete".
- Modern US Navy's new USS Constellation, see [Mods that updated while 1.2.3 was built](#mods-that-updated-while-123-was-built): FFG-62 and her sister ships show in the Encyclopedia.
- A GCO Career, begun twice for the [third small fix](#third-small-fix-of-23-december-2026) and left without saving: the commission pages, the Task Force Builder, Take Command and the campaign map with its opening brief.
- A first GCO battle at the default post, fought twice on the beta and left without saving. Both times a new US Navy Captain of the Surface Warfare branch took the default post, Luzon Strait west of Batanes, was ordered to find the Fujian carrier group (the order cannot be declined; ten promotion points either way) and was found first by a Chinese carrier group within six hours.
  - Four Flight IIA Burkes with their 2000 to 2005 weapons (832 each, 3,328 of 3,500 points; SM-2MR Block IIIA and SM-2ER Block IV): contact at 02:10Z, "the enemy is closing to attack and has the initiative". All four ships and their six SH-60B were lost between 02:12Z and 02:14Z to YJ-20 missiles, with no enemy loss: "Crushing Defeat", score -310. The flagship, on Weapons Free with her radars on, fired one of her 48 SM-2MR. The other three were on Weapons Tight, and a stray click had put the flagship under direct helm.
  - Three Burkes with newer weapons (Jack H. Lucas, Flight III with the 2023 fit, 1,281; Arleigh Burke with the 2025 fit, 1,193; Oscar Austin with the 2019 fit, 988; 3,462 of 3,500 points), all on Weapons Free with the air search radars on and no other order: contact at 05:53Z with two Type 055, two Type 052D, Liaoning, a Type 054B, a Type 054A and a supply ship 73 miles off. In the first minute the group fired about 45 SM-6 and 8 Harpoon at those ships, and the escorts' HHQ-9B shot them down. YJ-20 in pairs and YJ-18A came in throughout and were shot down with SM-2MR Block IIIB, ESSM Block 2 and the guns. Ended by hand after 7 minutes 48 seconds: "Draw", all three ships and their four helicopters undamaged, no enemy loss, the flagship with 19 of her 32 SM-2MR left. With more than 170 missiles in the air the game ran at about a quarter of real time for the first three minutes.
  - On leaving that second battle with 20 enemy weapons in the air the campaign resolved the rest itself, as its Confirm Exit text says it will, and reported "Defeat, 3 ships lost for nothing in return" ("20 enemy weapons in flight, 4 hit"). A player who leaves under fire loses ships the battle had not cost.

  So 3,500 points do not by themselves answer what the player met at this post: the weapon fit decides. The two runs differ in more than the ships (the escorts' weapon status, the stray helm order, a different contact), so this is one comparison and not a measurement. The player was told in a follow-up reply, block 14 of [STEAM-PAGES.md](STEAM-PAGES.md), posted on 23 December at 06:04 UTC with the owner's approval and read back signed out.
- Two Required Items were updated by their authors while the test ran: United States Naval Aviation (3737267013) at 02:13 UTC and Real photos of airplanes and helicopters (3796706214) at 03:11 UTC. The game was started with each after it arrived and reached the main menu; mission 3 and the Career starts were played with the first.

Not played from the Steam version: the default public build, a GCO battle fought to its end, a career beyond its first battle, the other navies' lists and the submarine and air base starts. No Northern Watch mission has been fought through by a player giving orders: missions 3 to 6 were watched from an untouched start only, to see that none of them is lost before the player can act.

### Checks before the test

- The 21 mods were rechecked from the PC's Workshop record at 21:01 UTC. One had updated again since the snapshot: Modern US Navy, at 19:03 UTC. It changes 21 Burke hull files MNO neither copies nor patches, and gives the two Freedom-class LCS hulls a roll-up hangar. 1.2.2 still carries whole copies of those two hulls that name the old hangar door; 1.2.3 removes both copies, and every section their reload patches name still exists in the author's files.
- The full test suite on the build: 887 passed and 6 failed. One was a real fault and is fixed: the corrected cruise altitude of the Su-25 and Su-25SM3 (16,400 ft) sat below an altitude step of 20,000 ft, which the game would have taken as the cruise altitude. The stat-fixes builder now drops altitude steps above a corrected cruise altitude. The other five are about the development tree, not about the update: the strict release-consistency check and the upload manifest, which fail on the 1.2.2 tree as well, and three that check the whole built edition in `integration/dist` (two on its battle briefing pictures, one on the file count its read-me promises). That edition is not rebuilt as a whole for 1.2.3; `rebuild.py` checks each file the update takes from it against the hash recorded in `update.json`.

## Play test of the first, nine-file build, 22 and 23 December 2026

This is the record of the first 1.2.3 build (Runtime 1.14.3, nine files), kept because the larger build carries the same fixes. Played on the owner's PC by remote control, with 231 Workshop mods, Keel 0.9.0 and Combat Cost Tracker 0.8.1, a version MNO has not reviewed. The nine files went in with `1-Test-Install.cmd`; `0-Status.cmd`, `1-Test-Install.cmd` and `2-Test-Restore.cmd` ran on Windows PowerShell 5.1 against the real item. The logs of each session are kept on that PC, not in this repository.

The first session ran the previous candidate (Runtime 1.14.2). It showed the cost details window reading the price lists twice a second, which is what Runtime 1.14.3 fixes. Its other results carry over, because nothing else changed between the two builds.

| List item | Result |
| --- | --- |
| 1. Default public build 0.9.3 Build 261116 | Runtime 1.14.3 runs (Keel: 108 running, 5 failed, none of them MNO's). GCO starts as Theatre Commander and as a Career (a cruiser group from the Luzon Strait); Northern Flank starts as Theatre Commander. Each reached its map with the opening naval message, and no "this game has no usaf_e-3c". The purchase list was checked in the files, not opened in the game. |
| 2. Public beta 0.9.3 Build 261216b | A new GCO career, one battle played to its end, the debrief, an award and the next order (1.14.2). Contacts docked, detached to the second monitor and returned (1.14.2). With 1.14.3: no Contact Log activity in 4 h 47 min at the menus; on entering the next mission Contact Log opened its window by itself because it was open when the last mission ended, and its button closed and opened it. |
| 3. F11 and Shift+F11 | F11 toggles the tracker's own panel. Shift+F11 opens MNO's details, whose totals matched the tracker's (1.14.2). With 1.14.3 and the window open: 32 to 34 frames a second with the simulation running, the same as with it closed; 1.14.2 gave 10 to 14. |
| 4. Southern Watch 05 | 70 mission minutes at up to 30 times speed: one forecast at 1410, no second brief and no warning, because nothing significant changed. "Operation complete" offered Continue playing; End Mission gave the After Action Report. The Intel screen itself was not opened; the count comes from the Runtime's log. |
| 5. Keel's mod list | Beta: 101 running, 1 with errors, 6 failed, 7 not started, the same as with 1.2.2. |
| 6. Saved career | The owner's GCO career saved under 1.2.2 on 21 December loads. No save on that PC owns an E-3C, so that case is still untested. |

Found in the test and not changed in 1.2.3:

- The Runtime's own reset of Contact Log on leaving a mission never logged in either session. Contact Log stops at the menus all the same, and it reopens in the next mission as described above. On the GCO campaign map, a scene the Runtime does not treat as "left the mission", Contact Log 1.0.1 still scans its bar for about 100 ms every 3 seconds.
- MNO's cost details window and a detached Contacts window open on the monitor that shows the 3D view.
- On the default build the Runtime reports weather along sensor sight lines, topography on planning maps and F11 campaign totals as not installed, as the read-me says, and SEST UI Follow-up stays inactive there.

## Left out of 1.2.3

- The Ghost Shark launch-depth adapter (MNO Loader 1.2.1): built, not run in the game. It needs its own Workshop item update.
- The High North land front: its land grid cannot be rebuilt for GCO with the tools at hand. GCO keeps the Korea front.
- The two Dynamic Campaign Mod land add-ons as Required Items: only after they pass a play test on both game versions.
- Author changes hidden by MNO's remaining whole-file copies, listed above.
- The Gallery's GCO price for the E-3C and its provider name for the 187 hulls (Gallery `specs.js` is unchanged).
- A saved career that owns an E-3C: none exists on the test PC.
- The world builders still write the 1.2 world. When they are brought up to the published campaigns, take `drop_units`, the Arctic, the land forces and the Career start points into the builder.
