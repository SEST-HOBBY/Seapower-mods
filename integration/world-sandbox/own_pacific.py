"""Japan's and South Korea's own-flag aircraft and rounds, for own_aircraft.py.

In service or ordered:
- jasdf_f-35a: no mod carries Japan's F-35A. It takes the grey one without a
  roundel, as Germany's does. JSM arrived in 2026, JASSM-ER is on order; Japan
  has not ordered the LRASM or the AIM-260, so those fits are left out.
- jasdf_f-15jsi: the F-15J rebuilt with the APG-82(V)1 and JASSM-ER. The first
  aircraft for the squadrons slipped to Japan's fiscal year 2029, so in October
  2028 only the development aircraft fly.
- rok_f15k_plus: the F-15K with the APG-82(V)1 and the EPAWSS electronic
  warfare suite. The first two are due by the end of 2028.

Special squadrons, whose missiles are still in test:
- jp_f-2a_adtw: the Air Development and Test Wing at Gifu flies the
  air-launched upgraded Type 12 (Type 25), two on an F-2, since 30 July 2026.
- rok_kf21_blk2: the 52nd Test and Evaluation Group with the ground attack fits
  of KF-21 Block II, in test from 2027, and the Cheonryong cruise missile.

The missiles are aliases of rounds the collection has and look like them: the
Type 25 like the LRASM, the Cheonryong like the Taurus, the AAM-5 like the
IRIS-T, the SLAM-ER like the Harpoon it grew from, HACM like the Blackbeard.
Unless a line says otherwise their mass and price are those rounds' figures.

- mno_agm-84h: the collection's own SLAM-ER (usn_agm_84k) is steered by radio
  and needs an AWW-13 pod the F-15K model does not have. Ours finds the target
  area by itself, as the JASSM does, and homes on the target's heat. Turkey's
  F-16 carries it too (modern-aircraft/review_europe.py).
- mno_hacm: its figures are not published. Range is the 1,000 nmi one source
  reports, speed "above Mach 5", price that of the AGM-183A.

Sources
  https://theaviationist.com/2025/01/16/japan-additional-agm-158-jassm-er-fms/
  https://armyrecognition.com/news/aerospace-news/2026/japan-receives-first-norwegian-made-joint-strike-missiles-for-f-35a-fighters
  https://www.eurasiantimes.com/japans-f-15-super-interceptor-program-slips-to-2029-tokyo-leans-on-f-35s-6th-gen-gcap-to-check-china/
  https://theaviationist.com/2026/07/30/japan-captive-carry-air-launched-type-25/
  https://www.navalnews.com/naval-news/2026/07/japan-tests-air-launched-upgraded-type-12-anti-ship-missile/
  https://theaviationist.com/2024/11/22/south-korean-f-15k-upgrade-fms/
  https://www.flightglobal.com/fixed-wing/south-korea-fast-tracks-kf-21-ground-attack-capability/164147.article
  https://en.wikipedia.org/wiki/KALCM_Cheonryong
  https://militarnyi.com/en/news/japanese-f-2-fighter-jets-equipped-with-new-aam-5-air-to-air-missiles/
  https://www.globalmilitary.net/missiles/aam-5/
  https://en.wikipedia.org/wiki/AGM-84H/K_SLAM-ER
  https://military-history.fandom.com/wiki/Hypersonic_Attack_Cruise_Missile
"""

GPS = {"Type": "Radar", "SystemName": "GPS_Receiver", "Mount": "Dummy", "ModuleType": "Sensor"}
READY = {"ReadyUpTime": "15", "CoolDownTime": "120"}


def stations(numbers, store):
    return {f"Station{n}": store for n in numbers}


F15JSI_AIR = {**READY, **stations((1, 2, 5, 6), "mno_jp_aam5"), **stations((7, 8, 9, 10), "jp_aam-4")}
F2_HIDE = ("Outer_AAM_Pylon_Left,Outer_AAM_Pylon_Right,LAU_Outer_Right,LAU_Outer_Left,LAU_Inner_Right,"
           "LAU_Inner_Left,Pave_Sniper_Pylon,TwinRail_Outer_Left,TwinRail_Outer_Right,TwinRail_Inner_Left,"
           "TwinRail_Inner_Right")
