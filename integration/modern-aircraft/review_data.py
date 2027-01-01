"""What the SEST Modern Aircraft review changes, and the public sources for it.

build_pack.py reads this file. Everything in it is a deliberate correction or
addition with a source; the loadout-list and altitude-step repairs are not
listed here because build_pack.py works them out from the collection on every
build (see its docstring).

FLIGHT_DATA - [Performance] keys corrected to public figures, by aircraft.
  set      key -> value written in the stub (first value wins, and extends are
           read before the unit file, so these replace the file's own).
  ferry    (loadout, ["fuel tank ids"]): writes a hidden loadout
           SEST_RatedRange carrying only those tanks from that loadout's
           stations, for RatedRangeLoadout (the game's own key for "the
           cruise range was published with this loadout"). It is not added to
           AvailableLoadouts, so a player never sees it.
  why      one paragraph for the stub header and REVIEW.md.
  sources  [(what, url)].

LOADOUTS - new loadouts, each a copy of a loadout the aircraft already has
with stores substituted on the same stations and racks (so every store hangs
where the author already hung one of its class). The builder refuses a swap
that changes the store's type or makes it more than 35% heavier unless the
recipe says so (retype / heavy), a rack the hardpoint table does not define,
a station past NumberOfStations, an ammunition id no enabled mod ships, and a
swap that no longer matches anything in the base loadout (the author changed
it: re-check the recipe).
  key      loadout id; MNO_ prefix, unique across every aircraft because
           language_en/loadout_names.ini keys are global.
  name     the English loadout name.
  base     the loadout copied.
  swap     {old ammo id: new ammo id} on every station of the copy.
  set      {(weapon system, station): "ammo|Rack"} added or replaced.
  drop     [(weapon system, station)] removed.
  keys     {(weapon system, key): value or None} other keys in the copy
           (None deletes, e.g. a SubModelsToHide that hid pylons now used).
  racks    {(weapon system, rack): position} a rack the hardpoint table lacks,
           for a store that hangs lower than the one it replaces.
  year     LoadoutDate_ (service entry): the flight deck offers it only from
           that year on.
"""

from review_europe import LOADOUTS_EUROPE

F100_PW_229 = ("Pratt & Whitney F100 (Wikipedia, engine specifications: F100-PW-229 "
               "17,800 lbf dry, 29,160 lbf reheat, bypass 0.36)",
               "https://en.wikipedia.org/wiki/Pratt_%26_Whitney_F100")
F110_GE_129 = ("General Electric F110 (Wikipedia: F110-GE-129 17,155 lbf dry, "
               "29,500 lbf reheat, bypass 0.76; powers the F-15EX)",
               "https://en.wikipedia.org/wiki/General_Electric_F110")
F110_DATASHEET = ("GE Aerospace F110-GE-129 datasheet (29,000 lb class, bypass 0.76)",
                  "https://www.geaerospace.com/sites/default/files/datasheet-F110-GE-129.pdf")
F15E_WIKI = ("McDonnell Douglas F-15E Strike Eagle, specifications (Wikipedia): empty "
             "38,990 lb with CFTs, fuel 22,267 lb with CFTs, ceiling 60,000 ft, "
             "ferry range 2,100 nmi with CFTs and three drop tanks",
             "https://en.wikipedia.org/wiki/McDonnell_Douglas_F-15E_Strike_Eagle")
F15E_ACC = ("Air Combat Command F-15E fact sheet (F100-PW-220 or -229 engines)",
            "https://www.acc.af.mil/About-Us/Fact-Sheets/Display/Article/199184/f-15e-strike-eagle/")
F15EX_WIKI = ("Boeing F-15EX Eagle II, specifications (Wikipedia): F110-GE-129, empty "
              "40,000 lb with CFTs, fuel 13,550 lb internal / 35,500 lb with CFTs and "
              "three 600 gal tanks, ceiling 60,000 ft",
              "https://en.wikipedia.org/wiki/F-15EX")

B21_WIKI = ("Northrop Grumman B-21 Raider (Wikipedia): a subsonic stealth strategic bomber; "
            "no speed figure is published",
            "https://en.wikipedia.org/wiki/Northrop_Grumman_B-21_Raider")
