#!/usr/bin/env python3
"""MNO's lists of places for the mission editor's map.

    python3 integration/editor-places/build_places.py            write the lists
    python3 integration/editor-places/build_places.py --check    fail if they are out of date
    python3 integration/editor-places/build_places.py --census   what each list holds, and the game's own lists

The game's mission editor draws the places of "city lists" (a section per
place with Location and Nation, and ShowAs for a port or airfield marker).
MNO's Runtime (EditorWorldPlaces, EditorDefaults.cs) hands the editor more
lists than the two a new mission names: the game's own lists for the rest of
the world, found at run time, and the lists written here, which ship in
plugins/editor-places beside the Runtime:

    naval-bases.ini  the naval bases and ports of the GCO campaigns
    air-bases.ini    their air bases
    cities.ini       their key cities that no game list already shows
    points.ini       straits, canals, capes and other strategic points (places.json)

The bases and cities are read from GCO as built in this repository, which
ships in the same item, and from the release records under docs/releases for
the two regional campaigns that are no longer in it. --check fails when the
campaign changed and the lists were not rebuilt. Nothing here is copied from
the game: its own lists are read on the player's PC.
"""
import argparse
import hashlib
import importlib.util
import json
import math
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = HERE / "editor-places"
BUILT = ROOT / "integration/world-sandbox/SEST_World_Campaign"
RELEASES = ROOT / "docs/releases"
GAME_LISTS = ROOT / "mods-source/_vanilla/original/campaigns"
CAMPAIGNS = (
    "dynamic_campaigns/sest-world-regions-2028/campaign.json",
    "dynamic_campaigns/sest-gco-northern-flank-2028/campaign.json",
    "dynamic_campaigns/sest-gco-northern-sea-route-2028/campaign.json",
)
FORMAT = "mno-editor-places/1"
# What a list of places may say about a place: the keys of the game's own
# city lists (EditorDefaultsRules.PlaceKeys; the review test holds both to
# the same answer on the game's files).
PLACE_KEYS = {"location", "nation", "showas", "ports", "port", "airports", "airport", "installations", "installation",
              "startinglogistics", "logisticsgrowthperday"}
# A key city this close to a place a game list already shows is left out.
SAME_PLACE_KM = 15.0
WORLD_CITY_KM = 25.0            # a world city this near a town already shown is that town
WORLD_FORMAT = "mno-editor-world/1"
MARKER = {"NavalBase": "Port", "Port": "Port", "AirBase": "Airport"}


def version(folder):
    """(1, 2, 3) for docs/releases/1.2.3; None for a folder that is no update record."""
    if not re.fullmatch(r"\d+(\.\d+)+", folder.name) or not (folder / "update.json").is_file():
        return None
    return tuple(int(part) for part in folder.name.split("."))


def campaign_file(name):
    """A campaign file as the pack ships it, else as it was last published."""
    built = BUILT / name
    return built.read_bytes() if built.is_file() else published(name)[0]


def published(name):
    """(bytes, release) of a campaign file as the newest release record has it."""
    records = sorted((v, f) for f in RELEASES.iterdir() for v in [version(f)] if v)
    # A file the newest record does not change is still what that release publishes.
    newest = records[-1][1].name
    for _, folder in reversed(records):
        recipe = folder / "campaigns.py"
        if recipe.is_file():
            # The record's own recipe (it edits the copy of the release before it).
            sys.dont_write_bytecode = True
            spec = importlib.util.spec_from_file_location(f"release_{folder.name.replace('.', '_')}_campaigns", recipe)
            module = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(module)
            if name in module.recipe()["campaigns"]:
                return module.build(name), newest
        if (folder / "update" / name).is_file():
            return (folder / "update" / name).read_bytes(), newest
        # A record whose builders reproduce the file lists its bytes and where they are built.
        manifest = json.loads((folder / "update.json").read_bytes())
        digest = {entry["path"]: entry["sha256"] for entry in manifest.get("files", [])}.get(name)
        for source in manifest.get("sources", []) if digest else []:
            built = ROOT / source / name
            if built.is_file() and hashlib.sha256(built.read_bytes()).hexdigest() == digest:
                return built.read_bytes(), newest
    raise SystemExit(f"no release record under docs/releases has {name}")


def content(raw):
    """A line as the game's ini reader keeps it."""
    line = raw.split("//", 1)[0].split("#", 1)[0].strip()
    return "" if line.startswith(";") else line


def sections(lines):
    """[(name, {key: value})] of an ini list, first value of a key kept."""
    out = []
    for raw in lines:
        line = content(raw)
        if not line:
            continue
        if line.startswith("["):
            if not line.endswith("]"):
                return None
            out.append((line[1:-1], {}))
        elif "=" in line and line.index("=") > 0:
            if not out:
                return None
            key, value = line.split("=", 1)
            out[-1][1].setdefault(key.strip().lower(), value.strip())
    return out


