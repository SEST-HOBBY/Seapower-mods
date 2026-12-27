"""The F-47 Aurora brought up to 2028, and two jets of Red Storm Arsenal taken out of
sight: the other F-47, and the F/A-38A Specter (owner, 27 Dec 2026: "wanting to upgrade
this F47 and then kind of kill every single other one", then of the Specter: "remove").

Read by review_data.py, in its formats. The unit is usaf_f_47_aurora of
六代机补全计划 (Workshop 3862178424), whose author gave it the stores of the
1980s base game, two at a time, and no length.

What is public, and used as published:
  combat radius   more than 1,000 nmi, top speed above Mach 2, and stealth one
                  step beyond the F-22's (U.S. Air Force chart, 13 May 2025);
  first flight    2028 (Air Force, February 2026).
What is not, and is an estimate here: size (the model's own), weights, engine
thrust (the class reported for the NGAP engines), radar cross-section, the
bays and every weapon in them.

The stations were worked out from the author's own model and the missiles'
meshes, in metres (y up, z forward): the main bay is 5.8 m long and 2.4 m wide,
with six missile rails whose undersides are at y +0.12 and doors at y -0.70;
each side bay is 4.6 m long and has two rails. Nothing here has been seen in
the game yet.

DESCRIPTIONS - encyclopedia texts: {unit id: (text, number of squadrons)}.
FILES - further patches: {path in the pack: (file it extends, why, sections)}.
"""

USAF_CHART = ("Air & Space Forces Magazine, 13 May 2025: Air Force chart gives the F-47 a combat radius of "
              "more than 1,000 nmi, a top speed above Mach 2 and more stealth than the F-22",
              "https://www.airandspaceforces.com/air-force-reveals-range-and-inventory-goals-for-f-47-ccas/")
FIRST_FLIGHT = ("Air & Space Forces Magazine: F-47 on track for its first flight in 2028",
                "https://www.airandspaceforces.com/f-47-program-on-track-2028-flight")
NGAP = ("Eurasian Times: the XA102 and XA103 adaptive engines for the Air Force's next fighter, reported in the "
        "35,000 to 40,000 lbf class", "https://www.eurasiantimes.com/?p=254229")
WIKI = ("Boeing F-47 (Wikipedia)", "https://en.wikipedia.org/wiki/Boeing_F-47")
JATM = ("AIM-260 JATM (Wikipedia): the Air Force's successor to the AIM-120, made to fit the same bays",
        "https://en.wikipedia.org/wiki/AIM-260_JATM")
SIAW = ("AGM-88G AARGM-ER and the Stand-in Attack Weapon derived from it (Wikipedia)",
        "https://en.wikipedia.org/wiki/AGM-88_HARM")
JASSM = ("AGM-158 JASSM and LRASM (Wikipedia)", "https://en.wikipedia.org/wiki/AGM-158_JASSM")
JSM = ("Naval Strike Missile (Wikipedia): the Air Force buys the Joint Strike Missile for internal carriage",
       "https://en.wikipedia.org/wiki/Naval_Strike_Missile")

UNIT = "usaf_f_47_aurora"
METRES = 67.2   # one unit of the game's space


def at(x, y, z):
    return ",".join(f"{v / METRES:.6f}" for v in (x, y, z))


def pair(first, x, y, z):
    """Stations first and first + 1: the same place left and right."""
    return {f"Station{first}": at(-x, y, z), f"Station{first + 1}": at(x, y, z)}


JATM_ROUND, AMRAAM, SIDEWINDER = "usn_aim-260", "usn_aim-120d3", "usn_aim-9x"
BAY = {
    # The author's own stations. 1 to 8 were turned 45 degrees for the old fins.
    **{f"Station{i}Rotation": "0,0,0" for i in range(1, 9)},
    **pair(1, 0.789, 0.02, -0.81),     # outer rails: AIM-260 or AIM-120
    **pair(3, 0.542, 0.025, -0.425),   # middle rails: AIM-260
    **pair(5, 0.86, -0.077, 0.28),     # LRASM, JASSM-ER
    **pair(7, 0.95, -0.103, -0.126),   # AGM-88G
    **pair(9, 0.95, -0.119, 0.0),      # rack of four StormBreakers
    **pair(11, 0.95, -0.145, 0.32),    # 2,000 lb JDAM
    # Added.
    **pair(13, 0.295, 0.025, -0.795),  # inner rails: AIM-260
    **pair(15, 0.30, -0.131, -0.334), **pair(17, 0.87, -0.131, -0.334),   # four JSM
    **pair(19, 0.30, -0.103, -0.126), **pair(21, 0.85, -0.103, -0.126),   # four SiAW
    "NumberOfStations": "22",
}
FOUR_JATM = {f"Station{i}": JATM_ROUND for i in (3, 4, 13, 14)}
SIDE = {"Station1": SIDEWINDER, "Station2": SIDEWINDER}
AUTHOR_LOADOUTS = ("Default", "AirToAir", "AirToAirIntercept", "AntiShip", "SEAD", "StrikePrecision", "Strike")
# Main bay of the author's six loadouts. Each of the two stations in one
# gets a new store, so none of the old ones is left on an aircraft.
MAIN = {
    "Default": {"Station1": AMRAAM, "Station2": AMRAAM, **FOUR_JATM},
    "AirToAir": {"Station1": AMRAAM, "Station2": AMRAAM, **FOUR_JATM},
    "AirToAirIntercept": {"Station1": JATM_ROUND, "Station2": JATM_ROUND, **FOUR_JATM},
    "AntiShip": {"Station5": "usn_agm-158c-3", "Station6": "usn_agm-158c-3",
                 "Station13": JATM_ROUND, "Station14": JATM_ROUND},
    "SEAD": {"Station7": "usn_agm-88g", "Station8": "usn_agm-88g", **FOUR_JATM},
    "StrikePrecision": {"Station9": "usn_gbu-53_quad", "Station10": "usn_gbu-53_quad", **FOUR_JATM},
    "Strike": {"Station11": "usn_gbu-31v1", "Station12": "usn_gbu-31v1", **FOUR_JATM},
}
SENSORS = "SensorSystem3,SensorSystem10,SensorSystem11,SensorSystem4"

