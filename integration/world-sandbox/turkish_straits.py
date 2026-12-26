#!/usr/bin/env python3
"""The Bosporus and the Dardanelles in Global Command Operations.

Dynamic Campaign Mod plans every route on the game's coarse heightmap (one
height each 0.05 degree), where both straits are land. A campaign opens them
with "straits": the mod cuts a channel along each line before it plans a route.
GCO had none, so nothing could sail between the Black Sea and the
Mediterranean, although Black Sea Fleet has the eastern Mediterranean among
its regions and two career starts are about the traffic through the straits.

The points are the ones the mod's own Black Sea and Atlantic campaigns use.
"landLink" keeps the shores joined for the land war, as the bridges and
tunnels do (and as the mod has the Kanmon Strait); it also leaves the baked
land grid valid, which only reads straits that are not land links.

A change here is a change of the sector map's inputs: bake sectors.bin again
(sector-bake/README.md).
"""
import copy

STRAITS = [
    {"name": "Bosporus", "landLink": True,
     "points": [[41.24, 29.15], [41.2, 29.115], [41.1, 29.06], [41.05, 29.04], [41.01, 29.01],
                [40.97, 28.99], [40.92, 28.98]]},
    {"name": "Dardanelles", "landLink": True,
     "points": [[40.01, 26.2], [40.07, 26.28], [40.12, 26.36], [40.16, 26.4], [40.22, 26.44],
                [40.3, 26.54], [40.37, 26.66], [40.44, 26.76]]},
]

# The Black Sea is named by its sector (sector_map.finish puts that name on it).
LABELS = [("Caspian Sea", 42.0, 50.5)]


def apply(world):
    new = copy.deepcopy(world)
    if new.get("straits"):
        raise ValueError("GCO already has straits: " + ", ".join(s["name"] for s in new["straits"]))
    new["straits"] = copy.deepcopy(STRAITS)
    labelled = {l["text"] for l in new["labels"]}
    new["labels"] += [{"text": t, "lat": la, "lon": lo} for t, la, lo in LABELS if t not in labelled]
    return new
