# Effect LOD

Effect LOD reduces the number of small particles drawn at a distance. Smoke, dust, bubbles, sparks and debris have separate settings.

## Steps

1. Enable **Effect LOD** under **Performance** and restart.
2. Open `SmokeParticleLOD.ini` beside the DLL. Edit an existing category or add a rule like the one below.
3. Wait two seconds for INI changes. Compare the same camera view. Use `Enabled=False` in `[Global]` to disable thinning.

## Change one effect

```ini
[Rule:OniksSmoke]
Match=*ramjet_large*smoke*
Category=Smoke
MinimumFraction=0.6

[Rule:KeepNuclear]
Match=*ac_terra*,*ac_pelagos*
Enabled=False
```

`Match` accepts comma-separated patterns for resource paths, names and materials. Use `*` for any text and `?` for one character. Later rules win. `Enabled=False` in a rule protects the matched effect.

## Category settings

| Key | Meaning / range |
| --- | --- |
| Enabled | True / False |
| FullQualityPixels | Projected particle diameter at full density. Greater than MinimumQualityPixels |
| MinimumQualityPixels | Diameter at minimum density. At least 0.1 pixels |
| MinimumFraction | Fraction retained for small particles. 0.1–1 |
| MinimumParticles | At least this many surviving particles per system are protected. 1–10000 |
| UpdateIntervalSeconds | Inspection interval. 0.05–1 seconds |
| FadeSeconds | Removal fade in simulated seconds. At least twice the interval, at most 5 |
| ProtectYoungSeconds | Age before thinning may begin. Zero or greater |

## Optional ribbon profiles

Only builds with a `[RibbonLOD]` section offer these controls. For compatible diffuse trails, choose `Quality`, `Medium`, `Performance` or `UltraPerformance` under `Profile`. Leave `Resolution=Auto` to follow the camera.

In `[Global]`, set `FastRibbons=False` to compare full geometry or `Ribbons=False` to return to ordinary particles. Reload the mission after switching because distant trail history can disappear.
