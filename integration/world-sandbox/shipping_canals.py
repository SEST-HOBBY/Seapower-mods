#!/usr/bin/env python3
"""The shipping canals and four closed approaches in Global Command Operations.

The owner, 27 December 2026: "a lot of the other major shipping canals are not
there or able to be traversed." GCO opened only the Turkish straits. On the
coarse heightmap that Dynamic Campaign Mod plans its routes on, these are land:

- the Suez, Panama, Kiel and Corinth canals;
- the Oresund, the Little Belt, the Kanmon Strait and the Strait of Magellan;
- the ways into Severomorsk (Kola Bay) and Brest (the Goulet), two naval bases
  whose ships could not leave harbour.

About ninety other canals and straits were asked of the mod's own planner and
were open already (docs/playtests/shipping-canals-20261227.md).

The lines are traced along the real ones: integration/straits/trace_canals.py
writes canals.json, whose "passage" points are used here. Both sides' ships and
the supply routes use them. "landLink" is set as for the Turkish straits
(turkish_straits.py): roads and tunnels cross them all, and the baked land grid
stays valid.

A change here is a change of the sector map's inputs: bake sectors.bin again
(sector-bake/README.md).
"""
import copy
import json
from pathlib import Path

CANALS = Path(__file__).resolve().parents[1] / "straits" / "canals.json"


def straits():
    passages = json.loads(CANALS.read_text(encoding="utf-8"))["passages"]
    return [{"name": p["name"], "landLink": True, "points": p["passage"]} for p in passages]


# The names on the map. The straits off naval bases are named by the bases.
LABELS = [("Suez Canal", 30.5, 32.35), ("Panama Canal", 9.1, -79.7), ("Kiel Canal", 54.2, 9.6),
          ("Strait of Magellan", -53.6, -70.9)]


def apply(world):
    new = copy.deepcopy(world)
    ours = straits()
    double = {s["name"] for s in new["straits"]} & {s["name"] for s in ours}
    if double:
        raise ValueError("GCO already has: " + ", ".join(sorted(double)))
    new["straits"] += ours
    labelled = {l["text"] for l in new["labels"]}
    new["labels"] += [{"text": t, "lat": la, "lon": lo} for t, la, lo in LABELS if t not in labelled]
    return new
