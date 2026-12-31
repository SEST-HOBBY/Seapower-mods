"""Which of [CT] UNREP's ammunition pools a mod's round is drawn from.

[CT] UNREP (AGM-114) lets a replenishment ship hold ammunition as points in
eleven pools ([UNREPAmmoPools]) and hands a round out only when it knows the
round's pool. The regular item (0.2.20, the game's default version) knows the
game's own rounds and nothing else, so SM-6, ESSM, RAM, Sea Viper, NSM and
some 500 other rounds of the mods MNO brings together could not be taken on at
sea: MNO leaves its own supply sections off a ship [CT] UNREP fits out
(UnrepHandoff), and [CT] UNREP had no pool for them. [CT] UNREP Beta (0.2.24)
works a pool out from a round's Type, TargetType, Mass and AmmoPoints, and
still has none for a round whose file leaves one of them out.

[CT] UNREP reads `UNREPAmmoPool=<pool>` from a round's [General] first, in both
items; its notes name that key for mod authors to use. This module picks the
pool from the round's own data and writes one small #!extend file per pool that
names all its rounds. The key means nothing to the game, no other key is set,
and nothing here is copied from [CT] UNREP but the names of its key and pools.

What a round needs, in this order:
  POOL     a round whose data does not say what it is (no mass, a decoy filed
           as a torpedo ...), by hand, with the reason beside it;
  pool_of  the round's Type, what it hits, SupplyCategory, mass and range.
A round neither can place is reported by the build and left alone. The game's
own rounds are left to [CT] UNREP, which lists them.

STRATEGIC names the submarine-launched ballistic missiles: they are loaded in
port with a crane, not from a supply ship, so they get a pool no ship carries
([CT] UNREP Beta supplies surfaced submarines and would take them for
land-attack missiles). NO_RELOAD does the same for the four launchers MNO's own
reload-at-sea rule reached: it sets the reload key to False, a choice both the
rule and MNO Runtime respect.
"""
import re

from common.unrep_fittings import POOLS

(AREA, POINT, ASHM, HEAVY, LAND, LWT, HWT, ASW, GUN, CIWS, DECOY) = POOLS
NO_POOL = "Not carried by supply ships"
SUFFIX = "_UNREPPool_SEST"

HEAVY_TORPEDO_KG = 800      # the lightest 533 mm torpedo here is well above, the heaviest 324 mm one below
GUN_SHELL_KG = 3            # a 57 mm round weighs more, a 40 mm one less
AREA_RANGE_NM = 16          # more than this is area defence (Aster 15, CAMM-ER, Shtil); Sea Sparrow, Crotale, RAM below
HEAVY_ASHM_KG = 1300        # between Harpoon/Exocet/NSM/Otomat and the P-270, P-800, YJ-12, YJ-18 class

STRATEGIC = {
    "fr__m51": "M51", "pla_jl-2_mw": "JL-2", "pla_jl-3_mw": "JL-3",
    "usn_trident": "Trident", "usn_ugm-96a": "Trident I C-4",
    "wp_r-29rmu_mw": "R-29RMU Sineva", "wp_r-39_mw": "R-39 (SS-N-20)",
    "wp_rsm-56_mw": "RSM-56 Bulava", "mm_alfa": "Alfa",
}

NO_RELOAD = {
    "vessels/wp_ssbn_typhoon.ini": (["WeaponSystem1"], "20 R-39 ballistic missiles"),
    "vessels/wp_ssbn_redoctober.ini": (["WeaponSystem1"], "R-39 ballistic missiles"),
    "vessels/mm_ssbn_archimede.ini": (["WeaponSystem7"], "16 Alfa ballistic missiles"),
    "vessels/mm_cg_garibaldi.ini": (["WeaponSystem12LandAttack"], "four Alfa ballistic missiles"),
}

# A round's own data does not say, or says something its name corrects. First match wins.
POOL = [
    # Decoys filed as torpedoes; without a mass they would be nothing at all.
    (r"(fr|it)_canto", DECOY),
    # Torpedoes without a mass, and the Type 18 / Type 89 whose files give 650 kg.
    (r"(plan|pla)_yu-7c?(_ship|_mw)?|fr_mu_90_ship", LWT),
    (r"(plan|pla)_yu-(5|6a?|9|10)(_mw)?|plan_et-(39|40)|fr__f21|jmsdf_type_89|jmsdf_jsm_type(18|89)", HWT),
    # The British 21-inch Mark 8 of the Dutch Cold War submarines; its file gives no mass.
    (r"rnn_mark8_mod4", HWT),
    # Shells without a mass, or with one that is not the shell's; guided shells are filed as missiles.
    (r"fr_cal_20mm|fr_cal_762x51mm|hn_cal_20mm_lionfish|pla_cal_30mm|usn_cal_30mm", CIWS),
    (r"plan_cal_100mm|swe_cal_57mm|ita_cal_76mm_dart|(leo|ger)_cal_127mm_vulcano.*", GUN),
    # ESSM is a ship's own defence, as Sea Sparrow is, whatever its reach.
    (r"usn_rim[-_]162.*", POINT),
    # Tomahawk: the land-attack marks here, the anti-ship ones (109B, 109J, Maritime Strike) by their mass.
    (r"usn_[ru]gm[-_]109[cem].*(?<!mst_mw)", LAND),
    (r"plan_cj10k|plan_yj-18c", LAND),
    # NSM and RBS 15 are Harpoon class; their files carry a Tomahawk's 1,450 kg.
    (r"knm_nsm_1a|usn_rgm[-_]184a|swe_rbs15_mk[234]", ASHM),
    # Anti-ship missiles without a mass.
    (r"wp_ss_n_25|plan_c_802|pla_yj-83_mw|ir_(cm_90|kowsar|nasir)|roc_hf-2_blk[12]", ASHM),
    (r"wp_ss_n_27|wp_ss-n-27a(_ship)?_mw|pla_yj-18_mw|plan_3m_80mbe|plan_hy-1ja?|plan_yj61|roc_hf-3", HEAVY),
]
# Nothing a supply ship hands over: laser shots, and the charge an unmanned boat is.
LEFT_ALONE = {"all_laser", "all_600kw_laser", "cv17_ly1_laser", "ger_hel", "usn_laser",
              "usn_corsair_contact_charge", "usn_k5_strike_payload"}


