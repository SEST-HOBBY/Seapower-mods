"""Weapon fits for Australia, Japan and South Korea (27 Dec 2026).

Read by review_data.py, in its format. Each fit says in `why` whether it is in
service, ordered (a contract, due around October 2028) or a what-if.

UNIT_KEYS - other keys of a unit file that a fit needs: stations the author's
hardpoint table does not have, racks, guidance sensors, a loadout section the
author lists and never wrote. The recipes see them.
  keys     {section: {key: value}}
  why, sources   as in FLIGHT_DATA.

Places were worked out from the authors' meshes: a store's top against the
underside of the pylon or wing. None has been seen in the game yet.
"""

AIM260_AU = ("Defense News, 10 Aug 2026: Australia to buy the AIM-260A, for the Super Hornet first, "
             "then the F-35A and the EA-18G",
             "https://www.defensenews.com/global/asia-pacific/2026/08/10/"
             "australia-to-buy-sophisticated-us-air-to-air-missiles/")
AIM260_AU_JANES = ("Janes: Australia announces AIM-260 acquisition",
                   "https://www.janes.com/defence-intelligence-insights/defence-news/defence/"
                   "australia-announces-aim-260-acquisition")
STRIKE_AU = ("Naval News, Sep 2026: Royal Australian Air Force declares initial capability for LRASM and "
             "JASSM-ER; F/A-18F and P-8A carry them, the F-35A is to follow",
             "https://www.navalnews.com/naval-news/2026/09/australian-air-force-declares-ioc-for-lrasm-jassm/")
STRIKE_JP = ("The Aviationist, 16 Jan 2025: Japan's JASSM-ER purchase for the F-15J and F-35A/B",
             "https://theaviationist.com/2025/01/16/japan-additional-agm-158-jassm-er-fms/")
TAURUS_KR = ("The Aviationist, 12 Oct 2024: Republic of Korea Air Force F-15K fires the Taurus KEPD 350K",
             "https://theaviationist.com/2024/10/12/rokaf-shows-rare-taurus-kepd-alcm-live-fire/")
HARPOON_KR = ("MilitaryLeak, 5 Apr 2020: F-15K Slam Eagle, armed with AGM-84 Harpoon and SLAM-ER",
              "https://militaryleak.com/2020/04/05/republic-of-korea-air-force-f-15k-slam-eagle-fighter-aircraft")
SLAMER_KR = ("The Aviationist, 4 Apr 2014: F-15K carrying the AGM-84H SLAM-ER",
             "https://theaviationist.com/2014/04/04/f-15k-slam-er/")
SLAMER = ("AGM-84H/K SLAM-ER (Wikipedia): 674.5 kg, 270 km; South Korea and Turkey among the users",
          "https://en.wikipedia.org/wiki/AGM-84H/K_SLAM-ER")
F15K_ARMS = ("Boeing F-15K Slam Eagle (Military Wiki): GBU-54 Laser JDAM in its list of weapons",
             "https://military-history.fandom.com/wiki/Boeing_F-15K_Slam_Eagle")
HACM = ("Army Recognition, Oct 2026: HACM flight testing starts in Australia, released from a RAAF F/A-18F",
        "https://www.armyrecognition.com/news/aerospace-news/2026/"
        "u-s-air-force-starts-hacm-hypersonic-cruise-missile-testing-in-australia-for-long-range-strike")
HACM_NDS = ("Australia's 2026 National Defence Strategy: HACM to be accelerated and integrated on the F/A-18F",
            "https://en.wikipedia.org/wiki/2026_National_Defence_Strategy")
AAM5 = ("Militarnyi: the AAM-5 has armed the F-15J since 2004, and the F-15JSI is to carry it",
        "https://militarnyi.com/en/news/japanese-f-2-fighter-jets-equipped-with-new-aam-5-air-to-air-missiles/")
KF21 = ("The Aviationist, 23 Sep 2026: first production KF-21 Boramae delivered",
        "https://theaviationist.com/2026/09/23/first-production-kf-21-boramae-delivered-to-rokaf/")

GPS = {"Type": "Radar", "SystemName": "GPS_Receiver", "Mount": "Dummy", "ModuleType": "Sensor"}
LASER_POD = {"Type": "LaserDesignator", "SystemName": "AN/AAQ-28", "Mount": "Dummy", "ModuleType": "Sensor"}
LINK_79 = {"Type": "Radar", "SystemName": "AAM_Datalink_AN/APG-79", "Mount": "Dummy", "ModuleType": "Sensor"}

