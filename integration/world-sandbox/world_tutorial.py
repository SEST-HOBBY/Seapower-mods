#!/usr/bin/env python3
"""The tutorial of Global Command Operations (GCO): sest-tutorial.json.

Dynamic Campaign Mod (DCM) 1.0.7 can teach a campaign with "lessons": a card
that goes one step at a time and opens only the orders the step needs, while
the enemy waits. MNO's Runtime (WorldTutorial.cs) lays sest-tutorial.json over
GCO's campaign.json in memory and starts it as a campaign of its own from the
row "Tutorial" on GCO's first page. campaign.json is not changed by it.

EDIT integration/world-sandbox/sest-tutorial.json, every text is in it, then
run build_regions.py, which checks it here and puts the copy beside
campaign.json. Its keys:

  format           1
  row              name and line of the row on GCO's first page
  removeForces     forces of GCO that are not in the tutorial, by name
  forces           forces the tutorial adds, written as in campaign.json
  every other key  takes the place of campaign.json's key of that name;
                   "lessons" is DCM's own block. {gravely} and the like in
                   "opens" and "done" are its "groups" and "squadrons".

Marks a task can wait for besides DCM's own (WorldTutorial.cs sets them):
note:window:weather, note:arctic, note:f11:<tab>.

The texts are MNO's own. DCM's own tutorial (Black Sea 1985) is its author's
work: do not take sentences from it. tools/tests/test_gco_tutorial.py compares
the two and lets only the names of buttons through.
"""
import json
import re
from pathlib import Path

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "sest-tutorial.json"
FILE_NAME = "sest-tutorial.json"
FORMAT = 1
OWN_KEYS = {"format", "row", "removeForces", "forces"}
F11_TABS = {"overview", "forces", "costs", "service", "land", "nuclear"}


def load(path=SOURCE):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def laid_over(campaign, doc):
    """GCO's campaign with the tutorial's data over it, as WorldTutorial.Apply does."""
    made = json.loads(json.dumps(campaign))
    gone = set(doc["removeForces"]) | {f["name"] for f in doc["forces"]}
    made["forces"] = [f for f in made["forces"] if f["name"] not in gone] + doc["forces"]
    made["patrols"] = [p for p in made.get("patrols", []) if p.get("force") not in gone]
    made.update({k: v for k, v in doc.items() if k not in OWN_KEYS})
    return made


def _loadouts(uid):
    import sys
    sys.path.insert(0, str(HERE.parent / "campaign"))
    import build_pack
    return {x.strip() for x in (build_pack.unit_value(uid, "AvailableLoadouts") or "").split(",") if x.strip()}


def check(doc, campaign, resolves=lambda uid: True, loadouts=None):
    """What DCM would refuse, or a player could not do. DCM's own rules for
    "lessons" are tested on DCM itself (tests/WorldTutorialTests.cs)."""
    errors = []

    def need(ok, what):
        if not ok:
            errors.append(what)

    need(doc.get("format") == FORMAT, f"format is not {FORMAT}")
    need(all(doc.get("row", {}).get(k) for k in ("name", "line")), "the row needs a name and a line")
    bases = {b["id"]: b for b in campaign["bases"]}
    world = {f["name"] for f in campaign["forces"]}
    for name in doc["removeForces"]:
        need(name in world, f"removeForces: GCO has no force {name!r}")
    own = {}
    for f in doc["forces"]:
        own[f["name"]] = f
        need(f["name"] not in world, f"{f['name']}: GCO has a force of that name")
        need(f["base"] in bases and bases[f["base"]]["side"] == f["side"], f"{f['name']}: no {f['side']} base {f['base']}")
        for unit in f["units"]:
            need(resolves(unit.split(" ")[0]), f"{f['name']}: no unit {unit.split(' ')[0]}")
    lessons = doc["lessons"]
    names = {**lessons["groups"], **lessons["squadrons"]}
    for key, name in names.items():
        need(name in own, f"lessons: {key} is no force of the tutorial: {name}")
        if name in own:
            need((own[name]["type"] == "Air") == (key in lessons["squadrons"]), f"lessons: {key} is in the wrong list")
    contact = lessons["contact"]
    need(contact["home"] in bases and bases[contact["home"]]["side"] == contact["side"], f"contact: no {contact['side']} base {contact['home']}")
    for unit in contact["units"]:
        need(resolves(unit.split(" ")[0]), f"contact: no unit {unit}")
    steps = [s["id"] for s in lessons["steps"]]
    need(len(steps) == len(set(steps)), "two steps share an id")
    for key in ("placedAt", "homeAfter"):
        need(contact[key] in steps, f"contact: no step {contact[key]}")

    for s in lessons["steps"]:
        for key in ("title", "text", "short", "tasks"):
            need(s.get(key), f"{s['id']}: no {key}")
        for b in s.get("bases", []):
            need(b in bases, f"{s['id']}: no base {b}")
        for entry in list(s.get("opens", [])) + [t["done"] for t in s["tasks"]] + s.get("names", []):
            for used in re.findall(r"\{(\w+)\}", entry):
                need(used in names, f"{s['id']}: {entry}: no group or squadron {used}")
            for part in re.split(r"[:]", entry):
                if re.match(r"(med|reg|home|front)_\w+$", part):
                    need(part in bases, f"{s['id']}: {entry}: no base {part}")
            kind, _, rest = entry.partition(":")
            if kind == "loadout":
                uid, _, wanted = rest.partition(":")
                need(resolves(uid), f"{s['id']}: no unit {uid}")
                if loadouts:
                    need(wanted in loadouts(uid), f"{s['id']}: {uid} has no loadout {wanted}")
            if entry.startswith("note:f11:"):
                need(entry.split(":")[2] in F11_TABS, f"{s['id']}: no F11 tab {entry}")
    for where, text in texts(doc):
        need("\u2014" not in text and "\u2013" not in text, f"{where}: a long dash")
        need(text == text.strip() and "  " not in text, f"{where}: a stray space")
    return errors


def texts(o, path=""):
    """(where, text) of every text in the data."""
    if isinstance(o, str):
        yield path, o
    elif isinstance(o, dict):
        for k, v in o.items():
            yield from texts(v, f"{path}/{k}")
    elif isinstance(o, list):
        for i, v in enumerate(o):
            yield from texts(v, f"{path}/{i}")


def write(folder, campaign, resolves=lambda uid: True):
    """The checked copy beside campaign.json, byte for byte."""
    errors = check(load(), campaign, resolves, _loadouts)
    if errors:
        raise ValueError("GCO tutorial (sest-tutorial.json):\n  " + "\n  ".join(errors))
    (Path(folder) / FILE_NAME).write_bytes(SOURCE.read_bytes())
