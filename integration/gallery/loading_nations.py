#!/usr/bin/env python3
"""Sort the MNO Gallery's photographs by nation for the loading screens.

    python3 integration/gallery/loading_nations.py           # write the list
    python3 integration/gallery/loading_nations.py --check   # is it current?

Owner, 31 Dec 2026: loading screens that follow the nation of the campaign or
scenario being loaded, made from the real photographs MNO already has. The
Runtime's NationLoading shows one of a nation's photographs while a mission of
that nation loads; this writes the list it reads (nation, picture) beside
this tool. The release that takes the feature in ships it as
Gallery/loading_nations.tsv (the pack folder itself is rebuilt from source/ by
build_patch.py, so a file written there would not last). No picture is
added: every one is a file the Gallery already ships and credits in
Gallery/PHOTO_CREDITS.txt.

Which nation a photograph belongs to is read from the photograph's own record
in Gallery/catalogue.js - its label, then its Commons file title, then its
description - by the names and ship prefixes in RULES, and only when one
nation is named. HAND holds the verdicts for the photographs the rules cannot
read or read wrongly (a US Navy picture of an Italian submarine); each was
read as a record, one by one, by Claude on 31 Dec 2026. None means "not for a
loading screen". The nation is the game's own name for it (a unit file's
Nation=): Russian and Soviet forces are both "Soviet" there.

A photograph is used when it is at least 1280 wide, between 5:4 and 2.15:1
(the game fills the screen and cuts off the rest), not a sensor close-up and
not a museum piece, model or drawing. A photograph two records share is
listed once.
"""
import argparse
import json
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
GALLERY = HERE / "SEST_Gallery" / "Gallery"
# Kept beside the tool: build_patch.py rebuilds the pack folder from source/.
# The release that takes the feature in ships it as Gallery/loading_nations.tsv.
OUTPUTS = [HERE / "loading_nations.tsv"]
MIN_WIDTH, MIN_SHAPE, MAX_SHAPE = 1280, 1.25, 2.15

RULES = {
    "US": r"\bU\.?S\.? ?(Navy|Air Force|Marine|Army|Coast Guard|Space Force)|\bUSS\b|\bUSAF\b|\bUSMC\b|\bUSN\b|\bUSNS\b|United States|\bUSCGC?\b|Air National Guard|\bUS\b",
    "Soviet": r"Soviet|Russia|\bUSSR\b|\bRFS\b",
    "China": r"Chin(a|ese)\b|\bPLAN?S?\b|\bPLAAF\b|\bPLANAF\b|People's Liberation",
    "Japan": r"Japan|\bJMSDF\b|\bJASDF\b|\bJGSDF\b|\bJS\b|\bJDS\b",
    "UK": r"\bHMS\b|Royal Navy|Royal Air Force|\bRAF\b|British|\bRFA\b|Royal Marine|United Kingdom|Fleet Air Arm",
    "France": r"French|France\b|Marine Nationale|Armée de l'Air",
    "Australia": r"Australia|\bHMAS\b|\bRAAF\b|\bRAN\b|\bADF\b",
    "Spain": r"Spanish|Spain\b|Armada Española",
    "Italy": r"Ital(y|ian)\b|Marina Militare|Aeronautica Militare",
    "Germany": r"German|Bundeswehr|Luftwaffe|Deutsche Marine|Bundesmarine",
    "Greece": r"Greek|Greece|Hellenic",
    "South_Korea": r"Republic of Korea|South Korea|\bROKS\b|\bROKN\b|\bROKAF\b|\bROK\b",
    "North_Korea": r"North Korea|\bKPA\b|\bDPRK\b",
    "Norway": r"Norw(ay|egian)|\bHNoMS\b|\bKNM\b",
    "Sweden": r"Swed(en|ish)|\bHSwMS\b",
    "Brazil": r"Brazil",
    "Netherlands": r"Netherlands|Dutch|\bHNLMS\b|\bZr\.?Ms",
    "Thailand": r"Thai(land)?\b|\bHTMS\b",
    "India": r"India(n)?\b|\bINS\b",
    "Philippines": r"Philippine|\bBRP\b",
    "Indonesia": r"Indonesia|\bKRI\b|\bTNI\b",
    "Iran": r"Iran",
    "RoC": r"Taiwan|Republic of China (Navy|Air Force|Army|Marine)|\bROCN\b|\bROCS\b|\bROCAF\b",
    "Israel": r"Israel|\bIDF\b",
    "Pakistan": r"Pakistan|\bPNS\b",
    "Vietnam": r"Vietnam",
    "Egypt": r"Egypt",
    "Chile": r"Chile",
    "UAE": r"\bUAE\b|Emirat",
    "Poland": r"Pol(and|ish)\b|\bORP\b",
    "Singapore": r"Singapore|\bRSS\b|\bRSAF\b",
    "Denmark": r"Danish|Denmark|\bHDMS\b",
    "NewZealand": r"New Zealand|\bHMNZS\b|\bRNZAF\b|\bRNZN\b",
    "Turkey": r"Turk(ey|ish)|\bTCG\b|Türk",
    "Canada": r"Canad(a|ian)|\bHMCS\b|\bRCAF\b|\bRCN\b",
    "Belgium": r"Belgi(um|an)",
    "Saudi": r"Saudi",
    "Qatar": r"Qatar",
    "Kuwait": r"Kuwait",
    "Argentina": r"Argentin",
    "Finland": r"Finland|Finnish",
    "Malaysia": r"Malaysia",
    "Portugal": r"Portug",
    "South_Africa": r"South Africa",
    "Algeria": r"Algeria",
    "Morocco": r"Morocc",
    "Iraq": r"Iraq", "Syria": r"Syria", "Libya": r"Libya", "Cuba": r"Cuba", "Peru": r"Peru",
}
RULES = {k: re.compile(v) for k, v in RULES.items()}
# Places that name a nation the photograph is not of.
PLACES = re.compile(r"(South |East )?China Sea|Sea of Japan|Philippine Sea|Indian Ocean|Gulf of Thailand|Persian Gulf"
                    r"|Arabian (Sea|Gulf)|Gulf of Mexico|New Mexico|Korean Peninsula|Irish Sea|English Channel"
                    r"|Indian Head|Indian Springs|Norwegian Sea|China Lake", re.I)
