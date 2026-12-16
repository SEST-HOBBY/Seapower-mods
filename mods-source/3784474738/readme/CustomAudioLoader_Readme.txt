Custom audio

Custom Audio Loader adds WAV sounds to Sea Power. You can switch alarms, sonar pings and distant missile audio independently.

Steps

1. Open AC Pack Settings > Audio and interface > Custom Audio Loader.
2. Enable the loader and choose Alarms, Sonar or Distant missile audio.
3. Restart Sea Power. To restore original audio across all categories, disable the loader and restart.

Distant missile audio adds rumble and explosions. The pack leaves engine sounds intact and disables replacement flight audio and sonic booms. The Sonar switch affects pings only. Gun and launcher sounds use the main switch. Remove any obsolete CombatAudio.dll from the active pack.

For mod makers

1. Put a PCM 16-bit WAV in your mod. Use mono for a positional sound.
2. Use a mod-relative path including .wav. See adding_own_sounds.ini for an example.
3. Edit the matching file under systems/ and restart. Check mod priority if another pack supplies the same sound.

Alarms           AlarmAudioClip_Mapping.ini (see NavalAlarm_Readme.txt)
Sonar pings      SonarAudioClip_Mapping.ini
Underwater       TorpedoAudioClip_Mapping.ini or NoisemakerAudioClip_Mapping.ini
Guns/launchers   WeaponAudioClip_Mapping.ini (see Gun_Firing_Audio_README.txt)
Distant sounds   DistantAudio_Mapping.ini

For rumble, edit [MissileMotor]. The supplied loop fades in from 300 to 1,200 metres. HalfLevelMetres is 5,500 and MaxDistanceMetres is 20,000. [MissileExplosion] controls explosions separately. Leave [FlightAudio] and [SonicBoom] disabled to keep the pack defaults.
