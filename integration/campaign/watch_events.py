"""Southern Watch: in-mission events and the campaign's intelligence picture.

The owner, 16 Dec 2026: "can we add more complexity to missions in terms of
events and in mission changes / reinforcements. also it seems unrealistic to
know the full enemy picture at the start of the campaign. maybe recon
mission or just progress unlocks clearer picture after intel from sat etc".

EVENTS (mission_events.py) - each answers something the player does or
lets the weather move:
  - weather that comes and goes (the Bureau's forecasts, sea state that
    costs the ASW screen its range);
  - second groups that sail on some plays and not on others (chance): a
    group that did not sail is never announced, so the brief stays true;
  - groups that break off when the player takes away what they depend on
    (the Foxhounds' support, the Flankers' targeting aircraft, the carrier
    group without Fujian);
  - help that comes when the player is losing (a relief Poseidon after the
    first merchant is lost);
  - intelligence reports that set a campaign variable, which the Situation
    screen reads between missions.

INTEL (campaign_intel.py) - the Situation screen on the first morning
knows the Meridian boats by class (White Water's brief names them) and
nothing else. The board fills from the player's own sensors (every enemy
entry classified in a mission is known from then on), from the reports
the events above send, and from what earlier operations found (Torres
Light's bridge record, the receiver Paper Trail names).

Nothing here changes a victory, an objective or a fatal loss: a held group
feeds events only (mission_events.check refuses anything else), and a
retreat moves a group that no result counts.
"""
from mission_events import E, minute, area, destroyed, classified, detected

# Variables the reports below set. The Situation screen reads them
# (INTEL); no mission branches on them.
SAT_FIELD = "SWSatEnclaveField"
SAT_CARRIERS = "SWSatCarrierGroup"
RUSSIAN_DETACHMENT = "SWIntelRussianDetachment"


def white_water(m, U, S):
    """SW01: a squall over the lane, and a second boat once the first is unmasked."""
    m["stations"]["second_boat"] = S(-10.02, 132.6, "North-eastern fast craft", 225)
    m["units"].append(U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "second_boat",
                        name="Meridian Escort 9", held="SecondBoat",
                        route=[(-10.15, 132.25, 0)], telegraph=4))
    m["events"] = [
        E("Squall", minute(18), weather=dict(rain=True, clouds="Broken_2", sea=3),
          intel="BUREAU (DARWIN): A squall line is crossing the lane on the south-easterly. "
                "Rain, cloud down to two thousand feet and sea state three for the next "
                "quarter hour. Small craft will be harder to hold on radar."),
        E("SquallClears", minute(34), weather=dict(rain=False, clouds="Scattered_1", sea=2),
          intel="BUREAU (DARWIN): The squall has passed west of the lane. Visibility improving."),
        E("SecondBoat", classified("meridian#1"), release="second_boat", chance=0.4,
          intel="SENTRY 04: A second fast craft is running in from the north-east of the "
                "lane at speed. Same hull form as Meridian Escort 7. Treat her as armed "
                "until you have her classified."),
    ]


def steel_highway(m, U, S):
    """SW02: the trade wind freshens over the ASW screen; lose a ship and
    Jackson Field sends a second Poseidon."""
    m["stations"]["relief"] = S(-9.6, 146.6, "Relief patrol from Jackson Field", 250, 8000)
    m["units"].append(U("blue", "p-8-poseidon", "usn_p8", "relief", squadron="Squadron3",
                        name="Bluefin 22", held="ReliefPatrol", alt=8000,
                        route=[(-10.15, 145.2, 6000), (-10.3, 144.8, 6000)]))
    m["events"] = [
        E("TradeWind", minute(35), weather=dict(sea=4, rain=True),
          intel="BUREAU (PORT MORESBY): The south-easterly is freshening across the Gulf. "
                "Sea state four within the half hour, with showers. Dipping sonar and "
                "sonobuoys will lose range; keep the screen tight."),
        E("ShowersPass", minute(58), weather=dict(rain=False),
          intel="BUREAU (PORT MORESBY): Showers clearing to the west. The sea stays up."),
        E("ReliefPatrol", destroyed("convoy"), release="relief",
          intel="JACKSON FIELD: We have your loss report. Bluefin 22 is airborne with a full "
                "sonobuoy load and is yours, about a quarter of an hour out."),
    ]


