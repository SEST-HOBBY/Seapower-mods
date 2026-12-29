"""European partners' aircraft and weapon fits for own_aircraft.OWN.

Asked for on 27 December 2026: Taurus, Storm Shadow, Meteor and JASSM-ER for the
European air forces, with the special units that go with them. Every entry is an
#!alias of an aircraft the collection already has, like the rest of OWN. No
round is new: each fit names the missile of an author's mod.

Every fit has one of three labels:

    in service   the nation flies this aircraft with this weapon
    ordered      signed for, and due around October 2028
    what-if      approved, tested or planned, but not signed for or not cleared by 2028

    aircraft                  fit                         label
    ger_tornado_ids           Taurus x2                   in service
    am_tornado_ids_95         Storm Shadow x2             in service (modern-aircraft/review_europe.py)
    ita_ef2000_fgr4_late      Storm Shadow x2             in service
    raf_ef2000_fgr4_late_41   Storm Shadow x2, Meteor x4  in service (both cleared; the mix is ours)
    ger_ef2000_fgr4_late_ek   AARGM x2                    ordered (certification planned for 2030)
    ger_f-35a                 JASSM-ER x2                 ordered
    nld_f-35a, pol_f-35a      JASSM-ER x2                 ordered
    nor_f-35a                 JSM                         in service
    dnk_f-35a                 JASSM-ER x2                 what-if (US approval of June 2026)
    ita_f-35a                 JASSM-ER x2, Meteor x2      what-if (US approval of December 2025; tests)
    raf_f-35b, ita_f-35b      Meteor x2                   what-if (planned for the end of the decade)

Left out for want of a source: Storm Shadow on the F-35 (it will not be fitted),
Taurus on the F-35, Brimstone on the Italian Eurofighter, and AIM-260 and
AIM-424 on the partners' F-35s.

Sources
    Taurus, Tornado      https://en.wikipedia.org/wiki/Panavia_Tornado (ASSTA 1)
                         https://www.airhistory.net/photo/255320/4534 (two on 45+34 at Buechel)
    GBU-54, Tornado      https://boeing.mediaroom.com/2008-07-24-Boeing-Laser-JDAM-Achieves-1st-International-Sale
                         https://www.bundeswehr-journal.de/2020/praezisionsmunition-gbu-54-fuer-den-eurofighter/
    Storm Shadow         https://en.wikipedia.org/wiki/Storm_Shadow
                         https://en.wikipedia.org/wiki/Eurofighter_Typhoon (Phase 2 Enhancements)
    Eurofighter EK       https://www.airbus.com/en/newsroom/press-releases/2023-11-airbus-to-make-eurofighter-fit-for-electronic-combat
    JASSM-ER, Germany    https://www.shephardmedia.com/news/air-warfare/germany-sets-sight-on-jassm-extended-range-cruise-missiles-from-us/
    JASSM-ER, NL and PL  https://www.janes.com/osint-insights/defence-news/defence/us-contracts-jassm-missiles-for-european-customers
    JASSM-ER, Denmark    https://armyrecognition.com/news/aerospace-news/2026/denmark-f35-jassm-er-missile-842-million-deal-russia-threat
    JASSM-ER, Italy      https://defensemirror.com/news/40668
    JSM, Norway          https://www.regjeringen.no/en/aktuelt/norway-unveils-its-first-new-super-missile-jsm-and-celebrates-delivery-of-all-52-f-35-fighter-jets/id3098456
    Meteor, F-35         https://www.raf.mod.uk/news/articles/meteors-first-flight-on-an-f-35b/
                         https://breakingdefense.com/2025/12/f-35as-inch-closer-to-carrying-meteor-missiles-after-pivotal-ground-tests

To see in the game: how the missiles sit on the pylons (the export has no
meshes; the places are the authors' own stations for stores of the same class).
"""

