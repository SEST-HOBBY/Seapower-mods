MNO 1.2.28 | WHAT CHANGED (Runtime 1.39.1, MNO Ground War 1.1.0)
Hotfix 1. The main menu says ENCYCLOPEDIA again. Global Command Operations: in a new campaign the
enemy has to find your ships before he can act on them; F11, Campaign changes it in the first
three days (WorldSpaceEnemyLooks=0: he knows where they are, as before). Running campaigns keep
what they have. The commanders of both sides send help to places they took (GroundCommanders=0)
and load trains where that is quicker than the road (GroundCommandersRail=0). In battles for a
place the defenders face the attack, vehicles keep off the water on the way in, and a drop from
the air brings fewer anti-aircraft vehicles. Commanders of your side fly your own aircraft
loadouts, and an own strike loadout can be ordered against a base (OwnLoadoutsForCommanders=0).
Encyclopedia: on an aircraft's page, "Build a loadout" hangs the weapons on the model
(EncyclopediaLoadouts=0 takes it out).
LOADOUTS on the main menu, above ENCYCLOPEDIA: your own aircraft loadouts and saved loadouts of
ships and submarines, made and changed without a mission. They are the same ones you use in the
mission editor, in Task Force campaigns and in Global Command Operations (LoadoutsMenuButton=0
takes the button out).
MNO Gallery (Ctrl+F1): Print / PDF puts a unit on one page. Your own aircraft loadouts and saved
ship loadouts stand in the gallery and can be printed too.
Global Command Operations, F11 in five pages: Situation, Forces, Orders, Costs and Campaign.
Every order opens on a page of its own. On the campaign map's left bar it is called War Room, in
place of the small Combat Costs button, and Fly Out has a row of its own under Fleet. Eight settings that change how hard the war is can be set
in the first three days of a campaign and are fixed after that; a running campaign gets three
days from now (WorldRulesFixed=0 leaves them free).
Global Command Operations, satellites: "Threats to me" shows when the enemy's satellites see your
group on a 12-hour timeline, "My coverage" when yours see an enemy you picked on the map, with
a button to turn one to him. "All" shows every orbit (SpaceView=0 brings back the flat lines).
Time compression: in a heavy battle from 4x to 10x the game makes fewer and longer steps, so that
it runs more evenly (WarpSteps=0), and it works out faster what a new contact can be
(ContactClasses=0). Fast-forward on the GCO map stops less at each half hour (WorldPlanning=0).
The Ghost Bat's Powered JDAM is called "GBU-75/B JDAM-LR, Maritime Strike".

MNO 1.2.27 | WHAT CHANGED (Runtime 1.38.0, MNO Ground War 1.1.0)
Repaired: an aircraft loadout made with "Own..." can be launched at once; the first launch after
saving could lose the aircraft. Ground battles at places in the hills have their defenders. Taking
a place is a VICTORY and no longer a DRAW. Battles you want to lead yourself always stop Forward a
day and Forward a week. The line for saved ship loadouts shows in the mission editor. Arleigh
Burkes of U.S. Navy 2027 take SM-2 and SM-6 in the Tomahawk cells.
Bombs: the Ghost Bat's Powered JDAM, the GBU-53 and the GBU-54 keep to their top speed, and
22 weapons have warheads of the right size.
GCO CAMPAIGN on the main menu, under CAMPAIGNS, opens Global Command Operations directly:
Continue, New game or Load (GcoMenuButton=0 takes it out).
Global Command Operations, sea traffic: merchant ships and boats in seas that had none, among
them the English Channel, the North Sea, the Baltic, the Black Sea, the Yellow Sea and the waters
off India and Panama, and more airways.
Global Command Operations, land forces: up to three kinds of battalion for each of 49 nations,
garrisons and air defence of 37 nations in a new campaign, missile batteries for sale in 26.
A nation with a front of its own, such as South Korea, keeps its new divisions there.
Global Command Operations, stealth: in strikes on the map a radar-guided missile's chance falls
with the aircraft's radar size, to a sixth for a B-2 or an F-35, for both sides (StealthStrikes=0).
Reports say "before they could fire their missiles" (StrikeWording=0 keeps the old words).
Global Command Operations, medals have to be earned: the Navy Cross takes two capital ships or a
win against three to one; a battle the campaign settles for you earns a commendation at most; the
same medal comes again after two weeks to two months. What the old rules would have promoted you
for still counts (MedalsEarned=0 brings them back).
Global Command Operations, newspapers: "The Allied Watch" for Blue and "Fleet and Shore" for Red,
each in its own voice. The memo about who gets the credit comes twice a war at most, and names
fit 2028 (WorldPress=0 brings the old ones back).
F11, Ground: pick a country first, then the base. A base that changes because of the way the
troops go says so. The window of "Own..." has readable lists and a name for every place.
Global Command Operations, airlift: American depots fly a 777 freighter as well.

MNO 1.2.26 | WHAT CHANGED (Runtime 1.37.0, MNO Ground War 1.0.0)
Global Command Operations, ground missions: F11, Ground. Send battalions by road, rail or air
from a base of yours to a real place, in any part of the world, or drop them in open country.
Lead the battle for it or leave it to the commander. Places with a runway serve as bases
afterwards. Bridges can be struck: troops on that road wait or go round. The enemy does the
same, as often as you set on the page. Roads are drawn on the campaign map. Each GroundWar,
GroundMissions, GroundBattles, GroundMap... line in sest_runtime.ini turns a part off.
Your divisions, on the same page: send a division you have ordered to another port. At another
front it fights there; at a port of yours outside the land war, such as Souda Bay, it becomes up
to six battalions for missions from there (GroundDivisions=0).
Global Command Operations, transport: the airlift flies C-17As, Y-20s, Il-76s, A400Ms and C-130s,
each for the nations that have them, and civil freighters such as the 747-8F beside them, each
with its own load. Divisions sail in roll-on ships, vehicle carriers and ferries
(WorldTransports=0). Smaller landing ships are for sale earlier, and a captain may ask for them
in the Shipyard (WorldLift=0). Running campaigns get both when you load them.
Global Command Operations, satellites: they fly as orbits round the globe instead of flat
lines, with the times they pass over your group along its route and the ships they found. The switch
"Satellite passes" on the map shows or hides them (SpaceView=0 brings back the flat lines).
China has 24 radar and 24 camera satellites instead of 12 (SpaceChinaLooks=12 takes it back).
F11, Situation, action zones: places near you where something is at stake, each with real enemy
ships on their way. Take one and choose how to go in, leave it to others or let it go. You set
how many, how strong and how fast they grow on the page. On in new Calm campaigns, off in
others until you ask for them (WorldZones=0 takes them away).
FAST-FORWARD has two new buttons: Forward a day, and Forward a week with standing orders for
your staff. Both stop when something needs you (WorldSkip=0, WorldWeek=0).
Loadouts you can swap and save. Ships: vertical launchers that are one launcher under several
names take each other's missiles, where the ship has the fire control (LauncherShare=0 turns
this off). Above the launchers in the mission editor, in Task Force campaigns and in Global
Command Operations stands a line to save a ship's loadout under a name and to load it again,
for sister classes too (SavedLoadouts=0). Aircraft: the button "Own..." beside the list of
loadouts on a flight deck, in the mission editor and in Global Command Operations makes a
loadout of your own from what that aircraft already hangs at each place (OwnAircraftLoadouts=0).
Deleted ones stay known to your saves.
Commanders: all 211 portraits are redrawn in one painted style. Sixteen more navies show officers
drawn from photographs of real ones, 39 in all.
Global Command Operations has 51 more forces at sea and in port, from ships and aircraft that
could only be bought before. They need a new campaign. The Task Force shops have more to buy:
San Antonio, Queen Elizabeth, Type 26 and Absalon in Southern Watch and Southern Reach, Type 26,
Absalon and Norway's F-35A in Northern Watch, the Type 052B in Red Line.
Six mods join: R.A.T.S. Radio Net with its male and female voices, the French and Polish
intelligence ships with the sea base Hershel Woody Williams, ICBM silo fields, and Sea Lance
and SUBROC for American submarines. MOD-LIST.txt names them. Load "MNO recommended order"
again after this update: it has 255 entries.
Fixed: F11, Space no longer says that pictures are on their way after they came in, and
F11, Situation writes the names of groups and places with capitals.
Fixed: a division asked for in a Career's Shipyard. The answer names its front instead of your
port, you get the division you asked for and no other nation's, and you can still ask for a ship
while one is on its way (GroundForcesWindows=0).
MNO's code is no longer under the MIT licence: all rights reserved, see DISTRIBUTION-SCOPE.txt.

