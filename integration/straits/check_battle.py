#!/usr/bin/env python3
"""Measures the room ships have in each canal and strait in a battle (owner, 27
December 2026: "are we sure that they are wide enough for ships to get through").

    python check_battle.py <the game's terrain/data folder> [battles per passage] [--game]

A battle does not use the height grid as it is. The game (0.9.3) turns it into a
flat map around the battle's centre, 930 m from point to point, puts a point
between each two, smooths the low ground, and lays the terrain edits over that:
its own chunk_*.dat files, then the "channel" of canals.json and turns.json
(Straits.cs). A ship stops where its hull meets that ground. This repeats those steps from the game's
code for battles at chance places within 1.5 degrees, and finds the widest way
from sea to sea with DRAUGHT metres of water. --game measures the game alone.
Exits with 1 when a passage leaves less than LEAST metres.

Needs numpy, scipy and lz4, and the game's files; so it is no part of the checks
that run without them.
"""
import json
import math
import re
import sys
from pathlib import Path

import numpy as np
from scipy import ndimage

from build_straits import fairway
from trace_canals import METRES, terrain
from trace_straits import STEP

HERE = Path(__file__).resolve().parent
DRAUGHT, LEAST = 12, 300
EARTH = 6378000.0
TILE = 0.20000000298023224        # degrees in a terrain chunk of the game
FIRST = 0.008333333767950535
FINE = 6                          # measuring points to each of the battle's
SMOOTH = np.array([[math.exp(-(i * i + j * j) / 2) for i in range(-2, 3)] for j in range(-2, 3)])
SMOOTH /= SMOOTH.sum()


def turned(axis, angle, v):
    return v * math.cos(angle) + np.cross(np.broadcast_to(axis, v.shape), v) * math.sin(angle) + axis * (v @ axis)[..., None] * (1 - math.cos(angle))


def direction(lat, lon):
    lat, lon = np.radians(lat), np.radians(lon)
    return np.stack([np.cos(lat) * np.cos(lon), np.cos(lat) * np.sin(lon), np.sin(lat)], -1)


class Battle:
    """The game's map of a battle: SeaPower.LCC.FromControlPoint and LCCTextureBuilder."""

    def __init__(self, lat, lon, half):
        """half: nautical miles from the centre to the control point, due north."""
        edge = half / 60
        centre, north = direction(lat, lon), direction(lat + edge, lon)
        across = np.cross(centre, north)
        away = max(45, min(85, edge * math.sqrt(2) + 15))
        pole = turned(across / np.linalg.norm(across), math.radians(away), centre[None])[0]
        tilt = np.cross(pole, [0, 0, 1.0])
        self.axis, self.angle = tilt / np.linalg.norm(tilt), math.acos(max(-1, min(1, pole[2])))
        x, y, z = turned(self.axis, self.angle, centre[None])[0]
        self.lon0 = math.atan2(y, x)
        p1, p2 = (math.radians(90 - away + s * 2 * edge / 3) for s in (-1, 1))
        half_angle = lambda a: math.tan(math.pi / 4 + a / 2)
        self.n = math.log(math.cos(p1) / math.cos(p2)) / math.log(half_angle(p2) / half_angle(p1))
        self.f = math.cos(p1) * half_angle(p1) ** self.n / self.n
        self.r0 = self.f / half_angle(math.asin(z)) ** self.n
        self.extent = math.hypot(*self.flat(lat + edge, lon)) * (half + 1) / half
        self.scale = self.stretch(lat, lon)
        self.step = 2 * self.extent / math.ceil(2 * self.extent / self.scale / (METRES * 20 / 2400))

    def flat(self, lat, lon):
        v = turned(self.axis, self.angle, direction(np.asarray(lat, float), np.asarray(lon, float)))
        flat = np.hypot(v[..., 0], v[..., 1])
        r = self.f / ((1 + flat + v[..., 2]) / (1 + flat - v[..., 2])) ** self.n
        turn = np.arctan2(v[..., 1], v[..., 0]) - self.lon0
        turn = self.n * (turn - 2 * math.pi * np.round(turn / 2 / math.pi))
        return r * np.sin(turn), self.r0 - r * np.cos(turn)

    def place(self, x, y):
        down, sign = self.r0 - y, math.copysign(1, self.n)
        turn = np.arctan2(sign * x, sign * down) / self.n + self.lon0
        q = (sign * np.hypot(x, down) / self.f) ** (1 / self.n)
        v = np.stack([2 * q / (1 + q * q) * np.cos(turn), 2 * q / (1 + q * q) * np.sin(turn), (1 - q * q) / (1 + q * q)], -1)
        v = turned(self.axis, -self.angle, v)
        return np.degrees(np.arctan2(v[..., 2], np.hypot(v[..., 0], v[..., 1]))), np.degrees(np.arctan2(v[..., 1], v[..., 0]))

    def stretch(self, lat, lon):
        (x0, y0), (x1, y1) = self.flat(lat, lon), self.flat(lat + 1e-4, lon)
        return math.hypot(x1 - x0, y1 - y0) / (math.radians(1e-4) * EARTH)


