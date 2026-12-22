#!/usr/bin/env python3
"""Pick the world's capitals, large cities, major ports and major airports for
the mission editor's map from Natural Earth, and write them to world.json.

Run once per Natural Earth release, with the folder that holds its GeoJSON
files (https://github.com/nvkelso/natural-earth-vector, folder geojson):

    python3 integration/editor-places/select_world.py /path/to/geojson

    ne_50m_populated_places_simple.geojson   capitals and large cities
    ne_10m_populated_places_simple.geojson   towns: a port Natural Earth lists only as a town
    ne_10m_ports.geojson                     where each port of major-ports.txt lies
    ne_10m_airports.geojson
    ne_10m_admin_0_countries.geojson         the country a port or airport lies in

Natural Earth is in the public domain. Which ports are major is MNO's own
list, major-ports.txt: Natural Earth ranks ports by the calls of all ships,
so a cruise stop outranks a container port there. world.json keeps what was
picked, so the build (build_places.py) needs neither the files nor the
network; it is that tool that leaves out a place the game or MNO's other
lists already show.
"""
import json
import math
import sys
import unicodedata
from pathlib import Path

HERE = Path(__file__).resolve().parent
FORMAT = "mno-editor-world/1"

CITY_POPULATION = 1_000_000     # a city this large, or any national capital
PORTS = HERE / "major-ports.txt"  # which ports; Natural Earth gives where
AIRPORT_RANK = 4                # 2 the largest airports, 9 the smallest
AIRPORT_WORDS = ("int'l", "intl", "airport", "afb", "field", "air base", "airfield", "airbase", "aerodrome")
SHORE_KM = 20.0                 # a quay just off a country's outline still belongs to it
COUNTRY_KM = 200.0              # failing that, the country of the nearest town within this

# Where the outline and the place disagree: the airport of Tijuana lies on the
# border, and Natural Earth's point for it falls on the other side.
NATION_OF = {"General Abelardo L Rodriguez Int'l": "Mexico"}

# Natural Earth's country names, as MNO's other lists write them.
NATIONS = {
    "United States of America": "US", "United Kingdom": "UK", "Russian Federation": "Russia",
    "Republic of Korea": "South Korea", "Korea, South": "South Korea", "South Korea": "South Korea",
    "Dem. Rep. Korea": "North Korea", "Korea, North": "North Korea", "North Korea": "North Korea",
    "People's Republic of China": "China", "Republic of the Congo": "Congo", "Congo (Brazzaville)": "Congo",
    "Democratic Republic of the Congo": "DR Congo", "Congo (Kinshasa)": "DR Congo",
    "United Republic of Tanzania": "Tanzania", "The Bahamas": "Bahamas", "The Gambia": "Gambia",
    "Ivory Coast": "Ivory Coast", "Cote d'Ivoire": "Ivory Coast", "Republic of Serbia": "Serbia",
    "Federated States of Micronesia": "Micronesia", "Czechia": "Czech Republic", "East Timor": "Timor-Leste",
    "Hong Kong S.A.R.": "China", "Macao S.A.R": "China", "Macau S.A.R": "China", "eSwatini": "Eswatini",
    "Swaziland": "Eswatini", "Myanmar": "Myanmar", "Vatican": "Vatican City", "Kingdom of Norway": "Norway",
    "Kingdom of Spain": "Spain", "French Republic": "France", "Kingdom of the Netherlands": "Netherlands",
    "Guinea Bissau": "Guinea-Bissau", "Bahamas, The": "Bahamas", "Gambia, The": "Gambia", "Macao S.A.R.": "China",
    "Republic of Congo": "Congo", "Cabo Verde": "Cape Verde", "United Arab Emirates": "UAE",
}


def plain(name):
    """A name as an ini section can carry it: ASCII, no comma (no list of the
    game has one in a name), none of [ ] = ; # //."""
    text = unicodedata.normalize("NFKD", name or "")
    text = "".join(c for c in text if not unicodedata.combining(c))
    for a, b in (("\u2019", "'"), ("\u2018", "'"), ("\u2013", "-"), ("\u2014", "-"), ("\u00df", "ss"), ("\u00f8", "o"), ("\u00d8", "O"),
                 ("\u0131", "i"), ("\u0142", "l"), ("\u0141", "L"), ("\u00e6", "ae"), ("\u00c6", "Ae"), ("\u0111", "d"), ("\u0110", "D")):
        text = text.replace(a, b)
    text = " ".join(text.replace(",", " ").split())
    if not text or not text.isascii() or any(c in text for c in "[]=;#") or "//" in text:
        return None
    return text


def nation(name):
    name = NATIONS.get(name, name)
    return plain(name)


