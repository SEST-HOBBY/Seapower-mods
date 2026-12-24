"""NW05 - The Bastion's Edge. North of the North Cape, 11 November 2028.

The Northern Fleet's answer: a surface action group out of Severomorsk, two
Gorshkov-class frigates, an Udaloy and a Sovremenny, coming west to push the
task group off the line. Its missiles outrange everything the group carries.

The tanker is with the group: this window rearms, the last that does.
"""
from campaign_data import U, F, S
from .tables import HELO, RECON, CAP, WHOLE, SUPPLY

MISSION = dict(
    code="NW05", series="Northern Watch", seq="NORTHERN WATCH  ·  MISSION 5",
    group="core", num="05", key="The Bastion's Edge", place="North-east of the North Cape",
    geography="coast",
    intro=(
        "A Northern Fleet surface group is coming west to push the task group off the line. "
        "Its missiles outrange yours. Hold the line and break the group."
    ),
    sender="Commander Task Force 331, Northwood",
    intent=((
        "Russia has said NATO ships east of 24 East will be removed, and has sent four ships "
        "to do it. If the group gives way the gap is theirs and everything since the "
        "fourteenth was for nothing. They will fire first and from beyond your range: find "
        "them with the Poseidon, not with your own radars, break their screen from the air, "
        "and close. Sink three of the four and the rest will go home."
    )),
    date=(2028, 11, 11), time=(12, 0), sea=5, clouds="Broken_3", wind="NE",
    difficulty=5, minutes=180, centre=(72.30, 27.00),
    blue_nation="UK", red_nation="Russia",
    brief=(
        (
            "NORTH-EAST OF THE NORTH CAPE, 1200. The surface action group that sailed from "
            "Severomorsk on the ninth is seventy-five miles south-south-east of you and closing at "
            "eighteen knots: two Admiral Gorshkov-class frigates, an Udaloy and a "
            "Sovremenny, with a Helix up ahead of them. The frigates carry Zircon and "
            "Oniks, the destroyer Moskit. All three outrange every anti-ship weapon in your "
            "group.\\n\\n"
            "They have been told where you are: an Il-38N held the group for most of the "
            "night. Two Su-30SM are over them from Severomorsk-3 and will go for the "
            "Poseidon if she shows herself.\\n\\n"
            "Sink three of the four ships. Weapons are Free on all of them and on their "
            "aircraft. Banak has Typhoons for you if you have bought them. It is the last "
            "hour of twilight at this latitude; after 1400 nobody sees anybody except on a "
            "screen.\\n\\n"
            "A liquefied gas carrier out of Sabetta is westbound along the coast to the "
            "south-west of you. She is Russian cargo under a Liberian flag and she is not a "
            "target."
        )),
    forces=(
        "Your task group, its flights, and a Poseidon and Typhoons from Banak if you have "
        "bought them. Opposing: two Admiral Gorshkov-class frigates, one Udaloy-class and one"
        " Sovremenny-class destroyer, a Ka-27 and two Su-30SM. Neutral: a gas carrier."
    ),
    special=(
        "The tanker is with the group: this force allocation rearms and she is on sale. It "
        "is the last that rearms. What is fired here is not replaced before North Cape."
    ),
    objectives=[
        ("Group", "Sink three of the four ships of the surface group", "40,-40,Fail,Main"),
        ("Frigates", "Sink both Gorshkov-class frigates", "15,0,None"),
        ("Fighters", "Shoot down both Su-30SM", "10,0,None"),
        ("Traffic", "Do not harm the gas carrier", "0,-30,Complete"),
    ],
    victory=dict(kind="destroy", stations=["red_sag"], min_units=3, objective="Group",
                 sets="NWGroupBroken"),
    neutral_objective="Traffic",
    reveal_if=[dict(variable="NWCableRepaired", units=["red_sag"], level="Classify",
                    intel=(
                        "GROUP WARFARE OFFICER: The Svalbard cable is carrying the seabed "
                        "array again, and the array has had four ships since they cleared "
                        "the Kola Inlet. Two Gorshkovs, an Udaloy and a Sovremenny. Their "
                        "tracks are on your plot."
                    ))],
    win=(
        "Three of the four are gone and the fourth has turned for the Kola Inlet with her "
        "radars off. The line is where it was this morning."
    ),
    lose=(
        "A ship that was what she said she was has been sunk north of the North Cape, and "
        "the Northern Fleet's spokesman is already reading out her name."
    ),
    timeout="{deadline_clock}, and the surface group is still a group. It holds the water "
            "east of 24 East, and by morning it will hold the line.",
    stations={
        # 105 NM north-north-east of the North Cape (71.2 N, 25.8 E). The
        # surface group is 75 NM south-south-east, coming up from the Kola
        # coast. Offsets are kept north-south: the mission file counts an
        # arcminute of longitude as a mile, three times the true distance.
        # The Typhoons start abeam of the group, 84 NM from the Gorshkovs:
        # ahead of it, at 72.50 N, they were 63 NM off, inside an 81 NM
        # missile from the first second.
        "screen": S(72.90, 26.60, "Task group", heading=160),
        "flight": S(72.88, 26.66, "Ship's flight", heading=160, alt=500),
        "mpa": S(73.20, 26.00, "Poseidon", heading=160, alt=20000),
        "cap": S(72.95, 25.60, "Typhoons", heading=120, alt=28000),
        "red_sag": S(71.70, 27.80, "Surface action group", heading=340),
        "red_helo": S(71.90, 27.70, "Ka-27", heading=340, alt=600),
        "red_cap": S(71.40, 28.40, "Su-30SM", heading=340, alt=30000),
        "tanker": S(71.75, 25.60, "Gas carrier", heading=265),
        # A Norwegian Poseidon with anti-ship missiles, allocated by Reitan:
        # a fixed, named aircraft, so the mission can be won whatever is bought.
        "saint": S(73.10, 27.20, "Norwegian Poseidon", heading=160, alt=22000),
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
        U("red", "russian-navy-21", "rfn_ffg_22350_1-4", "red_sag", variant="Variant1",
          route=[(72.30, 27.20, 0), (72.85, 26.70, 0)], telegraph=3),
        U("red", "russian-navy-21", "rfn_ffg_22350_1-4", "red_sag", variant="Variant2",
          route=[(72.30, 27.20, 0), (72.85, 26.70, 0)], telegraph=3),
        U("red", "red-storm-arsenal", "wp_bpk_udaloy_98", "red_sag",
          route=[(72.30, 27.20, 0), (72.85, 26.70, 0)], telegraph=3),
        U("red", "red-storm-arsenal", "wp_em_sovremenny_98", "red_sag",
          route=[(72.30, 27.20, 0), (72.85, 26.70, 0)], telegraph=3),
        U("red", "_vanilla", "wp_ka-27", "red_helo", squadron="Squadron1", name="Ka-27",
          alt=600, loadout="ASW",
          route=[(72.20, 27.40, 600), (72.60, 27.00, 600)]),
        U("red", "flanker-family", "wp_su-30sm", "red_cap", squadron="Squadron1",
          name="Su-30SM 1", alt=30000, loadout="AirToAir",
          route=[(72.20, 27.60, 30000), (72.70, 26.60, 30000)], loop=True),
        U("red", "flanker-family", "wp_su-30sm", "red_cap", squadron="Squadron1",
          name="Su-30SM 2", alt=30000, loadout="AirToAir",
          route=[(72.20, 27.60, 30000), (72.70, 26.60, 30000)], loop=True),
        U("neutral", "_vanilla", "civ_ms_ritina", "tanker",
          name="LNG Yamal Aurora (Sabetta for Zeebrugge)", nation="Liberia",
          route=[(71.70, 24.00, 0), (71.50, 21.00, 0)], telegraph=3),
    ],
    resolve={"Group": "victory", "Traffic": "neutral",
             "Frigates": ("destroy", ["red_sag#1", "red_sag#2"], 2),
             "Fighters": ("destroy", "red_cap", 2)},
    declares=["NWGroupBroken"],
    window=dict(buy=True, repair=True, rearm=True, allow=WHOLE + SUPPLY,
                flights=[HELO, RECON, CAP],
                situation=(
                    "The tanker is with the group: rearm, and buy her again if she was "
                    "lost. The whole roster is on sale. This is the last allocation that "
                    "rearms; what the group fires at the surface group is not replaced "
                    "before North Cape."
                )),
    role="strike",
)
