# MNO 1.1: integration with the code mods it requires (review, 17 Dec 2026)

Branch `claude/project-thread-y6ei1h`, on MNO 1.0.1 (`claude/project-thread-smt6fg` 62710b19). Checked against the
16 Dec capture: Sea Power 0.9.3-261216 (Seapower-Scripts.dll adc9a567), Dynamic Campaign Mod 1.0.5 (c6b7b7b1), the
MNO 1.0 Required Items. Nothing here has run in the game yet; the PC test is at the end.

## 1. Outcome

- **Required mods vs MNO's code.** 39 of the Required Items carry code (104 DLLs, with MNO and MNO Loader). 26 of them
  MNO already binds, adapts at load (MNO Loader) or has reviewed by hash. 13 DLLs in 9 items still reference game
  members that 261216 no longer has and that no MNO adapter rewrites (`docs/compat/COMPAT-AUDIT-1.1.md`, "Open").
  None of them touches MNO's own features; each breaks only the author's own feature, and three of the uses sit
  inside the author's try/catch. The rest are author-report material (section 3).
- **New in SEST Runtime 1.9.0** (section 4): one METOC weather forecast for every mission, in the game's Intel
  screen; optional real-world weather from an offline cache; MNO metadata and weather in the game's own Tacview
  recording; a patch census on the player's PC. Tests: new suite 102/102, the 18 existing review suites pass,
  the Keel-flavour build compiles, Python tools suite as before (plus 12 new tests).

## 2. How MNO integrates other authors' code (critical review)

What holds up:
- **Pinned by image, fails closed.** Every bridge to another author's DLL (DCM, Pop-Out, Contact Log, Combat Cost
  Tracker, Coordinated Strike, Identify Expanded, Topographic Map, Z21, MQ-28...) is keyed to the exact SHA-256 it was
  reviewed on, and each feature logs one line and steps aside on anything else. That is why the 261204b and 261216
  game updates degraded features instead of crashing games.
- **Keel compat pack.** MNO Loader adapts reviewed images at load through Keel's own contract (PR #35) rather than
  shipping edited third-party DLLs; the author's file on disk is never changed.
- **One review runner** builds the plugins from source and binds them against the captured author DLLs
  (`integration/beta-feature-parity/tests/run-review-tests.sh`, now 19 suites).

What does not, and what 1.1 should do about it:
1. **Optional parameters are the main source of breakage, and MNO answers them one image at a time.** 261204b/261216
   added trailing optional parameters to public game methods: `FlightDeck.createLaunchTask` (+`missionPreparation`),
   `RadarCalculator.createRadarEcho` (+`lowAltitudeRangeFactor`), `SensorUtils.CalculateIRScalingFactor`
   (+`SeekerBand band`), `ObjectBase.LaunchChaff` (+`DecoyBand`). Source still compiles; every compiled mod calling the
   old signature throws `MissingMethodException` at that call. MNO Loader rewrites these for DCM and Coordinated
   Strike by hand, per image. **Recommendation:** one generic MNO Loader rule, "a call to a signature that is a prefix
   of exactly one new overload whose extra parameters all have defaults: call the new one and push the defaults",
   applied only to reviewed images. It would cover Custom Loadout Editor's launch, R.A.T.S. Sensor Views' radar scope,
   Euromod ExtendedGuidance's IR scaling and the MQ-28 chaff call without per-image code, and it is exactly the kind
   of utility other packs could reuse. Not built here: it changes what MNO Loader does to other authors' code, so it
   is the owner's call (asked below).
2. **Renamed fields cannot be forwarded safely.** `ECMParameters._jamEffectiveness` became `_jamEffectivenessDb`,
   `RadarParameters._jamResistance` became `_jamResistanceDb` (decibels, not a factor), `GameTime.time` is gone
   (`simulationTime`, `missionElapsedTime`), `ObjectBase._nation` moved to `_obp._nation`,
   `Globals._alliedTaskforce`/`_secondEnemyTaskforce` are gone. A load-time rewrite would compile but change units
   or meaning, so these stay with the authors (drafts 15, and the existing 05, 07, 09).
3. **Formation `Reform` has seven bool prefixes.** The five Alpine/RSG units share one FormationRepair (installed once,
   Harmony id `alpine.units.formation`, priority 800) that re-forms any formation holding one of their units itself
   and skips the original. Dynamic Campaign Mod's prefix (priority 400) only blocks `Reform` while it swaps a
   formation's leader. Under HarmonyX every prefix still runs and only the original is skipped, so for a formation
   with a Fury, MV-75, EC-2, B-21 or YF-23 in it, Alpine has already re-stationed it when DCM's guard says "not now"
   (DCM refuses the take-off leader swap and re-form so that a launched aircraft never leads a surface group).
   Code reading, not seen in play. The fix is small and on Alpine's side alone: run after the other prefixes and
   honour HarmonyX's `__runOriginal` (draft 16), not an MNO patch.
