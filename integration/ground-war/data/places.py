#!/usr/bin/env python3
"""The places worth sending troops to, all over the world: sest-ground-places.json.

Airfields come from OurAirports (public domain), ports from Natural Earth
(public domain), fuel places from fuel.json here (positions read off each
place's own encyclopedia article, named in its row). Only the 44 nations of
GCO and the lands that go with them (nations.py), and the few places of
countries outside the war that keys.json names, as "~" with the country's code
and name; nothing within NEAR_BASE_KM of a base GCO already has. Every row says
where it comes from.

    python places.py <folder with OurAirports' csv files> <folder with the
                      Natural Earth geojson files> <campaign.json> <out.tsv>
"""
from __future__ import annotations

import collections
import csv
import json
import math
import re
import sys
from pathlib import Path

from shapely import STRtree
from shapely.geometry import Point, shape
from shapely.ops import nearest_points

from nations import BY_ISO
from roads import Countries, features, km, lines, plain

HERE = Path(__file__).resolve().parent
NEAR_BASE_KM = 12.0
LEAST_RUNWAY_M = 1000       # what a loaded transport needs on a short field
APART_KM = (28.0, 55.0)     # within 300 km of a GCO base, and elsewhere
PORT_APART_KM = 20.0
WORTH = (2.0, -0.5)         # a field worth fighting for, and the least where there is nothing else
ALONE_KM = 150.0            # "nothing else" within this
PAVED = ("ASP", "CON", "PEM", "BIT", "TAR", "PAV", "COP", "MAC", "ASF")


def runways(folder: Path):
    best = {}
    for r in csv.DictReader(open(folder / "runways.csv", encoding="utf-8")):
        if r["closed"] == "1" or not r["length_ft"]:
            continue
        metres = int(int(r["length_ft"]) * 0.3048)
        paved = r["surface"].upper().startswith(PAVED) or r["surface"].upper() in ("B", "C")
        heading = r["le_heading_degT"]
        if heading:
            heading, sure = float(heading), 1
        else:  # the runway's own number, ten degrees exact
            m = re.match(r"(\d{2})", r["le_ident"] or "")
            heading, sure = (int(m.group(1)) * 10.0, 0) if m else (0.0, 0)
        row = (paved, metres, heading % 360, sure)
        if row > best.get(r["airport_ident"], (False, 0)):
            best[r["airport_ident"]] = row
    return best


