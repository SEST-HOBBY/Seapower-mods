# Weather on infrared seekers and sonar

SEST Runtime Fixes, `integration/beta-feature-parity/runtime/SensorWeather.cs`
(game hooks), `ZoneSensorRules.cs` (the numbers) and
`MissionWeatherRules.cs` (`InfraredLossDb`, the line through a zoned weather).
Built 24 December 2026 on Sea Power 0.9.3-261216. Tested outside the game
only (`tests/SensorWeatherTests.cs`, in `run-review-tests.sh`); not yet run
in the game.

## What the game does on its own

- **Infrared seekers.** `IRSeeker.isInRange` locks inside
  `SeekerPassiveRange` times the target's heat
  (`SensorUtils.IRSeekerLockRange`). No weather is applied.
- **Sonar.** `Environment.getOceanNoise` is `BaseAmbientOceanNoise` (75 dB)
  plus `PerSeaStateNoise` (2 dB) times the map's one sea state. Rain is meant
  to add `RainNoise` (20 dB), but the sonar code adds it as a power sum
  (`SonarAcoustics.LogAddDB`), which drops any level 20 dB under the other.
  Under a 75 dB sea the rain term is always dropped, so rain adds nothing.

## What this adds

Both read the weather where the check happens when a zoned weather runs
(MNO's mission weather, Dynamic Campaign Mod's weather in its battles) and the
map's one weather otherwise.

### Infrared seekers (`InfraredSeekerWeather=1`)

The lock range is multiplied by `10^(-A/20)`, where A is the one-way loss in
dB along the line from the missile to the target, and by the cloud factor.

| On the line | Loss | Source |
| --- | --- | --- |
| Rain, R mm/h | 1.076 R^0.67 dB/km (2.25 at 3 mm/h, 5.69 at 12, 15.8 at 55) | Carbonneau's coefficients, the optical-link rain relation of ITU-R P.1814 |
| Wet snow | (1.023e-4 x wavelength nm + 3.7855) x S^0.72 dB/km, S = 2 mm/h (6.6 to 7.9) | ITU-R P.1814 (2007) |
| Fog | 17/V dB/km x (wavelength / 0.55 um)^-q, V = 0.8 km, Kim's q (14.4 near, 11.7 mid, 8.9 long IR), in the lowest 300 m | Kim model; V and the 300 m depth are MNO estimates |
| Shower or thunderstorm cloud | x0.25, x0.001 | the game's own broken and overcast factors |
| The map's cloud deck | x0.5 scattered, x0.25 broken, x0.001 overcast when the line crosses the layer or an end is inside it | the game's own visual and IR sensor rule |

Rain reaches up to 3,000 m (5,000 m in a shower or storm). The game's seeker
bands are read as 2, 4 and 10 um.

What it means in play, for a seeker that locks at 10 nm in clear air: 2.7 nm
looking through steady rain all the way, 1.5 nm in a thunderstorm's rain,
0.8 nm in its core, 0.9 nm in fog. A ship 1 nm inside a thunderstorm's edge,
seen from 2 nm outside it, is locked at a third of the clear range. A 25 nm
seeker (the AGM-158C after its 24 December widening) locks at 3.9 nm in
steady rain. Above the weather, or with the weather off the line, nothing
changes.

The same range goes to the AI's launch decisions, the threat rings and flare
timing (they call the same game function), measured from the launcher.

Needs the beta build: 0.9.3-261116 has no `IRSeekerLockRange`, so there the
feature logs one line and stays out.

### Sonar (`SonarWeatherNoise=1`)

At each sonar's and each homing torpedo's own place, the sea's noise gets:

- the sea state there in place of the map's (`PerSeaStateNoise` each);
- rain's rise over the wind's noise at the listener's frequency,
  `10 log10(1 + 10^((rain - wind)/10))`, with
  wind = 94.5 - 16.7 log10(f Hz) + 30 log10(sea state + 1) (Knudsen spectra
  after Urick, in Kurahashi and Gratta's form, arXiv 0712.1833) and
  rain = 42.4 + 15.4 log10(R) at 5 kHz (Ma, Nystuen and Lien 2005), level
  from 1 to 10 kHz, falling above and below (the fall below 1 kHz is an MNO
  estimate);
- never more than the game's own `RainNoise` for the band (20 dB, x0.25 low
  frequency, x1.5 high frequency), so `RainNoise` in `environment.ini` still
  rules.

At sea state 3 a mid frequency sonar (3.5 kHz) hears +1.5 dB in steady rain,
+6.6 dB under a thunderstorm and +15.8 dB under its core; a low frequency
array hears +0.2 dB under the same core. The same rain matters more on a calm
sea and less on a rough one. The rise is the same at any depth.

## Cost

Measured under Mono in the cloud, on a weather field of 2,251 cells: an
infrared lock range through 10 nm of weather 5 to 7 microseconds, and only
for targets already inside the clear-air range; a sonar's sea noise
1 microsecond, once per sonar per update. In the game the log's sensor line
(every 5 minutes, every 30 s with `MissionWeatherDiagnostics=1`) gives the
counts and the milliseconds of work since the last line.

## Settings

Under `[Runtime]` in `sest_runtime.ini`, both on when the line is missing:

```
; InfraredSeekerWeather: rain, snow, fog and cloud shorten infrared missile
; seekers' lock range (beta build only). 0: clear-air range in any weather.
InfraredSeekerWeather=1
; SonarWeatherNoise: rain adds to the sea's noise at each sonar's frequency,
; and each sonar hears the sea state where it is. 0: the game's own sea noise.
SonarWeatherNoise=1
```
