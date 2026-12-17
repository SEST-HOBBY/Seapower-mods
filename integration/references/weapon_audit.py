#!/usr/bin/env python3
"""Weapons checked against each other and the base game, before any published figure (audit pass 3a).

For every missile and torpedo that a unit placed by MNO carries (build_weapon_references.weapons()):

  same weapon, different numbers
      Mods ship their own copy of a real weapon (the AIM-120D-3 exists in five files). Copies that
      share an in-game designation but disagree on range, speed, mass or warhead by more than the
      reference tolerances are listed together, each with the file that sets the value, so one
      value can be chosen per real weapon.
  off the base game's scale
      `Power` is the game's abstract warhead strength. The base game's largest conventional warhead
      is the R-17 Scud at 100 (Kh-22, 1,000 kg, is 93 to 95); a conventional weapon above that is off
      its scale. Values of 5,000 and more are nuclear yields, listed apart.
      A missile faster than 16,500 kn (about Mach 25, the re-entry speed of an ICBM) or a torpedo
      faster than 80 kn (bar the supercavitating Shkval) cannot be right.
  internal contradictions
      minimum launch range above the maximum; IOC date after FOC date.

Writes WEAPON-CONSISTENCY.csv. Offline; changes no game file.

    python3 integration/references/weapon_audit.py
"""
import csv
import re
import statistics
import sys
from collections import defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_weapon_references as bw  # noqa: E402
import build_unit_references as bur  # noqa: E402

OUT = HERE / "WEAPON-CONSISTENCY.csv"
SPREAD = {"range_km": 1.25, "speed_kn": 1.15, "mass_kg": 1.15, "power": 1.35}
BASE_MAX_POWER = 100.0  # R-17 Scud, the base game's largest conventional warhead
NUCLEAR = 5000.0


def designations():
    """ammo id -> in-game designation (first field of ammunition_names.ini), first in load order wins."""
    out = {}
    for base in [bw.ca.DIST] + [bw.ca.MODS / t for t in bw.ca.load_order()] + [bw.ca.VANILLA]:
        f = base / "language_en" / "ammunition_names.ini"
        if not f.is_file():
            continue
        for line in f.read_text(encoding="utf-8", errors="replace").splitlines():
            m = re.match(r"\s*([^#\[=\s][^=]*)=(.*)", line)
            if m:
                out.setdefault(m.group(1).strip().lower(), m.group(2).split(",")[0].strip())
    return out


def collect():
    des = designations()
    rows = []
    for w in bw.weapons():
        e, g = bw.game(w["ammo_id"], w["file"])
        if not e:
            continue

        def raw(key):
            for s in e.order:
                v = e.get(s, key)
                if v is not None:
                    return bw.first_number(str(v).split("//")[0])
            return None
        rows.append({**w, "designation": des.get(w["ammo_id"], ""), "figures": g,
                     "target": next((str(e.get(s, "TargetType")).split("//")[0].strip() for s in e.order
                                     if e.get(s, "TargetType") is not None), ""),
                     "min_range": raw("MinLaunchRange"), "max_range": raw("MaxLaunchRange"),
                     "ioc": raw("IOCDate"), "foc": raw("FOCDate")})
    return rows


def key_of(designation, ammo_id):
    return re.sub(r"[^a-z0-9]", "", (designation or ammo_id).lower())


def rel(path):
    return str(Path(path).relative_to(bw.ROOT)) if path else ""


GAME_KEY = {"range_km": "MaxLaunchRange", "speed_kn": "MaxVelocity", "mass_kg": "Mass", "power": "Power"}
_origin_cache = {}


def origin(src, figure):
    """For a value an SEST pack sets: the author mod whose file of the same name holds the same line.

    SEST packs fork author files (to add reload flags, fix references); the number then still is
    the author's, and a fix should go to them as well."""
    if not src or "/integration/" not in str(src) or figure not in GAME_KEY:
        return ""
    key = GAME_KEY[figure]
    mine = re.search(rf"^\s*{key}\s*=\s*([-\d.]+)", Path(src).read_text(encoding="utf-8", errors="replace"), re.M)
    if not mine:
        return ""
    name = Path(src).name.lower()
    if name not in _origin_cache:
        _origin_cache[name] = [f for f in list(bw.ca.MODS.glob("*/ammunition/*.ini"))
                               + list(bw.ca.VANILLA.glob("ammunition/*.ini")) if f.name.lower() == name]
    for f in _origin_cache[name]:
        m = re.search(rf"^\s*{key}\s*=\s*([-\d.]+)", f.read_text(encoding="utf-8", errors="replace"), re.M)
        if m and float(m.group(1)) == float(mine.group(1)):
            owner = f.relative_to(bw.ca.MODS).parts[0]
            return "base game" if owner == "_vanilla" else f"mod {owner}"
    return "SEST's own value"


