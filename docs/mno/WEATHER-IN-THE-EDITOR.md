# Weather in the mission editor

WX symbols are in MNO since 1.2.7. The editor's own ice and weather map (the
next section) is in MNO since 1.2.12, on the stable Public Beta (played on
0.9.3-261216b, 27 December 2026; review tests `editor-sea-ice-and-weather` and
`placed-weather`).

The owner's ask (25 Dec 2026): bring MNO's weather into the scenario editor,
in a way that is effective, enjoyable and realistic. Chosen the same day:
weather zones drawn in the editor, the simplicity of one switch for detailed
weather that is randomised or extrapolated instead of a single state for the
whole operation, and historical data by region.

## The editor's map: sea ice and weather

The owner's ask (27 Dec 2026): turn the weather on in the editor and customise
it, and see the world's sea ice for the date entered.

The editor's globe draws two layers, both on when the editor opens:

- **Sea ice** for the mission's date: the ice edge, the heavy pack (where
  submarines cannot surface) and a fill by concentration, from the same model
  that battles and the campaign map use. Change the date and the ice changes.
  The cursor gives the concentration at a point.
- **Weather.** From far out, the world on an example day for that date, as
  MNO's world weather map (`WORLD-WEATHER-MAP.md`): cloud as from a satellite,
  rain by its rate, snow, the night side, and the date's ice under the cloud.
  The cursor reads it out in words. With `WorldWeatherMap=0`, or where the
  picture cannot be drawn, plain areas instead: rain and snow (blue),
  thunderstorms (orange), fog (grey), gales of 34 knots and more (purple
  outline). Zoomed in, the mission's own weather: your WX zones
  where they stand at the hour shown, with an example of the day's random
  showers and fog where those play, or the weather data set that covers the
  mission.

A small panel at the map's lower left, **Weather and sea ice**, has:

| Button | What it does | Changes the mission |
| --- | --- | --- |
| Sea ice, Weather | Shows or hides the layer; remembered | No |
| - 1 h, + 1 h, + 6 h | Steps up to 24 hours from the mission's start | No |
| Another example | Draws another random day of the same kind | No |
| Mission weather | Goes round automatic, detailed, historical, single | Yes: the WX switch label at the map centre |
| Add Rain, Storms, Fog, Snow | Then click the map: a zone is placed there | Yes: a circle symbol |
| Add Cyclone, Deep low | The same for a storm that crosses the mission | Yes: a circle symbol, its gale radius |
| Kind, Size, Moving, Speed | Shown for the weather zone selected in the editor | Yes: that symbol |

The panel folds away by its title. Everything it writes is an ordinary map
symbol, so it can also be typed, moved or deleted in the editor as before.

What the example is and is not: a play draws its own random cells, so the
showers shown are the right kind and number for the day, not the ones you will
meet. Zones you draw are shown as they will play. Weather set by timed Set
Weather triggers is not shown.

The world view needs Dynamic Campaign Mod (its weather model) and MNO's world
climate; without them only that part is missing.

## How it works for a mission author

The editor already has **Map Symbols**: circles, ovals, rectangles, polygons,
lines and labels you place on the map and give a text. MNO reads them. A
symbol whose text starts with **WX** is weather; every other symbol is left
alone. The game keeps the symbols through its
own saves, and a mission still opens for a player without MNO (the symbol is
then only a drawing).

### 1. Draw a weather zone

Place a shape where the weather is when the mission starts and type what it is:

| Label | What plays |
| --- | --- |
| `WX thunderstorm` | One storm the size of the shape: heavy rain and lightning in its core, storm cloud to 12,000 m |
| `WX rain, moving 090 at 15 kn` | A rain area that tracks east at 15 kn |
| `WX heavy rain 20 mm, sea 6` | A rain rate of your own and the sea state inside it |
| `WX fog, stays` | Fog that does not drift (a strait, a coast) |
| `WX squall line, 8 nm wide, moving SE at 25 kn` | On a **Line** symbol: a band of storm along the line |
| `WX showers` | Scattered showers that form, drift and die inside the shape |
| `WX thunderstorms, numerous, from 0:30 to 3:00` | Scattered storms, only for those mission hours |
| `WX snow, wind NW` | Snow, with the wind inside from the north-west |
| `WX typhoon, 95 kn, moving 320 at 14 kn` | A whole tropical cyclone on its course: the circle is its gale radius, 95 kn its strongest wind. Eye, eye wall, rain bands, sea and cloud follow it (since 1.2.15) |
| `WX deep low, winds 50 kn, moving NE at 25 kn` | A deep low: gales, rain or snow round its centre, a cold front trailing from it (since 1.2.15) |
| `WX sea state 7` | Only a rough patch of sea (radar sea clutter now; sonar once the sensor weather work is in) |

Words you can use:

- **Kind:** rain, light rain, heavy rain, thunderstorm (storm, squall), snow,
  fog; and for scattered cells inside the shape: showers, thunderstorms,
  showers and thunderstorms, fog patches, each isolated, scattered or numerous.
- **A storm that crosses the mission:** typhoon, hurricane, cyclone, tropical
  storm; deep low, storm low, gale. `95 kn`, `winds 95 kn` or `category 3` is
  its strongest wind, `named Mina` its name. Without a radius its gales reach
  100 nm. How it plays: `WORLD-WEATHER-MAP.md`.
- **Movement:** `moving 090 at 15 kn`, `moving NE`, `270/12`, `at 20 kn`, or
  `stays`. With nothing written the zone drifts with the mission's wind, as
  MNO's own showers do. The shape is where the weather is when it begins.
- **Hours:** `from 0:30`, `to 3:00`, `for 2 h`, in mission time. A zone grows
  in and dies out over up to 15 minutes.