NOT_A_SCENE = re.compile(r"museum|musée|博物馆|memorial|on display|displayed|gate.?guard|preserved|static display|monument"
                         r"|exhibit|wreck|model\b|diagram|drawing|laid up|disarmo", re.I)

# asset_id: nation, or None for "not on a loading screen".
HAND = {
    # Two nations in the record: whose ship or aircraft it is.
    "e2c": "US", "kc135": "US", "rafale_m": "France", "a320": None, "ah64d": "Netherlands", "mv22": "US",
    "merlin": "UK", "sh2g": "NewZealand", "rq7": "US", "tide": None, "maestrale": "Italy", "type051b": "China",
    "type054a": "China", "type053h3": "China", "caesar": "France", "m1a1": "US", "sao_paulo": "Brazil",
    "tarlac": "Philippines", "todaro": "Italy", "foxtrot_class": "Cuba", "red_delvar": "Iran",
    "g24_subs_air_fab_p_3am_brazilian_navy_af_1_fab_f_5e_alt3": "Brazil",
    # Read wrongly by the rules (a place, another nation's ship in the title).
    "f22": "US", "tu214r": "Soviet", "ppa_revel": "Italy", "b52h": "US", "tu16": "Soviet",
    "g24_ships_type_052d_destroyer_jiaozuo_163_class_ph": "China",
    # Not a scene of that nation's forces: airliners, a company demonstrator,
    # a town's airport, a power station, another navy's ship, a US vehicle.
    "a380": None, "a400m": None, "williamtown": None, "nuclearplant": None, "otomat": None, "ka27": None,
    "seaskua": None, "hemtt": None, "raaf_scherger": None, "raaf_edinburgh": None,
    "g24_land_weapons_offshore_oil_terminal_kaaot_iraq_context": None,
    # Looked at on a contact sheet, cut as the game cuts them (31 Dec 2026):
    # a gate sign, a fenced show exhibit, a shipyard behind trees, visitors in
    # front of the subject, an airfield from far above, close-ups of
    # launchers, canisters and missiles on trolleys, people and no equipment.
    "raaf_east_sale": None, "g24_subs_air_raaf_f_4e_1971_cac_winjeel_ran_wessex_ra_alt2": None, "liaoning": None,
    "g24_subs_air_type_039g_song_class_class_photo_alt1": None, "yuan_family": None, "red2_039a_sail": None,
    "ohakea": None, "g24_land_weapons_c_802_export_yj_82_class_photo_alt1": None,
    "g24_land_weapons_c_802_family_context_for_cm_802akg": None, "seavenom": None, "sea_dart": None,
    "a10_base": None, "field_tents": None, "lrasm": None, "g24_land_weapons_tarps_pod_on_f_14_class_photo": None,
    "terrier": None, "sm2": None, "g24_land_weapons_tomahawk_launch_class_photo_alt1": None,
    # No nation in the record; known from the unit, squadron, hull or place shown.
    "f35c": "US", "f15ex": "US", "f15c": "US", "a10c": "US", "ac130j": "US", "ac130h": "US", "e2d": "US",
    "e3": "US", "kc46": "US", "rc135": "US", "mq4c": "US", "ah1w": "US", "fury": "US", "thaad": "US",
    "standard_arm": "US", "hh3": "US", "kc130j": "US",
    "f8e_crusader": "US", "f8j_crusader": "US",
    "mirage2000d": "France", "edar": "France", "jaguar": "France", "serval": "France", "samp_t": "France",
    "j16d": "China", "jh7a": "China", "h6j": "China", "kj500": "China", "hq19": "China", "hq22": "China",
    "hq11": "China", "j15d": "China", "red_liaoning": "China", "red_song": "China",
    "red_su30mkk": "China", "red_type053h2g": "China", "red_z20j": "China", "red_wz7_b": "China",
    "red2_j15_six": "China", "red2_j7ii": "China", "red2_wz10": "China",
    "a50": "Soviet", "il78": "Soviet", "mig31": "Soviet", "su30": "Soviet", "su33": "Soviet", "su35": "Soviet",
    "s400": "Soviet", "iskander": "Soviet", "tarantul": "Soviet", "grigorovich": "Soviet", "topolm": "Soviet",
    "yasen": "Soviet", "g24_land_weapons_2s19_msta_s_2s19m2_shown_class_photo": "Soviet",
    "g24_land_weapons_s_350e_vityaz_at_maks_2013_vehicle_to_co": "Soviet",
    "g24_ships_admiral_nakhimov_under_refit_as_kalinin__alt1": "Soviet",
    "g24_ships_kara_class_cruiser_class_photo": "Soviet",
    "g24_subs_air_forpost_pre_localisation_class_photo_ka_": "Soviet",
    "g24_subs_air_kilo_class_class_photo_b_871_alrosa_not_": "Soviet",
    "g24_subs_air_oscar_class_ssgn_class_photo_oscar_i_ii_": "Soviet", "oscar_class": "Soviet",
    "alligator_class": "Soviet", "echo2_class": "Soviet", "ivanrogov_class": "Soviet", "krivak2_class": "Soviet",
    "petya_class": "Soviet", "red_ka52k": "Soviet", "red_kashin_mod": "Soviet", "red_kirov": "Soviet",
    "red_mi8t": "Soviet", "red_mike": "Soviet", "red_papa": "Soviet", "red_su24mp": "Soviet",
    "red_su27sm": "Soviet", "red_su30sm": "Soviet", "red_victor3": "Soviet", "red_victor_b": "Soviet",
    "red_yankee": "Soviet", "red_lada": "Soviet", "red2_buyanm3": "Soviet", "red2_rogov": "Soviet",
    "red2_romeo_pzs50": "Soviet", "red2_tarantul2": "Soviet", "red2_victor1": "Soviet",
    "sachsen": "Germany", "g24_ships_brandenburg_f215_sachsen_f219_class_phot_alt1": "Germany",
    "huitfeldt": "Denmark", "ppa": "Italy", "durand": "Italy", "durand_class": "Italy",
    "g24_ships_andrea_doria_vittorio_veneto_audace_alpi_alt1": "Italy",
    "g24_ships_andrea_doria_vittorio_veneto_audace_alpi_alt3": "Italy",
    "g24_ships_andrea_doria_vittorio_veneto_audace_alpi_alt4": "Italy",
    "meteoro": "Spain", "harrier_av8b": "Spain", "g24_subs_air_galerna_s_71_early_late_fit_to_be_confir": "Spain",
    "davids_sling": "Israel", "g24_subs_air_iaf_f_16c_barak_swedish_gripen_paf_fa_50": "Israel",
    "riachuelo": "Brazil", "tupi": "Brazil", "g24_ships_nam_atl_ntico_a140_niter_i_f40_tamandar_": "Brazil",
    "g24_ships_nam_atl_ntico_a140_niter_i_f40_tamandar__alt2": "Brazil",
    "warrior": "UK", "vanguard_class": "UK", "arafura": "Australia", "s70b2": "Australia",
    "incheon": "South_Korea", "peykaap3": "Iran", "akizuki_2010": "Japan",
    "g24_ships_bns_oostende_m940_city_class_belgian_nrp": "Belgium",
}


