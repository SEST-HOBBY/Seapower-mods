# Trident C4 game preset

A fictional variant uses shared Euromod assets. Its values are game settings. Installing it leaves existing scenarios unchanged.

## Steps

1. Enable AC Pack and the required Euromod assets.
2. Enable **Multi-stage missiles** and **Missile control**. Restart Sea Power.
3. For a missing model, check the references below and the [Mk 5 asset guide](README_W88_Mk5.md).

## Files

- `ammunition/usn_ugm-96a.ini`: independent C4 ammunition definition based on the D5 configuration.
- `ammunition/usn_trident_c4.ini`: alias for the same C4 ammunition.
- `ammunition_overwrite/usn_ugm-96a_OVWR.ini`: stage motors, D5 visual assets, launch control and four RV mounts. Applies to the C4 names only.
- `ammunition/usn_w76_mk4.ini`: independent Mk4 daughter definition, using the existing Mk5 body and glow overlay.
