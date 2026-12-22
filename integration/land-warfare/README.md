# Land warfare

Land fronts, each nation's ground forces and a census of land units, handed in
for MNO 1.2.3. Nothing here is installed or published, and nothing
here has been played: the Global Command Operations fronts that MNO 1.2.2
published are still recorded as compiled, not verified in play.

    python3 integration/land-warfare/land_warfare.py check
    python3 integration/land-warfare/land_warfare.py campaigns --out NEW_FOLDER
    python3 integration/land-warfare/land_warfare.py apply CAMPAIGN.json --out NEW.json
    python3 integration/land-warfare/land_warfare.py census
    python3 integration/land-warfare/land_warfare.py sources

## What is here

| File | What it holds |
| --- | --- |
| `theatres.json` | The land fronts (Korea, High North) as places, sides, a start line and divisions. Format `mno-land-theatre/1`. |
| `forces.json` | For 34 nations, the land units that stand for their garrison, air defence and troops, with how close each is to what the nation fields and where that was checked. Format `mno-land-forces/1`. |
| `land_warfare.py` | The checks, the compiler to Dynamic Campaign Mod's campaign keys, the census and the source look-up. |
| `campaigns.json` | The SHA-256 of each campaign definition the compiler writes. |

## What changes for a player

Only the `ground` section of the three GCO campaigns: `garrisons`,
`airDefence` and `troops`. In 1.2.2 and 1.2.3, 27 of the 30 blue nations other
than the United States field its M1, Bradley and Vulcan as their troops, and five
of the six red nations other than China field its ZTZ-99A, ZBD-04A, PGZ-09 and HQ-9. With
`forces.json` applied, 33 of the 38 nations change at least one list: Norway
fields Leopard 2A4 and NASAMS, South Korea the K2, North Korea T-55s, BM-21 and
S-200, Iran T-72M1 and S-300PMU2, Indonesia Leopard 2A4, Marder and NASAMS, and
so on. The garrison sizes, the fronts, the purchase list and every other key
are byte for byte those of 1.2.3. The United States, France, the United
Kingdom and New Zealand keep their lists.

Of the 162 entries, 116 are systems the nation has in service, 19 are the
closest type the pack has, and 27 are stand-ins where the pack has nothing of
the kind (no Merkava, Ariete, CV90, K21, PzH 2000 or K9). Each 'in service'
entry names an English Wikipedia article and the words in it that support the
entry; `sources` fetches the articles and found all of them on 22 December
2026. That look-up shows the article names the system for that nation. It is
not a count of vehicles and not a second source.

Two effects on play to watch for in the first test: red air defence is weaker
where it becomes historical (North Korea's S-200 and S-75, Vietnam's
S-300PMU1 and Indonesia's NASAMS in place of the HQ-9), and Turkey's S-400
puts a Russian system on the blue side.

Every unit comes from the game or from a mod in the published standard list
(`docs/releases/1.2.2/update/LOAD-ORDER.txt`), and every air-defence launcher
that needs an outside radar has that radar in the same list; `check` refuses
the data otherwise. The land grid files of the campaigns are not touched.

## The fronts

`theatres.json` compiles to exactly the `landGridOrigin`, `landNations`,
`landWar` and `divisionTemplates` keys that 1.2.2 published, for all three
campaigns. Until now those keys existed only inside the frozen campaign files.
The compiler refuses a division or supply city on the enemy side of the start
line, and refuses a second front in one campaign: a new front needs the
campaign's land grid files (`land_borders.bin`, `land_cells.bin`,
`land_raster.bin`) rebuilt to cover it, they are not in this repository, and
how Dynamic Campaign Mod makes them has not been read yet.

## The census

`census` counts the land units of every mission by side and by what they are
(site, air defence, missile, radar, ground). On this branch: 84 missions, 14
with any enemy land unit, three with tanks or other ground units on either
side. The three GCO campaigns have one front and six divisions each.

Why those 70 missions have none: read one by one, their shores are the
player's own (Pakistan's coast in Makran Line, Australia's and New Zealand's
in Southern Reach and Tasman Shield), or there is no shore (the Southern
Ocean, the open Tasman, the Banda Sea), or the mission is a no-fire encounter
that an armed shore battery would break. The missions whose story has an enemy
ashore (Jolo, the Drone Yard, the Aborlan battery, Rig Seventeen, the Open
Door, Second Ring, Ballistic Shield) already place one. So no mission is
changed here.

## What Dynamic Campaign Mod checks about a land grid

Read from the decompiled mod, version 1.0.4 (the published item needs 1.0.6,
not read): `land_cells.bin` carries a hash of the campaign's bounds,
`landGridOrigin`, straits, `landNations`, every base's id, kind and position,
and the key cities. When campaign.json no longer gives that hash the mod logs
`Land map: the land cells of '...' were baked from an older campaign.json` and
goes on with the grid it has. The `ground` section and the divisions are not
in the hash. Adding bases to a campaign therefore draws that warning until
the grid is baked again. The baker (the mod author's `tools/LandBake`) is not
in the mod, and the tool that made the 1.2.2 grids is not in this repository,
so a front for a country the grid does not hold (Norway and Russia in the
world campaign) cannot be added from here.

## Layers

The two data files name nothing of Sea Power or Dynamic Campaign Mod except
unit ids. `land_warfare.py` keeps what knows Dynamic Campaign Mod's format in
one part and what knows Sea Power's files in another. A different host reads
the same two files through its own compiler.

Reuse outside MNO: the two formats and the portable part of the tool are
SEST-DEV's own work under this repository's MIT licence. The unit ids, the
unit files they point to and the published campaign files belong to the game
and to the Workshop authors and are not reusable outside MNO. Wikipedia text
is not copied here, only article names.

## Tests

`tools/tests/test_land_warfare.py` (11 tests).