def assets(catalogue):
    text = Path(catalogue).read_text(encoding="utf-8")
    return json.loads(text[text.index("{"):text.rindex("}") + 1])["assets"]


def named(text):
    text = PLACES.sub(" ", text or "")
    return {nation for nation, rule in RULES.items() if rule.search(text)}


def nation_of(asset):
    """The nation of a photograph, None when it is not used, and how it was
    decided ('hand', 'label', 'title', 'description', or the reason it is out)."""
    if asset["asset_id"] in HAND:
        return HAND[asset["asset_id"]], "hand"
    for field, how in (("label", "label"), ("source_file_title", "title"), ("photo_description", "description")):
        found = named(str(asset.get(field) or "")[:400])
        if len(found) == 1:
            return found.pop(), how
        if found:
            return None, "several nations named"
    return None, "no nation named"


def usable(asset, folder):
    w, h = asset.get("width") or 0, asset.get("height") or 0
    if w < MIN_WIDTH or not h or not MIN_SHAPE <= w / h <= MAX_SHAPE:
        return False
    if asset.get("category") == "Sensors & equipment":
        return False
    record = " ".join(str(asset.get(k) or "") for k in ("label", "source_file_title", "photo_description", "reference_note"))
    if NOT_A_SCENE.search(record):
        return False
    file = asset.get("file") or ""
    return bool(re.fullmatch(r"images/[A-Za-z0-9_./-]+\.(jpg|jpeg|png)", file)) and ".." not in file and (folder / file).is_file()


