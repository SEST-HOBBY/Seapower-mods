# Multi-stage models and effects

The Multi-stage missiles module lets game models change meshes, effects and sounds over time. Existing definitions stay unchanged until configured.

## Steps

1. Enable **Multi-stage missiles**. Use [example_six_stage.ini](example_six_stage.ini) as a reference.
2. Merge the relevant entries into the existing `[Models]` section. Set `NumberOfStages` from 1 to 16.
3. Replace N with the stage number and supply your own asset paths. Restart and check a fresh instance.

## Stage keys

```ini
StageNMesh=
StageNMeshPosition=0,0,0
StageNMeshRotation=0,0,0
StageNSeparationTime=
StageNFlightEffect=
StageNFlightEffectClass=
StageNFlightEffectPosition=0,0,0
StageNFlightEffectRotation=0,0,0
StageNFlightEffectScale=0,0,0
# The fully numbered StageNFlightEffect1... Family is also accepted for slot 1.
StageNBurnTime=
StageNAudioClip=
StageNFlightEffect2=
StageNFlightEffect2Class=
StageNFlightEffect2Position=0,0,0
StageNFlightEffect2Rotation=0,0,0
StageNFlightEffect2Scale=0,0,0
StageNBurnTime2=
# Repeat the same pattern through FlightEffect8 / BurnTime8.
StageNSeparationEffect=
StageNSeparationEffectPosition=0,0,0
StageNJettisonMesh=
StageNJettisonMeshPosition=0,0,0
StageNJettisonMeshRotation=0,0,0
```

`StageNSeparationTime` accepts increasing seconds from launch, `WaterExit` or a game flight-stage name. A configured stage effect replaces the native flight effect. Keep native entries for users who disable the module.

`StageNAudioClip` loops for the stage. `StageNBurnTime` limits playback and 0 silences it. The optional `InFlightSound` continues across stages and can overlap the stage clip.

## Related guides

- [Stage timing and moving parts](README_StagePropulsionAndSubmodels.md)
- [Glow and detachable pieces](README_StageGlowAndJettison.md)
- [Child objects](README_Submunitions.md)
- [Impact visuals](README_ImpactSpeedEffects.md) and [particle audio](README_IniEffectAudio.md)
