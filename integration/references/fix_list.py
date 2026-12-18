#!/usr/bin/env python3
"""One fix list from the audit's three passes: what to change, who owns it, and the source.

Reads UNIT-REFERENCES.csv (pass 2), WEAPON-REFERENCES.csv (pass 3b), WEAPON-CONSISTENCY.csv
(pass 3a) and STAT-GUARD-BASELINE.tsv, and writes FIX-LIST.csv: one row per value worth changing,
with

  owner        the SEST pack or Workshop mod whose file the game reads the value from;
  value_from   for a value an SEST pack ships, the author mod whose file of the same name holds
               the same number (SEST forks author files; the author should hear of it too);
  recommended  the published figure in the game's unit, or a note where the game's key does not
               mean what the published figure means;
  priority     1: a value two independent checks call wrong (pass 1 and a published source), or
                  wrong by half or more on a unit or weapon MNO places often;
               2: outside tolerance against a published source;
               3: a judgement call (navies' speed floors, helicopter ceilings, weapon speeds).

Offline; changes no game file.

    python3 integration/references/fix_list.py
"""
import csv
import re
from collections import defaultdict
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
import build_unit_references as bur  # noqa: E402
import consistency_audit as ca  # noqa: E402

OUT = HERE / "FIX-LIST.csv"
MD = HERE / "FIX-LIST.md"
KEY = {"length_m": "Length", "beam_m": "Beam", "displacement_t": "Displacement", "max_speed_kn": None,
       "ceiling_ft": "Ceiling", "span_m": "WingSpan", "empty_kg": "EmptyMass", "fuel_kg": "MaxFuel",
       "engines": "EngineCount", "thrust_kn": "PerEngineMaxThrust", "thrust_ab_kn": "PerEngineMaxAfterburnerThrust",
       "power_kw": "PerEngineMaxPower", "range_km": None, "empty_plus_fuel_kg": "EmptyMass"}
SCALE = {"thrust_kn": 1000, "thrust_ab_kn": 1000, "power_kw": 1000}
_files = {}


def origin(path, key):
    """The author mod whose file of the same name sets the same value as an SEST file, or ''."""
    if not path.startswith("integration/") or not key:
        return ""
    src = ROOT / path
    if not src.is_file():
        return ""
    mine = re.search(rf"^\s*{key}\s*=\s*([-\d.]+)", src.read_text(encoding="utf-8", errors="replace"), re.M)
    if not mine:
        return ""
    folder, name = src.parent.name, src.name.lower()
    if (folder, name) not in _files:
        _files[(folder, name)] = [f for f in list(ca.MODS.glob(f"*/{folder}/*.ini")) + list(ca.VANILLA.glob(f"{folder}/*.ini"))
                                  if f.name.lower() == name]
    for f in _files[(folder, name)]:
        m = re.search(rf"^\s*{key}\s*=\s*([-\d.]+)", f.read_text(encoding="utf-8", errors="replace"), re.M)
        if m and float(m.group(1)) == float(mine.group(1)):
            part = f.relative_to(ca.MODS).parts[0]
            return "base game" if part == "_vanilla" else f"mod {part}"
    return "SEST's own value"


def read(path, delimiter=","):
    if not path.is_file():
        return []
    with path.open(encoding="utf-8", newline="") as fh:
        return list(csv.DictReader(fh, delimiter=delimiter))


# Articles whose specifications describe one variant of a family the game models several of.
VARIANT = {"Lockheed Martin F-35 Lightning II": ("F-35A", r"35a"), "Dassault Rafale": ("Rafale C", r"rafale_c|rafale$"),
           "General Dynamics F-16 Fighting Falcon": ("F-16C Block 50/52", r"16c|bl5|block ?5"),
           "Boeing F/A-18E/F Super Hornet": ("F/A-18E/F", r"18e|18f")}
MASS_FIGS = ("span_m", "empty_kg", "fuel_kg", "empty_plus_fuel_kg", "range_km")
# Engine figures in an infobox that belong to one variant: the unit ids that variant covers.
ENGINE_VARIANT = {"Grumman F-14 Tomcat": ("F-14B/D (General Electric F110); the F-14A flew the TF30", r"14b|14d"),
                  "Boeing RC-135": ("RC-135 re-engined with the CFM F108; early aircraft had the TF33", r"^(?!.*early)")}
# Published figures this audit doubts itself, with the reason; such rows stay judgement calls.
DOUBT = [
    (r"f-15j", "Mitsubishi F-15J", ("thrust_kn", "thrust_ab_kn"),
     "the article's 77.6/111.2 kN fits no F100 model; the F-15J's licence F100-PW-220 gives 64.9 kN dry, as the game has"),
    (r"rafale_m_l|rafale.*f5", "Dassault Rafale", ("thrust_kn", "thrust_ab_kn"),
     "the article gives the M88-2; an F5 standard with the M88 T-REX upgrade (about +20%) would justify more"),
]


