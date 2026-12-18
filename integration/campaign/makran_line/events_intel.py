"""Makran Line: in-mission events and the Situation screen's first-day
picture (mission_events.py, campaign_intel.py; the owner's 16 Dec 2026
ask, worked first in Southern Watch's watch_events.py).

EVENTS - the North Arabian Sea between October and November is dry (rain on
about one hour in twenty-five, fog rarer still: the weather thread's climate
review of 16 Dec 2026), so the weather that moves here is the north-east
monsoon's first swell, not rain. What else changes:
  - Meridian sometimes has one more boat at sea than the night's count
    (chance groups, reported only once the player's sensors find them);
  - the trawler keeping company with the first convoy has nobody to report
    to once both escorts are sunk, and runs;
  - lose a tanker on the last convoy and Masroor scrambles its quick
    reaction pair.

INTEL - Meridian's armed trawlers are what the insurers' reports describe
(known by class); its larger armed merchants are unknown until Hangor
names the mother ship or the player's sensors classify them.
"""
from campaign_data import S
from mission_events import E, minute, destroyed, like

def fuel_road(m):
    """MK01: some mornings a third trawler comes from Ormara; sink both
    escorts and the trawler keeping company runs west."""
    m["stations"]["raiders_two"] = S(24.36, 65.86, "Third Meridian trawler", 60)
    m["units"].append(like(m, "raiders#1", "raiders_two", name="Meridian Escort 23",
                           held="ThirdTrawler", route=[(24.5, 66.4, 0)]))
    m["events"] = [
        E("ThirdTrawler", minute(20), release="raiders_two", chance=0.4,
          intel="MARITIME SECURITY AGENCY: A third Meridian trawler is running east from "
                "Ormara, south of the first two and at the same speed. Same hull as Meridian "
                "Escort 21. Treat her as armed."),
        E("PicketRuns", destroyed("raiders", min_units=2),
          retreat=dict(units="picket", to=[(24.5, 65.7)], speed=4),
          intel="CONVOY COMMODORE: The trawler keeping company has turned west at her best "
                "speed. With both escorts gone she has nobody left to report to."),
    ]


def gwadar_roads(m):
    """MK02: on some plays a fourth trawler from the Jiwani side; the
    monsoon's first swell reaches the anchorage."""
    m["stations"]["raiders_west"] = S(24.86, 61.74, "Trawler from Jiwani", 90)
    m["units"].append(like(m, "raiders#3", "raiders_west", name="Meridian Escort 34",
                           held="JiwaniTrawler", route=[(24.92, 62.15, 0)]))
    m["events"] = [
        E("JiwaniTrawler", minute(25), release="raiders_west", chance=0.35,
          intel="PN STATION JIWANI: A fourth Meridian trawler sailed from our side of the bay "
                "at first light and is running east along the coast towards the anchorage. "
                "She was not in last night's count."),
        E("MonsoonSwell", minute(55), weather=dict(sea=3),
          intel="PAKISTAN MET (GWADAR): The north-east monsoon's first swell is reaching the "
                "roads. Sea state three within the half hour; small craft will be harder to "
                "hold on radar."),
    ]


def hangor(m):
    """MK03: a swell that deafens everyone's sonar for half an hour."""
    m["events"] = [
        E("Swell", minute(25), weather=dict(sea=4),
          intel="PAKISTAN MET (KARACHI): A north-easterly surge is crossing the Makran coast. "
                "Sea state four for the next half hour. Surface ships' hull sonar loses range "
                "in it; so does yours, and so does the noise you make."),
        E("SwellEases", minute(55), weather=dict(sea=3),
          intel="PAKISTAN MET (KARACHI): The surge has passed. Sea state three and falling."),
    ]


def port_qasim(m):
    """MK04: a late trawler from the south-west on some plays; lose a tanker
    and Masroor sends its quick reaction pair."""
    m["stations"]["late_raider"] = S(23.84, 66.46, "Late Meridian trawler", 45)
    m["units"].append(like(m, "raiders#1", "late_raider", name="Meridian Escort 54",
                           held="LateTrawler", route=[(24.3, 66.8, 0)]))
    m["stations"]["qra"] = S(24.88, 66.93, "Quick reaction pair, Masroor", 200, 3000)
    for n in (41, 42):
        m["units"].append(like(m, "strike#1", "qra", name=f"Masroor {n}",
                               held="QuickReaction", route=[(24.45, 66.85, 3000)]))
    m["events"] = [
        E("LateTrawler", minute(30), release="late_raider", chance=0.35,
          intel="MARITIME SECURITY AGENCY: Another Meridian trawler is coming up from the "
                "south-west at speed, well behind the others. She is on the convoy's track."),
        E("QuickReaction", destroyed("convoy"), release="qra",
          intel="PAF BASE MASROOR: We have your loss report. Masroor 41 and 42 are airborne with "
                "anti-ship loads and are yours, ten minutes out."),
        E("NorthEasterly", minute(60), weather=dict(sea=4),
          intel="PAKISTAN MET (KARACHI): The north-easterly is freshening off the delta. Sea "
                "state four by the time the convoy is at the anchorage."),
    ]


AUTHORED = {"MK01": fuel_road, "MK02": gwadar_roads, "MK03": hangor, "MK04": port_qasim}


def apply(missions):
    by = {m["code"]: m for m in missions if m["group"] != "dispatch"}
    for code, author in AUTHORED.items():
        author(by[code])


INTEL = dict(prefix="MK", rows=[
    ("Meridian Maritime Group", "*", "hidden", [("class", "MK03MotherNamed")]),
    ("Meridian Maritime Group", "civ_fv_okean_armed", "class", []),
    ("Meridian Maritime Group", "civ_fv_sidetrawler_armed", "class", []),
])