B2_WIKI = ("Northrop B-2 Spirit, specifications (Wikipedia): maximum speed 550 kn / Mach 0.95, "
           "cruise 487 kn at 40,000 ft (Mach 0.85)",
           "https://en.wikipedia.org/wiki/Northrop_B-2_Spirit")

MALD_WIKI = ("ADM-160 MALD, specifications (Wikipedia): range 500 nmi (MALD), 486 nmi "
             "(MALD-J); ADM-160B about 920 km with loiter over the target, more than "
             "45 min at altitude",
             "https://en.wikipedia.org/wiki/ADM-160_MALD")

FLIGHT_DATA = {
    # 1 Jan 2027: the owner's "mald doesn't seem to have fuel".
    "usn_adm-160n_uav": {
        "set": {
            "RangeMeasurement": "ToDry",
        },
        "why": (
            "The decoy is a one-way store, but its file names no RangeMeasurement, so the "
            "beta game measures its 500 nmi as a crewed jet's range (SAC: five minutes at "
            "power before take-off, then a landing reserve of 5 % plus 20 minutes of "
            "loiter). The game's own range code then keeps 7.9 kg of its 45 kg as a "
            "reserve, takes 6.6 kg for a take-off it never makes, and stretches the flight "
            "to dry tanks to 1,255 km (678 nmi), which is the distance the MALD-N plugin "
            "lets it fly. ToDry (flown to dry tanks, no allowances) puts the reserve at 0 "
            "and the flight at the author's 500 nmi, the published MALD figure. The "
            "default game build does not read the key."),
        "sources": [MALD_WIKI],
    },
    # 25 Dec 2026: the B-21 that never joined the tanker in Long Way Home.
    "usaf_b-21_raider": {
        "set": {
            "MachLimit": "0.95",
            "MaxSpeedAtSeaLevel": "550",
            "SpeedAndRange_Cruise": "0.85,5000",
            "SpeedAndRange_Max": "0.95,0.8",
        },
        "why": (
            "The file makes the Raider supersonic (Mach 1.25, cruise at Mach 1.21, 695 kn "
            "at sea level) on two engines without reheat. The B-21 is subsonic; its figures "
            "are not published, so the B-2's stand in: 550 kn, Mach 0.95, cruise Mach 0.85 "
            "(an estimate, not a B-21 figure). It matters beyond the top speed: the game "
            "works out an aircraft's drag from these keys, and at Mach 1.21 on dry thrust it "
            "got so little that the bomber lost only 0.10 m/s2 at idle at 380 kn (the "
            "corrected figures give 0.59, a P-8A 0.63, a Super Hornet 1.4). It could not "
            "slow to a tanker's speed, overshot for 45 minutes in a play test and ran dry, "
            "holding the tanker's turn while others waited. Its 5,000 nmi range stays the "
            "author's."),
        "sources": [B21_WIKI, B2_WIKI],
    },
    "usaf_f-15e_SE": {
        "set": {
            "EmptyMass": "17690",
            "MaxFuel": "10100",
            "PerEngineMaxThrust": "79200",
            "PerEngineMaxAfterburnerThrust": "129700",
            "BypassRatio": "0.36",
            "CruiseAltitude": "37000",
            "Ceiling": "60000",
            "RatedRangeLoadout": "SEST_RatedRange",
        },
        "ferry": ("AirToAirLongRange", ["usaf_tank_610_f-15"]),
        "why": (
            "The file carries the early F100-PW-220 (64.9 kN dry / 105.7 kN reheat); "
            "today's F-15Es fly the F100-PW-229 (79.2 / 129.7 kN). Its 2,100 nmi range is "
            "the published FERRY range (conformal tanks plus three 610 gal drop tanks), "
            "but the game reads SpeedAndRange_Cruise as a clean internal-fuel range, and "
            "with no BypassRatio it solves one from the range: the 15 Dec Player.log "
            "shows it pinned at 1.5, the cap ('the range needs a bypass ratio past "
            "1.5'), so dry thrust fell away with speed and the Max step sat far below "
            "Afterburner. Fixed by the engine's own bypass ratio, the -229 thrust, the "
            "fuel with conformal tanks, and RatedRangeLoadout pointing at the three-tank "
            "fit the range was published with. CruiseAltitude was '????' (the game falls "
            "back to 37,000 ft; now written out) and Ceiling 65,000 ft against the "
            "published 60,000 ft. Cruise Mach and the sea-level and Mach limits stay as "
            "the author set them."),
        "sources": [F15E_WIKI, F15E_ACC, F100_PW_229],
    },
    "usaf_f-15ex_SEII": {
        "set": {
            "EmptyMass": "18140",
            "MaxFuel": "10600",
            "PerEngineMaxThrust": "76300",
            "PerEngineMaxAfterburnerThrust": "131200",
            "BypassRatio": "0.76",
            "CruiseAltitude": "37000",
            "Ceiling": "60000",
            "RatedRangeLoadout": "SEST_RatedRange",
            "SpeedAndRange_Cruise": "0.95,2100",
        },
        "ferry": ("AAMT120Tanks", ["usaf_tank_610_f-15"]),
        "why": (
            "The upstream F-15SE file this Eagle II is built on carries the F-15E's early "
            "F100-PW-220 figures; the F-15EX flies the GE F110-GE-129 (76.3 kN dry / "
            "131.2 kN reheat, bypass 0.76). Empty mass and fuel are the published "
            "figures with conformal tanks (fuel: 35,500 lb with CFTs and three 600 gal "
            "tanks, less the tanks at 6.7 lb/gal, = about 23,400 lb). No ferry range is "
            "published for the EX, so the F-15E's 2,100 nmi with CFTs and three tanks "
            "is used with the three-tank fit, as on the F-15E; the 1,200 nmi it carried "
            "was an internal-fuel guess the game had to meet by bending the engine. "
            "Ceiling 60,000 ft (was 65,000); CruiseAltitude written out (was '????')."),
        "sources": [F15EX_WIKI, F110_GE_129, F110_DATASHEET, F15E_WIKI],
    },
}

