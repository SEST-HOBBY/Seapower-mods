"""[CT] UNREP fittings for MNO's eight modern replenishment ships.

AGM-114's [CT] UNREP (Workshop 3817593145) fits out the game's seven stock
replenishment ships itself. It does not know the eight ships SEST
Replenishment At Sea clones from them (common/ras.py CLONES), so a player
running both had a modern task force whose own oilers carried no fuel for
[CT] UNREP to pump. These are MNO's own fittings for those eight, written
from public figures and MNO's own supply allowances: no file, value or
comment of [CT] UNREP's is copied. Only the section and key names are its
format (what [CT] UNREP reads), which is what lets the two mods work
together. MIT, like the rest of MNO's code and data.

integration/replenishment/build_patch.py writes one
vessels_overwrite/<unit>_UNREP_SEST.ini per ship (path()), an #!extend file
the game merges into the unit and otherwise ignores ([UNREP] and
[UNREPAmmoPools] mean nothing to the game). While [CT] UNREP's code runs,
SEST Runtime Fixes (UnrepHandoff.cs) treats these files as [CT] UNREP's side
(UnrepHandoffRules.MnoFittingSuffix) and leaves MNO's own supply sections off
the ship, as it does for the stock ships, so [CT] UNREP's transfers are the
ship's only supply. Without [CT] UNREP the ship keeps MNO's own supply
system unchanged. Comments are '#' lines: 0.9.3-261216 no longer reads ';'
as a comment mark.

Units and conventions, all [CT] UNREP's (its supplies.ini and change notes):
kilograms for fuel, water, food and spares; the game's own AmmoPoints for
ammunition pools. Fuel is converted at 0.85 kg/L for marine diesel and fuel
oil and 0.81 kg/L for JP-5 class aviation fuel (typical published densities),
rounded to the nearest 10,000 kg; other stores to the nearest 1,000 kg. Where
a source gives no split, the split is an assumption and says so.

What is left out on purpose: [CT] UNREP's carrier aviation stores and fixed
per-round cargo live in [SupplySystemN] cargo holds. A hold in an always-on
#!extend file would replace MNO's own working supply system for players
without [CT] UNREP, so these fittings carry pools only; carrier air groups
rearm from the stock Sacramento and Kilauea, which [CT] UNREP fits itself.
No hose rigging either: rigging is model geometry, and without it [CT] UNREP
still transfers (as it does from the unrigged Delvar), just without the
animated hoses.
"""

US_GAL_L = 3.785411784
BBL_L = 158.987294928
DIESEL = 0.85   # kg/L, marine diesel and fuel oil
JET = 0.81      # kg/L, JP-5 class aviation fuel
SHORT_TON = 907.18474
LONG_TON = 1016.0469088

# [CT] UNREP's ammunition pool names ([UNREPAmmoPools]); a round's pool is
# [CT] UNREP's to decide. Pools are in the game's AmmoPoints.
POOLS = (
    "Area-defense missiles",
    "Point-defense missiles",
    "Anti-ship missiles",
    "Heavy anti-ship missiles",
    "Land-attack missiles",
    "Lightweight torpedoes",
    "Heavyweight torpedoes",
    "ASW rockets and depth charges",
    "Naval gun ammunition",
    "Autocannon and CIWS",
    "Countermeasures",
)

# How MNO's own ammunition allowance for a ship (its supply block's
# AmmoCapacity, common/ras.py) is spread over the pools, by the size gate
# MNO already gives the ship (MaxAmmoPoints): a ship with no gate or one
# that admits heavy rounds supports the whole fleet; a 5000-point gate stops
# at Tomahawk class; a 2000-point oiler passes guns, point and area defence,
# Harpoon and light torpedoes only. Countermeasures are a flat allowance
# (chaff is 0.1 point a round). MNO's balance, not historical loads.
PROFILES = {
    "fleet": {"Area-defense missiles": 0.28, "Point-defense missiles": 0.10,
              "Anti-ship missiles": 0.10, "Heavy anti-ship missiles": 0.05,
              "Land-attack missiles": 0.15, "Lightweight torpedoes": 0.06,
              "Heavyweight torpedoes": 0.03, "ASW rockets and depth charges": 0.04,
              "Naval gun ammunition": 0.15, "Autocannon and CIWS": 0.04,
              "Countermeasures": 1000},
    "limited": {"Area-defense missiles": 0.30, "Point-defense missiles": 0.12,
                "Anti-ship missiles": 0.12, "Heavy anti-ship missiles": 0.02,
                "Land-attack missiles": 0.08, "Lightweight torpedoes": 0.08,
                "Heavyweight torpedoes": 0.03, "ASW rockets and depth charges": 0.05,
                "Naval gun ammunition": 0.15, "Autocannon and CIWS": 0.05,
                "Countermeasures": 600},
    "oiler": {"Area-defense missiles": 0.20, "Point-defense missiles": 0.15,
              "Anti-ship missiles": 0.10, "Lightweight torpedoes": 0.10,
              "ASW rockets and depth charges": 0.05, "Naval gun ammunition": 0.30,
              "Autocannon and CIWS": 0.10, "Countermeasures": 300},
}