def is_place_list(lines):
    """True when the lines are a list of places as the editor's city loader reads one."""
    parsed = sections(lines)
    if parsed is None:
        return False
    places = 0
    for _, keys in parsed:
        if not keys:
            continue                    # a heading, as in the game's cities.ini
        if set(keys) - PLACE_KEYS or "location" not in keys or "nation" not in keys:
            return False
        places += 1
    return places > 0


def game_places():
    """{list name: [(place, lat, lon)]} of the game's own lists of places, as captured."""
    out = {}
    for path in sorted(GAME_LISTS.glob("*.ini"), key=lambda p: p.name.lower()):
        lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
        if not is_place_list(lines):
            continue
        rows = []
        for name, keys in sections(lines):
            try:
                lat, lon = (float(x) for x in keys["location"].split(",")[:2])
            except (KeyError, ValueError):
                continue
            rows.append((name, lat, lon))
        out[path.stem] = rows
    return out


def km(lat1, lon1, lat2, lon2):
    a1, o1, a2, o2 = map(math.radians, (lat1, lon1, lat2, lon2))
    h = math.sin((a2 - a1) / 2) ** 2 + math.cos(a1) * math.cos(a2) * math.sin((o2 - o1) / 2) ** 2
    return 12742 * math.asin(math.sqrt(h))


def east(lon):
    """A longitude as the game writes one: -180 to 180 (the campaigns count past 180 across the Pacific)."""
    return (lon + 180.0) % 360.0 - 180.0


def gather():
    """MNO's lists as {name: (title, [place])}, a place = (name, lat, lon, nation, marker)."""
    data = json.loads((HERE / "places.json").read_text(encoding="utf-8"))
    if data["format"] != FORMAT:
        raise SystemExit(f"places.json is {data['format']}, this tool reads {FORMAT}")
    nation_names = data["nation_names"]
    naval, air, cities, seen = [], [], [], {}
    key_cities = {}
    for campaign in CAMPAIGNS:
        world = json.loads(campaign_file(campaign))
        for base in world["bases"]:
            name = base["name"].strip()
            place = (name, round(base["lat"], 4), round(east(base["lon"]), 4), nation_names.get(base["nation"], base["nation"].replace("_", " ")), MARKER[base["kind"]])
            if name in seen:
                if km(place[1], place[2], seen[name][1], seen[name][2]) > 5 or place[4] != seen[name][4]:
                    raise SystemExit(f"{name}: two campaigns put it in different places or as different kinds")
                continue
            seen[name] = place
            (air if place[4] == "Airport" else naval).append(place)
        for city in world.get("keyCities", []):
            key_cities.setdefault(city["name"].strip(), (round(city["lat"], 4), round(east(city["lon"]), 4)))
    shown = [(n.lower(), lat, lon) for rows in game_places().values() for n, lat, lon in rows]
    for name, (lat, lon) in key_cities.items():
        if any(n == name.lower() or km(lat, lon, a, o) < SAME_PLACE_KM for n, a, o in shown):
            continue
        if name not in data["city_nations"]:
            raise SystemExit(f"key city {name}: add its nation to city_nations in places.json")
        cities.append((name, lat, lon, data["city_nations"][name], None))
    points = [(p["name"], round(p["lat"], 4), round(east(p["lon"]), 4), p.get("nation", "International"), None) for p in data["points"]]
    lists = {
        "naval-bases": ("Naval bases and ports of MNO's Global Command Operations campaigns.", naval),
        "air-bases": ("Air bases of MNO's Global Command Operations campaigns.", air),
        "cities": ("Key cities of MNO's Global Command Operations campaigns that no list of the game shows.", cities),
        "points": ("Straits, canals, capes and other strategic points.", points),
    }
    lists.update(world_lists(lists, shown))
    names = {}
    for key, (_, places) in lists.items():
        for name, lat, lon, nation, _ in places:
            if not (-90 <= lat <= 90 and -180 <= lon <= 180):
                raise SystemExit(f"{key}: {name} is off the globe ({lat}, {lon})")
            if not name or not name.isascii() or any(c in name for c in "[]=;#") or "//" in name or not nation or not nation.isascii():
                raise SystemExit(f"{key}: {name!r} ({nation!r}) cannot be an ini section (plain ASCII, none of [ ] = ; # //)")
            if name.lower() in names:
                raise SystemExit(f"{name} is in both {names[name.lower()]} and {key}")
            names[name.lower()] = key
    return lists


