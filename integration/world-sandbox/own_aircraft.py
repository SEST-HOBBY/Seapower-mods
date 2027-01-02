"""Aircraft a GCO nation flies that no mod carries under that nation.

Dynamic Campaign Mod (DCM) sells a nation the aircraft its catalogue lists for
it, and an air base start may take only those. Its lane cover order counts only
fixed-wing aircraft with the MPA or ASW role (Lanes.PatrolAircraft, 1.0.7), and
a start whose squadrons have none gets no first order at all. Germany's list
held Eurofighters, helicopters and transports, so a start at Nordholz, the
German Navy's patrol base, could not have done its first task.

Each entry gives an aircraft of the collection a second id of ours under the
nation that flies it: one #!alias line, so the author's own unit is what the
game loads, plus our squadrons and name. Nothing of the author's is copied. The
catalogue then finds it like any other unit.

The game reads an alias target as shipped, without the #!extend patches that
name it (integration/unit-rules/README.md). MNO's own patches to the base unit
(refuelling, loadouts, corrected figures) are therefore written again under our
id by --patches, which tools/build_all.py runs once every pack is built.

Germany: eight P-8A on order for Marinefliegergeschwader 3 "Graf Zeppelin" at
Nordholz, the first delivered in the autumn of 2025, three there by June 2026,
the last due by 2029 (Janes, FlightGlobal). The model has no German paint: it
wears the author's US Navy grey (USN.png).

The Luftwaffe of October 2028: the first F-35As reach Buechel in 2027 and the
Tornado leaves in 2030 (Janes, Bundeswehr), so both are in service. The F-35A
wears the model's own plain grey, without a roundel; the Tornado is the Italian
Navy mod's and keeps its paint. Their bases (Buechel, Schleswig-Jagel) are not
among GCO's, so they are for purchase and for Career starts only.

The A400M missile carrier is a what-if. Airbus showed the concept in April 2026
(up to 12 Taurus-class missiles on pallets off the ramp) and the Luftwaffe was
reported in May 2026 as studying it: no contract, no date. It drops the launch
boxes of the FAMM and MACE Loadouts mod (3849836588) with that mod's datalink
and its MC-130J fit, moved to this hold. The export has no meshes, so the
places are worked out from the ramp hinge (z -0.1227, y -0.0226, taken as the
cargo floor): each box stands as far ahead of it as on the MC-130J. The other
nations' missile carriers are in pallet_carriers.py.

India, Vietnam, Indonesia, Algeria, Iran and a Chinese aggressor squadron (27
Dec 2026) fly the Flanker Family's and the MiG-29 mod's aircraft, which carry
only Russian and Chinese flags or whose Indian squadron GCO does not sell.
Labels: IN SERVICE, ORDERED or WHAT-IF. The Flankers wear their model's own
paint: no mod has a livery of these countries. A fit is on a list only with a
source for that country or for its exported type (R-77M on the Flankers, Kh-38
and Kh-35UE are left out).
  ind_su-30mki   IN SERVICE. 222 Squadron with the BrahMos-A (Janes, January
                 2020: 2.5 t, 292 km, one missile); Astra Mk 1 cleared on the
                 type (en.wikipedia.org/wiki/Astra_(missile)). Empty weight
                 18,400 kg (milavia.net). TACDE is the special squadron.
  ind_mig-29upg  IN SERVICE. Kh-29T, Kh-31A/P and Kh-35 came with the upgrade
                 (ainonline.com, 21 December 2012).
  ind_mig-29k    IN SERVICE. The author's own Indian Navy squadron.
  vn_su-30mk2    IN SERVICE. Kh-31A, Kh-59MK, R-77 with the 935th Regiment
                 (baonghean.vn 10143057, 10162478, 10182137).
  idn_su-30mk2   Aircraft IN SERVICE, Astra ORDERED (Aviation Week and Janes,
                 July 2026; Janes calls the missile the likely one). No source
                 found for Russian R-77 or Kh-31 deliveries, so none is fitted.
  alg_su-35      Aircraft IN SERVICE at Oum Bouaghi (armyrecognition.com, 2025
                 and 2026). Its weapons are not confirmed: WHAT-IF, the R-77-1
                 and Kh-31 named there for the type.
  alg_su-30mka   IN SERVICE. Kh-31A and Kh-31P fired by Algerian crews, R-77-1
                 (militarywatchmagazine.com, "Wild Weasel" and $7 billion deal
                 articles); Kh-59 from SIPRI's register
                 (en.wikipedia.org/wiki/Kh-59). Its radar is the Su-30MKI's.
  alg_su-57e     Aircraft reported IN SERVICE: two delivered, 14 on contract
                 (theaviationist.com, 11 Feb 2026; armyrecognition.com, 2026;
                 Algiers has not confirmed it). Weapons WHAT-IF: the R-77M,
                 R-74M2 and Kh-69 named there for the exported type.
  Rudram-1       WHAT-IF on ind_su-30mki. It passed its trials on the type and
                 the air force wants 500, but no contract is known and sources
                 disagree on service (idrw.org, Nov 2026;
                 en.wikipedia.org/wiki/Rudram_(missile): 150-200 km, 55-60 kg
                 warhead).
  ir_su-35       WHAT-IF: 48 on a leaked, unconfirmed order (iranintl.com
                 202510069695).
  ir_p-3f        IN SERVICE. Iran's only fixed-wing patrol aircraft, delivered
                 from 1974; two left (en.wikipedia.org/wiki/
                 List_of_aircraft_of_the_Iranian_Air_Force), after losses on the
                 ground in 2026 that sources count differently. No P-3F livery
                 exists: it wears the game's own plain grey P-3C. Torpedoes
                 stop at the first Mk 46 (an assumption: no source found for
                 its stock, and none newer could follow 1979). Harpoon is
                 reported for one trial aircraft only, so it is not fitted.
  plaaf_su-30mkk_blue  IN SERVICE. The PLAAF's aggressor brigade at Cangxian
                 (en.wikipedia.org/wiki/66th_Brigade_(China)).

    python3 integration/world-sandbox/own_aircraft.py             # write the files
    python3 integration/world-sandbox/own_aircraft.py --patches   # MNO's patches under our ids
"""
import re
import shutil
import sys
from pathlib import Path

