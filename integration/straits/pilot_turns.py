#!/usr/bin/env python3
"""Finds where ships turn on their way through each canal and strait in a battle (owner,
27 December 2026: "MNO sets the turns through Suez, Panama and the others for you in
battles").

    python pilot_turns.py <the game's terrain/data folder>            writes turns.json
    python pilot_turns.py <the game's terrain/data folder> --sail [name]   sails ships along them

A ship in a battle goes straight from waypoint to waypoint and stops where it meets the
ground, so the turns must keep it in deep water. The way of canals.json follows the
points of the height grid and has corners of up to 100 degrees; here the way keeps to the
middle of what a battle really leaves (check_battle.py), measured in BATTLES battles at
chance places, with as few and as gentle turns as that allows.

turns.json, for each passage: "turns", [lat, lon] from sea to sea. For the Bosporus also a
"channel", as in canals.json: 350 m to each side of the way, its real width at Kandilli
(698 m); without it a carrier runs aground there in one battle of six.

--sail steers three hulls by the game's own steering (Vessel.applyRudderThrust and
MovingInFormation, 0.9.3) along the turns in other battles, both ways, slow and at full
speed. A turn counts as reached TURN_M metres from it (CanalWaypoints.cs), or further off
at high time compression, as the game has it. Exits with 1 when a hull meets the ground.

Needs numpy, scipy and lz4, and the game's files, of which nothing is written here.
"""
import json
import math
import sys
from pathlib import Path

import numpy as np
from scipy import ndimage
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra

from check_battle import DRAUGHT, HERE, METRES, game_edits, grounds, passages, widened
from trace_canals import channel, terrain

BATTLES = 8
NARROW, WIDE = 450, 1500      # metres to the nearest shallows: the way pays for less than either
KEPT = 1000                   # a straight leg may come nearer to the shallows than the way does, but not under this
REACH = 2500                  # metres the way may leave the traced one
BROADER = {"Bosporus": 350}
TURN_M = 400
# Length, beam, full speed, and from the unit files RudderTurnRate, RudderForce and MaxAccelerationFactor.
HULLS = {"carrier": (333, 41, 32, 1.5, 0.4, 0.29), "destroyer": (155, 20, 31, 2.5, 0.7, 0.5), "tanker": (230, 33, 20, 2.5, 0.35, 0.2)}


class Chart:
    """The deep water of a passage in battles, on a grid of its own: rows from the north, columns from the west."""

    def __init__(self, folder, name, way, water, edits, battles=BATTLES, seed=1):
        lats, lons = np.array(way).T
        self.cell = 200 if name == "Strait of Magellan" else 50
        self.north, south = lats.max() + 0.05, lats.min() - 0.05
        self.east = METRES * math.cos(math.radians((self.north + south) / 2))
        self.west, east = lons.min() - 0.05 * METRES / self.east, lons.max() + 0.05 * METRES / self.east
        rows, columns = int((self.north - south) * METRES / self.cell), int((east - self.west) * self.east / self.cell)
        lat, lon = np.meshgrid(self.north - np.arange(rows) * self.cell / METRES, self.west + np.arange(columns) * self.cell / self.east, indexing="ij")
        self.deep = []
        for battle, mesh, i0, j0 in grounds(folder, way, water, edits, 2 if self.cell > 50 else battles, seed):
            x, y = ((v + battle.extent) / battle.step for v in battle.flat(lat, lon))
            self.deep.append(ndimage.map_coordinates(mesh, [2 * (y - j0), 2 * (x - i0)], order=1, output=np.float32) < -DRAUGHT)

    def at(self, points):
        lat, lon = np.array(points).T
        return np.stack([(self.north - lat) * METRES / self.cell, (lon - self.west) * self.east / self.cell], 1)

    def places(self, cells):
        return [[round(float(self.north - y * self.cell / METRES), 4), round(float(self.west + x * self.cell / self.east), 4)] for y, x in cells]


