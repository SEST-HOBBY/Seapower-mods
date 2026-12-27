# Canals, bases and places on the maps, 27 December 2026

The owner, 27 December 2026: "also canal and upgraded world map for everything
like the bases in mission editor etc."

Until now only GCO and the mission editor showed bases, and no map showed a canal
from far out: the game draws a wide view from heights three miles apart.

## What it does

- **One layer for the maps** (`runtime/WorldPlaces.cs`, `WorldPlacesRules.cs`).
  Light blue lines for the canals and straits ships can pass; an anchor for a naval
  base, an aircraft for an air base, a square for a port, a dot for a city, a diamond
  for a strait or island; the names of 94 seas. Names join as you zoom in.
- **Where.** Task Force planning, Instant Action and briefings: all of it. Mission
  editor and the game's dynamic campaign: canals and seas (the editor draws its places
  itself). GCO: the canals. A battle: the canals with their names; the map's Layers
  menu has an entry "Bases and places", off at first and then kept as you leave it.
- **The mission editor's lists** (`integration/editor-places`) gain Gdynia, Su'ao,
  Hakodate and Katsuren, which GCO has had since 1.2.14, and Kiel, Corinth, the Little
  Belt, the Kanmon Strait, Kola Bay and the Goulet de Brest: 1,307 places in all.
- `WorldPlaces=canals` draws the canals only, `0` nothing. Nothing on the layer can be
  clicked, nothing of the game is patched, and no mission or save knows of it.

## Checked outside the game

- `tests/WorldPlacesTests.cs` on both game versions (0.9.3-261116 and 261216b): what
  each map gets, 1,397 names of which none lies on another at any whole zoom level, the
  marks, and that every member of the game's maps the drawing uses is there.
- The names and marks drawn on a globe by the same rules and looked at, at zoom 3 to 7.
- `tools/tests/test_editor_places.py`, except the copy in `integration/dist`, which the
  release build makes again.

Not run in the game: how it looks there, and what it costs while a map moves, is open.

## Play test

1. `Player.log` at start: "canals, bases and places installed". At each kind of map,
   once: "drawing on the map ...".
2. Task Force planning of any campaign: bases, cities and sea names on the globe; zoom
   in on Suez and Kiel: a light blue line where the canal is.
3. Mission editor: the canals and seas are there, no place shows twice.
4. GCO: the canals as light blue lines, everything else as before.
5. A battle: open the map, Layers, "Bases and places" on. Start another battle: still on.
6. Move and zoom each map: it stays smooth.

## Known limits

- Close to the rim of the globe names can touch; past 72 degrees from the middle they
  are left out.
- A base that changes hands or is destroyed in a campaign keeps its plain mark here:
  the layer shows the world, not the war.
