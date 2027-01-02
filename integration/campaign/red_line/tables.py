"""The campaign's spine: the calendar, the requisition roster, the Task Force
settings, the commander and the air-tasking rows. One place, so the schedule
reads as a schedule and a mission module that disagrees with it fails the
build.
"""

# The mission modules, in campaign order. The builder sorts the spine by
# date, so this order is also the date order.
MODULES = [
    "rl01_trailing_contact", "rlo1_datum", "rl02_routes_they_can_see",
    "rlo2_the_ships_from_the_north", "rl03_the_other_picture", "rlc1_pilot_in_the_water",
    "rl04_the_order_to_withdraw", "rl05_under_the_convergence", "rl06_the_quiet_side",
]

# code: (date, completion points, generation, anchor station)
#
# Every date sits between two things the coalition's campaigns already say
# happened, and none of them lands on a day either of those campaigns flies
# the same water (docs/campaigns/red-line/campaign-bible.md, the timeline).
# Generation "Generated" hands placement of the owned screen to the campaign
# at the anchor; None launches the file as authored - RL05 is a detached
# submarine operation, the way Southern Reach's SR02 is.
#
# The side operations (20 Oct 2026, campaign-upgrade-plan.md section 4.2,
# step RL-1) keep the same rule: Southern Watch flies the 10th and the 13th
# either side of Datum, the 17th and the 20th either side of The Ships from
# the North, and the 23rd and the 25th either side of Pilot in the Water, and
# Southern Reach has not begun (checked against both campaigns' dates, every
# optional and dispatch included). The two optionals are
# flown by a fixed force the mission supplies - the enclave field's Y-9, and
# on the 18th a J-15 pair with it - so nothing the player owns sails. The
# contingency is the screen's own detachment, as Southern Watch's After the
# Wake is, the day after a mission that can cost it hulls.
CALENDAR = {
    "RL01": ((2028, 11, 5), 100, "Generated", "screen"),
    "RLO1": ((2028, 11, 11), 60, None, None),
    "RL02": ((2028, 11, 12), 120, "Generated", "escort"),
    "RLO2": ((2028, 11, 18), 70, None, None),
    "RL03": ((2028, 11, 19), 140, "Generated", "shadow"),
    "RLC1": ((2028, 11, 24), 30, "Generated", "frigate"),
    "RL04": ((2028, 11, 27), 120, "Generated", "escort"),
    "RL05": ((2028, 12, 27), 80, None, None),
    "RL06": ((2029, 1, 19), 0, "Generated", "decoy"),
}

TASKFORCE = dict(
    Enabled="True",
    TaskForceRequireFlagship="False",
    DefaultTaskForceName="Carrier Group Screen",
    TaskForceNameOptions="Carrier Group Screen|Escort Division|Protection Group Screen",
    CommanderSettingsFile="commander_settings.ini",
    RosterFile="player_task_force_roster.ini",
    TaskForceDifficultyPresets="Supported|Standard|Veteran",
    DefaultTaskForceDifficultyPreset="Standard",
    StartingPoints="1000",
    PointCap="1500",
    ShipIncludesAirwing="False",
    PurchaseLoadouts="True",
    CSARPointModifier="10",
    CrewSkillInitial="Trained",
    CrewSkillThresholds="Trained:1|Seasoned:4|Veterans:9|Ultra:16",
    UnitDecommissionPointReturnModifier="0.25",
    UnitDismissPointReturnModifier="0.5",
    DamageToAllowRepair="Light,Moderate",
    DamageToDisallowRepair="Heavy",
    RepairPointsCost="Light,0.1|Moderate,0.25",
)

DIFFICULTIES = [
    ("Supported", 1250, 1500, "0.75"),
    ("Standard", 1000, 1500, "1"),
    ("Veteran", 850, 1250, "1.25"),
]

# The requisition roster: the carrier group's screen and what flies from it.
# Fictional prices; real variant and squadron names, checked by the builder
# against the winning files.
#
# Not for sale, on purpose: Fujian and Liaoning (the group's carriers are the
# thing the screen protects, placed and named where a mission needs one), the
# submarines (every boat operation is authored and named), the Z-18F
# (allocated where the story puts it), and the Type 052D (its thousand-mile
# hypersonic has no place in a campaign won by restraint). The replenishment
# ships were on that list until 21 Oct 2026; they are on sale now, from
# RESERVE_FLEET below, and The Order to Withdraw's own Type 901 is not.
ROSTER = [
    dict(unit="plan_type_054a_p5", picks=["Variant1", "Variant2", "Variant3", "Variant4"],
         points=280,
         note="the everyday escort; supports the Z-9 family on its deck"),
    # Modern PLAN Systems' Type 054B (16 Dec 2026): Luohe (545) and Qinzhou
    # (555), both in service since 2025. HQ-16C, YJ-83A and Yu-8 only, so it
    # keeps the restraint the 052D is left out for.
    dict(unit="plan_type_054b_p1", picks=["Variant1", "Variant2"], points=330,
         note="the 054A's successor; a larger hull with the same weapons family"),
    dict(unit="plan_ddg_luda_typ_051dt", picks=["Variant1", "Variant2"], points=160,
         note="an older destroyer the northern screen still has"),
    dict(unit="plan_em_sovremenny", picks=["Variant1", "Variant2"], points=320,
         note="the northern screen's; the story sold it in the north only until "
              "21 Oct 2026, and one owned sails south"),
    # Modern PLAN Systems' Type 052B (2 Jan 2027): an air defence destroyer of
    # medium range, with no long-range missile to break the restraint.
    dict(unit="plan_type_052b_2019", picks=["Variant1", "Variant2"], points=300,
         note="Guangzhou and Wuhan, the South Sea Fleet's older destroyers, refitted"),
    dict(unit="plan_type_056a", picks=["Variant1", "Variant2", "Variant3"], points=120,
         note="the protection group's corvette; the story sold it in the south only "
              "until 21 Oct 2026"),
    dict(unit="plan_z-9c", picks=["Squadron1"], points=20,
         note="the frigate's flight; the 054A deck lists the Z-9C, D and F"),
    dict(unit="plan_y-9fq", picks=["Squadron1"], points=50,
         note="maritime patrol out of the enclave field; its rows are in the north"),
    dict(unit="plaaf_kj-500", picks=["Squadron1"], points=70,
         note="land-based airborne early warning; matches the Recon row's AEW fit"),
    dict(unit="plan_j-15", picks=["Squadron1", "Squadron2"], points=40,
         note="carrier-capable; recovers on the enclave field when no deck is placed"),
    dict(unit="plan_j-15d", picks=["Squadron1"], points=45),
]