def km(lat1, lon1, lat2, lon2):
    a1, o1, a2, o2 = map(math.radians, (lat1, lon1, lat2, lon2))
    h = math.sin((a2 - a1) / 2) ** 2 + math.cos(a1) * math.cos(a2) * math.sin((o2 - o1) / 2) ** 2
    return 12742 * math.asin(math.sqrt(h))


def features(folder, name):
    data = json.loads((folder / f"{name}.geojson").read_text(encoding="utf-8"))
    return [f for f in data["features"] if f.get("geometry") and f["geometry"]["type"] == "Point"]


def fold(name):
    """A name for comparing: no accents, no case, a hyphen as a space."""
    text = unicodedata.normalize("NFKD", name or "")
    return " ".join("".join(c for c in text if not unicodedata.combining(c)).lower().replace("-", " ").split())


def inside(lon, lat, ring):
    hit, j = False, len(ring) - 1
    for i in range(len(ring)):
        xi, yi, xj, yj = ring[i][0], ring[i][1], ring[j][0], ring[j][1]
        if (yi > lat) != (yj > lat) and lon < (xj - xi) * (lat - yi) / (yj - yi) + xi:
            hit = not hit
        j = i
    return hit


def outlines(folder):
    """Every country's outline as (west, east, south, north, rings, nation)."""
    data = json.loads((folder / "ne_10m_admin_0_countries.geojson").read_text(encoding="utf-8"))
    out = []
    for f in data["features"]:
        land, shape = nation(f["properties"]["ADMIN"]), f["geometry"]
        for rings in ([shape["coordinates"]] if shape["type"] == "Polygon" else shape["coordinates"]):
            xs, ys = [c[0] for c in rings[0]], [c[1] for c in rings[0]]
            out.append((min(xs), max(xs), min(ys), max(ys), rings, land))
    return out


def port_list():
    """major-ports.txt as (name shown, Natural Earth's names, nation)."""
    out = []
    for number, line in enumerate(PORTS.read_text(encoding="utf-8").splitlines(), 1):
        line = line.split("#")[0].strip()
        if not line:
            continue
        names, at, land = line.partition("@")
        land, _, near = land.partition("@")
        shown, equals, others = names.partition("=")
        shown, land, near = shown.strip(), land.strip(), near.strip()
        try:
            near = tuple(float(v) for v in near.split(",")) if near else None
        except ValueError:
            near = ()
        if not at or not shown or not land or plain(shown) != shown or (near is not None and len(near) != 2):
            raise SystemExit(f"major-ports.txt line {number}: write a port as 'Name @ Nation' or 'Name = its names | ... @ Nation'")
        out.append((shown, [n.strip() for n in others.split("|")] if equals else [shown], land, near))
    return out


