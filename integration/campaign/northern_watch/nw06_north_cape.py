"""NW06 - North Cape. North of the North Cape, 18 November 2028.

The last mission, in the polar night, where Duke of York's force sank
Scharnhorst in December 1943. Admiral Nakhimov sails with a destroyer, two
corvettes and naval aviation overhead, and the Yasen-M that went through the
gap two weeks ago is back under it. If Anson trailed her (NW04YasenTrailed)
the group starts with her classified.

No rearm: the tanker left Tromso on the sixteenth and is a day short.
"""
from campaign_data import U, F, S
from .tables import HELO, RECON, CAP, WHOLE

MISSION = dict(
    code="NW06", series="Northern Watch", seq="NORTHERN WATCH  ·  MISSION 6",
    group="core", num="06", key="North Cape", place="North of the North Cape",
    geography="coast",
    intro=(
        "Admiral Nakhimov has sailed with her escorts in the polar night. Sink her. Nothing "
        "the group fires tonight is replaced."
    ),
    sender="Commander Task Force 331, Northwood",
    intent=((
        "The battlecruiser is the Northern Fleet's last argument. While she is afloat east "
        "of the North Cape nothing crosses the gap without her leave; when she is gone there "
        "is nothing left to enforce the zone with. Sink her. Her escorts and her aircraft are"
        " in the way and a Yasen-M is under them. You have what is in the magazines and no "
        "more."
    )),
    date=(2028, 11, 18), time=(15, 0), sea=5, clouds="Overcast", wind="N",
    difficulty=5, minutes=200, centre=(72.35, 28.60),
    blue_nation="UK", red_nation="Russia",
    brief=(
        (
            "NORTH OF THE NORTH CAPE, 1500. The sun set here yesterday and will not "
            "rise until January. ADMIRAL NAKHIMOV left the Kola Inlet on the sixteenth and "
            "is seventy-five miles south-south-east of you, coming north-west at twenty knots with a Sovremenny, an "
            "Udaloy and two Steregushchiy-class corvettes. She carries eighty cells of "
            "Zircon, Oniks and Kalibr and the best air defence east of you.\\n\\n"
            "Two Su-30SM are over her, and Su-24M from Monchegorsk are on the ground at "
            "fifteen minutes' notice with anti-ship missiles. A Yasen-M class submarine "
            "came back through the gap from the west three days ago and is assessed to be "
            "ahead of the battlecruiser, between her and you.\\n\\n"
            "Sink ADMIRAL NAKHIMOV. Weapons are Free on everything that sails or flies with "
            "her. Banak has Typhoons and a Poseidon for you if you have bought them. Nothing"
            " rearms: the tanker is a day short of the group.\\n\\n"
            "The coastal express is in Honningsvag and is staying there. One trawler is "
            "still at sea south-west of you and has been told to go south."
        )),
    forces=(
        "Your task group, its flights, and a Poseidon and Typhoons from Banak if you have "
        "bought them. Opposing: the battlecruiser Admiral Nakhimov, one Sovremenny-class and "
        "one Udaloy-class destroyer, two Steregushchiy-class corvettes, one Yasen-M class "
        "submarine, two Su-30SM and two to four Su-24M. Neutral: one Norwegian trawler."
    ),
    special=(
        "The final mission. No rearm: the tanker is a day short of the group. The whole "
        "roster but the tanker is on sale."
    ),
    objectives=[
        ("Flag", "Sink Admiral Nakhimov", "40,-40,Fail,Main"),
        ("Escorts", "Sink three of her four escorts", "15,0,None"),
        ("Boat", "Sink the Yasen-M", "15,0,None"),
        ("Traffic", "Do not harm the trawler", "0,-30,Complete"),
    ],
    victory=dict(kind="destroy", stations=["flag"], min_units=1, objective="Flag"),
    neutral_objective="Traffic",
    reveal_if=[dict(variable="NW04YasenTrailed", units=["red_sub"], level="Classify",
                    intel=(
                        "GROUP WARFARE OFFICER: The towed array has a boat north-east of us "
                        "and the library has her: it is the signature ANSON brought back from "
                        "the gap. She is the Yasen-M. Her bearing is on your plot."
                    ))],
    win=(
        "ADMIRAL NAKHIMOV is gone, north of the North Cape, in the dark. What is left "
        "of her group has turned for the Kola Inlet. In the morning, such as it is, the "
        "first merchant ship for a month will cross the gap without asking anybody."
    ),
    lose=(
        "A fishing boat that was told to go south and had not yet gone has been sunk in the "
        "middle of it. The battle north of the cape will be remembered for her."
    ),
    timeout="{deadline_clock}, and ADMIRAL NAKHIMOV is still afloat. The group has fired what "
            "it had, and she holds the water east of the cape.",
    stations={
        # 115 NM north-north-east of the North Cape. The battlecruiser is
        # 75 NM south-south-east, coming up from the Kola Inlet; the Yasen-M
        # is 36 NM ahead of her. Offsets are kept north-south: the mission
        # file counts an arcminute of longitude as a mile, three times the
        # true distance at 72 N. The Typhoons start 37 NM north-west of the
        # group, 112 NM from Nakhimov: ahead of it, at 72.50 N, they were
        # 59 NM off, inside her 108 NM missiles from the first second.
        "screen": S(72.95, 28.20, "Task group", heading=160),
        "flight": S(72.93, 28.26, "Ship's flight", heading=160, alt=500),
        "mpa": S(73.80, 27.60, "Poseidon", heading=160, alt=20000),
        "cap": S(73.50, 27.20, "Typhoons", heading=120, alt=28000),
        "flag": S(71.75, 29.30, "Admiral Nakhimov", heading=340),
        "red_escort": S(71.84, 29.15, "Escorts", heading=340),
        "red_remnant": S(71.66, 29.42, "Gorshkov-class frigate", heading=340),
        "red_sub": S(72.35, 28.70, "Yasen-M", heading=340),
        "red_cap": S(71.50, 29.80, "Su-30SM", heading=340, alt=30000),
        "strike": S(69.60, 32.60, "Su-24M", heading=320, alt=1500),
        "fisher": S(72.60, 27.30, "Norwegian trawler", heading=190),
        # A Norwegian Poseidon with anti-ship missiles, allocated by Reitan:
        # a fixed, named aircraft, so the mission can be won whatever is bought.
        "saint": S(73.75, 28.80, "Norwegian Poseidon", heading=160, alt=22000),
        "home": S(70.069, 24.974, "Banak air station"),
    },
    units=[
        U("blue", "euromod-british", "rn_ff_type23", "screen", variant="Variant7",
          air_group=[]),
        U("blue", "euromod-british", "rn_merlin_hm2", "flight", squadron="Squadron1",
          alt=500, loadout="ASW", slot="HeloRecon"),
        U("blue", "p-8-poseidon", "usn_p8", "mpa", squadron="Squadron4", alt=20000,
          loadout="AntiShip", slot="Recon"),
        U("blue", "eurofighter-typhoon", "raf_ef2000_fgr4_late", "cap", squadron="Squadron1",
          alt=28000, loadout="AirToAir", slot="CAP"),
        U("blue", "eurofighter-typhoon", "raf_ef2000_fgr4_late", "cap", squadron="Squadron1",
          alt=28000, loadout="AirToAir", slot="CAP"),
        U("blue", "p-8-poseidon", "usn_p8", "saint", squadron="Squadron5", name="Saint 21",
          nation="Norway", alt=22000, loadout="AntiShip"),
        U("blue", "_vanilla", "airfield_small_1", "home", name="Banak air station",
          nation="Norway", weapons="Hold", air_group=[]),
        U("red", "red-storm-arsenal", "wp_rkr_admiral_nakhimov_refit", "flag",
          route=[(72.30, 28.90, 0), (72.85, 28.40, 0)], telegraph=3),
        U("red", "red-storm-arsenal", "wp_em_sovremenny_98", "red_escort",
          route=[(72.35, 28.80, 0), (72.88, 28.35, 0)], telegraph=3),
        U("red", "red-storm-arsenal", "wp_bpk_udaloy_98", "red_escort",
          route=[(72.35, 28.80, 0), (72.88, 28.35, 0)], telegraph=3),
        U("red", "russian-navy-21", "rfn_cvt_20380_7-12", "red_escort", variant="Variant1",
          route=[(72.35, 28.80, 0), (72.88, 28.35, 0)], telegraph=3),
        U("red", "russian-navy-21", "rfn_cvt_20380_7-12", "red_escort", variant="Variant2",
          route=[(72.35, 28.80, 0), (72.88, 28.35, 0)], telegraph=3),
        U("red", "russian-submarines", "wp_ssgn_yasen_m", "red_sub",
          name="Contact SIERRA-TWO", depth="belowlayer", radars="False",
          route=[(72.60, 28.50, 0), (72.85, 28.30, 0)], telegraph=2),
        U("red", "flanker-family", "wp_su-30sm", "red_cap", squadron="Squadron1",
          name="Su-30SM 1", alt=30000, loadout="AirToAir",
          route=[(72.20, 29.00, 30000), (72.80, 28.30, 30000)], loop=True),
        U("red", "flanker-family", "wp_su-30sm", "red_cap", squadron="Squadron1",
          name="Su-30SM 2", alt=30000, loadout="AirToAir",
          route=[(72.20, 29.00, 30000), (72.80, 28.30, 30000)], loop=True),
        *[U("red", "_vanilla", "wp_su-24m", "strike", squadron="Squadron1",
            name=f"Su-24M {n}", alt=1500, loadout="AntiShip",
            route=[(71.60, 30.50, 1500), (72.90, 28.30, 1500)])
          for n in (1, 2)],
        # The Coast Road's convoy carried Banak's air-defence missiles. If it did
        # not get in (NWConvoyIn never set), the raid comes through whole.
        *[U("red", "_vanilla", "wp_su-24m", "strike", squadron="Squadron1",
            name=f"Su-24M {n}", alt=1500, loadout="AntiShip",
            route=[(71.60, 30.50, 1500), (72.90, 28.30, 1500)],
            spawn_if=("NWConvoyIn", "IsFalse"))
          for n in (3, 4)],
        # The Bastion's Edge: a surface group left unbroken (NWGroupBroken never
        # set) sends a frigate to join her. Her own station, so the escorts
        # objective counts the four it names.
        U("red", "russian-navy-21", "rfn_ffg_22350_1-4", "red_remnant", variant="Variant3",
          route=[(72.40, 28.70, 0), (72.90, 28.30, 0)], telegraph=3,
          spawn_if=("NWGroupBroken", "IsFalse")),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "fisher", name="FV Nordkappjenta",
          nation="Norway", route=[(72.00, 26.80, 0)], telegraph=2),
    ],
    resolve={"Flag": "victory", "Traffic": "neutral",
             "Escorts": ("destroy", "red_escort", 3),
             "Boat": ("destroy", "red_sub", 1)},
    declares=[],
    window=dict(buy=True, repair=True, allow=list(WHOLE),
                flights=[HELO, RECON, CAP],
                situation=(
                    "The last force allocation. The whole roster but the tanker is on sale "
                    "and damage can be repaired, but nothing rearms: the tanker left Tromso "
                    "on the sixteenth and is a day short of the group. Buy ships for what "
                    "they still have in their magazines."
                )),
    role="fleet",
)
