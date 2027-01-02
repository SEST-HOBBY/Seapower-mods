#!/usr/bin/env python3
"""Where each Workshop mod's units are used: GCO, the Task Force campaigns, or nowhere.

check_campaign_coverage.py asks whether a MOD is reached. This asks it of every
UNIT a mod brings, because one frigate placed out of a pack of twenty counts as
"reached" there. Read from the built files, never from the builders' tables.

For each unit of each mod in data/load-order.tokens.txt:

  gco placed    in a force, convoy, traffic lane, garrison or other GCO list, in
                the batteries a player can build at a base, or in a battalion
  gco embarked  in the air group of a ship GCO places
  gco sold      in the catalogue a side can buy from
  tf placed     a placed unit of a Task Force campaign or Scenarios mission
  tf embarked   in the air group of a ship placed there
  tf sold       in a Task Force campaign's roster

    python3 tools/audit_unit_use.py             summary by mod
    python3 tools/audit_unit_use.py --csv FILE  one row per unit
"""
import argparse
import csv
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MODS = ROOT / "mods-source"
DIST = ROOT / "integration" / "dist" / "SEST_Integration"
GCO = (ROOT / "integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns"
       / "sest-world-regions-2028" / "campaign.json")
TF = ROOT / "integration" / "campaign" / "SEST_Campaign"
BATTALIONS = ROOT / "integration" / "ground-war" / "data" / "battalions.json"
KINDS = {"aircraft": "aircraft", "vessels": "vessel", "land_units": "land",
         "biologic": "biologic"}
SIDE_FILE = re.compile(r"_(variants|squadrons|names)$|^shared_settings$", re.I)
WORD = re.compile(r"[a-z0-9][\w'.\-]*", re.I)
# Keys of campaign.json that say what may be bought or what a thing costs,
# not what is in the world.
NOT_PLACED = {"values", "catalogue", "yards", "yardChoices", "aircraftYards",
              "replenishment", "tankers", "standIns", "divisionTemplates"}


def read(path):
    return path.read_text(encoding="utf-8-sig", errors="replace")


def units_of(folder):
    """{unit id: (kind, file)} for the whole unit files of one mod folder."""
    found = {}
    for sub, kind in KINDS.items():
        base = folder / sub
        if base.is_dir():
            for f in sorted(base.glob("*.ini")):
                if not SIDE_FILE.search(f.stem):
                    found[f.stem.lower()] = (kind, f)
    return found


def sections(text):
    name, out = "", defaultdict(dict)
    for line in text.splitlines():
        line = line.split("#", 1)[0].split(";", 1)[0].strip()
        if line.startswith("[") and line.endswith("]"):
            name = line[1:-1]
        elif "=" in line:
            key, value = line.split("=", 1)
            out[name][key.strip()] = value.strip()
    return out


class World:
    def __init__(self):
        tokens = [t.split("#")[0].strip() for t in
                  (ROOT / "data/load-order.tokens.txt").read_text().splitlines()]
        self.order = [t for t in tokens if t and not t.startswith("SEST_")]
        self.owner, self.kind, self.file = {}, {}, {}
        self.missing = []
        for token in self.order:
            folder = MODS / token
            if not folder.is_dir():
                self.missing.append(token)
                continue
            for uid, (kind, f) in units_of(folder).items():
                if uid not in self.owner:
                    self.owner[uid], self.kind[uid], self.file[uid] = token, kind, f
        # MNO's own units; its copies of a mod's file stay the mod's.
        for folder in (DIST, GCO.parents[2]):
            for uid, (kind, f) in units_of(folder).items():
                if uid not in self.owner:
                    self.owner[uid], self.kind[uid], self.file[uid] = "MNO", kind, f

    def alias(self, uid, depth=0):
        """The unit an #!alias file stands on, or the unit itself."""
        f = self.file.get(uid)
        if f is None or depth > 5:
            return uid
        m = re.search(r"^#!alias\s+(\S+)", read(f), re.M)
        if not m:
            return uid
        return self.alias(Path(m[1].replace("\\", "/")).stem.lower(), depth + 1)

    def air_group(self, uid):
        """Aircraft the unit's own file or any of its variants embarks."""
        out = set()
        for u in {uid, self.alias(uid)}:
            f = self.file.get(u)
            if f is None:
                continue
            for g in (f, f.with_name(f.stem + "_variants.ini")):
                if g.is_file():
                    for name, keys in sections(read(g)).items():
                        if "airgroup" in name.lower():
                            out |= {k.lower() for k in keys if k.lower() in self.owner}
        return out

    def about(self, uid):
        """(name, nations, first year, last year, hidden) as the unit's files say."""
        f = self.file[uid]
        nations, years, hidden = set(), [], False
        for g in (f, f.with_name(f.stem + "_variants.ini"),
                  f.with_name(f.stem + "_squadrons.ini")):
            if not g.is_file():
                continue
            text = read(g)
            nations |= set(re.findall(r"^\s*Nation\s*=\s*([\w ]+?)\s*(?:[#;].*)?$", text, re.M))
            for a, b in re.findall(r"^\s*ServiceDate[ \t]*=[ \t]*(\d{4})?[ \t]*\|?[ \t]*(\d{4})?",
                                   text, re.M):
                if a or b:
                    years.append((int(a or 0), int(b or 9999)))
            hidden |= bool(re.search(r"^\s*HideIn\s*=\s*\S", text, re.M)) and g == f
        return (nations, min((a for a, _ in years), default=""),
                max((b for _, b in years), default=""), hidden)


