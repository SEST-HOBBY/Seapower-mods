"""Sulu Line: in-mission events and the Situation screen's first-day
picture (mission_events.py, campaign_intel.py; the owner's 16 Dec 2026
ask, worked first in Southern Watch's watch_events.py).

EVENTS - October and November in the Sulu Sea are the last of the wet
season with the north-east monsoon setting in (the weather thread's climate
review of 16 Dec 2026): showers and squalls that come and go, afternoon
thunderstorms over the islands, and by late November a monsoon surge.
What else changes:
  - Meridian sometimes has one more boat out than the brief counts (chance
    groups, reported only once the player's sensors find them);
  - the people watching for Meridian leave once they are seen (the Chinese
    trawler on the island road, the intelligence ship off Ayungin, the
    smugglers' helicopters);
  - the Marines on Jolo give the gun line the ridge once it is close;
  - lose a ship of the Balabac convoy and Naval Forces West sends a
    corvette.

INTEL - the campaign's opening: the Meridian network is arming the Sulu
coast (its Peykaap missile boats are known by class) and Chinese ships are
pushing on the shoals (the Qiongsha-class transports by class). The rest is
found: the network's shore kit when The Drone Yard is struck, its
Panama-flagged hulls and the smugglers' craft when the
Night Market's narco-sub and The Okean are taken, and the PLAN group in the
Balabac Strait by the player's own sensors.
"""
from campaign_data import U, S
from mission_events import E, minute, area, destroyed, classified, detected, like

PAGASA = "PAGASA (PUERTO PRINCESA): "


def island_road(m):
    """SL01: a third boat on some plays, a squall over the lane, and the
    Chinese trawler leaves once the boats are gone."""
    m["stations"]["raiders_two"] = S(8.6, 119.25, "Third Meridian boat", 300)
    m["units"].append(like(m, "raiders#1", "raiders_two", name="Meridian Escort 13",
                           held="ThirdBoat"))
    m["events"] = [
        E("ThirdBoat", classified("raiders#1"), release="raiders_two", chance=0.4,
          intel="NAVFORWEST: A third fast craft is coming up from the south-east behind the "
                "first two, same hull. Cagayancillo's radar held her for ten minutes before "
                "she went under its horizon."),
        E("Squall", minute(45), weather=dict(rain=True, clouds="Broken_2", sea=4),
          intel=PAGASA + "A squall line is crossing the lane from the south-west. Heavy rain "
                "and sea state four for about twenty minutes."),
        E("SquallPasses", minute(68), weather=dict(rain=False, clouds="Scattered_1", sea=3),
          intel=PAGASA + "The squall has passed east of the lane."),
        E("TrawlerLeaves", destroyed("raiders", min_units=2),
          retreat=dict(units="trawler", to=[(9.6, 117.9)], speed=3),
          intel="SCREEN: The Chinese trawler has hauled in and is heading north-west for the "
                "Spratlys. Whoever she was watching for has stopped answering."),
    ]


def night_market(m):
    """SL01A: night showers over the Tawi-Tawi channels; the charter
    helicopter runs for Sabah once it is classified."""
    m["events"] = [
        E("Showers", minute(35), weather=dict(rain=True, clouds="Broken_2"),
          intel="PAGASA (ZAMBOANGA): Showers are drifting over the channels from the south. "
                "Low cloud and rain for the next half hour."),
        E("ShowersPass", minute(65), weather=dict(rain=False, clouds="Scattered_1"),
          intel="PAGASA (ZAMBOANGA): The showers have cleared to the north."),
        E("SpotterRuns", classified("eye"),
          retreat=dict(units="eye", to=[(5.2, 119.35, 1500), (4.55, 118.75, 1500)]),
          intel="TAWI 21: The charter helicopter has seen us. She is turning south-west for "
                "Sabah at low level."),
    ]