def profile_for(cap):
    """The pool profile for MNO's size gate (None = no gate)."""
    if cap is None or cap >= 9000:
        return "fleet"
    if cap >= 5000:
        return "limited"
    return "oiler"


def fuel(litres, density):
    return int(round(litres * density / 10000.0)) * 10000


def stores(kg):
    return int(round(kg / 1000.0)) * 1000


# Supply-class figures, used again for the Type 901 estimate.
_SUPPLY_DFM_GAL = 1965600
_SUPPLY_JP5_GAL = 2620800
_SUPPLY_FULL_T = 48800 * LONG_TON / 1000.0   # 48,800 long tons full load

# Per ship: the [UNREP] stores (start full) and the sources, in the file's
# own words. Ammunition pools come from MNO's own allowance (see PROFILES).
FITTINGS = {
    "usn_taoe_supply": {
        "stores": {
            "CargoFuel": fuel(_SUPPLY_DFM_GAL * US_GAL_L, DIESEL),
            "AviationFuel": fuel(_SUPPLY_JP5_GAL * US_GAL_L, JET),
            "Water": stores(20000 * US_GAL_L),
            "Food": stores(250 * SHORT_TON),
        },
        "sources": [
            "Supply-class cargo capacity (English Wikipedia, Supply-class fast combat support",
            "ship): Diesel Fuel Marine 1,965,600 US gal, JP-5 2,620,800 US gal, water 20,000",
            "US gal, chill and freeze stowage 250 short tons (counted here as food).",
        ],
    },
    "usn_take_lewis_clark": {
        "stores": {
            "CargoFuel": fuel(23450 * BBL_L, DIESEL),
        },
        "sources": [
            "Lewis and Clark class (English Wikipedia): fuel cargo 23,450 barrels, carried",
            "here as ship fuel. Dry cargo (1,388,000 cu ft) is ammunition and stores with no",
            "published split, so food, water and spares keep [CT] UNREP's own sizing.",
        ],
    },
    "usn_tao_kaiser": {
        "stores": {
            "CargoFuel": fuel(180000 * BBL_L * 0.75, DIESEL),
            "AviationFuel": fuel(180000 * BBL_L * 0.25, JET),
            "Food": stores(8 * 20000),
        },
        "sources": [
            "Henry J. Kaiser class (English Wikipedia): 178,000 to 180,000 barrels of fuel oil",
            "and jet fuel; eight 20 ft refrigerated containers. No published split: assumed",
            "three parts ship fuel to one part JP-5, and 20 t of provisions a container.",
        ],
    },
    "jmsdf_aoe_mashuu": {
        "stores": {
            "CargoFuel": fuel((25000 - 13500) * 1000 * 0.70 / DIESEL, DIESEL),
            "AviationFuel": fuel((25000 - 13500) * 1000 * 0.10 / JET, JET),
        },
        "sources": [
            "Mashu class (English Wikipedia): 13,500 t standard, 25,000 t full load; no cargo",
            "figures published there. Estimate: of the 11,500 t difference, 70 % ship fuel and",
            "10 % JP-5; the rest is ammunition, stores and the ship's own fuel.",
        ],
    },
    "rn_aor_tide": {
        "stores": {
            "CargoFuel": fuel(19000 * 1000 * 0.80, DIESEL),
            "AviationFuel": fuel(19000 * 1000 * 0.20, JET),
            "Water": stores(1400 * 1000),
        },
        "sources": [
            "Tide-class tanker (English Wikipedia): tanks for diesel oil and aviation fuel",
            "(19,000 m3) and fresh water (1,400 m3). No published split: assumed four parts",
            "diesel to one part aviation fuel.",
        ],
    },
    "plan_aor_type901": {
        "stores": {
            "CargoFuel": fuel(_SUPPLY_DFM_GAL * US_GAL_L * 45000 / _SUPPLY_FULL_T, DIESEL),
            "AviationFuel": fuel(_SUPPLY_JP5_GAL * US_GAL_L * 45000 / _SUPPLY_FULL_T, JET),
        },
        "sources": [
            "Type 901 (English Wikipedia): about 45,000 t; no cargo figures published.",
            "Estimate: the Supply-class's published fuel loads, scaled by full-load",
            "displacement (45,000 t against 48,800 long tons), as for a ship of the same role.",
        ],
    },
    "plan_aor_type903a": {
        "stores": {
            "CargoFuel": fuel(10500 * 1000 / DIESEL, DIESEL),
            "Water": stores(250 * 1000),
        },
        "sources": [
            "Type 903 replenishment ship (English Wikipedia, after Saunders 2015): 10,500 t of",
            "fuel oil, 250 t of fresh water, 680 t of cargo and ammunition.",
        ],
    },
    "rfn_aor_pashin": {
        "stores": {
            "CargoFuel": fuel((3000 + 2500) * 1000 / DIESEL, DIESEL),
            "AviationFuel": fuel(500 * 1000 / JET, JET),
            "Water": stores(1000 * 1000),
            "Food": stores(50 * 1000),
            "SpareParts": stores(50 * 1000),
        },
        "sources": [
            "Project 23130 replenishment oiler (English Wikipedia, after Nevsky Shipyard):",
            "3,000 t fuel oil and 2,500 t diesel (ship fuel here), 500 t jet fuel, 1,000 t fresh",
            "water, 100 t of dry cargo such as food and spare parts (assumed half each).",
        ],
    },
}


