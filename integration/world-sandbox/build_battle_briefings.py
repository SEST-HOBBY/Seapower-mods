#!/usr/bin/env python3
"""Briefing art for the battles Global Command Operations generates.

Dynamic Campaign Mod writes each battle's mission at the moment it is fought:
a text-only order on the left of the game's briefing screen and nothing on the
right. The hand-built missions open with a credited photograph above the order
and a drawn chart beside it. This script ships what the SEST runtime
(integration/beta-feature-parity/runtime/WorldBattleBriefing.cs) needs to give
a generated battle the same screen:

  gco_briefing/manifest.json            what is where, and every credit line
  gco_briefing/banners.bin              one 900x320 JPEG per credited photo
  gco_briefing/charts.bin               the base charts and the world locator
  gco_briefing/GCO-BRIEFING-CREDITS.txt creator, licence and source per photo

Photographs. A unit type gets a banner only through build_pack's own lookup
(the gallery catalogue, then the profile table, then the exact-class entries:
build_pack.recognition's order), its own rule for what a briefing may show
(briefing_photo_ok: a printable creator and a licence), its own crop
(banner_png) and its own credit line (photo_credit). Nothing here is drawn or
generated: a type without such a photograph has no banner, and the runtime
then shows the order with no picture.

Charts. The whole campaign box (79S-89N, 100W-258E) is covered by overlapping
base charts in briefing_maps' colours: sea, land and coast from Natural Earth
1:10m (public domain), a 2-degree graticule and towns. Between 52S and 52N a
chart is drawn like the mission charts (longitude and latitude straight); nearer
a pole that would stretch east-west out of all proportion, so those charts are
pole-centred with north up at the chart's own middle meridian. Each is 14
degrees of latitude tall at 2192x1328. The battle's title, date, unit markers,
reported enemy, scale bar, legend and the locator's box are not in the picture:
the runtime draws them over it for the battle in hand, and may show the chart
enlarged up to three times, which is why graticule labels repeat along each
line rather than sit at the picture's edge.

Two container files instead of 737 loose pictures keep the pack's file count
where it was; the manifest holds each picture's offset, length and SHA-256.

Output is deterministic. Rendering takes minutes, so it is skipped when the
committed output already matches what it is made from (the "inputs" hashes in
the manifest: the drawing code, the photos, the coastline data, the fonts and
Pillow's version); --force renders regardless. Without Pillow or the coastline data the
committed output is kept, as briefing_maps does with its own charts.

    python3 integration/world-sandbox/build_battle_briefings.py [--force]
"""
import argparse
import hashlib
import inspect
import io
import json
import math
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
PACK = HERE / "SEST_World_Campaign"
OUT = PACK / "gco_briefing"
CAMPAIGN = PACK / "dynamic_campaigns" / "sest-world-regions-2028" / "campaign.json"
sys.path.insert(0, str(ROOT / "integration" / "campaign"))
sys.path.insert(0, str(ROOT / "integration" / "mission-seeds"))

FORMAT = 1
JPEG_QUALITY = 82
BANNER_CATEGORIES = {"Ships": "ship", "Submarines": "submarine", "Aircraft & helicopters": "aircraft"}

# --- chart tiling -------------------------------------------------------------
W, H = 1095, 662            # briefing_maps' canvas
PW, PH = 2192, 1328         # and its pixels
TILE_DEG = 14.0             # a chart's height in degrees of latitude (840 nm)
MARGIN = 3.0                # a battle is at least this far (degrees of arc) inside its chart
EQ_MAX = 52.0               # beyond this latitude the charts are pole-centred
RING_STEP = 6.0             # polar rings: colatitude 7, 13, 19, ...
COLOURS = 64                # palette the charts are reduced to
PALETTE = True              # store them as indexed PNG (see _png)
LOCATOR = {"w": -100.0, "e": 260.0, "s": -90.0, "n": 90.0, "pixel": [720, 360]}


