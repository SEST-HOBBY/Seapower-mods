#!/usr/bin/env python3
"""Pick the world's capitals, large cities, major ports and major airports for
the mission editor's map from Natural Earth, and write them to world.json.

Run once per Natural Earth release, with the folder that holds its GeoJSON
files (https://github.com/nvkelso/natural-earth-vector, folder geojson):

    python3 integration/editor-places/select_world.py /path/to/geojson

    ne_50m_populated_places_simple.geojson   capitals and large cities
    ne_10m_populated_places_simple.geojson   the country of a port or airport
    ne_10m_ports.geojson
    ne_10m_airports.geojson

Natural Earth is in the public domain. world.json keeps what was picked, so
the build (build_places.py) needs neither the files nor the network; it is
that tool that leaves out a place the game or MNO's other lists already show.
"""
import json
import math
import sys
import unicodedata
from pathlib import Path

HERE = Path(__file__).resolve().parent
FORMAT = "mno-editor-world/1"

CITY_POPULATION = 1_000_000     # a city this large, or any national capital
PORT_RANK = 5                   # Natural Earth scalerank: 3 the largest ports, 8 the smallest
AIRPORT_RANK = 4                # 2 the largest airports, 9 the smallest
AIRPORT_WORDS = ("int'l", "intl", "airport", "afb", "field", "air base", "airfield", "airbase", "aerodrome")
COUNTRY_KM = 200.0              # a port or airport takes the country of the nearest town within this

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
}


def plain(name):
    """A name as an ini section can carry it: ASCII, none of [ ] = ; # //."""
    text = unicodedata.normalize("NFKD", name or "")
    text = "".join(c for c in text if not unicodedata.combining(c))
    for a, b in (("\u2019", "'"), ("\u2018", "'"), ("\u2013", "-"), ("\u2014", "-"), ("\u00df", "ss"), ("\u00f8", "o"), ("\u00d8", "O"),
                 ("\u0131", "i"), ("\u0142", "l"), ("\u0141", "L"), ("\u00e6", "ae"), ("\u00c6", "Ae"), ("\u0111", "d"), ("\u0110", "D")):
        text = text.replace(a, b)
    text = " ".join(text.split())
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


def main():
    if len(sys.argv) != 2:
        print(__doc__, file=sys.stderr)
        return 2
    folder = Path(sys.argv[1])

    towns = []          # (lat, lon, nation) of every town Natural Earth lists: who a port or airport belongs to
    for f in features(folder, "ne_10m_populated_places_simple"):
        p = f["properties"]
        land = nation(p.get("adm0name") or p.get("sov0name") or "")
        if land:
            lon, lat = f["geometry"]["coordinates"][:2]
            towns.append((lat, lon, land))

    def country(lat, lon):
        best, where = COUNTRY_KM, None
        for a, o, land in towns:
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

    ports, seen = [], set()
    for f in features(folder, "ne_10m_ports"):
        p = f["properties"]
        if int(p["scalerank"]) > PORT_RANK:
            continue
        name = plain(p["name"])
        lon, lat = f["geometry"]["coordinates"][:2]
        land = country(lat, lon)
        if not name or not land or name.lower() in seen:
            continue
        seen.add(name.lower())
        ports.append({"name": name, "lat": round(lat, 4), "lon": round(lon, 4), "nation": land, "rank": int(p["scalerank"])})
    ports.sort(key=lambda c: (c["rank"], c["name"]))

    airports, seen = [], set()
    for f in features(folder, "ne_10m_airports"):
        p = f["properties"]
        if int(p["scalerank"]) > AIRPORT_RANK or "major" not in (p.get("type") or ""):
            continue
        name = plain(p["name"])       # Natural Earth's short map label ("Indira Gandhi Int'l")
        if name and not any(name.lower().endswith(w) for w in AIRPORT_WORDS):
            name += " Airport"
        lon, lat = f["geometry"]["coordinates"][:2]
        land = country(lat, lon)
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
        "source": "Natural Earth (naturalearthdata.com), public domain: 1:50m populated places, 1:10m ports, 1:10m airports; "
                  "countries of ports and airports from the nearest 1:10m populated place",
        "picked": {"cities": f"national capitals and cities of {CITY_POPULATION:,} people or more",
                   "ports": f"scalerank {PORT_RANK} or better", "airports": f"type major, scalerank {AIRPORT_RANK} or better"},
        "cities": cities, "ports": ports, "airports": airports,
    }
    (HERE / "world.json").write_text(json.dumps(out, indent=1, ensure_ascii=True) + "\n", encoding="utf-8", newline="\n")
    print(f"wrote world.json: {len(cities)} cities, {len(ports)} ports, {len(airports)} airports")
    return 0


if __name__ == "__main__":
    sys.exit(main())