import pallet_carriers
from own_aircraft_europe import EUROPE, F35A_BASE, F35A_LIVERY, LOADOUTS_EUROPE, TORNADO_LJDAM, TORNADO_TAURUS, f35a_keys

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "world-sandbox" / "SEST_World_Campaign"
# The pack's folder for paint MNO drew itself (world-sandbox/liveries).
OWN_LIVERIES = "gco_liveries/"
sys.path.insert(0, str(Path(__file__).resolve().parent))
import own_airlifters  # noqa: E402
import own_pacific  # noqa: E402
import own_royal_navy  # noqa: E402
import own_us_navy  # noqa: E402

# The Flanker models' tail numbers and emblem left blank, as the author does it.
FLANKER_MARKINGS = {
    "General": {"SerialnumberReferences": "number", "EmblemReference": "Emblem"},
    "Squadron1": {"ResourcesSerialnumberFolder": "ui/number/", "SerialnumberTextures": ""}}
FOUR_R73 = {"Station1": "wp_aa-11|R-73", "Station2": "wp_aa-11|R-73",
            "Station3": "wp_aa-11|R-73_Outer", "Station4": "wp_aa-11|R-73_Outer"}
# The Su-30MKK and MK2 are the same airframe. The author hides wp_su-30mkk from the
# mission editor, and GCO does not sell a hidden unit, so ours take his Su-30M (the
# same file but for the hull) with the Su-30MKK's hull.
MKK_HULL = {"ResourcesMesh": "hull_mkk", "DamageModel1": "hull_dmg_mkk"}
# The Su-35 as exported: the author's fits without the R-77M, R-37M, Kh-35 and
# Kh-38, and the R-77-1 for the R-77M in the Default section.
SU35_EXPORT = {
    "WeaponSystems": {"AvailableLoadouts": "AirToAir,SEAD,AntiShipHeavy"},
    "WeaponSystem1Default": {f"Station{n}": "su_aa-12_1" for n in (3, 4, 5, 6)},
}