# The partners' F-35As are aliases of the Block 4 F-35A of Euromod's Royal
# Australian Navy mod (3820759806). Until MNO 1.2.16 they named raaf_f-35a. The
# collection has two aircraft of that id, and the published MNO leaves out the one
# the fits were written for (a retired mod's; integration/edition), so in the game
# they met the other one: its stations and weapon systems are numbered differently,
# and most fits loaded empty (a player's report, 28 December 2026). The Block 4 id
# exists once, here and on Steam, and its file has places for every store below.
#
# Weapon system 1 is the bay: stations 1 and 3 on the doors, 2 and 4 inside.
# Weapon system 4 is outside: 1 and 2 the wing tips, 3 and 4 the outer pylons,
# 5 and 6 the inner ones. The names after a "|" are the author's places. Each fit
# names every station it uses, because an author's section of the same name fills
# in the ones we leave out. The keys are the ones a saved campaign already holds.
F35A_BASE = "raaf_f-35a_blk4"
# The model's own paint; the texture is the one its material file names.
F35A_LIVERY = ("assets/models/aircraft/usaf_f-35a/textures/", "Main_Tex.png")
_MIDDLE = "middel_wing_pylon_left,middel_wing_pylon_right"
_PYLONS = "inner_wing_pylon_left,inner_wing_pylon_right," + _MIDDLE
_AMRAAM = "usn_aim-120c7"
_JATM = "usn_aim-260"
_DOOR_PLACE = {_AMRAAM: "BayAIM120", _JATM: "BayAIM260"}


def f35a_fit(name, doors, inside, hide=None, tips=False, inner=None, outer=None):
    """One fit: `doors` on the bay doors, `inside` a store for both bays or a (left, right) pair."""
    left, right = (inside, inside) if isinstance(inside, str) else inside
    bay = {"SubModelsToHide": hide} if hide else {}
    bay.update({"ReadyUpTime": "15", "CoolDownTime": "60",
                "Station1": f"{doors}|{_DOOR_PLACE[doors]}_1", "Station2": left,
                "Station3": f"{doors}|{_DOOR_PLACE[doors]}", "Station4": right})
    out = {f"WeaponSystem1{name}": bay}
    wing = {}
    if tips:
        wing.update({"Station1": "usn_aim-9x", "Station2": "usn_aim-9x"})
    if outer:
        wing.update({"Station3": outer, "Station4": outer})
    if inner:
        wing.update({"Station5": inner, "Station6": inner})
    if wing:
        out[f"WeaponSystem4{name}"] = wing
    return out


_ALL = _PYLONS + ",pyl_l,pyl_r"
_JDAM = ("usn_gbu-31v1|GBU31", "usn_gbu-31v1|GBU31_1")
_JSM = ("usn_jsm|JSM", "usn_jsm|JSM_1")
_JATM_IN = (f"{_JATM}|Sidekick260", f"{_JATM}|Sidekick260_1")
F35A_FITS = {
    **f35a_fit("AirToAirStealth", _AMRAAM, _AMRAAM, _ALL),
    **f35a_fit("AirToAir", _AMRAAM, _AMRAAM, _PYLONS, tips=True),
    **f35a_fit("StrikeStealth", _AMRAAM, _JDAM, _ALL),
    **f35a_fit("Strike", _AMRAAM, _JDAM, _MIDDLE, tips=True, inner="usn_gbu-31v1|JDAMext"),
    **f35a_fit("StrikeLongRangeStealth", _AMRAAM, _JSM, _ALL),
    **f35a_fit("StrikeLongRange", _AMRAAM, _JSM, _MIDDLE, tips=True, inner="usn_jsm"),
    **f35a_fit("AntiShip", _AMRAAM, _JSM, _ALL),
    **f35a_fit("AntiShipHeavy", _AMRAAM, _JSM, tips=True, inner="usn_jsm", outer="usn_jsm"),
    # Two JASSM-ER on the inner pylons, four AIM-120C-7 in the bay, AIM-9X at the tips.
    **f35a_fit("MNO_EU_F35A_JASSM", _AMRAAM, _AMRAAM, _MIDDLE, tips=True, inner="usn_agm-158b-2|LRASM"),
    **f35a_fit("MNO_PAC_F35A_JASSM", _AMRAAM, _JSM, _MIDDLE, tips=True, inner="usn_agm-158b-2|LRASM"),
    **f35a_fit("MNO_EU_F35A_Meteor", _AMRAAM, "mbda_meteor", _ALL),
    **f35a_fit("Intercept260Stealth", _JATM, _JATM_IN, _ALL),
    **f35a_fit("Intercept260", _JATM, _JATM_IN, _PYLONS, tips=True),
    **f35a_fit("Intercept260Beast", _JATM, _JATM_IN, tips=True, inner="usn_aim-260_w", outer="usn_aim-260_w"),
    # The AIM-424 is drawn with the AARGM-ER's mesh, so it takes that missile's place.
    **f35a_fit("Malice424", _JATM, "sest_aim-424|AARGM", _ALL),
}


