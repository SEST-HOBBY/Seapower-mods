"""The campaign's spine: the calendar, the requisition roster, the Task Force
settings, the commander and the air-tasking rows. One place, so the schedule
reads as a schedule and a mission module that disagrees with it fails the
build.

What the collection can field for a Royal Navy led NATO task group in the
High North in 2028: the Type 45 and Type 23 with their Merlin and Wildcat
flights, a Tide-class tanker, the Danish Iver Huitfeldt class, the Dutch
De Zeven Provincien and Karel Doorman classes, the Norwegian Skjold class,
and the Royal Air Force's Poseidon and Typhoon. The Type 26 (HMS Glasgow
alone is due by October 2028), the Danish Absalon class and the Norwegian
F-35A came with later mods and joined the roster on 2 Jan 2027. There is no
Fridtjof Nansen class and no Norwegian P-8 airframe of its own (the Poseidon
file carries a Norwegian squadron, which the missions place). The Type 31 is
left out: the Ministry of Defence gives it only "by the end of this decade".

The rule this campaign is built around: the tanker is the campaign. Bodo
and Tromso are two days' steaming from the Bear Gap, so the group rearms
only where a mission says its Tide-class tanker has come up (NW01, NW03,
NW05), and the tanker is sold only in those windows.
"""

# The mission modules, in campaign order. The builder sorts the spine by
# date, so this order is also the date order.
MODULES = [
    "nw01_the_bear_gap", "nw02_cable_ground", "nw03_the_coast_road",
    "nw04_under_the_gap", "nw05_the_bastion_edge", "nw06_north_cape",
]

# code: (date, completion points, generation, anchor station)
#
# The same six weeks as Southern Watch, Sulu Line and Makran Line (October to
# November 2028), at the top of the map: America's ready combat power is in
# the western Pacific, and the Northern Fleet tests what is left between the
# North Cape and Svalbard. NW04 is a detached submarine operation flown by an
# authored boat (generation None), the way Makran Line's Hangor is: the
# roster sells no submarine.
CALENDAR = {
    "NW01": ((2028, 10, 14), 100, "Generated", "screen"),
    "NW02": ((2028, 10, 21), 120, "Generated", "escort"),
    "NW03": ((2028, 10, 28), 120, "Generated", "escort"),
    "NW04": ((2028, 11, 4), 80, None, None),
    "NW05": ((2028, 11, 11), 140, "Generated", "screen"),
    "NW06": ((2028, 11, 18), 0, "Generated", "screen"),
}

TASKFORCE = dict(
    Enabled="True",
    TaskForceRequireFlagship="False",
    DefaultTaskForceName="Task Group 331",
    TaskForceNameOptions="Task Group 331|Bear Gap Task Group|Northern Watch Group",
    CommanderSettingsFile="commander_settings.ini",
    RosterFile="player_task_force_roster.ini",
    TaskForceDifficultyPresets="Supported|Standard|Veteran",
    DefaultTaskForceDifficultyPreset="Standard",
    StartingPoints="1200",
    PointCap="1900",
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
    ("Supported", 1500, 1900, "0.75"),
    ("Standard", 1200, 1900, "1"),
    ("Veteran", 1000, 1600, "1.25"),
]

# The requisition roster. Fictional prices, on allied_fleet.py's scale; real
# variant and squadron names, checked by the builder against the winning
# files. Royal Navy and Royal Air Force units take the same-nation discount;
# the Danish, Dutch and Norwegian ships cost their listed price.
ROSTER = [
    dict(unit="rn_ddg_type45_26", picks=["Variant3", "Variant5"], points=460,
         note="the Type 45: the group's area air defence, Sea Viper"),
    # Variant7, HMS Richmond, is the hull every mission is generated on. She is
    # not one the allied fleet sells in Southern Watch or Southern Reach
    # (allied_fleet.py), so placing her here takes nothing off their rosters.
    dict(unit="rn_ff_type23", picks=["Variant7", "Variant3", "Variant8", "Variant9",
                                     "Variant10", "Variant11", "Variant12"], points=260,
         note="the Type 23 after her life extension: towed array, Sea Ceptor, a Merlin's deck"),
    dict(unit="rn_ffg_type26_asw", picks=["Variant1"], points=400,
         note="HMS Glasgow, the first Type 26, on her first operational deployment"),
    dict(unit="rn_aor_tide", picks=["Variant1", "Variant2", "Variant3", "Variant4"],
         points=160,
         note="SUPPLY: the Tide-class tanker; on sale only where the story brings her up"),
    dict(unit="rn_merlin_hm2", picks=["Squadron1", "Squadron2"], points=25,
         note="Merlin HM2, 814 or 820 Naval Air Squadron; the group's dipping sonar"),
    dict(unit="rn_wildcat", picks=["Squadron1", "Squadron2"], points=18,
         note="Wildcat HMA2; anti-ship missiles and a light torpedo"),
    dict(unit="hdms_iver_huitfeldt", picks=["Variant2", "Variant3"], points=400,
         note="the Royal Danish Navy's Iver Huitfeldt class; air defence"),
    dict(unit="hdms_absalon", picks=["Variant3", "Variant4"], points=260,
         note="Absalon and Esbern Snare, frigates since 2020; anti-submarine, a big deck"),
    dict(unit="rnn_ddg_zeven_mlu", picks=["Variant1", "Variant2"], points=430,
         note="the Royal Netherlands Navy's De Zeven Provincien class; air defence"),
    dict(unit="rnn_ffg_karel_eol", picks=["Variant1", "Variant2"], points=240,
         note="the Karel Doorman class; anti-submarine"),
    dict(unit="knm_cor_skjold", picks=["Variant1", "Variant2", "Variant3", "Variant4",
                                       "Variant5", "Variant6"], points=130,
         note="the Royal Norwegian Navy's Skjold class; fast, eight NSM, for the coast"),
    dict(unit="usn_p8", picks=["Squadron4"], points=60,
         note="Royal Air Force Poseidon MRA1 out of Andoya or Banak"),
    dict(unit="raf_ef2000_fgr4_late", picks=["Squadron1", "Squadron2"], points=45,
         note="Royal Air Force Typhoon FGR4, forward at Evenes and Banak"),
    dict(unit="nor_f-35a", picks=["Squadron1"], points=65,
         note="Royal Norwegian Air Force F-35A, on alert at Evenes"),
]

