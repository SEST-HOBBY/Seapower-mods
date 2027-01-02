#!/usr/bin/env python3
"""SEST Stat Fixes: published figures for the unit and weapon values the 18 Dec 2026 audit found wrong.

The owner's direction (17 Dec): unit statistics are to be accurate, judged
critically, across the whole collection. integration/references/ holds the
audit (AUDIT-20261218.md, FIX-LIST.csv); propose_fixes.py turns its fix list
into proposals and curate.py records which of them were applied and why the
others were not. fixes.tsv is the result and the only input here.

One `#!extend` stub per unit or weapon, in <folder>_overwrite/, setting only
the keys being corrected. Sea Power 0.9.3 reads every extend of a unit before
the unit file and the first value of a key wins (integration/common/
effective_ini.py), so a stub corrects an author's file, a SEST fork or a base
game file alike without copying it. MNO loads above every other mod, so its
stubs are read first.

The build refuses nothing silently. A fix is left out, and REVIEW.md says
why, when:
  - no layer ships the unit any more (an author removed or renamed it);
  - another SEST pack's extend already sets that key (change it in that pack:
    two SEST stubs setting one key would depend on file order);
  - a lower ceiling would fall to or below the aircraft's cruise altitude.
A lower ceiling that sits below an altitude step also trims that step, the
way SEST Modern Aircraft does, so the Cruise and Ceiling presets keep their
meaning.

Usage (repo root):  python3 integration/stat-fixes/build_pack.py
"""
import csv
import re
import shutil
import sys
from collections import OrderedDict
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = HERE / "SEST_Stat_Fixes"
FIXES = HERE / "fixes.tsv"
REVIEW = HERE / "REVIEW.md"
sys.path.insert(0, str(ROOT / "integration"))
from common.effective_ini import effective, header_directives  # noqa: E402

SUFFIX = "_SEST_stat"
INFO_INI = """[Language_en]
Name=SEST Stat Fixes
Description=Published figures for unit and weapon values found wrong by MNO's 18 Dec 2026 statistics audit: engines, masses, fuel, ceilings, wing spans and displacements of aircraft and ships, and the range, speed, mass and warhead of missiles and torpedoes. Each value cites its source in the stub that sets it. One extend per unit or weapon; no author file is copied.

[Compatibility]
ApproximateVersion=0.9.3
"""


def read_fixes():
    with FIXES.open(encoding="utf-8", newline="") as fh:
        return list(csv.DictReader(fh, delimiter="\t"))


def is_sest_extend(path):
    """True when `path` is another SEST pack's #!extend stub."""
    p = Path(path)
    try:
        rel = p.resolve().relative_to(ROOT / "integration")
    except ValueError:
        return False
    return rel.parts[0] != HERE.name and any(kind == "extend" for kind, _ in header_directives(p))


def section_of(e, key):
    for sec in e.order:
        if e.get(sec, key) is not None:
            return sec
    return None


def place(e, key):
    """(section, key) a fixes.tsv key names. "Section/Key" says which section, for a
    key several sections carry (a magazine's count, one launcher's cells)."""
    sec, _, name = key.rpartition("/")
    if sec:
        return (sec if e.get(sec, name) is not None else None), name
    return section_of(e, name), name


def numbers(text):
    return [float(x) for x in re.findall(r"-?\d+(?:\.\d+)?", text or "")]


def plan():
    """{target: {"id", "folder", "sections": {sec: {key: (value, row)}}}}, [(row, reason)] left out."""
    stubs, left = OrderedDict(), []
    fixes = read_fixes()
    # a cruise altitude corrected in the same list is the one a new ceiling has to clear
    new_cruise = {r["target"]: float(r["value"]) for r in fixes if r["key"] == "CruiseAltitude"}
    for r in fixes:
        target = r["target"]
        e = effective(target, exclude=(OUT,))
        if e is None:
            left.append((r, "no layer ships this unit any more"))
            continue
        added = r["key"].startswith("+")       # "+Section/Key": a key the author's file does not have
        if added:
            sec, _, key = r["key"][1:].rpartition("/")
            if e.get(sec, key) is not None:
                left.append((r, f"the unit has a {key} key of its own now; drop the + or the row"))
                continue
        else:
            sec, key = place(e, r["key"])
        if sec is None:
            left.append((r, f"the unit has no {r['key']} key to correct"))
            continue
        setter = e.set_by(sec, key)
        if setter and is_sest_extend(setter):
            pack = Path(setter).resolve().relative_to(ROOT / "integration").parts[0]
            left.append((r, f"{r['key']} is set by another SEST stub ({pack}); correct it there"))
            continue
        extra = {}
        if r["key"] == "Ceiling":
            ceiling = float(r["value"])
            cruise = numbers(e.get(section_of(e, "CruiseAltitude") or "", "CruiseAltitude"))
            if target in new_cruise:
                cruise = [new_cruise[target]]
            if cruise and cruise[0] >= ceiling:
                left.append((r, f"the cruise altitude ({cruise[0]:.0f} ft) is not below the new ceiling"))
                continue
            asec = section_of(e, "Altitudes")
            steps = numbers(e.get(asec, "Altitudes")) if asec else []
            if steps and max(steps) >= ceiling:
                if is_sest_extend(e.set_by(asec, "Altitudes") or ""):
                    left.append((r, "an altitude step at or above the new ceiling is set by another SEST stub"))
                    continue
                extra[(asec, "Altitudes")] = ",".join(f"{s:g}" for s in steps if s < ceiling)
        if r["key"] == "CruiseAltitude":
            # The loader adds CruiseAltitude and Ceiling to Altitudes and sorts; the AI and the waypoint
            # menu take the last-but-one entry as "Cruise". A step above the new cruise altitude would
            # take that place, so it goes with the fix (integration/modern-aircraft does not read this pack).
            cruise = float(r["value"])
            asec = section_of(e, "Altitudes")
            steps = numbers(e.get(asec, "Altitudes")) if asec else []
            if steps and max(steps) > cruise:
                if is_sest_extend(e.set_by(asec, "Altitudes") or ""):
                    left.append((r, "an altitude step above the new cruise altitude is set by another SEST stub"))
                    continue
                keep = [s for s in steps if s <= cruise]
                if len(keep) < 2:
                    left.append((r, "fewer than two altitude steps would stay below the new cruise altitude"))
                    continue
                extra[(asec, "Altitudes")] = ",".join(f"{s:g}" for s in keep)
        folder, name = target.split("/", 1)
        unit = name[:-4]
        stub = stubs.setdefault(target, {"id": unit, "folder": folder, "sections": OrderedDict(), "rows": []})
        stub["sections"].setdefault(sec, OrderedDict())[key] = r["value"]
        for (s, k), v in extra.items():
            stub["sections"].setdefault(s, OrderedDict())[k] = v
        stub["rows"].append((r, sec, e.get(sec, key), setter, extra))
    return stubs, left


