# Particle effect audio

An effect can play its own sound when particles appear. Each instance adds a layer alongside the original sound.

## Steps

1. Enable Multi-stage missiles. For external WAVs, enable Custom Audio Loader too.
2. Add the section below beside `[Main]` in the particle INI. Replace the sample path with a real mono PCM 16-bit WAV in your mod.
3. Restart and check for duplicate sounds, especially on child emitters.

~~~ini
[Audio]
Clip=audio/effects/my_explosion.wav
Volume=0.8
MinDistance=50
MaxDistance=5000
Loop=False
Delay=0
FinishOnStop=True
~~~

## Options

| Key | Default | Meaning |
|---|---|---|
| Clip | empty | Game audio resource or custom WAV path. An empty/missing value disables the layer. |
| Volume | 1 | Gain from 0 to 1, before the game's SFX/master volume. |
| MinDistance | 20 | Metres from the listener/camera within which the sound has full configured volume. Positive. |
| MaxDistance | 2000 | Metres where volume reaches zero. Greater than MinDistance, up to 1,000,000. |
| Loop | False | Repeat while this particle system emits. |
| Trigger | Emission | Emission waits for this system's first live particle, including particle start delays. Play starts when the system is playing, useful for an empty carrier emitter. |
| Delay | 0 | Additional mission seconds after the trigger, 0..3600. Pending sound is cancelled when the effect ends. |
| Pitch | 1 | Playback pitch/speed, 0.1..3. Independent of game time acceleration. No Doppler shift. |
| FadeIn | 0 | Fade in over 0..60 playback seconds. |
| FadeOut | 0.15 | Fade out over 0..60 playback seconds when stopped with the effect. |
| FinishOnStop | True | Let a non-looping clip finish at the effect's last position after the effect ends. False fades it out instead. Loops always stop. |

Distances use metres from the camera. Volume falls linearly between the two distances.
