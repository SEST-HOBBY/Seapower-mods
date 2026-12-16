Ship and shore alarms

Alarm profiles choose a sound by operator, model and service year. Players only need the Alarms switch under Custom Audio Loader.

Steps

1. Open systems/AlarmAudioClip_Mapping.ini in your mod. Copy a matching profile.
2. Replace MODEL with the unit INI filename without .ini. Use the operator nation code.
3. Set the clip path or supply ServiceEntryYear to correct the year. Restart Sea Power.

The model clip wins, followed by the narrowest matching year range and then the national default. An unknown year falls back to the nation. The variant service date can differ from the actual hull date. Year boundaries are game presets.

[US.Ship.Unit.MODEL]
ServiceEntryYear=1960

[US.SAM.Unit.MODEL]
IncomingAlarmAudioClip=audio/alarms/Incoming_US.wav

ShipAlarmAudioClip selects a ship tone. ShipAlarmFirst=True plays it before the announcement. ShipAlarmDurationSeconds=0 preserves the whole clip. ShipAlarmRepeatCount counts extra rounds (0 once, 1 twice, -1 unlimited). ShipAlarmPauseSeconds sets the gap between rounds. Crew audio plays at the ship. Player voice lines stay separate.

Recordings and credits

Pipe reference: https://www.youtube.com/watch?v=TyVzeh7rHlM
Source: https://www.policeinterceptor.com/navysounds.htm
UK performance, lirbugler: https://www.youtube.com/watch?v=ElYTrdLu41k
Japan performance, Take Your Stations: https://www.youtube.com/watch?v=p_2q0GEYQ6o
https://www.royalnavy.mod.uk/news/2021/april/18/20210418-action-stations
Existing modern UK: https://www.policeinterceptor.com/navysounds.htm
Existing modern Japan: https://www.youtube.com/watch?v=M-ROP3_KWXU
Bell: https://www.youtube.com/watch?v=asrKlWBpQhE
Phrase evidence: https://www.bundeswehr.de/de/auftrag/einsaetze/unifil-air-warning-red-korvette-gefecht-4912134
Model: https://huggingface.co/hvoss-techfak/F5-TTS-German (CC-BY-NC-4.0).
German speech is synthetic. The Hamburg tone is a game approximation.

Siren: siren2001.wav by guitarguy1985, CC0-1.0.
https://freesound.org/people/guitarguy1985/sounds/87962/
https://creativecommons.org/publicdomain/zero/1.0/
Source is the public HQ MP3 preview, not the original WAV.
Processed: mono 48 kHz PCM16, excerpt, filters, loop crossfade and level normalization. Recorded outdoor ambience retained.
This is a generic US mechanical siren, not a verified original HAWK or Patriot alarm.
