"""Sulu Line: the Situation screen's first-day picture (campaign_intel.py;
the owner's 16 Dec 2026 ask, worked first in Southern Watch's
watch_events.py).

INTEL - the campaign's opening: the Meridian network is arming the Sulu
coast (its Peykaap missile boats are known by class) and Chinese ships are
pushing on the shoals (the Qiongsha-class transports by class). The rest is
found: the network's shore kit when The Drone Yard is struck, its
Panama-flagged and Russian-flagged hulls and the smugglers' craft when the
Night Market's narco-sub and The Okean are taken, and the PLAN group in the
Balabac Strait by the player's own sensors.
"""


def apply(missions):
    pass


INTEL = dict(prefix="SL", rows=[
    ("PLAN", "*", "hidden", []),
    ("PLAN", "plan_ap_qiongsha", "class", []),
    ("Panama", "*", "hidden", [("class", "SLOkeanTaken")]),
    ("Panama", "ir_ptg_peykaap_3", "class", []),
    ("Meridian Maritime Group", "*", "hidden", [("class", "SLYardStruck")]),
    ("Pirates", "*", "hidden", [("class", "SLNarcoTaken")]),
    ("Russia", "*", "hidden", [("class", "SLOkeanTaken")]),
])
