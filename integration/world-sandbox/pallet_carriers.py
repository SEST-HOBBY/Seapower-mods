"""Missile carriers: transports that drop pallets of cruise missiles from the ramp.

Data only. own_aircraft.py merges these tables into its own and writes the
files, so everything it says about aliases and patches holds here too. The first
carrier, Germany's A400M, stays there; the other A400Ms take their places in the
hold from it, so moving a box in that one entry moves it in all of them.

Every box is one of the FAMM and MACE Loadouts mod's (3849836588), with another
missile inside where the nation buys another. In the box the missiles still look
like JASSM-ERs. The box needs the Euromod Anchorchain Expansion Pack.

WHAT IS REAL. The American carrier is an order: Dragon Cart became a programme
of record in April 2026, to be fielded in 2027 (AFLCMC). Everything else here is
a PLAUSIBLE WHAT-IF. No other nation has ordered one:

  Spain      Airbus showed the A400M carrier in April 2026 (up to 12 Taurus-
             class missiles). Spain flies the A400M and owns the Taurus.
  France     The same concept; Army Recognition wrote in 2025 that France might
             arm its A400Ms. SCALP-EG is the French Air Force's cruise missile.
  UK         A Ministry of Defence and MBDA study of about 2003 looked at
             Storm Shadow from an A400M (FlightGlobal).
  Australia  The C-17A dropped such pallets in the American tests of 2021, and
             the RAAF has had the JASSM-ER and LRASM operational since September
             2026 (Janes). No Australian plan was found.
  China      Chinese articles since 2017 have proposed cruise missiles on
             pallets from the Y-20. No test is confirmed; a video of 2025 that
             claimed to show one was false.
  Russia     A Russian commentator proposed three pallets of four Kh-101 for
             the Il-76 in October 2026. The weakest source here: no official plan.

THE PLACES IN THE HOLD ARE CALCULATED (the export has no meshes). A box centre
stands 0.0422 units ahead of the ramp hinge, as on the FAMM mod's MC-130J, and
0.0105 above the floor, half the six-round box; the next box is 0.0785 ahead.
"""

BOX = "usaf_rd_box158b6"
SHIP_BOX = "usaf_rd_box158c6"
# How far ahead of the ramp hinge, above the floor, and ahead of the box behind.
AHEAD, ABOVE, APART = 0.0422, 0.0105, 0.0785


def places(hinge, count, first=0):
    """Box centres in a hold: `hinge` is the ramp hinge (height, fore and aft)."""
    y, z = hinge
    return "|".join(f"0,{y + ABOVE:.4f},{z + AHEAD + APART * n:.4f}" for n in range(first, first + count))


def bay(sensors, **keys):
    """The keys that turn a cargo hold into the FAMM mod's pallet bay."""
    return {"AssociatedSensors": sensors, "ExternalGuidingSystems": "RapidDragon_BMS",
            "SystemName": "MC130_RD_Bay", "HideWeaponsInsideSystem": "True", "FiringArcs": "-180,180", **keys}


def radar(name):
    return {"Type": "Radar", "SystemName": name, "Mount": "Dummy", "ModuleType": "Sensor"}


