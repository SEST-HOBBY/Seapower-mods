#!/usr/bin/env python3
"""Natural Earth's roads, rivers and borders (public domain) made into one
network that a convoy can be sent along (pack/roads.bin).

Natural Earth draws roads for a map: lines stop short of one another at
borders and junctions and carry no links. This joins them (a loose end goes to
the nearest road within JOIN_KM, over land only), cuts them at every border so
each piece belongs to one country, marks mountains, and puts a bridge wherever
a road crosses one of Natural Earth's rivers, named after the river and the
nearest town.

    python roads.py roads <folder with the Natural Earth geojson files> <out.bin>

The railways come out the same way (pack/rail.bin):

    python roads.py rail <folder with the Natural Earth geojson files> <out.bin>
"""
from __future__ import annotations

import collections
import heapq
import json
import math
import sys
import zlib
from pathlib import Path

import numpy as np
import shapely
from shapely import STRtree
from shapely.geometry import LineString, Point, shape
from shapely.ops import substring

from nations import nation_of

MAGIC = b"MNOROAD1"
JOIN_KM = 7.0          # a gap this long is Natural Earth's, not the world's
SIMPLIFY = 0.004       # degrees, about 400 m: the lengths are taken before it
MIN_ISLAND_KM = 15.0   # a piece of road joined to nothing and shorter: left out
PIECE_KM = 25.0        # no stretch longer: as wide as a cell of the campaign's land war
STEP = 1e-4            # how fine a point is kept, about 11 m
# Motorway, main road, other road, track.
CLASS = {"Major Highway": 0, "Beltway": 0, "Bypass": 0, "Secondary Highway": 1, "Road": 2, "Track": 3}
ASCII = str.maketrans({"ł": "l", "Ł": "L", "ø": "o", "Ø": "O", "đ": "d", "Đ": "D", "ð": "d", "Ð": "D", "þ": "th",
                       "Þ": "Th", "ß": "ss", "æ": "ae", "Æ": "Ae", "œ": "oe", "Œ": "Oe", "ı": "i", "ʻ": "'",
                       "’": "'", "‘": "'", "ə": "a", "Ə": "A", "–": "-", "ħ": "h", "Ħ": "H", "`": "'", "ʼ": "'"})


def plain(text: str) -> str:
    """The name in letters the game's font has."""
    import unicodedata
    text = unicodedata.normalize("NFKD", (text or "").translate(ASCII))
    return " ".join("".join(c for c in text if c.isascii()).split())


def km(a, b) -> float:
    p, q = math.radians(a[1]), math.radians(b[1])
    h = (math.sin((q - p) / 2) ** 2 + math.cos(p) * math.cos(q) * math.sin(math.radians(b[0] - a[0]) / 2) ** 2)
    return 12742.0 * math.asin(min(1.0, math.sqrt(h)))


def length(coords) -> float:
    return sum(km(a, b) for a, b in zip(coords, coords[1:]))


def features(folder: Path, name: str):
    return json.loads((folder / name).read_text(encoding="utf-8"))["features"]


def road_class(p: dict) -> int:
    kind = p["type"]
    if kind in CLASS:
        return CLASS[kind]
    return 1 if (p.get("scalerank") or 9) <= 6 else 2  # outside Europe and North America the kind is mostly unknown


def lines(folder: Path):
    """(class, line) of every road on land."""
    for f in features(folder, "roads.geojson"):
        if not f["geometry"] or "Ferry" in (f["properties"]["type"] or ""):
            continue
        g = shape(f["geometry"])
        for part in getattr(g, "geoms", [g]):
            if part.geom_type == "LineString" and len(part.coords) > 1:
                yield road_class(f["properties"]), LineString([c[:2] for c in part.coords])


def rails(folder: Path):
    """(class, line) of every railway: 0 with two tracks, 1 with one."""
    for f in features(folder, "rail.geojson"):
        if not f["geometry"] or "Ferry" in (f["properties"].get("featurecla") or ""):
            continue
        g = shape(f["geometry"])
        for part in getattr(g, "geoms", [g]):
            if part.geom_type == "LineString" and len(part.coords) > 1:
                yield (0 if f["properties"].get("mult_track") in (1, 2) else 1), LineString([c[:2] for c in part.coords])


