"""SL04 - Service at Sea. Sulu Sea, east of Cagayancillo, 2 November 2028.

The campaign's one scheduled rearm, and it is not free: an MSC-chartered
barge carrier with the task group's ammunition has come down from Subic, and
the group has to go and get it. Her supply system is real (SEST Replenishment
At Sea: half a mile, eight knots, a 300,000-point pool), so a ship that
comes alongside and slows down takes back what it fired at Jolo. The window
is scored as Southern Reach's Macquarie Passage scores its own: the lead ship
inside three miles of her when thirty minutes have run, then the lead ship
north to the withdrawal box with her. Meridian knows she is coming.

If she is sunk she is gone for the rest of the campaign: SL04SupplierLost
keeps her out of The Aborlan Battery, where she would otherwise be waiting
at the anchorage with whatever is left in her. Until 20 Oct 2026 her loss
also ended the mission, so that branch was reachable only in a lost run;
the charter is a scored objective now and the win is the lead ship's
(owner's decision Q8). The rearm is still the transfer alongside: the
service window sets no variable, and no later window rearms on it.
"""
from campaign_data import U, S
from .tables import HELO, ATTACK, HULLS, PARTNERS, RAN, SUPPLY

MISSION = dict(
    code="SL04", series="Sulu Line", seq="SULU LINE  ·  MISSION 4",
    group="core", num="04", key="Service at Sea", place="Sulu Sea",
    intro=(
        "An ammunition charter from Subic at the rendezvous east of Cagayancillo. Go "
        "alongside, take back what Jolo cost, and get her out before Meridian arrives."
    ),
    sender="Naval Forces West",
    intent=((
        "This is the group's rearm, and it is not free. Bring the lead ship within three "
        "miles of the charter and hold her there for thirty minutes, while every ship that "
        "needs it goes alongside at eight knots or less. Then take the lead ship and the "
        "charter north to the withdrawal box. She carries the group's next month. Lose her "
        "and she is not replaced."
    )),
    date=(2028, 11, 2), time=(7, 0), sea=2, clouds="Scattered_1", wind="NE",
    difficulty=3, minutes=120, centre=(8.8, 119.1),
    blue_nation="Philippines", red_nation="China",
    brief=(
        (
            "SULU SEA, 0700. MV SULU PROVIDER, a C8 barge carrier on charter to Military "
            "Sealift Command, is at the rendezvous east of Cagayancillo. She has the task "
            "group's ammunition: 76 mm, MICA, Harpoon and torpedoes, from the stocks the "
            "Seventh Fleet left at Subic.\\n\\nShe is the group's rearm. Her supply system "
            "is live: a ship that comes within half a mile of her at eight knots or less "
            "takes stores across, one ship at a time. Keep your lead ship within three miles "
            "of her for thirty minutes while the others go alongside, then bring the lead "
            "ship north with her to the withdrawal box, twenty miles up.\\n\\nMeridian has "
            "her movement. Three fast attack craft sailed from Cagayancillo at 0500, and the "
            "drone that found "
            "her at first light is due back on station within about five minutes. Naval Forces "
            "West does not think those three are all Meridian has at Cagayancillo. A ship "
            "alongside and slowed down is the easiest "
            "target in the Sulu Sea; keep a screen out while the others replenish, and "
            "put a class on anything fast before you turn the screen to meet it."
        )),
    forces=(
        "Your task group, its aircraft and any supply ships you own. The charter: MV Sulu "
        "Provider, a working supply ship. Opposing: three Meridian fast attack craft and a "
        "spotter drone, with more boats at Cagayancillo. Neutral: an inter-island freighter."
    ),
    special=(
        "The service window: the lead ship within three miles of Sulu Provider at the "
        "thirty-minute check. Supply ships, the Thai detachment and one RAN frigate with her "
        "MH-60R are on sale before this mission."
    ),
    objectives=[
        ("Service", (
            "Hold the lead ship by SULU PROVIDER for thirty minutes, then take the lead ship "
            "north to the withdrawal box"
        ), "35,-35,Fail,Main"),
        ("Charter", "Keep MV Sulu Provider afloat", "20,-30,Complete"),
        ("Raiders", "Sink the Meridian boats", "15,0,None"),
        ("Traffic", "Harm no freighter or banca", "0,-30,Complete"),
    ],
    # The lead ship's arrival, not the charter's: a win with Sulu Provider
    # lost on the way north is a win, and The Aborlan Battery opens without
    # her. The stage's area is where she was placed, so it holds whether or
    # not she is still afloat at the half hour.
    victory=dict(kind="arrive", station="screen#1", min_units=1, at=(9.02, 119.12),
                 radius=6, objective="Service",
                 after=dict(kind="area", units=["screen#1"], at_unit="charter#1",
                            radius=3, min_units=1, after_minutes=30,
                            intel=(
                                "SULU PROVIDER: Thirty minutes. The rendezvous is complete. "
                                "Ships still needing stores may continue alongside; the "
                                "charter is to proceed north to the withdrawal box."
                            ))),
    support_loss=[dict(asset="Sulu Provider", units=["charter#1"], objective="Charter",
                       sets="SL04SupplierLost",
                       intel=(
                           "LOGISTICS REPORT: SULU PROVIDER is lost with her cargo. There is "
                           "no second charter. The group's ammunition from now on is what is "
                           "in its magazines and in its own supply ships."
                       ))],
    neutral_objective="Traffic",
    win=(
        "The group is north at the withdrawal box and the ships that went alongside have "
        "their magazines back. If SULU PROVIDER came through, Naval Forces West will hold "
        "her at Puerto Princesa for the next time the group needs her."
    ),
    lose=(
        "The rendezvous is broken, and the ammunition is still in Sulu Provider's barges or"
        " at the bottom. The group goes on with what is in its magazines."
    ),
    timeout="{deadline_clock}, and SULU PROVIDER is still south of the box. Meridian has her "
            "position for another night.",
    stations={
        # The rendezvous on the proven water east of Cagayancillo; the
        # charter in the middle of it, the group's anchor two miles off.
        "screen": S(8.72, 119.09, "Screen", heading=0),
        "flight": S(8.70, 119.07, "Ship's flight", heading=0, alt=500),
        "strike": S(9.70, 118.80, "Strike flight", heading=180, alt=3000),
        "charter": S(8.71, 119.19, "Sulu Provider", heading=0),
        # The Meridian boats 40 NM south-east, out of Cagayancillo.
        "raiders": S(8.25, 119.75, "Meridian boats", heading=320),
        "drone": S(8.90, 119.60, "Spotter drone", heading=270, alt=9000),
        "freighter": S(9.02, 118.60, "Freighter", heading=90),
        "home": S(9.74, 118.75, "Puerto Princesa"),
    },
    units=[
        U("blue", "euromod-philippines", "pn_ffg-150", "screen", variant="Variant1"),
        U("blue", "philippines-luzon-line", "phl_h-76", "flight", squadron="Squadron2",
          alt=500, loadout="CAS", slot="HeloRecon"),
        U("blue", "philippines-luzon-line", "rok_f-50_ph", "strike", squadron="Squadron1",
          alt=3000, loadout="CAS", slot="Attack"),
        U("blue", "philippines-luzon-line", "rok_f-50_ph", "strike", squadron="Squadron1",
          alt=3000, loadout="CAS", slot="Attack"),
        U("blue", "_vanilla", "civ_ms_c8", "charter", variant="Variant1",
          name="MV Sulu Provider (MSC charter)", weapons="Hold",
          route=[(9.04, 119.12, 0)], telegraph=1),
        U("blue", "_vanilla", "airfield_small_1", "home",
          name="Puerto Princesa (Antonio Bautista Air Base)", nation="Philippines",
          weapons="Hold", air_group=[]),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "raiders", name="Meridian Escort 15",
          nation="Panama", route=[(8.75, 119.25, 0)], telegraph=4),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "raiders", name="Meridian Escort 16",
          nation="Panama", route=[(8.70, 119.30, 0)], telegraph=4),
        U("red", "red-storm-arsenal", "ir_ptg_peykaap_3", "raiders", name="Meridian Escort 17",
          nation="Panama", route=[(8.65, 119.25, 0)], telegraph=4),
        # Back on station at minute 5 (13 Oct, option b). Up from the first
        # second, its radar on Sulu Provider from 27 NM was the track that let
        # the three boats (49 NM of anti-ship reach, 43 NM out) fire on her
        # before the player could put a screen out.
        U("red", "small-medium-uav-series", "usn_ForpostR705", "drone",
          name="Spotter drone", nation="Panama", weapons="Hold",
          route=[(8.80, 119.20, 9000), (8.90, 119.60, 9000)], loop=True, enter=5),
        U("neutral", "_vanilla", "civ_ms_roro_c", "freighter",
          name="MV Lorenzo Hope (Iloilo-Cotabato)", route=[(8.40, 120.60, 0)], telegraph=3),
    ],
    resolve={"Service": "victory", "Traffic": "neutral",
             "Charter": ("protect", "charter#1"),
             "Raiders": ("destroy", "raiders", 3)},
    declares=["SL04SupplierLost"],
    window=dict(buy=True, repair=True, allow=SUPPLY + HULLS + PARTNERS + RAN,
                flights=[HELO, ATTACK],
                situation=(
                    "The second of the three supply-ship sales: Tarlac, Davao del Sur, Chula "
                    "and an MSC barge carrier are on offer, with the Thai detachment and one "
                    "RAN frigate and her MH-60R released from the Arafura. Nothing is rearmed "
                    "here: the rearm is the charter at the rendezvous."
                )),
    role="counterattack",
)
