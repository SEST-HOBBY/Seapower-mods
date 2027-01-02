"""Land-based missile batteries a player can buy for a base in GCO.

Dynamic Campaign Mod (DCM) sells the offers of a campaign's `ground.defences`
on a base's Defences page, by nation; a nation without a list of its own is
offered the first list of its side. Only the player buys: DCM's admirals do
not, so a list gives its side an option and the other side no surprise.

DCM tells an anti-ship battery, a SAM site, a gun and a radar apart by words in
the unit's id ("_ssm", "sam", "mlrs", "_radar"...: Invasions.LandRating of
1.0.7). A Typhon battery whose id has none of them would stand at the base as
an anti-aircraft gun that never meets a ship. ALIASES gives those units a
second id with the right word: the file is one #!alias line, so the author's
own unit is what the game loads, and no file of theirs is in the pack.

The ranges on the page are DCM's. A SAM's comes from words in its id, 20 nm
when it knows none: "sa-8" is its 6 nm entry, the nearest to the 8 nm of IFPC's
AIM-9X, hence usa_ifpc_usa-8nm_sam. An anti-ship battery's is the reach of the
rounds DCM finds under `Ammunition=`, and 50 nm when it finds none. Typhon
names its rounds per cell, so it shows 50 nm; that stays, because DCM also
takes the figure for the distance at which ships are still in the battle.

Dark Eagle is not sold: its round has no seeker and strikes land targets only
(integration/collection-fixes, build_dark_eagle), and a base is attacked by
ships and aircraft. For the same reason the M270A2 with PrSM is not sold, nor
the ballistic and cruise missile launchers of China, Russia and Iran.

    python3 integration/world-sandbox/coastal_batteries.py   # write the alias files
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "world-sandbox" / "SEST_World_Campaign"

# id of ours: (the author's id, nation, type shown, name shown)
ALIASES = {
    "usa_typhon_battery_ssm": ("usa_typhon_battery", "US", "SSM Site", "Typhon Battery"),
    "usa_ifpc_usa-8nm_sam": ("usa_ifpc_launcher", "US", "SAM Site", "IFPC Enduring Shield Launcher"),
    "skr_k239_mlrs": ("skr_k239_705", "South_Korea", "Multiple Launch Rocket System", "K239 Chunmoo"),
    "pla_yj-12_ssm_tel": ("pla_yj-12_tel", "China", "SSM Site", "YJ-12 TEL"),
    "pla_yj-62_ssm_tel": ("pla_yj-62_tel", "China", "SSM Site", "YJ-62 TEL"),
    "wp_k300p_ssm_tel": ("wp_k300p_tel", "Russia", "SSM Site", "K-300P Bastion-P"),
    # 2 Jan 2027. Each of these files is one of the game's 4,032 unit classes, so
    # only units that several lists need, or the one anti-ship battery a nation has.
    "jp_type12_ssm": ("jp_12ssmht", "Japan", "SSM Site", "Type 12 Surface-to-Ship Missile"),
    "swe_rbs15_ssm": ("swe_rbs15ka_mk3", "Sweden", "SSM Site", "RBS 15KA Mk3"),
    "wp_bal_ssm": ("wp_bal", "Russia", "SSM Site", "3K60 Bal"),
    "usa_harpoon_ssm": ("usa_harpoon_launcher", "RoC", "SSM Site", "Harpoon Coastal Defense System"),
    "irn_noor_ssm": ("china_yj83_launcher", "Iran", "SSM Site", "Noor Launcher"),
    "swe_iristslm_sam": ("swe_iristslm", "Germany", "SAM Site", "IRIS-T SLM"),
    "kr_spa_k9": ("kr_k9", "South_Korea", "SPA", "K9 155 mm"),
    "de_spa_pzh2000": ("de_pzh2000", "Germany", "SPA", "PzH 2000"),
    "fr_spa_caesar": ("fr_spc_caesar", "France", "SPA", "CAESAR"),
    "jp_spa_type99": ("jp_type99_705", "Japan", "SPA", "Type 99 155 mm"),
    "wp_spa_2s19": ("wp_2s19", "Russia", "SPA", "2S19 Msta-S"),
    "wp_bm-30_mlrs": ("wp_bm-30_smerch", "Russia", "Multiple Launch Rocket System", "BM-30 Smerch"),
    "pla_phl-03_mlrs": ("pla_phl-03", "China", "Multiple Launch Rocket System", "PHL-03"),
}

# DCM's tiers and their price in campaign points: antiship and long 40, hawk
# (medium range) 60, short 20, radar and coastal 15, aa 10.
OFFERS = {
    "US": [("usa_typhon_battery_ssm", "Typhon battery", "antiship"),
           ("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
           ("usa_ifpc_usa-8nm_sam", "IFPC Enduring Shield", "short"),
           ("usa_radar_tps-43", "AN/TPS-43", "radar"),
           ("usa_spa_m109a2", "M109 155 mm", "coastal")],
    "South_Korea": [("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
                    ("skr_sam_site_kmsam_705", "KM-SAM site", "hawk"),
                    ("skr_k239_mlrs", "K239 Chunmoo", "coastal"),
                    ("kr_spa_k9", "K9 155 mm", "coastal"),
                    ("skr_chunma_705", "K-SAM Chunma", "aa"),
                    ("usa_radar_tps-43", "AN/TPS-43", "radar")],
    "China": [("pla_yj-12_ssm_tel", "YJ-12 launcher", "antiship"),
              ("pla_yj-62_ssm_tel", "YJ-62 launcher", "antiship"),
              ("pla_sam_site_hq-9_morden", "HQ-9 site", "long"),
              ("pla_sam_site_hq-16b", "HQ-16B site", "hawk"),
              ("pla_spa_plz-83", "PLZ-83 152 mm", "coastal"),
              ("pla_sam_site_hq-22a", "HQ-22 site", "long"),
              ("pla_sam_site_hq-19", "HQ-19 missile defence site", "long"),
              ("pla_sam_site_hq-11_small", "HQ-11 site", "hawk"),
              ("pla_sam_site_hq-6_small", "HQ-6D site", "short"),
              ("pla_sam_site_hq-7b_small", "HQ-7B site", "short"),
              ("pla_phl-03_mlrs", "PHL-03 300 mm rockets", "coastal"),
              ("pla_ld-3000", "LD-3000 30 mm", "aa"),
              ("pla_spaa_pgz-95", "PGZ-95 25 mm", "aa")],
    # Republic of China Armed Forces (31 Dec 2026). Its batteries need no alias:
    # "_asc_" is one of DCM's anti-ship words.
    "RoC": [("roc_asc_hf3", "Hsiung Feng III battery", "antiship"),
            ("roc_asc_hf2", "Hsiung Feng II battery", "antiship"),
            ("roc_sam_site_tk3", "Tien Kung III site", "long"),
            ("roc_sam_mim72_late", "Chaparral", "short"),
            ("roc_radar_cangqiong", "Cang Qiong radar", "radar"),
            ("roc_spa_m109", "M109 155 mm", "coastal"),
            ("usa_harpoon_ssm", "Harpoon coastal battery", "antiship"),
            ("roc_mlrs_lt2000", "Thunderbolt-2000 rockets", "coastal"),
            ("roc_spa_m110a2", "M110A2 203 mm", "coastal"),
            ("roc_aaa_bofors", "Bofors 40 mm", "aa"),
            ("roc_radar_coastal_lowlevel", "Coastal low-level radar", "radar")],
    "Russia": [("wp_k300p_ssm_tel", "Bastion-P launcher", "antiship"),
               ("wp_sam_site_sa-21", "S-400 site", "long"),
               ("wp_spa_2s3", "2S3 152 mm", "coastal"),
               ("wp_bal_ssm", "Bal launcher", "antiship"),
               ("wp_sam_site_sa-27", "Buk-M3 site", "hawk"),
               ("wp_9k332", "Tor-M2", "aa"),
               ("wp_spa_2s19", "2S19 152 mm", "coastal"),
               ("wp_bm-30_mlrs", "Smerch 300 mm rockets", "coastal")],
    # 2 Jan 2027: nations that were offered the first list of their side (American or
    # Chinese batteries). forces.json has the source for most of what they buy here.
    "Japan": [("jp_type12_ssm", "Type 12 battery", "antiship"),
              ("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
              ("jp_sam_site_jp_chusam_705", "Type 03 Chu-SAM site", "hawk"),
              ("jsdf_sam_type81", "Type 81 Tan-SAM", "short"),
              ("usa_radar_tps-43", "AN/TPS-43", "radar"),
              ("jp_spa_type99", "Type 99 155 mm", "coastal")],
    "Sweden": [("swe_rbs15_ssm", "RBS 15 battery", "antiship"),
               ("usa_sam_site_pac-3_small", "Patriot (Luftvärnssystem 103)", "long"),
               ("swe_iristslm_sam", "IRIS-T SLM", "hawk"),
               ("swe_tridon_mk2", "Tridon Mk2 40 mm", "aa"),
               ("swe_rbs70_ng_bolide2", "RBS 70 NG", "aa")],
    "Germany": [("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
                ("swe_iristslm_sam", "IRIS-T SLM", "hawk"),
                ("usa_radar_tps-43", "AN/TPS-43", "radar"),
                ("de_spa_pzh2000", "PzH 2000 155 mm", "coastal"),
                ("fr_mlrs_m270", "MARS II rockets", "coastal")],
    "Denmark": [("fr_sam_site_samp-t_ng_small", "SAMP/T NG site", "long"),
                ("swe_iristslm_sam", "IRIS-T SLM", "hawk"),
                ("fr_spa_caesar", "ATMOS 155 mm (shown as CAESAR)", "coastal")],
    "France": [("fr_sam_site_samp-t_ng_small", "SAMP/T NG site", "long"),
               ("fr_spa_caesar", "CAESAR 155 mm", "coastal"),
               ("fr_mlrs_m270", "LRU rockets", "coastal")],
    "Italy": [("fr_sam_site_samp-t_ng_small", "SAMP/T NG site", "long"),
              ("de_spa_pzh2000", "PzH 2000 155 mm", "coastal"),
              ("fr_mlrs_m270", "M270 rockets", "coastal"),
              ("it_spaa_sidam_25", "SIDAM 25 mm", "aa")],
    "UK": [("raf_rapier_launcher", "Sky Sabre (shown as Rapier)", "short"),
           ("fr_mlrs_m270", "M270 rockets", "coastal"),
           ("fr_spa_caesar", "Archer 155 mm (shown as CAESAR)", "coastal")],
    "Poland": [("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
               ("kr_spa_k9", "K9 155 mm", "coastal"),
               ("wp_spaa_zsu-23-4", "ZSU-23-4 Biała", "aa")],
    "Greece": [("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
               ("wp_sam_site_sa_20a", "S-300PMU1 site", "long"),
               ("wp_9k331", "Tor-M1", "aa"),
               ("de_spa_pzh2000", "PzH 2000 155 mm", "coastal")],
    "Turkey": [("wp_sam_site_sa-21", "S-400 site", "long"),
               ("kr_spa_k9", "T-155 Fırtına 155 mm", "coastal"),
               ("usa_spa_m110a1", "M110 203 mm", "coastal")],
    "Saudi": [("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
              ("fr_spa_caesar", "CAESAR 155 mm", "coastal"),
              ("usa_aaa_vulcan", "M163 Vulcan", "aa")],
    "UAE": [("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
            ("wp_bm-30_mlrs", "Smerch 300 mm rockets", "coastal"),
            ("wp_spaa_sa-19", "Pantsir-S1 (shown as Tunguska)", "short")],
    "Kuwait": [("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
               ("wp_bm-30_mlrs", "Smerch 300 mm rockets", "coastal")],
    "Qatar": [("usa_sam_site_pac-3_small", "Patriot PAC-3", "long"),
              ("de_spa_pzh2000", "PzH 2000 155 mm", "coastal")],
    "Egypt": [("wp_sam_site_sa-17", "Buk-M2E site", "hawk"),
              ("wp_9k331", "Tor-M1", "aa"),
              ("kr_spa_k9", "K9A1EGY 155 mm", "coastal"),
              ("fr_mlrs_m270", "M270 rockets", "coastal")],
    "India": [("wp_sam_site_sa-21", "S-400 site", "long"),
              ("kr_spa_k9", "K9 Vajra 155 mm", "coastal"),
              ("wp_bm-30_mlrs", "Smerch 300 mm rockets", "coastal"),
              ("wp_spaa_sa-19", "Tunguska", "short")],
    "Iran": [("irn_noor_ssm", "Noor launcher (shown as YJ-83)", "antiship"),
             ("wp_sam_site_sa_20b", "S-300PMU2 site", "long"),
             ("wp_9k331", "Tor-M1", "aa"),
             ("wp_mlrs_bm-21", "BM-21 122 mm rockets", "coastal"),
             ("wp_spaa_zsu-23-4", "ZSU-23-4", "aa")],
    "North_Korea": [("wp_sam_site_sa-5", "S-200 site", "long"),
                    ("wp_sam_site_sa-2", "S-75 site", "hawk"),
                    ("wp_mlrs_bm-21", "BM-21 122 mm rockets", "coastal"),
                    ("wp_aaa_ural_zu-23", "ZU-23 on a lorry", "aa")],
    "Vietnam": [("wp_k300p_ssm_tel", "Bastion-P launcher", "antiship"),
                ("wp_sam_site_sa_20a", "S-300PMU1 site", "long"),
                ("wp_mlrs_bm-21", "BM-21 122 mm rockets", "coastal"),
                ("wp_spaa_zsu-23-4", "ZSU-23-4", "aa")],
    "Pakistan": [("pla_yj-62_ssm_tel", "Zarb (C-602) launcher", "antiship"),
                 ("pla_sam_site_hq-9be", "HQ-9BE site", "long"),
                 ("pla_sam_site_hq-16ae", "HQ-16 site", "hawk"),
                 ("usa_spa_m110a1", "M110A2 203 mm", "coastal")],
    "Algeria": [("wp_sam_site_sa_20b", "S-300PMU2 site", "long"),
                ("wp_sam_site_sa-17", "Buk-M2E site", "hawk"),
                ("wp_bm-30_mlrs", "Smerch 300 mm rockets", "coastal"),
                ("wp_spa_2s3", "2S3 152 mm", "coastal")],
}
TIERS = {"antiship", "long", "hawk", "short", "radar", "aa", "coastal"}


def dcm_kind(unit):
    """What DCM 1.0.7 takes a land unit for, from its id (Invasions.KindOf)."""
    u = unit.lower()

    def has(*words):
        return any(w in u for w in words)
    if has("_radar", "radar_", "_fcr", "straightflush", "pathand", "longtruck", "squarepair",
           "flaplid", "cross_slot", "son-9", "_ewr"):
        return "radar"
    if has("_asc_", "hy-", "silkworm", "redut", "rubezh", "_ssm"):
        return "antiship"
    if has("sam", "sa-", "mim-", "rapier", "nike", "type81", "skyguard"):
        return "sam"
    if has("aaa", "zsu", "vulcan", "_zu-", "ks-19", "s-60", "bofors", "spaag", "gdf", "61k"):
        return "aa"
    if has("coastal_artillery", "_spa_", "mlrs", "bm-21", "130mm", "ersta"):
        return "coastal"
    return "aa"


KIND_OF_TIER = {"long": "sam", "hawk": "sam", "short": "sam"}


def problems():
    out = []
    for nation, offers in OFFERS.items():
        for unit, name, tier in offers:
            if tier not in TIERS:
                out.append(f"{nation}: {name} has no tier {tier!r}")
            elif dcm_kind(unit) != KIND_OF_TIER.get(tier, tier):
                out.append(f"{nation}: Dynamic Campaign Mod takes {unit} for {dcm_kind(unit)}, not {tier}")
    return out


def apply(campaign):
    """Put the offers of the campaign's own nations into its ground section."""
    wrong = problems()
    if wrong:
        raise ValueError("; ".join(wrong))
    nations = {n for side in campaign["sides"] for n in side["nations"]}
    campaign["ground"]["defences"] = {
        nation: [{"unit": u, "name": n, "tier": t} for u, n, t in offers]
        for nation, offers in OFFERS.items() if nation in nations}
    return campaign


