"""Tanker data for SEST Aerial Refuelling: what each modern tanker offers, from where, at what rate.

Each entry turns into `#!extend` keys through `rows(unit, e)`, where `e` is the
unit as the game assembles it without this pack (common/effective_ini.py).
Positions are read from the unit's own submodels wherever the model has one
(a pod, a stowed basket, a boom hinge), so a stub follows the author if they
move a part; the few points no submodel carries were measured from the OBJ
models in the Workshop folders on 19 Dec 2026 and are written out below.

Model-local units: 1 unit = 67.2 m (27.559496 units per nautical mile, the
game's world scale); x is right, y up, z forward.

A row is (section, key, value, why, source). Section "@supply" means the
section(s) holding the tanker's RefuelSystem supply block; "@tanker" means the
[AerialRefueling...] section(s) that list TankerSystems (or [AerialRefueling]
when none does yet). The builder resolves both.
"""
import math
import re

M = 1 / 67.2  # model units per metre

# ---- sources -------------------------------------------------------------
GAME = "Sea Power 0.9.3 build 261216b (decompiled Seapower-Scripts.dll and stock aircraft files)"
STOCK_KC10 = "stock usaf_kc-10.ini, Sea Power 0.9.3 build 261216b"
OBJ = "measured from the mod's OBJ model in its Workshop folder, 19 Dec 2026"
SRC = {
    "kc46_boom": "https://boeing.mediaroom.com/2018-04-04-Boeing-KC-46-Tanker-Program-Completes-Fuel-On-load-Certification-Testing",
    "kc46_drogue": "https://www.afmc.af.mil/News/Article-Display/Article/803804/pegasus-drogue-hose-and-boom-systems-deployed/",
    "kc10_boom": "https://www.dvidshub.net/image/8273157/kc-10-extender-air-refueling-ac-130j-ghostrider",
    "kc135_boom": "https://www.kadena.af.mil/News/Article/3023789/fueling-seamless-partnerships",
    "mrtt": "https://airbus.com/en/products-services/defence/military-aircraft/a330-mrtt",
    "a400m": "https://www.armyrecognition.com/archives/archives-aerospace-defense/defense-news-aerospace-2025/germany-boosts-nato-airlift-and-tanker-capability-with-airbus-a400m-transport-aircraft-delivery",
    "kc130": "https://en.wikipedia.org/wiki/Lockheed_Martin_KC-130",
    "il78": "https://en.wikipedia.org/wiki/Ilyushin_Il-78",
    "y20": "https://en.wikipedia.org/wiki/Xian_Y-20",
    "buddy": "https://www.slideshare.net/JerrySommerville/31301-buddy-store-datasheet",
    "mq25": "https://en.wikipedia.org/wiki/Boeing_MQ-25_Stingray",
    "kc135": "https://en.wikipedia.org/wiki/Boeing_KC-135_Stratotanker",
    "voyager": "https://en.wikipedia.org/wiki/Airbus_A330_MRTT",
}

# ---- conversions and shared values ----------------------------------------
KG_PER_USGAL = 3.0   # jet fuel, 0.8 kg/l
KG_PER_L = 0.8
BOOM_BAND = "220,320"    # stock KC-10 boom band (KIAS)
DROGUE_BAND = "180,325"  # stock KC-10 drogue band (KIAS)
BOOM_DEG = 30.0          # the game lowers a boom to -30 deg (AerialRefuelingBoom.LoweredElevationDeg)
BOOM_EXTRA_M = 3.0       # contact at mid-extension: the game telescopes up to 6 m
HOSE_AFT_M = 24.0        # trailed wing-pod hose: basket about 24 m aft of the pod (75-80 ft hoses)
HOSE_DOWN_M = 4.0        # and about 4 m below it as the hose sags


def kg_s_from_gal_min(g):
    return round(g * KG_PER_USGAL / 60.0)


def kg_s_from_l_min(l):
    return round(l * KG_PER_L / 60.0)


def vec(text):
    """'x,y,z' -> (x, y, z); None when the text is not three numbers."""
    nums = re.findall(r"-?\d+(?:\.\d+)?(?:[eE]-?\d+)?", text or "")
    if len(nums) != 3 or "|" in (text or ""):
        return None
    return tuple(float(n) for n in nums)


