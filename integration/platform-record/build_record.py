#!/usr/bin/env python3
"""The platform record: published figures under MNO's own ids, apart from Sea Power.

MNO's sourced figures were only kept next to Sea Power file names, so they
could not be used anywhere else, and a mod author's rename cut them loose.
This writes them out in two files:

  platforms.json      real ships, aircraft and weapons, each under an id of
                      MNO's own, with its published figures and their source.
                      Nothing in it comes from the game or from a mod.
  sea-power-map.json  which Sea Power file stands for which platform, how it
                      was matched, and whose file it is.

Input: integration/references (extracts.json through UNIT-REFERENCES.csv and
WEAPON-REFERENCES.csv; only the published columns are read, never the game's)
and integration/stat-fixes/not-applied.tsv, the review of 18 to 24 Dec 2026
that says where a published figure does not fit a unit. The sheets matched
most units to an article by name; wrong-matches.tsv lists the matches a read
through all names found to be wrong, and those units are left out.

platform-ids.tsv gives out the ids. An id means nothing by itself, is never
reused and never changes: if Wikipedia renames an article, edit the article in
that file and keep the id.

    python3 integration/platform-record/build_record.py           # write
    python3 integration/platform-record/build_record.py --check   # compare; exit 1 if out of date

--check leaves out whose file a unit is ("from"): that follows each new
capture of the mods, and a mod update must not fail the release checks here.
Standard library only.
"""
import csv
import json
import re
import sys
from collections import OrderedDict
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
REFS = ROOT / "integration" / "references"
NOT_APPLIED = ROOT / "integration" / "stat-fixes" / "not-applied.tsv"
WRONG = HERE / "wrong-matches.tsv"
IDS, PLATFORMS, HOST_MAP = HERE / "platform-ids.tsv", HERE / "platforms.json", HERE / "sea-power-map.json"
sys.path.insert(0, str(ROOT / "integration"))

FORMAT, MAP_FORMAT = "mno-platforms/1", "mno-host-map/1"
KINDS = {"aircraft": "aircraft", "vessel": "vessel", "Missile": "missile", "Torpedo": "torpedo"}

# figure in the reference sheets -> (name here, what the number is). The unit is in the name.
FIGURES = OrderedDict([
    ("length_m", ("length_m", "largest published length")),
    ("beam_m", ("beam_m", "largest published beam")),
    ("displacement_t", ("displacement_t", "largest published displacement: full load, or submerged where given")),
    ("max_speed_kn", ("max_speed_kn", "largest published speed; navies often publish only a minimum. Aircraft: at an "
                      "altitude the source may not give, unless the entry says sea level")),
    ("ceiling_ft", ("ceiling_ft", "published ceiling; helicopters mix service and absolute ceilings")),
    ("span_m", ("span_m", "wing span; not given for rotorcraft")),
    ("empty_kg", ("empty_kg", "empty mass")),
    ("fuel_kg", ("fuel_kg", "internal fuel, first figure given")),
    ("empty_plus_fuel_kg", ("max_takeoff_kg", "maximum take-off mass")),
    ("range_km", ("range_km", "published range. Aircraft: may be ferry range or with external fuel. Weapons: sources "
                  "mix launch modes and export versions")),
    ("engines", ("engines", "number of engines")),
    ("thrust_kn", ("thrust_dry_kn", "thrust of one engine without afterburner")),
    ("thrust_ab_kn", ("thrust_afterburner_kn", "thrust of one engine with afterburner")),
    ("power_kw", ("power_kw", "shaft power of one engine")),
    ("speed_kn", ("speed_kn", "published speed; often a Mach number at altitude")),
    ("warhead_kg", ("warhead_kg", "warhead mass")),
    ("mass_kg", ("mass_kg", "launch mass; a booster or canister may be counted or not")),
])
KEY_FIGURE = {"Ceiling": "ceiling_ft", "EmptyMass": "empty_kg", "MaxFuel": "fuel_kg", "WingSpan": "span_m",
              "PerEngineMaxThrust": "thrust_kn", "PerEngineMaxAfterburnerThrust": "thrust_ab_kn",
              "PerEngineMaxPower": "power_kw", "EngineCount": "engines", "Length": "length_m", "Beam": "beam_m",
              "Displacement": "displacement_t", "MaxForwardVelocity": "max_speed_kn",
              "MaxSpeedAtSeaLevel": "max_speed_kn", "Power": "warhead_kg", "MaxLaunchRange": "range_km",
              "MaxVelocity": "speed_kn", "Mass": "mass_kg"}

# Reasons in not-applied.tsv, by what they say about the published figure.
WRONG_MATCH = re.compile(r"wrong article|describes another ship|article is another ship")
ABOUT_THE_GAME = re.compile(r"base game's own number|belong to its 3D model|replaced by a reviewed value")
ESTIMATE = re.compile(r"^unbuilt or unpublished")


