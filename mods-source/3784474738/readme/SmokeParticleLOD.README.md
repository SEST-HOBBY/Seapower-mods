# Smoke Particle LOD 0.7.0

Keep `SmokeParticleLOD.dll` and `SmokeParticleLOD.ini` together in the enabled mod folder. AnchorChain loads the DLL. In AC Pack Settings, the **Effect LOD** switch applies on the next game start. The running mod checks the INI for changes every two seconds.

## Diffuse trails

FastRibbons=True evaluates long trails in blocks of up to 32 history intervals when close to a camera. Perspective and orthographic cameras use their own projected scale. Only blocks near the configured threshold or still blending need individual particle checks. The mesh follows curvature and changes in opacity. Paused trails reuse settled geometry while the camera, simulation space, emitter and configuration remain unchanged. Set FastRibbons=False in Global to compare against full geometry.

With `Ribbons=True` in Global, compatible MultiStageMissiles StageSmokeTrail emitters use a textured mesh for distant smoke. Set this key to False to return to the original trail generator and ordinary particle thinning. Changing it during a mission can remove distant history. Reload a mission for a clean comparison.

The optional hook checks the driver fields and only takes new smoke_diffuse systems using the 8 by 16 atlas, a compatible simulation space and supported modules. Other effects remain on their normal path. Each section uses up to 16 original spacing intervals. In RibbonLOD, select Profile=Quality, Medium, Performance (default) or UltraPerformance. Resolution=Auto follows the camera. Enter a listed resolution to lock the pixel thresholds. The matching Ribbon section specifies the projected widths in pixels where particle blending starts and reaches full detail. Each camera interpolates between the configured 720p, 1080p, 1440p and 2160p heights. Smaller views use the 720p floor. Taller views scale the 2160p range proportionally. Looking along a trail increases intermediate detail only. Edit the two comma-separated widths for a height to tune the transition during play. VisiblePixels and HiddenPixels control the final ribbon fade, defaulting to 1.3 and 0.25 pixels. These profiles apply only to compatible diffuse trails. The history holds 1024 points per emitter. Hidden sections keep their history. The reduced mesh faces the view with the highest estimated pixel density for the trail or block. The detailed mesh follows the strongest visible view per section and uses a mirrored slice of the existing texture. Near samples use the existing particle system with deterministic sizes, rotations and ages. Ribbon width and opacity approximate the original curves. Animated noise and exact overlapping opacity can differ, especially during zoom and in reflections.

## Global settings

`[Global] Enabled=False` disables LOD and restores surviving partially faded smoke particles. The mod records effect sources in managed memory. Spawned effects receive priority, and a periodic scan on the game thread discovers other active particle systems in loaded scenes over several frames. `DiscoveryIntervalSeconds=1` sets the delay between completed scans (range 0.25 to 10 seconds). Very short effects can finish before discovery. When the mod can verify a clone and its emitter, path rules use the original INI or resource. Other effects use their scene hierarchy, emitter name and material.

`ProtectSingleParticles=True` protects systems limited to one particle. `ProtectSubEmitters=True` protects parent systems that trigger other particle systems. Child smoke systems can still be reduced. `Exclude=*nuclear*,*my_effect*` excludes matching effects, overriding category and rule settings.

## Categories and defaults

`[Defaults]` supplies settings inherited by `[Smoke]`, `[Dust]`, `[Bubbles]`, `[Sparks]`, `[Debris]`, `[Flame]`, `[Flash]`, `[Other]`. Categories use emitter and material names, not visual analysis. Unrecognized systems go to `Other`; use explicit rules if automatic classification is wrong. Flashes and flames take priority over smoke keywords. Default settings enable Smoke/Dust/Bubbles/Sparks/Debris; Flame/Flash/Other remain unchanged.

Each category supports:

| Key | Meaning / range |
| --- | --- |
| Enabled | True / False |
| FullQualityPixels | Projected particle diameter at full density; greater than MinimumQualityPixels |
| MinimumQualityPixels | Diameter at minimum density; at least 0.1 pixels |
| MinimumFraction | Fraction retained for small particles; 0.1â€“1 |
| MinimumParticles | At least this many surviving particles per system are protected; 1â€“10000 |
| UpdateIntervalSeconds | Inspection interval; 0.05â€“1 seconds |
| FadeSeconds | Removal fade in simulated seconds; at least twice the interval, at most 5 |
| ProtectYoungSeconds | Age before thinning may begin; zero or greater |

Sparks and Debris default to a 0.65 fraction and 12 protected particles. Add explicit values in those sections to override them.

## Per-effect rules

