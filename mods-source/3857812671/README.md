# Boat Deck

Launch and recover boats and submarines from ships in **Sea Power**, in a tab next to the flight deck. Choose the boats of each ship, and what they carry, in the mission editor. The game's own landing ships carry their landing craft.

## For players

- Needs a mod loader that runs Anchor Chain plugins (Keel or Anchor Chain).
- Select a ship that carries boats and open its **Unit Status** window: the **Boat Deck** tab is next to Flight Deck. Or right-click the ship and choose **Boat Deck**.
- Pick a boat type and a number, then press **Launch**. The ship must be slow enough, in deep enough water, with the launch area clear. The list under **Dock work** says what it is waiting for.
- If a boat can carry different things, choose its **Load** first. It applies to the next boats you launch.
- **Recover** calls a boat back and takes it aboard when it arrives. **Recover all** does this for every boat in the water. You do not need to steer it, and it does not shy away from its own ship: the boat heads for where the ship will be, runs at full speed while far away, slows to the ship's speed as it closes and keeps station beside its place until it is taken aboard. Keep the ship below the deck's speed limit so the boat can catch up. The boat steers straight for the ship, so it does not go around land or other ships on the way. A recovered boat needs some time in service before it can go out again.
- Remaining boats and service times are kept in saved games. Dock work is not: after loading, boats waiting for launch are back on board and ready, and boats on their way back need a new **Recover** order.
- **Mission editor:** select a ship with boats and press **Open boat deck**, below the flight deck button. Tick **Custom boats** and choose how many of each type it carries, as far as the deck has room, and their load. The choice is saved in the mission file. Players without this mod can still open the mission.
- Computer-controlled ships do not launch boats by themselves.
- A recovered boat comes back fully armed and repaired after its service time. Ammunition used and damage taken are not tracked.

### Landing craft

| Ship | Landing craft | How they are launched |
|---|---|---|
| Tarawa class | 7 LCM-8 | from the well deck |
| Austin class | 4 LCM-8 and 3 LCVP | from the well deck; by crane |
| Charleston class | 4 LCM-8 | by the ship's booms |
| Newport class | 3 LCVP | from davits |
| Fearless class | 4 LCVP | from davits |
| Yukan class | 2 LCVP | from davits |

| Craft | Loads | Speed |
|---|---|---|
| LCM-8 | a main battle tank, two armoured personnel carriers, a self-propelled howitzer, a truck and a light vehicle, supplies, up to 200 troops, or empty | 12 kn |
| LCVP | up to 36 troops, a light vehicle, or empty | 12 kn |
| LCVP (Royal Navy) | up to 35 troops, or empty | 15 kn |

- Only craft that the game itself has are used. Larger ones such as the LCU, the hovercraft LCAC and the Soviet landing craft are not in the game, so ships that carried those have fewer craft here, or no boat deck.
- Yukan uses the American LCVP, as there is no Chinese one.
- **Troops are real:** if a mission has put troops aboard a ship, a boat launched with the load Troops takes as many as it can hold, and brings them back when it is recovered. Missions count them aboard the boat, as they do with helicopters.
- **Vehicles and supplies are for show:** you see them in the craft, but the game has no way to unload them on a beach. There is no limit on how many loads a ship has.
- The craft can also be placed on their own in the mission editor, with a load.
- On Newport, Fearless, Yukan and Austin you see the LCVPs swung out or craned over the side and lowered into the water, and lifted back the same way. On Newport the boats pass through the davit arms, which are part of the ship model and cannot move.
- On Tarawa and Austin you see each LCM-8 come out of the well deck through the stern, or go back in. The stern gates are part of the ship models and do not open, so the craft pass through them.
- Launch times are estimates.

### Other ships

The mod works with any ship that has a `[BoatDeck]` section (below). Ships that carry boats as "drop tank" stores get the tab without any change to their files: launching only, no recovery, and their boats are changed in the stores editor as before.

If a game update changes the Unit Status window too much, the mod uses a simple window of its own instead, with a small button you can drag.

## For ship makers: a text section, no code

Add this to your ship's file in `vessels/`. Players without Boat Deck are not affected; the game ignores the section.