- **Inside it:** `sea 6`, `wind NW`, `20 mm` (rain rate in mm/h).
- **Size without a shape:** a Label symbol with `WX storm radius 12` is a
  circle of 12 nm.

A single storm drawn wider than 40 nm is read as an area of thunderstorms,
because no single storm is that wide. Up to 64 weather symbols count in one
mission. Anything MNO does not understand is written to the log with the
label's text, and the rest of the label still counts.

### 2. One switch for detailed weather

Place a Label symbol anywhere with one of these:

| Label | What it does |
| --- | --- |
| `WX detailed` | The day's random showers, thunderstorms and fog banks play over the whole map, from the world climate for the mission's region and month, different each play. Add `isolated` or `numerous` for fewer or more. |
| `WX historical` | A loaded weather data set that covers the mission plays, even when the mission has timed weather of its own. With no data set on the PC, the same as `WX detailed`. |
| `WX single` | One weather for the whole map, as the plain game: no zones, no cells, no moving fronts. |

How the switches and zones combine:

- **No WX symbol at all:** as MNO has worked since 1.2. Detailed random
  weather is already on in every mission that is not a tutorial.
- **Zones and no switch:** only your zones play (plus fronts from the
  mission's timed Set Weather triggers). The author's picture is the weather.
- **Zones and `WX detailed`:** your zones and the day's random cells together.

### 3. Historical data by region

Two sources exist and neither needs the game to go online:

- **The world climate** (`sest-climate.json`, 45 regions by month): what
  `WX detailed` draws from. It gives the right kind of day for the place and
  season, not a real date's weather.
- **Weather data sets** (`mno-weather-grid/1`, see `WEATHER-DATA-SETS.md`):
  real hours on a latitude/longitude grid, fetched beforehand with
  `tools/fetch_weather_grid.py reanalysis` for a place and date and put in
  `LocalLow\Triassic Games\Sea Power\SEST\weather-grids`. `WX historical`
  plays the one that covers the mission. Drawn zones apply on top of a data
  set; areas of scattered cells do not (the data has its own).

## What the player gets

- The weather on screen is the weather where the player looks, as in MNO's
  campaigns: fly into a drawn storm and it rains and thunders there.
- On the beta build each visual, infra-red and radar check reads the weather
  along its own line of sight, so a group can hide behind a drawn storm.
- The tactical map's "Mission weather" layer draws each zone's outline where
  it is now, a storm with its core, with its name and where it is going. The
  cursor readout gives the rain rate, radar fade and visual range there.
- The Intel forecast's outlook names the placed weather.
- Saved games continue the same weather on the same timeline.

To show the player a forecast picture, leave the symbol visible on the
briefing map (the editor's default for a new symbol is briefing and campaign
map, not the mission map). On the mission map the weather layer shows the
moving zone, so the still drawing is best left off there.

## Limits to know

- A zone's sea state and a storm's extra sea state are for sensors only. The
  game has one sea for the whole map, so the waves you see and the speed of
  ships follow the mission's own sea state and its fronts.
- On the default build (261116) zones change what you see, not what sensors
  detect (the sensor hooks exist on the beta only, as since 1.2).
- Not in Dynamic Campaign Mod battles (GCO): those have their own weather
  model and a generated mission has no author's symbols.
- Areas of scattered cells work best within about 250 nm of the map centre.
- The editor's ice and weather map needs the beta build (261216). On the
  default build its editor map is another one; the log says so in one line and
  the editor is as the game made it.
- Ice at a coast is drawn in steps: land is known to a quarter of a degree.

## Settings

`[Runtime] PlacedWeather=1` (default, on in code). `0` ignores WX symbols.
`[Runtime] EditorWeatherMap=1` (default, on in code). `0` leaves the editor's
map as the game draws it.
`[Runtime] WorldWeatherMap=1` (default, on in code). `0` draws the world's
weather on the editor's globe as plain areas.

## Files

- `runtime/PlacedWeatherRules.cs`: labels, both mission formats, shapes (pure).
- `runtime/MissionWeatherRules.cs`: placed areas in the weather field, areas
  of scattered cells, the day's kept share.
- `runtime/MissionWeatherMapRules.cs`: the map layer's outlines and readout.
- `runtime/MissionWeather.cs`, `MetocService.cs`, `RuntimeFixesMod.cs`: the
  game binding, the historical switch, the setting.
- `tests/PlacedWeatherTests.cs`, in `run-review-tests.sh` as `placed-weather`.
- `runtime/EditorWeatherMap.cs`: the editor's layers and panel;
  `runtime/EditorMapRules.cs` their pure part; `runtime/EditorLandMask.g.cs`
  the polar land, made by `tools/make_polar_land_mask.py` from Natural Earth
  (public domain); `tests/EditorMapTests.cs`, in `run-review-tests.sh` as
  `editor-sea-ice-and-weather`.
- `tools/make_placed_weather_test.py`: makes a test mission with five zones.

## Game facts this rests on

- Map symbols are stored in the mission as `[MapContent] Data` (base64url
  JSON, mission format 2, build 261216) or as `[MapSymbols]` with one section
  a symbol (build 261116 and missions not saved since). The beta migrates the
  older form itself. Label texts are `[Language_xx] <LabelKey>_<xx>`.
- The editor writes map symbols back on every save and a saved game carries
  them (`SaveMapContent.WriteContent`), so nothing of MNO's is stored in the
  mission.
- A rectangle's width lies across its bearing and its height along it; an
  oval's X radius across, its other radius along.
- Every map item can carry extra JSON the editor preserves
  (`JsonExtensionData`). A later MNO panel in the editor could store its
  settings there instead of in the label.
