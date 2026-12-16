"""Southern Reach: weather at the start, in-mission reports, and the
Situation screen's first-day picture (mission_events.py, campaign_intel.py;
the owner's 16 Dec 2026 ask, worked first in Southern Watch's
watch_events.py).

WEATHER - the weather thread's climate review of 16 Dec 2026
(/mnt/project-files/mno/weather/MISSION-WEATHER-REVIEW-20261216.md): the
Roaring Forties in December-January rain on about a third of hours, and
every overcast Southern Reach mission was dry. They now start in rain.

INTEL - the campaign's own opening names the fisheries and research
protection group (a frigate, two corvettes, an intelligence trawler) and
the carrier Liaoning coming in the new year: those start known by class.
The Russian submarine on the Macquarie Ridge is a rumour until Silent Track
names her; the Cook Strait boat until Cook Strait names her; the carrier's
air wing and escorts until The Gateway's imagery. Everything else is found
by the player's own sensors.
"""
from mission_events import E, minute

RAIN = ("SR02", "SR03", "SR04", "SR06", "SR07", "SR10", "SR11")
SAT_CARRIER = "SRSatCarrierGroup"


def apply(missions):
    by = {m["code"]: m for m in missions if m["group"] != "dispatch"}
    for code in RAIN:
        by[code]["precip"] = ("Rain",)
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
