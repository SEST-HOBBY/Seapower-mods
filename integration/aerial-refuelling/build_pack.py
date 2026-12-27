#!/usr/bin/env python3
"""SEST Aerial Refuelling: realistic tankers and receivers for the game's air-to-air refuelling.

Sea Power 0.9.3 (build 261216) already flies a realistic join-up: receivers
wait on the tanker's wing, move to pre-contact, close slowly, connect, take
fuel and re-form (RefuelTask, AerialRefuelingGeometry). What it cannot fix is
the data each mod supplies, and the 19 Dec 2026 audit found every modern
tanker in MNO wrong somewhere: the KC-46 and KC-10A Extender mods cannot tank
at all, the MRTTs give 13 t, several tankers carry a spare tank on top of
their own fuel, no modded tanker places its hoses or boom where its model has
them, and about 100 aircraft carry a probe or receptacle the game does not
know about.

Inputs:
  tankers.py      per tanker: systems, rates, speed bands, attach points and
                  hose exits (from the unit's own submodels or measured from
                  its OBJ model), fuel it can give; booms to animate.
  receivers.tsv   aircraft whose receiving system is missing or wrong.

One `#!extend` stub per aircraft in aircraft_overwrite/, setting only the
keys being changed, each with its reason and source. All extends of a unit
are read before the unit file and the first value of a key wins
(integration/common/effective_ini.py), so a stub overrides the author's value
without copying the file. A key another SEST pack's extend already sets is
left out and listed in REVIEW.md: two SEST stubs setting one key would depend
on file order.

Booms: the game animates a boom only on a submodel named "Boom" (telescoping
"Boom_Extension"); the MRTT, KC-46, KC-10A and KC-135 mods name theirs
otherwise, so their stubs point the submodel list at a "Boom" copy of the
author's section. The direction the game swings a boom along comes from its
children; models whose boom mesh is drawn sloping up get an empty Boom_Axis
child at the measured tip so the boom swings along its own length.

Receive cap: a boom delivers 50 to 60 kg/s, but a fighter takes about
1,800 lb/min (JBER); boom receivers lighter than 30 t empty get
MaxReceiveRate so a top-up takes minutes, not seconds. Set
FIGHTER_RECEIVE_CAP to None to leave receivers uncapped.

Usage (repo root):  python3 integration/aerial-refuelling/build_pack.py
"""
import csv
import importlib.util
import re
import shutil
import sys
from collections import OrderedDict
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = HERE / "SEST_Aerial_Refuelling"
RECEIVERS = HERE / "receivers.tsv"
REVIEW = HERE / "REVIEW.md"
sys.path.insert(0, str(ROOT / "integration"))
from common.effective_ini import effective, header_directives, layer_roots  # noqa: E402

_spec = importlib.util.spec_from_file_location("aerial_refuelling_tankers", HERE / "tankers.py")
tankers = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(tankers)
sys.path.insert(0, str(ROOT / "integration" / "world-sandbox"))
from own_aircraft import OWN  # noqa: E402

SUFFIX = "_SEST_aar"
FIGHTER_RECEIVE_CAP = 14       # kg/s, about 1,800 lb/min
FIGHTER_EMPTY_MASS_KG = 30000  # lighter than this empty = fighter-sized receiver
CAP_SOURCE = "https://www.jber.jb.mil/News/Articles/Article/292105/fast-and-efficient-refueling"
BOOM_AXIS = "Boom_Axis"

INFO_INI = """[Language_en]
Name=SEST Aerial Refuelling
Description=Realistic air-to-air refuelling data for MNO: the KC-46, KC-10A, KC-135, A330 MRTT, A400M, KC-130J, Il-78, Y-20 and MQ-25 tankers get published transfer rates, hoses and booms where their models have them, booms that move, and fuel that comes out of their own tanks; about 100 aircraft that carry a probe or receptacle can now take fuel. Each value cites its source in the stub that sets it. One extend per aircraft; no author file is copied.

[Compatibility]
ApproximateVersion=0.9.3
"""

