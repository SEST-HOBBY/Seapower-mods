#!/usr/bin/env python3
"""Work packages for assistants that cannot see this repository (GPT, Gemini),
and the check of what comes back.

Each package is one Markdown file, complete by itself: the task, the tables it
needs read from the built files, the exact form of the answer, and its limits.
No mod file is in them, only unit ids, names and service years.

    python3 tools/handoff_packages.py make FOLDER       write the packages
    python3 tools/handoff_packages.py check ANSWER.json say what is wrong with one
"""
import argparse
import functools
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(ROOT / "tools"), str(ROOT / "integration/world-sandbox")]
import audit_unit_use as use  # noqa: E402
import hull_name_match  # noqa: E402

SPECS = ROOT / "integration/gallery/SEST_Gallery/Gallery/specs.js"
PHOTOS = ROOT / "integration/gallery/SEST_Gallery/Gallery/encyclopedia.js"
FORCES = ROOT / "integration/land-warfare/forces.json"
ROLES = ("garrisons", "airDefence", "troops")
LICENCES = re.compile(r"^(CC0|CC BY(-SA)? [1-4]\.\d|Public domain)\b", re.I)
INVENTED = re.compile(r"what-if|what if|fictional|alt-history|red storm arsenal|arctic fury|concept", re.I)

THEATRES = {
    "gulf": ("The Gulf and Hormuz", "Keep tankers moving through Hormuz against Iran's navy and the "
             "Revolutionary Guard's boats.", ["US", "UK", "UAE", "Qatar", "Saudi", "Kuwait", "Iran"]),
    "baltic": ("The Baltic", "Hold the sea lane to Gdynia and the Gulf of Finland approaches against the "
               "Baltic Fleet and Kaliningrad.",
               ["Sweden", "Denmark", "Germany", "Poland", "Netherlands", "Russia", "Soviet"]),
    "taiwan": ("Taiwan's east coast", "Keep Su'ao and Hualien open while the PLA Navy works round the island.",
               ["RoC", "Japan", "US", "China"]),
    "korea": ("Korea, both seas", "Two coasts, two enemy fleets: Choe Hyon in the Yellow Sea, Kang Kon and "
              "the submarines in the Sea of Japan.", ["South_Korea", "US", "Japan", "North_Korea"]),
    "east-med": ("The eastern Mediterranean", "An Italian, French and Greek group between Crete, Cyprus and "
                 "a Russian squadron at Tartus.", ["Italy", "France", "Greece", "Israel", "Egypt", "Russia", "Soviet"]),
    "cape": ("The Cape route", "Shipping diverted round Africa: small navies, long distances, one raider.",
             ["South_Africa", "South_Africa_1994", "France", "UK", "India", "Russia", "Soviet", "China"]),
}

COMMON = """
## What this is for

Modern Naval Operations (MNO) is a free community mod pack for the PC game *Sea Power: Naval Combat
in the Missile Age*. It brings more than 250 other authors' mods together and sets them in the year 2028.
Its world campaign is Global Command Operations (GCO). It also has six "Task Force" campaigns, each a
run of missions. Everything is set in **October 2028**.

You can't see the project's files. Everything you need is in this document.

## Rules

- Use only the unit ids in the tables below, spelled exactly. Never invent one: a single unknown id
  stops the game from loading the whole campaign.
- Every fact needs a source you opened: a page address and the words in it that support the fact.
  Official sites first, then serious naval and aviation press, then Wikipedia. Forums and other games don't count.
- If you can't find it, write `null` and say so in `note`. A gap is useful. A guess that looks like a fact is not.
- Mark what is planned for 2028 but not yet true with `"basis": "planned"`.
- Answer with **one JSON file** in the form shown, and nothing after it. If it is too long for one answer,
  stop at the end of an entry, say "continue", and carry on with the next entry. Don't shorten entries to fit.
- Don't write game files, code or `.ini` text. The answer is checked by a script and built in by hand.
"""


def load_js(path):
    text = path.read_text(encoding="utf-8")
    return json.loads(text[text.index("{"):].rstrip().rstrip(";"))


def gco():
    return json.loads(use.GCO.read_text(encoding="utf-8"))


