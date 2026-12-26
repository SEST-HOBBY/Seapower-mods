# Black Sea, Caspian and the Turkish Straits: hand-over and play test

Owner's report, 26 December 2026, with two screenshots of the GCO campaign map:
"black and Caspian sea not properly labeled. Also, map doesn't accurately show
Dardanelles Straits as well as Istanbul's proper passage."

Three causes, three changes:

- **Names.** Dynamic Campaign Mod (DCM) prints a sector's name on its widest
  water. The Black Sea sector also held the Caspian, so "BLACK SEA" stood
  there. The Caspian is taken out of the sea sectors (`sector_map.py finish`)
  and has its own name.
- **Shape.** The game's terrain is land across the Dardanelles at Canakkale and
  across the middle of the Bosporus (read from the game's `y3x11.lz4`).
  `runtime/Straits.cs` sets the points the real shoreline puts in the water
  while the game loads that tile, for the maps and for battle. Off switch in
  `sest_runtime.ini`: `TurkishStraits=0`. No game file is changed.
- **Routes.** GCO had no `straits`, so DCM planned no route between the Black
  Sea and the Mediterranean. Its own route planner (1.0.7) now gives
  Novorossiysk to Tartus as 1,285 nm; before, none.

- **Routes on the water** (added after the first look on the PC): DCM searches
  routes on 0.1 degree cells, so they ran up to 4 km beside the strait, and
  those to the northern Aegean went over the neck of the Gallipoli peninsula,
  where its cells join the Gulf of Saros to Marmara (they did before too).
  `runtime/StraitsRoutes.cs` puts the part of a route inside a strait on the
  middle of the water and closes those cells. Ships follow the same points.

Seen on the PC on 26 December, campaign map: names right, both straits open,
"421 terrain points set in tile y3x11". The routes on the water and a battle
in a strait have **not been run in the game yet**. This changes balance: both sides' ships can now
pass the straits, as the Black Sea Fleet's regions and two career starts assume.

At a wide zoom the maps draw the game's coarse heights (5.5 km a point), which
are not changed: the straits open up as the map is zoomed in.

For the integrator: rebuild the Runtime, and with it the two plugins that pin
its hash. The item's GCO `campaign.json` and `sectors.bin` go together.

## Play test, both game versions

1. `Player.log` at start: "Turkish Straits installed". Once the area has been
   on screen: "Turkish Straits: N terrain points set in tile y3x11".
2. GCO, campaign map: BLACK SEA on the Black Sea, Caspian Sea on the Caspian,
   no sector border line across the Caspian. No warning that `sectors.bin` is stale.
3. Zoom in on Canakkale and on Istanbul, with Topographic Map on and off: water
   from the Aegean to Marmara and from Marmara to the Black Sea.
4. Order a group from the Black Sea to the Aegean: it plots a route and sails it.
   Zoomed in, the group keeps to the water all the way; so do the supply lines'
   middle. DCM draws lines that share a way 1 nm apart, wider than the
   Bosporus, so the outer ones still lie on its banks: drawing only.
   `Player.log`: "ship routes in the straits installed".
5. A battle, or a mission placed in the editor, in each strait: a ship sails
   through on its own route; the shores, depths and frame rate look right.
6. An older GCO save loads, and its Black Sea groups can be sent out.

## Text for the next version's section of SEST_RUNTIME_README.txt

    Turkish Straits: the game's terrain is land across the narrows of the Dardanelles and the
    Bosporus. Both are now open from sea to sea along the real shoreline, on the maps and in
    battle (TurkishStraits=0 brings back the game's own terrain). The game's files are not
    changed. Shoreline: GSHHG, Wessel and Smith.
