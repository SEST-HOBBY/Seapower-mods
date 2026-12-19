"""Southern Reach: in-mission events, weather at the start and the
Situation screen's first-day picture (mission_events.py, campaign_intel.py;
the owner's 16 Dec 2026 ask, worked first in Southern Watch's
watch_events.py).

WEATHER - the weather thread's climate review of 16 Dec 2026
(/mnt/project-files/mno/weather/MISSION-WEATHER-REVIEW-20261216.md): the
Roaring Forties in December-January rain on about a third of hours, and
every overcast Southern Reach mission was dry. They now start in rain, and
in the missions below the weather moves: fronts that put the sea up, the
lulls between them, squalls over the Tasman and Bass Strait.

EVENTS - what else changes under the player:
  - a second strike flight off Liaoning on some plays (chance groups,
    reported only once the player's sensors find them), and a second
    dipping helicopter over Farncomb;
  - the people who have been seen leave: the replenishment ship off the
    command element, the research vessel from the network, the Ka-31 once
    its strike pair is gone, the third J-15 once two are down;
  - lose a ship of the Broken Supply Line and Invercargill sends Kiwi 07.

INTEL - the campaign's own opening names the fisheries and research
protection group (a frigate, two corvettes, an intelligence trawler) and
the carrier Liaoning coming in the new year: those start known by class.
The Russian submarine on the Macquarie Ridge is a rumour until Silent Track
names her; the Cook Strait boat until Cook Strait names her; the carrier's
air wing and escorts until The Gateway's imagery. Everything else is found
by the player's own sensors.
"""
from campaign_data import U, S
from mission_events import E, minute, area, destroyed, classified, detected, like

RAIN = ("SR02", "SR03", "SR04", "SR06", "SR07", "SR10", "SR11")
SAT_CARRIER = "SRSatCarrierGroup"

HOBART = "BUREAU (HOBART): "
ADELAIDE = "BUREAU (ADELAIDE): "
MELBOURNE = "BUREAU (MELBOURNE): "
SYDNEY = "BUREAU (SYDNEY): "
WELLINGTON = "METSERVICE (WELLINGTON): "


def squall(name, at, until, sender, *, sea=None, after=None, clouds=None, text, clears):
    """A squall or a front: weather on at `at`, off at `until`."""
    on = dict(rain=True, **({"sea": sea} if sea is not None else {}),
              **({"clouds": clouds} if clouds else {}))
    off = dict(rain=False, **({"sea": after} if after is not None else {}))
    return [E(name, minute(at), weather=on, intel=sender + text),
            E(name + "Passes", minute(until), weather=off, intel=sender + clears)]


def strike_pair(m, station, at, n, name):
    """A second J-15 pair off the carrier, the first flight's sisters."""
    m["stations"][station] = S(*at, "Second strike flight", 0, 25000)
    for i in range(2):
        m["units"].append(like(m, "red_air#1", station, name=f"Flying Shark {n + i}",
                               held=name))


def southern_departure(m):
    m["events"] = squall(
        "Squall", 20, 38, HOBART, sea=5, after=4,
        text="A squall line is crossing Storm Bay from the west. Rain and sea state five "
             "for a quarter of an hour; keep the convoy closed up.",
        clears="The squall has passed east. Sea state four.")


def silent_track(m):
    m["events"] = [
        E("Front", minute(30), weather=dict(sea=6),
          intel=WELLINGTON + "The front has reached the Macquarie Ridge. Sea state six behind it; "
                "the surface noise will hide you, and it will hide the Akula."),
        E("Clearance", minute(55), weather=dict(rain=False, clouds="Broken_3", sea=5),
          intel=WELLINGTON + "Clearing behind the front. Rain has stopped; sea state five."),
    ]


def search_datum(m):
    m["events"] = [
        E("RainClears", minute(30), weather=dict(rain=False, clouds="Broken_3"),
          intel=HOBART + "The rain is clearing from the west over the datum. Visibility "
                "improving for the next hour."),
    ]


def macquarie_passage(m):
    m["events"] = [
        E("Front", minute(40), weather=dict(sea=6),
          intel=HOBART + "The next front is through Macquarie. Sea state six; the service group "
                "should expect to break off alongside if the motion gets worse."),
    ]