def strings(value):
    if isinstance(value, str):
        yield value
    elif isinstance(value, dict):
        for k, v in value.items():
            yield k
            yield from strings(v)
    elif isinstance(value, list):
        for v in value:
            yield from strings(v)


def gco_use(world):
    data = json.loads(GCO.read_text(encoding="utf-8"))
    # What each amphibious ship type lifts, for every type, in the world or not.
    data.get("ground", {}).pop("lift", None)
    placed = set()
    for key, value in data.items():
        if key not in NOT_PLACED:
            for s in strings(value):
                first = re.split(r"[ /]", s)[0].lower()
                if first in world.owner:
                    placed.add(first)
    # What a base's battalions are made of when a place is fought over (MNO.GroundWar).
    for kinds in json.loads(BATTALIONS.read_text(encoding="utf-8"))["nations"].values():
        for battalion in kinds.values():
            placed |= {e["unit"].lower() for e in battalion["vehicles"] + [battalion["support"]]} & set(world.owner)
    return placed, {r["unit"].lower() for r in data["catalogue"]}


def tf_use(world):
    placed, sold = set(), set()
    # The missions of the Scenarios menu too: the dispatches are played only there.
    scenarios = [f for f in (DIST / "missions").rglob("*.ini") if not f.parent.name.endswith("_briefing")]
    for f in [*(TF / "campaigns").rglob("*.ini"), *scenarios]:
        text = read(f)
        if f.name == "player_task_force_roster.ini":
            sold |= {m.lower() for m in re.findall(r"^([^;#\[=\s]+)\s*=", text, re.M)}
        elif f.parent.name == "missions" or f in scenarios or f.name == "enemy_theater_roster.ini":
            placed |= {w.lower() for w in re.findall(r"^\s*Type\s*=\s*(\S+)", text, re.M)}
            for line in re.findall(r"^\s*(?:CustomAirGroup\w*|AirGroup\w*|Aircraft\w*)\s*=\s*(.+)", text, re.M):
                placed |= {w.lower() for w in WORD.findall(line)}
            for w in re.findall(r"^([a-z][\w'.\-]*)\s*=\s*Squadron", text, re.M):
                placed.add(w.lower())
    return placed & set(world.owner), sold & set(world.owner)


def audit():
    world = World()
    gp, gs = gco_use(world)
    tp, ts = tf_use(world)
    ge, te = set(), set()
    for u in gp:
        ge |= world.air_group(u)
    for u in tp:
        te |= world.air_group(u)
    # A file that is only another name for a unit uses that unit.
    for group in (gp, gs, ge, tp, ts, te):
        group |= {world.alias(u) for u in group}
    rows = []
    for uid, token in world.owner.items():
        nations, first, last, hidden = world.about(uid)
        rows.append({"mod": token, "unit": uid, "kind": world.kind[uid],
                     "nations": " ".join(sorted(nations)), "from": first, "to": last,
                     "hidden": int(hidden),
                     "gco_placed": int(uid in gp), "gco_embarked": int(uid in ge),
                     "gco_sold": int(uid in gs), "tf_placed": int(uid in tp),
                     "tf_embarked": int(uid in te), "tf_sold": int(uid in ts)})
    return world, rows


def current(row, year=2028):
    """Not hidden, and in service in the campaigns' year; a unit without years counts."""
    return not row["hidden"] and (row["from"] == "" or row["from"] <= year <= row["to"])


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--csv", type=Path)
    args = ap.parse_args()
    world, rows = audit()
    titles = {str(m.get("workshop_id")): m["title"]
              for m in json.loads((ROOT / "data/mod-catalog.json").read_text())["mods"]}
    for r in rows:
        r["title"] = titles.get(r["mod"], r["mod"])
    if args.csv:
        with args.csv.open("w", newline="", encoding="utf-8") as out:
            w = csv.DictWriter(out, fieldnames=list(rows[0]))
            w.writeheader()
            w.writerows(rows)
    by = defaultdict(list)
    for r in rows:
        by[r["mod"]].append(r)
    print(f"{'mod':60} units 2028 | GCO in-world sold | TF in-mission sold | 2028 unused")
    for token, rs in sorted(by.items(), key=lambda kv: -sum(
            current(r) and not any(r[k] for k in r if k[:3] in ("gco", "tf_")) for r in kv[1])):
        now = [r for r in rs if current(r)]
        g = sum(r["gco_placed"] or r["gco_embarked"] for r in now)
        t = sum(r["tf_placed"] or r["tf_embarked"] for r in now)
        idle = sum(not (r["gco_placed"] or r["gco_embarked"] or r["tf_placed"]
                        or r["tf_embarked"] or r["gco_sold"] or r["tf_sold"]) for r in now)
        print(f"{rs[0]['title'][:60]:60} {len(rs):5} {len(now):4} | {g:6} "
              f"{sum(r['gco_sold'] for r in now):6} | {t:6} {sum(r['tf_sold'] for r in now):6} | {idle:4}")
    if world.missing:
        print("no captured files:", ", ".join(world.missing), file=sys.stderr)


if __name__ == "__main__":
    main()
