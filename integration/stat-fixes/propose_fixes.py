#!/usr/bin/env python3
"""Turn the audit's fix list into proposed overrides: writes proposed.tsv.

Run once per audit; a person (or a reviewing session) then moves the rows
worth applying into fixes.tsv, which is the only input build_pack.py reads.
Keeping the two apart breaks the loop: once the pack applies a fix, the
next audit run no longer lists that value as wrong, and a pack built straight
from the fix list would drop the fix again.

    python3 integration/stat-fixes/propose_fixes.py
"""
import csv
import re
from pathlib import Path

HERE = Path(__file__).resolve().parent
REF = HERE.parent / "references"
OUT = HERE / "proposed.tsv"
COLS = ["target", "key", "value", "was", "figure", "published", "source", "article", "file_owner", "number_from",
        "uses", "priority", "note"]
KEY = {"length_m": "Length", "beam_m": "Beam", "displacement_t": "Displacement", "span_m": "WingSpan",
       "empty_kg": "EmptyMass", "fuel_kg": "MaxFuel", "engines": "EngineCount", "thrust_kn": "PerEngineMaxThrust",
       "thrust_ab_kn": "PerEngineMaxAfterburnerThrust", "power_kw": "PerEngineMaxPower", "ceiling_ft": "Ceiling",
       "mass_kg": "Mass", "range_km": "MaxLaunchRange", "speed_kn": "MaxVelocity", "warhead_kg": "Power"}
SCALE = {"thrust_kn": 1000, "thrust_ab_kn": 1000, "power_kw": 1000}


def relations():
    """(a, b) of kg = a * Power^b for missiles and for torpedoes, as WEAPON-REVIEW.md states them."""
    text = (REF / "WEAPON-REVIEW.md").read_text(encoding="utf-8")
    m = re.search(r"kg = ([\d.]+) x Power\^([\d.]+), fitted on \d+ base-game missiles; torpedoes with "
                  r"kg = ([\d.]+) x Power\^([\d.]+)", text)
    a, b, ta, tb = (float(x) for x in m.groups())
    return {"Missile": (a, b), "Torpedo": (ta, tb)}


def fmt(v):
    return f"{v:.0f}" if abs(v - round(v)) < 1e-6 or abs(v) >= 100 else f"{v:.2f}".rstrip("0").rstrip(".")


def main():
    rel = relations()
    types = {r["ammo_id"]: r["type"] for r in csv.DictReader((REF / "WEAPON-REFERENCES.csv").open(encoding="utf-8"))}
    out = []
    for r in csv.DictReader((REF / "FIX-LIST.csv").open(encoding="utf-8")):
        if r["priority"] not in ("1", "2") or r["mapping"] == "internal":
            continue
        if r["recommended"].startswith(("none", "judgement", "check", "keep", "bring")):
            continue
        fig, pv = r["figure"], float(r["published_value"] or 0)
        if not pv or fig in ("range_km",) and r["kind"] == "unit":
            continue
        folder = Path(r["file"]).parent.name.replace("_overwrite", "")
        if r["kind"] == "unit" and fig == "max_speed_kn":
            if folder == "aircraft":
                if r["published_unit"] != "kn at sea level":
                    continue
                key = "MaxSpeedAtSeaLevel"
            else:
                key = "MaxForwardVelocity"
            value = pv
        elif fig == "range_km":
            key, value = "MaxLaunchRange", round(pv / 1.852, 1)
        elif fig == "warhead_kg":
            a, b = rel.get(types.get(r["subject"], "Missile"), rel["Missile"])
            key, value = "Power", max(1, round((pv / a) ** (1 / b)))
        else:
            key, value = KEY[fig], pv * SCALE.get(fig, 1)
        out.append({"target": f"{folder}/{r['subject']}.ini", "key": key, "value": fmt(value), "was": r["game_value"],
                    "figure": fig, "published": f"{r['published_value']} {r['published_unit']}".strip(),
                    "source": r["source"], "article": r["article"], "file_owner": r["owner"],
                    "number_from": r["value_from"], "uses": r["uses"], "priority": r["priority"], "note": ""})
    out.sort(key=lambda r: (r["target"], r["key"]))
    with OUT.open("w", encoding="utf-8", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=COLS, delimiter="\t", lineterminator="\n")
        w.writeheader()
        w.writerows(out)
    print(f"{len(out)} proposed overrides -> {OUT.name}")


if __name__ == "__main__":
    main()
