#!/usr/bin/env python3
"""Every unit MNO loads, checked against itself and against the base game.

build_unit_references.py asks "does this unit match its published figures?"
for units someone has mapped to a source. This script needs no source and no
network. It reads every aircraft, ship and submarine as Sea Power 0.9.3
assembles it (integration/common/effective_ini.py: all mod layers, extends
first, first value wins) and flags three kinds of problem:

  contradiction  values that cannot all be true: an aircraft faster at sea
                 level than its own Mach limit, a cruise altitude above its
                 ceiling, a cruise Mach above the limit;
  outlier        a value outside everything the base game's own units (which
                 the developers calibrated, with sources in their comments)
                 span for the same kind of unit, by a margin: sea-level speed,
                 ceiling, fuel fraction, thrust-to-weight, displacement for
                 the hull's length and beam, top speed for the ship type;
  copy           different airframes or hulls sharing exactly the same mass
                 and fuel, or length, beam and displacement, which is how
                 the P-8 came to carry the E-7A's weights.

An outlier is a question, not an error: modern ships and aircraft can sit
outside a Cold War base game (the F126 frigate is bigger than any 1980s
frigate; the Skjold really does 60 kn). AUDIT-*.md gives each flag that
matters a reading. Nothing here changes a game file.

    python3 integration/references/consistency_audit.py
        writes CONSISTENCY.csv (one row per flag) and COPIES.csv (one row per
        group of units sharing values), sorted by how often MNO's missions,
        campaigns and the GCO world campaign place each unit.
"""
import csv
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "integration"))
from common.effective_ini import effective  # noqa: E402

DIST = ROOT / "integration/dist/SEST_Integration"
MODS = ROOT / "mods-source"
VANILLA = MODS / "_vanilla/original"
KINDS = ("aircraft", "vessels", "submarines")
G = 9.81
KN_PER_MACH = 661.5  # sea level, ISA


# MNO's own ships on another ship's hull, sizes included (integration/common/ras.py,
# integration/ran-fleet/build_fleet.py). Until MNO 1.2.27 their names said "(stand-in)".
STAND_INS = {"usn_taoe_supply", "usn_take_lewis_clark", "usn_tao_kaiser", "jmsdf_aoe_mashuu", "rn_aor_tide",
             "plan_aor_type901", "plan_aor_type903a", "rfn_aor_pashin", "ran_lsd_choules", "ran_aor_supply",
             "ran_opv_arafura"}


def load_order():
    return [t.strip() for t in (ROOT / "data/load-order.tokens.txt").read_text().splitlines() if t.strip().isdigit()]


def unit_files():
    """{(kind, unit id): (owner, file name)}, first layer in load order wins the owner."""
    out = {}

    def add(base, owner):
        for kind in KINDS:
            d = base / kind
            if not d.is_dir():
                continue
            for f in d.glob("*.ini"):
                uid = f.stem.lower()
                if uid.endswith("_variants") or "squadrons" in uid or uid.startswith("_"):
                    continue
                out.setdefault((kind, uid), (owner, f.name))
    add(DIST, "SEST")
    for tok in load_order():
        add(MODS / tok, f"mod {tok}")
    add(VANILLA, "base game")
    return out


def names():
    """unit id -> {Type, Default}, first in load order wins (language_en/*_names.ini)."""
    out = {}
    for base in [DIST] + [MODS / t for t in load_order()] + [VANILLA]:
        d = base / "language_en"
        if not d.is_dir():
            continue
        for f in sorted(d.glob("*_names.ini")):
            sec, cur = None, {}
            for line in f.read_text(encoding="utf-8", errors="replace").splitlines():
                m = re.match(r"\s*\[([^\]]+)\]", line)
                if m:
                    if sec and sec not in out:
                        out[sec] = cur
                    sec, cur = m.group(1).strip().lower(), {}
                    continue
                m = re.match(r"\s*(Type|Default)\s*=\s*(.*)", line)
                if m and sec:
                    cur[m.group(1)] = m.group(2).strip()
            if sec and sec not in out:
                out[sec] = cur
    return out


def usage(ids):
    """How many times MNO's missions, campaigns and the GCO world campaign name each unit."""
    use = Counter()
    tok = re.compile(r"[A-Za-z0-9_\-\.]+")
    files = (list((DIST / "missions").rglob("*.ini")) + list((DIST / "campaigns").rglob("*.ini"))
             + list((DIST / "dynamic_campaigns").rglob("campaign.json"))
             + list((DIST / "legacy_campaigns").rglob("*.ini")))
    for p in files:
        for t in tok.findall(p.read_text(encoding="utf-8", errors="replace")):
            if t.lower() in ids:
                use[t.lower()] += 1
    return use


