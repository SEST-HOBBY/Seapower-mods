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

## Automatic flight deck nets

Enable **Submodel stabilization** and add both keys to the vessel's existing
`[FlightDeck]` section. No `IsStabilized` setting is required for the nets.

```ini
[FlightDeck]
NetsDownAnimation=F127NetsDown
NetsUpAnimation=F127NetsUp
```

Use dedicated, non-looping animations from the ship's animation references.
Start with the nets upright. Both clips must move the same parts along inverse
paths with matching normalized timing and easing. Each clip supplies its own
duration in seconds. Leave both keys out to disable the feature.

The nets lower at aircraft spawn or on the landing circuit and stay down through
recovery and forced elevator cleanup. All hangars share one timer. Raising starts
after 60 idle simulation seconds. Airborne aircraft, distant returns and standby
orders do not extend the timer. Mission saves with flight deck data retain the
motion and remaining delay.