# Looked at and left alone: not enough evidence to change them (REVIEW.md lists them).
NOT_CHANGED = [
    ("rok_f-50_ph, rok_t-50_tha", "listed as boom receivers; only the FA-50 Block 20 gains a probe, and the T-50TH has none known; left for a sourced fix"),
    ("usaf_ac-130a_83", "listed as a boom receiver; no source for a receptacle on this variant"),
    ("se_jas-39", "JAS 39A/B had no probe, the C/D do; the file does not say which"),
    ("plan_kj500a", "a probe is reported on the KJ-500A but not confirmed in a source"),
    ("wp_su-24mp", "not sure the MP kept the probe"),
    ("fr_rafale_m_tanker", "gives 13 t from a 10.6 t fighter; needs its loadout fuel studied before a fix"),
    ("plaaf_yy-20a MaxFuel", "110 t here, Wikipedia says about 90 t; a stat-audit item, not changed here"),
    ("planaf_j-15 buddy pod", "13 kg/s from a UPAZ-style buddy pod; no published rate to check it against"),
    ("wp_tu-16n", "no TankerSystems; how this hose tanker should look needs its model studied"),
    ("helicopters", "the game cannot refuel helicopters in flight yet, so their probes stay unused"),
    ("probe tips and receptacles", "124 probe and 38 boom receivers have no measured contact point; the game estimates one from the model (phase 2)"),
]


def is_sest_extend(path):
    p = Path(path)
    try:
        rel = p.resolve().relative_to(ROOT / "integration")
    except ValueError:
        return False
    return rel.parts[0] != HERE.name and any(kind == "extend" for kind, _ in header_directives(p))


def pack_of(path):
    return Path(path).resolve().relative_to(ROOT / "integration").parts[0]


def owner(path):
    if not path:
        return "-"
    rel = Path(path).resolve().relative_to(ROOT).as_posix().split("/")
    if rel[0] == "integration":
        return f"SEST {rel[1]}"
    if rel[0] == "mods-source":
        return "base game" if rel[1] == "_vanilla" else f"mod {rel[1]}"
    return "/".join(rel)


def supply_sections(e):
    """[(section, key prefix)] holding an aerial RefuelSystem supply block."""
    out = []
    for sec in e.order:
        if (e.get(sec, "SystemName") or "").strip() == "RefuelSystem" and e.get(sec, "FuelLoadSpeed"):
            out.append((sec, ""))
        elif (e.get(sec, "SupplySystem_SystemName") or "").strip() == "RefuelSystem":
            out.append((sec, "SupplySystem_"))
    return out


def tanker_sections(e):
    secs = [s for s in e.order if s.startswith("AerialRefueling") and e.get(s, "TankerSystems")]
    return secs or ["AerialRefueling"]


def variants_setting(e, key):
    return [s for s in e.order if s.startswith("AerialRefueling") and s != "AerialRefueling"
            and e.get(s, key) is not None]


class Stub:
    def __init__(self, unit, e):
        self.unit, self.e = unit, e
        self.sections = OrderedDict()
        self.notes = []  # (section, key, was, now, setter, why, source)

    def set(self, sec, key, value, why, source):
        old = self.e.get(sec, key)
        setter = self.e.set_by(sec, key)
        cur = self.sections.get(sec, {})
        if key in cur:
            return None
        self.sections.setdefault(sec, OrderedDict())[key] = value
        self.notes.append((sec, key, old, value, setter, why, source))
        return True


def plan_unit(unit, rows, left):
    e = effective(f"aircraft/{unit}.ini", exclude=(OUT,))
    if e is None:
        left.append((unit, "-", "no layer ships this aircraft any more"))
        return None
    stub = Stub(unit, e)
    for sec, key, value, why, source in rows:
        if sec == "@supply":
            targets = [(s, p + key) for s, p in supply_sections(e)]
            if not targets:
                left.append((unit, key, "no RefuelSystem supply block to change"))
                continue
        elif sec == "@tanker":
            targets = [(s, key) for s in tanker_sections(e)]
        else:
            targets = [(sec, key)]
        # a value set in [AerialRefueling] is overridden by a loadout variant that sets the key too
        more = []
        for s, k in targets:
            if s == "AerialRefueling":
                more += [(v, k) for v in variants_setting(e, k) if (v, k) not in targets]
        for s, k in targets + more:
            setter = e.set_by(s, k)
            if setter and is_sest_extend(setter):
                left.append((unit, f"[{s}] {k}", f"set by another SEST stub ({pack_of(setter)}); change it there"))
                continue
            cur = e.get(s, k)
            if cur is not None and cur.strip().lower() == str(value).strip().lower():
                continue
            stub.set(s, k, value, why, source)
    return stub


def submodel_keys(e):
    """[(section, key, value)] of the submodel list the game reads."""
    if e.has_section("Submodels"):
        return [("Submodels", k, v) for k, v in e.data["Submodels"].items()]
    return [("Models", k, v) for k, v in (e.data.get("Models") or {}).items() if re.match(r"SubModel\d+$", k, re.I)]


