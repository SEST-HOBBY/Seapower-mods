# Play test list for the next MNO update (working number 1.2.7)

Written 25 December 2026. Nothing below has been run in the game. Runtime 1.18.0, over MNO 1.2.6. Stable Public Beta 261216b first, then the steps marked (D) on the Default Public Version 261116.

Before: game closed, a backup of the item folder, the play records and `sest_runtime.ini`. No other game running. After: restore all three, byte for byte.

## 1. Start

- [ ] (D) The log names Runtime 1.18.0, and no code mod that ran under 1.2.6 is missing.
- [ ] The log has "infrared seeker weather installed", "sonar weather noise installed", and "weather drawn in the mission editor (map symbols labelled WX) plays".
- [ ] (D) On 261116 the infrared part says "not installed" and nothing else changes.
- [ ] (D) Mod Manager, Mod Profiles: "MNO recommended order" is listed first and the player's own profiles are still there. Load puts MNO Loader and Modern Naval Operations on top and ticks the 215 mods; Accept and a restart keep it.
- [ ] After that, `usersettings.ini` differs from its backup only in `[LoadOrder]` and the one new section `[LoadOrderProfile_MNO recommended order]`. Delete removes the section, and the entry can be loaded again.
- [ ] As a new player: with `[LoadOrder]` empty and Keel set up, the entry is there on the very first start.

## 2. Weather in the mission editor

Test mission: `MNO Test - Placed weather.ini` from `tools/make_placed_weather_test.py` (Southern Watch D1 with five WX symbols).

- [ ] (D) The mission loads. The log counts "5 WX map symbols of 5".
- [ ] The briefing map shows the five drawings.
- [ ] Tactical map, Layers, Mission weather: storm 25 nm west moving ENE, rain oval NE, still fog box south, showers inside the polygon NNE only, a squall line in the west from minute 20 moving east.
- [ ] Hovering a zone names it "(placed by the mission)".
- [ ] Rain and lightning at the camera come on inside the storm and stop outside it.
- [ ] Save in the storm and load: the zones are where they were.
- [ ] In the editor: change one label to "WX single", save under a new name, play. One weather for the whole map. Then "WX detailed": random cells beside the zones.
- [ ] A mission without WX symbols plays its weather as in 1.2.6.

## 3. Weather on infrared seekers and sonar

- [ ] In rain at low level an AIM-9 or an infrared anti-ship missile locks only when close. The same shot in clear weather locks as before.
- [ ] A ship's "Ambient Noise" in rain reads higher than in the dry (about +1.5 dB in steady rain at sea state 3).
- [ ] AI fighters still fire infrared missiles in rain, from closer in.
- [ ] LRASM (AGM-158C with the infrared seeker): about 4 nm lock range in steady rain. Judge whether that plays well: a long-range salvo in rain will mostly miss.

## 4. Global Command Operations: Africa, Antarctica, names, land map

- [ ] (D) A new career starts, with no refusal over a missing unit.
- [ ] Bases show around Africa. Morocco, Nigeria, Kenya, Algeria and South Africa have a flag and a name.
- [ ] The log no longer says that 83 ships have no hull, nor that the land map was baked from an older campaign.
- [ ] A named US and a named Chinese ship sail as their own hull, not as the first of the class.
- [ ] A copy of a career started by the tester on 1.2.6 still loads. Never the owner's saves.
- [ ] A battle at Simon's Town or Mers El Kebir: harbour ships are afloat.
- [ ] What Dynamic Campaign Mod stations at the Antarctic airfields by itself, and whether fleets are ordered there.
- [ ] Agalega and McMurdo: the airfield stands on land in a battle.
- [ ] (D) A Dynamic Campaign Mod version MNO does not know. Stand-in: back up the item's `DynamicCampaignMod.dll`, add 16 zero bytes to the end of it, start the game, then put the original back. The log says the version is not one of those reviewed and how long the check took (a second or two at most), then one "so it may run" line per feature; only the side choice and the start chart labels stand down. In a GCO career: storms and ice on the map, commander names, briefing.
- [ ] The same stand-in on the beta: Keel's report warns about it, and the map has no task groups. That is expected until MNO Loader names a version.

## 5. What slows big battles

One battle with at least 40 units, the same save, camera and window size for every run, at 1x, two minutes a run, two runs each. Read the 30 second performance lines. Change one switch at a time in `sest_runtime.ini` and restart the game between runs.

| Run | Change | Question |
|---|---|---|
| A | none | baseline |
| B | `BattleZoneSensors=0` | cost of weather on sensors |
| C | `InfraredSeekerWeather=0`, `SonarWeatherNoise=0` | cost of the two new parts |
| D | `MissionWeather=0` in a mission, not in GCO | cost of moving weather |
| E | A again | does the baseline repeat? |

- [ ] Note VSync, the frame limit and the frame rate while paused for each run. Paused frame rate near the running one means drawing, not simulation, is the limit.

- [ ] (D) The log has "terrain lookup installed" and "terrain lookup: N of M folders are checked for terrain files" with a small N. The topographic map, the coast and the sea floor look as before.
- [ ] Terrain search: run A against `TerrainLookup=0`, paused and running. Compare the `RigHost.Update` cost and the line "Stutter cost a frame".

The last figure, 26 to 29 frames a second in GCO on 25 December, may be off: another game was found running afterwards.

## 6. Missions through to the end

- [x] Southern Watch 05, played to its own end (25 December, Public Beta: Decisive Victory; the frigate now starts on Weapons Tight).
- [ ] Southern Watch 07 with the tanker fix, once it is in: the B-21 joins, then the Hornets take fuel.
- [ ] One mission of each other campaign that has not been finished since 1.2.4.
- [ ] Each time: result, combat costs (F11) and Service Record agree, and the log has no new error.

## 7. Still open from earlier updates

- [ ] GCO: a requested ship leaves harbour and joins the player's group. Expanded Ground Forces must be off.
- [ ] (D) The battle briefing card shows its photo.