UNIT_KEYS = {
    UNIT: {
        "keys": {
            "General": {"Length": "21.7"},
            "SensorData": {"RCS": "0.0002"},
            "SensorSystems": {"NumberOfSensorSystems": "11"},
            "SensorSystem10": {"Type": "Radar", "SystemName": "AAM_Datalink_AN/APG-85", "Mount": "Dummy",
                               "ModuleType": "Sensor"},
            "SensorSystem11": {"Type": "Radar", "SystemName": "GPS_Receiver", "Mount": "Dummy",
                               "ModuleType": "Sensor"},
            "WeaponSystem1": {"AssociatedSensors": SENSORS, **BAY},
            "WeaponSystem3": {"AssociatedSensors": "SensorSystem3,SensorSystem10", "NumberOfStations": "2",
                              "Station1": at(-2.41, -0.37, -0.97), "Station2": at(-2.811, -0.26, -1.43)},
            "WeaponSystem4": {"AssociatedSensors": "SensorSystem3,SensorSystem10", "NumberOfStations": "2",
                              "Station1": at(2.41, -0.37, -0.97), "Station2": at(2.811, -0.26, -1.43)},
            **{f"WeaponSystem1{name}": stores for name, stores in MAIN.items()},
            **{f"WeaponSystem{side}{name}": SIDE for side in (3, 4) for name in AUTHOR_LOADOUTS},
        },
        "why": "The author's six loadouts keep their names and carry weapons of 2028 instead of the AIM-54A, "
               "AIM-7M, AIM-9M, AGM-84D, AGM-88A, GBU-10 and Mk 82, all inside the bays: four AIM-260A and two "
               "AIM-120D-3, or six AIM-260A; two LRASM with two AIM-260A; two AGM-88G, eight StormBreakers or two "
               "GBU-31 with four AIM-260A; and four AIM-9X in the side bays each time. The model has the rails for "
               "it, six in the main bay and two in each side bay. The missile datalink lets it guide its missiles "
               "with its own radar silent, and the GPS receiver lets it use weapons that outrange the radar. "
               "Length 21.7 m is measured from the model (the encyclopedia showed 0 m). Radar cross-section 0.0002 "
               "square metres, a quarter of the F-22's here, is an estimate for the Air Force's 'more stealth than the "
               "F-22'; the author's 2 square metres is an ordinary fighter's.",
    },
    "usaf_f_47": {
        "keys": {"General": {"HideIn": "Encyclopedia,MissionEditor"}},
        "why": "Red Storm Arsenal's F-47A Talon, put together from base-game parts, makes way for the F-47 Aurora "
               "(owner, 27 Dec 2026). It is left out of the encyclopedia and the mission editor, and MNO's campaigns no "
               "longer sell it. The unit itself stays as its author made it, so a career or mission that already has "
               "one still loads and flies it. It is not hidden from the list the game recognises contacts by, or "
               "nobody could identify one of those.",
    },
    "usn_fa_xx": {
        "keys": {"General": {"HideIn": "Encyclopedia,MissionEditor"}},
        "why": "Red Storm Arsenal's F/A-38A Specter, the Navy's future fighter put together from base-game parts, is "
               "removed at the owner's word (27 Dec 2026), the same way as the F-47A Talon: out of the encyclopedia, "
               "the mission editor and the world campaign's purchase list, while the unit itself still loads for a "
               "career or mission that has one.",
    },
}

