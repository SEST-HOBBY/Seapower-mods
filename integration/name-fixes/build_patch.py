#!/usr/bin/env python3
"""Build SEST Name Fixes: corrected display names, one key at a time.

language_*/ files merge key by key down the load order, and the SEST pack is
first, so a single key here replaces a single name and nothing else. This
pack writes only keys whose winning value is wrong:

- EXPLICIT: typos and wrong short names in units the campaigns use, each
  pinned to the exact text it replaces - if an upstream mod fixes or changes
  its line, the build stops so the entry can be dropped, never overwriting
  a newer name with an older correction;
- full-width punctuation (（ ） ， “ ”) in English name lines. The game's UI
  font has no glyphs for them, so "Su-30SM （14th GFAR）" shows as boxes;
  they become their ASCII forms. Applied to every winning Default, VariantN,
  SquadronN and Callsigns line, not only the campaigns' units. Nothing else
  in a line is touched: stray spaces are invisible and are left alone.

- MISSING_NAMES: units that have no English name at all - the encyclopedia
  lists them as "MISSING: <id> name or squadron", under Missing Type and
  Missing Class. Each gets a whole name section, based on a named sister
  unit of the same mod where there is one. A section is written only while
  no mod defines one, so it retires itself when the author adds names.

- MISFILED: a mod that writes its names into a file the game does not read
  for names (3678767059's land_unit_names.ini, for land_units_names.ini) -
  its units show as MISSING too. Any unit's section found in such a file is
  copied, verbatim, into the file the game reads, while no correctly named
  file defines it.

- CATEGORIES: the Unit Reference groups units by the parts of their Type
  line, so "Attack helicopter" and "Attack Helicopter", or "Air base" and
  "Airbase", are two lists. Each part is given one spelling per file: the
  game's own where it has one, otherwise the spelling most units use. A few
  plain synonyms (ASW Plane / ASW Aircraft) are merged by SYNONYMS.
  Two Nimrod Type corrections intentionally overlap newer vanilla names.
  Their reviewed-key comments pin the author/provider, vanilla value and
  correction, so a future change requires review rather than a broad waiver.

A unit the encyclopedia shows with no English name anywhere stops the build
until it is added to MISSING_NAMES.

A key another SEST pack already writes is left to that pack.

    python3 integration/name-fixes/build_patch.py
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODS = ROOT / "mods-source"
sys.path.insert(0, str(ROOT / "integration"))
from common import drift  # noqa: E402

PACK = "SEST_Name_Fixes"
OUT = Path(__file__).resolve().parent / "SEST_Name_Fixes"
FILES = ("aircraft_names.ini", "vessel_names.ini", "land_units_names.ini")
NAME_KEY = re.compile(r"^(Type|Default|Variant\d+|Squadron\d+|Callsigns)$")

# (file, section, key): (the winning text today, the correction)
EXPLICIT = {
    # A pack's working tag ("eu-VLS") in the class name the player reads, and
    # Chile's boat that also sails as South Korea's and others' Type 209.
    ("vessel_names.ini", "[usn_cg_bunker_hill_vls_2004]", "Default"):
        ("Ticonderoga-class (eu-VLS),Ticonderoga", "Ticonderoga-class (VLS 2004),Ticonderoga"),
    ("vessel_names.ini", "[usn_cg_bunker_hill_vls_2014]", "Default"):
        ("Ticonderoga-class (eu-VLS),Ticonderoga", "Ticonderoga-class (VLS 2014),Ticonderoga"),
    ("vessel_names.ini", "[usn_cg_bunker_hill_vls_2024]", "Default"):
        ("Ticonderoga-class (eu-VLS),Ticonderoga", "Ticonderoga-class (VLS 2024),Ticonderoga"),
    ("vessel_names.ini", "[usn_cg_bunker_hill_vls_2024_late]", "Default"):
        ("Ticonderoga-class (eu-VLS_Late),Ticonderoga", "Ticonderoga-class (VLS 2024 Late),Ticonderoga"),
    ("vessel_names.ini", "[ch_ss_thomson_mlu]", "Default"):
        ("Thomson-class,Thomson", "Type 209/1400 (Thomson-class),Thomson"),
    # 7 Nov capture: Mogami now ships the corrected Mikuma spelling.
    ("vessel_names.ini", "[ko_ddg-991]", "Variant2"):
        ("Yulgok YiYi DDG-992 ,Sejong the Great", "Yulgok Yi I DDG-992,Sejong the Great"),
    ("aircraft_names.ini", "[usaf_f-15e_SE]", "Squadron3"):
        ("F-15E 336th FS 'Rockteers',F-15E", "F-15E 336th FS 'Rocketeers',F-15E"),
    ("aircraft_names.ini", "[pol_f-16c-bl52plus]", "Squadron1"):
        ("3th Tactical Squadron,F-16", "3rd Tactical Squadron,F-16"),
    ("land_units_names.ini", "[FOB]", "Variant1"):
        ("Forward Operating Base Deseert,FOB", "Forward Operating Base Desert,FOB"),
    ("land_units_names.ini", "[TBunkerTrench]", "Variant1"):
        ("T Bunker Trench Deseert,Bunker T", "T Bunker Trench Desert,Bunker T"),
    ("land_units_names.ini", "[Omega_trench]", "Variant1"):
        ("Omega Trench Deseert,U Trench", "Omega Trench Desert,U Trench"),
    ("land_units_names.ini", "[idf_dsws]", "Default"):
        ("Davids Sling Tel,Davids Sling", "David's Sling TEL,David's Sling"),
    ("land_units_names.ini", "[idf_dsws]", "Variant1"):
        ("Davids Sling Tel,Davids Sling", "David's Sling TEL,David's Sling"),
    ("land_units_names.ini", "[idf_dsws_radar]", "Default"):
        ("Davids Sling Radar,Davids Sling Radar", "David's Sling Radar,David's Sling Radar"),
    ("land_units_names.ini", "[idf_dsws_radar]", "Variant1"):
        ("Davids Sling Radar,Davids Sling Radar", "David's Sling Radar,David's Sling Radar"),
    # J-10C (3481228992) and JH-7A (3526982088): the English names are the
    # lower-case file id and the run-together designation; the enemy order of
    # battle read "j10" and "JH7A" (16 Oct 2026 test).
    ("aircraft_names.ini", "[plaaf_j10c]", "Default"): ("j10,j10", "J-10C Vigorous Dragon,J-10C"),
    ("aircraft_names.ini", "[plaaf_j10c]", "Squadron1"): ("j10,j10", "J-10C Vigorous Dragon,J-10C"),
    ("aircraft_names.ini", "[plaaf_jh7a]", "Default"): ("JH7A,JH7A", "JH-7A Flying Leopard,JH-7A"),
    ("aircraft_names.ini", "[plaaf_jh7a]", "Squadron1"): ("JH7A,JH7A", "JH-7A Flying Leopard,JH-7A"),
    ("aircraft_names.ini", "[usaf_rq-180]", "Callsigns"):
        ("Squadron1,蝙蝠,White Bat", "Squadron1,BAT,White Bat"),
    # South Korea's two fighters with new MNO fits: a file id and no nickname.
    ("aircraft_names.ini", "[rok_f15k]", "Default"): ("rok_f15k,rok_f15k", "F-15K Slam Eagle,F-15K"),
    ("aircraft_names.ini", "[rok_kf21]", "Default"): ("KF-21,KF-21", "KF-21 Boramae,KF-21"),
    # Euromod - Turkiye Navy and Euromod - Singapore Navy (26 Dec 2026) leave
    # the ship's name out after its prefix.
    ("vessel_names.ini", "[tcg_Istanbul]", "Variant1"):
        ("TCG ,Istanbul Class", "TCG Istanbul F-515,Istanbul"),
    ("vessel_names.ini", "[rsn_independence]", "Variant1"):
        ("RSS ,Independence Class", "RSS Independence 15,Independence"),
}
# Variants a unit's file has and no mod names: the game leaves such a ship out
# of its lists. Written only while no mod defines the key, so an author's own
# name wins. Pennant numbers and years in service (they match the file's
# ServiceDate): https://en.wikipedia.org/wiki/Independence-class_littoral_mission_vessel
# and https://en.wikipedia.org/wiki/Istanbul-class_frigate (Izmir and Izmit are
# SEST Collection Fixes' added variants, NAVY_VARIANTS there).
UNNAMED_VARIANTS = {
    ("vessel_names.ini", "[rsn_independence]"): {
        f"Variant{i}": f"RSS {ship} {14 + i},{ship}" for i, ship in enumerate(
            ("Sovereignty", "Unity", "Justice", "Indomitable", "Fortitude", "Dauntless",
             "Fearless"), 2)},
    ("vessel_names.ini", "[tcg_Istanbul]"): {
        "Variant2": "TCG Izmir F-516,Izmir", "Variant3": "TCG Izmit F-517,Izmit"},
}
SQN = lambda n, name: [f"Squadron{i}={name}" for i in range(1, n + 1)]
VAR = lambda n, name: [f"Variant{i}={name}" for i in range(1, n + 1)]
NOTE = "SEST: this unit ships with no English name; named by SEST Name Fixes."
# id: (file, [lines of its section])
MISSING_NAMES = {
    # PLAN Pack's update of 1 Dec 2026 ships "plan_type_054a_p1 - 副本" ("copy"),
    # the author's working copy of the Type 054A Phase 1 with a different VLS
    # fit. The game lists it as a unit of its own; without a name it shows
    # "Missing Type / Missing Class". Named as what it is until the author
    # removes it (main() then stops here).
    "plan_type_054a_p1 - 副本": ("vessel_names.ini", [
        "Type=FFG,Frigate", "Default=Type 054A Phase 1 (PLAN Pack working copy),Type 054A-1",
        "DefaultDescription=The PLAN Pack author's working copy of the Type 054A Phase 1 "
        "frigate, shipped in the 1 Dec 2026 update beside the finished unit. " + NOTE]),
    # mm_skyguard_sam, the Skyguard-Aspide launcher of the Italian Navy mod
    # (3505420313), was named here from 19 Oct 2026 until the mod's update of
    # 14 Nov 2026 removed the unit; main() now stops on a name whose unit no
    # mod ships.
    # Reported the same day as "Missing Type / Missing Class": Euromod - South
    # Korea Navy ships a USAF F-16C Block 40 with no name and no squadron
    # table (SEST Collection Fixes supplies the table); nothing places it.
    "usaf_f-16c_blk40": ("aircraft_names.ini", [
        "Type=Fighter,Multirole Fighter", "Default=F-16C Block 40,F-16C",
        "DefaultDescription=General Dynamics F-16C Block 40 Fighting Falcon, the USAF's "
        "night and precision-attack Viper. " + NOTE,
        "Squadron1=F-16C Block 40 USAF,F-16C"]),
    "jmsdf_ddh_ise": ("vessel_names.ini", [
        "Type=DDH,Helicopter Destroyer", "Default=Ise (Hyūga class),Ise",
        "DefaultDescription=JS Ise (DDH-182), the second Hyūga-class helicopter destroyer, "
        "commissioned in 2011. The mod builds her as her own unit with Hyūga's fit. " + NOTE,
        "Variant1=Ise DDH-182,Ise"]),
    "Virginia": ("vessel_names.ini", [
        "Type=SSN,Attack Submarine", "Default=Virginia-class SSN,Virginia",
        "DefaultDescription=Virginia-class nuclear attack submarine. " + NOTE,
        "Variant1=Virginia SSN-774,Virginia"]),
    "rn_oberon_class": ("vessel_names.ini", [
        "Type=SS,Patrol Submarine", "Default=Oberon-class submarine,Oberon",
        "DefaultDescription=Oberon-class diesel-electric patrol submarine of the Royal Navy. " + NOTE]
        + VAR(13, "Oberon-class submarine,Oberon")),
    "fr_sa-321G": ("aircraft_names.ini", [
        "Type=ASW Helicopter", "Default=SA 321G Super Frelon,SA.321G",
        "DefaultDescription=The SA 321G Super Frelon, the French Navy's anti-submarine "
        "version of the heavy helicopter. " + NOTE,
        "Squadron1=SA 321G France,SA.321G", "Squadron2=SA 321G France,SA.321G",
        "Squadron3=SA 321G France,SA.321G", "Squadron4=SA 321G Iraq,SA.321G"]),
    "wp_mi-24vp": ("aircraft_names.ini", [
        "Type=Attack Helicopter", "Default=Mi-24VP,Mi-24VP",
        "DefaultDescription=The Mi-24VP, a Mi-24V with a twin-barrel 23 mm gun in the nose turret. " + NOTE,
        "Squadron1=Mi-24VP Soviet,Mi-24VP"]),
    "fr_e2c": ("aircraft_names.ini", [
        "Type=AEW", "Default=E-2C Hawkeye (France),E-2C",
        "DefaultDescription=The French Navy's E-2C Hawkeye airborne early warning aircraft. " + NOTE]),
    "S2": ("aircraft_names.ini", [
        "Type=Maritime Patrol,MPA", "Default=Grumman S-2 Tracker,Tracker",
        "DefaultDescription=Grumman S-2 Tracker carrier-based anti-submarine aircraft. " + NOTE,
        "Squadron1=Tracker 816 Squadron RAN,Tracker", "Squadron2=Tracker 851 Squadron RAN,Tracker"]),
    "usn_a-4g": ("aircraft_names.ini", [
        "Type=Attack", "Default=Douglas A-4G Skyhawk,A-4G",
        "DefaultDescription=The A-4G Skyhawk, flown by the Royal Australian Navy's Fleet Air Arm. " + NOTE]
        + SQN(2, "A-4G Skyhawk RAN,A-4G")),
    "usn_a-4c": ("aircraft_names.ini", [
        "Type=Attack", "Default=Douglas A-4C Skyhawk,A-4C",
        "DefaultDescription=Douglas A-4C Skyhawk light attack aircraft. " + NOTE]
        + SQN(1, "A-4C Skyhawk,A-4C")),
    "Mirage_III": ("aircraft_names.ini", [
        "Type=Fighter", "Default=Dassault Mirage III,Mirage III",
        "DefaultDescription=Dassault Mirage III fighter. " + NOTE]
        + SQN(1, "Mirage III France,Mirage III") + ["Squadron2=Mirage III Australia,Mirage III"]),
    "h34": ("aircraft_names.ini", [
        "Type=ASW Helicopter", "Default=Sikorsky H-34,H-34",
        "DefaultDescription=Sikorsky H-34 helicopter. " + NOTE]
        + SQN(1, "H-34 Australia,H-34")),
    "rn_nimrod": ("aircraft_names.ini", [
        "Type=Maritime Patrol,MPA", "Default=Hawker Siddeley Nimrod (unfinished),Nimrod",
        "DefaultDescription=An unfinished Nimrod in The Royal Navy mod: its squadrons and role "
        "are still the airliner template it was copied from. The finished aircraft is the Nimrod MR.1. " + NOTE,
        "Squadron1=Nimrod 42 Squadron,Nimrod", "Squadron2=Nimrod 51 Squadron,Nimrod",
        "Squadron3=Nimrod 120/201/206 Squadron,Nimrod"]),
    "canberra_bomber": ("aircraft_names.ini", [
        "Type=Bomber", "Default=English Electric Canberra (unfinished),Canberra",
        "DefaultDescription=An unfinished Canberra in The Royal Navy mod: its squadrons and role "
        "are still the airliner template it was copied from. The finished aircraft is the RAF Canberra. " + NOTE]
        + SQN(8, "Canberra,Canberra")),
    "civ_car_pickup_1983_assault_wp": ("land_units_names.ini", [
        "Type=Vehicle", "Default=Assault Technical (Warsaw Pact),Assault Technical",
        "DefaultDescription=Pickup truck with a mounted weapon. " + NOTE,
        "Variant1=Assault Technical,Assault Technical"]),
    # PLAN Type 001 Aircraft Carrier Liaoning (3774859959) ships its own
    # Ka-28 (plan_ka-28_pg, one squadron, ServiceDate 1998) with no name
    # section; the Unit Reference listed it under Missing Type (PC, 28 Nov
    # 2026). Named after the PLAN mod's plan_ka-28 (3775128499).
    "plan_ka-28_pg": ("aircraft_names.ini", [
        "Type=ASW Helicopter", "Default=Ka-28 Helix-A (Liaoning),Ka-28",
        "DefaultDescription=The Ka-28, the export Ka-27PL anti-submarine helicopter, as the "
        "Liaoning carrier mod fits it: dipping sonar, torpedoes and rockets, now flown mostly "
        "for search and rescue. " + NOTE,
        "Squadron1=Ka-28 PLAN,Ka-28"]),
    # RS-28 Sarmat silo (3859980738): the author names Type and Class, a key the
    # game does not read, and no Default.
    "ru_rs28_sarmat_silo": ("land_units_names.ini", [
        "Type=ICBM", "Default=RS-28 Sarmat Silo,Sarmat Silo", "Variant1=15P778 Strategic Silo,Sarmat Silo",
        "DefaultDescription=Russian Strategic Rocket Forces hardened silo with one RS-28 Sarmat "
        "(SS-X-30), 2,000 to 8,000 nautical miles. " + NOTE]),
    # THE REDFOR MOD's update of 21 Dec 2026 (3732654992) adds an S-200 site
    # with newer radars, wp_sam_site_sa-5_modernized, and no name section for
    # it (capture of 23 Dec 2026). Named from the unit file's own first lines.
    "wp_sam_site_sa-5_modernized": ("land_units_names.ini", [
        "Type=SAM Site", "Default=S-200 Vega site (modernised radars),SA-5 site",
        "DefaultDescription=S-200 (SA-5 Gammon) long-range surface-to-air missile site with a newer "
        "radar fit: 64N6E Big Bird and 36D6 Tin Shield for search, two 30N6 Flap Lid for "
        "engagement. " + NOTE,
        "Variant1=S-200 Vega site (modernised radars),SA-5 site"]),
    "wp_airbase_57": ("land_units_names.ini", [
        "Type=Airbase", "Default=Su-57 Airbase,Airbase",
        "DefaultDescription=Airbase laid out for the Su-57 mod. " + NOTE,
        "Variant1=Su-57 Airbase,Airbase"]),
}
# Category spellings that mean the same list, per file: alias -> the spelling
# kept (the game's own where it has one). Case, spaces and hyphens are merged
# without an entry here.
SYNONYMS = {
    "aircraft_names.ini": {"ASW Plane": "ASW Aircraft", "EW plane": "EW Aircraft",
                           "Transport Aircraft": "Transport"},
    "vessel_names.ini": {"Oceangoing Patrol Vessel": "Offshore Patrol Vessel",
                         "Uncrewed Surface Vessel": "Unmanned Surface Vessel"},
    "land_units_names.ini": {"Airbases": "Airbase",
                             "Surface-to-air missile site": "SAM Site",
                             "Self-Propelled Artillery": "SPA"},
}

# 9ec2e28680391c83d9da74602b0b0ca981376037 added these category corrections
# after the 28 Nov PC Unit Reference review, after vanilla gained the same
# unit ids. The Royal Navy author's units still win (data/mod-catalog.json).
# This changes only the spelling of ASW Plane, not the unit provider or its
# Maritime Patrol category. Pin both upstream values and the correction;
# check_vanilla_drift independently verifies the emitted key-level record.
# (names file, section): (author, author Type, vanilla Type, corrected Type)
REVIEWED_CATEGORY_KEYS = {
    ("aircraft_names.ini", "[rn_nimrod_mr1]"):
        ("3491248180", "ASW Plane,Maritime Patrol", "Maritime Patrol,MPA",
         "ASW Aircraft,Maritime Patrol"),
    ("aircraft_names.ini", "[rn_nimrod_mr2]"):
        ("3491248180", "ASW Plane,Maritime Patrol", "Maritime Patrol,MPA",
         "ASW Aircraft,Maritime Patrol"),
}


def reviewed_category_declarations(name, winners, vanilla, corrections):
    """Key-scoped comments, and stale pins that must stop the build."""
    comments, stale = {}, []
    for (fn, section), (author, source, game, corrected) in REVIEWED_CATEGORY_KEYS.items():
        if fn != name:
            continue
        key = (section, "Type")
        observed = (winners.get(key), vanilla.get(key), corrections.get(key))
        expected = ((source, author), game, (corrected, author))
        if (winners.get(key) or (None, None))[1] != author and corrections.get(key) is None:
            # The author dropped the unit's names (RN Expansion 1.1.1 retired
            # its Nimrods, Dec 2026): the game's own Type stands, nothing to fix.
            drift.skip(PACK, f"{name} {section} Type",
                       f"{author} no longer names this unit; the game's {game!r} stands")
            continue
        if observed != expected:
            stale.append(f"reviewed category {name} {section} Type: "
                         f"expected {expected!r}, now {observed!r}")
            continue
        record = dict(section=section[1:-1], key="Type", source=author,
                      source_value=source, vanilla_value=game, value=corrected,
                      reason="28 Nov category normalization, commit "
                      "9ec2e28680391c83d9da74602b0b0ca981376037; author unit retained")
        comments[key] = "# reviewed-key: " + json.dumps(record, sort_keys=True)
    return comments, stale


def category_key(part):
    return re.sub(r"[^0-9a-z]", "", part.lower())


def category_spellings(name, type_values, vanilla_values):
    """{category_key: the one spelling kept} for one names file."""
    from collections import Counter
    alias = {category_key(a): b for a, b in SYNONYMS.get(name, {}).items()}
    seen, game = {}, {}
    for values, into in ((type_values, seen), (vanilla_values, game)):
        for v in values:
            for part in (p.strip() for p in v.split(",")):
                if part:
                    part = alias.get(category_key(part), part)
                    into.setdefault(category_key(part), Counter())[part] += 1
    out = {}
    for k, spellings in seen.items():
        if k in game:
            out[k] = game[k].most_common(1)[0][0]
        else:
            out[k] = sorted(spellings.items(), key=lambda kv: (-kv[1], kv[0]))[0][0]
    for a, b in SYNONYMS.get(name, {}).items():
        out[category_key(a)] = out.get(category_key(b), b)
    return out


def canonical_type(value, spellings):
    """VALUE with each comma part spelled as SPELLINGS keeps it; the spaces
    round a part are kept, so a line changes only where a category does."""
    out = []
    for part in value.split(","):
        core = part.strip()
        lead, trail = part[:len(part) - len(part.lstrip())], part[len(part.rstrip()):]
        out.append(lead + spellings.get(category_key(core), core) + trail if core else part)
    return ",".join(out)


FULLWIDTH = [(" （", " ("), ("（", " ("), ("）", ")"), ("，", ","), ("“", '"'), ("”", '"')]

# Cyrillic in English name lines: THE REDFOR MOD (3732654992) names its
# Tarantul and Grisha hulls in Russian ("МПК-221 «Приморский комсомолец»")
# and two Iskander mods spell the class "ИСКАНДЕР-M". English players cannot
# read them, so they are transliterated (BGN/PCGN, simplified: no
# apostrophes for the soft and hard signs) and the guillemets become plain
# quotes: "MPK-221 \"Primorskiy komsomolets\"". A word in capitals stays in
# capitals. Language files other than language_en are never touched.
CYRILLIC = dict(zip("абвгдеёжзийклмнопрстуфхцчшщъыьэюя",
                    ["a", "b", "v", "g", "d", "e", "yo", "zh", "z", "i", "y", "k", "l", "m", "n",
                     "o", "p", "r", "s", "t", "u", "f", "kh", "ts", "ch", "sh", "shch", "", "y",
                     "", "e", "yu", "ya"]))
# Words better given their usual English spelling than a transliteration.
CYRILLIC_WORDS = {"ИСКАНДЕР": "Iskander", "Точка": "Tochka"}
# Two Chinese characters in English squadron lines (3438479626's 'Razgriz'
# squadron, 3436170138's J-11 short name).
CJK = [("队)", " Squadron)"), ("歼-", "J-")]
OTHER = [("«", '"'), ("»", '"'), ("№", "No. ")]


def transliterate(value):
    for a, b in CYRILLIC_WORDS.items():
        value = value.replace(a, b)
    out = []
    for i, c in enumerate(value):
        low = c.lower()
        if low not in CYRILLIC:
            out.append(c)
            continue
        t = CYRILLIC[low]
        if c != low:
            neighbours = value[max(0, i - 1):i] + value[i + 1:i + 2]
            caps = any(n.isalpha() and n.isupper() for n in neighbours)
            t = t.upper() if caps else t.capitalize()
        out.append(t)
    return "".join(out)

INFO = """[Language_en]
Name=SEST Name Fixes
Description=Corrects unit and squadron display names one key at a time: typos (Rocketeers, Desert, David's Sling), the Anzac's short name, full-width brackets and commas the game's font cannot show, and Russian names written in Cyrillic in English text (transliterated).

[Compatibility]
ApproximateVersion=0.9.3
"""


# The language files the game reads unit names from (and the others it reads),
# taken from the base game's own language_en folder.
READ_FILES = {f.name.lower() for f in (MODS / "_vanilla" / "original" / "language_en").glob("*.ini")}
KIND_FILE = {"aircraft": "aircraft_names.ini", "vessels": "vessel_names.ini",
             "submarines": "vessel_names.ini", "land_units": "land_units_names.ini"}


def unit_kinds():
    out = {}
    for tok in load_order():
        for kind, fn in KIND_FILE.items():
            d = MODS / tok / kind
            if d.is_dir():
                for f in d.glob("*.ini"):
                    out.setdefault(f.stem.lower(), fn)
    return out


def load_order():
    toks = [l.strip() for l in (ROOT / "data" / "load-order.tokens.txt").read_text().splitlines()
            if l.strip() and not l.startswith("#")]
    return [t for t in toks if t.isdigit()] + ["_vanilla/original"]


def parse(path):
    """[(section, key, value)] in file order."""
    out, section = [], ""
    for line in path.read_text(encoding="utf-8-sig", errors="replace").splitlines():
        s = line.strip()
        if s.startswith("["):
            section = s.split("]", 1)[0] + "]"
            continue
        m = re.match(r"^([^=#;/\s][^=]*?)\s*=(.*)$", line)
        if m:
            out.append((section, m.group(1).strip(), m.group(2).rstrip("\r")))
    return out


def name_files(tok, name):
    """A mod's name file and the files of the folder of that name beside it
    (language_en/aircraft_names/<uid>.ini), which the game reads as well."""
    d = MODS / tok / "language_en"
    f = d / name
    return ([f] if f.is_file() else []) + sorted((d / f.stem).glob("*.ini"))


def sest_keys(name):
    keys = set()
    for f in (ROOT / "integration").glob(f"*/SEST_*/language_en/{name}"):
        if f.parts[-4] in ("dist", "name-fixes"):
            continue
        keys |= {(s, k) for s, k, _v in parse(f)}
    return keys


def sest_type_values(name):
    """{"<pack> [section]": Type value} that other SEST packs write themselves."""
    out = {}
    for f in (ROOT / "integration").glob(f"*/SEST_*/language_en/{name}"):
        if f.parts[-4] in ("dist", "name-fixes"):
            continue
        for s, k, v in parse(f):
            if k == "Type":
                out[f"{f.parts[-3]} {s}"] = v
    return out


def fixed(value):
    v = value
    for a, b in FULLWIDTH + CJK + OTHER:
        v = v.replace(a, b)
    if any(c.lower() in CYRILLIC and c.isalpha() and not c.isascii() for c in v):
        v = transliterate(v)
    return v


def unnamed_units(order):
    """Units the Unit Reference lists with no English name in any language
    file the game reads, nor here: they show as "MISSING: <id> name"."""
    named = {uid.lower() for uid in MISSING_NAMES}
    for tok in order:
        for name in FILES:
            for f in name_files(tok, name):
                named |= {s[1:-1].lower() for s, k, _v in parse(f) if k == "Default"}
    for f in (ROOT / "integration").glob("*/SEST_*/language_en/*_names.ini"):
        if f.parts[-4] in ("dist", "name-fixes") and f.parents[1] != OUT:
            continue
        named |= {s[1:-1].lower() for s, k, _v in parse(f) if k == "Default"}
    out, seen = [], set()
    for tok in order:
        for kind in KIND_FILE:
            d = MODS / tok / kind
            if not d.is_dir():
                continue
            for f in sorted(d.glob("*.ini")):
                uid = f.stem.lower()
                if uid in seen or uid.endswith(("_squadrons", "_variants")):
                    continue
                seen.add(uid)
                text = f.read_text(encoding="utf-8-sig", errors="replace")
                if not re.search(r"^\[General\]", text, re.M) or uid in named:
                    continue
                hide = re.search(r"^HideIn[ \t]*=([^\n]*)", text, re.M)
                if hide and "encyclopedia" in hide.group(1).lower():
                    continue
                if tok == "_vanilla/original" and uid in ("shared_settings", "test"):
                    continue
                if re.search(r"^UnitType[ \t]*=", text, re.M) is None:
                    continue
                out.append(f"{kind}/{f.name} in {tok} has no English name - add it to MISSING_NAMES")
    return out


def main():
    global UNIT_KIND
    order = load_order()
    UNIT_KIND = unit_kinds()
    if OUT.exists():
        import shutil
        shutil.rmtree(OUT)
    wrote, stale = 0, []
    # A unit named here that no mod ships any more (in any folder of its kind:
    # "Virginia" is a file a mod keeps in a backup folder) is a name for nothing.
    shipped = {f.stem.lower() for tok in order for kind in KIND_FILE
               if (MODS / tok / kind).is_dir() for f in (MODS / tok / kind).rglob("*.ini")}
    # Such a name is left out (common/drift.py), not a stop: the RN Expansion
    # Mod's 1.1.1 clean-up (Dec 2026) retired seven of these at once.
    for uid in sorted(MISSING_NAMES):
        if uid.lower() not in shipped:
            drift.skip(PACK, f"MISSING_NAMES {uid}", "no mod in the collection ships this unit any more")
            del MISSING_NAMES[uid]
    for name in FILES:
        winners = {}
        for tok in order:
            for f in name_files(tok, name):
                for s, k, v in parse(f):
                    winners.setdefault((s, k), (v, tok))
        taken = sest_keys(name)
        sest_types = sest_type_values(name)
        vanilla = MODS / "_vanilla" / "original" / "language_en" / name
        vanilla_rows = parse(vanilla) if vanilla.is_file() else []
        vanilla_keys = {}
        for s, k, v in vanilla_rows:
            vanilla_keys.setdefault((s, k), v)
        spellings = category_spellings(
            name,
            [fixed(v) for (s, k), (v, tok) in winners.items() if k == "Type" and (s, k) not in taken]
            + list(sest_types.values())
            + [l[5:] for fn, body in MISSING_NAMES.values() if fn == name
               for l in body if l.startswith("Type=")],
            [v for s, k, v in vanilla_rows if k == "Type"])
        for where, v in sorted(sest_types.items()):
            if canonical_type(v, spellings) != v:
                stale.append(f"{name} {where}: Type={v!r} splits a category; "
                             f"write {canonical_type(v, spellings)!r} there")
        for uid, (fn, body) in MISSING_NAMES.items():
            for l in body:
                if fn == name and l.startswith("Type=") and canonical_type(l[5:], spellings) != l[5:]:
                    stale.append(f"MISSING_NAMES {uid}: {l!r} splits a category; "
                                 f"write Type={canonical_type(l[5:], spellings)!r}")
        out = {}
        for (s, k), (v, tok) in winners.items():
            if (s, k) in taken or not NAME_KEY.match(k):
                continue
            ex = EXPLICIT.get((name, s, k))
            if ex:
                if v != ex[0]:
                    stale.append(f"{name} {s} {k}: now {v!r} (from {tok})")
                    continue
                new = ex[1]
            else:
                new = fixed(v)
            if k == "Type":
                new = canonical_type(new, spellings)
                if new != v:
                    new = new.strip()
            if new != v:
                out.setdefault(s, []).append((k, new, tok))
        for (fn, s), names in UNNAMED_VARIANTS.items():
            if fn != name or (s, "Default") not in winners:
                continue
            for k, new in names.items():
                if (s, k) not in winners and (s, k) not in taken:
                    out.setdefault(s, []).append((k, new, "unnamed"))
        reviewed, changed_reviews = reviewed_category_declarations(
            name, winners, vanilla_keys,
            {(s, k): (new, tok) for s, values in out.items() for k, new, tok in values})
        stale += changed_reviews
        for (fn, s, k), _ in EXPLICIT.items():
            if fn == name and (s, k) not in winners:
                stale.append(f"{name} {s} {k}: no longer defined by any mod")
        defined = {s.lower() for (s, k) in winners if k == "Default"}
        misfiled = []
        for tok in order[:-1]:          # Workshop mods, top of the order first
            d = MODS / tok / "language_en"
            if not d.is_dir():
                continue
            for f in sorted(d.glob("*.ini")):
                if f.name.lower() in READ_FILES:
                    continue
                text = f.read_text(encoding="utf-8-sig", errors="replace").replace("\r\n", "\n")
                for m in re.finditer(r"(?ms)^\[([^\]\s]+)\]\n(.*?)(?=^\[|\Z)", text):
                    uid, body = m.group(1), m.group(2).strip()
                    if (UNIT_KIND.get(uid.lower()) == name and f"[{uid}]".lower() not in defined
                            and re.search(r"^Default=", body, re.M)
                            and uid.lower() not in {u.lower() for u, _ in misfiled}):
                        misfiled.append((uid, [f"# copied from {tok}/language_en/{f.name}"]
                                         + body.splitlines()))
                        defined.add(f"[{uid}]".lower())
        added = misfiled + [(uid, body) for uid, (fn, body) in MISSING_NAMES.items()
                            if fn == name and f"[{uid}]".lower() not in defined]
        if out or added:
            lines = [f"# SEST Name Fixes - {sum(len(v) for v in out.values())} corrected name(s);"
                     " each key replaces exactly one winning line (mod id in the comment)."]
            for s in sorted(out):
                lines += ["", s]
                for k, new, tok in out[s]:
                    if (s, k) in reviewed:
                        lines.append(reviewed[s, k])
                    lines += [f"# was {tok}", f"{k}={new}"]
            if added:
                lines += ["", f"# {len(added)} unit(s) with no English name anywhere in the collection"]
                for uid, body in added:
                    lines += ["", f"[{uid}]"] + body
            d = OUT / "language_en"
            d.mkdir(parents=True, exist_ok=True)
            (d / name).write_text("\n".join(lines) + "\n", encoding="utf-8")
            wrote += sum(len(v) for v in out.values()) + len(added)
    stale += unnamed_units(order)
    if stale:
        sys.exit("upstream changed under these corrections - review and drop or update:\n  "
                 + "\n  ".join(stale))
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "_info.ini").write_text(INFO, encoding="utf-8")
    print(f"built {OUT.name}: {wrote} corrected names")


if __name__ == "__main__":
    main()
    drift.write(PACK)
