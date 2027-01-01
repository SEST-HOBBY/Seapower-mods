# Generated forces

Scenarios whose forces are drawn afresh at every start, and one line that
makes any unit placed in the mission editor do the same.

Sea Power 0.9.3 can already replace a unit of a mission at every start (its
Dynamic Unit Generation), but only from a list of file names typed by hand.
Here the list is worked out from what every installed unit says about itself:
its roles, the nation of each variant and the years it is in service. Nothing
names a mod or a file, so a mod's new ship joins in without an MNO update and
a renamed unit is found again.

## In the mission editor

Place a unit, open its properties and type in its **Campaign Values** box:

    DynamicGenerationMnoForce=Same

At every start that unit is then another unit of the same kind of force, the
same side, about the same size and in service at the mission's date. More
exactly:

| Key | Meaning |
| --- | --- |
| `DynamicGenerationMnoForce` | `Same`, or force groups by name with `\|` between, for example `Escort\|FastAttack` |
| `DynamicGenerationMnoNations` | a side or nations with commas between (`China`, `Taiwan,United States`), or `Any`. Left out: the placed unit's own side |
| `DynamicGenerationMnoYear` | the year to be in service in. Left out: the mission's date |
| `DynamicGenerationMnoWhatIf` | `Yes` also draws alternate-history and never-built units (see below). Left out: they are not drawn, unless the slot is `Same` and the placed unit is one of them |
| `DynamicGenerationMinUnits`, `DynamicGenerationMaxUnits` | the game's own keys: draw a group of that many instead of one unit |
| `DynamicGenerationSpawnZone` | the game's own key: start somewhere inside a zone of type Spawn |

An aircraft keeps the loadout it was placed with, so only aircraft that have a
loadout of that name are drawn. The editor keeps these keys when the mission
is saved, copied or opened again (they start with `DynamicGeneration`). MNO
Runtime must be running for the `Mno` keys to do anything
(`GeneratedForces=1` in `sest_runtime.ini`, the default); without it the unit
stays the unit that was placed.

Force groups (`force-rules.json`):

* ships: Carrier, Amphibious, HelicopterCarrier, Supply, AirDefenceShip,
  AntiSubmarineShip, SurfaceCombatant, FastAttack, MineWarfare,
  IntelligenceShip, Merchant, SmallCraft, and Escort (any surface warship)
* submarines: AttackSubmarine, MissileSubmarine
* aircraft: Fighter, HeavyBomber, StrikeAircraft, MaritimePatrol,
  EarlyWarning, ElectronicWarfare, Reconnaissance, Airliner, Transport
* helicopters: AntiSubmarineHelicopter, AttackHelicopter,
  EarlyWarningHelicopter, UtilityHelicopter

Sides are lists of the nation names units carry (38 of them; Russia takes in
units still registered as Soviet, and the years in service keep the old ones
out of a present-day mission). A nation in no list is a side of its own.

### Alternate history and ships that were never built

A drawn force holds what could be at sea or in the air in its year. Some mods
tell another history: Red Storm Arsenal (Workshop 3413868677) keeps the Soviet
Union and gives the US Navy a VLS refit of the nuclear cruisers, an
Alaska-class cruiser and aircraft that were cancelled, all with the service
years of its own story. No year rule can sort those, so the rules name such a
mod (`what_if.mods` in `force-rules.json`) and its units are drawn only where
a slot asks for them with `DynamicGenerationMnoWhatIf=Yes`, or where a `Same`
slot was placed as one of them. `real` lists the units of such a mod that
exist all the same. `what_if.units` names single units of other mods that
their own description calls never built, cancelled or fiction (Project 1153
Orel, the YF-23, the MiG-28 of a film).

