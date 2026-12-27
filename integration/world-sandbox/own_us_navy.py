"""The U.S. Navy's own-flag aircraft, for own_aircraft.py.

- usn_fa_47: WHAT-IF. A carrier version of the F-47, the exact same model as the
  F-47 Aurora (owner, 27 Dec 2026: "Can we make an FA47 that is carrier
  capable?", "the exact same model"). It takes over from the F/A-38A Specter, the
  Navy jet put together from base-game parts.

What is public: the Navy chose Boeing, which builds the Air Force's F-47, for
its own fighter, the F/A-XX, in the last days of September 2026. It is a
separate programme, due in the 2030s, with 25 percent more reach than today's
strike fighters. The Navy has shown no aircraft and given no name.

What differs from MNO's F-47, each an estimate:
  empty weight   24.0 t for 22.0 t, 9 percent more for a stronger undercarriage
                 and frame and a hook. The F-35C is 18 percent heavier than the
                 F-35A, partly for a larger wing; this one keeps its wing.
  range          2,650 for 2,800, so that the engines burn what the F-47's do.
                 By the game's own formulas the combat radius is 1,000 nmi with
                 the air-to-air load and 945 with the heaviest strike load
                 (F-47: 1,070 and 1,010).
  load limit     7.5 g for 9, as on the F-35C.
  refuelling     by probe from the Navy's tankers as well as by the boom that
                 the model has the receptacle for.
  weapons        the F-47's without the Air Force's SiAW and GBU-31(V)1: four
                 AGM-88G fit where four SiAW do, and the bomb is the Navy's (V)2.
                 The Navy meant the JASSM-ER for its future strike fighters too.

How it works from a deck. The game takes CarrierCapable and needs neither a hook
nor a launch bar: it plays the animations Hook_Deploy and Wings_Fold where a
model has them, and this one has not. So nothing is seen of a hook, and it stands
on deck at its full 18.6 m span, less than the 19.5 m of an F-14 with its wings
spread. LandingPivot, the point brought down on the wires, is moved from the main
wheels to under the tail, 3.3 m behind them, where a hook would hang (F-4J 5.3 m,
F-14A 5.6 m). OnDeckPositionOffset stays the author's -0.071, near the F-14's
-0.074. The catapult throws at 1.4 times StallSpeed, 161 knots at the author's 115.

The bomb is 4.7 cm taller above its lugs than the (V)1, so it hangs lower and
its middle under the middle of the bay; it clears the AIM-260 beside it by 8 cm.
The probe's tip is a point in the air to the right of the cockpit, clear of the
skin by 0.7 m: the model has no probe to show.

Nothing here has been seen in the game yet.

Sources
  https://www.stripes.com/branches/navy/2026-09-30/navy-sixth-generation-fighter-jet-boeing-23014028.html
  https://theaviationist.com/2026/09/30/boeing-wins-us-navy-f-a-xx-fighter/
  https://en.wikipedia.org/wiki/F/A-XX_program
  https://seapowermagazine.org/navy-plans-to-arm-f-a-18e-f-f-35c-with-air-forces-jassm-er-cruise-missile/
"""

READY = {"ReadyUpTime": "20", "CoolDownTime": "60"}
SIDEWINDERS = {**READY, "Station1": "usn_aim-9x", "Station2": "usn_aim-9x"}
JDAM = "usn_gbu-31v2"


def squadron(name, callsign):
    return {"name": f"F/A-47 {name},F/A-47", "callsign": callsign}


OWN = {
    "usn_fa_47": {
        "base": "usaf_f_47_aurora", "nation": "US", "since": 2028,
        "type": "Fighter", "name": "F/A-47 Aurora,F/A-47",
        "description": "A what-if for 2028: the F-47 for the U.S. Navy's carriers. Boeing, which builds the F-47 for the "
                       "Air Force, was also chosen for the Navy's own F/A-XX in September 2026, but the Navy has not "
                       "shown that aircraft. Here it is the same airframe, made heavier for catapults and arresting "
                       "wires: about 1,000 nautical miles of combat radius, probe refuelling from Navy tankers, and "
                       "the AIM-260A, AIM-9X, LRASM, JASSM-ER, JSM, AGM-88G, StormBreaker and JDAM in its three bays. "
                       "Its weights, range and weapons are estimates.",
        "squadron": "F/A-47 VFA-31 'Tomcatters',F/A-47", "callsign": "Bandwagon",
        "squadrons": [squadron("VFA-41 'Black Aces'", "Fast Eagle"),
                      squadron("VFA-103 'Jolly Rogers'", "Victory"),
                      squadron("VFA-213 'Blacklions'", "Lion"),
                      squadron("VX-23 'Salty Dogs' (trials)", "Salty Dog")],
        # The author's own grey without a squadron's markings.
        "livery": ("assets/textures/av47/", "f47_default.jpg"),
        "keys": {
            "General": {"CarrierCapable": "True", "LandingPivot": "0,-0.034104,-0.12"},
            "Performance": {"EmptyMass": "24000", "SpeedAndRange_Cruise": "0.92,2650", "MaxG": "7.5"},
            "AerialRefueling": {"ReceiverSystems": "ProbeAndDrogue,Boom", "ProbeTip": "0.018,0.01,0.135"},
            "WeaponSystems": {"AvailableLoadouts": "AirToAir,AirToAirIntercept,AntiShip,SEAD,StrikePrecision,Strike,"
                                                   "Empty,MNO_F47_JASSM,MNO_F47_JSM,MNO_FA47_AARGM"},
            "WeaponSystem1": {"Station11": "-0.013988,-0.002857,0", "Station12": "0.013988,-0.002857,0"},
            "WeaponSystem1Strike": {"Station11": JDAM, "Station12": JDAM},
            "WeaponSystem1MNO_FA47_AARGM": {**READY, **{f"Station{n}": "usn_agm-88g" for n in range(19, 23)}},
            "WeaponSystem3MNO_FA47_AARGM": SIDEWINDERS,
            "WeaponSystem4MNO_FA47_AARGM": SIDEWINDERS,
        },
    },
}
OWN_LOADOUTS = {"MNO_FA47_AARGM": "SEAD AARGM-ER×4 (internal)"}