4. **One DLL in two items.** AlpineSeaPower 0.3.3 (01b7d62b) ships in both YF-23 and Fury; AlpineExteriorCameras
   0.1.0 in Maritime Drones and Steelfin. If the loader loaded both copies, the transpilers on
   `PlaneTakeOff.onFixedUpdate` and `WeaponSystemHardpoint.CheckFiringConstraints` would run twice. Not live today:
   MNO holds AlpineSeaPower 0.3.3 on 261216 (report 07) and the camera guard rejects 0.9.3. When RSG ships an
   update, the patch census answers it (the same owner listed twice on one method = applied twice).
5. **Captures go stale.** The 16 Dec capture holds Pop-Out Windows 2.0.1 (650f4c11) while the PC's Keel report shows
   2cbf932b. Re-run `integration/compat-scan/run-compat-scan.sh` and the review runner on a fresh capture before 1.1;
   the census covers the gap on players' PCs.
6. **No shared data surface until now.** Other mods that want MNO's data reflect into its internals, which breaks on
   every MNO update. `MnoMetoc` is the first public, versioned surface reached by name (`ApiVersion`, JSON with a
   `format` field, an event whose throwing handlers are removed). The same pattern fits the GCO campaign state and the
   combat costs when someone asks.

Shared patch targets otherwise are postfix-only (context menus, save/load state, `UnitFormation.OnUpdate`): order
only, low risk. Custom Loadout Editor ships three DLL variants that transpile the same methods; only the one its
selector loads runs (report 09).

## 3. The open list, triaged

From `docs/compat/COMPAT-AUDIT-1.1.md` with the replacement each member has in 261216. "(try)" = the use is inside the
author's own try/catch, so on Mono only that step fails.

| Item | What no longer resolves | In 261216 | Effect | Report |
|---|---|---|---|---|
| Custom Loadout Editor | `createLaunchTask` 7 args (`LoadoutUI.LaunchAircraft`); `GameTime.time`; `WeaponBase.activateGuidingSystem` | 8 args; `simulationTime`; none | launching through its UI throws | 09 (exists) |
| R.A.T.S. Sensor Views | `createRadarEcho` 7 args (`ScopeRadar.Detects`, try) | 8 args | scope returns no echoes | 05 (exists) |
| Pop-Out Windows 2.0.1 | `CameraManager.IsPipSource` (`BlitPrefix`, try); `ReadCurrentTaskForceUnitKeys` by name | gone (`UpdatePipBlits`) | PiP blit check skipped | 05 (exists) |
| EC-2 Stand Off Jammer | `ECMParameters._jamEffectiveness` | `_jamEffectivenessDb` | comms jamming off (its guard) | 07 (exists) |
| Euromod ExtendedGuidance | `_jamEffectiveness`, `_jamResistance`, `CalculateIRScalingFactor` 2 args, `MapPath.Pen` (try), `GizmoLayerManager.Instance` by name | `*Db` fields, 3 args | jammer and IR model throw where used | 15 (new) |
| Euromod HighAltitudeSkyFix, OptimalTargetDist | `DynamicSky.UpdateSky`, `Missile._tuneWaypointsDisposable` by name | gone | lookups return null | 15 (new) |
| PLA AEP SecondThrust / SubAmmunition | `GameTime.time`, `ObjectBase._nation` by name | `simulationTime`, `_obp._nation` | lookups return null | 13 covers INI only; note in 15 |
| Identify Expanded | `Globals._alliedTaskforce`, `_secondEnemyTaskforce`, `SeaPower.MissionEditorView` by name | gone | lookups return null; MNO's IdentifyDataPaths covers its paths | none |
| MALD-N | `SensorUtils.CheckVisualIdentification` by name | gone | null-checked | 02 (exists) |

## 4. What 1.9 adds (this branch)

All behind `[Runtime]` switches in `plugins/sest_runtime.ini`, each failing closed with one log line.

- **METOC** (`runtime/Metoc.cs`, `MetocService.cs`; `Metoc=1`, `MetocIntel=1`): every 2 s it builds one forecast for
  the battle area (now, +1, +3, +6, +12, +24 h) from the best source the mission has, always labelled by kind:
  Dynamic Campaign Mod's model at the battle centre (`LocalWeatherView.ForecastSampler`, the same model the local
  battle weather follows), cached real-world data, the mission's own timed Set Weather triggers, else persistence. A
  forecast that changes in substance (two sea states, a weather flag starting or stopping, the wind shifting two
  points over the next 12 h) or is six game hours old becomes a "METOC FORECAST" entry in the game's Intel screen,
  the same way a mission's Intel action makes one. Missions with no source get no entry (`MetocIntel=all` adds it).