class Spread:
    """What has been taken, by squares of a degree."""

    def __init__(self):
        self.at = collections.defaultdict(list)

    def add(self, lat, lon):
        self.at[int(lat // 1), int(lon // 1)].append((lon, lat))

    def near(self, lat, lon, within) -> bool:
        wide = math.ceil(within / 111 / max(0.1, math.cos(math.radians(lat))))
        high = math.ceil(within / 111)
        return any(km((lon, lat), p) < within for y in range(-high, high + 1) for x in range(-wide, wide + 1)
                   for p in self.at.get((int(lat // 1) + y, int((lon + 180) // 1 + x) % 360 - 180), ()))


NEUTRAL = json.loads((HERE / "keys.json").read_text(encoding="utf-8"))["neutral"]


def outside(countries: Countries, lat: float, lon: float) -> str:
    code, name, nation = countries.rows[countries.nearest((lon, lat))]
    assert not nation, f"{name} is in the war"
    return f"~{code} {name}"


# Airfields keep apart from those of their own side only: Kinmen lies within sight of Xiamen, and both count.
def airfields(folder: Path, countries: Countries, bases: Spread, red: set):
    fields = {True: Spread(), False: Spread()}
    strips, rows = runways(folder), []
    for a in csv.DictReader(open(folder / "airports.csv", encoding="utf-8")):
        nation = BY_ISO.get(a["iso_country"])
        if a["ident"] in NEUTRAL["airfields"]:
            nation = outside(countries, float(a["latitude_deg"]), float(a["longitude_deg"]))
        if not nation or a["type"] not in ("large_airport", "medium_airport", "small_airport") or a["ident"] not in strips:
            continue
        paved, metres, heading, sure = strips[a["ident"]]
        if metres < LEAST_RUNWAY_M:
            continue
        name = plain(a["name"])
        if re.search(r"closed|abandoned|duplicate|heliport|ranch|farm|\[", name, re.I) or not name:
            continue
        military = bool(re.search(r"\b(air ?base|air force|AFB|naval air|NAS|air station|army air|military|RAF|kichi|BAN|FOL)\b", name, re.I))
        score = (min(metres, 3500) / 1000 + {"large_airport": 3, "medium_airport": 1.5}.get(a["type"], 0)
                 + (0.5 if a["scheduled_service"] == "yes" else 0) + military * 1.5 - (0 if paved else 2.0))
        rows.append((-score, a["ident"], name, nation, a["iso_country"], float(a["latitude_deg"]),
                     float(a["longitude_deg"]), metres, heading, paved, military))
    for score, ident, name, nation, iso, lat, lon, metres, heading, paved, military in sorted(rows):
        taken = fields[nation in red]
        apart = 0 if nation[0] == "~" else ALONE_KM if -score < WORTH[0] else APART_KM[0] if bases.near(lat, lon, 300) else APART_KM[1]
        if -score < WORTH[1] or bases.near(lat, lon, NEAR_BASE_KM) or taken.near(lat, lon, apart):
            continue
        taken.add(lat, lon)
        yield {"id": "gm_a_" + re.sub(r"[^a-z0-9]", "_", ident.lower()), "name": name, "kind": "airfield", "nation": nation,
               "land": iso, "lat": round(lat, 4), "lon": round(lon, 4), "runway": metres, "heading": round(heading, 1),
               "paved": paved, "worth": round(-score, 1), "from": "OurAirports " + ident}


def ports(ne: Path, countries: Countries, bases: Spread, taken: Spread):
    rows = []
    for f in json.loads((ne / "ne_10m_ports.geojson").read_text(encoding="utf-8"))["features"]:
        p, (lon, lat) = f["properties"], f["geometry"]["coordinates"][:2]
        rows.append((p["scalerank"], plain(p["name"]), lat, lon, p["ne_id"]))
    for rank, name, lat, lon, number in sorted(rows):
        code, land, nation = countries.rows[countries.nearest((lon, lat))]
        if (name in NEUTRAL["ports"] or f"{name}, {land}" in NEUTRAL["ports"]) and not nation:
            nation = outside(countries, lat, lon)
        if not nation or not name or bases.near(lat, lon, NEAR_BASE_KM) or taken.near(lat, lon, PORT_APART_KM):
            continue
        taken.add(lat, lon)
        yield {"id": f"gm_p_{number}", "name": name if re.search(r"\bport\b", name, re.I) else "Port of " + name, "kind": "port",
               "nation": nation, "land": code, "lat": round(lat, 4), "lon": round(lon, 4),
               "worth": round((9 - rank) * 0.8, 1), "from": f"Natural Earth ports {number}"}


def fuel(bases: Spread, taken: Spread, sea: Spread):
    for r in json.loads((HERE / "fuel.json").read_text(encoding="utf-8"))["places"]:
        if bases.near(r["lat"], r["lon"], 6.0) or taken.near(r["lat"], r["lon"], 12.0):
            continue
        taken.add(r["lat"], r["lon"])
        sea.add(r["lat"], r["lon"])
        yield {"id": "gm_f_" + re.sub(r"[^a-z0-9]+", "_", plain(r["article"]).lower()).strip("_"), "name": r["name"], "kind": "fuel",
               "nation": r["nation"], "land": "", "lat": r["lat"], "lon": r["lon"], "what": r["what"], "worth": 6.0,
               "from": "Wikipedia, " + plain(r["article"])}


class Reach:
    """Whether a road can be got to over land, and how far off it is: an island without roads is not reached from the shore opposite."""

    SHORE = 0.03  # degrees: piers, and what the coast line leaves out

    def __init__(self, ne: Path):
        self.roads = [line for _, line in lines(ne)]
        self.tree = STRtree(self.roads)
        self.land = [part for f in features(ne, "land.geojson") for g in [shape(f["geometry"])] for part in getattr(g, "geoms", [g])]
        self.dry = STRtree(self.land)

    def of(self, lat: float, lon: float) -> float:
        """Kilometres to the nearest road on the same piece of land; -1: there is none within 60 km."""
        here = Point(lon, lat)
        wide = max(0.05, math.cos(math.radians(lat)))
        ground = self.land[int(self.dry.nearest(here))]
        near = [nearest_points(here, self.roads[i])[1] for i in self.tree.query(here.buffer(0.6 / wide))]
        for away, p in sorted(((km((lon, lat), p.coords[0][:2]), p) for p in near), key=lambda x: x[0]):
            if away > 60:
                break
            if away < 2 or ground.distance(p) < self.SHORE and ground.distance(here) < self.SHORE / wide * 2:
                return round(away, 1)
        return -1


FORMAT = "mno-ground-places/4"
NOTE = ("Made by integration/ground-war/data/places.py. Airfields: OurAirports (public domain). Ports: Natural Earth (public domain). Fuel places: "
        "the position each one's own encyclopedia article gives. A runway without a surveyed heading has its number's. "
        "Columns: id, name, kind, nation (~ with code and name: a country outside the war), latitude, longitude, runway in metres, heading, paved, worth, kilometres to a road over land "
        "(-1: none), source. Rows of the kind base only say that for the bases of GCO.")


def main(airports: Path, ne: Path, campaign: Path, out: Path):
    bases = Spread()
    gco = json.loads(campaign.read_text(encoding="utf-8-sig"))
    known, red = gco["bases"], {n for s in gco["sides"] if s["id"] == "red" for n in s["nations"]}
    for b in known:
        b["lon"] = (b["lon"] + 180) % 360 - 180
        bases.add(b["lat"], b["lon"])
    sea = Spread()
    countries = Countries(ne)
    rows = list(fuel(bases, Spread(), sea)) + list(ports(ne, countries, bases, sea)) + list(airfields(airports, countries, bases, red))
    rows.sort(key=lambda r: (r["nation"], r["kind"], r["id"]))
    assert len({r["id"] for r in rows}) == len(rows)
    for ident in NEUTRAL["airfields"]:
        if not any(r["from"] == "OurAirports " + ident for r in rows):
            print("neutral place left out:", ident)
    reach = Reach(ne)
    table = [FORMAT + "\t" + NOTE] + ["\t".join([r["id"], r["name"], r["kind"], r["nation"], f"{r['lat']:g}", f"{r['lon']:g}", str(r.get("runway", "")), f"{r.get('heading', 0):g}",
                                                 "1" if r.get("paved") else "", f"{r['worth']:g}", f"{reach.of(r['lat'], r['lon']):g}", r["from"]]) for r in rows + [
        {**b, "name": plain(b["name"]), "kind": "base", "worth": 0, "from": ""} for b in known]]
    assert not any("\n" in line for line in table)
    out.write_bytes(("\n".join(table) + "\n").encode("ascii"))
    kinds = collections.Counter(r["kind"] for r in rows)
    print(f"{len(rows)} places {dict(kinds)}, {out.stat().st_size / 1e6:.2f} MB")
    print(collections.Counter(r["nation"] for r in rows).most_common())


if __name__ == "__main__":
    main(*map(Path, sys.argv[1:5]))