def fmt(v):
    return ",".join(f"{c:.4f}".rstrip("0").rstrip(".") if abs(c) > 1e-9 else "0" for c in v)


def add(a, b):
    return tuple(x + y for x, y in zip(a, b))


def submodel_pos(e, name, parent_chain=True):
    """A submodel's position in model space: its Position plus its parents' (no rotation)."""
    pos = vec(e.get(name, "Position")) or (0.0, 0.0, 0.0)
    parent = (e.get(name, "Parent") or "").strip()
    while parent_chain and parent:
        pos = add(pos, vec(e.get(parent, "Position")) or (0.0, 0.0, 0.0))
        parent = (e.get(parent, "Parent") or "").strip()
    return pos


def trailed_basket(exit_point, aft_m=HOSE_AFT_M, down_m=HOSE_DOWN_M):
    x, y, z = exit_point
    return (x, y - down_m * M, z - aft_m * M)


def boom_contact(hinge, tip=None, length=None):
    """Where a receiver's receptacle meets a boom lowered to 30 deg at mid-extension.

    `tip` is the stowed boom mesh's far end relative to its hinge (measured);
    `length` overrides it in model units.
    """
    L = length if length is not None else math.sqrt(sum(c * c for c in tip))
    L += BOOM_EXTRA_M * M
    a = math.radians(BOOM_DEG)
    return (hinge[0], hinge[1] - L * math.sin(a), hinge[2] - L * math.cos(a))


# ---- row builders -----------------------------------------------------------
def systems(value, why, source=GAME):
    return [("@tanker", "TankerSystems", value, why, source)]


def rate(system, kg_s, why, source):
    return [("@tanker", f"{system}TransferRate", str(kg_s), why, source)]


def band(system, value, why="the game's own KC-10 band for this system", source=STOCK_KC10):
    return [("@tanker", f"{system}SpeedBand", value, why, source)]


def points(system, attach, exits=(), why="", source=OBJ):
    out = []
    for i, p in enumerate(attach):
        key = f"{system}AttachPoint" + ("" if i == 0 else str(i + 1))
        out.append(("@tanker", key, fmt(p), why, source))
    for i, p in enumerate(exits):
        key = f"{system}HoseExit" + ("" if i == 0 else str(i + 1))
        out.append(("@tanker", key, fmt(p), why, source))
    return out


def own_fuel(e, reserve, why, source=GAME):
    """Offload the tanker's own fuel, keeping `reserve` kg (plus fuel home) for recovery."""
    return [("@supply", "UseLoadoutFuelAsCargo", "True", why, source),
            ("@supply", "RecoveryFuelReserve", str(int(reserve)),
             f"keeps {reserve / 1000:g} t of the {float(e.get('Performance', 'MaxFuel') or 0) / 1000:g} t on board "
             "for the flight home; the game also holds back the fuel needed to reach base", source)]


def wing_pods(e, left, right, why_source=OBJ):
    """Two wing pods whose stowed baskets are the submodels `left` and `right`."""
    exits = [submodel_pos(e, left), submodel_pos(e, right)]
    attach = [trailed_basket(p) for p in exits]
    return points("ProbeAndDrogue", attach, exits,
                  f"hoses leave the {left}/{right} baskets modelled in the pod tails; each basket trails "
                  f"{HOSE_AFT_M:g} m aft and {HOSE_DOWN_M:g} m below its pod", why_source)


def fix_offset(e, system, value):
    """Replace a formation offset the game cannot read (two points joined with '|')."""
    out = []
    for sec in e.order:
        if sec.startswith("AerialRefueling"):
            cur = e.get(sec, f"{system}Offset")
            if cur is not None and vec(cur) is None:
                out.append((sec, f"{system}Offset", value,
                            f"'{cur}' is not one x,y,z offset, so the game cannot read it; "
                            "the attach points now place each receiver", GAME))
    return out


def has_sub(e, name):
    return any(v.strip().lower() == name.lower() for sec in ("Submodels", "Models")
               for k, v in (e.data.get(sec) or {}).items()
               if sec == "Submodels" or k.lower().startswith("submodel"))


