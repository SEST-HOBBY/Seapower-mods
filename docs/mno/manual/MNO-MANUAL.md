# Modern Naval Operations: player manual

**MNO for Windows**

Start with sections 2 and 3 for installation and build differences. Older dated playtest notes elsewhere in this manual refer to the builds they name.

[Mod list: what each required mod is for and what changed](../../MOD-LIST.md) · [Release records](../../releases)

Open the installed MNO folder from Mod Manager and double-click `Open MNO Encyclopedia.cmd` or `Gallery/gallery.html`. Keep the Gallery folder and its neighbouring ui folder together.

## Contents

1. What MNO includes
2. Installing and updating
3. Which game builds are supported
4. Campaigns
5. Features
   - 5.1 Battle preparation and the end of a battle
   - 5.2 The War Room (F11) and combat costs
   - 5.3 Weather, storms and local battle weather
   - 5.4 Sea ice
   - 5.5 Ice shelves and icebergs (off by default)
   - 5.6 Replenishment at sea and supply
   - 5.7 Cross-deck operations
   - 5.8 Coordinated Strike Tool refinements
   - 5.9 Ribbons and service awards
   - 5.10 Encyclopedia photos and the offline gallery
   - 5.11 Keys and UI changes
   - 5.12 Working with other code mods
   - 5.13 Smaller fixes that run in the background
   - 5.14 The mission editor
6. Troubleshooting and reporting a problem
7. Credits and licence

---

## 1. What MNO includes

### What MNO is

- **Modern Naval Operations** (3849057685) and its companion **MNO Loader** (3857664985) work together. The former SEST Integration Pack (3812461539) is retired.
- **A world campaign.** *Global Command Operations (GCO)* is a persistent world campaign. It runs on Bungalow's Dynamic Campaign Mod.
- **Six authored Task Force campaigns:** Southern Watch, Southern Reach / Tasman Shield, Red Line, Sulu Line, Makran Line and Northern Watch.
- **Integration fixes** for the [Workshop mods MNO needs](../../MOD-LIST.md), including aircraft loadouts, replenishment and compatibility with Dynamic Campaign Mod.
- **MNO features** including the War Room (F11), sea ice, local battle weather and debrief ribbons.

### What other mods supply

The collection provides the original creators' units and tools. Bungalow's Dynamic Campaign Mod is a separate Required Item. Keel starts its code. MNO Loader adapts reviewed versions in Keel's cache and leaves the Workshop originals intact.

- **MNO is not affiliated with Triassic Games or MicroProse.** It contains no game files.
- **The campaigns are fiction.** The story, each nation's conduct in it, the companies, officers, incidents and dates are made up. Real warships appear under their real names.

---

## 2. Installing and updating

### First installation

1. Open the [Required Mods collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790) and choose **Subscribe to all**. Wait for Steam to finish downloading.
2. Start Sea Power, open the **Mod Manager**, click **Keel**, then **Open Folder**. Close the game. In that folder run **KeelSetup.exe** and click **Install**.
3. Start the game. When Keel asks, choose **Trust** for MNO Loader, then exit and start again. If you missed the prompt, open **Ctrl+Shift+K** at the main menu and check for a pending MNO Loader request. Trust it and restart.
4. In **Mod Manager → Mod Profiles**, press **Load** next to **MNO recommended order**. Check that MNO Loader is first, Modern Naval Operations second and Keel enabled. Loading the profile disables unlisted mods. Tick any optional extras below the profile before choosing **Accept** and **Restart**.

MNO puts **MNO recommended order** in that list itself, and it is always the list of the MNO you have installed. If it is missing, Keel is not running (step 2). `LOAD-ORDER.txt` in the installed MNO folder also has the list to paste into `usersettings.ini`.

Leave the order as loaded. **Sort** and **Move dependencies** can place other mods above MNO and undo fixes. The red dependency markers beside MNO and Loader are expected.

### Optional Pacific 2027 commander portraits in GCO