def world_lists(lists, shown):
    """The three world lists from world.json (picked by select_world.py), less
    what the game's lists or MNO's own lists already show.

    A city is left out when a list has its name, or shows a town on the same
    spot under another spelling (the game's Ad-Dauha is Doha); a base or a
    strategic point beside a city does not stand for the city. A port is left
    out when anything already marks its harbour, the city itself or a naval
    base. A city with a major port beside it takes the port marker, as the
    game's Hamburg does. An airport is left out when another airfield is
    within reach."""
    data = json.loads((HERE / "world.json").read_text(encoding="utf-8"))
    if data["format"] != WORLD_FORMAT:
        raise SystemExit(f"world.json is {data['format']}, this tool reads {WORLD_FORMAT}")
    marked = list(shown) + [(name.lower(), lat, lon) for _, places in lists.values() for name, lat, lon, _, _ in places]
    names = {n for n, _, _ in marked}
    towns = [(a, o) for _, a, o in shown] + [(lat, lon) for _, lat, lon, _, _ in lists["cities"][1]]
    fields = [(lat, lon) for _, lat, lon, _, _ in lists["air-bases"][1]]

    def clear(lat, lon, radius, among):
        return not any(abs(a - lat) < 1.0 and km(lat, lon, a, o) < radius for a, o in among)

    cities, ports, airports = [], [], []
    for c in data["cities"]:
        if c["name"].lower() in names or not clear(c["lat"], c["lon"], WORLD_CITY_KM, towns):
            continue
        harbour = any(abs(p["lat"] - c["lat"]) < 1.0 and km(c["lat"], c["lon"], p["lat"], p["lon"]) < SAME_PLACE_KM for p in data["ports"])
        cities.append((c["name"], c["lat"], c["lon"], c["nation"], "Port" if harbour else None))
        names.add(c["name"].lower())
        marked.append((c["name"].lower(), c["lat"], c["lon"]))
    for p in data["ports"]:
        if p["name"].lower() in names or not clear(p["lat"], p["lon"], SAME_PLACE_KM, [(a, o) for _, a, o in marked]):
            continue
        ports.append((p["name"], p["lat"], p["lon"], p["nation"], "Port"))
        names.add(p["name"].lower())
        marked.append((p["name"].lower(), p["lat"], p["lon"]))
    for a in data["airports"]:
        if a["name"].lower() in names or not clear(a["lat"], a["lon"], SAME_PLACE_KM, fields):
            continue
        airports.append((a["name"], a["lat"], a["lon"], a["nation"], "Airport"))
        names.add(a["name"].lower())
        fields.append((a["lat"], a["lon"]))
    return {
        "world-cities": ("National capitals and cities of a million people or more that no other list shows (Natural Earth, public domain).", cities),
        "world-ports": ("Major ports of the world whose harbour no other list marks (MNO's choice of ports; positions from Natural Earth, public domain).", ports),
        "world-airports": ("Major airports of the world away from the air bases MNO lists (Natural Earth, public domain).", airports),
    }


def text(key, title, places):
    lines = [
        f"; MNO mission editor places: {title}",
        "; Shown on the mission editor's map by MNO's Runtime (EditorWorldPlaces in plugins/sest_runtime.ini).",
        "; Written by MNO's build (integration/editor-places/build_places.py); an MNO update replaces this file.",
        "; For places of your own, put another .ini of the same form in this folder: a [Name] per place with",
        "; Location=latitude, longitude and Nation=..., and ShowAs=Port or ShowAs=Airport for that marker.",
        "",
    ]
    for name, lat, lon, nation, marker in places:
        lines += [f"[{name}]", f"Location={lat:.4f}, {lon:.4f}", f"Nation={nation}"]
        if marker:
            lines.append(f"ShowAs={marker}")
        lines.append("")
    return "\n".join(lines)


def build():
    return {f"{key}.ini": text(key, title, places) for key, (title, places) in gather().items()}


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--check", action="store_true", help="fail if the committed lists differ from a fresh build")
    parser.add_argument("--census", action="store_true", help="print what each list holds")
    args = parser.parse_args()
    files = build()
    if args.census:
        for key, (title, places) in gather().items():
            print(f"{key}: {len(places)} places. {title}")
        game = game_places()
        print(f"the game's own lists of places ({len(game)}): " + ", ".join(f"{name} {len(rows)}" for name, rows in game.items()))
        return 0
    stale = [name for name, body in files.items() if not (OUT / name).is_file() or (OUT / name).read_bytes() != body.encode("ascii")]
    extra = sorted(p.name for p in OUT.glob("*.ini") if p.name not in files) if OUT.is_dir() else []
    if args.check:
        if stale or extra:
            print("out of date: " + ", ".join(stale + extra) + ". Run integration/editor-places/build_places.py", file=sys.stderr)
            return 1
        print(f"{len(files)} lists up to date")
        return 0
    OUT.mkdir(exist_ok=True)
    for name in extra:
        (OUT / name).unlink()
    for name, body in files.items():
        (OUT / name).write_bytes(body.encode("ascii"))
    print(f"wrote {len(files)} lists to {OUT.relative_to(ROOT)}" + (f" ({len(stale)} changed)" if stale else " (no change)"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