def noded(classed) -> list:
    """Cut at every crossing. A class is noded with all others, and a stretch
    two classes share keeps the better one."""
    parts = shapely.get_parts(shapely.node(shapely.multilinestrings([g for _, g in classed])))
    tree = STRtree([g for _, g in classed])
    middles = shapely.line_interpolate_point(parts, 0.5, normalized=True)
    near = tree.query(middles, predicate="dwithin", distance=1e-7)
    best = np.full(len(parts), 9)
    of = np.array([c for c, _ in classed])
    np.minimum.at(best, near[0], of[near[1]])
    return [(int(c) if c < 9 else 2, [tuple(p) for p in shapely.get_coordinates(g)])
            for c, g in zip(best, parts) if g.length > 0]


def key(p):
    return (round(p[0], 5), round(p[1], 5))


def ends(edges):
    at = collections.defaultdict(list)
    for i, (_, c) in enumerate(edges):
        at[key(c[0])].append(i)
        at[key(c[-1])].append(i)
    return at


def near_by_road(edges, at, start, goal_edge, limit) -> bool:
    """Whether a road already leads from the loose end to that line within
    limit km."""
    best, heap = {start: 0.0}, [(0.0, start)]
    goal = {key(edges[goal_edge][1][0]), key(edges[goal_edge][1][-1])}
    while heap:
        d, n = heapq.heappop(heap)
        if n in goal:
            return True
        if d > best.get(n, 1e9):
            continue
        for e in at[n]:
            c = edges[e][1]
            other = key(c[-1]) if key(c[0]) == n else key(c[0])
            nd = d + length(c)
            if nd < limit and nd < best.get(other, 1e9):
                best[other] = nd
                heapq.heappush(heap, (nd, other))
    return False


def joined(edges, land):
    """Every loose end led to the nearest other road within JOIN_KM."""
    at = ends(edges)
    geoms = [LineString(c) for _, c in edges]
    tree = STRtree(geoms)
    cuts, links = collections.defaultdict(list), []
    for n, here in at.items():
        if len(here) != 1:
            continue
        p = Point(n)
        wide = JOIN_KM / 111.2 / max(0.15, math.cos(math.radians(n[1])))
        found = []
        for e in tree.query(p.buffer(wide)):
            if e == here[0]:
                continue
            q = geoms[e].interpolate(geoms[e].project(p))
            d = km(n, (q.x, q.y))
            if d <= JOIN_KM:
                found.append((d, int(e), (q.x, q.y)))
        for d, e, q in sorted(found)[:6]:
            if d < 1e-3:
                cuts[e].append(n)
                break
            if near_by_road(edges, at, n, e, max(4 * d, 12.0)):
                break
            link = LineString([n, q])
            if d > 1.5 and not land.covers(link):  # not over a sound: that is a ferry
                continue
            cuts[e].append(q)
            links.append((max(1, min(2, edges[here[0]][0])), [n, q]))
            break
    out = []
    for i, (c, line) in enumerate(edges):
        if i not in cuts:
            out.append((c, line))
            continue
        g = geoms[i]
        rest = sorted({(g.project(Point(q)), q) for q in cuts[i]})
        last, first = 0.0, line[0]
        for d, q in rest:
            if d - last > 1e-9 and g.length - d > 1e-9:
                piece = list(substring(g, last, d).coords)
                out.append((c, [first] + piece[1:-1] + [q]))
                last, first = d, q
            else:
                out.append((c, [line[0] if d < g.length / 2 else line[-1], q]))
        out.append((c, [first] + list(substring(g, last, g.length).coords)[1:]))
    return [(c, l) for c, l in out + links if key(l[0]) != key(l[-1]) or len(l) > 3]