def deepened(metres):
    """TerrainUtils.ScaleDEMHeight: shallow water is four times as deep in a battle, other water twice."""
    return np.where(metres >= 0, metres, np.where(metres > -50, metres * 4, metres * 2))


def ground(points):
    """TerrainLoader.loadHeightMap: a point between each two, then the low ground smoothed."""
    h = deepened(points)
    out = np.empty((2 * h.shape[0] - 1, 2 * h.shape[1] - 1))
    out[::2, ::2] = h
    out[1::2, 1::2] = (h[:-1, :-1] + h[:-1, 1:] + h[1:, 1:] + h[1:, :-1]) / 4
    more = np.pad(h, ((0, 1), (0, 1)), mode="edge")
    out[::2, 1::2] = (4 * (more[:-1, :-2] + more[:-1, 1:-1]) + 0.8 * (more[1:, :-2] + more[1:, 1:-1])) / 9.6
    out[1::2, ::2] = (4 * (more[:-2, :-1] + more[1:-1, :-1]) + 0.8 * (more[:-2, 1:] + more[1:-1, 1:])) / 9.6
    return np.where((out > -200) & (out < 100), ndimage.convolve(out, SMOOTH, mode="nearest"), out)


def game_edits(folder):
    """The game's chunk_<x>_<y>.dat, by point of the edits, in metres of a battle."""
    made = {}
    for path in sorted(folder.glob("chunk_*_*.dat")):
        x0, y0 = (48 * int(v) for v in path.stem.split("_")[1:])
        text = path.read_text(errors="replace").split("[VegetationMask]")[0]
        for x, y, height in re.findall(r"^Position\d+=[^,]+,([^,]+),([^,]+),([^,\s]+)", text, re.M):
            if 1 <= int(float(x)) <= 49 and 1 <= int(float(y)) <= 49:
                made[x0 + int(float(x)) - 1, y0 + int(float(y)) - 1] = float(height) / 0.0148809375
    return made


def laid(heights, lat, lon, edits):
    """TerrainEdits.TrySampleHeight: by the share of the four edit points around that are set."""
    x, y = (lon + 180 - FIRST) / TILE * 48, (90 - lat - FIRST) / TILE * 48
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    u, v = x - i, y - j
    grid = np.full((j.max() - j.min() + 2, i.max() - i.min() + 2), np.nan)
    for (a, b), metres in edits.items():
        if 0 <= b - j.min() < grid.shape[0] and 0 <= a - i.min() < grid.shape[1]:
            grid[b - j.min(), a - i.min()] = metres
    share, total = np.zeros(heights.shape), np.zeros(heights.shape)
    for di, dj, w in ((0, 0, (1 - u) * (1 - v)), (1, 0, u * (1 - v)), (0, 1, (1 - u) * v), (1, 1, u * v)):
        at = grid[j + dj - j.min(), i + di - i.min()]
        share += np.where(np.isnan(at), 0, w)
        total += np.where(np.isnan(at), 0, w * np.nan_to_num(at))
    return total + (1 - share) * heights


def widest(heights, step, start, end):
    """Metres of free width on the best way from start to end, both (row, column) of heights."""
    fine = ndimage.map_coordinates(heights, np.meshgrid(*(np.arange(0, n - 1, 1 / FINE) for n in heights.shape), indexing="ij"), order=1)
    room = ndimage.distance_transform_edt(np.pad(fine < -DRAUGHT, 1))[1:-1, 1:-1] * step / FINE
    ends = []
    for at in (start, end):
        y, x = (int(v * FINE) for v in at)
        near = room[max(0, y - 18):y + 19, max(0, x - 18):x + 19]
        dy, dx = np.unravel_index(near.argmax(), near.shape)
        ends.append((max(0, y - 18) + dy, max(0, x - 18) + dx))

    def joined(least):
        label, _ = ndimage.label(room >= least)
        return label[ends[0]] == label[ends[1]] != 0

    low, high = 0.0, float(min(room[e] for e in ends))
    if not high or not joined(1e-6):
        return 0
    for _ in range(12):
        low, high = ((low + high) / 2, high) if joined((low + high) / 2) else (low, (low + high) / 2)
    return round(2 * low)


