# Turns through canals in battles, 27 December 2026

The owner, 27 December 2026: "Canal waypoints: MNO sets the turns through Suez,
Panama and the others for you in battles."

The game has no path finding for ships: they sail straight from waypoint to
waypoint and stop where they touch the ground. Kiel alone has 40 bends.

## What it does

- **Turns** (`runtime/CanalWaypoints.cs`, `CanalWaypointsRules.cs`). A ship or
  submarine you send across land, by a click or with Shift for one more waypoint,
  gets the turns of the canal or strait that leads there as ordinary waypoints
  before yours. A message says which passage and how many turns. You can move or
  delete each. Over the open water before and after it, turns are added only where
  a headland is in the way.
- **What is left alone.** An order that needs no passage, one with no way through
  (or one more than twice as long as the straight line), computer ships, and a
  mission's own waypoints. Dynamic Campaign Mod finds ways for its own ships.
- **When a turn is reached.** 400 m from it. The game's 50 m made a carrier circle.
- **Formations.** From a few miles before the first turn the ships follow their
  leader's track in single file, half a mile apart; ships ahead of it stay ahead.
  Each goes back to its station when it is out and the leader is through.
- **The Bosporus** is widened in battles to its real 700 m at the narrows
  (`TurkishStraits`); it was 343 m in some battles, one carrier long.
- `CanalWaypoints=0` leaves every turn to you. Nothing is saved, so it works in
  every career and saved battle.

The turning points (`integration/straits/turns.json`, made by `pilot_turns.py`):
Dardanelles 10, Bosporus 9, Suez 12, Panama 30, Kiel 41, Corinth 5, Oresund 4,
Little Belt 12, Kanmon 11, Magellan 16, Kola Bay 9, Goulet de Brest 5.

## Checked outside the game

- `pilot_turns.py --sail`: a carrier, a destroyer and a tanker, steered as the game
  steers ships, at 12 knots and full speed, both ways, in six chance battles for
  each passage (Magellan two), on the ground a battle has: 2,448 runs, none aground.
- 27 orders on the game's real terrain round all the passages: the right passage
  each time, in 19 ms or less, and nothing added where the sea is open.
- `tests/CanalWaypointsTests.cs -v`: a formation of seven through all twelve, both
  ways: no ship more than 112 m from the way, none closer than 96 m to another.
- The hooks bind on both game versions (0.9.3-261116 and 261216b).

Not run in the game.

## Play test

1. `Player.log` at start: "Canal waypoints installed: ships ordered through 12
   canals and straits".
2. A battle at Suez or Panama (mission editor, or GCO): one destroyer north of the
   canal, right-click south of it. A message "Way set through Suez Canal: ... turns",
   the waypoints show on the map, and it sails through without a stop.
3. The same with a formation of five. It goes in single file before the first turn
   ("the formation goes in single file" in `Player.log`) and back to its stations after.
4. Shift-click a second waypoint beyond it; click over open water: nothing is added.
5. Order the ship back while it is in the canal: it gets the turns behind it.

## Known limits

- Any ship may be sent through any passage in a battle; the size limits
  (`CanalLimits`) are the campaign's.
- A ship on its own course command (not a waypoint) gets no turns.
- Ships of a formation set to act on their own keep their own waypoints.
- An order while you are far outside the terrain the game has loaded is left as it is.
