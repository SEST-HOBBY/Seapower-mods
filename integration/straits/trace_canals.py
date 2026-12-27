#!/usr/bin/env python3
"""Traces the ship canals and the other closed passages onto the game's height grid.

The Suez, Panama, Kiel and Corinth canals, four straits and two harbour
approaches that ships could not use in Global Command Operations (owner, 27
December 2026). Some are also land in the game's own terrain heights, 1/120
degree apart; others (Suez, the Sound, Magellan, Kola Bay) are open there and
closed only on Dynamic Campaign Mod's coarse map.

    python trace_canals.py <folder with gshhs_f.dat and gshhsmeta_f.dat> <the game's terrain/data folder>

For each passage it finds the way a ship takes from sea to sea over the game's
own water, and where there is none, over the real one. It writes canals.json:

- "way": that way as [lat, lon]. The runtime keeps campaign routes on it, and
  shipping_canals.py gives Dynamic Campaign Mod the same way as a passage.
- "passage": the same way with fewer points, for campaign.json.
- "limit", for a canal with locks or a set width: the longest and widest ship
  in metres (0 = no limit). "holder", for one inside a single nation that no
  treaty opens in war: that nation. "gate", for both: a place on its narrow part.
  The runtime sends a bigger ship, and an enemy of the holder, the long way round.
- "water": the fewest grid points that must become water, [column, row, metres].
  In Panama also Gatun Lake, which the game's map lacks altogether.
- "channel": the same way as a battle needs it, in points of the game's own
  terrain edits, [column, row, metres] at longitude (column + 2)/240 - 180,
  latitude 90 - (row + 2)/240. A battle lays its own ground over the height grid,
  turned, 930 m from point to point and smoothed, which closes a canal one point
  wide; edits are laid on last. check_battle.py measures what is left for a ship.

The shoreline is GSHHG, full resolution (Wessel and Smith, LGPL), as in
trace_straits.py. It has no Kiel Canal: its line below is MNO's own, through
the published positions of its locks and bridges. The game's terrain is read
and not kept: nothing of it is written here. Depths are not a survey: a canal
is 15 m, as the game's own cut at Suez is, and a natural passage 20 m.

Needs numpy, scipy, shapely and lz4.
"""
import functools
import heapq
import json
import math
import sys
from pathlib import Path

import lz4.block
import numpy as np
import shapely
from scipy import ndimage
from shapely.geometry import LineString, Point, Polygon, box
from shapely.ops import unary_union

from trace_straits import STEP, column, place, row

HERE = Path(__file__).resolve().parent
TILE = 2400
METRES = 111317.1      # a degree of latitude, as the game has it
CANAL_M, STRAIT_M = 15, 20
CHANNEL_M = 500       # to each side of the way: the least that leaves 650 m of deep water in every battle tried
PASSAGE = 0.006        # degrees the campaign's points may lie off the way: its map has a height each 0.05

