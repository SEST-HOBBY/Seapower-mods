#!/usr/bin/env python3
"""The review of proposed.tsv (18 Dec 2026): which proposals become fixes, and why the rest do not.

Writes fixes.tsv, the input of build_pack.py. Every proposal is kept unless a rule
below leaves it out; each rule says why. Rerun after propose_fixes.py.

    python3 integration/stat-fixes/curate.py
"""
import csv
import re
from pathlib import Path

HERE = Path(__file__).resolve().parent

# Hulls whose 3D model was checked against the published length and beam (18 Dec 2026).
MODEL_CHECKED = {
    # plan_ffg_056a.obj hull mesh 056a_hull_deck is 1.190 x 0.150 model units: length/beam 7.9, as the published
    # 90 x 11.14 m (8.0) and not the unit's 112 x 12.4 m (9.0). The game's own measurement of the model
    # ([Measured] BottomArea 706 m2) fits a 90 x 11 m hull, not a 112 x 12.4 m one: across the 234 MNO vessels
    # BottomArea / (Length x Beam) has median 0.85 (p10 0.74); 112 x 12.4 m gives 0.51, 90 x 11.14 m gives 0.70.
    "plan_type_056a",
}


# Left out whole classes, with the reason.
def class_reason(r):
    unit = r["target"].split("/")[1][:-4]
    folder = r["target"].split("/")[0]
    if r["file_owner"] == "base game" or r["number_from"] == "base game":
        return "the base game's own number (developer calibration); reported, not overridden"
    if folder in ("vessels", "submarines") and r["key"] in ("Length", "Beam") and unit not in MODEL_CHECKED:
        return "a hull's length and beam belong to its 3D model; changing them needs the model checked"
    if folder == "submarines" and r["key"] == "MaxForwardVelocity":
        return "a submarine's speed key mixes surfaced and submerged figures"
    return ""