```ini
[BoatDeck]
Boat1=my_patrol_boat
Boat1_Count=2
```

**Ready-made examples** are in `examples/`, each one commented line by line, to copy and fill in:

| File | Shows |
|---|---|
| `add_boats_to_another_mods_ship.txt` | boats for a ship from another mod, with every optional key listed |
| `boat_on_davits_ship_file.txt` + `boat_on_davits_animations.txt` | stowed boats that are swung out and lowered, and lifted back |
| `well_deck_ship_file.txt` + `well_deck_animations.txt` | a landing craft that drives out of a well deck and back in |
| `CodeModExample.cs.txt` | the C# events, hooks and orders for code mods |

That is a complete, working deck. `Boat1` is the file name, without `.ini`, of any ship or submarine in `vessels/`. It can come from another mod, as long as that mod is enabled. The game file's own `UnitType` decides whether it is launched as a boat or a submarine.

### All keys

For the whole deck:

| Key | Default | Meaning |
|---|---|---|
| `MaxSpeed` | 10 | Highest ship speed for launching and recovering, knots |
| `LaunchTime` | 120 | Seconds per launch |
| `RecoveryTime` | 180 | Seconds per recovery |
| `TurnaroundTime` | 600 | Seconds in service after a recovery; 0 for none |
| `CanRecover` | True | False for boats that cannot come back |
| `RecoveryRange` | 0.3 | How close a boat must be, nautical miles from the centre of the ship |
| `Rendezvous` | True | Boats that are called back steer themselves to their meeting point beside the ship. False: they are sent once to the launch point, as before 1.4. See **Rendezvous** |
| `AlongsideDistance` | 60 | Metres from its meeting point within which a boat is alongside. Boats lifted aboard by an animation must be this close. Within three times this distance a returning boat matches the ship's speed |
| `RendezvousSpeed` | the boat's top speed | Highest speed of returning boats, knots |
| `RendezvousAvoidance` | False | False: while a boat steers for the ship, the game's collision avoidance does not turn the boat away from its ship or from other boats returning to it, nor the ship away from them. Other ships are still avoided. True: the game's normal avoidance |
| `Space` | the normal boats | Room for boats, counted in places. Set it higher than the normal boats need if players may add more in the mission editor |
| `SimultaneousLaunches` | 1 | How many jobs are worked on at once |
| `LaunchTelegraph` | 1 | Engine setting of a new boat (0 is stop) |
| `LaunchPoint1`, `LaunchPoint2`, ... | just astern | Where boats appear: `x,y,z` in model units, like weapon positions. The height is ignored |
| `LaunchPoint1_Heading`, ... | 180 | Direction of the new boat relative to the ship: 180 is astern, 90 starboard |
| `LaunchPoint1_Area` | none | `width,length` in metres: boats appear at a free place in this area around the point, lined up with the ship. See **Where boats appear** |
| `LaunchPoint1_LaunchAnimation`, `LaunchPoint1_RecoveryAnimation` | none | Animation of the ship for each launch or recovery at this point, such as a crane or a ramp. See **Animations** |
| `OpenAnimation`, `CloseAnimation` | none | Animations of the ship, played before the first job and 20 seconds after the last one, such as a stern gate |
| `AnimationFiles` | none | Animation files that Boat Deck adds to the ship itself, without `.ini`, separated by commas. Use it rather than the ship's `[Animations]` section when you add boats to someone else's ship. See **Animations** |
| `ReplaceStores` | True | Removes drop-tank boats from the ship so they are not there twice. See below |

For each boat type (`Boat1`, `Boat2`, ... without gaps):

