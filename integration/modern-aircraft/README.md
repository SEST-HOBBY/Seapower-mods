# SEST Modern Aircraft

The aircraft review asked for on 16 Dec 2026: "go over the loadout for all
modern aircraft ... ensure accurate and deep choice for modern near-future
loadouts", and "the aircraft need review for these speed and altitude
increments too" (the Global Hawk and the F-15 first).

One `#!extend` stub per unit in `aircraft_overwrite/` (the game's own modifier
mechanism, the one Cross-Deck and Collection Fixes use). No author file is
copied. `REVIEW.md` lists every change and its sources. It is regenerated on
every build, so don't edit it by hand.

| What | How it is decided | Where |
|---|---|---|
| Loadouts hidden by another mod's list | worked out from the collection on every build | `build_pack.py` |
| Altitude steps above the cruise altitude | worked out from the collection on every build | `build_pack.py` |
| Flight data corrected to public figures | reviewed, with sources | `review_data.FLIGHT_DATA` |
| New modern loadouts | reviewed, with sources | `review_data.LOADOUTS` |

## Why the first two happen

Sea Power 0.9.3 assembles a unit in this order: every `#!extend` file of that unit
from every mod, then the unit file, then its alias base. The first value of a key
wins. This is `IniHandler.open` in the 261130 `Seapower-Scripts.dll`;
`integration/common/effective_ini.py` reproduces it.

- **Hidden loadouts.** A patch that repeats `AvailableLoadouts` to add its own
  loadouts replaces the unit file's list. The 15 Dec U.S. Navy 2027 and F-35C
  Alt Loadouts updates hid every loadout the SEST F/A-18E/F and F-35C forks add.
  The stub sets the unit's own list plus the patch's additions. The ADM-160N
  MALD-N mod's two decoy loadouts stay hidden: they name stations and pylons of
  US Naval Aviation's Super Hornet, not the U.S. Navy 2027 airframe the
  collection flies.
- **Altitude steps.** The loader appends `CruiseAltitude` and `Ceiling` to
  `Altitudes` and sorts the list. The AI and the waypoint menu then use the
  last-but-one entry as "Cruise" and the last as "Ceiling". A step above cruise
  shifts both, so the F-35s flew "Cruise" waypoints at 50,000 ft. The stub drops
  the steps above cruise, and the base game's own values are left alone.

## Fits by region

`review_pacific.py` holds the fits for Australia, Japan and South Korea, in the
format of `review_data.py`, which imports it. Its `UNIT_KEYS` add what a fit needs
and the author's file lacks: a station, a rack, a guidance sensor or a missing
loadout section. Japan's and South Korea's own-flag aircraft are in
`integration/world-sandbox/own_pacific.py`. `tools/tests/test_pacific_loadouts.py`
reads all of them as the game does.

## The F-47

The owner chose the F-47 Aurora (`usaf_f_47_aurora`, Workshop 3862178424) as
MNO's F-47 on 27 Dec 2026. `review_f47.py` holds everything about it:

- the bay stations, weapons, sensors, stealth, weight, thrust, speed and range for
  2028, with what is official and what is an estimate;
- the encyclopedia text (`DESCRIPTIONS`);
- the other F-47, Red Storm Arsenal's F-47A Talon (`usaf_f_47`): hidden from the
  encyclopedia and the mission editor with `HideIn`, and replaced by the Aurora
  on that mod's sixth-generation air base (`FILES`).

The same author's Navy fighter, the F/A-38A Specter (`usn_fa_xx`), is hidden the
same way at the owner's word. MNO's own F/A-47 (`usn_fa_47`) takes its place on
that author's air base and late United States-class carrier: a what-if, the same
Aurora fitted for carriers, in `integration/world-sandbox/own_us_navy.py`.

The game's default version still offered both for the hangar of an air base or a
carrier in the mission editor, because that menu does not ask `HideIn`. MNO
Runtime takes them out (`EditorHangarList` in `plugins/sest_runtime.ini`,
`integration/beta-feature-parity/runtime/EditorHangarList.cs`).

The files of both are not changed and they still load, because careers and
missions save their ids. The world campaign no longer sells them but keeps their prices
(`STILL_PRICED` in `integration/world-sandbox/build_dynamic_campaign.py`).
`tools/tests/test_f47.py` checks all of this.

## Step speeds are computed in 0.9.3

The Loiter, Cruise and Max steps the flight deck shows are computed. The game
balances dry thrust against drag, including store drag, for the aircraft's mass
and altitude (`Aircraft.SolveDryStepSpeeds`, `FuelPlanning.DryStepSpeeds`).
`SpeedAndRange_Loiter/Max/Afterburner` are legacy keys. What moves the steps is
the engine (`PerEngineMaxThrust`, `BypassRatio`), the drag calibration
(`MaxSpeedAtSeaLevel`, `MachLimit`, the cruise point), mass, and the
range/fuel calibration. When a file has no `BypassRatio`, the game solves one
from the cruise range. A range that is too long for the fuel therefore turns a
low-bypass fighter engine into a fan, which loses dry thrust with speed. The
F-15E did this: Player.log showed "the range needs a bypass ratio past 1.5".

## Adding a loadout

Add a `dict` to `LOADOUTS` in `review_data.py`. Each new loadout copies a loadout
the aircraft already has and changes the stores on the same stations and racks.
The build refuses a recipe when:

- a substitution changes the store's type or makes it more than 35% heavier,
  unless the recipe says so;
- it names a rack the hardpoint table lacks;
- it uses a station past `NumberOfStations`;
- it uses an ammunition id that no enabled mod ships;
- it changes nothing in the base loadout;
- it has a key containing `Empty` or `Ferry`, which makes the game add that
  loadout.

Give each loadout an English name, a service-entry year (`LoadoutDate_`) and a
source.

```
python3 integration/modern-aircraft/build_pack.py
python3 -m unittest tools.tests.test_modern_aircraft
```
