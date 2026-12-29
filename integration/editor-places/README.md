# Mission editor places

MNO's lists of places for the mission editor's map, and the tool that writes them.

The owner's ask (19 December 2026): "when I come into the mission editor, I want to see all of these
bases, locations, strategic points across the globe, not just nicely shown in Europe. And the default
time is modern day."

## What the player gets

Three settings in `plugins/sest_runtime.ini`, all on by default (MNO Runtime, `EditorDefaults.cs` and
`EditorPlaceZoom.cs`):

| Setting | What it does | Values |
| --- | --- | --- |
| `EditorModernDate` | A new mission starts today at 10:00 instead of 26 June 1985, and the year list runs to 2040 (ten years past today once that is later). A mission you open keeps its own date. | `1` today, `YYYY-MM-DD` that day, `0` the game's 1985 |
| `EditorWorldPlaces` | The editor's map also shows the game's other lists of places and MNO's lists. | `1` every list, `0` the game's map, or names with commas: `game,naval-bases,points` |
| `EditorPlacesByZoom` | A place is shown from the zoom at which its marker and name have room, and more join as you zoom in. | `1` every place by zoom, `added` only the places MNO adds give way, `0` every place at every zoom |

Only the map changes. The lists a mission records (its Background Data) stay the game's own, so a
mission made with MNO opens without it.

## Where the places come from

| List | Places | Source |
| --- | --- | --- |
| the game's own | 10 lists today (Europe, British Isles, Middle East, Oceania, western Soviet Union, three US coasts, Asia's ports, Soviet Far East) | Read on the player's PC from the game's `campaigns` folder. A list counts when every place has `Location` and `Nation` and only a city list's keys, so a list a game update adds shows up with no change here. |
| `naval-bases.ini` | 112 naval bases and ports | The three GCO campaigns (`bases`, kinds NavalBase and Port) |
| `air-bases.ini` | 163 air bases | The same (`bases`, kind AirBase) |
| `cities.ini` | key cities no game list shows | The same (`keyCities`), less any within 15 km of a place the game already lists |
| `world-cities.ini` | 347 national capitals and cities of a million people or more | `world.json`: Natural Earth 1:50m populated places (public domain), less any city a list already names or shows as a town within 25 km under another spelling. A base or a strategic point beside a city does not stand for the city. A city with a major port within 15 km takes the port marker (49 do) |
| `world-ports.ini` | 65 major ports | `world.json`: the 295 ports of `major-ports.txt` (the fifty busiest container ports, then MNO's choice of the main commercial, energy and fleet harbours of every coast), each placed where Natural Earth has it (286 of them; public domain), less any whose city, naval base or other marker within 15 km already shows the harbour |
| `world-airports.ini` | 162 major airports | `world.json`: Natural Earth 1:10m airports of type major and its first three ranks (170), less any within 15 km of an air base above |
| `points.ini` | 99 straits, canals, capes, islands and other strategic points | `places.json`: each point with where its coordinates come from, the English Wikipedia article of that name (71 points) or Natural Earth's 1:10m physical labels (28 points, public domain) where the article prints none |

GCO is read as built in `integration/world-sandbox/SEST_World_Campaign`, which ships in the same item:
run the tool again when its bases change. (Until 1.2.14 it was read from the newest release record, which
lags a release behind, and four new naval bases were missing.) The two regional campaigns, no longer
shipped, are read from the last release record that has them. Base positions are the campaigns' own; some are rounded to a tenth of a degree there (about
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

## Places by zoom

The editor draws every place of its lists at every zoom, each with a marker and its name, and it
opens with the whole globe in view. With 1,307 places (175 in the game's own two lists, most of them
in Europe and around the Gulf, and 1,132 added here) their names lay over each other in a heap: the
owner's play test of 23 December 2026 showed it, and the 1.2.3 test had noted it over Europe and the
USA. `EditorPlacesByZoom` shows a place from the zoom at which its marker and name have room beside
the places already shown (`EditorPlaceZoomRules.ShownFrom`):

| Zoom | Places shown |
| --- | --- |
| 3 | 129 |
| 4 (the editor's opening view) | 276, about half of them on the side of the globe in view |
| 5 | 490 |
| 6 | 705 |
| 7 | 880 |
| 8 | 1,000 |
| 9 and closer | all 1,307 |

Who shows first where two would lie over each other: the lists the mission records, then a list of
the player's own, MNO's naval bases, air bases and strategic points, the game's other lists, and
last key cities, ports, capitals and airports. Zooming in only adds places and zooming out only takes
them away, and it depends on the zoom alone, not on where the globe is turned, so nothing flickers.
Towards the rim of the globe places draw closer together than the rule allows for, so names can
still touch there.

Nothing of the game is replaced. The map draws the places in `MissionEditorModel.Cities`, a list
nothing else in the game reads; the Runtime takes the places with no room out of that list and puts
them back, each in its old position, as the map's zoom changes. The lists a mission records are not
touched.

To add a point, add it to `places.json` with its source and run the tool. A player can add a list
too: any `.ini` of the same form in `plugins/editor-places` is shown.

## The same places on the other maps

`WorldPlaces=1` in `plugins/sest_runtime.ini` (`WorldPlaces.cs`, `WorldPlacesRules.cs`) carries these
lists, the canals and the names of 94 seas to the game's other maps. It draws on each open map and
changes nothing of the game: nothing can be clicked, and no mission or save knows of it.

| Map | Canals | Seas | Bases and places |
| --- | --- | --- | --- |
| Task Force planning, Instant Action, briefings | yes | yes | yes |
| Mission editor | yes | yes | the editor draws them itself |
| The game's dynamic campaign | yes | yes | no |
| GCO | yes | GCO's own | GCO's own |
| Battle | yes, with their names | with the Layers entry "Bases and places" (off at first, kept as left) | the same |

`WorldPlaces=canals` draws the canals only, `0` nothing. A canal that `ShippingCanals=0` or
`TurkishStraits=0` closes is not drawn. The seas are Natural Earth's oceans, seas, gulfs and bays
(1:50m, public domain): `build_seas.py` picks `seas.json` from them and writes `WorldSeas.g.cs`. A sea
that GCO's map names lies where GCO has it.

## Commands

    python3 integration/editor-places/build_places.py            # write editor-places/*.ini
    python3 integration/editor-places/build_places.py --check    # fail when they are out of date
    python3 integration/editor-places/build_places.py --census   # counts, and the game's own lists
    python3 integration/editor-places/build_seas.py              # write runtime/WorldSeas.g.cs from seas.json (--check as above)
    python3 integration/editor-places/build_seas.py <folder>     # pick seas.json again from Natural Earth's geojson folder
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
