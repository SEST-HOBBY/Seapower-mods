# Modern Naval Operations: features

[Workshop item](https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685) · [Release records](releases) · [Mod list](MOD-LIST.md) · [Player manual](mno/manual/MNO-MANUAL.md)

## Getting started

Place MNO Loader first and Modern Naval Operations second in the [standard load order](../integration/edition/overrides/LOAD-ORDER.txt). The standard profile has 215 entries including both items; press Load next to "MNO recommended order" in the Mod Manager to set it. The [mod list](MOD-LIST.md) says what each mod is for.

Land warfare in Global Command Operations comes with two Required Items since 1.2.11: [Expanded Ground Forces](https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552) lets you buy divisions and send them to a front, and the [Construction Extension](https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699) lets you build bases, power plants and defences. Back up your saves and start a new campaign with new rules. With Construction a campaign day takes about twice as long to run; switch it off in the Mod Manager if that is too slow.

## New in 1.2.3

| Feature | What it does | Game version |
| --- | --- | --- |
| Northern Watch - The Bear Gap | Sixth Task Force campaign, six missions, Norwegian and Barents Seas, October to November 2028 | All |
| One dynamic campaign | GCO: Northern Flank 2028 and GCO: Northern Sea Route 2028 removed; careers saved in them can no longer be reached (no error, no message); their Arctic bases, forces, patrols and lanes are in the GCO world | All |
| Real land forces in GCO | Garrisons, air defences and troops use each nation's own equipment (33 of GCO's 38 nations); new careers | Both |
| Red force accuracy | 54 sourced figures for Russian, Chinese and Iranian units; 49 new photographs, 76 more units pictured | All |
| Weather data sets | Missions play gridded weather by place and time from a file; sensors read it along each line of sight on the beta. [Guide](mno/WEATHER-DATA-SETS.md) | All; sensors by sight line on Beta |
| Weather by place in GCO battles | Sensors read Dynamic Campaign Mod's weather where each check happens | Beta |
| Rearming at sea by rule | 506 key-level patches replace 187 whole-file copies; 174 more ships can reload; authors' updates come through | Beta ([CT] UNREP handles replenishment on Default, [CT] UNREP Beta on the beta) |
| Mission editor | New missions start on today's date; years to 2040; 910 more places on the map | Both |
| Sea ice and weather in the mission editor | The map shows the sea ice of the mission's date and the weather; a panel at its lower left adds and changes weather zones. [Guide](mno/WEATHER-IN-THE-EDITOR.md) | Beta |
| Hidden aircraft in the mission editor | The menu that adds aircraft to an air base or carrier leaves out aircraft hidden from the editor (the F-47A Talon, the F/A-38A Specter and a few that other authors hide). A mission that has one aboard keeps it. | Both, not yet played |
| Group Manager filters | Ground units and Bases and installations buttons beside its four filters; all land rows on Ctrl+Alt+G | Beta |
| Formation Manager, MNO layout | The title-bar button goes Enhanced UI, MNO UI, Stock UI. MNO UI has compact cards and tiles in the game's style: drag and drop to join, split and merge formations, filters, Form up, Detach, Lead, weapon and EMCON buttons, and a see-through background in four steps. Works without Group Manager. | Both |
| Formation Manager, sizes and more to read | Drag the edge of a heading or a tile to set column width, tile width and one to three lines a tile; weapons left by kind, bearing and distance from the unit selected on the map, Sort and Find. | Both, not yet played |
| See-through windows | The button left of a window's X goes Solid, 75, 50, 25 %, also in windows moved out with R.A.T.S. Pop-Out Windows. `WindowSeeThrough=0` takes it away. | Both, not yet played in a popped-out window |
| Commander faces in Task Force campaigns | The Service Record window shows a painted officer of your navy; choose among seven before confirming, or click the picture later. `TaskForcePortraits=0` turns it off. | Both, not yet played |
| Citations in front | "Open the citation", a ribbon or a line of the log in Global Command Operations' Service Record opens the citation over the record, not behind it. `CitationInFront=0` turns it off. | Both, not yet played |
| F11 compact panel | Compact MNO cost panel in missions with a Details switch; Combat Cost Tracker 0.8.1 accepted | Beta |
| F11 without a known tracker | F11 opens MNO's own cost window also when no Combat Cost Tracker runs (the Euromod Anchorchain Expansion Pack brings one), or one MNO does not know yet. With a tracker its author's lists come first. Without one, up to 1.2.17 most units and weapons show ?; from the next update MNO's own lists price every one, public figures for common types and marked rough estimates for the rest. | Both, not yet played |
| F11 cost window to click on | A card for each side (click for only that side), buttons for weapons, ships, aircraft, land units and stores, columns to sort by, headings that open and close, the game's names instead of ids, and the mouse wheel anywhere over it. A campaign shows its battles one by one or added up. | Both, not yet played |
| Aircraft groups on the map | Zoomed out, the aircraft of one formation share a symbol with a count, sooner than in the plain game. Select one of the wingmen and the flight opens again. | Both, not yet played |
| GCO on the default game version | E-3C off the purchase list, which the default build lacks | Default |
| Quieter weather reports | At most one METOC brief per game hour, only after a significant forecast change | All |
| Contacts window | Leaves with the mission and reopens in the next one | Beta |

