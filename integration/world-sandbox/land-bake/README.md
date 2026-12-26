# Land grid bake for Global Command Operations

Dynamic Campaign Mod (DCM, Workshop 3813157776) reads three baked files beside
a campaign's `campaign.json` for its land war: `land_cells.bin`,
`land_raster.bin` and `land_borders.bin`. Its Campaign Editor writes them on
save. MNO builds `campaign.json` with Python, so they are baked here.

`land_cells.bin` stores a hash of what it was baked from. When `campaign.json`
no longer gives that hash, DCM logs at every campaign start

    Land map: the land cells of 'Global Command Operations (GCO)' were baked
    from an older campaign.json (its land, bases, cities or straits)

and goes on with the old grid. MNO 1.2.2 to 1.2.5 shipped the 1.2.2 grid
(campaign hash `96d69ed91b3dd941`) while bases were added, so every log had
that line (play test of 25 December 2026).

## When to bake again

Bake again when any of these changes in `campaign.json`:

- `bounds` or `landGridOrigin`
- a strait that is not a land link
- `landNations`
- a base's `id`, `kind`, `lat` or `lon`, or the order or number of bases
- a key city (`keyCities`, or the cities of a `landWar` region)

- the country list `countries.json` here, or the borders it is read with. DCM
  stores a hash of the list and never compares it, so nothing in the game would
  say that a border is out of date; `land_map.py check` does

Forces, fleets, prices, the `ground` section and the divisions are not inputs.
`land_map.py` computes the same hash in Python: `build_regions.py` stops the
build when the committed bake no longer fits, and
`tools/tests/test_gco_land_map.py` fails.

## How

The program calls DCM's own `LandBaker.BakeCampaign` by reflection, with the
arguments its Campaign Editor passes on save. Run with DCM 1.0.6 on the MNO
1.2.2 `campaign.json` it gives the three published 1.2.2 files byte for byte
(checked 25 December 2026).

    dotnet build -c Release integration/world-sandbox/land-bake
    dotnet integration/world-sandbox/land-bake/bin/Release/net8.0/land-bake.dll \
        <Workshop>/3813157776/DynamicCampaignMod.dll \
        <campaign folder>/campaign.json \
        "<Sea Power>/Sea Power_Data/StreamingAssets/original/terrain/data/lowres.raw" \
        <world folder> \
        integration/world-sandbox/land-bake/baked/sest-world-regions-2028

`--hash <DynamicCampaignMod.dll> <campaign.json>` prints the hash DCM wants,
without baking. The world folder holds the country list and the borders:

- `countries.json` from this folder. It is MNO's own, with the borders of today
  (DCM's own list has those of 1972 and 1985, with the Soviet Union in one
  piece) and big countries cut to what a front can reach, which keeps the grid
  small. It is made from `land-warfare/theatres.json`:
  `python3 integration/land-warfare/land_warfare.py countries --out integration/world-sandbox/land-bake/countries.json`
- Natural Earth 1:50m country borders, version 5.1.1 (public domain,
  `50m_cultural/ne_50m_admin_0_countries.zip`), the same shape files as in
  DCM's `editor/world`: both give borders hash `dae6413636edc9c0`.

DCM's DLL, its world folder and the game's heightmap are not ours and are never
committed: read them from an installed game. `sea_regions_world.json` must sit
beside the campaign folder, as in the item.

**Waiting for a bake.** The land war of 26 December 2026 (15 countries, 7
fronts) is in the sources, and `build_regions.py` stops at the committed bake
until the grid is baked for it with the game's own heightmap. A trial with a
flat stand-in for the heightmap gave 8,543 cells in five seconds.

Baked 25 December 2026 for the campaign with the Africa and Antarctica bases
(268 bases): 450 cells, campaign hash `d46f760d391b12d2`, heightmap hash
`abaf775e0a098ddb`.

## Check it in the game

The game's Mono reads a few decimals one step away from .NET 8 and then writes
them with 17 digits, so the hash made here can differ from the one the game
makes. Kadena's longitude 127.769444 did that (game 127.76944399999999, hash
`7a9218a4edb4280b` against `9cff49090f773622` here); it is 127.76944 since, and
Mono and .NET 8 agree. After a bake, start a new Global Command Operations game:
the log must hold no "baked from an older campaign.json" line. Seen clean on
25 December 2026 (Public Beta 261216b, Dynamic Campaign Mod 1.0.7).
