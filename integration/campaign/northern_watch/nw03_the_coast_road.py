"""NW03 - The Coast Road. Off Soroya, Finnmark, 28 October 2028.

The reinforcement convoy for Finnmark: three ships routed outside the
islands, thirty miles off the coast, now turning south for the Hammerfest
pilot station north of Soroya. A Lada-class boat is
waiting off the island, and Northern Fleet naval aviation, which turned away
at 100 NM three days ago, does not turn away this time.

The tanker met the group off Tromso: this window rearms. The Typhoons are
forward at Banak from today and the whole roster is on sale.
"""
from campaign_data import U, F, S
from .tables import HELO, RECON, CAP, WHOLE, SUPPLY

MISSION = dict(
    code="NW03", series="Northern Watch", seq="NORTHERN WATCH  ·  MISSION 3",
    group="core", num="03", key="The Coast Road", place="Off Soroya, Finnmark",
    geography="coast",
    intro=(
        "Escort the reinforcement convoy for Finnmark to the Hammerfest pilot station, past "
        "a submarine off Soroya and an anti-ship strike from the east."
    ),
    sender="Commander Task Force 331, Northwood; Norwegian Joint Headquarters, Reitan",
    intent=((
        "Finnmark's brigade is in these three ships. Bring two of them to the pilot station "
        "and the land flank holds through the winter. The boat off Soroya will take the "
        "first clear shot she is given; the aircraft will come low from the east and they "
        "will fire. Weapons are Free on both. The coastal express is on her timetable and "
        "will not leave it for anybody."
    )),
    date=(2028, 10, 28), time=(10, 0), sea=4, clouds="Overcast", wind="NW",
    difficulty=4, minutes=180, centre=(70.95, 22.40),
    blue_nation="UK", red_nation="Russia",
    brief=(
        (
            "OFF SOROYA, 1000. MV LONGSTONE, MV HARTLAND BAY and MV NORDKYN CARRIER carry the "
            "vehicles and ammunition of the brigade that is to hold Finnmark this winter. A "
            "mine was found in the inner lead on the twenty-sixth, so they have come north "
            "outside the islands, thirty miles off the coast, and are turning in now. They "
            "make fourteen knots in this sea. The Hammerfest pilot station is twenty "
            "miles south, eight miles north of Soroya.\\n\\n"
            "A diesel-electric submarine was heard north of the island on the "
            "twenty-sixth and has not been heard since. She is assessed as a Lada-class "
            "boat, quieter than the Kilo you met on the line. Three days ago four Su-24M of "
            "naval aviation flew an anti-ship profile against this coast from Monchegorsk "
            "and turned away at a hundred miles. Reitan expects them again today, and does "
            "not expect them to turn.\\n\\n"
            "Bring two of the three ships within four miles of the pilot station. Weapons "
            "are Free on the submarine and on any aircraft that closes the convoy from the "
            "east. Typhoons are at Banak and a pair is yours if you have bought it.\\n\\n"
            "The coastal express TROLLFJORD is southbound from Hammerfest for Tromso on her "
            "timetable, and two fishing boats are working the Soroya bank."
        )),
    forces=(
        "Your task group, its flights, and a Poseidon and Typhoons from Banak if you have "
        "bought them. Convoy: MV Longstone, MV Hartland Bay and MV Nordkyn Carrier. Opposing:"
        " one Lada-class submarine and four Su-24M. Neutral: the coastal express Trollfjord "
        "and two fishing boats."
    ),
    special=(
        "The tanker met the group off Tromso: this force allocation rearms, and she is on "
        "sale. The next that rearms is before The Bastion's Edge. The Typhoons are on sale "
        "from here."
    ),
    objectives=[
        ("Convoy", "Bring two of the three ships within four miles of the Hammerfest pilot "
                   "station", "35,-35,Fail,Main"),
        ("Ships", "Lose none of the three ships", "20,-30,Complete"),
        ("Boat", "Sink the submarine off Soroya", "15,0,None"),
        ("Traffic", "Harm no coastal express or fishing boat", "0,-30,Complete"),
    ],
    victory=dict(kind="arrive", station="convoy", min_units=2, at=(70.95, 23.00),
                 radius=4, transit=14, objective="Convoy", sets="NWConvoyIn"),
    fatal=[F("Ships", ["convoy#1", "convoy#2", "convoy#3"], 2)],
    neutral_objective="Traffic",
    flags=[dict(name="NWLadaSunk", units=["red_sub"],
                intel=(
                    "GROUP WARFARE OFFICER: Breaking-up noises on the bearing. The boat off "
                    "Soroya is gone. That is one fewer on the coast road for the next "
                    "convoy."
                ))],
    win=(
        "The convoy is at the pilot station and the first pilot is aboard LONGSTONE. By "
        "tomorrow night the brigade's vehicles are on the road east from Hammerfest."
    ),
    lose=(
        "Two of the three ships are lost, and half a brigade's equipment with them. Finnmark "
        "will be held this winter with what was already there."
    ),
    timeout="{deadline_clock}, and the convoy is still short of the pilot station. The masters "
            "turn back for the open sea and wait for another day.",
    stations={
        # The pilot station is 8 NM north of Soroya (70.6 N, 22.5 E). The
        # convoy starts 20 NM north of it and the boat is between them, west
        # of the track. Offsets are kept north-south: the mission file counts
        # an arcminute of longitude as a mile, three times the true distance
        # at 71 N.
        "escort": S(71.27, 23.02, "Task group", heading=180),
        "flight": S(71.25, 23.06, "Ship's flight", heading=180, alt=500),
        "mpa": S(71.60, 22.60, "Poseidon", heading=180, alt=15000),
        "cap": S(71.10, 23.80, "Typhoons", heading=90, alt=25000),
        "convoy": S(71.28, 22.96, "Convoy", heading=180),
        "red_sub": S(71.08, 22.62, "Submarine datum", heading=80),
        "strike": S(71.00, 27.60, "Su-24M", heading=275, alt=1500),
        "express": S(70.92, 23.25, "Coastal express", heading=280),
        "fishers": S(71.25, 22.30, "Fishing boats", heading=120),
        "home": S(70.069, 24.974, "Banak air station"),
    },
    units=[
        U("blue", "euromod-british", "rn_ff_type23", "escort", variant="Variant7",
          air_group=[]),
        U("blue", "euromod-british", "rn_merlin_hm2", "flight", squadron="Squadron1",
          alt=500, loadout="ASW", slot="HeloRecon"),
        U("blue", "p-8-poseidon", "usn_p8", "mpa", squadron="Squadron4", alt=15000,
          loadout="ASW", slot="Recon"),
        U("blue", "eurofighter-typhoon", "raf_ef2000_fgr4_late", "cap", squadron="Squadron1",
          alt=25000, loadout="AirToAir", slot="CAP"),
        U("blue", "eurofighter-typhoon", "raf_ef2000_fgr4_late", "cap", squadron="Squadron1",
          alt=25000, loadout="AirToAir", slot="CAP"),
        U("blue", "_vanilla", "civ_ms_roro_b", "convoy", name="MV Longstone", nation="UK",
          weapons="Hold", route=[(70.95, 23.00, 0)], telegraph=3),
        U("blue", "_vanilla", "civ_ms_roro_b", "convoy", name="MV Hartland Bay",
          nation="UK", weapons="Hold", route=[(70.97, 22.98, 0)], telegraph=3),
        U("blue", "re-power-resupply", "civ_ms_freighter_d", "convoy",
          name="MV Nordkyn Carrier", nation="Norway", weapons="Hold",
          route=[(70.93, 22.98, 0)], telegraph=3),
        U("blue", "_vanilla", "airfield_small_1", "home", name="Banak air station",
          nation="Norway", weapons="Hold", air_group=[]),
        U("red", "russian-submarines", "wp_ss_lada", "red_sub", name="Contact LADA",
          depth="belowlayer", radars="False", weapons="Hold",
          # She closes the convoy's track from the first second and can be
          # hunted from the first second, but her weapons are off until
          # minute 40 (arm=). Hold alone did not hold her: as published on
          # 22 December 2026 she heard the convoy, went Free and fired in the
          # first minute from 14 miles, and two ships were lost by minute 16
          # whatever the player did. At minute 40 she is about five miles
          # off the track and fires from there.
          route=[(71.10, 22.86, 0, [("SetWeaponStatus", "Free")]), (71.04, 22.98, 0)],
          telegraph=2, arm=40),
        *[U("red", "_vanilla", "wp_su-24m", "strike", squadron="Squadron1",
            name=f"Su-24M {n}", alt=1500, loadout="AntiShip",
            route=[(71.15, 25.00, 1500), (71.20, 23.00, 1500)])
          for n in (1, 2, 3, 4)],
        U("neutral", "cruise-ships-liners", "civ_ms_trollfjord", "express",
          name="MS Trollfjord (Hammerfest for Tromso)", nation="Norway",
          route=[(70.98, 22.30, 0), (70.80, 21.20, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_fishingboat_b", "fishers", name="FV Soroyjenta",
          nation="Norway", route=[(71.30, 22.50, 0)], telegraph=2),
        U("neutral", "_vanilla", "civ_fv_fishingboat_b", "fishers", name="FV Breivikbuen",
          nation="Norway", route=[(71.20, 22.00, 0)], telegraph=2),
    ],
    resolve={"Convoy": "victory", "Traffic": "neutral",
             "Ships": ("protect", "convoy#1", "convoy#2", "convoy#3"),
             "Boat": ("destroy", "red_sub", 1)},
    declares=["NWConvoyIn", "NWLadaSunk"],
    window=dict(buy=True, repair=True, rearm=True, allow=WHOLE + SUPPLY,
                flights=[HELO, RECON, CAP],
                situation=(
                    "The tanker met the group off Tromso, so this allocation rearms, and she "
                    "is on sale again. Royal Air Force Typhoons have deployed forward to "
                    "Banak and are on sale from here. The next allocation that rearms is "
                    "before The Bastion's Edge."
                )),
    role="escort",
)
