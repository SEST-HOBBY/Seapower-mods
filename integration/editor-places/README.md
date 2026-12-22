# Mission editor places

MNO's lists of places for the mission editor's map, and the tool that writes them.

The owner's ask (19 December 2026): "when I come into the mission editor, I want to see all of these
bases, locations, strategic points across the globe, not just nicely shown in Europe. And the default
time is modern day."

## What the player gets

Two settings in `plugins/sest_runtime.ini`, both on by default (MNO Runtime, `EditorDefaults.cs`):

| Setting | What it does | Values |
| --- | --- | --- |
| `EditorModernDate` | A new mission starts today at 10:00 instead of 26 June 1985, and the year list runs to 2040 (ten years past today once that is later). A mission you open keeps its own date. | `1` today, `YYYY-MM-DD` that day, `0` the game's 1985 |
| `EditorWorldPlaces` | The editor's map also shows the game's other lists of places and MNO's lists. | `1` every list, `0` the game's map, or names with commas: `game,naval-bases,points` |

Only the map changes. The lists a mission records (its Background Data) stay the game's own, so a
mission made with MNO opens without it.

## Where the places come from

| List | Places | Source |
| --- | --- | --- |
| the game's own | 10 lists today (Europe, British Isles, Middle East, Oceania, western Soviet Union, three US coasts, Asia's ports, Soviet Far East) | Read on the player's PC from the game's `campaigns` folder. A list counts when every place has `Location` and `Nation` and only a city list's keys, so a list a game update adds shows up with no change here. |
| `naval-bases.ini` | naval bases and ports | The three published GCO campaigns (`bases`, kinds NavalBase and Port) |
| `air-bases.ini` | air bases | The same (`bases`, kind AirBase) |
| `cities.ini` | key cities no game list shows | The same (`keyCities`), less any within 15 km of a place the game already lists |
| `world-cities.ini` | 347 national capitals and cities of a million people or more | `world.json`: Natural Earth 1:50m populated places (public domain), less any city a list already names or shows as a town within 25 km under another spelling. A base or a strategic point beside a city does not stand for the city. A city with a major port within 15 km takes the port marker (49 do) |
| `world-ports.ini` | 68 major ports | `world.json`: the 295 ports of `major-ports.txt` (the fifty busiest container ports, then MNO's choice of the main commercial, energy and fleet harbours of every coast), each placed where Natural Earth has it (286 of them; public domain), less any whose city, naval base or other marker within 15 km already shows the harbour |
| `world-airports.ini` | 163 major airports | `world.json`: Natural Earth 1:10m airports of type major and its first three ranks (170), less any within 15 km of an air base above |
| `points.ini` | 93 straits, canals, capes, islands and other strategic points | `places.json`: each point with where its coordinates come from, the English Wikipedia article of that name (65 points) or Natural Earth's 1:10m physical labels (28 points, public domain) where the article prints none |

The campaigns are read from the newest release record under `docs/releases`, which is what players
have. Base positions are the campaigns' own; some are rounded to a tenth of a degree there (about
10 km), which suits a theatre map and is coarse at harbour scale.

A strait or canal has `Nation=International`. An island or cape has the country that administers it
today; a group with several claimants and no single administrator (Spratly Islands, Paracel Islands,
Scarborough Shoal) has `International`. The game only stores the name: nothing in play depends on it.

`world.json` is written by `select_world.py` from Natural Earth's GeoJSON files and committed, so the
build needs neither those files nor the network. Natural Earth names no country for a port or an
airport; each takes the country whose outline (Natural Earth 1:10m countries) it lies in, and a quay
just off an outline the nearest one. Natural Earth draws borders as they are held on the ground, and
the lists follow it: Sevastopol reads Russia and Berbera Somaliland for that reason alone.

Which ports are major is MNO's own list, `major-ports.txt`, because Natural Earth ranks ports by the
calls of all ships: by its ranks Saint-Tropez and Cabo San Lucas came before Savannah, Algeciras and
Sevastopol. The list names a port and its nation, and the tool refuses a port whose Natural Earth
position lies in another nation, so one Plymouth cannot stand in for the other. Nine listed ports are
not in Natural Earth and are left out (`not_in_natural_earth` in `world.json`): Ashdod, Dampier,
Felixstowe, Gioia Tauro, Hambantota, Koper, Mundra, Ras Tanura, Sihanoukville. To add a port, add a
line to `major-ports.txt` and run `select_world.py`, then `build_places.py`.

The three world lists are for finding your way on a map that was empty outside Europe. A player who
finds the map too full can name the lists to show in `EditorWorldPlaces`.

To add a point, add it to `places.json` with its source and run the tool. A player can add a list
too: any `.ini` of the same form in `plugins/editor-places` is shown.

## Commands

    python3 integration/editor-places/build_places.py            # write editor-places/*.ini
    python3 integration/editor-places/build_places.py --check    # fail when they are out of date
    python3 integration/editor-places/build_places.py --census   # counts, and the game's own lists
    python3 integration/editor-places/select_world.py <folder>   # pick world.json again from Natural Earth's geojson folder

`tools/tests/test_editor_places.py` runs `--check` and the list rules. The Runtime side is tested by
`integration/beta-feature-parity/tests/EditorDefaultsTests.cs` in the review suite.

## Shipping

`editor-places/*.ini` ship as `plugins/editor-places/*.ini` in the MNO item, beside
`SEST.RuntimeFixes.dll`: the campaign pack's builder copies them there with the Runtime's other files
(`write_runtime_fixes` in `integration/campaign/build_pack.py`), and `tools/tests/test_editor_places.py`
fails when the pack's copies differ from these. The Runtime names them to the editor's loader by the
way from the game's `StreamingAssets/original` folder to the mod folder, which exists whenever both
are on the same drive (Steam keeps Workshop items in the game's own library). On another drive the
lists are left out and the log says so; the game's own lists still show.
