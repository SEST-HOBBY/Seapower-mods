SEST Runtime 1.9.0 (Modern Naval Operations 1.1 candidate)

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

Task Force campaign Situation screen
- A campaign that ships sest_intel.ini (the MNO campaigns do) starts its Situation screen with what intelligence knows on the first day: some enemy ships, boats and squadrons show as "Unknown combatant", some by class only.
- Entries clear as the campaign goes on: a recon task met, a satellite pass or intelligence report in a mission, your own sensors classifying the unit, a unit fielded or destroyed.
- Reviewed game builds only. On any other build, or with sest_runtime.ini [Runtime] CampaignIntel=0, the screen shows the roster as written: the unknown ships and boats stay unknown.

Weather forecast (METOC)
- Each mission gets a weather forecast for its area: now, then +1, +3, +6, +12 and +24 hours. It appears as a "METOC FORECAST" entry in the game's Intel screen (with the usual new-intel alert) and again whenever the outlook changes in substance (two sea states, rain, snow, thunder or fog starting or stopping, the wind shifting two points) or six game hours have passed.
- The forecast always names its source: in a Global Command Operations or other Dynamic Campaign Mod battle, the campaign's own weather model at the battle; in a mission with timed weather of its own, the mission's timetable; with cached real-world data for the area, that data and when it was retrieved. A mission with none of these gets no Intel entry (sest_runtime.ini MetocIntel=all adds a "no change" one).
- Real-world weather: tools/fetch_live_weather.py (in the source) saves an Open-Meteo forecast, or historical reanalysis for a date range, into LocalLow\Triassic Games\Sea Power\SEST\live-weather. The game never goes online. A mission whose map centre lies in a saved area, and which has no timed weather of its own, then plays that weather hour by hour (from the same date and hour when the file covers the mission's date, otherwise from the same time of day). LiveWeather=force applies it to missions with timed weather too; LiveWeather=0 ignores the folder. Dynamic Campaign Mod battles always keep the campaign's weather.
- Other mods can read the same forecast without referencing MNO: Sest.RuntimeFixes.MnoMetoc (ForecastJson(), the ForecastIssued event; JSON format mno-metoc/1).
- Metoc=0 turns all of this off.

Tacview
- When the game's own Tacview option is on, its recording (Sea Power_Data\Logs\*.acmi and the real-time stream) also carries the mission title, briefing, the recorder (MNO and runtime version) and the weather at the start, and marks each weather change as a bookmark and each forecast as a message. Nothing else in the recording changes. TacviewMetadata=0 leaves it as the game writes it.

Compatibility report
- 20 seconds into the first mission of a session, LocalLow\Triassic Games\Sea Power\SEST\patch-census.txt lists every game method a mod patches, by mod, and marks those two or more mods share where one can replace the method or two rewrite it. One log line sums it up. Please attach it to compatibility reports. PatchCensus=0 skips it.
Global Command Operations recon order
- Dynamic Campaign Mod's Admiralty offers a cable-tap order from the second day of the war: a submarine holds a 30 NM ring at an enemy cable for 24 hours, then for seven days a daily "Cable tap" report covers the enemy's groups at sea, bases, commanders and intentions.
- GCO names a cable for each side you may take (sest-cable-taps.json beside its campaign.json): a Blue player taps the Hainan-Paracels cable, a Red player the Okinawa-Guam cable. Both are scenario choices for 2028.
- Reviewed Dynamic Campaign Mod images only. Otherwise, or with sest_runtime.ini [Runtime] WorldCableTap=0, the order names the cable campaign.json gives (the Blue player's).

Other retained corrections
- Compact debrief: mission and campaign cost totals; complete detail through F11.
- Destroyed launch-snapshot hull rows missing from the native debrief.
- Raw ammunition/inventory accounting, including ships, submarines, aircraft and land units; unknown quantities/prices remain marked. No crew, fuel burn, repair or survivor-damage estimates.
- RGM/UGM-109E5a land-clearance correction, with the native terminal profile.
- Native debrief times are unchanged.

Mods made for a newer game version
1.0 changes no author's _info.ini or compatibility declaration. The game names mods that declare a newer or older version at start; choose Ignore to play with them. This does not claim every REDFOR unit has been playtested.

Settings: plugins/sest_runtime.ini. Set an individual option to 0 and restart to disable that SEST correction. This plugin changes no key bindings; SEST UI Follow-up's Quick Load move is described in plugins/README.txt.