def plan_rename(stub, old, ext, tip, left):
    """Point the submodel list at Boom/Boom_Extension copies of `old`/`ext`; add Boom_Axis at `tip`."""
    e, unit = stub.e, stub.unit
    keys = submodel_keys(e)
    names = {v.strip().lower(): (s, k) for s, k, v in keys}
    if "boom" in names:
        return  # already animated
    if old.lower() not in names or (ext and ext.lower() not in names):
        left.append((unit, "Boom", f"no {old} submodel to rename"))
        return
    if tip and keys[0][0] != "Submodels":
        left.append((unit, "Boom_Axis", "submodels are listed in [Models]; adding one would renumber them"))
        return
    renames = [(old, "Boom")] + ([(ext, "Boom_Extension")] if ext else [])
    # anything else naming the old submodels (animations, damage) would break
    olds = {o.lower() for o, _ in renames}
    others = [f"[{s}] {k}" for s in e.order for k, v in e.data[s].items()
              if s not in ("Submodels", "Models") and s.lower() not in olds
              and k.lower() not in ("parent", "mesh", "rootmesh")
              and v.strip().lower() in olds]
    if others:
        left.append((unit, "Boom", f"{old} is referenced elsewhere ({', '.join(others)}); not renamed"))
        return
    why = ("the game animates a boom only on a submodel named Boom (and telescopes Boom_Extension); "
           "this points the model's own boom at that name")
    src = tankers.GAME
    for o, n in renames:
        s, k = names[o.lower()]
        stub.set(s, k, n, f"{o} becomes {n}: {why}", src)
    for o, n in renames:
        for k, v in e.data[o].items():
            val = v
            if k.lower() == "parent":
                val = dict((a.lower(), b) for a, b in renames).get(v.strip().lower(), v)
            stub.set(n, k, val, f"copy of the author's [{o}]", "the author's own unit file")
    for s in e.order:
        par = (e.get(s, "Parent") or "").strip().lower()
        if par == old.lower() and s not in {o for o, _ in renames}:
            stub.set(s, "Parent", "Boom", f"{s} hangs on the renamed boom", src)
    if tip:
        sec, boom_key = names[old.lower()]
        # keyed after the boom's own entry, so the boom exists when its child is created
        stub.set(sec, f"{boom_key}_SEST_Axis", BOOM_AXIS,
                 "empty child at the boom's tip: the game swings a boom along its farthest child", src)
        stub.set(BOOM_AXIS, "Parent", "Boom", "child of the boom", src)
        stub.set(BOOM_AXIS, "Position", tankers.fmt(tip),
                 "tip of the stowed boom mesh, relative to its hinge", tankers.OBJ)


def read_receivers():
    with RECEIVERS.open(encoding="utf-8", newline="") as fh:
        return list(csv.DictReader(fh, delimiter="\t"))


def all_aircraft():
    names = set()
    for root in layer_roots(exclude=(OUT,)):
        d = Path(root) / "aircraft"
        if d.is_dir():
            names |= {p.stem for p in d.glob("*.ini") if not p.stem.endswith("_squadrons")}
    # MNO's own-flag aliases take their base's patch (own_aircraft.py --patches).
    return sorted(names - set(OWN))


def receivers_of(e, stub=None):
    out = set()
    for s in e.order:
        if s.startswith("AerialRefueling"):
            v = (stub.sections.get(s, {}).get("ReceiverSystems") if stub else None) or e.get(s, "ReceiverSystems")
            if v:
                out |= {x.strip() for x in v.split(",") if x.strip() and x.strip() != "None"}
    if stub and "AerialRefueling" in stub.sections and "ReceiverSystems" in stub.sections["AerialRefueling"]:
        v = stub.sections["AerialRefueling"]["ReceiverSystems"]
        out = {x.strip() for x in v.split(",") if x.strip() and x.strip() != "None"}
    return out