# A boom the game animates: (old submodel, new name) pairs plus the measured tip
# of the stowed boom mesh relative to its hinge, which becomes an empty
# Boom_Axis child so the game knows which way the modelled boom points.
BOOMS = {
    # unit: (boom submodel, telescope submodel or None, measured tip or None)
    "usaf_kc-46a_boom": ("pipe", "pipe_2", (0.0, 0.0418, -0.1851)),
    "usaf_kc-46a_warp": ("pipe", "pipe_2", (0.0, 0.0418, -0.1851)),
    "usaf_kc-10a_extender": ("Refueling_boom", None, (0.0, 0.0415, -0.1725)),
    "usaf_stratotanker": ("KC10_PROBE", None, None),  # the stock KC-10 boom mesh, already along -z
}
MRTT_BOOM = ("Perche", "Perche_2", (0.0, 0.0415, -0.1603))
STOCK_KC10_BOOM = ((0.0, -0.0062, -0.2621), (0.0, -0.118, -0.455))  # hinge, BoomAttachPoint


def boom_rows(e, unit, sub, tip, rate_kg_s, rate_why, rate_src):
    hinge = submodel_pos(e, sub)
    if tip is None:  # stock KC-10 boom mesh: keep the stock hinge-to-contact geometry
        h0, a0 = STOCK_KC10_BOOM
        attach = add(hinge, tuple(a - h for a, h in zip(a0, h0)))
        why = ("the stock KC-10 boom mesh on this model: contact sits where the stock KC-10 puts it "
               "relative to the boom hinge")
        src = STOCK_KC10
    else:
        attach = boom_contact(hinge, tip)
        L = math.sqrt(sum(c * c for c in tip)) / M
        why = (f"boom hinge at the {sub} submodel; the {L:.1f} m boom lowered to {BOOM_DEG:g} deg "
               f"and extended {BOOM_EXTRA_M:g} m")
        src = OBJ
    return (points("Boom", [attach], why=why, source=src)
            + rate("Boom", rate_kg_s, rate_why, rate_src) + band("Boom", BOOM_BAND))


# ---- the tankers --------------------------------------------------------------
def kc46(unit, e):
    warp = unit.endswith("warp")
    out = []
    out += systems("Boom,ProbeAndDrogue" if warp else "Boom",
                   "the KC-46A's boom" + (" and its two wing aerial refuelling pods (WARP)" if warp else
                                          "; this file models no WARP pods"), SRC["kc46_boom"])
    out += boom_rows(e, unit, "pipe", BOOMS[unit][2], kg_s_from_gal_min(1200),
                     "boom: 1,200 US gal/min", SRC["kc46_boom"])
    if warp:
        out += wing_pods(e, "refuel_drogue_L", "refuel_drogue_R")
        out += rate("ProbeAndDrogue", kg_s_from_gal_min(400), "WARP: 400 US gal/min each", SRC["kc46_drogue"])
        out += band("ProbeAndDrogue", DROGUE_BAND)
    out += own_fuel(e, 9600, "the KC-46A gives from its own 96.3 t (212,299 lb); this mod gave nothing",
                    SRC["kc46_boom"])
    return out


def kc10a(unit, e):
    hinge = submodel_pos(e, "Refueling_boom")
    h0 = STOCK_KC10_BOOM[0]
    pd = add(hinge, (0.0, -0.13 - h0[1], -0.58 - h0[2]))  # the stock KC-10's drogue point relative to its boom hinge
    out = systems("Boom,ProbeAndDrogue", "the KC-10A's boom and its centreline hose-drum unit", SRC["kc10_boom"])
    out += boom_rows(e, unit, "Refueling_boom", BOOMS[unit][2], kg_s_from_gal_min(1100),
                     "boom: up to 1,100 US gal/min", SRC["kc10_boom"])
    out += points("ProbeAndDrogue", [pd], why="centreline basket placed as the stock KC-10's, relative to the boom hinge",
                  source=STOCK_KC10)
    out += rate("ProbeAndDrogue", 24, "the stock KC-10's drogue rate (470 US gal/min)", STOCK_KC10)
    out += band("ProbeAndDrogue", DROGUE_BAND)
    out += own_fuel(e, 16100, "the KC-10A gives from its own 161 t (356,000 lb); this mod gave nothing",
                    "https://en.wikipedia.org/wiki/McDonnell_Douglas_KC-10_Extender")
    return out


