"""Northern Watch: in-mission events and the Situation screen's first-day
picture (mission_events.py, campaign_intel.py).

EVENTS - the Barents Sea in October and November is polar lows, snow
showers and a swell that deafens hull sonars, so the weather moves in every
mission. What else changes: the Russian state ships that are not targets
leave once somebody has classified them, and the air strikes are called by
Sorreisa when the group's own sensors find them.

INTEL - the Northern Fleet's surface ships and aircraft are known by class
from the first day (they sail from one inlet, under a Poseidon's eye); its
submarines are hidden until a mission names them.
"""
from campaign_data import S, U
from mission_events import E, minute, destroyed, classified, detected, like

MET = "NORWEGIAN MET (TROMSO): "


def bear_gap(m):
    """NW01: a polar low crosses the line; the intelligence ship turns for
    home once somebody has put a class on her."""
    m["events"] = [
        E("PolarLow", minute(45), weather=dict(sea=5),
          intel=MET + "A polar low is crossing the gap from the north-west. Sea state five "
                "within the half hour, snow showers. Hull sonars lose range in it and a "
                "periscope is harder to see."),
        E("PolarLowPasses", minute(90), weather=dict(sea=4),
          intel=MET + "The low has passed east. Sea state four and easing."),
        E("CollectorTurns", classified("agi"),
          retreat=dict(units="agi", to=[(73.30, 21.20)], speed=3),
          intel="OPERATIONS ROOM: The intelligence ship has turned north-east and increased "
                "speed. She has what she came for and she knows we have her class."),
    ]


def cable_ground(m):
    """NW02: the research vessel leaves the fault once she is named; the
    swell gets up on the shelf edge."""
    m["events"] = [
        E("ResearchLeaves", classified("research"),
          retreat=dict(units="research", to=[(77.90, 11.40), (77.40, 12.00)], speed=3),
          intel="OPERATIONS ROOM: AKADEMIK LAZAREV has weighed and is steering south-east. "
                "She is leaving the fault now that she has been classified with an escort "
                "in sight. She is still not a target."),
        E("ShelfSwell", minute(60), weather=dict(sea=5),
          intel=MET + "A northerly swell is building on the shelf edge west of Spitsbergen. "
                "Sea state five for the next hour."),
    ]


def coast_road(m):
    """NW03: the strike is called when the group's sensors find it."""
    m["events"] = [
        E("StrikeInbound", detected("strike"),
          intel="CONTROL AND REPORTING CENTRE SORREISA: Four fast contacts low over the sea, "
                "east of the Nordkinn, heading west. They are not answering. Assess Su-24M "
                "with anti-ship missiles. They did not turn away at a hundred miles."),
        E("Snow", minute(70), weather=dict(sea=5),
          intel=MET + "Snow showers and a rising north-westerly off Soroya. Sea state five "
                "by the time the convoy is at the pilot station."),
    ]


def under_the_gap(m):
    """NW04: the gale eases for half an hour, and everybody hears better."""
    m["events"] = [
        E("Lull", minute(30), weather=dict(sea=4),
          intel=MET + "The westerly is easing between fronts. Sea state four for the next "
                "half hour. Surface ships' hull sonar gains range in it; so does yours."),
        E("LullEnds", minute(60), weather=dict(sea=5),
          intel=MET + "The next front is through. Sea state five again."),
    ]


def bastion_edge(m):
    """NW05: the last twilight goes, and the fighters' loss is reported."""
    m["events"] = [
        E("Dark", minute(110),
          intel="OFFICER OF THE WATCH: That is the last of the twilight. From here it is "
                "radar, electronic support and the Poseidon's picture. They are as blind as "
                "we are."),
        E("FightersDown", destroyed("red_cap", min_units=2),
          intel="CONTROL AND REPORTING CENTRE SORREISA: Both Su-30SM are down. The surface "
                "group has no air cover until Severomorsk-3 can launch another pair, and the "
                "Poseidon is free to close."),
    ]


def north_cape(m):
    """NW06: the Su-24M are called when found; the weather closes in."""
    m["events"] = [
        E("StrikeInbound", detected("strike"),
          intel="CONTROL AND REPORTING CENTRE SORREISA: Four fast contacts low over the "
                "Varanger coast, heading north-west for the group. Assess Su-24M from "
                "Monchegorsk with anti-ship missiles."),
        E("Gale", minute(80), weather=dict(sea=6),
          intel=MET + "A northerly gale is reaching the group. Sea state six. Helicopter "
                "operations will be marginal and small ships will slow."),
    ]


AUTHORED = {"NW01": bear_gap, "NW02": cable_ground, "NW03": coast_road,
            "NW04": under_the_gap, "NW05": bastion_edge, "NW06": north_cape}

# The mission dicts live in the nwNN modules, which stay imported when the
# package itself is imported again (the build tests do that): author each
# dict once, or a second import would add every unit, reveal and event twice.
_AUTHORED_DICTS = []


def apply(missions):
    by = {m["code"]: m for m in missions if m["group"] != "dispatch"}
    for code, author in AUTHORED.items():
        if code not in by or any(done is by[code] for done in _AUTHORED_DICTS):
            continue
        author(by[code])
        _AUTHORED_DICTS.append(by[code])


INTEL = dict(prefix="NW", rows=[
    ("Russia", "*", "class", []),
    ("Russia", "wp_ss_improved_kilo", "hidden", [("class", "NWKiloSunk")]),
    ("Russia", "wp_ss_lada", "hidden", [("class", "NWLadaSunk")]),
    ("Russia", "wp_ssn_akula", "hidden", []),
    ("Russia", "wp_ssgn_yasen_m", "hidden", [("class", "NW04YasenTrailed")]),
])