MNO 1.2.25 | WHAT CHANGED (Runtime 1.36.0)
Global Command Operations, a calmer war: press Pace on the first page until it says Calm, then
start a new game. The clock stops for ships against ships, carriers, landings and large air
battles; your commanders settle the small contacts and may lose aircraft, but never knowingly a
ship. One summary a day, one HQ order at a time, the enemy's large attacks further apart. A
Career that starts with a task force begins with a task group of two or three forces. Campaigns
already begun keep their pace until you change it on F11, Situation (WorldCalm=0 takes the
choice away).
F11, Situation: up to three fights that may come next, from what your side knows. Take one, also
outside your command, or leave it to its commander.
Battles in a calm campaign hold about 15 ships and aircraft a side and have an aim: escort a
convoy, win a surface action, break a raid or a submarine barrier (WorldBattleShapes=0 turns
this off).
F11, Space: each side has the satellites and ground stations of its countries for 2028. What they see
reaches you by rank. You may ask for a look at a place, jam the enemy's, strike his stations, launch
new ones, and shoot satellites down once the war has escalated. Running campaigns get them too
(WorldSpace=0 brings back Dynamic Campaign Mod's one satellite a side).

MNO 1.2.24 | WHAT CHANGED (Runtime 1.35.0)
A strike's missiles in your battles: missiles on the campaign map whose way to their target
passes a battle you fight (within 120 nm of it) fly through that battle as real missiles, yours
and the enemy's. They can be shot down, and if their target stands in the battle they strike it
there. Afterwards the strike on the campaign map is smaller by exactly that. At most 36 missiles
are put into one battle; the rest of a strike is settled on the campaign map as before. Nuclear
and ballistic missiles stay on the campaign map (BattleSalvos=0 turns this off; BattleSalvosNm
and BattleSalvosMax set the distance and the number).
Missiles still in their pallet or box stay on the campaign map until they are let out.
Aircraft that have fired come into your next battle with the weapons they have left, yours and
the enemy's, instead of a whole new loadout. They rearm after landing, from the base's stock
(FlightStores=0 turns this off).
Global Command Operations, base access: a Career that begins at an air base, at a naval
base or in a submarine has its allies' bases closed. Host nations near you ask for help
first; each job done opens a base to you or puts it under your command. A damaged group or
one short of fuel may always enter port. Careers already begun are not changed
(WorldBaseAccess=0 leaves every base open).
New Career starts at eight naval bases; the start page lists them as task forces.
MNO Generated Forces: the four Luzon Strait missions draw Republic of China Armed Forces' Kang Ding
frigates instead of the poorer older model, and all 22 missions draw from the units of today's mods.
Decoy launchers (Nulka) on Hobart, Anzac, Canberra and the modern US destroyers and cruisers open
their lids again. The file for it came with a pack that left the Workshop.
Fixed: in a saved game with the Construction Extension on, the score and results MNO keeps for
Global Command Operations could not be read after a load, and the count began again.

MNO 1.2.23 | WHAT CHANGED (Runtime 1.34.0)
Thirty mods join: merchant, gas-powered and fishing ships, the Royal, French, Italian and
Turkish navies, US landing ships, South Africa, Angola, the Gulf states, Iran and North Korea,
the Mi-28, Boat Deck. MOD-LIST.txt names them. Load "MNO recommended order" again after this
update: it has 249 entries. Global Command Operations sells the ships and aircraft of its
nations in the shipyard, South Africa sails and flies its own forces, and the new merchant
ships sail in the convoys and the world's traffic.
Euromod's Anchorchain Expansion Pack has left the list, because Steam no longer offers it. MNO
runs without it; nuclear explosions are smaller and hull damage and smoke plainer.
Missile pallets (Rapid Dragon and MNO's own) let out their missiles in a battle without that
pack, and share them over the strike plan's targets or the hostile ships or land
targets near the one attacked. Right-click the aircraft to send all of them at one target. PalletRelease=0 and
PalletTargets=0 turn this off.
A citation opened from Global Command Operations' Service Record comes up in front of it
(CitationInFront=0 leaves it where it was).
Fixed: GBU-31 and GBU-32 bombs that fell only from low height are released at every height.
Fixed: the MALD-N decoy is sent out to its full range of 500 nmi. It does not come back, so no
fuel is kept for a landing.
Taiwan's Kang Ding frigates at Zuoying use Republic of China Armed Forces' model. They lose the
2026 refit's Mk 41 cells. A saved game keeps the ships it has.
Strike planner (Ctrl+F8): a problem is told with the unit, the reason and what would mend it,
while you plan and while the plan runs. A pallet of missiles dropped from a transport is timed
by the missiles inside it, not by the pallet's own 40 seconds.
MNO Gallery from a campaign or a menu: the browser opens outside the game, so Steam does not
keep showing Sea Power as running after you quit (GalleryOutside=0 brings back the old way).
Units MNO ships as a copy of another mod's file follow the author's later changes, with MNO's
own lines put on top (StaleCopies=0 keeps MNO's copies as built).
Menu Background 1.4.0: MNO's pictures show from the first loading screen, and a line at the top
tells you when MNO Loader still waits for your Trust.

MNO 1.2.22 | WHAT CHANGED (Runtime 1.33.0)
Task Force campaigns: you choose your commander's face where you make the commander, on the
campaign's start page in the Campaigns menu. In the Commander Setup box, left of the name:
"Choose a face", the face and arrows with a count. It follows the nation you pick; a woman's
face gives a woman's first name while the name is one the game drew. The Service Record says
"Choose a face" too and keeps its arrows for a commander already confirmed
(TaskForcePortraits=0 turns both off).
Five mods join: Republic of China Armed Forces with the two mods it needs (Euromod - Cold War
Dutch Navy Mod, F-16D Block 40 Barak II), Turkish Navy Mod and RORO, Coaster and Dredgers.
Global Command Operations' Taiwan now sails and flies Republic of China Armed Forces' ships,
aircraft and bases (Zuoying, Hualien, Ching Chuan Kang, Pingtung); Golcuk has the Turkish Navy
Mod's frigates, missile boats and Preveze class submarines; China's convoys and the world's
traffic carry the new car carriers and ferries. All of them have prices in F11 and years in
the shipyard. Load "MNO recommended order" again after this update: it has 220 entries.
On the public beta nine of Republic of China Armed Forces' plugins need MNO Loader 1.2.6 to
start; Keel asks you to Trust MNO Loader once more after its update.
When Pop-Out Windows, Group Manager, Contact Log, Combat Cost Tracker, Coordinated Strike
Tool, USS Lexington, Identify Expanded or Topographic Map update, MNO's add-on to that mod
keeps running if the parts it touches are unchanged, instead of switching off until MNO
follows (AuthorNewVersions=0 brings back the old rule).

MNO 1.2.21 | WHAT CHANGED (Runtime 1.32.0)
Fixed: a saved GCO game from before a mod renamed a unit loads again. Load showed the loading
screen and went back to GCO's menu ("this game has no usn_mh-60r_p2"). The save is read with
the unit's new name, and the next save has it.
A unit that its author renames no longer stops GCO from opening. Modern US Navy renamed a
helicopter three times in a week, and each time GCO would not load until MNO was updated. Now
the campaign and its saves are read with the unit's new name, found by its name, and
Player.log says so. A ship is never replaced by another class (UnitRenameGuard=0 turns this
off).
Loading screens follow your nation: while a scenario, a campaign mission, a GCO battle or a
saved game loads, the picture is a real photograph of the forces of the nation you play, from
the MNO Gallery. 411 photographs for 33 nations. The menus, and nations the Gallery has no
photographs of, keep the general set (NationLoadingScreens=0 turns this off).
Global Command Operations, fixed fleet: a new FLEET choice on the start page, off unless you
take it. With it no warship of 1,000 t or more is built during the war, and every ship the
enemy sends out is one he began with: a ship sunk stays sunk.
Strike planner (Ctrl+F8), two faults mended. A ship with two targets for the same weapon: one
launch counted for both orders, the plan said all were away and the second order could no
longer be stopped from the planner. Each round now counts for one order. An aircraft that was
still guiding its weapon turned back to its old route when you added a unit to the next plan,
cleared the plan or took its line out; it now stays until the weapon has arrived. A plan that
is closed and not started no longer asks the game for ranges.
GCO commanders: 23 navies have photographs of real officers (122 in all) in place of their
painted faces, among them the United States, Japan, Australia, the United Kingdom, Russia and
China.
Task Force campaigns: on the Service Record the commander's name no longer breaks into single
letters beside the portrait; the rank now sits under the name, and a very long name is drawn
smaller on one line.
GCO's tutorial: clearer wording in the lessons.
Euromod Modern Dutch Navy's update of 30 December: the De Zeven Provincien class shows her
author's new model again (MNO's rearming copy was the old file), the helicopter lists of the
Dutch frigates follow the author's, and the new Dutch ships are in GCO.
Kirov-class (Pyotr Velikiy Upgrade), rewritten by its author on 31 December: the improved
Kirov that GCO and Southern Watch's Return Passage named is gone, and GCO would not open. MNO
follows her to the author's new Pyotr Velikiy (wp_rkr_pyotr_veliky), in old saves too.

MNO 1.2.20 | WHAT CHANGED (Runtime 1.31.0)
Fixed: aircraft could not drop some mods' guided bombs. An F-15EX with GBU-31s flew over its
target and turned away without releasing, because the bomb's seeker saw only one nautical
mile. Five bombs are mended: the Dingtools GBU-31 and GBU-32, the F-16C mod's GBU-32 and
GBU-31(V)3, and United States Naval Aviation's GBU-31. They release from medium height and a
distance of several miles.
Formation Manager, MNO UI: drag the right edge of a heading to make the formation column
wider, the right edge of a tile to make the tiles wider, and a tile's lower edge for one, two
or three lines. The third line shows the unit's order, fuel, hull and weapons state and EMCON.
Compact now goes round three sizes. At Full a fourth line counts the weapons left by kind and
flags a unit that is empty; the tooltip has the same list. Each unit shows its bearing and
distance from the unit selected on the map. Sort orders the list by name, type, fuel or under
attack (rows can be dragged only in the list's own order), and Find filters by name.
The see-through button now also works in windows moved out with R.A.T.S. Pop-Out Windows, the
Formation Manager among them. WindowSeeThrough=0 takes the button away and leaves every window
solid.
Task Force campaigns: your commander has a face. Pick one of your navy's seven in the Service
Record window before you confirm the commander, or click the picture later to change it.
TaskForcePortraits=0 turns it off.
Super Hornets, Growlers, the RAAF F/A-18F and the F-35C leave the game's light Hornet exhaust
trail. They had the dark, sooty trail of the F-4 Phantom and the Mirage F1.
GCO: the SH-60B that Modern US Navy renamed on 30 December has its year in the unit lists.

MNO 1.2.19 | WHAT CHANGED (Runtime 1.30.0)
Strike planner (Ctrl+F8): pick your ships and aircraft from a list, or right-click one and
choose Add to strike. One plan can hold several targets and shows when each unit fires.
Aircraft in the air that are too far away fly to a launch point, fire on time and go back to
their route. Aircraft still on deck are listed, but you launch them yourself. A unit you add
moves from the list to the plan, so the next one is ready to add; take it out and it comes
back (Already added shows them all). Start begins at once, or choose First order at or Hit at
and set a time: the plan then waits, and you can still change it. A waiting plan is not kept
in a saved game.
The clock of a slow battle at normal speed keeps closer to real time: below 30 frames a second
the game may make two steps in a frame instead of one. Ships and missiles move as before, each
frame takes a little longer. ClockCatchUp=0 turns it off.
A patch of another mod that was made for another game version is taken out when it names
something this game does not have: such a patch fails on every call. Found on 30 December in
the new PLA & PLAN & PLAAF AEP, whose Mod Bomb Physics stopped work in every frame of a battle
on the public beta. The log names each patch taken out. BrokenPatches=0 leaves them in.
Formation Manager: the window can now be stretched sideways, not only up and down.
In MNO UI it follows the map: the unit or formation you select there is highlighted in the
list, and one click in the list selects it on the map (Ctrl+click still picks several).
Every window with a title bar has the Formation Manager's see-through button: Solid, 75, 50 or
25 % (right click goes back). Each kind of window remembers its setting.
Tactical map: hold Shift and drag a box over your missiles in flight (Shift and a click adds
one or takes it out), then right-click a target to retarget them all. Only missiles that can
take a new target do. SalvoSelect=0 turns it off.
F11 in a mission: Compact is now a small panel with each side's total and one amount per
group. Details is the full list with every item, number and price. F11 on the GCO map has the
same look on all six pages: cards, headings that open and close, and Compact and Details for
Combat Costs.
GCO and every Dynamic Campaign Mod campaign: BASES in the bottom bar lists the bases of your
side, with a search box. One click on a name opens the base and brings the map to it. On the
map, clicking a base you have chosen opens it too, without a quick double-click. The tutorial
shows this way now. BaseList=0 turns it off; needs Dynamic Campaign Mod 1.0.7.

MNO 1.2.18 | WHAT CHANGED (Runtime 1.29.0)
F11 and the task force debrief show a price for every ship, aircraft and weapon without any
other mod. Common types have public figures, the rest are rough estimates of MNO's own. If
Combat Cost Tracker runs, its prices still come first.
Right-click a ship that is short of fuel or ammunition and choose Resupply at sea, then pick a
supply ship. The rest follows by itself through [CT] UNREP, and the same menu shows how it goes
and cancels it. Missiles and torpedoes come aboard first; belts for the close-in guns and fuel
take hours, and you can cancel it then.
ResupplyMenu=0 turns it off.
Silos and launchers you build with the Construction Extension follow Global Command Operations'
nuclear rules when that mod's Strategic warfare and Nuclear warfare options are on: locked until
the war escalates, the same costs, and the enemy answers. WorldBuilderNuclear=0 turns it off.
Large battles run smoother: weapons still on their launchers, and a few aircraft and carrier mods,
no longer repeat work that changes nothing. In a battle with about 2,300 such weapons, ten times
speed ran about 15 percent faster. IdleWeapons=0 and ModRepeats=0 turn it off.
118 old copies of other authors' ships have left MNO, so those ships are again as their authors
make them, with every later update.
Super Hornets and Growlers follow the 29 December update of U.S. Navy 2027: the Block III
F/A-18E has all its MNO loadouts again, and the older E and F carry their author's older
missiles. The new SR-71, A-12 and Absalon have F11 prices and are in GCO's buy list.
Fixed: a ship without a waypoint that had dodged another ship or a torpedo kept its rudder over
and sailed in circles. It now sails straight on. SteadyHelm=0 turns this off.
Fixed: showing the range of a very long-range weapon, such as a ballistic missile submarine's,
could nearly freeze the game when the map was zoomed in.

MNO 1.2.17 | WHAT CHANGED (Runtime 1.28.3)
The F-35As of Germany, Norway, the Netherlands, Poland, Denmark, Italy and Japan carry their
missiles again. They stood on another F-35A on Steam than in our tests, so several loadouts
came up empty. They now stand on the Block 4 F-35A of Euromod's Royal Australian Navy mod.
MNO's own missiles show their names instead of file names.
MNO has its own modern US, Chinese and Russian air bases and its own S-500, on the game's
models. The ids are the old ones, so campaigns and saves go on.
Modern Hellenic Air Force: C-130H, C-27J, Erieye and Super Puma in Global Command Operations,
with F11 prices. The squadrons at Tanagra come with a new campaign.
F11 prices for the new units of Royal Navy Expansion, THE REDFOR MOD, Russian Submarines and
German Navy; Russia can buy the Oscar II refit 949AM in Global Command Operations.
On the default game version supply ships can hand over the mods' own weapons, SM-6 and ESSM
among them. Ballistic missiles are no longer handed over at sea.
Right-click a unit and choose Show ranges to put its weapon, radar and sonar ranges on the
tactical map.
F11 in a campaign mission also shows the campaign's costs so far on each side's card, and its
title now says that the rest is this mission. The original Combat Cost Tracker window no longer
flashes up while a mission loads or closes.
Eighteen Spanish and German warships have their measured hull sizes back on the beta.
The battle's tactical map fills in the heaviest sea ice, which stayed dark in the far north.
Nuclear weapons show one of the game's large explosions if Euromod's Anchorchain Expansion
Pack is not installed.

MNO 1.2.16 | WHAT CHANGED (Runtime 1.28.2)
Hotfix 2: a window moved out with R.A.T.S. Pop-Out Windows gets no larger than its monitor.
A tactical map left popped out could grow until the graphics card was full, and loading a
battle or the Encyclopedia then stood still (PopOutSizeLimit=0 turns the limit off).
MNO's Formation Manager layout, the camera compass and the preparation checklist of GCO battles
start again without Contact Log. They had stayed off since 1.2.14, when that mod left the
Required Items (SEST UI Follow-up 1.6.1).
Hotfix 1: R.A.T.S. Pop-Out Windows 2.2.0 of 28 December is reviewed. With the new version
MNO's own pop-out support stayed off, so the F11 cost window and MNO's other windows could not
be popped out into windows of their own. The new R.A.T.S. Rigging 1.1.1 and Sensor Views 0.7.0
need no change.
Missiles on a link of their author's own, such as Euromod's satellite link (Tomahawk Block IV
and V, LRASM C-3, Harpoon Block II+ from aircraft, JSM and others), are left to it from launch
to hit. In 1.2.15 MNO could turn them in the last part of the flight. If another mod guides
every missile itself, MNO's network stays out of its way for that session, and the log names it.
Global Command Operations, first use of nuclear weapons: in a Career, the admiral who commands
the whole theatre can order it on the Nuclear page of F11, in two steps. It releases your side
only and cannot be taken back (NuclearFirstUseRank=4 sets the rank, 0 to 5; 9 = never). The
Theatre Commander's lock stays: locked until the war escalates.
Global Command Operations, strikes on missile sites: ships, submarines and aircraft find the
silos and launchers in range in their strike menus. A strike destroys some of them and closes
the rest for up to 48 hours, a nuclear one for a month. The enemy strikes yours too
(WorldMissileSiteStrikes=0 turns this off).
Global Command Operations, tutorial: two lines on its first page were cut off at the edge.
F11 cost window: the 0.50 inch rounds of the Hellenic Navy cost $5 each, not $4,000.
Fires on the Teide, T2, Kaiser and Pashin tankers, the Kazbek and HMAS Supply burn where they
should amidships.

MNO 1.2.15 | WHAT CHANGED (Runtime 1.27.0)
Global Command Operations, tutorial: "Tutorial" on the first page starts 14 short lessons off
Crete, from the clock and the first battle to an air strike, a landing and the war will. After
the last one the whole war is yours. It has its own saved games. It needs Dynamic Campaign
Mod 1.0.7 (WorldTutorial=0 leaves it out).
Global Command Operations, neutral countries: in a war with your own choice of nations, a
neutral country whose opinion of one side stays at 75 or more for three days joins the war on
that side, with its bases, ships, aircraft and army. You are told three days ahead. The
campaign map loads once when it joins (WorldNeutralsJoin=0 turns this off,
WorldNeutralsJoinAt sets the opinion needed).
Campaign saves after a mod renames a unit: a save of Dynamic Campaign Mod made before the
rename still loads; its old unit names are read as the new ones, and the next save has them
(SaveUnitRenames=0 turns this off; SaveUnitRenames=old>new adds a pair).
A unit renamed by its author and not yet listed: a campaign of Dynamic Campaign Mod that
names a unit the game no longer has is read with the unit's new name, where one unit of the
same name with another last part is new to the campaign (an aircraft), or has one more part,
or is the plain type. So are its saves. Player.log names each one. With more than a few
units missing a mod is off, and nothing is replaced (UnitRenameGuard=0 turns this off).
Loading screens by nation: a mission, a GCO battle or a saved game loads under a photograph
of the nation you play, from the MNO Gallery (Gallery/loading_nations.tsv lists them;
NationLoadingScreens=0 turns this off).
Global Command Operations, the world moves on while you fight: after a battle you play, the
clock, ships, aircraft, missiles, repairs and the enemy are further on by the time it took. A
new contact on the way stops the clock there (WorldMovesOn=0 turns this off).
Global Command Operations, land-based nuclear missiles: American, Russian and Chinese silos
and launchers, locked like the submarines' until the war escalates, then fired from the
Nuclear page of F11 (WorldLandMissiles=0 leaves them out). NuclearRelease=0 keeps every
nuclear missile locked for both sides.
Global Command Operations, ship prices: a ship without weapons costs at least a quarter of
her standard weapons, where most modern hulls cost 1 point. A Career that starts with ships
gets 4,375 points for them instead of 3,500. Ships you own keep their worth
(WorldHullPrices=0 turns this off).
Global Command Operations, fixed fleet: a FLEET choice on the start page, off unless you
take it. With it no warship is built during the war (aircraft, troops and craft under
1,000 t are), and every ship the enemy sends out is one he began with: a ship sunk stays
sunk. A saved game keeps what it began with (WorldFixedFleet=0 takes the choice away;
FixedFleetSmallCraftTons sets the 1,000 t).
Modern missiles with a data link (LRASM, Harpoon Block II+, Tomahawk Block IV and V, SM-6,
AIM-120D, YJ-12, YJ-18, PL-15 and others) follow a target that turns after launch, as long as
a modern ship or aircraft of their side has it on radar or in sight. The enemy's do the same
(NetworkGuidance=0 turns this off).
Canals and straits in battle: order a ship to the other side of one of 12 passages and the
turns through it are set for you. Its formation follows in single file and takes its stations
again behind it (CanalWaypoints=0 turns this off).
World weather map: the weather panel of GCO's campaign map has a new picture, Satellite, with
clouds as from space, rain coloured by its rate, snow and the night side in one. The mission
editor's globe shows it too on the stable Public Beta (WorldWeatherMap=0 turns this off).
Storms that move: where the season has a typhoon or a deep low near, a long scenario can get
one. It brings cloud, wind, sea and rain, the forecast says when it arrives, the tactical map
shows its track, and it moves on (MissionStorms=0 turns this off). In the mission editor
"WX typhoon, 95 kn, moving 320 at 14 kn" or the weather panel's buttons place one.
Canals, bases, ports, cities and the names of the seas on every map: Task Force planning,
Instant Action and briefings show the world as the mission editor does, the editor and GCO
show the canals, and a battle has them with a Layers entry "Bases and places"
(WorldPlaces=canals draws the canals only, 0 nothing).
Global Command Operations, saved games: Continue and Load on the first page have the saves of
every choice of nations (WorldAllSaves=0 turns this off).
Destroyed bases: in every campaign, single mission and GCO battle a line says when an air base,
port, bridge, oil rig or other fixed site is destroyed, or a runway is out, whose it was and its
name. The report at the end lists them (BaseAlerts=0 turns this off).
Messages about a strike on a base open that strike's report, yours and the enemy's.
Decoy missiles such as MALD draw fire and do no damage in battles the campaign settles for
you (DecoyRounds=0 turns this off).
Mission editor: aircraft that were replaced or hidden by their authors are no longer offered
for a hangar. Missions that have one keep it (EditorHangarList=0 turns this off).
Iran flies the P-3F Orion from Bandar Abbas, armed with torpedoes and sonobuoys.
The MNO Gallery button is on the main menu as soon as the game has started.
[CT] UNREP Beta (Workshop 3864104394) is a Required Item now, above the regular [CT] UNREP.

MNO 1.2.14 | WHAT CHANGED (Runtime 1.26.0)
Global Command Operations, sea routes: the Suez, Panama, Kiel and Corinth canals, the
Oresund, the Little Belt, the Kanmon Strait, the Strait of Magellan and the ways into
Severomorsk and Brest are open, for both sides and for supply routes (ShippingCanals=0 keeps
the game's terrain and routes). San Diego reaches Panama directly. A group with a ship too
big for Panama, Kiel or Corinth goes round, and you are told why: no aircraft carrier fits
Panama. Kiel, Corinth and the Kanmon Strait are closed to the enemies of Germany, Greece and
Japan (CanalLimits=0 lets every ship through).
In a battle the canals are about 1 km wide, more than in life, so that ships fit. Ships sail
straight from waypoint to waypoint there. Since 1.2.15 MNO sets the waypoints for you.
Global Command Operations, landings and airlift: amphibious ships of every navy land troops,
and every supply depot with an airfield in reach has transports, also in campaigns you have
already started (WorldLift=0 keeps Dynamic Campaign Mod's own airlift).
Global Command Operations, land war: named reinforcements arrive on their days, you choose
the nation, kind and front of your next free division (not in a Career), American divisions
embark at Norfolk or Puget Sound, and F11 on the campaign map has a Land war page
(WorldLandWar=0 turns this off).
Global Command Operations, unit lists: click CLASS, YEAR, EMPTY or the price to sort ships
and aircraft; the Shipyard sorts by YEAR too. 364 more units show a year (WorldUnitLists=0
turns this off).
Base damage: a runway you put out in a battle you play stands on the front page of the
battle report, its message opens that report, and struck bases are marked on the campaign
map with the hours left (BaseDamage=0 turns this off).
F11 combat costs: a window to click on. A card for each side, buttons for weapons, ships,
aircraft, land units and stores, columns that sort, headings that open and close. It opens
without a Combat Cost Tracker too, or with a version of it MNO does not know. The prices
come from the tracker in the Euromod Anchorchain Expansion Pack; the separate Combat Cost
Tracker item is not needed any more.
Missiles dropped in pallets in GCO (Rapid Dragon and MNO's own boxes) cross the campaign map
at their own speed instead of 85 knots, and every missile in a box counts (PalletStrikes=0
turns this off). Missiles in flight on the campaign map fly on by the time your battle took
(SalvosFlyOn=0 turns this off).
SAM sites have less chance against stealth aircraft in GCO's strikes on the campaign map, on
both sides (StealthStrikes=0 turns this off), and a report of aircraft lost at their firing
point says so: "before they could fire their missiles" (StrikeWording=0 turns this off).
Aircraft groups on the map: zoomed out, a formation's aircraft share their leader's symbol
with a count. The entry is under Layers and waits while Group Manager runs
(AircraftGrouping, AircraftGroupingPixels).
MNO Gallery while planning: the campaign's Encyclopedia entry, a button on the menus before
a battle and Ctrl+F1 open it in your browser, on the other screen if you have two.
Shift+click on the campaign's entry opens the game's own encyclopedia (GalleryLink,
GalleryKey, GalleryScreen).
Mod Profiles: "MNO recommended order" shows the MNO version behind it, and a profile left by
an older MNO is marked as outdated when loading it would switch off mods that joined since.
MNO never changes or deletes a profile by itself.

MNO 1.2.13 | WHAT CHANGED (Runtime 1.25.0)
Contacts window (Ctrl+F6): every contact in one list. Sort by any column, filter, see the
details and which of your units can reach a contact (ContactsWindow). Strike planner
(Ctrl+F8): weapons of several units arrive at one contact together or in turn
(StrikePlanner). Map layers under Layers: weapon reach, radar reach, contact age and closest
approach, all off at first (MapTools). Each stays off while Contact Log, Coordinated Strike
Tool or Better TacMap runs; 0 turns it off, 2 keeps it on beside the other mod.
Formation Manager: the title-bar button also offers MNO UI, a compact layout with drag and
drop to join, split and merge formations and a see-through background.
Mouse wheel in menus: a list with nothing to scroll no longer stops the page around it, and a
notch moves about three rows instead of one and a half (MenuWheel=0 turns this off,
MenuWheelStep sets the step).
After action report: a win no longer lists "Lose none of the ships" as In Progress.
[CT] UNREP Beta (Workshop 3864104394) takes over replenishment like the regular item.

MNO 1.2.12 | WHAT CHANGED (Runtime 1.23.0)
Mission editor: the map shows the sea ice of the mission's date and the weather. Zoomed out
you see typical weather for that date around the world, zoomed in the mission's own weather.
A small panel at the map's lower left turns each layer on or off and steps the hour. It also
adds rain, storms, fog or snow where you click, and sets each zone's size, course and speed
(EditorWeatherMap=0 turns this off). It needs the stable Public Beta.
R.A.T.S. Pop-Out Windows 2.1.1 and Topographic Map 1.8.2: MNO's pop-outs for F11, Strike F8,
Group Manager and Contacts and MNO's style for the map work again.
GCO commanders: 308 painted portraits, seven for each of 44 nations. Singapore has its own
seven, and 28 others are redone.
F11: prices for the Spanish Navy's HA-200 and HA-220.

MNO 1.2.11 | WHAT CHANGED (Runtime 1.22.1)
F11 battle costs: the Euromod Anchorchain Expansion Pack now brings its own copy of Combat
Cost Tracker. MNO's F11 window works with that copy, with the separate Combat Cost Tracker
item, or with both. With both, one counts and the other stays quiet, so F11 opens one window.
Expanded Ground Forces and the Construction Extension are Required Items now. The Shipyard's
Ground card shows the front and the nation of each division, nations have their names of
2028, and the campaign no longer starts with a row of "Enemy spotted" messages for places
the Construction Extension has put on the map.

MNO 1.2.10 | WHAT CHANGED (Runtime 1.22.0)
Nuclear weapons in battle: every nuclear round, from the ICBMs to the older missiles and
bombs, now has one rule for its blast. Damage weakens with distance from the centre, where
the game gave every ship in reach the full force (NuclearBlast=0 turns this off).
Global Command Operations: nuclear missiles are locked for both sides at first. They are
released when a side is losing badly or is hit first. Using them costs score and the
goodwill of neutral countries, and the enemy answers. The orders menu shows the lock and
F11 shows both sides (WorldNuclear=0 turns this off).
GCO commanders: 294 painted portraits for 43 nations beside Dynamic Campaign Mod's own, and
women officers with fitting names. Groups that sail borrowed hulls now have officers of
their own navy.
Singapore is a nation of GCO, the 44th you can put on Blue, Red or neutral.
Optional land add-ons with Dynamic Campaign Mod 1.0.7: the Shipyard's Request button and
"Your divisions" work again with Expanded Ground Forces (GroundForcesWindows=0 leaves its
windows alone), and MNO Loader 1.2.3 mends the Construction Extension's windows.
B-21 Raider: B21LightsOff=1 lets it fly with its position lights and beacons dark. It is
off (0) as MNO ships it.

MNO 1.2.9 | WHAT CHANGED (Runtime 1.20.0)
Global Command Operations, land war: four fronts from the first day (Korea, High North,
Karelia and Baltic) with 158 divisions of 17 armies, and more fronts in Taiwan, Hokkaido and
the Nansei Islands when troops land there. It needs a new campaign with new rules. A campaign
saved with an older MNO loads and runs on; its new fronts start with garrisons and fill
with reinforcements (WorldLand=0 leaves the land map with GCO's own sides).
"Choose nations" on the start window: put each of 43 nations on Blue or Red, or leave it
neutral. Bases, fleets, the land war and the campaign's stories follow. Saves are kept
apart for each line-up (WorldNationSides=0 turns it off).
Campaign score: F11 on the campaign map shows points for raids, deliveries and battles, and
what neutral countries think of each side. Enemy supply ships taken over or abandoned count
more than sunk ones: when you leave a battle, a supply ship with no fit escort within 20 nm
and one of your warships within 2 nm is taken over, one that is crippled and stopped is
abandoned (WorldScore=0 turns the score off).
Battles in a Career: friendly forces outside your command are yours to order, unless they
are on a planned task (WorldBattleCommand=0 turns it off).
The Bosporus and the Dardanelles are open on the map and in battle, and campaign ships
follow the channel (TurkishStraits=0 keeps the game's terrain).
Frame rate, stable public beta: in battles with many units the game worked out the reach of
the same missiles again and again. MNO now uses an answer again for a moment (RangeMemo=0
turns it off).
Default public version: MNO's F11 window, the Formation Manager's ground and base buttons,
the preparation window and the other interface changes start there too.
The start map no longer sticks after a quick drag, and F11 works on the campaign map before
the first battle.

MNO 1.2.8 | WHAT CHANGED (Runtime 1.19.0)
Global Command Operations, new campaign: you can choose Blue or Red again with Dynamic
Campaign Mod 1.0.7, as Theatre Commander or in a career. The map in section 1 moves (drag),
zooms (mouse wheel) and goes back (right-click), and section 2 says in a line what each
strength and flaw tells about your officer. They are for the story only
(WorldSideChoice=0 and WorldStartPages=0 turn these off).
Campaign missions: the Air Ops button on the mission's card now lists the aircraft the
mission gives your airfields, so flights can be armed and ready when the mission starts.
It offers only loadouts the airfield has weapons for. Ready nothing and the mission starts
as it always did (AirfieldPreparation=0 turns it off).
Landing gear: the MQ-25 Stingray mod also turned the wheels of other aircraft whose parts
have the same names, such as the F-15EX, F-15E, F-104 and JAS 39. On an F-15EX they
circled the leg while taxiing and could stand out of the bay after take-off. The mod now
turns the Stingray's wheels only (StingrayWheelsOnly=0 leaves it as it ships).
Main menu: when MNO Loader did not finish during a start of the game, a box says so. Start
the game again then (LoaderCheck=0 turns the box off).

MNO 1.2.7 | WHAT CHANGED (Runtime 1.18.0)
Weather in the mission editor: a map symbol whose label starts with WX plays as moving
weather. Draw a circle, oval, box, polygon or line and label it, for example
"WX thunderstorm moving 070 at 15 kn" or "WX fog stays". "WX detailed" gives the mission
moving weather made for its day, "WX historical" uses a weather data set, "WX single" keeps the game's
one weather. Missions without a WX symbol play as before (PlacedWeather=0 turns it off).
Placed weather shows on the tactical map from the start; Map Layers > Mission weather hides it.
Map Layers: with several mods' layers added, the list ran off the bottom of the screen and its
last entries could not be reached. A menu taller than the window is now drawn smaller to fit.
Infrared missile seekers: rain, snow, fog and cloud on the line to the target shorten the
range at which the seeker locks, on the stable public beta. An AGM-158C with the infrared
seeker locks at about 4 nm in steady rain instead of 25 (InfraredSeekerWeather=0 turns it off).
Sonar: rain adds to the sea's noise, and each sonar hears the sea state where it is
(SonarWeatherNoise=0 turns it off).
New versions of Dynamic Campaign Mod: an update of that mod no longer switches off all of
MNO's additions to Global Command Operations until MNO follows. Each addition now checks
the parts of Dynamic Campaign Mod it uses: it keeps running when they are unchanged, and
only an addition that no longer fits stands down, with the reason in the log
(DcmNewVersions=0 brings back the old rule). On the stable public beta the campaign map
can still miss its task groups after such an update until MNO Loader is updated too.
New versions of other mods MNO adds to (Pop-Out Windows, Group Manager, Contact Log,
Combat Cost Tracker, Coordinated Strike Tool, USS Lexington, Identify Expanded, Topographic
Map): the same rule. An update of one of them used to switch MNO's add-on to it off until
MNO followed. Now the add-on keeps running when the parts of that mod it touches are
unchanged; when they changed, that one add-on stands down with the reason in the log and
the mod runs as its author made it (AuthorNewVersions=0 brings back the old rule).
Units MNO ships as a copy of another mod's file (189 of them: the author's file with MNO's
lines put in, such as a supply ship's stores or a repaired ammunition name): when the author
later changes such a unit, MNO's old copy used to hide the change until an MNO update. Now
the author's new file is used and MNO's own lines are put on top of it. Player.log names
each unit this happens to (StaleCopies=0 keeps MNO's copies as built).
Mod Manager: MNO lists its own load order under Mod Profiles as "MNO recommended order".
Press Load, then Accept; nothing to paste into usersettings.ini. It always holds the list
of the MNO you have installed, and your own profiles stay as they are (LoadOrderOffer=0
turns it off).
Frame rate: with R.A.T.S. Topographic Map loaded, the game searched every ticked mod's
folder on disk for one height file in every frame. MNO now has it look only in the
folders that hold terrain files; the file it finds is the same (TerrainLookup=0 turns
it off).

MNO 1.2.6 | WHAT CHANGED (Runtime 1.17.1)
Dynamic Campaign Mod 1.0.7 (24 December 2026): MNO's additions to Global Command
Operations run on it again: weather, storms and sea ice on the campaign map, restationing
by Fly Out, the commanders and their names, the battle briefing, pilot rest for crewed
squadrons only and the rest. On 1.0.7 the sea-ice speed note is written into its new
fleet list. Two additions stand down on 1.0.7 and say so in the log, because it rebuilt
the pages they belonged to: the Blue or Red side choice (a new GCO career starts on the
Blue side) and MNO's labels on the old start chart (its new Start page draws its own
map). Both still run on 1.0.4 to 1.0.6.
On the stable public beta, MNO Loader 1.2.1 is needed as well: without it Dynamic
Campaign Mod 1.0.7 cannot draw task groups on the campaign map.

MNO 1.2.5 | WHAT CHANGED (Runtime 1.17.0)
Combat costs (F11): the Player and Enemy headings are set like the totals, and every
lost ship, submarine, aircraft and land unit is listed by type under its side with the
number lost, the unit price and the line total.
GCO pilot rest: the memorandum "The pilots are worn out" no longer comes for a squadron
of uncrewed aircraft (sest_runtime.ini [Runtime] PilotRestCrewedOnly=0 brings it back).
AGM-158C LRASM with the infrared seeker (four rounds from other mods): the seeker now
switches on 25 nm from the aim point, sees 25 nm and looks 45 degrees wide, so a salvo
fired from long range still finds a group that turned after launch. The figures are
estimates; each is named in its SEST Stat Fixes file.

MNO 1.2.4 | WHAT CHANGED (Runtime 1.16.0)
Sea ice in battles: the ice is one level sheet at the sea's level with plates, cracks
and snow drift drawn on it, and the sea is cut away under it to its drawn edge. This
answers the tiled look and the water washing over the ice in a seaway. sest_runtime.ini
[Runtime] SeaIceLevelSheet, SeaIceClipTexels and SeaIceClipErode each bring back the
1.2.3 behaviour for their part; SeaIceSurface=0 gives plain white ice.
Mission editor: the globe draws with the topographic map (with R.A.T.S. Topographic Map
loaded), and place names come in by zoom instead of lying over each other with the whole
globe in view (EditorPlacesByZoom=0 turns it off, =added thins only MNO's places).
Map cursor: MNO's sea ice, weather and storm texts share one box, which stands clear of
Topographic Map's own box and of Dynamic Campaign Mod's weather readout
(MapReadoutsApart=0 turns it off).
Generated forces: scenarios made with the game's own random generation and MNO's
mission editor marks draw their units from MNO's rules for each side and role
(GeneratedForces=0 turns it off).

MNO 1.2.3 | WHAT CHANGED (Runtime 1.15.0)
Global Command Operations starts on the default public game version again. Its
purchase list named the E-3C, which only the stable public beta has. The E-3A and
E-3G remain on sale.
GCO is now the one dynamic campaign. GCO: Northern Flank 2028 and GCO: Northern Sea
Route 2028 are removed, and a career saved in either of them no longer opens. Their
Arctic bases and forces are in GCO, and the Arctic war is told as a standard campaign,
Northern Watch, under Campaigns.
GCO land forces: base garrisons, air defence and troops ashore now use each nation's
own equipment where the mod list has it (33 of 38 nations).
Weather: the Intel screen now gets one short METOC brief per game hour instead of a
post for every forecast step. New fog, thunderstorms and sea state 6 still warn at once.
A forecast that changes inside the hour is held and goes out with the next brief.
sest_runtime.ini [Runtime] MetocIntel=all brings back every post, MetocIntel=0 none.
Weather data sets: files in LocalLow\Triassic Games\Sea Power\SEST\weather-grids play
weather that differs by place and changes by the hour (WeatherGrids=0 turns it off).
A weather data set plays in missions that set no weather on a timer of their own;
missions with scripted weather, which includes most MNO campaign missions, keep their
own weather and forecast unless LiveWeather=force is set in sest_runtime.ini. Data sets
do not play in GCO battles. In GCO battles on the stable public beta, sensors read the
weather where each check happens (BattleZoneSensors=0 turns it off).
Contacts: the window closes when you leave a mission and no longer shows over the menus
or the campaign map. Open it again in the next mission with its button.
F11 in a mission (stable public beta): MNO's cost window now opens as a compact panel at
the right edge, in MNO's wording: each side's total, then one line each for weapons
expended, ships and submarines, aircraft, land units and stores lost. Its Details button
opens the full MNO window with every category and item; Compact goes back. Each view
keeps its own place and size, and MNO remembers which one you used last. A window you
popped out with Pop-Out Windows stays where that mod keeps it. Campaign and GCO totals
still open in the full window.
Combat Cost Tracker 0.8.1 (21 Dec) is accepted. With a tracker version MNO has not
reviewed, F11 keeps the tracker's own panel and Shift+F11 opens MNO's details in a
separate window. That window reads the price lists once each time it opens, so it no
longer slows the game while it is open.
Formation Manager (stable public beta): two new buttons beside Group Manager's four
filters, Ground units and Bases and installations. Left click shows or hides those rows.
Right click shows only them; right click again shows everything else. Air bases, ports,
installations, bridges and oil rigs count as bases; mobile units, AAA, SAM, missile
sites and radars as ground units. The Layers entry Group Manager - Ground units still
switches all land rows at once, on both game versions. Its shortcut is now Ctrl + Alt + G:
Ctrl + Shift + G, the key of 1.2.2, is the glass mode key of Pop-Out Windows 2.1.
Mission editor (EditorModernDate, EditorWorldPlaces in sest_runtime.ini, both on):
a new mission starts on today's date at 10:00 instead of 26 June 1985, and the
year list runs to 2040. A mission you open keeps its own date. The editor's map
also shows the game's other lists of places (Oceania, Asia's ports, Russia, the
US coasts) and MNO's lists in plugins/editor-places: the world campaigns' naval
and air bases, key cities, straits and other strategic points, and the world's
capitals, cities of a million people, ports and major airports (Natural Earth,
public domain). Only the map changes; a mission made here opens without MNO.
Set either to 0 for the game's own behaviour, or name the lists to show.
Supply ships (UnitRules, on): a launcher with ammunition, no magazine and no
reload setting of its own can be reloaded alongside a supply ship, on every
ship from any mod. The game's own ships keep the developers' settings. MNO no
longer ships copies of other authors' hull files for this where a small patch
does the same, so those authors' updates reach you.

MNO 1.2.2 and later | MAP AND STORES CONTROLS
Ctrl + Shift + D / N / A selects stock Light / Dark / Auto across stock map contexts.
Ctrl + Alt + D / N / A selects Topographic Map day / night / follow stock.
A pinned topographic choice is saved locally. The layer must be enabled.
Ctrl + Alt + G toggles land rows after opening Group Manager (Ctrl + Shift + G in
1.2.2, changed in 1.2.3 because Pop-Out Windows uses that key). The same switch
is in tactical Layers under Group Manager - Ground units. It affects top-level
land entries only. Ship, submarine, aircraft and helicopter filters are unchanged.
From 1.2.3 the Formation Manager's Ground units and Bases buttons follow it.
Mission weather starts hidden. Use Layers to opt into the weather detail.
When ship stores support a native information command, hover over the weapon name
and click the underlined text. This never issues a quantity or purchase command.

SEST Runtime 1.15.0 (Modern Naval Operations)

MNO 1.2 supports Sea Power 0.9.3 on Windows, default 261116 and stable public beta 261216b. Keel starts the plugins through MNO Loader. Check Keel's report for the installed versions. With RequireReviewedBuild=1 the Runtime stays off on an unreviewed build.

Only the stable public beta supports weather along sensor sight lines, topography on planning maps and F11 campaign totals. Both builds show moving weather in supported missions. On default, sensors use weather at the camera.

Startup correction: native cost-window templates, input hooks and the pop-out bridge wait until the game's Noesis UI is initialized and a loaded game view is attached. No native UI setup runs from the early mod-assembly loading callback. The original tracker remains available until the replacement is ready.

F11: CUMULATIVE COMBAT COSTS
- Mission headings are bold with separators; side totals are larger with subtle colour accents. Pricing information, breakdowns and native completion dates have smaller secondary styles. Labels accompany every colour cue.
- In a mission: read-only USD category totals, quantities and cost details.
- From Runtime 1.15.0 the mission window opens as a compact panel: side totals and one line per kind of cost. Details opens every category and item; Compact goes back. Each view keeps its own place and size.
- Stable beta only, between missions in a Task Force campaign: cumulative totals and every completed mission, with authored mission labels and native completion dates.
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
- Contact Log's default F6 window key clashes with Topographic Map's F6, and its F8 diagnostic probe with Coordinated Strike Tool's F8 planner. An earlier MNO SETUP may already have unbound both; 1.2 leaves them as they are.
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

Pilot rest memos for crewed squadrons only
- Dynamic Campaign Mod sends a decision memo, "The pilots are worn out", when a squadron at one of your fields has flown three missions in a day: rest the squadron, rest two pilots or keep flying. MNO leaves that memo out for a squadron whose main aircraft type is uncrewed (an MQ-25 Stingray, MQ-28 Ghost Bat or MQ-9 squadron, for example). Crewed squadrons get it as before, with Dynamic Campaign Mod's own text and choices.
- MNO tells an uncrewed type by its unit id, its name and its type line: a word for it (UAV, UCAV, CCA, drone, unmanned...), a designation that says so (MQ-, RQ-, XQ-, FQ-, QF-; WZ-, GJ-, BZK-, WJ-) or a name only uncrewed aircraft carry (Reaper, Global Hawk, Bayraktar...). No list of units is kept, so aircraft from any mod are covered in any Dynamic Campaign Mod campaign. Player.log says once per squadron when a memo is left out.
- Reviewed Dynamic Campaign Mod images only. Otherwise, or with sest_runtime.ini [Runtime] PilotRestCrewedOnly=0, the memo comes for any squadron. If a type is told wrong, name its unit id in UncrewedAircraft or CrewedAircraft there.

Running with [CT] UNREP (AGM-114, Workshop 3817593145; Runtime 1.10.2) or [CT] UNREP Beta (3864104394; since MNO 1.2.13)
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

Topographic Map on planning maps (stable beta only)
- R.A.T.S. Topographic Map drew only in battles, so the campaign's Task Force map, Dynamic Campaign Mod's campaign map (GCO) and the Instant Action setup showed plain terrain. MNO now runs it there too, with the same on/off, look, menu, legend and cursor height as in battle; a change made there carries into the battle and back. Dynamic Campaign Mod's fog of war, weather and fleet areas stay drawn above the topographic colours. Topographic Map's and DCM's files are untouched.
- sest_runtime.ini [Runtime] TopoCampaignMap=0 keeps Topographic Map to battles, as it ships.

Weather that differs across the map (Runtime 1.14.0)
- In missions (not Dynamic Campaign Mod battles), the mission's timed weather now crosses the map as a front moving with the wind, with showers, thunderstorms and fog banks drifting across the sea. The weather you see and feel is the weather where the camera is, and a change arrives about when the Intel forecast said.
- On the stable beta, sensors see the weather along each line of sight: visual and infrared detection drop through rain, cloud and fog between two units, and radar fades in heavy rain, so a ship can hide behind a squall and find it again when the storm moves on.
- Mission weather starts hidden, except in a mission with a weather data set or weather placed in the editor. Enable it in Layers for a thin front line and hover details. Weather effects continue while hidden.
- sest_runtime.ini [Runtime] MissionWeather=0 brings back the game's one map-wide weather; MissionWeatherMapLayer=0 leaves out the map layer.

Friendly forces in Global Command Operations battles
- In a Career, ships, aircraft and air bases of your side outside your own command used to fight under Dynamic Campaign Mod's battle AI, and their losses could turn your battle into a defeat. They are now yours to command in the battle, unless they are on a planned task: a convoy or its escort, a landing, a planned strike, support of a land front, supply, an airlift or a move to another base. The Deploy tab names those that stay under their own commanders, and why. After the battle every force is back under its own commander.
- Losses of a force on a planned task still count for your side in the battle report, as Dynamic Campaign Mod scores them. Its own option "Command every ally yourself" (Options, Battles) gives you those forces too.
- sest_runtime.ini [Runtime] WorldBattleCommand=0 brings back Dynamic Campaign Mod's own rule.

Startup timing
- Look for "start took" in Player.log to measure the Runtime. Keel's cache contains mno-timing.txt for MNO Loader preparation. Compare runs with the same game build and mod profile.

Other retained corrections
- Compact debrief: mission and campaign cost totals; complete detail through F11.
- Destroyed launch-snapshot hull rows missing from the native debrief.
- Raw ammunition/inventory accounting, including ships, submarines, aircraft and land units; unknown quantities/prices remain marked. No crew, fuel burn, repair or survivor-damage estimates.
- RGM/UGM-109E5a land-clearance correction, with the native terminal profile.
- Native debrief times are unchanged.

Mods made for a newer game version
1.2 changes no author's _info.ini or compatibility declaration. The game names mods that declare a newer or older version at start; choose Ignore to play with them. [CT] UNREP and Controls & Settings, Required Items from 1.2, declare 0.9.3-261116, so the beta names them too. This does not claim every REDFOR unit has been playtested.

Settings: plugins/sest_runtime.ini. Set an individual option to 0 and restart to disable that SEST correction. This plugin changes no key bindings; SEST UI Follow-up's Quick Load move is described in plugins/README.txt.