def num(v):
    if v is None:
        return None
    m = re.match(r"\s*(-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)", str(v))
    return float(m.group(1)) if m else None


AIR_KEYS = ("UnitType", "WingSpan", "EmptyMass", "MaxFuel", "PerEngineMaxThrust", "PerEngineMaxAfterburnerThrust",
            "PerEngineMaxPower", "EngineCount", "Ceiling", "CruiseAltitude", "MaxSpeedAtSeaLevel", "MachLimit",
            "SpeedAndRange_Cruise")
SEA_KEYS = ("UnitType", "Length", "Beam", "Displacement", "MaxForwardVelocity")


def read(kind, fname):
    e = effective(f"{kind}/{fname}")
    if e is None:
        return None
    vals, where = {}, {}
    for key in (AIR_KEYS if kind == "aircraft" else SEA_KEYS):
        for sec in e.order:
            v = e.get(sec, key)
            if v is not None:
                vals[key] = v
                src = e.set_by(sec, key)
                where[key] = str(Path(src).relative_to(ROOT)) if src else ""
                break
    return vals, where


def collect():
    nm = names()
    rows = []
    for (kind, uid), (owner, fname) in sorted(unit_files().items()):
        got = read(kind, fname)
        if not got:
            continue
        vals, where = got
        n = nm.get(uid, {})
        rows.append({"unit_id": uid, "kind": kind, "owner": owner, "vals": vals, "where": where,
                     "type": (n.get("Type", "").split(",")[0].strip().upper()),
                     "name": n.get("Default", "").split(",")[0].strip()})
    return rows


def thrust_to_weight(v):
    if num(v.get("PerEngineMaxPower")):
        return None  # turboprop: thrust is derived from power, not comparable
    t = num(v.get("PerEngineMaxAfterburnerThrust")) or num(v.get("PerEngineMaxThrust"))
    m = (num(v.get("EmptyMass")) or 0) + (num(v.get("MaxFuel")) or 0)
    return t * (num(v.get("EngineCount")) or 1) / (m * G) if t and m else None


def fuel_fraction(v):
    e, f = num(v.get("EmptyMass")), num(v.get("MaxFuel"))
    return f / (e + f) if e and f else None


def density(v):
    L, B, D = num(v.get("Length")), num(v.get("Beam")), num(v.get("Displacement"))
    return D / (L * B) if L and B and D else None


