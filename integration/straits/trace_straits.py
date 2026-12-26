#!/usr/bin/env python3
"""Traces the Bosporus and the Dardanelles onto the game's height grid.

Sea Power's terrain is a grid of heights 1/120 degree apart (about 0.9 km by
0.7 km here). Its narrowest reaches of the two straits are land, so the map
shows them closed and nothing can sail through. This reads the real shoreline
and writes straits.json: which grid points of each strait are water and how
deep, and which points of the banks are land.

    python trace_straits.py <folder with gshhs_f.dat and gshhsmeta_f.dat>

The shoreline is GSHHG, full resolution (Wessel and Smith, LGPL), as packed in
the PyPI package basemap-data-hires 2.0.0. Needs numpy and shapely. Only the
result is committed; build_straits.py turns it into the runtime's table.

The game's grid was fitted against this shoreline over the whole Marmara region
(39.5-41.4N, 25.9-29.5E): the best match has each point at the centre of its
cell, with 99.2 % of points agreeing on land or water.

A point is water when at least half of its cell is. Where the strait is
narrower than that, the fewest further points are added that keep the channel
connected edge to edge. Depth is a made-up profile, not a survey: 15 m at the
shore to 60 m from 600 m out, inside the straits' charted range (the Bosporus
averages about 65 m and the Dardanelles about 55 m in the fairway).
"""
import heapq
import json
import math
import sys
from pathlib import Path

import numpy as np
from shapely.geometry import LineString, Point, Polygon, box
from shapely.ops import unary_union

HERE = Path(__file__).resolve().parent
STEP = 1 / 120
SHORE_M, FAIRWAY_M, SLOPE_KM = 15, 60, 0.6
# Along each fairway, sea to sea, [lat, lon].
FAIRWAYS = {
    "Dardanelles": [[40.02, 26.13], [40.03, 26.22], [40.08, 26.32], [40.13, 26.385], [40.165, 26.395],
                    [40.19, 26.385], [40.21, 26.43], [40.26, 26.52], [40.33, 26.61], [40.39, 26.68], [40.42, 26.76]],
    "Bosporus": [[40.96, 28.97], [41.01, 29.0], [41.045, 29.035], [41.08, 29.06], [41.11, 29.07],
                 [41.15, 29.06], [41.19, 29.09], [41.22, 29.13], [41.25, 29.17]],
}
REACH = {"Dardanelles": 0.07, "Bosporus": 0.04}    # degrees each side of the fairway
BANK = 2                                          # grid points of bank held as land


def shoreline(folder: Path, window):
    land = []
    with open(folder / "gshhs_f.dat", "rb") as data:
        for line in open(folder / "gshhsmeta_f.dat"):
            part = line.split()
            south, north, at, size = float(part[3]), float(part[4]), int(part[5]), int(part[6])
            if int(part[0]) != 1 or north < window.bounds[1] or south > window.bounds[3]:
                continue
            data.seek(at)
            ring = np.frombuffer(data.read(size), "<f4").reshape(-1, 2).astype(float)
            if ring[:, 0].max() < window.bounds[0] or ring[:, 0].min() > window.bounds[2]:
                continue
            land.append(Polygon(ring).buffer(0).intersection(window))
    return unary_union(land)


def column(lon):
    return math.floor((lon + 180) * 120)


def row(lat):
    return math.floor((90 - lat) * 120)


def place(x, y):
    """Longitude, latitude of a grid point: the game's points are the centres of 1/120 degree cells."""
    return (x + 0.5) * STEP - 180, 90 - (y + 0.5) * STEP


def trace(name, land_all):
    line = LineString([(lon, lat) for lat, lon in FAIRWAYS[name]])
    area = line.buffer(REACH[name])
    water = area.difference(land_all)
    # The strait itself: not the open sea on the far side of a peninsula.
    if water.geom_type != "Polygon":
        water = max(water.geoms, key=lambda part: part.intersection(line).length)
    w, s, e, n = area.bounds
    share = {}
    for y in range(row(n), row(s) + 1):
        for x in range(column(w), column(e) + 1):
            lon, lat = place(x, y)
            cell = box(lon - STEP / 2, lat - STEP / 2, lon + STEP / 2, lat + STEP / 2)
            if cell.intersects(area):
                share[x, y] = water.intersection(cell).area / cell.area
    wet = {p for p, part in share.items() if part >= 0.5}
    start, end = [(column(lon), row(lat)) for lat, lon in (FAIRWAYS[name][0], FAIRWAYS[name][-1])]
    best, back, queue = {start: 0}, {}, [(0, start)]
    while queue:
        cost, at = heapq.heappop(queue)
        if at == end:
            break
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            to = at[0] + dx, at[1] + dy
            if to in share:
                more = cost + (0.001 if to in wet else 1 + 10 * (1 - share[to]))
                if more < best.get(to, math.inf):
                    best[to], back[to] = more, at
                    heapq.heappush(queue, (more, to))
    path, at = [end], end
    while at != start:
        at = back[at]
        path.append(at)
    added = [p for p in path if p not in wet]
    wet |= set(added)
    shore = land_all.boundary
    points = []
    for x, y in sorted(wet, key=lambda p: (p[1], p[0])):
        lon, lat = place(x, y)
        off = 0 if land_all.contains(Point(lon, lat)) else shore.distance(Point(lon, lat)) * 111.2 * math.cos(math.radians(lat))
        points.append([x, y, -round(SHORE_M + (FAIRWAY_M - SHORE_M) * min(1, off / SLOPE_KM))])
    # The channel itself is never shallower than a submarine or deep hull needs.
    for p in points:
        if (p[0], p[1]) in set(path):
            p[2] = min(p[2], -40)
    bank = sorted(({(x + i, y + j) for x, y in wet for i in range(-BANK, BANK + 1) for j in range(-BANK, BANK + 1)}
                   & {p for p, part in share.items() if part < 0.25}) - wet, key=lambda p: (p[1], p[0]))
    # Land by the real shoreline, not merely outside this strait's own water.
    bank = [p for p in bank if land_all.contains(Point(*place(*p)))]
    print(f"{name}: {len(points)} water points ({len(added)} added to keep the channel open), {len(bank)} bank points")
    return {"name": name, "fairway": FAIRWAYS[name], "water": points, "bank": [list(p) for p in bank]}


def main():
    window = box(25.8, 39.8, 29.6, 41.5)
    land = shoreline(Path(sys.argv[1]), window)
    made = {"_about": "Written by trace_straits.py from GSHHG (Wessel and Smith, LGPL). Grid points [column, row, metres] "
                      "at longitude (column + 0.5)/120 - 180, latitude 90 - (row + 0.5)/120. Depths are a profile, not a survey.",
            "straits": [trace(name, land) for name in FAIRWAYS]}
    text = json.dumps(made, separators=(",", ":")).replace('{"name"', '\n{"name"').replace('"bank"', '\n"bank"').replace('"water"', '\n"water"')
    (HERE / "straits.json").write_text(text + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
