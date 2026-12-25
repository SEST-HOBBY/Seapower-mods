# Weather in the mission editor

For the update after MNO 1.2.5. Not run in the game yet: every claim below
comes from the review tests under Mono (`placed-weather`, 182 checks) and from
reading the game's code and mission files (0.9.3-261216b and 0.9.3-261116).

The owner's ask (25 Dec 2026): bring MNO's weather into the scenario editor,
in a way that is effective, enjoyable and realistic. His choices the same day:
weather zones drawn in the editor, the simplicity of one switch for detailed
weather that is randomised or extrapolated instead of a single state for the
whole operation, and historical data by region.

## How it works for a mission author

The editor already has **Map Symbols**: circles, ovals, rectangles, polygons,
lines and labels you place on the map and give a text. MNO reads them. A
symbol whose text starts with **WX** is weather; every other symbol is left
alone. There is no new window to learn, the game keeps the symbols through its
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
| `WX sea state 7` | Only a rough patch of sea (radar sea clutter now; sonar once the sensor weather work is in) |

Words you can use:

- **Kind:** rain, light rain, heavy rain, thunderstorm (storm, squall), snow,
  fog; and for scattered cells inside the shape: showers, thunderstorms,
  showers and thunderstorms, fog patches, each isolated, scattered or numerous.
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
- There is no preview of the moving weather inside the editor: the shapes
  themselves are the preview.

## Settings

`[Runtime] PlacedWeather=1` (default, on in code). `0` ignores WX symbols.
Add the line to `sest_runtime.ini` beside `MissionWeather` at integration.

## Files

- `runtime/PlacedWeatherRules.cs`: labels, both mission formats, shapes (pure).
- `runtime/MissionWeatherRules.cs`: placed areas in the weather field, areas
  of scattered cells, the day's kept share.
- `runtime/MissionWeatherMapRules.cs`: the map layer's outlines and readout.
- `runtime/MissionWeather.cs`, `MetocService.cs`, `RuntimeFixesMod.cs`: the
  game binding, the historical switch, the setting.
- `tests/PlacedWeatherTests.cs`, in `run-review-tests.sh` as `placed-weather`.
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