def along(a, b, step):
    t = np.linspace(0, 1, max(2, math.ceil(np.hypot(*(b - a)) / step) + 1))[:, None]
    return a + (b - a) * t


def turns(chart, way):
    room = np.min([ndimage.distance_transform_edt(d) for d in chart.deep], 0).astype(np.float32) * chart.cell
    line = np.ones(room.shape, bool)
    ends = chart.at(way)
    for a, b in zip(ends, ends[1:]):
        line[tuple(np.rint(along(a, b, 1)).astype(int).T)] = False
    ys, xs = np.nonzero((ndimage.distance_transform_edt(line) * chart.cell < REACH) & (room > 0))
    index = np.full(room.shape, -1)
    index[ys, xs] = np.arange(len(ys))
    price = 1 + 30 * (np.clip(NARROW - room[ys, xs], 0, None) / NARROW) ** 2 + 2 * (np.clip(WIDE - room[ys, xs], 0, None) / WIDE) ** 2
    first, second, cost = [], [], []
    for dy, dx in ((0, 1), (1, 0), (1, 1), (1, -1), (1, 2), (2, 1), (1, -2), (2, -1)):
        y, x = ys + dy, xs + dx
        a = np.nonzero((y < room.shape[0]) & (x >= 0) & (x < room.shape[1]))[0]
        b = index[y[a], x[a]]
        a, b = a[b >= 0], b[b >= 0]
        first.append(a), second.append(b), cost.append(math.hypot(dy, dx) * (price[a] + price[b]) / 2)
    graph = csr_matrix((np.concatenate(cost), (np.concatenate(first), np.concatenate(second))), shape=(len(ys),) * 2)
    start, end = (int(((ys - p[0]) ** 2 + (xs - p[1]) ** 2).argmin()) for p in (ends[0], ends[-1]))
    best, back = dijkstra(graph, directed=False, indices=start, return_predecessors=True)
    if not np.isfinite(best[end]):
        sys.exit("no way from sea to sea")
    path = [end]
    while path[-1] != start:
        path.append(back[path[-1]])
    path = np.stack([ys[path[::-1]], xs[path[::-1]]], 1).astype(float)
    # Straight legs, as far as each goes without coming much nearer to the shallows than the path beside it.
    gone = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(path, axis=0).T))])
    beside = ndimage.minimum_filter1d(room[tuple(path.astype(int).T)], 2 * math.ceil(300 / chart.cell) + 1)
    kept, here = [0], 0
    while here < len(path) - 1:
        there = here + 1
        misses, i = 0, here + 1
        while i < len(path) and misses < 60:
            leg = along(path[here], path[i], 1)
            least = np.interp(np.linspace(gone[here], gone[i], len(leg)), gone, beside)
            if (room[tuple(np.rint(leg).astype(int).T)] >= np.minimum(KEPT, 0.85 * least) - 1).all():
                there, misses = i, 0
            else:
                misses += 1
            i += 1
        kept.append(there)
        here = there
    return chart.places(path[kept])