# The file name UnrepHandoffRules.MnoFittingSuffix looks for; keep the two in
# step.
SUFFIX = "_UNREP_SEST.ini"


def path(unit):
    """Where the builder writes a ship's fitting, relative to the pack."""
    return f"vessels_overwrite/{unit}{SUFFIX}"


def pools(total, cap):
    """MNO's allowance spread over [CT] UNREP's pools, in AmmoPoints."""
    out = {}
    for name in POOLS:
        share = PROFILES[profile_for(cap)].get(name)
        if share is None:
            continue
        out[name] = int(share) if name == "Countermeasures" else int(round(total * share / 1000.0)) * 1000
    return out


def render(unit, clone):
    """The #!extend file for one clone (LF; the builder writes it)."""
    fit = FITTINGS[unit]
    spec = clone["supply"]
    total, cap = spec["AmmoCapacity"], spec["MaxAmmoPoints"]
    lines = [
        f"#!extend vessels/{unit}.ini",
        "",
        f"# SEST Replenishment At Sea: [CT] UNREP fitting for the {clone['class_name']}.",
        "# Read only by AGM-114's [CT] UNREP (Workshop 3817593145); the game ignores these",
        "# sections. MNO's own figures (MIT), not part of [CT] UNREP. While [CT] UNREP runs,",
        "# SEST Runtime Fixes leaves MNO's own supply system off this ship (UnrepHandoff).",
        "",
    ]
    lines += ["# Sources: " + fit["sources"][0]] + ["#   " + s for s in fit["sources"][1:]]
    lines += [
        "# Fuel at 0.85 kg/L (ship fuel) and 0.81 kg/L (aviation fuel). Ammunition pools:",
        f"# MNO's own allowance for this ship ({total:,} points, as in its supply block),",
        f"# spread by MNO's '{profile_for(cap)}' profile (integration/common/unrep_fittings.py).",
        "",
        "[UNREP]",
    ]
    for kind in ("CargoFuel", "AviationFuel", "Water", "Food", "SpareParts"):
        if kind in fit["stores"]:
            kg = fit["stores"][kind]
            lines += [f"{kind}CapacityKg={kg}", f"{kind}Kg={kg}"]
    lines += ["", "[UNREPAmmoPools]"]
    lines += [f"{name}={points}" for name, points in pools(total, cap).items()]
    return "\n".join(lines) + "\n"