OWN = {
    "ger_p-8a": {
        "base": "usn_p8", "nation": "Germany", "since": 2025,
        "type": "ASW Aircraft,Maritime Patrol", "name": "P-8A Poseidon (Germany),P-8A",
        "description": "The German Navy's P-8A Poseidon replaces the P-3C Orion. Eight are on order for "
                       "Marinefliegergeschwader 3 'Graf Zeppelin' at Nordholz, near Cuxhaven, which hunts submarines "
                       "and watches shipping in the North Sea, the Baltic and the North Atlantic.",
        "squadron": "P-8A MFG 3 'Graf Zeppelin',P-8A", "callsign": "Zeppelin",
        "livery": ("aircraft/P8_Poseidon/Upgrade/Liveries/", "USN.png"),
        # The author's 65 t of fuel on the published empty weight is 49% over the
        # maximum take-off weight, and in Northern Watch the US one stalled into the
        # sea in a 4 g turn (27 Dec 2026). The figures are SEST Stat Fixes' for the
        # other P-8As (PR 113), kept here so that this one never flies without them.
        "keys": {"Performance": {"MaxFuel": "34096", "MaxG": "2.5"}},
    },
    "ger_f-35a": {
        "base": F35A_BASE, "nation": "Germany", "since": 2027,
        "type": "Fighter", "name": "F-35A Lightning II (Germany),F-35A",
        "description": "Germany ordered 35 F-35As to replace the Tornado. They go to Taktisches Luftwaffengeschwader 33 "
                       "at Buechel, where the first are due in 2027.",
        "squadron": "F-35A TaktLwG 33,F-35A", "callsign": "Eifel",
        "livery": F35A_LIVERY,
        # The JASSM-ER is ordered for this aircraft; the AIM-260 and AIM-424 are what-ifs.
        "keys": f35a_keys("AirToAirStealth,AirToAir,StrikeStealth,Strike,StrikeLongRangeStealth,StrikeLongRange,"
                          "AntiShip,AntiShipHeavy,Intercept260Stealth,Intercept260,Intercept260Beast,Malice424,"
                          "MNO_EU_F35A_JASSM"),
    },
    "ger_tornado_ids": {
        "base": "am_tornado_ids_95", "nation": "Germany", "since": 1995,
        "type": "Attack", "name": "Tornado IDS (Germany),Tornado",
        "description": "The Luftwaffe's low-level strike aircraft since the 1980s. Taktisches Luftwaffengeschwader 33 "
                       "at Buechel flies it until the F-35A takes over; the type leaves German service in 2030.",
        "squadron": "Tornado IDS TaktLwG 33,Tornado", "callsign": "Panther",
        # Without the author's AntiArmor and AntiRunway fits: both are the MW-1
        # submunition dispenser, and Germany had destroyed its cluster
        # munitions by 25 November 2015 (its declaration to the Convention).
        "keys": {"WeaponSystems": {"AvailableLoadouts": "Ferry,AntiShip,AntiShipHeavy,Strike,StrikeHeavy,StrikeLowAlt,"
                                                        "StrikePrecision,StrikePrecisionHeavy,"
                                                        "MNO_EU_TornadoTaurus,MNO_EU_TornadoLJDAM"},
                 **TORNADO_TAURUS, **TORNADO_LJDAM},
    },
    "ger_tornado_ecr": {
        "base": "am_tornado_ecr", "nation": "Germany", "since": 1996,
        "type": "Attack", "name": "Tornado ECR (Germany),Tornado",
        "description": "The Luftwaffe's radar hunter: a Tornado that finds air defence radars and attacks them with HARM. "
                       "Taktisches Luftwaffengeschwader 51 'Immelmann' at Schleswig flies it until the Eurofighter EK "
                       "replaces it around 2030.",
        "squadron": "Tornado ECR TaktLwG 51 'Immelmann',Tornado", "callsign": "Immelmann",
    },
    "ger_a400m_rd": {
        "base": "ger_a400m_airdroop-para", "nation": "Germany", "since": 2028,
        "type": "Attack", "name": "A400M Missile Carrier (Germany),A400M",
        "description": "A what-if for 2028: an A400M that drops pallets of cruise missiles from its cargo ramp. Airbus "
                       "showed the idea in April 2026 with up to 12 Taurus-class missiles and the Luftwaffe has studied "
                       "it, but none had been ordered. Release from 5,000 ft or higher.",
        "squadron": "A400M LTG 62,A400M", "callsign": "Wunstorf",
        # The Bundeswehr's technical centre at Manching, which flies the A400M's trials.
        "squadrons": [{"name": "A400M WTD 61 (trials),A400M", "callsign": "Manching",
                       "markings": {"ResourcesSerialnumberFolder": "assets/numbers/",
                                    "SerialnumberTextures": "54-01.png"}}],
        "markings": {
            "General": {"SerialnumberReferences": "Numbers", "EmblemReference": "Emblem"},
            "Squadron1": {"ResourcesSerialnumberFolder": "assets/numbers/",
                          "SerialnumberTextures": "54-01.png,54-02.png,54-03.png,54-04.png",
                          "ResourcesEmblemFolder": "assets/emblem/", "EmblemTexture": "A400M_All.png"}},
        "keys": {
            "AI": {"Role": "Attack"},
            "SensorSystems": {"NumberOfSensorSystems": "3"},
            # The A400M's AN/APN-241E; the game's APN-239 stands in, as on the FAMM mod's MC-130J.
            "SensorSystem2": {"Type": "Radar", "SystemName": "AN/APN-239", "Mount": "Dummy", "ModuleType": "Sensor"},
            "SensorSystem3": {"Type": "Radar", "SystemName": "RapidDragon_BMS", "Mount": "Dummy",
                              "ModuleType": "Sensor"},
            "WeaponSystems": {"AvailableLoadouts": "StrikeTaurusPalletHeavy,StrikeTaurusPallet,"
                                                   "StrikeRapidDragon158BHeavy,StrikeRapidDragon158B,"
                                                   "StrikeRapidDragonBoxHeavy,StrikeRapidDragonBox,Empty"},
            "WeaponSystem1": {
                "AssociatedSensors": "SensorSystem3,SensorSystem2", "ExternalGuidingSystems": "RapidDragon_BMS",
                "SystemName": "MC130_RD_Bay", "HideWeaponsInsideSystem": "True",
                "FiringArcs": "-180,180",
                "RD158Positions": "-0.0024,-0.0121,-0.0805",
                "RD158HPositions": "-0.0024,-0.0121,-0.0805|-0.0024,-0.0121,-0.002",
                "RDBOX12Positions": "-0.0024,-0.0095,-0.0937",
                "RDBOX24Positions": "-0.0024,-0.0095,-0.0937|-0.0024,-0.0095,-0.0397"},
            "WeaponSystem1StrikeTaurusPalletHeavy": {"Station1": "mno_rd_box_taurus6|RD158H"},
            "WeaponSystem1StrikeTaurusPallet": {"Station1": "mno_rd_box_taurus6|RD158"},
            # Germany ordered the JASSM-ER for its F-35As.
            "WeaponSystem1StrikeRapidDragon158BHeavy": {"Station1": "usaf_rd_box158b6|RD158H"},
            "WeaponSystem1StrikeRapidDragon158B": {"Station1": "usaf_rd_box158b6|RD158"},
            "WeaponSystem1StrikeRapidDragonBoxHeavy": {"Station1": "usaf_rd_box12|RDBOX24"},
            "WeaponSystem1StrikeRapidDragonBox": {"Station1": "usaf_rd_box12|RDBOX12"},
        },
    },
    "ind_su-30mki": {
        "base": "wp_su-30sm", "nation": "India", "since": 2002,
        "type": "Fighter", "name": "Su-30MKI (India),Su-30MKI",
        "description": "The Indian Air Force's main fighter, built under licence by HAL. 222 Squadron 'Tigersharks' at "
                       "Thanjavur carries the BrahMos-A, a 2.5-tonne supersonic anti-ship missile, one under each "
                       "aircraft. The Astra is India's own radar-guided air-to-air missile.",
        "squadron": "Su-30MKI 222 Sqn 'Tigersharks',Su-30MKI", "callsign": "Tigershark",
        "squadrons": [{"name": "Su-30MKI TACDE (tactics school),Su-30MKI", "callsign": "Gwalior",
                       "markings": FLANKER_MARKINGS["Squadron1"]}],
        "markings": FLANKER_MARKINGS,
        "keys": {
            "Performance": {"EmptyMass": "18400"},
            "WeaponSystems": {"AvailableLoadouts": "AntiShipBrahMos,AirToAirAstra,AirToAir,SEAD,SEADRudram,Strike,"
                                                   "AntiShipHeavy"},
            # On the centreline between the engines, 69 m to the unit: the missile's
            # middle at y -0.0129, z -0.0135, where the Su-30SM2 mod hangs its Kh-59MK.
            "WeaponSystem1": {"BrahMosPositions": "0,-0.0055,-0.0304"},
            "WeaponSystem1AntiShipBrahMos": {
                "ReadyUpTime": "40", "CoolDownTime": "60",
                "SubModelsToHide": "aam1,aam3,aam_c1,aam_c2,aam_c3,aam_r27_1,agm_c1,aku-170_f,aku-170_r,bomb1,bomb2,"
                                   "bomb3,bomb4,bomb5,r27_2,r77_2,r77_3,r77_c1,r77_c2",
                "Station1": "su_aa-12_1|AA-12_Mid_L", "Station2": "su_aa-12_1|AA-12_Mid_R",
                "Station5": "mno_brahmos_a|BrahMos"},
            "WeaponSystem2AntiShipBrahMos": {"Station3": "wp_aa-11|R-73_Outer", "Station4": "wp_aa-11|R-73_Outer"},
            "WeaponSystem1AirToAirAstra": {
                "ReadyUpTime": "15", "CoolDownTime": "60",
                "SubModelsToHide": "aam3,aam_c1,aam_c2,aam_c3,aam_r27_1,agm_c1,aku-170_f,aku-170_r,bomb1,bomb2,bomb3,"
                                   "bomb4,bomb5,r27_2,r77_c1,r77_c2",
                "Station1": "mno_astra|AA-12_Mid_L", "Station2": "mno_astra|AA-12_Mid_R",
                "Station3": "mno_astra|AA-12_Hull", "Station4": "mno_astra|AA-12_Hull",
                "Station7": "mno_astra|AA-12_Inner_R", "Station8": "mno_astra|AA-12_Inner_L"},
            "WeaponSystem2AirToAirAstra": FOUR_R73,
            # The author's SEAD fit with the Rudram-1 in place of the Kh-31P.
            "WeaponSystem1SEADRudram": {
                "ReadyUpTime": "25", "CoolDownTime": "60",
                "SubModelsToHide": "aam1,aam_c1,aam_c2,bomb1,bomb2,bomb3,bomb4,bomb5,r77_c1,r77_c2,aam_c3,aam_r27_1,"
                                   "aku-170_f,aku-170_r,r27_2,r77_2,r77_1",
                "Station1": "wp_aa-10c|AA-10_Mid_L", "Station2": "wp_aa-10d|AA-10_Mid_R",
                "Station3": "mno_rudram_1|AS-17_Hull_L", "Station4": "mno_rudram_1|AS-17_Hull_R",
                "Station7": "su_aa-12_1|AA-12_Inner_R", "Station8": "su_aa-12_1|AA-12_Inner_L"},
            "WeaponSystem2SEADRudram": {"Station3": "wp_aa-11|R-73_Outer", "Station4": "wp_aa-11|R-73_Outer"},
        },
    },
    "ind_mig-29upg": {
        "base": "wp_mig-29smt_918", "nation": "India", "since": 2012,
        "type": "Fighter", "name": "MiG-29UPG (India),MiG-29UPG",
        "description": "India's upgraded MiG-29 with a new radar and more fuel. The upgrade added Kh-31 and Kh-35 "
                       "missiles against ships and radars. Based at Adampur in Punjab.",
        "squadron": "MiG-29UPG 28 Sqn,MiG-29UPG", "callsign": "Baaz",
        "livery": ("assets/textures/mig-29/", "india_airforce.png"),
    },
    "ind_mig-29k": {
        "base": "wp_mig-29k_941", "nation": "India", "since": 2010,
        "type": "Fighter", "name": "MiG-29K (India),MiG-29K",
        "description": "The Indian Navy's carrier fighter, flown from INS Vikramaditya, INS Vikrant and the shore base "
                       "at Goa, with Kh-31 and Kh-35 anti-ship missiles.",
        "squadron": "MiG-29K INAS 303 'Black Panthers',MiG-29K", "callsign": "Panther",
        "livery": ("assets/textures/mig-29/", "india_navy.png"),
    },
    "vn_su-30mk2": {
        "base": "wp_su-30m", "nation": "Vietnam", "since": 2004,
        "type": "Fighter", "name": "Su-30MK2 (Vietnam),Su-30MK2",
        "description": "Vietnam's long-range fighter over the South China Sea, with Kh-31A anti-ship and Kh-59 stand-off "
                       "missiles. The 935th Regiment flies it from Bien Hoa.",
        "squadron": "Su-30MK2 935th Regiment,Su-30MK2", "callsign": "Dong Nai",
        "markings": FLANKER_MARKINGS,
        "keys": {"WeaponSystems": {"AvailableLoadouts": "AirToAir,AirToAirLongRange,Strike,AntiShip,AntiShipHeavy"},
                 "Models": MKK_HULL},
    },
    "idn_su-30mk2": {
        "base": "wp_su-30m", "nation": "Indonesia", "since": 2008,
        "type": "Fighter", "name": "Su-30MK2 (Indonesia),Su-30MK2",
        "description": "Indonesia's Flankers of Air Squadron 11 at Makassar. In July 2026 Indonesia signed for Indian "
                       "air-to-air missiles, reported to be the Astra; that fit is on order, not yet in service.",
        "squadron": "Su-30MK2 Skadron Udara 11,Su-30MK2", "callsign": "Thunder",
        "markings": FLANKER_MARKINGS,
        "keys": {
            "WeaponSystems": {"AvailableLoadouts": "AirToAirR27,AirToAirAstra"},
            "WeaponSystem1AirToAirR27": {
                "ReadyUpTime": "15", "CoolDownTime": "60",
                "SubModelsToHide": "aam3,aam_c1,aam_c2,aam_c3,aam_r27_1,agm_c1,bomb1,bomb2,bomb3,bomb4,bomb5,r27_2,"
                                   "r77_1,r77_2,r77_3,r77_c1,r77_c2",
                "Station1": "wp_aa-10b|AA-10_Mid_L", "Station2": "wp_aa-10b|AA-10_Mid_R",
                "Station3": "wp_aa-10a|AA-10_Hull", "Station4": "wp_aa-10a|AA-10_Hull"},
            "WeaponSystem2AirToAirR27": FOUR_R73,
            "WeaponSystem1AirToAirAstra": {
                "ReadyUpTime": "15", "CoolDownTime": "60",
                "SubModelsToHide": "aam3,aam_c1,aam_c2,aam_c3,aam_r27_1,agm_c1,bomb1,bomb2,bomb3,bomb4,bomb5,r27_2,"
                                   "r77_3,r77_c1,r77_c2",
                "Station1": "mno_astra|AA-12_Mid_L", "Station2": "mno_astra|AA-12_Mid_R",
                "Station3": "mno_astra|AA-12_Hull", "Station4": "mno_astra|AA-12_Hull"},
            "WeaponSystem2AirToAirAstra": FOUR_R73,
            "Models": MKK_HULL,
        },
    },
    "alg_su-35": {
        "base": "wp_su-35s", "nation": "Algeria", "since": 2025,
        "type": "Fighter", "name": "Su-35 (Algeria),Su-35",
        "description": "Algeria received its first Su-35s from Russia in 2025, aircraft first built for Egypt, and bases "
                       "them at Oum Bouaghi. Its weapons have not been published: the R-77-1 and Kh-31 are the "
                       "type's usual export load.",
        "squadron": "Su-35 Oum Bouaghi,Su-35", "callsign": "Fennec",
        "markings": FLANKER_MARKINGS, "keys": SU35_EXPORT,
    },
    "alg_su-30mka": {
        "base": "wp_su-30sm", "nation": "Algeria", "since": 2007,
        "type": "Fighter", "name": "Su-30MKA (Algeria),Su-30MKA",
        "description": "Algeria's main fighter, a sister of the Indian Su-30MKI with thrust-vectoring engines. Its crews "
                       "have fired the Kh-31 at ships and at radars.",
        "squadron": "Su-30MKA Oum Bouaghi,Su-30MKA", "callsign": "Numidia",
        "markings": FLANKER_MARKINGS,
        "keys": {"Performance": {"EmptyMass": "18400"},
                 "WeaponSystems": {"AvailableLoadouts": "AirToAir,SEAD,Strike,AntiShipHeavy"}},
    },
    "alg_su-57e": {
        "base": "wp_su-57", "nation": "Algeria", "since": 2025,
        "type": "Fighter", "name": "Su-57E Felon (Algeria),Su-57E",
        "description": "The export Su-57. Algeria is reported to have ordered 14 and to have flown the first since early "
                       "2026, which Algiers has not confirmed. Its weapons are a what-if: the R-77M and the Kh-69 "
                       "cruise missile offered with the type, carried inside.",
        "squadron": "Su-57E Algerian Air Force,Su-57E", "callsign": "Djinn",
        "markings": {"General": {"SerialnumberReferences": "AF_Serial", "EmblemReference": "Emblem"}},
        "keys": {
            "WeaponSystems": {"AvailableLoadouts": "AirToAir,StrikeKh69"},
            # The Kh-35's place in the bay, the author's for a missile as deep.
            # KH-58 is the author's Kh-58 place: his SEAD fit spells it in capitals.
            "WeaponSystem1": {"MNO_Kh69Positions": "0,0,0.007", "KH-58Positions": "0,-0.00,0.001"},
            "WeaponSystem1StrikeKh69": {
                "SubModelsToHide": "rail_center,rail_inner,rail_outer", "ReadyUpTime": "30", "CoolDownTime": "30",
                **{f"Station{n}": "mno_kh-69|MNO_Kh69" for n in (1, 2, 3, 4)}},
            "WeaponSystem2StrikeKh69": {"Station1": "su_aa-11_LQS"},
            "WeaponSystem3StrikeKh69": {"Station1": "su_aa-11_LQS"},
        },
    },
    "ir_su-35": {
        "base": "wp_su-35s", "nation": "Iran", "since": 2027,
        "type": "Fighter", "name": "Su-35 (Iran),Su-35",
        "description": "A what-if for 2028. Leaked Russian papers of 2025 describe 48 Su-35s for Iran; neither country "
                       "has confirmed the order.",
        "squadron": "Su-35 TFB 3 Hamadan,Su-35", "callsign": "Alvand",
        "markings": FLANKER_MARKINGS, "keys": SU35_EXPORT,
    },
    "ir_p-3f": {
        "base": "usn_p-3c", "nation": "Iran", "since": 1975,
        "type": "ASW Aircraft,Maritime Patrol", "name": "P-3F Orion (Iran),P-3F",
        "description": "Iran bought six P-3F Orions in the 1970s and has flown them ever since, over the Strait of Hormuz "
                       "and the Gulf of Oman. About two are left. They hunt submarines with sonobuoys and torpedoes and "
                       "carry no anti-ship missiles.",
        "squadron": "P-3F 71st ASW Squadron,P-3F", "callsign": "Hormuz",
        "livery": ("aircraft/usn_p-3c/blank_grey/", "usn_p-3c_tx"),
        "markings": {
            "General": {"SerialnumberReferences": "Modex", "EmblemReference": "Emblem"},
            "Squadron1": {"ResourcesEmblemFolder": "textures/Misc/", "EmblemTexture": "transparent",
                          "ResourcesFlagFolder": "ships/materials/textures/", "FlagTexture": "flag_iran"}},
        "keys": {"WeaponSystems": {"AvailableLoadouts": "Empty,Ferry,ASW",
                                   "DateBased_Torpedo_Export": "0,usn_mk44_air|1975,usn_mk46_air"}},
    },
    "plaaf_su-30mkk_blue": {
        "base": "wp_su-30m", "nation": "China", "since": 2012,
        "type": "Fighter", "name": "Su-30MKK Blue Force (China),Su-30MKK",
        "description": "The Chinese Air Force's aggressor unit at Cangxian. Its Su-30MKKs play the enemy in the big "
                       "exercises, and its crews know foreign tactics better than any others.",
        "squadron": "Su-30MKK 66th 'Blue Force' Brigade,Su-30MKK", "callsign": "Blue Force",
        "livery": ("assets/textures/su-30m/", "mkk_2.png"),
        "markings": FLANKER_MARKINGS, "keys": {"Models": MKK_HULL},
    },
} | EUROPE