def rows(path, delimiter=","):
    with path.open(encoding="utf-8", newline="") as fh:
        return list(csv.DictReader(fh, delimiter=delimiter))


def number(text):
    v = float(text)
    return int(v) if v == int(v) else v


def references():
    """One row per unit and figure, both sheets, with the published columns only."""
    out = []
    for r in rows(REFS / "UNIT-REFERENCES.csv"):
        out.append({"unit": r["unit_id"], "kind": KINDS[r["kind"]], "article": r["article"], "figure": r["figure"],
                    "value": r["published_value"], "sea_level": r["published_unit"] == "kn at sea level",
                    "source": r["source"], "by_hand": r["mapping"] == "curated"})
    for r in rows(REFS / "WEAPON-REFERENCES.csv"):
        out.append({"unit": r["ammo_id"], "kind": KINDS[r["type"]], "article": r["article"], "figure": r["figure"],
                    "value": r["published_value"], "sea_level": False, "source": r["source"], "by_hand": False})
    return out


def wrong_matches():
    """[((folder, unit), article)] from wrong-matches.tsv."""
    return [((r["file"].split("/")[0], r["file"].split("/")[1][:-4]), r["article"]) for r in rows(WRONG, "\t")]


def review():
    """(units matched to the wrong article, {(folder, unit): {figure: reason}}) from the figure review."""
    wrong, cautions = {unit for unit, _ in wrong_matches()}, {}
    for r in rows(NOT_APPLIED, "\t"):
        folder, name = r["target"].split("/")
        unit, note = (folder, name[:-4]), r["note"]
        if WRONG_MATCH.search(note):
            wrong.add(unit)
        elif not ABOUT_THE_GAME.search(note):
            figure = r["figure"] or KEY_FIGURE.get(r["key"])
            if figure not in FIGURES:
                raise SystemExit(f"{NOT_APPLIED.name}: no figure known for {r['target']} {r['key']}")
            cautions.setdefault(unit, {})[FIGURES[figure][0]] = note
    return wrong, cautions


FOLDER = {"aircraft": "aircraft", "vessel": "vessels", "missile": "ammunition", "torpedo": "ammunition"}


def read_ids():
    if not IDS.exists():
        return OrderedDict()
    out = OrderedDict()
    for r in rows(IDS, "\t"):
        key = (r["kind"], r["article"])
        if key in out or r["id"] in out.values():
            raise SystemExit(f"{IDS.name}: {r['id']} {key} is listed twice")
        out[key] = r["id"]
    return out


def build(ids):
    """(platforms document, host map document without owners, ids with any new ones added)."""
    wrong, cautions = review()
    ids = OrderedDict(ids)
    facts, units = {}, {}
    refs = references()
    # A corrected match in the sheets must bring its unit back, not stay hidden.
    matched = {((FOLDER[r["kind"]], r["unit"]), r["article"]) for r in refs}
    stale = [f"{u[0]}/{u[1]}.ini" for u, article in wrong_matches() if (u, article) not in matched]
    if stale:
        raise SystemExit(f"{WRONG.name}: no longer matched that way, remove the line: {', '.join(stale)}")
    for r in refs:
        unit = (FOLDER[r["kind"]], r["unit"])
        if unit in wrong:
            continue
        key = (r["kind"], r["article"])
        p = facts.setdefault(key, {"figures": {}, "sea_level": False, "source": r["source"], "estimates": set()})
        if p["source"] != r["source"]:
            raise SystemExit(f"{key}: two revisions of one article in the reference sheets")
        units.setdefault(key, {})[unit] = r["by_hand"]
        if not r["value"]:
            continue
        name = FIGURES[r["figure"]][0]
        value = number(r["value"])
        if p["figures"].setdefault(name, value) != value:
            raise SystemExit(f"{key} {name}: {p['figures'][name]} and {value} from one source")
        p["sea_level"] |= r["sea_level"]
        if ESTIMATE.search(cautions.get(unit, {}).get(name, "")):
            p["estimates"].add(name)

    order = [n for n, _ in FIGURES.values()]
    kept = {k for k, p in facts.items() if p["figures"]}
    last = max((int(i.rsplit("-", 1)[1]) for i in ids.values()), default=0)
    for key in sorted(kept - set(ids)):
        last += 1
        ids[key] = f"mno-platform-{last:04d}"

    platforms, mapped = [], []
    for key in sorted(kept, key=lambda k: ids[k]):
        p, entry = facts[key], OrderedDict(id=ids[key], kind=key[0], name=re.sub(r" \([^()]*\)$", "", key[1]))
        entry["figures"] = OrderedDict((n, p["figures"][n]) for n in order if n in p["figures"])
        if p["sea_level"]:
            entry["speed_at_sea_level"] = True
        if p["estimates"]:
            entry["estimates"] = [n for n in order if n in p["estimates"]]
        entry["article"], entry["source"] = key[1], p["source"]
        platforms.append(entry)
        for unit, by_hand in units[key].items():
            m = OrderedDict(file=f"{unit[0]}/{unit[1]}.ini", platform=ids[key],
                            matched="by hand" if by_hand else "automatically")
            misfit = {n: t for n, t in cautions.get(unit, {}).items()
                      if n in p["figures"] and not ESTIMATE.search(t)}
            if misfit:
                m["does_not_fit"] = OrderedDict((n, misfit[n]) for n in order if n in misfit)
            mapped.append(m)
    mapped.sort(key=lambda m: m["file"])
    if len({m["file"] for m in mapped}) != len(mapped):
        raise SystemExit("a unit stands for two platforms")

    record = OrderedDict([
        ("format", FORMAT),
        ("about", "Published figures of real ships, aircraft and weapons. One entry is one source article, so its "
                  "figures may describe one variant of the type. Figures are facts from the linked revision of each "
                  "English Wikipedia article; the articles are CC BY-SA 4.0."),
        ("figures", OrderedDict(FIGURES.values())),
        ("platforms", platforms)])
    host = OrderedDict([
        ("format", MAP_FORMAT), ("host", "Sea Power"),
        ("about", "Which Sea Power file stands for which platform in platforms.json. 'automatically' matches were made "
                  "by name and not all were read by a person. 'does_not_fit' names published figures that a review "
                  "found to belong to another variant, or not to hold for this unit. 'from' is where the file came "
                  "from in the last capture. The file remains its author's; this map gives no right to use it."),
        ("units", mapped)])
    return record, host, ids