# The PLAN's own Type 901 and 903A replenishment ships (allied_fleet.
# PLAN_SUPPORT, which this commander calls on in place of an allied fleet),
# on sale from the first force allocation, Trailing Contact's: the owner's
# decision of 21 Oct 2026, retiring the Open Allocation version, which sold
# them from there. They are the group's own supply ships, not allies, and
# sell with the same-nation discount. The hulls a mission places are not
# sold - The Order to Withdraw's 901 and Southern Reach's (Variant1 of
# each) - so the 901 sells one hull and the 903A three
# (mission_depth.apply_reserve). The same day (step 2) the opening opened
# the whole roster: every force allocation from Trailing Contact's offers
# all of it with the two supply ships, as the version did, so the story's
# northern and southern lists below (NORTH_HULLS, SOUTH_HULLS) no longer
# bound what is sold. The owner accepted the version's behaviour: a
# Sovremenny can be bought for the south and a 056A in the north, and the
# J-15, J-15D, KJ-500 and Y-9 at the first window, before a row can fly
# them (mission_depth.open_from).
RESERVE_FLEET = dict(opens="RL01")

# Air-tasking rows in the fit vocabulary of the aircraft this roster sells.
# Southern Watch's rows name RAAF and US Navy fits (MurderHornetCAP,
# ASWPatrol) that no aircraft here defines, and the builder's flight check
# refuses a row that offers a fit nothing in it can fly. The Z-9C declares
# ASW and MPA as well as SAR, so it matches the Recon filter too and every
# Recon row has to carry a fit it flies.
HELO = "HeloRecon|Ship's Flight|SAR|1|ASWKiller/ASWHunter"
RECON = "Recon|Maritime Patrol|MPA/ASW/ESM/AEW|1|ASW/ASWKiller/ASWHunter/AEW"
CAP = "CAP|Combat Air Patrol|Fighter|2|AirToAir/AirToAirIntercept"

# The purchase windows, by stage. The variants come from ROSTER, never
# restated. These are the story's lists: since 21 Oct 2026 every window
# offers the whole roster (RESERVE_FLEET above), and they are what a build
# without RESERVE_FLEET would sell.
NORTH_HULLS = ["plan_type_054a_p5", "plan_type_054b_p1", "plan_ddg_luda_typ_051dt",
               "plan_em_sovremenny", "plan_z-9c"]
NORTH_AIR = ["plan_y-9fq"]
CARRIER_AIR = ["plan_j-15", "plan_j-15d", "plaaf_kj-500"]
SOUTH_HULLS = ["plan_type_052b_2019", "plan_type_054a_p5", "plan_type_054b_p1", "plan_type_056a", "plan_z-9c"]

# The commander. CommanderNations and the name pool are the game's own
# (language_en/ui.ini [Names_China]). The default name is invented, put
# together from that pool (last name Cao, first Ming, middle Yuan) the way
# the game builds one, and searched for before it was used - in English and
# in Chinese characters, with "navy", "PLA" and the flag ranks - with no
# naval officer of that name found. The player can change it on the
# commander screen, and the prose never uses it: he is "the group
# commander" on every page and in every briefing.
#
# The ladder is the Chinese navy's officer ranks with their NATO grades.
# The game ships rank insignia and navy emblems for the United States,
# Japan and Australia only (Pacific Strike's commander_settings.ini), so the
# image field of every rank is empty. The navy emblem is the PLAN naval
# ensign (public domain, from the MNO Gallery's flag set), which
# build_pack.py writes to the path below - SEST_EMBLEMS there. How the
# commander screen draws an empty insignia is on the test card. Level 8 is
# Rear Admiral, the rank a two-carrier group is given.
COMMANDER = """[CommanderSettings]
CommanderNations=China
CommanderDefaultNation=China
CommanderNameDefaultChina=Cao Mingyuan
CommanderNamePoolChina=Names_China
CommanderStartingRankLevel=8
SameNationUnitDiscount=0.2

NavyNameChina=People's Liberation Army Navy
NavyEmblemChina=ui/campaign/navy_emblems/sest_plan_emblem.png

[OfficerRanks]
China=Ensign,ENS,OF-1,1,|Lieutenant Junior Grade,LTJG,OF-1,2,|Lieutenant,LT,OF-2,3,|Lieutenant Commander,LCDR,OF-3,4,|Commander,CDR,OF-4,5,|Captain,CAPT,OF-5,6,|Senior Captain,SCAPT,OF-6,7,|Rear Admiral,RADM,OF-7,8,|Vice Admiral,VADM,OF-8,9,|Admiral,ADM,OF-9,10,
"""