# Rounds of ours, each an alias of an author's with the keys that differ.
OWN_ROUNDS = {
    # The FAMM mod's six-round JASSM-ER box, releasing the Eurofighter mod's
    # Taurus instead. In the box the missiles still look like JASSM-ERs.
    "mno_rd_box_taurus6": {
        "base": "usaf_rd_box158b6", "round": "eu_kepd_350",
        "name": "KEPD 350 Box,Taurus,Land Attack,Palletised launch box with six Taurus KEPD 350 cruise missiles in two "
                "tiers of three. It leaves the cargo ramp, sinks under a large parachute and releases its missiles one "
                "after another. Needs the Euromod Anchorchain Expansion Pack.",
        "keys": {
            # 6 x 1,230 kg (the round's own figure) + 612 kg of box and chutes, as the author's box.
            "General": {"Mass": "7992", "AmmoPoints": "38000", "LandAttackCapability": "Installation",
                        "WeaponCosts": "10550000", "CurrentYearCost": "10550000", "IOCDate": "2028",
                        "FOCDate": "2028"},
            "Guidance": {"MinLaunchRange": "22", "MaxLaunchRange": "270"},
            "Models": {"Submunition1Ammunition": "eu_kepd_350", "Submunition2Ammunition": "eu_kepd_350"},
        },
    },
    # The BrahMos is the P-800's sister. REDFOR's air-launched P-800 with the
    # weight and range of the BrahMos-A and the Euromod's missile body: the
    # P-800's own launch mesh is an empty one, so it would not show on the wing.
    "mno_brahmos_a": {
        "base": "wp_as-26a", "same_range_as": "ins_brahmos",
        "name": "BrahMos-A,,ASM,The air-launched BrahMos is a ramjet anti-ship missile built by India and Russia. At "
                "2.5 tonnes it is the heaviest weapon of the Su-30MKI, which carries one. It flies high and at "
                "supersonic speed, then drops to the sea for the last miles.",
        "keys": {
            "General": {"Mass": "2500", "WeaponCosts": "2240000", "CurrentYearCost": "3830000", "IOCDate": "2020",
                        "FOCDate": "2020"},
            "Guidance": {"MaxLaunchRange": "157.0"},
            "Models": {"ResourcesFolder": "assets/europack/models/", "ResourcesRoot": "weapons.obj",
                       "ResourcesMesh": "eu_missile_ss-n-26_stage2",
                       "ResourcesMaterialFolder": "assets/europack/materials/SS-N-26/",
                       "ResourcesMaterial": "SS-N-26_mat.ini",
                       "ResourcesMeshForLaunch": "eu_missile_ss-n-26_stage2",
                       "ResourcesMeshCanister": "eu_missile_ss-n-26_stage2", "NumberOfSubModels": "0"},
        },
    },
    # 154 kg and 110 km, the range also published for the R-77-1, whose figures and model it uses.
    "mno_astra": {
        "base": "su_aa-12_1", "same_range_as": "su_aa-12_1",
        "name": "Astra Mk 1,,AAM,India's own radar-guided air-to-air missile, in service on the Su-30MKI. It steers "
                "itself for the last part of its flight. Its reach is close to that of the Russian R-77-1.",
        "keys": {"General": {"Mass": "154", "WeaponCosts": "476000", "CurrentYearCost": "1000000", "IOCDate": "2022",
                             "FOCDate": "2023"}},
    },
    # On the Kh-31P's rails, with its figures but for the reach and the warhead.
    "mno_rudram_1": {
        "base": "su_as-17a",
        "name": "Rudram-1,,ARM,India's own anti-radiation missile, tested from the Su-30MKI since 2020. It homes on radars "
                "over a wide band and reaches at least 150 km. A what-if: its entry into service is not confirmed. "
                "Shown with the Kh-31P's shape.",
        "keys": {"General": {"WeaponCosts": "350000", "CurrentYearCost": "1000000", "IOCDate": "2027",
                             "FOCDate": "2028"},
                 "WarheadData": {"Power": "26"},
                 "Guidance": {"MaxLaunchRange": "81", "MinLaunchAltitude": "1640", "MaxLaunchAltitude": "49200"}},
    },
    # The Kh-59MK2's successor. The author's Kh-59MK2 is steered by radio through a
    # pod that reaches 54 nmi; this one finds the target area by itself.
    "mno_kh-69": {
        "base": "dvd_kh-59mk2",
        "name": "Kh-69,,Land Attack,A Russian stealthy cruise missile that grew out of the Kh-59MK2 and fits the Su-57's "
                "weapon bays. It flies low for up to 290 km. Shown with the Kh-59MK2's shape.",
        "keys": {"General": {"Mass": "770", "WeaponCosts": "2000000", "CurrentYearCost": "2000000", "IOCDate": "2023",
                             "FOCDate": "2024"},
                 "Guidance": {"GuidanceType": "1", "MidCourseCorrection": "4", "Retargetable": "True",
                              "RequiresTargetToProceed": "False", "LocalTerminalOnly": "False", "MaxVelocity": "540",
                              "MaxLaunchRange": "157", "SeekerPassiveRange": "8"}},
    },
    # Iran's longer-range Noor, itself from the C-802: the C-802AK at the Qader's published 200 km.
    "mno_qader": {
        "base": "plaaf_c-802ak",
        "name": "Qader,,ASM,Iran's longer-range development of the Noor, which began as the Chinese C-802. A subsonic "
                "sea-skimming missile with a published range of 200 km. The Chinese C-802AK stands in for its shape.",
        "keys": {"General": {"WeaponCosts": "1167165", "CurrentYearCost": "2000000", "IOCDate": "2013",
                             "FOCDate": "2014"},
                 "Guidance": {"MaxLaunchRange": "108"}},
    },
    # Fired in GCO only, from silos the campaign itself holds (runtime/LandMissilesRules.cs): no unit carries it.
    # No mod in the load order has a Minuteman, so the Trident lends its shape. 14,000 km, 79,432 lb and 15,000 mph:
    # Wikipedia, LGM-30 Minuteman. The warhead is in nuclear-weapons/weapons.tsv.
    "mno_lgm-30g": {
        "base": "usn_trident_mw",
        "name": "LGM-30G,Minuteman III,ICBM,The land-based intercontinental missile of the United States, in service "
                "since 1970. About 400 stand in silos around Malmstrom, Minot and F.E. Warren Air Force Bases. "
                "The Trident II stands in for its shape.",
        "keys": {"General": {"Mass": "36030", "IOCDate": "1970", "FOCDate": "1970"},
                 "Guidance": {"MaxVelocity": "13034", "MinLaunchRange": "1000", "MaxLaunchRange": "7560"}},
    },
}
OWN_LOADOUTS = {"StrikeTaurusPallet": "Taurus KEPD 350 Pallet (6)",
                "StrikeTaurusPalletHeavy": "Taurus KEPD 350 Pallet Heavy (12)",
                "AntiShipBrahMos": "Anti-Ship BrahMos-A", "AirToAirAstra": "Air-to-Air Astra",
                "AirToAirR27": "Air-to-Air R-27", "SEADRudram": "SEAD Rudram-1",
                "StrikeKh69": "Standoff Strike Kh-69"} | LOADOUTS_EUROPE