Subscribe to the main [Pacific 2027 campaign (3820272150)](https://steamcommunity.com/sharedfiles/filedetails/?id=3820272150) if you want its commander portraits. Steam lists Pacific 2027 Extras (3855294021) among the author's full-campaign Required Items and may download it too. For an isolated **GCO portrait test only**, enable the main campaign at the bottom of the standard MNO profile and leave Extras disabled. The main campaign assembly must actually load; this combination is not gameplay-accepted. Follow the author's required items when playing the full Pacific 2027 campaign. See [portrait-only testing and full-campaign requirements](../PACIFIC-2027-PORTRAITS.md) for the exact distinction.

### Updating

Steam updates MNO by itself. When mods have joined ([the mod list](../../MOD-LIST.md) says which, and which ones left), press **Subscribe to all** on the collection again, then **Load** next to **MNO recommended order**. Press **Trust** when Keel asks about MNO Loader.

Do not load a profile an older MNO left behind, such as **MNO 1.2** or **MNO 1.2.11**: it switches off every mod that joined since. MNO marks such a profile as outdated and says how many mods it switches off. Press **Delete** next to it. MNO never changes or deletes a profile by itself.

From R12–R16, disable item 3812461539. Keep **R.A.T.S. Sensor Views (3833019654)** enabled in slot 14. The five discontinued Sensor View items are separate. See `SEST-PROFILES.txt` for legacy loader cleanup. A GCO world from DCM 0.25 or earlier needs a new game.

## 3. Which game builds are supported

Both supported Windows builds use Sea Power 0.9.3, Keel 0.9.0 or later, the current MNO Loader and Dynamic Campaign Mod 1.0.7.

| Feature | Default 261116 | Stable public beta 261216b |
|---|---|---|
| Moving weather in supported missions | Yes | Yes |
| Sensor weather | Weather at the camera | Weather along the line of sight |
| R.A.T.S. topography on planning maps | Off | Available |
| F11 campaign cost totals | Off | Available |
| Replenishment | [CT] UNREP and TRAM when active | [CT] UNREP when active |

Steam labels the beta 261216. Keel reports 261216b. Check the selected build in Steam's game properties before troubleshooting.

---

## 4. Campaigns

### 4.1 Global Command Operations (GCO): the world campaign

**What it is.** GCO is a persistent world campaign for Bungalow's Dynamic Campaign Mod. It was called *Global Maritime Operations 2028* before. The world begins on 1 October 2028 and covers the map from 79° South (the Antarctic coast) to 89° North, one degree short of the Pole. North of about 85° North the Arctic Ocean is heavy pack ice all year, and most of it is from 83° North: submarines pass under it at full speed, and surface ships there crawl. It is a fictional scenario: deployments and alliances are design choices.

**What it contains.**

| Item | Number |
|---|---|
| Bases | 279 |
| Force groups | 450 |
| Patrol routes | 70 |
| Recruitment (shipyard) entries | 2044 |
| Command stages | 8 |
| Fleets | 18: 10 Blue (US 2nd to 7th Fleets, Royal Navy, Indian Navy, JMSDF, Australian Fleet) and 8 Red (Northern, Baltic, Black Sea and Pacific Fleets, Iranian Navy, three PLA Navy theatre fleets); each side's fleets share out all 40 sea regions |
| Career starts | 71: 55 at sea (task force or submarine), 8 at naval bases and 8 at air bases, for 22 navies across every theatre |
| Theatres | 6: European Waters; Middle East and Indian Ocean; African and Cape Routes; Americas and Southern Ocean; Allied Southern Flank; Pacific and East Asia |

**The 2028 order of battle.** Beside the ships and squadrons the world began with, GCO fields what is in service in October 2028 and the collection now carries: USS Gerald R. Ford's carrier group in the Mediterranean and USS Makin Island's amphibious ready group off Okinawa; the JMSDF's carriers JS Kaga and JS Izumo with their escort flotillas, Mogami-class frigates and Taigei-class submarines; the RAN's Hobart-class destroyers, HMAS Canberra and a flotilla of Ghost Shark XL-AUVs; RAAF Super Hornets, Growlers, F-35As, Wedgetails, Poseidons and MQ-28A Ghost Bats, and an evaluation squadron of the mod's notional US Navy MQ-28N at Oceana. Red gains the PLA Navy's carrier Shandong (drawn by the Type 001 hull she copies, as the collection has no Type 002) with Type 055 and 054B escorts, an Eastern Theatre surface action group and amphibious group, J-35s and KJ-600s at Lingshui, H-6J and H-6N bombers, and the Russian Pacific Fleet's Yasen-M and Borei-A submarines. In England, the 48th Fighter Wing's two F-15E squadrons fly from Lakenheath and tankers from Mildenhall; Russia answers with MiG-31BMs at Monchegorsk, Tu-22M bombers at Shaykovka and a third Admiral Gorshkov-class frigate at Severomorsk. Red gains slightly more than Blue, narrowing Blue's head start. US Navy Super Hornets can fly a MALD-N decoy fit (ADM-160-N MALD-N, a required mod since 1.0): two decoys that, once launched, show enemy radar and ESM the aircraft you choose.

**The two sides.**

- **Blue: "United States and partners"** (35 nations, including Australia, Japan, the UK, France, Singapore and others; in Africa: Egypt, Morocco, Nigeria and Kenya).
- **Red: "China, Russia and their partners"** (China, Russia, Iran, North Korea, Vietnam, Indonesia, Pakistan, Algeria and South Africa).

**Africa and Antarctica.** Five African navies are in the world: Morocco, Nigeria and Kenya with the coalition, Algeria and South Africa with Red. The sides are a design choice, as all of GCO's are: the game has two sides and no neutrals, Algeria is armed almost wholly from Russia, and South Africa, which is non-aligned, exercises at sea with Russia and China. The collection has no ships or aircraft of these five nations, so each force uses the type the nation operates where another navy's copy exists (Algeria's Kilos, Morocco's FREMM, South Africa's Gripens and Type 209 boats, Nigeria's ex-US cutters and JF-17s) and the closest type where none does (an Anzac frigate for South Africa's Valour class). Around them are the real foreign bases: Ascension Island, the Canary Islands, Mayotte, Manda Bay, Agalega, Mogadishu and Berenice for the coalition, and Russia's detachments in Libya and the Sahel. Port Sudan as a Russian logistics point is an assumption: that agreement has not opened. Antarctica has the logistics airfields of nations already in the war (McMurdo, Rothera, Teniente Marsh, Troll, Novolazarevskaya, Zhongshan) and no forces: the Antarctic Treaty forbids military bases there, and on 1 October the sea ice is at its widest.

**New to it?** Pick **Tutorial** on GCO's first page. Fourteen short lessons at Souda Bay in Crete teach the clock, sailing, weather, searching, battles, costs, intelligence, air strikes, landings, supply, the land war, the Shipyard and how the war is won. Each lesson opens only the orders it needs, and the enemy waits until you have finished. After that the whole war is yours, as Theatre Commander on Easy. The tutorial has its own saved games, so your careers are not touched. It takes about an hour and a half and needs Dynamic Campaign Mod 1.0.7 or later (`WorldTutorial=0` under `[Runtime]` removes the row).

**Getting to a base.** Press **BASES** in the bottom bar of the campaign map. It lists the bases of your side, each with the ships and squadrons there: your own command first in a Career, then the ones nearest to the middle of the map. Type part of a name, a nation, or "port" or "airfield" to find one, and click its name to open it (Enter opens the first). The map goes to the base as well. On the map itself, click a base to choose it and click it again to open it. This works in every Dynamic Campaign Mod campaign (`BaseList=0` under `[Runtime]` removes it) and needs version 1.0.7 or later.

**How to start it.**

1. Open **Campaigns**.
2. Choose the entry marked **[Dynamic]**: *Global Command Operations (GCO)*.
3. On the first page, under the flags, pick **COMMAND: BLUE** or **RED**. The page redraws for that coalition (flags, fleets and bases). Dynamic Campaign Mod itself has no side choice; SEST adds this one for GCO and its regional campaigns only (`WorldSideChoice=0` under `[Runtime]` removes it).
   - **Choose nations**, just below, lets you fill out Red and Blue yourself: click a nation to make it Blue, Red or neutral, then **Use these sides**. A neutral nation stays out of the war, with only its name on the map, unless one side wins it over (see Campaign score). Bases a nation keeps on the soil of a new enemy are closed and their forces go home to its nearest base. **Continue** and **Load** on the first page have the saved games of every line-up, each with its sides, and line-ups with saves are offered again on this page. Needs Dynamic Campaign Mod 1.0.7 or later (`WorldNationSides=0` under `[Runtime]` removes it).
4. Choose **Theatre Commander** to command the whole coalition, or **Career** to start as one officer. A Career offers 71 starts across both sides: a task force, a submarine, a naval base or an air base, in every theatre each navy fights in (for example a US task force off Guam, a US submarine off Kamchatka, a Japanese air base at Naha, an Italian group in the Strait of Sicily, a Russian submarine off Norfolk, a Chinese group off Djibouti). The US has 12, China 10, Russia 9, and Japan, the UK, France, Australia, India, Iran, Italy, Germany, South Korea, Spain, the Netherlands, Norway, the Philippines, Thailand, Pakistan and Indonesia 1 to 5 each. The navy you pick sets your side.
   - The chart beside the starts shows the bases nearest the chosen start. Where two bases lie so close that their names would print over each other, SEST keeps the nearer base's name and leaves the other as a square without a name (`WorldStartChart=0` under `[Runtime]` shows Dynamic Campaign Mod's chart unchanged).
   - Officers' ranks, strengths and flaws on the Career pages, and many of the names and portraits, are Dynamic Campaign Mod's own; MNO adds to them (below). Dynamic Campaign Mod only offers them to campaigns inside its own folder, so SEST points it at its own files for GCO; nothing of them is copied into MNO (`WorldCommanderBook=0` under `[Runtime]` turns this off, and GCO then shows one generic navy with no portraits or traits). Dynamic Campaign Mod has no navy for 21 of GCO's nations (India, Spain, Thailand, Iran, Pakistan and others); MNO gives each its own name, ranks and officers' names. A Russian officer gets the Soviet Navy's instead (shown as the Russian Navy, below), as GCO's Russian fleets do, and serves under its flag in the organisation chart (`WorldRussianNavy=0` under `[Runtime]` gives new Russian officers the PLA Navy's again; a Career already started keeps its navy).
   - For GCO, MNO leaves out 18 of Dynamic Campaign Mod's portraits that don't show a 2028 senior officer (ball caps, flight suits, working dress, the 1970s Canadian green), so 14 of its 19 US faces stay. MNO adds painted portraits for all 43 nations in GCO, five men and two women in most, made with Google Gemini; the officers are invented. Dynamic Campaign Mod names men only, so MNO adds women's names too and keeps an officer's name and face together: on the Career page, picking a woman's portrait draws a woman's name, until you type your own. Officers in a saved game keep their names; their faces may change. Strengths and flaws get 2028 names (Long-range striker, Risk-averse, Air battle manager and more) with the same effects, enemy dossiers say they/their, and GCO's Russian fleets are the Russian Navy. All of this is in memory, for GCO and its regional campaigns only; `WorldCommanders=0` under `[Runtime]` shows Dynamic Campaign Mod's book as shipped.
5. Read the opening brief. SEST shows a short brief first, then every Dynamic Campaign Mod section in full.
6. Each battle the campaign generates opens on the briefing screen of the hand-built missions: a real photograph of one of your own ships or aircraft, with its creator and licence, above Dynamic Campaign Mod's order, and a chart of the area on the right with your groups, the reported enemy, a scale bar and a locator. Where MNO has no credited photograph for any unit in the battle, the card shows one from your navy, or the order alone. `WorldBattleBriefing=0` under `[Runtime]` turns this off; `WorldBattleBriefingChart=symbols` swaps the drawn chart for the game's own symbol map, and `=off` leaves the photo card only. If anything goes wrong the battle opens with Dynamic Campaign Mod's own briefing.

**Saves.**

- Use a **new game** to get the full revised layout.
- Dynamic Campaign Mod 1.0.2 can reopen a 1.0.x world save.
- Worlds from Dynamic Campaign Mod 0.25 and earlier need a new game.
- Your existing regional-expansion campaign keeps its identity. No conversion is run.
- **Old original World Sandbox saves:** the original world is kept outside the new-game menu. To show it again, close the game, open PowerShell in the MNO Workshop folder and paste:

  ```
  powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\select-legacy-world.ps1 -PackPath .
  ```

  To hide it again (game closed):

  ```
  powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\select-legacy-world.ps1 -PackPath . -Disable
  ```

  This helper only copies or removes that one campaign definition. It never edits your saves. Steam may restore the default layout when MNO updates.

**How you play it.**

- **Command and renown.** Battle results and completed Admiralty assignments earn renown. Eight command stages open more of the shipyard as your renown grows:

  | Stage | Title | Renown needed |
  |---|---|---|
  | 1 | Task Unit Commander | 0 |
  | 2 | Escort Group Commander | 300 |
  | 3 | Task Group Commander | 800 |
  | 4 | Flotilla Commander | 1,600 |
  | 5 | Force Commander | 2,800 |
  | 6 | Joint Force Commander | 4,500 |
  | 7 | Fleet Commander | 7,000 |
  | 8 | Theatre Commander | 10,500 |

- **Admiralty assignments.** Accept assignments in the Admiralty: escort, shadowing, area control and operations. They can reward renown and credits when their stated conditions are met. What is offered depends on the situation. Routine sailing and leaving a battle do not earn task rewards.
- **Shipyard.** Ship cards show each class's service years. Amphibious lift ships appear under both *Ships* and *Amphibious*. You can sort the list by column. Unlocks and limits are Dynamic Campaign Mod's own, and so are costs, with one change: a ship without weapons costs at least a quarter of her standard weapons (Dynamic Campaign Mod leaves most modern hulls at 1 point). A Career that starts with ships gets 4,375 points for them instead of 3,500, so it can buy as many modern ships. Ships you own, orders already placed and points in hand stay as they are. `WorldHullPrices=0` in `sest_runtime.ini` leaves this out.
- **Supply.** Fuel and ammunition are physical stocks. Depots produce them. Convoys move them. Airlift carries ammunition. Replenishment ships support forces at sea. Raise an exposed base's supply priority and escort its deliveries. A purchase gives you a hull; keeping it supplied is a separate job.
- **Extra airfields.** 40 additional airfields start at quarter stock. They add no income, production depots or extra aircraft.
- **Fly Out (Career).** A Career officer who commands a task force or an air base can move to another start zone after the campaign has begun. Press **Fly Out** under *Fleet* in the left bar of the campaign map and choose a zone: your own navy's zones come first, then the allied navies' zones. You take command of a group of ours already in that zone (the nearest within 600 nm that fits: a surface group for a task force zone, a submarine group for a submarine zone) or of the air base itself. Your present ships stay where they are with their own commander, and nothing sails or is bought. Your rank and promotion points stay with you. Dynamic Campaign Mod files its own "New orders" paper and a *Reassigned* line in the Service Record, and HQ offers the zone's opening order. You can fly out once every 3 campaign days, not while a promotion waits and not in fast forward. From task group command up, your post changes only by promotion. Under `[Runtime]`: `WorldRestation=0` removes the button, `WorldRestationDays` sets the wait (0 = none) and `WorldRestationOrders=0` leaves out the opening order.
- **Base access (Career).** A Career that begins at an air base, at a naval base or in a submarine has its own nation's bases open and its allies' bases closed. A host nation near you asks for help first: cover the lane near its airfield, watch the approaches to its port, guard its harbour, hunt a submarine. HQ's own opening order follows when that first job is over. Done, an air base or naval base commander gets the host's base under his command with what is based there (three at most; later ones only open to you), and a submarine may rearm, refuel and repair in the port. A day later the next host asks, when you have room for an order. Fail, and the base stays closed and a host asks again a day later. Where no ally is within reach (Severomorsk-3, Darwin), you earn your own nation's other bases instead. Two things are always allowed: a group with a damaged ship or under 30 % fuel may enter any port of your side, and aircraft short of fuel land where they can. From the command of a sector up, every base is open. The War Room (F11) lists what is open and who is asking. Naval base starts show as *Task force* on the start page: you begin with ships off the port and command the port too. Task force starts, the Theatre Commander and careers begun before this update are unchanged. `WorldBaseAccess=0` in `sest_runtime.ini` leaves every base open.
- **Battles.** Play engagements in Sea Power and return to the map with the results. See 5.1 for the paused start and the end-of-battle flow.
- **The War Room (F11).** See 5.2.
- **Sea ice and weather** on the campaign map. See 5.3 and 5.4.

**Who is ashore.** Garrisons, air defence sites and troops use each nation's own equipment (35 of the 44 nations have a list of their own): the type in service where a Workshop unit exists for it, otherwise the closest type, and a stand-in only where neither exists. A new career gets them; a running career keeps the forces it started with.

**Batteries for a base.** A base you command can buy missile batteries on its Defences page: Typhon, Dark Eagle, Patriot and IFPC for the United States and any partner without a list of its own; Patriot, KM-SAM and Chunmoo for South Korea; YJ-12, YJ-62, HQ-9 and HQ-16 for China; Bastion-P and S-400 for Russia. The anti-ship batteries have no radar of their own: a ship, an aircraft or a radar has to find the target.

**Geography note.** 37 airfield positions or headings were reviewed against public airport data. Geographic checks cannot certify the game's own coastlines. Small reclaimed-island airfields are explicit exceptions.

**Known limits since Build 261123** (from the R16 notes):

- Old or uncertain contacts are no longer drawn faded on the campaign map.
- The scene-editor timer is lost.
- Map drawings use the game's own map frame, so east-west ring and ruler figures shrink with latitude, as on the game's own campaign map.

**Status:** built and tested in automated checks. On 15 December 2026 the owner's PC (Build 261204b, Keel 0.9.0, Dynamic Campaign Mod 1.0.5) started a GCO career and reached the campaign globe: the opening brief, the warning order, sea ice on the globe, the Admiralty, the Service Record and F11 combat costs. Its first battle has not yet been played on that build. On the earlier R15 build (0.9.3 Build 261116 public beta, 22 November), the owner's PC started the world as Blue, drew the global weather layer with storms and sea ice, opened a polar battle and returned to the campaign with an autosave.

[owner to confirm: on R15 the game warned that 44 named ships used their class's default hull under the campaign name (for example Warramunga and Toowoomba). Is this fixed in R16?]

### 4.2 The Arctic in GCO

GCO is the one **[Dynamic]** campaign. Its world runs along the Russian Arctic from the Kola and the White Sea to the Bering Strait.

- **Bases.** For Russia: Severodvinsk (Sevmash), Rogachevo on Novaya Zemlya, Nagurskoye on Franz Josef Land, Sabetta (Yamal LNG), Dikson, Tiksi, Temp on Kotelny Island, Pevek, Anadyr and Provideniya Bay. For the coalition: Ramsund Naval Station in northern Norway, the Port of Nome, Nome Airport and Eielson Air Force Base. Runway headings are the charts'.
- **Supply runs along the route.** Severodvinsk, Sabetta, Dikson, Tiksi and Temp draw their supply by convoy from Severomorsk; Pevek and Anadyr from Provideniya Bay, the Pacific Fleet's forward depot; Rogachevo and Nagurskoye by airlift from Olenya. Nome and Eielson are the coalition's depots in Alaska.
- **Forces.** MiG-31BMs at Rogachevo, Nagurskoye, Temp and Anadyr, Tu-95MS bombers at Anadyr, Il-38N patrol aircraft at Tiksi, new submarines on trials at Severodvinsk, a Northern Fleet group in the Kara Sea and a Pacific Fleet detachment at Provideniya. For the coalition: Standing NATO Maritime Group 1 off the North Cape, an Astute-class submarine in the Barents Sea, a destroyer group in the Bering Strait, a Seawolf-class submarine in the Chukchi Sea, P-8A Poseidons at Nome, and F-22As and KC-135Rs at Eielson.
- **The freeze.** On 1 October 2028 the whole route is clear of ice. MNO's sea ice (see 5.4) closes the Vilkitsky Strait and the Laptev Sea around 20 October, the East Siberian Sea and Pevek by 1 November and the Kara Sea in November. The Kara Gate, the Barents Sea and the Bering Strait stay open into December. No ship in the game has an ice class yet, so a surface group in heavy pack moves at a crawl; submarines pass under.
- **Traffic.** Twelve shipping lanes along the route, from the Norwegian coast and the White Sea to Nome.

**Status:** built and checked here (Dynamic Campaign Mod's campaign checker accepts the world with these bases); not yet played on a PC. Every base, force and alignment is a scenario choice.

**GCO: Northern Flank 2028 and GCO: Northern Sea Route 2028 have been removed.** They were GCO cut down to the northern seas and to the Russian Arctic. A career saved in either of them no longer opens. What they held is in GCO, and the Arctic war is now told as a Task Force campaign, *Northern Watch* (see 4.3).

### 4.3 The six Task Force campaigns

All six use the game's own **Task Force Mode**, like the stock Pacific Strike campaign. You buy your force from a priced roster. The story releases more of it as you go. Losses, damage, ammunition and crew experience carry forward.

**Start one:** open **Campaigns** and choose *Southern Watch*, *Southern Reach - Tasman Shield*, *Red Line - The Other Watch*, *Sulu Line - The Island Road*, *Makran Line - The Fuel Road* or *Northern Watch - The Bear Gap*. Choose your commander's nation in the Service Record when the campaign starts (see 5.9).

**Difficulty.** Each campaign offers three levels:

| Level | Starting points | Point cap | Repair cost |
|---|---|---|---|
| Supported | 1,250 | 1,500 (Sulu Line 1,600) | 75 % |
| Standard | 1,000 | 1,500 (Sulu Line 1,600) | 100 % |
| Veteran | 850 | 1,250 (Sulu Line 1,350) | 125 % |

[owner to confirm: another worker is editing campaign files at the time of writing; check these numbers and the mission counts below against the final build.]

**Summary.**

| Campaign | Navy (your side) | Theatre | When | Missions |
|---|---|---|---|---|
| Southern Watch | Royal Australian Navy | Arafura, Timor and Banda seas, north of Australia | Oct-Nov 2028 | 24: 12 core, 10 optional operations, 2 contingencies. Plus 11 single missions in *Southern Watch - Dispatches* |
| Southern Reach / Tasman Shield | Royal Australian Navy | Tasmania to the Antarctic ice edge, then the Tasman Sea | Dec 2028-Mar 2029 | 26 in two chapters (12 + 14), 3 optional |
| Red Line | People's Liberation Army Navy | Northern crisis and southern waters | Nov 2028-Feb 2029 | 9: 6 core, 2 optional air operations, 1 pilot-recovery contingency |
| Sulu Line | Philippine Navy | Sulu Sea and West Philippine Sea | Oct-Nov 2028 | 10: 7 core, 3 optional side operations |
| Makran Line | Pakistan Navy | North Arabian Sea | Oct-Nov 2028 | 4 |
| Northern Watch | Royal Navy, with Norwegian, Danish and Dutch ships | Norwegian and Barents Seas, Svalbard to the North Cape | Oct-Nov 2028 | 6 |

**Southern Watch - The Northern Lifeline.** October 2028. A confrontation elsewhere in the Indo-Pacific has drawn most of America's ready combat power north. Forged orders and insurers refusing cover are closing the sea lanes above Australia. The Meridian Maritime Group offers escorts, inspections and access to its terminals, and some of its ships carry armed teams. When one escort fires on an Indonesian patrol in the Arafura Sea, HMAS Warramunga is the nearest warship. Over six weeks, the Australian-led task group protects people, fuel and supplies as the crisis spreads to the Biak enclave and Chinese carrier groups. Optional operations carry results into later missions. From the mission *Weapons Free*, every force allocation offers the whole roster and an allied fleet at its own navies' prices. The 11 *Dispatches* are single missions in the mission list: allied and opposing ships in the same weeks, a weapons range trial, a 2034 bomber escort and a 1988 exercise that went live.

**Southern Reach - Tasman Shield.** December 2028. Nine days after the northern ceasefire, the same network has come south under a new flag. A "fisheries and research protection" group is stopping Antarctic-bound ships off Tasmania, while a Russian submarine works the Macquarie Ridge. The Australian task group escorts the resupply season from Storm Bay to the ice edge at 60° South. In the second chapter, *Tasman Shield*, the escort follows the opposing group through Fiordland, Cook Strait, the Tasman, Bass Strait and the Bight, with New Zealand's Poseidons in support. Operations near Auckland and Adelaide decide which enemy detachments join the final fleet action. From *Tasman Crossing*, every force allocation offers the whole roster and the allied fleet.

**Red Line - The Other Watch.** You command the Chinese carrier group the Australians only hear on the radio. You win by restraint, deception, escort and evasion: classify the submarine trailing your carrier without firing on it, escort the Biak fuel run, fight for your reconnaissance aircraft, and stop a ceasefire spoiler while protecting the withdrawal. A submarine passage and a contested tender rendezvous vary the pace. Two optional air operations and a short pilot-recovery race sit between the six core missions. Coalition non-belligerents and civil traffic stay protected; declared hostile shooters can be engaged. From the first force allocation you can buy the whole roster, including the PLAN's Type 901 and Type 903A supply ships.

**Sulu Line - The Island Road.** October 2028. With most of America's ready combat power drawn north, the Philippine Navy holds the island supply road alone: Puerto Princesa to Balabac, the gun line off Jolo, the boats to Ayungin Shoal. A Philippine-led group, with a Royal Thai Navy detachment and later one Australian frigate, escorts convoys and fires for the Marines ashore. **There is no free rearm.** What a ship fires stays fired until a supply ship you bought comes alongside at sea (BRP Tarlac, the Thai oiler Chula or a chartered barge carrier), or until a convoy you escorted holds its service window. Supply ships are sold at three points only. Lose one and its cargo is gone. The three optional side operations are flown by other units, so your no-rearm magazines are untouched.

**Makran Line - The Fuel Road.** October 2028. Insurers are refusing cover on the tanker road from the Gulf to Karachi. A Pakistan Navy task group, Task Force 88, keeps the road open: the Karachi approaches, the Gwadar anchorage, a submarine trail off the Makran coast and the last convoy into Port Qasim. The opponent is the fictional Meridian network alone, in armed merchants and trawlers. Your force is the Tughril-class frigates, PNS Alamgir, their helicopters, and the Air Force's JF-17s and ZDK-03 from the second week. There is no Pakistani supply ship in the collection, so your ships rearm at Karachi between missions.

**Northern Watch - The Bear Gap.** October 2028. With the Northern Sea Route about to freeze, the Northern Fleet tests the gap between the North Cape and Bear Island. A Royal Navy led group, Task Group 331, hunts a submarine in the gap, covers a cable repair west of Svalbard, brings a convoy into Hammerfest, trails a new cruise-missile submarine with HMS Anson, and meets the Northern Fleet's surface group and then its battlecruiser off the North Cape. Built and checked here; not yet played on a PC.

**In every campaign:**

- **Deployment zones.** Before each mission you can position your force inside a blue Deployment Zone, in Formation or Dispersed.
- **Fair openings.** No armed enemy ship or submarine starts within 25 NM of you, and nothing on the enemy side can fire in the first 5 minutes.
- **Time limits.** Each mission has a planned time. Reaching it shows *Behind Schedule*. The mission is lost at one and a half times the plan. The briefing states both.
- **Same-nation discount.** Units of your commander's own navy cost 20 % less. Partner units cost their listed price. Each campaign's rules page says which is which.
- **Briefings** have a photo banner, a chart, and photos of your forces and the expected opposition.

**Newer equipment in the campaigns (26 Nov 2026).** Several modern units now appear in authored missions:

| Mission | Unit | Role |
|---|---|---|
| Southern Reach 07, Beneath the South | RAN Ghost Shark XL-AUV with an Echidna SRT-01 | Your autonomous submarine on the Akula's track |
| Southern Reach 07 | Orca (Marine Fauna Expansion) | A second biologic contact for your sonar |
| Red Line 03, The Other Picture | WZ-7 Soaring Dragon (Chinese UAV Collection) | Your unarmed high-altitude reconnaissance drone |
| Southern Watch 06 | Mi-26 Halo | A PLA heavy-lift helicopter at the enclave |
| Southern Watch 07, Long Way Home | B-21 Raider; S-500 battery | A returning US bomber on your tanker; a Russian battery at the enclave field, out of reach of the corridor |
| Sulu Line 07, Balabac Strait | JAS-39 Gripen pair (Philippine Air Force) | Air cover against the JH-7A raid |
| Makran Line 01, The Fuel Road | Indian Navy Visakhapatnam-class destroyer | A neutral observer; not a target |
| Tasman Shield 07, Southern Air Bridge (16 Dec 2026) | MQ-28A Ghost Bat pair (No. 28 Squadron livery) | Loyal wingmen on the Wedgetail's CAP; the MQ-28A is on sale in every Southern Reach window with a CAP row |

**On sale since 16 Dec 2026.** The allied fleet in Southern Watch and Southern Reach adds the JMSDF's Izumo-class carriers (as hulls, like the other decks), Kongo-class (BMD) and Akizuki-class destroyers. Red Line's roster adds the Type 054B frigate.

**Status.** Campaign data does not depend on the exact game build. Makran Line had not yet been run in game when the feature list was written. The rest have earlier PC play-tests on older game builds. Since Build 261123 all five are built and tested in automated checks, and on 15 December 2026 Southern Reach's start and first battle were played on the owner's PC (Build 261204b). The other four await PC confirmation on that build.

---

## 5. Features

Availability depends on the build and active mods. Check section 3 first.

### Changing options

Many features have switches in `plugins\sest_runtime.ini`, in the `[Runtime]` section, inside the MNO folder. `1` means on, `0` means off. Restart the game after a change.
Keep a copy of your changes, as a Steam update may replace this file.

### Feature status at a glance

| Feature | Default | Status |
|---|---|---|
| Paused battle preparation | On | Seen on the owner's PC on Build 261204b (15 December) |
| The War Room (F11: Situation, Forces, Orders, Costs, Campaign) | On | Opened on the owner's PC on Build 261204b (15 December: in a mission and on the GCO globe); a GCO battle's result in it awaits PC confirmation |
| Satellite picture in the campaign weather panel and on the mission editor's globe | On | Built and tested in automated checks, awaiting PC confirmation |
| Storms that cross a mission | On | Built and tested in automated checks, awaiting PC confirmation |
| Placed storms and the battle Weather layer | On | Built and tested in automated checks, awaiting PC confirmation |
| Local battle weather in every Dynamic Campaign Mod battle | On | Built and tested in automated checks, awaiting PC confirmation |
| Sea ice on the campaign map and in battles | On | Drawn on the GCO globe on the owner's PC on Build 261204b (15 December); in battles awaiting PC confirmation (R15 drew it in a polar battle, on another build) |
| Ice shelves | **Off** | Not yet tested on a PC |
| Icebergs | **Off** | Not yet tested on a PC |
| Coordinated Strike colours and cost estimates | On | Built and tested in automated checks, awaiting PC confirmation |
| Coordinated Strike pop-out button | On | Rebuilt for Pop-Out Windows 2.x; checked on the owner's PC on Build 261204b (15 December). `StrikePopOut=0` removes it |
| Contacts and Group Manager pop-out buttons | On | Checked on the owner's PC on Build 261204b (15-16 December). `ContactsPopOut=0` keeps Contacts on the main screen |
| Debrief runtime ribbons (Red Line) | On | Built and tested in automated checks, awaiting PC confirmation |
| GCO Fly Out (Career restationing) | On | Built and tested in automated checks against Dynamic Campaign Mod 1.0.5, awaiting PC confirmation. `WorldRestation=0` removes it |
| GCO base access (Career) | On | Built and tested in automated checks against Dynamic Campaign Mod 1.0.7, awaiting PC confirmation. `WorldBaseAccess=0` turns it off |
| GCO satellites | On | Built and tested in automated checks against Dynamic Campaign Mod 1.0.7, awaiting PC confirmation. `WorldSpace=0` turns them off |
| GCO calm pace and situation board | By choice, on GCO's first page or F11, Campaign | Built and tested in automated checks against Dynamic Campaign Mod 1.0.7, awaiting PC confirmation. `WorldCalm=0` removes the choice |
| GCO action zones | In calm campaigns; by choice in any other, on F11, Campaign, in its first three days | Built and tested in automated checks against Dynamic Campaign Mod 1.0.7, awaiting PC confirmation. `WorldZones=0` turns them off |
| GCO forward a day | Dynamic Campaign Mod's FAST-FORWARD menu, top right | Built and tested in automated checks against Dynamic Campaign Mod 1.0.7, awaiting PC confirmation. `WorldSkip=0` removes the two buttons. |
| GCO forward a week | The same menu: **Forward a week**, standing orders, **Start the week** | Built and tested in automated checks against Dynamic Campaign Mod 1.0.7, awaiting PC confirmation. `WorldWeek=0` removes it. |
| GCO battles with an aim and a size limit | In calm campaigns | Built and tested in automated checks against Dynamic Campaign Mod 1.0.7, awaiting PC confirmation. `WorldBattleShapes=0` turns them off |
| GCO start chart base names | On | Built and tested in automated checks (all 71 starts), awaiting PC confirmation. `WorldStartChart=0` turns it off |
| Replenishment at sea, cross-deck, photos | Always (data) | Data features; not tied to the code build. Some parts not yet confirmed in game |

### 5.1 Battle preparation and the end of a battle

**What it does.** When a campaign battle opens, the clock does not run while you get ready. SEST rewrites the *Aircraft and Unit Preparation* popup as four numbered steps with a **Start preparation** button. Your own units show on the map from the first paused moment.

**How to use it.**

1. Enter a campaign engagement. The game is paused.
2. Work through the preparation checklist. The clock stays stopped while it is open.
3. Press **Start preparation**. The game stays paused.
4. Review your ships and aircraft, then start the clock yourself.
5. To finish a world battle, use the end-battle option. Go through the debrief and you return to the campaign.

**Options.** `PreparationMap=0` turns off plotting your own units while paused.

### 5.2 The War Room (F11) and combat costs

**Campaign totals require the stable beta.** Mission costs and campaign totals are separate.

**What it does.** On the GCO campaign map, **F11** opens the *War Room*, a movable, resizable window with five pages:

| Page | What it shows |
|---|---|
| Situation | Opens first. What needs you now: a coming fight, an action zone to decide, the campaign's rules while they can be set. Then your Admiralty tasks with rewards, penalties and deadlines, your orders under way, who can see whom, what your commanders settled, and contact and supply reports |
| Forces | Your task forces and squadrons, each with its ships and aircraft one click deeper, the fronts of the land war, reinforcements, places you have taken and the armies' supplies |
| Orders | What you can order at your rank, one order at a time: send troops, your divisions, straits and canals, bridges, a satellite look, and with higher rank jamming, launches and missiles. An order you do not have yet is one line with a lock and the rank it takes |
| Costs | Estimated spending (in US dollars) by mission or across the campaign, from the manual engagements recorded in the loaded save |
| Campaign | Your command stage and the next renown milestone, the budget, the campaign score and the neutral countries' opinions, your service ribbons (see 5.9), the rules of this campaign and how you like to play |

**The rules of a campaign (GCO).** Eight settings change how hard the war is: how many action zones there are, how strong the enemy is there, what he may send, how it escalates and how often a new one comes, whether he has to find your ships, and how often he and your other commanders send troops. They are open for a campaign's first three days and then stay as they are; **Fix them now** ends that sooner. A campaign begun before this gets its three days when you first let its clock run. Pace, battle size, who fights the battles for a place and the roads on the map can be changed at any time (`WorldRulesFixed=0` under `[Runtime]` leaves everything open).

**Campaign score (GCO).** Blue and Red each have a running score: enemy shipping and warships destroyed and supplies delivered add to it; your own shipping lost and neutral ships you sink take from it. If you left countries neutral with **Choose nations**, each has an opinion from -100 to +100. Enemy supply ships are worth more afloat: once no enemy warship fit to help is within 20 nm, bring a warship within 2 nm of one and leave the battle, and she is taken over (60 points for a merchant instead of 20, and she joins your merchant fleet if it has gaps). One left crippled and stopped is abandoned (40 points). The enemy can do the same to yours. Battles resolved automatically have neither. Sinking neutral ships costs goodwill, above all with the countries nearby. Winning battles off a country's coast, or keeping warships within 60 nm of its bases while no enemy warship is there, wins it. From +40 it reports enemy ships off its coast and sends credits every day (no credits in a Career); the enemy gets the same from its own friends. The score is part of each saved game (`WorldScore=0` under `[Runtime]` removes it all). Tested in Dynamic Campaign Mod's own simulation, not yet played.

**Neutral countries that join the war (GCO).** In a war with your own sides, a neutral country whose opinion of a side stays at 75 or more for three days joins the war on that side, with all its bases, ships and aircraft. A message tells you three days ahead, for the enemy's side too, so you can still win its goodwill back: show warships off its coast with no enemy there, spare neutral ships, and win battles near it. At most two countries join at a time. The campaign map loads once when they do, and an autosave is made just before. A country with American bases on its soil joins only the American side. F11 lists who is about to join and who has. `WorldNeutralsJoinAt` in `sest_runtime.ini` makes it easier or harder; `WorldNeutralsJoin=0` keeps everyone out.

**Nuclear weapons (GCO).** Both sides start conventional, and all nuclear missiles are locked. A side's missiles are released when it is losing badly (war will down to 30 % of the start and below the enemy's) or when the other side has fired nuclear missiles at it. Yours are then ordered from the menu of a ballistic missile submarine at sea: **Nuclear strike on base**. A hit wrecks the base for about a month, with most aircraft on the ground and most ships in port. It costs you too: 300 points and most of the goodwill of every neutral country for using them first, 50 points for each missile, and the enemy answers in kind about three hours later. An enemy that is losing may fire first. You get an alert for every release, launch at you and impact; F11 shows whose weapons are released. Aircraft never carry nuclear weapons in GCO (`WorldNuclear=0` under `[Runtime]` removes these rules). In missions and the editor nuclear weapons can be used as the scenario allows; their blast now follows the yield of the real warhead and weakens with distance (`NuclearBlast=0` turns the weakening off). Tested in Dynamic Campaign Mod's own simulation, not yet played.

**War Room** in the left bar of the campaign map, above *Victory*, opens and closes the same window and is lit while it is open. (Until MNO 1.2.27 it was a small button, Combat Costs, under *Economy*.)

**Satellites (GCO).** F11, **Situation** says under **Who can see whom** what satellites do for both sides, and **Orders** has what your rank allows. Radar, camera and signals satellites find ships; communications bring you their reports and keep some missiles informed in flight; navigation keeps land-attack missiles accurate; warning satellites see nuclear missiles coming. A task force's commander gets what lies within 500 nm of his own forces, and may ask for one look a day at a place; the theatre's commander sees the world. Stop the enemy's in steps: jam them, strike his ground stations (in the strike menus beside the bases), and once you are down to 60 % of your war will and behind, or he did it first, shoot them down with a ship that carries SM-3 or a battery ashore. An enemy whose radar and signals satellites are mostly gone no longer knows where your ships are. **The enemy and our ships**, among the rules on **Campaign**, makes that so from the start. On the map, **Satellite passes** in the Intel layers shows the orbits round the globe: strong lines come over your forces within 90 minutes, dashes show where a group goes, the shape on the ground is what it sees now, and an amber ring means pictures are on their way to you. The bar at the lower left chooses what is shown, lists the next looks at the group you selected, and looks up to 12 hours ahead. `WorldSpace=0` turns all of it off, `SpaceView=0` only the orbits.

**A calmer war (GCO).** Press **Pace** on GCO's first page until it says *Calm*, then start a new game. The clock now stops for ships against ships, carriers, landings and large air battles. Your commanders settle the rest. They may lose aircraft without asking, but never knowingly a ship, and every fight they settle stands in the battle reports and in one summary a day. For six hours after a contact you were asked about, only the most important ones come to you. The enemy plans his large attacks further apart, HQ gives one order at a time, and the war begins around your own sea before it reaches the others. A Career that starts with a task force begins one rank up, with a task group of two or three forces; submarine, air base and naval base starts stay as they are.

F11, **Situation** shows up to three fights that may come next, from what your side knows. **I take it** makes one yours, **Leave it** leaves it to its commander. **Satellite look** has a satellite look again at the place where the enemy was last seen, out of the looks a day your rank allows; further down stands how well each side's satellites see the sea. In Calm, what satellites find is part of the daily summary. **Pace** and **Battles**, on **Campaign**, can be changed in a running campaign. *Compact* battles hold about 15 ships and aircraft a side and have an aim: bring the convoy through, win the surface action, break the raid, break the barrier. Those in contact always take part, however many they are.

**Ground missions (GCO).** F11, **Orders**, **Send troops to a place** sends troops from your bases to take a place: an airfield, a port, a refinery or a base of the enemy's, near by or across the world. Choose where they come **From**, **How** they go, where **To** and **How many**; the lists can be searched by name or country, a way that leads nowhere from that base is off and says why, and **More choices** has the kind of place and of troops. The page tells how long it takes, who holds the place, your chances, what it gives and whether supplies can get there. **Send them** gives the order. By road they need hours to days. Parachute troops and transports cross the sea, with light vehicles only, and lose aircraft where enemy fighters and air defences are near. At the place, the clock stops and you lead the attack; **Battles for a place are fought by**, on **Campaign**, changes who is asked. What you take becomes a base of yours with its own runway or quay, and lives on what reaches it: a place that is cut off grows weak and falls. Your rank decides how many troops you can send. In a Career you command those of your own base.

**Your divisions (GCO).** F11, **Orders**, **Your divisions** lists the divisions you have ordered and where each of them is. Pick one under **Division**, a port under **Send it to**, and **Send it there** turns it round, also when its ships are at sea. At a port of another front it fights in the land war. At any other port of ours, such as Souda Bay, it goes ashore as up to six battalions, ready for missions from that port and the airfield beside it, and they may all go as one force. What is lost of them is not made good.

**Roads and bridges (GCO).** The campaign map shows the world's roads, more of them the closer you look, your troops on the way, and bridges that are down. Click a place to plan an attack on it. **Bridges to strike** names the bridges the enemy's supplies and columns need, and **Make it a target** puts one in the strike menus of your ships and aircraft. A broken bridge never stops a column: it drives round, or waits for a ferry. But it costs hours every time until it is mended, in three to eleven days, and the enemy does the same to yours. **Straits and canals** shows who hears submarines there and whose transports may pass. **Campaign** sets how often the enemy and your other commanders send troops, and how many roads the map draws. Switches: `GroundWar`, `GroundPace`, `GroundVehicles`, `GroundMissions`, `GroundBattles`, `GroundGates`, `GroundMap`.

In a mission, F11 opens the mission's cost windows.

**Two kinds of money.** Campaign credits (what you spend in the shipyard) are separate from the estimated USD combat prices. The USD figures are gameplay replacement-cost estimates, not real contract prices. SEST gives a price to every weapon, ship, aircraft and land unit in the collection: 2,310 weapons, 1,024 vessels, 811 aircraft and 533 land units. See `COST-COMPATIBILITY.txt`.

**Rules.**

- The window only shows information. It does not pay rewards.
- Opening it, or routine travel, cannot earn renown.

**How to use it.** On the campaign map, press **F11**, or click **War Room** in the left bar. Press either again to close.

**Options.** `CampaignCombatCosts`, `CombatCostInventories` and `CumulativeCombatCosts` (all `1` by default) control the cost reports.

**The compact panel in a mission.** With Combat Cost Tracker 0.8.0 or 0.8.1 running, F11 in a mission opens MNO's costs as a compact panel at the right edge: the totals of both sides and, under each side's heading, its main amounts on one line each. **Details** opens the full MNO window with every category and item; **Compact** goes back. MNO remembers which of the two you used last and where you put each. On the campaign map and in GCO's War Room the full window opens as before. If the installed tracker is a version MNO has not reviewed, F11 shows the tracker's own panel and Shift+F11 opens MNO's window. Tracker 0.8.1 also prices land units; MNO's totals do not read those prices yet.

### 5.3 Weather, storms and local battle weather

#### World weather in GCO

**What it does.** Dynamic Campaign Mod's weather knows two theatres, the Western Pacific and the North Atlantic, and gives a campaign one of them. GCO spans the world, so without this feature it got the Pacific theatre everywhere: outside the Pacific every sea had the same flat weather (a light westerly, 60 % cloud) and only Pacific cyclones formed. GCO now has a world theatre: Dynamic Campaign Mod's own Pacific and Atlantic regions, plus 45 more seas with their own seasons, among them:

- the monsoons of the Arabian Sea, the Bay of Bengal and the Gulf of Aden (south-west winds of 20 knots and more in July, a dry north-east monsoon in January);
- the Persian Gulf's shamal, the Red Sea, the Gulf of Oman and the Strait of Hormuz;
- the Arctic Ocean, Kara, Laptev, Chukchi and Beaufort Seas, the Bering Sea and the Gulf of Alaska;
- the Southern Ocean, the Drake Passage, the Falklands, the Cape of Good Hope and the Antarctic coast;
- the eastern Pacific, the Caribbean, the Gulf of Mexico, the Labrador Sea and Hudson Bay.

Three cyclone seasons are added to Dynamic Campaign Mod's Western Pacific, Australian and Atlantic ones: North Indian Ocean cyclones (peaks in May and November), South-West Indian Ocean cyclones (November to April) and East Pacific hurricanes (June to October).

Everything after that is Dynamic Campaign Mod's own weather: its lows, gales, cyclones, battle weather, deck closures, speed limits in heavy seas and search penalties in fog and rain now follow each sea's season. Placed storms and local battle weather work on top as before. The values are climatological monthly normals set from public marine climate atlases (sources listed in `sest-climate.json`), not a forecast and not a record of a real year. An existing GCO save gets the new weather from its next load (the hour-to-hour weather is new, as with another seed).

**Where you see it.** The campaign map's weather layer and hover, the storm list, and each battle's weather.

**Options.** `WorldClimate=0` gives GCO Dynamic Campaign Mod's own Pacific theatre again. A campaign without a `sest-climate.json` file is never changed.

#### The Satellite picture

**What it does.** Dynamic Campaign Mod's weather panel on the campaign map gets a seventh picture, **Satellite**: cloud as from a satellite, rain coloured by its rate from light blue to yellow, snow in pale cyan, the night side and the sea ice, in one image. It shows the same hour of the same weather as the panel's other pictures, and the panel's timeline, storm cards, isobars and wind streaks work with it.

**How to use it.** Open the campaign map's weather panel. Satellite is the chosen picture the first time; after that your own choice counts. Point at a place to read its weather in words with the rain rate. The mission editor's globe shows the world's weather the same way, for an example day on the mission's date (stable Public Beta).

**Options.** `WorldWeatherMap=0` leaves the panel with Dynamic Campaign Mod's own pictures.

#### Placed storms

**What it does.** A campaign author can place named storms with tracks. They appear inside Dynamic Campaign Mod's own weather: the weather layer, the storm list (past track, forecast points, cone), map hover, battle weather and Dynamic Campaign Mod's route and deck rules all see the same storm. Your saves and Dynamic Campaign Mod's files are not changed. A campaign without placed storms is untouched.

**Where you see it.** GCO itself does not place any storms. It uses Dynamic Campaign Mod's own weather systems. Cyclone DARYA belongs to a separate Hormuz test campaign. [owner to confirm: is the Hormuz test campaign distributed to players? It is not in the MNO folder.]

**Options.** `WorldStorms=0` keeps Dynamic Campaign Mod's weather exactly as it is.

#### The Weather layer on the battle map

**What it does.** In a Dynamic Campaign Mod battle, the tactical map's **Layers** menu gets a **Weather** entry. It draws every storm in the campaign's weather at the battle time: placed storms, and Dynamic Campaign Mod's own tropical cyclones and gales. For each storm you see:

- a centre marker with its name and wind;
- the gale-force ring and the core ring;
- the track ahead to +1, +3, +6 and +12 hours.

Hover inside a storm for a readout. The layer moves with the battle clock.

**How to use it.** In a campaign battle, open the tactical map, open **Layers** and tick **Weather**.

**Options.** `WorldStormsMapLayer=0` removes the menu entry.

#### Storms that cross a mission

**What it does.** In a mission with moving weather (not in Dynamic Campaign Mod battles, whose storms are the campaign's own), a storm that fits the place and the date can cross the map: a typhoon off Luzon in September, a deep low in the Norwegian Sea in January. It starts out of reach, then brings its cloud, wind, sea and rain, and moves on. The tactical map shows its gale ring, rain, core and track with its places in 3, 6 and 12 hours, and the forecast in the Intel screen says when it arrives. Missions with timed or clear weather of their own get none, and neither do saves made before this version.

**Options.** `MissionStorms=0` adds no storms. A storm its author placed in the mission editor (`WX typhoon, 95 kn, moving 320 at 14 kn`) still crosses the map.

#### Local battle weather

**What it does.** In every Dynamic Campaign Mod battle (GCO included), the weather you see follows where you look. It changes as the campaign's weather systems move over the battle's time. It covers sea state, wind direction, rain, thunder, snow and fog. Changes are gradual: sea state changes at most once every 25 seconds, and only after the view has stayed in the new weather for 5 seconds.

- **Aircraft views:** above 1,500 m, the sea state below the aircraft is held, so it does not change as you fly.
- **The mission's own weather is the baseline.** Saves store it, and it comes back when the battle ends.
- **A mission trigger's *Set Weather* becomes the new baseline.**
- It only runs in a battle whose weather Dynamic Campaign Mod wrote. Other battles keep their own weather.

**How to use it.** Nothing to do. Attach the camera to a ship near bad weather and watch the sea state and rain over a few minutes of game time.

**Options.**

| Key | Default | Effect |
|---|---|---|
| `LocalWeatherView` | 1 | 0 turns local battle weather off |
| `LocalWeatherAllBattles` | 1 | 0 limits it to campaigns with placed storms |
| `LocalWeatherAircraft` | 1 | 0 drops the aircraft height rule |
| `LocalWeatherAirSeaMaxM` | 1500 | The height in metres above which an aircraft view holds the sea state |
| `LocalWeatherClouds` | 0 | 1 lets clouds follow too, one step every 120 seconds |
| `LocalWeatherFollow` | view | `centre` samples the battle centre instead of your view |

**In the Task Force campaigns** (data, all builds): ships make less speed in heavy seas, and objectives are placed so they can still be reached in time.

#### Weather data sets

A weather data set is a file that holds the weather over an area on a grid of points, step by step in time: sea state, wind, rain, visibility, cloud, thunderstorms. When a file covers a mission's map centre, the mission plays it. The weather you see is the weather where you look, it changes as the data's hours pass, and two groups a hundred miles apart can sit in different weather. The Intel screen's forecast reads the data's own hours ahead and names the source. The map's Mission weather layer marks the data's rain, storm and fog areas and shows by itself in these missions. On the stable Public Beta sensors read the data along each line of sight.

Files go in `%USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\SEST\weather-grids`. `tools/fetch_weather_grid.py` in the repository writes them from a forecast, from past weather or from your own table; the game itself never goes online. A data set plays in missions that set no timed weather of their own, and not inside GCO battles. `WeatherGrids=0` in `plugins\sest_runtime.ini` turns it off. The full guide is [WEATHER-DATA-SETS.md](../WEATHER-DATA-SETS.md).

#### Weather by place in GCO battles (stable Public Beta)

In a GCO battle the weather comes from Dynamic Campaign Mod. Until now every sensor check read the weather under the camera. Each check now reads Dynamic Campaign Mod's weather at the place where it happens, so a squall between two ships hides them from each other wherever you are looking. `BattleZoneSensors=0` in `plugins\sest_runtime.ini` turns it off.

### 5.4 Sea ice

Sea ice comes from a seasonal climatology based on NSIDC monthly ice-extent data (2016-2025). It is a model for game rules, not an ice chart. The Sea of Okhotsk, the Bering Sea and the Chukchi Sea have their own regional seasons. The ice edge follows NSIDC's measured monthly edge for 2016-2025 from the Greenland Sea east to the Beaufort Sea, and all round Antarctica (for example about 55° South south of Africa in September, and open water off Dronning Maud Land in February while the western Weddell Sea keeps its pack).

#### On the campaign map

**What it does.**

- Ice is drawn on the campaign globe, on every weather layer, and alone when the weather layer is off.
- The forecast slider shows the forecast day's ice.
- Hovering shows a reading such as "Ice 72 % (heavy pack)".
- Surface groups are slowed by the ice at their position.
- Dynamic Campaign Mod's own "hide weather" performance setting hides the ice too.

**Options.** `CampaignIce=0` turns it all off. `CampaignIceMap=0` or `CampaignIceMovement=0` leave out one part.

#### In battles

**What it does.**

- **One ice edge, 10 %.** Below 10 % there is no ice for any rule or picture. At or above it, ice is drawn and acts, so whatever slows a ship is on screen.
- **Floes.** In patchy ice (below about 60 %) you see separate floes, not one large sheet.
- **Contact.** Ships slow, and make ice effects, only where the hull meets drawn ice. Sailing between floes is full speed. Sailing into a floe slows the ship and makes a grinding sound.
- **Channels.** A ship pushes small floes aside as it goes.
- **Speed bands** (every ship currently counts as having no ice strengthening):

  | Ice concentration | Effect on a ship in the ice |
  |---|---|
  | Below 10 % | None |
  | 10-30 % | Up to 70 % of top speed |
  | 30-60 % | Up to 40 % of top speed |
  | 60 % and over (heavy pack) | Blocked. The ship can still go astern at 40 %, go ahead at 40 % towards lighter ice, and keeps steerage way (10 %) into heavier ice, so it is never trapped |

- **Submarines.** Under heavy pack (60 % and over), a submarine may not come shallower than 30 m, raise a mast or snorkel, or blow to the surface, unless it is in open water between floes.
- **Sonar.** Ice adds to ocean noise, so sonars and torpedo seekers hear the seasonal ice.
- **Effects.** Broken ice pieces at the bow and a breaking sound for the nearest ships. Sounds are muted above 2× time compression.
- **Polar frame.** Polar battles use a polar frame from 85° latitude.
- **Mission clock.** The ice appears once the mission has loaded and has its date.

**The Sea ice map layer.** On the tactical map, open **Layers** and tick **Sea ice**. It shows a pale fill, the ice edge as a cyan line and the heavy pack (60 %) as a navy line, under your unit symbols. Hover for a reading and what the ice does to ships and submarines. It also shows on Topographic Map's looks.

**How to use it.** Nothing to set. Play a battle in polar water in the right season.

**Options.**

| Key | Default | Effect |
|---|---|---|
| `SeaIce` | 1 | 0 keeps battles as before |
| `SeaIceEdgePercent` | 10 | Moves the ice edge for every ice rule and picture (15 is the NSIDC extent line) |
| `SeaIceShips`, `SeaIceSubmarines`, `SeaIceNoise`, `SeaIceSheet` | 1 | 0 leaves out that part |
| `SeaIceMapLayer` | 1 | 0 removes the *Sea ice* map layer |
| `SeaIceSound` | 1 | 0 turns the breaking sound off |

**Status.** Built and tested in automated checks, awaiting PC confirmation. On the earlier R15 build, the owner's PC drew ice on the campaign map and a tactical ice sheet in a Barents battle (22 November).

### 5.5 Ice shelves and icebergs (off by default)

These two features are **off by default** and **not yet tested on a PC**.

**What they do.**

- **Ice shelves** (`IceShelves=1`): Antarctic ice-shelf fronts are drawn as ice cliffs. Ships and submarines are kept out, with a stand-off. The shelf outlines are a fixed past position (about 2003-2012); later calvings are not shown.
- **Icebergs** (`Icebergs=1`): icebergs from a climatology, drifting, and melting if you set a sea temperature. The same seed gives the same bergs. Giant bergs are never generated. Densities are estimates.

**How to turn them on.** Quit the game. In `plugins\sest_runtime.ini`, under `[Runtime]`, add `IceShelves=1` and/or `Icebergs=1`. Start the game.

**Options** (out-of-range values fall back to the default):

| Key | Default | Effect |
|---|---|---|
| `IceShelfViewKm` | 30 | Draw cliffs within this distance of the camera (5-80) |
| `IceShelfStandoffNm` | 2 | Submarine stand-off from a front (0.5-10) |
| `IceShelfSurfaceLimitNm` | 0.1 | How far off a front surface ships stop (0.05-2) |
| `IcebergRadiusNm` | 25 | Bergs exist within this distance of the camera (5-60) |
| `IcebergViewKm` | 30 | Bergs are drawn within this distance (2-60) |
| `IcebergMaxDrawn` | 400 | Most berg objects at once (20-3000) |
| `IcebergSeed` | 0 | Generator seed |
| `IcebergSstC` | unset | Sea temperature for melt, °C (-2 to 15). Unset: no melt |
| `IceFeaturesDiagnostics` | 0 | 1 writes log lines |

### 5.6 Replenishment at sea and supply

This is a **data feature**. It works on any build.

**What it does.** Before MNO, most modern warships could not reload anti-ship missiles, torpedoes or VLS strike rounds at sea. MNO gives about 2,200 launchers a way to be refilled from a supply ship alongside. It also gives supply systems to upstream auxiliaries, adds eight modern replenishment ships, and makes HMAS Supply and Stalwart work. There are 26 supply-capable hulls from MNO, plus RE-power's own 8.

**How to use it.** Three things must be true at once:

1. **Get close.** Between 0.3 and 1.0 nautical miles, depending on the ship.
2. **Slow down.** Both ships. Most auxiliaries stop supplying above 13 knots, and the receiving ship above 16. The Don tender needs 5 knots.
3. **Wait.** Rounds come across one at a time. Heavy rounds take minutes. A full 8-cell Tomahawk module off a Supply-class takes about four and a half minutes.

Most auxiliaries serve two ships at once. The Akademik Pashin serves one.

**Pick the right supply ship.** Each has a size ceiling: the heaviest single round it can pass.

| Tier | Ships | What they pass |
|---|---|---|
| No ceiling | Supply-class T-AOE, Sacramento AOE, Lewis and Clark T-AKE, Kilauea AE, Algol T-AKR | Anything |
| Middle | Type 901, Boris Chilikin, Mashuu, Tide, Type 903A, Don tender, HMAS Supply | Tomahawk and Mk 48, but not the heaviest rounds |
| Fuel first | Henry J. Kaiser T-AO, Teide, T2, Kazbek, Sealift Pacific, Delvar, Akademik Pashin | Guns, CIWS, ESSM, RAM, SM-2MR, Harpoon, ship torpedoes. No strike rounds |

**Limits.**

- A supply ship's stock runs down and is **not refilled at sea**.
- Submarines can be resupplied too.
- Some rounds still cannot be reloaded: sealed deck tubes on Cold War hulls, some Italian and French hulls, and SS-N-19 Granit by design.
- Aircraft rearm from their deck or airbase as normal. This feature does not touch them.

**With [CT] UNREP.** From 1.2, AGM-114's [CT] UNREP (Workshop 3817593145) and its Controls & Settings library (3839698527) are Required Items. [CT] UNREP takes over the stock supply ships it fits out (Sacramento, Kilauea, T2, Boris Chilikin, Kazbek, Delvar): while [CT] UNREP is ticked, those six load with [CT] UNREP's supply settings only, and MNO's automatic transfer is left off them. This only happens while [CT] UNREP is actually running: version 0.2.20 runs on game 0.9.3-261116, not on the 261216 beta, and there MNO keeps its own supply on those ships. MNO's eight modern supply ships, which [CT] UNREP does not fit out itself, carry MNO's own [CT] UNREP fittings (fuel, water, food and ammunition pools from each class's published capacities), so with [CT] UNREP running they supply through it too; they carry no cargo hold for carrier aircraft weapons, so carrier air groups rearm from Sacramento and Kilauea. The reloadable launchers stay as above. `UnrepHandoff=0` in `plugins/sest_runtime.ini` keeps MNO's supply on those ships even while [CT] UNREP runs.

**In GCO,** supply is also strategic: see 4.1. **In Sulu Line,** there is no free rearm: see 4.4.

**Status.** Transfers from HMAS Supply and Stalwart, and Sulu Line's no-rearm rule, were listed as not yet confirmed in game.

**Which ships can rearm at sea.** A launcher that carries ammunition, has no magazine and no reload setting of its own can be reloaded alongside a supply ship. MNO works this out by rule from each ship's own file and adds the setting with a small patch (506 patches). It no longer replaces 187 hull files of other mods, so their authors' updates reach you unchanged, and 174 more ships can reload at sea. 139 copies stay, because the game reads hull measurements from them that the author's file does not carry. The game's own ships are left to the game and to [CT] TRAM, which gives many of them the same setting. This applies where MNO's replenishment runs, on the stable Public Beta; on the Default Public Version [CT] UNREP handles replenishment.

### 5.7 Cross-deck operations

This is a **data feature** (the *SEST Cross-Deck* pack). It works on any build.

**What it does.** A flight deck that already flies one member of an aircraft family now also takes the allied members of that family. For example, a deck that flies one Seahawk takes the other navies' Seahawks too. Families include Seahawk, NH90, Lynx/Wildcat, Merlin, Sea King, AB 212, Panther, Seasprite, Wasp, Alouette, Harrier and AV-8B/F-35B. Each ship's own list is kept. A deck that already accepts every helicopter is left alone. Only aircraft in the collection are added.

Some decks also take the exact aircraft one campaign flies from them, for example the Philippine H-76 on Sulu Line's frigates, and the Pakistani Z-9CE on the Tughril and Alamgir in Makran Line.

**How to use it.** Nothing to set. Land an allied helicopter on an allied deck. `CROSS-DECK.txt` in the MNO folder lists every deck changed (147 entries) and the aircraft it gained.

**Status.** Listed as not yet confirmed in game.

### 5.8 Coordinated Strike Tool refinements

**Not required since 1.2.14:** MNO has its own strike planner (Ctrl+F8). This section is for players who keep Coordinated Strike Tool.

**What it does.** Coordinated Strike Tool's **F8** planner keeps its author's own controls and launch logic. SEST only changes how it looks and adds information:

- shared SEST colours and easier-to-read sections;
- planned and remaining weapon-cost estimates.

Selection, timing, readiness, salvo commands and launch logic stay the author's.

**How to use it.** In a mission, press **F8** to open the planner as usual.

**Pop out.** With Pop-Out Windows (2.0.1 or 2.1.0), a *Pop out* / *Return* button at the right of the panel's title strip floats the planner in a desktop window of its own, which you can put on any monitor; Pop-Out's own title-bar menu can also return it. The plan and every control stay the author's: SEST draws the panel into that window and passes it your clicks, wheel and typing. **F8** still hides and shows it; it comes back out when shown again. In `sest_runtime.ini` under `[Runtime]`, `StrikePopOut=0` removes the button and `StrikePopOutFlip=1` turns the picture over if your graphics setup shows it upside down. If anything in the pop-out fails, SEST returns the panel to the main screen and withdraws the button for that session.

### 5.9 Ribbons and service awards

#### World service awards (GCO; SEST code, reviewed builds)

**What it does.** 25 fictional world awards recognise:

- **manual battles:** 3, 10, 20 and 50 battles;
- **watch awards:** battles on 5 and 15 different campaign days;
- **theatre service and veteran:** 2 and 5 positioned battles in each of the six theatres;
- **expeditionary and global command:** service in 3 theatres and in all 6;
- **Admiralty duties:** 5 completed accepted tasks; 3 different task types; and specialist ribbons (Convoy Protection, Maritime Surveillance, Route Security) for 3 of each kind.

**Rules.**

- Auto-resolved battles do not count for battle awards.
- Failed, cancelled, declined, lapsed and unaccepted tasks do not count.
- A completion replayed after reloading a save counts once.
- A multi-phase operation counts once, when its final phase completes.
- Ribbons add no renown, credits or supplies.

**How to use it.** Press **F11** on the campaign map and open **Campaign**, **Service ribbons**.

Ribbons are kept per playthrough: every save of one campaign start shares the same record, and starting a new campaign begins a new one.

#### Task Force campaign awards (data, all builds)

**Choosing your commander's nation.** Choose it in the Service Record when a campaign starts. A commander already in a save keeps their nation and name.

| Campaign | Default nation | Other choices |
|---|---|---|
| Southern Watch, Southern Reach | Australia | US, UK, Japan, New Zealand, France, Canada, South Korea, Spain, Italy, Germany, the Netherlands, Norway, Denmark |
| Sulu Line | Philippines | Thailand, Australia |
| Red Line | China only | none |
| Makran Line | Pakistan only | none |

Each nation has its navy's name, ranks and an emblem. The same-nation discount follows your commander's nation.

**Ribbons.**

- Five fictional completion ribbons, one per campaign.
- Ten fictional operation ribbons, each for a named mission's required result.
- Representations of real awards for some nations in Southern Watch, Southern Reach and Sulu Line. Each citation ends: "Game award for a fictional operation; not a real honour."
- Red Line and Makran Line have fictional ribbons only.

`RIBBONS.txt` in the MNO folder lists every award and the mission that earns it.

#### Debrief runtime ribbons (Red Line; SEST code, reviewed builds)

Two extra fictional Red Line ribbons are granted at the debrief by SEST's code:

- **RL05 Silent Passage:** complete *Under the Convergence*'s Passage objective with **no weapon launched and no gun round fired** by your task force. A failed launch counts as a launch. Noisemakers, chaff, decoys, sonobuoys and CIWS rounds do not.
- **RLC1 Personnel Recovery:** complete *Pilot in the Water*'s Pilot objective and recover at least one survivor.

A ribbon you already hold is not granted again. `MissionAwards=0` turns these off. The game's developer ribbon menu does not offer them; that is expected.

**Status.** Built and tested in automated checks, awaiting PC confirmation. Makran Line's Pakistan Navy rank abbreviations have not been verified against official sources.

### 5.10 Encyclopedia photos and the offline gallery

1. Select Modern Naval Operations in Mod Manager and choose **Open Folder**.
2. Double-click **Open MNO Encyclopedia.cmd** or open **Gallery/gallery.html** in your browser. The complete installation works offline. Leave the neighbouring image folders in place.
3. Browse aircraft, ships, land units, sensors and weapons. The release includes 747 photographs and 1,141 portrait paths. A class photo can stand in for an exact unit. The Gallery credits list sources and licences.

**From inside the game, before a battle.** The Encyclopedia entry in the left bar of a dynamic campaign (Global Command Operations and every other Dynamic Campaign Mod campaign) opens the Gallery in your browser. Shift+click on it opens the game's own encyclopedia. The main menu, Scenarios, Campaigns, Instant Action, the mission briefing, the mission editor and the Task Force campaigns have an **MNO Gallery** button, and Ctrl+F1 opens it on all of these screens and on the campaign start pages. With two or more screens the browser window goes to the screen the game is not on. In exclusive full screen the game minimises when the browser opens; choose a borderless window in the game's options to keep both in view. In `plugins\sest_runtime.ini`, `GalleryLink=0` turns all of this off, `GalleryKey` changes the key and `GalleryScreen=0` leaves the window where the browser opens it.

This part is built and checked outside the game, awaiting PC confirmation.

The Live .ini indicator means specifications were compiled from the release data. Changing a local mod will not update those values. Task Force and GCO prices use their respective campaign rules.

### 5.11 Keys and UI changes

| Key | What it does | Comes from |
|---|---|---|
| **F11** | The War Room on the GCO map; cost windows in a mission | SEST (reviewed builds) |
| **Ctrl+F6** | MNO's contacts window | MNO; waits while Contact Log runs |
| **Ctrl+F8** | MNO's strike planner | MNO; waits while Coordinated Strike Tool runs |
| **F8** | Coordinated Strike planner | Coordinated Strike Tool (not required since 1.2.14) |
| **F6** | Topographic Map | Sea Power Topographic Map (a Required Item) |
| **Ctrl+F9** | Quick Load, where SEST's UI companion is active and your Quick Load key was plain F9 | SEST moves the game's own key |
| **Ctrl+F1** | Opens the MNO Gallery in your browser from the menus and the campaign map (section 5.10) | MNO |

**Contact Log keys** (only if you keep that mod; MNO does not need it since 1.2.14). If F6 or F8 opens two tools, close the game and change Contact Log's bindings under `[Input]` in `BepInEx\config\com.seapower.contactlog.cfg`. Keep F6 for Topographic Map and F8 for Coordinated Strike.

**Other UI changes.**

- **Beta watermark hidden.** The beta's build text over the game view is hidden. `HideVersionWatermark=0` keeps it.
- **Tactical map lines** (data): black by day, white at night, fully opaque and thicker, with the selected route in red.
- **Menu film and backdrops:** SEST's menu plugin plays a film of SEST Gallery photographs behind the main menu, and shows SEST photographs behind loading screens and menu pages. In `plugins\sest_menu.ini`, `Enabled=0` turns it off and `Backdrops=0` puts the game's backdrops back. [owner to confirm: does the menu background plugin run on Build 261123?]

R.A.T.S. Sensor Views uses `Ctrl+Insert` for the board, `Ctrl+PageUp` for the scope, `Ctrl+PageDown` for sonar, `Ctrl+Shift+PageUp` for sensor lines and `Ctrl+Shift+PageDown` for coverage; you can change them on its options page.

**Group Manager: ground units and bases (stable Public Beta, only if you keep Group Manager; MNO does not need it since 1.2.14).** Group Manager's filter row has two more buttons beside its four filters: **Ground units** (mobile units, anti-aircraft guns, missile sites, radars) and **Bases and installations** (air bases, ports, installations, bridges, oil rigs). Left-click hides or shows those rows; right-click works as on Group Manager's own filter buttons. The Layers entry "Group Manager - Ground units" and Ctrl+Alt+G switch all land rows together and follow the buttons. The shortcut was Ctrl+Shift+G until 1.2.2; it moved because Pop-Out Windows 2.1 uses that key. Your choice is kept between sessions.

### 5.12 Working with other code mods

Open Keel's report with **Ctrl+Shift+K**. It shows which mods started, which were held and why. MNO Loader checks the installed versions before applying its adapters. For Custom Loadout Editor, see the version details in `SEST-PROFILES.txt`.

### 5.13 Smaller fixes that run in the background

These run without any action from you. Each has a switch in `plugins\sest_runtime.ini`.

| Fix | What it does | Switch |
|---|---|---|
| Terrain clearance | Keeps a 500 ft floor over land ahead for the Tomahawk MST Block Va in cruise | `TerrainClearance` |
| Task Force debrief | Lists again the ships lost in a mission you allocated the force for | `TaskForceDebrief` |
| Towed sensor guard | Guards towed sonars that have an incomplete link | `TowedSensorGuard` |
| Modifier registry repair | Makes sure every mod's `#!extend` files load, including MNO's cost catalogues and Cross-Deck files | `ModifierRegistry` |
| Contacts window order | When a game window opens after Contacts, Contact Log and the game no longer swap the last place four times a second (it cost about 15 frames a second); clicking a window still brings it to the front | none: part of the Contacts bridge, which only binds the reviewed Contact Log 1.0.1 |

MNO's data also carries many fixes where two mods clash: missile and bomb values, carrier and helicopter references, unit names, flags for 11 nations, airbase launch rates and English loading tips. `CREDITS.txt` lists every mod file MNO carries a changed copy of.

### 5.14 The mission editor

A new mission in the editor starts on today's date at 10:00, not on 26 June 1985, and the year list runs to 2040. A mission you open keeps its own date. The editor's map also shows 910 more places in seven lists: 94 naval bases, 138 air bases, 7 key cities and 93 straits and other strategic points from MNO's campaigns, and the world's main airports, cities and ports. Only the map changes: a mission made here opens without MNO. MNO's own names show when the game and the Workshop folder are on the same drive. `EditorModernDate` takes `1` (today), a date such as `2028-10-01`, or `0`; `EditorWorldPlaces=0` hides the added names. Both are in `plugins\sest_runtime.ini`.

---

## 6. Troubleshooting and reporting a problem

### Common problems

| Symptom | Check |
|---|---|
| Missing units, campaigns or profile | Let Steam finish, then load **MNO recommended order** again under Mod Profiles. Verify the first two entries and Keel. |
| Keel is waiting for approval | Open Ctrl+Shift+K, trust MNO Loader and restart. |
| A feature is missing | Check section 3 and the same session's Keel report. For an optional mod, confirm it is still ticked after loading the profile. |
| A mission freezes or crashes | Save the logs before restarting. Repeat with the standard profile and record the mission and last action. |

### Reporting a problem

Include the game build, Steam branch, campaign, mission, steps to reproduce and any exact error. For display problems, include the resolution and active layers. Attach the same launch's logs to your report after checking them for personal information.

- `BepInEx\Keel-report.txt` and `BepInEx\Keel-log.txt` in the game folder.
- `%USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\Player.log`.

If the problem is with a particular unit or mod, please credit its original author when you report it.

---

## 7. Credits and licence

### Credits

- **Modern Naval Operations** is by SocRefleX27 / SEST-DEV.
- **Dynamic Campaign Mod** is by **Bungalow** (Workshop 3813157776). GCO runs on it. It is a Required Item. On Build 261204b the MNO Loader adapts a reviewed copy of it as Keel loads it; on Build 261123 SEST loaded an adapted copy from a private cache on your PC. Nothing of it is shipped in MNO.
- **Anchor Chain** and its preloader belong to their authors. SEST's modified Anchor Chain keeps its MIT notice.
- **R.A.T.S. Keel** (Workshop 3835527459) loads every code mod on Build 261204b, MNO's included, and MNO's compat pack works through Keel's own compat-pack interface. MNO never ships Keel's files.
- **R.A.T.S.** mods (Topographic Map, Pop-Out Windows, Rigging, Sensor Views), **Sensor View**, **RAN / Echidna SRT-01** and **RAN Ghost Shark XL-AUV** are their authors' work. The Topographic Map adapter keeps the Topography MIT notice.
- **Coordinated Strike Tool**, **Combat Cost Tracker**, **Contact Log**, **Group Manager**, **Better TacMap**, **Identify Expanded**, **RE-power** and every ship, aircraft and weapon mod in the collection belong to their authors.
- The **RAAF F-35A** model and textures are by Greene. The mod was removed from the Workshop, so MNO carries them. [owner to confirm: permission requests for this and other close-adapted material were being drafted; the public post waits for the answers.]
- **Photographs** come from Wikimedia Commons, government archives and other sources. Each keeps its own licence. `Gallery\PHOTO_CREDITS.txt` credits every one.

`CREDITS.txt` in the MNO folder lists every mod file MNO carries a changed copy of and the mod it came from. `REQUIRED-MODS.txt` lists every Required Item.

### Licence summary

| Part | Licence |
|---|---|
| Original code, data and tooling (scripts, SETUP, C# plugins, runtime bridges, technical docs) | Copyright (c) 2026-2027 SocRefleX27 / SEST-DEV, all rights reserved (see `LICENSE.md`, section 1). Versions published under MIT stay under MIT |
| Original missions, campaigns, briefings and original UI artwork | Copyright (c) 2026 SocRefleX27 / SEST-DEV, Creative Commons Attribution-NonCommercial-NoDerivatives 4.0 (CC BY-NC-ND 4.0) |
| Files from other projects (for example the Anchor Chain fork) | Their own notices |
| Modified copies of other authors' Workshop files | Remain their authors' property, under their terms. Neither licence above applies |
| Photographs | Their own licences (public domain, CC0, CC BY, CC BY-SA, OGL). Credits must stay with the photos |

**What all rights reserved means for you:** you may play MNO, read its source and build it to check the Workshop files. Copying, changing, sharing or reusing MNO's own code needs SEST-DEV's written permission. Videos and streams of MNO, monetised ones included, are fine.

**What CC BY-NC-ND 4.0 means for you:** you may share the original missions and campaigns unchanged, with credit, for non-commercial purposes. You may not publish modified versions. Fixes and suggestions are welcome as issues or pull requests to the repository. For any other use, ask SEST-DEV.

MNO is a free, non-commercial community project. It is not affiliated with, endorsed by or sponsored by Triassic Games or MicroProse. See `LICENSE.md` for the full terms.

[owner to confirm: the owner chose a "personal-play notice" wording for the new MNO item. That wording is not in the repository yet, so this summary follows the current `LICENSE.md`.]
