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
| Suez Canal | closed | open (the game's own cut) | 12,256 to 132 |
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
  points for the canals. Canals are 15 m deep, one or two points (900 m each) wide, at
  sea level and without locks. No game file is changed. `ShippingCanals=0` leaves
  this and the two route parts below out; the campaign's own passages stay.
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
6. A battle in or beside Panama or Kiel: water, banks and frame rate look right.
7. An older GCO save loads, and its groups can be sent through.

## Text for the next version's section of the change notes

    The Suez, Panama, Kiel and Corinth canals, the Oresund, the Little Belt, the Kanmon
    Strait, the Strait of Magellan and the ways into Severomorsk and Brest are open in Global
    Command Operations, for both sides and for supply routes. San Diego reaches Panama
    directly. Ships too big for Panama, Kiel or Corinth go round, and you are told why.
    Shoreline: GSHHG, Wessel and Smith.

Sources for the sizes and rules: Panama Canal Authority (vessel requirements);
https://en.wikipedia.org/wiki/Panamax, https://en.wikipedia.org/wiki/Kiel_Canal,
https://en.wikipedia.org/wiki/Corinth_Canal,
https://en.wikipedia.org/wiki/Convention_of_Constantinople.