def f35a_keys(loadouts):
    """The keys of an F-35A that offers `loadouts`, a comma-separated list."""
    fits = {}
    for name in loadouts.split(","):
        for system in ("WeaponSystem1", "WeaponSystem4"):
            if system + name in F35A_FITS:
                fits[system + name] = F35A_FITS[system + name]
    # The service ceiling SEST Stat Fixes gives the other F-35As.
    return {"Performance": {"Ceiling": "50000"}, "WeaponSystems": {"AvailableLoadouts": loadouts}, **fits}


F35A_BASIC = "AirToAirStealth,AirToAir,StrikeStealth,Strike"


def _f35a(nation, since, people, text, squadron, callsign, loadouts):
    return {"base": F35A_BASE, "nation": nation, "since": since, "type": "Fighter",
            "name": f"F-35A Lightning II ({nation}),F-35A", "description": f"{people} F-35A. {text}",
            "squadron": f"F-35A {squadron},F-35A", "callsign": callsign,
            "livery": F35A_LIVERY, "keys": f35a_keys(loadouts)}


def _f35b_fit(name, bay, wing):
    """A fit of the F-35B: its two AIM-120Ds on the bay doors, `bay` beside them, `wing` outside."""
    hide = "inner_wing_pylon_left,inner_wing_pylon_right,middel_wing_pylon_left,middel_wing_pylon_right"
    out = {f"WeaponSystem1{name}": {
        "ReadyUpTime": "15", "CoolDownTime": "60", "SubmodelsToHide": hide,
        "Station1": "DateBased_AMRAAM", "Station2": "DateBased_AMRAAM", "Station3": bay[0], "Station4": bay[1]}}
    out[f"WeaponSystem2{name}"] = {"Station1": wing, "Station2": wing}
    return out


F35B_METEOR = ("mbda_meteor|MeteorLeft", "mbda_meteor|MeteorRight")
F35B_AMRAAM = ("DateBased_AMRAAM|BayAIM120",) * 2
F35B_BOMBS = ("usn_gbu-12d",) * 2
F35B_LIVERY = ("aircraft/ran_f-35b/", "ran_f-35b_blank.png")

TYPHOON_MARKINGS = {"General": {"SerialnumberReferences": "Number", "EmblemReference": "Emblem"}}


def _emblem(png):
    return {**TYPHOON_MARKINGS, "Squadron1": {"ResourcesEmblemFolder": "assets/emblem", "EmblemTexture": png}}


# The author's StrikePrecision fit: two cruise missiles, a centre tank, and four
# medium-range missiles on the fuselage.
def _typhoon(name, missile, aam, short, belly):
    return {f"WeaponSystem1{name}": {
        "SubModelsToHide": "Rail_out,Bomb_Out_Pyl,FT_Pyl,Bomb_Inner_Pyl,Center_Pylon,lhs_pyl,gbu_pyl",
        "Station1": short, "Station2": short, "Station5": aam, "Station6": aam, "Station7": belly, "Station8": belly,
        "Station9": missile, "Station10": missile, "Station13": "eu_tank_1000"}}


