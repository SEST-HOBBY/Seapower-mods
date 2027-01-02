#!/usr/bin/env python3
"""The troops GCO's amphibious ships carry, and its airlift transports.

A player reported on 27 December 2026 that no amphibious ship lands troops and
no airlift can be ordered. Both were GCO's own data.

TROOPS. In Dynamic Campaign Mod (DCM 1.0.7) a ship lands troops only when
`ground.lift` gives its class a number of battalions; without one its group is
refused every invasion. GCO listed the Wasp and the Type 071 and nothing else.
LIFT gives every amphibious class of the campaign its battalions:

- a class DCM's own campaigns list has their number (DCM below);
- any other has 3 from about 1,500 troops, 2 from about 400, else 1, by the
  published troop capacity named beside it (Wikipedia, 27 December 2026;
  "about" is from memory, not looked up). That is the scale of DCM's own
  numbers for Western ships (Tarawa 3, Austin 2, Newport 1).

NO_TROOPS lists the ships whose unit file or id says "landing" and that carry
less than a battalion or are something else. A class in neither list stops the
build, so a new amphibious ship cannot go in without its troops.

DCM's computer admirals send landings too, with the class that wastes least
room of all in the buy list. So that they do not sail museum ships,
beta-feature-parity/runtime/WorldLift.cs keeps them to the classes GCO's navies
have in service (the campaign's own forces).

RANK. modern_world.py opens the buy list by price, which kept every American
landing ship back until theatre commander: nobody below could take a port with
his own navy's ships. STAGES opens the smaller ones at once, the larger docks
one stage and the big decks two stages later; a ship that was open earlier
stays so. That a Career's commander of one task force is shown them at all is
WorldLift.cs's part (owner, 2 January 2027: "Doesn't appear to be any landing
ship in the shipyard I can buy").

TRANSPORTS. `convoys.airlifts` names one transport aircraft per nation: the
first of FLEETS, in which a nation has the types it would really send (owner, 2
January 2027: no commercial craft and no C-17 among them). A depot's transports
come in pairs, each of the next type; that and LOADS, the tonnes each carries
where DCM knows only 15 t, are runtime/AirliftTypes.cs and WorldAirlifters.cs, and
tools/tests/test_landings_airlift.py compares the two. FLIGHTS is how many
flights of four an air station that is a depot keeps: DCM 1.0.7 reads a depot's
`airlifts` as that, and GCO's 10 meant 40 aircraft. Which airfield a depot's
transports use is WorldLift.cs's part.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration" / "campaign"))
import build_pack as bp  # noqa: E402

DCM = "Dynamic Campaign Mod's own campaigns"
LIFT = {
    # Afloat in GCO on the first day.
    "usn_lhd_wasp": (3, "1,687 troops"),
    "plan_lpd_type_071": (2, "600 to 800 troops"),
    "wp_bdk_ropucha": (2, DCM),
    "ae_lhd_juan_carlos": (2, "913 troops"),
    "ae_lpd_galicia": (2, "about 600 troops"),
    "bra_lph_Atlantico": (2, "830 troops"),
    "fr_lhd_mistral": (2, "450 troops, 900 for a short voyage"),
    "hn_lst_jason": (1, "350 troops"),
    "phl_lpd_tarlac": (2, "500 troops"),
    "ran_lhd_canberra_late": (2, "about 1,000 troops"),
    # The Shipyard's.
    "usn_lhd_wasp_early": (3, "as the Wasp"),
    "usn_lha_tarawa": (3, DCM),
    "usn_lha_tarawa_2014": (3, "as the Tarawa"),
    "usn_lha_tarawa_refit": (3, "as the Tarawa"),
    "usn_lha_tarawa_y2k": (3, "as the Tarawa"),
    "usn_lha_tripoli": (3, "1,687 troops"),
    "usn_lpd_austin": (2, DCM),
    "usn_lka_charleston": (1, DCM),
    "usn_lst_newport": (1, DCM),
    "rn_lpd_fearless": (2, DCM),
    "rn_lph_ocean": (2, "830 troops"),
    "rn_lph_ocean_09": (2, "as the Ocean"),
    "rn_lph_ocean_asw": (2, "as the Ocean"),
    "rn_lph_ocean_asw_00": (2, "as the Ocean"),
    "rn_lph_ocean_asw_13": (2, "as the Ocean"),
    "rn_lsl_roundtable": (1, DCM),
    "ae_lpa_castilla": (3, "about 1,600 troops (Paul Revere class)"),
    "ae_lsd_galicia": (1, "a dock ship for craft and cargo (Casa Grande class)"),
    "ae_lst_hernan_cortes": (1, "as the Newport"),
    "bra_lst_newport": (1, "as the Newport"),
    "ita_lhd_trieste": (2, "604 troops, 1,064 for a short voyage"),
    "ita_lhd_trieste_saam16": (2, "as the Trieste"),
    "ita_lhd_trieste_saam32": (2, "as the Trieste"),
    "jmsdf_lst_osumi": (1, "330 troops"),
    "ran_lhd_canberra": (2, "as the late Canberra"),
    "ran_lhd-cv_canberra": (2, "as the late Canberra"),
    "ran_lhd-cv_canberra_late": (2, "as the late Canberra"),
    "ran_lsd_choules": (2, "356 troops, 700 for a short voyage"),
    "ran_lsh_tobruk": (1, "300 troops, 520 for a short voyage"),
    "ko_lph-6111": (2, "720 troops"),
    "ko_lph-6112": (2, "720 troops"),
    "hn_acv_ithaki": (1, "three tanks or a few hundred troops (Zubr class)"),
    "tha_lst_sichang": (1, "about 350 troops"),
    "plan_lst_yukan": (2, DCM),
    "wp_bdk_alligator": (2, DCM),
    "wp_bdk_ivan_rogov": (2, DCM),
    "wp_bdk_ivan_rogov90s": (2, "as the Ivan Rogov"),
    "wp_bdk_ivan_rogov_90": (2, "as the Ivan Rogov"),
    "rfn_lha_11780": (2, "about 1,000 troops as designed"),
    # Euromod Modern Dutch Navy's two dock ships (its update of 30 Dec 2026).
    "rnn_lpd_rotterdam": (2, "595 marines"),
    "rnn_lpd_rotterdam_old": (2, "as the Rotterdam"),
    "rnn_lpd_johan": (2, "555 marines"),
    "rnn_lpd_johan_old": (2, "as the Johan de Witt"),
    # Republic of China Armed Forces (31 Dec 2026).
    "roc_lpd_yushan": (2, "673 troops"),
    "roc_lpd_hsuhai_class": (1, "about 370 troops (Anchorage class)"),
    "roc_lst_chungho_class": (1, "as the Newport"),
    # The amphibious ships of the mods added on 31 Dec 2026.
    "usn_lpd_san_antonio": (2, "about 700 troops, 800 for a short voyage"),
    "usn_lpd_san_antonio_lpd17": (2, "as the San Antonio"),
    "usn_lsd_whidbey_island": (2, "about 400 troops, 500 for a short voyage"),
    "usn_esb_puller": (1, "an afloat base: about 250 embarked troops"),
    # The same class by General Consensus (2 Jan 2027).
    "usn_esb_williams": (1, "as the Puller"),
    "usn_mv_ocean_trader": (1, "about 200 special forces"),
    "rfa_bay": (2, "356 troops, 700 for a short voyage"),
    "rn_mrss": (2, "a design study; taken as the Bay class"),
    "rn_lhd": (2, "a what-if ship; taken as the Ocean"),
}

_CRAFT = "a landing craft: less than a battalion"
_CARRIER = "a carrier with its air group aboard"
_SUPPLY = "a supply ship"
NO_TROOPS = {
    **{f"fr_{craft}_{load}": _CRAFT for craft in ("edar", "edas")
       for load in ("afv-ifv", "apc", "artillery", "empty", "tank", "vl")},
    "rn_lc_lcvp": _CRAFT, "usn_lc_lcvp": _CRAFT, "usn_lc_lcm8": _CRAFT,
    "ae_lsm_lsm1": _CRAFT, "ran_lsm_lsm1": _CRAFT, "usn_lsm_lsm1": _CRAFT,
    "mm_lha_garibaldi": _CARRIER, "mm_lha_garibaldi_91": _CARRIER, "mm_lha_garibaldi_94": _CARRIER,
    "plan_lha_type1143e": _CARRIER, "ran_cv_centaur_84": _CARRIER, "ran_cv_invincible": _CARRIER,
    "rn_cv_centaur": _CARRIER, "rn_cv_invincible_refit": _CARRIER, "rn_cv_invincible_refit_late": _CARRIER,
    "rn_cvs_invincible": _CARRIER,
    "ir_aor_delvar": _SUPPLY, "tha_aor_chula": _SUPPLY, "wp_pb_don": _SUPPLY,
}

C17, C130, IL76 = "usaf_c-17a", "usmc_kc-130t", "wp_il-76md"
CARGOLUX, KALITTA = "civ_b747_8f_cargolux", "civ_b777_300ersf_kalitta"
# The nation's transports, first the military type. Not in the collection, so not
# here: the C-5M, Japan's C-2 (only its jammer, the EC-2), the KC-390, the An-124
# NATO charters, and a C-17 in any paint but the US Air Force's.
FLEETS = {
    # The eight air forces with C-17s (Boeing, "C-17 Globemaster III"): US, UK,
    # Australia, Canada, India, Qatar, the Emirates, Kuwait. Kuwait has two and
    # flies its Hercules more. Twelve nations share three more at Papa, Hungary
    # (Strategic Airlift Capability); those of GCO are the Netherlands, Norway,
    # Poland and Sweden. Own-built by own_aircraft.py: the collection's two C-17As
    # are missile carriers, and DCM takes a whole transport type into the airlift.
    # Atlas Air flies for the US Civil Reserve Air Fleet.
    "US": (C17, "civ_b747_8f_atlas_air", KALITTA),
    "UK": (C17, "uk_a400m_airdroop-para"),
    **{n: (C17, C130) for n in ("Australia", "Canada", "India", "Qatar", "UAE")},
    **{n: (C130, C17) for n in ("Kuwait", "Netherlands", "Norway", "Poland", "Sweden")},
    # Cargolux (Luxembourg, and its Italian arm) is Europe's 747-8F operator.
    "Belgium": ("bel_a400m_airdroop-para", CARGOLUX),
    "Denmark": (C130, CARGOLUX), "Italy": (C130, CARGOLUX),
    # Airliners a government can call on: the flag carrier's largest in the
    # collection. They bring people and belly freight (LOADS).
    "Germany": ("ger_a400m_airdroop-para", "civ_b747_8i_lufthansa"),
    "Turkey": ("tur_a400m_airdroop-para", "civ_a330_200_turkish"),
    "Japan": (C130, "civ_b777_300er_ana"),
    "South_Korea": (C130, "civ_b747_8i_korean_air"),
    "RoC": (C130, "civ_b747_400_china_airlines"),
    "Singapore": (C130, "civ_b777_300er_singapore"),
    "China": ("plaaf_y-20a", "civ_b747_400_air_china"),
    # Mahan Air is known for flying the Revolutionary Guards' people and goods.
    "Iran": ("ir_il-76md", "civ_a340_600_mahan_air"),
    # Russia's civil Il-76s, and Air Koryo's, the only ones North Korea has.
    "Russia": (IL76, "civ_il-76td"), "North_Korea": (IL76, "civ_il-76td"),
    "France": ("fr_a400m_airdroop-para",), "Spain": ("spa_a400m_airdroop-para",),
    "Indonesia": ("ind_a400m_airdroop-para", C130),
    # Greece's own C-130H, of 356 Mira (Modern Hellenic Air Force).
    "Greece": ("haf_c-130h",),
    # The Navy reserve's logistics squadrons fly this one, and these a C-130. Not
    # the KC-130J: GCO's are tankers ("tankers" in campaign.json), and DCM would
    # take them into the airlift.
    **{n: (C130,) for n in ("Brazil", "Chile", "Egypt", "Israel", "NewZealand", "Philippines", "Saudi", "Thailand")},
    **{n: ("usaf_c-130",) for n in ("Morocco", "Nigeria", "Kenya", "South_Africa")},
    # Pakistan and Algeria fly the Il-76 family. Vietnam's An-26s are not in the
    # collection; the Il-76 is the nearest Soviet type.
    **{n: (IL76,) for n in ("Pakistan", "Vietnam", "Algeria")},
}
TRANSPORTS = {nation: fleet[0] for nation, fleet in FLEETS.items()}
# Tonnes on a mission. A cargo aircraft: three quarters of the most it can lift,
# as DCM's own C-141B has it (30 t); DCM's 15 t is that for a C-130. An airliner:
# half, with no main deck for pallets. The most, in tonnes, from Wikipedia's
# articles on each type, 2 January 2027; "about" is MNO's own estimate.
LOADS = {
    C17: (58, "77.5"),
    **{f"{n}_a400m_airdroop-para": (28, "37") for n in ("bel", "fr", "ger", "ind", "spa", "tur", "uk")},
    "plaaf_y-20a": (50, "66"),
    IL76: (36, "48"), "ir_il-76md": (36, "48"), "civ_il-76td": (36, "50, taken as the MD"),
    "civ_b747_8f_atlas_air": (100, "132.6"), CARGOLUX: (100, "132.6"),
    KALITTA: (76, "101.6"),
    "civ_b747_8i_lufthansa": (38, "76.1"), "civ_b747_8i_korean_air": (38, "76.1"),
    "civ_b747_400_air_china": (35, "about 70"), "civ_b747_400_china_airlines": (35, "about 70"),
    "civ_b777_300er_ana": (35, "about 70"), "civ_b777_300er_singapore": (35, "about 70"),
    "civ_a340_600_mahan_air": (33, "about 66"),
    "civ_a330_200_turkish": (25, "49.4"),
}
# The ships that carry a nation's divisions (runtime/WorldSealift.cs): roll-on
# ships, where a supply convoy has bulk carriers and tankers. "" is everybody else.
SEALIFT = {
    # The Navy's fast sealift ships and the vehicle ships it charters. Its large
    # roll-on ships (Bob Hope, Watson) are not in the collection, nor Britain's Point class.
    "US": ("usn_takr_algol", "civ_ms_roro_c", "civ_ms_roro_a"),
    "Australia": ("ran_ms_roro_a",),
    "Japan": ("civ_ms_car_carrier_a", "civ_ms_roro_ferry"),
    "Norway": ("civ_ms_car_carrier_a", "civ_ms_roro_a"),
    "Sweden": ("civ_ms_roro_ferry", "civ_ms_car_carrier_a"),
    "UK": ("civ_ms_roro_a", "civ_ms_roro_ferry"),
    # China's navy exercises with its civil ferries and vehicle carriers.
    "China": ("civ_xinghai_ferry_179_red", "civ_aster_vehicle_220_red"),
    "Russia": ("civ_ms_roro_a", "civ_ms_roro_b"),
    "": ("civ_ms_roro_a", "civ_ms_car_carrier_a", "civ_ms_roro_ferry"),
}
# What one is worth in the campaign, as its other transports. The builder values
# military units only; an airliner's figure (4) is a passing civil flight's.
TRANSPORT_VALUE = 46
FLIGHTS = 2
# What a landing ship costs at most, and the stage of the buy list she opens at.
STAGES = ((400, 0), (520, 1), (float("inf"), 2))

AMPHIBIOUS_ID = re.compile(r"_(lhd|lha|lpd|lsd|lst|lph|lsl|lsh|lpa|lka|lsm|acv|bdk)([_\-]|$)", re.I)
UNIT = re.compile(r"\S+")


def says_landing(uid):
    """True when a ship's id or its [AI] Role says it is an amphibious ship."""
    if AMPHIBIOUS_ID.search(uid):
        return True
    path = bp.winning(f"vessels/{uid}.ini")
    role = path and re.search(r"(?ims)^\s*\[AI\].*?^\s*Role\s*=\s*([^\r\n;#/]*)", bp.read(path))
    return bool(role) and "landing" in role[1].lower()


