#!/usr/bin/env python3
"""Make a test mission for weather placed in the mission editor.

Copies a mission that has no map symbols of its own and adds the map symbols
an author would draw in the editor, each labelled "WX ..." (see
docs/mno/WEATHER-IN-THE-EDITOR.md), in the older [MapSymbols] form that both
game builds read. The copy is for a play test from user\\missions; nothing in
the repository's packs changes.

    tools/make_placed_weather_test.py <mission.ini> <out.ini> [--name "MNO Test - Placed weather"]
"""
import argparse
import math
import re
from pathlib import Path

SYMBOLS = [
    # kind, label, east nm, north nm from the map centre, extra keys
    ("Circle", "WX thunderstorm, moving 070 at 18 kn", -25, 0, {"RadiusNm": "8"}),
    ("Oval", "WX rain", 40, 30, {"RadiusXNm": "30", "RadiusZNm": "14", "Bearing": "60"}),
    ("Rectangle", "WX fog, stays", 0, -40, {"WidthNm": "20", "HeightNm": "36", "Bearing": "90"}),
    ("Line", "WX squall line, 8 nm wide, moving E at 22 kn, from 0:20", None, None,
     {"points": [(-70, -30), (-62, 0), (-70, 30)]}),
    ("Polygon", "WX showers, stays", None, None, {"points": [(20, 50), (70, 50), (80, 90), (30, 95)]}),
]


def geo(lat0, lon0, east, north):
    lat = lat0 + north / 60
    lon = lon0 + east / (60 * math.cos(math.radians(lat0)))
    return f"{lat:.6f},{lon:.6f}"


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("mission")
    p.add_argument("out")
    p.add_argument("--name", default="MNO Test - Placed weather")
    a = p.parse_args()
    text = Path(a.mission).read_text(encoding="utf-8-sig")
    if re.search(r"(?m)^\[(MapSymbols|MapContent)\]", text):
        raise SystemExit("the mission already has map symbols; choose one without")
    lat0 = float(re.search(r"(?m)^MapCenterLatitude=(\S+)", text).group(1))
    lon0 = float(re.search(r"(?m)^MapCenterLongitude=(\S+)", text).group(1))
    if not re.search(r"(?m)^\[Language_en\]\s*$", text):
        raise SystemExit("the mission has no [Language_en] section")

    labels, sections = [], ["[MapSymbols]", f"NumberOfSymbols={len(SYMBOLS)}"]
    for i, _ in enumerate(SYMBOLS, 1):
        sections.append(f"Symbol{i}=MapSymbol_Weather{i}")
    for i, (kind, label, east, north, keys) in enumerate(SYMBOLS, 1):
        name = f"MapSymbol_Weather{i}"
        labels.append(f"{name}Label_en={label}")
        sections += [f"[{name}]", f"Kind={kind}", f"LabelKey={name}Label", "Color=Default"]
        points = keys.get("points")
        if points:
            sections.append(f"NumberOfGeoPoints={len(points)}")
            sections.append("GeoPoint=" + geo(lat0, lon0, *points[0]))
            sections += [f"GeoPoint{k}=" + geo(lat0, lon0, *pt) for k, pt in enumerate(points, 1)]
        else:
            sections.append("GeoPoint=" + geo(lat0, lon0, east, north))
            sections += [f"{k}={v}" for k, v in keys.items()]
        sections += ["BorderWidth=1.5", "FillOpacity=0.16", "BorderOpacity=0.5", "LockPosition=False", "VisibleIn=BriefingMap"]

    # The name and the labels into [Language_en]; the symbols at the end.
    head, rest = re.split(r"(?m)^\[Language_en\]\s*$", text, maxsplit=1)
    rest = re.sub(r"(?m)^Name=.*$", "Name=" + a.name, rest, count=1)
    out = head + "[Language_en]\n" + "\n".join(labels) + rest.rstrip("\n") + "\n" + "\n".join(sections) + "\n"
    Path(a.out).write_text(out, encoding="utf-8")
    print(f"{a.out}: {len(SYMBOLS)} WX map symbols around {lat0}, {lon0}")


if __name__ == "__main__":
    main()