A unit is of a named mod when the file the game reads comes from it. Where
MNO ships its own whole copy of a mod's file, the mod below it counts. In the
game the Runtime tells this two ways: by the unit's name (the list the build
made from the captured mods) and by the folder the unit's file was read from
(the mod's Workshop id, or its name in `_info.ini` for a copy kept elsewhere),
so a unit the mod adds after MNO's build is set aside too.

Near-future units that are planned or imagined but fit the present world
(a new unmanned boat, a design study in a real navy's colours) are not on the
list: 2025 to 2035 is MNO's own setting. Add a pattern to `what_if.units` to
keep one out.

### Two models of the same class

Where two installed mods model one class and one model is poor, `stand_ins` in
`force-rules.json` names the better one: it is drawn over the class's years in
service, and the others are left out while it is installed. So far: Taiwan's
Kang Ding class (Republic of China Armed Forces' own model instead of Modern
ROC Navy's two, which are put together on the stock Kidd-class hull).

## The scenarios

`missions/MNO Generated Forces/`: 22 missions set in 2028, four kinds of
engagement in six sea areas. Only the sea area and the task are fixed.

| | Surface action | Convoy escort | Submarine barrier | Air raid |
| --- | --- | --- | --- | --- |
| South China Sea (US against China) | task group | fleet | patrol | fleet |
| Luzon Strait (Taiwan and US against China) | patrol | task group | fleet | task group |
| Norwegian Sea (UK, Norway and US against Russia) | fleet | patrol | task group | task group |
| Persian Gulf (US against Iran) | patrol | task group | not built | not built |
| Coral Sea (Australia and US against China) | task group | patrol | task group | fleet |
| Eastern Mediterranean (France, Italy, Greece and US against Russia) | task group | task group | patrol | patrol |

The two Persian Gulf missions are left out because the installed mods give
Iran no submarine and no aircraft with an anti-ship loadout in 2028
(`build-report.json` says so, and lists what every slot draws from). They are
built by themselves on the day a mod adds one.

How a mission is put together (`scenarios.json`, format
`mno-generated-scenarios/1`): a theatre is a point at sea, the bearing the
enemy comes from and a scale; one layout of points and start areas is laid
over it; a mission type is a list of slots (who, which force groups, how many
for each size, where, where to). Every outcome is told by side and kind of
unit or by a generated group's name, because no unit is known before the game
has drawn: sink every enemy ship, bring two merchant ships into a circle, keep
every submarine out of a circle, keep the ship at the centre afloat.

Each slot carries both the `Mno` keys and a list written at build time (at
most 24 types, two variants of each, shared evenly between allied navies).
With MNO Runtime the list is worked out again at every start from the units
loaded, a new draw of 24 types each time; without it the written list is
used.

## Files

| File | What it is |
| --- | --- |
| `force-rules.json` | the rules: force groups by role, sides, years in service alternate history (format `mno-force-rules/2`) |
| `forces.py` | the rules applied to every captured mod; writes the Runtime's copy of the rules |
| `scenarios.json` | theatres, layout and mission types |
| `build_scenarios.py` | builds `missions/` and `build-report.json` |
| `geo/` | coastlines of the six sea areas (Natural Earth, public domain; `tools/make_coast_extract.py --dir`) |
| `../beta-feature-parity/runtime/GeneratedForces*.cs` | MNO Runtime: the same rules at mission start |

    python3 integration/generated-forces/forces.py census
    python3 integration/generated-forces/forces.py eligible --kind Vessel --group Escort --side China --year 2028
    python3 integration/generated-forces/forces.py eligible --kind Vessel --group AirDefenceShip --side "United States" --year 2028 --what-if
    python3 integration/generated-forces/forces.py csharp
    python3 integration/generated-forces/build_scenarios.py
    python3 integration/generated-forces/build_scenarios.py --layout
    python3 -m pytest tools/tests/test_generated_forces.py

## What is known and what is not

Read in the game's code, builds 261116 and 261216 (they agree unless said):

* A slot is a unit section with `DynamicGenerationSlot=True`; with no roster
  file the candidates are every loaded ship, submarine, aircraft and
  helicopter in every variant; an entry of the allowed list is `name` or
  `name,variant`; the draw is new at every start.
* With `DynamicGenerationMinUnits`/`MaxUnits` the slot becomes a group in a
  circle formation around the first unit, which keeps the slot's route. A
  slot nothing is eligible for is removed.
* A trigger key ending in `DynamicGenerationGroupIdentifiers` fills that
  trigger's `Units` with the units drawn for the slots of that group name; a
  group nothing was drawn for stops the mission from starting.
* A mission position counts one minute of longitude as a mile at every
  latitude (`Utils.RelNMFromGeoPos`), so the layout is the same size in play
  in every theatre.
* Unit, trigger and mission Campaign Values in the editor keep keys that
  start with `DynamicGeneration`.

Tested without the game: the rules (Python and C#), the Runtime's binding on
both game builds, a unit read from the game's own unit type, and that the
Runtime works out the same list as the builder for every slot of every built
mission.

Run with the game's own compiled generator of both builds, outside the game
(29 December 2026; the mods as captured, 2,213 units read from the game's own
unit table, with the Runtime's hook in front): all 22 missions, eight starts
each on each build. Every slot was filled, every group had the size it asks
for, every formation and trigger list named units that exist, every unit
matched its slot's side and year, no alternate-history unit was drawn, and no
mission drew the same force twice. A mission written in the editor's format
(one ship a side with `DynamicGenerationMnoForce=Same`, one of them a group of
2 to 4) drew 15 different forces in 15 starts. With `GeneratedForces=0` it
keeps the placed ships, and the two built missions tried that way still vary,
from the lists written in them. That run had the units' own files without
other mods' `#!extend` files; repeated with those, five starts each on each
build, it gave the same result.

Seen in the game (24 December 2026): the folder shows under Scenarios. On the
beta 261216b Coral Sea - Surface action loads with 6 of 6 slots set, Restart
Mission draws another force, and Coral Sea - Convoy escort loads. On the
default build 261116 Coral Sea - Submarine barrier loads with 5 of 5 slots
set. Not yet looked at in the game: any of these missions played to its end,
an editor mission saved with the keys, how the game's AI handles a drawn
group's orders (the attack order of an air raid's wingmen, a convoy's
formation speed), whether two forces drawn at random are a fair fight, and the
Deployment zone with a drawn force. Forces are drawn by count, not by points, so the balance of a mission
varies from start to start; that is the intended variety, and it is also the
first thing to tune after play.

The years in service lean on each mod author's `ServiceDate`. Where an author
gives none, 168 hints in `force-rules.json` fill in the years of well-known
classes (year only, from public records), an undated name in a dated class
takes the class's years, and a unit with no years at all is taken as a
present-day unit (most are recent mod units).
