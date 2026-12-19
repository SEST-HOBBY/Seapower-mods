SEST Runtime 1.14.0 (Modern Naval Operations)

Own code for Sea Power 0.9.3, reviewed on Build 261216 (and the earlier 261130 and 261204b; data/game-builds.json in the source). Keel starts it. On a game build not in that list every feature still starts behind its own checks and says in the log what it could not do; plugins/sest_runtime.ini RequireReviewedBuild=1 keeps it all off instead. The game and author-reference checks determine which bridges can run. No game or third-party DLL is distributed in this pack.

Startup correction: native cost-window templates, input hooks and the pop-out bridge wait until the game's Noesis UI is initialized and a loaded game view is attached. No native UI setup runs from the early mod-assembly loading callback. The original tracker remains available until the replacement is ready.

F11: CUMULATIVE COMBAT COSTS
- Mission headings are bold with separators; side totals are larger with subtle colour accents. Pricing information, breakdowns and native completion dates have smaller secondary styles. Labels accompany every colour cue.
- In a mission: read-only USD category totals, quantities and cost details.
- Between missions in a Task Force campaign: cumulative totals and every completed mission, with authored mission labels and native completion dates.
- The campaign window fits between the native upper unit bar and lower timeline.
- Scroll inside the report. Its wheel input is consumed; the map does not zoom.
- Drag the native title bar to move the window; use its edges to resize. Placement is saved outside the game/mod files, separately for the mission and campaign.
- F11 or the window's close control closes it. The old currency/economy/year selector buttons are removed.
- Stores lost with a ship that carries aircraft (Runtime 1.10.1): the game keeps a flight deck's stores as a pool of ammunition points and a count per supply category (AirTorpedo, Harpoon and others), not as named weapons. When the ship is lost, MNO now costs that stock as the weapons its own air group loads: a category count as those rounds, exactly as many; the points pool as the air group's loadout mix, rounded to whole rounds, which is an estimate. These rows read "(deck stock, est.)". Weapons already on an aircraft being readied are costed as that loadout. An aircraft still aboard when its ship is lost counts with no stores of its own, since its stores are the deck's. "+ ?" stays only where the air group loads nothing that could stand for the stock.
- With Pop-Out Windows enabled (2.0.1 and 2.1.0 reviewed), use the native title-bar pop-out control to float the window in a desktop window of its own, which can sit on any monitor. Use its return control to bring it back. The existing pop-out configuration and remembered windows are retained.