STORMBREAKER = ("Military.com, 15 Oct 2020: Air Force OKs StormBreaker (GBU-53/B) for "
                "F-15E operations",
                "https://365.military.com/daily-news/2020/10/15/air-force-oks-new-stormbreaker-bomb-f-15-strike-eagle-operations.html")
STORMBREAKER_DN = ("Defense News, 28 Dec 2021: first operational unit drops StormBreaker "
                   "from the F-15E",
                   "https://www.defensenews.com/air/2021/12/28/us-air-force-squadron-becomes-first-operational-unit-to-drop-stormbreaker-bomb/")
F15E_AGM158 = ("The Aviationist, 18 Jul 2025: 366th FW F-15Es return from the Middle East "
               "with AGM-158 (JASSM) mission markings",
               "https://theaviationist.com/2025/07/18/f-15e-366th-fw-markings/")
F15E_AFA = ("Air & Space Forces Magazine, F-15E: AIM-9 / AIM-120, SDB, JDAM, JASSM",
            "https://www.airandspaceforces.com/weapons-platforms/f-15e/")
P8_NAVY = ("US Navy fact file, P-8A Poseidon: torpedoes, cruise missiles, sonobuoys",
           "https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2166300/p-8a-poseidonmultimission-maritime-aircraft-mma/")
P8_TWZ = ("The War Zone: the P-8A's internal bay (Mk 54) and wing stations (Harpoon, "
          "HAAWC)",
          "https://www.twz.com/32071/navy-to-greatly-expand-p-8-poseidons-mission-with-new-missiles-mines-bombs-and-decoys")

MALDN_NAVY = ("Raytheon, 23 Dec 2019: US Navy awards the MALD-N contract (the Navy's "
              "networked Miniature Air-Launched Decoy for the F/A-18E/F)",
              "https://raytheon.mediaroom.com/2019-12-23-US-Navy-awards-Raytheon-112-million-Miniature-Air-Launched-Decoy-contract")
MALDN_GS = ("GlobalSecurity, MALD-N: Navy LRIP from 2020, initial operational capability "
            "on the F/A-18 planned for 2022",
            "https://www.globalsecurity.org/military/systems/aircraft/systems/mald-n.htm")

MODERN_AAM = {"dts_aim-120c_w": "dts_aim-120d-3_w", "dts_aim-120c": "dts_aim-120d-3",
              "dts_aim-9m": "dts_aim-9x", "usn_aim-9l": "dts_aim-9x",
              "usn_aim-7m": "dts_aim-120d-3"}

