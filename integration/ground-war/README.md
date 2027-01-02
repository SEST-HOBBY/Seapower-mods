# MNO Ground War

Ground missions all over the world for Global Command Operations (GCO), and a land war that goes at a believable
pace. Troops leave a base by road, by rail or by air, take a real place, and live there on what reaches them. Bridges on
the way can be struck: that slows everybody who needs them, and stops nobody.

A plugin of its own, `MNO.GroundWar.dll`, beside SEST Runtime Fixes, whose score record, F11 window and log it uses.
Code and design are MNO's own. Licence: section 1 of the repository's [LICENSE.md](../../LICENSE.md), all rights
reserved.

State of 1 January 2027: checked in Dynamic Campaign Mod (DCM) 1.0.7's own simulation in the cloud, never seen on a
screen.

## What is where

| Folder | What | Needs the game |
|---|---|---|
| `core/` | The rules: pace and supply, roads and routes, movement, the fight, bridges, waters, what commanders do. `tools/check_portable_code.py` holds them free of the game | No |
| `dcm/` | The thin layer between those rules and DCM and the game's map, and the page on F11 | Yes |
| `data/` | The lists written by hand (JSON) and the builders (Python) | No |
| `pack/` | What the builders write and the mod ships, in `plugins/ground/` beside the plugin | No |
| `tests/` | `GroundWarTests.cs`, the rules alone; `GroundWarDcmTests.cs`, the plugin on the real DCM | The second one |

## How it goes

- **Places.** 4,493 airfields, ports, refineries and depots of the nations in the war, and a few of countries in
  nobody's camp. Where one side alone has bases in such a country (Russia in Libya), its roads are open within 300 km of
  those bases, what stands there is held from them, and the other side may go in at no cost. A place becomes a base of DCM's campaign only when a mission takes it or the player puts it on the map.
- **Orders.** F11, **Ground**: from, how, where to, how many, with what. A rank decides how many battalions in one mission
  and how many missions at once. In a Career the player commands his own base's troops, otherwise all of them.
- **By air.** A mission flies in the transports of its base's nation, which the order names: C-17As reach 4,500 km, Y-20s 4,500, Il-76s 4,000, A400Ms 3,500 and C-130s 3,000. They are the types the campaign's airlift flies (`landings_airlift.py`).
- **Divisions.** A division that is bought goes to the front it was bought for. The page lists the player's, and sends
  each somewhere else while it musters, loads, is at sea or stands ashore: to a port of another front, where it stays a
  division of the land war, or to any other port of ours near by, such as Souda Bay. There it becomes six battalions (a brigade
  three, fewer after losses) ready for missions from that port and the airfields within 20 km, and they may go as one
  force at any rank. They are not made good: what is lost of them is gone, and all of them with the port. In a Career these
  are the divisions the player asked for; a theatre commander also sends the others at sea.
- **Battalions.** A nation's army may have several (`garrison`, `garrison 2` and so on in `data/battalions.json`). Each
  base keeps one of them, a harbour and its airfield the same, and its columns are made of it. Beaches and the land
  war's divisions use the first.
- **On the way.** Along the road or rail network by class, country, mountains and whose ground it is, with the halts
  columns make. Lines held by an army are closed. Parachute troops take light vehicles only and lose aircraft to fighters
  and air defences near by.
- **The battle.** With `GroundBattles` and the setting on the page, the clock stops when troops stand before a place and
  the player fights it in the game, as DCM's battle ashore. A fast-forward stops for it whatever DCM's own stops are, and
  at a place in the hills heights count from the place, since DCM puts no vehicle above 250 m (`dcm/WorldAttackGround.cs`). Left to the commander, the same rules settle it. Losses carry
  into the campaign either way, and a garrison that beat off an attack is the weaker for ten days.
- **Who does what in it.** Nobody steers the vehicles once the battle runs, neither the game's AI nor DCM's: each drives to
  the one or two points it was given and halts to fire at the nearest enemy it sees. So everything is in how it is set up
  (`GroundAttack.cs`). The garrison faces the column. The way in is dry: straight, or by one point round a bay, or to the
  shore, since water ahead stops a vehicle for good. Of four vehicles dropped by parachute one at most is an
  anti-aircraft vehicle; half of a US drop was Avengers, which can do next to nothing to a garrison.
