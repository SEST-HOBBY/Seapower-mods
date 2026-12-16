"""Makran Line: the Situation screen's first-day picture (campaign_intel.py;
the owner's 16 Dec 2026 ask, worked first in Southern Watch's
watch_events.py).

INTEL - Meridian's armed trawlers are what the insurers' reports describe
(known by class); its larger armed merchants are unknown until Hangor
names the mother ship or the player's sensors classify them.
"""


def apply(missions):
    pass


INTEL = dict(prefix="MK", rows=[
    ("Meridian Maritime Group", "*", "hidden", [("class", "MK03MotherNamed")]),
    ("Meridian Maritime Group", "civ_fv_okean_armed", "class", []),
    ("Meridian Maritime Group", "civ_fv_sidetrawler_armed", "class", []),
])
