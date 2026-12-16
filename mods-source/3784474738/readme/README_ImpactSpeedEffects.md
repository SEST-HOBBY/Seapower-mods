# Impact visuals

The Multi-stage missiles module can choose an alternate impact effect without any stage definitions. Only the presentation changes.

## Steps

1. Open the existing `[Particles]` section. Pick a real effect path from the [effect guide](../effects/explosions/emitters/README.txt).
2. Replace the sample path below. The direction flag is optional.
3. Restart and check a new instance. Remove the alternate entry to restore the usual effect.

~~~ini
[Particles]
HighSpeedHitDefaultExplosion=effects/your_kinetic_hit.ini
HighSpeedHitDefaultExplosionUseTargetVelocity=True
~~~

## Optional defaults

| Optional key | Default |
| --- | ---: |
| HitEffectSpeedThreshold | 3000 |
| HighSpeedHitEffectScaleMinSpeed | 3000 |
| HighSpeedHitEffectScaleMaxSpeed | 12000 |
| HighSpeedHitEffectScaleMin | 0.1 |
| HighSpeedHitEffectScaleMax | 2 |

Speeds use knots. Keep the upper speed above the lower one. Equal scale factors give a fixed size. A specific hit entry takes priority over the default. Explicit `None` suppresses the effect. Water splashes use separate entries.