def empty_horizon(m):
    m["events"] = [
        E("CloudBreaks", minute(25), weather=dict(clouds="Broken_2"),
          intel=HOBART + "The cloud is breaking over the command element's position. A window "
                "for the Triton's sensors for the next half hour."),
        E("OilerOpens", classified("group"),
          retreat=dict(units="oiler", to=[(-58.4, 146.3)], speed=3),
          intel="SENTRY 22: The replenishment ship has turned away south-west from the group "
                "at her best speed. She knows she has been seen."),
    ]


def broken_supply_line(m):
    m["stations"]["kiwi_relief"] = S(-50.3, 166.6, "Relief patrol from Invercargill", 200, 12000)
    m["units"].append(U("blue", "p-8-poseidon", "usn_p8", "kiwi_relief", squadron="Squadron6",
                        name="Kiwi 07", alt=12000, weapons="Tight", loadout="ASW",
                        held="KiwiRelief", route=[(-51.4, 165.3, 8000), (-51.2, 165.6, 8000)]))
    m["events"] = [
        E("Front", minute(40), weather=dict(sea=6),
          intel=WELLINGTON + "The south-westerly is rising behind the front. Sea state six "
                "within the half hour."),
        E("KiwiRelief", destroyed("coaster#2"), release="kiwi_relief",
          intel="RNZAF BASE INVERCARGILL: We have your loss report. Kiwi 07 is airborne with a "
                "full sonobuoy load and is yours, about twenty minutes out."),
    ]


def beneath_the_south(m):
    """SR07: Ghost Shark sowed a short line of passive buoys across VICTOR's
    first leg on her way south, and a boat crossing it is a cue, not a fix
    (design note: the listening line studied in Pacific 2027, built as
    MNO's own with MNO's own vehicle); a lull between fronts."""
    m["events"] = [
        E("BuoyLine", area("red_sub", (-57.76, 152.20), 3.0, side="red"),
          reveal=dict(units="red_sub", level="", seconds=90),
          intel="GHOST SHARK GS-02: Our buoy line on the tender's approach has a submarine "
                "crossing it, north-westbound. The bearing is on your plot for ninety seconds. "
                "A cue, not a fix: the Poseidon's field has to do the rest."),
        E("Lull", minute(40), weather=dict(rain=False, sea=5),
          intel=HOBART + "A lull between fronts. Rain easing and sea state five for about "
                "twenty minutes: the best sonar conditions you will get today."),
        E("LullEnds", minute(62), weather=dict(rain=True, sea=6),
          intel=HOBART + "The next front is on you. Rain and sea state six."),
    ]


def the_gateway(m):
    m["events"] = [
        E("NorthEasterly", minute(40), weather=dict(sea=4, clouds="Broken_2"),
          intel=WELLINGTON + "The north-easterly is freshening along the Canterbury coast. Sea "
                "state four by late afternoon."),
    ]


def cold_route(m):
    strike_pair(m, "red_air_two", (-51.3, 139.3), 14, "SecondStrike")
    m["events"] = [
        E("SecondStrike", minute(30), release="red_air_two", chance=0.35,
          intel="WEDGETAIL 05: A second J-15 pair is airborne off the carrier, low, on the "
                "first flight's track. Liaoning has launched again."),
        E("Front", minute(55), weather=dict(sea=6, rain=True),
          intel=ADELAIDE + "The front has reached the convoy. Rain and sea state six; the "
                "deck crews on Liaoning will be having a worse time than yours."),
    ]


def southern_line(m):
    m["events"] = [
        E("Clearance", minute(25), weather=dict(rain=False, clouds="Broken_3"),
          intel=HOBART + "A clearance behind the showers. Visibility out to the ice for about "
                "twenty minutes."),
        E("ShowersReturn", minute(45), weather=dict(rain=True, clouds="Overcast"),
          intel=HOBART + "Showers are back over the group from the west."),
    ]


def last_ship_south(m):
    m["events"] = [
        *squall("Squall", 30, 50, HOBART, sea=7, after=6,
                text="A squall line is coming through. Sea state seven for twenty minutes; "
                     "nobody is flying low in it.",
                clears="The squall has passed. Sea state six."),
        E("EyeWithdraws", destroyed("red_air", min_units=2),
          retreat=dict(units="red_helo", to=[(-56.4, 131.6, 9000)]),
          intel="ESCORT CIC: The Ka-31 has turned east for the carrier. With the strike pair "
                "gone there is nobody to give her picture to."),
    ]