OWN.update(pallet_carriers.carriers(OWN["ger_a400m_rd"]))
OWN_ROUNDS.update(pallet_carriers.ROUNDS)
OWN_LOADOUTS.update(pallet_carriers.LOADOUTS)

# Japan and South Korea, in a file of their own.
OWN.update(own_pacific.OWN)
OWN_ROUNDS.update(own_pacific.OWN_ROUNDS)
OWN_LOADOUTS.update(own_pacific.OWN_LOADOUTS)

# The U.S. Navy's F/A-47, likewise.
OWN.update(own_us_navy.OWN)
OWN_LOADOUTS.update(own_us_navy.OWN_LOADOUTS)

# The Royal Navy's Wildcat and its missiles.
OWN.update(own_royal_navy.OWN)
OWN_ROUNDS.update(own_royal_navy.OWN_ROUNDS)

# The plain C-17A and the 777 freighter of GCO's airlift.
OWN.update(own_airlifters.OWN)


def unit_text(a, folder="aircraft"):
    """The alias file: the base unit, and the keys that differ from it."""
    text = f"#!alias {folder}/{a['base']}.ini\n"
    for section, keys in a.get("keys", {}).items():
        text += f"\n[{section}]\n" + "".join(f"{key}={value}\n" for key, value in keys.items())
    return text


