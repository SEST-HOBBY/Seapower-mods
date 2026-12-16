# Stage timing and moving parts

Stage-owned submodels animate parts such as covers and doors independently of the main mesh.

## Steps

1. Open the existing `[Models]` section. See [the stage guide](README_MultiStageMissilesMod.md) for numbering.
2. Reference a registered `[Submodels]` section with `StageNSubmodel1` through `StageNSubmodel16`. Supply `Mesh` or `Object`. Avoid duplicate native entries.
3. Add the animation keys below. Set `StageNInheritSubmodels=True` on the receiving stage to continue an animation. Otherwise the part disappears.
4. Restart and inspect a fresh instance.

## Timing

`StageNBurnTimeDelay` delays stage effects and sound. `StageNBurnTime` supplies the shared duration. Indexed durations 2–8 affect individual effects only. Explicit numeric separation times use the launch clock. Without a separate trigger, the transition follows delay plus duration.

For visual-only edits, preserve the original motor settings. `StageNAcceleration` changes the simulation. `UseBaseGameThrust=True` adds native thrust to stage thrust. Disabling native thrust alone provides no replacement.

## Animation keys

| Key after `StageNSubmodelM` | Value / default |
|---|---|
| `StartPosition`, `EndPosition` | Local x,y,z, same model units as StageNMeshPosition |
| `StartRotation`, `EndRotation` | Local Euler x,y,z, degrees. Full turns allowed |
| `StartScale`, `EndScale` | Local x,y,z factors |
| `Duration` | Seconds, `0..86400`. Default 0 (instant after Delay) |
| `Delay` | Seconds from stage entry, `0..86400`. Default 0 |
| `Interpolation` | `SmoothStep` (default) or `Linear` |

Missing start values use the current pose. Missing end values keep that channel still. Reusing the same section without new transforms preserves progress.