def write(pack=PACK):
    """The alias files, their variants and names. Stops when an author's unit is gone."""
    units, names = pack / "land_units", []
    units.mkdir(parents=True, exist_ok=True)
    for ours, (theirs, nation, kind, name) in ALIASES.items():
        if not sorted((ROOT / "mods-source").glob(f"*/land_units/{theirs}.ini")):
            raise SystemExit(f"coastal_batteries.py: no mod has land_units/{theirs}.ini any more")
        (units / f"{ours}.ini").write_text(f"#!alias land_units/{theirs}.ini\n", encoding="utf-8")
        (units / f"{ours}_variants.ini").write_text(
            f"# MNO: {name} under an id Dynamic Campaign Mod recognises "
            f"(integration/world-sandbox/coastal_batteries.py)\n"
            f"# The unit itself is {theirs}, loaded from its author's own mod.\n"
            f"[General]\nNumberOfVariants=1\n\n[Default]\nNation={nation}\n\n[Variant1]\nNation={nation}\n",
            encoding="utf-8")
        names.append(f"[{ours}]\nType={kind}\nDefault={name},{name}\nVariant1={name},{name}\n")
    out = pack / "language_en" / "land_units_names.ini"
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text("\n".join(names), encoding="utf-8")


if __name__ == "__main__":
    write()