@functools.lru_cache(maxsize=1)
def units():
    """{unit: row} of audit_unit_use, with its display name and whether its mod says it is invented."""
    _, rows = use.audit()
    names = load_js(SPECS)["units"]
    titles = {str(m.get("workshop_id")): m["title"]
              for m in json.loads((ROOT / "data/mod-catalog.json").read_text(encoding="utf-8"))["mods"]}
    for r in rows:
        r["name"] = names.get(r["unit"], {}).get("name") or r["unit"]
        r["title"] = titles.get(r["mod"], r["mod"])
        r["invented"] = bool(INVENTED.search(r["title"]))
    return {r["unit"]: r for r in rows}


def in_world(r):
    return r["gco_placed"] or r["gco_embarked"]


def table(head, rows):
    return "\n".join(["| " + " | ".join(head) + " |", "|" + " --- |" * len(head)]
                     + ["| " + " | ".join(str(c).replace("|", "/") for c in r) + " |" for r in rows])


def hulls(uid):
    try:
        listed = hull_name_match.variants(uid)[0]
    except Exception:
        return []
    return [v[1] for v in listed if int(v[4] or 0) <= 2028 and (int(v[5] or 0) or 9999) >= 2028]


def page(title, who, task, form, tables):
    return (f"# {title}\n\n**For:** {who}\n" + COMMON + f"\n## Your task\n\n{task.strip()}\n\n"
            f"## Form of the answer\n\n```json\n{json.dumps(form, indent=1, ensure_ascii=False)}\n```\n\n{tables}\n")


def ground(every):
    forces = json.loads(FORCES.read_text(encoding="utf-8"))["nations"]
    gaps = [(n, role, e["unit"], e["stands_for"]) for n, roles in sorted(forces.items())
            for role in ROLES for e in roles.get(role, []) if e["basis"] != "in service"]
    land = [r for r in every.values() if r["kind"] == "land" and use.current(r) and not r["invented"]]
    form = {"package": "ground", "entries": [{
        "nation": "Norway", "role": "garrisons", "now": "usa_spa_m109a2", "unit": "an id from table 2, or null",
        "stands_for": "K9 Thunder", "basis": "in service | close relative | planned",
        "source": "https://...", "words": "the words on that page", "note": ""}]}
    return page("Work package G1: the right ground forces at each nation's bases", "GPT", f"""
Each nation's bases in GCO are held by ground units in three roles: `garrisons` (artillery), `airDefence`
and `troops` (tanks, carriers). Table 1 lists the {len(gaps)} places where today's unit is only a stand-in for
what the nation really fields. Table 2 lists all {len(land)} land units the game has.

For each row of table 1, find out whether table 2 holds something closer to the real thing: the same vehicle,
the same family, or the same kind from the same maker. Give one entry per row, also where nothing fits
(`"unit": null`). A unit already in place that is still the best choice is a good answer: repeat its id.
""", form, "## Table 1: stand-ins today\n\n" + table(("nation", "role", "unit now", "stands for"), gaps)
        + "\n\n## Table 2: every land unit there is\n\n"
        + table(("id", "name", "nations it is registered to"),
                [(r["unit"], r["name"], r["nations"]) for r in sorted(land, key=lambda r: r["unit"])]))


def stations(every):
    data = gco()
    idle = [r for r in every.values() if r["kind"] in ("vessel", "aircraft") and use.current(r)
            and r["gco_sold"] and not in_world(r) and not r["invented"] and r["nations"]
            and not r["unit"].endswith("_rsa")]
    form = {"package": "stations", "entries": [{
        "unit": "an id from table 1", "verdict": "place | leave out",
        "reason": "one sentence; 'leave out' for a type retired by 2028, never built, or a double of another row",
        "base": "an id from table 2, the home port or the nearest base to it", "real_home": "Volkel Air Base",
        "count": 4, "names": ["hull names exactly as in table 1; ships only"],
        "basis": "in service | planned", "source": "https://...", "words": "the words on that page", "note": ""}]}
    return page("Work package G2: a home for every unit the world campaign doesn't use", "GPT", f"""
Table 1 lists {len(idle)} ships and aircraft a player can buy in GCO and never meets, because none is in
the world when a campaign starts. For each, decide whether one belongs there in October 2028. If so, say where it
is based, how many to show (a flight of 2 to 12 aircraft, or the ships really based there), and the hull names.
Many will be "leave out": older versions, test aircraft, doubles of the same class from two authors. Say so.
The two sides must stay level, so don't favour one. Do about 60 rows to an answer.

Work nation by nation. The most useful first: China, Russia ("Soviet" in the table), Iran, North Korea, then the rest.
""", form, "## Table 1: units not in the world\n\n"
        + table(("id", "name", "nation", "years", "hull names valid in 2028"),
                [(r["unit"], r["name"], r["nations"], f"{r['from'] or '?'}-{'' if r['to'] in ('', 9999) else r['to']}",
                  "; ".join(hulls(r["unit"])[:12]) if r["kind"] == "vessel" else "aircraft")
                 for r in sorted(idle, key=lambda r: (r["nations"], r["kind"], r["unit"]))])
        + "\n\n## Table 2: the bases\n\n"
        + table(("id", "name", "nation", "side", "kind", "lat", "lon"),
                [(b["id"], b["name"], b["nation"], b["side"], b["kind"], round(b["lat"], 2),
                  round((b["lon"] + 180) % 360 - 180, 2)) for b in data["bases"]]))