KF21_METEOR = stations((7, 8, 9, 10), "fr_meteor")
KF21_IRIST = stations((11, 12), "eu_iris-t|MNO_IRIST")

OWN = {
    "jasdf_f-35a": {
        "base": "raaf_f-35a", "nation": "Japan", "since": 2018,
        "type": "Fighter", "name": "F-35A Lightning II (Japan),F-35A",
        "description": "Japan's first F-35As went to Misawa, where the 301st and 302nd Tactical Fighter Squadrons fly "
                       "them. They carry the Joint Strike Missile inside, and the JASSM-ER is on order for them.",
        "squadron": "F-35A 301st TFS,F-35A", "callsign": "Misawa",
        "livery": ("assets/models/vehicle/aircraft/f-35/textures/", "f-35a_tex.png"),
        "keys": {"WeaponSystems": {"AvailableLoadouts": "AirToAirStealth,AirToAir,StrikeStealth,Strike,"
                                                        "StrikeLongRangeStealth,StrikeLongRange,AntiShip,"
                                                        "AntiShipHeavy,MNO_PAC_F35A_JASSM"}},
    },
    "jasdf_f-15jsi": {
        "base": "jasdf_f-15j_peaceeagle", "nation": "Japan", "since": 2028,
        "type": "Fighter", "name": "F-15J Super Interceptor,F-15JSI",
        "description": "The F-15J rebuilt with the APG-82(V)1 radar and JASSM-ER cruise missiles. Japan is having 68 "
                       "converted. The first for the squadrons are due in fiscal year 2029, so in 2028 only the "
                       "development aircraft fly.",
        "squadron": "F-15JSI Air Development and Test Wing,F-15JSI", "callsign": "Gifu",
        "livery": ("assets/ships/materials/", "jasdf_f-15j_tx_304.png"),
        "keys": {
            "AI": {"Role": "Fighter,Bomber"},
            "SensorSystems": {"NumberOfSensorSystems": "6"},
            "SensorSystem2": {"SystemName": "AN/APG-82(V)1"},
            "SensorSystem6": GPS,
            "WeaponSystems": {"AvailableLoadouts": "MNO_PAC_F15JSI_AIR,MNO_PAC_F15JSI_JASSM"},
            "WeaponSystem1": {"AssociatedSensors": "SensorSystem2,SensorSystem6",
                              "MNO_JASSMPositions": "0,0.003,0.001"},
            "WeaponSystem1MNO_PAC_F15JSI_AIR": {**F15JSI_AIR, **stations((11, 12, 13), "usaf_tank_610_f-15")},
            "WeaponSystem1MNO_PAC_F15JSI_JASSM": {**F15JSI_AIR, "Station11": "usaf_tank_610_f-15",
                                                  **stations((12, 13), "usn_agm-158b-2|MNO_JASSM")},
        },
    },
    "jp_f-2a_adtw": {
        "base": "jp_f-2a_late", "nation": "Japan", "since": 2028,
        "type": "Fighter", "name": "F-2A Test Wing (Type 25),F-2A",
        "description": "The Air Development and Test Wing at Gifu has flown the air-launched Type 25 missile, the "
                       "upgraded Type 12, on its F-2s since July 2026: two under each aircraft, with a reach of about "
                       "1,000 km. Here the wing goes to war with its test rounds.",
        "squadron": "F-2A Air Development and Test Wing,F-2A", "callsign": "Gifu",
        "livery": ("aircraft/f-2a/generic/", "jp_f-2a_tx.png"),
        "keys": {
            "SensorSystems": {"NumberOfSensorSystems": "6"},
            "SensorSystem6": GPS,
            "WeaponSystems": {"AvailableLoadouts": "MNO_PAC_F2_TYPE25,AirToAir,AirToAirLongRange,AntiShip"},
            "WeaponSystem1": {"AssociatedSensors": "SensorSystem2,SensorSystem5,SensorSystem6",
                              "MNO_Type25Positions": "0,0.00097,-0.0067"},
            "WeaponSystem1MNO_PAC_F2_TYPE25": {
                "SubModelsToHide": F2_HIDE, **READY, **stations((1, 2), "jp_aam-3"),
                **stations((3, 4), "jp_tank_610_f-2a|FuelTank"),
                **stations((5, 6), "mno_jp_type25_air|MNO_Type25"),
                "Station11": "jp_tank_300_f-2a|FuelTank_Center", "LevelAttack": "Missiles"},
        },
    },
    # Its stations, racks and sensors come with the patch to rok_kf21 (modern-aircraft/review_pacific.py).
    "rok_kf21_blk2": {
        "base": "rok_kf21", "nation": "South_Korea", "since": 2028,
        "type": "Fighter", "name": "KF-21 Boramae Block II (test),KF-21",
        "description": "The KF-21s of the 52nd Test and Evaluation Group, which has tested the fighter's ground attack "
                       "weapons since 2027: guided bombs and the Cheonryong cruise missile, neither in squadron "
                       "service yet.",
        "squadron": "KF-21 52nd Test and Evaluation Group,KF-21", "callsign": "Boramae",
        "keys": {
            "WeaponSystems": {"AvailableLoadouts": "MNO_PAC_KF21_CHEONRYONG,MNO_PAC_KF21_SDB,"
                                                   "MNO_PAC_KF21_LJDAM,MNO_PAC_KF21_GBU12,MNO_PAC_KF21_AIR"},
            "WeaponSystem1MNO_PAC_KF21_CHEONRYONG": {
                **KF21_METEOR, **KF21_IRIST, **stations((15, 16), "mno_ko_cheonryong|MNO_Cheonryong")},
            "WeaponSystem1MNO_PAC_KF21_SDB": {
                **KF21_METEOR, **KF21_IRIST, **stations((15, 16), "usn_gbu-39_quad|MNO_SDB")},
            # The GBU-54 is a GBU-12's 500 lb bomb with another nose and tail, and takes its rack.
            "WeaponSystem1MNO_PAC_KF21_LJDAM": {
                **KF21_METEOR, **KF21_IRIST, **stations((13, 14, 15, 16), "usaf_gbu-54|MNO_GBU12")},
            "WeaponSystem1MNO_PAC_KF21_GBU12": {
                **KF21_METEOR, **KF21_IRIST, **stations((13, 14, 15, 16), "usn_gbu-12d|MNO_GBU12")},
        },
    },
    "rok_f15k_plus": {
        "base": "rok_f15k", "nation": "South_Korea", "since": 2028,
        "type": "Fighter", "name": "F-15K+ Slam Eagle,F-15K+",
        "description": "The F-15K with the APG-82(V)1 radar and the EPAWSS electronic warfare suite. South Korea is "
                       "having its 59 aircraft converted, the first two by the end of 2028.",
        "squadron": "F-15K+ 11th Fighter Wing,F-15K+", "callsign": "Daegu",
        "keys": {
            "SensorSystem2": {"SystemName": "AN/APG-82(V)1"},
            "SensorSystem3": {"SystemName": "AN/ALQ-250_EPAWSS(ESM)"},
            "SensorSystem4": {"SystemName": "AN/ALQ-250_EPAWSS(ECM)"},
            "WeaponSystems": {"AvailableLoadouts": "AirToAir,AirToAirLongRange,MNO_PAC_F15K_TAURUS,"
                                                   "MNO_PAC_F15K_SLAMER,MNO_PAC_F15K_HARPOON,"
                                                   "MNO_PAC_F15K_LJDAM"},
        },
    },
}