def box(missile, name, title, mass, points, cost, reach, land="Installation", count=6, base=BOX, guidance=None):
    """A box of `count` missiles. Mass, points and cost are the missiles' own
    figures plus the author's box: 612 kg, 500 points and USD 50,000."""
    general = {"Mass": f"{count * mass + 612}", "AmmoPoints": f"{count * points + 500}",
               "WeaponCosts": f"{count * cost + 50000}", "CurrentYearCost": f"{count * cost + 50000}",
               "IOCDate": "2028", "FOCDate": "2028"}
    if land:
        general["LandAttackCapability"] = land
    models = {"Submunition1Ammunition": missile, "Submunition2Ammunition": missile}
    if count == 4:    # two rows of two, in the outer places of the author's rows of three
        models.update({f"Submunition{row}{key}": value for row in (1, 2)
                       for key, value in (("Count", "2"), ("Spacing", "1.60,0,0"))})
    number, half = {4: ("four", "two"), 6: ("six", "three")}[count]
    return {
        "base": base, "round": missile,
        "name": f"{name} Box,{name},{'Land Attack' if land else 'ASM'},Palletised launch box with {number} {title} "
                f"{'cruise' if land else 'anti-ship'} missiles in two tiers of {half}. "
                "It leaves the cargo ramp, sinks under a large parachute and releases its missiles one after another. "
                "Needs the Euromod Anchorchain Expansion Pack.",
        "keys": {"General": general,
                 "Guidance": {"MinLaunchRange": reach[0], "MaxLaunchRange": reach[1], **(guidance or {})},
                 "Models": models},
    }


# The box starts down once its target is nearer than this; the author's 600 nm
# covers his missiles, not these two.
FAR = {"SeaSkimmingStartDistToTarget": "3000"}

ROUNDS = {
    "mno_rd_box_scalp6": box("fr_scalp-eg", "SCALP-EG", "SCALP-EG", 1230, 4250, 1750000, ("25", "270")),
    "mno_rd_box_stormshadow6": box("eu_scalp-eg", "Storm Shadow", "Storm Shadow", 1230, 4250, 1750000, ("25", "270")),
    "mno_rd_box_cj20_6": box("plaaf_cj-20", "CJ-20", "CJ-20", 2500, 3750, 3650000, ("30.0", "1600"), guidance=FAR),
    "mno_rd_box_akf98_6": box("plaaf_yj-98", "AKF-98A", "AKF-98A", 1000, 2550, 2000000, ("10", "320"), land=None,
                              base=SHIP_BOX),
    "mno_rd_box_kh101_4": box("KH-101", "Kh-101", "Kh-101", 1550, 4650, 2250000, ("35.0", "2159.0"), count=4,
                              guidance=FAR),
}

# Loadout names are one list for the whole game, so the keys are ours alone.
LOADOUTS = {
    "StrikeScalpPallet": "SCALP-EG Pallet (6)",
    "StrikeScalpPalletHeavy": "SCALP-EG Pallet Heavy (12)",
    "StrikeStormShadowPallet": "Storm Shadow Pallet (6)",
    "StrikeStormShadowPalletHeavy": "Storm Shadow Pallet Heavy (12)",
    "StrikeCJ20Pallet": "CJ-20 Pallet (6)",
    "StrikeCJ20PalletHeavy": "CJ-20 Pallet Heavy (12)",
    "AntiShipAKF98Pallet": "AKF-98A Pallet (6)",
    "AntiShipAKF98PalletHeavy": "AKF-98A Pallet Heavy (12)",
    "StrikeKh101Pallet": "Kh-101 Pallet (4)",
    "StrikeKh101PalletMedium": "Kh-101 Pallet Medium (8)",
    "StrikeKh101PalletHeavy": "Kh-101 Pallet Heavy (12)",
    "StrikePalletMixed158": "JASSM-ER + LRASM Pallets (6+6)",
    "StrikePalletMixed158x4": "JASSM-ER + LRASM Pallets (18+18)",
}

A400M_NUMBERS = {"ResourcesSerialnumberFolder": "assets/numbers/", "ResourcesEmblemFolder": "assets/emblem/"}