# Left out one by one after reading the row: (unit or weapon regex, key regex, reason).
SKIP = [
    # wrong article or another variant than the article describes
    (r"^usn_f-8l$|^wp_taifun$|^raaf_queenair$|^fr_as11$|^am_as34_2$", ".", "matched to the wrong article"),
    (r"^usn_bbg_ulysses_s_grant$|^usn_ddg_ddgx$|^usn_cvn_united_states|^usn_cv_america_79$|^usn_cgn_alaska",
     ".", "an alternate-history ship; the article is another ship of that name"),
    (r"^wp_bdk_ivan_rogov|^ran_ms_antares$|^ran_oa_supply$|^ran_ffg_mogami_yarra$|^ran_ddl_quickmatch|^ran_river",
     ".", "the article describes another ship of that name or class"),
    (r"^ran_lsh_tobruk$|^usn_ae_kilauea$|^bra_ff_garcia$|^jmsdf_ss_taigei$|^ru_cv_kuznetsov$|^wp_ssgn_oscar2$", "Displacement",
     "the article gives standard or surfaced displacement only, or sources disagree"),
    (r"^rfn_lha_11780$|^plan_cvn_004$|^plan_ssn_type_095|^plan_type_052b|^plan_ffg_type_054b$|^plan_ptg_type037iie$|"
     r"^ko_kddx$|^ko_ddg-995$|^usaf_b-21_raider$|^usaf_rq-180$|^plan_j-35$|^pla_kj-600$|^plan_kj-?600$|^plaaf_j-20a$|"
     r"^usaf_f_15c_2040c$|^usn_aim-260a$|^dts_agm-158[bc]-[23]$|^plan_yj-?18|^plan_yj-?8|^plan_yj_?8|^plan_yj83",
     ".", "unbuilt or unpublished: the article's figures are estimates"),
    (r"^wp_mig-31|^wp_mig-25rb$|^am_f104|^spa_f104g$|^wp_a-50|^plaaf_j-8|^plan_sh-5$|^ran_a-4g$|^usaf_ac-130j$|"
     r"^boeing_rc135|^usaf_rc_135$|^usmc_kc-130t$", "Ceiling", "the article's ceiling belongs to another variant or is not the service ceiling"),
    (r"^ran_sea_gannet|^rn_sea_gannet", "EngineCount", "the Double Mamba is two engines on one shaft pair: two is a fair model"),
    (r"^raaf_f-111c|^raf_vulcan$|^rn_buccaneer_s1$|^usaf_b-52[dgo]$|^usn_a[-_]6[fg]$|^wp_il_76md$|^wp_mig-25pd$|"
     r"^usaf_f-117$|^ch_kc135$|^spa_av-8a$|^usmc_av-8a$|^usaf_yf-23|^plan_j-35$|^se_jas-39$", "Thrust|Afterburner",
     "the article's engine is another variant's (TF30-P-3, Olympus 301, Gyron Junior, J57, F404 A-6F, D-30KP, TF33)"),
    (r"^usn_ea-18g|^raaf_ea-18g|^usn_ea_18g_rsa$", "^PerEngineMaxThrust$",
     "within tolerance of the F414's 57.8 kN dry figure (the Growler article's 62.3 kN disagrees with it)"),
    (r"^jasdf_f-15j", "Thrust", "the article's figure fits no F100 model"),
    (r"^paf_jf-17|^ran_a-4g_new$|^rnzaf_a-4|^s-70b|^tha_s-70b|^spa_ab212|^sv22_2024_osprey$|^usmc_ah_1w$|^usmc_av-8a$|"
     r"^usmc_ch53_standalone$|^usn_f-8[abj]$|^usn_sh-60[bf]$|^wp_a-50|^wp_mi-8ew$|^wp_mig-29m2|^usaf_f-15ex_seii$",
     "EmptyMass", "the article's empty mass is another variant's"),
    (r"^am_tornado|^plan_y-9fq$|^plaaf_y-9dz$|^plan_j-35$|^wp_mig-29smt|^wp_su-57$|^wp_tu-?95|^usaf_f-15ex_seii$|^se_jas-39$",
     "MaxFuel", "the article's fuel is another variant's, or an estimate"),
    (r"^pla_j-7c$|^plaaf_j-7ii$|^plaaf_j7$|^raaf_f-111c_aup$|^usaf_u-2_1960$|^usn_rq7705$|^wp_mig-29m", "WingSpan",
     "the article's span is another variant's (J-7G double delta, F-111C long wing, U-2A, RQ-7A, MiG-29M)"),
    # weapons
    (r"^agm-84l$|^usn_agm-?84|^dts_agm-65d$|^usaf_agm-65d2$|^usn_agm-65d$", "Mass",
     "the article's mass is the ship-launched or heavy-warhead variant's"),
    (r"^ger_iris-t_slx$|^jmsdf_type17|^js_type17|^pla_hq-10$|^plan_hq-10|^plaaf_jl-1$|^pla_jl-3|^plaaf_pl-2$|"
     r"^plan_yj|^pla_hq-9b$|^plan_hhq-9b|^rfn_9m317m$|^wp_sa_n_12b$|^usn_aim_174b$|^usn_rim_116c$|^usn_rim_66k|"
     r"^wp_as-26a$", "Mass", "variant, estimate or a parse of another figure"),
    (r"^fr_mica-ng|^ger_dm2a|^idaf_python5$|^ru_kh-31[ap]d$|^rfn_9m317m$|^wp_sa[-_]n[-_]12|^rok_harm-ii$|"
     r"^usn_agm_?-?88g$|^usn_agm_188$|^usa_agm-179|^usn_rim[-_]174c$|^usn_rim_116c$|^wp_apr_3$|^ger_iris-t_slx$|"
     r"^pla_jl|^plaaf_jl", "MaxLaunchRange", "published as a minimum, or a longer-ranged variant than the article's"),
    (r"^rfn_9m317m$|^wp_sa_n_12b$|^rn_firestreak$|^rok_saam-400k$|^usn_agm-?_?88g$|^usn_agm_188$|^usn_mk_?50", "MaxVelocity",
     "variant or a speed published as a minimum"),
    (r"^ger_iris-t_slx$|^shahed_136|^usn_agm_188$", "Power", "warhead not published for this variant"),
    (r"^ae_ss_s31$", "MaxForwardVelocity", "a submarine kept in vessels/: surfaced and submerged speeds differ"),
    # taken out on 24 Dec 2026 (the article is about another type)
    (r"^spa_av-8a$|^usmc_av-8a$", "WingSpan", "the article is about the AV-8B; the AV-8A's span is the author's 7.75 m"),
    (r"^rok_harm-ii$", "Power", 'the article is about the American AGM-88, not the Korean missile'),
    (r"^swe_torped_45$", "Power", 'the article is about the Torped 47, not the Torped 45'),
    (r"^ko_pkmr-211$", "Displacement", "the article's 156 t is another batch of the class"),
    # taken out on 27 Dec 2026: SEST Collection Fixes ships the game's own file over the Tu-95MS mod's old copy
    # (STALE_VANILLA_FILES), so these are the base game's own numbers again
    (r"^wp_as-6$|^wp_ss-n-(3|7|9|19)$", ".", "the base game's own file loads again (SEST Collection Fixes)"),
]

