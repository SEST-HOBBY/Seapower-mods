# Steam texts for MNO 1.2.5

Sections 01 (the 1.2.5 note is `STEAM-CHANGE-NOTE.txt`), 04 and 05 are the texts for 1.2.5; the others are as posted for 1.2.4 on 24 December 2026 and did not change.

## 01 Change notes

1.2.4 (06:56): the text of `STEAM-CHANGE-NOTE.txt`.

Hotfix 1 (07:39):

    Modern Naval Operations 1.2.4 hotfix 1 | GCO loads again after Modern US Navy's 24 December update
    - Modern US Navy renamed its SH-60B again (usn_sh-60b_late is now usn_sh-60b_y2k). GCO, the encyclopedia and the price lists now name the new unit, so Global Command Operations opens again.
    - Rebuilt on the authors' updates to 24 December 2026: Modern US Navy, US Naval Aviation, Euromod Main Pack, Royal Australian Defence Forces 0.8.5 and Spanish Navy (Cold War).
    - Thanks to Spectre and brm for the reports.

Hotfix 2 (08:04):

    Modern Naval Operations 1.2.4 hotfix 2 | GCO Career: a requested ship now sails to join you
    - A ship requested in a Global Command Operations Career was approved and commissioned but then stayed in harbour under the Theatre. GCO was missing the sector map Dynamic Campaign Mod reads, so no sector commander gave her an order. The map is now in the item: she gets the order to follow your task force, and the command list shows fleets and sectors.
    - Thanks to Spectre for the report.

## 02 Required Items and collection

MNO's Required Items: 3836992660 (Swedish Armed Forces - Combined pack) added, the 14 items `REQUIRED-MODS.txt` names removed; 228 became 214. Collection 3812390790: the same change, 229 became 215. Both read back from the public pages: the 214 ids and MNO equal the 215 entries of the profile in `LOAD-ORDER.txt`.

## 03 Pinned topic: Paste-in load order for MNO 1.2.4