UNIT_KEYS = {
    "raaf_fa-18f": {
        "keys": {
            "SensorSystems": {"NumberOfSensorSystems": "7"},
            "SensorSystem7": LINK_79,
            # The Block III Super Hornet's Blackbeard stations, 11 mm of model further
            # forward and 1 mm lower than the JASSM's.
            "WeaponSystem1": {"AssociatedSensors": "SensorSystem2,SensorSystem7,SensorSystem5,SensorSystem6",
                              "MNO_HACMPositions": "0,-0.001,0.011"},
        },
        "why": "The hardpoints were tied to the radar alone (120 nmi). They also use the missile datalink of the US "
               "Super Hornets, which the AIM-260 needs for its reach, and the jet's own targeting pod and GPS.",
    },
    "raaf_ea-18g_2026": {
        "keys": {
            "SensorSystems": {"NumberOfSensorSystems": "7"},
            "SensorSystem7": LINK_79,
            "WeaponSystem1": {"AssociatedSensors": "SensorSystem2,SensorSystem7"},
        },
        "why": "The missile datalink of the US Super Hornets, which the AIM-260 needs for its reach.",
    },
    "raaf_f-35a": {
        # Another mod's patch turns the file's GPS receiver (SensorSystem12) into a 160 nmi
        # missile datalink, so the wing gets a receiver of its own.
        "keys": {
            "SensorSystems": {"NumberOfSensorSystems": "13"},
            "SensorSystem13": GPS,
            "WeaponSystem2": {"AssociatedSensors": "SensorSystem2,SensorSystem12,SensorSystem13"},
        },
        "why": "A GPS receiver for the wing stations: the radar reaches 247 nmi, the LRASM 521 and the JASSM-ER 538.",
    },
    "raaf_f-35a_blk4": {
        "keys": {
            "SensorSystems": {"NumberOfSensorSystems": "13"},
            "SensorSystem13": GPS,
            "WeaponSystem4": {"AssociatedSensors": "SensorSystem12,SensorSystem7,SensorSystem13"},
        },
        "why": "A GPS receiver for the wing stations: the datalink they were tied to reaches 160 nmi, the LRASM 521 "
               "and the JASSM-ER 538.",
    },
    "rok_f15k": {
        "keys": {
            "AI": {"Role": "Fighter,Bomber"},
            "SensorSystems": {"NumberOfSensorSystems": "6"},
            "SensorSystem5": GPS,
            "SensorSystem6": LASER_POD,
            "WeaponSystem1": {"AssociatedSensors": "SensorSystem2,SensorSystem5,SensorSystem6",
                              "MNO_TaurusPositions": "0,0.0011,-0.002",
                              "MNO_HarpoonPositions": "0,0.0033,0"},
            # Listed by the author, who wrote no section for it.
            "WeaponSystem1AirToAirLongRange": {
                "ReadyUpTime": "15", "CoolDownTime": "120",
                "Station1": "usn_aim-9x", "Station2": "usn_aim-9x", "Station5": "usn_aim-9x",
                "Station6": "usn_aim-9x", "Station7": "usn_aim-120d3", "Station8": "usn_aim-120d3",
                "Station9": "usn_aim-120d3", "Station10": "usn_aim-120d3", "Station11": "usaf_tank_610_f-15",
                "Station12": "usaf_tank_610_f-15", "Station13": "usaf_tank_610_f-15"},
        },
        "why": "The author lists the loadout AirToAirLongRange without a section for it; it now carries the missiles "
               "of AirToAir and three tanks. The aircraft is a strike fighter, so the AI may also use it as a bomber. "
               "A GPS receiver guides the Taurus beyond the radar's reach, and a targeting pod marks targets for the "
               "laser-guided bombs.",
    },
    "rok_kf21": {
        "keys": {
            # The author's stations 1-6 are the Super Hornet's and stations 11-28 have
            # no place. The model has no pylons, so stores hang close under the wing.
            "WeaponSystem1": {
                "AssociatedSensors": "SensorSystem2,SensorSystem5,SensorSystem6",
                "Station11": "0.066,-0.0055,-0.030", "Station12": "-0.066,-0.0055,-0.030",
                "Station13": "0.050,-0.0055,-0.030", "Station14": "-0.050,-0.0055,-0.030",
                "Station15": "0.034,-0.0055,-0.027", "Station16": "-0.034,-0.0055,-0.027",
                "MNO_IRISTPositions": "0,-0.0025,0", "MNO_MeteorPositions": "0,-0.0037,0",
                "MNO_SDBPositions": "0,-0.0036,0", "MNO_GBU12Positions": "0,-0.0026,0",
                "MNO_CheonryongPositions": "0,-0.0055,0"},
        },
        "why": "Six wing stations at the places the model's wing has room for, and the jet's own targeting pod and "
               "GPS receiver for them.",
    },
}