def number(value):
    m = re.match(r"\s*([-+]?\d*\.?\d+)", value or "")
    return float(m.group(1)) if m else 0.0


def field(view, section, key):
    for name, kv in (view or {}).items():
        if name.lower() == section.lower():
            for k, v in kv.items():
                if k.lower() == key.lower():
                    return v.strip()
    return ""


def pool_of(round_id, view):
    """The pool of one round (its merged data), or None when it does not say."""
    rid = round_id.lower()
    if rid in STRATEGIC:
        return NO_POOL
    if rid in LEFT_ALONE:
        return None
    for pattern, pool in POOL:
        if re.fullmatch(pattern, rid):
            return pool
    kind = field(view, "General", "Type").lower()
    target = field(view, "General", "TargetType").lower()
    mass = number(field(view, "General", "Mass"))
    reach = number(field(view, "Guidance", "MaxLaunchRange"))
    if kind in ("chaff", "noisemaker", "moss"):
        return DECOY
    if kind in ("rbu", "asroc", "depthcharge", "airdepthcharge"):
        return ASW
    if kind == "torpedo" and mass:
        return HWT if mass >= HEAVY_TORPEDO_KG else LWT
    if kind == "projectile" and mass:
        return GUN if mass >= GUN_SHELL_KG else CIWS
    if kind == "mlrs":
        return GUN              # shore bombardment rockets, beside the guns that do the same work
    if kind == "missile":
        if target == "asw":
            return ASW
        if target == "aaw" and reach:
            return AREA if reach > AREA_RANGE_NM else POINT
        if target == "asuw":
            cannot = field(view, "General", "CanNotAttackTypes").lower()
            if "vessel" in cannot:
                return LAND     # it cannot hit a ship
            if mass:
                return HEAVY if mass >= HEAVY_ASHM_KG else ASHM
    return None


def ship_rounds(layers):
    """{round id: ships} for every round a vessel's launcher or magazine names."""
    carried = {}
    for rel in layers.units("vessels/*.ini"):
        if rel.lower().endswith("_variants.ini"):
            continue
        for kv in layers.merged(rel).values():
            for key, value in kv.items():
                if re.fullmatch(r"Ammunition\d*|DateBased_\w+", key, re.I):
                    for rid in re.split(r"[,|\s]+", value.strip()):
                        if rid:
                            carried.setdefault(rid.lower(), set()).add(rel)
    return carried


def plan(layers, game_rounds):
    """-> ({pool: [round path]}, [rounds left without a pool]).

    `layers` is what the game reads; `game_rounds` the lower-case paths of the
    game's own ammunition files."""
    pools, left = {}, []
    for rid in sorted(ship_rounds(layers)):
        rel = f"ammunition/{rid}.ini"
        hit = layers.whole(rel)
        if rel in game_rounds or not hit:
            continue
        pool = pool_of(rid, layers.merged(rel))
        if pool is None:
            left.append(rid)
        else:
            pools.setdefault(pool, []).append(hit[2])
    return pools, left


def path(pool):
    slug = re.sub(r"[^a-z]+", "_", pool.lower()).strip("_")
    return f"ammunition_overwrite/{slug}{SUFFIX}.ini"


def render(pool, rounds):
    lines = [f"#!extend {rel}" for rel in rounds]
    if pool == NO_POOL:
        lines += ["# Ballistic missiles go aboard in port: no supply ship carries a pool of this name, so",
                  "# [CT] UNREP never hands one over at sea."]
    else:
        lines += ["# The ammunition pool [CT] UNREP and [CT] UNREP Beta (AGM-114) draw these rounds from when a",
                  "# supply ship hands them over (integration/common/unrep_rounds.py)."]
    lines += ["# Read by those two mods only; the game ignores the key, and every other key stays the author's.",
              "", "[General]", f"UNREPAmmoPool={pool}", ""]
    return "\n".join(lines)


def no_reload_path(rel):
    return f"vessels_overwrite/{rel.split('/')[-1][:-4]}_NoReload_SEST.ini"


def render_no_reload(rel):
    sections, what = NO_RELOAD[rel]
    lines = [f"#!extend {rel}",
             f"# Holds {what}: loaded in port, not from a supply ship at sea",
             "# (integration/common/unrep_rounds.py). MNO's reload-at-sea rule leaves a launcher with a",
             "# setting of its own alone.", ""]
    for section in sections:
        lines += [f"[{section}]", "ReloadableWithoutMagazine=False", ""]
    return "\n".join(lines)
