#!/usr/bin/env python3
"""Reads Dynamic Campaign Mod's baked sector map (sectors.bin) and checks it
against a campaign.

DCM bakes the file in its Campaign Editor; MNO bakes it with
sector-bake/ (DCM's own code, see the README there). This module only reads:
the header, the raster, and the hash of the inputs as DCM computes it
(SectorMap.InputsHash in DCM 1.0.6), so a stale bake is caught without the
game.

    python sector_map.py check [campaign folder]
"""
from __future__ import annotations

import json
import math
import struct
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
CAMPAIGN = HERE / "SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028"
FILE = "sectors.bin"
# The committed bake. It lives outside the pack folder because
# tools/build_all.py --from-scratch deletes that folder, and the bake itself
# needs Dynamic Campaign Mod's code and the game's heightmap.
BAKED = HERE / "sector-bake/baked"
MAGIC = b"DCMSECT1"
FORMAT, RULES, PIXEL = 1, 1, 0.1
SEA_BIT = 0x80


class SectorMap:
    def __init__(self, data: bytes):
        self._data, self._at = data, 0
        if self._take(len(MAGIC)) != MAGIC:
            raise ValueError("not a sector map file")
        version = self._int()
        if version != FORMAT:
            raise ValueError(f"format {version}, this reader knows {FORMAT}")
        self.campaign_hash, self.heightmap_hash = self._text(), self._text()
        self.tool_hash, self.note = self._text(), self._text()
        self.col0, self.row0, self.cols, self.rows = (self._int() for _ in range(4))
        count = self._int()
        self.ids, self.labels, self.sea_pixels = [], [], []
        for _ in range(count):
            self.ids.append(self._text())
            self.labels.append(struct.unpack("<ff", self._take(8)))
            self.sea_pixels.append(self._int())
        total, raster = self.cols * self.rows, bytearray()
        while len(raster) < total:
            value, run = self._varint(), self._varint()
            if run <= 0 or value > 255 or not 0 <= (value & ~SEA_BIT) <= count:
                raise ValueError("damaged raster")
            raster += bytes([value]) * run
        if len(raster) != total or self._at != len(data):
            raise ValueError("damaged raster")
        self.raster = bytes(raster)

    def _take(self, n: int) -> bytes:
        part = self._data[self._at:self._at + n]
        if len(part) != n:
            raise ValueError("file ends early")
        self._at += n
        return part

    def _int(self) -> int:
        return struct.unpack("<i", self._take(4))[0]

    def _varint(self) -> int:
        value = shift = 0
        while True:
            byte = self._take(1)[0]
            value |= (byte & 0x7F) << shift
            if not byte & 0x80:
                return value
            shift += 7

    def _text(self) -> str:
        return self._take(self._varint()).decode("utf-8")

    def sector_at(self, lat: float, lon: float) -> str | None:
        """SectorMap.SectorAt: the sector of a point, on land too."""
        col = math.floor((lon + 180.0) / PIXEL) - self.col0
        row = math.floor((90.0 - lat) / PIXEL) - self.row0
        if col < 0 and col + 3600 < self.cols:
            col += 3600
        elif col >= self.cols and col - 3600 >= 0:
            col -= 3600
        col = max(0, min(self.cols - 1, col))
        row = max(0, min(self.rows - 1, row))
        index = (self.raster[row * self.cols + col] & ~SEA_BIT) - 1
        return self.ids[index] if 0 <= index < len(self.ids) else None


def _number(value) -> str:
    """A double as .NET writes it with "R" (the shortest text that reads back)."""
    value = float(value)
    if value == int(value) and abs(value) < 1e15:
        return str(int(value))
    text = repr(value)
    if "e" in text or "E" in text:
        raise ValueError(f"{value!r}: exponent form is not covered; bake and compare by hand")
    return text


def _fnv(data: bytes) -> str:
    h = 14695981039346656037
    for byte in data:
        h = ((h ^ byte) * 1099511628211) & 0xFFFFFFFFFFFFFFFF
    return f"{h:016x}"


def inputs_hash(campaign: dict, regions: dict) -> str:
    """SectorMap.InputsHash: bounds, straits, and each region's id and areas."""
    b = campaign["bounds"]
    lines = [f"format {FORMAT} rules {RULES} pixel {_number(PIXEL)}",
             "bounds " + " ".join(_number(b[k]) for k in ("latMin", "latMax", "lonMin", "lonMax"))]

    def points(ps):
        return " ".join(f"{_number(p[0])},{_number(p[1])}" for p in ps)

    for strait in campaign.get("straits") or []:
        lines.append("strait " + points(strait["points"]))
    for region in regions["regions"]:
        lines.append("sector " + region["id"])
        for area in region["areas"]:
            lines.append("area " + points(area))
    return _fnv(("\n".join(lines) + "\n").encode("utf-8"))


def _json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def check(folder: Path = CAMPAIGN) -> list[str]:
    """Everything wrong with the folder's sector map; empty when it fits."""
    campaign = _json(folder / "campaign.json")
    if not campaign.get("fleets"):
        return []
    regions = _json(folder.parent / campaign["seaRegions"].strip())
    if not (folder / FILE).is_file():
        return [f"{FILE} is missing: DCM then runs the campaign with no fleets or sectors (sector-bake/README.md)"]
    try:
        made = SectorMap((folder / FILE).read_bytes())
    except ValueError as error:
        return [f"{FILE}: {error}"]
    wrong = []
    want = inputs_hash(campaign, regions)
    if made.campaign_hash != want:
        wrong.append(f"{FILE} was baked for other bounds, straits or sea regions ({made.campaign_hash}, the campaign gives {want}): bake again")
    if made.ids != [r["id"] for r in regions["regions"]]:
        wrong.append(f"{FILE} lists other sectors than {campaign['seaRegions']}")
    wrong += [f"sector {name} has no sea" for name, sea in zip(made.ids, made.sea_pixels) if sea <= 0]
    wrong += [f"base {base['id']} lies in no sector" for base in campaign["bases"]
              if made.sector_at(base["lat"], base["lon"]) is None]
    wrong += [f"career start {start['id']} lies in no sector" for start in campaign.get("careerStarts", {}).get("starts", [])
              if start.get("lat") is not None and start.get("lon") is not None
              and made.sector_at(start["lat"], start["lon"]) is None]
    return wrong


def install(folder: Path = CAMPAIGN) -> Path:
    """Copy the committed bake beside the campaign just built, and refuse a
    bake that no longer fits it. Called by build_regions.py."""
    source = BAKED / folder.name / FILE
    if not source.is_file():
        raise ValueError(f"{source} is missing: bake it (sector-bake/README.md)")
    (folder / FILE).write_bytes(source.read_bytes())
    wrong = check(folder)
    if wrong:
        raise ValueError(f"{source} does not fit the campaign built into {folder}: " + "; ".join(wrong)
                         + ". Bake again into sector-bake/baked (sector-bake/README.md).")
    return folder / FILE


def main(argv: list[str]) -> int:
    if len(argv) < 2 or argv[1] != "check":
        print(__doc__)
        return 2
    folder = Path(argv[2]) if len(argv) > 2 else CAMPAIGN
    wrong = check(folder)
    for line in wrong:
        print(line)
    if not wrong:
        made = SectorMap((folder / FILE).read_bytes())
        print(f"{folder / FILE}: {len(made.ids)} sectors over {made.cols} x {made.rows} pixels, campaign hash {made.campaign_hash}")
    return 1 if wrong else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
