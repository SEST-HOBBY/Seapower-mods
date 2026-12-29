# Shipping canals in GCO: hand-over and play test

Owner's report, 27 December 2026, playing Global Command Operations (GCO): "I've
also noticed a lot of the other major shipping canals are not there or able to
be traversed." It follows the Turkish straits (`turkish-straits-20261226.md`)
and uses the same method. **Not run in the game yet.**

## What was closed, and why

89 canals and straits were asked of Dynamic Campaign Mod's (DCM) own route
planner, with the game's own coarse map (one height each 0.05 degree). Land on
that map, or in the game's battle terrain, or both:

| Passage | Campaign routes | Battle terrain | Way through, before and now (nm) |
|---|---|---|---|
| Suez Canal | closed | the game's own cut, closed to ships | 12,256 to 132 |
| Panama Canal | closed | not there, nor Gatun Lake | 10,526 to 78 |
| Kiel Canal | closed | not there | 469 to 96 |
| Corinth Canal | closed | not there | 374 to 40 |
| Oresund | closed | open | 204 to 72 |
| Little Belt | closed | shut at its narrows | 110 to 62 |
| Kanmon Strait | closed | shut at its narrows | 474 to 32 |
| Strait of Magellan | closed | open | 614 to 360 |
| Kola Bay (Severomorsk) | closed | open | none to 34 |
| Goulet de Brest | closed | shut by one point | none to open |

Open before, and left alone: Gibraltar, Great Belt, Kerch, Messina, Bonifacio,
Dover, the Solent, Bab el-Mandeb, Hormuz, Tiran, Malacca, Singapore, Sunda,
Lombok, Makassar, San Bernardino, Surigao, Taiwan Strait, Tsugaru, Soya, Bohai,
Torres, Bass, Cook, Bering, Kara Gate, Vilkitsky, Florida, Windward Passage,
Puget Sound, St Lawrence and others. Still closed, and small: the Cape Cod and
Chesapeake and Delaware canals, the Beagle Channel, San Francisco Bay,
Hamburg, Yugorsky Shar and Matochkin Shar.

"Battle terrain: open" means open to ships. A battle lays its own ground over the
game's heights, 930 m from point to point, turned and smoothed, and a canal one
point wide closes on it. That is so for the game's own cut at Suez as well.

A second obstacle: GCO's map ends in the Pacific at 100 to 102 west, and DCM
plans no route over that edge. San Diego could not have used Panama.

## What changed

- **Campaign** (`integration/world-sandbox/shipping_canals.py`): the ten passages
  as DCM's own `straits`, along the real lines (`integration/straits/trace_canals.py`,
  `canals.json`), and four names on the map. `sectors.bin` baked again;
  the land grid stays valid. Older saves load: DCM reads `straits` from the
  campaign, not from the save.
- **Terrain** (`runtime/Straits.cs`): the missing points become water while the
  game loads its tiles, on the zoomed-in maps and in battle: five tiles, 586
  points for the canals, at sea level and without locks. No game file is changed.
  `ShippingCanals=0` leaves this and the two route parts below out; the
  campaign's own passages stay.
- **Room for ships in a battle** (owner, 27 December: "are we sure that they are
  wide enough for ships to get through or path through?"; the first version of
  this change was not). Suez, Panama, Kiel, Corinth, the Little Belt, the Kanmon
  Strait and the Goulet de Brest are now also added to the game's own terrain edits
  (2,989 points, `CanalChannels`), about 1 km wide. Real canals are 25 to 300 m
  wide; the game's ground cannot show that. Measured with
  `integration/straits/check_battle.py`, a copy of the game's steps, for battles at
  12 chance places round each: the free width with 12 m of water, a carrier's draught.

  | Passage | Game alone | With the change |
  |---|---|---|
  | Suez Canal | 0 m | 1,204 to 1,236 m |
  | Panama Canal | 0 m | 769 to 831 m |
  | Kiel Canal | 0 m | 831 to 978 m |
  | Corinth Canal | 0 m | 655 to 832 m |
  | Little Belt | 0 m | 899 to 1,207 m |
  | Kanmon Strait | 0 m | 1,089 to 1,244 m |
  | Goulet de Brest | 0 to 1,177 m | 1,176 to 1,522 m |
  | Bosporus | 307 to 437 m | 343 to 486 m |
  | Dardanelles | 1,080 to 1,391 m | 1,465 to 2,163 m |
  | Kola Bay, Oresund, Magellan | 1,177 m or more | the same |

- **Finding the way in a battle.** The game has none for ships, here or anywhere:
  they sail straight from waypoint to waypoint, and stop where they touch the
  ground. A canal needs a waypoint at each bend (Kiel has about 30 small ones,
  Panama 11, Suez 6, Corinth 3), and ships in single file, because a wide
  formation does not fit.