def owners(host):
    """Add 'from' to each unit: the author's layer that ships the file, else the SEST pack that does."""
    from common.effective_ini import _resolve, layer_roots, provider_of
    roots = layer_roots()
    for m in host["units"]:
        paths = [m["file"]] + ([m["file"].replace("vessels/", "submarines/", 1)] if m["file"].startswith("vessels/") else [])
        found = [(root, hit) for root in roots for hit in [next(filter(None, (_resolve(root, p) for p in paths)), None)] if hit]
        if not found:
            m["from"] = "not in the last capture"
            continue
        authors = [hit for _, hit in found if (ROOT / "mods-source") in Path(hit).resolve().parents]
        who = provider_of((authors or [found[0][1]])[0])
        m["from"] = "Sea Power" if who == "_vanilla" else f"Workshop {who}" if who.isdigit() else f"MNO ({who})"
    return host


def dump(doc, list_key):
    """JSON with one list entry a line, so a change shows as the entry that changed."""
    head = OrderedDict((k, v) for k, v in doc.items() if k != list_key)
    text = json.dumps(head, ensure_ascii=False, indent=1).rstrip("}").rstrip()
    body = ",\n".join("  " + json.dumps(e, ensure_ascii=False) for e in doc[list_key])
    return f'{text},\n "{list_key}": [\n{body}\n ]\n}}\n'


def dump_ids(ids):
    return "id\tkind\tarticle\n" + "".join(f"{i}\t{k}\t{a}\n" for (k, a), i in ids.items())


def problems():
    """What is out of date, as lines for a person; empty when nothing is."""
    ids = read_ids()
    record, host, new_ids = build(ids)
    out = []
    if dump_ids(new_ids) != IDS.read_text(encoding="utf-8"):
        out.append(f"{IDS.name}: {len(new_ids) - len(ids)} platforms have no id yet")
    if dump(record, "platforms") != PLATFORMS.read_text(encoding="utf-8"):
        out.append(f"{PLATFORMS.name} does not match the reference sheets")
    have = json.loads(HOST_MAP.read_text(encoding="utf-8"))
    for m in have["units"]:
        m.pop("from", None)
    if json.loads(json.dumps(host)) != have:
        out.append(f"{HOST_MAP.name} does not match the reference sheets")
    return out


def main(argv):
    if argv == ["--check"]:
        bad = problems()
        for line in bad:
            print(line)
        if bad:
            print("Run: python3 integration/platform-record/build_record.py")
        else:
            print("platform record: up to date")
        return 1 if bad else 0
    if argv:
        raise SystemExit(__doc__)
    record, host, ids = build(read_ids())
    owners(host)
    IDS.write_text(dump_ids(ids), encoding="utf-8", newline="\n")
    PLATFORMS.write_text(dump(record, "platforms"), encoding="utf-8", newline="\n")
    HOST_MAP.write_text(dump(host, "units"), encoding="utf-8", newline="\n")
    print(f"{len(record['platforms'])} platforms with {sum(len(p['figures']) for p in record['platforms'])} figures; "
          f"{len(host['units'])} Sea Power files mapped")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