def a400m(german, nation, base, name, text, pallet, round_id, squadrons, **more):
    """Another nation's A400M carrier: the German one with that nation's missile."""
    keys = {section: dict(values) for section, values in german["keys"].items()
            if not section.startswith("WeaponSystem1Strike")}
    keys["WeaponSystems"] = {"AvailableLoadouts": f"{pallet}Heavy,{pallet},Empty"}
    keys["WeaponSystem1"] = {key: value for key, value in keys["WeaponSystem1"].items() if not key.startswith("RDBOX")}
    keys[f"WeaponSystem1{pallet}Heavy"] = {"Station1": f"{round_id}|RD158H"}
    keys[f"WeaponSystem1{pallet}"] = {"Station1": f"{round_id}|RD158"}
    first, *others = squadrons
    return {
        "base": base, "nation": nation, "since": 2028, "type": "Attack", "name": name, "description": text,
        "squadron": first["name"], "callsign": first["callsign"],
        "markings": {"General": {"SerialnumberReferences": "Numbers", "EmblemReference": "Emblem"},
                     "Squadron1": first["markings"]},
        "squadrons": others, "keys": keys, **more}


def a400m_squadron(name, callsign, numbers, emblem):
    return {"name": f"A400M {name},A400M", "callsign": callsign,
            "markings": {**A400M_NUMBERS, "EmblemTexture": emblem,
                         "SerialnumberTextures": ",".join(f"{n}.png" for n in numbers.split())}}


Y20_HINGE = (0.03945, -0.0553)        # CargoRamp; also the floor its author stands his cargo on
IL76_HINGE = (-0.028231, -0.132784)   # Bay_Down
# What the Y-20B's author shows in the hold and under the wings.
Y20_HIDE = {"SubModelsToHide": ",".join(f"CargoTank{n}{part}" for n in (1, 2)
                                        for part in ("", "_Turret", "_Gun", "_Barrel"))
                               + ",RefuelingPods,Drogue_Port,Drogue_Starboard"}
Y20_MARKINGS = {"ResourcesSerialnumberFolder": "aircraft/plaaf_y-20b/serial/", "SerialNumberPrefix": "Y20-",
                "ResourcesEmblemFolder": "aircraft/materials/emblem/",
                "ResourcesLiveryFolder": "assets/models/aircraft/y20/"}