WEAPON_DOUBT = [
    (r"aa-10[cd]|r-27e", ("mass_kg",), "the R-27ER/ET (AA-10C/D) weigh about 350 kg; the article gives the R-27R's 253 kg"),
    (r"rim-161d|sm-3.*iia", ("range_km",), "the article gives 1,200 km for Block IIA; 2,500 km is also widely quoted"),
    (r"aim-174", ("mass_kg",), "the air-launched AIM-174B has no Mk 72 booster; the article's 1,497 kg includes it"),
    (r"agm-86b", ("warhead_kg",), "the AGM-86B carries a W80 nuclear warhead; 1,362 kg is the conventional AGM-86C's"),
    (r"gbu-|kab-|paveway|jdam", ("warhead_kg",), "a guided bomb: the published figure is the whole bomb, and the "
                                                 "base game's Power scale is fitted on missile warheads"),
]


def unit_rows(use, types=None):
    types = types or {}
    guard = {(r["subject"], r["status"]) for r in read(HERE / "STAT-GUARD-BASELINE.tsv", "\t")}
    open_ = {s for s, st in guard if st == "open"}
    names = ca.names()
    out = []
    for r in read(HERE / "UNIT-REFERENCES.csv"):
        if r["flag"] != "check":
            continue
        fig, gv, pv = r["figure"], float(r["game_value"] or 0), float(r["published_value"] or 0)
        diff = (gv - pv) / pv if pv and gv else None
        heli = r["kind"] == "aircraft" and (re.search(r"HELICOPTER|ROTOR", types.get(r["unit_id"], "")) or re.search(
            r"heli|rotor|seahawk|lynx|sea king|ka-|mi-|z-\d|nh90|aw101|merlin|camcopter|vsr700|gazelle|cougar|puma|bell",
            r["unit_id"] + " " + r["article"], re.I))
        doubt = next((why for rx, art, figs, why in DOUBT
                      if re.search(rx, r["unit_id"], re.I) and art == r["article"] and fig in figs), "")
        if fig == "empty_plus_fuel_kg":
            rec = f"bring EmptyMass + MaxFuel under {pv:g} kg (maximum take-off weight)"
        elif fig == "max_speed_kn" and r["kind"] == "aircraft":
            rec = "keep unless above the published figure (the game key is the sea-level maximum)" if gv <= pv \
                else f"at most {pv:g} kn"
        elif fig == "range_km":
            rec = "check the cruise range basis (clean internal fuel) before changing"
        elif fig == "power_kw" and not r["game_value"]:
            rec = f"move the value to PerEngineMaxPower ({pv * 1000:g} W published)"
        else:
            k = KEY.get(fig) or ("MaxForwardVelocity" if r["kind"] == "vessel" else "MaxSpeedAtSeaLevel")
            rec = f"{k}={pv * SCALE.get(fig, 1):g}"
        name = names.get(r["unit_id"], {}).get("Default", "")
        variant = VARIANT.get(r["article"])
        engine = ENGINE_VARIANT.get(r["article"])
        if variant and not re.search(variant[1], r["unit_id"], re.I) and fig in MASS_FIGS:
            rec = f"none: the article's figures are the {variant[0]}'s"
            judgement = True
        elif engine and not re.search(engine[1], r["unit_id"], re.I) and fig in ("thrust_kn", "thrust_ab_kn"):
            rec = f"none: the article's engine is the {engine[0]}"
            judgement = True
        elif doubt:
            rec = f"judgement: {doubt}"
            judgement = True
        elif fig == "range_km":
            judgement = True  # the base game's own ranges differ from published ones in 5 of 8 cases
        elif fig == "power_kw" and not r["game_value"]:
            rec = "none unless its speeds are off: the mod models the turboprop with thrust keys"
            judgement = True
        elif "stand-in" in name.lower() and fig in ("length_m", "beam_m", "displacement_t"):
            rec = "none: a stand-in hull named as such keeps the model's dimensions"
            judgement = True
        else:
            judgement = (fig == "ceiling_ft" and heli) or (fig == "max_speed_kn" and r["kind"] == "vessel"
                                                           and abs(diff or 0) < 0.25)
        strong = abs(diff or 0) >= 0.5 or r["unit_id"] in open_ or (
            fig in ("engines", "thrust_kn", "thrust_ab_kn", "power_kw", "empty_plus_fuel_kg") and abs(diff or 0) >= 0.15)
        prio = 3 if judgement else 1 if strong and use.get(r["unit_id"], 0) else 2
        out.append({"priority": prio, "kind": "unit", "subject": r["unit_id"], "figure": fig,
                    "game_value": r["game_value"], "published_value": r["published_value"],
                    "published_unit": r["published_unit"].split(" (")[0], "difference": r["difference"],
                    "recommended": rec, "owner": bur.owner(r["game_file"]),
                    "value_from": origin(r["game_file"], KEY.get(fig)), "uses": use.get(r["unit_id"], 0),
                    "mapping": r["mapping"], "source": r["source"], "article": r["article"], "file": r["game_file"]})
    return out