def build(folder=GALLERY):
    rows, seen = [], set()
    for asset in assets(folder / "catalogue.js"):
        if not usable(asset, folder):
            continue
        nation, _ = nation_of(asset)
        same = (asset.get("sha256") or asset["file"], )
        title = asset.get("source_file_title") or asset["file"]
        if nation is None or same in seen or title in seen:
            continue
        seen.update((same, title))
        rows.append((nation, asset["file"]))
    rows.sort(key=lambda r: (r[0].lower(), r[1]))
    return rows


def render(rows):
    nations = sorted({n for n, _ in rows}, key=str.lower)
    head = ["# MNO loading screens by nation: the game's name of a nation, then a photograph of the",
            "# MNO Gallery (credited in PHOTO_CREDITS.txt). Read by the MNO Runtime (NationLoading).",
            "# Written by integration/gallery/loading_nations.py; do not edit by hand.",
            "# %d photographs, %d nations." % (len(rows), len(nations))]
    return "\n".join(head + ["%s\t%s" % r for r in rows]) + "\n"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true", help="fail when the committed lists are not what this writes")
    ap.add_argument("--report", action="store_true", help="print each nation's count")
    args = ap.parse_args()
    rows = build()
    text = render(rows)
    if args.report:
        counts = {}
        for n, _ in rows:
            counts[n] = counts.get(n, 0) + 1
        for n, c in sorted(counts.items(), key=lambda kv: -kv[1]):
            print("%4d  %s" % (c, n))
    stale = [p for p in OUTPUTS if not p.is_file() or p.read_text(encoding="utf-8") != text]
    if args.check:
        if stale:
            sys.exit("not current: " + ", ".join(str(p.relative_to(ROOT)) for p in stale))
        print("loading_nations.tsv is current: %d photographs" % len(rows))
        return
    for p in OUTPUTS:
        p.write_text(text, encoding="utf-8", newline="\n")
    print("wrote %d photographs for %d nations" % (len(rows), len({n for n, _ in rows})))


if __name__ == "__main__":
    main()
