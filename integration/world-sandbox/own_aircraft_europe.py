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

F35A_CLEAN = "pyl_l,pyl_r,wing_pyl_inner,wing_pyl_outer,wing_rail_inner,wing_rail_outer,bru-61a_left,bru-61a_right"
# Two JASSM-ER on the inner wing pylons, where the author hangs the 2,000 lb
# JDAM, four AIM-120C-7 in the bay and AIM-9X at the wing tips.
F35A_JASSM = {
    # The missile takes its midcourse updates from a sensor its launcher is tied
    # to. The radar alone would hold it to 247 nm of its 538; the GPS channel is
    # what the other F-35s of the collection launch it with.
    "WeaponSystem2": {"AssociatedSensors": "SensorSystem2,SensorSystem12"},
    "WeaponSystem1MNO_EU_F35A_JASSM": {
        "SubmodelsToHide": "wing_pyl_outer,wing_rail_inner,wing_rail_outer,bru-61a_left,bru-61a_right",
        **{f"Station{n}": "usaf_aim-120c7" for n in (1, 2, 3, 4)}},
    "WeaponSystem2MNO_EU_F35A_JASSM": {"Station1": "usn_aim-9x", "Station2": "usn_aim-9x",
                                       "Station3": "usn_agm-158b-2", "Station4": "usn_agm-158b-2"},
}
F35A_BASIC = "AirToAirStealth,AirToAir,StrikeStealth,Strike"


def _f35a(nation, since, people, text, squadron, callsign, loadouts, keys=None):
    return {"base": "raaf_f-35a", "nation": nation, "since": since, "type": "Fighter",
            "name": f"F-35A Lightning II ({nation}),F-35A", "description": f"{people} F-35A. {text}",
            "squadron": f"F-35A {squadron},F-35A", "callsign": callsign,
            # The model's own plain grey, without a roundel, as on the German one.
            "livery": ("assets/models/vehicle/aircraft/f-35/textures/", "f-35a_tex.png"),
            "keys": {"WeaponSystems": {"AvailableLoadouts": loadouts}, **(keys or {})}}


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
        "322 Squadron", "Polly", F35A_BASIC + ",MNO_EU_F35A_JASSM", F35A_JASSM),
    "pol_f-35a": _f35a(
        "Poland", 2026, "The Polish Air Force's",
        "Poland calls it Husarz and ordered 32. The JASSM-ER, on order since 2024 in the hundreds, is shared with its "
        "F-16s.",
        "32 Baza Lask", "Husarz", F35A_BASIC + ",MNO_EU_F35A_JASSM", F35A_JASSM),
    "dnk_f-35a": _f35a(
        "Denmark", 2023, "The Royal Danish Air Force's",
        "Its JASSM-ER fit is a what-if for 2028: the United States approved a sale in June 2026.",
        "Eskadrille 727", "Skrydstrup", F35A_BASIC + ",MNO_EU_F35A_JASSM", F35A_JASSM),
    "ita_f-35a": _f35a(
        "Italy", 2018, "The Italian Air Force's",
        "Two fits are what-ifs for 2028: the JASSM-ER, which the United States cleared for Italy in December 2025, and "
        "the Meteor, whose integration on the F-35A Italy leads and which was still in tests.",
        "32 Stormo", "Amendola", F35A_BASIC + ",MNO_EU_F35A_JASSM,MNO_EU_F35A_Meteor",
        {**F35A_JASSM, "WeaponSystem1MNO_EU_F35A_Meteor": {
            "SubmodelsToHide": F35A_CLEAN, "Station1": "usaf_aim-120c7", "Station2": "usaf_aim-120c7",
            "Station5": "mbda_meteor", "Station6": "mbda_meteor"}}),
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
