"""The Royal Navy's own-flag aircraft, for own_aircraft.py.

- rn_wildcat: IN SERVICE. The AW159 Wildcat HMA2, the small helicopter of the
  Royal Navy's frigates and destroyers. Until MNO 1.2.13 it came from the
  Workshop item "Royal Navy Westland Lynx HAS.3 Kitbash [OLD]" (3373356293),
  which its author has replaced by a mod without a Wildcat. MNO's own takes over
  the same id, squadron numbers and loadout names, so careers, saves, Northern
  Watch and Southern Watch keep their Wildcats. Nothing of the old file is used.

The aircraft it stands on is the Euromod's Lynx HMA.8, the Wildcat's direct
predecessor: the Wildcat has a new tail and nose, but nearly the same cabin,
rotor and weapon pylons. The old one stood on the American Seasprite.

What differs from the Lynx, and where it comes from:
  speed          168 kn (311 km/h); range 420 nmi (777 km); empty weight 3,300 kg
                 of a maximum of 6,000: https://en.wikipedia.org/wiki/AgustaWestland_AW159_Wildcat
  fuel           1,200 kg, an estimate that leaves some 1.2 t for weapons.
  camera         the Euromod's third-generation FLIR for the MX-15 turret, and
                 its laser designator (the Brite Star II's), which Martlet needs.
  radar, ESM     the Lynx's own Seaspray and Orange Reaper stand in.
  no sonobuoys   the Royal Navy's Wildcat drops none and has no dipping sonar:
                 it attacks what a Merlin or a ship finds.
  weapons        up to four Sea Venom, up to twenty Martlet (five a launcher) or
                 two Sting Ray.

The missiles, each an alias of an author's round with the keys that differ:
  mno_sea_venom  on the Sea Skua it replaces. 120 kg, a 30 kg warhead like the
                 Sea Skua's, 20 km, high subsonic, an imaging infrared seeker.
                 In service since October 2025.
                 https://en.wikipedia.org/wiki/Sea_Venom_(missile)
                 https://thedefensepost.com/2025/10/07/royal-navy-sea-venom-2/
                 The seeker keys are those of the Euromod's NSM, which has the
                 same kind of seeker; how far it sees (6 nmi) is an estimate.
  mno_martlet    on the AGR-20A, a laser-guided rocket of the same size. 13 kg,
                 a 3 kg warhead, Mach 1.5, 8 km. In service since 2021.
                 https://en.wikipedia.org/wiki/Martlet_(missile)

Nothing here has been seen in the game yet.
"""

READY = {"ReadyUpTime": "25", "CoolDownTime": "30"}
# Five tubes a launcher, three over two; 0.0017 is 12 cm.
FIVE = "-0.0017,0,0|0,0,0|0.0017,0,0|-0.0009,-0.0017,0|0.0009,-0.0017,0"


def on_pylons(round_id):
    return {f"Station{n}": round_id for n in (3, 4, 5, 6)}


OWN = {
    "rn_wildcat": {
        "base": "rn_sea_lynx_mk8", "nation": "UK", "since": 2015,
        "type": "Helicopter", "name": "AW159 Wildcat HMA2,Wildcat",
        "description": "The Royal Navy's small ship helicopter since 2015, developed from the Lynx. It finds and attacks "
                       "boats and small warships with Sea Venom and Martlet missiles and carries two Sting Ray torpedoes "
                       "for submarines that others have found: it has no sonar of its own.",
        "squadron": "Wildcat HMA2 815 NAS,Wildcat HMA2", "callsign": "Blackcat",
        "squadrons": [{"name": "Wildcat HMA2 825 NAS,Wildcat HMA2", "callsign": "Kingfisher"},
                      {"name": "Wildcat HMA2 700W NAS (trials),Wildcat HMA2", "callsign": "Yeovil"},
                      {"name": "Wildcat HMA2 815 NAS (detachment),Wildcat HMA2", "callsign": "Portland"}],
        "markings": {"General": {"SerialnumberReferences": "Modex", "EmblemReference": "Emblem"}},
        "keys": {
            "AI": {"Role": "ASW,AsuW,MPA"},
            "Physics": {"MaxSpeedAtSeaLevel": "168", "EmptyMass": "3300", "MaxFuel": "1200", "MaxRange": "420"},
            "SensorSystems": {"NumberOfSensorSystems": "6"},
            "SensorSystem3": {"SystemName": "eu_Star_SAFIRE_III"},
            "SensorSystem6": {"Type": "LaserDesignator", "SystemName": "eu_AAQ-22D_LTD", "Mount": "Dummy",
                              "MountPosition": "0,0,0", "ModuleType": "Sensor"},
            "WeaponSystems": {"AvailableLoadouts": "ASW,AntiShip,Strike,Empty"},
            "WeaponSystem1": {"AssociatedSensors": "SensorSystem2,SensorSystem3,SensorSystem6",
                              "FiringArcs": "-30,30", "MartletPositions": FIVE},
            # An empty station is one without a store: no sonobuoys.
            "WeaponSystem1Default": {"Station7": "", "Station8": "", "Station9": ""},
            "WeaponSystem1ASW": {"Station7": "", "Station8": "", "Station9": ""},
            "WeaponSystem1AntiShip": on_pylons("mno_sea_venom"),
            "WeaponSystem1Strike": {"SubModelsToHide": "Pylons,ASM_Pylons", **READY,
                                    **on_pylons("mno_martlet|Martlet")},
        },
    },
}

OWN_ROUNDS = {
    "mno_sea_venom": {
        "base": "rn_sea_skua",
        "name": "Sea Venom,,ASM,The British and French light anti-ship missile that took over from the Sea Skua in 2025. "
                "It skims the sea for up to 20 km and finds its target with an infrared camera, so the helicopter can "
                "turn away after launch.",
        "keys": {
            "General": {"Mass": "120", "AmmoPoints": "300", "WeaponCosts": "305000", "CurrentYearCost": "1060000",
                        "IOCDate": "2025", "FOCDate": "2026"},
            "Guidance": {"GuidanceType": "1", "MidCourseCorrection": "1", "InitialFlightPhaseDuration": "2.0",
                         "SeaSkimmingAlt": "20.0", "SeaSkimmingMaxDescentAngle": "45.0", "SeaSkimmingNoseUp": "2.0",
                         "SeaSkimmingStartDistToTarget": "1000", "TerminalApproachDist": "3.0",
                         "MaxVelocity": "560", "MinLaunchRange": "0.5", "MaxLaunchRange": "10.8",
                         "SeekerFOV": "60,10", "SeekerActiveRange": "0.0", "SeekerPassiveRange": "6.0"},
        },
    },
    "mno_martlet": {
        "base": "usn_agr-20a",
        "name": "Martlet,LMM,ASM,The British Lightweight Multirole Missile. The helicopter holds a laser on the target "
                "until it hits. Small and cheap, for fast boats, and up to twenty hang on one Wildcat.",
        "keys": {
            "General": {"Mass": "13", "AmmoPoints": "40", "WeaponCosts": "60000", "CurrentYearCost": "110000",
                        "IOCDate": "2021", "FOCDate": "2025"},
            "Guidance": {"MaxVelocity": "990", "MinLaunchRange": "0.3", "MaxLaunchRange": "4.3",
                         "MinLaunchAltitude": "0", "TypicalFiringAlt": "500", "TypicalLaunchVelocity": "60"},
            # Seen on its launcher, unlike a rocket in its pod.
            "Models": {"ResourcesMeshForLaunch": "usn_apkws"},
        },
    },
}
