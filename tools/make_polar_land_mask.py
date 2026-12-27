#!/usr/bin/env python3
"""Land mask for sea ice on the mission editor's globe (runtime/EditorLandMask.g.cs).

The editor has no terrain loaded, so the runtime cannot ask the game where
land is, as the battle map does. This bakes one bit a cell (0.25 degrees,
land at the cell centre) for 40-90 N and 40-90 S from Natural Earth 1:50m
land (public domain) as row-wise run lengths. Antarctica's ice shelves count
as land: Natural Earth draws them inside its land.

  python3 tools/make_polar_land_mask.py ne_50m_land.geojson [out.cs]
  (https://github.com/nvkelso/natural-earth-vector, geojson/ne_50m_land.geojson)
"""
import base64
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

CELL, OVER = 0.25, 4          # degrees; drawn OVER times finer, the centre sample kept
COLS = int(360 / CELL)
ROWS = int(50 / CELL)
OUT = Path(__file__).resolve().parents[1] / "integration/beta-feature-parity/runtime/EditorLandMask.g.cs"


def raster(features, south):
    """Rows from the south edge of the band up, columns from 180 W."""
    scale = OVER / CELL
    image = Image.new("1", (COLS * OVER, ROWS * OVER), 0)
    draw = ImageDraw.Draw(image)

    def ring(points, value):
        draw.polygon([((x + 180) * scale, (y - south) * scale) for x, y in points], fill=value)

    for feature in features:
        geometry = feature["geometry"]
        polygons = geometry["coordinates"] if geometry["type"] == "MultiPolygon" else [geometry["coordinates"]]
        for polygon in polygons:
            ring(polygon[0], 1)
            for hole in polygon[1:]:
                ring(hole, 0)
    return np.asarray(image)[OVER // 2::OVER, OVER // 2::OVER].astype(np.uint8)


def pack(mask):
    """Each row: run lengths, water first, as 7-bit varints; runs add up to COLS."""
    out = bytearray()
    for row in mask:
        edges = np.flatnonzero(np.diff(row)) + 1
        runs = np.diff(np.concatenate(([0], edges, [COLS]))).tolist()
        if row[0]:
            runs.insert(0, 0)
        for run in runs:
            while run >= 128:
                out.append(run & 127 | 128)
                run >>= 7
            out.append(run)
    return base64.b64encode(bytes(out)).decode()


def literal(text):
    lines = [text[i:i + 150] for i in range(0, len(text), 150)]
    return " +\n        ".join('"%s"' % line for line in lines)


def main():
    features = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))["features"]
    north, south = pack(raster(features, 40)), pack(raster(features, -90))
    out = Path(sys.argv[2]) if len(sys.argv) > 2 else OUT
    out.write_text(
        "namespace Sest.RuntimeFixes;\n\n"
        "// Written by tools/make_polar_land_mask.py from Natural Earth 1:50m land (public domain); do not edit.\n"
        "// Run lengths of 0.25-degree cells by row, read by EditorLand (EditorMapRules.cs).\n"
        "internal static class EditorLandMask\n{\n"
        f"    internal const double Cell = {CELL};\n    internal const int Rows = {ROWS}, Cols = {COLS};\n"
        f"    internal const string North =\n        {literal(north)};\n"
        f"    internal const string South =\n        {literal(south)};\n}}\n", encoding="utf-8", newline="\n")
    print(out, len(north) + len(south), "characters")


if __name__ == "__main__":
    main()
