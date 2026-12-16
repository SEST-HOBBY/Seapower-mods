"""Red Line: in-mission events, weather at the start and the Situation
screen's first-day picture (mission_events.py, campaign_intel.py; the
owner's 16 Dec 2026 ask, worked first in Southern Watch's watch_events.py).

WEATHER - the weather thread's climate review of 16 Dec 2026: Banda and
Ceram in November rain on about a third of hours under light winds, so the
weather that moves in the northern missions is a passing squall; Routes
They Can See (broken cloud) and Under the Convergence (overcast) start in
rain. In the Southern Ocean the fronts come through.

EVENTS - the hostile craft are sometimes one more than the group staff
counted (chance groups, reported only once the task group's sensors find
them); Under the Convergence's barrier patrol hands over to a relief from
the north while Hull 419 is under it. The Other Picture is left as it is:
its intercept is paced to two fighters and two ways out (a kill, or the
F-35s spent and gone), and a second pair would be neither.

INTEL - a PLAN commander's view. The Royal Australian Navy and Air Force
the task group has watched all year are known by class; the Japanese and
New Zealand detachments and the Panama-flagged hostile shooters are
unknown until the player's sensors classify them.
"""
from campaign_data import S
from mission_events import E, minute, like

RAIN = ("RL02", "RL05")
MET = "GROUP METEOROLOGIST: "


def trailing_contact(m):
    """RL01: a third missile craft on some plays; a squall over the group."""
    m["stations"]["raider_se"] = S(1.15, 127.12, "South-eastern missile craft", 320)
    m["units"].append(like(m, "raider_e#1", "raider_se", held="ThirdCraft"))
    m["events"] = [
        E("ThirdCraft", minute(12), release="raider_se", chance=0.35,
          intel="GROUP STAFF: A third fast craft is closing from the south-east, low and at "
                "speed. Same hull as the other two. Treat her as hostile until she is "
                "classified."),
        E("Squall", minute(18), weather=dict(rain=True, clouds="Broken_2"),
          intel=MET + "A squall is crossing the group from the east. Rain for ten minutes; "
                "small craft will be hard to hold on radar in it."),
        E("SquallPasses", minute(29), weather=dict(rain=False, clouds="Scattered_1"),
          intel=MET + "The squall has passed west of the group."),
    ]


def datum(m):
    """RLO1: showers over the datum."""
    m["events"] = [
        E("Showers", minute(15), weather=dict(rain=True, clouds="Broken_2"),
          intel=MET + "Showers are building over the datum. Rain and low cloud for a quarter "
                "of an hour; keep the aircraft above the cloud base."),
        E("ShowersPass", minute(32), weather=dict(rain=False, clouds="Scattered_2"),
          intel=MET + "The showers have cleared the datum."),
    ]


def routes_they_can_see(m):
    """RL02: a second hostile craft on some plays; the rain eases."""
    m["stations"]["raider_two"] = S(-0.1, 135.8, "Second hostile craft", 200)
    m["units"].append(like(m, "raider#1", "raider_two", held="SecondCraft"))
    m["events"] = [
        E("SecondCraft", minute(15), release="raider_two", chance=0.35,
          intel="GROUP STAFF: A second fast craft is shadowing from the north-west, behind the "
                "first. Same hull. She has not closed; the tanker's route is known to more "
                "than one boat."),
        E("RainEases", minute(32), weather=dict(rain=False),
          intel=MET + "The rain has eased. Cloud stays broken."),
    ]


def pilot_in_the_water(m):
    """RLC1: the swell builds while the pilot is in the water."""
    m["events"] = [
        E("SwellBuilds", minute(15), weather=dict(sea=3),
          intel=MET + "The swell is building from the south-east. Sea state three within ten "
                "minutes; the recovery will be harder the longer it waits."),
    ]


def the_order_to_withdraw(m):
    """RL04: on some plays a second Q-ship."""
    m["stations"]["qship_two"] = S(-4.82, 128.45, "Second Q-ship", 30)
    m["units"].append(like(m, "qship#1", "qship_two", held="SecondQship"))
    m["events"] = [
        E("SecondQship", minute(15), release="qship_two", chance=0.35,
          intel="GROUP STAFF: Another trawler is closing from the south-west with no nets out "
                "and no lights. Same hull as the one ahead of Liaoning."),
    ]


def under_the_convergence(m):
    """RL05: a front through the passage; the barrier patrol hands over."""
    m["stations"]["barrier_relief"] = S(-46.6, 139.5, "Relief barrier patrol", 180, 15000)
    m["units"].append(like(m, "red_air#1", "barrier_relief", held="PatrolRelieved"))
    m["events"] = [
        E("Front", minute(28), weather=dict(sea=6),
          intel=MET + "The front is through. Sea state six; the noise on the surface will "
                "cover you, and it will cover anything else down there too."),
        E("PatrolRelieved", minute(35), release="barrier_relief",
          retreat=dict(units="red_air", to=[(-44.8, 140.6, 15000)]),
          intel="BOAT CONTROL: The P-8 on the barrier is handing over to a relief from the "
                "north and turning for home. The relief has a full sonobuoy load."),
        E("FrontEases", minute(50), weather=dict(sea=5),
          intel=MET + "The sea is going down behind the front. Sea state five."),
    ]


def the_quiet_side(m):
    """RL06: a squall over the rendezvous."""
    m["events"] = [
        E("Squall", minute(20), weather=dict(rain=True),
          intel=MET + "A squall is coming through from the south-west. Rain for a quarter of "
                "an hour."),
        E("SquallPasses", minute(35), weather=dict(rain=False),
          intel=MET + "The squall has passed."),
    ]


AUTHORED = {"RL01": trailing_contact, "RLO1": datum, "RL02": routes_they_can_see,
            "RLC1": pilot_in_the_water,
            "RL04": the_order_to_withdraw, "RL05": under_the_convergence,
            "RL06": the_quiet_side}


def apply(missions):
    by = {m["code"]: m for m in missions if m["group"] != "dispatch"}
    for code in RAIN:
        by[code]["precip"] = ("Rain",)
    for code, author in AUTHORED.items():
        author(by[code])


INTEL = dict(prefix="RL", rows=[
    ("RAN", "*", "class", []),
    ("JMSDF", "*", "hidden", []),
    ("RNZN", "*", "hidden", []),
    ("Panama", "*", "hidden", []),
])