Group Manager (versions on MNO's reviewed list)
- Its compact toolbar gains a pop-out/return arrow beside the category controls and move handle. Hover over the panel to show the toolbar.
- The original group selection, filter, tree, drag/drop and resize controls remain.
- SEST scopes the panel's host lookup to the detached screen while it updates, then restores the normal root lookup. Main-screen placement remains separate from Pop-Out's placement. The third-party DLL is not edited or included.
- The bridge declines unknown versions rather than modifying an unreviewed UI.

SEST default UI keys
- Contacts: open it with its existing on-screen button. SEST does not change Contact Log's or Topographic Map's keys.
- Contact Log's default F6 window key clashes with Topographic Map's F6, and its F8 diagnostic probe with Coordinated Strike Tool's F8 planner. An earlier MNO SETUP may already have unbound both; 1.0 leaves them as they are.
- To change them, edit [Input] in BepInEx\config\com.seapower.contactlog.cfg with the game closed.
- Where SEST UI Follow-up is active, the game's Quick Load moves from F9 alone to Ctrl+F9; see plugins/README.txt.

Contact Log (versions on MNO's reviewed list)
- The Contacts launcher and its window choose the main tactical view instead of the first view found across both monitors.
- Open Contacts with its existing on-screen button. A Pop out / Return to game button beside the Contacts and Classification Rules tabs moves their existing window between screens.
- Contact lists, filtering, classification editing, reference links and the original close controls remain the author's UI. The original DLL and configuration are not replaced.
- Main-screen placement remains in Contact Log's WindowRect setting. Detached placement and remembered screen choice are stored separately under the user's SEST folder. Existing Pop-Out layouts are retained.
- Pop out and Return move the window in two steps a frame apart, so the game never redraws it in the middle of a move (with Pop-Out Windows 2.1.0 on Build 261204b a direct move crashed the game on Return to game). sest_runtime.ini [Runtime] ContactsPopOut=0 removes the button and keeps Contacts on the main screen.
- When a game window opens after Contacts (the Formation Manager, Standing Orders and others), Contact Log 1.0.1 and the game's window list used to hand the last place back and forth four times a second, which cost about 15 frames a second. SEST now pauses Contact Log's move to the end while the other window keeps coming back; clicking either window still brings it to the front.
- The bridge requires Contact Log and Pop-Out Windows DLLs on MNO's reviewed list (data/author-images.json: Contact Log 1.0.1; Pop-Out Windows 2.0.1 and 2.1.0). Unknown DLLs are left alone.

Coordinated Strike F8 panel (versions on MNO's reviewed list)
- With Pop-Out Windows (2.0.1 and 2.1.0 reviewed), a Pop out / Return button at the right of the F8 panel's title strip floats the author's own panel in a desktop window of its own, which can sit on any monitor. Pop-Out's own title-bar menu can also return it.
- The plan, timing, selection, salvo and launch controls remain the author's. SEST draws the panel into that window and passes it the clicks, wheel and typing it receives; the game window shows nothing of the panel while it is out.
- Hiding the panel with F8 or ending the mission takes the window away; the panel comes back out when shown again. Return or closing the window keeps it on the main screen. The choice is stored under the user's SEST folder; the author's main-screen position stays in its own settings.
- sest_runtime.ini [Runtime]: StrikePopOut=0 removes the button; StrikePopOutFlip=1 turns the picture over if a graphics setup shows it upside down.

Preparation and native sensor correction
- Own-unit plotting records initialize while paused at mission start or while the game's flight-preparation queue is active. No simulation step, sensor scan, pause toggle or enemy detection is run.
- Mission reset/unload clears the preparation cache. Replaced native plotting records can be initialized again.
- The native towed-system active-sonar retraction uses a checked sonar link. An incomplete sonar link waits locally and retries, rather than aborting the global fixed update. Mechanical retraction and valid sonar behavior remain native. A diagnostic names any affected unit.

Ending a mission when you choose (Runtime 1.10)
- When a mission's objectives are decided, the mission no longer closes by itself. Its closing message becomes the game's own end-of-mission message: the objectives with their status, Continue playing and Exit mission. Where the mission has no closing message, MNO shows one ("Mission accomplished", "Mission failed" or "Mission end reached").
- Continue playing keeps the mission running. What you sink, shoot down, rescue or lose from then on still counts toward the score and grade in the debrief.
- The win or loss stays as it was when the mission reached its end: a later event in the mission cannot turn a victory into a defeat or a defeat into a victory, and its message is left out. Objectives already completed, failed or cancelled at that point stay so; objectives still open can still be decided. One exception: if your forces destroy a friendly, neutral or civilian unit after that point, the mission is lost, and a message says so.
- A time limit is still the end: a mission that ends because its time ran out closes as the game closes it.
- End the mission when you are ready with Exit mission in that message (it stays in the event log's alerts) or with End Mission in the pause menu (Esc; the game's Exit, renamed when the game is in English). Both open the debrief, where Back returns to the mission.
- Every mission: MNO's campaigns and scenarios, the game's own, other authors' and Dynamic Campaign Mod battles. sest_runtime.ini [Runtime] MissionEndChoice=0 restores the game's automatic ending. If a game update changes the code this relies on, missions end as the game ends them and the log says why.

Task Force campaign Situation screen
- A campaign that ships sest_intel.ini (the MNO campaigns do) starts its Situation screen with what intelligence knows on the first day: some enemy ships, boats and squadrons show as "Unknown combatant", some by class only.
- Entries clear as the campaign goes on: a recon task met, a satellite pass or intelligence report in a mission, your own sensors classifying the unit, a unit fielded or destroyed.
- Reviewed game builds only. On any other build, or with sest_runtime.ini [Runtime] CampaignIntel=0, the screen shows the roster as written: the unknown ships and boats stay unknown.

Global Command Operations recon order
- Dynamic Campaign Mod's Admiralty offers a cable-tap order from the second day of the war: a submarine holds a 30 NM ring at an enemy cable for 24 hours, then for seven days a daily "Cable tap" report covers the enemy's groups at sea, bases, commanders and intentions.
- GCO names a cable for each side you may take (sest-cable-taps.json beside its campaign.json): a Blue player taps the Hainan-Paracels cable, a Red player the Okinawa-Guam cable. Both are scenario choices for 2028.
- Reviewed Dynamic Campaign Mod images only. Otherwise, or with sest_runtime.ini [Runtime] WorldCableTap=0, the order names the cable campaign.json gives (the Blue player's).

Running with [CT] UNREP (AGM-114, Workshop 3817593145; Runtime 1.10.2)
- [CT] UNREP and Controls & Settings are Required Items from MNO 1.2. While [CT] UNREP is enabled in the Mod Manager, a stock replenishment ship it fits out as a supplier (Sacramento, Kilauea, T2 oiler, Boris Chilikin, Kazbek, Delvar) loads with [CT] UNREP's supply sections only. The supply settings MNO's own file adds and [CT] UNREP's does not (automatic transfer speed, range, targets) are left out, so the game's automatic resupply does not run beside [CT] UNREP's transfers. [CT] UNREP's own cargo holds and values stay exactly as it writes them. MNO's eight modern supply ships, which [CT] UNREP does not fit out, carry MNO's own fittings in its format and are handed over the same way; everything else MNO does for replenishment stays: the other suppliers and the reloadable launchers. This happens only while [CT] UNREP's code is running: [CT] UNREP 0.2.20 is made for game 0.9.3-261116 and does not start on the 261216 beta, and then MNO keeps its supply on those ships (Player.log: "UNREP handoff waiting").
- sest_runtime.ini [Runtime]: UnrepHandoff=1 (shipped); UnrepHandoff=0 keeps MNO's supply on those ships; UnrepHandoffShips limits it to the unit ids listed (blank = every such ship). A save made before [CT] UNREP was enabled keeps MNO's supply on them until the mission is started again.

Scenario best scores (Runtime 1.11.0)
- The game keeps each scenario's best score in its settings file, under a key named after the scenario. When the old score's digits also appear in the scenario's name (a 0 score and "Southern Watch 05", for example), the game's save also changed those digits inside the name, so the score was filed under a broken name and the best score was lost. MNO now changes only the value after the "=".
- sest_runtime.ini [Runtime] IniSaveFix=0 restores the game's own save. If a game update changes that save, the fix stays off and the log says why.

Loadouts from several mods (Runtime 1.12.0)
- The game takes an aircraft's whole loadout list from the highest mod in the Mod Manager that sets it, so a mod lower in the list that adds loads (FAMM and MACE, Pacific 2027 Extras, Pacific 2027's unit changes) hid MNO's loads, or MNO's list hid theirs. MNO now offers every load any ticked mod lists for that aircraft: the game's list first, then the others' new loads. A mod's list is used only when it was written for this airframe, that is when every load it names is defined on the aircraft in play. A list written for another mod's version of the jet (the ADM-160-N MALD-N, FAMM and Pacific 2027 lists for US Naval Aviation's Super Hornets, while MNO flies U.S. Navy 2027's) is left out whole, because its loads name that jet's stations. Nothing appears empty when a mod is not ticked.
- A load another mod deliberately took off an aircraft comes back if any other ticked mod still lists it (Pacific 2027 takes nuclear loads off four bombers, for example). Player.log names every aircraft whose list grew, and every list left out ("loadout merge").
- sest_runtime.ini [Runtime] LoadoutMerge=0 restores the game's rule (the highest mod's list only).

Choosing your commander in Global Command Operations (Runtime 1.13.0)
- On the career start pages of Global Command Operations and its two regional campaigns, picking another face draws a new random name, as Dynamic Campaign Mod already does when you pick another navy. Once you have typed in the name box, your name stays whatever face you pick. Other campaigns' start pages are unchanged.
- The commander picker shows Dynamic Campaign Mod's painted portraits only: the real photographs of MNO 1.1 are gone. Portraits that don't suit a 2028 flag officer stay hidden.
- With Pacific 2027 - Dynamic Campaign (TofuFallingFromSky, Workshop 3820272150) loaded, the picker also shows 58 of its painted naval commanders' portraits for the eight navies GCO shares with it (US, PLA, JMSDF, Russian, RAN, ROK, ROC and Philippine navies), read from that mod's own folder with its author's agreement. Nothing of Pacific 2027 is copied into MNO; without it, nothing changes. sest_runtime.ini [Runtime] WorldCommandersPacific2027=0 turns them off.
- sest_runtime.ini [Runtime] WorldCommanderName=0 keeps Dynamic Campaign Mod's own rule (a new face keeps the name).

Weather forecasts in campaign missions (Runtime 1.13.0)
- In a mission with timed weather changes (46 of MNO's 73 campaign missions), the Intel screen's METOC forecast now steps at 15, 30 and 45 minutes, then 1, 2, 3, 6, 12 and 24 hours, instead of jumping straight to 1 hour. A timed change is forecast as a window on the clock ("Expected 1435-1455 (in 25 to 45 min): thunder begins, rain begins"), not to the minute, and a "METOC WARNING" entry follows 8 to 14 minutes before it. A change that arrives as forecast issues no new entry. Dynamic Campaign Mod battles and live weather keep their behaviour, with the finer steps.

Topographic Map on the planning maps (Runtime 1.13.0)
- R.A.T.S. Topographic Map drew only in battles, so the campaign's Task Force map, Dynamic Campaign Mod's campaign map (GCO) and the Instant Action setup showed plain terrain. MNO now runs it there too, with the same on/off, look, menu, legend and cursor height as in battle; a change made there carries into the battle and back. Dynamic Campaign Mod's fog of war, weather and fleet areas stay drawn above the topographic colours. Topographic Map's and DCM's files are untouched.
- sest_runtime.ini [Runtime] TopoCampaignMap=0 keeps Topographic Map to battles, as it ships.

Weather that differs across the map (Runtime 1.14.0)
- In missions (not Dynamic Campaign Mod battles), the mission's timed weather now crosses the map as a front moving with the wind, with showers, thunderstorms and fog banks drifting across the sea. The weather you see and feel is the weather where the camera is, and a change arrives about when the Intel forecast said.
- Sensors see the weather along each line of sight: visual and infrared detection drop through rain, cloud and fog between two units, and radar fades in heavy rain, so a ship can hide behind a squall and find it again when the storm moves on.
- The tactical map's Layers menu has a "Mission weather" layer: shower and thunderstorm cells, fog banks and the front, with where the front will be in an hour; hover a cell for its readout. Saves keep the storms where they were.
- sest_runtime.ini [Runtime] MissionWeather=0 brings back the game's one map-wide weather; MissionWeatherMapLayer=0 leaves out the map layer.

Faster start (Runtime 1.13.0)
- SEST Runtime's own start takes about half as long: Dynamic Campaign Mod's file is checked once per session instead of once per GCO feature, and the loadout merge reads the aircraft already loaded in parallel, still finishing before the game goes on. Player.log gives the time ("start took").

Other retained corrections
- Compact debrief: mission and campaign cost totals; complete detail through F11.
- Destroyed launch-snapshot hull rows missing from the native debrief.
- Raw ammunition/inventory accounting, including ships, submarines, aircraft and land units; unknown quantities/prices remain marked. No crew, fuel burn, repair or survivor-damage estimates.
- RGM/UGM-109E5a land-clearance correction, with the native terminal profile.
- Native debrief times are unchanged.

Mods made for a newer game version
1.0 changes no author's _info.ini or compatibility declaration. The game names mods that declare a newer or older version at start; choose Ignore to play with them. [CT] UNREP and Controls & Settings, Required Items from 1.2, declare 0.9.3-261116, so the beta names them too. This does not claim every REDFOR unit has been playtested.

Settings: plugins/sest_runtime.ini. Set an individual option to 0 and restart to disable that SEST correction. This plugin changes no key bindings; SEST UI Follow-up's Quick Load move is described in plugins/README.txt.