def sail(chart, deep, way, hull, knots, reached):
    """The places where the hull meets the ground, and whether it got through."""
    length, beam, full, rudder_rate, force, faster = hull
    marks = chart.at(way)[:, ::-1] * chart.cell * [1, -1]
    (x, y), step = marks[0], 0.5
    course = math.atan2(*(marks[1] - marks[0]))
    speed, rudder, turning, target, ticks, hits = min(knots, full), 0.0, 0.0, 1, 0, []
    while target < len(marks):
        dx, dy = marks[target][0] - x, marks[target][1] - y
        if math.hypot(dx, dy) < reached:
            target += 1
            continue
        off = math.degrees((math.atan2(dx, dy) - course + math.pi) % (2 * math.pi) - math.pi)
        wanted = max(-25, min(25, off / 2))
        if 0.25 < abs(wanted) < 1:
            wanted = math.copysign(1, wanted)
        rudder += max(-rudder_rate * step, min(rudder_rate * step, wanted - rudder))
        ordered = min(knots, full - min(1, abs(rudder) / 25) * full / 2) if abs(rudder) > 1 else knots
        speed = min(ordered, speed + faster * step) if speed < ordered else max(ordered, speed * 0.995 ** (step / 0.02))
        if abs(rudder) > 0.1:
            share = math.sin(math.radians(abs(rudder))) ** 2
            effect = min(1, 2 * speed / full) * 7 * min(1, knots / full) * math.sqrt((1 - share) * share) + 2 * speed / full
            turning += max(-step, min(step, math.copysign(force * effect, rudder) - turning))
        else:
            turning *= 0.97 ** (step / 0.02)
        ahead = course + math.radians(turning * step)
        x += length / 3 * (math.sin(course) - math.sin(ahead)) + speed * 0.514444 * step * math.sin(ahead)
        y += length / 3 * (math.cos(course) - math.cos(ahead)) + speed * 0.514444 * step * math.cos(ahead)
        course = ahead
        ticks += 1
        if ticks % 8:
            continue
        for a in (-0.5, -0.25, 0, 0.25, 0.5):
            for b in (-0.5, 0.5):
                px = x + a * length * math.sin(course) + b * beam * math.cos(course)
                py = y + a * length * math.cos(course) - b * beam * math.sin(course)
                row, column = round(-py / chart.cell), round(px / chart.cell)
                if not (0 <= row < deep.shape[0] and 0 <= column < deep.shape[1] and deep[row, column]):
                    return chart.places([(-y / chart.cell, x / chart.cell)])[0], False
        if ticks * step > 3 * 3600 * 100 / knots * (4 if chart.cell > 50 else 1):
            return None, False
    return None, True


def main():
    words = [a for a in sys.argv[1:] if a != "--sail"]
    folder = Path(words[0])
    own = game_edits(folder)
    if "--sail" in sys.argv:
        found = {p["name"]: p["turns"] for p in json.loads((HERE / "turns.json").read_text(encoding="utf-8"))["passages"]}
        aground = 0
        for name, _, water, wider in passages():
            if len(words) > 1 and words[1] not in name:
                continue
            way = found[name]
            chart = Chart(folder, name, way, water, widened(own, wider), 6, seed=7)
            runs = 0
            for kind, hull in HULLS.items():
                for knots in (12, hull[2]):
                    for reached in (TURN_M, 538, 672):
                        for back in (False, True):
                            for deep in chart.deep:
                                runs += 1
                                where, through = sail(chart, deep, way[::-1] if back else way, hull, knots, reached)
                                if not through:
                                    aground += 1
                                    print(f"  {name}: {kind} at {knots} knots, turns reached at {reached} m, {'back' if back else 'forth'}: {where or 'never through'}")
            print(f"{name}: {runs} runs", flush=True)
        sys.exit(f"{aground} runs aground" if aground else 0)
    made = []
    for name, way, water, wider in passages():
        entry = {"name": name}
        if name in BROADER:
            wider = []
        entry["turns"] = turns(Chart(folder, name, way, water, widened(own, wider)), way)
        if name in BROADER:
            lats, lons = np.array(way).T
            heights, c0, r0 = terrain(folder, lons.min() - 0.1, lats.min() - 0.1, lons.max() + 0.1, lats.max() + 0.1)
            for x, y, metres in water:
                heights[y - r0, x - c0] = min(metres, heights[y - r0, x - c0])
            wider = channel(entry["turns"], heights, c0, r0, BROADER[name])
            entry["turns"] = turns(Chart(folder, name, way, water, widened(own, wider)), way)
            entry["channel"] = wider
        print(f"{name}: {len(entry['turns'])} turning points" + (f", {len(wider)} points to widen it" if name in BROADER else ""), flush=True)
        made.append(entry)
    lines = ["    " + json.dumps(p) for p in made]
    (HERE / "turns.json").write_text('{\n  "_about": "Made by pilot_turns.py; do not edit.",\n  "passages": [\n' + ",\n".join(lines) + "\n  ]\n}\n", encoding="utf-8")


if __name__ == "__main__":
    main()