def weapon_rows():
    """Weapons, read against the base game's own habits: its launchers carry their weapons' published
    mass and a warhead on one Power scale, but fly them below the published top speed and launch them
    well inside the published maximum range (base-game median -34% on range). So a range or speed
    BELOW the published figure is the game's convention, not an error; one ABOVE it is."""
    out = []
    keymap = {"range_km": "MaxLaunchRange", "speed_kn": "MaxVelocity", "mass_kg": "Mass", "warhead_kg": "Power"}
    sheet = read(HERE / "WEAPON-REFERENCES.csv")
    diffs = defaultdict(dict)
    for r in sheet:
        if r["difference"]:
            diffs[r["ammo_id"]][r["figure"]] = float(r["difference"].rstrip("%")) / 100
    # what the base game itself flies for each article: its own copies set the game's convention
    group = lambda art: "Standard missile family" if re.match(r"RIM-(66|67|156|174|161) Standard", art) else art  # noqa: E731
    base_max = defaultdict(float)
    for r in sheet:
        if r["game_value"] and ("_vanilla" in r["game_file"] or (
                r["flag"] == "check" and origin(r["game_file"], keymap[r["figure"]]) == "base game")):
            key = (group(r["article"]), r["figure"])
            base_max[key] = max(base_max[key], float(r["game_value"]))
    for r in sheet:
        if r["flag"] != "check":
            continue
        fig, pv = r["figure"], float(r["published_value"] or 0)
        gv = float(r["game_value"] or 0)
        diff = (gv - pv) / pv if pv else 0
        doubt = next((why for rx, figs, why in WEAPON_DOUBT if re.search(rx, r["ammo_id"], re.I) and fig in figs), "")
        if fig in ("range_km", "speed_kn") and diff < 0:
            continue  # the base game's convention (launch range and flown speed below the published maximum)
        if fig == "speed_kn" and diff <= 0.30:
            continue  # base-game spread on speed is about +-20%
        d = diffs[r["ammo_id"]]
        doubtful = abs(d.get("mass_kg", 0)) > 0.6 and (abs(d.get("range_km", 0)) > 0.6 or abs(d.get("warhead_kg", 0)) > 0.6)
        if fig == "range_km":
            rec = f"MaxLaunchRange at most {pv / 1.852:.0f} nmi (published maximum)"
        elif fig == "speed_kn":
            rec = f"MaxVelocity at most {pv:.0f} kn (published top speed)"
        elif fig == "mass_kg":
            rec = f"Mass={pv:g}"
        else:
            rec = "Power on the base game's scale for the published warhead (see WEAPON-REVIEW.md)"
        base = "_vanilla" in r["game_file"]
        value_from = origin(r["game_file"], keymap[fig])
        bm = base_max.get((group(r["article"]), fig), 0)
        convention = fig in ("range_km", "speed_kn") and gv <= bm * 1.05
        if doubtful:
            rec = "check the article first: mass and range or warhead are all far off (another weapon?)"
        elif base or value_from == "base game":
            rec = "none: the base game's own number"
        elif convention:
            rec = (f"none: the base game's own {group(r['article'])} reaches {bm:.0f} "
                   f"{'km' if fig == 'range_km' else 'kn'}")
        elif doubt:
            rec = f"judgement: {doubt}"
        prio = 3 if (base or doubtful or convention or doubt or value_from == "base game") else \
            1 if abs(diff) >= 0.5 and int(r["uses"]) >= 20 else 2
        out.append({"priority": prio, "kind": "weapon", "subject": r["ammo_id"], "figure": fig,
                    "game_value": r["game_value"], "published_value": r["published_value"], "published_unit": "",
                    "difference": r["difference"], "recommended": rec, "owner": bur.owner(r["game_file"]),
                    "value_from": value_from, "uses": int(r["uses"]),
                    "mapping": "doubtful" if doubtful else "auto",
                    "source": r["source"], "article": r["article"], "file": r["game_file"]})
    return out


