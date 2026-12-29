"""SR04 - Macquarie Passage. Macquarie Island, 15 December 2028.

The island's resupply is a service window, not a mechanic: HMAS Supply and
Coral Pioneer have to be inside five miles of the Buckles Bay anchorage when
thirty minutes have run, and then come north together to the withdrawal
line. Supply's own rig is a mechanic - she carries a supply system (SEST RAN
Fleet, tuned in integration/common/ras.py), so an escort that comes
alongside can take missiles and torpedoes back - but ships are all it
serves, and the window is what is scored. A Russian boat is closing from
the south-west, its tender is keeping station to the west, and a Bear-F
comes to look. Holding the window is what Broken Supply Line's rearm is
paid with.
"""
from campaign_data import U, F, S, HELO, RECON
from .fields import FIELDS, RAAF_P8, RNZAF_P8, detachment

MISSION = dict(
    code="SR04", series="Southern Reach", seq="SOUTHERN REACH  ·  MISSION 4",
    group="core", num="04", key="Macquarie Passage", place="Macquarie Island",
    intro="HMAS Supply and MV Coral Pioneer in Buckles Bay for the service "
          "window the island's weather allows one day in three, with a Russian "
          "nuclear boat closing and a Bear-F coming to look.",
    special=(
        "Supply and Coral Pioneer must both be inside the five-nautical-mile service area at "
        "the 30-minute check, then reach the withdrawal line together. Completion secures the "
        "ammunition allocation for Broken Supply Line."
    ),
    sender="Commodore Alex Mercer",
    intent=((
        "Supply and Coral Pioneer must both be inside the anchorage's service area at the "
        "30-minute check, then withdraw north together. Protect the ships and the island's "
        "annual resupply while the weather allows work. VICTOR, the Akula reported on the "
        "ridge, is approaching from the south-west, with a Russian Bear reconnaissance flight "
        "in the same sector. RV Akademik Fersman remains outside the engagement authority. "
        "Maintain the screen and do not fire first."
    )),
    date=(2028, 12, 15), time=(7, 10), sea=5, clouds="Overcast", wind="W",
    difficulty=3, minutes=75, centre=(-54.3, 158.3),
    blue_nation="Australia", red_nation="Russia",
    brief=(
        "MACQUARIE ISLAND, morning. SUPPLY and CORAL PIONEER are in "
        "Buckles Bay under the station, with the island's year going ashore "
        "by boat and by helicopter while the weather allows it, which is "
        "about one day in three. This is the day.\\n\\n"
        "The service window is thirty minutes and it runs on the clock, not "
        "on what crosses the beach. SUPPLY's own rig is live while she waits: "
        "an escort that comes inside half a mile of her at twelve knots or "
        "less can take missiles and torpedoes back across - anything up to "
        "an NSM, a Tomahawk or an SM-6 - for as long as her magazines "
        "last. Both ships have to be inside the service "
        "box - five miles around the anchorage - when the window closes; "
        "what you do with them in between is your judgement. Hold it and "
        "your ships are rearmed before their next operation; miss it and "
        "they sail it on what they have. When the thirty minutes are up, both ships come "
        "north together to the withdrawal line.\\n\\n"
        "VICTOR, the Akula HMAS Collins named on the Macquarie Ridge, or one "
        "very like it, is fifty-five miles south-west and closing at twenty knots. The "
        "Russian research vessel AKADEMIK FERSMAN, keeping station west of "
        "the island, is her tender, and a Bear-F is coming up from the "
        "south-west over the anchorage. Its Midas tanker, MIDAS 41, is holding "
        "a track seventy-five miles behind it. The Bear is a reconnaissance "
        "flight until it is not; the tender is a research vessel with a "
        "flag. Your weapons are tight. Hold the window and get everybody "
        "out of it."),
    forces=(
        "HMAS Supply and MV Coral Pioneer at the anchorage, your escort group with its Seahawk "
        "and Poseidon if assigned. The station ashore. Opposing: one Akula closing from the "
        "south-west, its tender to the west, one Bear-F, and an Il-78 Midas tanker holding "
        "behind it to the south-west. A longliner east "
        "of the island and a whale to the north."
    ),
    objectives=[
        ("Service", (
            "Have SUPPLY and CORAL PIONEER inside the service area at 30 minutes, then bring "
            "both to the northern withdrawal line"
        ), "35,-35,Fail,Main"),
        ("Supply", "HMAS Supply must survive", "20,-30,Complete"),
        ("Cargo", "MV Coral Pioneer must survive", "15,-25,Complete"),
        ("Restraint", "Fire on nothing that has not fired: the boat, the Bear, "
                      "its tanker and the tender are not targets", "10,-20,Complete"),
        ("Neutrals", "Harm no fishing boat or whale", "0,-25,Complete"),
    ],
    # Supply AND Coral Pioneer, still inside five miles of Supply's start
    # when the clock reaches thirty minutes (the 03 Lifeline Trigger8 shape),
    # then both to the line sixteen miles north. The line is authored; the
    # reach check takes the thirty minutes at anchor off the window and
    # prices the sea (state 5: Supply made seven knots at flank in the first
    # play test, and the line twenty miles out was a quarter-mile short at
    # the buzzer).
    victory=dict(kind="arrive", units=["support#1", "support#2"], min_units=2,
                 station="support", objective="Service",
                 at=(-54.24, 159.05), radius=12,
                 after=dict(kind="area", units=["support#1", "support#2"],
                            at_unit="support#1", radius=5, min_units=2,
                            after_minutes=30, sets="SR04ServiceHeld",
                            intel=(
                                "SERVICE CONTROL: Both ships are inside the service area at "
                                "the scheduled check. The rendezvous is complete and the next "
                                "ammunition allocation is released. Withdraw SUPPLY and CORAL "
                                "PIONEER north together; continue screening the south-western "
                                "approach."
                            ))),
    fatal=[F("Supply", ["support#1"]), F("Cargo", ["support#2"])],
    neutral_objective="Neutrals",
    win=(
        "The service check is complete and both ships have reached the withdrawal line. The "
        "island's resupply can continue, and the force has secured its next ammunition "
        "allocation."
    ),
    lose="The anchorage is broken. The island gets what was ashore before "
         "the window closed and nothing more until next summer.",
    timeout="{Deadline} minutes and the ships are still south of the "
            "line with a boat somewhere in the bay. Whatever crossed the "
            "beach, the group is not out of the anchorage, and the Bear has "
            "the photographs.",
    stations={
        # Buckles Bay, east of the isthmus, 1 NM off the beach: a coastal
        # station, each hull on its own sea check. The escorts five miles
        # east in open water; the Poseidon's cockpit north; the boat 55 NM
        # south-west routed round the north tip of the island into the bay,
        # in the bay about when the window closes.
        "support": dict(S(-54.50, 158.99, "Service group", heading=20), coastal=True),
        "escort": S(-54.45, 159.12, "Escort", heading=0),
        "flight": S(-54.46, 159.10, "Ship's flight", heading=0, alt=500),
        "mpa": S(-54.10, 158.60, "Maritime patrol", heading=200, alt=12000),
        "station": S(-54.499, 158.937, "Macquarie Island station"),
        "red_sub": S(-54.95, 157.60, "Contact VICTOR", heading=40),
        "tender": S(-54.55, 157.70, "Research vessel", heading=90),
        "bear": S(-55.40, 157.20, "Bear-F", heading=40, alt=8000),
        # The Bear's tanker, 75 NM back down its inbound axis (229 from the
        # Bear): 157-170 NM from every blue unit, beyond the ESSM, the SM-2
        # and the NSM. Only a Hobart's SM-6 reaches that far, and Restraint
        # spares it.
        "tanker": S(-56.22, 155.52, "Midas tanker", heading=140, alt=28000),
        "longliner": S(-54.70, 159.40, "Longliner", heading=30),
        "whale": S(-54.20, 158.90, "Biologic", heading=180),
        "home": FIELDS["hobart"],
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_aor_supply", "support", variant="Variant1",
          name="HMAS Supply", weapons="Tight"),
        U("blue", "merchants-expanded", "civ_ms_mairangi_bay", "support",
          name="MV Coral Pioneer"),
        U("blue", "SEST_RAN_Fleet", "ran_ffh_anzac", "escort", variant="Variant7",
          weapons="Tight"),
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "flight", alt=500, weapons="Tight",
          slot="HeloRecon"),
        U("blue", "p-8-poseidon", "usn_p8", "mpa", squadron="Squadron3", alt=12000,
          weapons="Tight", loadout="ASW", slot="Recon"),
        U("neutral", "_vanilla", "civ_radiostation", "station",
          name="Macquarie Island station"),
        # Hold, not Tight: a Tight boat still fires her anti-ship missiles at
        # a ship the rest of her side has classified, and the Bear is up to
        # do that. The first shot in the south is Broken Supply Line's.
        U("red", "russian-submarines", "wp_ssn_akula", "red_sub", name="Contact VICTOR",
          depth="belowlayer", weapons="Hold",
          route=[(-54.60, 158.60, "belowlayer"), (-54.42, 158.80, "belowlayer"),
                 (-54.45, 159.00, "belowlayer")],
          telegraph=4),
        U("red", "_vanilla", "civ_ms_kommunist", "tender",
          name="RV Akademik Fersman (research vessel, tender)", weapons="Hold",
          route=[(-54.50, 158.00, 0)], telegraph=1),
        # A reconnaissance pass over the anchorage. No field on the map for a
        # Bear: the engine's own rule for a base-less aircraft is unlimited
        # fuel, and the briefing says a Midas is behind it.
        U("red", "_vanilla", "wp_tu-142m", "bear", name="Bear-F 22", alt=8000,
          weapons="Hold", loadout="ASW",
          route=[(-54.50, 159.00, 8000), (-53.80, 159.60, 8000)], telegraph=3),
        # The Midas the Bear came south with, flying a looped refuelling
        # track across the Bear's inbound axis until the clock runs out. An
        # unarmed transport (Role=Airliner), not a combat unit; no field, so
        # the engine's unlimited fuel, and the briefing places it.
        U("red", "il-78", "wp_il-78", "tanker", name="Midas 41", alt=28000,
          weapons="Hold", loadout="Empty",
          route=[(-56.50, 155.96, 28000), (-55.94, 155.09, 28000)], loop=True),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_d", "longliner",
          name="Longliner Macquarie Star (Hobart)", route=[(-54.30, 159.80, 0)], telegraph=2),
        U("neutral", "humpback-whale", "civ_humpback", "whale", name="Biologic GOLF",
          depth="shallow"),
        U("blue", "_vanilla", "airfield_small_1", "home",
          name="Hobart Airport (RAAF detachment)", nation="australia", weapons="Hold",
          extra=detachment(usn_p8=f"{RAAF_P8},2")),
    ],
    resolve={"Service": "victory", "Neutrals": "neutral",
             "Supply": ("protect", "support#1"),
             "Cargo": ("protect", "support#2"),
             "Restraint": ("spare", "bear", "tanker", "tender", "red_sub")},
    declares=["SR04ServiceHeld"],
    window=dict(buy=True, repair=True, rearm=True,
                allow=["ran_ffh_anzac", "ran_ddg_hobart", "ran_mh-60r", "usn_p8",
                       "raaf_mq-4c_triton", "E7A_Wedgetail"],
                flights=[HELO, RECON],
                situation=(
                    "Force allocation before Macquarie Passage. The Wedgetail is released to "
                    "the task group here and recovers at Hobart. There is no further force "
                    "allocation before Broken Supply Line, and its rearm depends on holding the"
                    " service window; the next window is Christmas at Bluff, before Beneath the"
                    " South."
                )),
    role="logistics",
)
