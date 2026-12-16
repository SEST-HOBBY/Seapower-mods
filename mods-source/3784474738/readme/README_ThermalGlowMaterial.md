# Glow material

The shared additive material makes an overlay appear bright against dark surroundings. It casts no light.

## Steps

1. Place the overlay just above the model to avoid flicker. Keep bright UVs near the centre and fading edges near the texture border.
2. Merge the example into `[Models]`. Replace the mesh name and use an existing stage.
3. Restart and check the result against light and dark backgrounds.

```ini
ThermalGlowMaterial=assets/europack/materials/thermal_glow/thermal_glow.ini
ThermalGlowMaxIntensity=3
Stage2GlowMesh=YOUR_GLOW_MESH
Stage2InheritGlow=False
Stage2GlowFadeInTime=2
```

Use `ThermalGlowMaxIntensity` for brightness. Editing `_TintColor` in the shared material affects every user of it. Copy the material for a custom tint and leave the final alpha digits at `FF`.