def grounds(folder, way, water, edits, battles, seed=1):
    """The ground around a way in battles at chance places: each battle's map and its mesh, whose
    first point is point (i, j) of that map's corners; two mesh points to each of the map's."""
    lats, lons = np.array(way).T
    south, north, west, east = lats.min() - 0.05, lats.max() + 0.05, lons.min() - 0.08, lons.max() + 0.08
    heights, c0, r0 = terrain(folder, west - 0.15, south - 0.15, east + 0.15, north + 0.15)
    heights = heights.astype(float)
    for x, y, metres in water:
        if 0 <= y - r0 < heights.shape[0] and 0 <= x - c0 < heights.shape[1]:
            heights[y - r0, x - c0] = min(metres, heights[y - r0, x - c0])
    chance = np.random.default_rng(seed)
    middle = way[len(way) // 2]
    for _ in range(battles):
        battle = Battle(middle[0] + chance.uniform(-1.5, 1.5), middle[1] + chance.uniform(-2.5, 2.5), float(chance.choice([150, 300, 600, 2500])))
        box = np.array([(a, b) for a in (south, (south + north) / 2, north) for b in (west, (west + east) / 2, east)])
        x, y = ((v + battle.extent) / battle.step for v in battle.flat(*box.T))
        i0, j0, i1, j1 = math.floor(x.min()) - 3, math.floor(y.min()) - 3, math.ceil(x.max()) + 3, math.ceil(y.max()) + 3
        i, j = np.meshgrid(np.arange(i0, i1 + 1), np.arange(j0, j1 + 1))
        lat, lon = battle.place(i * battle.step - battle.extent, j * battle.step - battle.extent)
        mesh = ground(ndimage.map_coordinates(heights, [(90 - lat) / STEP - 0.5 - r0, (lon + 180) / STEP - 0.5 - c0], order=1, mode="nearest"))
        i, j = np.meshgrid(i0 + np.arange(mesh.shape[1]) / 2, j0 + np.arange(mesh.shape[0]) / 2)
        yield battle, laid(mesh, *battle.place(i * battle.step - battle.extent, j * battle.step - battle.extent), edits), i0, j0


def measure(folder, way, water, edits, battles):
    lats, lons = np.array(way).T
    found = []
    for battle, mesh, i0, j0 in grounds(folder, way, water, edits, battles):
        x, y = ((v + battle.extent) / battle.step for v in battle.flat(lats[[0, -1]], lons[[0, -1]]))
        found.append(widest(mesh, battle.step / battle.stretch(*way[len(way) // 2]) / 2, *((2 * (b - j0), 2 * (a - i0)) for a, b in zip(x, y))))
    return found


def passages():
    """Every strait and canal: name, its way as traced, the points set to water, its channel in a battle."""
    straits = json.loads((HERE / "straits.json").read_text(encoding="utf-8"))["straits"]
    canals = json.loads((HERE / "canals.json").read_text(encoding="utf-8"))["passages"]
    turns = HERE / "turns.json"
    more = {p["name"]: p.get("channel", []) for p in json.loads(turns.read_text(encoding="utf-8"))["passages"]} if turns.is_file() else {}
    return ([(s["name"], fairway(s), s["water"], more.get(s["name"], [])) for s in straits]
            + [(p["name"], p["way"], p["water"], p.get("channel", [])) for p in canals])


def widened(own, channel):
    """The game's own terrain edits with a channel over them, as Straits.cs adds it."""
    return {**own, **{(x, y): min(float(deepened(np.float64(m))), own.get((x, y), 0)) for x, y, m in channel}}


def main():
    words = [a for a in sys.argv[1:] if a != "--game"]
    folder, battles, alone = Path(words[0]), int(words[1]) if len(words) > 1 else 12, "--game" in sys.argv
    own = game_edits(folder)
    short = []
    for name, way, water, channel in passages():
        edits = dict(own) if alone else widened(own, channel)
        if alone:
            water = []
        found = measure(folder, way, water, edits, battles if name != "Strait of Magellan" else 2)
        print(f"{name}: {min(found)} to {max(found)} m in {len(found)} battles", flush=True)
        if min(found) < LEAST:
            short.append(name)
    if short and not alone:
        sys.exit(f"Less than {LEAST} m for ships: " + ", ".join(short))


if __name__ == "__main__":
    main()