# "line": roughly the way of ships from sea to sea, [lat, lon]; "reach": how far
# from it the way may lie, in degrees; "dug": a canal, on its line where the map
# has land; "lake": also the real water within this many degrees of the line;
# "narrow": closed or too narrow in a battle without a "channel" (the Sound,
# Magellan and Kola Bay leave 1.2 km or more there).
# "limit": length and beam in metres. Panama's locks of 2016: 370.33 x 51.25 m
# (Panama Canal Authority, vessel requirements). Kiel: 235.5 x 32.5 m. Corinth:
# 17.6 m wide, no length given. The Suez Canal takes every warship there is.
# "holder": Suez (Constantinople, 1888), Panama (the neutrality treaty of 1977)
# and Magellan (1881) are open to every nation's ships in war too, and the Sound
# and the Little Belt have been international waterways since 1857. The Kiel and
# Corinth canals and the Kanmon Strait, a way into Japan's Inland Sea, are not.
PASSAGES = [
    {"name": "Suez Canal", "narrow": True, "reach": 0.09, "line": [
        [31.36, 32.37], [31.25, 32.34], [30.85, 32.33], [30.58, 32.33], [30.43, 32.35], [30.33, 32.38], [30.24, 32.48],
        [30.2, 32.56], [30.0, 32.57], [29.9, 32.55], [29.8, 32.52]]},
    {"name": "Panama Canal", "narrow": True, "limit": [370.33, 51.25], "gate": [9.15, -79.85], "reach": 0.05, "dug": True, "lake": 0.13, "line": [
        [9.42, -79.93], [9.36, -79.915], [9.31, -79.918], [9.272, -79.922], [9.24, -79.918], [9.205, -79.918], [9.19, -79.89],
        [9.182, -79.85], [9.165, -79.812], [9.14, -79.8], [9.122, -79.77], [9.118, -79.73], [9.113, -79.7], [9.095, -79.68],
        [9.065, -79.665], [9.04, -79.64], [9.017, -79.613], [8.997, -79.59], [8.965, -79.573], [8.93, -79.555], [8.86, -79.51]]},
    # Locks at Brunsbuettel and Holtenau; bridges at Hochdonn (54.0161, 9.2975),
    # Rendsburg (54.2936, 9.6829) and Levensau (54.3678, 10.0758).
    {"name": "Kiel Canal", "narrow": True, "limit": [235.5, 32.5], "holder": "Germany", "gate": [54.25, 9.65], "reach": 0.03, "dug": True, "line": [
        [53.885, 9.1], [53.888, 9.139], [53.915, 9.165], [53.95, 9.205], [53.985, 9.262], [54.017, 9.296], [54.06, 9.32], [54.103, 9.325],
        [54.13, 9.35], [54.16, 9.405], [54.18, 9.45], [54.195, 9.52], [54.215, 9.575], [54.25, 9.62], [54.284, 9.665],
        [54.294, 9.682], [54.307, 9.715], [54.325, 9.75], [54.35, 9.79], [54.363, 9.822], [54.361, 9.87], [54.355, 9.93],
        [54.352, 9.99], [54.358, 10.03], [54.369, 10.069], [54.369, 10.119], [54.367, 10.145], [54.395, 10.19], [54.46, 10.24]]},
    {"name": "Corinth Canal", "narrow": True, "limit": [0, 17.6], "holder": "Greece", "gate": [37.95, 22.95], "reach": 0.03, "dug": True, "line": [
        [37.98, 22.9], [37.952, 22.957], [37.935, 22.984], [37.914, 23.01], [37.88, 23.05]]},
    {"name": "Oresund", "reach": 0.09, "line": [
        [56.2, 12.5], [56.08, 12.62], [55.97, 12.68], [55.9, 12.68], [55.82, 12.7], [55.74, 12.7], [55.66, 12.71], [55.58, 12.72],
        [55.45, 12.78]]},
    {"name": "Little Belt", "narrow": True, "reach": 0.09, "line": [
        [55.66, 10.08], [55.59, 9.93], [55.555, 9.79], [55.515, 9.735], [55.505, 9.7], [55.49, 9.65], [55.42, 9.68], [55.3, 9.72],
        [55.2, 9.75], [55.1, 9.9], [54.98, 10.1]]},
    {"name": "Kanmon Strait", "narrow": True, "holder": "Japan", "gate": [33.95, 130.95], "reach": 0.03, "line": [
        [34.03, 130.78], [33.965, 130.88], [33.935, 130.9], [33.925, 130.925], [33.945, 130.945], [33.963, 130.962], [33.972, 131.0],
        [33.95, 131.05], [33.9, 131.12]]},
    {"name": "Strait of Magellan", "reach": 0.3, "line": [
        [-52.42, -68.4], [-52.55, -69.4], [-52.65, -70.0], [-52.8, -70.6], [-53.2, -70.8], [-53.8, -70.95], [-53.95, -71.4], [-53.7, -72.1],
        [-53.4, -72.9], [-53.1, -73.5], [-52.85, -74.2], [-52.65, -74.9]]},
    {"name": "Kola Bay", "reach": 0.05, "line": [
        [69.36, 33.62], [69.28, 33.52], [69.2, 33.53], [69.13, 33.45], [69.09, 33.35], [69.075, 33.2], [69.05, 33.06], [69.0, 33.04]]},
    {"name": "Goulet de Brest", "narrow": True, "reach": 0.05, "line": [
        [48.29, -4.87], [48.33, -4.68], [48.338, -4.6], [48.35, -4.53], [48.36, -4.46]]},
]