def theatre_units(every, nations):
    return sorted((r for r in every.values() if r["kind"] in ("vessel", "aircraft") and use.current(r)
                   and not r["invented"] and r["gco_sold"] and set(r["nations"].split()) & set(nations)
                   and not r["unit"].endswith("_rsa")),
                  key=lambda r: (r["tf_placed"] + r["tf_embarked"], r["nations"], r["unit"]))


def missions(every, key):
    title, idea, nations = THEATRES[key]
    form = {"package": "missions", "theatre": key, "campaign_title": "", "premise": "three sentences",
            "missions": [{"number": 1, "title": "", "date": "2028-10-14", "task": "what the player is ordered to do",
                          "why": "what the last mission changed", "decision": "the choice that makes this mission interesting",
                          "win": "", "lose": "", "twist": "what changes half way, and what tells the player",
                          "own": [{"unit": "id", "count": 1, "names": [], "at": [26.1, 52.3]}],
                          "enemy": [{"unit": "id", "count": 2, "names": [], "at": [26.9, 55.1], "behaviour": ""}],
                          "neutral": "traffic the player must not hit", "carries_on": "what a loss here costs later"}],
            "sources": [{"fact": "", "source": "https://...", "words": ""}]}
    rows = [(r["unit"], r["name"], r["nations"], "yes" if r["tf_placed"] or r["tf_embarked"] else "no",
             "; ".join(hulls(r["unit"])[:12]) if r["kind"] == "vessel" else "aircraft")
            for r in theatre_units(every, nations)]
    return page(f"Work package G3: a short campaign for {title}", "GPT", f"""
{idea}

MNO has no campaign here yet. Write the outline of one, **five missions** long.
The player commands a small task group and buys its ships between missions, so losses carry on.

What makes a good one: each mission asks for a real decision, not only "destroy the enemy"; the enemy has a plan of
its own; what happens in one mission changes the next; the forces are small enough to follow (at most 12 ships and
16 aircraft a side); the distances can be sailed in the time. Prefer units marked "no" under "used in a mission yet": no mission
has used them. Positions are latitude and longitude in degrees, at sea for ships. Use hull names
exactly as the table gives them. Write the mission text in plain, calm naval English. No real living person is named or quoted, and no
real event after today is claimed as fact.
""", form, "## The units of this theatre\n\n" + table(("id", "name", "nation", "used in a mission yet", "hull names valid in 2028"), rows))


def sea(_every):
    data = gco()["traffic"]
    form = {"package": "sea", "lanes": [{"name": "", "weight": 1, "points": [[51.0, 1.5], [50.2, -1.0]],
                                        "ships": "kinds of ship seen here", "source": "https://...", "words": ""}],
            "fishing_grounds": [{"name": "", "nation": "", "points": [[0, 0], [0, 0], [0, 0]], "season": "",
                                 "boats": "kind and length", "source": "https://...", "words": ""}],
            "airways": [{"name": "", "weight": 1, "points": [[0, 0], [0, 0]], "airlines": [], "source": "https://...", "words": ""}],
            "wildlife": [{"species": "", "where": [[0, 0], [0, 0], [0, 0]], "months": "", "source": "https://...", "words": ""}]}
    lon = lambda x: round((x + 180) % 360 - 180, 1)  # noqa: E731
    return page("Work package M1: the real traffic of the world's seas", "Gemini (with Google Search switched on)", """
GCO fills the sea with neutral ships, fishing boats, airliners and whales that the player has to tell from the enemy.
It has the lanes and airways below. Find what is missing, with sources:

1. **Shipping lanes**: 20 more. Every point must be at sea, and the line between two points must not cross land. Put
   points at each turn. `weight` is 1 (quiet) to 5 (Malacca).
2. **Fishing grounds**: 20, as an outline of three to eight points, with who fishes there and in which months.
   October matters most.
3. **Airways**: 15 long routes over the sea, with two to five points and the airlines that fly them in 2026.
4. **Whales and dolphins**: where each of ten species is found in October.

Don't propose new ports, bases or straits. The campaign's map is baked and can't take them.
""", form, "## Lanes there are\n\n" + table(("name", "weight", "points"), [
        (w["name"], w["weight"], " ".join(f"({a:.1f}, {lon(b)})" for a, b in w["points"][:8])) for w in data["lanes"]])
        + "\n\n## Airways there are\n\n" + table(("name", "weight"), [(w["name"], w["weight"]) for w in data["airways"]]))