def lines(keys):
    return "".join(f"{key}={value}\n" for key, value in keys.items())


def squadron_names(squadrons, first=1):
    """The names and callsigns of an aircraft's squadrons, for aircraft_names.ini."""
    return "".join(f"Squadron{n}={q['name']}\n" for n, q in enumerate(squadrons, first)) + "Callsigns=" + "|".join(
        f"Squadron{n},{q['callsign']}" for n, q in enumerate(squadrons, first)) + "\n"


def write(pack=PACK):
    """The alias and squadrons files, and the names added to the pack's
    aircraft_names.ini. Stops when an author's unit is gone."""
    out = pack / "aircraft"
    out.mkdir(parents=True, exist_ok=True)
    names = pack / "language_en" / "aircraft_names.ini"
    text = names.read_text(encoding="utf-8") if names.exists() else ""
    for ours, a in OWN.items():
        # _vanilla/original holds the game's own units.
        if not [p for mod in ("*", "_vanilla/original")
                for p in (ROOT / "mods-source").glob(f"{mod}/aircraft/{a['base']}.ini")]:
            raise SystemExit(f"own_aircraft.py: neither the game nor a mod has aircraft/{a['base']}.ini any more")
        (out / f"{ours}.ini").write_text(unit_text(a), encoding="utf-8")
        if a.get("livery", ("",))[0] == OWN_LIVERIES:
            (pack / OWN_LIVERIES).mkdir(exist_ok=True)
            shutil.copyfile(Path(__file__).resolve().parent / "liveries" / a["livery"][1], pack / OWN_LIVERIES / a["livery"][1])
        paint = "ResourcesLiveryFolder={}\nLiveryTexture={}\n".format(*a["livery"]) if "livery" in a else ""
        def body(q={}):
            return f"ServiceDate={q.get('since', a['since'])}\n{paint}Nation={q.get('nation', a['nation'])}\n"

        general, squadron = (lines(a.get("markings", {}).get(s, {})) for s in ("General", "Squadron1"))
        more = a.get("squadrons", [])
        (out / f"{ours}_squadrons.ini").write_text(
            f"# MNO: {a['base']} under {a['nation']}'s flag (integration/world-sandbox/own_aircraft.py)\n"
            f"# The aircraft itself is loaded from its author's own mod.\n"
            f"[General]\n{general}NationFlagReference=Flag1\nNumberOfSquadrons={1 + len(more)}\n\n"
            f"[Default]\n{body()}\n[Squadron1]\n{squadron}{body()}"
            + "".join(f"\n[Squadron{n}]\n{lines(q.get('markings', {}))}{body(q)}" for n, q in enumerate(more, 2)),
            encoding="utf-8")
        text = re.sub(rf"(?ms)^\[{re.escape(ours)}\]\n.*?(?=^\[|\Z)", "", text).rstrip("\n")
        text += ("\n\n" if text else "") + (
            f"[{ours}]\nType={a['type']}\nDefault={a['name']}\nDefaultDescription={a['description']}\n"
            + squadron_names([{"name": a["squadron"], "callsign": a["callsign"]}, *more]))
    text = write_extended(pack, text)
    names.parent.mkdir(parents=True, exist_ok=True)
    names.write_text(text, encoding="utf-8")
    write_rounds(pack)


