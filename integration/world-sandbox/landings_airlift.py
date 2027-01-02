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

TRANSPORTS. `convoys.airlifts` names one transport aircraft per nation. GCO
used its side's leading nation's for almost everyone, which gave Iran and North
Korea Chinese Y-20s. TRANSPORTS names the nation's own where the collection has
one, or the nearest type. FLIGHTS is how many flights of four an air station that is a depot keeps:
DCM 1.0.7 reads a depot's `airlifts` as that, and GCO's 10 meant 40 aircraft.
Which airfield a depot's transports use is WorldLift.cs's part.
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

TRANSPORTS = {
    "France": "fr_a400m_airdroop-para", "Germany": "ger_a400m_airdroop-para",
    "Spain": "spa_a400m_airdroop-para", "Belgium": "bel_a400m_airdroop-para",
    "Turkey": "tur_a400m_airdroop-para", "Indonesia": "ind_a400m_airdroop-para",
    "Iran": "ir_il-76md",
    # Greece's own C-130H, of 356 Mira (Modern Hellenic Air Force, 27 Dec 2026).
    "Greece": "haf_c-130h",
    # The Navy reserve's logistics squadrons fly it, and most allies a C-130.
    # Not the KC-130J: DCM takes every squadron of a transport type into the
    # airlift, and GCO's KC-130Js are tankers ("tankers" in campaign.json).
    **{n: "usmc_kc-130t" for n in (
        "US", "Australia", "Brazil", "Canada", "Chile", "Denmark", "Egypt", "India", "Israel", "Italy",
        "Japan", "Kuwait", "Netherlands", "NewZealand", "Norway", "Philippines", "Poland", "Qatar", "RoC", "Saudi",
        "Singapore", "South_Korea", "Sweden", "Thailand", "UAE")},
    # North Korea and Pakistan fly the Il-76 family. Vietnam's An-26s are not in
    # the collection; the Il-76 is the nearest Soviet type.
    "North_Korea": "wp_il-76md", "Pakistan": "wp_il-76md", "Vietnam": "wp_il-76md",
}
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
    tankers = sorted(set({**airlifts, **TRANSPORTS}.values()) & set(campaign["tankers"]))
    if tankers:
        raise ValueError(f"landings_airlift: DCM would take these tanker squadrons into the airlift: {tankers}")


def write(campaign):
    campaign["ground"]["lift"] = {u: LIFT[u][0] for u in LIFT}
    campaign["convoys"]["airlifts"].update(TRANSPORTS)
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