- **Routes** (`runtime/StraitsRoutes.cs`): kept on the middle of the water.
- **The map's edge** (`runtime/CanalRoutes.cs`): a ship's route crosses it where
  that is shorter. Supply lines do not: DCM would draw them across the world.
- **Who may pass** (`runtime/CanalRoutes.cs`, `CanalLimits=0` = everyone):
  - Size, by `Length` and `Beam` in the unit's own file: Panama 370.33 x 51.25 m,
    Kiel 235.5 x 32.5 m, Corinth 17.6 m wide. Every aircraft carrier goes round
    Panama; Suez takes every warship.
  - Side, in GCO only: Kiel, Corinth and the Kanmon Strait are closed to the
    enemies of Germany, Greece and Japan, by the sides being played. In the
    first test run Chinese and North Korean warships sailed to Tokyo through
    Japan's Inland Sea. Suez, Panama and Magellan are open to all in war by treaty.
  - A player's group that goes round for either reason gets one message that says so.

**Balance.** Both sides' ships and supply routes use the passages. The 171
supply routes of the start (287,575 nm) become 173 (272,729 nm): Kings Bay to
Iquique 9,272 to 3,524, Portsmouth to Eckernfoerde 850 to 495, and Brest and
Punta Arenas get one for the first time.

Voyages with this Runtime, before and now: San Diego to Norfolk 7,743 to 4,658
(a carrier still 7,743), Toulon to Djibouti 9,837 to 2,885 (a carrier too),
Tahiti to Iquique 8,399 to 4,465, Sydney to Valparaiso 7,527 to 6,123.

## Checked outside the game

DCM 1.0.7's own code with the game's own coarse map and this Runtime:

- Destroyers sent from San Diego to Norfolk crossed the edge and Panama and
  arrived; a carrier with the same order went round, with its message; a carrier
  sailed from Toulon to Djibouti through Suez.
- Ten campaign days of both sides ran without an error, as fast as before.
- A career saved on today's campaign loaded on the new one, its group sailed on,
  and a new order took Suez.
- `tests/StraitsTests.cs`, `StraitsRoutesTests.cs`, `CanalRoutesTests.cs`.

The first order on a new long way takes a few seconds to plan (up to about 7
here; the mod alone takes 2 to 3); the same way again takes none.

For the integrator: no DLL is in this change. Rebuild the Runtime (1.26.0, as in
PRs 126 and 127) and the two plugins that pin its hash. GCO's `campaign.json`
and `sectors.bin` go together. PR 126 changes `campaign.json` too: after merging
both, run `build_regions.py`; `sectors.bin` stays valid, because it depends only
on the bounds, regions and straits.

## Play test

1. `Player.log` at start: "Straits and canals installed: open on the map and in
   battle in 5 terrain tiles", "ship routes in the straits installed", "the
   map's edge in the campaign's ship routes installed", "the canals' limits installed".
2. GCO, campaign map: Suez Canal, Panama Canal, Kiel Canal and Strait of Magellan
   are named. Zoomed in, there is water from sea to sea. Zoomed out the map is
   too coarse to show them. No warning that `sectors.bin` is stale.
3. Order a destroyer group from San Diego to Norfolk. The route goes down the
   coast, over the Pacific edge without a line across the world, and through Panama.
4. Order a carrier group the same way: it goes round, with one message.
5. Send a group through Suez and one through Kiel; they keep to the water.
6. A battle in or beside Suez, Panama or Kiel: `Player.log` has "Shipping canals: 2989
   points of battle ground set"; water, banks and frame rate look right, and a
   destroyer with a waypoint at each bend sails through without a stop.
7. An older GCO save loads, and its groups can be sent through.

## Text for the next version's section of the change notes

    The Suez, Panama, Kiel and Corinth canals, the Oresund, the Little Belt, the Kanmon
    Strait, the Strait of Magellan and the ways into Severomorsk and Brest are open in Global
    Command Operations, for both sides and for supply routes. San Diego reaches Panama
    directly. Ships too big for Panama, Kiel or Corinth go round, and you are told why.
    In battles the canals, Suez among them, are now wide enough for ships.
    Shoreline: GSHHG, Wessel and Smith.

Sources for the sizes and rules: Panama Canal Authority (vessel requirements);
https://en.wikipedia.org/wiki/Panamax, https://en.wikipedia.org/wiki/Kiel_Canal,
https://en.wikipedia.org/wiki/Corinth_Canal,
https://en.wikipedia.org/wiki/Convention_of_Constantinople.