class Countries:
    def __init__(self, folder: Path):
        self.rows, polys, self.of = [], [], []
        for f in features(folder, "land.geojson"):
            p, g = f["properties"], shapely.make_valid(shape(f["geometry"]))
            iso = p.get("ISO_A2_EH") or "-99"
            self.rows.append((p["ADM0_A3"], plain(p["NAME_EN"] if p.get("NAME_EN") else p["NAME"]),
                              nation_of(iso, p["ADM0_A3"])))
            for part in getattr(g, "geoms", [g]):
                if part.geom_type == "Polygon":
                    polys.append(part)
                    self.of.append(len(self.rows) - 1)
        self.polys = polys
        self.tree = STRtree(polys)
        for p in polys:
            shapely.prepare(p)

    def split(self, edges):
        """(class, line, country): a line that crosses a border is cut there,
        and a stretch over water (a bridge over a sound, a coast drawn
        roughly) goes with the country it comes from."""
        geoms = np.array([LineString(c) for _, c in edges])
        inside = self.tree.query(geoms, predicate="within")
        home = {int(e): self.of[p] for e, p in zip(*inside)}
        touch = collections.defaultdict(list)
        rest = [i for i in range(len(edges)) if i not in home]
        for e, p in zip(*self.tree.query(geoms[rest], predicate="intersects")):
            touch[rest[int(e)]].append(int(p))
        for i, (c, line) in enumerate(edges):
            if i in home:
                yield c, line, home[i]
                continue
            g, marks = geoms[i], []
            for p in touch[i]:
                got = g.intersection(self.polys[p])
                for part in getattr(got, "geoms", [got]):
                    if part.geom_type == "LineString" and part.length > 1e-7:
                        a, b = sorted((g.project(Point(part.coords[0])), g.project(Point(part.coords[-1]))))
                        marks.append((a, b, self.of[p]))
            if not marks:
                yield c, line, self.nearest(line[len(line) // 2])
                continue
            marks.sort()
            runs = []
            for a, b, who in marks:
                if runs and runs[-1][1] == who:
                    continue
                runs.append([a, who])
            runs[0][0] = 0.0
            first = line[0]
            for j, (a, who) in enumerate(runs):
                b = runs[j + 1][0] if j + 1 < len(runs) else g.length
                if b - a <= 1e-9:
                    continue
                piece = list(substring(g, a, b).coords)
                last = line[-1] if j + 1 == len(runs) else piece[-1]
                yield c, [first] + piece[1:-1] + [last], who
                first = last

    def nearest(self, p) -> int:
        return self.of[int(self.tree.nearest(Point(p)))]


def merged(edges):
    """Chains of two-ended pieces of one class, country and ground made one."""
    at, used, out = collections.defaultdict(list), [False] * len(edges), []
    for i, (_, c, *_rest) in enumerate(edges):
        at[key(c[0])].append(i)
        at[key(c[-1])].append(i)

    def same(a, b):
        return a[0] == b[0] and a[2:] == b[2:]

    def walk(i, coords):
        while True:
            n = key(coords[-1])
            if len(at[n]) != 2:
                return coords
            j = at[n][0] if at[n][1] == i else at[n][1]
            if j == i or used[j] or not same(edges[i], edges[j]):
                return coords
            used[j] = True
            c = edges[j][1]
            coords = coords + (c[1:] if key(c[0]) == n else c[::-1][1:])
            i = j

    for i, e in enumerate(edges):
        if used[i]:
            continue
        used[i] = True
        forward = walk(i, list(e[1]))
        both = walk(i, forward[::-1])
        out.append((e[0], both, *e[2:]))
    return out


def pieces(edges, most=PIECE_KM):
    """No road longer than that, so an army that stands across one place of it
    closes that stretch, and not the whole road behind it."""
    for kind, c, who, steep in edges:
        whole = length(c)
        n = math.ceil(whole / most)
        if n <= 1:
            yield kind, c, who, steep
            continue
        piece, last, sofar = [c[0]], 1, 0.0
        for a, b in zip(c, c[1:]):
            step = km(a, b)
            while last < n and sofar + step >= whole * last / n:
                t = (whole * last / n - sofar) / step if step else 0.0
                at = (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
                if at != piece[-1]:
                    yield kind, [*piece, at], who, steep
                    piece = [at]
                last += 1
            sofar += step
            if b != piece[-1]:
                piece.append(b)
        if len(piece) > 1:
            yield kind, piece, who, steep


def mountains(folder: Path):
    polys = [shapely.make_valid(shape(f["geometry"])) for f in features(folder, "ne_10m_geography_regions_polys.geojson")
             if f["properties"]["FEATURECLA"] in ("Range/mtn", "Gorge", "Foothills")]
    return STRtree(polys)


def rivers(folder: Path):
    """(line, name, width 1 to 3). The world file's rank runs from the great
    rivers (0) down; the supplements hold the smaller named ones."""
    for name, least in (("ne_10m_rivers_lake_centerlines.geojson", 9), ("ne_10m_rivers_europe.geojson", 11),
                        ("ne_10m_rivers_north_america.geojson", 10), ("ne_10m_rivers_australia.geojson", 10)):
        for f in features(folder, name):
            p = f["properties"]
            label, rank = plain(p.get("name_en") or p.get("name") or ""), p.get("scalerank")
            if not f["geometry"] or not label or rank is None or rank > least or "Lake" in (p["featurecla"] or ""):
                continue
            yield shape(f["geometry"]), label, 3 if rank <= 4 else 2 if rank <= 7 else 1


def bridges(edges, folder: Path, towns):
    """(edge, metres along, lon, lat, name, width): one for each road and river
    that cross; a river that winds across the same road within 2 km counts once."""
    rows = list(rivers(folder))
    tree = STRtree([g for g, _, _ in rows])
    geoms = np.array([LineString(e[1]) for e in edges])
    out, seen = [], collections.defaultdict(list)
    for e, r in sorted(zip(*map(list, tree.query(geoms, predicate="intersects")))):
        got = geoms[e].intersection(rows[r][0])
        for part in getattr(got, "geoms", [got]):
            if part.is_empty:
                continue
            p = part if part.geom_type == "Point" else part.interpolate(0.5, normalized=True)
            at = (p.x, p.y)
            if any(km(at, q) < 2.0 for q in seen[rows[r][1], e]):
                continue
            seen[rows[r][1], e].append(at)
            along = geoms[e].project(p)
            sofar = length(list(substring(geoms[e], 0, along).coords)) if along > 0 else 0.0
            out.append((int(e), int(sofar * 1000), p.x, p.y, rows[r][1], towns.near(at), rows[r][2]))
    return out


class Towns:
    def __init__(self, folder: Path):
        rows = features(folder, "ne_10m_populated_places_simple.geojson")
        self.names = [plain(f["properties"]["name"]) for f in rows]
        self.tree = STRtree([shape(f["geometry"]) for f in rows])

    def near(self, at, within=60.0) -> str:
        i = int(self.tree.nearest(Point(at)))
        g = self.tree.geometries[i]
        return self.names[i] if km(at, (g.x, g.y)) <= within else ""


def parts(edges, nodes):
    """The piece of network every node belongs to."""
    up = list(range(nodes))

    def root(i):
        while up[i] != i:
            up[i] = up[up[i]]
            i = up[i]
        return i
    for a, b in edges:
        up[root(a)] = root(b)
    return [root(i) for i in range(nodes)]


class Out:
    """Numbers packed seven bits a byte, signed ones folded, the lot deflated.
    GroundRoads.cs reads it."""

    def __init__(self):
        self.data = bytearray()

    def n(self, value: int):
        assert value >= 0
        while True:
            self.data.append(value & 0x7F | (0x80 if value > 0x7F else 0))
            value >>= 7
            if not value:
                return

    def s(self, value: int):
        self.n(value * 2 if value >= 0 else -value * 2 - 1)

    def text(self, value: str):
        b = value.encode("ascii")
        self.n(len(b))
        self.data += b


def build(folder: Path, what: str):
    countries, towns = Countries(folder), Towns(folder)
    land = shapely.union_all([p.buffer(0.01) for p in countries.polys])
    shapely.prepare(land)
    edges = noded(list(rails(folder) if what == "rail" else lines(folder)))
    print(f"{len(edges)} pieces between crossings", flush=True)
    for turn in range(2):  # a second turn for the ends the first one made
        before = len(edges)
        edges = joined(edges, land)
        print(f"  joined: {len(edges) - before:+d} pieces", flush=True)
    high = mountains(folder)
    cut = list(countries.split(edges))
    middles = shapely.points([c[len(c) // 2] for _, c, _ in cut])
    steep = set(int(i) for i in high.query(middles, predicate="within")[0])
    edges = merged([(c, l, who, int(i in steep)) for i, (c, l, who) in enumerate(cut)])
    index, pairs = {}, []
    for _, c, _, _ in edges:
        pairs.append((index.setdefault(key(c[0]), len(index)), index.setdefault(key(c[-1]), len(index))))
    group, total = parts(pairs, len(index)), collections.Counter()
    for (a, _), e in zip(pairs, edges):
        total[group[a]] += length(e[1])
    edges = [e for (a, _), e in zip(pairs, edges) if total[group[a]] >= MIN_ISLAND_KM]
    print(f"{len(edges)} roads in {sum(1 for v in total.values() if v >= MIN_ISLAND_KM)} networks, "
          f"{sum(length(e[1]) for e in edges):,.0f} km", flush=True)
    edges = list(pieces(edges))
    print(f"{len(edges)} stretches of at most {PIECE_KM} km", flush=True)
    return countries, edges, bridges(edges, folder, towns)


def write(countries, edges, spans, out: Path):
    o = Out()
    o.n(len(countries.rows))
    for code, name, nation in countries.rows:
        o.text(code), o.text(name), o.text(nation)
    names = sorted({s[4] for s in spans} | {s[5] for s in spans})
    o.n(len(names))
    for n in names:
        o.text(n)
    at = {n: i for i, n in enumerate(names)}

    def grid(p):
        return round(p[0] / STEP), round(p[1] / STEP)
    # A node is where roads meet; written in order of place, so the steps between are small.
    nodes = sorted({grid(p) for _, c, _, _ in edges for p in (c[0], c[-1])},
                   key=lambda p: (p[1] // 20000, p[0]))
    number = {p: i for i, p in enumerate(nodes)}
    o.n(len(nodes))
    x = y = 0
    for p in nodes:
        o.s(p[0] - x), o.s(p[1] - y)
        x, y = p
    rows = sorted(range(len(edges)), key=lambda i: number[grid(edges[i][1][0])])
    order = {e: i for i, e in enumerate(rows)}
    o.n(len(rows))
    last = 0
    for i in rows:
        kind, c, who, steep = edges[i]
        a, b = number[grid(c[0])], number[grid(c[-1])]
        o.s(a - last), o.s(b - a)
        last = a
        o.n(kind | steep << 2)
        o.n(who)
        o.n(max(1, round(length(c) * 1000)))
        line = [grid(p) for p in LineString(c).simplify(SIMPLIFY).coords][1:-1]
        o.n(len(line))
        x, y = nodes[a]
        for p in line:
            o.s(p[0] - x), o.s(p[1] - y)
            x, y = p
    spans = sorted((order[s[0]], *s[1:]) for s in spans)
    o.n(len(spans))
    last = 0
    for e, m, lon, lat, river, town, wide in spans:
        o.n(e - last)
        last = e
        o.n(m)
        x, y = grid((lon, lat))
        o.s(x), o.s(y)
        o.n(at[river]), o.n(at[town]), o.n(wide)
    packed = zlib.compressobj(9, zlib.DEFLATED, -15)
    body = packed.compress(bytes(o.data)) + packed.flush()
    out.write_bytes(MAGIC + len(o.data).to_bytes(4, "little") + body)
    print(f"{len(nodes)} junctions, {len(rows)} roads, {len(spans)} bridges: {out.stat().st_size / 1e6:.2f} MB")


if __name__ == "__main__":
    source, target = map(Path, sys.argv[2:4])
    write(*build(source, sys.argv[1]), target)
