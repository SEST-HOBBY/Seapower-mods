"""Unit ids that only old saves name, and the units they are now.

build_dynamic_campaign.py writes the aliases; SEST_Cross_Deck, which builds before
it, gives the old ids the same flight decks.
"""

# The Chilean Workshop update on 24 October 2026 renamed this class. Old
# Dynamic Campaign Mod saves can still refer to its earlier unit id.
# Keep the legacy definition loadable, but never sell both ids as two ships.
LEGACY_HULL_ALIASES = {"ch_ffg_jvh": "ch_ffg_jacob_van_heemskerck"}
# Euromod - Modern Indian Navy (3807164392) renamed all four of its hulls on
# 17 Dec 2026 "to abide by base-game standards". Same ships, same variant
# numbers (Variant1 is the lead ship in both), so GCO careers saved before the
# rename keep their Indian destroyers and frigates through an alias.
LEGACY_HULL_ALIASES |= {
    "ins_d-63": "ins_ddg_kolkata",
    "ins_d-66": "ins_ddg_visakhapatnam",
    "ins_F-33": "ins_ffg_nilgiri",
    "ins_F-47": "ins_ffg_shivalik",
}
# Three small Workshop items left MNO's required list in 1.2.14 because their
# own authors have retired them (owner, 27 Dec 2026: "Clean up outdated and
# required items list"). Their units go on under the old ids, for careers saved
# with them, as the newer unit of a mod that stays:
#   "Royal Navy Type 23 'Duke Class' Frigate [OLD]" (3378409795): the Sea Wolf
#   ship and the refitted one with Sea Ceptor are Euromod - Modern British
#   Navy's early and LIFEX ships;
#   "Royal Navy Westland Lynx HAS.3 Kitbash [OLD]" (3373356293): its Lynx is
#   that mod's HAS.3; its Wildcat is MNO's own now (own_royal_navy.py);
#   "MORE SU-24M VARIANTS (MERGED WITH REDFOR MOD)" (3716049886): THE REDFOR MOD
#   has its Su-24M2 and Su-24MP, but not the fictional Su-24SM3.
LEGACY_HULL_ALIASES |= {
    "rn_type23": "rn_ff_type23_early",
    "rn_type23_refit": "rn_ff_type23",
}
# The ships of a retired hull in its own order, where the new hull counts them
# differently: a saved "Variant2" stays the same ship.
LEGACY_HULL_SHIPS = {
    "rn_type23": ["Westminster", "Marlborough", "Argyll", "Grafton", "Monmouth", "Montrose"],
    "rn_type23_refit": ["Iron Duke", "Lancaster", "Richmond", "Somerset", "Portland", "St Albans"],
}
# US Naval Aviation renamed its HH-60H on 25 October 2026. The same
# treatment: new campaigns name the current id (RETARGET), and saves made
# before the rename keep their helicopters through an alias.
LEGACY_AIRCRAFT_ALIASES = {"usn_hh-60": "usn_hh-60h", "rn_lynx": "rn_sea_lynx_has3",
                           "wp_su-24sm3": "wp_su-24m2"}
# Euromod-Sea Lynx (3455931957) was reworked whole on 31 Dec 2026 ("Update 1.3:
# Complete rework of the mod!"): its six helicopters went and new ones came
# under other names. Campaigns, saves, other mods' flight decks and Euromod -
# Modern German Navy's own ger_sea_lynx_mk88 (an alias of de_sea_lynx_mk88)
# still name the old ids, so each lives on as the helicopter it is now. The
# rework has no German Lynx: the Mk 88A is a Super Lynx like the Royal Navy's
# HMA.8 of Euromod - Modern British Navy, which also keeps the old loadout
# names (ASW, AntiShip, Empty).
LEGACY_AIRCRAFT_ALIASES |= {
    "de_sea_lynx_mk88": "rn_sea_lynx_mk8",
    "fr_sea_lynx": "fr_lynx_mk2",
    "fr_sea_lynx_4": "fr_lynx_mk4",
    "nl_sea_lynx": "rnn_sh-14b",
    "nl_sea_lynx_D": "rnn_sh-14c",
    "rn_sea_lynx": "rn_lynx_has",
}
# A retired aircraft that stands on another nation's airframe: its squadrons
# keep its own nation and years, and it keeps its own name.
LEGACY_OPERATOR = {
    "de_sea_lynx_mk88": {
        "nation": "Germany", "years": "1981|2026",
        "names": ("Type=ASW Helicopter\nDefault=Sea Lynx MK88A,Sea Lynx MK88A\n"
                  "Squadron1=Marinefliegergeschwader 5\nCallsigns=Squadron1,Phantom\n"),
    },
}
# Old ids that MNO's world campaign itself sold (until 1.2.13), so a running
# career may own them: they keep a value, the one of the unit they are now.
SOLD_BEFORE = ("rn_type23", "rn_type23_refit", "rn_lynx", "wp_su-24sm3",
               "de_sea_lynx_mk88", "fr_sea_lynx", "fr_sea_lynx_4", "nl_sea_lynx", "nl_sea_lynx_D", "rn_sea_lynx")
# How many squadrons a retired aircraft had, where the new one has fewer: a
# saved "Squadron4" must still exist, so the new ones are counted round again.
LEGACY_SQUADRONS = {"rn_lynx": 4, "rn_sea_lynx": 2}