## Campaign play

Global Command Operations has 275 bases, 392 forces and 67 patrols and land fronts in Korea, the High North, Karelia and the Baltic. The six Task Force campaigns are Southern Watch, Southern Reach / Tasman Shield, Red Line, Sulu Line, Makran Line and Northern Watch.

| Action | Control |
| --- | --- |
| Set stock map lighting | Ctrl+Shift+D for day, N for night or A for automatic |
| Set topographic lighting | Ctrl+Alt+D for day, N for night or A to follow stock |
| Show mission weather | Open Layers and enable weather. Hover over a front for details. |
| Filter land rows in Group Manager | Ground units and Bases and installations buttons (left-click toggles); Ctrl+Alt+G or Layers for all land rows |
| MNO's contacts window | Ctrl+F6: every contact, sorted by any column, with details and which of your units can reach it. Off while Contact Log is on |
| MNO's strike planner | Ctrl+F8, or right-click a unit (Add to strike) or a contact (Plan a strike): choose targets and your units from lists, and their weapons arrive together or in turn, as soon as they can or at a time you set. An aircraft that is too far away flies to a launch point first and goes back to its route afterwards. A line with a problem turns amber or red and names the unit, the reason and what would mend it (too high or too low to release, out of range, behind land, outside the launcher's arc, no rounds, landing or refuelling, and the like), also while the plan runs; an order that is not carried out goes into the game's message log. Off while Coordinated Strike Tool is on |
| Retarget several missiles at once | On the tactical map, hold Shift and drag a box over your missiles in flight (Shift and a click adds one or takes it out), then right-click a contact or open sea. Only weapons that could be retargeted one at a time take the order; select anything else to end the group. `SalvoSelect=0` turns it off |
| MNO's map tools | Layers menu: weapon reach, radar reach, contact age and closest approach. Off while Better TacMap is on |
| Ranges from the right-click menu | Right-click your unit, or a contact whose class is reported: "Show ranges" puts its weapons, radars and sonars on the tactical map as rings, cut to the arcs they cover, until you untick them. Off while Better TacMap is on |
| Resupply at sea from the right-click menu | Right-click the ship that is short of fuel or ammunition, "Resupply at sea", and pick a supply ship; the list says how far it is and what it can give. The rest follows by itself: [CT] UNREP brings your ship alongside and back, and a supply ship that had to leave its formation returns to it. The same menu shows how it goes and cancels it. Needs [CT] UNREP |
| Group aircraft on the map | Layers menu: "MNO - Group aircraft when zoomed out". On at first on the beta, off at first on the default version. Off while Group Manager is on |
| Destroyed bases in every mission | A line in the mission when an air base, port, bridge, oil rig or other fixed site is destroyed or a runway is out, with whose it was and its name. The report at the end and a campaign's debrief list them too |
| Struck bases in GCO | "RUNWAY OUT 48 H" on the battle report's front page, and a yellow mark with the hours left on the campaign map; hover over the base for the time. Messages about strikes open their report |
| Missile pallets in a battle | Rapid Dragon and MNO's own pallets let out their missiles without the Euromod Expansion Pack, and share them over the strike plan's targets or the hostile ships or land targets near the one attacked; right-click the aircraft to switch to one target |
| Missile pallets in GCO | Rapid Dragon and MNO's own pallets cross the campaign map at the missiles' own speed, and every missile in a box counts |
| Missiles in flight and battles | Missiles on the campaign map fly on by the time your battle took, instead of waiting where they were |
| The world moves on while you fight | After a battle you fight, the campaign clock, ships, aircraft, repairs and the enemy have moved on by the time it took |
| Decoys in settled battles | MALD decoys draw fire but do no damage in battles the campaign settles for you |
| Ship prices in GCO | A ship without weapons costs at least a quarter of her standard weapons, where most modern hulls cost 1 point. A Career that starts with ships gets a quarter more points for them. New ships and new Careers only |
| Fixed fleet in GCO | A FLEET choice on the start page, off unless taken: no warship is built during the war (aircraft, troops and craft under 1,000 t are), and every ship the enemy sends out is one he began with, so a ship sunk stays sunk. Kept in the save |
| Base access in GCO | A Career begun at an air base, at a naval base (new: eight starts) or in a submarine has its allies' bases closed. Host nations near it ask for help first; each job done opens a base or puts it under the player's command. Ships with damage or little fuel may always enter port. Careers already begun are unchanged |
| Old GCO saves after a unit rename | A save from before a mod renamed a unit loads again: its old unit names are read as the new ones. `SaveUnitRenames=old>new` adds a pair without an update. | Both, not yet played |
| Renamed units do not stop GCO | A campaign of Dynamic Campaign Mod that names a unit its author has renamed opens with the unit's new name, found by its name; Player.log says which. A ship is never replaced by another class. `UnitRenameGuard=0` turns it off. | Both, not yet played |
| Loading screens by nation | While a scenario, a campaign mission, a GCO battle or a saved game loads, the picture is a real MNO Gallery photograph of the nation you play (411 photographs, 33 nations). `NationLoadingScreens=0` turns it off. | Both, not yet played |
| Modern missiles on the network | SM-6, AIM-120D, Meteor, YJ-12, YJ-18, PL-15 and others follow their target in flight while a modern unit of their side has it on radar or in sight. Missiles on Euromod's satellite link (Tomahawk Block IV and V, LRASM C-3 and others) keep Euromod's way: a fixed point until you give them a new target. [Which ones, and why](network-guidance.md) |
| Mouse wheel in menus | A list with nothing to scroll no longer stops the page around it, and a notch moves about three rows instead of one and a half |
| MNO Gallery while planning | The campaign's Encyclopedia entry, the MNO Gallery buttons on the menus before a battle, or Ctrl+F1: opens in your browser, on the other screen if you have two. Shift+click on the campaign's entry opens the game's own encyclopedia |
| Land war in GCO | F11 on the campaign map, Land war: each front's supply and what ships and aircraft can do for it, reinforcements with their dates, divisions at sea, and the nation, kind and front of your next free division (not in a Career). Named reinforcements come on their dates in new campaigns |
| Nuclear missiles ashore in GCO | F11 on the campaign map, Nuclear: the silos and mobile launchers of the United States, Russia and China, locked like the submarines' missiles until the war escalates; then choose site, target and number and press Launch twice; in a Career they come with the rank of admiral |
| First nuclear use by rank | In a GCO Career, the rank that commands the theatre may release our nuclear missiles before the enemy uses his: F11, Nuclear, Release, two presses (`NuclearFirstUseRank`) |
| Strikes on missile sites | Aircraft with a strike loadout, land-attack missiles and nuclear missiles can strike the enemy's silos and launchers from the same menus as a base: missiles there are destroyed and the rest cannot be fired for up to 48 hours. The enemy does the same to ours |
| Silos you build in GCO | With "Strategic warfare" and "Nuclear warfare" on in the Construction Extension, its silos and launchers follow GCO's nuclear rules: locked until the war escalates, the same costs, and the enemy answers, also from silos of his own. Blast on cities, fallout and missile defence stay as the add-on has them (`WorldBuilderNuclear=0` turns this off) | Both, not yet played |
| Satellites in GCO | F11, Space: each side has the radar, camera, signals, communications, navigation and warning satellites of its countries for 2028. What they see reaches you by rank, sooner and from farther with each promotion, and you may ask for a look at a place. Jam the enemy's, strike his ground stations, launch new ones; an enemy without satellites loses track of your ships. Shooting them down is locked until the war escalates, one step before nuclear weapons (`WorldSpace=0` turns this off) | Both, not yet played |
| A calmer GCO | **Pace** on GCO's first page: "Calm" stops the clock for the contacts that matter and leaves the small ones to commanders, with one summary a day in place of a stream of reports. A Career begins with a task group instead of one task force, HQ gives one order at a time, and the war reaches one sea after another (`WorldCalm=0` takes the choice away) | Both, not yet played |
| Action zones in GCO | F11, **Situation**: places within reach where something is at stake, such as a supply lane, a base or open sea, each with an enemy of its own. Take one and choose how to go in, leave it to the other commanders, or let it go. A satellite look confirms how strong he is. What you let him have makes him stronger there. You set how many, how strong, what he may send and how it escalates (`WorldZones=0` turns them off) | Both, not yet played |
| Forward a day in GCO | **FAST-FORWARD**, top right, has a new first button: "Forward a day" runs the campaign to the same hour tomorrow after an autosave, stops when something needs you, and ends with a report. "Go on" finishes a day that was cut short. Orders that HQ offers on the way wait for you. | Both, not yet played |
| Forward a week in GCO | Under it, "Forward a week" opens your standing orders: when groups go to refuel and rearm, whether ships fight or avoid, whether your staff may take orders from HQ, and what wakes you. Your staff follows them for seven days, then you get one report. Important battles and decisions always stop the clock. | Both, not yet played |
| Situation board | F11, Situation: up to three coming fights from what your side knows, with distance, time and forces. Take one and it is yours, also outside your command; leave one and its commander settles it. Order a satellite look at the enemy before you decide, and see whether his satellites still find you | Both, not yet played |
| GCO battles with an aim | In a calm campaign about 15 ships and aircraft a side join a battle, one carrier group and one airfield each. Convoy escorts, surface actions, raids on a base and submarine barriers say what you have to achieve (`WorldBattleShapes=0` turns this off) | Both, not yet played |
| MNO's own modern air bases and S-500 | The modern American, Chinese and Russian air bases and the S-500 battery are MNO's own units on the game's models, with air groups of the 2020s and every loadout open. Missions and saved games keep them under the same names | Both, not yet played |
| Get to any base in one click | BASES in the bottom bar of the campaign map, in GCO and every other Dynamic Campaign Mod campaign: your side's bases with a search box, the nearest first. One click on a name opens the base. On the map, clicking a chosen base again opens it too |
| Learn GCO | Tutorial on GCO's first page: 14 lessons off Crete, one order at a time, then the whole war. It has its own saved games. Needs Dynamic Campaign Mod 1.0.7 |
| Combat costs in a mission | F11 opens the compact panel: each side's total over one amount for weapons, ships, aircraft, land units and stores. Details opens the full window with every item, its number and its price; Compact goes back |
| Combat costs on the GCO map | F11 opens the same cost board for the whole campaign, with Compact and Details. Overview, Forces, Service, Land war and Nuclear have the same cards and headings that open and close |
| Inspect a weapon | Select an underlined weapon name in supported ship stores |

Open the offline encyclopedia from the Workshop folder with `Open MNO Encyclopedia.cmd` or open `Gallery/gallery.html` in a browser.