def rig_seventeen(m, U, S):
    """SW03: a rain band over the helideck, and the platform crew's sighting
    of the launcher once the lifters are with them. (A second Hind would take
    the strike past its eight red combat units.)"""
    m["events"] = [
        E("RainBand", minute(20), weather=dict(rain=True, sea=4),
          intel="BUREAU (DARWIN): A rain band is moving over Rig Seventeen from the south-east. "
                "Gusts to thirty knots at the helideck and sea state four for twenty "
                "minutes."),
        E("RainEases", minute(40), weather=dict(rain=False, sea=3),
          intel="BUREAU (DARWIN): The rain band has cleared the platform. Wind easing."),
        E("CrewSighting", area("lift", (-10.6, 126.4), 4),
          reveal=dict(units="shore#1", level="Classify", seconds=300),
          intel="AMPHIBIOUS CONTROL: The platform crew watched the launcher drive onto the "
                "headland at first light. Its position is on your plot for five minutes."),
    ]


def quiet_passenger(m, U, S):
    """SW04: some nights the owners run a second boat down the western lane."""
    m["stations"]["second_craft"] = S(-5.25, 129.95, "Western lane", 180)
    m["units"].append(U("red", "red-storm-arsenal", "_narco_narcosub_adv", "second_craft",
                        name="Contact X-RAY", held="SecondCraft", depth="periscope",
                        route=[(-5.55, 129.93, "Periscope"), (-5.95, 129.9, "Periscope")],
                        telegraph=3))
    m["events"] = [
        E("SecondCraft", minute(10), release="second_craft", chance=0.35,
          intel="INTELLIGENCE CELL: A second low-profile contact on the western lane. The "
                "owners' schedule lists one boat tonight, and WHISKEY is that boat. This one "
                "is a decoy or a split cargo. Your call."),
    ]


def weapons_free(m, U, S):
    """SW05: a build-up thunderstorm over the corridor, and on some plays a
    second JH-7A pair."""
    m["stations"]["red_air_two"] = S(-8.1, 130.3, "Second strike flight", 135, 24000)
    route = [(-9.0, 130.9, 24000), (-10.2, 131.7, 24000), (-8.6, 131.9, 24000)]
    for n in ("three", "four"):
        m["units"].append(U("red", "jh-7a", "plaaf_jh7a", "red_air_two", loadout="AntiShip",
                            name=f"Strike flight {n}", held="SecondStrike",
                            route=list(route), telegraph=3))
    m["events"] = [
        E("Thunderstorm", minute(30), weather=dict(rain=True, storm=True),
          intel="BUREAU (DARWIN): Build-up thunderstorms have formed over the corridor. "
                "Heavy rain and lightning for the rest of the afternoon."),
        E("SecondStrike", minute(22), release="red_air_two", chance=0.35,
          intel="AIR COMPONENT: A second JH-7A pair is inbound from the north-west on the "
                "first pair's track. The enclave has committed more than one flight."),
    ]


def blind_horizon(m, U, S):
    """SW06: our satellite pass over the enclave field, and theirs over the
    convoy: a warning and a countdown, then six minutes in which the convoy
    is on the enemy's plot whatever the escort does (design note: the
    satellite window studied in Pacific 2027 - warning, then a timed pass -
    built as MNO's own with the stock reveal to Taskforce2). It sharpens the
    mission's question: find the surface group with the Triton before the
    pass, or meet the pass not knowing where it is. On some plays a third
    J-16 behind the first pair."""
    m["stations"]["red_air_two"] = S(-7.5, 133.5, "Enclave fighters, third aircraft", 200, 34000)
    # One aircraft: a recon mission fields at most five red combat units.
    m["units"].append(U("red", "j-16-multirole", "plaaf_j16", "red_air_two",
                        name="Enclave 13", held="ThirdFighter",
                        route=[(-8.4, 133.3, 34000), (-8.2, 132.7, 34000)]))
    m["events"] = [
        E("PassWarning", minute(8),
          timer=dict(show="Pass", to="Pass", label="Enemy satellite pass"),
          intel="DIO (CANBERRA): A Chinese imaging satellite crosses the Arafura at 0730. For "
                "six minutes it will see the convoy, and the enclave will have the picture "
                "within the hour. Know where their surface group is before then."),
        E("EnclaveImagery", minute(10), sets=SAT_FIELD,
          intel="DIO (CANBERRA): This morning's satellite pass over the enclave airfield shows "
                "J-16s on the ready line, a Y-20 loading and a Mi-26 on the pad. The "
                "Situation board will carry the field's aircraft from now on."),
        E("ThirdFighter", minute(20), release="red_air_two", chance=0.35,
          intel="SENTRY 06: Another fast mover off the enclave, climbing south behind the "
                "first pair. A third J-16."),
        E("Pass", minute(30),
          reveal=dict(units="convoy", level="Classify", seconds=360, to="red"),
          timer=dict(hide="Pass"),
          intel="DIO (CANBERRA): The satellite is overhead. Assume the enclave and its surface "
                "group can see the convoy for the next six minutes."),
    ]