def kc135(unit, e):
    out = []
    if unit == "usaf_stratotanker":
        out += boom_rows(e, unit, "KC10_PROBE", None, 49, "boom: about 6,500 lb/min", SRC["kc135_boom"])
    else:
        out += rate("Boom", 49, "boom: about 6,500 lb/min", SRC["kc135_boom"]) + band("Boom", BOOM_BAND)
    out += own_fuel(e, 9100, "a KC-135 carries 90.7 t (200,000 lb) in all and gives from it; the 160 t "
                    "spare tank on top of its own fuel does not exist", SRC["kc135"])
    return out


def mrtt(unit, e):
    boom = has_sub(e, "Perche")
    out = []
    if boom:
        out += systems("Boom,ProbeAndDrogue", "boom and two wing pods, as modelled", SRC["mrtt"])
        out += boom_rows(e, unit, "Perche", MRTT_BOOM[2], round(3600 / 60), "boom: 3,600 kg/min", SRC["mrtt"])
    else:
        out += systems("ProbeAndDrogue", "this MRTT is modelled without a boom (like the RAF Voyager), "
                       "so it offers only its two wing pods", SRC["voyager"])
    out += wing_pods(e, "Panier_g", "Panier_d")
    out += rate("ProbeAndDrogue", round(1300 / 60), "wing pods: 1,300 kg/min each", SRC["mrtt"])
    out += band("ProbeAndDrogue", DROGUE_BAND)
    if (e.get("SupplySystem1", "UseLoadoutFuelAsCargo") or "").lower() != "true":
        out += own_fuel(e, 10000, "the A330 MRTT carries 111 t and gives from it, with no separate tank; "
                        "this file gave 13 t (reserve as the author's own French Phenix)", SRC["mrtt"])
    out += fix_offset(e, "ProbeAndDrogue", "0,-20,-0.025")
    return out


def a400m(unit, e):
    out = systems("ProbeAndDrogue", "the A400M tanker's two wing pods, as modelled", SRC["a400m"])
    out += wing_pods(e, "Panier_g", "Panier_d")
    out += rate("ProbeAndDrogue", kg_s_from_l_min(2000), "up to 2,000 l/min", SRC["a400m"])
    if (e.get("SupplySystem1", "UseLoadoutFuelAsCargo") or "").lower() != "true":
        out += own_fuel(e, 10000, "the A400M gives from its own 50 t; this file gave 13 t "
                        "(reserve as the author's own French A400M)", SRC["a400m"])
    out += fix_offset(e, "ProbeAndDrogue", "0,-20,-0.025")
    return out


KC130_POD_TAILS = ((-0.1977, 0.015, -0.023), (0.1977, 0.015, -0.023))  # RefuelPod mesh, kc-130j.obj / kc-130.obj


def kc130(unit, e):
    exits = list(KC130_POD_TAILS)
    out = points("ProbeAndDrogue", [trailed_basket(p) for p in exits], exits,
                 "the author's attach points and hose exits were swapped (the basket sat on the pod); hoses "
                 f"now leave the pod tails and the baskets trail {HOSE_AFT_M:g} m aft, {HOSE_DOWN_M:g} m below", OBJ)
    out += rate("ProbeAndDrogue", kg_s_from_gal_min(300), "wing pods: 300 US gal/min each", SRC["kc130"])
    out += fix_offset(e, "ProbeAndDrogue", "0,-18,-0.013")
    return out