# An alias gets none of the patches to its base, so MNO's corrections to the
# LRASM (satellite link, seeker) and the Taurus (warhead) are repeated here.
OWN_ROUNDS = {
    "mno_jp_type25_air": {
        "base": "usn_agm-158c-3",
        "name": "Type 25 (air-launched),Type 25,Anti-Ship,Japan's upgraded Type 12 anti-ship missile in the version an "
                "F-2 carries, in test since 2026. It flies low for up to about 1000 km. Shown with the LRASM's shape.",
        "keys": {
            "General": {"IOCDate": "2028", "FOCDate": "2028", "WeaponCosts": "4370000", "CurrentYearCost": "5650000"},
            "Guidance": {"MidCourseCorrection": "4", "Retargetable": "True", "MaxLaunchRange": "540",
                         "SeekerFOV": "45", "SeekerPassiveRange": "25", "TerminalApproachDist": "25"},
        },
    },
    "mno_ko_cheonryong": {
        "base": "eu_kepd_350",
        "name": "Cheonryong,Cheonryong,Land Attack,South Korea's own air-launched cruise missile for the KF-21, in test. "
                "It reaches more than 500 km. Shown with the Taurus's shape.",
        "keys": {
            "General": {"IOCDate": "2028", "FOCDate": "2028", "WeaponCosts": "940000", "CurrentYearCost": "1750000"},
            "WarheadData": {"Power": "60"},
        },
    },
    "mno_jp_aam5": {
        "base": "eu_iris-t",
        "name": "AAM-5,AAM-5,Short Range AAM,Japan's own short-range heat-seeking missile, in service on the F-15J since "
                "2004. Vanes in its exhaust turn it hard, and it reaches about 35 km. Shown with the IRIS-T's shape.",
        "keys": {
            "General": {"Mass": "95", "AirLaunched": "True", "IOCDate": "2004", "FOCDate": "2004",
                        "WeaponCosts": "400000", "CurrentYearCost": "400000"},
            "Guidance": {"MaxLaunchRange": "18.9", "MaxVelocity": "1720"},
        },
    },
    "mno_agm-84h": {
        "base": "usn_agm-84n",
        "name": "AGM-84H SLAM-ER,SLAM-ER,Land Attack,The land attack missile that grew out of the Harpoon. It flies low "
                "to its target for up to 270 km and homes on its heat. South Korea's F-15Ks and Turkey's F-16s carry "
                "it. Shown with the Harpoon's shape.",
        "keys": {
            "General": {"Mass": "675", "AmmoPoints": "3000", "IOCDate": "2000", "FOCDate": "2000",
                        "WeaponCosts": "1300000", "CurrentYearCost": "2500000"},
            "Guidance": {"GuidanceType": "1", "Retargetable": "True", "MaxLaunchRange": "146",
                         "SeekerActiveRange": "0", "SeekerPassiveRange": "8", "NightVisionLevel": "1.0",
                         "SecondaryPassiveRadarGuidanceType": "None"},
        },
    },
    "mno_hacm": {
        "base": "usn_ahm_blackbeard",
        "name": "HACM,HACM,Hypersonic Strike,The Hypersonic Attack Cruise Missile flies faster than Mach 5 on a scramjet. "
                "The United States and Australia develop it together, and an Australian Super Hornet dropped the first "
                "test round in October 2026. Its figures here are estimates. Shown with the Blackbeard's shape.",
        "keys": {
            "General": {"IOCDate": "2028", "FOCDate": "2028", "WeaponCosts": "6720000", "CurrentYearCost": "8700000"},
            "Guidance": {"Retargetable": "True", "MaxLaunchRange": "1000"},
        },
    },
}

OWN_LOADOUTS = {
    "MNO_PAC_F15JSI_AIR": "Air-to-Air AAM-4 + AAM-5",
    "MNO_PAC_F15JSI_JASSM": "Standoff Strike JASSM-ER",
    "MNO_PAC_F2_TYPE25": "Anti-Ship Type 25",
    "MNO_PAC_KF21_CHEONRYONG": "Standoff Strike Cheonryong",
    "MNO_PAC_KF21_SDB": "Strike GBU-39 (8)",
    "MNO_PAC_KF21_LJDAM": "Strike GBU-54 Laser JDAM (4)",
    "MNO_PAC_KF21_GBU12": "Strike GBU-12 (4)",
}