def fire_mission_jolo(m):
    """SL02: a second Meridian boat on some plays; the Marines' observers
    give the gun line the ridge; an afternoon thunderstorm over Jolo."""
    m["stations"]["raider_two"] = S(7.10, 121.55, "Second Meridian boat", 200)
    m["units"].append(like(m, "raider#1", "raider_two", name="Meridian Escort 19",
                           held="SecondBoat"))
    m["events"] = [
        E("SecondBoat", minute(30), release="raider_two", chance=0.35,
          intel="NAVFORWESTMIN: A second fast craft is coming down from the north, clear of the "
                "Zamboanga coast and running south-west for the gun line. Same hull as the "
                "Basilan boat."),
        E("Observers", area("gunline", (6.05, 121.0), 14),
          reveal=dict(units="ridge", level="Classify", seconds=600),
          intel="MARINE BATTALION LANDING TEAM: Our observers on the Patikul ridge have the "
                "rails, the gun trucks and the Sosna. Positions are on your plot for ten "
                "minutes; they will move after your first rounds."),
        E("Thunderstorm", minute(85), weather=dict(rain=True, storm=True, clouds="Broken_3"),
          intel=PAGASA.replace("PUERTO PRINCESA", "JOLO") + "Thunderstorms have built over "
                "the island. Heavy rain and lightning on the ridge for the rest of the "
                "morning."),
    ]


def ayungin(m):
    """SL03: a shower line over the shoal; the intelligence ship opens once
    she has been classified."""
    m["events"] = [
        E("ShowerLine", minute(40), weather=dict(rain=True, clouds="Broken"),
          intel=PAGASA + "A line of showers is crossing the shoal from the west. Visibility "
                "down to a mile in rain for about twenty minutes."),
        E("ShowersPass", minute(62), weather=dict(rain=False, clouds="Scattered_1"),
          intel=PAGASA + "The showers have passed. Visibility good."),
        E("WatcherOpens", classified("frigate"),
          retreat=dict(units="frigate", to=[(10.45, 115.7)], speed=3),
          intel="ESCORT CIC: The intelligence ship to the north has turned away north-west. "
                "She has what she came for."),
    ]


def the_okean(m):
    """SL03A: night showers; the shuttle helicopter runs once classified."""
    m["events"] = [
        E("Showers", minute(40), weather=dict(rain=True, clouds="Broken_3"),
          intel="PAGASA (ZAMBOANGA): Showers moving north over the Sibutu Passage. Rain and "
                "low cloud for half an hour."),
        E("ShowersPass", minute(72), weather=dict(rain=False, clouds="Broken_2"),
          intel="PAGASA (ZAMBOANGA): The showers have cleared the passage."),
        E("ShuttleRuns", classified("shuttle"),
          retreat=dict(units="shuttle", to=[(4.6, 118.95, 500), (4.4, 118.55, 500)]),
          intel="TAWI 22: The Bell has seen us. She is running south-west for Sabah, low."),
    ]