- **News.** Enemy troops seen on the move, a place lost and a road that closes ahead of the player's troops pause the
  clock (DCM's setting for alerts) and stop a fast-forward, "Forward a day" and "Forward a week" included. That our troops have arrived, won or
  lost stops a fast-forward only. In a Career this goes for the player's own missions and for places near their bases.
- **Afterwards.** A place lives on what reaches it by road, rail, sea and air. Cut off, it uses up three days' stock,
  fights worse and falls at last.
- **Bridges.** A strike that brings enough warhead weight breaks one. Columns go round, or wait for a ford or ferry that
  gets better every day until the bridge is mended. Supplies of the armies that need it wait too.
- **Waters.** 63 straits, canals and harbour mouths: whoever holds their shore hears submarines there. Nobody's
  transports go through a canal on whose bank the enemy stands.
- **Commanders.** Both sides send troops by the same rules, in every part of the world in turn, as often as the page
  says. They send help to a place they took when the enemy is seen coming for it or few troops hold it, in the place of a
  new attack (`GroundCommanders`: 1 both sides, 2 the player's side only, 0 nobody). They load a train where it is there
  sooner than the lorries, loading included, or where the road takes more than three days (`GroundCommandersRail=0`: never).
  In four model wars of 60 days both ways 31 of 230 missions went by rail, and the time from departure to arrival fell from
  15 to 13.6 hours; what each side took stayed the same (49 and 56 places, 51 and 56 before). They never go into a country that is in nobody's camp unless the enemy has bases there; only the player can.
- **The land war's pace.** Crossings take time to load and unload, each army has a stock in days that attacks use up, and
  dug-in ground holds longer.

## Where the figures come from

Measured against a source:

| Figure | In the mod | Source |
|---|---|---|
| Road distances | Of 15 long roads on six continents 14 come out within 5 % of their published length, Chile's Ruta 5 11 % longer; the test allows 15 % | Each road's own encyclopedia article |
| Positions of airfields | Of 541 that Natural Earth lists too, 536 lie within 4 km of its position. The other five are not errors: Natural Earth has the city's former or second airport under that code (Yantai, Hefei, Qingdao, Medan, Murmansk) | Natural Earth's airports, an independent list |
| Positions of ports | 50 of the 647 drawn at random; 37 have a town to compare with. 36 lie within 15 km of its centre, and Guangzhou's lies 69 km out, at Nansha, where its container port is | The towns' English Wikipedia articles |
| A push in a breakthrough | 32 km a day on the map, for three days | US and British breakthroughs of 1943 to 1945 average 4 to 11 km a day where a line was penetrated (Dupuy Institute); 1st (UK) Armoured Division made 290 km in 66 hours in 1991 (National Army Museum) |
| A push against a line | about 8 km a day | 5.8 km a day on average in Eastern Europe in 1943 (Dupuy Institute). The 15 to 300 m a day of Ukraine (CSIS, January 2026) would stop a campaign of weeks; the page calls it "stalled" |
| Loading and unloading a division | 5 and 4.5 days, a third of that on the map, where ships sail at three times their speed | RAND MR-1606: two to four days before loading starts, and days for both ends |
| Transports at sea | DCM's own 12 knots | Averages of 13 knots in 1990 and 18 in 2003 (Military Sealift Command) |

The sources were read as excerpts, not whole. Everything else is **MNO's own estimate**, made for play and marked as
such here: speeds on each class of road, ten hours of driving and ten of rest, days to mend a bridge (3, 6 or 11 by the
river's width) and the hours a ford costs (4, 9 or 18), warhead weight for a bridge, days of supply, the odds of a
fight and the losses in it, and what aircraft lose on a drop.

## Where the data comes from

| File | From | Terms |
|---|---|---|
| `pack/roads.bin`, `pack/rail.bin` | Natural Earth's roads, railways, rivers, land and borders, made into one network by `data/roads.py`: loose ends joined, cut at borders, a bridge where a road crosses a river | Public domain |
| `pack/places.tsv` | Airfields: OurAirports. Ports: Natural Earth. Fuel: `data/fuel.json`, positions read off each place's English Wikipedia article, choice and words MNO's own. Every row names its source | Public domain; facts |
| `pack/gates.tsv` | `data/keys.json`, set by hand on the narrows and compared with each water's article by `data/keys.py check` | MNO's own |
| `pack/battalions.tsv` | `data/battalions.json`: 99 battalions of 49 nations out of units the standard mod list has, each with its claim ("in service", "closest type", "stand-in") | MNO's own |

No OpenStreetMap, no data with a share-alike licence, nothing out of another mod. Expanded Ground Forces was not read for
this work and its code is not used.

To build the data again, each script says at its top what it needs:

```bash
python3 data/roads.py roads <natural earth> pack/roads.bin
python3 data/roads.py rail  <natural earth> pack/rail.bin
python3 data/places.py <ourairports> <natural earth> <GCO's campaign.json> pack/places.tsv
python3 data/keys.py build
python3 data/battalions.py build
```

## Switches

In `sest_runtime.ini`, `[Runtime]`, all 1 when missing: `GroundWar` (the whole plugin), `GroundPace`,
`GroundVehicles`, `GroundMissions`, `GroundCommanders`, `GroundCommandersRail`, `GroundBattles`, `GroundDivisions`, `GroundGates`, `GroundMap`. It needs `WorldScore=1`, which keeps its
record in the saved game. A fault switches a part off with a line in the log, and DCM's own rules apply again. On a DCM
version MNO has not reviewed (`data/dcm-images.json`) the plugin waits for the next MNO update: no fingerprints of the
methods it relies on are recorded in `data/dcm-contracts.json` yet.

The plugin starts only with the SEST Runtime Fixes it was built with (the pin in `BuildPins`), because it uses that
plugin's own classes.

## Building and shipping

`integration/mno-loader/build-keel-mods.sh` builds it with the other three plugins.
`integration/edition/build_edition.py` puts it in `plugins/` and `pack/` in `plugins/ground/`; a release that is not made
with it has to do the same.

MNO Loader looks up every game member that SEST Runtime Fixes names before it lets a plugin beside it start. A member it
cannot follow keeps this plugin out (seen once, with a generic method of the terrain editor, `Straits.cs`).
`mno-loader/tests/run-tests.sh` covers it.

## Tests

```bash
integration/beta-feature-parity/tests/run-review-tests.sh <scratch folder> <references folder>
```

runs both, the second one for Blue and for Red, each in two parts (`divisions` behind the side is the second), and `captain` a Career at Souda Bay. `GroundWarTests` also takes the name of one part, such as `attack` or
`bridges`, as its third argument.

Two runs of GCO for 30 days with nobody playing, on 1 January 2027, in DCM's own simulation with stand-in unit data:

| | Blue, missions seldom | Red, missions regularly |
|---|---|---|
| Missions, blue and red | 5 and 7 | 8 and 8 |
| Taken, failed | 8, 4 | 7, 9 |
| Where | Baltic and High North 4, South China Sea 3, South Asia 3, Mediterranean and North Africa 2 | Baltic and High North 6, Mediterranean and North Africa 3, South China Sea 3, South Asia 2, Gulf 1, central Europe 1 |
| News of ground missions that stops a fast-forward | 11 | 11 |
| Deepest push of an army | 331 km (Baltic) | 225 km (Baltic) |

Before the new pace the same army went 252 km in 9 days.

Six wars of 90 days in the rules alone, both sides regularly, with the commanders sending help and without (`staff`, 45
days in the test):

| | Without | With |
|---|---|---|
| Missions, of them help | 328, 0 | 325, 59 |
| Places taken, blue and red | 100 and 114 | 84 and 95 |
| Attacks beaten off | 112 | 89 |
| Still held at the end, blue and red | 5 and 19 | 10 and 21 |

Letting them choose among three bases for a target, or call back a column that could no longer win, changed nothing that
could be measured, so neither is in.

Ways to attack a place were compared in a small model of ranges, rates of fire and speeds (2 January 2027, not the
game). Two battalions against the six vehicles of Al Abraq won 14 % as dropped then and 29 % with one anti-aircraft vehicle
in four (700 battles each), and about 80 % by road with tanks and a gun (120). Starting side by
side, a line to fire from, guns that stay back and waiting for each other gave nothing clear; anti-aircraft vehicles that
stay back made it worse, because they draw fire. None of these was built.

## Limits

- A drop on a place that has armour is a gamble, here as by the rules' own odds (31 % for two battalions against eight vehicles).

- The battle has no roads, at most 60 land units in all and almost no infantry: a battalion is four vehicles.
- A bridge is a target in the campaign; in a battle there is nothing to see of it.
- GCO is almost at the game's limit of unit classes, so this adds none.
- No enemy nation has a base in the Caribbean, so nothing happens there by itself.
