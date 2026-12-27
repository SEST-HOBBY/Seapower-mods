"""Aircraft values for the world campaign: what an aircraft costs and is worth.

Dynamic Campaign Mod charges an aircraft its `values` figure as it stands, so
this figure is the price a player sees. Until MNO 1.2.4 every aircraft took one
figure per Role= (every fighter 46, from an F-5 to an F-22). The plugin's own
sample campaigns do not price that way: their fighters run from 24 (J-5) over
46 (F-4E) and 94 (F/A-18A) to 162-187 (F-14A).

Two rules, both on the plugin's scale, not its numbers. SCENARIO CHOICE.

Fighters: a ladder of twelve classes by airframe family and standard
(FIGHTER_LADDER, first match wins). The lower rungs sit where the sample puts
the same aircraft; the rungs above the sample's 1985 ceiling go on in steps.

Every other role, and a fighter no rung names: the role's figure moved by the
aircraft's own catalogue price against the price typical of that role in the
sample, to the power the sample itself shows inside a role (0.46 over 78 priced
sample aircraft), held between half and twice the role's figure. Prices are
the 2026 replacement costs of the combat cost catalogue (Combat Cost Tracker's
list first, SEST's completion after); an aircraft with no price keeps the
role's figure.

Ships are not touched by this module.
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PRICE_LISTS = (ROOT / "mods-source" / "3807187341" / "systems" / "aircraftcosts.ini",
               ROOT / "integration" / "combat-costs" / "SEST_Combat_Costs" / "systems"
               / "sest_aircraft_costs.ini")

# Class -> value. The first four are the sample's own levels for those aircraft.
RUNGS = {
    "first jets": 24,            # sample: J-5 24, Lim-6 24
    "second generation": 30,     # sample: MiG-21 29, F-5E 30, Su-15 31
    "third generation": 46,      # sample: F-4E 46, MiG-25PD 44, Sea Harrier 44
    "late third generation": 60,     # sample: MiG-23MLD 60
    "light fourth generation": 75,
    "fourth generation": 95,     # sample: F/A-18A 94
    "upgraded fourth generation": 110,   # and the heavy fighters (sample: F-14A 162-187, F-15C 65)
    "generation 4.5": 125,
    "generation 4.5, AESA radar": 145,
    "fifth generation": 185,
    "air dominance": 240,
    "sixth generation": 300,
}

# (class, pattern on the unit id). First match wins, so a later standard of an
# airframe stands above its family's line.
FIGHTER_LADDER = [(c, re.compile(p, re.I)) for c, p in (
    # uncrewed wingmen
    ("late third generation", r"mq-28|fury_|_cca\b"),
    # sixth generation and designs of its kind
    ("sixth generation", r"f_47|fa_47|fa_xx|j_?36|j-50"),
    ("air dominance", r"f-22|yf-23"),
    ("fifth generation", r"f-?35|f_35|j-35|j-20|su-57|jh_6"),
    # generation 4.5 with an AESA radar and the newest missiles
    ("generation 4.5, AESA radar", r"fa-18[ef]_blk3|f-15ex|ea-?18g|ea_18g|rafale_[bcm]_l|ef2000_fgr4_late"
                                   r"|su[-_]35|j-?16d|su_47|j1f|kf21|f_15c_2040c|f-14e"),
    ("generation 4.5", r"fa[-_]18[ef]|f-15e|f15k|rafale|ef2000|su[-_]30|j-?16|j16|j-15(d|dt|t)\b|j_15t"
                       r"|j-?10c|jas39e|jh2m|f-2a"),
    ("generation 4.5", r"j-11b|su[-_]27sm|mig-31bm|f[-_]14[bd]|f-15j"),
    ("upgraded fourth generation", r"f-16c|kf16|m2k-[59]|mirage_2000-5|m2kd|m2kt?i\b|mig-29(k|m|smt|upg)|mig-35"
                                   r"|jf-17_blk_iii|f-18m|jas39c|ch_f-16$"
                                   # the heavy fighters of the fourth generation
                                   r"|f-15[ac]|f-14|su[-_]27|su-33|su_33|j-11|j-15|j_15|mig-31"),
    ("fourth generation", r"fa[-_]18|f-18a|f-16_mlu|tornado_adv"),
    ("light fourth generation", r"f-16|netz|m2k|mig-29|jas-?39|j-10|jf-17|av-8b|fa50|f-50_|jh7"),
    ("late third generation", r"mig[-_]23(a|mld)|j-8[bef]|j8j|jz-8|super[-_]etendard|a-10|su-25"
                              r"|viggen|t-50|buccaneer_s2b"),
    ("third generation", r"f[-_]4|mig[-_]23|mig-25|_f1[ace]\b|gr[13]\b|harrier|frs1|av-8a|f-1\b"
                         r"|buccaneer|j9\b|t-2\b"),
    ("first jets", r"j-?5\b|pla_f-5|lim-6|mig-17|venom|aquilon|j29|gannet"),
    ("second generation", r"mig-21|mig-28|j-?7|f-5|f5e|mirage_iii|f104|etendard|vixen|f-8|su-15"
                          r"|a-?4|j32|j35"),
)]

# The 2026 replacement cost typical of each role among the sample's priced
# aircraft (median, USD millions), and the exponent the sample shows inside a role.
ROLE_REFERENCE_USD_M = {"AEW": 83.3, "ASW": 16.9, "ASuW": 16.9, "Attack": 14.0, "Bomber": 41.7,
                        "EW": 41.7, "Fighter": 37.5, "HeavyBomber": 40.0, "StrategicBomber": 40.0,
                        "MPA": 50.0, "MaritimePatrol": 50.0, "Recon": 8.0, "Targeting": 8.4,
                        "Transport": 16.9, "Utility": 16.9, "Tanker": 75.0, "Airliner": 75.0}
DEFAULT_REFERENCE_USD_M = 37.5
PRICE_EXPONENT = 0.46
PRICE_BOUNDS = (0.5, 2.0)

# A family whose winning unit file states a role that is not what the aircraft
# is for (a tanker read as an airliner cost 2 points, as an AEW aircraft 242).
# SCENARIO CHOICE, like AIR_ROLE_OVERRIDE in the builder.
ROLE_BY_FAMILY = [(r, re.compile(p, re.I)) for r, p in (
    ("Tanker", r"a330_mrtt|a400m_tankers|kc-?135|stratotanker|kc-10|kc-46|il-78|victor"),
    ("Attack", r"a400m_rd|y-20b_rd|il-76md_rd"),    # MNO's missile carriers (own_aircraft.py)
    ("Transport", r"a400m|il-76"),
    ("MPA", r"nimrod_mr"),
    ("AEW", r"nimrod_aew"),
    ("Recon", r"mq-9"),
)]
# The catalogue prices the Tu-160 with the Tu-16 family (USD 40M); about USD 300M
# is the figure commonly given for the Tu-160M. SCENARIO CHOICE until the catalogue has it.
PRICE_CORRECTION_USD_M = {"wp_tu-160": 300.0}

_PRICES = None


def _prices():
    """unit id (lower case) -> 2026 replacement cost in USD millions."""
    global _PRICES
    if _PRICES is None:
        _PRICES = {}
        for path in PRICE_LISTS:
            # SEST_Combat_Costs builds after this pack; on a clean tree its
            # list is not there yet and tools/build_all.py builds this pack
            # again once it is.
            if not path.is_file():
                continue
            section = None
            for raw in path.read_text(encoding="utf-8-sig", errors="replace").splitlines():
                line = raw.split("//", 1)[0].strip()
                if line.startswith("[") and "]" in line:
                    section = line[1:line.index("]")].casefold()
                elif section and line.casefold().startswith("currentyearcost"):
                    try:
                        price = float(line.partition("=")[2])
                    except ValueError:
                        continue
                    if price > 0:
                        _PRICES.setdefault(section, price / 1e6)
    return _PRICES


def fighter_class(uid):
    for name, pattern in FIGHTER_LADDER:
        if pattern.search(uid):
            return name
    return None


def value(uid, role, role_value):
    """(value, basis) of an aircraft whose role figure is role_value."""
    if role in ("Fighter", "AirSuperiority"):
        name = fighter_class(uid)
        if name:
            return RUNGS[name], f"Role {role}, {name}"
    price = PRICE_CORRECTION_USD_M.get(uid) or _prices().get(uid.casefold())
    if not price:
        return role_value, f"Role {role or 'none'}"
    low, high = PRICE_BOUNDS
    factor = (price / ROLE_REFERENCE_USD_M.get(role, DEFAULT_REFERENCE_USD_M)) ** PRICE_EXPONENT
    factor = min(high, max(low, factor))
    return max(1, round(role_value * factor)), \
        f"Role {role or 'none'}, catalogue price USD {price:.1f}M (x{factor:.2f})"


def role_for(uid, role):
    """The role an aircraft is valued by: its family's where ROLE_BY_FAMILY names it."""
    for fixed, pattern in ROLE_BY_FAMILY:
        if pattern.search(uid):
            return fixed
    return role