def dossiers(_every):
    form = {"package": "dossiers", "theatre": "gulf", "summary": "150 words a player reads before the first mission",
            "places": [{"name": "", "lat": 0.0, "lon": 0.0, "why_it_matters": "", "source": "https://...", "words": ""}],
            "depth_and_sound": {"text": "water depth, layers, noise, what that does to sonar", "source": "https://...", "words": ""},
            "weather_october": {"text": "wind, sea state, visibility, ice", "source": "https://...", "words": ""},
            "order_of_battle": [{"nation": "", "force": "", "home": "", "ships_or_aircraft": "", "as_of": "2026-12",
                                 "source": "https://...", "words": ""}],
            "what_each_side_wants": "", "rules_and_limits": "territorial waters, straits transit, treaties that bind a commander",
            "reading": [{"title": "", "source": "https://..."}]}
    return page("Work package M2: a dossier for each new theatre", "Gemini (with Deep Research)", """
Six theatres have no MNO campaign of their own yet. Write one dossier per chat. It becomes the briefing room of a
campaign, so it has to be right, and every line has to carry its source. Order: Gulf, Baltic, Taiwan, Korea, eastern
Mediterranean, Cape.

Give 10 to 15 places a commander would know (channels, banks, chokepoints, islands, ports) with their position to a
tenth of a degree, and the order of battle of each navy and air force there as it stands now, with the date of the
source. Say where sources disagree. Name no living person.
""", form, "## The theatres\n\n" + table(("key", "theatre", "idea", "nations"),
                                        [(k, t, i, ", ".join(n)) for k, (t, i, n) in THEATRES.items()]))


def photos(every):
    have = {u["unit_id"].lower() for u in load_js(PHOTOS)["units"]}
    need = [r for r in every.values() if r["kind"] in ("vessel", "aircraft", "land") and use.current(r)
            and not r["invented"] and r["unit"] not in have and not r["unit"].startswith(("civ_", "cct_"))
            and not r["unit"].endswith("_rsa")]
    need.sort(key=lambda r: (not in_world(r), not r["gco_sold"], r["nations"], r["unit"]))
    form = {"package": "photos", "entries": [{
        "unit": "an id from the table", "file": "File:Exact name on Commons.jpg", "page": "https://commons.wikimedia.org/wiki/File:...",
        "author": "as the page gives it", "licence": "CC BY-SA 4.0", "shows": "which ship, aircraft or vehicle, and when",
        "match": "this very type | same class, other version", "note": ""}]}
    return page("Work package M3: real photos for units without one", "Gemini (with Google Search switched on)", f"""
MNO's gallery shows a real photograph of each unit with its author's name. These {len(need)} units have none. Find
one on **Wikimedia Commons** for each. The first rows matter most: they are units a player meets from the first day.

- Only these licences: CC0, CC BY, CC BY-SA (any version), or public domain. Never "NC" or "ND", never "fair use".
- Open the file's page and copy its name, author and licence from there. Don't write them from memory.
- A real photo of the real thing: no drawing, model, game picture or AI image. The whole unit visible, by day, at
  least 1,200 pixels wide, no person's face as the subject.
- `"file": null` if there is none. Many will have none, and that is fine.

Do 40 rows to an answer.
""", form, "## Units without a photo\n\n" + table(("id", "name", "nation", "kind"),
                                                [(r["unit"], r["name"], r["nations"], r["kind"]) for r in need]))


PACKAGES = {"G1-GROUND-FORCES.md": ground, "G2-HOME-BASES.md": stations, **{f"G3-CAMPAIGN-{k.upper()}.md": (lambda every, k=k: missions(every, k)) for k in THEATRES},
            "M1-SEA-TRAFFIC.md": sea, "M2-THEATRE-DOSSIERS.md": dossiers, "M3-PHOTOS.md": photos}