Topic 358762728126549070. The `[code]` block is the profile at the end of `LOAD-ORDER.txt`.

    [b]MNO 1.2.4[/b] runs on the Default Public Version (0.9.3-261116) and the stable Public Beta (0.9.3-261216b).

    [b]New in 1.2.4:[/b] 215 entries (229 before). [b]Swedish Armed Forces - Combined pack[/b] (3836992660) replaces its author's six separate Swedish mods. Four mods leave because THE REDFOR MOD ships their files (ISKANDER-M, Tu-16N, Su-30SM2, 3M25 Meteorit) and five are now optional (The Second Northern War, MareNostrum '28, Steadfast Lantern, Prithvi II/III TBM, ICBM Silo Fields). Press [b]Subscribe to all[/b] on [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790]the Required Mods collection[/url] to get the pack; the profile leaves the old ones unticked.

    The block is MNO 1.2.4's tested order as a [b]Mod Profile[/b] named [b]MNO 1.2.4[/b].
    [olist]
    [*]Let Steam finish downloading, start Sea Power once to the main menu, then quit.
    [*]Press [b]Windows key + R[/b], paste [b]%USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power[/b], press Enter. Right-click [b]usersettings.ini[/b] (it may show as "usersettings"), choose [b]Open with > Notepad[/b], paste the whole block on a new line at the very end, save.
    [*]In the [b]Mod Manager[/b], under [b]Mod Profiles[/b], press [b]Load[/b] next to MNO 1.2.4.
    [*]Tick any other mods you want (the profile switches off mods it does not list; optional ones go at the bottom), press [b]Accept[/b], then [b]Restart[/b]. If Keel asks about MNO Loader, choose [b]Trust[/b].
    [/olist]
    Then leave the order alone: the red [b]![/b] beside MNO, its "Move dependencies" fix and [b]Sort[/b] put other mods above MNO and undo its fixes. The steps are also at the end of LOAD-ORDER.txt.

    [code]
    [LoadOrderProfile_MNO 1.2.4]
    NumberOfModFiles=215
    Mod1Directory=3857664985
    Mod2Directory=3849057685
    Mod3Directory=3380210757
    Mod4Directory=3784474738
    Mod5Directory=3789188689
    Mod6Directory=3606134711
    Mod7Directory=3768036424
    Mod8Directory=3818251045
    Mod9Directory=3819427362
    Mod10Directory=3843688859
    Mod11Directory=3835527459
    Mod12Directory=3826122523
    Mod13Directory=3826396311
    Mod14Directory=3833019654
    Mod15Directory=3807187341
    Mod16Directory=3806686336
    Mod17Directory=3774105087
    Mod18Directory=3790594162
    Mod19Directory=3813157776
    Mod20Directory=3437105712
    Mod21Directory=3733719765
    Mod22Directory=3760871384
    Mod23Directory=3606774881
    Mod24Directory=3629144864
    Mod25Directory=3775128499
    Mod26Directory=3607989779
    Mod27Directory=3430135740
    Mod28Directory=3394781441
    Mod29Directory=3395022688
    Mod30Directory=3373960386
    Mod31Directory=3461091581
    Mod32Directory=3508275114
    Mod33Directory=3438479626
    Mod34Directory=3820759806
    Mod35Directory=3432668460
    Mod36Directory=3567256221
    Mod37Directory=3628201887
    Mod38Directory=3695809489
    Mod39Directory=3575847216
    Mod40Directory=3444379330
    Mod41Directory=3789208859
    Mod42Directory=3642656500
    Mod43Directory=3461044389
    Mod44Directory=3384079999
    Mod45Directory=3505420313
    Mod46Directory=3406985435
    Mod47Directory=3430106996
    Mod48Directory=3485917612
    Mod49Directory=3417446309
    Mod50Directory=3599752717
    Mod51Directory=3488139470
    Mod52Directory=3390330875
    Mod53Directory=3456859157
    Mod54Directory=3802216383
    Mod55Directory=3432592449
    Mod56Directory=3594891803
    Mod57Directory=3774859959
    Mod58Directory=3774572038
    Mod59Directory=3486502935
    Mod60Directory=3417801942
    Mod61Directory=3597650470
    Mod62Directory=3399699218
    Mod63Directory=3468260539
    Mod64Directory=3820576916
    Mod65Directory=3766210676
    Mod66Directory=3819522350
    Mod67Directory=3843495110
    Mod68Directory=3843501029
    Mod69Directory=3630495619
    Mod70Directory=3731208477
    Mod71Directory=3678767059
    Mod72Directory=3807164392
    Mod73Directory=3812454152
    Mod74Directory=3378409795
    Mod75Directory=3590477166
    Mod76Directory=3737267013
    Mod77Directory=3433957933
    Mod78Directory=3602046770
    Mod79Directory=3414146266
    Mod80Directory=3459682829
    Mod81Directory=3425450153
    Mod82Directory=3804868806
    Mod83Directory=3403993583
    Mod84Directory=3652097318
    Mod85Directory=3480965706
    Mod86Directory=3821992229
    Mod87Directory=3741944366
    Mod88Directory=3524112296
    Mod89Directory=3744475027
    Mod90Directory=3600788156
    Mod91Directory=3801363152
    Mod92Directory=3746453639
    Mod93Directory=3806197116
    Mod94Directory=3781062859
    Mod95Directory=3595014060
    Mod96Directory=3808882954
    Mod97Directory=3813033771
    Mod98Directory=3587877691
    Mod99Directory=3448845252
    Mod100Directory=3636386513
    Mod101Directory=3553116604
    Mod102Directory=3434693420
    Mod103Directory=3758320372
    Mod104Directory=3418252667
    Mod105Directory=3755769170
    Mod106Directory=3736147136
    Mod107Directory=3567228449
    Mod108Directory=3503670861
    Mod109Directory=3717610332
    Mod110Directory=3506979898
    Mod111Directory=3769142422
    Mod112Directory=3591563716
    Mod113Directory=3801549552
    Mod114Directory=3670643788
    Mod115Directory=3481228992
    Mod116Directory=3526982088
    Mod117Directory=3776340577
    Mod118Directory=3740293822
    Mod119Directory=3722749887
    Mod120Directory=3559495372
    Mod121Directory=3458148344
    Mod122Directory=3465256032
    Mod123Directory=3410473695
    Mod124Directory=3416372890
    Mod125Directory=3799742828
    Mod126Directory=3659742367
    Mod127Directory=3513571010
    Mod128Directory=3716049886
    Mod129Directory=3806466625
    Mod130Directory=3810611344
    Mod131Directory=3551621846
    Mod132Directory=3681873198
    Mod133Directory=3412480633
    Mod134Directory=3729578404
    Mod135Directory=3729579342
    Mod136Directory=3796113927
    Mod137Directory=3652906664
    Mod138Directory=3392434750
    Mod139Directory=3496055699
    Mod140Directory=3524446392
    Mod141Directory=3564792549
    Mod142Directory=3673250557
    Mod143Directory=3461519690
    Mod144Directory=3455931957
    Mod145Directory=3551676319
    Mod146Directory=3497601759
    Mod147Directory=3686449681
    Mod148Directory=3493115616
    Mod149Directory=3673703427
    Mod150Directory=3672497668
    Mod151Directory=3549377308
    Mod152Directory=3451166840
    Mod153Directory=3503594612
    Mod154Directory=3434072450
    Mod155Directory=3683253079
    Mod156Directory=3558173926
    Mod157Directory=3502273861
    Mod158Directory=3509329205
    Mod159Directory=3780118683
    Mod160Directory=3411341227
    Mod161Directory=3715323261
    Mod162Directory=3468959181
    Mod163Directory=3478767194
    Mod164Directory=3373356293
    Mod165Directory=3782020901
    Mod166Directory=3796349767
    Mod167Directory=3601891050
    Mod168Directory=3408662804
    Mod169Directory=3470643173
    Mod170Directory=3571718093
    Mod171Directory=3603306548
    Mod172Directory=3603367264
    Mod173Directory=3631042692
    Mod174Directory=3629269283
    Mod175Directory=3592460366
    Mod176Directory=3732654992
    Mod177Directory=3758943352
    Mod178Directory=3555361900
    Mod179Directory=3591820675
    Mod180Directory=3520352434
    Mod181Directory=3812111085
    Mod182Directory=3672072359
    Mod183Directory=3413868677
    Mod184Directory=3812140001
    Mod185Directory=3455404959
    Mod186Directory=3491248180
    Mod187Directory=3628203171
    Mod188Directory=3628247436
    Mod189Directory=3776730617
    Mod190Directory=3752415457
    Mod191Directory=3711297532
    Mod192Directory=3605013271
    Mod193Directory=3836992660
    Mod194Directory=3836566168
    Mod195Directory=3840530663
    Mod196Directory=3841089493
    Mod197Directory=3841609974
    Mod198Directory=3842721832
    Mod199Directory=3796706214
    Mod200Directory=3855033344
    Mod201Directory=3855256787
    Mod202Directory=3856830765
    Mod203Directory=3851166726
    Mod204Directory=3854411880
    Mod205Directory=3850035178
    Mod206Directory=3584490776
    Mod207Directory=3814016483
    Mod208Directory=3833955155
    Mod209Directory=3840865933
    Mod210Directory=3849836588
    Mod211Directory=3858095188
    Mod212Directory=3858093696
    Mod213Directory=3851022357
    Mod214Directory=3839698527
    Mod215Directory=3817593145
    [/code]

