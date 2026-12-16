# Glow and detachable pieces

Add a glowing overlay or release visual debris when the game model changes stage.

## Steps

1. Choose a [glow material](README_ThermalGlowMaterial.md) and matching overlay mesh.
2. In `[Models]`, replace N with a stage number. Use both speed values at `-1` for a time-driven glow.
3. For detachable parts, use the example below. Restart and inspect a stage transition.

## Glow settings

| Key | Default / meaning |
|---|---|
| `ThermalGlowMaterial` | Required material resource path. Omit to disable thermal glow. |
| `ThermalGlowMesh` | Optional first mesh, also usable without `NumberOfStages` (one stage). |
| `ThermalGlowStartStage` | `1`. Earliest permitted stage. |
| `ThermalGlowStartSpeed` / `ThermalGlowFullSpeed` | `1600` / `3000` knots. Full must exceed start. Set **both to `-1`** for time-driven engine glow. Omission keeps atmospheric defaults. |
| `ThermalGlowMaxIntensity` | `3`, range 0–100. Multiplies material RGB. |
| `ThermalGlowHeatUpTime` / `ThermalGlowCoolDownTime` | `1.5` / `4` seconds, range 0.01–3600. Response time constants. |
| `ThermalGlowStartDelay` / `ThermalGlowFadeInTime` | `0` / `2` seconds, range 0–3600. |
| `StageNGlowMesh` | Omit/empty to keep the preceding mesh. |
| `StageNGlowEnabled` | `True`. `False` hides glow and stops that stage's heating. The next enabled stage starts cold. |
| `StageNInheritGlow` | `True`. Inherit heat, delay and fade progress. `False` starts cold with this stage's timing. |
| `StageNGlowStartDelay` / `StageNGlowFadeInTime` | Override global timing when starting cold. Inheritance does not restart these timers. |
| `StageNGlowHeatUpTime` / `StageNGlowCoolDownTime` | Override the global thermal response times. |
| `StageNGlowPosition` / `StageNGlowRotation` / `StageNGlowScale` | Local `x,y,z`. Rotation in degrees, scale positive. Same mesh retains previous values. New mesh defaults to `0,0,0`, `0,0,0`, `1,1,1`. |

## Detachable pieces

Use the unnumbered keys for the first object and suffixes 2–32 for more. Each piece appears once when leaving the stage. The last stage needs another transition. Detached pieces are visual only and disappear on reload.

```ini
Stage2JettisonMesh=cover_left
Stage2JettisonMeshPosition=-0.02,0,0
Stage2JettisonVelocity=-4,0,0
Stage2JettisonAngularVelocity=0,0,30
Stage2JettisonLifetime=15
Stage2JettisonGlowMesh=cover_left_glow

Stage2JettisonMesh2=cover_right
Stage2JettisonMeshPosition2=0.02,0,0
Stage2JettisonVelocity2=4,0,0
Stage2JettisonAngularVelocity2=0,0,-30
Stage2JettisonLifetime2=15
Stage2JettisonGlowMesh2=cover_right_glow
Stage2JettisonAudioClip2=audio/my_mod/cover_release.wav
Stage2JettisonAudioVolume2=0.5
```

Position and rotation are local. Velocity uses metres per second and angular velocity uses degrees per second. A glow mesh inherits the departing stage’s heat and cools on the detached part.
