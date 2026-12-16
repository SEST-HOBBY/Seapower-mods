# Child objects in Multi-stage missiles

A game definition can create independent child objects. For purely visual debris, use [detachable pieces](README_StageGlowAndJettison.md).

## Steps

1. Enable **Multi-stage missiles**. Review the existing `[Models]` section.
2. Check `NumberOfSubmunitionLaunchers` and match N to each numbered group (1–128). Resolve each referenced INI name without the extension.
3. Restart and test a fresh instance. Older saves can disable changed or missing groups to avoid duplicates.

## Reference

| Key | Default / meaning |
|---|---|
| `SubmunitionNAmmunition` | Required ammunition INI name. Native Type=Missile, ordinary Type=Bomb, Type=Torpedo, and Type=Chaff are supported. |
| `SubmunitionNChaffSystem` | US_AIR_CHAFF_DISP. For Chaff only, a section in systems/weapons.ini supplying the native Effect and EffectPosition. |
| `SubmunitionNCount` | `1`. Range 1–128. |
| `SubmunitionNStage` | `1`. Release at or after entering this existing visual stage. |
| `SubmunitionNTime` | `0`. Seconds since carrier launch (0..86400), or a native flight-stage name. |
| `SubmunitionNDistance` | `-1` disables. Otherwise maximum 3D distance to the carrier aimpoint, metres. |
| `SubmunitionNInterval` | `0`. Seconds between rounds, maximum 3600. |
| `SubmunitionNMount` | Empty = carrier root. Optional exact Transform path relative to that root. It must already exist when airborne flight starts. |
| `SubmunitionNPosition` | `0,0,0`. Mount-local metres. |
| `SubmunitionNSpacing` | `0,0,0`. Mount-local metres added for each next round. |
| `SubmunitionNRotation` | `0,0,0`. Local Euler degrees for the carried mesh and initial drop pose. At native missile flight handoff, the flight axis aligns to the inherited plus ejection velocity, retaining roll. |
| `SubmunitionNEjectVelocity` | `0,0,0`. Mount-local m/s added to the carrier's actual velocity. X right, Y up, Z forward. |
| `SubmunitionNInitialDrop` | Omitted = daughter's native `[Guidance] DropDuration`, clamped to 0–120 s. `0` ignites immediately. Positive values give a ballistic unpowered missile release before native powered flight. Bombs remain in their native drop flight. Torpedoes use native parachute/water-entry timing. Chaff forms immediately. This timer applies only to missiles. |
| `SubmunitionNStowedMesh` | Empty = no extra carried visual. Optional child mesh/path resolved like a stage mesh from the carrier's resource root. One copy per round disappears on release. The launcher itself is a logical attachment, not a ship weapon system. |
| `SubmunitionNAim` | `Parent`, `Point`, or `Unguided`. |
| `SubmunitionNRadius` | `0`. Outer ground-plane spread radius, metres. Maximum 100000. |
| `SubmunitionNInnerRadius` | `0`. Inner radius 0–Radius. Equal radii produce a ring. |
| `SubmunitionNMaxSpreadVelocity` | `100`. Maximum additional horizontal m/s used to aim an unguided spread release, range 0–10000. |

Only one generation is supported. Already emitted chaff is transient. For overlapping composite visuals, `IndependentEffectInstances=True` applies to direct INI effects on this entry. Effect classes keep the standard game pool.
