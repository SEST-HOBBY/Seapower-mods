# Sector map bake for Global Command Operations

Dynamic Campaign Mod (DCM, Workshop 3813157776) reads a baked raster,
`sectors.bin`, beside a campaign's `campaign.json` when the campaign has
`fleets` and `seaRegions`. Its Campaign Editor writes the file on save. MNO
builds `campaign.json` with Python, so the file has to be baked here.

Without `sectors.bin` DCM starts the campaign with no fleet and no sector in
the command tree (`CampaignSim` sets `state.Sectors = null`,
`CommandTree.SyncSectors` returns at once). A Career then runs, but everything
that needs a sector commander fails without a word. The case players met: a
ship requested at Captain is approved and delivered, the message says she
"sails to join" the player's task force, and she stays in port under the
Theatre, because `Commander.SendToJoin` returns false for a group that has no
sector above it.

## When to bake again

`sectors.bin` stores a hash of its inputs. Bake again when any of these
changes:

- `bounds` or `straits` in `campaign.json`
- a region's `id` or `areas` in `sea_regions_world.json`, or the order of the regions
- the game's `lowres.raw` (DCM warns once at campaign start; the map still loads)

Bases, forces, fleets, prices and career starts are not inputs.
`tools/tests/test_gco_sector_map.py` fails when the stored hash no longer fits
the campaign, and when a base or career start falls outside every sector.

## How

The program calls DCM's own `SectorMap.Bake` and `SectorMap.Write` by
reflection, with the two constants the Campaign Editor writes (tool hash and
note). Run with DCM 1.0.6 on DCM's own campaigns it gives their published
`sectors.bin` byte for byte (Black Sea tutorial and East Asia 1985, checked
24 December 2026).

    dotnet build -c Release integration/world-sandbox/sector-bake
    dotnet integration/world-sandbox/sector-bake/bin/Release/net8.0/sector-bake.dll \
        <Workshop>/3813157776/DynamicCampaignMod.dll \
        <campaign folder>/campaign.json \
        "<Sea Power>/Sea Power_Data/StreamingAssets/original/terrain/data/lowres.raw" \
        <campaign folder>

Then take the Caspian Sea out of the sea sectors:

    python integration/world-sandbox/sector_map.py finish <campaign folder>/sectors.bin

DCM gives every water pixel to a region, and names each sector on the campaign
map at its sea pixel farthest from land. No fleet can reach the Caspian, but it
is wider than the Black Sea, so "BLACK SEA" was printed on it (owner's
screenshot, 26 December 2026). `finish` clears the sea bit of those pixels and
places the two names again by DCM's own rule (`SectorMap.LabelPoints`; the
same code gives DCM's points for the sectors it was compared on). `check`
fails on a bake that was not finished.

Then copy the new file to `baked/sest-world-regions-2028/sectors.bin` in this
folder and commit it. That copy is the source: `build_regions.py` copies it
beside the campaign on every build (`sector_map.install`) and stops the build
when it no longer fits, so `tools/build_all.py --from-scratch`, which deletes
the pack folders, brings it back by itself.

`sea_regions_world.json` must sit beside the campaign folder, as in the item.
DCM's DLL and the game's heightmap are not ours and are never committed: read
them from an installed game. The tool hash `e12854ceab6e9f3b` is the one DCM
1.0.6's editor writes; pass another as the fifth argument for a later DCM.

Baked 27 December 2026 with DCM 1.0.7, for the new `straits`
(`turkish_straits.py`, `shipping_canals.py`): 40 sectors over 3583 x 1683
pixels, campaign hash `117a942f7eb56622`, heightmap hash `abaf775e0a098ddb`.
The canals changed 102 pixels and no sector's name moved; `finish` takes out the
Caspian's 8,099. The heightmap on the PC is dated 8 February 2026, older
than both game builds MNO supports, so one bake serves both.