def owner(path):
    if not path:
        return "?"
    rel = Path(path).resolve().relative_to(ROOT).as_posix()
    parts = rel.split("/")
    if parts[0] == "integration":
        return f"SEST {parts[1]}"
    if parts[0] == "mods-source":
        return "base game" if parts[1] == "_vanilla" else f"mod {parts[1]}"
    return rel


def stub_text(target, stub):
    lines = [f"#!extend {target}",
             f"# SEST Stat Fixes - {stub['id']}. Published figures for values the 18 Dec 2026 audit found wrong.",
             "# Generated by integration/stat-fixes/build_pack.py from fixes.tsv - edit curate.py, not this file."]
    for r, sec, old, setter, extra in stub["rows"]:
        was = "not set" if r["key"].startswith("+") else f"{old} ({owner(setter)})"
        lines.append(f"# {r['key'].lstrip('+')}: {was} -> {r['value']}. Published: {r['published']}.")
        if r.get("note"):
            lines.append(f"#   {r['note']}")
        lines.append(f"#   Source: {r['source']}")
        for (s, k), v in extra.items():
            what = "above the new cruise altitude" if r["key"] == "CruiseAltitude" else "at or above the new ceiling"
            lines.append(f"# {k}: steps {what} dropped -> {v}")
    for sec, keys in stub["sections"].items():
        lines += ["", f"[{sec}]"] + [f"{k}={v}" for k, v in keys.items()]
    return "\n".join(lines) + "\n"


def write_review(stubs, left):
    rows = [x for s in stubs.values() for x in s["rows"]]
    lines = ["# SEST Stat Fixes", "",
             "Generated by `build_pack.py`; do not edit. Each row is one value this pack sets, with the value it "
             "replaces, who set that value and the published source. The audit behind it is "
             "`integration/references/AUDIT-20261218.md`; `curate.py` records why other proposals were not applied "
             "(`not-applied.tsv`).", "",
             f"{len(rows)} values in {len(stubs)} units and weapons; {len(left)} fixes left out by the build.", "",
             "| Unit or weapon | Key | Was | Now | Was set by | Published | Source |", "|---|---|---|---|---|---|---|"]
    for target, s in stubs.items():
        for r, sec, old, setter, extra in s["rows"]:
            src = f"[{r['article'] or 'source'}]({r['source']})" if r["source"] else ""
            who = "the game's default" if r["key"].startswith("+") else owner(setter)
            lines.append(f"| {s['id']} | {r['key'].lstrip('+')} | {old or ''} | {r['value']} | {who} | {r['published']} | {src} |")
    if left:
        lines += ["", "## Left out by the build", "", "| Unit or weapon | Key | Value | Why |", "|---|---|---|---|"]
        for r, why in left:
            lines.append(f"| {r['target']} | {r['key']} | {r['value']} | {why} |")
    REVIEW.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")


def main():
    stubs, left = plan()
    if OUT.exists():
        shutil.rmtree(OUT)
    for target, s in stubs.items():
        p = OUT / f"{s['folder']}_overwrite" / f"{s['id']}{SUFFIX}.ini"
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(stub_text(target, s), encoding="utf-8", newline="\n")
    (OUT / "_info.ini").write_text(INFO_INI, encoding="utf-8", newline="\n")
    write_review(stubs, left)
    print(f"SEST Stat Fixes: {sum(len(s['rows']) for s in stubs.values())} values in {len(stubs)} stubs, "
          f"{len(left)} left out (REVIEW.md)")


if __name__ == "__main__":
    main()
