# Steam Workshop texts · MNO 1.2.3

The texts for the 1.2.3 update, as posted. Each block is the whole text of its page, so this file and the live pages can be compared line by line.

Posted on 22 December 2026 (UTC), after the upload at 23:07: the description (02) and a short change note with the upload itself, then between 23:17 and 23:29 the full change note (01) in place of the short one, the pinned Known issues (03) and READ FIRST (04) edited in place with their new titles, the collection description (05), the MNO Loader description (06) and the announcement (07), posted once as topic 358763165797949587. Each page was read back signed out. One block differs from what was handed over: the MNO Loader page kept its own headings and links and got three changes only, and block 06 below is that page as saved. On 23 December 2026 at 00:26 UTC the change note of the small fix (09) went up with that upload, and at 00:31 the two replies to a player (10), which the owner had approved on a decision card. At 02:39 UTC the change note of the second small fix (11) went up with its upload. At 03:39 UTC the change note of the third small fix (12) went up with its upload, and at 03:44 UTC the reply on the Career start (13) was posted once.

- [MNO](https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685) · [MNO Loader](https://steamcommunity.com/sharedfiles/filedetails/?id=3857664985) · [Required Mods collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790)
- [Pinned load order](https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126549070/) · [READ FIRST](https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126466068/) · [Known issues](https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126466003/)

## 01 Change note

```text
Modern Naval Operations 1.2.3 | Northern Watch, real land forces and weather data sets

Campaigns
- New Task Force campaign, Northern Watch - The Bear Gap. October 2028: a Royal Navy led task group with Norwegian, Danish and Dutch ships meets the Northern Fleet between the North Cape and Bear Island. Six missions: a submarine hunt in the gap, a cable repair west of Svalbard, a convoy into Hammerfest, a trail of a cruise-missile submarine with HMS Anson, and two surface actions off the North Cape. What you achieve in one mission changes the next.
- Global Command Operations is now the only dynamic campaign. GCO: Northern Flank 2028 and GCO: Northern Sea Route 2028 are removed. A career saved in either can no longer be reached: the game shows no error and no message, the career is simply not offered any more. GCO careers keep loading. The Arctic bases, forces, patrols and sea lanes of the two, from the Kola to the Bering Strait, are now part of the GCO world, which starts with 232 bases, 345 forces and 64 patrols. A new career gets them.
- GCO land forces: garrisons, air defences and troops ashore use each nation's own equipment, for 33 of GCO's 38 nations, with the closest type where the Workshop has no unit for it. A new career gets them.

Units and data
- Russian, Chinese and Iranian units: 54 figures corrected to published sources. Among them are the speeds of 26 Chinese destroyers, frigates and corvettes, which ran 3 to 5 knots fast, the ceilings of the Flanker family and the J-16's engines. The Gallery has 49 more credited photographs, and 76 encyclopedia pictures of these units are new or replaced (69 new).
- Rearming from a supply ship: MNO now adds this with small rule patches instead of whole copies of other authors' ship files. 174 more ships can reload at sea, and MNO no longer replaces 187 hull files of other mods, so their authors' updates show again. 139 copies stay for now, because the game reads hull measurements from them that the author's file does not carry. On the Default Public Version [CT] UNREP handles replenishment, as it has since 1.2.

Weather
- Weather data sets: a mission can play real weather for its area, changing by place and by time. Make a file beforehand with tools/fetch_weather_grid.py from the GitHub repository (a forecast, past weather or your own table) and put it in the SEST\weather-grids folder. The weather you see is the weather where you look, the Intel forecast names the source, and the map's weather layer shows by itself in these missions. On the stable Public Beta sensors read the data along each line of sight. The game never goes online. Guide: docs/mno/WEATHER-DATA-SETS.md on GitHub.
- GCO battles (stable Public Beta): each sensor check reads Dynamic Campaign Mod's weather where it happens, not the weather under the camera.

Interface and editor
- Group Manager (stable Public Beta): two new buttons beside its four filters, Ground units and Bases and installations. Left-click hides or shows those rows; right-click works as on Group Manager's own filter buttons. The shortcut for all land rows is now Ctrl+Alt+G, because Pop-Out Windows 2.1 uses Ctrl+Shift+G.
- F11 combat costs (stable Public Beta): in a mission F11 opens MNO's costs as a compact panel in MNO's wording. Details opens the full MNO window and Compact goes back. Combat Cost Tracker 0.8.1, its author's update of 21 December, is accepted. Campaign totals keep the full window. The tracker's new land-unit prices are not in MNO's totals yet.
- Mission editor: a new mission starts on today's date at 10:00 instead of 26 June 1985, and the year list runs to 2040. The editor's map shows 910 more places worldwide: naval bases, air bases, key cities, straits and other strategic points, and the world's main airports, cities and ports. A mission made this way opens without MNO. EditorModernDate=0 and EditorWorldPlaces=0 in plugins\sest_runtime.ini bring back the game's own behaviour.

Fixes
- Global Command Operations starts again on the Default Public Version (0.9.3-261116). The purchase list named the E-3C Sentry, which the game has only in the stable Public Beta, and Dynamic Campaign Mod refused the career with "this game has no usaf_e-3c". The E-3C is off the list. The E-3A and E-3G stay at the same tier and price.
- Weather reports: the Intel screen gets at most one short METOC brief per game hour, and only when a significant change was forecast since the last one. New fog, thunderstorms and sea state 6 still warn at once. In plugins\sest_runtime.ini, MetocIntel=all brings back every post and MetocIntel=0 turns them off.
- Contacts window: it goes away with the mission and no longer runs over the menus. If it was open when the mission ended, it opens by itself in the next one.
- F/A-18E and F/A-18F loads work again. U.S. Navy 2027 Capabilities renamed its wing-mounted AIM-120D-3 on 20 December, and MNO's loads named the old one.
- Removed an unused Gallery image.

MNO Runtime 1.15.0. No new Required Items. Keep MNO Loader 1.2. The 229-entry order and the profile "MNO 1.2.2" stay valid. Running GCO and Task Force careers continue; careers in the two removed campaigns can no longer be reached. Thank you to Medicinal for the report.
```

## 02 MNO description

```text
MNO description for 1.2.3, complete text with Steam formatting tags (final, from FACTS-FINAL-1.2.3.md of 22 December 2026 22:50 UTC; Gallery counts from the staged item, 23:02 UTC).
The tags are a reconstruction of the live page: paste it, use Steam's Preview and compare before saving.
Length below the line: 7834 characters, 7899 if Steam counts each line break twice (limit 8,000).
Paste everything below the line.
----------------------------------------
[h1]Modern Naval Operations[/h1]
[b]1.2.3 | Windows | Sea Power 0.9.3, default version or stable public beta | Keel 0.9.0 | Dynamic Campaign Mod 1.0.6[/b]

Modern Naval Operations (MNO), formerly the SEST Integration Pack, brings coalition command, campaign progression, logistics and service records together in Sea Power.

Command a coalition in [b]Global Command Operations[/b], the persistent world campaign, or follow six authored Task Force campaigns with their own operations and progression.

[h2]New in 1.2.3[/h2]
[list]
[*][b]Northern Watch[/b]: a sixth Task Force campaign, against the Northern Fleet off the North Cape.
[*]GCO is the one dynamic campaign: the two northern GCO campaigns are retired and their careers can no longer be reached; their Arctic bases join the GCO world.
[*]GCO garrisons, air defences and troops use each nation's own equipment (33 of GCO's 38 nations).
[*]Russian, Chinese and Iranian units: 54 figures corrected to published sources, 49 new photographs.
[*]Weather data sets: load a forecast or past weather for a region, and missions play it by place and time.
[*]174 more ships can reload from a supply ship, and MNO no longer replaces 187 hull files of other mods.
[*]Mission editor: today's date, years to 2040, 910 more places on the map.
[*]Group Manager filters for ground units and bases and a compact F11 cost panel (stable Public Beta).
[*]Fixed: GCO starts on the Default Public Version again, F/A-18E/F loads work again, at most one METOC brief per game hour, and the Contacts window stays off the menus.
[/list]

[b]Keys:[/b] Ctrl+Shift+D/N/A sets day, night or automatic map lighting, Ctrl+Alt+D/N/A the topographic one. Ctrl+Alt+G toggles land rows in Group Manager.

[h2]Global Command Operations[/h2]
Set in October 2028, Global Command Operations puts you in charge of a coalition's growing naval force. Recruit ships and aircraft, support deployed units, respond to Admiralty assignments and fight engagements in Sea Power before returning to the strategic situation. The world begins with 232 bases, 345 forces and 64 patrols, from the Southern Ocean to the Russian Arctic. New careers with new rules open a land front in Korea.

GCO builds on Bungalow's [b]Dynamic Campaign Mod[/b], which remains a separate required subscription.

[h2]Six Task Force campaigns[/h2]
[list][*][b]Southern Watch[/b] — protect the sea routes north of Australia, beginning with a frigate and helicopter.
[*][b]Southern Reach / Tasman Shield[/b] — operations across the Tasman, South Pacific and Antarctic approaches.
[*][b]Red Line[/b] — command a Chinese carrier group, with reconnaissance and recovery operations alongside its main missions.
[*][b]Sulu Line[/b] — lead a Philippine force with its own budget and supply requirements.
[*][b]Makran Line[/b] — protect the Pakistan Navy's tanker route to Karachi.
[*][b]Northern Watch[/b] — hold the gap between the North Cape and Bear Island with a Royal Navy led task group.[/list]
In every campaign, reinforcements, weather changes and contacts arrive as each battle unfolds, and the Situation screen names only the enemy ships your forces have seen. Each mission can also be played on its own from the Scenarios menu.

Each campaign has its own Service Record. Stories and operations are fictional.

[h2]Install or update[/h2]
You need [b]Sea Power 0.9.3 on Windows[/b]. Both Steam versions work:
[list][*][b]stable Public Beta (0.9.3-261216): the most MNO features.[/b] In missions and scenarios, sensors see the weather along each line of sight (hide behind a squall, radar fades in heavy rain); show the fronts under Layers. GCO battles read Dynamic Campaign Mod's weather by place. Also R.A.T.S. Topographic Map on campaign maps, F11 campaign cost totals, the Contacts window fixes, Formation UI mode and camera compass. To switch: right-click Sea Power in Steam, Properties, Game Versions & Betas, [b]stable[/b].
[*][b]Default Public Version (0.9.3-261116):[/b] the weather still moves, but sensors read the weather at the camera and those extras stay off. [b][CT] UNREP[/b] and [b][CT] TRAM[/b] run only here (on the beta MNO keeps its own replenishment).[/list]
[b]New install[/b]
[olist][*]Open the [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790]Modern Naval Operations collection[/url], press [b]Subscribe to all[/b] and let Steam finish downloading.
[*]Set the load order in one go: follow the pinned discussion [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126549070/]Paste-in load order for MNO 1.2.2[/url]. By hand: [b]MNO Loader[/b] at the very top, Modern Naval Operations right below it, every other mod below them, Keel ticked.
[*]Start the game and choose [b]Trust[/b] when Keel asks about MNO Loader.[/olist]
[b]Updating from 1.2.2[/b]
Keep the standard 229-entry order (profile "MNO 1.2.2"). Keep MNO Loader 1.2. Running GCO and Task Force careers continue. Careers saved in the two retired northern campaigns can no longer be reached, and the game shows no message. A new GCO career gets the Arctic bases and each nation's own land forces. Back up campaign saves before changing profiles.

If Keel does not ask and its report (the card at the bottom left of the main menu, or Ctrl+Shift+K) starts with "Waiting for your OK: MNO Loader", press [b]Trust[/b] there and restart once.

[h2]Optional DCM Land profile[/h2]
Subscribe separately to [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552]Expanded Ground Forces[/url] and [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699]Construction Extension[/url]. Open DCM-ADDONS.txt and DCM-LAND-PROFILES.ini in the installed MNO folder. The 231-entry profile puts the extensions after the standard 229 entries. Restart and check Keel for both. Back up saves and start a fresh Theatre Commander career with new rules. Keep both enabled for that save.

[b]From R12–R16?[/b] Switch off the old SEST Integration Pack (3812461539). A GCO world from 0.25 or earlier needs a new game.

[h2]Fleets, aircraft and commanders[/h2]
The fleets include modern units from other Workshop mods, among them the [b]MQ-28 Ghost Bat[/b], the [b]ADM-160-N MALD-N[/b] and the [b]MQ-25A Stingray[/b] (all Required Items). Loadouts that other ticked mods add to an aircraft add up instead of hiding each other, air-to-air refuelling uses corrected transfer rates on 168 aircraft, and AGM-114's [b][CT] UNREP[/b] takes over underway replenishment where it runs. More than 500 unit and weapon figures are corrected to published sources, each named in its SEST Stat Fixes file. The commander picker shows each navy's emblem and adds Pacific 2027's painted portraits when that optional mod is loaded (by TofuFallingFromSky, with thanks).

The encyclopedia shows a real photograph for 1,210 units from the MNO Gallery's 796 credited photographs: 888 of their own type, the rest marked "Class photo". Open the installed MNO folder and double-click Open MNO Encyclopedia.cmd or Gallery/gallery.html for the offline Gallery, weapon ranges, sensors and campaign prices.

[h2]Workshop authors and credits[/h2]
MNO brings together content and systems from the original Workshop creators. CREDITS.txt and DISTRIBUTION-SCOPE.txt identify the material supplied with MNO, including the authors' files MNO edits, which stay under their authors' terms. MNO's own code is MIT; its original campaigns and art are CC BY-NC-ND 4.0, © SocRefleX27 / SEST-DEV. Source code: [url=https://github.com/SEST-HOBBY/Seapower-mods]GitHub[/url]. How the plugins are built: BUILD-FROM-SOURCE.md there.

[h2]Support[/h2]
When reporting an issue, give the game build, campaign or scenario, what happened and whether it repeats after a restart. If something does not load, add Keel-report.txt (the game's BepInEx folder) and Player.log.
```

## 03 Known issues (pinned topic, edited in place)

```text
TITLE: Known issues in 1.2.3

[h1]Known issues in 1.2.3[/h1]
For Sea Power 0.9.3 on Windows: the Default Public Version (261116) and the stable Public Beta (261216b). Updated as things are fixed.

[b]Fixed in 1.2.3[/b]
[list]
[*][b]GCO would not start on the Default Public Version (261116):[/b] every Global Command Operations career stopped with "this game has no usaf_e-3c". Fixed. Let Steam update MNO and start the career again.
[*][b]Contacts window:[/b] it stayed active over the menus after you left a mission. It now goes away with the mission, and if it was open it opens by itself in the next one.
[*][b]Weather posts:[/b] the Intel screen filled with a post for every forecast step. It now gets at most one brief per game hour, with fog, thunderstorm and sea state 6 warnings at once.
[*][b]F/A-18E and F/A-18F loads:[/b] U.S. Navy 2027 Capabilities renamed its wing-mounted AIM-120D-3 on 20 December and MNO's loads named the old one. They work again.
[/list]

[b]New in 1.2.3: what to know and what to report[/b]
Played on both game versions before release unless a line says otherwise.
[list]
[*][b]Northern Watch:[/b] A new campaign of six missions. Layouts this far north are new ground for MNO: report any mission that starts with forces out of reach of each other. Missions 1, 3 and 6 were opened before release and none was played to its end; missions 2, 4 and 5 were not opened.
[*][b]Retired GCO campaigns:[/b] A career saved in GCO: Northern Flank 2028 or GCO: Northern Sea Route 2028 can no longer be reached. The game shows no error and no message; the career is simply not offered. Global GCO careers keep loading.
[*][b]Arctic bases in GCO:[/b] New careers get the Arctic bases, forces and patrols. A running career keeps the world it started with. Played on the stable Public Beta only.
[*][b]GCO land forces:[/b] New careers get each nation's own equipment ashore. Report a garrison or air defence site that looks wrong for its nation, with the base name. Not yet played.
[*][b]Weather data sets:[/b] A data set plays in missions that set no timed weather of their own, not inside GCO battles. Past its last step the last weather holds. Give the file's source and dates with any report. Played on the stable Public Beta with an earlier build of 1.2.3 only.
[*][b]Weather by place in GCO battles:[/b] Stable Public Beta only. On the Default Public Version sensors still read the weather at the camera. Not yet played.
[*][b]Rearming at sea:[/b] MNO adds at-sea rearming by rule instead of replacing authors' hull files, where MNO's replenishment runs (stable Public Beta). On the Default Public Version [CT] UNREP handles replenishment, as it has since 1.2. Report a ship that rearmed at sea in 1.2.2 and no longer does. Played on the stable Public Beta only.
[*][b]Mission editor places:[/b] MNO's own place names need the game and the Workshop folder on the same drive. At world zoom the names overlap over Europe and the United States; zoom in to read them. Opening and saving an older mission was not tried.
[*][b]Group Manager filters:[/b] Stable Public Beta only. The shortcut for all land rows moved to Ctrl+Alt+G, because Pop-Out Windows 2.1 uses Ctrl+Shift+G.
[*][b]F11 compact panel:[/b] Stable Public Beta, missions only; campaign and GCO totals keep the full window. Combat Cost Tracker 0.8.1 prices land units, and MNO's totals do not include those yet.
[/list]

[b]Still open from 1.2.2[/b]
[list]
[*][b]Ship deployment:[/b] if a battle fails after leaving port, keep the save and the generated mission and note your departure base and ships.
[*][b]Time compression:[/b] in slow battles, compare 30 real seconds at 1x and 5x and give the location and overlays in use.
[*][b]Missing hull or gun:[/b] report it with a screenshot and the variant (Type 055 (2020) and De Zeven Provinciën were not measured at upload).
[*][b]Optional DCM Land:[/b] please test construction queues and division assignments after saving and reloading, with both extensions running in Keel.
[/list]

[b]Intended differences between Default (261116) and stable Beta (261216b)[/b]
[list]
[*][b]Sensor weather:[/b] Default reads weather at the camera position (a limit of that game build). Beta samples along the line of sight.
[*][b]Planning screens and F11 totals:[/b] Topographic Map on planning screens and F11 campaign cost totals are off on Default and available on Beta.
[*][b]Replenishment:[/b] Default uses [CT] UNREP and [CT] TRAM when running. Beta uses MNO's replenishment.
[*][b]GCO weather:[/b] standalone missions and GCO battles use separate weather systems. A GCO battle without a moving scripted front is expected; on Beta its sensors read Dynamic Campaign Mod's weather by place.
[/list]

[b]Author mods and optional add-ons[/b]
[list]
[*][b]Custom Loadout Editor:[/b] MNO includes a compatibility adapter for the beta build. Custom loadouts before flight and after reload are still being verified across both builds.
[*][b]Air-to-Air Refueling:[/b] use the Keel port (3852242240) only. Do not run the legacy AAR mod (3820705074) alongside it on 0.9.3.
[*][b]Held author plugins:[/b] MNO Loader and Keel hold incompatible author plugins (for example older Anchor Chain plugins such as JMSDF Fleet's js_taigei_bow.dll, while ship data loads separately). Keel's report (BepInEx\Keel-report.txt) names each held plugin with the reason. They start again by themselves once their authors update them.
[*][b]Author plugins seen failing in December logs:[/b] five JMSDF Fleet parts and [CT] UNREP 0.2.20 fail on the beta, Drone Control reports an unsupported assembly and the Ghost Shark launch-depth hook does not attach. Their ship and aircraft data still load. Being worked on for a later update.
[/list]

[b]Changed on purpose[/b]
[list]
[*][b]GCO purchase list:[/b] the E-3C Sentry is no longer offered, because the Default Public Version of the game does not have it. The E-3A and E-3G remain at the same tier and price.
[*][b]Mission weather on the map:[/b] since 1.2.2 the layer starts hidden, except in a mission that plays a weather data set. Switch on the weather fronts under Layers; hover a front for details. The weather itself is unchanged.
[*][b]Weather posts in Intel:[/b] at most one brief per game hour by default, and only after a significant forecast change. In plugins\sest_runtime.ini, MetocIntel=all brings back every forecast post and MetocIntel=0 turns them off.
[/list]

[b]Known issues and work in progress[/b]
[list]
[*][b]Second monitor:[/b] MNO's detailed cost window and a detached Contacts window open on the monitor that shows the 3D view.
[*][b]UI overlays and Layers menu:[/b] weather and topography hover text can overlap, and map click-through under overlays is queued for cleanup.
[*][b]F11 combat cost estimates:[/b] several unit valuations are still being checked against primary sources. F11 dollar totals are separate from GCO campaign credits.
[*][b]GCO shipyards:[/b] some procurement yard rules (such as RoC Hai Kun orders) are handled by Dynamic Campaign Mod and are still being verified.
[*][b]Authors' updates hidden by MNO's copies:[/b] MNO still ships whole copies of some files their authors changed after 19 December. Not taken in yet: the new F/A-18E and F/A-18F loads of U.S. Navy 2027 Capabilities, the Hypersonic Waverider 1.0.7 flight profile, and small figures on RGM-109J, RIM-174A, RIM-174C, RIM-66P and GBU-53.
[/list]

[b]Reporting an issue[/b]
Include your Sea Power build (261116 or 261216b), the mission or mode and, before relaunching, the affected save along with:
[code]%USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\Player.log
BepInEx\Keel-report.txt[/code]
```

## 04 READ FIRST (pinned topic, edited in place)

```text
TITLE: READ FIRST | Install, update and report a problem (1.2.3)

[h1]READ FIRST: install, update, report a problem (1.2.3)[/h1]

[b]Install[/b]
[url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126549070/]Paste-in load order for MNO 1.2.2[/url]
[list]
[*]Press Subscribe to all on the [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790]Modern Naval Operations | Required Mods[/url] collection, or subscribe to this item and its Required Items. Let Steam finish downloading.
[*]In the Mod Manager, put MNO Loader at the very top and Modern Naval Operations right below it, above every other mod, with Keel switched on. LOAD-ORDER.txt in this item's folder gives the tested order.
[*]Start the game. Keel asks once whether to trust MNO Loader: choose Trust.
[/list]
MNO 1.2.3 targets Sea Power 0.9.3 on Windows, both the Default Public Version (261116) and the stable Public Beta (261216b), with R.A.T.S. Keel 0.9.0 or later and Dynamic Campaign Mod 1.0.6 or later.
[list]
[*]On Default (261116), MNO Loader adapts nothing and the authors' mods run as written.
[*]On stable Beta (261216b), MNO Loader adapts the author mods MNO has reviewed and holds back the few known to break the build.
[*]On a game build MNO has not reviewed, MNO Loader adapts nothing until it is updated, and some author mods may log errors until then.
[*]The standard profile has 229 entries. For the two optional DCM extensions follow DCM-ADDONS.txt in your MNO folder.
[/list]

[b]After an update[/b]
Steam delivers MNO 1.2.3 automatically. Keep the standard 229-entry order (profile "MNO 1.2.2"). Keep MNO Loader 1.2. Running GCO and Task Force careers continue. Careers saved in the two retired northern campaigns can no longer be reached, and the game shows no message. A new GCO career gets the Arctic bases and each nation's own land forces. Back up campaign saves before changing profiles.

[b]Optional DCM Land[/b]
Subscribe separately to [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552]Expanded Ground Forces[/url] and [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699]Construction Extension[/url]. Open DCM-ADDONS.txt and DCM-LAND-PROFILES.ini in the installed MNO folder. The 231-entry profile puts the extensions after the standard 229 entries. Restart and check Keel for both. Back up saves and start a fresh Theatre Commander career with new rules. Keep both enabled for that save.

[b]Offline encyclopedia[/b]
Open the installed MNO folder and run Open MNO Encyclopedia.cmd or open Gallery/gallery.html directly. No server or setup required.

[b]Weather data sets[/b]
Optional. The guide is docs/mno/WEATHER-DATA-SETS.md in the [url=https://github.com/SEST-HOBBY/Seapower-mods]GitHub repository[/url]; the files go in %USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\SEST\weather-grids.

[b]Coming from R12–R16[/b]
Switch off the old Modern Naval Operations item (3812461539). SETUP, the Companion Kit and the Anchor Chain preloader are no longer used: with the game closed, move SEST.BetaSafeBootstrap.dll and AnchorChain.Preloader.dll out of Sea Power\BepInEx\plugins if an earlier SETUP left them there. SEST-PROFILES.txt in the item folder covers the details. A GCO world from 0.25 or earlier needs a new game.

[b]Reporting a problem[/b]
Check [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126466003/]Known issues in 1.2.3[/url] first (including the intended differences between Default 261116 and Beta 261216b). Then post in Bug reports and include:
[list]
[*]your Sea Power build (261116 or 261216b), and the campaign or scenario;
[*]what you were doing, what happened, and whether it repeats after a restart;
[*]a screenshot of the top of your Mod Manager list (and for display issues, a screenshot at your normal resolution);
[*]for a crash, lost progress, weather reset or something that won't load: copy the affected save and the log files below before launching the game again (remove any personal information).
[/list]
[code]%USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\Player.log
Sea Power\BepInEx\Keel-report.txt[/code]
For launch delays, also include Keel's cached mno-timing.txt.

A unit with a missing or wrong model is usually its own mod's asset. If MNO carries a changed copy of that unit's file, CREDITS.txt and DISTRIBUTION-SCOPE.txt in the item folder name the mod it came from.
```

## 05 Collection description

```text
[h1]Modern Naval Operations | Required Mods[/h1]
[b]MNO 1.2.3 | Standard setup | 229 items[/b]
This collection brings together Modern Naval Operations (MNO), its companion MNO Loader and the 227 Workshop mods MNO requires. Use Subscribe to all to get the complete set in one step.

The original creators supply the ships, submarines, aircraft, weapons, facilities and tools. MNO adds Global Command Operations, the persistent world campaign for Dynamic Campaign Mod, and six Task Force campaigns: Southern Watch, Southern Reach / Tasman Shield, Red Line, Sulu Line, Makran Line and Northern Watch.

[b]After subscribing[/b]
[list]
[*]Let Steam finish downloading every item.
[*]Set the load order: MNO Loader at the very top, Modern Naval Operations right below it, every other mod below them, Keel enabled. The pinned discussion [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126549070/]Paste-in load order for MNO 1.2.2[/url] does it in one go.
[*]Start the game. When Keel asks whether to trust MNO Loader, choose Trust (again after each MNO Loader update).
[/list]
MNO 1.2.3 runs on Sea Power 0.9.3 on Windows, in the Default Public Version (261116) or the stable Public Beta (261216b), with R.A.T.S. Keel 0.9.0 and Dynamic Campaign Mod 1.0.6. The stable Public Beta gets the most MNO features. The [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685]MNO page[/url] covers installation, saves and support in full.

[b]Coming from R12–R16?[/b] Switch off the old SEST Integration Pack item (3812461539). MNO replaces it, and this collection no longer includes it.

[b]Optional DCM Land profile[/b]
Subscribe separately to [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552]Expanded Ground Forces[/url] and [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699]Construction Extension[/url]. Open DCM-ADDONS.txt and DCM-LAND-PROFILES.ini in the installed MNO folder. The 231-entry profile puts the extensions after the standard 229 entries. Restart and check Keel for both. Back up saves and start a fresh Theatre Commander career with new rules. Keep both enabled for that save.

[b]Credits[/b]
Every mod here belongs to its creator. Keep them subscribed, and credit them when you share screenshots or report an issue with their mod. Campaign operations, coalition alignments and deployments are fictional.

Preview photograph: No 75 Squadron F-35A at RAAF Base Tindal, July 2023. U.S. Air Force photo by Senior Airman J. Michael Peña, public domain, via Wikimedia Commons.
Banner photograph: USS Arleigh Burke (DDG 51) in the Mediterranean Sea. U.S. Navy photograph by Journalist 2nd Class Patrick Reilly, public domain; Navy photograph 030313-N-0115R-077, via Wikimedia Commons.
```

## 06 MNO Loader description

The page as saved on 22 December 2026. Against the page of Loader 1.2 it changes three things: the version line now reads "1.2.2 and later", the beta build reads 261216b, and the last paragraph names the source on GitHub. MNO Loader itself was not updated.

```text
[h1]MNO Loader[/h1]
[b]Loader 1.2 | Companion for Modern Naval Operations 1.2.2 and later[/b]
MNO Loader is the companion item for [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685]Modern Naval Operations[/url]. It is a Keel compatibility pack: it checks the installed game build and, on a build MNO has reviewed, adapts the Workshop mods MNO depends on to that build. It also holds the few mods known to break that build, and names everything else in Keel's report without stopping it.

[h2]What you need[/h2]
[list]
[*][url=https://steamcommunity.com/sharedfiles/filedetails/?id=3835527459]Keel - Sea Power Mod Loader[/url] 0.9.0 or later.
[*]Sea Power 0.9.3, the Default Public Version (261116) or the stable Public Beta (261216b). MNO is reviewed and tested on both; on the Default Public Version MNO Loader adapts nothing and the authors' mods run as they wrote them.
[/list]

[h2]First start[/h2]
The first time the game starts with MNO Loader, Keel asks whether to trust MNO.Preparer.dll. Choose [b]Trust[/b]. MNO Loader never trusts itself, and Keel asks again only if the file changes. At the main menu, Keel's panel and BepInEx\Keel-report.txt list what MNO Loader adapted and what it held, with a reason for each.

[h2]Load order and optional DCM extensions[/h2]
Keep MNO Loader first, MNO second and Keel enabled. See [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126549070/]Paste-in load order for MNO 1.2.2[/url].

The optional 231-entry DCM Land profile adds [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552]Expanded Ground Forces[/url] and [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699]Construction Extension[/url]. Subscribe separately and check Keel for Dynamic Campaign Mod, DCM: Expanded Ground Forces and DCM Buildings after restarting. Loader 1.2 stays in slot 1.

[h2]Good to know[/h2]
[list]
[*]MNO Loader changes nothing on disk. Keel keeps the adapted copies in its own cache, and the authors' files stay as they made them.
[*]On a game build MNO has not reviewed, it adapts and holds nothing. Mods it would have adapted may then log errors until MNO Loader is updated for that build.
[*]To play without it, switch MNO Loader off in the Mod Manager.
[/list]
MNO Loader's code is MIT-licensed, © SocRefleX27 / SEST-DEV. The Anchor Chain policy and adapter files it builds on keep their own MIT notice (LICENSE-beta-anchorchain.md). Source code: [url=https://github.com/SEST-HOBBY/Seapower-mods]GitHub[/url]. How the plugins are built: BUILD-FROM-SOURCE.md there.
```

## 07 Announcement topic (new, once)

```text
TITLE: MNO 1.2.3 is live | Northern Watch, real land forces and weather data sets

[h1]Modern Naval Operations 1.2.3[/h1]
[list]
[*][b]Northern Watch[/b]: a sixth Task Force campaign, against the Northern Fleet off the North Cape.
[*]GCO is the one dynamic campaign: the two northern GCO campaigns are retired and their careers can no longer be reached; their Arctic bases join the GCO world.
[*]GCO garrisons, air defences and troops use each nation's own equipment (33 of GCO's 38 nations).
[*]Russian, Chinese and Iranian units: 54 figures corrected to published sources, 49 new photographs.
[*]Weather data sets: load a forecast or past weather for a region, and missions play it by place and time.
[*]174 more ships can reload from a supply ship, and MNO no longer replaces 187 hull files of other mods.
[*]Mission editor: today's date, years to 2040, 910 more places on the map.
[*]Group Manager filters for ground units and bases and a compact F11 cost panel (stable Public Beta).
[*]Fixed: GCO starts on the Default Public Version again, F/A-18E/F loads work again, at most one METOC brief per game hour, and the Contacts window stays off the menus.
[/list]

[b]Updating[/b]
Keep the standard 229-entry order (profile "MNO 1.2.2"). Keep MNO Loader 1.2. Running GCO and Task Force careers continue. Careers saved in the two retired northern campaigns can no longer be reached, and the game shows no message. A new GCO career gets the Arctic bases and each nation's own land forces. Back up campaign saves before changing profiles.

[b]Northern Watch - The Bear Gap[/b]
Open Campaigns and choose Northern Watch - The Bear Gap. October 2028: with the Northern Sea Route about to freeze, the Northern Fleet tests the gap between the North Cape and Bear Island. Task Group 331, Royal Navy led with Norwegian, Danish and Dutch ships, hunts a submarine in the gap, covers a cable repair west of Svalbard, brings a convoy into Hammerfest, trails a new cruise-missile submarine with HMS Anson, and meets the Northern Fleet's surface group and then its battlecruiser off the North Cape.

[b]Weather data sets[/b]
Optional, for players who want real weather over a mission area. tools/fetch_weather_grid.py in the [url=https://github.com/SEST-HOBBY/Seapower-mods]GitHub repository[/url] writes a file from a forecast, from past weather or from your own table. Put it in %USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\SEST\weather-grids. A mission whose area the file covers then plays it: different weather in different places, changing through the mission. The game never goes online. The guide is docs/mno/WEATHER-DATA-SETS.md.

[b]Mission editor[/b]
A new mission opens on today's date, the year list runs to 2040, and the map names naval bases, ports, air bases and strategic points worldwide. A mission you open keeps its own date, and a mission made this way opens without MNO.

[b]Interface[/b]
On the stable Public Beta, Group Manager's filter row has Ground units and Bases buttons: left-click hides or shows those rows, right-click shows only them. In a mission, F11 opens a compact MNO cost panel; Details opens the full window and Compact goes back.

If something is wrong, check [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126466003/]Known issues in 1.2.3[/url] and include your game build, campaign, side and enabled profile when reporting it. Please remove personal information from logs before posting.
```

## 08 Paste-in load order topic

No change. 1.2.3 changes no Required Item, the order keeps 229 entries and the profile keeps the name "MNO 1.2.2". The title "Paste-in load order for MNO 1.2.2" stays, and every link to it stays valid.

## 09 Change note of the small fix, 23 December 2026

Posted with the second upload, 23 December 2026 at 00:26 UTC. See "Small fix of 23 December 2026" in [README.md](README.md).

```text
1.2.3, small fix of 23 December 2026

Northern Watch, missions 1 (The Bear Gap) and 2 (Cable Ground): your frigates and destroyer, the Merlin and the Poseidon now start on Weapons Tight. They started on Weapons Free, found the Russian intelligence ship or research vessel within minutes and sank her. The orders forbid that, so the mission was lost before you had given an order.

Four mission files change and nothing else: same load order, same Required Items, MNO Loader stays 1.2. The fix applies the next time either mission is started.
```

## 10 Replies to a player

Posted once each on 23 December 2026 at 00:31 UTC, with the owner's approval of both texts.

In [Bug reports](https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126465917/), to the report that no campaign loads because "there is no E-3C":

```text
Medicinal, thank you: your report found a real fault. MNO's purchase lists for Global Command Operations named the E-3C Sentry, which the game only has in the stable Public Beta. On the Default Public Version, Dynamic Campaign Mod therefore refused to start Global Command Operations.

MNO 1.2.3 is out and fixes it. Let Steam update MNO, then start the career again. Nothing changes in the load order. If it still stops, please post the exact message and your Keel-report.txt (Sea Power\BepInEx).
```

In [Suggestions and requests](https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126465892/), to the request for more starting points:

```text
Thanks, Medicinal, noted for the next campaign pass. Which campaign did you mean: a Global Command Operations career, or one of the Task Force campaigns such as Southern Watch? And where did the opening feel too tight: the first purchase, or keeping ships supplied afterwards?

In GCO every career start gives 500 points today. Knowing where it pinched tells us whether to raise that number or to offer a larger start as an option.
```

## 11 Change note of the second small fix, 23 December 2026

Posted with the third upload, 23 December 2026 at 02:39 UTC. See "Second small fix of 23 December 2026" in [README.md](README.md).

```text
1.2.3, second small fix of 23 December 2026

Northern Watch, mission 3 (The Coast Road): the Russian submarine can no longer fire in the first minute. The mission started her on Hold, but the game frees a computer-run unit's weapons as soon as it notices an enemy, so she torpedoed the convoy from 14 miles before you could act and the mission was lost about 16 minutes in. Her weapons are now off until minute 40. She closes the convoy's track from the start and can be found and hunted from the start. If she is still there at minute 40, she attacks.

Two mission files change and nothing else: same load order, same Required Items, MNO Loader stays 1.2. The fix applies the next time the mission is started.
```

## 12 Change note of the third small fix, 23 December 2026

Posted with the fourth upload, 23 December 2026 at 03:39 UTC. See "Third small fix of 23 December 2026" in [README.md](README.md).

```text
1.2.3, third small fix of 23 December 2026

Global Command Operations: a new Career now starts with 3,500 points for its first force, up from 500. The Task Force Builder charges a ship together with her weapons, so in the US Navy's list 500 bought one Burke of 1991 or one cruiser of the 1980s, against a side that fields its newest ships from the first day. 3,500 buys four Flight IIA Burkes with their standard weapons. Points you do not spend stay with the Career as yard points.

One file changes (the GCO campaign definition) and nothing else: same load order, same Required Items, MNO Loader stays 1.2. The new start applies when a new Career is begun.
```

## 13 Reply to the player on the Career start

Posted once on 23 December 2026 at 03:44 UTC in [Suggestions and requests](https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126465892/), with the owner's approval, after the player answered the question of block 10: a GCO Career, 500 points, one cruiser of the 1980s or one Burke of the 1990s, and a first battle lost to hypersonic missiles.

```text
Thanks, that is exactly what we needed to know. You are right: 500 points bought one 1990s Burke or one 1980s cruiser, and the other side fields its newest ships from the first day. The career start is now 3,500 points, enough for four Flight IIA Burkes with their standard weapons. It is live and applies to a new career.

One tip for the first week: the one-star posts off Cape Hatteras and west of Guam start in quiet waters, with nothing reported within 300 miles. The Luzon Strait post starts within reach of enemy aircraft.
```

## 14 Follow-up reply to the player after two first battles

Posted once on 23 December 2026 at 06:04 UTC in the same topic, with the owner's approval, after the two first battles at the default post recorded in the [README](README.md#play-test-of-the-steam-version). Block 13 had named four Flight IIA Burkes, and that group was the one lost in four minutes.

```text
One more thing, after fighting that first battle at the Luzon Strait ourselves: the weapon fits matter more than the number of ships. Four Flight IIA Burkes with 2000s weapons were sunk within four minutes by YJ-20s. Three Burkes with 2019 to 2025 weapons (SM-6, ESSM Block 2) were untouched after eight minutes of the same attack. So spend the 3,500 on the newest fits, or start at one of the quiet posts.
```

## 15 Change note of the fourth small fix, 23 December 2026

Posted with the fifth upload, 23 December 2026 at 11:24 UTC. See "Fourth small fix of 23 December 2026" in [README.md](README.md).

```text
1.2.3, fourth small fix of 23 December 2026

F-35C: the Sidewinder is back on its loadouts. F-35C Lightning II Alt. Loadouts renamed its AIM-9X Block II+ on 20 December, and MNO's F-35C still asked for the old name, so 23 loadouts listed no Sidewinder. They now carry two AIM-9X-3 again.

One file changes (aircraft/usn_f-35c.ini) and nothing else: same load order, same Required Items, MNO Loader stays 1.2.
```