def service_at_sea(m):
    """SL04: the campaign's peak - Meridian throws what it has left at the
    rendezvous, in waves from the south-east, and pulls at the screen with
    decoys from the west (design note: the counterattack-on-the-convoy
    pacing studied in Desert Storm and the difficulty-scaled raid studied in
    Pacific 2027, rebuilt as MNO's own; see the Claude Doc "Desert
    Storm-style missions for MNO").

    The waves: the morning's three boats (placed); a fourth on some plays
    (chance); two from Meridian's reserve, sailed once the first attack has
    lost two boats (a response, so a player who stays alongside and fights
    meets it during the hold); and on Veteran two more boats far out to the
    south-east from the first minute, the slowest wave, announced only when
    the player's sensors find them. The decoys are two smugglers' fast boats
    running in from the Palawan side at forty knots: unknown, fast and
    closing from the quarter nobody is watching, until someone puts a class
    on them. Then they break off, and the report says where the attack
    really is. A squall crosses the rendezvous mid-morning."""
    m["stations"]["raiders_two"] = S(8.0, 119.5, "Fourth Meridian boat", 320)
    m["units"].append(like(m, "raiders#1", "raiders_two", name="Meridian Escort 20",
                           held="FourthBoat"))
    # The reserve: two more of the same hulls, 50 NM south-east.
    m["stations"]["reserve"] = S(8.05, 119.70, "Meridian reserve", 320)
    for n, aim in ((23, (8.78, 119.24, 0)), (24, (8.72, 119.28, 0))):
        m["units"].append(like(m, "raiders#1", "reserve", name=f"Meridian Escort {n}",
                               held="Reserve", route=[aim]))
    # Veteran only: two more, far out from the first minute.
    m["stations"]["far_wave"] = S(7.75, 120.05, "Meridian far wave", 315)
    for n, aim in ((25, (8.76, 119.22, 0)), (26, (8.69, 119.26, 0))):
        m["units"].append(like(m, "raiders#1", "far_wave", name=f"Meridian Escort {n}",
                               difficulty=("Veteran",), route=[aim]))
    # The decoys: smugglers' boats, unarmed, from the west.
    m["stations"]["decoys"] = S(8.90, 118.62, "Fast contacts west", 100)
    for n in (1, 2):
        m["units"].append(U("red", "red-storm-arsenal", "_narco_speedboat", "decoys",
                            name=f"Fast boat {n}", nation="Panama", weapons="Hold",
                            held="Decoys", route=[(8.74, 119.04, 0)], telegraph=5))
    m["events"] = [
        E("Decoys", minute(15), release="decoys"),
        E("DecoysNamed", classified("decoys"),
          retreat=dict(units="decoys", to=[(8.95, 118.45), (9.10, 118.20)], speed=5),
          intel="NAVFORWEST: The fast contacts to the west are smugglers' speedboats, unarmed. "
                "They were sent to pull your screen. The attack is from the south-east."),
        E("FourthBoat", minute(25), release="raiders_two", chance=0.35,
          intel="NAVFORWEST: A fourth fast craft is coming north out of the Cagayan de Tawi-"
                "Tawi side, behind the others. Same hull. She was not in the morning count."),
        E("Reserve", destroyed("raiders", 2), release="reserve",
          intel="NAVFORWEST: Cagayancillo has sailed its reserve. Two more fast craft, same "
                "hull, fifty miles south-east of the rendezvous and coming at it."),
        E("FarWave", detected("far_wave"),
          intel="NAVFORWEST: Two more fast craft far out to the south-east, on the same "
                "track as the others. Meridian is putting everything it has into this."),
        E("Squall", minute(50), weather=dict(rain=True, clouds="Broken_2", sea=3),
          intel=PAGASA + "A squall is moving over the rendezvous from the south-west. Rain and "
                "sea state three; keep the stores lines short."),
        E("SquallPasses", minute(80), weather=dict(rain=False, clouds="Scattered_1", sea=2),
          intel=PAGASA + "The squall has passed. Sea state two."),
    ]


def celebes_gate(m):
    """SL05: a second escort on some plays, and a squall over the gate."""
    m["stations"]["escort_two"] = S(5.42, 122.34, "Second Meridian boat", 60)
    m["units"].append(like(m, "escort#1", "escort_two", name="Meridian Escort 21",
                           held="SecondEscort"))
    m["events"] = [
        E("SecondEscort", minute(20), release="escort_two", chance=0.35,
          intel="NAVFORWESTMIN: A second fast craft has joined from the south-west, on the "
                "coaster's quarter. Same hull as her escort."),
        E("Squall", minute(35), weather=dict(rain=True, clouds="Broken_2", sea=4),
          intel="PAGASA (ZAMBOANGA): A squall is crossing the Basilan Strait approaches. Rain "
                "and sea state four for twenty minutes."),
        E("SquallPasses", minute(58), weather=dict(rain=False, clouds="Scattered_1", sea=3),
          intel="PAGASA (ZAMBOANGA): The squall has cleared. Visibility good."),
    ]


def drone_yard(m):
    """SL05A: showers over Mapun through the strike."""
    m["events"] = [
        E("Showers", minute(35), weather=dict(rain=True, clouds="Broken_3"),
          intel="PAGASA (PUERTO PRINCESA): Showers are building over Mapun. Cloud base down "
                "to three thousand feet over the yard for the next half hour."),
        E("ShowersPass", minute(62), weather=dict(rain=False, clouds="Scattered_2"),
          intel="PAGASA (PUERTO PRINCESA): The showers over Mapun have cleared."),
    ]