FLIGHT_DATA = {
    UNIT: {
        "set": {
            "EmptyMass": "22000",
            "PerEngineMaxThrust": "122000",
            "PerEngineMaxAfterburnerThrust": "165000",
            "BypassRatio": "0.4",
            "EngineThrottleRatio": "1.1",
            "MaxSpeedAtSeaLevel": "800",
            "CruiseAltitude": "45000",
            "SpeedAndRange_Cruise": "0.92,2800",
        },
        "why": "Official: a combat radius of more than 1,000 nmi and more than Mach 2. By the game's own formulas the "
               "radius is now 1,070 nmi with the air-to-air load and 1,010 with the heaviest strike load, and the top "
               "speed Mach 2.25 as before. Estimates: 165 kN an engine with reheat, the middle of the 156 to 178 kN "
               "reported for the new engines, 122 kN without; 22 t empty for an aircraft longer and wider than the "
               "19.7 t F-22; about Mach 1.3 without reheat at 45,000 ft, where it now cruises (it was 31,500 ft); "
               "800 kn at sea level in place of 860, as no aircraft of the base game is faster there.",
        "sources": [USAF_CHART, FIRST_FLIGHT, NGAP, WIKI],
    },
}

LOADOUTS = [
    {"aircraft": UNIT, "key": "MNO_F47_JASSM", "name": "Standoff Strike JASSM-ER + JATM (internal)",
     "base": "AntiShip", "year": 2028, "swap": {"usn_agm-158c-3": "usn_agm-158b-2"},
     "why": "What-if. Two JASSM-ER, the LRASM's land-attack sister, with two AIM-260A and four AIM-9X.",
     "sources": [JASSM, JATM]},
    {"aircraft": UNIT, "key": "MNO_F47_JSM", "name": "Anti-Ship JSM×4 (internal)",
     "base": "AntiShip", "year": 2028, "drop": [(1, 5), (1, 6), (1, 13), (1, 14)],
     "set": {(1, s): "usn_jsm" for s in range(15, 19)},
     "why": "What-if. Four Joint Strike Missiles, which the Air Force already buys for the F-35A's bays, and four "
            "AIM-9X.", "sources": [JSM]},
    {"aircraft": UNIT, "key": "MNO_F47_SIAW", "name": "Stand-in Attack SiAW×4 (internal)",
     "base": "SEAD", "year": 2028, "drop": [(1, s) for s in (3, 4, 7, 8, 13, 14)],
     "set": {(1, s): "usn_siaw" for s in range(19, 23)},
     "why": "What-if. Four Stand-in Attack Weapons, the Air Force's own round against air defences, and four AIM-9X.",
     "sources": [SIAW]},
]

# The air groups that carried them. Red Storm Arsenal's sixth-generation air base
# flies the Aurora in [Default] and [Variant2] and the F/A-47, MNO's Aurora for
# carriers (world-sandbox/own_us_navy.py), in its Navy [Variant1]; its late
# United States-class carrier flies the F/A-47 as well. A count of 0
# empties the author's squadron, and CustomAirGroup comes first because the game
# counts only the aircraft written after it.
CARRIER_AURORA = "usn_fa_47"
BASE_WING = {"CustomAirGroup": "True", UNIT: "Squadron1,14", "usaf_f_47": "Squadron1,0"}
NAVY_WING = {"CustomAirGroup": "True", CARRIER_AURORA: "Squadron1,14", "usn_fa_xx": "Squadron1,0"}
FILES = {
    "land_units_overwrite/usa_airbase_6thGEN_variants_SEST_review.ini": (
        "land_units/usa_airbase_6thGEN_variants.ini",
        "Red Storm Arsenal's sixth-generation air base flies the F-47 Aurora in place of the F-47A Talon, and in its "
        "Navy variant the F/A-47, the Aurora for carriers, in place of the F/A-38A Specter.",
        {"Default": BASE_WING, "Variant1": NAVY_WING, "Variant2": BASE_WING}),
    "vessels_overwrite/usn_cvn_united_states_late_variants_SEST_review.ini": (
        "vessels/usn_cvn_united_states_late_variants.ini",
        "Red Storm Arsenal's late United States-class carrier flies the F/A-47, the Aurora for carriers, in place of "
        "the F/A-38A Specter.",
        {"Default": NAVY_WING, "Variant1": NAVY_WING}),
}

DESCRIPTIONS = {
    UNIT: ("Boeing's F-47 is the U.S. Air Force's sixth-generation fighter, chosen in March 2025 to follow the F-22 "
           "and due to fly in 2028. The Air Force has published a combat radius of more than 1,000 nautical miles, a "
           "speed above Mach 2 and more stealth than the F-22. The rest is not public: this is an artist's idea of "
           "the aircraft, and its size, weights and radar cross-section, and the AIM-260A, AIM-9X, LRASM, JASSM-ER, "
           "AGM-88G, SiAW, StormBreaker and JDAM in its three bays, are estimates for 2028.", 7),
}
