"""NW01 - The Bear Gap. South of Bear Island, 14 October 2028.

The opening: the task group takes station on the barrier line between the
North Cape and Bear Island two days after a Norwegian coastguard ship was
torpedoed there. The boat that did it, an improved Kilo, is still on the
line. A Northern Fleet intelligence ship and an Il-38N are watching the
group arrive, and neither has fired at anyone.

The opening window sells the Royal Navy's ships, their flights, the tanker
and the Poseidon; the partner navies join from Cable Ground. The tanker has
come up with the group, so this window rearms.
"""
from campaign_data import U, F, S
from .tables import HELO, RECON, OPENING

MISSION = dict(
    code="NW01", series="Northern Watch", seq="NORTHERN WATCH  ·  MISSION 1",
    group="core", num="01", key="The Bear Gap", place="South of Bear Island",
    geography="coast",
    intro=(
        "Take station on the barrier line between the North Cape and Bear Island, and find "
        "the submarine that sank a Norwegian coastguard ship there two days ago."
    ),
    sender="Commander Task Force 331, Northwood",
    intent=((
        "KV Barentshav was torpedoed on this line and the boat that did it has not left. "
        "Find her and sink her: until she is gone nothing can hold the gap. The intelligence "
        "ship and the patrol aircraft are Russian state units that have fired at nobody. "
        "They are to be watched, classified and left alone. Russia wants a picture of a "
        "NATO ship firing first. Do not give it one."
    )),
    date=(2028, 10, 14), time=(9, 30), sea=4, clouds="Overcast", wind="NW",
    difficulty=3, minutes=120, centre=(72.60, 21.50),
    blue_nation="UK", red_nation="Russia",
    brief=(
        (
            "SOUTH OF BEAR ISLAND, 0930. Two days ago the Norwegian coastguard ship KV "
            "BARENTSHAV was torpedoed forty miles south of Bear Island, inside the zone "
            "Russia has declared closed 'for navigation safety'. Thirty-one of her crew were "
            "recovered. Moscow says she struck a mine left from another war.\\n\\n"
            "She did not. A diesel-electric submarine, assessed as an improved Kilo of the "
            "Northern Fleet, has been heard twice on the line since, most recently eight "
            "hours ago by a Norwegian Poseidon, thirty miles north of your station and moving "
            "slowly south. She is the reason no merchant ship has crossed the gap since the "
            "twelfth.\\n\\n"
            "Find her and sink her. Weapons are Free on the submarine only. A Vishnya-class "
            "intelligence ship is north of you and an Il-38N patrol aircraft is working the "
            "line from the east. Neither has fired at anyone. Classify the intelligence ship "
            "if you can; fire on neither.\\n\\n"
            "Norwegian trawlers are fishing the bank south of the island, and a bulk carrier "
            "out of Murmansk is westbound for Rotterdam. Banak is open to your helicopters "
            "and to the Poseidon."
        )),
    forces=(
        "Your task group, with its helicopter and a Poseidon if you have bought them. "
        "Opposing: one improved Kilo-class submarine. Russian state units not to be engaged: "
        "a Vishnya-class intelligence ship and an Il-38N. Neutral: two Norwegian trawlers and"
        " a bulk carrier. Banak air station is open to your aircraft."
    ),
    special=(
        "The tanker has come up with the group: this force allocation rearms. The next that "
        "does is before The Coast Road. The Danish, Dutch and Norwegian ships join from "
        "Cable Ground."
    ),
    objectives=[
        ("Boat", "Find and sink the submarine on the barrier line", "40,-40,Fail,Main"),
        ("Collector", "Classify the intelligence ship", "10,0,None"),
        ("Restraint", "Fire on neither the intelligence ship nor the patrol aircraft",
         "15,-40,Complete"),
        ("Traffic", "Harm no trawler or merchant ship", "0,-30,Complete"),
    ],
    victory=dict(kind="destroy", stations=["red_sub"], min_units=1, objective="Boat",
                 sets="NWKiloSunk"),
    fatal=[F("Restraint", ["agi", "bear"])],
    neutral_objective="Traffic",
    win=(
        "The submarine is gone and the line is yours. The intelligence ship has turned east "
        "with everything she recorded, and the first merchant ship in three days has asked "
        "Vardo for a routing across the gap."
    ),
    lose=(
        "A Russian state ship or aircraft that had fired at nobody has been destroyed, or a "
        "ship that was what she said she was. Moscow has its picture."
    ),
    timeout="{deadline_clock}, and the submarine is still on the line. The gap stays closed "
            "to everyone but her.",
    stations={
        # The barrier line runs north-west from the North Cape (71.2 N,
        # 25.8 E) to Bear Island (74.4 N, 19.0 E). The group is on it 110 NM
        # south of the island; the boat 30 NM north, coming south. Offsets are
        # kept north-south: the mission file counts an arcminute of longitude
        # as a mile, which at 72 N is three times the true distance.
        "screen": S(72.55, 21.00, "Task group", heading=50),
        "flight": S(72.57, 21.06, "Ship's flight", heading=50, alt=500),
        "mpa": S(72.25, 21.80, "Poseidon", heading=20, alt=15000),
        "red_sub": S(73.05, 21.45, "Submarine datum", heading=190),
        "agi": S(73.00, 20.70, "Intelligence ship", heading=170),
        "bear": S(73.30, 25.20, "Il-38N", heading=260, alt=3000),
        "trawlers": S(72.25, 20.60, "Trawlers", heading=300),
        "bulker": S(72.15, 21.90, "Bulk carrier", heading=265),
        "home": S(70.069, 24.974, "Banak air station"),
    },
    units=[
        # Tight, not Free: the brief frees weapons on named targets only, and at
        # Free the escorts sank the ship the mission says to spare within eleven
        # minutes of an untouched start (Steam-version play test, 23 Dec 2026).
        U("blue", "euromod-british", "rn_ff_type23", "screen", variant="Variant7",
          air_group=[], weapons="Tight"),
        U("blue", "euromod-british", "rn_merlin_hm2", "flight", squadron="Squadron1",
          alt=500, loadout="ASW", slot="HeloRecon", weapons="Tight"),
        U("blue", "p-8-poseidon", "usn_p8", "mpa", squadron="Squadron4", alt=15000,
          loadout="ASW", slot="Recon", weapons="Tight"),
        U("blue", "_vanilla", "airfield_small_1", "home", name="Banak air station",
          nation="Norway", weapons="Hold", air_group=[]),
        U("red", "red-storm-arsenal", "wp_ss_improved_kilo", "red_sub",
          name="Contact KILO", depth="belowlayer", radars="False",
          route=[(72.80, 21.30, 0), (72.50, 21.10, 0)], telegraph=2),
        U("red", "the-redfor-mod", "wp_ssv_vishnya", "agi", name="Intelligence ship",
          weapons="Hold", route=[(72.72, 20.80, 0)], telegraph=2),
        U("red", "the-redfor-mod", "wp_il-38n", "bear", squadron="Squadron1",
          name="Il-38N", alt=3000, weapons="Hold", loadout="ASW",
          route=[(73.00, 22.00, 3000), (72.50, 23.50, 3000), (73.30, 25.20, 3000)],
          loop=True),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_a", "trawlers",
          name="FV Nordkappjenta", nation="Norway", route=[(72.35, 20.30, 0)],
          telegraph=2),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_b", "trawlers",
          name="FV Havbris", nation="Norway", route=[(72.10, 20.50, 0)], telegraph=2),
        U("neutral", "_vanilla", "civ_ms_bulk", "bulker",
          name="MV Kola Trader (Murmansk for Rotterdam)", nation="Liberia",
          route=[(72.10, 20.00, 0), (71.90, 18.00, 0)], telegraph=3),
    ],
    resolve={"Boat": "victory", "Traffic": "neutral",
             "Collector": ("classify", "agi", 1),
             "Restraint": ("spare", "agi", "bear")},
    declares=["NWKiloSunk"],
    window=dict(buy=True, repair=True, rearm=True, allow=list(OPENING),
                flights=[HELO, RECON],
                situation=(
                    "Northwood has released Task Group 331. Choose its ships and their "
                    "flights: the Type 45, the Type 23, their Merlins and Wildcats, a "
                    "Tide-class tanker and a Royal Air Force Poseidon. The tanker has come "
                    "up with the group, so this allocation rearms; the next that does is "
                    "before The Coast Road. The Danish, Dutch and Norwegian ships join from "
                    "Cable Ground."
                )),
    role="opening",
)
