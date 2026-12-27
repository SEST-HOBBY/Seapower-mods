"""NW02 - Cable Ground. West of Isfjorden, Svalbard, 21 October 2028.

One of Svalbard's two cables to the mainland has been cut in deep water west
of Isfjorden. The repair ship from Tromso has to reach the fault and a
Russian research vessel is sitting on it, with two trawlers that do not
fish and, somewhere to the south-west, the boat that is there to see nobody
interferes with her.

No rearm: the tanker is two days south. The Danish, Dutch and Norwegian
ships join here. Svalbard is not a base (the 1920 treaty): nothing military
is placed ashore, and the nearest field is Banak, 520 NM south-east.
"""
from campaign_data import U, F, S
from .tables import HELO, RECON, SHIPS, PARTNERS

MISSION = dict(
    code="NW02", series="Northern Watch", seq="NORTHERN WATCH  ·  MISSION 2",
    group="core", num="02", key="Cable Ground", place="West of Isfjorden, Svalbard",
    geography="coast",
    intro=(
        "Bring the cable repair ship to the fault west of Isfjorden. A Russian research "
        "vessel is sitting on it with two trawlers that do not fish."
    ),
    sender="Commander Task Force 331, Northwood; the Governor of Svalbard, for the cable",
    intent=((
        "Two and a half thousand people on Svalbard have one cable left. Bring CS Nordkabel "
        "to the fault and keep her there. The research vessel is a Russian state ship and "
        "is not to be sunk: she will leave when the repair ship arrives with an escort. The "
        "trawlers in her company are armed. If they close the repair ship, stop them."
    )),
    date=(2028, 10, 21), time=(11, 0), sea=4, clouds="Broken_3", wind="N",
    difficulty=3, minutes=150, centre=(77.90, 10.50),
    blue_nation="UK", red_nation="Russia",
    brief=(
        (
            "WEST OF ISFJORDEN, 1100. The cable failed on the night of the nineteenth, "
            "twenty miles off the coast in eleven hundred metres of water. CS NORDKABEL "
            "sailed from Tromso the next morning and is with you now, fourteen miles "
            "south of the fault. She makes fourteen knots and has nothing to defend "
            "herself with.\\n\\n"
            "The research vessel AKADEMIK LAZAREV has been over the cable route for eight "
            "days and is on the fault now. Two trawlers out of Barentsburg are in company "
            "with her. A Norwegian fishery inspector who went alongside one of them on the "
            "seventeenth was shown a covered mounting on the foredeck and told to leave.\\n\\n"
            "Bring NORDKABEL within three miles of the fault. Weapons are Free on the "
            "trawlers if they close her, and on any submarine: one was heard south-west of "
            "here yesterday, assessed as an Akula. Do not sink the research vessel. Classify "
            "her if you can; her hull will be in the picture for the rest of the month.\\n\\n"
            "The supply ship for Longyearbyen is outbound from Isfjorden and a Norwegian "
            "trawler is working the shelf edge. There is no field nearer than Banak, and "
            "under the 1920 treaty there will not be one: what flies here flies from a deck "
            "or from the mainland."
        )),
    forces=(
        "Your task group and its flights. In company: the cable repair ship CS Nordkabel. "
        "Opposing: two armed trawlers and one submarine, assessed Akula class. Russian state "
        "ship not to be sunk: the research vessel Akademik Lazarev. Neutral: a supply ship "
        "and a Norwegian trawler."
    ),
    special=(
        "No rearm at this force allocation: the tanker is two days south. The Danish, Dutch "
        "and Norwegian ships are on sale from here."
    ),
    objectives=[
        ("Repair", "Bring CS Nordkabel within three miles of the cable fault",
         "35,-35,Fail,Main"),
        ("Ship", "Do not lose CS Nordkabel", "20,-40,Complete"),
        ("Trawlers", "Sink the two armed trawlers if they close the repair ship",
         "10,0,None"),
        ("Research", "Classify the research vessel", "10,0,None"),
        ("Restraint", "Do not sink the research vessel", "10,-40,Complete"),
        ("Traffic", "Harm no supply ship or fishing vessel", "0,-30,Complete"),
    ],
    victory=dict(kind="arrive", station="cable_ship", min_units=1, at=(78.00, 10.60),
                 radius=3, transit=10, objective="Repair", sets="NWCableRepaired"),
    fatal=[F("Ship"), F("Restraint", ["research"])],
    neutral_objective="Traffic",
    win=(
        "NORDKABEL is over the fault with her grapnel down, and AKADEMIK LAZAREV is hull "
        "down to the south-east. Longyearbyen will have both cables by the weekend."
    ),
    lose=(
        "NORDKABEL is lost, or the research vessel has been sunk. Either way the cable stays "
        "cut, and Moscow has something to say about who did what on the cable ground."
    ),
    timeout="{deadline_clock}, and NORDKABEL is still short of the fault. She will not work "
            "it in the dark with trawlers round her.",
    stations={
        # The fault is 21 NM off Prins Karls Forland's latitude, west of the
        # mouth of Isfjorden (78.1 N, 13.5 E). The repair ship starts 14 NM
        # south of it with the group a mile off her bow. Offsets are kept
        # north-south: the mission file counts an arcminute of longitude as a
        # mile, which at 78 N is nearly five times the true distance. The
        # submarine starts 26 NM west-south-west of the repair ship, true
        # distance, and closes the fault from there: at 77.50 N, 10.15 E she
        # was 16 NM astern of her, weapons free.
        "escort": S(77.78, 10.62, "Task group", heading=5),
        "flight": S(77.80, 10.66, "Ship's flight", heading=5, alt=500),
        "mpa": S(77.40, 10.80, "Poseidon", heading=0, alt=15000),
        "cable_ship": S(77.76, 10.55, "CS Nordkabel", heading=5),
        "research": S(78.01, 10.66, "Research vessel", heading=200),
        # North-east of the research ship, and round her to the east: their
        # old track to the repair ship ran straight over her, and a second
        # missile sent after a trawler already hit flew on into the one ship
        # the mission says to spare (play test, 27 December 2026).
        "trawlers": S(78.10, 10.84, "Trawlers in company", heading=200),
        "red_sub": S(77.66, 8.60, "Submarine datum", heading=50),
        "supply": S(78.08, 11.60, "Supply ship", heading=200),
        "fisher": S(77.55, 11.10, "Norwegian trawler", heading=330),
        "home": S(70.069, 24.974, "Banak air station"),
    },
    units=[
        # Tight, not Free: the brief frees weapons on named targets only, and at
        # Free the escorts sank the ship the mission says to spare within eleven
        # minutes of an untouched start (Steam-version play test, 23 Dec 2026).
        U("blue", "euromod-british", "rn_ff_type23", "escort", variant="Variant7",
          air_group=[], weapons="Tight"),
        U("blue", "euromod-british", "rn_merlin_hm2", "flight", squadron="Squadron1",
          alt=500, loadout="ASW", slot="HeloRecon", weapons="Tight"),
        U("blue", "p-8-poseidon", "usn_p8", "mpa", squadron="Squadron4", alt=15000,
          loadout="ASW", slot="Recon", weapons="Tight"),
        U("blue", "re-power-resupply", "civ_ms_freighter_b", "cable_ship",
          name="CS Nordkabel", nation="Norway", weapons="Hold",
          route=[(78.00, 10.60, 0)], telegraph=3),
        U("blue", "_vanilla", "airfield_small_1", "home", name="Banak air station",
          nation="Norway", weapons="Hold", air_group=[]),
        U("red", "_vanilla", "wp_agi_okean_mod", "research", name="RV Akademik Lazarev",
          weapons="Hold"),
        U("red", "armed-merchantmen", "civ_fv_okean_armed", "trawlers", variant="Variant4",
          loadout="Bofors", name="Trawler Pomor 3", nation="Russia",
          route=[(77.96, 10.76, 0), (77.92, 10.56, 0)], telegraph=3),
        U("red", "armed-merchantmen", "civ_fv_okean_armed", "trawlers", variant="Variant5",
          loadout="Bofors", name="Trawler Pomor 5", nation="Russia",
          route=[(77.94, 10.80, 0), (77.90, 10.60, 0)], telegraph=3),
        U("red", "russian-submarines", "wp_ssn_akula", "red_sub", name="Contact VICTOR",
          depth="belowlayer", radars="False",
          route=[(77.84, 9.70, 0), (77.92, 10.40, 0)], telegraph=2),
        U("neutral", "re-power-resupply", "civ_ms_freighter_a", "supply",
          name="MV Isfjord Supplier (Longyearbyen for Tromso)", nation="Norway",
          route=[(77.60, 11.50, 0), (77.00, 11.80, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_c", "fisher", name="FV Kvitsjoen",
          nation="Norway", route=[(77.70, 11.00, 0)], telegraph=2),
    ],
    resolve={"Repair": "victory", "Traffic": "neutral",
             "Ship": ("protect", "cable_ship"),
             "Trawlers": ("destroy", "trawlers", 2),
             "Research": ("classify", "research", 1),
             "Restraint": ("spare", "research")},
    declares=["NWCableRepaired"],
    window=dict(buy=True, repair=True, allow=SHIPS + ["usn_p8"] + PARTNERS,
                flights=[HELO, RECON],
                situation=(
                    "The Danish frigate, the Dutch ships and the Norwegian Skjolds have "
                    "joined and are on sale beside the Royal Navy's. Damage can be repaired "
                    "here. Nothing rearms: the tanker is two days south, and what the ships "
                    "fired on the barrier line stays fired until The Coast Road."
                )),
    role="escort",
)