def aborlan_battery(m):
    """SL06: the radar is the battery's eyes - destroy it and the guns and
    launchers go blind (design note: a site that dies with its radar, the
    pattern studied in Desert Storm, done here with the stock sensor switch
    instead of removing units, so the launchers are still there to be
    destroyed and the objective still counts them). The battery's picture
    is also the Meridian boats' long-range track, so a dead radar shortens
    their reach to their own radar horizon. On Veteran two more boats come
    up from the south-east from the first minute; a Meridian boat on some
    plays, and the late-morning storm over Palawan."""
    m["stations"]["raider"] = S(8.35, 118.75, "Meridian boat", 340)
    m["units"].append(U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "raider",
                        name="Meridian Escort 22", nation="Panama", held="RaiderBoat",
                        route=[(8.95, 118.55, 0)], telegraph=4))
    m["stations"]["pair"] = S(8.05, 119.05, "Meridian pair", 330)
    for n, aim in ((27, (8.95, 118.64, 0)), (28, (8.92, 118.68, 0))):
        m["units"].append(U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "pair",
                            name=f"Meridian Escort {n}", nation="Panama",
                            difficulty=("Veteran",), route=[aim], telegraph=3))
    m["events"] = [
        E("RadarDown", destroyed("battery#3"),
          sensors=dict(units=["battery#1", "battery#2", "battery#4", "battery#5"], on=False),
          intel="NAVFORWEST: The battery's fire-control radar is off the air. With it went "
                "the guns' laying and the launchers' track: the battery is blind. It still has "
                "its missiles. Finish it."),
        E("PairSeen", detected("pair"),
          intel="NAVFORWEST: Two fast craft coming up from the south-east for the anchorage, "
                "Peykaap hulls. If the battery's radar is still up they will have its track "
                "on the convoy."),
        E("RaiderBoat", minute(25), release="raider", chance=0.35,
          intel="NAVFORWEST: A fast craft is running north out of the open Sulu Sea towards the "
                "convoy anchorage. Same hull as the boats on the island road."),
        E("Thunderstorm", minute(75), weather=dict(rain=True, storm=True, clouds="Broken_3"),
          intel=PAGASA + "Thunderstorms have built over the Aborlan hills and are moving out "
                "over the bay. Heavy rain and lightning until past noon."),
    ]


def balabac_strait(m):
    """SL07: a second JH-7A flight on some plays, the monsoon surge, and a
    corvette from Naval Forces West when the convoy loses a ship."""
    m["stations"]["red_air_two"] = S(10.15, 115.05, "Second strike flight", 120, 6000)
    for n in (33, 34):
        m["units"].append(like(m, "red_air#1", "red_air_two", name=f"Strike {n}",
                               held="SecondFlight"))
    m["stations"]["relief"] = S(8.25, 117.78, "Relief corvette", 220)
    m["units"].append(U("blue", "philippines-luzon-line", "phl_fs_pohang", "relief",
                        name="BRP Conrado Yap", held="Relief",
                        route=[(8.03, 117.6, 0)], telegraph=4))
    m["events"] = [
        E("SecondFlight", minute(40), release="red_air_two", chance=0.4,
          intel="NAVFORWEST: A second JH-7A pair is inbound from the north-west on the first "
                "pair's track, low. The regiment has committed more than one flight."),
        E("Surge", minute(60), weather=dict(sea=4, rain=True),
          intel=PAGASA + "The north-east monsoon is surging through the strait. Sea state "
                "four with rain squalls; the 056As will be wet and so will you."),
        E("SurgeEases", minute(95), weather=dict(rain=False),
          intel=PAGASA + "The rain has cleared the strait. The sea stays up."),
        E("Relief", destroyed("convoy"), release="relief",
          intel="NAVFORWEST: We have your loss report. BRP Conrado Yap is clear of Brooke's "
                "Point and coming south to the anchorage at her best speed."),
    ]


AUTHORED = {"SL01": island_road, "SL01A": night_market, "SL02": fire_mission_jolo,
            "SL03": ayungin, "SL03A": the_okean, "SL04": service_at_sea,
            "SL05": celebes_gate, "SL05A": drone_yard, "SL06": aborlan_battery,
            "SL07": balabac_strait}


def apply(missions):
    by = {m["code"]: m for m in missions if m["group"] != "dispatch"}
    for code, author in AUTHORED.items():
        author(by[code])


INTEL = dict(prefix="SL", rows=[
    ("PLAN", "*", "hidden", []),
    ("PLAN", "plan_ap_qiongsha", "class", []),
    ("Panama", "*", "hidden", [("class", "SLOkeanTaken")]),
    ("Panama", "ir_ptg_peykaap_3", "class", []),
    ("Meridian Maritime Group", "*", "hidden", [("class", "SLYardStruck")]),
    ("Pirates", "*", "hidden", [("class", "SLNarcoTaken")]),
])