def turning_north(m):
    m["events"] = [
        E("NetworkSplits", classified("network#1"),
          retreat=dict(units="network#6", to=[(-41.3, 153.8)], speed=3),
          intel="WEDGETAIL 05: The research vessel has broken from the group and is heading "
                "south-east alone. Whatever she was there for, she is done with it."),
    ]


def home_waters(m):
    m["events"] = squall(
        "Showers", 25, 45, WELLINGTON, clouds="Broken_3",
        text="Showers are crossing Foveaux Strait from the south-west. Rain and low cloud for "
             "twenty minutes.",
        clears="The showers have cleared to the east.")


def cook_strait(m):
    m["events"] = [
        E("Gale", minute(25), weather=dict(sea=5),
          intel=WELLINGTON + "Gale warning, Cook Strait: north-westerly rising to forty knots "
                "in the narrows. Sea state five within the half hour."),
        E("GaleEases", minute(50), weather=dict(sea=4),
          intel=WELLINGTON + "The north-westerly is easing in the strait. Sea state four."),
    ]


def chatham_watch(m):
    m["events"] = [
        E("Clearing", minute(35), weather=dict(clouds="Broken_2", sea=3),
          intel=WELLINGTON + "Clearing from the west over the Chatham Rise. Sea state three "
                "and falling."),
    ]


def tasman_crossing(m):
    m["events"] = [
        E("StrikeBreaksOff", destroyed("red_air", min_units=2),
          retreat=dict(units="red_air", to=[(-40.8, 161.0, 25000)]),
          intel="WEDGETAIL 05: The last of the strike flight has turned back for the carrier."),
        E("Showers", minute(45), weather=dict(rain=True),
          intel=SYDNEY + "Showers are crossing the Tasman from the west. Rain over both groups "
                "within the quarter hour."),
    ]


def under_the_tasman(m):
    m["stations"]["red_dip_two"] = S(-36.95, 160.3, "Second dipping helicopter", 0, 1500)
    m["units"].append(like(m, "red_dip#1", "red_dip_two", name="Z-9 dip two",
                           held="SecondDipper"))
    m["events"] = [
        E("SecondDipper", minute(20), release="red_dip_two", chance=0.35,
          intel="FARNCOMB SONAR: A second dipping sonar south of us, transmitting. The frigate "
                "has put up her other helicopter."),
        E("Rain", minute(30), weather=dict(rain=True),
          intel=SYDNEY + "Rain is spreading over the area from the north-west. It will cover "
                "your mast for the next hour."),
    ]


def bass_strait(m):
    m["events"] = squall(
        "Westerly", 30, 55, MELBOURNE, sea=4, after=3,
        text="The westerly is freshening through Bass Strait with showers. Sea state four "
             "over the platforms for the next half hour.",
        clears="The showers have cleared the strait. Sea state three.")


def great_australian_bight(m):
    m["events"] = [
        E("Front", minute(40), weather=dict(sea=5, rain=True),
          intel=ADELAIDE + "The front has reached the rendezvous. Rain and sea state five; the "
                "Yasen will be harder to hold and so will Collins."),
    ]


def southern_convoy(m):
    strike_pair(m, "red_air_two", (-40.85, 139.0), 55, "SecondWave")
    m["events"] = [
        E("SecondWave", minute(35), release="red_air_two", chance=0.35,
          intel="WEDGETAIL 05: A second J-15 pair is airborne off Liaoning and coming north "
                "low, on the first flight's track."),
        E("Front", minute(50), weather=dict(sea=6, rain=True),
          intel=ADELAIDE + "The front is through. Rain and sea state six over the convoy."),
    ]


