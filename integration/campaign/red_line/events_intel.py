"""Red Line: weather at the start and the Situation screen's first-day
picture (mission_events.py, campaign_intel.py; the owner's 16 Dec 2026
ask, worked first in Southern Watch's watch_events.py).

WEATHER - the weather thread's climate review of 16 Dec 2026: Banda and
Ceram in November rain on about a third of hours; Routes They Can See
(broken cloud) and Under the Convergence (overcast) start in rain.

INTEL - a PLAN commander's view. The Royal Australian Navy and Air Force
the task group has watched all year are known by class; the Japanese and
New Zealand detachments and the Panama-flagged hostile shooters are
unknown until the player's sensors classify them.
"""

RAIN = ("RL02", "RL05")


def apply(missions):
    by = {m["code"]: m for m in missions if m["group"] != "dispatch"}
    for code in RAIN:
        by[code]["precip"] = ("Rain",)


INTEL = dict(prefix="RL", rows=[
    ("RAN", "*", "class", []),
    ("JMSDF", "*", "hidden", []),
    ("RNZN", "*", "hidden", []),
    ("Panama", "*", "hidden", []),
])