def main():
    if len(sys.argv) != 2:
        print(__doc__, file=sys.stderr)
        return 2
    folder = Path(sys.argv[1])

    towns = []          # (lat, lon, nation, name, another spelling) of every town Natural Earth lists
    for f in features(folder, "ne_10m_populated_places_simple"):
        p = f["properties"]
        land = nation(p.get("adm0name") or p.get("sov0name") or "")
        if land:
            lon, lat = f["geometry"]["coordinates"][:2]
            towns.append((lat, lon, land, fold(p.get("name")), fold(p.get("nameascii"))))
    lands = outlines(folder)

    def country(lat, lon):
        """The nation whose outline holds the point; a quay just off an
        outline belongs to it; far from any, the nation of the nearest town."""
        for west, east, south, north, rings, land in lands:
            if west <= lon <= east and south <= lat <= north and inside(lon, lat, rings[0]) and not any(inside(lon, lat, r) for r in rings[1:]):
                return land
        best, where = SHORE_KM, None
        for west, east, south, north, rings, land in lands:
            if lon < west - 0.5 or lon > east + 0.5 or lat < south - 0.3 or lat > north + 0.3:
                continue
            for x, y in ((c[0], c[1]) for c in rings[0]):
                if abs(y - lat) < 0.2 and abs(x - lon) < 0.5:
                    d = km(lat, lon, y, x)
                    if d < best:
                        best, where = d, land
        if where:
            return where
        best = COUNTRY_KM
        for a, o, land, _, _ in towns:
            if abs(a - lat) > 2.5:
                continue
            d = km(lat, lon, a, o)
            if d < best:
                best, where = d, land
        return where

    cities, seen = [], set()
    for f in features(folder, "ne_50m_populated_places_simple"):
        p = f["properties"]
        capital = p["featurecla"] == "Admin-0 capital"
        people = int(p.get("pop_max") or 0)
        if not capital and people < CITY_POPULATION:
            continue
        name, land = plain(p.get("nameascii") or p["name"]), nation(p.get("adm0name") or p.get("sov0name") or "")
        if not name or not land or name.lower() in seen:
            continue
        seen.add(name.lower())
        lon, lat = f["geometry"]["coordinates"][:2]
        cities.append({"name": name, "lat": round(lat, 4), "lon": round(lon, 4), "nation": land, "people": people, "capital": capital})
    cities.sort(key=lambda c: (-c["people"], c["name"]))

    harbours = {}       # Natural Earth's ports by name; a name can be several ports
    for f in features(folder, "ne_10m_ports"):
        lon, lat = f["geometry"]["coordinates"][:2]
        harbours.setdefault(fold(f["properties"]["name"]), []).append((lat, lon))
    ports, unknown, elsewhere, twice = [], [], [], []
    for shown, names, land, near in port_list():
        found = [(lat, lon, "port") for n in names for lat, lon in harbours.get(fold(n), [])]
        here = [h for h in found if country(h[0], h[1]) == land]
        if not here:
            towns_named = [(a, o, "town", t) for n in names for a, o, t, name, other in towns if fold(n) in (name, other)]
            found += [t[:3] for t in towns_named]
            here = [t[:3] for t in towns_named if t[3] == land]
        if not here:
            (elsewhere if found else unknown).append(shown if not found else f"{shown} (found in {', '.join(sorted({str(country(a, o)) for a, o, _ in found}))}, not {land})")
            continue
        lat, lon, kind = here[0]
        if any(km(lat, lon, a, o) > 15.0 for a, o, _ in here[1:]):
            # Several of the name in that nation: the one by the town of that
            # name, or the one nearest the position the list gives.
            centre = near or {(a, o) for n in names for a, o, t, name, other in towns if t == land and fold(n) in (name, other)}
            if not near and len(centre) != 1:
                twice.append(f"{shown} ({land})")
                continue
            a0, o0 = near or next(iter(centre))
            lat, lon, kind = min(here, key=lambda h: km(a0, o0, h[0], h[1]))
        ports.append({"name": shown, "lat": round(lat, 4), "lon": round(lon, 4), "nation": land, "from": kind})
    if elsewhere or twice:
        for line in elsewhere:
            print(f"major-ports.txt names another nation than Natural Earth shows: {line}", file=sys.stderr)
        for line in twice:
            print(f"major-ports.txt: Natural Earth has more than one port or town of this name in that nation: {line}", file=sys.stderr)
        return 1
    if len({p["name"].lower() for p in ports}) != len(ports):
        raise SystemExit("major-ports.txt names a port twice")
    ports.sort(key=lambda c: c["name"])

    airports, seen = [], set()
    for f in features(folder, "ne_10m_airports"):
        p = f["properties"]
        if int(p["scalerank"]) > AIRPORT_RANK or "major" not in (p.get("type") or ""):
            continue
        label = plain(p["name"])      # Natural Earth's short map label ("Indira Gandhi Int'l")
        name = label
        if name and not any(name.lower().endswith(w) for w in AIRPORT_WORDS):
            name += " Airport"
        lon, lat = f["geometry"]["coordinates"][:2]
        land = NATION_OF.get(label) or country(lat, lon)
        if not name or not land or name.lower() in seen:
            continue
        seen.add(name.lower())
        airports.append({"name": name, "lat": round(lat, 4), "lon": round(lon, 4), "nation": land, "rank": int(p["scalerank"]),
                         "code": plain(p.get("iata_code") or p.get("abbrev") or "") or ""})
    airports.sort(key=lambda c: (c["rank"], c["name"]))

    out = {
        "format": FORMAT,
        "about": "Capitals, large cities, major ports and major airports of the world for the mission editor's map. "
                 "Picked by select_world.py; build_places.py writes the lists and leaves out what the game or MNO's other lists already show.",
        "source": "Natural Earth (naturalearthdata.com), public domain: 1:50m populated places, 1:10m ports, 1:10m airports, "
                  "1:10m populated places for a port it lists only as a town; the country of a port or airport from its 1:10m country outlines "
                  "(borders as held on the ground). Which ports are major: major-ports.txt, MNO's own list",
        "picked": {"cities": f"national capitals and cities of {CITY_POPULATION:,} people or more",
                   "ports": "the ports major-ports.txt names that Natural Earth knows", "airports": f"type major, scalerank {AIRPORT_RANK} or better"},
        "not_in_natural_earth": sorted(unknown),
        "cities": cities, "ports": ports, "airports": airports,
    }
    (HERE / "world.json").write_text(json.dumps(out, indent=1, ensure_ascii=True) + "\n", encoding="utf-8", newline="\n")
    print(f"wrote world.json: {len(cities)} cities, {len(ports)} ports ({sum(p['from'] == 'town' for p in ports)} placed at their town), {len(airports)} airports")
    if unknown:
        print("ports of major-ports.txt that Natural Earth does not know, left out: " + ", ".join(sorted(unknown)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