## 04 Item description

    [h1]Modern Naval Operations[/h1]
    [b]1.2.5 | Windows | Sea Power 0.9.3, default version or stable public beta | Keel 0.9.0 | Dynamic Campaign Mod 1.0.6[/b]

    Modern Naval Operations (MNO), formerly the SEST Integration Pack, brings coalition command, campaign progression, logistics and service records together in Sea Power.

    Command a coalition in [b]Global Command Operations[/b], the persistent world campaign, or follow six authored Task Force campaigns with their own operations and progression.

    [h2]New in 1.2.5 (25 December)[/h2]
    [list]
    [*]GCO aircraft points by type: F-22A above F-35, F-35 above Block III Super Hornet. Ship points unchanged.
    [*]Combat costs (F11): every lost unit listed by type with its price.
    [*]AGM-158C LRASM: wider infrared seeker that switches on earlier.
    [*]GCO: no "pilots are worn out" memorandum for uncrewed squadrons.
    [/list]

    [h2]New in 1.2.4[/h2]
    [list]
    [*][b]MNO Generated Forces[/b]: 22 scenarios whose forces are drawn afresh at every start.
    [*]Sea ice in battles is one level sheet with plates, cracks and snow drift.
    [*]Hold fire and Weapons Tight opening orders now hold in every MNO campaign mission.
    [*]Southern Watch 7, Long Way Home, reworked around fuel and the tanker.
    [*]Mission editor: relief on the globe, place names by zoom.
    [*]GCO Career: a requested ship now sails to join you.
    [*]Required Items 228 to 214: the Swedish combined pack replaces six mods; nine others leave.
    [/list]
    Since 1.2.3: Northern Watch, GCO as the one dynamic campaign with the Arctic bases, each nation's own land forces, weather data sets, Group Manager filters and the compact F11 panel (stable Public Beta).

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
    [*]Set the load order in one go: follow the pinned discussion [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126549070/]Paste-in load order for MNO 1.2.4[/url]. By hand: [b]MNO Loader[/b] at the very top, Modern Naval Operations right below it, every other mod below them, Keel ticked.
    [*]Start the game and choose [b]Trust[/b] when Keel asks about MNO Loader.[/olist]
    [b]Updating from 1.2.3[/b]
    Subscribe to the Swedish Armed Forces - Combined pack (Subscribe to all on the collection does it), then load the new 215-entry order (profile "MNO 1.2.4") from the pinned discussion: it leaves the six separate Swedish mods and the four mods THE REDFOR MOD covers unticked. Keep MNO Loader 1.2. Running GCO and Task Force careers continue. Back up campaign saves before changing profiles.

    If Keel does not ask and its report (the card at the bottom left of the main menu, or Ctrl+Shift+K) starts with "Waiting for your OK: MNO Loader", press [b]Trust[/b] there and restart once.

    [h2]Optional DCM Land profile[/h2]
    Subscribe separately to [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552]Expanded Ground Forces[/url] and [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699]Construction Extension[/url]. Load the profile "MNO 1.2.4", then tick both at the bottom of the standard 215 entries (DCM-LAND-PROFILES.ini in the item still holds the 1.2.2 order and is not for 1.2.4). Restart and check Keel for both. Back up saves and start a fresh Theatre Commander career with new rules. Keep both enabled for that save.

    [b]From R12–R16?[/b] Switch off the old SEST Integration Pack (3812461539). A GCO world from 0.25 or earlier needs a new game.

    [h2]Fleets, aircraft and commanders[/h2]
    The fleets include modern units from other Workshop mods, among them the [b]MQ-28 Ghost Bat[/b], the [b]ADM-160-N MALD-N[/b] and the [b]MQ-25A Stingray[/b] (all Required Items). Loadouts that other ticked mods add to an aircraft add up instead of hiding each other, air-to-air refuelling uses corrected transfer rates on 168 aircraft, and AGM-114's [b][CT] UNREP[/b] takes over underway replenishment where it runs. More than 500 unit and weapon figures are corrected to published sources, each named in its SEST Stat Fixes file. The commander picker shows each navy's emblem and adds Pacific 2027's painted portraits when that optional mod is loaded (by TofuFallingFromSky, with thanks).

    The encyclopedia shows a real photograph for 1,210 units from the MNO Gallery's 796 credited photographs: 888 of their own type, the rest marked "Class photo". Open the installed MNO folder and double-click Open MNO Encyclopedia.cmd or Gallery/gallery.html for the offline Gallery, weapon ranges, sensors and campaign prices.

    [h2]Workshop authors and credits[/h2]
    MNO brings together content and systems from the original Workshop creators. CREDITS.txt and DISTRIBUTION-SCOPE.txt identify the material supplied with MNO, including the authors' files MNO edits, which stay under their authors' terms. MNO's own code is MIT; its original campaigns and art are CC BY-NC-ND 4.0, © SocRefleX27 / SEST-DEV. Source code: [url=https://github.com/SEST-HOBBY/Seapower-mods]GitHub[/url]. How the plugins are built: BUILD-FROM-SOURCE.md there.

    [h2]Support[/h2]
    When reporting an issue, give the game build, campaign or scenario, what happened and whether it repeats after a restart. If something does not load, add Keel-report.txt (the game's BepInEx folder) and Player.log.

## 05 Pinned topic: Known issues in 1.2.5

Topic 358762728126466003.

    [h1]Known issues in 1.2.5[/h1]
    For Sea Power 0.9.3 on Windows: the Default Public Version (261116) and the stable Public Beta (261216b). Updated as things are fixed.

    [b]Changed in 1.2.5 (25 December)[/b]
    [list]
    [*][b]GCO aircraft all cost the same:[/b] points now follow the type (F-22A 240, F-35 185, Block III Super Hornet and F-15EX 145, F/A-18E/F 125, F-16C 110). Ship points are unchanged.
    [*][b]LRASM salvo flies past a group that turned:[/b] the infrared-seeker AGM-158C rounds switch the seeker on 25 nm out and look 45 degrees wide. Estimates, not yet fired in a long-range test: reports welcome.
    [*][b]Combat costs (F11), no detail for losses:[/b] the full window lists every lost unit by type with number and price (by file name).
    [*][b]"The pilots are worn out" for drone squadrons:[/b] gone for uncrewed squadrons.
    [*]Load order unchanged: keep the profile "MNO 1.2.4".
    [/list]

    [b]Fixed in 1.2.4 and its two hotfixes (24 December)[/b]
    [list]
    [*][b]GCO would not load, "SH-60B Late" missing:[/b] Modern US Navy renamed its SH-60B on 24 December. Hotfix 1 follows the new name. Let Steam update MNO and Modern US Navy, then start the game again.
    [*][b]GCO Career, requested ship stays in harbour:[/b] hotfix 2 adds the sector map Dynamic Campaign Mod reads, so a sector commander gives the new ship her order to follow your task force. A ship already stuck in a running career should get her order when the save loads; that was not tried.
    [*][b]Hold fire and Weapons Tight:[/b] opposing forces set to hold fire or Weapons Tight at the start of an MNO campaign mission now keep that order until the mission changes it.
    [*][b]Cursor readouts:[/b] MNO's ice, storm and weather text shares one box and no longer sits under Topographic Map's depth box.
    [*][b]Mission editor:[/b] relief is drawn on the zoomed-out globe, and place names thin out by zoom instead of piling up.
    [*][b]Generated Forces:[/b] alternate-history and never-built hulls are drawn only where a scenario asks for them.
    [/list]

    [b]New in 1.2.4: what to know and what to report[/b]
    [list]
    [*][b]Load order:[/b] the standard order now has 215 entries. Load the profile "MNO 1.2.4" from the pinned discussion. The six separate Swedish mods duplicate the combined pack: leave them unticked.
    [*][b]Optional DCM Land:[/b] DCM-ADDONS.txt and DCM-LAND-PROFILES.ini in the item still describe the 1.2.2 order. For 1.2.4 load "MNO 1.2.4" and tick the two extensions at the bottom.
    [*][b]MNO Generated Forces:[/b] a new scenario group; forces differ at every start and after Restart Mission. Report a start with forces out of reach of each other, with the scenario name. Opened on both game versions, not played to an end.
    [*][b]Sea ice:[/b] in 3D the pack is one level sheet. On the tactical map the fill is missing where the pack is heaviest (north of about 80 N); the cursor text is right there. The ice is very bright in daylight. Four switches in plugins\sest_runtime.ini (SeaIceLevelSheet, SeaIceClipTexels, SeaIceClipErode, SeaIceCalm) are described in that file.
    [*][b]GCO Career with fleets and sectors:[/b] since hotfix 2 the command list shows fleets and sector commanders, and your orders come from your sector commander. Report anything odd in orders, battle offers or time advance speed since 24 December.
    [*][b]Southern Watch 7, Long Way Home:[/b] reworked around fuel and the tanker; played for its first 13 minutes only.
    [*][b]Northern Watch:[/b] report any mission that starts with forces out of reach of each other. Mission 1 was run for 30 game minutes; none was played to its end.
    [*][b]Southern Watch 5:[/b] left alone at high time compression it can end by itself within minutes with an objective failed. Being looked at.
    [/list]

    [b]Still open from earlier versions[/b]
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
    [*][b]Layers menu:[/b] map click-through under overlays is queued for cleanup.
    [*][b]F11 combat cost estimates:[/b] several unit valuations are still being checked against primary sources. F11 dollar totals are separate from GCO campaign credits.
    [*][b]GCO shipyards:[/b] some procurement yard rules (such as RoC Hai Kun orders) are handled by Dynamic Campaign Mod and are still being verified.
    [*][b]Authors' updates hidden by MNO's copies:[/b] MNO still ships whole copies of some files their authors change. 1.2.4 is rebuilt on their updates to 24 December; possibly still behind: the new F/A-18E and F/A-18F loads of U.S. Navy 2027 Capabilities, the Hypersonic Waverider 1.0.7 flight profile, and small figures on RGM-109J, RIM-174A, RIM-174C, RIM-66P and GBU-53.
    [/list]

    [b]Reporting an issue[/b]
    Include your Sea Power build (261116 or 261216b), the mission or mode and, before relaunching, the affected save along with:
    [code]%USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\Player.log
    BepInEx\Keel-report.txt[/code]

## 06 Pinned topic: READ FIRST | Install, update and report a problem (1.2.4)

    [h1]READ FIRST: install, update, report a problem (1.2.4)[/h1]

    [b]Install[/b]
    [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126549070/]Paste-in load order for MNO 1.2.4[/url]
    [list]
    [*]Press Subscribe to all on the [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790]Modern Naval Operations | Required Mods[/url] collection, or subscribe to this item and its Required Items. Let Steam finish downloading.
    [*]In the Mod Manager, put MNO Loader at the very top and Modern Naval Operations right below it, above every other mod, with Keel switched on. LOAD-ORDER.txt in this item's folder gives the tested order.
    [*]Start the game. Keel asks once whether to trust MNO Loader: choose Trust.
    [/list]
    MNO 1.2.4 targets Sea Power 0.9.3 on Windows, both the Default Public Version (261116) and the stable Public Beta (261216b), with R.A.T.S. Keel 0.9.0 or later and Dynamic Campaign Mod 1.0.6 or later.
    [list]
    [*]On Default (261116), MNO Loader adapts nothing and the authors' mods run as written.
    [*]On stable Beta (261216b), MNO Loader adapts the author mods MNO has reviewed and holds back the few known to break the build.
    [*]On a game build MNO has not reviewed, MNO Loader adapts nothing until it is updated, and some author mods may log errors until then.
    [*]The standard profile has 215 entries. For the two optional DCM extensions, tick both at the bottom of the list.
    [/list]

    [b]After an update[/b]
    Steam delivers MNO 1.2.4 automatically. Subscribe to the Swedish Armed Forces - Combined pack (Subscribe to all on the collection does it) and load the new 215-entry order (profile "MNO 1.2.4") from the pinned discussion: it leaves the six separate Swedish mods and the four mods THE REDFOR MOD covers unticked. Keep MNO Loader 1.2. Running GCO and Task Force careers continue. Back up campaign saves before changing profiles.

    [b]Optional DCM Land[/b]
    Subscribe separately to [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552]Expanded Ground Forces[/url] and [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699]Construction Extension[/url]. Load the profile "MNO 1.2.4", then tick both at the bottom (DCM-LAND-PROFILES.ini in the item still holds the 1.2.2 order and is not for 1.2.4). Restart and check Keel for both. Back up saves and start a fresh Theatre Commander career with new rules. Keep both enabled for that save.

    [b]Offline encyclopedia[/b]
    Open the installed MNO folder and run Open MNO Encyclopedia.cmd or open Gallery/gallery.html directly. No server or setup required.

    [b]Weather data sets[/b]
    Optional. The guide is docs/mno/WEATHER-DATA-SETS.md in the [url=https://github.com/SEST-HOBBY/Seapower-mods]GitHub repository[/url]; the files go in %USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\SEST\weather-grids.

    [b]Coming from R12–R16[/b]
    Switch off the old Modern Naval Operations item (3812461539). SETUP, the Companion Kit and the Anchor Chain preloader are no longer used: with the game closed, move SEST.BetaSafeBootstrap.dll and AnchorChain.Preloader.dll out of Sea Power\BepInEx\plugins if an earlier SETUP left them there. SEST-PROFILES.txt in the item folder covers the details. A GCO world from 0.25 or earlier needs a new game.

    [b]Reporting a problem[/b]
    Check [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126466003/]Known issues in 1.2.4[/url] first (including the intended differences between Default 261116 and Beta 261216b). Then post in Bug reports and include:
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

## 07 Collection description

    [h1]Modern Naval Operations | Required Mods[/h1]
    [b]MNO 1.2.4 | Standard setup | 215 items[/b]
    This collection brings together Modern Naval Operations (MNO), its companion MNO Loader and the 213 Workshop mods MNO requires. Use Subscribe to all to get the complete set in one step.

    The original creators supply the ships, submarines, aircraft, weapons, facilities and tools. MNO adds Global Command Operations, the persistent world campaign for Dynamic Campaign Mod, and six Task Force campaigns (Southern Watch, Southern Reach / Tasman Shield, Red Line, Sulu Line, Makran Line and Northern Watch) and the MNO Generated Forces scenarios.

    [b]After subscribing[/b]
    [list]
    [*]Let Steam finish downloading every item.
    [*]Set the load order: MNO Loader at the very top, Modern Naval Operations right below it, every other mod below them, Keel enabled. The pinned discussion [url=https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126549070/]Paste-in load order for MNO 1.2.4[/url] does it in one go.
    [*]Start the game. When Keel asks whether to trust MNO Loader, choose Trust (again after each MNO Loader update).
    [/list]
    MNO 1.2.4 runs on Sea Power 0.9.3 on Windows, in the Default Public Version (261116) or the stable Public Beta (261216b), with R.A.T.S. Keel 0.9.0 and Dynamic Campaign Mod 1.0.6. The stable Public Beta gets the most MNO features. The [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685]MNO page[/url] covers installation, saves and support in full.

    [b]Updating from 1.2.3?[/b] The Swedish Armed Forces - Combined pack replaces six separate Swedish mods; four mods covered by THE REDFOR MOD and five optional ones have left this collection. Load the new order and leave the old ones unticked.

    [b]Coming from R12–R16?[/b] Switch off the old SEST Integration Pack item (3812461539). MNO replaces it, and this collection no longer includes it.

    [b]Optional DCM Land profile[/b]
    Subscribe separately to [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552]Expanded Ground Forces[/url] and [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699]Construction Extension[/url]. Load the profile "MNO 1.2.4", then tick both at the bottom of the standard 215 entries. Restart and check Keel for both. Back up saves and start a fresh Theatre Commander career with new rules. Keep both enabled for that save.

    [b]Credits[/b]
    Every mod here belongs to its creator. Keep them subscribed, and credit them when you share screenshots or report an issue with their mod. Campaign operations, coalition alignments and deployments are fictional.

    Preview photograph: No 75 Squadron F-35A at RAAF Base Tindal, July 2023. U.S. Air Force photo by Senior Airman J. Michael Peña, public domain, via Wikimedia Commons.
    Banner photograph: USS Arleigh Burke (DDG 51) in the Mediterranean Sea. U.S. Navy photograph by Journalist 2nd Class Patrick Reilly, public domain; Navy photograph 030313-N-0115R-077, via Wikimedia Commons.

## 08 Reply in Bug reports

Post 9, to Spectre and brm, 07:55: https://steamcommunity.com/workshop/filedetails/discussion/3849057685/358762728126465917/

    Thanks both, those reports were a big help.

    SH-60B: Modern US Navy renamed the helicopter again, and Global Command Operations was still looking for the old name. A hotfix is now live. Please close the game, let Steam finish updating MNO and Modern US Navy, then start it again. GCO should load normally.

    brm: Northern Flank and Northern Sea Route have been retired from MNO. The Arctic is now covered by a standard campaign, Northern Watch. GCO carries on as the dynamic campaign.

    Spectre, on the requested ship: that isn't intended. GCO was missing some data, so nobody was giving the ship its order to sail. I have a fix and I'm testing it now. It will follow in a separate small update if it passes.

    If GCO still won't load after updating, please post the exact message you see.