# Values changed from the proposal after review: (target, key) -> (value, note).
OVERRIDE = {
    ("ammunition/usaf_jsm.ini", "Power"): ("34", "same 120 kg warhead as the NSM, which MNO flies at Power 34"),
    ("ammunition/usaf_jsm_land.ini", "Power"): ("34", "same 120 kg warhead as the NSM, which MNO flies at Power 34"),
    ("ammunition/spa_jsm-sl.ini", "Power"): ("34", "same 120 kg warhead as the NSM, which MNO flies at Power 34"),
    ("vessels/plan_type_056a.ini", "Length"): ("90", "the 3D model's hull has the published proportions (length/beam "
                                              "7.9) and the game's own measurement of it fits 90 x 11 m"),
    ("vessels/plan_type_056a.ini", "Beam"): ("11.14", "see Length: the model, not the old figures, is 90 x 11 m"),
}
# Fixes the proposal rules do not produce: (target, key, value, published, source, note)
EXTRA = [
    ("aircraft/usaf_b-52h_419_flts.ini", "MaxFuel", "141610", "312,197 lb (141,610 kg)",
     "https://en.wikipedia.org/w/index.php?title=Boeing_B-52_Stratofortress&oldid=1390749909",
     "185,380 kg with the published 83,250 kg empty mass came to 268,630 kg, 21% over the 221,323 kg maximum take-off "
     "weight; 141,610 kg is the published capacity and the base game's B-52G figure"),
    ("ammunition/usn_rim_174c.ini", "MaxVelocity", "3600", "SM-6: Mach 3.5", "https://en.wikipedia.org/w/index.php?"
     "title=RIM-174_Standard_ERAM&oldid=1371483451", "5,444 kn (Mach 8) for an SM-6; set to the 3,600 kn the other "
     "SM-6 copies and the base game's RIM-67C fly"),
    ("ammunition/usn_rim-174c.ini", "MaxVelocity", "3600", "SM-6: Mach 3.5", "https://en.wikipedia.org/w/index.php?"
     "title=RIM-174_Standard_ERAM&oldid=1371483451", "2,900 kn against 3,600 kn in the other SM-6 copy; both now fly "
     "the 3,600 kn the base game gives its Standard missiles"),
]

# Later reviewed additions live in extra-fixes.tsv (same columns as EXTRA), so a review adds rows, not code.
EXTRA_FILE = HERE / "extra-fixes.tsv"
if EXTRA_FILE.is_file():
    with EXTRA_FILE.open(encoding="utf-8", newline="") as _fh:
        EXTRA += [tuple(r[c] for c in ("target", "key", "value", "published", "source", "note"))
                  for r in csv.DictReader((line for line in _fh if not line.startswith("#")), delimiter="\t")]


def main():
    rows = list(csv.DictReader((HERE / "proposed.tsv").open(encoding="utf-8"), delimiter="\t"))
    keep, dropped = [], []
    reviewed = {(target, key) for target, key, *_ in EXTRA}
    for r in rows:
        unit = r["target"].split("/")[1][:-4]
        why = class_reason(r) or next((why for rx, key, why in SKIP
                                       if re.search(rx, unit, re.I) and re.search(key, r["key"])), "")
        if not why and (r["target"], r["key"]) in reviewed:
            why = "replaced by a reviewed value (EXTRA in curate.py)"
        if why:
            dropped.append({**r, "note": why})
            continue
        if (r["target"], r["key"]) in OVERRIDE:
            r["value"], r["note"] = OVERRIDE[(r["target"], r["key"])]
        keep.append(r)
    for target, key, value, published, source, note in EXTRA:
        article = re.search(r"title=([^&]+)", source)
        keep.append({"target": target, "key": key, "value": value, "was": "", "figure": "", "published": published,
                     "source": source, "article": article.group(1).replace("_", " ") if article else "",
                     "file_owner": "", "number_from": "", "uses": "",
                     "priority": "1", "note": note})
    cols = list(rows[0])
    for name, data in (("fixes.tsv", keep), ("not-applied.tsv", dropped)):
        with (HERE / name).open("w", encoding="utf-8", newline="") as fh:
            w = csv.DictWriter(fh, fieldnames=cols, delimiter="\t", lineterminator="\n")
            w.writeheader()
            w.writerows(sorted(data, key=lambda r: (r["target"], r["key"])))
    print(f"{len(keep)} fixes, {len(dropped)} left out")


if __name__ == "__main__":
    main()