def internal_rows(listed):
    """Pass 1 and 3a findings on SEST's own files that the guard baseline holds open: values that
    contradict the unit itself, the base game, or another SEST copy of the same weapon."""
    out = []
    for r in read(HERE / "STAT-GUARD-BASELINE.tsv", "\t"):
        if r["status"] != "open" or (r["subject"], "internal") in listed:
            continue
        listed.add((r["subject"], "internal"))
        out.append({"priority": 1, "kind": "unit" if "/ammunition/" not in r["file"] else "weapon",
                    "subject": r["subject"], "figure": r["check"], "game_value": r["detail"], "published_value": "",
                    "published_unit": "", "difference": "", "recommended": r["note"],
                    "owner": bur.owner(r["file"]), "value_from": "", "uses": 0, "mapping": "internal",
                    "source": "pass 1/3a (AUDIT-20261218.md)", "article": "", "file": r["file"]})
    return out


def link(r):
    if r["source"].startswith("http"):
        return f"[{r['article'] or 'source'}]({r['source']})"
    return r["source"]


def table(rows, cols):
    head = {"subject": "unit or weapon", "figure": "figure", "game_value": "game", "published_value": "published",
            "recommended": "recommended", "owner": "file from", "value_from": "number from", "uses": "uses",
            "source": "source", "difference": "off by"}
    lines = ["| " + " | ".join(head[c] for c in cols) + " |", "|" + "---|" * len(cols)]
    for r in rows:
        cells = [link(r) if c == "source" else str(r[c]).replace("|", "/") for c in cols]
        lines.append("| " + " | ".join(cells) + " |")
    return lines


def write_md(out):
    sest = [r for r in out if r["owner"].startswith("SEST")]
    other = [r for r in out if not r["owner"].startswith("SEST")]
    cols = ["subject", "figure", "game_value", "published_value", "difference", "recommended", "owner", "value_from",
            "uses", "source"]
    lines = ["# Fix list: unit and weapon figures (generated)", "",
             "Generated by `fix_list.py` from UNIT-REFERENCES.csv, WEAPON-REFERENCES.csv and STAT-GUARD-BASELINE.tsv.",
             "Nothing in the game changes from this list; it is the list to decide from.", "",
             f"{len(out)} values: {sum(r['priority'] == 1 for r in out)} priority 1, "
             f"{sum(r['priority'] == 2 for r in out)} priority 2, {sum(r['priority'] == 3 for r in out)} judgement calls. "
             f"{len(sest)} sit in SEST packs (MNO can fix them), {len(other)} in other authors' mods or the base game.", "",
             "Priority 1: wrong by half or more on a unit or weapon MNO places, or found by two independent checks. "
             "Priority 2: outside tolerance against a published source. Priority 3: judgement (navies publish "
             "speeds as floors; helicopter ceilings mix service and hover figures; the base game flies missiles "
             "below their published top speed).", "",
             "`number from`: for a value an SEST pack ships, the author mod whose file of the same name has the "
             "same number (SEST forked it; tell the author too). `uses`: mentions in MNO missions and campaigns.", ""]
    for title, rows in (("MNO's own files (SEST packs)", sest),):
        for p in (1, 2, 3):
            part = [r for r in rows if r["priority"] == p]
            if part:
                lines += [f"## {title}, priority {p} ({len(part)})", ""] + table(part, cols) + [""]
    lines += ["## Other authors' files and the base game, by owner", ""]
    owners = defaultdict(list)
    for r in other:
        owners[r["owner"]].append(r)
    for own, rows in sorted(owners.items(), key=lambda kv: (-sum(r["priority"] < 3 for r in kv[1]), kv[0])):
        rows = sorted(rows, key=lambda r: (r["priority"], -r["uses"], r["subject"]))
        lines += [f"### {own} ({len(rows)})", ""] + table(rows, [c for c in cols if c not in ("owner", "value_from")]) + [""]
    MD.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main():
    rows = ca.collect()
    use = ca.usage({r["unit_id"] for r in rows})
    out = unit_rows(use, {r["unit_id"]: r["type"] for r in rows}) + weapon_rows()
    out += internal_rows({(r["subject"], "internal") for r in out})
    out.sort(key=lambda r: (r["priority"], not r["owner"].startswith("SEST"), -r["uses"], r["subject"], r["figure"]))
    with OUT.open("w", encoding="utf-8", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=list(out[0]), lineterminator="\n")
        w.writeheader()
        w.writerows(out)
    write_md(out)
    sest = sum(r["owner"].startswith("SEST") for r in out)
    by = {p: sum(r["priority"] == p for r in out) for p in (1, 2, 3)}
    print(f"{len(out)} values to change or decide: priority {by}; {sest} in SEST packs, {len(out) - sest} in author mods")


if __name__ == "__main__":
    main()
