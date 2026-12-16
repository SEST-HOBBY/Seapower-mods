# Stabilize a ship submodel

Keep a platform level as the ship moves. Existing animations continue.

## Steps

1. Enable **Submodel stabilization**. Open the vessel INI.
2. Register the part under `[Submodels]`. Use a free number and update `NumberOfSubModels` if present.
3. Replace the example object and system names with your own. Restart and check a fresh mission.

```ini
[Submodels]
SubModel3=RadarPlatform

[RadarPlatform]
Object=radar_base
IsStabilized=SystemActive
Stabilization=Pitch,Roll
StabilizedSystem=SensorSystem3
```

## Choose when and how to stabilize

| Key | Options |
|---|---|
| `IsStabilized` | `SystemActive`: while the linked system is on. `FlightOps`: during an aircraft launch or landing. |
| `Stabilization` | `Pitch`, `Roll`, `Yaw`, or a comma-separated combination. |
| `StabilizedSystem` | The ship's system reference, such as `SensorSystem3`. Needed for `SystemActive` only. |

`Pitch,Roll` keeps the platform level. Add `Yaw` to hold its heading when stabilization activates. Normal animations, such as radar rotation, continue.

For a flight-deck SubModel, use:

```ini
IsStabilized=FlightOps
Stabilization=Pitch,Roll
```
See [example_stabilization.ini](example_stabilization.ini).