def campaign_bounds(campaign):
    b = campaign["bounds"]
    return b["latMin"], b["latMax"], b["lonMin"], b["lonMax"]


def eqc_tiles():
    out, step, lat = [], TILE_DEG - 2 * MARGIN, -48.0
    while lat <= 48.0:
        k = math.cos(math.radians(lat))
        wide = TILE_DEG * (W / H) / k
        n = math.ceil(360.0 / (wide - 2 * MARGIN / k))
        for i in range(n):
            clon = -100.0 + (i + 0.5) * 360.0 / n
            out.append({"id": f"e{int(lat):+03d}_{i:02d}", "proj": "eqc",
                        "w": round(clon - wide / 2, 4), "e": round(clon + wide / 2, 4),
                        "s": lat - TILE_DEG / 2, "n": lat + TILE_DEG / 2, "clon": round(clon, 4)})
        lat += step
    return out


def polar_tiles(pole, lat_limit):
    """pole +1 north, -1 south; lat_limit is the campaign's bound on that side."""
    out = []
    nearest = 90.0 - abs(lat_limit)              # smallest colatitude in play
    half_w, half_h = TILE_DEG * (W / H) / 2, TILE_DEG / 2
    ppd = PH / TILE_DEG
    name = "N" if pole > 0 else "S"

    def tile(c, i, lon0):
        return {"id": f"p{name}_{int(c):02d}_{i:02d}", "proj": "aeqd", "pole": pole,
                "lon0": round(lon0, 4), "ppd": round(ppd, 4), "cx": PW / 2,
                "cy": round(PH / 2 - pole * c * ppd, 2), "c": c}
    if nearest < 4:
        out.append(tile(0.0, 0, 0.0))
    c = 7.0
    while c - MARGIN < 90 - EQ_MAX:
        if c + MARGIN > nearest:
            # the widest half-angle that keeps the ring's band MARGIN inside the chart
            best, d = 0.0, 0.05
            while d < 180:
                r = math.radians(d)
                if not ((c + MARGIN) * math.sin(r) <= half_w - MARGIN
                        and (c - MARGIN) * math.cos(r) >= c - half_h + MARGIN):
                    break
                best, d = d, d + 0.05
            n = math.ceil(180.0 / best)
            for i in range(n):
                out.append(tile(c, i, -100.0 + (i + 0.5) * 360.0 / n))
        c += RING_STEP
    return out


def all_tiles(campaign):
    lat_min, lat_max, _, _ = campaign_bounds(campaign)
    return eqc_tiles() + polar_tiles(1, lat_max) + polar_tiles(-1, lat_min)


def to_pixel(t, lat, lon):
    """Chart pixel of a position. This is the whole mapping the runtime needs,
    and WorldBattleBriefing.Project is the same arithmetic."""
    if t["proj"] == "eqc":
        lon = t["clon"] + ((lon - t["clon"] + 180.0) % 360.0 - 180.0)
        return ((lon - t["w"]) / (t["e"] - t["w"]) * PW, (t["n"] - lat) / (t["n"] - t["s"]) * PH)
    th = math.radians(lon - t["lon0"])
    r = t["ppd"] * (90.0 - t["pole"] * lat)
    return (t["cx"] + r * math.sin(th), t["cy"] + t["pole"] * r * math.cos(th))


def from_pixel(t, x, y):
    if t["proj"] == "eqc":
        return (t["n"] - y / PH * (t["n"] - t["s"]), t["w"] + x / PW * (t["e"] - t["w"]))
    dx, dy = x - t["cx"], (y - t["cy"]) * t["pole"]
    return (t["pole"] * (90.0 - math.hypot(dx, dy) / t["ppd"]), t["lon0"] + math.degrees(math.atan2(dx, dy)))


