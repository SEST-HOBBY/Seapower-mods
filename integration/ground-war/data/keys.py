#!/usr/bin/env python3
"""Straits, canals and other waters whose shore is worth more than its runway:
keys.json -> pack/gates.tsv.

    python keys.py check    every gate against the position its own encyclopedia
                            article gives, and the places on its shore
    python keys.py build    pack/gates.tsv
"""
from __future__ import annotations

import json
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

from roads import km

HERE = Path(__file__).resolve().parent
PACK = HERE.parent / "pack"
FORMAT = "mno-ground-gates/1"
NOTE = ("Made by integration/ground-war/data/keys.py from keys.json. Columns: id, name, latitude, longitude, nautical miles at which its shore "
        "hears a submarine, kilometres within which a place belongs to it, course of a canal, the way round it, that in words.")


def gates():
    return json.loads((HERE / "keys.json").read_text(encoding="utf-8"))["gates"]


def places():
    for line in (PACK / "places.tsv").read_text(encoding="ascii").splitlines()[1:]:
        w = line.split("\t")
        yield w[1], w[2], w[3], float(w[4]), float(w[5])


def shore(g, all_places):
    line = g.get("course", [g["at"]])
    near = [(min(km((p[4], p[3]), (q[1], q[0])) for q in line), p) for p in all_places if abs(p[3] - g["at"][0]) < 5]
    return sorted((d, p) for d, p in near if d <= g["shore"])


def articles(titles):
    """Title -> position of the article; asked in one go and slowly, as the site wants it."""
    found = {}
    for i in range(0, len(titles), 40):
        ask = urllib.parse.urlencode({"action": "query", "prop": "coordinates", "titles": "|".join(titles[i:i + 40]), "format": "json", "redirects": 1, "colimit": "max"})
        for wait in (0, 15, 30, 60):
            time.sleep(wait)
            try:
                request = urllib.request.Request("https://en.wikipedia.org/w/api.php?" + ask, headers={"User-Agent": "mno-ground-keys/1.0 (data check)"})
                answer = json.load(urllib.request.urlopen(request, timeout=30))["query"]
                break
            except urllib.error.HTTPError as error:
                if error.code != 429:
                    raise
        else:
            raise SystemExit("the encyclopedia is busy: try again later")
        back = {r["to"]: r["from"] for key in ("normalized", "redirects") for r in answer.get(key, ())}
        for p in answer["pages"].values():
            title = p["title"]
            at = [(c["lat"], c["lon"]) for c in p.get("coordinates", ())][:1]
            while title:
                found[title] = at[0] if at else None
                title = back.get(title)
        time.sleep(2)
    return found


def check() -> int:
    bad, known = 0, list(places())
    for g in gates():
        near = shore(g, known)
        sides = sorted({p[2] for _, p in near})
        print(f"{g['name']}: {len(near)} places, {', '.join(sides)}; nearest {near[0][1][0] + ' ' + format(near[0][0], '.0f') + ' km' if near else 'NONE'}")
        bad += not near
    found = articles([g["page"] for g in gates()])
    for g in gates():
        at = found.get(g["page"])
        off = km((g["at"][1], g["at"][0]), (at[1], at[0])) if at else None
        if off is None or off > max(60, g["hear"] * 1.852 * 2):
            print(f"  LOOK: {g['name']}: " + ("the article gives no position" if off is None else f"{off:.0f} km from where the article has it ({at[0]:.2f}, {at[1]:.2f})"))
    return bad


def build():
    def line(points):
        return ";".join(f"{a:g},{b:g}" for a, b in points)
    rows = ["\t".join([g["id"], g["name"], f"{g['at'][0]:g}", f"{g['at'][1]:g}", str(g["hear"]), str(g["shore"]), line(g.get("course", ())), line(g.get("round", ())), g.get("way", "")]) for g in gates()]
    (PACK / "gates.tsv").write_bytes(("\n".join([FORMAT + "\t" + NOTE] + rows) + "\n").encode("ascii"))
    print(len(rows), "gates")


if __name__ == "__main__":
    sys.exit(check() if sys.argv[1:] == ["check"] else build())