- **Live weather** (`runtime/MetocLive.cs`, `tools/fetch_live_weather.py`; `LiveWeather=1`): the tool saves an
  Open-Meteo forecast or ERA5 reanalysis (with marine wave height) for a point or a mission's map centre into
  `LocalLow\...\SEST\live-weather`, already mapped to the game's terms (Beaufort sea state raised by wave height,
  eight wind points, cloud covers, rain/snow/thunder/fog). The game never goes online. A mission without timed weather
  whose centre lies in a saved area plays it hour by hour through the same setters a trigger's Set Weather uses (exact
  hours when the file covers the mission date; otherwise from the same time of day, so a 2028 scenario gets today's
  weather in step with its clock). DCM battles always keep DCM's weather. Source and licence (Open-Meteo, CC BY 4.0,
  free tier non-commercial) travel in the file and in the forecast text; this does not extend to commercial GSCO use.
- **Tacview** (`runtime/TacviewBridge.cs`; `TacviewMetadata=1`): with the game's own Tacview option on, a postfix on
  `TacView.Init` writes `Title`, `Category`, `Briefing`, `DataRecorder` and `Comments` (start weather or the forecast)
  into the .acmi file and the real-time stream through the recorder's own queues, and weather changes and forecasts
  as `Bookmark`/`Message` events with mission time. Nothing else in the recording changes.
- **Patch census** (`runtime/PatchCensus.cs`; `PatchCensus=1`): `patch-census.txt` 20 s into the first mission.
- **For other mods**: `Sest.RuntimeFixes.MnoMetoc` (`ForecastJson()`, `ForecastIssued`, format `mno-metoc/1`).
- **Compatibility scan**: `integration/compat-scan/` (scanner, audit, runner script).

Tests: `tests/MetocTests.cs` (102 checks: rules, words, JSON read back by the runtime's strict reader, the live cache
on the tool's own sample file, every game member bound on adc9a567, Cecil contracts for TacView/TacviewServer/
Trigger/Intel, the census on real Harmony patches), `tools/tests/test_fetch_live_weather.py` (12, offline: Open-Meteo's
free daily limit was used up from this server, so no live request was made from here). The 18 earlier review suites
pass unchanged (19/19 with the new one); `check_runtime_contract.py` stops on `PopOutBridge.HashMatches` exactly as it
does on the 1.0.1 build (a Runtime 1.5.0 member replaced long ago), so that is not from this branch.

## 5. PC test (not done)

Build the Keel flavour from this branch (`integration/mno-loader/build-keel-mods.sh`; staged with steps in
`/mnt/project-files/mno/integration-1.1/pc-test-f12a128e/`) and swap all three SEST DLLs plus `plugins/sest_runtime.ini`
into the Workshop copy of 3849057685 with a backup, as for 1.0.1 (ContactsFix and IdentifyDataPaths pin the Runtime
DLL's hash, so the three go together), then:
1. Southern Watch mission with timed weather (SW05): Intel screen shows "METOC FORECAST ... (mission timetable)" within
   ~10 s; log `[SEST Runtime] METOC mission at ...` and `METOC mission-script: ...`.
2. A GCO battle: "(campaign weather model)" forecast; changes as the battle runs.
3. Options > Tacview on, one mission: open the newest `Sea Power_Data\Logs\*_tacview_N.acmi` in Tacview: title,
   briefing, recorder in the file properties; weather bookmarks on the time line.
4. `python tools\fetch_live_weather.py forecast --mission <a mission without timed weather>.ini`, start it: log
   "applied to the mission", weather matches the file's first hour, Intel says "(real-world data)" with the source.
5. `LocalLow\...\SEST\patch-census.txt` exists; note the Reform and AlpineSeaPower lines (section 2, items 3 and 4).
6. No new `LogFailure` lines; restore the backup byte-exact afterwards.

## 6. Owner decisions

- Ship Runtime 1.9 (METOC, live weather, Tacview, census) in MNO 1.1 after the PC test? Recommended.
- Build the generic optional-parameter rule into MNO Loader for 1.1 (section 2, item 1)? Recommended; it adapts
  other authors' reviewed images at load, as MNO Loader already does for DCM, and needs their permission rows to stay
  as they are (no files edited or shipped).
- Author drafts 14-16 (`/mnt/project-files/mno/author-reports-1.1/`): send, edit or hold. Nothing has been sent.