```ini
[Rule:OniksSmoke]
Match=*ramjet_large*smoke*
Category=Smoke
MinimumFraction=0.6

[Rule:KeepNuclear]
Match=*nuclear_500kt*
Enabled=False
```

`Match` compares comma-separated, case-insensitive wildcard patterns against source resource/INI path, object hierarchy, emitter name and material names. `*` matches any text; `?` one character. Later matching rules override earlier ones. Optional `Category` starts from that category's settings; other omitted keys retain previous values.

To explicitly include everything, including unidentified systems and flames, add this rule **last**:

```ini
[Rule:AllParticles]
Match=*
Enabled=True
```

Global exclusions and single-particle/sub-emitter protections still apply. Turning on all categories can damage effects whose appearance depends on a small number of billboards. Particle LOD does not control lights, sound, meshes, shader-only effects or physical debris objects.

## Limits and testing

Distance, FOV, resolution and each particle's position determine projected size. Near particles retain full density. Removed particles cannot return after zooming in; newly emitted nearby particles retain full density. Disable LOD and launch a new salvo for a clean comparison. World-space smoke keeps aging offscreen; no simulation freezing is used.

Thinning reduces alive simulation/rendering work, not initial emission cost. Inspection and discovery have CPU overhead. No fixed FPS gain is guaranteed. The included commented smoke stress-test rule deliberately exaggerates reduction.

Old `[SmokeParticleLOD]` configs still work and keep their former diffuse-only folder scope. Use the new schema for global coverage; do not combine old and new sections.


## Model LOD

The optional ModelLOD section controls visuals for launched missiles. All model and exhaust thresholds use actual camera pixels independently of the ribbon preset. Zoom changes the projected size. At a projected bounds diagonal of 64 pixels or less, a Euromod stage named with the _body suffix can use its existing full mesh. The resolver strips the suffix, reuses the loaded main mesh or looks up the named child in the loaded Euromod weapons resource. Meshes are cached on demand. No mesh analysis or model generation runs at mission start. Missing matches keep the original visual. Above 80 pixels the original body and separate fin renderers return.

At 2 pixels or less the tracked body and identified fin renderers are hidden. Above 3 pixels they can return. HideBelowPixels < ShowAbovePixels < MergeBelowPixels < DetailAbovePixels. Render suppression is released on stage changes, loss of ownership and configuration disable. Launch meshes, flight logic and particle trails stay independent. The original model and colliders stay in place.

## Local exhaust

FlameLOD includes eligible local exhaust_main, exhaust_nozzle_halo, exhaust_hotgas and exhaust_warm_smoke leaves under a running particle driver. World and custom-space systems, dense smoke and long trails stay separate. The ordinary Flame category controls thinning independently.

After WarmupSeconds, the projected diagonal of the entire local group determines the transition. At 18 pixels the systems freeze and local hot gas and warm smoke hide if a core remains. At 5 pixels a billboard replaces eligible emitters. At 1 pixel the glow disappears. The return thresholds are 1.5, 8 and 26 pixels. The group is checked every 0.1 seconds. SharedGlow=True batches glows by shared material and layer and updates their positions each frame. Different materials can produce multiple batches. SharedGlow=False uses the individual glow renderer. ProxySizeMultiplier controls billboard size. Actual brightness, draw calls and frame time need in-game testing.

Use CullBelowPixels < ShowAbovePixels < ProxyBelowPixels < ProxyAbovePixels < FreezeBelowPixels < ResumeAbovePixels. Each subsystem can be switched off with its own Enabled key. Configuration changes reload within two seconds.

## Effects outside camera views

[FlameLOD] PauseOffscreen=True pauses eligible local missile flames after warm-up when their full bounds are outside all matching active game/reflection cameras. A 10% screen-edge margin helps avoid flicker. The original particles remain attached to the missile. Returning to view restores normal distance LOD within CheckIntervalSeconds (0.1 in the shipped INI), respecting game pause and engine shutdown. Unknown camera/bounds data keeps the effect running. Set PauseOffscreen=False to retain only distance LOD.

[Global] OffscreenSmokeIntervalSeconds=1 reduces the frequency of this mod's per-particle smoke inspection outside camera views (range 0.05-5 seconds). Smoke emission, simulation and aging are not paused or cleared by this feature; existing native culling settings are retained. Visible parts of long trails count even if the emitter is outside the screen. Returning to view restores the configured normal inspection interval (0.2-0.25 seconds here). Set this value to 0.05 to disable the extra delay.

Rendering still uses Unity's camera culling. This feature does not change effect materials, emission rates, lighting or game AI. No in-game FPS gain has been measured for 0.7.0.