# Air-tasking rows in the fit vocabulary of the aircraft this roster sells.
# The Merlin declares ASW, MPA and SAR and carries ASW and ASWHunter; the
# Wildcat declares ASW, AsuW and MPA and carries ASW and AntiShip. The
# Poseidon declares MPA, ASW, Bomber and ESM; the Typhoon Fighter and Bomber.
HELO = "HeloRecon|Ship's Flight|ASW|1|ASW/ASWHunter"
RECON = "Recon|Maritime Patrol|MPA|1|ASW/AntiShip"
CAP = "CAP|Combat Air Patrol|Fighter|2|AirToAir/AirToAirLongRange"

# The purchase windows, by stage. The tanker is on sale only in NW01, NW03
# and NW05; a tanker that is sunk is gone until the next of them.
SUPPLY = ["rn_aor_tide"]
SHIPS = ["rn_ddg_type45_26", "rn_ff_type23", "rn_merlin_hm2", "rn_wildcat"]
OPENING = SHIPS + SUPPLY + ["usn_p8"]
# The partner navies join from the second week; the Typhoons deploy forward
# to Norway from the third.
PARTNERS = ["rn_ffg_type26_asw", "hdms_iver_huitfeldt", "hdms_absalon",
            "rnn_ddg_zeven_mlu", "rnn_ffg_karel_eol",
            "knm_cor_skjold"]
AIR = ["raf_ef2000_fgr4_late", "nor_f-35a"]
WHOLE = SHIPS + ["usn_p8"] + PARTNERS + AIR

# The commander. CommanderNations is the game's own key (nations.ini UK), the
# name pool the game's own [Names_UK], the emblem the game's own
# rn_emblem.png (stock since 0.9.0), and the ladder SEST's Royal Navy one
# (service_awards.UK_RANKS, with the game's own insignia). The default name
# is service_awards.NATION_SETTINGS' for the UK, an invented one; the prose
# never uses it: the player is "the task group commander" on every page.
# Level 7 is Commodore, the rank a task group of this size is given.
_INS = "ui/campaign/officer_ranks/uk/insignia_"
COMMANDER = f"""[CommanderSettings]
CommanderNations=UK
CommanderDefaultNation=UK
CommanderNameDefaultUK=Julian Northcott
CommanderNamePoolUK=Names_UK
CommanderStartingRankLevel=7
SameNationUnitDiscount=0.2

NavyNameUK=Royal Navy
NavyEmblemUK=ui/campaign/navy_emblems/rn_emblem.png

[OfficerRanks]
UK=Midshipman,MID,OF-D,1,|Sub-Lieutenant,SLT,OF-1,2,|Lieutenant,LT,OF-2,3,{_INS}lt.png|Lieutenant Commander,LT CDR,OF-3,4,{_INS}lcdr.png|Commander,CDR,OF-4,5,{_INS}cdr.png|Captain,CAPT,OF-5,6,{_INS}capt.png|Commodore,CDRE,OF-6,7,{_INS}cdre.png|Rear Admiral,RADM,OF-7,8,{_INS}radm.png|Vice Admiral,VADM,OF-8,9,{_INS}vadm.png|Admiral,ADM,OF-9,10,{_INS}adm.png
"""
