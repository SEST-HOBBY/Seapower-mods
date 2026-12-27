# MNO's world weather map, and storms that cross a mission

For MNO 1.2.15 (points 15 and 17 of the owner's list of 27 December 2026).
**Not run in the game yet:** every claim below comes from the review tests
under Mono, on both game versions (0.9.3-261116 and 0.9.3-261216b).

## 1. The map

One picture of the world's weather: cloud as seen from a satellite, rain
coloured by its rate, snow, the night side and, where MNO has it, the sea ice
under the cloud. The style follows a picture the owner sent. That picture is
somebody else's map: nothing of it is in MNO, the painter is MNO's own.

| Colour | About this much rain, mm an hour |
| --- | --- |
| light blue | 0.1 to 1 |
| blue | 1.5 to 5 |
| purple | 7 to 12 |
| red, then orange | 16 to 30 |
| yellow | 40 and more |
| white to pale cyan | snow, deeper with its rate |

The colours run into each other; the bar in the weather panel shows them.

**Where it is**

- **GCO and Dynamic Campaign Mod's other campaigns:** the weather panel on the
  campaign map has a seventh picture, **Satellite**. The first time a campaign
  opens with this version it is the chosen one; after that your own choice
  counts. The timeline, storm cards, isobars and wind streaks work with it as
  with the others. The cursor says it in words with the rate, for example
  "Sunshine and showers · 0.4 mm/h".
- **The mission editor's globe:** from far out, an example day for the
  mission's date, painted the same way, with a readout (weather, wind, sea,
  ice). `WEATHER-IN-THE-EDITOR.md` describes the panel. Stable Public Beta only,
  like the editor's ice.

**No second weather panel.** The owner asked (27 December) whether MNO repeats
Dynamic Campaign Mod's panel. Compared on version 1.0.7:

| Dynamic Campaign Mod has it | MNO |
| --- | --- |
| Wind, sea state, rain, cloud, fog and storm pictures, 72-hour timeline, storm cards, isobars, wind streaks | Not repeated. MNO adds one picture to that panel |
| Weather for the Western Pacific and the North Atlantic | MNO's world climate gives the same model 45 more seas |
| Nothing on the tactical map of a battle | The storm layer and the Intel forecast are for battles only |

One repeat was MNO's own: in the tactical map's Layers menu "Weather (storms,
gale rings, forecast track)" and "Mission weather" could both stand, one of
them with nothing to show. Now the first is there only in campaign battles and
the second only in other missions.

**What the picture is made of.** The same hour of the same weather model the
panel's other pictures show: cloud cover, rain, wind and the storm systems.
Whether it rains at a place is always the model's answer, never the picture's.
The cloud's texture is made up (it has to be: the model's points are far
apart) but it moves with the wind and does not jump from hour to hour.

**What it costs.** Painted off the main thread: about 0.3 s for an hour of half
the world at a quarter of a degree, about four times that for the fine one
that follows when the clock stands still, which goes to the graphics card in
eight strips, one a frame. On the editor's globe about 0.8 s, once per hour
shown. Measured under Mono on a build machine, not in the game;
`WorldWeatherMapDiagnostics=1` writes the real times into Player.log.

**Limits:** Dynamic Campaign Mod's hatching inside its weather zones is not
painted in this picture, their outlines are.

## 2. Storms that cross a mission

A long scenario now can meet a storm that comes, passes and goes: a tropical
cyclone with its eye, eye wall and rain bands, or a deep low with a cold front.
It moves over the map by itself. Everything MNO reads weather for reads the
same storm: the view where the player looks, sensors along each line of sight
(beta), the forecast in the Intel screen, the tactical map.

**When one comes.** The mission's place and date decide. When Dynamic Campaign
Mod's weather model has a storm of gale force within 900 nm in the five days
before or after the mission's date, four plays in five get it. In a trial of 24
days each: Luzon Strait in September half the days (all cyclones), Norwegian Sea
in January a third (mostly with snow), Southern Ocean in July four in five, the
Persian Gulf in June one in 24, the Red Sea in May never. Without Dynamic
Campaign Mod there is no model and no storm.

It starts out of reach, so a mission opens as its author wrote it, and its
centre passes within 90 nm of the middle of the map. At 14 to 32 knots a short
mission may see only its swell of cloud; a scenario of half a day sees it pass.

**Which missions never get one:** those with timed weather of their own, with
weather drawn in the editor (unless the author also wrote `WX detailed`), with a
clear sky, with `WX single`, those that play a weather data set, tutorials,
Dynamic Campaign Mod battles (their storms are the campaign's own and already
move with the battle clock), and saves made before this version.

**What you see**

- The sky closes, wind and sea rise, rain comes in bands. The game has one sea
  for the whole map, so a storm counts there up to sea state 8.
- On the tactical map the Mission weather layer opens by itself when a storm is
  on its way: its gale ring, rain, centre, cold front and track with its places in
  3, 6 and 12 hours. Nothing else is added; Layers hides it.
- The cursor's readout names the storm and its wind there.
- The forecast says when it arrives and how close it comes.

**For mission authors.** Draw a circle and write `WX typhoon, 95 kn, moving 320
at 14 kn` or `WX deep low, winds 50 kn, moving NE at 25 kn`, or use the buttons
Cyclone and Deep low in the editor's weather panel. The circle is the gale
radius. Such a storm plays in every game of the mission, also with
`MissionStorms=0`. It needs no Dynamic Campaign Mod.

**Saves** carry the storm and where it is. An older save has none and gets none.

## Settings (`plugins\sest_runtime.ini`, `[Runtime]`)

| Switch | Default | 0 means |
| --- | --- | --- |
| `WorldWeatherMap` | 1 | Only Dynamic Campaign Mod's pictures; plain areas on the editor's globe |
| `WorldWeatherMapDiagnostics` | 0 | (1 writes each picture's time into Player.log) |
| `MissionStorms` | 1 | No storm is added to a mission; drawn ones still play |

## Files

- `runtime/WeatherPictureRules.cs` the painter, `runtime/MissionStormRules.cs`
  the storm: pure, tested without the game.
- `runtime/WorldWeatherSource.cs` reads Dynamic Campaign Mod's model;
  `runtime/WorldWeatherMap.cs` its campaign map; `runtime/EditorSatellite.cs`
  the editor's globe; `runtime/EditorWeatherMap.cs` the editor's panel.
- `runtime/MissionWeatherRules.cs`, `MissionWeather.cs`,
  `MissionWeatherMapRules.cs`, `MissionWeatherMap.cs`, `PlacedWeatherRules.cs`,
  `EditorMapRules.cs`: the storm in the field, the view, the map, labels.
- `data/dcm-contracts.json`, feature "world weather map": the code of Dynamic
  Campaign Mod the picture relies on. On a new version where that changed, the
  picture stays off and the panel is as its author made it.
- `tests/WorldWeatherMapTests.cs` and `tests/MissionStormTests.cs`, in
  `run-review-tests.sh` as `world-weather-map` and `mission-storms`.
