"""TS11 - Approaches. The western Tasman, 26 February 2029.

The second fleet action: contain what is left of the group off Sydney
while the last movement passes north-east. The flagship destroyer is the
objective that pays; the carrier is the one that changes Southern Cross.
Whichever optional priority was not held, that element is here.
"""
from campaign_data import U, F, S, HELO, RECON, CAP, STRIKE

MISSION = dict(
    code="TS11", series="Tasman Shield", seq="TASMAN SHIELD  ·  MISSION 11",
    group="core", num="11", key="Approaches", place="The western Tasman",
    intro=(
        "Hold the opposing group off while the relief transports pass north-east through the "
        "western Tasman. Secure the passage, sink the Type 052D command ship, and sink "
        "Liaoning if the opportunity permits."
    ),
    sender="Commodore Alex Mercer; Wing Commander Daniel Ward for the "
           "fighter cover and the strike",
    intent=((
        "Bring at least two of the three relief transports to the north-eastern handover. "
        "Sink the Type 052D command ship while protecting that movement; sink Liaoning if the "
        "opportunity permits. The carrier's confirmed loss removes its contribution to the "
        "relief-convoy interception on 2 March. The opposing force also depends on whether the "
        "Auckland and Adelaide detachments were contained. Coordinate the allocated aircraft "
        "without delaying a necessary defensive engagement."
    )),
    date=(2029, 2, 26), time=(11, 40), sea=4, clouds="Broken_2", wind="S",
    difficulty=5, minutes=90, centre=(-39.5, 151.0),
    blue_nation="Australia", red_nation="China",
    brief=(
        "THE WESTERN TASMAN, 39 South, late morning. The last movement - "
        "three transports with the vehicles and stores of New Zealand's "
        "relief detachment - is on 045 for New Zealand with the whole force, "
        "WEDGETAIL 05, and every aircraft it can task: the Seahawk, the "
        "Poseidon, East Sale's F-35As two hundred miles away, "
        "Williamtown's four hundred, and the Super Hornets and Growlers "
        "tasked to strike; one Super Hornet carries two MALD-N decoys, which "
        "the destroyer's radars will take for fighters. TEXACO 71, a USAF KC-46A on the Enhanced Air "
        "Cooperation rotation, holds a tanker track off the New South "
        "Wales south coast, outside the reach of the Type 052D's surface-to-air missiles. "
        "RIVET 21, a USAF RC-135V/W Rivet Joint on the same rotation, holds a track off "
        "Sydney at thirty-one thousand feet with every radar in the group on its screens; "
        "it carries nothing and stays well outside the destroyer's missiles.\\n\\n"
        "The group is eighty miles south-east: LIAONING, the Type 052D "
        "that has commanded it since October, a frigate, a Z-18F and the "
        "destroyer's Z-20 up. Liaoning's deck is still spotting the rest: "
        "expect her Ka-31 up within about five minutes, and three J-15s "
        "with anti-ship missiles and a J-15D forming up beyond her within "
        "about ten. If "
        "Auckland's approaches were not held, the Type 056A and NAN HAI "
        "27 from the Hauraki Gulf have joined it; if Adelaide's were not, "
        "the Type 054A from Gulf St Vincent has too.\\n\\n"
        "Two of three transports into the box north-east. Sink the "
        "destroyer. Sink the carrier if you can. A coastal bulker, a "
        "trawler and the Sydney-Hobart service are in the box. Ninety "
        "minutes, and the strike goes when it is ready, not when the "
        "clock says."),
    forces=(
        "Your whole task group with its Seahawk, Poseidon, fighters and strike aircraft if "
        "assigned, one Super Hornet with two MALD-N decoys; Wedgetail 05; Texaco 71, a USAF KC-46A tanker, off the New South Wales "
        "south coast; Rivet 21, a USAF RC-135 Rivet Joint, off Sydney. Three transports. Neutral: a bulker, a trawler, an airliner. "
        "Opposing: Liaoning, a Type 052D with a Z-20 embarked, a Type 054A, three J-15 with "
        "anti-ship missiles, a "
        "J-15D, a Ka-31, a Z-18F - and a Type 056A with Nan Hai 27, or a second Type 054A, or "
        "both, if Auckland's or Adelaide's approaches were not held."
    ),
    objectives=[
        ("Movement", "Two of three transports into the box north-east",
         "40,-40,Fail,Main"),
        ("Flagship", "Destroy the Type 052D", "20,-10,Fail"),
        ("Carrier", "Destroy Liaoning", "25,0,None"),
        ("Wedgetail", "Keep the Wedgetail flying", "10,-15,Complete"),
        ("Neutrals", "Harm no merchant, trawler or aircraft", "0,-25,Complete"),
    ],
    victory=dict(kind="arrive", station="lift", min_units=2, objective="Movement",
                 transit=14),
    fatal=[F("Movement", ["lift"], 2)],
    neutral_objective="Neutrals",
    win="Two transports in the box, and the ledger says whether the "
        "destroyer that commanded the group since October is on the "
        "bottom. What is left of "
        "the group turns for home, or waits for the relief convoy; the "
        "second of March will show which.",
    lose="Two transports lost in the western Tasman with the relief in "
         "them. The group holds the water and the relief convoy "
         "sails into it anyway.",
    timeout="{Deadline} minutes and the transports are still short of the box "
            "with the group between them and New Zealand. The movement "
            "turns back for Sydney and the relief waits.",
    stations={
        # The transports and escorts on 045; the cockpits and the Wedgetail
        # on the East Sale side; the group 80 NM south-east routed onto the
        # transports with its strike flight ahead; the reinforcing elements
        # closing from north and south, each only if its priority fell.
        "lift": S(-39.70, 150.70, "The last movement", heading=45),
        "escort": S(-39.60, 150.85, "Escort group", heading=45),
        "flight": S(-39.62, 150.83, "Ship's flight", heading=45, alt=500),
        "mpa": S(-39.90, 150.60, "Maritime patrol", heading=135, alt=12000),
        "cap": S(-39.30, 150.70, "Fighter cover", heading=135, alt=30000),
        "attack": S(-39.40, 150.30, "Strike", heading=135, alt=25000),
        "aew": S(-39.20, 150.40, "Wedgetail 05", heading=90, alt=32000),
        # The tanker track off the south coast on Williamtown's side, 269 NM
        # and more from the Type 052D through the whole clock even at 24 kn:
        # her HHQ-9C reaches 260.
        "tanker": S(-35.30, 150.90, "Tanker track", heading=225, alt=26000),
        # The Rivet Joint's track off Sydney, north of the tanker's: 348 NM
        # from the Type 052D, and named in the chart's corner rather than
        # drawn (an unarmed aircraft more than 120 NM from the ships).
        "rivet": S(-34.60, 151.60, "Rivet Joint", heading=270, alt=31000),
        "red_cv": S(-40.40, 152.30, "Protection group", heading=300),
        # Forming up 41 NM beyond its carrier, 122 NM from the escorts, true
        # distance (105 until the opening check counted it): it once started
        # 75-81 NM out, inside its own launch range within a minute or two
        # (first public report, Oct 2026). It joins there at minute 10 (13
        # Oct, option b): at 122 NM the J-15D's YJ-83s (156 NM) still
        # reached the escorts from the first second.
        "red_air": S(-40.79, 153.02, "Strike flight", heading=300, alt=25000),
        "red_helo": S(-40.30, 152.20, "Ka-31 orbit", heading=300, alt=9000),
        "red_dip": S(-40.00, 151.60, "Z-18F dip", heading=300, alt=1500),
        # The flagship's Z-20, 5 NM ahead of the group on its track.
        "red_z20": S(-40.31, 152.21, "Z-20 screen", heading=303, alt=1500),
        "red_north": S(-40.10, 152.60, "Northern element", heading=300),
        "red_south": S(-40.60, 151.80, "Southern element", heading=20),
        "bulker": S(-39.30, 151.60, "Coastal bulker", heading=200),
        "trawler": S(-39.85, 151.20, "Trawler", heading=100),
        "airliner": S(-39.00, 150.50, "Sydney-Hobart", heading=200, alt=35000),
        "williamtown": S(-32.795, 151.834, "RAAF Base Williamtown"),
        "east_sale": S(-38.099, 147.149, "RAAF Base East Sale"),
    },
    units=[
        U("blue", "SEST_RAN_Fleet", "ran_ddg_hobart", "escort"),
        U("blue", "SEST_Allied_Fixes", "ran_mh-60r", "flight", alt=500,
          slot="HeloRecon"),
        U("blue", "p-8-poseidon", "usn_p8", "mpa", squadron="Squadron3", alt=12000,
          loadout="ASW", slot="Recon"),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap", squadron="Squadron2",
          slot="CAP"),
        U("blue", "SEST_RAAF_F-35A_JATM", "raaf_f-35a", "cap", squadron="Squadron2",
          slot="CAP"),
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_fa-18f_blk3", "attack",
          squadron="Squadron8", slot="Attack"),
        # Two ADM-160-N MALD-N decoys (a required mod since 1.0) on the stations
        # the MH_SEAD2 fit hangs the ADM-160B: once launched, each shows the
        # Type 052D's radars and ESM a fighter that is not there.
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_fa-18f_blk3", "attack",
          squadron="Squadron8", slot="Attack", loadout="MNO_FA18F3_MALDN"),
        # Conventional fit: 2029 flies no AIM-260.
        U("blue", "SEST_Growler_NGJ_MALICE", "usn_ea-18g", "attack",
          squadron="Squadron6", slot="Attack", loadout="SEST_SEAD120D"),
        U("blue", "euromod-ran", "E7A_Wedgetail", "aew", name="Wedgetail 05",
          alt=32000, weapons="Hold"),
        # A USAF KC-46A on the Enhanced Air Cooperation rotation, looping a
        # track for Williamtown's F-35As on their 400 NM run south. Not the
        # collection's KC-135: that file is a 1957 KC-135A, a variant the
        # USAF retired in the 1990s.
        U("blue", "kc-46a", "usaf_kc-46a_boom", "tanker", name="Texaco 71",
          alt=26000, weapons="Hold", loadout="Tanker",
          route=[(-35.30, 150.90, 26000), (-35.70, 150.40, 26000)], loop=True,
          telegraph=3),
        # A USAF 55th Wing RC-135V/W on the same rotation, listening to the
        # group's emitters for the strike. Three ESM suites, no stations,
        # nothing to switch off; Hold, and homed on Williamtown. SIGINT is
        # its one fit, an empty hardpoint; the mod ships no name string for
        # it, so SEST Collection Fixes supplies one.
        U("blue", "rc-135-rivet-joint", "boeing_rc135", "rivet", name="Rivet 21",
          squadron="Squadron2", loadout="SIGINT", alt=31000, weapons="Hold",
          route=[(-34.60, 151.20, 31000), (-34.60, 152.00, 31000)], loop=True,
          telegraph=3),
        U("blue", "auxilliary-merchant-pack", "ran_ms_roro_a", "lift",
          name="MV Tasman Relief I (transport)", weapons="Hold"),
        U("blue", "auxilliary-merchant-pack", "ran_ms_jeparit", "lift",
          name="MV Tasman Relief II (transport)", weapons="Hold"),
        U("blue", "re-power-resupply", "civ_ms_freighter_a", "lift",
          name="MV Tasman Relief III (transport)"),
        U("red", "liaoning-type-001", "plan_cv16_liaoning", "red_cv", name="Liaoning", variant="Variant3",
          route=[(-39.90, 151.30, 0)], telegraph=3),
        # Her weapons come on at minute 5: her HHQ-9C reaches 265 NM, and from
        # the first second she held every aircraft above her horizon inside it.
        U("red", "modern-plan-systems", "plan_type_052d_p3", "red_cv",
          name="Type 052D (the flagship)", arm=5,
          route=[(-39.90, 151.30, 0)], telegraph=3),
        U("red", "modern-plan-systems", "plan_type_054a_p5", "red_cv",
          name="Type 054A frigate", route=[(-39.90, 151.30, 0)], telegraph=3),
        # Liaoning's deck is still spotting the strike at the start (13 Oct,
        # option b): the Ka-31 joins at minute 5 and the strike at 10, one
        # formation at one minute - stock's pattern, Pacific Strike 02.
        U("red", "type-003-004-maneuverwarfare", "plan_j-15", "red_air",
          name="Flying Shark 61", loadout="AntiShip",
          route=[(-39.70, 150.70, 20000)], telegraph=3, enter=10),
        U("red", "type-003-004-maneuverwarfare", "plan_j-15", "red_air",
          name="Flying Shark 62", loadout="AntiShip",
          route=[(-39.70, 150.70, 20000)], telegraph=3, enter=10),
        U("red", "type-003-004-maneuverwarfare", "plan_j-15", "red_air",
          name="Flying Shark 63", loadout="AntiShip",
          route=[(-39.70, 150.70, 20000)], telegraph=3, enter=10),
        U("red", "type-003-004-maneuverwarfare", "plan_j-15d", "red_air",
          name="Flying Shark 64", loadout="AntiShip",
          route=[(-39.70, 150.70, 20000)], telegraph=3, enter=10),
        # The group's eye joins at minute 5: up from the first second, its
        # radar on the escorts from 91 NM gave the 052D (1,050 NM of
        # anti-ship reach) and the southern 054A a track before the player
        # had read the plot.
        U("red", "modern-plan-systems", "plan_ka-31", "red_helo", name="Ka-31 eye",
          alt=9000, weapons="Hold", loadout="AEW",
          route=[(-40.00, 151.70, 9000)], telegraph=2, enter=5),
        U("red", "chinese-navy-plan", "plan_z-18f", "red_dip", name="Z-18F dip",
          alt=1500, loadout="ASW"),
        # The Type 052D's embarked Z-20, sweeping 5-20 NM ahead of the group
        # on its track so the flagship steams up to and through it. Its own
        # station, so red_cv#1 and red_cv#2 stay the carrier and the 052D;
        # it starts nearer the 052D than Liaoning, so it homes on her deck.
        U("red", "modern-plan-systems", "plan_z-20f", "red_z20", name="Z-20 flight",
          alt=1500, loadout="ASW",
          route=[(-40.31, 152.21, 1500), (-40.22, 151.93, 1500)], loop=True,
          telegraph=2),
        # The priorities: each element is here only if its approach was
        # not held. The spawns read the victory flags of TS10A and TS10B.
        U("red", "modern-plan-systems", "plan_type_056a", "red_north",
          name="Type 056A corvette (northern element)",
          spawn_if=("TS10ANorthHeld", "IsFalse"),
          route=[(-39.75, 151.30, 0)], telegraph=3),
        U("red", "_vanilla", "wp_agi_okean", "red_north",
          name="Research trawler Nan Hai 27", weapons="Hold",
          spawn_if=("TS10ANorthHeld", "IsFalse"),
          route=[(-39.75, 151.30, 0)], telegraph=3),
        U("red", "modern-plan-systems", "plan_type_054a_p5", "red_south",
          name="Type 054A frigate (southern element)",
          spawn_if=("TS10BSouthHeld", "IsFalse"),
          route=[(-39.80, 150.90, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_ms_bulk", "bulker",
          name="MV Shoalhaven (Newcastle-Melbourne)",
          route=[(-40.50, 151.00, 0)], telegraph=3),
        U("neutral", "_vanilla", "civ_fv_sterntrawler_b", "trawler",
          name="Trawler Ulladulla Pride", route=[(-39.80, 151.70, 0)], telegraph=2),
        U("neutral", "civil-aircraft-airbus", "civ_a320", "airliner",
          name="Sydney-Hobart 1531", airway=(-42.84, 147.51)),  # Hobart
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_williamtown", "williamtown",
          name="RAAF Base Williamtown", nation="australia", weapons="Hold"),
        U("blue", "SEST_RAAF_Bases", "airbase_raaf_east_sale", "east_sale",
          name="RAAF Base East Sale", nation="australia", weapons="Hold"),
    ],
    resolve={"Movement": "victory", "Neutrals": "neutral",
             "Flagship": ("destroy", "red_cv#2", 1),
             "Carrier": ("destroy", "red_cv#1", 1),
             "Wedgetail": ("protect", "aew")},
    declares=["TS11CarrierSunk"],
    flags=[dict(name="TS11CarrierSunk", units=["red_cv#1"],
                intel=(
                    "DAMAGE REPORT: LIAONING confirmed lost. Its contribution to the next "
                    "convoy interception is removed from the air threat assessment. Surface "
                    "ships and submarines remain threats; maintain the escort screen."
                ))],
    window=dict(buy=True, repair=True, rearm=True,
                allow=["ran_ffh_anzac", "ran_ddg_hobart", "ran_opv_arafura",
                       "ran_mh-60r", "usn_p8", "raaf_mq-4c_triton", "E7A_Wedgetail",
                       "raaf_f-35a", "raaf_mq-28a", "usn_fa-18f_blk3", "usn_ea-18g"],
                flights=[HELO, RECON, CAP, STRIKE],
                situation=(
                    "Sydney can repair, rearm and reinforce the force before Approaches. This "
                    "is the final ammunition resupply before Southern Cross; repairs and "
                    "replacement allocations remain available for that last passage."
                )),
    role="fleet",
)
MISSION["victory"]["bearing"], MISSION["victory"]["radius"] = 45, 15