| Key | Default | Meaning |
|---|---|---|
| `Boat1` | | File name of the ship or submarine |
| `Boat1_Count` | 1 | How many are normally carried. With 0 the type is only offered in the mission editor |
| `Boat1_Space` | 1 | Places one boat takes. Give a large boat 2 and it replaces two small ones |
| `Boat1_Max` | what fits | The most boats of this type |
| `Boat1_Name` | the unit's name | Name shown in the window |
| `Boat1_Loadout` | Default | Loadout of the boat. If it has several loads, the one that is chosen at first |
| `Boat1_Loads` | all loadouts of the boat | What players can choose from, separated by commas. See **Loads** below |
| `Boat1_LoadNames` | the game's names | Names for these loads, in the same order, separated by commas |
| `Boat1_Variant` | Default | Variant from the unit's `_variants` file, such as `Variant2`. With a list (`Variant1,Variant2`) each boat takes the first one not already in the water, so boats get different names |
| `Boat1_Parts` | none | Parts of the ship model that show stowed boats, separated by commas. They disappear from the end of the list as boats leave. A boat made of several parts is written with plus signs: `hull1+mast1,hull2+mast2`. Cargo slots are named `CargoSlot1`, `CargoSlot2` and so on. If players can choose more boats than normal, list parts for those too and hide the extra ones for players without this mod with the game's own `<Loadout>_SubModelsToHide` key in `[WeaponSystems]` |
| `Boat1_FullParts` | none | Parts that show all boats together in one model. They are shown while there are at least as many boats aboard as `Boat1_Parts` lists, and the single parts after that. Give the single parts `IsVisible=False`, so that players without this mod do not see both |
| `Boat1_LaunchPoint` | all, taking turns | Number of the launch point this type uses, or several: `1,3` |
| `Boat1_LaunchAnimations` | none | Animations of the ship that take each stowed boat into the water, one per entry of `Boat1_Parts`, in the same order. The boat appears where the animation leaves it. See **Animations** |
| `Boat1_RecoveryAnimations` | none | The same for lifting boats back aboard |
| `Boat1_ShowParts` | Aboard | `Aboard`: the parts show the boats on board. `Moving`: the parts are only seen while an animation moves them, for craft that cannot be seen when stowed, such as in a well deck. Each part is then a lane that one boat at a time goes through |
| `Boat1_SpawnHeading` | 0 | Degrees added to the part's heading when the real boat appears at the end of a launch animation, for models that face the other way |
| `Boat1_FloodWellDeck` | False | True for craft that leave from a well deck: with the mod Euromod Well Deck installed, the dock is flooded first, as with its **Flood Well Deck** menu entry. See **Flooding the well deck** |
| `Boat1_MeetingPoint` | the launch point | Where returning boats of this type meet the ship, `x,y,z` in model units. A recovery animation's first position comes before this |
| `Boat1_LaunchTime`, `Boat1_RecoveryTime`, `Boat1_TurnaroundTime` | the deck's | Times for this type only |

One model unit is 67.2 metres, so metres × 0.01488 gives model units. Keep launch points clear of the hull.

### Where boats appear

Without launch points, boats appear just astern. With `LaunchPoint1`, `LaunchPoint2`, ... they appear there, taking turns. Each launch waits until no other ship is in the way, so with one point boats leave one after another. Give a point an area and they spread out:

```ini
LaunchPoint1=0,0,-1.6
LaunchPoint1_Heading=180
LaunchPoint1_Area=30,60
```

Boats now appear anywhere in a 30 m wide, 60 m long box around that point, wherever there is room. With a launch animation for the stowed boat, the boat appears where the animation leaves it instead.

### Animations