def terrain(folder, west, south, east, north):
    """The game's heights over a window: rows from the north, with its first column and row."""
    c0, c1, r0, r1 = column(west), column(east), row(north), row(south)
    out = np.empty((r1 - r0 + 1, c1 - c0 + 1), np.int16)
    for ty in range(r0 // TILE, r1 // TILE + 1):
        for tx in range(c0 // TILE, c1 // TILE + 1):
            packed = (folder / f"y{ty + 1}x{tx + 1:02d}.lz4").read_bytes()
            tile = np.frombuffer(lz4.block.decompress(packed[:-4], uncompressed_size=2 * TILE * TILE), "<i2").reshape(TILE, TILE)
            a0, a1, b0, b1 = max(r0, ty * TILE), min(r1, ty * TILE + TILE - 1), max(c0, tx * TILE), min(c1, tx * TILE + TILE - 1)
            out[a0 - r0:a1 - r0 + 1, b0 - c0:b1 - c0 + 1] = tile[a0 - ty * TILE:a1 - ty * TILE + 1, b0 - tx * TILE:b1 - tx * TILE + 1]
    return out, c0, r0


def shoreline(folder, window):
    """Land, with the lakes that GSHHG draws as lakes taken out."""
    level = {1: [], 2: []}
    with open(folder / "gshhs_f.dat", "rb") as data:
        for line in open(folder / "gshhsmeta_f.dat"):
            part = line.split()
            if int(part[0]) > 2 or float(part[4]) < window.bounds[1] or float(part[3]) > window.bounds[3]:
                continue
            data.seek(int(part[5]))
            ring = np.frombuffer(data.read(int(part[6])), "<f4").reshape(-1, 2).astype(float)
            if len(ring) < 4 or ring[:, 0].max() < window.bounds[0] or ring[:, 0].min() > window.bounds[2]:
                continue
            level[int(part[0])].append(Polygon(ring).buffer(0).intersection(window))
    return unary_union(level[1]).difference(unary_union(level[2]))


def channel(way, heights, c0, r0):
    """Points of the game's terrain edits within CHANNEL_M of the way, where land or shallows are near."""
    made = {}
    for (lat1, lon1), (lat2, lon2) in zip(way, way[1:]):
        east, north = METRES * math.cos(math.radians((lat1 + lat2) / 2)), METRES
        dx, dy = (lon2 - lon1) * east, (lat2 - lat1) * north
        x0, x1 = ((lon + 180) * 240 - 2 for lon in (min(lon1, lon2) - CHANNEL_M / east, max(lon1, lon2) + CHANNEL_M / east))
        y0, y1 = ((90 - lat) * 240 - 2 for lat in (max(lat1, lat2) + CHANNEL_M / north, min(lat1, lat2) - CHANNEL_M / north))
        for y in range(math.ceil(y0), math.floor(y1) + 1):
            for x in range(math.ceil(x0), math.floor(x1) + 1):
                px, py = ((x + 2) / 240 - 180 - lon1) * east, (90 - (y + 2) / 240 - lat1) * north
                along = min(1, max(0, (px * dx + py * dy) / (dx * dx + dy * dy)))
                if math.hypot(px - along * dx, py - along * dy) > CHANNEL_M:
                    continue
                # The same place between the points of the height grid.
                right, down = (x + 1) / 2 - c0, (y + 1) / 2 - r0
                i, j = math.floor(right), math.floor(down)
                if heights[j - 2:j + 4, i - 2:i + 4].max() <= -CANAL_M:
                    continue
                u, v = right - i, down - j
                a, b, c, d = (float(heights[j + n, i + m]) for n, m in ((0, 0), (0, 1), (1, 0), (1, 1)))
                there = (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v
                made[x, y] = min(-CANAL_M, math.floor(there))
    return [[x, y, made[x, y]] for x, y in sorted(made, key=lambda p: (p[1], p[0]))]


def trace(passage, shore_folder, terrain_folder):
    line = LineString([(lon, lat) for lat, lon in passage["line"]])
    wide = max(passage["reach"], passage.get("lake", 0))
    area, near = line.buffer(wide), line.buffer(passage["reach"])
    w, s, e, n = area.bounds
    heights, c0, r0 = terrain(terrain_folder, w, s, e, n)
    real = area.difference(shoreline(shore_folder, box(w - 0.1, s - 0.1, e + 0.1, n + 0.1)))
    xs, ys = np.meshgrid(np.arange(heights.shape[1]) + c0, np.arange(heights.shape[0]) + r0)
    lon, lat = (xs + 0.5) * STEP - 180, 90 - (ys + 0.5) * STEP
    # The game's height of each point in reach, and which of them the way may use.
    game = {(x, y): int(heights[y - r0, x - c0]) for x, y in zip(*(v[shapely.contains_xy(area, lon, lat)].tolist() for v in (xs, ys)))}
    usable = set(zip(*(v[shapely.contains_xy(near, lon, lat)].tolist() for v in (xs, ys))))

    @functools.lru_cache(None)
    def share(p):
        """How much of a point's cell is really water."""
        lon, lat = place(*p)
        cell = box(lon - STEP / 2, lat - STEP / 2, lon + STEP / 2, lat + STEP / 2)
        return real.intersection(cell).area / cell.area

    deep = CANAL_M if passage.get("dug") else STRAIT_M
    added = {}
    if passage.get("lake"):
        # The lake and what opens into it, not a pond beside it.
        lake = np.zeros(heights.shape, bool)
        for x, y in game:
            lake[y - r0, x - c0] = share((x, y)) >= 0.5
        label, _ = ndimage.label(lake)
        x, y = column(passage["line"][5][1]), row(passage["line"][5][0])
        added = {(x2, y2): -deep for x2, y2 in game if label[y2 - r0, x2 - c0] == label[y - r0, x - c0] != 0 and game[x2, y2] > -deep}
    wet = {p for p, metres in game.items() if metres < 0} | set(added)
    # Room to the nearest shore, in points: the way keeps to the middle.
    mask = np.zeros(heights.shape, bool)
    for x, y in wet:
        mask[y - r0, x - c0] = True
    room = ndimage.distance_transform_cdt(np.pad(heights < 0, 1, constant_values=True) | np.pad(mask, 1), "chessboard")[1:-1, 1:-1]

    def price(p):
        lon, lat = place(*p)
        if p in wet:
            return 1 + 6 / min(8, max(1, room[p[1] - r0, p[0] - c0])) ** 2
        off = line.distance(Point(lon, lat)) / STEP
        return 40 + 60 * (off if passage.get("dug") else 1 - share(p))

    ends = [min(wet & usable, key=lambda p: (place(*p)[0] - lon) ** 2 + (place(*p)[1] - lat) ** 2) for lat, lon in (passage["line"][0], passage["line"][-1])]
    best, back, queue = {ends[0]: 0.0}, {}, [(0.0, ends[0])]
    while queue:
        cost, at = heapq.heappop(queue)
        if at == ends[1]:
            break
        if cost > best[at]:
            continue
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            to = at[0] + dx, at[1] + dy
            if to in usable and cost + price(to) < best.get(to, math.inf):
                best[to], back[to] = cost + price(to), at
                heapq.heappush(queue, (best[to], to))
    way = [ends[1]]
    while way[-1] != ends[0]:
        way.append(back[way[-1]])
    way.reverse()
    dug = [p for p in way if p not in wet]
    # Water already there keeps its depth unless the way itself is too shallow for a ship.
    added.update({p: -deep for p in way if game[p] > -CANAL_M})
    wet |= set(way)
    for x, y in way:
        room[y - r0, x - c0] = max(1, room[y - r0, x - c0])

    def space(p):
        return room[p[1] - r0, p[0] - c0] if p in wet else 0

    def clear(a, b):
        """Straight on, over water and no nearer to the shore than it must be."""
        least, steps = min(3, space(a), space(b)), 20 * max(abs(a[0] - b[0]), abs(a[1] - b[1]), 1)
        return all(space((int(a[0] + 0.5 + (b[0] - a[0]) * i / steps), int(a[1] + 0.5 + (b[1] - a[1]) * i / steps))) >= max(1, least)
                   for i in range(steps + 1))

    kept, at = [way[0]], 0
    while at < len(way) - 1:
        at = next(i for i in range(min(len(way) - 1, at + 200), at, -1) if i == at + 1 or clear(way[at], way[i]))
        kept.append(way[at])
    points = [[round(lat, 4), round(lon, 4)] for lon, lat in (place(*p) for p in kept)]
    short = [[round(lat, 3), round(lon, 3)] for lon, lat in LineString([(lon, lat) for lat, lon in points]).simplify(PASSAGE).coords]
    opened = heights.copy()
    for (x, y), metres in added.items():
        opened[y - r0, x - c0] = metres
    battle = {"channel": channel(points, opened, c0, r0)} if passage.get("narrow") else {}
    print(f"{passage['name']}: {len(way)} points from sea to sea, {len(dug)} of them land in the game's terrain; "
          f"{len(added)} points to set, {len(points)} turning points, {len(battle.get('channel', []))} battle points")
    return {"name": passage["name"], **{k: passage[k] for k in ("limit", "holder", "gate") if k in passage}, "way": points, "passage": short, "water": [[x, y, added[x, y]] for x, y in sorted(added, key=lambda p: (p[1], p[0]))], **battle}


def main():
    made = {"_about": "Written by trace_canals.py. Shoreline: GSHHG (Wessel and Smith, LGPL); the Kiel Canal is MNO's own line. "
                      "Water: grid points [column, row, metres] at longitude (column + 0.5)/120 - 180, latitude 90 - (row + 0.5)/120. "
                      "Channel: points of the game's terrain edits at longitude (column + 2)/240 - 180, latitude 90 - (row + 2)/240.",
            "passages": [trace(p, Path(sys.argv[1]), Path(sys.argv[2])) for p in PASSAGES]}
    text = json.dumps(made, separators=(",", ":")).replace('{"name"', '\n{"name"').replace('"water"', '\n"water"').replace('"passage"', '\n"passage"').replace('"channel"', '\n"channel"')
    (HERE / "canals.json").write_text(text + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