def carriers(german):
    """The entries for own_aircraft.OWN. `german` is ger_a400m_rd, whose hold the A400Ms share."""
    what_if = "A what-if for 2028: "
    height = " Release from 5,000 ft or higher."
    return {
        "spa_a400m_rd": a400m(
            german, "Spain", "spa_a400m_airdroop-para", "A400M Missile Carrier (Spain),A400M",
            what_if + "an A400M that drops pallets of Taurus KEPD 350 cruise missiles from its cargo ramp. Airbus "
            "showed the idea in April 2026. Spain flies the A400M and owns the Taurus, but has ordered no such "
            "carrier." + height,
            "StrikeTaurusPallet", "mno_rd_box_taurus6",
            [a400m_squadron("Ala 31", "Dumbo", "31-21 31-24 31-25 31-26", "A400M_Spa.png")]),
        "fr_a400m_rd": a400m(
            german, "France", "fr_a400m_airdroop-para", "A400M Missile Carrier (France),A400M",
            what_if + "an A400M that drops pallets of SCALP-EG cruise missiles from its cargo ramp. An armed A400M has "
            "been discussed in France, but none has been ordered." + height,
            "StrikeScalpPallet", "mno_rd_box_scalp6",
            [a400m_squadron("ET 1/61 Touraine", "Touraine", "0007 0008 0010 0011 0012 0014", "A400M_Tourraine.png"),
             a400m_squadron("ET 4/61 Bearn", "Bearn", "0065 0073 0089 0095 0102 0110", "a400M_Bearn.png")]),
        "uk_a400m_rd": a400m(
            german, "UK", "uk_a400m_airdroop-para", "Atlas Missile Carrier (UK),Atlas",
            what_if + "an Atlas that drops pallets of Storm Shadow cruise missiles from its cargo ramp. The Ministry "
            "of Defence and MBDA studied the A400M as a missile carrier in the early 2000s and did not go on with it."
            + height,
            "StrikeStormShadowPallet", "mno_rd_box_stormshadow6",
            [a400m_squadron("70 Sqn RAF", "Atlas", "400 401 402", "A400M_Uk.png"),
             a400m_squadron("206 Sqn RAF (Test and Evaluation)", "Octopus", "403 404 405", "A400M_Uk.png")]),
        "raaf_c-17a_rd": {
            "base": "usaf_c-17a_rd", "nation": "Australia", "since": 2028, "type": "Attack",
            "name": "C-17A Missile Carrier (Australia),C-17A",
            "description": what_if + "a C-17A that drops pallets of JASSM-ER and LRASM from its cargo ramp. The US Air "
                           "Force tested this on the C-17A in 2021 and Australia has both missiles in service, but no "
                           "Australian plan for it is known. It wears the model's US Air Force paint." + height,
            "squadron": "C-17A 36 Sqn RAAF,C-17A", "callsign": "Stallion",
            "squadrons": [{"name": "C-17A ARDU (trials),C-17A", "callsign": "Trial"}],
            "keys": {
                "WeaponSystems": {"AvailableLoadouts": "StrikeRapidDragon158B2,StrikeRapidDragon158B4,"
                                                       "StrikeRapidDragon158C2,StrikeRapidDragon158C4,"
                                                       "StrikePalletMixed158x4,Empty"},
                **C17_MIXED},
        },
        "plaaf_y-20b_rd": {
            "base": "plaaf_y-20b", "nation": "China", "since": 2028, "type": "Attack",
            "name": "Y-20B Missile Carrier,Y-20B",
            "description": what_if + "a Y-20B that drops pallets of cruise missiles from its cargo ramp: CJ-20 against "
                           "land targets, AKF-98A against ships. Chinese articles have proposed it since 2017; no test "
                           "is confirmed." + height,
            "squadron": "Y-20B 12th Air Regiment,Y-20B", "callsign": "Kunpeng",
            "markings": {"General": {"SerialnumberReferences": "Y20_Serial", "EmblemReference": "Insignia"},
                         "Squadron1": {**Y20_MARKINGS, "LiveryTexture": "plaaf_y-20_mat_MainTex.png"}},
            "squadrons": [{"name": "Y-20B 37th Air Regiment,Y-20B", "callsign": "Roc",
                           "markings": {**Y20_MARKINGS, "LiveryTexture": "plaaf_y-20_sq2_MainTex.png"}}],
            "keys": {
                "AI": {"Role": "Attack"},
                "SensorSystems": {"NumberOfSensorSystems": "4"},
                "SensorSystem3": radar("Weather_Radar"), "SensorSystem4": radar("RapidDragon_BMS"),
                "WeaponSystems": {"AvailableLoadouts": "StrikeCJ20PalletHeavy,StrikeCJ20Pallet,"
                                                       "AntiShipAKF98PalletHeavy,AntiShipAKF98Pallet,Empty"},
                "WeaponSystem1": bay("SensorSystem4,SensorSystem3", Station1="0,0,0",
                                     RD158Positions=places(Y20_HINGE, 1), RD158HPositions=places(Y20_HINGE, 2)),
                "WeaponSystem1StrikeCJ20PalletHeavy": {"Station1": "mno_rd_box_cj20_6|RD158H", **Y20_HIDE},
                "WeaponSystem1StrikeCJ20Pallet": {"Station1": "mno_rd_box_cj20_6|RD158", **Y20_HIDE},
                "WeaponSystem1AntiShipAKF98PalletHeavy": {"Station1": "mno_rd_box_akf98_6|RD158H", **Y20_HIDE},
                "WeaponSystem1AntiShipAKF98Pallet": {"Station1": "mno_rd_box_akf98_6|RD158", **Y20_HIDE},
                "WeaponSystem1Empty": dict(Y20_HIDE),
            },
        },
        "rf_il-76md_rd": {
            "base": "wp_il-76md", "nation": "Russia", "since": 2028, "type": "Attack",
            "name": "Il-76MD Missile Carrier,Il-76MD",
            "description": what_if + "an Il-76MD that drops pallets of Kh-101 cruise missiles from its cargo ramp, to "
                           "stretch a shrinking bomber force. The idea is a Russian commentator's of October 2026; no "
                           "official plan is known." + height,
            "squadron": "Il-76MD 708th VTAP,Il-76MD", "callsign": "Taganrog",
            "markings": {"General": {"SerialnumberReferences": "Number", "EmblemReference": "Emblem"}},
            "squadrons": [{"name": "Il-76MD 224th Air Detachment,Il-76MD", "callsign": "Tver"}],
            "keys": {
                "AI": {"Role": "Attack"},
                "SensorSystems": {"NumberOfSensorSystems": "3"},
                "SensorSystem2": radar("Weather_Radar"), "SensorSystem3": radar("RapidDragon_BMS"),
                "WeaponSystems": {"AvailableLoadouts": "StrikeKh101PalletHeavy,StrikeKh101PalletMedium,"
                                                       "StrikeKh101Pallet,Empty"},
                "WeaponSystem1": bay("SensorSystem3,SensorSystem2", Station1="0,0,0",
                                     RD158Positions=places(IL76_HINGE, 1), RD158HPositions=places(IL76_HINGE, 2),
                                     RD158x3Positions=places(IL76_HINGE, 3)),
                "WeaponSystem1StrikeKh101PalletHeavy": {"Station1": "mno_rd_box_kh101_4|RD158x3"},
                "WeaponSystem1StrikeKh101PalletMedium": {"Station1": "mno_rd_box_kh101_4|RD158H"},
                "WeaponSystem1StrikeKh101Pallet": {"Station1": "mno_rd_box_kh101_4|RD158"},
            },
        },
    }


