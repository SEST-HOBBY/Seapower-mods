# Mk 5 model and glow

The `usn_w88_mk5` game entry uses the Euromod body mesh and a separate glow overlay.

## Steps

1. Enable Euromod assets and **Multi-stage missiles**.
2. Check `eu_missile_w88_mk5` in `assets/europack/models/weapons.obj` and the body material `ugm-133a_mat.ini`.
3. For the overlay, check `eu_missile_w88_mk5_glow.obj` and the material below. Restart to reload textures.

## Overlay

Use `assets/europack/materials/thermal_glow/w88_mk5_glow.ini` and `w88_mk5_glow_mask.png`. The orange gradient brightens toward the nose. The existing overlay uses U = 0.50 and V = 0.04 to 0.50. Regenerate it when the body geometry changes. Keep the [shared material](README_ThermalGlowMaterial.md) separate.
