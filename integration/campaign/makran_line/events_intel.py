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
from campaign_data import S, U
from mission_events import E, minute, destroyed, classified, detected, like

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
    """MK02: the armed freighter slips her cable and runs once she is named;
    a merchant or dhow hit in the roads is a red line Port Qasim answers
    (design note: the red line studied in Pacific 2027 - crossing it sets a
    variable and a later mission brings a heavier response with a warning -
    built as MNO's own); on Veteran a fifth trawler from the south-west from
    the first minute; on some plays a fourth trawler from the Jiwani side;
    the monsoon's first swell reaches the anchorage."""
    m["stations"]["raiders_west"] = S(24.86, 61.74, "Trawler from Jiwani", 90)
    m["units"].append(like(m, "raiders#3", "raiders_west", name="Meridian Escort 34",
                           held="JiwaniTrawler", route=[(24.92, 62.15, 0)]))
    m["stations"]["raiders_far"] = S(24.45, 61.88, "Trawler far south-west", 45)
    m["units"].append(like(m, "raiders#1", "raiders_far", name="Meridian Escort 35",
                           difficulty=("Veteran",), route=[(24.96, 62.26, 0)]))
    m["events"] = [
        E("FreighterRuns", classified("launcher"),
          retreat=dict(units="launcher", to=[(24.90, 61.95), (24.84, 61.70)], speed=5),
          intel="PN STATION GWADAR: SEA VENTURE has slipped her cable and is under way, "
                "running west along the coast at her best speed. She knows she has been "
                "named."),
        E("RedLine", destroyed(["merchants", "dhows"]), sets="MKRoadsRedLine",
          intel="FLEET OPERATIONS: A ship that was what she said she was has been hit in the "
                "roads. Meridian's radio stations will have it on air within the hour, and its "
                "recruiters on the coast will not be short of crews."),
        E("JiwaniTrawler", minute(25), release="raiders_west", chance=0.35,
          intel="PN STATION JIWANI: A fourth Meridian trawler sailed from our side of the bay "
                "at first light and is running east along the coast towards the anchorage. "
                "She was not in last night's count."),
        E("FarTrawler", detected("raiders_far"),
          intel="PN STATION JIWANI: Another trawler further out to the south-west, on the same "
                "course as the first three. Meridian has put more boats into this than the "
                "night's count."),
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
    """MK04: Meridian's picket trawler among the fishing dhows passes the convoy's
    position to the boats until someone puts a class on her; if a ship that
    was what she said she was was hit at Gwadar (MKRoadsRedLine), one more
    armed boat comes out of the creeks east of Port Qasim, at the end of the
    convoy's run, and fleet intelligence says so at the start (the red line's
    heavier response and warning); a late trawler from the south-west on
    some plays; lose a tanker and Masroor sends its quick reaction pair."""
    m["stations"]["late_raider"] = S(23.84, 66.46, "Late Meridian trawler", 45)
    m["units"].append(like(m, "raiders#1", "late_raider", name="Meridian Escort 54",
                           held="LateTrawler", route=[(24.3, 66.8, 0)]))
    m["stations"]["qra"] = S(24.88, 66.93, "Quick reaction pair, Masroor", 200, 3000)
    for n in (41, 42):
        m["units"].append(like(m, "strike#1", "qra", name=f"Masroor {n}",
                               held="QuickReaction", route=[(24.45, 66.85, 3000)]))
    # The picket: a Meridian trawler among the fishing dhows, guns covered
    # (the Fuel Road's Al-Noor 7 shape; Meridian sails armed hulls only).
    m["stations"]["picket"] = S(24.43, 66.92, "Trawler among the fishing dhows", 250)
    m["units"].append(U("red", "armed-merchantmen", "civ_fv_sidetrawler_armed", "picket",
                        name="Trawler Sea Lark", nation="Meridian", weapons="Hold",
                        route=[(24.38, 66.88, 0)], telegraph=2))
    # The red line's answer: there only if Gwadar's roads saw a merchant hit.
    # One boat: with the picket, the late trawler and the three raiders it
    # is the sixth an escort mission may field.
    m["stations"]["creeks"] = S(24.47, 67.16, "Boat from the creeks", 300)
    m["units"].append(like(m, "raiders#3", "creeks", name="Meridian Escort 55",
                           spawn_if=("MKRoadsRedLine", "IsTrue"), route=[(24.56, 67.02, 0)]))
    m.setdefault("reveal_if", []).append(dict(
        variable="MKRoadsRedLine", units=["creeks"], level="", time=120,
        intel=(
            "FLEET INTELLIGENCE: Since the Gwadar roads Meridian has had crews to spare. "
            "Another armed boat came out of the creeks east of Port Qasim at 0400, at the end "
            "of the convoy's run. This is where the coastguard last had her.")))
    m["events"] = [
        E("PicketQuiet", classified("picket"),
          sensors=dict(units="picket", on=False),
          retreat=dict(units="picket", to=[(24.30, 67.14)], speed=3),
          intel="CONVOY COMMODORE: The trawler SEA LARK has been calling our course and speed on "
                "the fishermen's channel since we weighed. Now she knows she has been made she "
                "has gone quiet and is making for the delta."),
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


# The mission dicts live in the mkNN modules, which stay imported when the
# package itself is imported again (the build tests do that): author each
# dict once, or a second import would add every unit, reveal and event twice.
_AUTHORED_DICTS = []


def apply(missions):
    by = {m["code"]: m for m in missions if m["group"] != "dispatch"}
    for code, author in AUTHORED.items():
        if any(done is by[code] for done in _AUTHORED_DICTS):
            continue
        author(by[code])
        _AUTHORED_DICTS.append(by[code])


INTEL = dict(prefix="MK", rows=[
    ("Meridian Maritime Group", "*", "hidden", [("class", "MK03MotherNamed")]),
    ("Meridian Maritime Group", "civ_fv_okean_armed", "class", []),
    ("Meridian Maritime Group", "civ_fv_sidetrawler_armed", "class", []),
])
