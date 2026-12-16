Gun sounds

A mapped WAV replaces the original shot sound. Launcher effects still provides the flash, smoke and animations.

Steps

1. Enable Custom Audio Loader and Launcher effects.
2. Edit the matching section in systems/WeaponAudioClip_Mapping.ini. Use your own WAV path.
3. Restart Sea Power and check for a single sound per shot.

[MK45]
WeaponAudioClip=audio/weapons/Gun-MK45.wav
WeaponAudioPosition=0,0,0
WeaponAudioRollOff=Logarithmic
WeaponAudioDistance=1,10
WeaponAudioVolume=1.2
WeaponAudioAudibility=Above

A missing override keeps the original sound. An explicit empty value, None or Off requests silence. Keep the visual effect mapping intact.
