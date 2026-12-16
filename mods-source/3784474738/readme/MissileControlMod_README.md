# Missile control

This optional module reads per-entry game overrides and named visual effects. Unconfigured entries keep the original behaviour.

## Steps

1. Enable **Missile control** and restart.
2. Use the examples below to find the section you need. Merge only the relevant entries into your mod and replace sample asset names.
3. Restart after editing. Check a fresh scenario because existing instances can retain earlier settings.

## Examples

- [Ejection](example_powered_ejection.ini)
- [Boosted animation](example_boosted_tipover.ini)
- [Flight profile](example_low_low.ini)

## Launch settings · `[MissileLaunchControl]`

| Key | Default | Meaning |
| --- | --- | --- |
| `Enabled` | `False` | Enable launch control for this ammunition. |
| `Profile` | `SoftLaunchTurnover` | `SoftLaunchTurnover`: unpowered ejection, body tip-over, ignition, handoff. `PoweredTurnover`: powered, nose-aligned movement throughout. `BoostedTurnover`: powered, retains movement inertia during tip-over, then blends to native movement. |
| `ReplaceInitialFlightPhase` | `True` | Replace the native straight-flight delay for this missile instance. Native launch initialization and the configured launch-mesh switch still run. Set False to retain the native delay as well. |
| `ClearanceDistance` | `8` | Metres traveled along the original launch axis before turning. |
| `EjectionSpeed` | `35` | Metres/second relative to the launcher. Used for soft launch or EjectBeforeTurnover=True. Inherited platform velocity and gravity are included. |
| `TurnoverAim` | `NativeFlightPath` | Native steering goal after waypoint/loft/FOV corrections, `FixedPitch` or `RelativePitch`. Horizontal direction always follows the native steering goal. |
| `TurnoverPitch` | `0` | Degrees. Positive means nose up. Negative means nose down. FixedPitch is horizon-relative, -90..90. RelativePitch adds to the launch elevation, then clamps to -90..90. Ignored by NativeFlightPath. |
| `TurnoverRate` | `180` | Maximum body rotation in degrees/second during launch. Independent of later MaxTurnGBonus. |
| `TurnoverTolerance` | `3` | Remaining alignment error in degrees at which tip-over finishes. |
| `TurnoverBraking` | `False` | Optional SoftLaunchTurnover/BoostedTurnover slowdown with opposite control jets shortly before alignment. PoweredTurnover is unaffected. |
| `TurnoverBrakeAngle` | `20` | Maximum remaining angular error at which braking may start, in degrees. Must be greater than TurnoverTolerance. |
| `TurnoverBrakeDuration` | `0.12` | Maximum braking interval in simulation seconds. The braking window may shrink to meet this limit without overshooting. Range: 0.01..2. |
| `HandoffTime` | `0.2` | Seconds blending inertial ejection motion into native forward motion. Zero hands over immediately. |
| `MaxControlTime` | `3` | Maximum clearance + tip-over time, in simulation seconds. Timeout ignites if necessary and releases control. Handoff can add its own short duration. |
| `VisualPivot` | `Auto` | Geometric midpoint of the regular flight mesh, or explicit `x,y,z` **in metres**. This is a cosmetic pivot, not a mass-centre estimate. Root position, collision geometry and target coordinates are not relocated. |
| `DelayStage1EffectsUntilTurnoverComplete` | `False` | Additional Stage-1 visual gate for PoweredTurnover. SoftLaunchTurnover already delays ignition and scheduled stage effects. Must remain False for BoostedTurnover. Applies to all Stage-1 exhaust slots. An ended stage is never replayed. |
| `ControlEffects` | `Auto` | Auto selects definition sections beginning with `Launch_`. All selects every control-effect definition. Prefix matching is case-insensitive. |
| `Debug` | `False` | Log launch transitions, native stage, save/load state, bound jets and each jet's first emission. |

## Motion settings · `[MissileThrustVectorControl]`

| Key | Default | Meaning |
| --- | --- | --- |
| `Enabled` | `False` | Enable additional maneuver authority. |
| `FlightPhases` | `TerminalApproach` | Comma-separated native phase names, or All. |
| `MaxTurnGBonus` | `0` | Additional permitted lateral acceleration in G. Both the native G limit and the corresponding speed-dependent angular-rate limit are increased. Shared ammunition parameters are not modified. |
| `MinTurnRate` | `3` | Minimum combined pitch/yaw turn rate in degrees/second that activates TVC control effects. Active effects stop below 80% of this rate (2.4 deg/s with the default). 0 disables this filter. Pure roll does not trigger it. Range: 0..1440. |
| `ActiveDuration` | `-1` | Seconds since first eligible phase entry. -1 is unlimited. 0 disables the window. The clock continues outside the phase and during motor-off intervals. Re-entry/relight does not refill it. |
| `RequireMotorBurning` | `True` | Require the native motor to be burning. Use False for independent attitude-control jets. |
| `ControlEffects` | `Auto` | Auto selects `Maneuver_` definition sections. All selects all control-effect definitions. |
| `Debug` | `False` | Enable diagnostic logging. |

## Named effects

Automatic selection uses section names such as `[Launch_MainMotor]` and `[Maneuver_NoseLeft]`.

| Key | Default | Meaning |
| --- | --- | --- |
| `Type` | `Thruster` | Thruster or StageExhaust. |
| `FlightPhases` | `All` | Optional native flight-phase filter. |
| `Stages` | `All` | Optional comma-separated MultiStage visual stage numbers. Flight phases and visual stages are separate concepts. |
| `FullDeflectionRate` | `30` | Body turn rate in degrees/second that requests full emission/deflection. |
| `ResponseTime` | `0.08` | Seconds of exponential visual smoothing. Zero responds immediately. |