# Two kinds of box in one hold: a second station for the forward places, which
# are the author's own (the last ones of RD158x4Positions and RD158HPositions).
C17_MIXED = {
    "WeaponSystem1": {"NumberOfStations": "2", "Station2": "0,0,0",
                      "RD158FrontPositions": "0,-0.0208,0.1225|0,-0.0208,0.2010"},
    "WeaponSystem1StrikePalletMixed158x4": {"Station1": "usaf_rd_box158b|RD158x2",
                                            "Station2": "usaf_rd_box158c|RD158Front"},
}
MC130_MIXED = {
    "WeaponSystem1": {"NumberOfStations": "2", "Station2": "0,0,0", "RD158FrontPositions": "0,-0.0012,0.0737"},
    "WeaponSystem1StrikePalletMixed158": {"Station1": "usaf_rd_box158b6|RD158",
                                          "Station2": "usaf_rd_box158c6|RD158Front"},
}

# The FAMM mod's own two carriers get patches, not second ids: the mixed pallets
# (a what-if; both boxes are the author's) and the units that would fly them.
#   418th FLTS   dropped the first pallets, from an EC-130SJ and a C-17A (AFRL, 2021)
#   67th SOS     RAF Mildenhall, MC-130J; its wing fired a live JASSM-ER off
#                Norway in November 2022 (af.mil)
#   1st SOS      Kadena, MC-130J, 353rd Special Operations Wing (kadena.af.mil)
#   535th AS     Hickam, C-17A
EXTENDED = {
    "usaf_mc-130j_rd": {
        "keys": MC130_MIXED, "loadouts": ["StrikePalletMixed158"],
        "squadrons": [{"name": "MC-130J 67th SOS Mildenhall,MC-130J", "callsign": "Night Owl"},
                      {"name": "MC-130J 1st SOS Kadena,MC-130J", "callsign": "Goose"},
                      {"name": "MC-130J 418th FLTS (test),MC-130J", "callsign": "Edwards"}]},
    "usaf_c-17a_rd": {
        "keys": C17_MIXED, "loadouts": ["StrikePalletMixed158x4"],
        "squadrons": [{"name": "C-17A 535th AS Hickam,C-17A", "callsign": "Tiger"},
                      {"name": "C-17A 418th FLTS (test),C-17A", "callsign": "Edwards"}]},
}