def ships(campaign):
    """Every ship class a side of the campaign has afloat or can buy."""
    return ({UNIT.match(u)[0] for f in campaign["forces"] if f["type"] == "Surface" for u in f["units"]}
            | {c["unit"] for c in campaign["catalogue"] if not c.get("aircraft") and not c.get("ground")})


def check(campaign):
    """Stops the build when the lists above no longer fit the campaign."""
    mine = ships(campaign)
    unknown = sorted(u for u in mine if says_landing(u) and u not in LIFT and u not in NO_TROOPS)
    if unknown:
        raise ValueError(f"landings_airlift: give these amphibious ships their troops, or say why they have none: {unknown}")
    gone = sorted((set(LIFT) | set(NO_TROOPS)) - mine)
    if gone:
        raise ValueError(f"landings_airlift lists ships the campaign no longer has: {gone}")
    airlifts = campaign["convoys"]["airlifts"]
    missing = sorted(set(TRANSPORTS) - set(airlifts))
    if missing:
        raise ValueError(f"landings_airlift.TRANSPORTS names no nation of the campaign: {missing}")
    unlisted = sorted(set(airlifts) - set(FLEETS))
    if unlisted:
        raise ValueError(f"landings_airlift.FLEETS: give these nations their transports: {unlisted}")
    flown = {u for fleet in FLEETS.values() for u in fleet}
    absent = sorted(u for u in flown if bp.winning(f"aircraft/{u}.ini") is None)
    if absent:
        raise ValueError(f"landings_airlift.FLEETS: no mod has these aircraft any more: {absent}")
    absent = sorted({u for fleet in SEALIFT.values() for u in fleet if bp.winning(f"vessels/{u}.ini") is None})
    if absent:
        raise ValueError(f"landings_airlift.SEALIFT: no mod has these ships any more: {absent}")
    tankers = sorted(flown & set(campaign["tankers"]))
    if tankers:
        raise ValueError(f"landings_airlift: DCM would take these tanker squadrons into the airlift: {tankers}")


def write(campaign):
    campaign["ground"]["lift"] = {u: LIFT[u][0] for u in LIFT}
    campaign["convoys"]["airlifts"].update(TRANSPORTS)
    for unit in sorted({u for fleet in FLEETS.values() for u in fleet} - set(campaign["values"])):
        campaign["values"][unit] = TRANSPORT_VALUE
    for row in campaign["catalogue"]:
        if row["unit"] in LIFT and not row.get("aircraft") and not row.get("ground"):
            price = campaign["values"][row["unit"]]
            row["tier"] = min(row["tier"], next(stage for most, stage in STAGES if price <= most))
    for base in campaign["bases"]:
        if base.get("airlifts"):
            base["airlifts"] = FLIGHTS
    return campaign


def apply(campaign):
    check(campaign)
    return write(campaign)