def long_way_home(m, U, S):
    """SW07: signals name the Russian detachment; without its Foxhounds the
    support aircraft run."""
    m["events"] = [
        E("RussianDetachment", minute(6), sets=RUSSIAN_DETACHMENT,
          intel="DIO (CANBERRA): Signals from the enclave confirm a Russian air detachment: "
                "MiG-31BM interceptors, with an A-50U and an Il-78 in support. The Situation "
                "board will carry them from now on."),
        E("SupportWithdraws", destroyed("red_air", min_units=2),
          retreat=dict(units="red_support", to=[(-2.6, 132.2, 30000)]),
          intel="WEDGETAIL 02: Both Foxhounds are down. Mainstay and Midas are turning north "
                "at speed."),
    ]


def open_door(m, U, S):
    """SW08: overnight imagery of the field the strike is going for."""
    m["events"] = [
        E("FieldImagery", minute(3), sets=SAT_FIELD,
          intel="DIO (CANBERRA): Overnight imagery of the enclave field is on the board: "
                "aircraft shelters, the detachment's dispersal and the battery's last known "
                "position. Treat the battery position as an hour old."),
    ]


def southern_lifeline(m, U, S):
    """SW09: shoot down the scout and the Flankers lose their targeting; a
    Coral Sea trough over the withdrawal."""
    m["events"] = [
        E("ScoutDown", destroyed("red_scout"),
          retreat=dict(units="red_raid", to=[(-10.4, 147.6, 30000)]),
          intel="AIR OPERATIONS (SCHERGER): Coot-A is down. The Flanker pair has lost its "
                "targeting and is turning north."),
        E("Trough", minute(45), weather=dict(sea=3, rain=True),
          intel="BUREAU (CAIRNS): A trough is crossing the Coral Sea. Showers and sea state "
                "three through the withdrawal; keep station-keeping margins wide."),
    ]


def common_sea(m, U, S):
    """SW10: the carriers are found before Fujian's Shadow."""
    m["events"] = [
        E("CarrierImagery", minute(15), sets=SAT_CARRIERS,
          intel="DIO (CANBERRA): A satellite pass north of the Banda Sea has two carriers "
                "with escorts, steaming south-east: Fujian and Liaoning. The Situation board "
                "will carry the group from now on."),
    ]


def fujians_shadow(m, U, S):
    """SW11: showers over the Banda Sea, and lose Fujian and the rest of the
    group turns for home."""
    m["events"] = [
        E("Showers", minute(30), weather=dict(rain=True),
          intel="BUREAU (DARWIN): Showers are developing over the Banda Sea through the "
                "late morning. Expect them over the deck within the hour."),
        E("GroupTurnsBack", destroyed("red_cv#1"),
          retreat=dict(units="red_cv", to=[(-0.8, 128.4)], speed=4),
          intel="HAWKEYE 601: The carrier group is turning north-west at speed. Liaoning "
                "and the escorts are opening from the transports."),
    ]