def best_tile(tiles, lat, lon):
    """(tile, margin): the chart in which the position is furthest from every
    edge, the margin in degrees of arc. None when no chart holds it."""
    best = None
    for t in tiles:
        if t["proj"] == "eqc":
            if not t["s"] <= lat <= t["n"]:
                continue
        elif t["pole"] * lat < 30:
            continue
        x, y = to_pixel(t, lat, lon)
        m = min(x, PW - x, y, PH - y) / (PH / TILE_DEG)
        if m >= 0 and (best is None or m > best[1]):
            best = (t, m)
    return best


# --- chart drawing ------------------------------------------------------------

def _lon_label(lon):
    lon = (lon + 180) % 360 - 180
    return f"{abs(lon):g}°{'E' if lon >= 0 else 'W'}" if lon not in (0, -180) else f"{abs(lon):g}°"


def _lat_label(lat):
    return f"{abs(lat):g}°{'S' if lat < 0 else 'N'}" if lat else "0°"


def _on_seam(p):
    """Natural Earth cuts every polygon that crosses the 180th meridian in
    two along it (Chukotka, Wrangel, Taveuni, Antarctica). A point on that
    cut is not coast."""
    return abs(abs(p[0]) - 180.0) < 1e-6


def _polygons(bm, geo, layers, t, shifts):
    """Every polygon as (pixel rings, seam flags per ring), culled to those
    that touch the picture. A ring's flags are None when no point of it is
    on the 180th meridian."""
    polar = t["proj"] != "eqc"
    for layer in layers:
        for feat in geo[layer]["features"]:
            g = feat["geometry"]
            polys = g["coordinates"] if g["type"] == "MultiPolygon" else [g["coordinates"]]
            for poly in polys:
                ys = [p[1] for p in poly[0]]
                if polar:
                    if max(y * t["pole"] for y in ys) < 20:
                        continue
                elif max(ys) < t["s"] or min(ys) > t["n"]:
                    continue
                for shift in shifts:
                    if not polar:
                        xs = [p[0] + shift for p in poly[0]]
                        if max(xs) < t["w"] or min(xs) > t["e"]:
                            continue
                    rings, seams = [], []
                    for ring in poly:
                        flags = [_on_seam(p) for p in ring]
                        seams.append(flags if any(flags) else None)
                        if polar:
                            pts = [to_pixel(t, p[1], p[0]) for p in ring]
                        else:
                            pts = [((p[0] + shift - t["w"]) / (t["e"] - t["w"]) * PW,
                                    (t["n"] - p[1]) / (t["n"] - t["s"]) * PH) for p in ring]
                        rings.append(pts)
                    px = [p[0] for p in rings[0]]
                    py = [p[1] for p in rings[0]]
                    if max(px) < 0 or min(px) > PW or max(py) < 0 or min(py) > PH:
                        continue
                    yield rings, seams