Boat Deck plays animations from the game's own animation files, the same kind ships use for hangar doors and lifts. Write them as you would for any ship, put the file in your mod's `animations/` folder, list it in the deck section with `AnimationFiles=`, and name the animations in the deck section. (Listing it in the ship's own `[Animations]` section works too.) Boat Deck takes care of the rest: when to play them, where the boat appears, and showing and hiding the stowed boats.

There are three kinds, and you can use any of them:

- **For the whole deck:** `OpenAnimation` and `CloseAnimation`, such as a stern gate or a well deck door.
- **For a launch point:** `LaunchPoint1_LaunchAnimation` and `LaunchPoint1_RecoveryAnimation`, played for every boat at that point, such as a crane or a ramp. End them where they began.
- **For a stowed boat:** `Boat1_LaunchAnimations` and `Boat1_RecoveryAnimations`, one for each entry of `Boat1_Parts`. They move the stowed boat itself. When a launch animation has ended, the real boat appears exactly there, at water level and facing the same way. A recovery takes the boat out of the water when its animation begins: the boat steers to where the animation picks it up and must come within `AlongsideDistance`.
- **For a craft you cannot see when stowed**, such as in a well deck: add a hidden model of the craft (`IsVisible=False`) with `Boat1_ShowParts=Moving`. It is only shown while its animation runs, for example from inside the dock out through the stern gate. See the second example.

The animations play in the last seconds of `LaunchTime` and `RecoveryTime`; those times are made longer if the animations need it. Once they have begun, the job cannot be cancelled.

A complete example, a boat in a davit on the port side:

```ini
// in your ship's file
[BoatDeck]
Boat1=my_boat
Boat1_Count=1
Boat1_Parts=MyStowedBoat
Boat1_LaunchAnimations=LowerMyBoat
Boat1_RecoveryAnimations=RaiseMyBoat
AnimationFiles=animations_my_ship_boats
```

```ini
// animations/animations_my_ship_boats.ini
[Animations]
NumberOfAnimations=2
Animation1=LowerMyBoat
Animation2=RaiseMyBoat

[LowerMyBoat]
NumberOfSequencesToPlay=1
Sequence1=LowerMyBoat_Steps
Sequence1_Model=MyStowedBoat

[LowerMyBoat_Steps]
NumberOfSteps=3
Time1=0
Position1=-0.12,0.18,-0.05      // where the stowed boat is
Smoothness1=EaseInOut
Time2=20
Position2=-0.19,0.18,-0.05      // swung out, clear of the hull
Smoothness2=EaseInOut
Time3=60
Position3=-0.19,0,-0.05      // at the water: the real boat appears here
Smoothness3=EaseInOut

[RaiseMyBoat]
NumberOfSequencesToPlay=1
Sequence1=RaiseMyBoat_Steps
Sequence1_Model=MyStowedBoat

[RaiseMyBoat_Steps]
NumberOfSteps=3
Time1=0
Position1=-0.19,0,-0.05      // where the boat is picked up
Smoothness1=EaseInOut
Time2=40
Position2=-0.19,0.18,-0.05
Smoothness2=EaseInOut
Time3=60
Position3=-0.12,0.18,-0.05      // back in place
Smoothness3=EaseInOut
```

Some things to know:

- Positions are the part's own position in the ship model, in model units, like `Position` of the submodel. Y 0 is the waterline. `Rotation1=x,y,z` and `RotationY1=` work too; the boat appears facing the way the part faces.
- Begin a launch animation where the stowed boat is, and end a recovery animation there.
- If a boat is made of several parts (`hull1+mast1`), the animation must move all of them; the boat appears at the first one.
- When several boats share a crane or a pair of davits, the boat listed last leaves first and the first empty entry is filled first. Order `Boat1_Parts` so that this works, for example an upper boat after a lower one.
- The game itself only moves animations of aircraft; Boat Deck moves the ones it starts. Another mod that plays the same animation does no harm.
- `AnimationFiles` leaves the ship's own `[Animations]` alone, so it is the safe way for a mod that adds boats to someone else's ship. Do not put an `[Animations]` section in an overlay: it would replace the ship's own list.
- Entries of `Boat1_LaunchAnimations` may be empty for places without an animation: `,,LowerBoat3`.
- Unknown animation names, and a number of animations that does not match `Boat1_Parts`, are named in the log. Players without Boat Deck see the stowed boats stay where they are.
- The game's own Newport, Fearless, Yukan, Austin and Tarawa in this mod are working examples: `vessels_overwrite/` and `animations/`. Boat Deck More Ships has more, among them a ship whose own craft models drive out of the dock (Mistral).

A well deck: a hidden landing craft drives out through the stern. One lane is enough when the deck launches one boat at a time; list more parts for more lanes.

```ini
[BoatDeck]
Boat1=usn_lc_lcm8
Boat1_Count=4
Boat1_Parts=WellCraft
Boat1_ShowParts=Moving
Boat1_LaunchAnimations=WellOut
Boat1_RecoveryAnimations=WellIn
AnimationFiles=animations_my_ship_well
OpenAnimation=OpenSternGate         // your ship's own animation, if it has one
CloseAnimation=CloseSternGate

[Submodels]
WellCraft=WellCraft

[WellCraft]
IsVisible=False
ResourcesMeshFolder=ships/usn_lcm8/
RootMesh=usn_lcm8
Mesh=usn_lcm8
ResourcesMaterialFolder=ships/usn_lcm8/
Material=usn_lcm8_mat
Position=0,0,-1.3                   // inside the dock
Rotation=0,180,0                    // facing aft: the real craft leaves this way
```

`WellOut` then moves `WellCraft` from `0,0,-1.3` to just astern of the ship, for example `0,0,-1.8`, and `WellIn` moves it back. With a `[Models]` list instead of `[Submodels]`, raise `NumberOfSubModels` and add `SubModelN=WellCraft`.

### Flooding the well deck

The mod **Euromod Well Deck** (in "Euromod - Anchorchain Expansion Pack") adds **Flood Well Deck** and **Pump Well Deck** to the right-click menu of amphibious ships. Give a boat type `Boat1_FloodWellDeck=True` and Boat Deck uses it: while a launch or recovery of that type is waiting or under way, it checks twice a second whether the dock is flooded, and if not, floods it as that menu entry would. The ship then gets that mod's speed limit and door animation. Boat Deck never pumps the dock out: do that from the menu when you are done.

- Without that mod, the key does nothing and nothing else changes. Boat Deck finds the mod by name while the game runs and does not need it to start.
- That mod decides which ships it handles (by default those with LHD, LHA, LPD, LSD or LST in their name) and reads its own `[WellDeck]` section of the ship file.
- If `OpenAnimation` or `CloseAnimation` is the same animation that mod plays when flooding or pumping out, Boat Deck leaves it to that mod, so the doors do not open twice or close while the dock is flooded.
- The link was made for Euromod Well Deck 1.0.2. If a later version changes, the log says so and the dock is simply not flooded automatically.

### Rendezvous

When a boat is called back it steers itself to its **meeting point** beside the ship: where its recovery animation picks it up, else `Boat1_MeetingPoint`, else its launch point. Far away it heads for where that point will be when it arrives, at full speed or `RendezvousSpeed`. Within three times `AlongsideDistance` it follows the ship and matches its speed, closing the last metres slowly. It is recovered once it is within `RecoveryRange`, and also within `AlongsideDistance` of the meeting point if an animation lifts it aboard. It keeps station until then. Meanwhile the game's collision avoidance between the boat and its ship is switched off, as it would turn the boat away every time it came alongside; other ships are still avoided. `RendezvousAvoidance=True` keeps it on, and `Rendezvous=False` turns the steering off. Code mods can move the meeting point or steer boats themselves, see **For code mods**.

**Different boats per loadout:** a section named `[BoatDeck` + loadout name + `]`, such as `[BoatDeckAssault]`, replaces `[BoatDeck]` for that loadout.

### Letting players choose the boats

This works without any extra key: a deck with two small boats and one submarine can also carry three of either. To offer more:

```ini
[BoatDeck]
Space=6
Boat1=my_patrol_boat
Boat1_Count=4
Boat2=my_landing_craft
Boat2_Count=0
Boat2_Space=3
```

This ship normally carries four patrol boats. In the mission editor it can carry six, or three and one landing craft, or two landing craft.

A mission file can also be edited by hand. The key goes into the ship's own section; types that are not named are not carried: `BoatDeck=my_patrol_boat,3/3|my_landing_craft,1/1/Troops`. The last part is the load and can be left out.

### Loads

If the file of a boat has several loadouts (`AvailableLoadouts` in `[WeaponSystems]` or `[Cargo]`), players can choose between them without any extra key. To offer only some of them, or other ship files that show the same boat with a cargo:

```ini
Boat1=my_landing_craft
Boat1_Loads=Troops,Empty,my_landing_craft_with_tank
Boat1_LoadNames=Troops,Empty,Tank
Boat1_Loadout=Troops
```

A load is a loadout of `Boat1`, or the name of another ship file, or `file:loadout`. Boats of all these files count as this boat type when they are recovered.

A load takes troops aboard if its section has a capacity:

```ini
[Cargo_Troops]
TransportCapacity=36
```

### Landing craft from this mod

`usn_lc_lcm8`, `usn_lc_lcvp` and `rn_lc_lcvp` can be used for your ships too. To show a stowed LCVP, see `vessels_overwrite/usn_lst_newport.ini` in this mod.

### Moving on from drop tanks

Keep your existing stations and add a `[BoatDeck]` section. With Boat Deck installed, the drop-tank boats are removed and the boat deck takes over. Without it, your ship works as before.

### Adding boats to somebody else's ship

Leave their files alone. In your own mod, make a file in `vessels_overwrite/`, with any name, and call the section `[DefaultBoatDeck]`:

```ini
#!extend vessels/their_ship.ini

[DefaultBoatDeck]
Boat1=my_patrol_boat
Boat1_Count=2
```

The keys are the same. The difference: `[DefaultBoatDeck]` only counts while the ship has no `[BoatDeck]`. If the ship's author adds a deck later, theirs is used, and the two are not mixed. This mod adds the landing craft of the game's own ships in this way, so a `[BoatDeck]` from your mod replaces them. `[DefaultBoatDeck` + loadout name + `]` works too.

### Translations

Put a `boat_deck.ini` with a `[BoatDeck]` section in your `language_xx/` folder. `language_en/boat_deck.ini` in this mod lists every text.

### If something does not work

Look for lines starting with `[BoatDeck]` in the game's `Player.log` or the loader's log. Unknown units, model parts and animations are named there.

## For code mods

Reference `BoatDeck.dll` and use `BoatDeck.Api`:

```csharp
Deck deck = Api.GetDeck(ship);              // null when the ship has none
Api.Launch(ship, "my_patrol_boat");         // joins the queue; false when none is ready
Api.Launch(ship, "my_landing_craft", "Troops");   // with a load
Api.Recover(ship, boat);                    // joins the queue; false when it does not fit
Api.Return(ship, boat);                     // calls the boat back: it steers to the ship and is recovered there
Api.BoatLaunched  += (ship, boat) => { };   // after the boat is in the water
Api.BoatRecovered += (ship, boat) => { };   // just before the boat is removed
Api.BoatCalledBack += (ship, boat) => { };   // a boat starts to steer for the ship

// animations
Api.LaunchAnimationStarted   += (ship, boat, animation) => { };   // boat is null: it appears when the animation ends
Api.RecoveryAnimationStarted += (ship, boat, animation) => { };   // just after the boat was taken aboard

// rendezvous
Api.IsReturning(ship, boat);                // on its way back, or waiting alongside
Api.StopReturning(ship, boat);              // stops steering it to the ship
Vector3? at = Api.GetMeetingPoint(ship, boat);   // where it would meet the ship now, in the world
Api.MeetingPoint = (ship, boat, mine) => mine + ship.transform.right * 0.5f;   // move it; return null to keep Boat Deck's
Api.SteerBoat = (ship, boat, meetingPoint) => false;   // return true when your code has given the boat its orders
```

The two hooks, `MeetingPoint` and `SteerBoat`, each hold one function. So that several mods can use them, keep the one that was there and hand on to it for ships that are not yours:

```csharp
var before = Api.MeetingPoint;
Api.MeetingPoint = (ship, boat, point) => IsMine(ship) ? MyPoint(ship) : before?.Invoke(ship, boat, point);
```

Events can have any number of listeners. A complete example is in `examples/CodeModExample.cs.txt`.

`Deck` gives you `Boats` (with `Id`, `Name`, `Ready`, `Capacity`, `Max`, `Space`, `Loads`, `Load`), `Jobs`, `Space`, `Used`, `AtSea()`, `CallBack(boat)` and `Cancel(job)`. Call everything from the main thread during a mission.

## Models

The LCM-8, the vehicles, the troops and all textures are the game's own and are only referred to. The two LCVP models were made for this mod.

## Source

The source is in `source/`. `Plugin.cs` begins with a list of the files and what each one does. The code needs only the game, Anchor Chain, and HarmonyX, which comes with the mod loader. To build it, set the game folder: `dotnet build -c Release -p:GameDir="<path to Sea Power>" -p:AnchorChainDir="<folder with AnchorChain.dll>"`.
