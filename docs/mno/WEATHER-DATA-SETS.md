# Weather that differs by place and changes with time

For the update after MNO 1.2.3. Built on the 1.2.3 Runtime (1.14.2); nothing
in `docs/releases/1.2.3` or the dist files changes here. Not run in the game
yet: every claim below comes from the review tests under Mono.

The owner's aim (22 Dec 2026): load complex weather data sets and telemetry,
play a long scenario and see the weather change, and meet different weather
in different places, as in real life.

## What is new

1. **Weather data sets.** A file holds weather on a latitude/longitude
   lattice at regular time steps (format `mno-weather-grid/1`). When one
   covers a mission's map centre, the mission's weather comes from it:
   - the weather you see is the weather where you look, interpolated between
     the lattice points and between the time steps;
   - visual, infra-red and radar checks read the data along each line of
     sight (its own rain rates, thunderstorm cloud, fog);
   - the Intel screen's forecast is the data's own hours ahead at the view,
     to the end of the data, and names the source and the kind of data;
   - the tactical map's Mission weather layer marks the data's rain, storm
     and fog areas, and starts shown in these missions only (owner's choice,
     22 Dec 2026); it goes back to off when the mission ends, unless the
     player switched it;
   - the sky's cover follows the data at the view (one change in 120 s at
     most);
   - a save names the file and where the mission stands in it; a load
     continues there.
2. **GCO and other Dynamic Campaign Mod battles: sensors by place.** Until
   now every sensor in a DCM battle read the weather under the camera. Now
   each check reads DCM's own weather where it happens: the model is sampled
   onto a lattice of 51 x 51 points every 6 nm around the battle's map
   centre for each 10-minute step, and the sensors read that.

## Which missions get a data set

The same missions a single-point live file plays in (`LiveWeather`):
missions that are not DCM battles and set no weather on time triggers of
their own. `LiveWeather=force` plays it in scripted missions too (their
timed weather then stays off). A data set wins over a single-point live
file for the same area. A story trigger that sets weather (not time-only)
still changes the whole map over the data from then on.

A mission inside the data's own dates plays its hours as they are. Any
other mission plays the data from its first step with the mission start's
time of day, so day and night still match. Past the last step the last
weather holds.

## Making a data set

`tools/fetch_weather_grid.py` writes the files; the game never goes online.

```
python tools/fetch_weather_grid.py forecast --mission "path\to\mission.ini" --days 3
python tools/fetch_weather_grid.py reanalysis --lat 12.6 --lon 43.3 --start 2024-01-11 --end 2024-01-13
python tools/fetch_weather_grid.py table --csv data.csv --kind observed --source "..." --licence "..."
python tools/fetch_weather_grid.py table --csv buoys.csv --scattered --lat -10 --lon 132 --kind observed --source "..." --licence "..."
python tools/fetch_weather_grid.py --check FILE.json
```

Files go to `%USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\SEST\weather-grids\`.
The runtime lists the folder at each mission start and plays the file whose
lattice holds the map centre deepest inside it.

Every file says what kind of data it holds: `forecast`, `reanalysis`,
`climatological`, `observed` or `synthetic`, with its source, licence and
when it was retrieved. Fetched data is Open-Meteo's (CC BY 4.0; free API for
non-commercial use, which does not extend to commercial GSCO use).

Limits: 2 to 400 rows and columns, up to 2,000 steps of 5 minutes to a day,
at most 250,000 values a field (steps x rows x cols), 32 MB a file.

## Switches (`sest_runtime.ini`, `[Runtime]`)

Both default on in code. Add these lines when the update is integrated:

```
; Gridded weather data sets (tools/fetch_weather_grid.py fills
; LocalLow\...\SEST\weather-grids; the game never goes online): the weather
; then differs from place to place and changes through the data's hours.
; 0 = ignore the files.
WeatherGrids=1
; In Dynamic Campaign Mod battles, sensors read the campaign's weather where
; each check happens instead of the weather under the camera. 0 = off.
BattleZoneSensors=1
```

## Cost in play

Measured by the review tests on the cloud test machine (Mono 6.8); the game
runs the same code on its own Mono, so treat these as bounds of scale, not
PC figures.

| What | Cost |
| --- | --- |
| Weather at one point from a data set | 0.3 microseconds |
| A 27 nm line of sight (15 samples) | 4 microseconds (the moving weather's own test allows 50) |
| A 50 nm radar path (26 samples) | 10 microseconds |
| Reading the largest file allowed (10 MB, 2.5 million numbers) | about 130 ms, once at mission start |
| Map picture for a 200 nm view | 0.4 ms |
| A battle lattice from DCM's model (2,601 points) | 15 to 25 ms of work for each 10 minutes of battle time, spread over frames at 0.5 ms a frame |
| A sensor check in a DCM battle | 3 microseconds for a 27 nm line |

Outside a mission with a data set and outside DCM battles nothing new runs.

## Not done

- No in-game run. First PC checks: a mission with a fetched forecast (two
  ships 100 nm apart in different weather, a three-hour run with the
  forecast), a save and load, and a GCO battle near a placed storm with
  `MissionWeatherDiagnostics=1` (the log line `battle zone sensors:`).
- Zoned sensors still install only on the beta build (the default 261116
  build lacks the game methods they hook); data sets there change the view,
  the forecast and the map, not the sensors.
- Sea state stays one value for ship motion and flight decks (the view's),
  as before. Sonar does not read rain.

## Ready test data sets

Both are made-up squall lines (kind `synthetic`) that cross the map from the
east at about 30 nm an hour. Copy one into the `weather-grids` folder.

- `tools/tests/western-passage-exercise-squall-synthetic.json` plays in the
  scenario "Southern Watch D1 - Western Passage" (Scenarios menu, Southern
  Watch - Dispatches), which sets no weather of its own. The data starts at
  the scenario's own start time; rain reaches the task group within about
  10 minutes and the storm core within about 30.
- `tools/tests/arafura-exercise-squall-synthetic.json` lies over "Southern
  Watch 01 - White Water". That scenario has its own timed squall, so the data
  set stays out of it unless `LiveWeather=force` is set.