def author_s(path, pattern):
    """What an author's file says, from the one mod that ships it."""
    found = [*(ROOT / "mods-source").glob(f"*/{path}")]
    if not found:
        raise SystemExit(f"own_aircraft.py: no mod has {path} any more")
    match = re.search(pattern, found[0].read_text(encoding="utf-8-sig", errors="replace"), re.M)
    if not match:
        raise SystemExit(f"own_aircraft.py: {path} no longer has {pattern}")
    return match[1].strip()


def write_extended(pack, text):
    """pallet_carriers.EXTENDED: more loadouts and squadrons for authors' own
    carriers, added after the ones the author has today. Returns aircraft_names.ini
    with the squadrons' names."""
    out = pack / "aircraft_overwrite"
    out.mkdir(parents=True, exist_ok=True)
    by = "(integration/world-sandbox/pallet_carriers.py)"
    for uid, a in pallet_carriers.EXTENDED.items():
        fits = author_s(f"aircraft/{uid}.ini", r"^AvailableLoadouts=([^\n#/]*)")
        keys = {"WeaponSystems": {"AvailableLoadouts": ",".join([fits, *a["loadouts"]])}, **a["keys"]}
        (out / f"{uid}_pallets_SEST.ini").write_text(
            f"#!extend aircraft/{uid}.ini\n# MNO: mixed pallets {by}\n"
            + "".join(f"\n[{section}]\n{lines(values)}" for section, values in keys.items()), encoding="utf-8")
        squadrons = f"aircraft/{uid}_squadrons.ini"
        have = int(author_s(squadrons, r"^NumberOfSquadrons=(\d+)"))
        nation, since = (author_s(squadrons, rf"^{key}=(\w+)") for key in ("Nation", "ServiceDate"))
        (out / f"{uid}_squadrons_SEST.ini").write_text(
            f"#!extend {squadrons}\n# MNO: more squadrons {by}\n\n[General]\n"
            f"NumberOfSquadrons={have + len(a['squadrons'])}\n"
            + "".join(f"\n[Squadron{n}]\nServiceDate={since}\nNation={nation}\n"
                      for n, _ in enumerate(a["squadrons"], have + 1)), encoding="utf-8")
        text = re.sub(rf"(?ms)^\[{re.escape(uid)}\]\n.*?(?=^\[|\Z)", "", text).rstrip("\n")
        text += f"\n\n[{uid}]\n{squadron_names(a['squadrons'], have + 1)}"
    return text