def draw_tile(t, geo):
    """One base chart as PNG bytes: sea, land, coast, graticule, towns."""
    import briefing_maps as bm
    from PIL import Image, ImageChops, ImageDraw
    img = Image.new("RGB", (PW, PH), bm.SEA)
    d = ImageDraw.Draw(img)
    polar = t["proj"] != "eqc"
    shifts = [0] if polar else [0] + ([-360] if t["w"] < -180 else []) + ([360] if t["e"] > 180 else [])
    def area(ring, flags, fill):
        if len(ring) < 3:
            return
        if flags is None:
            d.polygon(ring, fill=fill, outline=bm.COAST, width=2)
            return
        # Cut along the 180th meridian: fill it, and draw as coast only the
        # stretches that are not the cut. Outlined whole, the cut showed as a
        # straight coastline across Chukotka on the charts of the Bering Strait.
        # The coast is kept inside the polygon, as Pillow keeps a polygon's
        # own outline (ImageDraw.polygon with a width: a line of 2w-1 masked
        # by the fill), so this coast is drawn like every other.
        d.polygon(ring, fill=fill)
        inside_ring = Image.new("1", img.size)
        ImageDraw.Draw(inside_ring).polygon(ring, fill=1)
        coast = Image.new("1", img.size)
        cd = ImageDraw.Draw(coast)
        run = []
        for i, p in enumerate(ring):
            if run and flags[i] and flags[i - 1]:
                if len(run) > 1:
                    cd.line(run, fill=1, width=3)
                run = []
            run.append(p)
        if len(run) > 1:
            cd.line(run, fill=1, width=3)
        img.paste(bm.COAST, (0, 0), ImageChops.logical_and(coast, inside_ring))

    for rings, seams in _polygons(bm, geo, ("ne_10m_land", "ne_10m_minor_islands"), t, shifts):
        area(rings[0], seams[0], bm.LAND)
        for hole, flags in zip(rings[1:], seams[1:]):
            area(hole, flags, bm.SEA)

    grid_f, town_f = bm._font(14), bm._font(16)
    labels = []                                  # drawn after every line

    def inside(x, y, pad=30):
        return pad < x < PW - pad and pad < y < PH - pad
    if not polar:
        for lon in range(math.ceil(t["w"] / 2) * 2, int(math.floor(t["e"])) + 1, 2):
            x = (lon - t["w"]) / (t["e"] - t["w"]) * PW
            d.line([(x, 0), (x, PH)], fill=bm.GRID, width=2)
            for lat in range(math.ceil(t["s"]), int(t["n"]) + 1):
                if lat % 4 == 1:
                    labels.append((x + 5, (t["n"] - lat) / (t["n"] - t["s"]) * PH, _lon_label(lon), "lm"))
        for lat in range(math.ceil(t["s"] / 2) * 2, int(math.floor(t["n"])) + 1, 2):
            y = (t["n"] - lat) / (t["n"] - t["s"]) * PH
            d.line([(0, y), (PW, y)], fill=bm.GRID, width=2)
            every = max(2, 2 * round(3 / math.cos(math.radians((t["s"] + t["n"]) / 2))))
            for lon in range(math.ceil(t["w"]), int(t["e"]) + 1):
                if lon % 2 == 1 and (lon // 2) % (every // 2) == 0:
                    labels.append(((lon - t["w"]) / (t["e"] - t["w"]) * PW, y - 4, _lat_label(lat), "ms"))
    else:
        pole, lon0, c = t["pole"], t["lon0"], t["c"]
        reach = math.hypot(TILE_DEG * (W / H) / 2, c + TILE_DEG / 2) + 1     # largest colatitude shown
        near = max(0.0, c - TILE_DEG / 2 - 1)
        mstep = 2 if c >= 25 else 5 if c >= 13 else 10 if c >= 7 else 30
        half = 180.0 if near <= 0.5 else min(180.0, math.degrees(math.atan2(TILE_DEG * (W / H) / 2, near)) + 2)
        for col in range(2, 90, 2):                                           # parallels
            if not near <= col <= reach:
                continue
            lat = pole * (90 - col)
            pts, a = [], -half
            while a <= half + 1e-9:
                pts.append(to_pixel(t, lat, lon0 + a))
                a += 0.25
            d.line(pts, fill=bm.GRID, width=2)
            # one label about every 6 degrees of arc along the parallel, between meridians
            gap = max(mstep, math.ceil(math.degrees(6.0 / col) / mstep) * mstep)
            a = -math.floor(half / gap) * gap + gap / 2 - gap
            while a <= half:
                x, y = to_pixel(t, lat, lon0 + a)
                if inside(x, y):
                    labels.append((x, y - 4, _lat_label(lat), "ms"))
                a += gap
        first = round(lon0 / mstep) * mstep
        m = -math.floor(half / mstep) * mstep
        while m <= half:                                                      # meridians
            lon = first + m
            d.line([to_pixel(t, pole * (90 - near), lon),
                    to_pixel(t, pole * (90 - reach), lon)], fill=bm.GRID, width=2)
            for col in range(1, 90, 4):
                if near <= col <= reach and col * math.radians(mstep) > 1.0:
                    x, y = to_pixel(t, pole * (90 - col), lon)
                    if inside(x, y):
                        labels.append((x + 5, y, _lon_label(lon), "lm"))
            m += mstep
    for x, y, text, anchor in labels:
        bm._text(d, (x, y), text, grid_f, bm.MUTED, anchor=anchor, halo=2)

    for feat in geo["ne_10m_populated_places_simple"]["features"]:           # towns, the bigger ones
        p = feat["properties"]
        if p.get("scalerank", 10) > 6:
            continue
        lon, lat = feat["geometry"]["coordinates"]
        if polar:
            if lat * t["pole"] < 20:
                continue
        elif not t["s"] < lat < t["n"]:
            continue
        x, y = to_pixel(t, lat, lon)
        if not (4 < x < PW - 4 and 4 < y < PH - 4):
            continue
        d.rectangle([x - 4, y - 4, x + 4, y + 4], fill=bm.MUTED)
        bm._text(d, (x + 10, y), p["name"], town_f, bm.MUTED, anchor="lm", halo=2)
    return _png(img)


def draw_locator(geo):
    """The world the campaign is fought over, for the chart's locator inset."""
    import briefing_maps as bm
    from PIL import Image, ImageDraw
    iw, ih = LOCATOR["pixel"]
    img = Image.new("RGB", (iw, ih), bm.SEA)
    d = ImageDraw.Draw(img)

    def px(lon, lat):
        return ((lon - LOCATOR["w"]) / (LOCATOR["e"] - LOCATOR["w"]) * iw,
                (LOCATOR["n"] - lat) / (LOCATOR["n"] - LOCATOR["s"]) * ih)
    for shift in (0, 360):
        for poly in bm.rings(geo["ne_10m_land"], (LOCATOR["w"] - shift, -90, LOCATOR["e"] - shift, 90)):
            pts = [px(p[0] + shift, p[1]) for p in poly[0]]
            if len(pts) >= 3:
                d.polygon(pts, fill=bm.LAND)
    return _png(img)


def _png(img):
    """A chart has a dozen flat colours and their blends: stored as a PNG with
    a fixed 64-colour palette it is about half the size of the same picture
    in true colour. The game decodes briefing pictures with Unity's
    ImageConversion.LoadImage, which reads indexed PNG; PALETTE = False
    stores true colour instead (about twice the size) should that ever fail."""
    from PIL import Image
    out = img.quantize(COLOURS, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    if not PALETTE:
        out = out.convert("RGB")
    buf = io.BytesIO()
    out.save(buf, "PNG", optimize=True)
    return buf.getvalue()


_GEO = None


def _worker_init():
    global _GEO
    import briefing_maps as bm
    _GEO = bm.layers(fetch=False)


def _worker(t):
    return draw_tile(t, _GEO)


def render_charts(tiles, jobs):
    import multiprocessing
    import briefing_maps as bm
    geo = bm.layers(fetch=True)
    blobs = [draw_locator(geo)]
    if jobs > 1:
        with multiprocessing.Pool(jobs, _worker_init) as pool:
            blobs += pool.map(_worker, tiles, chunksize=4)
    else:
        blobs += [draw_tile(t, geo) for t in tiles]
    return blobs


# --- photographs --------------------------------------------------------------

def unit_ids(campaign):
    """{unit type: nation or None} for every type a battle's own side can
    field: the purchasable catalogue, the starting forces, and the types of
    older versions that a running career may still hold."""
    out = {c["unit"]: c.get("nation") for c in campaign["catalogue"]}
    for force in campaign["forces"]:
        for unit in force["units"]:
            out.setdefault(re.sub(r"\s+x\d+$", "", unit.split(" named ")[0].strip()), None)
    # A running career may still hold a type under the id an older version
    # sold (legacy_units.SOLD_BEFORE): its battles keep their photo.
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    from legacy_units import SOLD_BEFORE
    for unit in SOLD_BEFORE:
        if unit in campaign.get("values", {}):
            out.setdefault(unit, None)
    return out


def select_banners(campaign):
    """({unit id lower: (asset id, reference)}, {asset id: asset}, {nation: [asset id]}).

    The lookup is build_pack.recognition's: catalogue, profile table, then the
    exact-class entries, each already limited to photos a briefing may show.
    A banner is a ship, a submarine or an aircraft (plan_banners' rank puts
    everything else last) and never a photo BANNER_SKIP rules out."""
    import build_pack as bp
    cat, prof = bp.gallery_catalogue(True), bp.profile_pictures(True)
    late = bp.gallery_catalogue(True, frozenset({bp.REC_EXACT}))
    units, assets, by_nation = {}, {}, {}
    for unit, nation in sorted(unit_ids(campaign).items()):
        uid = unit.lower()
        hit = cat.get(uid) or prof.get(uid) or late.get(uid)
        if not hit:
            continue
        entry, asset = hit
        if asset["asset_id"] in bp.BANNER_SKIP or asset.get("category") not in BANNER_CATEGORIES:
            continue
        if not bp.briefing_photo_ok(asset):          # the lookups already apply it; never rely on that
            continue
        # The gallery's own record of the unit says what it is. A photo filed
        # under another kind is a mis-mapping by name, never the class: the
        # catalogue gave the Typhoon-class SSBN (wp_ssbn_typhoon, Submarines)
        # the Eurofighter Typhoon's photo (Aircraft & helicopters).
        if entry.get("category") and entry["category"] != asset["category"]:
            continue
        exact = entry.get("mapping_status") in ("exact", bp.REC_EXACT)
        units[uid] = (asset["asset_id"], "exact" if exact else "family")
        assets[asset["asset_id"]] = asset
        if nation:
            by_nation.setdefault(asset["asset_id"], {}).setdefault(nation, False)
            by_nation[asset["asset_id"]][nation] |= exact
    # A navy's own pool, for a battle none of whose units has a photo: only
    # photos the gallery records as the exact class of one of that nation's
    # units and maps to no other nation's (a family photo may show another
    # navy's hull). Warships and submarines stand for a navy; its aircraft
    # only when it has neither. The caption is always the photo's own label.
    pools = {}
    for asset_id, nations in sorted(by_nation.items()):
        if len(nations) == 1:
            (nation, exact), = nations.items()
            if exact:
                pools.setdefault(nation, []).append((BANNER_CATEGORIES[assets[asset_id]["category"]] == "aircraft", asset_id))
    out = {}
    for nation, rows in sorted(pools.items()):
        afloat = [r for r in sorted(rows) if not r[0]]
        out[nation] = [a for _, a in (afloat or sorted(rows))]
    return units, assets, out


def banner_credit(asset):
    """The caption under the banner, exactly as build_pack.banner_xml prints it."""
    import build_pack as bp
    return asset["label"] + ". " + bp.photo_credit(asset).replace(" · resized", " · cropped")


def banner_jpeg(asset):
    import build_pack as bp
    from PIL import Image
    im = Image.open(io.BytesIO(bp.banner_png(asset["file"]))).convert("RGB")
    buf = io.BytesIO()
    im.save(buf, "JPEG", quality=JPEG_QUALITY, optimize=True, progressive=False, subsampling=2)
    return buf.getvalue()


def credits_text(assets):
    import build_pack as bp
    L = ["GLOBAL COMMAND OPERATIONS - BATTLE BRIEFING PHOTO CREDITS", "",
         "Every photograph a generated battle's briefing can show, with its creator",
         "and licence. Each is a real photograph from the MNO Gallery (see",
         "Gallery/PHOTO_CREDITS.txt for the full record under the same id), cropped",
         "to 900x320 and stored as JPEG in banners.bin. No picture of a ship, an",
         "aircraft or a person in this folder is drawn or generated.", "",
         "The charts in charts.bin are drawn by SEST from Natural Earth 1:10m land,",
         "minor islands and populated places (naturalearthdata.com, public domain).", ""]
    for asset_id in sorted(assets):
        a = assets[asset_id]
        original = re.sub(r"\s+", " ", re.sub(r"https?://\S+", "", a.get("creator") or "")).strip(" ,;")
        L += [f"{asset_id} - {a['label']}",
              f"Creator: {bp.credit_name(a)}" + (f" ({original})" if original and original != bp.credit_name(a) else ""),
              f"Licence: {(a.get('license') or '').strip()}" + (f" - {a['license_url']}" if a.get("license_url") else ""),
              f"Source: {a.get('source_page') or a.get('original_url') or ''}",
              "Changes: resized, cropped to 900x320 and re-encoded as JPEG.", ""]
    return "\n".join(L)


# --- inputs, containers, manifest ---------------------------------------------

def _sha(*parts):
    h = hashlib.sha256()
    for p in parts:
        h.update(p if isinstance(p, bytes) else str(p).encode("utf-8"))
        h.update(b"\0")
    return h.hexdigest()


def _sources(*functions):
    return [inspect.getsource(f) for f in functions]


def chart_inputs(tiles):
    """What the charts are made from: the drawing code, briefing_maps (colours,
    fonts, text), the fonts, the coastline data and the tiling itself."""
    import PIL
    import briefing_maps as bm
    files = [Path(bm.__file__), Path(bm.F % ""), Path(bm.F % "-Bold")]
    files += [bm.CACHE / f"{name}.geojson" for name in bm.LAYERS]
    return _sha("charts", PIL.__version__, COLOURS, PALETTE, json.dumps(LOCATOR, sort_keys=True), json.dumps(tiles, sort_keys=True),
                *_sources(draw_tile, draw_locator, _polygons, _on_seam, _png, to_pixel, _lon_label, _lat_label),
                *[hashlib.sha256(f.read_bytes()).digest() for f in files])


def banner_inputs(assets):
    import PIL
    import build_pack as bp
    parts = ["banners", PIL.__version__, JPEG_QUALITY, *_sources(banner_jpeg, bp.banner_png, bp._subject_box, bp._window)]
    for asset_id in sorted(assets):
        parts += [asset_id, hashlib.sha256((bp.GALLERY / assets[asset_id]["file"]).read_bytes()).digest()]
    return _sha(*parts)


def pack(blobs):
    """(container bytes, [(offset, length, sha256)])"""
    index, at = [], 0
    for b in blobs:
        index.append((at, len(b), hashlib.sha256(b).hexdigest()))
        at += len(b)
    return b"".join(blobs), index


def unpack(path, index):
    data = path.read_bytes()
    out = []
    for at, size, sha in index:
        blob = data[at:at + size]
        if len(blob) != size or hashlib.sha256(blob).hexdigest() != sha:
            return None
        out.append(blob)
    return out


def _slot(entry):
    return (entry["at"], entry["size"], entry["sha256"])


def build(force=False, jobs=None, only=None):
    campaign = json.loads(CAMPAIGN.read_text(encoding="utf-8"))
    old = {}
    if (OUT / "manifest.json").is_file():
        try:
            old = json.loads((OUT / "manifest.json").read_text(encoding="utf-8"))
        except ValueError:
            old = {}
    try:
        import PIL  # noqa: F401
        import briefing_maps as bm
        bm.layers(fetch=True)
    except Exception as exc:                       # no Pillow, or no coastline data and no network
        state = "kept as committed" if old else "NOT WRITTEN: generated battles keep Dynamic Campaign Mod's own briefing"
        print(f"  battle briefings {state} ({type(exc).__name__}: {exc})")
        return None

    units, assets, pools = select_banners(campaign)
    tiles = all_tiles(campaign)
    if only:
        tiles = [t for t in tiles if t["id"] in only]
    want_b, want_c = banner_inputs(assets), chart_inputs(tiles)

    banner_blobs = None
    if not force and old.get("inputs", {}).get("banners") == want_b and (OUT / "banners.bin").is_file():
        banner_blobs = unpack(OUT / "banners.bin", [_slot(old["banners"][a]) for a in sorted(assets)])
    rendered_b = banner_blobs is None
    if rendered_b:
        banner_blobs = [banner_jpeg(assets[a]) for a in sorted(assets)]
    chart_blobs = None
    if not force and old.get("inputs", {}).get("charts") == want_c and (OUT / "charts.bin").is_file():
        chart_blobs = unpack(OUT / "charts.bin", [_slot(old["charts"]["locator"])] + [_slot(t) for t in old["charts"]["tiles"]])
    rendered_c = chart_blobs is None
    if rendered_c:
        import os
        chart_blobs = render_charts(tiles, jobs or max(1, min(8, os.cpu_count() or 1)))

    banner_bin, banner_index = pack(banner_blobs)
    chart_bin, chart_index = pack(chart_blobs)
    manifest = {
        "format": FORMAT,
        "campaign": campaign["id"],
        "note": "Read by SEST.RuntimeFixes (WorldBattleBriefing). Written by integration/world-sandbox/build_battle_briefings.py.",
        "inputs": {"banners": want_b, "charts": want_c},
        "bannerFile": "banners.bin",
        "bannerPixel": list(_banner_size()),
        "banners": {},
        "units": {uid: hit[0] for uid, hit in sorted(units.items())},
        "nationPools": pools,
        "charts": {"file": "charts.bin", "pixel": [PW, PH], "canvas": [W, H], "degreesHigh": TILE_DEG,
                   "locator": dict(LOCATOR, at=chart_index[0][0], size=chart_index[0][1], sha256=chart_index[0][2]),
                   "tiles": []},
    }
    import build_pack as bp
    for asset_id, (at, size, sha) in zip(sorted(assets), banner_index):
        a = assets[asset_id]
        manifest["banners"][asset_id] = {
            "label": a["label"], "creator": bp.credit_name(a), "licence": (a.get("license") or "").strip(),
            "credit": banner_credit(a), "kind": BANNER_CATEGORIES[a["category"]],
            "at": at, "size": size, "sha256": sha}
    for t, (at, size, sha) in zip(tiles, chart_index[1:]):
        row = {k: v for k, v in t.items() if k != "c"}
        row.update(at=at, size=size, sha256=sha)
        manifest["charts"]["tiles"].append(row)

    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "banners.bin").write_bytes(banner_bin)
    (OUT / "charts.bin").write_bytes(chart_bin)
    (OUT / "manifest.json").write_bytes((json.dumps(manifest, indent=1, ensure_ascii=True) + "\n").encode("utf-8"))
    (OUT / "GCO-BRIEFING-CREDITS.txt").write_bytes(credits_text(assets).encode("utf-8"))
    print(f"  battle briefings: {len(units)} unit types -> {len(assets)} credited photos "
          f"({len(banner_bin) / 1e6:.1f} MB, {'rendered' if rendered_b else 'unchanged'}); "
          f"{len(tiles)} charts + locator ({len(chart_bin) / 1e6:.1f} MB, {'rendered' if rendered_c else 'unchanged'}); "
          f"{len(pools)} navy pools")
    return manifest


def _banner_size():
    import build_pack as bp
    return bp.BANNER_SIZE


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--force", action="store_true", help="render every picture even when the inputs are unchanged")
    ap.add_argument("--jobs", type=int, help="chart worker processes (default: the machine's cores, at most 8)")
    args = ap.parse_args()
    build(force=args.force, jobs=args.jobs)


if __name__ == "__main__":
    main()
