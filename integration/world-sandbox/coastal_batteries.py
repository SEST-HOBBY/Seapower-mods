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
ships and aircraft.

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
                    ("usa_radar_tps-43", "AN/TPS-43", "radar")],
    "China": [("pla_yj-12_ssm_tel", "YJ-12 launcher", "antiship"),
              ("pla_yj-62_ssm_tel", "YJ-62 launcher", "antiship"),
              ("pla_sam_site_hq-9_morden", "HQ-9 site", "long"),
              ("pla_sam_site_hq-16b", "HQ-16B site", "hawk"),
              ("pla_spa_plz-83", "PLZ-83 152 mm", "coastal")],
    # Republic of China Armed Forces (31 Dec 2026). Its batteries need no alias:
    # "_asc_" is one of DCM's anti-ship words.
    "RoC": [("roc_asc_hf3", "Hsiung Feng III battery", "antiship"),
            ("roc_asc_hf2", "Hsiung Feng II battery", "antiship"),
            ("roc_sam_site_tk3", "Tien Kung III site", "long"),
            ("roc_sam_mim72_late", "Chaparral", "short"),
            ("roc_radar_cangqiong", "Cang Qiong radar", "radar"),
            ("roc_spa_m109", "M109 155 mm", "coastal")],
    "Russia": [("wp_k300p_ssm_tel", "Bastion-P launcher", "antiship"),
               ("wp_sam_site_sa-21", "S-400 site", "long"),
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