def plan():
    stubs, left = OrderedDict(), []
    real = {n.lower(): n for n in all_aircraft()}  # file names keep the author's case (barakII, f-15e_SE)
    for unit in tankers.TANKERS:
        e = effective(f"aircraft/{unit}.ini", exclude=(OUT,))
        if e is None:
            left.append((unit, "-", "no layer ships this aircraft any more"))
            continue
        stub = plan_unit(unit, tankers.rows(unit, e), left)
        if unit in tankers.RENAMES:
            old, ext, tip = tankers.RENAMES[unit]
            plan_rename(stub, old, ext, tip, left)
        stubs[unit] = stub
    for r in read_receivers():
        unit = real.get(r["unit"].lower(), r["unit"])
        row = ("AerialRefueling", "ReceiverSystems", r["systems"], r["note"], r["source"])
        if unit in stubs:
            s = stubs[unit]
            sub = plan_unit(unit, [row], left)
            if sub:
                for n in sub.notes:
                    s.set(n[0], n[1], n[3], n[5], n[6])
        else:
            s = plan_unit(unit, [row], left)
            if s:
                stubs[unit] = s
    if FIGHTER_RECEIVE_CAP:
        for unit in all_aircraft():
            e = stubs[unit].e if unit in stubs else effective(f"aircraft/{unit}.ini", exclude=(OUT,))
            if e is None or "Boom" not in receivers_of(e, stubs.get(unit)):
                continue
            try:
                empty = float(re.findall(r"-?\d+(?:\.\d+)?", e.get("Performance", "EmptyMass") or "")[0])
            except IndexError:
                continue
            if empty >= FIGHTER_EMPTY_MASS_KG or any(e.get(s, "MaxReceiveRate") for s in e.order
                                                     if s.startswith("AerialRefueling")):
                continue
            stub = stubs.get(unit) or Stub(unit, e)
            setter = e.set_by("AerialRefueling", "ReceiverSystems")
            stub.set("AerialRefueling", "MaxReceiveRate", str(FIGHTER_RECEIVE_CAP),
                     f"a fighter on a boom takes about 1,800 lb/min, so a top-up takes minutes "
                     f"({empty / 1000:g} t empty)", CAP_SOURCE)
            stubs[unit] = stub
    return OrderedDict((u, s) for u, s in stubs.items() if s.sections), left


def stub_text(stub):
    target = f"aircraft/{stub.unit}.ini"
    lines = [f"#!extend {target}",
             f"# SEST Aerial Refuelling - {stub.unit}.",
             "# Generated by integration/aerial-refuelling/build_pack.py from tankers.py and receivers.tsv - "
             "edit those, not this file."]
    for sec, key, old, new, setter, why, source in stub.notes:
        lines.append(f"# [{sec}] {key}: {old if old is not None else '(unset)'} ({owner(setter)}) -> {new}. {why}.")
        lines.append(f"#   Source: {source}")
    for sec, keys in stub.sections.items():
        lines += ["", f"[{sec}]"] + [f"{k}={v}" for k, v in keys.items()]
    return "\n".join(lines) + "\n"


def write_review(stubs, left):
    n = sum(len(s.notes) for s in stubs.values())
    tank = [u for u in stubs if u in tankers.TANKERS]
    lines = ["# SEST Aerial Refuelling", "",
             "Generated by `build_pack.py`; do not edit. Each row is one value this pack sets, with the value it "
             "replaces, who set that value, why, and the source. How the game refuels and the audit behind this "
             "pack: the write-up linked from README.md.", "",
             f"{n} values in {len(stubs)} aircraft ({len(tank)} tankers); {len(left)} left out by the build.", ""]
    for title, units in (("Tankers", tank), ("Receivers", [u for u in stubs if u not in tankers.TANKERS])):
        lines += [f"## {title}", "", "| Aircraft | Section | Key | Was | Now | Was set by | Why | Source |",
                  "|---|---|---|---|---|---|---|---|"]
        for u in units:
            for sec, key, old, new, setter, why, source in stubs[u].notes:
                src = f"[link]({source})" if source.startswith("http") else source
                lines.append(f"| {u} | {sec} | {key} | {old if old is not None else ''} | {new} | {owner(setter)} "
                             f"| {why} | {src} |")
        lines.append("")
    if left:
        lines += ["## Left out by the build", "", "| Aircraft | Key | Why |", "|---|---|---|"]
        lines += [f"| {u} | {k} | {why} |" for u, k, why in left]
        lines.append("")
    lines += ["## Looked at, not changed", "", "| Aircraft | Why |", "|---|---|"]
    lines += [f"| {u} | {why} |" for u, why in NOT_CHANGED]
    lines += [f"| {u} ({what}) | {why} |" for (u, what), why in tankers.EXEMPT.items()]
    REVIEW.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")


def main():
    stubs, left = plan()
    if OUT.exists():
        shutil.rmtree(OUT)
    for unit, s in stubs.items():
        p = OUT / "aircraft_overwrite" / f"{unit}{SUFFIX}.ini"
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(stub_text(s), encoding="utf-8", newline="\n")
    (OUT / "_info.ini").write_text(INFO_INI, encoding="utf-8", newline="\n")
    write_review(stubs, left)
    print(f"SEST Aerial Refuelling: {sum(len(s.notes) for s in stubs.values())} values in {len(stubs)} stubs, "
          f"{len(left)} left out (REVIEW.md)")


if __name__ == "__main__":
    main()
