"""NW04 - Under the Gap. South-west of Bear Island, 4 November 2028.

A detached submarine operation, the way Makran Line's Hangor is: HMS Anson
trails a Yasen-M through the western side of the gap and classifies her,
unseen. What she brings back is the boat's signature, which North Cape
reads (NW04YasenTrailed). The roster sells no submarine; this boat is
placed here only.
"""
from campaign_data import U, F, S

MISSION = dict(
    code="NW04", series="Northern Watch", seq="NORTHERN WATCH  ·  MISSION 4",
    group="core", num="04", key="Under the Gap", place="South-west of Bear Island",
    geography="coast",
    intro=(
        "Detached submarine operation. Trail a Yasen-M through the gap and classify her. Do "
        "not be seen. Fire on nothing."
    ),
    special=(
        "No force allocation: this is a detached submarine operation, and the task group "
        "stays on the line. You command HMS Anson for this operation only."
    ),
    sender="Commander Task Force 331, Northwood; submarine operating authority",
    intent=((
        "A Yasen-M that gets through the gap unheard is in the Atlantic for three months "
        "with forty cruise missiles. One that has been trailed through it can be found "
        "again. Anson is a trail, not an attack. She is not seen, and she fires nothing."
    )),
    date=(2028, 11, 4), time=(2, 0), sea=5, clouds="Overcast", wind="W",
    difficulty=4, minutes=90, centre=(73.70, 17.30),
    blue_nation="UK", red_nation="Russia",
    brief=(
        (
            "SOUTH-WEST OF BEAR ISLAND, 0200. A Yasen-M class submarine left Zapadnaya Litsa "
            "three nights ago and has not been heard since she dived. A towed array on the "
            "line had one faint contact at midnight, north of you, going south at eight "
            "knots. She has gone north-about round Bear Island to stay off the line, and is "
            "coming down the western side of the gap for the Norwegian Sea.\\n\\n"
            "HMS ANSON is dived across that track. Classify the boat on passive sonar, then "
            "take ANSON within three miles of the trail datum marked south of you, on the "
            "boat's line of advance. The trail is complete when she has been classified and "
            "ANSON is inside that circle afterwards. If any Russian unit classifies ANSON, "
            "the trail is blown and the operation has failed. Nothing is fired: the boat "
            "starts at weapons Hold, and sinking anything here ends the operation.\\n\\n"
            "An Udaloy-class destroyer is sprinting and drifting ahead of the boat and an "
            "intelligence ship is with her. A Norwegian trawler is on the bank to the "
            "south. Use the weather: it is sea state five up there and nobody's hull sonar "
            "likes it."
        )),
    forces=(
        "HMS Anson, an Astute-class submarine, dived. Opposing: one Yasen-M class submarine, "
        "one Udaloy-class destroyer and an intelligence ship. Neutral: a Norwegian trawler."
    ),
    objectives=[
        ("Trail", "Classify the Yasen-M, then take Anson within three miles of the trail "
                  "datum", "40,-40,Fail,Main"),
        ("Unseen", "Keep Anson off the Russian plot: no Russian unit may classify her",
         "25,-40,Complete"),
        ("Restraint", "Fire on nothing", "15,-40,Complete"),
        ("Boat", "Bring Anson through intact", "10,-30,Complete"),
        ("Traffic", "Harm no fishing vessel", "0,-30,Complete"),
    ],
    victory=dict(kind="arrive", station="boat", at=(73.62, 17.32), radius=3,
                 min_units=1, objective="Trail",
                 after=dict(kind="classify", units="yasen", min_units=1,
                            sets="NW04YasenTrailed",
                            intel=(
                                "SONAR / ANSON: Contact classified: Yasen-M, one shaft, a "
                                "pump-jet, quieter than the library says. Her signature is "
                                "logged for the group. Take the boat on to the trail datum."
                            ))),
    fatal=[F("Unseen", kind="unseen"), F("Restraint", ["yasen", "udaloy", "agi"]),
           F("Boat")],
    neutral_objective="Traffic",
    win=(
        "ANSON is on the boat's line of advance with her signature on tape, and nobody in "
        "the Northern Fleet knows a submarine was there. When that boat comes back to the "
        "gap, the group will know her."
    ),
    lose=(
        "ANSON has been seen, or has sunk a ship, or is lost. The Northern Fleet knows there "
        "is a boat on its boats, and the next one will come through another way."
    ),
    timeout="{deadline_clock}, and the trail is not complete. The Yasen-M is through the gap "
            "and nobody can say where.",
    stations={
        # 45 NM south-west of Bear Island (74.45 N, 19.0 E). The Yasen-M
        # comes south down 17.4 E; the datum is 11 NM south of Anson. Offsets
        # are kept north-south: the mission file counts an arcminute of
        # longitude as a mile, three and a half times the true distance here.
        "boat": S(73.80, 17.30, "Anson", heading=185),
        "yasen": S(73.96, 17.45, "Yasen-M", heading=190),
        "udaloy": S(73.98, 17.10, "Udaloy", heading=185),
        "agi": S(73.88, 16.95, "Intelligence ship", heading=185),
        "fisher": S(73.45, 17.75, "Norwegian trawler", heading=120),
    },
    units=[
        U("blue", "euromod-british", "rn_ssn_astute", "boat", variant="Variant5",
          name="HMS Anson (S123)", depth="belowlayer", weapons="Hold", radars="False"),
        U("red", "russian-submarines", "wp_ssgn_yasen_m", "yasen",
          name="Contact SIERRA-TWO", depth="belowlayer", weapons="Hold", radars="False",
          route=[(73.70, 17.38, 0), (73.40, 17.28, 0)], telegraph=2),
        U("red", "red-storm-arsenal", "wp_bpk_udaloy_98", "udaloy",
          name="Udaloy-class destroyer", weapons="Hold",
          route=[(73.70, 17.05, 0), (73.40, 17.00, 0)], telegraph=3),
        U("red", "the-redfor-mod", "wp_ssv_vishnya", "agi", name="Intelligence ship",
          weapons="Hold", route=[(73.50, 16.90, 0)], telegraph=2),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "fisher", name="FV Bjornoyfisk",
          nation="Norway", route=[(73.35, 18.00, 0)], telegraph=2),
    ],
    resolve={"Trail": "victory", "Traffic": "neutral",
             "Unseen": ("unseen", "boat"),
             "Restraint": ("spare", "yasen", "udaloy", "agi"),
             "Boat": ("protect", "boat")},
    declares=["NW04YasenTrailed"],
    window=dict(),
    role="patrol",
)