AC130J_AFSOC = ("AFSOC fact sheet, AC-130J Ghostrider (read through search results, 27 Dec 2026)",
                "https://www.afsoc.af.mil/About-Us/Fact-Sheets/Display/Article/2547234/ac-130j-ghostrider/")
MIG29SMT_AT = ("MiG-29SMT (Airforce Technology): two Kh-31A or two Kh-31P, or four KAB-500Kr",
               "https://www.airforce-technology.com/?p=12692")
MIG29UPG_AIN = ("First three upgraded MiG-29UPGs delivered to India (AIN, 21 December 2012): "
                "Kh-29T/L, Kh-31A/P and Kh-35",
                "https://www.ainonline.com/aviation-news/defense/2012-12-21/first-three-upgraded-mig-29upgs-delivered-india")
QADER_WIKI = ("Qader (missile) (Wikipedia): 200 km, developed from the Noor",
              "https://en.wikipedia.org/wiki/Qader_(missile)")
QADER_F4 = ("Uskowi on Iran, September 2013: the air-launched Qader shown with an F-4E",
            "https://www.uskowioniran.com/2013/09/")

LOADOUTS = [
    # ---- USAF F-15E Strike Eagle (3553116604) - its 12 fits stop at AIM-7M, AIM-9L
    # ---- and AIM-120C; today's jet carries these.
    dict(aircraft="usaf_f-15e_SE", key="MNO_F15E_AA", name="AA 120D-3 / 9X",
         base="AirToAirIntercept", swap=MODERN_AAM, year=2023,
         why="The AirToAirIntercept fit with today's AIM-120D-3 and AIM-9X.",
         sources=[F15E_AFA]),
    dict(aircraft="usaf_f-15e_SE", key="MNO_F15E_AALong", name="AA 120D-3 / 9X 3 tanks",
         base="AirToAirLongRange", swap=MODERN_AAM, year=2023,
         why="The three-tank AirToAirLongRange fit with AIM-120D-3 for the AIM-7M and "
             "AIM-9X for the AIM-9L, on the same fuselage and wing stations.",
         sources=[F15E_AFA]),
    dict(aircraft="usaf_f-15e_SE", key="MNO_F15E_SDB", name="Strike SDB×16 / 120D-3",
         base="StrikeSDB", swap=MODERN_AAM, year=2023,
         why="Sixteen GBU-39 Small Diameter Bombs with modern self-escort missiles.",
         sources=[F15E_AFA]),
    dict(aircraft="usaf_f-15e_SE", key="MNO_F15E_StormBreaker", name="Strike GBU-53×16",
         base="StrikeSDB", swap=dict(MODERN_AAM, **{"dts_gbu-39_quad": "dts_gbu-53_quad"}),
         year=2020,
         why="StormBreaker (GBU-53/B, SDB II) on the same BRU-61 racks as the SDB: "
             "fielded on the F-15E first, cleared for operations in October 2020.",
         sources=[STORMBREAKER, STORMBREAKER_DN]),
    dict(aircraft="usaf_f-15e_SE", key="MNO_F15E_JDAM", name="Strike GBU-31×4 / 120D-3",
         base="StrikeJDAM2", swap=MODERN_AAM, year=2023,
         why="Four 2,000 lb GBU-31 JDAM with AIM-120D-3 and AIM-9X.",
         sources=[F15E_AFA]),
    dict(aircraft="usaf_f-15e_SE", key="MNO_F15E_JASSM", name="Strike JASSM-ER×2",
         base="Strike130", swap=dict(MODERN_AAM, **{"dts_agm-130": "dts_agm-158b-2"}),
         set={(1, 1): "dts_aim-120d-3_w|120", (1, 2): "dts_aim-120d-3_w|120"},
         year=2021,
         why="JASSM-ER on the two chin stations that carry the heavier AGM-130 (the "
             "F-15E carries JASSM operationally), plus a pair of AIM-120D-3 on the "
             "fuselage stations the other fits use for them.",
         sources=[F15E_AGM158, F15E_AFA]),
    # ---- US Navy P-8A Poseidon (SEST Allied Fixes; used across the campaigns) -
    # ---- two fits, HAAWC ASW and four Harpoons, and nothing between.
    dict(aircraft="usn_p8", key="MNO_P8_ASWMk54", name="ASW Mk 54×5",
         base="ASW", swap={"usn_haawc_p8": "usn_mk54_air"}, retype=True,
         why="The standard internal-bay load: five Mk 54 lightweight torpedoes "
             "dropped from low level, with the same sonobuoy fit.",
         sources=[P8_NAVY, P8_TWZ]),
    dict(aircraft="usn_p8", key="MNO_P8_Patrol", name="Patrol Harpoon×4 / Mk 54×5",
         base="ASW", swap={"usn_haawc_p8": "usn_mk54_air"}, retype=True,
         set={(2, 1): "usn_agm-84n", (2, 2): "usn_agm-84n",
              (2, 3): "usn_agm-84n", (2, 4): "usn_agm-84n"},
         keys={(1, "SubModelsToHide"): None},
         why="The usual armed patrol: four Harpoon Block II+ on the wing stations "
             "(where the AntiShip fit hangs them) and five Mk 54 in the bay, with "
             "sonobuoys. The ASW fit hides the wing pylons; this one needs them.",
         sources=[P8_NAVY, P8_TWZ]),
    # ---- US Navy Super Hornets (U.S. Navy 2027 airframe, SEST forks) - ADM-160N
    # ---- AC-130J: the author's one fit hangs eight Hellfires under the wings.
    dict(aircraft="usaf_ac-130j", key="MNO_AC130J_SDB", name="Strike GBU-39×8 / AGM-176×10",
         base="Default", swap={"usa_agm-114k": "usn_gbu-39"}, heavy=True, year=2017,
         why="In service: the Small Diameter Bomb is one of the Ghostrider's standard weapons. Eight "
             "go where the author hangs the Hellfires, one BRU-61 rack of four under each wing.",
         sources=[AC130J_AFSOC]),
    # ---- MALD-N (3855256787, a required item since 17 Dec 2026). The mod's own
    # ---- two fits name US Naval Aviation's stations, which this airframe does not
    # ---- have, so they stay hidden; these put the MALD-N where this airframe's
    # ---- MH_SEAD2 already hangs the ADM-160B. Its plugin turns each into a decoy.
    dict(aircraft="usn_fa-18e", key="MNO_FA18E_MALDN", name="Decoy MALD-N×2 / 120D-3",
         base="MH_SEAD2", swap={"usn_adm-160b": "usn_adm-160n"}, year=2023,
         why="The Navy's networked MALD-N in place of the Air Force ADM-160B on the same stations, with two AIM-120D-3 and two tanks.",
         sources=[MALDN_NAVY, MALDN_GS]),
    dict(aircraft="usn_fa-18e_blk3", key="MNO_FA18E3_MALDN", name="Decoy MALD-N×2 / 120D-3",
         base="MH_SEAD2", swap={"usn_adm-160b": "usn_adm-160n"}, year=2023,
         why="The Navy's networked MALD-N in place of the Air Force ADM-160B on the same stations, with two AIM-120D-3 and two tanks.",
         sources=[MALDN_NAVY, MALDN_GS]),
    dict(aircraft="usn_fa-18f", key="MNO_FA18F_MALDN", name="Decoy MALD-N×2 / 120D-3",
         base="MH_SEAD2", swap={"usn_adm-160b": "usn_adm-160n"}, year=2023,
         why="The Navy's networked MALD-N in place of the Air Force ADM-160B on the same stations, with two AIM-120D-3 and two tanks.",
         sources=[MALDN_NAVY, MALDN_GS]),
    dict(aircraft="usn_fa-18f_blk3", key="MNO_FA18F3_MALDN", name="Decoy MALD-N×2 / 120D-3",
         base="MH_SEAD2", swap={"usn_adm-160b": "usn_adm-160n"}, year=2023,
         why="The Navy's networked MALD-N in place of the Air Force ADM-160B on the same stations, with two AIM-120D-3 and two tanks.",
         sources=[MALDN_NAVY, MALDN_GS]),
    dict(aircraft="usn_fa-18f_blk3c", key="MNO_FA18F3C_MALDN", name="SEAD MALD-N×2 / AGM-88G×4",
         base="MH_SEAD2", swap={"usn_adm-160b": "usn_adm-160n"}, year=2023,
         why="The Navy's networked MALD-N in place of the Air Force ADM-160B on the same stations, ahead of four AGM-88G AARGM-ER, with AIM-9X, AIM-120D-3 and a tank.",
         sources=[MALDN_NAVY, MALDN_GS]),
    # ---- MiG-29SMT (Russia) and, through own_aircraft.py's alias, India's MiG-29UPG:
    # ---- the author's Precision fit is four plain FAB-500s and its anti-radar fit is not
    # ---- on the list. The KH-29 rack (5 cm lower than the Kh-35's own on this mod's
    # ---- MiG-29M) and the FAB-500 rack (1.5 cm lower than the KAB's) are used as they are.
    dict(aircraft="wp_mig-29smt_918", key="MNO_SMT_Kh31A", name="Anti-Ship Kh-31A×2 / R-77×2",
         base="SEAD", swap={"wp_as-17a": "su_as-17"},
         set={(1, 3): "wp_aa-12|R-77", (1, 4): "wp_aa-12|R-77"},
         why="In service. Two supersonic Kh-31A anti-ship missiles on the inner stations, with two "
             "R-77, two R-73 and the centreline tank.",
         sources=[MIG29SMT_AT, MIG29UPG_AIN]),
    dict(aircraft="wp_mig-29smt_918", key="MNO_SMT_Kh31P", name="SEAD Kh-31P×2 / R-77×2",
         base="SEAD", swap={"wp_as-17a": "su_as-17a"},
         set={(1, 3): "wp_aa-12|R-77", (1, 4): "wp_aa-12|R-77"},
         why="In service. Two Kh-31P anti-radar missiles, with two R-77, two R-73 and the centreline tank.",
         sources=[MIG29SMT_AT, MIG29UPG_AIN]),
    dict(aircraft="wp_mig-29smt_918", key="MNO_SMT_Kh35", name="Anti-Ship Kh-35×4",
         base="AntiShip", swap={"wp_as-14b": "su_as-20"},
         why="In service on India's MiG-29UPG, plausible what-if on the Russian SMT: four subsonic "
             "Kh-35 sea-skimmers with two R-73 and the centreline tank.",
         sources=[MIG29UPG_AIN]),
    dict(aircraft="wp_mig-29smt_918", key="MNO_SMT_KAB500", name="Precision KAB-500Kr×4",
         base="StrikePrecision", swap={"wp_fab-500": "wp_kab-500kr"}, retype=True,
         why="In service. Four TV-guided KAB-500Kr bombs in place of the author's four unguided FAB-500s.",
         sources=[MIG29SMT_AT]),
    # ---- Iran's F-4E, which had no weapon against ships.
    dict(aircraft="iriaf_f-4e", key="MNO_F4E_Qader", name="Anti-Ship Qader×2", year=2013,
         base="StrikePrecision", swap={"usaf_gbu-2": "mno_qader"}, retype=True,
         set={(1, 6): "usaf_alq-119|ALQ119"},
         why="In service. Two Qader anti-ship missiles on the inboard pylons, where the author hangs the "
             "GBU-2, with a jammer pod for the laser pod, two AIM-7E and two wing tanks.",
         sources=[QADER_WIKI, QADER_F4]),
] + LOADOUTS_EUROPE

# Fits kept in files of their own: one per region, one for the F-47.
from review_pacific import LOADOUTS as PACIFIC_LOADOUTS, UNIT_KEYS as PACIFIC_KEYS  # noqa: E402
import review_f47  # noqa: E402

LOADOUTS += PACIFIC_LOADOUTS + review_f47.LOADOUTS
UNIT_KEYS = {**PACIFIC_KEYS, **review_f47.UNIT_KEYS}
FLIGHT_DATA |= review_f47.FLIGHT_DATA
DESCRIPTIONS, FILES = review_f47.DESCRIPTIONS, review_f47.FILES

# The loadout that leads a unit's list. Dynamic Campaign Mod sends a maritime patrol aircraft out
# with its "Recon" loadout and, if it has none, with the first one listed.
_PATROL = ("Dynamic Campaign Mod gives a patrol aircraft without a Recon loadout the first one "
           "listed, and this file lists Empty first, so its patrols flew without torpedoes or sonobuoys.")
FIRST_LOADOUT = {"usn_p-8a": ("ASW", _PATROL), "usn_p8_2027": ("ASW", _PATROL)}