F35_HIDE = ("pyl_l,pyl_r,wing_pyl_outer,wing_rail_inner,wing_rail_outer,bru-61a_left,bru-61a_right")

LOADOUTS = [
    # ------------------------------------------------------------ Australia
    {"aircraft": "raaf_fa-18f", "key": "MNO_PAC_F18F_JATM", "name": "Air-to-Air JATM",
     "base": "AirToAirLongRange", "year": 2028,
     "set": {(1, 3): "usn_aim-260_w", (1, 4): "usn_aim-260_w", (1, 11): "usn_aim-260", (1, 12): "usn_aim-260"},
     "why": "Ordered. Four AIM-260 and two AIM-120D-3 with three tanks; the Super Hornet is the first Australian "
            "aircraft to get the missile.", "sources": [AIM260_AU, AIM260_AU_JANES]},
    {"aircraft": "raaf_fa-18f", "key": "MNO_PAC_F18F_LRASM", "name": "Anti-Ship LRASM + JATM",
     "base": "Antiship", "year": 2028,
     "set": {(1, 19): "usn_agm-158c-3", (1, 20): "usn_agm-158c-3", (1, 21): "usn_agm-158c-3",
             (1, 22): "usn_agm-158c-3", (1, 11): "usn_aim-260", (1, 12): "usn_aim-260"},
     "why": "LRASM in service (September 2026), AIM-260 ordered. Four LRASM and two AIM-260.",
     "sources": [STRIKE_AU, AIM260_AU]},
    {"aircraft": "raaf_fa-18f", "key": "MNO_PAC_F18F_JASSM", "name": "Standoff Strike JASSM-ER + JATM",
     "base": "StrikeStandoff", "year": 2028,
     "set": {(1, 19): "usn_agm-158b-2", (1, 20): "usn_agm-158b-2", (1, 21): "usn_agm-158b-2",
             (1, 22): "usn_agm-158b-2", (1, 11): "usn_aim-260", (1, 12): "usn_aim-260"},
     "why": "JASSM-ER in service (September 2026), AIM-260 ordered. Four JASSM-ER and two AIM-260.",
     "sources": [STRIKE_AU, AIM260_AU]},
    {"aircraft": "raaf_fa-18f", "key": "MNO_PAC_F18F_HACM", "name": "Hypersonic Strike HACM (2)",
     "base": "StrikeStandoff", "year": 2028,
     "set": {(1, 19): "mno_hacm|MNO_HACM", (1, 20): "mno_hacm|MNO_HACM"}, "drop": [(1, 21), (1, 22)],
     "why": "What-if. Two HACM with the fuselage AMRAAMs. The missile left an Australian Super Hornet for the first "
            "time in October 2026 and Australia plans it for this aircraft; no date of service for the RAAF.",
     "sources": [HACM, HACM_NDS]},
    {"aircraft": "raaf_f-35a_blk4", "key": "MNO_PAC_F35B4_JATM", "name": "Air-to-Air JATM (6, internal)",
     "base": "AirToAirIntercept", "year": 2028,
     "set": {(1, 1): "usn_aim-260|BayAIM260_1", (1, 2): "usn_aim-260|Sidekick260",
             (1, 3): "usn_aim-260|BayAIM260", (1, 4): "usn_aim-260|Sidekick260_1"},
     "why": "Ordered. Six AIM-260 in the bays, on the racks the author made for them.",
     "sources": [AIM260_AU, AIM260_AU_JANES]},
    {"aircraft": "raaf_f-35a_blk4", "key": "MNO_PAC_F35B4_JSM", "name": "Anti-Ship JSM + JATM (internal)",
     "base": "AntiShip", "year": 2028,
     "set": {(1, 1): "usn_aim-260|BayAIM260_1", (1, 3): "usn_aim-260|BayAIM260"},
     "why": "Ordered. Two JSM and two AIM-260, all inside.", "sources": [AIM260_AU]},
    {"aircraft": "raaf_ea-18g_2026", "key": "MNO_PAC_EA18G_JATM", "name": "SEAD + JATM",
     "base": "SEAD", "year": 2028,
     "set": {(1, 11): "usn_aim-260|AIM120", (1, 12): "usn_aim-260|AIM120"},
     "why": "Ordered. The Growler's radar hunting fit with AIM-260 for its own defence; the EA-18G is the third "
            "Australian aircraft due to get the missile.", "sources": [AIM260_AU]},
    {"aircraft": "raaf_f-35a", "key": "MNO_PAC_F35A_JASSM", "name": "Standoff Strike JASSM-ER",
     "base": "StrikeLongRange", "year": 2028,
     "set": {(2, 3): "usn_agm-158b-2", (2, 4): "usn_agm-158b-2"}, "drop": [(2, 5), (2, 6)],
     "keys": {(1, "SubmodelsToHide"): F35_HIDE},
     "why": "What-if for Australia, ordered for Japan. Two JASSM-ER under the wings, two JSM and two AIM-120C-7 inside. "
            "Australia has the missile on the Super Hornet and plans it for the F-35A without a date; Japan bought "
            "it for its F-35s.", "sources": [STRIKE_AU, STRIKE_JP]},
    {"aircraft": "raaf_f-35a", "key": "MNO_PAC_F35A_LRASM", "name": "Anti-Ship LRASM + JSM",
     "base": "AntiShipHeavy", "year": 2028,
     "set": {(2, 3): "usn_agm-158c-3", (2, 4): "usn_agm-158c-3"}, "drop": [(2, 5), (2, 6)],
     "keys": {(1, "SubmodelsToHide"): F35_HIDE},
     "why": "What-if. Two LRASM under the wings, two JSM and two AIM-120C-7 inside. Australia has the missile and "
            "plans it for the F-35A, without a date.", "sources": [STRIKE_AU]},
    {"aircraft": "raaf_p8", "key": "MNO_PAC_P8_PATROL", "name": "Armed Patrol LRASM + Mk 54",
     "base": "ASW", "year": 2026,
     "set": {(2, s): "usn_agm-158c-3|LRASM" for s in (1, 2, 3, 4)},
     "keys": {(1, "SubModelsToHide"): None},
     "why": "In service (September 2026). Four LRASM with the five Mk 54 torpedoes and the sonobuoys of a "
            "submarine hunt.", "sources": [STRIKE_AU]},
    # ---------------------------------------------------------------- Japan
    {"aircraft": "jasdf_f-15j_peaceeagle", "key": "MNO_PAC_F15J_AAM5", "name": "Air-to-Air AAM-4 + AAM-5",
     "base": "AirToAirLongRange", "year": 2004,
     "set": {**{(1, s): "mno_jp_aam5" for s in (1, 2, 5, 6)}, **{(1, s): "jp_aam-4" for s in (7, 8, 9, 10)}},
     "why": "In service. Japan's own missiles in place of the Sparrow and Sidewinder, with three tanks.",
     "sources": [AAM5]},
    # ---------------------------------------------------------- South Korea
    {"aircraft": "rok_f15k", "key": "MNO_PAC_F15K_SLAMER", "name": "Standoff Strike SLAM-ER",
     "base": "AirToAirLongRange",
     "set": {(1, 12): "mno_agm-84h|MNO_Harpoon", (1, 13): "mno_agm-84h|MNO_Harpoon"},
     "why": "In service. Two SLAM-ER with four AIM-120D-3, four AIM-9X and a centreline tank.",
     "sources": [SLAMER_KR, SLAMER]},
    {"aircraft": "rok_f15k", "key": "MNO_PAC_F15K_LJDAM", "name": "Strike GBU-54 Laser JDAM (4)",
     "base": "Default",
     "set": {**{(1, s): "usaf_gbu-54" for s in (7, 8, 9, 10)}, (1, 1): "usn_aim-120d3", (1, 2): "usn_aim-120d3"},
     "why": "In service. Four GBU-54 on the fuselage stations, where the author hangs the GBU-12, with two "
            "AIM-120D-3, two AIM-9X and two tanks.", "sources": [F15K_ARMS]},
    {"aircraft": "rok_f15k", "key": "MNO_PAC_F15K_TAURUS", "name": "Standoff Strike Taurus KEPD 350K",
     "base": "AirToAirLongRange", "year": 2016,
     "set": {(1, 12): "eu_kepd_350|MNO_Taurus", (1, 13): "eu_kepd_350|MNO_Taurus"},
     "why": "In service. Two Taurus with four AIM-120D-3, four AIM-9X and a centreline tank.",
     "sources": [TAURUS_KR]},
    {"aircraft": "rok_f15k", "key": "MNO_PAC_F15K_HARPOON", "name": "Anti-Ship Harpoon",
     "base": "AirToAirLongRange",
     "set": {(1, 12): "usn_agm-84d|MNO_Harpoon", (1, 13): "usn_agm-84d|MNO_Harpoon"},
     "why": "In service. Two Harpoon with four AIM-120D-3, four AIM-9X and a centreline tank.",
     "sources": [HARPOON_KR]},
    {"aircraft": "rok_kf21", "key": "MNO_PAC_KF21_AIR", "name": "Air-to-Air Meteor + IRIS-T",
     "base": "Default",
     "set": {(1, 11): "eu_iris-t|MNO_IRIST", (1, 12): "eu_iris-t|MNO_IRIST"},
     "why": "In service (September 2026). Four Meteor under the fuselage and two IRIS-T under the wings.",
     "sources": [KF21]},
]