def audit(rows):
    out = []

    def add(r, check, figure, value, detail, group=""):
        src = r["figures"].get(figure, (None, None))[1] if figure in r["figures"] else None
        out.append({"check": check, "group": group, "ammo_id": r["ammo_id"], "designation": r["designation"],
                    "name": r["name"], "type": r["type"], "target": r["target"], "uses": r["uses"],
                    "figure": figure, "value": "" if value is None else f"{value:g}", "detail": detail,
                    "owner": bur.owner(rel(src)), "value_from": origin(src, figure), "file": rel(src)})

    groups = defaultdict(list)
    for r in rows:
        groups[key_of(r["designation"], r["ammo_id"])].append(r)
    for key, g in groups.items():
        if len(g) < 2:
            continue
        for fig, limit in SPREAD.items():
            vals = [(r, r["figures"].get(fig, (None,))[0]) for r in g]
            vals = [(r, v) for r, v in vals if v]
            if len(vals) < 2:
                continue
            lo, hi = min(v for _, v in vals), max(v for _, v in vals)
            if hi / lo <= limit:
                continue
            med = statistics.median(v for _, v in vals)
            for r, v in sorted(vals, key=lambda rv: -rv[0]["uses"]):
                add(r, "same weapon, different numbers", fig, v,
                    f"{len(vals)} copies range {lo:g} to {hi:g} (x{hi / lo:.2f}); this copy {v / med - 1:+.0%} "
                    "against their median", group=g[0]["designation"] or key)
    for r in rows:
        p = r["figures"].get("power", (None,))[0]
        if p and p >= NUCLEAR:
            add(r, "nuclear yield", "power", p, "a nuclear warhead; check which loadouts offer it")
        elif p and p > BASE_MAX_POWER:
            add(r, "warhead off the base game's scale", "power", p,
                f"above the base game's largest conventional warhead (R-17 Scud, {BASE_MAX_POWER:g})")
        v = r["figures"].get("speed_kn", (None,))[0]
        if v and r["type"] == "Missile" and v > 16500:
            add(r, "impossible speed", "speed_kn", v, "faster than Mach 25")
        if v and r["type"] == "Torpedo" and v > 80 and not re.search(r"shkval|va-?111", r["ammo_id"] + r["name"], re.I):
            add(r, "impossible speed", "speed_kn", v, "a torpedo faster than 80 kn (only the Shkval is)")
        if r["min_range"] and r["max_range"] and r["min_range"] > r["max_range"]:
            add(r, "contradiction", "range_km", r["max_range"] * 1.852,
                f"MinLaunchRange {r['min_range']:g} nmi above MaxLaunchRange {r['max_range']:g} nmi")
        if r["ioc"] and r["foc"] and r["ioc"] > r["foc"]:
            add(r, "contradiction", "", None, f"IOCDate {r['ioc']:g} after FOCDate {r['foc']:g}")
    return out, groups


def guard():
    """Flags on weapon values that an SEST pack itself sets (every SEST ammunition file, placed or not).

    [{subject, check, detail, file}]: a warhead off the base game's scale, an impossible speed, and
    two SEST copies of one real weapon that disagree. tools/tests/test_unit_stat_guard.py compares
    them with a reviewed baseline."""
    des = designations()
    rows = []
    for f in sorted({f.name.lower(): f for f in bw.ROOT.glob("integration/*/SEST_*/ammunition/*.ini")}.values()):
        e, g = bw.game(f.stem.lower(), f.name)
        if e:
            rows.append({"ammo_id": f.stem.lower(), "designation": des.get(f.stem.lower(), ""), "figures": g,
                         "type": next((str(e.get(s, "Type")).split("//")[0].strip() for s in e.order
                                       if e.get(s, "Type") is not None), "")})
    out = []

    def sest(r, fig):
        src = r["figures"].get(fig, (None, None))[1]
        return rel(src) if src and rel(src).startswith("integration/") else ""
    for r in rows:
        p, src = r["figures"].get("power", (None,))[0], sest(r, "power")
        if src and p and BASE_MAX_POWER < p < NUCLEAR:
            out.append({"subject": r["ammo_id"], "check": "warhead off the base game's scale",
                        "detail": f"Power {p:g}", "file": src})
        v, src = r["figures"].get("speed_kn", (None,))[0], sest(r, "speed_kn")
        if src and v and r["type"] == "Missile" and v > 16500:
            out.append({"subject": r["ammo_id"], "check": "impossible speed", "detail": f"{v:g} kn", "file": src})
    groups = defaultdict(list)
    for r in rows:
        if r["designation"]:
            groups[key_of(r["designation"], r["ammo_id"])].append(r)
    for g in groups.values():
        for fig, limit in SPREAD.items():
            vals = [(r, r["figures"].get(fig, (None,))[0], sest(r, fig)) for r in g]
            vals = [(r, v, src) for r, v, src in vals if v and src]
            if len(vals) > 1 and max(v for _, v, _ in vals) / min(v for _, v, _ in vals) > limit:
                spread = ", ".join(f"{r['ammo_id']} {v:g}" for r, v, _ in vals)
                for r, v, src in vals:
                    out.append({"subject": r["ammo_id"], "check": f"SEST copies of {r['designation']} disagree on {fig}",
                                "detail": spread, "file": src})
    return out


def main():
    rows = collect()
    out, groups = audit(rows)
    out.sort(key=lambda r: (r["check"], r["group"], -r["uses"], r["ammo_id"], r["figure"]))
    with OUT.open("w", encoding="utf-8", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=list(out[0]), lineterminator="\n")
        w.writeheader()
        w.writerows(out)
    multi = sum(1 for g in groups.values() if len(g) > 1)
    split = len({r["group"] for r in out if r["check"] == "same weapon, different numbers"})
    by = defaultdict(set)
    for r in out:
        by[r["check"]].add(r["ammo_id"])
    print(f"{len(rows)} weapons; {multi} real weapons exist in more than one file, {split} of them disagree")
    for k, v in sorted(by.items()):
        print(f"  {k}: {len(v)} weapons")


if __name__ == "__main__":
    main()