def borrowed_shield(m, U, S):
    """SWO3: the Kilo crosses the seabed listening line across the Korean
    approach, and the line gives a cue, not a fix (design note: the
    listening line studied in Pacific 2027, built as MNO's own); the strike
    pair on alert comes high and turns back at the edge of the Koreans'
    missiles, a look as it has been all week, and the real strike comes low
    from the south-west while everyone watches it go (design note: the
    feint studied in Desert Storm's convoy counterattack, rebuilt here as
    MNO's own). On Veteran a second Kilo is east of the approach from the
    first minute."""
    m["stations"]["red_low"] = S(-12.5, 124.8, "Low strike pair", 40, 300)
    for n in (23, 24):
        m["units"].append(U("red", "jh-7a", "plaaf_jh7a", "red_low", name=f"Strike {n}",
                            loadout="AntiShip", held="HighPairTurns",
                            route=[(-11.4, 125.9, 300)], telegraph=3))
    m["stations"]["red_sub_two"] = S(-11.1, 126.6, "Second Kilo", 260)
    m["units"].append(U("red", "chinese-navy-plan", "plan_ss_kilo", "red_sub_two",
                        name="Contact KILO TWO", depth="belowlayer", difficulty=("Veteran",),
                        route=[(-11.2, 126.3, "belowlayer")], telegraph=2))
    m["events"] = [
        E("ListeningLine", area("red_sub", (-11.42, 126.09), 2.5, side="red"),
          reveal=dict(units="red_sub", level="", seconds=120),
          intel="RAN SEABED LINE (DARWIN): A submarine crossed the western approach line, "
                "northbound. The bearing and time are on your plot for two minutes. It is a cue, "
                "not a fix."),
        E("HighPairTurns", area("red_air", (-11.0, 126.0), 45, side="red"),
          retreat=dict(units="red_air", to=[(-9.6, 126.8, 30000)]),
          release="red_low",
          intel="ROKS SEJONG THE GREAT: The high pair has turned north short of our missiles. "
                "That is the third time this week they have come to look and gone home."),
        E("LowStrikeSeen", detected("red_low"),
          intel="ROKS SEJONG THE GREAT: Two contacts very low out of the south-west, fast, on "
                "our track. The high pair was the look. This is the strike."),
        E("KiloTwoSeen", detected("red_sub_two"),
          intel="DETACHMENT ASW: A second submarine east of the Korean approach, "
                "coming west. There are two boats on this water, not one."),
    ]


AUTHORED = {"01": white_water, "02": steel_highway, "03": rig_seventeen,
            "04": quiet_passenger, "05": weapons_free, "06": blind_horizon,
            "07": long_way_home, "08": open_door, "09": southern_lifeline,
            "10": common_sea, "11": fujians_shadow, "O3": borrowed_shield}


# October in the Arafura and Timor Seas is the end of the south-east trade
# season (8-9 kn from the SE near Darwin); a north-westerly there is an
# afternoon sea breeze on the coast, not the wind at sea. Weather thread's
# climate review, /mnt/project-files/mno/weather/MISSION-WEATHER-REVIEW-20261216.md.
TRADE_WIND = {"01": "SE", "O1": "SE", "03": "SE"}


def apply_events(missions, U, S):
    by = {m["num"]: m for m in missions if m["group"] != "dispatch"}
    for num, author in AUTHORED.items():
        author(by[num], U, S)
    for num, wind in TRADE_WIND.items():
        by[num]["wind"] = wind


# The Situation screen's first morning: (nation label, unit or "*", start,
# [(level it rises to, variable), ...]). Every entry not known at the start
# also rises to known once the player's sensors classify it in a mission.
INTEL = dict(prefix="SW", rows=[
    # White Water's brief names the Meridian boats; the rest of the
    # contractor's kit is found on the day.
    ("Meridian Maritime Group", "*", "hidden", []),
    ("Meridian Maritime Group", "ir_ptg_peykaap_3", "class", []),
    # The PLA: nothing at the start. The enclave field's aircraft from the
    # satellite pass (Blind Horizon, The Open Door), the carriers and their
    # air wing from Common Sea's pass, the 039B from Torres Light's record.
    ("PLAN", "*", "hidden", []),
    *[("PLAN", uid, "hidden", [("class", SAT_FIELD)]) for uid in (
        "plaaf_j16", "plaaf_y-20a", "sov_mi26", "plaaf_jh7a", "plaaf_kj-500",
        "plaaf_j10c", "plaaf_j-11bg", "plaaf_j-11bs", "plaaf_su-27ubk",
        "pla_airbase_modern")],
    *[("PLAN", uid, "hidden", [("class", SAT_CARRIERS)]) for uid in (
        "plan_cv_type_003", "plan_cv16_liaoning", "plan_j-15d", "plan_j-35",
        "pla_kj-600")],
    ("PLAN", "plan_ss_type_039b", "hidden", [("class", "O1BeaconFound")]),
    # The Russian detachment, from Long Way Home's signals report.
    ("Russia", "*", "hidden", [("class", RUSSIAN_DETACHMENT)]),
    # The smugglers and the Panama-flagged hulls, from Paper Trail's receiver.
    ("Pirates", "*", "hidden", [("class", "O5ReceiverNamed")]),
    ("Panama", "*", "hidden", [("class", "O5ReceiverNamed")]),
    # Contract kit at Rig Seventeen's headland.
    ("France", "*", "hidden", []),
    ("Syria", "*", "hidden", []),
])