def il78(unit, e):
    pods = [add(submodel_pos(e, "FUELPROBEL"), (0, 0, -0.007)), add(submodel_pos(e, "FUELPROBER"), (0, 0, -0.007))]
    out = points("ProbeAndDrogue", [trailed_basket(p) for p in pods], pods,
                 "hoses leave the two wing pods modelled on FUELPROBE_L1/R1; baskets trail behind them", OBJ)
    out += rate("ProbeAndDrogue", kg_s_from_l_min(2200), "UPAZ pods: up to 2,200 l/min", SRC["il78"])
    out += [("@supply", "MaxTargets", "2", "two wing pods refuel two receivers at once", SRC["il78"])]
    out += [("@supply", "UseLoadoutFuelAsCargo", "True", "the Il-78M carries 138 t in all; this file added 100 t "
             "of spare fuel on top", SRC["il78"]),
            ("@supply", "RecoveryFuelReserve", "32300", "105.7 t of the 138 t is transferable", SRC["il78"])]
    return out


def y20(unit, e):
    exits = [submodel_pos(e, "Drogue_Starboard"), submodel_pos(e, "Drogue_Port")]
    exits.sort(key=lambda p: p[0])
    out = points("ProbeAndDrogue", [trailed_basket(p) for p in exits], exits,
                 "hoses leave the Drogue_Port/Starboard baskets modelled at the pod tails", OBJ)
    if unit == "plaaf_yy-20a":
        out += own_fuel(e, 11000, "a tanker gives from its own tanks; this file added 75 t of spare fuel on top "
                        "of 110 t (Wikipedia gives the YY-20A about 90 t)", SRC["y20"])
    return out


def mq25(unit, e):
    pod = submodel_pos(e, "Buddy_Pod_L")
    exit_point = add(pod, (0.0, -0.0081, -0.0313))
    basket = (pod[0], -0.018, -0.190)
    out = points("ProbeAndDrogue", [basket], [exit_point],
                 "hose from the tail of the Buddy_Pod_L store to the deployed basket as modelled", OBJ)
    out += rate("ProbeAndDrogue", kg_s_from_gal_min(220), "the 31-301 aerial refuelling store: 220 US gal/min",
                SRC["buddy"])
    return out


def buddy_hornet(unit, e):
    return rate("ProbeAndDrogue", kg_s_from_gal_min(220), "the 31-301 buddy store: 220 US gal/min", SRC["buddy"])


TANKERS = {
    "usaf_kc-46a_boom": kc46, "usaf_kc-46a_warp": kc46,
    "usaf_kc-10a_extender": kc10a,
    "usaf_stratotanker": kc135, "ch_kc135": kc135,
    **{f"{n}_a330_mrtt": mrtt for n in ("aus", "br", "ca", "co", "fr", "otan", "pol", "rs", "sing", "sp",
                                         "thai", "uae", "uk")},
    **{f"{n}_a400m_tankers": a400m for n in ("bel", "fr", "ger", "ind", "kaz", "mal", "spa", "tur", "uk")},
    "usmc_kc-130j": kc130, "usmc_kc-130t": kc130,
    "wp_il-78": il78,
    "plaaf_yy-20a": y20, "plaaf_y-20b": y20,
    "usn_mq-25a": mq25,
    **{u: buddy_hornet for u in ("usn_fa-18a+", "usn_fa-18c(n)", "usn_fa-18e", "usn_fa-18e_blk3", "usn_fa-18f",
                                 "usn_fa-18f_blk3", "usn_fa-18f_blk3c", "usn_fa_18e_rsa", "usn_fa_18f_rsa")},
}

# Values the pack does not set and the guard test therefore does not demand:
# (unit, what) -> why. Keep each one explained.
EXEMPT = {
    ("ch_kc135", "ProbeAndDrogue"): "the author's boom drogue adapter: no published rate and no model point for it",
    ("plaaf_yy-20a", "ProbeAndDrogueTransferRate"): "no published YY-20A pod rate; the author's FuelLoadSpeed applies",
    ("plaaf_y-20b", "ProbeAndDrogueTransferRate"): "no published Y-20 pod rate; the author's FuelLoadSpeed applies",
}

# Booms renamed to the submodels the game animates (Boom, Boom_Extension) with
# an empty Boom_Axis child at the measured tip.
RENAMES = dict(BOOMS)
for _n in ("aus", "ca", "co", "fr", "otan", "pol", "rs", "sing", "thai", "uae"):
    RENAMES[f"{_n}_a330_mrtt"] = MRTT_BOOM


def rows(unit, e):
    return TANKERS[unit](unit, e)