def checks(rows, use):
    flags = []

    def flag(r, kind, check, detail, key):
        flags.append({"unit_id": r["unit_id"], "unit_kind": r["kind"], "type": r["type"], "name": r["name"],
                      "owner": r["owner"], "uses": use.get(r["unit_id"], 0), "kind": kind, "check": check,
                      "detail": detail, "file": r["where"].get(key, "")})

    fixed = [r for r in rows if r["kind"] == "aircraft" and r["vals"].get("UnitType") in ("Aircraft", "VTOL")]
    heli = [r for r in rows if r["kind"] == "aircraft" and r["vals"].get("UnitType") == "Helicopter"]
    base = [r for r in fixed if r["owner"] == "base game"]
    base_h = [r for r in heli if r["owner"] == "base game"]
    sl_max = max(num(r["vals"].get("MaxSpeedAtSeaLevel")) or 0 for r in base)
    ceil_max = sorted(num(r["vals"].get("Ceiling")) or 0 for r in base)[-9]  # all but the MiG-25 family
    ff = [fuel_fraction(r["vals"]) for r in base if fuel_fraction(r["vals"])]
    tw = [thrust_to_weight(r["vals"]) for r in base if thrust_to_weight(r["vals"])]
    h_sl = max(num(r["vals"].get("MaxSpeedAtSeaLevel")) or 0 for r in base_h)
    h_ceil = max(num(r["vals"].get("Ceiling")) or 0 for r in base_h)
    for r in fixed:
        if r["owner"] == "base game":
            continue
        v = r["vals"]
        sl, ml = num(v.get("MaxSpeedAtSeaLevel")), num(v.get("MachLimit"))
        ce, ca = num(v.get("Ceiling")), num(v.get("CruiseAltitude"))
        jet = not num(v.get("PerEngineMaxPower")) and (ce or 0) >= 37000
        if jet and sl and ml and sl / KN_PER_MACH > ml * 1.05:
            # MachLimit is the limit at 37,000 ft; a propeller aircraft or one that cannot reach that
            # height may well be faster at sea level, a jet that climbs there may not
            flag(r, "contradiction", "faster at sea level than its own Mach limit",
                 f"MaxSpeedAtSeaLevel {sl:g} kn is Mach {sl / KN_PER_MACH:.2f}; MachLimit {ml:g}", "MaxSpeedAtSeaLevel")
        cruise = num(v.get("SpeedAndRange_Cruise"))
        if cruise and ml and cruise < 5 and cruise > ml:
            flag(r, "contradiction", "cruises faster than its own Mach limit",
                 f"SpeedAndRange_Cruise {v['SpeedAndRange_Cruise']}; MachLimit {ml:g}", "SpeedAndRange_Cruise")
        if ce and ca and ca > ce:
            flag(r, "contradiction", "cruise altitude above its ceiling", f"CruiseAltitude {ca:g} ft; Ceiling {ce:g} ft",
                 "Ceiling")
        if sl and sl > sl_max * 1.02:
            flag(r, "outlier", "faster at sea level than any base-game aircraft",
                 f"MaxSpeedAtSeaLevel {sl:g} kn (Mach {sl / KN_PER_MACH:.2f}); base game at most {sl_max:g} kn",
                 "MaxSpeedAtSeaLevel")
        if ce and ce > ceil_max:
            flag(r, "outlier", "higher ceiling than any base-game aircraft but the MiG-25",
                 f"Ceiling {ce:g} ft; base game otherwise at most {ceil_max:g} ft", "Ceiling")
        f = fuel_fraction(v)
        if f and (f > max(ff) * 1.05 or f < min(ff) * 0.9):
            flag(r, "outlier", "fuel fraction outside the base game's range",
                 f"MaxFuel {num(v['MaxFuel']):g} kg of {num(v['MaxFuel']) + num(v['EmptyMass']):g} kg = {f:.2f}; "
                 f"base game {min(ff):.2f}-{max(ff):.2f}", "MaxFuel")
        t = thrust_to_weight(v)
        if t and (t > max(tw) * 1.1 or t < min(tw) * 0.9):
            flag(r, "outlier", "thrust-to-weight outside the base game's range",
                 f"{t:.2f} at full internal fuel ({num(v.get('EngineCount')) or 1:g} x "
                 f"{num(v.get('PerEngineMaxAfterburnerThrust')) or num(v.get('PerEngineMaxThrust')):g} N); "
                 f"base game {min(tw):.2f}-{max(tw):.2f}", "PerEngineMaxThrust")
    for r in heli:
        if r["owner"] == "base game":
            continue
        sl, ce = num(r["vals"].get("MaxSpeedAtSeaLevel")), num(r["vals"].get("Ceiling"))
        if sl and sl > h_sl * 1.05:
            flag(r, "outlier", "faster than any base-game helicopter",
                 f"MaxSpeedAtSeaLevel {sl:g} kn; base game at most {h_sl:g} kn", "MaxSpeedAtSeaLevel")
        if ce and ce > h_ceil * 1.05:
            flag(r, "outlier", "higher ceiling than any base-game helicopter",
                 f"Ceiling {ce:g} ft; base game at most {h_ceil:g} ft", "Ceiling")
    ships = [r for r in rows if r["kind"] != "aircraft"]
    by_type = defaultdict(list)
    for r in ships:
        if r["owner"] == "base game" and r["type"]:
            by_type[r["type"]].append(r)
    for r in ships:
        if r["owner"] == "base game" or len(by_type.get(r["type"], [])) < 3:
            continue
        ref = by_type[r["type"]]
        spd = num(r["vals"].get("MaxForwardVelocity"))
        sp = [num(x["vals"].get("MaxForwardVelocity")) for x in ref if num(x["vals"].get("MaxForwardVelocity"))]
        if spd and sp and (spd > max(sp) * 1.1 or spd < min(sp) * 0.85):
            flag(r, "outlier", f"top speed outside every base-game {r['type']}",
                 f"MaxForwardVelocity {spd:g} kn; base game {r['type']} {min(sp):g}-{max(sp):g} kn ({len(sp)} units)",
                 "MaxForwardVelocity")
        d = density(r["vals"])
        ds = [density(x["vals"]) for x in ref if density(x["vals"])]
        if d and ds and (d > max(ds) * 1.25 or d < min(ds) * 0.75):
            v = r["vals"]
            flag(r, "outlier", f"displacement for its length and beam outside every base-game {r['type']}",
                 f"{num(v['Displacement']):g} t on {num(v['Length']):g} x {num(v['Beam']):g} m = {d:.2f} t/m2; "
                 f"base game {r['type']} {min(ds):.2f}-{max(ds):.2f}", "Displacement")
    return flags


def YEARS(r):
    return {t for t in tokens(r) if re.fullmatch(r"(19|20)\d\d", t)}


def tokens(r):
    """Designation-like tokens (with a digit) of the unit id and short name: p8, 054a, mh60r, f35c."""
    words = re.split(r"[_\s,/()]+", (r["unit_id"] + " " + r["name"]).lower())
    # a designation split by an underscore: usn_p_8a is a P-8A like usn_p8
    words += ["".join(m) for m in re.findall(r"(?<![a-z0-9])([a-z]{1,2})_(\d+[a-z]?)(?![a-z0-9])", r["unit_id"].lower())]
    return {w.replace("-", "").replace(".", "") for w in words if re.search(r"\d", w) and len(w) >= 2}