def approaches(m):
    """TS11: the Type 052D has commanded the group since October, and the
    group fights through her: sink her and the strike in the air loses its
    direction and turns back for the carrier (design note: a force that
    dies with its command node, the pattern studied in Desert Storm, done
    here with a withdrawal rather than removing units). The group's
    commander commits a second strike early on some plays, and the 052D's
    classification tells the player he is the kind who does (the enemy
    commander's temperament studied in Pacific 2027). On Veteran a fourth
    pair joins the first strike. Showers over the approaches."""
    strike_pair(m, "red_air_two", (-40.55, 152.75), 65, "SecondStrike")
    m["stations"]["red_air_vet"] = S(-40.66, 152.60, "Strike flight, second section", 300,
                                     25000)
    for n in (67, 68):
        m["units"].append(like(m, "red_air#1", "red_air_vet", name=f"Flying Shark {n}",
                               difficulty=("Veteran",), enter=10))
    m["events"] = [
        E("CommanderNamed", classified("red_cv#2"),
          intel="DIO (CANBERRA): The Type 052D is the flagship that has carried the group's "
                "commander since October. His record off the east coast: he does not wait "
                "for the first strike to come home before he sends the next."),
        E("SecondStrike", minute(30), release="red_air_two", chance=0.5,
          intel="WEDGETAIL 05: A second J-15 pair off Liaoning, low, on the first flight's "
                "track. He has not waited."),
        E("FlagshipLost", destroyed("red_cv#2"),
          retreat=dict(units=["red_air", "red_air_vet"], to=[(-40.40, 152.30, 20000)]),
          intel="WEDGETAIL 05: The 052D is gone and the J-15s in the air have broken off, "
                "turning back for Liaoning. Nobody is directing the strike now."),
        E("VeteranSection", detected("red_air_vet"),
          intel="WEDGETAIL 05: Two more J-15s with the first flight, a second section. "
                "Liaoning has put up six, not four."),
        E("Showers", minute(40), weather=dict(rain=True, clouds="Broken_3"),
          intel=MELBOURNE + "Showers are moving up from the south over the approaches. Rain "
                "for the rest of the movement."),
    ]


def southern_cross(m):
    m["events"] = [
        E("Showers", minute(40), weather=dict(rain=True, sea=5),
          intel=HOBART + "A band of showers is crossing the convoy's track from the south-west. "
                "Sea state five in it."),
    ]


AUTHORED = {"SR01": southern_departure, "SR02": silent_track, "SR03": search_datum,
            "SR04": macquarie_passage, "SR05": empty_horizon, "SR06": broken_supply_line,
            "SR07": beneath_the_south, "SR08": the_gateway, "SR09": cold_route,
            "SR10": southern_line, "SR11": last_ship_south, "SR12": turning_north,
            "TS01": home_waters, "TS02": cook_strait, "TS03": chatham_watch,
            "TS04": tasman_crossing, "TS05": under_the_tasman, "TS06": bass_strait,
            "TS08": great_australian_bight, "TS09": southern_convoy, "TS11": approaches,
            "TS12": southern_cross}


def apply(missions):
    by = {m["code"]: m for m in missions if m["group"] != "dispatch"}
    for code in RAIN:
        by[code]["precip"] = ("Rain",)
    for code, author in AUTHORED.items():
        author(by[code])
    by["SR08"].setdefault("events", []).append(
        E("CarrierImagery", minute(12), sets=SAT_CARRIER,
          intel="DIO (CANBERRA): Imagery of Liaoning alongside at her southern anchorage: "
                "J-15s and J-15Ds on deck, Ka-31 and Z-18F helicopters, a Type 052D and a "
                "Type 901 replenishment ship in company. The Situation board will carry the "
                "group from now on."))


INTEL = dict(prefix="SR", rows=[
    ("PLAN", "*", "hidden", []),
    ("PLAN", "plan_type_054a_p5", "class", []),
    ("PLAN", "plan_type_056a", "class", []),
    ("PLAN", "plan_cv16_liaoning", "class", []),
    *[("PLAN", uid, "hidden", [("class", SAT_CARRIER)]) for uid in (
        "plan_j-15", "plan_j-15d", "plan_ka-31", "plan_z-18f", "plan_z-20f",
        "plan_type_052d_p3", "plan_aor_type901")],
    ("PLAN", "plan_ss_type_039c", "hidden", [("class", "TS02SubNamed")]),
    ("Russia", "*", "hidden", []),
    ("Russia", "wp_agi_okean", "class", []),
    ("Russia", "wp_ssn_akula", "hidden", [("class", "SR02BoatNamed")]),
])