EUROPE = {
    "ita_ef2000_fgr4_late": {
        "base": "eu_ef2000_fgr4_late", "nation": "Italy", "since": 2018,
        "type": "Fighter", "name": "Eurofighter F-2000A (Italy),F-2000A",
        "description": "The Italian Air Force's Eurofighter, called the F-2000A in Italian service. It carries Storm "
                       "Shadow, the cruise missile Italy bought for its Tornados, where the German one carries Taurus.",
        "squadron": "F-2000A 36 Stormo,F-2000A", "callsign": "Aquila", "markings": _emblem("italy.png"),
        "keys": {"WeaponSystems": {"AvailableLoadouts": "AirToAir,AirToAirLongRange,AirToAirIntercept,Strike,"
                                                        "StrikeLongRange,MNO_EU_TyphoonShadow"},
                 **_typhoon("MNO_EU_TyphoonShadow", "eu_scalp-eg|SCALP", "eu_aim-120d-3", "eu_iris-t",
                            "eu_aim-120d-3")},
    },
    "raf_ef2000_fgr4_late_41": {
        "base": "raf_ef2000_fgr4_late", "nation": "UK", "since": 2024,
        "type": "Fighter", "name": "Typhoon FGR.4 41 TES (UK),Typhoon",
        "description": "41 Test and Evaluation Squadron at RAF Coningsby works out how the RAF fights with the Typhoon. "
                       "Besides the squadrons' usual fits it flies Storm Shadow together with four Meteors, so that a "
                       "strike needs no separate escort.",
        "squadron": "Typhoon FGR.4 41 TES,Typhoon", "callsign": "Rebel", "markings": _emblem("raf.png"),
        "keys": {"WeaponSystems": {"AvailableLoadouts": "MNO_EU_TyphoonShadowMeteor,AirToAir,AirToAirLongRange,"
                                                        "AirToAirIntercept,Strike,StrikeLongRange,StrikePrecision,CAS,"
                                                        "AntiArmor"},
                 **_typhoon("MNO_EU_TyphoonShadowMeteor", "eu_scalp-eg|SCALP", "eu_meteor", "raf_aim-132",
                            "eu_meteor")},
    },
    "ger_ef2000_fgr4_late_ek": {
        "base": "eu_ef2000_fgr4_late", "nation": "Germany", "since": 2028,
        "type": "Attack", "name": "Eurofighter EK (Germany),Eurofighter EK",
        "description": "The electronic combat Eurofighter that takes over from the Tornado ECR: it finds air defence "
                       "radars and attacks them with AARGM. Germany ordered 15 conversions and plans to have them "
                       "certified by 2030, so in 2028 this is a first aircraft, two years early.",
        "squadron": "Eurofighter EK TaktLwG 51 'Immelmann',Eurofighter EK", "callsign": "Kormoran",
        "livery": ("assets/textures/", "germany.png"), "markings": _emblem("germany.png"),
        "keys": {"AI": {"Role": "Fighter,SEAD"},
                 "WeaponSystems": {"AvailableLoadouts": "MNO_EU_TyphoonAARGM,AirToAir,AirToAirLongRange,"
                                                        "AirToAirIntercept"},
                 **_typhoon("MNO_EU_TyphoonAARGM", "usn_agm-88e", "eu_aim-120d-3", "eu_iris-t", "eu_meteor")},
    },
    "nor_f-35a": _f35a(
        "Norway", 2019, "The Royal Norwegian Air Force's",
        "All 52 were delivered by April 2025, and Norway's own Joint Strike Missile, which fits inside the weapon bay, "
        "began to arrive the same month. They fly from Orland and stand alert at Evenes.",
        "332 Skvadron", "Orland", F35A_BASIC + ",StrikeLongRangeStealth,StrikeLongRange,AntiShip,AntiShipHeavy"),
    "nld_f-35a": _f35a(
        "Netherlands", 2019, "The Royal Netherlands Air and Space Force's",
        "The Netherlands ordered the JASSM-ER cruise missile for it in 2024, with deliveries expected from 2027.",
        "322 Squadron", "Polly", F35A_BASIC + ",MNO_EU_F35A_JASSM"),
    "pol_f-35a": _f35a(
        "Poland", 2026, "The Polish Air Force's",
        "Poland calls it Husarz and ordered 32. The JASSM-ER, on order since 2024 in the hundreds, is shared with its "
        "F-16s.",
        "32 Baza Lask", "Husarz", F35A_BASIC + ",MNO_EU_F35A_JASSM"),
    "dnk_f-35a": _f35a(
        "Denmark", 2023, "The Royal Danish Air Force's",
        "Its JASSM-ER fit is a what-if for 2028: the United States approved a sale in June 2026.",
        "Eskadrille 727", "Skrydstrup", F35A_BASIC + ",MNO_EU_F35A_JASSM"),
    "ita_f-35a": _f35a(
        "Italy", 2018, "The Italian Air Force's",
        "Two fits are what-ifs for 2028: the JASSM-ER, which the United States cleared for Italy in December 2025, and "
        "the Meteor, whose integration on the F-35A Italy leads and which was still in tests.",
        "32 Stormo", "Amendola", F35A_BASIC + ",MNO_EU_F35A_JASSM,MNO_EU_F35A_Meteor"),
    "raf_f-35b": {
        "base": "ran_f-35b", "nation": "UK", "since": 2018,
        "type": "Fighter", "name": "F-35B Lightning (UK),F-35B",
        "description": "The Lightning of the joint RAF and Royal Navy force at RAF Marham, which flies from the Queen "
                       "Elizabeth class carriers. It carries ASRAAM and laser-guided bombs; the 500 lb GBU-12 stands in "
                       "for the British Paveway IV. Its Meteor fit is a what-if for 2028: the missile is in tests and "
                       "planned for the end of the decade.",
        "squadron": "F-35B 617 Squadron 'The Dambusters',F-35B", "callsign": "Dambuster", "livery": F35B_LIVERY,
        "keys": {"WeaponSystems": {"AvailableLoadouts": "MNO_EU_F35B_ASRAAM,AirToAirLongRange,StrikePrecision,"
                                                        "MNO_EU_F35B_Paveway,MNO_EU_F35B_MeteorUK"},
                 **_f35b_fit("MNO_EU_F35B_ASRAAM", F35B_AMRAAM, "raf_aim-132"),
                 **_f35b_fit("MNO_EU_F35B_Paveway", F35B_BOMBS, "raf_aim-132"),
                 **_f35b_fit("MNO_EU_F35B_MeteorUK", F35B_METEOR, "raf_aim-132")},
    },
    "ita_f-35b": {
        "base": "ran_f-35b", "nation": "Italy", "since": 2020,
        "type": "Fighter", "name": "F-35B Lightning II (Italy),F-35B",
        "description": "The Italian Navy's F-35B replaces the AV-8B Plus on the carrier Cavour. Its Meteor fit is a "
                       "what-if for 2028: the missile is in tests on the F-35B.",
        "squadron": "F-35B Gruppo Aerei Imbarcati 'Lupi',F-35B", "callsign": "Wolf", "livery": F35B_LIVERY,
        "keys": {"WeaponSystems": {"AvailableLoadouts": "AirToAir,AirToAirLongRange,AirToAirIntercept,Strike,"
                                                        "StrikePrecision,CAS,MNO_EU_F35B_Meteor"},
                 **_f35b_fit("MNO_EU_F35B_Meteor", F35B_METEOR, "usn_aim-9x")},
    },
}