def base_name(r):
    """'Arleigh Burke-class (Flight IIA-2000)' -> 'arleighburke'."""
    n = re.sub(r"\(.*?\)", "", r["name"].lower())
    n = re.sub(r"\b(class|type)\b|-class", "", n)
    return re.sub(r"[^a-z0-9]", "", n)


def same_family(a, b):
    """Variants of one airframe or hull: a shared designation (p8 / p8a) or the same class name."""
    na, nb = base_name(a), base_name(b)
    if a["name"] and b["name"] and min(len(na), len(nb)) >= 5 and (na.startswith(nb) or nb.startswith(na)):
        return True
    ta, tb = tokens(a) - YEARS(a), tokens(b) - YEARS(b)
    return any(x.startswith(y) or y.startswith(x) for x in ta for y in tb if min(len(x), len(y)) >= 2)


def clusters(g):
    parent = list(range(len(g)))

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    for i in range(len(g)):
        for j in range(i + 1, len(g)):
            if same_family(g[i], g[j]):
                parent[root(i)] = root(j)
    out = defaultdict(list)
    for i, r in enumerate(g):
        out[root(i)].append(r)
    return list(out.values())


def copies(rows, use):
    groups = defaultdict(list)
    for r in rows:
        v = r["vals"]
        if r["kind"] == "aircraft":
            key = (num(v.get("EmptyMass")), num(v.get("MaxFuel")))
        else:
            key = (num(v.get("Length")), num(v.get("Beam")), num(v.get("Displacement")))
        if all(key):
            groups[(r["kind"] == "aircraft",) + key].append(r)
    out = []
    for key, g in groups.items():
        cl = clusters(g)
        if len(cl) < 2:
            continue
        stand_in = sum(1 for c in cl if all("stand-in" in r["name"].lower() or r["unit_id"] in STAND_INS for r in c))
        out.append({"kind": "aircraft" if key[0] else "ship",
                    "note": "stand-in hulls named as such" if stand_in >= len(cl) - 1 else "",
                    "shared": ("EmptyMass {:g}, MaxFuel {:g}" if key[0] else "Length {:g}, Beam {:g}, Displacement {:g}")
                    .format(*key[1:]),
                    "uses": sum(use.get(r["unit_id"], 0) for r in g), "families": len(cl), "units": len(g),
                    "members": " | ".join("; ".join(f"{r['unit_id']} ({r['name'] or '?'}, {r['owner']})" for r in c)
                                          for c in cl)})
    return sorted(out, key=lambda x: -x["uses"])


def guard(rows):
    """Flags on values that an SEST pack itself sets: the part of this audit SEST can be held to.

    [{subject, check, detail, file}]: pass 1's checks where the flagged key comes from an
    integration/ file, and copy groups where an SEST file sets the shared mass or hull of a
    different family. tools/tests/test_unit_stat_guard.py compares them with a reviewed baseline."""
    out = []
    for f in checks(rows, {}):
        if f["file"].startswith("integration/"):
            out.append({"subject": f["unit_id"], "check": f["check"], "detail": f["detail"], "file": f["file"]})
    for g in copies(rows, {}):
        if g["note"]:
            continue
        ids = {m.split(" (")[0] for fam in g["members"].split(" | ") for m in fam.split("; ")}
        keys = ("EmptyMass", "MaxFuel") if g["kind"] == "aircraft" else ("Length", "Beam", "Displacement")
        for r in rows:
            if r["unit_id"] in ids and all(r["where"].get(k, "").startswith("integration/") for k in keys):
                out.append({"subject": r["unit_id"], "check": "another family's exact numbers",
                            "detail": g["shared"], "file": r["where"][keys[0]]})
    return out


def main():
    rows = collect()
    use = usage({r["unit_id"] for r in rows})
    flags = sorted(checks(rows, use), key=lambda x: (-x["uses"], x["unit_id"], x["check"]))
    groups = copies(rows, use)
    for path, data in ((HERE / "CONSISTENCY.csv", flags), (HERE / "COPIES.csv", groups)):
        with path.open("w", encoding="utf-8", newline="") as fh:
            w = csv.DictWriter(fh, fieldnames=list(data[0]), lineterminator="\n")
            w.writeheader()
            w.writerows(data)
    c = Counter(f["kind"] for f in flags)
    print(f"{len(rows)} units read; {len(flags)} flags ({dict(c)}) on {len({f['unit_id'] for f in flags})} units; "
          f"{len(groups)} groups of different units sharing values")


if __name__ == "__main__":
    main()