def problems(answer):
    """What is wrong with an answer, line by line. An empty list means it can be built in."""
    kind, out = answer.get("package"), []
    known = units()

    def unit(uid, where, kinds=None):
        r = known.get(str(uid).lower())
        if r is None:
            out.append(f"{where}: no unit {uid!r}")
        elif kinds and r["kind"] not in kinds:
            out.append(f"{where}: {uid} is a {r['kind']} unit")
        return r

    def source(e, where):
        if not re.match(r"https?://\S+\.\S+", str(e.get("source") or "")) or not e.get("words"):
            out.append(f"{where}: no source, or no words from it")

    def place(p, where):
        if not (isinstance(p, list) and len(p) == 2 and all(isinstance(x, (int, float)) for x in p)
                and abs(p[0]) <= 90 and abs(p[1]) <= 180):
            out.append(f"{where}: {p!r} is not a latitude and longitude")

    def named(uid, names, where):
        ok = set(hulls(uid))
        out.extend(f"{where}: {uid} has no hull {n!r} in 2028" for n in names or [] if n not in ok)

    if kind == "ground":
        nations = json.loads(FORCES.read_text(encoding="utf-8"))["nations"]
        for i, e in enumerate(answer["entries"], 1):
            where = f"entry {i} ({e.get('nation')})"
            if e.get("nation") not in nations or e.get("role") not in ROLES:
                out.append(f"{where}: unknown nation or role")
            if e.get("unit"):
                unit(e["unit"], where, {"land"})
                source(e, where)
    elif kind == "stations":
        bases = {b["id"]: b for b in gco()["bases"]}
        for i, e in enumerate(answer["entries"], 1):
            where = f"entry {i} ({e.get('unit')})"
            r = unit(e.get("unit"), where, {"vessel", "aircraft"})
            if e.get("verdict") != "place" or r is None:
                continue
            b = bases.get(e.get("base"))
            if b is None:
                out.append(f"{where}: no base {e.get('base')!r}")
            elif (b["kind"] == "AirBase") != (r["kind"] == "aircraft"):
                out.append(f"{where}: {b['id']} is a {b['kind']}")
            if not isinstance(e.get("count"), int) or not 1 <= e["count"] <= 24:
                out.append(f"{where}: count {e.get('count')!r}")
            if r["kind"] == "vessel":
                named(r["unit"], e.get("names"), where)
            source(e, where)
    elif kind == "missions":
        for m in answer["missions"]:
            for side in ("own", "enemy"):
                for e in m.get(side, []):
                    where = f"mission {m.get('number')} {side}"
                    r = unit(e.get("unit"), where)
                    place(e.get("at"), where)
                    if r and r["kind"] == "vessel":
                        named(r["unit"], e.get("names"), where)
    elif kind == "sea":
        for part in ("lanes", "fishing_grounds", "airways", "wildlife"):
            for i, e in enumerate(answer.get(part, []), 1):
                where = f"{part} {i} ({e.get('name') or e.get('species')})"
                for p in e.get("points") or e.get("where") or [None]:
                    place(p, where)
                source(e, where)
    elif kind == "dossiers":
        for i, e in enumerate(answer.get("places", []), 1):
            place([e.get("lat"), e.get("lon")], f"place {i}")
            source(e, f"place {i}")
        for i, e in enumerate(answer.get("order_of_battle", []), 1):
            source(e, f"order of battle {i}")
    elif kind == "photos":
        for i, e in enumerate(answer["entries"], 1):
            where = f"entry {i} ({e.get('unit')})"
            unit(e.get("unit"), where)
            if e.get("file") and not (LICENCES.match(str(e.get("licence"))) and e.get("author")
                                      and str(e.get("page")).startswith("https://commons.wikimedia.org/wiki/File:")):
                out.append(f"{where}: licence, author or Commons page is missing or not allowed")
    else:
        out.append(f"unknown package {kind!r}")
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("what", choices=("make", "check"))
    ap.add_argument("path", type=Path)
    args = ap.parse_args()
    if args.what == "check":
        found = problems(json.loads(args.path.read_text(encoding="utf-8")))
        print("\n".join(found) or "nothing wrong: the facts still need a reader")
        sys.exit(bool(found))
    every = units()
    args.path.mkdir(parents=True, exist_ok=True)
    for name, build in PACKAGES.items():
        text = build(every)
        (args.path / name).write_text(text, encoding="utf-8")
        print(f"{name}: {len(text) // 1024} KB")


if __name__ == "__main__":
    main()