# The German Tornado's Taurus: the Kormoran fit with a missile under each side of
# the fuselage. A Taurus is deeper than a Kormoran, so it hangs 12 cm lower
# (worked out from the Eurofighter's stations for the same missile).
TORNADO_TAURUS = {
    "WeaponSystem1": {"TaurusPositions": "0,-0.0012,0", "LJDAMPositions": "0,0.0007,0"},
    "WeaponSystem1MNO_EU_TornadoTaurus": {
        "SubmodelsToHide": "left_outer_aam,right_outer_aam,right_ALARM_pyl,right_ALARM,left_ALARM,left_ALARM_pyl,"
                           "center_ALARM,TSC_front,TSC_rear,MW1",
        "ReadyUpTime": "35", "CoolDownTime": "60",
        "Station1": "usn_aim-9l", "Station2": "usn_aim-9l", "Station12": "am_boz", "Station13": "am_boz",
        "Station23": "am_tornado_ids_tank", "Station24": "am_tornado_ids_tank",
        "Station25": "eu_kepd_350|Taurus", "Station26": "eu_kepd_350|Taurus"},
}

# The Laser JDAM, on the Tornado since 2009: the author's StrikePrecision fit with
# its targeting pod, and GBU-54s for the 1,000 lb GBU-16. The smaller bomb hangs
# 5 cm higher to meet the pylon.
TORNADO_LJDAM = {
    "WeaponSystem1MNO_EU_TornadoLJDAM": {
        "SubmodelsToHide": "left_outer_aam,right_outer_aam,left_ALARM_pyl,right_ALARM,left_ALARM,right_ALARM_pyl,"
                           "center_ALARM,TSC_front,TSC_rear,MW1",
        "ReadyUpTime": "35", "CoolDownTime": "60",
        "Station1": "usn_aim-9l", "Station2": "usn_aim-9l", "Station12": "am_boz", "Station13": "am_boz",
        **{f"Station{n}": "usaf_gbu-54|LJDAM" for n in (3, 4, 8, 9)}, "Station14": "am_cldp|TargetingPod"},
}

LOADOUTS_EUROPE = {
    "MNO_EU_TornadoLJDAM": "Strike GBU-54 LJDAM×4",
    "MNO_EU_TornadoTaurus": "Strike Taurus×2",
    "MNO_EU_TyphoonShadow": "Strike Storm Shadow×2",
    "MNO_EU_TyphoonShadowMeteor": "Strike Storm Shadow×2 / Meteor×4",
    "MNO_EU_TyphoonAARGM": "SEAD AARGM×2 / Meteor×2",
    "MNO_EU_F35A_JASSM": "Strike JASSM-ER×2",
    "MNO_EU_F35A_Meteor": "AA Meteor×2 / 120C-7×2",
    "MNO_EU_F35B_ASRAAM": "AA AMRAAM×4 / ASRAAM×2",
    "MNO_EU_F35B_Paveway": "Strike Paveway×2 / ASRAAM×2",
    "MNO_EU_F35B_MeteorUK": "AA Meteor×2 / ASRAAM×2",
    "MNO_EU_F35B_Meteor": "AA Meteor×2 / 9X×2",
}