def write_rounds(pack):
    """The alias files of OWN_ROUNDS, and the names of those rounds and of our loadouts."""
    out = pack / "ammunition"
    out.mkdir(parents=True, exist_ok=True)
    for ours, a in OWN_ROUNDS.items():
        for needed in (a["base"], a.get("round", a["base"])):
            if not [*(ROOT / "mods-source").glob(f"*/ammunition/{needed}.ini")]:
                raise SystemExit(f"own_aircraft.py: no mod has ammunition/{needed}.ini any more")
        (out / f"{ours}.ini").write_text(unit_text(a, "ammunition"), encoding="utf-8")
    language = pack / "language_en"
    (language / "ammunition_names.ini").write_text(
        "[AmmunitionNames]\n" + "".join(f"{ours}={a['name']}\n" for ours, a in OWN_ROUNDS.items()), encoding="utf-8")
    (language / "loadout_names.ini").write_text(
        "[LoadoutNames]\n" + "".join(f"{key}={name}\n" for key, name in OWN_LOADOUTS.items()), encoding="utf-8")


def base_patches(base):
    """MNO's own #!extend patches to an aircraft, from every pack but the dist."""
    return sorted(p for p in (ROOT / "integration").glob(f"*/SEST_*/aircraft_overwrite/{base}_SEST_*.ini")
                  if p.parts[-4] != "dist")


def without_our_keys(text, keys):
    """A patch's text without the lines that give one of our own keys another value.
    The game reads a patch before the unit file and keeps the first value it finds,
    so a copied line would otherwise win over ours."""
    ours = {(section.lower(), key.lower()): str(value).strip()
            for section, pairs in keys.items() for key, value in pairs.items()}
    section, kept = "", []
    for line in text.split("\n"):
        stripped = line.strip()
        if stripped.startswith("[") and "]" in stripped:
            section = stripped[1:stripped.index("]")].strip().lower()
        elif "=" in stripped and not stripped.startswith(("#", ";", "//")):
            key, value = (part.strip() for part in stripped.split("=", 1))
            if ours.get((section, key.lower()), value) != value:
                continue
        kept.append(line)
    return "\n".join(kept)


def write_patches(pack=PACK):
    """The base units' patches again, each under our id. Returns the files."""
    out = pack / "aircraft_overwrite"
    out.mkdir(parents=True, exist_ok=True)
    for ours in OWN:
        for old in out.glob(f"{ours}_SEST_*.ini"):
            old.unlink()
    written = []
    for ours, a in OWN.items():
        for path in base_patches(a["base"]):
            line, rest = path.read_text(encoding="utf-8").split("\n", 1)
            if line != f"#!extend aircraft/{a['base']}.ini":
                raise SystemExit(f"own_aircraft.py: {path.name} does not start with the line expected: {line}")
            rest = without_our_keys(rest, a.get("keys", {}))
            target = out / path.name.replace(a["base"], ours, 1)
            target.write_text(f"#!extend aircraft/{ours}.ini\n# {path.name} again for {ours}, an alias of {a['base']} "
                              f"(integration/world-sandbox/own_aircraft.py --patches).\n{rest}", encoding="utf-8")
            written.append(target)
    return written


if __name__ == "__main__":
    if "--patches" in sys.argv[1:]:
        print(f"own aircraft: {len(write_patches())} patch(es) of the base units written under {len(OWN)} own ids")
    else:
        write()
